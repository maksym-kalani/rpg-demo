using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.Auth;
using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.Users;
using Unrolld.Business.Services;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Tests.Services;

public sealed class UsersServiceTests : IDisposable
{
    private readonly AppDbContext _context;
    private readonly UserManager<AppUser> _userManager;
    private readonly IAuthContext _authContext;
    private readonly UsersService _service;

    public UsersServiceTests()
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
        _service = new UsersService(_context, _userManager, _authContext, Substitute.For<ILogger<UsersService>>());
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _context.Dispose();
        GC.SuppressFinalize(this);
    }

    private void SetActingUser(string? userId) => _authContext.UserId.Returns(userId);

    [Fact]
    public async Task QueryAsync_NoFilters_ReturnsAllUsersSortedByUserNameAscending()
    {
        // Arrange
        await SeedUsersAsync(
            User("user-3", "charlie", "charlie@example.com"),
            User("user-1", "alice", "alice@example.com"),
            User("user-2", "bob", "bob@example.com"));

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest());

        // Assert
        Assert.Equal(["alice", "bob", "charlie"], result.Items.Select(u => u.UserName).ToList());
        Assert.Equal(3, result.TotalCount);
    }

    [Fact]
    public async Task QueryAsync_WithSearch_MatchesUserNameOrEmailSubstring()
    {
        // Arrange
        await SeedUsersAsync(
            User("user-1", "alice", "alice@example.com"),
            User("user-2", "bob", "player@example.com"),
            User("user-3", "charlie", "charlie@example.com"));

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest { Search = "player" });

        // Assert
        var user = Assert.Single(result.Items);
        Assert.Equal("bob", user.UserName);
    }

    [Fact]
    public async Task QueryAsync_WithSearchDifferentCasing_MatchesRegardlessOfCase()
    {
        // Arrange
        await SeedUsersAsync(
            User("user-1", "alice", "alice@example.com"),
            User("user-2", "bob", "bob@example.com"));

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest { Search = "ALICE" });

        // Assert
        var user = Assert.Single(result.Items);
        Assert.Equal("alice", user.UserName);
    }

    [Fact]
    public async Task QueryAsync_WithRoleFilter_ReturnsOnlyUsersAssignedThatRole()
    {
        // Arrange
        var moderator = Role("role-mod", AppRoles.Moderator);
        var userRole = Role("role-user", AppRoles.User);
        var alice = User("user-1", "alice", "alice@example.com");
        var bob = User("user-2", "bob", "bob@example.com");
        await SeedUsersAsync(alice, bob);
        await SeedRolesAsync(moderator, userRole);
        await AssignRoleAsync(alice, moderator);
        await AssignRoleAsync(bob, userRole);

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest { Role = AppRoles.Moderator });

        // Assert
        var user = Assert.Single(result.Items);
        Assert.Equal("alice", user.UserName);
        Assert.Equal([AppRoles.Moderator], user.Roles);
    }

    [Fact]
    public async Task QueryAsync_WithIsBannedTrue_ReturnsOnlyActivelyBannedUsers()
    {
        // Arrange
        var alice = User("user-1", "alice", "alice@example.com");
        var bob = User("user-2", "bob", "bob@example.com");
        await SeedUsersAsync(alice, bob);
        _context.UserBans.Add(Ban(alice.Id, DateTime.UtcNow.AddHours(-1)));
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest { IsBanned = true });

        // Assert
        var user = Assert.Single(result.Items);
        Assert.Equal("alice", user.UserName);
        Assert.True(user.IsBanned);
    }

    [Fact]
    public async Task QueryAsync_WithIsBannedFalse_ExcludesActivelyBannedUsers()
    {
        // Arrange
        var alice = User("user-1", "alice", "alice@example.com");
        var bob = User("user-2", "bob", "bob@example.com");
        await SeedUsersAsync(alice, bob);
        _context.UserBans.Add(Ban(alice.Id, DateTime.UtcNow.AddHours(-1)));
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest { IsBanned = false });

        // Assert
        var user = Assert.Single(result.Items);
        Assert.Equal("bob", user.UserName);
        Assert.False(user.IsBanned);
    }

    [Fact]
    public async Task QueryAsync_ExpiredBan_IsNotTreatedAsActive()
    {
        // Arrange
        var alice = User("user-1", "alice", "alice@example.com");
        await SeedUsersAsync(alice);
        _context.UserBans.Add(Ban(alice.Id, DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddHours(-1)));
        await _context.SaveChangesAsync();

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest { IsBanned = true });

        // Assert
        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
    }

    [Fact]
    public async Task QueryAsync_UnsupportedSortField_ThrowsBusinessValidationException()
    {
        // Arrange
        await SeedUsersAsync(User("user-1", "alice", "alice@example.com"));

        // Act
        var ex = await Assert.ThrowsAsync<BusinessValidationException>(() => _service.QueryAsync(
            new UserQueryRequest { SortBy = "Unknown" }));

        // Assert
        Assert.Contains("Unknown", ex.Message);
    }

    [Fact]
    public async Task QueryAsync_PageBeyondResults_ReturnsEmptyItemsWithCorrectTotalCount()
    {
        // Arrange
        await SeedUsersAsync(User("user-1", "alice", "alice@example.com"));

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest { Page = 2, PageSize = 20 });

        // Assert
        Assert.Empty(result.Items);
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task QueryAsync_UserWithMultipleRoles_ReturnsAllRoleNamesInResponse()
    {
        // Arrange
        var admin = Role("role-admin", AppRoles.Admin);
        var moderator = Role("role-mod", AppRoles.Moderator);
        var alice = User("user-1", "alice", "alice@example.com");
        await SeedUsersAsync(alice);
        await SeedRolesAsync(admin, moderator);
        await AssignRoleAsync(alice, admin);
        await AssignRoleAsync(alice, moderator);

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest());

        // Assert
        var user = Assert.Single(result.Items);
        Assert.Equal([AppRoles.Admin, AppRoles.Moderator], user.Roles);
    }

    [Fact]
    public async Task QueryAsync_NoIsDeletedFilter_ExcludesDeletedUsers()
    {
        // Arrange
        var alice = User("user-1", "alice", "alice@example.com");
        var bob = User("user-2", "bob", "bob@example.com");
        bob.DeletedAt = DateTime.UtcNow;
        await SeedUsersAsync(alice, bob);

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest());

        // Assert
        var user = Assert.Single(result.Items);
        Assert.Equal("alice", user.UserName);
    }

    [Fact]
    public async Task QueryAsync_WithIsDeletedTrue_ReturnsOnlyDeletedUsers()
    {
        // Arrange
        var alice = User("user-1", "alice", "alice@example.com");
        var bob = User("user-2", "bob", "bob@example.com");
        bob.DeletedAt = DateTime.UtcNow;
        await SeedUsersAsync(alice, bob);

        // Act
        var result = await _service.QueryAsync(new UserQueryRequest { IsDeleted = true });

        // Assert
        var user = Assert.Single(result.Items);
        Assert.Equal("bob", user.UserName);
        Assert.True(user.IsDeleted);
    }

    [Fact]
    public async Task DeleteAsync_SelfDelete_ThrowsBusinessValidationException()
    {
        // Arrange
        SetActingUser("user-1");

        // Act
        var ex = await Assert.ThrowsAsync<BusinessValidationException>(() => _service.DeleteAsync("user-1"));

        // Assert
        Assert.Contains("own account", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DeleteAsync_UnknownUserId_ThrowsNotFoundException()
    {
        // Arrange
        SetActingUser("admin-1");
        _userManager.FindByIdAsync("missing").Returns((AppUser?)null);

        // Act
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync("missing"));

        // Assert
        Assert.Contains("missing", ex.Message);
    }

    [Fact]
    public async Task DeleteAsync_AlreadyDeleted_ThrowsConflictException()
    {
        // Arrange
        SetActingUser("admin-1");
        var target = User("user-1", "alice", "alice@example.com");
        target.DeletedAt = DateTime.UtcNow;
        _userManager.FindByIdAsync(target.Id).Returns(target);

        // Act
        await Assert.ThrowsAsync<ConflictException>(() => _service.DeleteAsync(target.Id));
    }

    [Fact]
    public async Task DeleteAsync_ValidTarget_ScrubsPiiAndSetsDeletedAt()
    {
        // Arrange
        SetActingUser("admin-1");
        var target = User("user-1", "alice", "alice@example.com");
        target.PhoneNumber = "555-1234";
        _userManager.FindByIdAsync(target.Id).Returns(target);
        _userManager.GetRolesAsync(target).Returns(new List<string>());
        _userManager.RemovePasswordAsync(target).Returns(IdentityResult.Success);
        _userManager.SetUserNameAsync(target, Arg.Any<string>()).Returns(IdentityResult.Success);
        _userManager.SetEmailAsync(target, Arg.Any<string>()).Returns(IdentityResult.Success);
        _userManager.SetLockoutEnabledAsync(target, true).Returns(IdentityResult.Success);
        _userManager.SetLockoutEndDateAsync(target, DateTimeOffset.MaxValue).Returns(IdentityResult.Success);
        _userManager.UpdateAsync(target).Returns(IdentityResult.Success);

        // Act
        await _service.DeleteAsync(target.Id);

        // Assert
        Assert.NotNull(target.DeletedAt);
        Assert.True(target.IsDeleted);
        Assert.Null(target.PhoneNumber);
        await _userManager.Received(1).RemovePasswordAsync(target);
        await _userManager.Received(1).SetLockoutEndDateAsync(target, DateTimeOffset.MaxValue);
    }

    [Fact]
    public async Task DeleteAsync_ValidTarget_RemovesRoleAssignments()
    {
        // Arrange
        SetActingUser("admin-1");
        var target = User("user-1", "alice", "alice@example.com");
        _userManager.FindByIdAsync(target.Id).Returns(target);
        _userManager.GetRolesAsync(target).Returns(new List<string> { AppRoles.Moderator });
        _userManager.RemoveFromRolesAsync(target, Arg.Any<IEnumerable<string>>()).Returns(IdentityResult.Success);
        _userManager.RemovePasswordAsync(target).Returns(IdentityResult.Success);
        _userManager.SetUserNameAsync(target, Arg.Any<string>()).Returns(IdentityResult.Success);
        _userManager.SetEmailAsync(target, Arg.Any<string>()).Returns(IdentityResult.Success);
        _userManager.SetLockoutEnabledAsync(target, true).Returns(IdentityResult.Success);
        _userManager.SetLockoutEndDateAsync(target, DateTimeOffset.MaxValue).Returns(IdentityResult.Success);
        _userManager.UpdateAsync(target).Returns(IdentityResult.Success);

        // Act
        await _service.DeleteAsync(target.Id);

        // Assert
        await _userManager.Received(1).RemoveFromRolesAsync(target,
            Arg.Is<IEnumerable<string>>(roles => roles.Contains(AppRoles.Moderator)));
    }

    [Fact]
    public async Task DeleteAsync_ValidTarget_RevokesActiveRefreshTokens()
    {
        // Arrange
        SetActingUser("admin-1");
        var target = User("user-1", "alice", "alice@example.com");
        _userManager.FindByIdAsync(target.Id).Returns(target);
        _userManager.GetRolesAsync(target).Returns(new List<string>());
        _userManager.RemovePasswordAsync(target).Returns(IdentityResult.Success);
        _userManager.SetUserNameAsync(target, Arg.Any<string>()).Returns(IdentityResult.Success);
        _userManager.SetEmailAsync(target, Arg.Any<string>()).Returns(IdentityResult.Success);
        _userManager.SetLockoutEnabledAsync(target, true).Returns(IdentityResult.Success);
        _userManager.SetLockoutEndDateAsync(target, DateTimeOffset.MaxValue).Returns(IdentityResult.Success);
        _userManager.UpdateAsync(target).Returns(IdentityResult.Success);

        _context.Users.Add(target);
        _context.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            Token = "active-token-hash",
            UserId = target.Id,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(1),
        });
        await _context.SaveChangesAsync();

        // Act
        await _service.DeleteAsync(target.Id);

        // Assert
        var token = await _context.RefreshTokens.SingleAsync(t => t.UserId == target.Id);
        Assert.NotNull(token.RevokedAt);
    }

    private async Task SeedUsersAsync(params AppUser[] users)
    {
        _context.Users.AddRange(users);
        await _context.SaveChangesAsync();
    }

    private async Task SeedRolesAsync(params IdentityRole[] roles)
    {
        _context.Roles.AddRange(roles);
        await _context.SaveChangesAsync();
    }

    private async Task AssignRoleAsync(AppUser user, IdentityRole role)
    {
        _context.UserRoles.Add(new AppUserRole
        {
            UserId = user.Id,
            RoleId = role.Id,
        });
        await _context.SaveChangesAsync();
    }

    private static AppUser User(string id, string userName, string email) => new()
    {
        Id = id,
        UserName = userName,
        Email = email,
        CreatedAt = DateTime.UtcNow,
    };

    private static IdentityRole Role(string id, string name) => new()
    {
        Id = id,
        Name = name,
        NormalizedName = name.ToUpperInvariant(),
    };

    private static UserBan Ban(string userId, DateTime bannedAt, DateTime? bannedUntil = null) => new()
    {
        Id = Guid.NewGuid(),
        UserId = userId,
        BannedAt = bannedAt,
        BannedUntil = bannedUntil,
        Reason = "bad",
    };
}
