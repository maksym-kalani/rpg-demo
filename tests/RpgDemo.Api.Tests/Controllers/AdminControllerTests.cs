using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;
using RpgDemo.Controllers;

namespace RpgDemo.Api.Tests.Controllers;

public class AdminControllerTests
{
    private readonly IAuthService _authService = Substitute.For<IAuthService>();
    private readonly AdminController _controller;

    public AdminControllerTests()
    {
        _controller = new AdminController(_authService);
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
}
