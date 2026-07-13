using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;
using RpgDemo.Business.Models.Common;
using RpgDemo.Business.Models.Users;

namespace RpgDemo.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = AppPolicies.RequireModerator)]
public class UsersController(IUsersService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<UserResponse>>> Query([FromQuery] UserQueryRequest request, CancellationToken ct)
    {
        return await service.QueryAsync(request, ct);
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = AppPolicies.RequireAdmin)]
    public async Task<IActionResult> Delete(string id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }
}
