using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;
using RpgDemo.Business.Models.Bans;
using RpgDemo.Business.Models.Common;

namespace RpgDemo.Controllers;

[ApiController]
[Route("api/bans")]
[Authorize(Policy = AppPolicies.RequireModerator)]
public class BansController(IBansService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Ban([FromBody] BanUserRequest request, CancellationToken ct)
    {
        await service.BanUserAsync(User, request, ct);
        return NoContent();
    }

    [HttpPost("unban")]
    public async Task<IActionResult> Unban([FromBody] UnbanUserRequest request, CancellationToken ct)
    {
        await service.UnbanUserAsync(User, request, ct);
        return NoContent();
    }

    [HttpGet]
    public async Task<ActionResult<PagedResponse<UserBanResponse>>> Query([FromQuery] BanQueryRequest request, CancellationToken ct)
    {
        return await service.QueryAsync(request, ct);
    }
}
