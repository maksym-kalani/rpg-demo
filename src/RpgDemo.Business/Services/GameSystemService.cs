using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Mappers;
using RpgDemo.Business.Models.GameSystem;
using RpgDemo.Data;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Services;

public class GameSystemService(AppDbContext context, ILogger<GameSystemService> logger) : IGameSystemService
{
    public async Task<List<GameSystemResponse>> GetAllAsync(int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        logger.LogDebug("Retrieving game systems page {Page} size {PageSize}", page, pageSize);
        var entities = await context.GameSystems
            .OrderBy(g => g.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);
        logger.LogDebug("Retrieved {Count} game systems", entities.Count);
        return entities.Select(e => e.ToResponse()).ToList();
    }

    public async Task<GameSystemResponse?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        logger.LogDebug("Retrieving game system {Id}", id);
        var entity = await context.GameSystems.FindAsync([id], ct);
        if (entity is null)
            logger.LogDebug("Game system {Id} not found", id);
        return entity?.ToResponse();
    }

    public async Task<GameSystemResponse> CreateAsync(CreateGameSystemRequest request, CancellationToken ct = default)
    {
        var entity = new GameSystem
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Description = request.Description,
            CoverImageUrl = request.CoverImageUrl,
            CreatedAt = DateTime.UtcNow,
        };
        context.GameSystems.Add(entity);
        await context.SaveChangesAsync(ct);
        logger.LogDebug("Created game system {Id} with name {Name}", entity.Id, entity.Name);
        return entity.ToResponse();
    }

    public async Task<GameSystemResponse?> UpdateAsync(Guid id, UpdateGameSystemRequest request, CancellationToken ct = default)
    {
        logger.LogDebug("Updating game system {Id}", id);
        var existing = await context.GameSystems.FindAsync([id], ct);
        if (existing is null)
        {
            logger.LogDebug("Game system {Id} not found for update", id);
            return null;
        }

        existing.Name = request.Name;
        existing.Description = request.Description;
        existing.CoverImageUrl = request.CoverImageUrl;

        await context.SaveChangesAsync(ct);
        logger.LogDebug("Updated game system {Id}", id);
        return existing.ToResponse();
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