using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Bans;
using RpgDemo.Business.Models.Common;
using RpgDemo.Controllers;

namespace RpgDemo.Api.Tests.Controllers;

public class BansControllerTests
{
    private readonly IBansService _service = Substitute.For<IBansService>();
    private readonly BansController _controller;

    public BansControllerTests()
    {
        _controller = new BansController(_service);
    }

    [Fact]
    public async Task Ban_OnSuccess_ReturnsNoContent_PassesUserToService()
    {
        // Arrange
        var request = new BanUserRequest { UserId = "user-1", Reason = "bad" };
        SetUser("mod-1");

        // Act
        var result = await _controller.Ban(request, CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(result);
        await _service.Received(1).BanUserAsync(_controller.User, request, CancellationToken.None);
    }

    [Fact]
    public async Task Unban_OnSuccess_ReturnsNoContent_PassesUserToService()
    {
        // Arrange
        var request = new UnbanUserRequest { UserId = "user-1", UnbanReason = "appeal" };
        SetUser("mod-1");

        // Act
        var result = await _controller.Unban(request, CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(result);
        await _service.Received(1).UnbanUserAsync(_controller.User, request, CancellationToken.None);
    }

    [Fact]
    public async Task Query_PassesRequestThrough_ReturnsEnvelopeFromService()
    {
        // Arrange
        var request = new BanQueryRequest { TargetUserId = "user-1", ActiveOnly = true };
        var expected = new PagedResponse<UserBanResponse>
        {
            Items = [new() { Id = Guid.NewGuid(), UserId = "user-1", UserEmail = "user@example.com", Reason = "bad" }],
            Page = 1,
            PageSize = 20,
            TotalCount = 1,
        };
        _service.QueryAsync(request, CancellationToken.None).Returns(expected);

        // Act
        var result = await _controller.Query(request, CancellationToken.None);

        // Assert
        Assert.Same(expected, result.Value);
        await _service.Received(1).QueryAsync(request, CancellationToken.None);
    }

    private void SetUser(string? userId)
    {
        var identity = userId is null
            ? new ClaimsIdentity()
            : new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, userId)]);

        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
    }
}
