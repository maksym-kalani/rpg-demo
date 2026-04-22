using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;

namespace RpgDemo.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Policy = AppPolicies.RequireAdmin)]
public class AdminController(IAuthService authService) : ControllerBase
{
    [HttpPost("assign-role")]
    public async Task<IActionResult> AssignRole([FromBody] AssignRoleRequest request)
    {
        await authService.AssignRoleAsync(request);
        return NoContent();
    }
}
