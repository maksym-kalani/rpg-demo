using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.GameSystem;
using Unrolld.Business.Services;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Tests.Services;

public sealed class GameSystemServiceTests : IDisposable
{
    private readonly AppDbContext _context;
    private readonly GameSystemService _service;

    public GameSystemServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        _context = new AppDbContext(options);
        _service = new GameSystemService(_context, NullLogger<GameSystemService>.Instance);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _context.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task GetAllAsync_WhenNoData_ReturnsEmptyEnvelope()
    {
        var result = await _service.GetAllAsync(new GameSystemQueryRequest());

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
    }

    [Fact]
    public async Task GetAllAsync_WhenItemsExist_ReturnsAllItemsWithEnvelopeMetadata()
    {
        _context.GameSystems.AddRange(
            new GameSystem { Id = Guid.NewGuid(), Name = "D&D 5e", CreatedAt = DateTime.UtcNow },
            new GameSystem { Id = Guid.NewGuid(), Name = "Pathfinder 2e", CreatedAt = DateTime.UtcNow }
        );
        await _context.SaveChangesAsync();

        var result = await _service.GetAllAsync(new GameSystemQueryRequest());

        Assert.Equal(2, result.Items.Count);
        Assert.Equal(2, result.TotalCount);
        Assert.Equal(1, result.Page);
        Assert.Equal(PagedRequest.DefaultPageSize, result.PageSize);
        Assert.Equal(1, result.TotalPages);
        Assert.False(result.HasNextPage);
        Assert.False(result.HasPreviousPage);
    }

    [Fact]
    public async Task GetAllAsync_OnNameFilter_ReturnsOnlyMatches()
    {
        _context.GameSystems.AddRange(
            new GameSystem { Id = Guid.NewGuid(), Name = "Dungeons & Dragons", CreatedAt = DateTime.UtcNow },
            new GameSystem { Id = Guid.NewGuid(), Name = "Pathfinder 2e", CreatedAt = DateTime.UtcNow }
        );
        await _context.SaveChangesAsync();

        var result = await _service.GetAllAsync(new GameSystemQueryRequest { Name = "dUnGeOn" });

        var item = Assert.Single(result.Items);
        Assert.Equal("Dungeons & Dragons", item.Name);
        Assert.Equal(1, result.TotalCount);
    }

    [Fact]
    public async Task GetByIdAsync_WhenItemExists_ReturnsItem()
    {
        var id = Guid.NewGuid();
        _context.GameSystems.Add(new GameSystem { Id = id, Name = "D&D 5e", CreatedAt = DateTime.UtcNow });
        await _context.SaveChangesAsync();

        var result = await _service.GetByIdAsync(id);

        Assert.NotNull(result);
        Assert.Equal("D&D 5e", result.Name);
    }

    [Fact]
    public async Task GetByIdAsync_WhenItemNotFound_ReturnsNull()
    {
        var result = await _service.GetByIdAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateAsync_WhenCalled_AddsToDbAndSetsIdAndCreatedAt()
    {
        var request = new CreateGameSystemRequest { Name = "Shadowrun", Description = "Cyberpunk RPG" };

        var result = await _service.CreateAsync(request);

        Assert.NotEqual(Guid.Empty, result.Id);
        Assert.NotEqual(default, result.CreatedAt);
        Assert.Equal("Shadowrun", result.Name);
        Assert.Equal("Cyberpunk RPG", result.Description);
        Assert.Single(_context.GameSystems);
    }

    [Fact]
    public async Task UpdateAsync_WhenItemExists_UpdatesFields()
    {
        var id = Guid.NewGuid();
        _context.GameSystems.Add(new GameSystem
        {
            Id = id,
            Name = "Old Name",
            Description = "Old Desc",
            CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        var result = await _service.UpdateAsync(id, new UpdateGameSystemRequest
        {
            Name = "New Name",
            Description = "New Desc",
            CoverImageUrl = "https://example.com/img.png"
        });

        Assert.NotNull(result);
        Assert.Equal("New Name", result.Name);
        Assert.Equal("New Desc", result.Description);
        Assert.Equal("https://example.com/img.png", result.CoverImageUrl);
    }

    [Fact]
    public async Task UpdateAsync_WhenItemNotFound_ReturnsNull()
    {
        var result = await _service.UpdateAsync(Guid.NewGuid(), new UpdateGameSystemRequest { Name = "X" });

        Assert.Null(result);
    }

    [Fact]
    public async Task DeleteAsync_WhenItemExists_ReturnsTrue()
    {
        var id = Guid.NewGuid();
        _context.GameSystems.Add(new GameSystem { Id = id, Name = "D&D", CreatedAt = DateTime.UtcNow });
        await _context.SaveChangesAsync();

        var result = await _service.DeleteAsync(id);

        Assert.True(result);
        Assert.Empty(_context.GameSystems);
    }

    [Fact]
    public async Task DeleteAsync_WhenItemNotFound_ReturnsFalse()
    {
        var result = await _service.DeleteAsync(Guid.NewGuid());

        Assert.False(result);
    }
}
