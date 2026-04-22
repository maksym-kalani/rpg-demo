using System.Diagnostics;
using RpgDemo.Api.Helpers;
using RpgDemo.Business.Constants;
using RpgDemo.Business.Exceptions;

namespace RpgDemo.Middleware;

public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (PasswordValidationException ex)
        {
            logger.LogWarning(ex, "[{TraceId}] Password validation failed", GetTraceId(context));
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status400BadRequest,
                StringConstants.PasswordValidationFailed,
                new Dictionary<string, object?> { ["errors"] = ex.Errors });
        }
        catch (AuthenticationException ex)
        {
            logger.LogWarning(ex, "[{TraceId}] Authentication failed", GetTraceId(context));
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status401Unauthorized, ex.Message);
        }
        catch (AuthorizationException ex)
        {
            logger.LogWarning(ex, "[{TraceId}] Access denied", GetTraceId(context));
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status403Forbidden, ex.Message);
        }
        catch (NotFoundException ex)
        {
            logger.LogWarning(ex, "[{TraceId}] Resource not found", GetTraceId(context));
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status404NotFound, ex.Message);
        }
        catch (ConflictException ex)
        {
            logger.LogWarning(ex, "[{TraceId}] Conflict", GetTraceId(context));
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status409Conflict, ex.Message);
        }
        catch (BusinessValidationException ex)
        {
            logger.LogWarning(ex, "[{TraceId}] Validation failed", GetTraceId(context));
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status400BadRequest, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[{TraceId}] Unhandled exception", GetTraceId(context));
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status500InternalServerError,
                StringConstants.InternalError);
        }
    }

    private static string GetTraceId(HttpContext context)
        => Activity.Current?.Id ?? context.TraceIdentifier;
}