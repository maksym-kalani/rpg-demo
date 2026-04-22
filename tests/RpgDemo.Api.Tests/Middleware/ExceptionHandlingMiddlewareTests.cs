using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using RpgDemo.Business.Exceptions;
using RpgDemo.Middleware;
using AuthenticationException = RpgDemo.Business.Exceptions.AuthenticationException;

namespace RpgDemo.Api.Tests.Middleware;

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
        Assert.StartsWith("application/json", _httpContext.Response.ContentType);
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
