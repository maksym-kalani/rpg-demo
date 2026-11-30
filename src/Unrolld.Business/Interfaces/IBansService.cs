using Unrolld.Business.Models.Bans;
using Unrolld.Business.Models.Common;

namespace Unrolld.Business.Interfaces;

public interface IBansService
{
    Task BanUserAsync(BanUserRequest request, CancellationToken ct = default);
    Task UnbanUserAsync(UnbanUserRequest request, CancellationToken ct = default);
    Task<PagedResponse<UserBanResponse>> QueryAsync(BanQueryRequest request, CancellationToken ct = default);
}
