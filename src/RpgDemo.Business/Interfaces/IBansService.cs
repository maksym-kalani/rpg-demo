using System.Security.Claims;
using RpgDemo.Business.Models.Bans;

namespace RpgDemo.Business.Interfaces;

public interface IBansService
{
    Task BanUserAsync(ClaimsPrincipal actingUserPrincipal, BanUserRequest request, CancellationToken ct = default);
    Task UnbanUserAsync(ClaimsPrincipal actingUserPrincipal, UnbanUserRequest request, CancellationToken ct = default);
    Task<List<UserBanResponse>> QueryAsync(BanQueryRequest request, CancellationToken ct = default);
}
