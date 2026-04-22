using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.GameSystem;
using RpgDemo.Controllers;

namespace RpgDemo.Api.Tests.Controllers;

public class GameSystemsControllerTests
{
    private readonly IGameSystemService _service = Substitute.For<IGameSystemService>();
    private readonly GameSystemsController _controller;

    public GameSystemsControllerTests()
    {
        _controller = new GameSystemsController(_service);
    }

    [Fact]
    public async Task GetAll_OnSuccess_ReturnsListFromService()
    {
        // Arrange
        var expected = new List<GameSystemResponse>
        {
            new() { Id = Guid.NewGuid(), Name = "D&D 5e" },
            new() { Id = Guid.NewGuid(), Name = "Pathfinder 2e" },
        };
        _service.GetAllAsync(1, 20, Arg.Any<CancellationToken>()).Returns(expected);

        // Act
        var result = await _controller.GetAll();

        // Assert
        Assert.Equal(2, result.Value!.Count);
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
