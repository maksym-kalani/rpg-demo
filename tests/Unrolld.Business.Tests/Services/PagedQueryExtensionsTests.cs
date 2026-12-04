using Microsoft.EntityFrameworkCore;
using Unrolld.Business.Constants;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Models.Common;
using Unrolld.Business.Services;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Tests.Services;

public sealed class PagedQueryExtensionsTests : IDisposable
{
    private static readonly string[] MiddleNames = ["D", "E", "F"];
    private static readonly string[] DescendingNames = ["C", "B", "A"];
    private static readonly string[] CreationOrderNames = ["Z-older", "A-newer"];

    private static readonly SortMap<GameSystem> NameAscSortMap =
        new SortMap<GameSystem>(nameof(GameSystem.Name), SortDirection.Asc, g => g.Id)
            .Add(nameof(GameSystem.Name), g => g.Name)
            .Add(nameof(GameSystem.CreatedAt), g => g.CreatedAt);

    private readonly AppDbContext _context;

    public PagedQueryExtensionsTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new AppDbContext(options);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _context.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task ToPagedResponseAsync_OnSecondPage_ReturnsCorrectSliceAndMetadata()
    {
        // Arrange
        await SeedNamesAsync("A", "B", "C", "D", "E", "F", "G");
        var request = new PagedRequest { Page = 2, PageSize = 3 };

        // Act
        var result = await _context.GameSystems
            .ToPagedResponseAsync(request, NameAscSortMap, g => g.Name, CancellationToken.None);

        // Assert
        Assert.Equal(MiddleNames, result.Items);
        Assert.Equal(2, result.Page);
        Assert.Equal(3, result.PageSize);
        Assert.Equal(7, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
        Assert.True(result.HasNextPage);
        Assert.True(result.HasPreviousPage);
    }

    [Fact]
    public async Task ToPagedResponseAsync_OnPageBeyondLast_ReturnsEmptyItemsWithTotalCount()
    {
        // Arrange
        await SeedNamesAsync("A", "B", "C");
        var request = new PagedRequest { Page = 5, PageSize = 3 };

        // Act
        var result = await _context.GameSystems
            .ToPagedResponseAsync(request, NameAscSortMap, g => g.Name, CancellationToken.None);

        // Assert
        Assert.Empty(result.Items);
        Assert.Equal(3, result.TotalCount);
        Assert.Equal(1, result.TotalPages);
        Assert.False(result.HasNextPage);
    }

    [Fact]
    public async Task ToPagedResponseAsync_OnNoSortBy_UsesDefaultFieldAndDirection()
    {
        // Arrange — map defaults to name desc while the request keeps SortDirection.Asc
        await SeedNamesAsync("B", "A", "C");
        var nameDescSortMap = new SortMap<GameSystem>(nameof(GameSystem.Name), SortDirection.Desc, g => g.Id)
            .Add(nameof(GameSystem.Name), g => g.Name);
        var request = new PagedRequest();

        // Act
        var result = await _context.GameSystems
            .ToPagedResponseAsync(request, nameDescSortMap, g => g.Name, CancellationToken.None);

        // Assert
        Assert.Equal(DescendingNames, result.Items);
    }

    [Fact]
    public async Task ToPagedResponseAsync_OnSortByWithDesc_OrdersDescending()
    {
        // Arrange
        await SeedNamesAsync("B", "A", "C");
        var request = new PagedRequest { SortBy = "name", SortDirection = SortDirection.Desc };

        // Act
        var result = await _context.GameSystems
            .ToPagedResponseAsync(request, NameAscSortMap, g => g.Name, CancellationToken.None);

        // Assert
        Assert.Equal(DescendingNames, result.Items);
    }

    [Fact]
    public async Task ToPagedResponseAsync_OnSortByDifferentCasing_Matches()
    {
        // Arrange — creation order differs from name order so the sort field is observable
        _context.GameSystems.AddRange(
            new GameSystem { Id = Guid.NewGuid(), Name = "Z-older", CreatedAt = DateTime.UtcNow.AddDays(-2) },
            new GameSystem { Id = Guid.NewGuid(), Name = "A-newer", CreatedAt = DateTime.UtcNow.AddDays(-1) });
        await _context.SaveChangesAsync();
        var request = new PagedRequest { SortBy = "CREATEDAT" };

        // Act
        var result = await _context.GameSystems
            .ToPagedResponseAsync(request, NameAscSortMap, g => g.Name, CancellationToken.None);

        // Assert
        Assert.Equal(CreationOrderNames, result.Items);
    }

    [Fact]
    public async Task ToPagedResponseAsync_OnPageOffsetOverflow_ThrowsBusinessValidationException()
    {
        // Arrange
        await SeedNamesAsync("A");
        var request = new PagedRequest { Page = int.MaxValue, PageSize = 2 };

        // Act
        var ex = await Assert.ThrowsAsync<BusinessValidationException>(() => _context.GameSystems
            .ToPagedResponseAsync(request, NameAscSortMap, g => g.Name, CancellationToken.None));

        // Assert
        Assert.Equal(StringConstants.PageTooLarge, ex.Message);
    }

    [Fact]
    public async Task ToPagedResponseAsync_OnUnknownSortBy_ThrowsBusinessValidationException()
    {
        // Arrange
        var request = new PagedRequest { SortBy = "nope" };

        // Act
        var ex = await Assert.ThrowsAsync<BusinessValidationException>(() => _context.GameSystems
            .ToPagedResponseAsync(request, NameAscSortMap, g => g.Name, CancellationToken.None));

        // Assert
        Assert.Contains("nope", ex.Message);
        Assert.Contains(nameof(GameSystem.Name), ex.Message);
        Assert.Contains(nameof(GameSystem.CreatedAt), ex.Message);
    }

    [Fact]
    public async Task ToPagedResponseAsync_OnEqualSortKeys_OrdersDeterministicallyById()
    {
        // Arrange — identical CreatedAt on every row so only the Id tie-breaker orders them
        var createdAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        _context.GameSystems.AddRange(Enumerable.Range(1, 4).Select(i => new GameSystem
        {
            Id = Guid.NewGuid(),
            Name = $"System {i}",
            CreatedAt = createdAt,
        }));
        await _context.SaveChangesAsync();

        // Act
        var page1 = await _context.GameSystems.ToPagedResponseAsync(
            new PagedRequest { Page = 1, PageSize = 2, SortBy = "createdAt" },
            NameAscSortMap, g => g.Id, CancellationToken.None);
        var page2 = await _context.GameSystems.ToPagedResponseAsync(
            new PagedRequest { Page = 2, PageSize = 2, SortBy = "createdAt" },
            NameAscSortMap, g => g.Id, CancellationToken.None);

        // Assert — both pages together cover all rows exactly once
        var ids = page1.Items.Concat(page2.Items).ToList();
        Assert.Equal(4, ids.Count);
        Assert.Equal(4, ids.Distinct().Count());
    }

    private async Task SeedNamesAsync(params string[] names)
    {
        _context.GameSystems.AddRange(names.Select(name => new GameSystem
        {
            Id = Guid.NewGuid(),
            Name = name,
            CreatedAt = DateTime.UtcNow,
        }));
        await _context.SaveChangesAsync();
    }
}
