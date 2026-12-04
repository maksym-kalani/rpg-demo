using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Unrolld.Business.Models.Auth;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.Api.Tests.Infrastructure;

public class PostgresHttpFixtureTests
{
    [Fact]
    public async Task StartAsync_OnFreshCluster_UsesIsolatedMigratedPostgres()
    {
        // Arrange
        string directory;

        // Act and Assert
        await using (var fixture = await PostgresHttpFixture.StartAsync())
        {
            directory = fixture.DirectoryPath;
            await using var scope = fixture.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", db.Database.ProviderName);
            Assert.Empty(await db.Database.GetPendingMigrationsAsync());
            Assert.Empty(await db.GameSystems.ToListAsync());
            await db.Database.OpenConnectionAsync();
            Assert.StartsWith("16.", db.Database.GetDbConnection().ServerVersion);
            Assert.True(db.Database.GetConnectionString()!.Contains(directory, StringComparison.Ordinal));
        }
        Assert.False(Directory.Exists(directory));
    }

    [Fact]
    public async Task SendAsync_OnRegistrationAndLogin_UsesPersistedIdentityAndBearer()
    {
        // Arrange
        await using var fixture = await PostgresHttpFixture.StartAsync();

        // Act and Assert
        using var registered = await fixture.Client.PostAsJsonAsync("/api/auth/register", new
        {
            UserName = "registered",
            Email = "registered@example.invalid",
            Password = "Testing123!"
        });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var registration = await registered.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(registration);
        Assert.True(!string.IsNullOrEmpty(registration.RefreshToken));
        using var login = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { UserName = "registered", Password = "Testing123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var credentials = await login.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(credentials);
        fixture.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credentials.AccessToken);
        using var protectedResult = await fixture.Client.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.OK, protectedResult.StatusCode);
        using var businessFailure = await fixture.Client.GetAsync("/api/users?SortBy=unsupported");
        Assert.Equal(HttpStatusCode.BadRequest, businessFailure.StatusCode);
        var problem = await businessFailure.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.True(!string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
        await using var scope = fixture.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await users.FindByNameAsync("REGISTERED");
        Assert.NotNull(user);
        Assert.True(await users.CheckPasswordAsync(user, "Testing123!"));
        Assert.True(await users.IsInRoleAsync(user, "User"));
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hashes = await db.RefreshTokens.Where(t => t.UserId == user.Id).Select(t => t.Token).ToListAsync();
        Assert.Equal(2, hashes.Count);
        Assert.All(hashes, hash => Assert.Equal(64, hash.Length));
        Assert.True(hashes.All(hash => hash != registration.RefreshToken && hash != credentials.RefreshToken));
    }

    [Theory]
    [InlineData(null, 403, 403)]
    [InlineData("User", 200, 403)]
    [InlineData("Moderator", 200, 200)]
    [InlineData("Admin", 200, 200)]
    public async Task SendAsync_OnPersistedRoles_ExecutesProductionPolicies(string? role, int directoryStatus, int bansStatus)
    {
        // Arrange
        await using var fixture = await PostgresHttpFixture.StartAsync();
        await SeedUserAsync(fixture, role);

        // Act and Assert
        using var anonymous = await fixture.Client.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        fixture.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid");
        using var invalid = await fixture.Client.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        fixture.Client.DefaultRequestHeaders.Authorization = null;
        using var login = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { UserName = "fixture-user", Password = "Testing123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var credentials = await login.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(credentials);
        fixture.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credentials.AccessToken);
        using var directory = await fixture.Client.GetAsync("/api/users");
        using var bans = await fixture.Client.GetAsync("/api/bans");
        using var admin = await fixture.Client.PostAsJsonAsync("/api/admin/assign-role", new { });
        Assert.Equal(directoryStatus, (int)directory.StatusCode);
        Assert.Equal(bansStatus, (int)bans.StatusCode);
        Assert.Equal(role == "Admin" ? HttpStatusCode.BadRequest : HttpStatusCode.Forbidden, admin.StatusCode);
    }

    [Fact]
    public async Task SendAsync_OnInvalidInputAndThrottle_ExecutesBindingValidationAndLimiter()
    {
        // Arrange
        await using var fixture = await PostgresHttpFixture.StartAsync();

        // Act and Assert
        using var missing = await fixture.Client.PostAsJsonAsync("/api/auth/register", new { });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        using var malformed = await fixture.Client.PostAsync("/api/auth/register", new StringContent("{", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
        for (var i = 2; i < 10; i++)
        {
            using var accepted = await fixture.Client.PostAsJsonAsync("/api/auth/forgot-password", new { Email = "absent@example.invalid" });
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        }
        using var rejected = await fixture.Client.PostAsJsonAsync("/api/auth/forgot-password", new { Email = "absent@example.invalid" });
        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Empty(fixture.Notifications.Messages);
    }

    [Fact]
    public async Task RestartAsync_OnIssuedResetToken_PreservesDatabaseSigningAndProtectionKeys()
    {
        // Arrange
        await using var fixture = await PostgresHttpFixture.StartAsync();
        await SeedUserAsync(fixture, "User");
        using var login = await fixture.Client.PostAsJsonAsync("/api/auth/login", new { UserName = "fixture-user", Password = "Testing123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var credentials = await login.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(credentials);
        using var forgot = await fixture.Client.PostAsJsonAsync("/api/auth/forgot-password", new { Email = "fixture@example.invalid" });
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);
        Assert.True(fixture.Notifications.Messages.TryDequeue(out var notification));
        Assert.True(!string.IsNullOrEmpty(notification.Token));

        // Act
        await fixture.RestartAsync();

        // Assert
        fixture.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", credentials.AccessToken);
        using var persistedBearer = await fixture.Client.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.OK, persistedBearer.StatusCode);
        await using var scope = fixture.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = await manager.FindByNameAsync("fixture-user");
        Assert.NotNull(user);
        Assert.True(await manager.VerifyUserTokenAsync(user, manager.Options.Tokens.PasswordResetTokenProvider, "ResetPassword", notification.Token));
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(fixture.DirectoryPath, "keys"), "*.xml"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CommitAsync_OnInjectedCommitFault_ProvesDurabilityBoundary(bool before)
    {
        // Arrange
        await using var fixture = await PostgresHttpFixture.StartAsync();
        var id = Guid.NewGuid();
        fixture.CommitFaults.FailBeforeCommit = before;
        fixture.CommitFaults.FailAfterCommit = !before;

        // Act and Assert
        await using (var scope = fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync();
            db.GameSystems.Add(new GameSystem { Id = id, Name = "commit fixture", CreatedAt = fixture.Clock.GetUtcNow().UtcDateTime });
            await db.SaveChangesAsync();
            var error = await Record.ExceptionAsync(() => transaction.CommitAsync());
            var injected = Assert.IsType<InvalidOperationException>(error);
            Assert.Equal(before ? "Injected pre-commit failure" : "Injected post-commit failure", injected.Message);
        }
        fixture.CommitFaults.FailBeforeCommit = false;
        fixture.CommitFaults.FailAfterCommit = false;
        await using var verification = fixture.CreateScope();
        var persisted = await verification.ServiceProvider.GetRequiredService<AppDbContext>().GameSystems.AnyAsync(g => g.Id == id);
        Assert.Equal(!before, persisted);
        await fixture.RestartAsync();
        using var response = await fixture.Client.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SaveChangesAsync_OnUniqueConstraint_RollsBackRelationalWrite()
    {
        // Arrange
        await using var fixture = await PostgresHttpFixture.StartAsync();

        // Act and Assert
        await using (var scope = fixture.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.AddRange(new AppUser { UserName = "first", NormalizedUserName = "SAME" }, new AppUser { UserName = "second", NormalizedUserName = "SAME" });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        await using var verification = fixture.CreateScope();
        Assert.False(await verification.ServiceProvider.GetRequiredService<AppDbContext>().Users.AnyAsync(u => u.NormalizedUserName == "SAME"));
    }

    [Fact]
    public async Task SaveChangesAsync_OnBarrierControlledRace_UsesIndependentConnectionsAndClock()
    {
        // Arrange
        await using var fixture = await PostgresHttpFixture.StartAsync();
        await SeedUserAsync(fixture, "User");
        var barrier = new OperationBarrier();

        // Act
        var loser = AttemptStaleWriteAsync();
        try
        {
            await barrier.WaitForArrivalAsync();
            await using var scope = fixture.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(u => u.UserName == "fixture-user");
            fixture.Clock.Advance(TimeSpan.FromMinutes(1));
            user.CreatedAt = fixture.Clock.GetUtcNow().UtcDateTime;
            user.ConcurrencyStamp = Guid.NewGuid().ToString();
            await db.SaveChangesAsync();
        }
        finally
        {
            barrier.Release();
        }
        await loser;

        // Assert
        await using var verification = fixture.CreateScope();
        var persisted = await verification.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(u => u.UserName == "fixture-user");
        Assert.Equal(fixture.Clock.GetUtcNow().UtcDateTime, persisted.CreatedAt);

        async Task AttemptStaleWriteAsync()
        {
            await using var scope = fixture.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.SingleAsync(u => u.UserName == "fixture-user");
            await barrier.ArriveAndWaitAsync();
            user.CreatedAt = fixture.Clock.GetUtcNow().UtcDateTime.AddDays(1);
            user.ConcurrencyStamp = Guid.NewGuid().ToString();
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());
        }
    }

    private static async Task SeedUserAsync(PostgresHttpFixture fixture, string? role)
    {
        await using var scope = fixture.CreateScope();
        var manager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var user = new AppUser { UserName = "fixture-user", Email = "fixture@example.invalid", CreatedAt = fixture.Clock.GetUtcNow().UtcDateTime };
        Assert.True((await manager.CreateAsync(user, "Testing123!")).Succeeded);
        if (role is not null)
            Assert.True((await manager.AddToRoleAsync(user, role)).Succeeded);
    }
}
