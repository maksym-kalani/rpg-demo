using System.Diagnostics;
using Unrolld.Api.Helpers;
using Unrolld.Business.Constants;
using Unrolld.Business.Exceptions;

namespace Unrolld.Middleware;

public partial class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (PasswordValidationException ex)
        {
            LogPasswordValidation(logger, GetTraceId(context), ex);
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status400BadRequest,
                StringConstants.PasswordValidationFailed,
                new Dictionary<string, object?> { ["errors"] = ex.Errors });
        }
        catch (AuthenticationException ex)
        {
            LogAuthentication(logger, GetTraceId(context), ex);
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status401Unauthorized, ex.Message);
        }
        catch (AuthorizationException ex)
        {
            LogAuthorization(logger, GetTraceId(context), ex);
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status403Forbidden, ex.Message);
        }
        catch (NotFoundException ex)
        {
            LogNotFound(logger, GetTraceId(context), ex);
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status404NotFound, ex.Message);
        }
        catch (ConflictException ex)
        {
            LogConflict(logger, GetTraceId(context), ex);
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status409Conflict, ex.Message);
        }
        catch (BusinessValidationException ex)
        {
            LogValidation(logger, GetTraceId(context), ex);
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status400BadRequest, ex.Message);
        }
        catch (Exception ex)
        {
            LogUnhandled(logger, GetTraceId(context), ex);
            await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status500InternalServerError,
                StringConstants.InternalError);
        }
    }

    [LoggerMessage(0, LogLevel.Warning, "[{TraceId}] Password validation failed")]
    private static partial void LogPasswordValidation(ILogger logger, string traceId, Exception exception);

    [LoggerMessage(0, LogLevel.Warning, "[{TraceId}] Authentication failed")]
    private static partial void LogAuthentication(ILogger logger, string traceId, Exception exception);

    [LoggerMessage(0, LogLevel.Warning, "[{TraceId}] Access denied")]
    private static partial void LogAuthorization(ILogger logger, string traceId, Exception exception);

    [LoggerMessage(0, LogLevel.Warning, "[{TraceId}] Resource not found")]
    private static partial void LogNotFound(ILogger logger, string traceId, Exception exception);

    [LoggerMessage(0, LogLevel.Warning, "[{TraceId}] Conflict")]
    private static partial void LogConflict(ILogger logger, string traceId, Exception exception);

    [LoggerMessage(0, LogLevel.Warning, "[{TraceId}] Validation failed")]
    private static partial void LogValidation(ILogger logger, string traceId, Exception exception);

    [LoggerMessage(0, LogLevel.Error, "[{TraceId}] Unhandled exception")]
    private static partial void LogUnhandled(ILogger logger, string traceId, Exception exception);

    private static string GetTraceId(HttpContext context)
        => Activity.Current?.Id ?? context.TraceIdentifier;
}