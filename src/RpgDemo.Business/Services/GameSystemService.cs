using Microsoft.EntityFrameworkCore;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Mappers;
using RpgDemo.Business.Models;
using RpgDemo.Data;

namespace RpgDemo.Business.Services;

public class GameSystemService(AppDbContext context) : IGameSystemService
{
    public async Task<List<GameSystemModel>> GetAllAsync()
    {
        var entities = await context.GameSystems.ToListAsync();
        return entities.Select(e => e.ToApiModel()).ToList();
    }

    public async Task<GameSystemModel?> GetByIdAsync(Guid id)
    {
        var entity = await context.GameSystems.FindAsync(id);
        return entity?.ToApiModel();
    }

    public async Task<GameSystemModel> CreateAsync(GameSystemModel model)
    {
        var entity = model.ToEntity();
        entity.Id = Guid.NewGuid();
        entity.CreatedAt = DateTime.UtcNow;
        context.GameSystems.Add(entity);
        await context.SaveChangesAsync();
        return entity.ToApiModel();
    }

    public async Task<GameSystemModel?> UpdateAsync(Guid id, GameSystemModel model)
    {
        var existing = await context.GameSystems.FindAsync(id);
        if (existing is null) return null;

        existing.Name = model.Name;
        existing.Description = model.Description;
        existing.CoverImageUrl = model.CoverImageUrl;

        await context.SaveChangesAsync();
        return existing.ToApiModel();
    }

    public async Task<bool> DeleteAsync(Guid id)
    {
        var existing = await context.GameSystems.FindAsync(id);
        if (existing is null) return false;

        context.GameSystems.Remove(existing);
        await context.SaveChangesAsync();
        return true;
    }
}