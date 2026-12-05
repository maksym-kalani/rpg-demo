using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Unrolld.Business.Exceptions;
using Unrolld.Middleware;

namespace Unrolld.Api.Tests.Middleware;

public class RequestLoggingMiddlewareTests
{
    private readonly ILogger<RequestLoggingMiddleware> _logger = Substitute.For<ILogger<RequestLoggingMiddleware>>();
    private readonly DefaultHttpContext _httpContext = new();
    private readonly RequestLoggingMiddleware _middleware;

    public RequestLoggingMiddlewareTests()
    {
        RequestDelegate next = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        };

        _logger.IsEnabled(LogLevel.Debug).Returns(true);
        _middleware = new RequestLoggingMiddleware(next, _logger, NullLoggerFactory.Instance);
        _httpContext.Response.Body = new MemoryStream();
    }

    [Fact]
    public async Task InvokeAsync_OnDownstreamFailure_RestoresResponseStream()
    {
        // Arrange
        var original = _httpContext.Response.Body;
        var middleware = new RequestLoggingMiddleware(_ => throw new InvalidOperationException("private-canary"),
            _logger, NullLoggerFactory.Instance);
        var feature = Substitute.For<IHttpResponseFeature>();
        feature.HasStarted.Returns(true);
        _httpContext.Features.Set(feature);
        _httpContext.Response.Body = original;

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(_httpContext));

        // Assert
        Assert.Same(original, _httpContext.Response.Body);
    }

    public static TheoryData<Exception, int, LogLevel, bool> HandledFailureCases => new()
    {
        { new PasswordValidationException(["Too short"]), 400, LogLevel.Warning, false },
        { new AuthenticationException("Bad creds"), 401, LogLevel.Warning, false },
        { new AuthorizationException("Forbidden"), 403, LogLevel.Warning, false },
        { new NotFoundException("Not found"), 404, LogLevel.Warning, false },
        { new ConflictException("Conflict"), 409, LogLevel.Warning, false },
        { new BusinessValidationException("Invalid"), 400, LogLevel.Warning, false },
        { new InvalidOperationException("private-canary"), 500, LogLevel.Error, false },
        { new IOException("private-canary"), 500, LogLevel.Error, true },
        { new BadHttpRequestException("private-canary", 413), 413, LogLevel.Error, true },
    };

    [Theory]
    [MemberData(nameof(HandledFailureCases))]
    public async Task InvokeAsync_OnHandledFailure_PreservesFinalResponseDiagnostics(
        Exception exception, int status, LogLevel level, bool failRequestRead)
    {
        // Arrange
        _logger.IsEnabled(LogLevel.Information).Returns(true);
        var exceptionLogger = Substitute.For<ILogger<ExceptionHandlingMiddleware>>();
        var loggerFactory = Substitute.For<ILoggerFactory>();
        loggerFactory.CreateLogger(typeof(ExceptionHandlingMiddleware).FullName!).Returns(exceptionLogger);
        _httpContext.TraceIdentifier = "failure-trace";
        _httpContext.Request.Method = "POST";
        _httpContext.Request.Path = "/unit-failure";
        _httpContext.Request.QueryString = new QueryString("?diagnostic=value");
        var output = (MemoryStream)_httpContext.Response.Body;
        var downstreamCalled = false;
        var middleware = new RequestLoggingMiddleware(ctx =>
        {
            downstreamCalled = true;
            ctx.Response.StatusCode = StatusCodes.Status202Accepted;
            ctx.Response.Headers["X-Partial"] = "discard";
            ctx.Response.Body.Write(Encoding.UTF8.GetBytes("partial response"));
            throw exception;
        }, _logger, loggerFactory);
        using var requestBody = new FailingReadStream(exception);
        if (failRequestRead)
        {
            _httpContext.Request.Body = requestBody;
            _httpContext.Request.ContentLength = 1;
        }

        // Act
        await middleware.InvokeAsync(_httpContext);

        // Assert
        Assert.Equal(!failRequestRead, downstreamCalled);
        Assert.Same(output, _httpContext.Response.Body);
        Assert.Equal(status, _httpContext.Response.StatusCode);
        Assert.False(_httpContext.Response.Headers.ContainsKey("X-Partial"));
        Assert.StartsWith("application/problem+json", _httpContext.Response.ContentType);
        var response = Encoding.UTF8.GetString(output.ToArray());
        using var problem = JsonDocument.Parse(response);
        Assert.Equal(status, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("failure-trace", problem.RootElement.GetProperty("traceId").GetString());
        Assert.DoesNotContain("private-canary", response);
        Assert.DoesNotContain("partial response", response);

        var exceptionArguments = Assert.Single(exceptionLogger.ReceivedCalls(),
            call => call.GetMethodInfo().Name == nameof(ILogger.Log)).GetArguments();
        Assert.Equal(level, exceptionArguments[0]);
        Assert.Same(exception, exceptionArguments[3]);
        var exceptionState = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(exceptionArguments[2]);
        Assert.Contains(new KeyValuePair<string, object?>("TraceId", "failure-trace"), exceptionState);

        var requestLogs = _logger.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log))
            .Select(call => call.GetArguments()).ToArray();
        Assert.All(requestLogs, arguments => Assert.Null(arguments[3]));
        var completion = Assert.Single(requestLogs, arguments => arguments[0] is LogLevel.Information
            && arguments[2]?.ToString()?.Contains("responded", StringComparison.Ordinal) == true);
        var completionState = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(completion[2])
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        Assert.Equal("[{TraceId}] {Method} {Path} responded {StatusCode} in {ElapsedMs}ms", completionState["{OriginalFormat}"]);
        Assert.Equal("failure-trace", completionState["TraceId"]);
        Assert.Equal("POST", completionState["Method"]);
        Assert.Equal("/unit-failure", completionState["Path"]?.ToString());
        Assert.Equal(status, completionState["StatusCode"]);
        Assert.True(Assert.IsType<long>(completionState["ElapsedMs"]) >= 0);
        var responseLog = Assert.Single(requestLogs, arguments => arguments[0] is LogLevel.Debug
            && arguments[2]?.ToString()?.Contains("Response body:", StringComparison.Ordinal) == true);
        var responseState = Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object?>>>(responseLog[2]);
        Assert.Contains(new KeyValuePair<string, object?>("TraceId", "failure-trace"), responseState);
        Assert.Contains(new KeyValuePair<string, object?>("Body", response), responseState);
        var incoming = Assert.Single(requestLogs, arguments => arguments[0] is LogLevel.Information
            && !ReferenceEquals(arguments, completion));
        Assert.Contains("/unit-failure?diagnostic=value", incoming[2]?.ToString());
    }

    public static TheoryData<string, string> SensitiveFieldCases => new()
    {
        { "password", "Secret123!" },
        { "token", "eyJhbGciOi..." },
        { "secret", "my-secret-value" },
        { "apiKey", "ak_12345" },
        { "accessToken", "access-tok" },
        { "refreshToken", "refresh-tok" },
    };

    [Theory]
    [MemberData(nameof(SensitiveFieldCases))]
    public async Task InvokeAsync_OnSensitiveField_SanitizesValue(string fieldName, string fieldValue)
    {
        // Arrange
        var json = $@"{{""email"":""user@test.com"",""{fieldName}"":""{fieldValue}""}}";
        SetRequestBody(json);

        // Act
        await _middleware.InvokeAsync(_httpContext);

        // Assert
        var bodyLog = GetLoggedBody();
        Assert.NotNull(bodyLog);
        Assert.DoesNotContain(fieldValue, bodyLog);
        Assert.Contains("***", bodyLog);
    }

    [Fact]
    public async Task InvokeAsync_OnNonSensitiveField_PreservesValue()
    {
        // Arrange
        var json = @"{""email"":""user@test.com"",""name"":""John""}";
        SetRequestBody(json);

        // Act
        await _middleware.InvokeAsync(_httpContext);

        // Assert
        var bodyLog = GetLoggedBody();
        Assert.NotNull(bodyLog);
        Assert.Contains("user@test.com", bodyLog);
        Assert.Contains("John", bodyLog);
    }

    [Fact]
    public async Task InvokeAsync_OnSensitiveFieldCaseInsensitive_SanitizesValue()
    {
        // Arrange
        var json = @"{""Password"":""Secret123!""}";
        SetRequestBody(json);

        // Act
        await _middleware.InvokeAsync(_httpContext);

        // Assert
        var bodyLog = GetLoggedBody();
        Assert.NotNull(bodyLog);
        Assert.DoesNotContain("Secret123!", bodyLog);
        Assert.Contains("***", bodyLog);
    }

    [Fact]
    public async Task InvokeAsync_OnSensitiveResponseBody_SanitizesValue()
    {
        // Arrange
        var responseJson = @"{""accessToken"":""eyJhbGci..."",""refreshToken"":""O4LYZZ..."",""expiresAt"":""2026-04-22T21:38:47Z""}";
        RequestDelegate next = ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status200OK;
            var bytes = Encoding.UTF8.GetBytes(responseJson);
            return ctx.Response.Body.WriteAsync(bytes, 0, bytes.Length, CancellationToken.None);
        };
        var middleware = new RequestLoggingMiddleware(next, _logger, NullLoggerFactory.Instance);

        // Act
        await middleware.InvokeAsync(_httpContext);

        // Assert
        var bodyLog = GetLoggedBody("Response body:");
        Assert.NotNull(bodyLog);
        Assert.DoesNotContain("eyJhbGci", bodyLog);
        Assert.DoesNotContain("O4LYZZ", bodyLog);
        Assert.Contains("expiresAt", bodyLog);
    }

    [Fact]
    public async Task InvokeAsync_OnLargeResponse_MasksLogsWithoutChangingContent()
    {
        // Arrange
        var json = "{\"name\":\"" + new string('a', 100_000) + "\",\"password\":\"secret-value\"}";
        var output = (MemoryStream)_httpContext.Response.Body;
        var middleware = new RequestLoggingMiddleware(
            ctx => ctx.Response.WriteAsync(json, CancellationToken.None), _logger,
            NullLoggerFactory.Instance);

        // Act
        await middleware.InvokeAsync(_httpContext);

        // Assert
        var bodyLog = GetLoggedBody("Response body:");
        Assert.NotNull(bodyLog);
        Assert.DoesNotContain("secret-value", bodyLog);
        Assert.Contains("***", bodyLog);
        Assert.Equal(json, Encoding.UTF8.GetString(output.ToArray()));
    }

    [Fact]
    public void MaskingRegex_OnConstruction_HasFiniteTimeout()
    {
        // Arrange
        var field = typeof(RequestLoggingMiddleware).GetField("SensitiveBodyFieldsPattern",
            System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

        // Act
        var regex = Assert.IsType<System.Text.RegularExpressions.Regex>(field?.GetValue(null));

        // Assert
        Assert.InRange(regex.MatchTimeout, TimeSpan.FromMilliseconds(1), TimeSpan.FromSeconds(1));
    }

    private sealed class FailingReadStream(Exception exception) : MemoryStream
    {
        /// <inheritdoc />
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
            => ValueTask.FromException<int>(exception);
    }

    private void SetRequestBody(string body)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        _httpContext.Request.Body = new MemoryStream(bytes);
        _httpContext.Request.ContentLength = bytes.Length;
        _httpContext.Request.ContentType = "application/json";
    }

    private string? GetLoggedBody(string marker = "Request body:")
    {
        var calls = _logger.ReceivedCalls()
            .Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log))
            .Where(c =>
            {
                var args = c.GetArguments();
                return args[0] is LogLevel.Debug
                       && args[2]?.ToString()?.Contains(marker) == true;
            })
            .ToList();

        return calls.FirstOrDefault()?.GetArguments()[2]?.ToString();
    }
}
