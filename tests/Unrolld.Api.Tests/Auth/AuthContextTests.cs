using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Unrolld.Api.Auth;

namespace Unrolld.Api.Tests.Auth;

public class AuthContextTests
{
    private readonly IHttpContextAccessor _httpContextAccessor = Substitute.For<IHttpContextAccessor>();
    private readonly AuthContext sut;

    public AuthContextTests()
    {
        sut = new AuthContext(_httpContextAccessor);
    }

    [Fact]
    public void UserId_OnSubjectClaim_ReturnsClaimValue()
    {
        // Arrange
        var identity = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, "user-1")]);
        _httpContextAccessor.HttpContext.Returns(
            new DefaultHttpContext { User = new ClaimsPrincipal(identity) });

        // Act
        var userId = sut.UserId;

        // Assert
        Assert.Equal("user-1", userId);
    }

    [Fact]
    public void UserId_OnMissingSubjectClaim_ReturnsNull()
    {
        // Arrange
        _httpContextAccessor.HttpContext.Returns(
            new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) });

        // Act
        var userId = sut.UserId;

        // Assert
        Assert.Null(userId);
    }

    [Fact]
    public void UserId_OnMissingHttpContext_ReturnsNull()
    {
        // Arrange
        _httpContextAccessor.HttpContext.Returns((HttpContext?)null);

        // Act
        var userId = sut.UserId;

        // Assert
        Assert.Null(userId);
    }
}
