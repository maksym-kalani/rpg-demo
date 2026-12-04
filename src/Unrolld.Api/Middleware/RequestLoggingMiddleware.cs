using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Unrolld.Middleware;

public partial class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    private static readonly HashSet<string> SensitiveHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Authorization", "Cookie", "Set-Cookie", "X-Api-Key", "X-Auth-Token"
    };

    private static readonly Regex SensitiveBodyFieldsPattern = new(
        @"(?<=""(?:password|token|secret|apiKey|accessToken|refreshToken)"":\s*)""[^""]*""",
        RegexOptions.IgnoreCase | RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

        if (logger.IsEnabled(LogLevel.Information))
            LogRequest(logger, traceId, request.Method, request.Path, request.QueryString);

        if (logger.IsEnabled(LogLevel.Debug))
        {
            LogSanitizedHeaders(request.Headers, traceId);
            await LogRequestBody(request, traceId);
        }

        var originalBodyStream = context.Response.Body;
        using var responseBody = new MemoryStream();
        context.Response.Body = responseBody;

        var stopwatch = Stopwatch.StartNew();
        await next(context);
        stopwatch.Stop();

        if (logger.IsEnabled(LogLevel.Information))
            LogResponse(logger, traceId, request.Method, request.Path, context.Response.StatusCode, stopwatch.ElapsedMilliseconds);

        if (logger.IsEnabled(LogLevel.Debug))
        {
            await LogResponseBody(responseBody, traceId);
        }

        responseBody.Seek(0, SeekOrigin.Begin);
        await responseBody.CopyToAsync(originalBodyStream, CancellationToken.None);
    }

    private void LogSanitizedHeaders(IHeaderDictionary headers, string traceId)
    {
        var sanitized = new StringBuilder();
        foreach (var header in headers)
        {
            var value = SensitiveHeaders.Contains(header.Key) ? "***" : header.Value.ToString();
            sanitized.AppendLine(CultureInfo.CurrentCulture, $"  {header.Key}: {value}");
        }

        if (logger.IsEnabled(LogLevel.Debug))
            LogHeaders(logger, traceId, sanitized);
    }

    private async Task LogRequestBody(HttpRequest request, string traceId)
    {
        if (request.ContentLength is null or 0)
            return;

        request.EnableBuffering();
        request.Body.Seek(0, SeekOrigin.Begin);
        using var reader = new StreamReader(request.Body, Encoding.UTF8, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        request.Body.Seek(0, SeekOrigin.Begin);

        var sanitizedBody = SanitizeBody(body);
        LogRequestBodyMessage(logger, traceId, sanitizedBody);
    }

    [LoggerMessage(0, LogLevel.Information, "[{TraceId}] {Method} {Path}{QueryString}")]
    private static partial void LogRequest(ILogger logger, string traceId, string method, PathString path, QueryString queryString);

    [LoggerMessage(0, LogLevel.Information, "[{TraceId}] {Method} {Path} responded {StatusCode} in {ElapsedMs}ms")]
    private static partial void LogResponse(ILogger logger, string traceId, string method, PathString path, int statusCode, long elapsedMs);

    [LoggerMessage(0, LogLevel.Debug, "[{TraceId}] Request headers:\n{Headers}")]
    private static partial void LogHeaders(ILogger logger, string traceId, StringBuilder headers);

    [LoggerMessage(0, LogLevel.Debug, "[{TraceId}] Request body: {Body}")]
    private static partial void LogRequestBodyMessage(ILogger logger, string traceId, string body);

    [LoggerMessage(0, LogLevel.Debug, "[{TraceId}] Response body: {Body}")]
    private static partial void LogResponseBodyMessage(ILogger logger, string traceId, string body);

    private static string SanitizeBody(string body)
    {
        return SensitiveBodyFieldsPattern.Replace(body, @"""***""");
    }

    private async Task LogResponseBody(MemoryStream responseBody, string traceId)
    {
        responseBody.Seek(0, SeekOrigin.Begin);
        var body = await new StreamReader(responseBody).ReadToEndAsync();
        responseBody.Seek(0, SeekOrigin.Begin);

        if (!string.IsNullOrEmpty(body))
        {
            var sanitizedBody = SanitizeBody(body);
            LogResponseBodyMessage(logger, traceId, sanitizedBody);
        }
    }
}