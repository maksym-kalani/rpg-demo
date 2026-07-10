using RpgDemo.Business.Constants;
using RpgDemo.Business.Exceptions;
using RpgDemo.Business.Interfaces;

namespace RpgDemo.Business.Helpers;

internal static class AuthContextExtensions
{
    public static string GetUserIdOrThrow(this IAuthContext authContext) =>
        authContext.UserId
        ?? throw new AuthenticationException(StringConstants.UserIdNotFoundInToken);
}
