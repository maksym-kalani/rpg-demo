using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Unrolld.Middleware;

namespace Unrolld.Api.Tests.Middleware;

public sealed class RequestLoggingMiddlewareTests
{
    private readonly ILogger<RequestLoggingMiddleware> logger = Substitute.For<ILogger<RequestLoggingMiddleware>>();
    private readonly ILoggerFactory loggerFactory = Substitute.For<ILoggerFactory>();
    private readonly RequestDelegate next = Substitute.For<RequestDelegate>();
    private readonly RequestLoggingMiddleware sut;

    public RequestLoggingMiddlewareTests()
    {
        logger.IsEnabled(LogLevel.Debug).Returns(true);
        loggerFactory.CreateLogger(typeof(ExceptionHandlingMiddleware).FullName!)
            .Returns(Substitute.For<ILogger<ExceptionHandlingMiddleware>>());
        next(Arg.Any<HttpContext>()).Returns(Task.CompletedTask);
        sut = new RequestLoggingMiddleware(next, logger, loggerFactory);
    }

    [Fact]
    public async Task InvokeAsync_OnDownstreamFailure_RestoresResponseStream()
    {
        // Arrange
        var feature = Substitute.For<IHttpResponseFeature>();
        feature.HasStarted.Returns(true);
        var context = new DefaultHttpContext();
        context.Features.Set(feature);
        using var output = new MemoryStream();
        context.Response.Body = output;
        next(context).Returns(Task.FromException(new InvalidOperationException("private")));

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.InvokeAsync(context));

        // Assert
        Assert.Same(output, context.Response.Body);
    }

    [Theory]
    [InlineData("Password")]
    [InlineData("token")]
    [InlineData("secret")]
    [InlineData("apiKey")]
    [InlineData("accessToken")]
    [InlineData("refreshToken")]
    public async Task InvokeAsync_OnSensitiveRequestField_MasksLoggedValue(string field)
    {
        // Arrange
        var json = "{\"" + field + "\":\"private-value\"}";
        using var body = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var context = new DefaultHttpContext();
        context.Request.Body = body;
        context.Request.ContentLength = body.Length;

        // Act
        await sut.InvokeAsync(context);

        // Assert
        var log = GetBodyLog("Request body:");
        Assert.Contains("***", log);
        Assert.DoesNotContain("private-value", log);
    }

    [Fact]
    public async Task InvokeAsync_OnNonSensitiveRequestField_PreservesLoggedValue()
    {
        // Arrange
        const string json = """{"name":"visible-value"}""";
        using var body = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var context = new DefaultHttpContext();
        context.Request.Body = body;
        context.Request.ContentLength = body.Length;

        // Act
        await sut.InvokeAsync(context);

        // Assert
        Assert.Contains("visible-value", GetBodyLog("Request body:"));
    }

    [Fact]
    public async Task InvokeAsync_OnLargeSensitiveResponse_MasksLogWithoutChangingBody()
    {
        // Arrange
        var json = "{\"name\":\"" + new string('a', 100_000) + "\",\"password\":\"secret-value\"}";
        using var output = new MemoryStream();
        var context = new DefaultHttpContext();
        context.Response.Body = output;
        next(context).Returns(call => call.Arg<HttpContext>().Response.WriteAsync(json, CancellationToken.None));

        // Act
        await sut.InvokeAsync(context);

        // Assert
        var log = GetBodyLog("Response body:");
        Assert.Contains("***", log);
        Assert.DoesNotContain("secret-value", log);
        Assert.Equal(json, Encoding.UTF8.GetString(output.ToArray()));
    }

    private string GetBodyLog(string marker)
    {
        var log = Assert.Single(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log)
            && call.GetArguments()[0] is LogLevel.Debug
            && call.GetArguments()[2]?.ToString()?.Contains(marker, StringComparison.Ordinal) == true);
        return log.GetArguments()[2]!.ToString()!;
    }
}
