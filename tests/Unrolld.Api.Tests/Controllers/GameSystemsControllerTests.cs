using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Unrolld.Api.Helpers;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.Auth;
using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.GameSystem;
using Unrolld.Controllers;

namespace Unrolld.Api.Tests.Controllers;

public class GameSystemsControllerTests
{
    private readonly IGameSystemService _service = Substitute.For<IGameSystemService>();
    private readonly GameSystemsController _controller;

    public GameSystemsControllerTests()
    {
        _controller = new GameSystemsController(_service);
    }

    [Fact]
    public async Task GetAll_PassesRequestThrough_ReturnsEnvelopeFromService()
    {
        // Arrange
        var request = new GameSystemQueryRequest { Page = 2, PageSize = 10, Name = "d" };
        var expected = new PagedResponse<GameSystemResponse>
        {
            Items = [new() { Id = Guid.NewGuid(), Name = "D&D 5e" }],
            Page = 2,
            PageSize = 10,
            TotalCount = 11,
        };
        _service.GetAllAsync(request, Arg.Any<CancellationToken>()).Returns(expected);

        // Act
        var result = await _controller.GetAll(request, default);

        // Assert
        Assert.Same(expected, result.Value);
        await _service.Received(1).GetAllAsync(request, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetById_OnFound_ReturnsItem()
    {
        // Arrange
        var id = Guid.NewGuid();
        var expected = new GameSystemResponse { Id = id, Name = "D&D 5e" };
        _service.GetByIdAsync(id, Arg.Any<CancellationToken>()).Returns(expected);

        // Act
        var result = await _controller.GetById(id, default);

        // Assert
        Assert.Equal("D&D 5e", result.Value!.Name);
    }

    [Fact]
    public async Task GetById_OnNotFound_ReturnsNotFound()
    {
        // Arrange
        _service.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((GameSystemResponse?)null);

        // Act
        var result = await _controller.GetById(Guid.NewGuid(), default);

        // Assert
        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task Create_OnSuccess_ReturnsCreatedAtAction()
    {
        // Arrange
        var request = new CreateGameSystemRequest { Name = "Shadowrun" };
        var created = new GameSystemResponse { Id = Guid.NewGuid(), Name = "Shadowrun" };
        _service.CreateAsync(request, Arg.Any<CancellationToken>()).Returns(created);

        // Act
        var result = await _controller.Create(request, default);

        // Assert
        var createdResult = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(nameof(GameSystemsController.GetById), createdResult.ActionName);
        var response = Assert.IsType<GameSystemResponse>(createdResult.Value);
        Assert.Equal("Shadowrun", response.Name);
    }

    [Fact]
    public async Task Update_OnFound_ReturnsUpdatedItem()
    {
        // Arrange
        var id = Guid.NewGuid();
        var request = new UpdateGameSystemRequest { Name = "Updated" };
        var updated = new GameSystemResponse { Id = id, Name = "Updated" };
        _service.UpdateAsync(id, request, Arg.Any<CancellationToken>()).Returns(updated);

        // Act
        var result = await _controller.Update(id, request, default);

        // Assert
        Assert.Equal("Updated", result.Value!.Name);
    }

    [Fact]
    public async Task Update_OnNotFound_ReturnsNotFound()
    {
        // Arrange
        _service.UpdateAsync(Arg.Any<Guid>(), Arg.Any<UpdateGameSystemRequest>(), Arg.Any<CancellationToken>())
            .Returns((GameSystemResponse?)null);

        // Act
        var result = await _controller.Update(Guid.NewGuid(), new UpdateGameSystemRequest { Name = "X" }, default);

        // Assert
        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Theory]
    [InlineData(nameof(GameSystemsController.Create))]
    [InlineData(nameof(GameSystemsController.Update))]
    public void WriteAction_OnAuthorizationMetadata_RequiresModeratorPolicy(string action)
    {
        // Arrange
        var method = typeof(GameSystemsController).GetMethod(action)!;

        // Act
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        // Assert
        Assert.NotNull(authorize);
        Assert.Equal(AppPolicies.RequireModerator, authorize.Policy);
    }

    [Theory]
    [InlineData(nameof(GameSystemsController.Create), AppRoles.User, false)]
    [InlineData(nameof(GameSystemsController.Create), AppRoles.Moderator, true)]
    [InlineData(nameof(GameSystemsController.Create), AppRoles.Admin, true)]
    [InlineData(nameof(GameSystemsController.Create), null, false)]
    [InlineData(nameof(GameSystemsController.Update), AppRoles.User, false)]
    [InlineData(nameof(GameSystemsController.Update), AppRoles.Moderator, true)]
    [InlineData(nameof(GameSystemsController.Update), AppRoles.Admin, true)]
    [InlineData(nameof(GameSystemsController.Update), null, false)]
    public async Task WriteAction_OnCallerRole_UsesStaffOnlyPolicy(string action, string? role, bool expected)
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationPolicies();
        using var provider = services.BuildServiceProvider();
        var policies = provider.GetRequiredService<IAuthorizationPolicyProvider>();
        var attributes = typeof(GameSystemsController).GetCustomAttributes<AuthorizeAttribute>()
            .Concat(typeof(GameSystemsController).GetMethod(action)!.GetCustomAttributes<AuthorizeAttribute>());
        var policy = await AuthorizationPolicy.CombineAsync(policies, attributes);
        Assert.NotNull(policy);
        Claim[] claims = role is null ? [] : [new Claim(ClaimTypes.Role, role)];
        var caller = new ClaimsPrincipal(new ClaimsIdentity(claims, "unit-test"));

        // Act
        var result = await provider.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(caller, resource: null, policy);

        // Assert
        Assert.Equal(expected, result.Succeeded);
    }

    [Fact]
    public void Delete_RequiresAdminPolicy()
    {
        // Arrange
        var method = typeof(GameSystemsController).GetMethod(nameof(GameSystemsController.Delete))!;

        // Act
        var authorize = method.GetCustomAttribute<AuthorizeAttribute>();

        // Assert
        Assert.NotNull(authorize);
        Assert.Equal(AppPolicies.RequireAdmin, authorize.Policy);
    }

    [Fact]
    public async Task Delete_OnSuccess_ReturnsNoContent()
    {
        // Arrange
        var id = Guid.NewGuid();
        _service.DeleteAsync(id, Arg.Any<CancellationToken>()).Returns(true);

        // Act
        var result = await _controller.Delete(id, default);

        // Assert
        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task Delete_OnNotFound_ReturnsNotFound()
    {
        // Arrange
        _service.DeleteAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);

        // Act
        var result = await _controller.Delete(Guid.NewGuid(), default);

        // Assert
        Assert.IsType<NotFoundResult>(result);
    }
}
