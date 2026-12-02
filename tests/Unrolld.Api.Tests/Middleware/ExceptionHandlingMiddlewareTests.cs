using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Unrolld.Api.Tests.Infrastructure;
using Unrolld.Business.Exceptions;
using Unrolld.Middleware;
using AuthenticationException = Unrolld.Business.Exceptions.AuthenticationException;

namespace Unrolld.Api.Tests.Middleware;

public class ExceptionHandlingMiddlewareTests
{
    private readonly ExceptionHandlingMiddleware _middleware;
    private readonly DefaultHttpContext _httpContext = new();
    private Exception? _exceptionToThrow;

    public ExceptionHandlingMiddlewareTests()
    {
        RequestDelegate next = _ => _exceptionToThrow is not null
            ? throw _exceptionToThrow
            : Task.CompletedTask;

        _middleware = new ExceptionHandlingMiddleware(next, NullLogger<ExceptionHandlingMiddleware>.Instance);
        _httpContext.Response.Body = new MemoryStream();
    }

    public static TheoryData<Exception, int> ExceptionStatusCodeCases => new()
    {
        { new PasswordValidationException(["Too short"]), StatusCodes.Status400BadRequest },
        { new AuthenticationException("Bad creds"), StatusCodes.Status401Unauthorized },
        { new AuthorizationException("Forbidden"), StatusCodes.Status403Forbidden },
        { new NotFoundException("Not found"), StatusCodes.Status404NotFound },
        { new ConflictException("Conflict"), StatusCodes.Status409Conflict },
        { new BusinessValidationException("Invalid"), StatusCodes.Status400BadRequest },
        { new InvalidOperationException("Unexpected"), StatusCodes.Status500InternalServerError },
    };

    public static TheoryData<Exception, int> SecretExceptionCases => new()
    {
        { new PasswordValidationException(["password-canary"]), 400 },
        { new AuthenticationException("access-token-canary"), 401 },
        { new AuthorizationException("refresh-token-canary"), 403 },
        { new NotFoundException("email-canary@example.invalid"), 404 },
        { new ConflictException("current-password-canary"), 409 },
        { new BusinessValidationException("new-password-canary"), 400 },
        { new DbUpdateException("persistence-canary", new InvalidOperationException("sql-token-canary")), 500 },
        { new InvalidOperationException("smtp-credential-canary", new InvalidOperationException("reset-token-canary")), 500 },
    };

    [Theory]
    [MemberData(nameof(SecretExceptionCases))]
    public async Task InvokeAsync_OnUntrustedException_LogsOnlySafeTrace(Exception failure, int status)
    {
        // Arrange
        using var capture = new CapturedLogs();
        using var factory = LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(capture));
        var context = new DefaultHttpContext { TraceIdentifier = "safe-trace" };
        context.Response.Body = new MemoryStream();
        var middleware = new ExceptionHandlingMiddleware(_ => throw failure,
            factory.CreateLogger<ExceptionHandlingMiddleware>());

        // Act
        await middleware.InvokeAsync(context);

        // Assert
        Assert.Equal(status, context.Response.StatusCode);
        var entry = Assert.Single(capture.Entries);
        Assert.Null(entry.Exception);
        Assert.DoesNotContain("canary", entry.AllValues);
        var field = Assert.Single(entry.State, p => p.Key != "{OriginalFormat}");
        Assert.Equal("TraceId", field.Key);
        Assert.Equal("safe-trace", field.Value);
    }

    [Theory]
    [MemberData(nameof(ExceptionStatusCodeCases))]
    public async Task InvokeAsync_OnException_ReturnsExpectedStatusCode(Exception exception, int expectedStatusCode)
    {
        // Arrange
        _exceptionToThrow = exception;

        // Act
        await _middleware.InvokeAsync(_httpContext);

        // Assert
        Assert.Equal(expectedStatusCode, _httpContext.Response.StatusCode);
        Assert.StartsWith("application/json", _httpContext.Response.ContentType);
    }

    [Theory]
    [InlineData(LogLevel.Warning, "[{TraceId}] Conflict")]
    [InlineData(LogLevel.Error, "[{TraceId}] Unhandled exception")]
    public async Task InvokeAsync_OnException_LogsStructuredMessageWithoutException(LogLevel level, string template)
    {
        // Arrange
        Exception exception = level == LogLevel.Warning
            ? new ConflictException("Conflict")
            : new InvalidOperationException("Unexpected");
        var logger = Substitute.For<ILogger<ExceptionHandlingMiddleware>>();
        logger.IsEnabled(level).Returns(true);
        var middleware = new ExceptionHandlingMiddleware(_ => throw exception, logger);
        _httpContext.TraceIdentifier = "logging-trace";

        // Act
        await middleware.InvokeAsync(_httpContext);

        // Assert
        var call = Assert.Single(logger.ReceivedCalls(), c => c.GetMethodInfo().Name == nameof(ILogger.Log));
        var arguments = call.GetArguments();
        Assert.Equal(level, arguments[0]);
        Assert.Null(arguments[3]);
        var state = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(arguments[2]);
        KeyValuePair<string, object?>[] expectedState =
        [
            new("TraceId", "logging-trace"),
            new("{OriginalFormat}", template),
        ];
        Assert.Equal(expectedState, state);
    }

    [Fact]
    public async Task InvokeAsync_OnClientCancellation_RethrowsWithoutWritingError()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var context = new DefaultHttpContext { RequestAborted = cancellation.Token };
        context.Response.Body = new MemoryStream();
        var failure = new OperationCanceledException("cancelled-canary", cancellation.Token);
        var middleware = new ExceptionHandlingMiddleware(_ => throw failure,
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        // Act
        var thrown = await Assert.ThrowsAsync<OperationCanceledException>(() => middleware.InvokeAsync(context));

        // Assert
        Assert.Same(failure, thrown);
        Assert.Equal(0, context.Response.Body.Length);
    }

    [Fact]
    public async Task InvokeAsync_OnStartedResponseFailure_RethrowsWithoutOverwritingStream()
    {
        // Arrange
        var context = new DefaultHttpContext();
        context.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpResponseFeature>(new StartedResponseFeature());
        context.Response.Body = new MemoryStream();
        await context.Response.WriteAsync("first-chunk", CancellationToken.None);
        var failure = new InvalidOperationException("stream-failure-canary");
        var middleware = new ExceptionHandlingMiddleware(_ => throw failure,
            NullLogger<ExceptionHandlingMiddleware>.Instance);

        // Act
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context));

        // Assert
        Assert.Same(failure, thrown);
        Assert.Equal("first-chunk".Length, context.Response.Body.Length);
        Assert.Equal(200, context.Response.StatusCode);
    }

    private sealed class StartedResponseFeature : Microsoft.AspNetCore.Http.Features.HttpResponseFeature
    {
        /// <inheritdoc />
        public override bool HasStarted => true;
    }

    [Fact]
    public async Task InvokeAsync_OnSuccess_DoesNotModifyResponse()
    {
        // Arrange
        _exceptionToThrow = null;

        // Act
        await _middleware.InvokeAsync(_httpContext);

        // Assert
        Assert.Equal(StatusCodes.Status200OK, _httpContext.Response.StatusCode);
    }
}
