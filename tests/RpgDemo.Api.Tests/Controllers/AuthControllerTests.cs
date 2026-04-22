using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;
using RpgDemo.Controllers;

namespace RpgDemo.Api.Tests.Controllers;

public class AuthControllerTests
{
    private readonly IAuthService _authService = Substitute.For<IAuthService>();
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        _controller = new AuthController(_authService);
    }

    private static AuthResponse MakeAuthResponse() => new()
    {
        AccessToken = "access-token",
        RefreshToken = "refresh-token",
        ExpiresAt = DateTime.UtcNow.AddHours(1),
    };

    [Fact]
    public async Task Register_OnSuccess_Returns201WithResponse()
    {
        // Arrange
        var request = new RegisterRequest { Email = "test@example.com", Password = "Password1!" };
        var expected = MakeAuthResponse();
        _authService.RegisterAsync(request).Returns(expected);

        // Act
        var result = await _controller.Register(request);

        // Assert
        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status201Created, objectResult.StatusCode);
        Assert.Same(expected, objectResult.Value);
    }

    [Fact]
    public async Task Login_OnSuccess_Returns200WithResponse()
    {
        // Arrange
        var request = new LoginRequest { Email = "test@example.com", Password = "Password1!" };
        var expected = MakeAuthResponse();
        _authService.LoginAsync(request).Returns(expected);

        // Act
        var result = await _controller.Login(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(expected, okResult.Value);
    }

    [Fact]
    public async Task Refresh_OnSuccess_Returns200WithResponse()
    {
        // Arrange
        var request = new RefreshTokenRequest { RefreshToken = "some-token" };
        var expected = MakeAuthResponse();
        _authService.RefreshTokenAsync(request).Returns(expected);

        // Act
        var result = await _controller.Refresh(request);

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(expected, okResult.Value);
    }

    [Fact]
    public async Task AssignRole_OnSuccess_ReturnsNoContent()
    {
        // Arrange
        var request = new AssignRoleRequest { Email = "test@example.com", Role = AppRoles.Admin };

        // Act
        var result = await _controller.AssignRole(request);

        // Assert
        Assert.IsType<NoContentResult>(result);
        await _authService.Received(1).AssignRoleAsync(request);
    }

    [Fact]
    public async Task Revoke_OnValidUser_ReturnsNoContent()
    {
        // Arrange
        var userId = Guid.NewGuid().ToString();
        var request = new RefreshTokenRequest { RefreshToken = "some-token" };

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId),
                ]))
            }
        };

        // Act
        var result = await _controller.Revoke(request);

        // Assert
        Assert.IsType<NoContentResult>(result);
        Assert.Equal(userId, request.UserId);
        await _authService.Received(1).RevokeRefreshTokenAsync(request);
    }

    [Fact]
    public async Task Revoke_OnMissingUserId_ThrowsAuthenticationException()
    {
        // Arrange
        var request = new RefreshTokenRequest { RefreshToken = "some-token" };

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity())
            }
        };

        // Act & Assert
        await Assert.ThrowsAsync<Business.Exceptions.AuthenticationException>(
            () => _controller.Revoke(request));
    }
}
