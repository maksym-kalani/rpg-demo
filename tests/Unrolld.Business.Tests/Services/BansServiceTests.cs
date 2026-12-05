using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Unrolld.Business.Configuration;
using Unrolld.Business.Constants;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.Auth;
using Unrolld.Business.Models.Bans;
using Unrolld.Business.Services;
using Unrolld.Data;
using Unrolld.Data.Entities;
using AuthenticationException = Unrolld.Business.Exceptions.AuthenticationException;
using AuthorizationException = Unrolld.Business.Exceptions.AuthorizationException;

namespace Unrolld.Business.Tests.Services;

public sealed class BansServiceTests : IDisposable
{
    private readonly AppDbContext _context;
    private readonly UserManager<AppUser> _userManager;
    private readonly IAuthContext _authContext;
    private readonly BansService _service;

    public BansServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        _context = new AppDbContext(options);
        var userStore = Substitute.For<IUserStore<AppUser>>();
        _userManager = Substitute.For<UserManager<AppUser>>(
            userStore, null, null, null, null, null, null, null, null);
        _authContext = Substitute.For<IAuthContext>();
        _service = new BansService(_userManager, _context, Substitute.For<ILogger<BansService>>(), _authContext,
            Options.Create(new OperationLoggingOptions()));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _context.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task BanUserAsync_OnUnknownUserId_ThrowsNotFound()
    {
        // Arrange
        var actor = User("admin-1", "admin@example.com");
        _userManager.FindByIdAsync(actor.Id).Returns(actor);
        _userManager.FindByIdAsync("missing").Returns((AppUser?)null);
        SetActingUser(actor.Id);

        // Act
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => _service.BanUserAsync(
            new BanUserRequest { UserId = "missing", Reason = "bad" }));

        // Assert
        Assert.Contains("missing", ex.Message);
    }

    [Fact]
    public async Task BanUserAsync_OnSelfBan_ThrowsBusinessValidation()
    {
        // Arrange
        var request = new BanUserRequest { UserId = "user-1", Reason = "bad" };
        SetActingUser("user-1");

        // Act
        var ex = await Assert.ThrowsAsync<BusinessValidationException>(
            () => _service.BanUserAsync(request));

        // Assert
        Assert.Equal(StringConstants.CannotBanSelf, ex.Message);
    }

    [Fact]
    public async Task BanUserAsync_OnPastBannedUntil_ThrowsBusinessValidation()
    {
        // Arrange
        var request = new BanUserRequest
        {
            UserId = "user-2",
            Reason = "bad",
            BannedUntil = DateTime.UtcNow.AddMinutes(-1),
        };
        SetActingUser("user-1");

        // Act
        var ex = await Assert.ThrowsAsync<BusinessValidationException>(
            () => _service.BanUserAsync(request));

        // Assert
        Assert.Equal(StringConstants.BannedUntilMustBeFuture, ex.Message);
    }

    [Fact]
    public async Task BanUserAsync_AdminBanningModerator_Succeeds()
    {
        // Arrange
        var actor = User("admin-1", "admin@example.com");
        var target = User("mod-1", "mod@example.com");
        SetupUsers(actor, target, [AppRoles.Admin], [AppRoles.Moderator]);
        SetupIdentitySuccess(target);

        // Act
        await _service.BanUserAsync(new BanUserRequest { UserId = target.Id, Reason = "bad" });

        // Assert
        var ban = await _context.UserBans.SingleAsync();
        Assert.Equal(target.Id, ban.UserId);
        Assert.Equal(actor.Id, ban.BannedByUserId);
        Assert.Null(ban.BannedUntil);
        await _userManager.Received(1).SetLockoutEndDateAsync(target, DateTimeOffset.MaxValue);
        await _userManager.Received(1).UpdateSecurityStampAsync(target);
    }

    [Fact]
    public async Task BanUserAsync_ModeratorBanningModerator_ThrowsAuthorization()
    {
        // Arrange
        var actor = User("mod-1", "mod1@example.com");
        var target = User("mod-2", "mod2@example.com");
        SetupUsers(actor, target, [AppRoles.Moderator], [AppRoles.Moderator]);

        // Act
        var ex = await Assert.ThrowsAsync<AuthorizationException>(() => _service.BanUserAsync(
            new BanUserRequest { UserId = target.Id, Reason = "bad" }));

        // Assert
        Assert.Equal(StringConstants.InsufficientPrivilegeToBan, ex.Message);
    }

    [Fact]
    public async Task BanUserAsync_WhenActiveBanExists_ClosesPriorBanAsSuperseded_InsertsNewRow()
    {
        // Arrange
        var actor = User("admin-1", "admin@example.com");
        var target = User("user-1", "user@example.com");
        SetupUsers(actor, target, [AppRoles.Admin], [AppRoles.User]);
        SetupIdentitySuccess(target);
        _context.UserBans.Add(new UserBan
        {
            Id = Guid.NewGuid(),
            UserId = target.Id,
            BannedAt = DateTime.UtcNow.AddDays(-1),
            Reason = "old",
        });
        await _context.SaveChangesAsync();

        // Act
        await _service.BanUserAsync(new BanUserRequest { UserId = target.Id, Reason = "new" });

        // Assert
        var bans = await _context.UserBans.OrderBy(b => b.BannedAt).ToListAsync();
        Assert.Equal(2, bans.Count);
        Assert.NotNull(bans[0].UnbannedAt);
        Assert.Equal(StringConstants.SupersededByNewBan, bans[0].UnbanReason);
        Assert.Null(bans[1].UnbannedAt);
        Assert.Equal("new", bans[1].Reason);
    }

    [Fact]
    public async Task UnbanUserAsync_WhenNoActiveBan_ThrowsBusinessValidation()
    {
        // Arrange
        var actor = User("admin-1", "admin@example.com");
        var target = User("user-1", "user@example.com");
        SetupUsers(actor, target, [AppRoles.Admin], [AppRoles.User]);

        // Act
        var ex = await Assert.ThrowsAsync<BusinessValidationException>(() => _service.UnbanUserAsync(
            new UnbanUserRequest { UserId = target.Id }));

        // Assert
        Assert.Equal(StringConstants.UserNotCurrentlyBanned, ex.Message);
    }

    [Fact]
    public async Task UnbanUserAsync_OnSuccess_SetsUnbannedAt_ClearsLockout_ResetsFailedCount()
    {
        // Arrange
        var actor = User("admin-1", "admin@example.com");
        var target = User("user-1", "user@example.com");
        SetupUsers(actor, target, [AppRoles.Admin], [AppRoles.User]);
        _userManager.SetLockoutEndDateAsync(target, null).Returns(IdentityResult.Success);
        _userManager.ResetAccessFailedCountAsync(target).Returns(IdentityResult.Success);
        _context.UserBans.Add(new UserBan
        {
            Id = Guid.NewGuid(),
            UserId = target.Id,
            BannedAt = DateTime.UtcNow.AddHours(-1),
            Reason = "bad",
        });
        await _context.SaveChangesAsync();

        // Act
        await _service.UnbanUserAsync(new UnbanUserRequest { UserId = target.Id, UnbanReason = "appeal" });

        // Assert
        var ban = await _context.UserBans.SingleAsync();
        Assert.NotNull(ban.UnbannedAt);
        Assert.Equal(actor.Id, ban.UnbannedByUserId);
        Assert.Equal("appeal", ban.UnbanReason);
        await _userManager.Received(1).SetLockoutEndDateAsync(target, null);
        await _userManager.Received(1).ResetAccessFailedCountAsync(target);
    }

    [Fact]
    public async Task QueryAsync_WithActiveOnly_ExcludesExpired_ExcludesExplicitlyUnbanned()
    {
        // Arrange
        var user = User("user-1", "user@example.com");
        _context.Users.Add(user);
        _context.UserBans.AddRange(
            Ban(user.Id, "active-permanent", DateTime.UtcNow.AddHours(-3)),
            Ban(user.Id, "expired", DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddHours(-1)),
            Ban(user.Id, "unbanned", DateTime.UtcNow.AddHours(-1), unbannedAt: DateTime.UtcNow));
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.QueryAsync(new BanQueryRequest { ActiveOnly = true });

        // Assert
        var ban = Assert.Single(result.Items);
        Assert.Equal("active-permanent", ban.Reason);
        Assert.True(ban.IsActive);
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task QueryAsync_PaginationRespectsPageAndPageSize()
    {
        // Arrange
        var user = User("user-1", "user@example.com");
        _context.Users.Add(user);
        _context.UserBans.AddRange(
            Ban(user.Id, "newest", DateTime.UtcNow.AddMinutes(-1)),
            Ban(user.Id, "middle", DateTime.UtcNow.AddMinutes(-2)),
            Ban(user.Id, "oldest", DateTime.UtcNow.AddMinutes(-3)));
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.QueryAsync(new BanQueryRequest { Page = 2, PageSize = 1 });

        // Assert
        var ban = Assert.Single(result.Items);
        Assert.Equal("middle", ban.Reason);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
    }

    private void SetupUsers(AppUser actor, AppUser target, IList<string> actorRoles, IList<string> targetRoles)
    {
        SetActingUser(actor.Id);
        _userManager.FindByIdAsync(actor.Id).Returns(actor);
        _userManager.FindByIdAsync(target.Id).Returns(target);
        _userManager.GetRolesAsync(actor).Returns(actorRoles);
        _userManager.GetRolesAsync(target).Returns(targetRoles);
    }

    private void SetupIdentitySuccess(AppUser target)
    {
        _userManager.SetLockoutEnabledAsync(target, true).Returns(IdentityResult.Success);
        _userManager.SetLockoutEndDateAsync(target, Arg.Any<DateTimeOffset?>()).Returns(IdentityResult.Success);
        _userManager.UpdateSecurityStampAsync(target).Returns(IdentityResult.Success);
    }

    private static AppUser User(string id, string email) => new()
    {
        Id = id,
        UserName = email,
        Email = email,
        CreatedAt = DateTime.UtcNow,
    };

    private static UserBan Ban(
        string userId,
        string reason,
        DateTime bannedAt,
        DateTime? bannedUntil = null,
        DateTime? unbannedAt = null) => new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            BannedAt = bannedAt,
            BannedUntil = bannedUntil,
            Reason = reason,
            UnbannedAt = unbannedAt,
        };

    private void SetActingUser(string? userId)
    {
        _authContext.UserId.Returns(userId);
    }
}
