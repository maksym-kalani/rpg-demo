using System.Data.Common;
using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.GameSystem;
using Unrolld.Business.Models.Users;
using Unrolld.Business.Services;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Tests.Services;

public sealed class SearchQueryTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static readonly string[] Values =
    [
        "MiXeD", "100%", "100X", "a_b", "acb", @"a\b", "ab", @"%_\", "[x]^", "O'Brien",
        " space ", "space", "CAFÉ", "CAFE\u0301", "Σ", "ς", "STRASSE", "Straße",
        "I", "İ", "ı", "i", "K", "ﬁ",
    ];

    public static TheoryData<string?, string, int[]> SearchCases => new()
    {
        { "iXe", "en-US", [0] },
        { "%", "en-US", [1, 7] },
        { "_", "en-US", [3, 7] },
        { @"\", "en-US", [5, 7] },
        { @"%_\", "en-US", [7] },
        { "[x]^", "en-US", [8] },
        { "O'BRIEN", "en-US", [9] },
        { " space ", "en-US", [10] },
        { " SPACE", "en-US", [10] },
        { "SPACE ", "en-US", [10] },
        { "CAFÉ", "en-US", [12] },
        { "CAFE\u0301", "en-US", [13] },
        { "σ", "en-US", [14] },
        { "ς", "en-US", [15] },
        { "SS", "en-US", [16] },
        { "ß", "en-US", [17] },
        { "I", "en-US", [0, 9, 18, 19, 21] },
        { "I", "tr-TR", [20] },
        { "İ", "tr-TR", [0, 9, 18, 19, 21] },
        { "k", "en-US", [22] },
        { "fi", "en-US", [] },
        { "ﬁ", "en-US", [23] },
        { null, "en-US", Enumerable.Range(0, Values.Length).ToArray() },
        { "", "en-US", Enumerable.Range(0, Values.Length).ToArray() },
        { " \t\r\n", "en-US", Enumerable.Range(0, Values.Length).ToArray() },
    };

    [Theory]
    [MemberData(nameof(SearchCases))]
    public async Task GetAllAsync_OnLiteralSearch_PreservesMatches(string? search, string culture, int[] expected)
    {
        // Arrange
        var previousCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            await using var context = fixture.CreateContext();
            await using var transaction = await context.Database.BeginTransactionAsync();
            context.GameSystems.AddRange(Values.Select(value => new GameSystem { Name = value }));
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();
            var service = new GameSystemService(context, NullLogger<GameSystemService>.Instance);

            // Act
            var result = await service.GetAllAsync(new GameSystemQueryRequest { Name = search, PageSize = 100 });

            // Assert
            Assert.Equal(expected.Length, result.TotalCount);
            Assert.Equal(expected.Select(i => Values[i]).Order(StringComparer.Ordinal),
                result.Items.Select(item => item.Name).Order(StringComparer.Ordinal));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Theory]
    [MemberData(nameof(SearchCases))]
    public async Task QueryAsync_OnLiteralSearch_PreservesMatchesAndNulls(string? search, string culture, int[] expected)
    {
        // Arrange
        var previousCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            await using var context = fixture.CreateContext();
            await using var transaction = await context.Database.BeginTransactionAsync();
            context.Users.AddRange(Values.SelectMany((value, i) => new[]
            {
                new AppUser { Id = $"name-{i}", UserName = value, Email = null },
                new AppUser { Id = $"email-{i}", UserName = null, Email = value },
            }));
            context.Users.AddRange(new AppUser { Id = "null" }, new AppUser { Id = "empty", UserName = "", Email = "" });
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();
            var service = CreateUsersService(context);
            var expectedIds = expected.SelectMany(i => new[] { $"name-{i}", $"email-{i}" }).ToList();
            if (string.IsNullOrWhiteSpace(search))
                expectedIds.AddRange(["null", "empty"]);

            // Act
            var result = await service.QueryAsync(new UserQueryRequest { Search = search, PageSize = 100 });

            // Assert
            Assert.Equal(expectedIds.Count, result.TotalCount);
            Assert.Equal(expectedIds.Order(StringComparer.Ordinal), result.Items.Select(item => item.Id).Order(StringComparer.Ordinal));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public async Task GetAllAsync_OnNameFilter_ReturnsOnlyMatches()
    {
        // Arrange
        await using var context = fixture.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        context.GameSystems.AddRange(
            new GameSystem { Id = Guid.NewGuid(), Name = "Dungeons & Dragons", CreatedAt = DateTime.UtcNow },
            new GameSystem { Id = Guid.NewGuid(), Name = "Pathfinder 2e", CreatedAt = DateTime.UtcNow });
        await context.SaveChangesAsync();
        var service = new GameSystemService(context, NullLogger<GameSystemService>.Instance);

        // Act
        var result = await service.GetAllAsync(new GameSystemQueryRequest { Name = "dUnGeOn" });

        // Assert
        var item = Assert.Single(result.Items);
        Assert.Equal("Dungeons & Dragons", item.Name);
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task QueryAsync_WithSearch_MatchesUserNameOrEmailSubstring()
    {
        // Arrange
        await using var context = fixture.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        context.Users.AddRange(
            new AppUser { Id = "user-1", UserName = "alice", Email = "alice@example.com" },
            new AppUser { Id = "user-2", UserName = "bob", Email = "player@example.com" },
            new AppUser { Id = "user-3", UserName = "charlie", Email = "charlie@example.com" });
        await context.SaveChangesAsync();
        var service = CreateUsersService(context);

        // Act
        var result = await service.QueryAsync(new UserQueryRequest { Search = "player" });

        // Assert
        var user = Assert.Single(result.Items);
        Assert.Equal("bob", user.UserName);
    }

    [Fact]
    public async Task QueryAsync_WithSearchDifferentCasing_MatchesRegardlessOfCase()
    {
        // Arrange
        await using var context = fixture.CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        context.Users.AddRange(
            new AppUser { Id = "user-1", UserName = "alice", Email = "alice@example.com" },
            new AppUser { Id = "user-2", UserName = "bob", Email = "bob@example.com" });
        await context.SaveChangesAsync();
        var service = CreateUsersService(context);

        // Act
        var result = await service.QueryAsync(new UserQueryRequest { Search = "ALICE" });

        // Assert
        var user = Assert.Single(result.Items);
        Assert.Equal("alice", user.UserName);
    }

    [Fact]
    public async Task Queries_OnSearch_ExecuteParameterizedServerFilters()
    {
        // Arrange
        var interceptor = new QueryCapture();
        await using var context = fixture.CreateContext(interceptor);
        var games = new GameSystemService(context, NullLogger<GameSystemService>.Instance);
        var users = CreateUsersService(context);

        // Act
        await games.GetAllAsync(new GameSystemQueryRequest { Name = @"O'Brien%_\" });
        await users.QueryAsync(new UserQueryRequest { Search = @"O'Brien%_\" });

        // Assert
        var filtered = interceptor.Commands.Where(command => command.Sql.Contains("WHERE", StringComparison.Ordinal)
            && (command.Sql.Contains("\"Name\"", StringComparison.Ordinal)
                || command.Sql.Contains("\"UserName\"", StringComparison.Ordinal))).ToList();
        Assert.Equal(4, filtered.Count);
        Assert.Equal(2, filtered.Count(command => command.Sql.Contains("count(*)", StringComparison.Ordinal)));
        Assert.Equal(2, filtered.Count(command => command.Sql.Contains("LIMIT", StringComparison.Ordinal)));
        Assert.All(filtered, command =>
        {
            Assert.DoesNotContain("O'Brien", command.Sql, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(@"%o'brien\%\_\\%", command.Parameters);
            Assert.Contains("ILIKE", command.Sql, StringComparison.Ordinal);
            Assert.Contains("ESCAPE", command.Sql, StringComparison.Ordinal);
        });
    }

    private static UsersService CreateUsersService(AppDbContext context)
    {
        var manager = Substitute.For<UserManager<AppUser>>(
            Substitute.For<IUserStore<AppUser>>(), null, null, null, null, null, null, null, null);
        return new UsersService(context, manager, Substitute.For<IAuthContext>(), NullLogger<UsersService>.Instance);
    }

    private sealed class QueryCapture : DbCommandInterceptor
    {
        public List<(string Sql, object?[] Parameters)> Commands { get; } = [];

        /// <inheritdoc />
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add((command.CommandText, command.Parameters.Cast<DbParameter>().Select(p => p.Value).ToArray()));
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
