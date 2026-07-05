using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using RpgDemo.Business.Constants;
using AuthenticationException = RpgDemo.Business.Exceptions.AuthenticationException;

namespace RpgDemo.Business.Services;

internal static class ClaimsPrincipalExtensions
{
    public static string GetUserId(this ClaimsPrincipal userPrincipal) =>
        userPrincipal.FindFirstValue(JwtRegisteredClaimNames.Sub)
        ?? throw new AuthenticationException(StringConstants.UserIdNotFoundInToken);
}
