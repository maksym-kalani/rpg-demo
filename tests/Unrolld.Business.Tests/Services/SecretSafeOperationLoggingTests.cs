using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Unrolld.Business.Configuration;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Interfaces;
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
        if (includeDetails)
        {
            var messages = logger.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log))
                .Select(c => c.GetArguments()[2]!.ToString()).ToArray();
            Assert.Contains($"Created game system {created.Id} with name {name}", messages);
        }
        else
        {
            AssertSafe(logger, name, created.Id.ToString());
        }
    }

    [Theory]
    [InlineData("delete")]
    [InlineData("ban")]
    [InlineData("unban")]
    public async Task AccountOperations_OnUntrustedIdentifier_LogOnlyOperationMetadata(string operation)
    {
        // Arrange
        await using var context = CreateContext();
        using var users = Substitute.For<UserManager<AppUser>>(
            Substitute.For<IUserStore<AppUser>>(), null, null, null, null, null, null, null, null);
        var auth = Substitute.For<IAuthContext>();
        auth.UserId.Returns("actor");
        users.FindByIdAsync("actor").Returns(new AppUser { Id = "actor" });
        const string id = "submitted-secret-canary@example.invalid";
        var userLogger = Substitute.For<ILogger<UsersService>>();
        var banLogger = Substitute.For<ILogger<BansService>>();
        var loggingOptions = Options.Create(new OperationLoggingOptions());
        var userService = new UsersService(context, users, auth, userLogger, loggingOptions);
        var banService = new BansService(users, context, banLogger, auth, loggingOptions);

        // Act
        await Assert.ThrowsAsync<NotFoundException>(() => operation switch
        {
            "delete" => userService.DeleteAsync(id),
            "ban" => banService.BanUserAsync(new BanUserRequest { UserId = id, Reason = id }),
            _ => banService.UnbanUserAsync(new UnbanUserRequest { UserId = id, UnbanReason = id }),
        });

        // Assert
        if (operation == "delete") AssertSafe(userLogger, id);
        else AssertSafe(banLogger, id);
    }

    private static AppDbContext CreateContext() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static void AssertSafe<T>(ILogger<T> logger, params string[] prohibited)
    {
        var entries = logger.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log)).ToArray();
        Assert.NotEmpty(entries);
        foreach (var entry in entries)
        {
            var args = entry.GetArguments();
            Assert.Null(args[3]);
            foreach (var value in prohibited) Assert.DoesNotContain(value, args[2]!.ToString()!);
        }
    }
}
