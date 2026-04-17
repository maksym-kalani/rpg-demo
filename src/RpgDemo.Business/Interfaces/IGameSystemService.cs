using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Interfaces;

public interface IGameSystemService
{
    Task<List<GameSystem>> GetAllAsync(int page = 1, int pageSize = 20, CancellationToken ct = default);
    Task<GameSystem?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<GameSystem> CreateAsync(string name, string? description, string? coverImageUrl, CancellationToken ct = default);
    Task<GameSystem?> UpdateAsync(Guid id, string name, string? description, string? coverImageUrl, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}