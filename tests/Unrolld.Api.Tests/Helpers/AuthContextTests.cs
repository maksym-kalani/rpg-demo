using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Unrolld.Api.Helpers;
using Unrolld.Business.Models.Auth;

namespace Unrolld.Api.Tests.Helpers;

public class AuthContextTests
{
    private readonly IHttpContextAccessor _httpContextAccessor = Substitute.For<IHttpContextAccessor>();
    private readonly IAuthorizationService _authorizationService = Substitute.For<IAuthorizationService>();
    private readonly AuthContext _authContext;

    public AuthContextTests()
    {
        _authContext = new AuthContext(_httpContextAccessor, _authorizationService);
    }

    [Fact]
    public void UserId_WhenSubClaimPresent_ReturnsClaimValue()
    {
        // Arrange
        var identity = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, "user-1")]);
        _httpContextAccessor.HttpContext.Returns(
            new DefaultHttpContext { User = new ClaimsPrincipal(identity) });

        // Act
        var userId = _authContext.UserId;

        // Assert
        Assert.Equal("user-1", userId);
    }

    [Fact]
    public void UserId_WhenSubClaimMissing_ReturnsNull()
    {
        // Arrange
        _httpContextAccessor.HttpContext.Returns(
            new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) });

        // Act
        var userId = _authContext.UserId;

        // Assert
        Assert.Null(userId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CanModerateAsync_OnHttpContext_ReturnsModeratorPolicyResult(bool allowed)
    {
        // Arrange
        var principal = new ClaimsPrincipal(new ClaimsIdentity());
        _httpContextAccessor.HttpContext.Returns(new DefaultHttpContext { User = principal });
        _authorizationService.AuthorizeAsync(principal, null, AppPolicies.RequireModerator)
            .Returns(allowed ? AuthorizationResult.Success() : AuthorizationResult.Failed());

        // Act
        var result = await _authContext.CanModerateAsync();

        // Assert
        Assert.Equal(allowed, result);
        await _authorizationService.Received(1).AuthorizeAsync(principal, null, AppPolicies.RequireModerator);
    }

    [Fact]
    public void UserId_WhenNoHttpContext_ReturnsNull()
    {
        // Arrange
        _httpContextAccessor.HttpContext.Returns((HttpContext?)null);

        // Act
        var userId = _authContext.UserId;

        // Assert
        Assert.Null(userId);
    }
}
