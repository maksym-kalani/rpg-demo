using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.Auth;
using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.Users;
using Unrolld.Controllers;

namespace Unrolld.Api.Tests.Controllers;

public class UsersControllerTests
{
    private readonly IUsersService _service = Substitute.For<IUsersService>();
    private readonly UsersController _controller;

    public UsersControllerTests()
    {
        _controller = new UsersController(_service);
    }

    [Fact]
    public async Task Query_PassesRequestThrough_ReturnsEnvelopeFromService()
    {
        // Arrange
        var request = new UserQueryRequest { Search = "alice", Role = "Moderator", IsBanned = false };
        var expected = new PagedResponse<UserResponse>
        {
            Items = [new() { Id = "user-1", UserName = "alice", Email = "alice@example.com" }],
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

    [Fact]
    public async Task Delete_PassesIdThrough_ReturnsNoContent()
    {
        // Act
        var result = await _controller.Delete("user-1", CancellationToken.None);

        // Assert
        Assert.IsType<NoContentResult>(result);
        await _service.Received(1).DeleteAsync("user-1", CancellationToken.None);
    }

    [Fact]
    public void Delete_IsRestrictedToAdminPolicy()
    {
        // Arrange
        var method = typeof(UsersController).GetMethod(nameof(UsersController.Delete))!;

        // Act
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        // Assert
        Assert.NotNull(authorize);
        Assert.Equal(AppPolicies.RequireAdmin, authorize.Policy);
    }

    [Fact]
    public void Controller_IsAvailableToEveryRole()
    {
        // Arrange & Act
        var authorize = typeof(UsersController).GetCustomAttribute<AuthorizeAttribute>();

        // Assert
        Assert.NotNull(authorize);
        Assert.Equal(AppPolicies.RequireUser, authorize.Policy);
    }
}
