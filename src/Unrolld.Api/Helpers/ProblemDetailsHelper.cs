using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Unrolld.Api.Constants;

namespace Unrolld.Api.Helpers;

public static class ProblemDetailsHelper
{
    public static async Task WriteAsync(HttpContext context, int statusCode,
        string title, Dictionary<string, object?>? extras = null)
    {
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Type = RfcTypes.FromStatusCode(statusCode),
            Extensions = { ["traceId"] = GetTraceId(context) }
        };

        if (extras is not null)
        {
            foreach (var (key, value) in extras)
            {
                problem.Extensions[key] = value;
            }
        }

        await context.Response.WriteAsJsonAsync(problem, CancellationToken.None);
    }

    private static string GetTraceId(HttpContext context)
        => Activity.Current?.Id ?? context.TraceIdentifier;
}
