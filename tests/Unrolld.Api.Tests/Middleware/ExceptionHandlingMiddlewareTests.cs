using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using NSubstitute;
using Unrolld.Business.Constants;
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
        Assert.StartsWith("application/problem+json", _httpContext.Response.ContentType);
    }

    public static TheoryData<Exception, int, string> MappedErrorCases => new()
    {
        { new BadHttpRequestException("private-canary", 400), 400, "Bad Request" },
        { new BadHttpRequestException("private-canary", 413), 413, "Payload Too Large" },
        { new DbUpdateConcurrencyException("private-canary"), 409, "Conflict" },
        { new DbUpdateException("private-canary", new PostgresException("private-canary", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: "UserNameIndex")), 409, StringConstants.UsernameAlreadyInUse },
        { new DbUpdateException("private-canary", new PostgresException("private-canary", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: "EmailIndex")), 409, StringConstants.EmailAlreadyInUse },
    };

    [Theory]
    [MemberData(nameof(MappedErrorCases))]
    public async Task InvokeAsync_OnMappedError_PreservesErrorLogAndWritesSafeProblem(
        Exception exception, int status, string title)
    {
        // Arrange
        var logger = Substitute.For<ILogger<ExceptionHandlingMiddleware>>();
        var middleware = new ExceptionHandlingMiddleware(_ => throw exception, logger);
        _httpContext.TraceIdentifier = "mapped-error-trace";
        _httpContext.Response.StatusCode = StatusCodes.Status202Accepted;
        _httpContext.Response.Headers["X-Partial"] = "discard";
        var output = (MemoryStream)_httpContext.Response.Body;
        await _httpContext.Response.WriteAsync("partial response", CancellationToken.None);

        // Act
        await middleware.InvokeAsync(_httpContext);

        // Assert
        Assert.Equal(status, _httpContext.Response.StatusCode);
        Assert.StartsWith("application/problem+json", _httpContext.Response.ContentType);
        Assert.False(_httpContext.Response.Headers.ContainsKey("X-Partial"));
        using var problem = JsonDocument.Parse(output.ToArray());
        Assert.Equal(status, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(title, problem.RootElement.GetProperty("title").GetString());
        Assert.Equal("mapped-error-trace", problem.RootElement.GetProperty("traceId").GetString());
        Assert.DoesNotContain("private-canary", problem.RootElement.GetRawText());
        var arguments = Assert.Single(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .GetArguments();
        Assert.Equal(LogLevel.Error, arguments[0]);
        Assert.Same(exception, arguments[3]);
        var state = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(arguments[2]);
        Assert.Equal(new KeyValuePair<string, object?>[]
        {
            new("TraceId", "mapped-error-trace"),
            new("{OriginalFormat}", "[{TraceId}] Unhandled exception"),
        }, state);
    }

    public static TheoryData<Exception, LogLevel, string> StartedResponseCases => new()
    {
        { new PasswordValidationException(["Too short"]), LogLevel.Warning, "[{TraceId}] Password validation failed" },
        { new AuthenticationException("Bad creds"), LogLevel.Warning, "[{TraceId}] Authentication failed" },
        { new AuthorizationException("Forbidden"), LogLevel.Warning, "[{TraceId}] Access denied" },
        { new NotFoundException("Not found"), LogLevel.Warning, "[{TraceId}] Resource not found" },
        { new ConflictException("Conflict"), LogLevel.Warning, "[{TraceId}] Conflict" },
        { new BusinessValidationException("Invalid"), LogLevel.Warning, "[{TraceId}] Validation failed" },
        { new InvalidOperationException("private-canary"), LogLevel.Error, "[{TraceId}] Unhandled exception" },
        { new BadHttpRequestException("private-canary", 400), LogLevel.Error, "[{TraceId}] Unhandled exception" },
        { new DbUpdateConcurrencyException("private-canary"), LogLevel.Error, "[{TraceId}] Unhandled exception" },
        { new DbUpdateException("private-canary", new PostgresException("private-canary", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: "UserNameIndex")), LogLevel.Error, "[{TraceId}] Unhandled exception" },
        { new DbUpdateException("private-canary", new PostgresException("private-canary", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: "EmailIndex")), LogLevel.Error, "[{TraceId}] Unhandled exception" },
    };

    [Theory]
    [MemberData(nameof(StartedResponseCases))]
    public async Task InvokeAsync_OnStartedResponse_RethrowsOriginalException(Exception exception, LogLevel level, string template)
    {
        // Arrange
        var logger = Substitute.For<ILogger<ExceptionHandlingMiddleware>>();
        var loggerFactory = Substitute.For<ILoggerFactory>();
        loggerFactory.CreateLogger(typeof(ExceptionHandlingMiddleware).FullName!).Returns(logger);
        var middleware = new RequestLoggingMiddleware(_ => throw exception,
            NullLogger<RequestLoggingMiddleware>.Instance, loggerFactory);
        var feature = Substitute.For<IHttpResponseFeature>();
        feature.HasStarted.Returns(true);
        feature.StatusCode = StatusCodes.Status202Accepted;
        feature.Headers = new HeaderDictionary { ["X-Existing"] = "preserved" };
        _httpContext.Features.Set(feature);
        var output = new MemoryStream();
        _httpContext.Response.Body = output;
        await output.WriteAsync(new byte[] { 1, 2, 3 }, CancellationToken.None);
        _httpContext.TraceIdentifier = "started-trace";
        feature.ClearReceivedCalls();

        // Act
        var actual = await Record.ExceptionAsync(() => middleware.InvokeAsync(_httpContext));

        // Assert
        Assert.Same(exception, actual);
        Assert.Equal(StatusCodes.Status202Accepted, _httpContext.Response.StatusCode);
        Assert.Equal("preserved", _httpContext.Response.Headers["X-Existing"]);
        Assert.Equal(new byte[] { 1, 2, 3 }, output.ToArray());
        Assert.Same(output, _httpContext.Response.Body);
        Assert.DoesNotContain(feature.ReceivedCalls(), call => call.GetMethodInfo().Name.StartsWith("set_", StringComparison.Ordinal));
        var arguments = Assert.Single(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log)).GetArguments();
        Assert.Equal(level, arguments[0]);
        Assert.Same(exception, arguments[3]);
        var state = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(arguments[2]);
        Assert.Equal(new KeyValuePair<string, object?>[]
        {
            new("TraceId", "started-trace"),
            new("{OriginalFormat}", template),
        }, state);
    }

    [Theory]
    [InlineData(LogLevel.Warning, "[{TraceId}] Conflict")]
    [InlineData(LogLevel.Error, "[{TraceId}] Unhandled exception")]
    public async Task InvokeAsync_OnException_LogsStructuredMessageAndSameException(LogLevel level, string template)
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
        Assert.Same(exception, arguments[3]);
        var state = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(arguments[2]);
        KeyValuePair<string, object?>[] expectedState =
        [
            new("TraceId", "logging-trace"),
            new("{OriginalFormat}", template),
        ];
        Assert.Equal(expectedState, state);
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
