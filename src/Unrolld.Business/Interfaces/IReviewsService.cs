using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.Reviews;

namespace Unrolld.Business.Interfaces;

public interface IReviewsService
{
    Task<GameSystemReviewResponse> UpsertAsync(UpsertGameSystemReviewRequest request, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<PagedResponse<GameSystemReviewResponse>> QueryAsync(GameSystemReviewQueryRequest request, CancellationToken ct = default);
    Task<List<GameSystemRatingSummaryResponse>> GetSummariesAsync(IReadOnlyCollection<Guid> gameSystemIds, CancellationToken ct = default);
}
