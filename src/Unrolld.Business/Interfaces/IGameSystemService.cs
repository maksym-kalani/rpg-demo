using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.GameSystem;

namespace Unrolld.Business.Interfaces;

public interface IGameSystemService
{
    Task<PagedResponse<GameSystemResponse>> GetAllAsync(GameSystemQueryRequest request, CancellationToken ct = default);
    Task<GameSystemResponse?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<GameSystemResponse> CreateAsync(CreateGameSystemRequest request, CancellationToken ct = default);
    Task<GameSystemResponse?> UpdateAsync(Guid id, UpdateGameSystemRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
}