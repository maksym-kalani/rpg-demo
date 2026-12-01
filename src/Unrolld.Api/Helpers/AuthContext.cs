using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.Auth;

namespace Unrolld.Api.Helpers;

public class AuthContext(IHttpContextAccessor httpContextAccessor, IAuthorizationService authorizationService) : IAuthContext
{
    public string? UserId =>
        httpContextAccessor.HttpContext?.User.FindFirstValue(JwtRegisteredClaimNames.Sub);

    public async Task<bool> CanModerateAsync() =>
        httpContextAccessor.HttpContext?.User is { } principal
        && (await authorizationService.AuthorizeAsync(principal, AppPolicies.RequireModerator)).Succeeded;
}
