using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using RpgDemo.Business.Models.GameSystem;
using RpgDemo.Business.Services;
using RpgDemo.Data;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Tests.Services;

public class GameSystemServiceTests : IDisposable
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

    public void Dispose()
    {
        _context.Dispose();
    }

    [Fact]
    public async Task GetAllAsync_WhenNoData_ReturnsEmptyList()
    {
        var result = await _service.GetAllAsync();

        Assert.Empty(result);
    }

    [Fact]
    public async Task GetAllAsync_WhenItemsExist_ReturnsAllItems()
    {
        _context.GameSystems.AddRange(
            new GameSystem { Id = Guid.NewGuid(), Name = "D&D 5e", CreatedAt = DateTime.UtcNow },
            new GameSystem { Id = Guid.NewGuid(), Name = "Pathfinder 2e", CreatedAt = DateTime.UtcNow }
        );
        await _context.SaveChangesAsync();

        var result = await _service.GetAllAsync();

        Assert.Equal(2, result.Count);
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
            Id = id, Name = "Old Name", Description = "Old Desc", CreatedAt = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        var result = await _service.UpdateAsync(id, new UpdateGameSystemRequest
        {
            Name = "New Name", Description = "New Desc", CoverImageUrl = "https://example.com/img.png"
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