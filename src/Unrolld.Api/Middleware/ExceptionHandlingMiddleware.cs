using System.Diagnostics;
using Unrolld.Api.Helpers;
using Unrolld.Business.Constants;
using Unrolld.Business.Exceptions;

namespace Unrolld.Middleware;

public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            logger.LogInformation("[{TraceId}] Request cancelled", GetTraceId(context));
            throw;
        }
        catch (Exception) when (context.Response.HasStarted)
        {
            logger.LogError("[{TraceId}] Response stream failed", GetTraceId(context));
            throw;
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        switch (exception)
        {
            case PasswordValidationException ex:
                logger.LogWarning("[{TraceId}] Password validation failed", GetTraceId(context));
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status400BadRequest,
                    StringConstants.PasswordValidationFailed,
                    new Dictionary<string, object?> { ["errors"] = ex.Errors });
                break;
            case AuthenticationException ex:
                logger.LogWarning("[{TraceId}] Authentication failed", GetTraceId(context));
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status401Unauthorized, ex.Message);
                break;
            case AuthorizationException ex:
                logger.LogWarning("[{TraceId}] Access denied", GetTraceId(context));
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status403Forbidden, ex.Message);
                break;
            case NotFoundException ex:
                logger.LogWarning("[{TraceId}] Resource not found", GetTraceId(context));
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status404NotFound, ex.Message);
                break;
            case ConflictException ex:
                logger.LogWarning("[{TraceId}] Conflict", GetTraceId(context));
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status409Conflict, ex.Message);
                break;
            case BusinessValidationException ex:
                logger.LogWarning("[{TraceId}] Validation failed", GetTraceId(context));
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status400BadRequest, ex.Message);
                break;
            default:
                logger.LogError("[{TraceId}] Unhandled exception", GetTraceId(context));
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status500InternalServerError,
                    StringConstants.InternalError);
                break;
        }
    }

    private static string GetTraceId(HttpContext context)
        => Activity.Current?.Id ?? context.TraceIdentifier;
}
