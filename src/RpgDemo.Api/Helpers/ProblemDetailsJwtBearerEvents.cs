using Microsoft.AspNetCore.Authentication.JwtBearer;
using RpgDemo.Business.Constants;

namespace RpgDemo.Api.Helpers;

public class ProblemDetailsJwtBearerEvents : JwtBearerEvents
{
    public override async Task Challenge(JwtBearerChallengeContext context)
    {
        context.HandleResponse();
        await ProblemDetailsHelper.WriteAsync(context.HttpContext,
            StatusCodes.Status401Unauthorized, StringConstants.AuthenticationRequired);
    }

    public override async Task Forbidden(ForbiddenContext context)
    {
        await ProblemDetailsHelper.WriteAsync(context.HttpContext,
            StatusCodes.Status403Forbidden, StringConstants.InsufficientPermissions);
    }
}
