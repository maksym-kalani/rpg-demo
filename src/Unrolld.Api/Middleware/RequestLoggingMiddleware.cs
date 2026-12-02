using System.Diagnostics;
using Microsoft.AspNetCore.Routing;

namespace Unrolld.Middleware;

public class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var started = Stopwatch.GetTimestamp();
        var failureStatus = (int?)null;
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // 499 records a disconnected client; do not write a response to an aborted request.
            failureStatus = 499;
            throw;
        }
        catch (Exception)
        {
            failureStatus = context.Response.HasStarted ? context.Response.StatusCode : StatusCodes.Status500InternalServerError;
            throw;
        }
        finally
        {
            // Endpoint metadata is application-defined. Request paths, queries, headers and bodies are not.
            var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "<unmatched>";
            logger.LogInformation("HTTP {Method} {Route} responded {StatusCode} in {DurationMs}ms [{TraceId}]",
                SafeMethod(context.Request.Method), route, failureStatus ?? context.Response.StatusCode,
                Stopwatch.GetElapsedTime(started).TotalMilliseconds, Activity.Current?.Id ?? context.TraceIdentifier);
        }
    }

    // Extension methods are client-controlled strings, not trusted operation names.
    private static string SafeMethod(string method) => method switch
    {
        "GET" or "POST" or "PUT" or "PATCH" or "DELETE" or "HEAD" or "OPTIONS" or "TRACE" or "CONNECT" => method,
        _ => "<other>",
    };
}
