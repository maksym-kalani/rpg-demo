using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Mappers;
using RpgDemo.Business.Models;
using RpgDemo.Data;

namespace RpgDemo.Business.Services;

public class GameSystemService(AppDbContext context, ILogger<GameSystemService> logger) : IGameSystemService
{
    public async Task<List<GameSystemModel>> GetAllAsync()
    {
        logger.LogDebug("Retrieving all game systems");
        var entities = await context.GameSystems.ToListAsync();
        logger.LogDebug("Retrieved {Count} game systems", entities.Count);
        return entities.Select(e => e.ToApiModel()).ToList();
    }

    public async Task<GameSystemModel?> GetByIdAsync(Guid id)
    {
        logger.LogDebug("Retrieving game system {Id}", id);
        var entity = await context.GameSystems.FindAsync(id);
        if (entity is null)
            logger.LogDebug("Game system {Id} not found", id);
        return entity?.ToApiModel();
    }

    public async Task<GameSystemModel> CreateAsync(GameSystemModel model)
    {
        var entity = model.ToEntity();
        entity.Id = Guid.NewGuid();
        entity.CreatedAt = DateTime.UtcNow;
        context.GameSystems.Add(entity);
        await context.SaveChangesAsync();
        logger.LogDebug("Created game system {Id} with name {Name}", entity.Id, entity.Name);
        return entity.ToApiModel();
    }

    public async Task<GameSystemModel?> UpdateAsync(Guid id, GameSystemModel model)
    {
        logger.LogDebug("Updating game system {Id}", id);
        var existing = await context.GameSystems.FindAsync(id);
        if (existing is null)
        {
            logger.LogDebug("Game system {Id} not found for update", id);
            return null;
        }

        existing.Name = model.Name;
        existing.Description = model.Description;
        existing.CoverImageUrl = model.CoverImageUrl;

        await context.SaveChangesAsync();
        logger.LogDebug("Updated game system {Id}", id);
        return existing.ToApiModel();
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        logger.LogDebug("Deleting game system {Id}", id);
        var existing = await context.GameSystems.FindAsync(id);
        if (existing is null)
        {
            logger.LogDebug("Game system {Id} not found for deletion", id);
            return false;
        }

        context.GameSystems.Remove(existing);
        await context.SaveChangesAsync();
        logger.LogDebug("Deleted game system {Id}", id);
        return true;
    }
}