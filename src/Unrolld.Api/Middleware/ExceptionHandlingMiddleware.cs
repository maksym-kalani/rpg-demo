using System.Diagnostics;
using System.Text;
using Unrolld.Api.Helpers;
using Unrolld.Business.Constants;
using Unrolld.Business.Exceptions;

namespace Unrolld.Middleware;

public class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger,
    IWebHostEnvironment environment)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException ex) when (context.RequestAborted.IsCancellationRequested)
        {
            LogFailure(context, LogLevel.Information, ex, "Request cancelled");
            throw;
        }
        catch (Exception ex) when (context.Response.HasStarted)
        {
            LogFailure(context, LogLevel.Error, ex, "Response stream failed");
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
                LogFailure(context, LogLevel.Warning, ex, "Password validation failed");
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status400BadRequest,
                    StringConstants.PasswordValidationFailed,
                    new Dictionary<string, object?> { ["errors"] = ex.Errors });
                break;
            case AuthenticationException ex:
                LogFailure(context, LogLevel.Warning, ex, "Authentication failed");
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status401Unauthorized, ex.Message);
                break;
            case AuthorizationException ex:
                LogFailure(context, LogLevel.Warning, ex, "Access denied");
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status403Forbidden, ex.Message);
                break;
            case NotFoundException ex:
                LogFailure(context, LogLevel.Warning, ex, "Resource not found");
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status404NotFound, ex.Message);
                break;
            case ConflictException ex:
                LogFailure(context, LogLevel.Warning, ex, "Conflict");
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status409Conflict, ex.Message);
                break;
            case BusinessValidationException ex:
                LogFailure(context, LogLevel.Warning, ex, "Validation failed");
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status400BadRequest, ex.Message);
                break;
            default:
                LogFailure(context, LogLevel.Error, exception, "Unhandled exception");
                await ProblemDetailsHelper.WriteAsync(context, StatusCodes.Status500InternalServerError,
                    StringConstants.InternalError);
                break;
        }
    }

    private void LogFailure(HttpContext context, LogLevel level, Exception exception, string failure)
    {
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;
        if (!environment.IsProduction())
        {
            logger.Log(level, exception, "[{TraceId}] {Failure}", traceId, failure);
            return;
        }

        if (logger.IsEnabled(level))
        {
            logger.Log(level, "[{TraceId}] {Failure}: {ExceptionDetails}", traceId, failure, DescribeException(exception));
        }
    }

    private static string DescribeException(Exception exception)
    {
        var details = new StringBuilder();
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current != exception)
                details.AppendLine().Append(" ---> ");
            details.Append(current.GetType().FullName).AppendLine(": [REDACTED]");
            details.Append(new StackTrace(current, fNeedFileInfo: false));
        }
        return details.ToString();
    }
}
