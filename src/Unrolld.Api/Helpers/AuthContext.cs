using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Unrolld.Business.Interfaces;

namespace Unrolld.Api.Helpers;

public class AuthContext(IHttpContextAccessor httpContextAccessor) : IAuthContext
{
    /// <inheritdoc />
    public string? UserId =>
        httpContextAccessor.HttpContext?.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
}
