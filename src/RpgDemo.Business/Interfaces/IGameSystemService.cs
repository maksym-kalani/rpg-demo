using RpgDemo.Business.Models.GameSystem;

namespace RpgDemo.Business.Interfaces;

public interface IGameSystemService
{
    Task<List<GameSystemResponse>> GetAllAsync(int page = 1, int pageSize = 20, CancellationToken ct = default);
    Task<GameSystemResponse?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<GameSystemResponse> CreateAsync(CreateGameSystemRequest request, CancellationToken ct = default);
    Task<GameSystemResponse?> UpdateAsync(Guid id, UpdateGameSystemRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}