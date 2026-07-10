using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using RpgDemo.Business.Interfaces;

namespace RpgDemo.Api.Helpers;

public class AuthContext(IHttpContextAccessor httpContextAccessor) : IAuthContext
{
    public string? UserId =>
        httpContextAccessor.HttpContext?.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
}
