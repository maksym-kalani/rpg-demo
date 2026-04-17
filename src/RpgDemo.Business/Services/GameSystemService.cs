using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RpgDemo.Business.Interfaces;
using RpgDemo.Data;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Services;

public class GameSystemService(AppDbContext context, ILogger<GameSystemService> logger) : IGameSystemService
{ 
    public async Task<List<GameSystem>> GetAllAsync(int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        logger.LogDebug("Retrieving game systems page {Page} size {PageSize}", page, pageSize);
        var entities = await context.GameSystems
            .OrderBy(g => g.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        logger.LogDebug("Retrieved {Count} game systems", entities.Count);
        return entities;
    }

    public async Task<GameSystem?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        logger.LogDebug("Retrieving game system {Id}", id);
        var entity = await context.GameSystems.FindAsync([id], ct);
        if (entity is null)
            logger.LogDebug("Game system {Id} not found", id);
        return entity;
    }

    public async Task<GameSystem> CreateAsync(string name, string? description, string? coverImageUrl, CancellationToken ct = default)
    {
        var entity = new GameSystem
        {
            Id = Guid.NewGuid(),
            Name = name,
            Description = description,
            CoverImageUrl = coverImageUrl,
            CreatedAt = DateTime.UtcNow,
        };
        context.GameSystems.Add(entity);
        await context.SaveChangesAsync(ct);
        logger.LogDebug("Created game system {Id} with name {Name}", entity.Id, entity.Name);
        return entity;
    }

    public async Task<GameSystem?> UpdateAsync(Guid id, string name, string? description, string? coverImageUrl, CancellationToken ct = default)
    {
        logger.LogDebug("Updating game system {Id}", id);
        var existing = await context.GameSystems.FindAsync([id], ct);
        if (existing is null)
        {
            logger.LogDebug("Game system {Id} not found for update", id);
            return null;
        }

        existing.Name = name;
        existing.Description = description;
        existing.CoverImageUrl = coverImageUrl;

        await context.SaveChangesAsync(ct);
        logger.LogDebug("Updated game system {Id}", id);
        return existing;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        logger.LogDebug("Deleting game system {Id}", id);
        var existing = await context.GameSystems.FindAsync([id], ct);
        if (existing is null)
        {
            logger.LogDebug("Game system {Id} not found for deletion", id);
            return false;
        }

        context.GameSystems.Remove(existing);
        await context.SaveChangesAsync(ct);
        logger.LogDebug("Deleted game system {Id}", id);
        return true;
    }
}