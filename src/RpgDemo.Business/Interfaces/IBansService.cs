using RpgDemo.Business.Models.Bans;
using RpgDemo.Business.Models.Common;

namespace RpgDemo.Business.Interfaces;

public interface IBansService
{
    Task BanUserAsync(BanUserRequest request, CancellationToken ct = default);
    Task UnbanUserAsync(UnbanUserRequest request, CancellationToken ct = default);
    Task<PagedResponse<UserBanResponse>> QueryAsync(BanQueryRequest request, CancellationToken ct = default);
}
