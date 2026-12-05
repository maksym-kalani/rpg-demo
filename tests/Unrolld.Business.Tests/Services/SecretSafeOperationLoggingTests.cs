using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Unrolld.Business.Configuration;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.Auth;
using Unrolld.Business.Models.Bans;
using Unrolld.Business.Models.GameSystem;
using Unrolld.Business.Services;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Tests.Services;

public class SecretSafeOperationLoggingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CatalogOperations_OnSubmittedValues_UseConfiguredLoggingDetails(bool includeDetails)
    {
        // Arrange
        await using var context = CreateContext();
        var logger = Substitute.For<ILogger<GameSystemService>>();
        var service = new GameSystemService(context, logger,
            Options.Create(new OperationLoggingOptions { IncludeDetails = includeDetails }));
        const string name = "catalog-secret-canary@example.invalid";

        // Act
        var created = await service.CreateAsync(new CreateGameSystemRequest { Name = name });
        await service.GetByIdAsync(created.Id);
        await service.UpdateAsync(created.Id, new UpdateGameSystemRequest { Name = name });
        await service.DeleteAsync(created.Id);
        await service.GetByIdAsync(created.Id);
        await service.UpdateAsync(created.Id, new UpdateGameSystemRequest { Name = name });
        await service.DeleteAsync(created.Id);

        // Assert
        var messages = GetLogMessages(logger);
        Assert.Contains($"Created game system {created.Id} with name {(includeDetails ? name : "[REDACTED]")}", messages);
        if (!includeDetails)
            Assert.All(messages, message => Assert.DoesNotContain(name, message));
    }

    [Theory]
    [InlineData("delete", false)]
    [InlineData("ban", false)]
    [InlineData("unban", false)]
    [InlineData("delete", true)]
    [InlineData("ban", true)]
    [InlineData("unban", true)]
    public async Task AccountOperations_OnSubmittedIdentifier_LogOnlyStoredUserId(string operation, bool accountExists)
    {
        // Arrange
        await using var context = CreateContext();
        using var users = Substitute.For<UserManager<AppUser>>(
            Substitute.For<IUserStore<AppUser>>(), null, null, null, null, null, null, null, null);
        var auth = Substitute.For<IAuthContext>();
        var actor = new AppUser { Id = "actor" };
        auth.UserId.Returns(actor.Id);
        users.FindByIdAsync(actor.Id).Returns(actor);
        const string id = "submitted-secret-canary@example.invalid";
        var target = new AppUser { Id = "stored-user-id", DeletedAt = DateTime.UtcNow };
        if (accountExists)
        {
            users.FindByIdAsync(id).Returns(target);
            users.GetRolesAsync(actor).Returns(new List<string> { AppRoles.User });
            users.GetRolesAsync(target).Returns(new List<string> { AppRoles.User });
        }

        var userLogger = Substitute.For<ILogger<UsersService>>();
        var banLogger = Substitute.For<ILogger<BansService>>();
        var userService = new UsersService(context, users, auth, userLogger);
        var banService = new BansService(users, context, banLogger, auth);
        var expectedError = (accountExists, operation) switch
        {
            (false, _) => typeof(NotFoundException),
            (true, "delete") => typeof(ConflictException),
            _ => typeof(AuthorizationException),
        };

        // Act
        await Assert.ThrowsAsync(expectedError, () => operation switch
        {
            "delete" => userService.DeleteAsync(id),
            "ban" => banService.BanUserAsync(new BanUserRequest { UserId = id, Reason = id }),
            _ => banService.UnbanUserAsync(new UnbanUserRequest { UserId = id, UnbanReason = id }),
        });

        // Assert
        var message = Assert.Single(GetLogMessages(operation == "delete" ? userLogger : banLogger));
        Assert.DoesNotContain(id, message);
        if (accountExists) Assert.Contains(target.Id, message);
        else Assert.DoesNotContain(target.Id, message);
    }

    private static AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static string[] GetLogMessages(ILogger logger) => logger.ReceivedCalls()
        .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
        .Select(call =>
        {
            var args = call.GetArguments();
            Assert.Null(args[3]);
            return args[2]!.ToString()!;
        })
        .ToArray();
}
