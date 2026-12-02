using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Logging;
using Unrolld.Api.Tests.Infrastructure;
using Unrolld.Middleware;

namespace Unrolld.Api.Tests.Middleware;

public class RequestLoggingMiddlewareTests
{
    private static readonly string[] s_completionFields = ["DurationMs", "Method", "Route", "StatusCode", "TraceId"];

    [Fact]
    public async Task InvokeAsync_OnNonSeekableRequest_DoesNotReadOrReplaceBodyStreams()
    {
        // Arrange
        using var capture = new CapturedLogs();
        using var factory = LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        var context = new DefaultHttpContext();
        using var request = new UntouchableRequestStream();
        using var response = new MemoryStream();
        context.Request.Body = request;
        context.Request.ContentLength = 64;
        context.Response.Body = response;
        var middleware = new RequestLoggingMiddleware(ctx =>
        {
            Assert.Same(request, ctx.Request.Body);
            Assert.Same(response, ctx.Response.Body);
            return Task.CompletedTask;
        }, factory.CreateLogger<RequestLoggingMiddleware>());

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Same(request, context.Request.Body);
        Assert.Same(response, context.Response.Body);
        Assert.Single(capture.Entries);
    }

    [Fact]
    public async Task InvokeAsync_OnLargeResponse_LogsMetadataWithoutChangingContent()
    {
        // Arrange
        using var capture = new CapturedLogs();
        using var factory = LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        var context = new DefaultHttpContext();
        using var output = new MemoryStream();
        context.Response.Body = output;
        var json = "{\"name\":\"" + new string('a', 100_000) + "\",\"password\":\"secret-value\"}";
        var middleware = new RequestLoggingMiddleware(
            ctx => ctx.Response.WriteAsync(json, CancellationToken.None),
            factory.CreateLogger<RequestLoggingMiddleware>());

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        var entry = Assert.Single(capture.Entries);
        Assert.DoesNotContain("secret-value", entry.AllValues);
        Assert.Equal(s_completionFields, entry.State.Where(p => p.Key != "{OriginalFormat}").Select(p => p.Key).Order());
        Assert.Same(output, context.Response.Body);
        Assert.Equal(json, Encoding.UTF8.GetString(output.ToArray()));
    }

    private sealed class UntouchableRequestStream : Stream
    {
        /// <inheritdoc />
        public override bool CanRead => true;
        /// <inheritdoc />
        public override bool CanSeek => false;
        /// <inheritdoc />
        public override bool CanWrite => false;
        /// <inheritdoc />
        public override long Length => throw new InvalidOperationException("Body length must not be inspected");
        /// <inheritdoc />
        public override long Position
        {
            get => throw new InvalidOperationException("Body position must not be inspected");
            set => throw new InvalidOperationException("Body position must not be changed");
        }
        /// <inheritdoc />
        public override void Flush() => throw new InvalidOperationException("Body must not be flushed");
        /// <inheritdoc />
        public override int Read(byte[] buffer, int offset, int count) => throw new InvalidOperationException("Body must not be read");
        /// <inheritdoc />
        public override long Seek(long offset, SeekOrigin origin) => throw new InvalidOperationException("Body must not be sought");
        /// <inheritdoc />
        public override void SetLength(long value) => throw new InvalidOperationException("Body length must not be changed");
        /// <inheritdoc />
        public override void Write(byte[] buffer, int offset, int count) => throw new InvalidOperationException("Body must not be written");
    }

    [Theory]
    [InlineData(false, 500)]
    [InlineData(true, 499)]
    public async Task InvokeAsync_OnEscapingFailure_LogsSafeCompletionAndRethrows(bool cancelled, int status)
    {
        // Arrange
        using var capture = new CapturedLogs();
        using var factory = LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/failure-path-canary";
        using var cancellation = new CancellationTokenSource();
        if (cancelled)
        {
            await cancellation.CancelAsync();
            context.RequestAborted = cancellation.Token;
        }
        Exception failure = cancelled ? new OperationCanceledException("failure-canary", cancellation.Token)
            : new InvalidOperationException("failure-canary");
        var middleware = new RequestLoggingMiddleware(_ => throw failure,
            factory.CreateLogger<RequestLoggingMiddleware>());

        // Act
        var thrown = await Assert.ThrowsAnyAsync<Exception>(() => middleware.InvokeAsync(context));

        // Assert
        Assert.Same(failure, thrown);
        var entry = Assert.Single(capture.Entries);
        Assert.Null(entry.Exception);
        Assert.Equal(status, entry.State.Single(p => p.Key == "StatusCode").Value);
        Assert.Equal("<unmatched>", entry.State.Single(p => p.Key == "Route").Value);
        Assert.DoesNotContain("canary", entry.AllValues);
    }

    [Theory]
    [InlineData(LogLevel.Trace)]
    [InlineData(LogLevel.Debug)]
    [InlineData(LogLevel.Information)]
    public async Task InvokeAsync_OnSecretBearingExchange_LogsOnlyCompletionMetadata(LogLevel level)
    {
        // Arrange
        using var capture = new CapturedLogs();
        using var factory = LoggerFactory.Create(b => b.SetMinimumLevel(level).AddProvider(capture));
        var context = new DefaultHttpContext();
        context.TraceIdentifier = "safe-trace";
        context.Request.Method = "POST";
        context.Request.Path = "/api/items/path-canary";
        context.Request.QueryString = new QueryString("?email=query-canary@example.invalid");
        context.Request.Headers["X-Custom"] = "header-canary";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("body-canary"));
        context.Request.ContentLength = context.Request.Body.Length;
        context.Response.Body = new MemoryStream();
        context.SetEndpoint(new RouteEndpoint(_ => Task.CompletedTask,
            RoutePatternFactory.Parse("api/items/{id}"), 0, EndpointMetadataCollection.Empty, "ignored"));
        var middleware = new RequestLoggingMiddleware(async ctx =>
        {
            ctx.Response.StatusCode = 201;
            await ctx.Response.WriteAsync("response-canary", CancellationToken.None);
        }, factory.CreateLogger<RequestLoggingMiddleware>());

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        var entry = Assert.Single(capture.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Null(entry.Exception);
        var state = entry.State.Where(p => p.Key != "{OriginalFormat}").ToDictionary();
        Assert.Equal(s_completionFields, state.Keys.Order().ToArray());
        Assert.Equal("POST", state["Method"]);
        Assert.Equal("api/items/{id}", state["Route"]);
        Assert.Equal(201, state["StatusCode"]);
        Assert.Equal("safe-trace", state["TraceId"]);
        Assert.True(Assert.IsType<double>(state["DurationMs"]) >= 0);
        Assert.DoesNotContain("canary", entry.AllValues);
    }
}
