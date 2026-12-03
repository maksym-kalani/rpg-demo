using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using NSubstitute;
using Unrolld.Api.Helpers;

namespace Unrolld.Api.Tests.Helpers;

public class AuthContextTests
{
    private readonly IHttpContextAccessor _httpContextAccessor = Substitute.For<IHttpContextAccessor>();
    private readonly AuthContext _authContext;

    public AuthContextTests()
    {
        _authContext = new AuthContext(_httpContextAccessor);
    }

    [Fact]
    public void UserId_WhenSubClaimPresent_ReturnsClaimValue()
    {
        var identity = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, "user-1")]);
        _httpContextAccessor.HttpContext.Returns(
            new DefaultHttpContext { User = new ClaimsPrincipal(identity) });

        var userId = _authContext.UserId;

        Assert.Equal("user-1", userId);
    }

    [Fact]
    public void UserId_WhenSubClaimMissing_ReturnsNull()
    {
        _httpContextAccessor.HttpContext.Returns(
            new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) });

        var userId = _authContext.UserId;

        Assert.Null(userId);
    }

    [Fact]
    public void UserId_WhenNoHttpContext_ReturnsNull()
    {
        _httpContextAccessor.HttpContext.Returns((HttpContext?)null);

        var userId = _authContext.UserId;

        Assert.Null(userId);
    }
}
