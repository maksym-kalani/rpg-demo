using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.Auth;
using Unrolld.Business.Models.Reviews;
using Unrolld.Controllers;

namespace Unrolld.Api.Tests.Controllers;

public class ReviewsControllerTests
{
    private readonly IReviewsService _service = Substitute.For<IReviewsService>();
    private readonly ReviewsController _controller;

    public ReviewsControllerTests()
    {
        _controller = new ReviewsController(_service);
    }

    [Fact]
    public void Controller_RequiresUserPolicy()
    {
        // Arrange & Act
        var authorize = typeof(ReviewsController).GetCustomAttribute<AuthorizeAttribute>();

        // Assert
        Assert.NotNull(authorize);
        Assert.Equal(AppPolicies.RequireUser, authorize.Policy);
    }

    [Fact]
    public async Task Upsert_OnSuccess_ReturnsSavedReview()
    {
        // Arrange
        var request = new UpsertGameSystemReviewRequest { GameSystemId = Guid.NewGuid(), Score = 4 };
        var response = new GameSystemReviewResponse { Id = Guid.NewGuid(), Score = 4 };
        _service.UpsertAsync(request, CancellationToken.None).Returns(response);

        // Act
        var result = await _controller.Upsert(request, CancellationToken.None);

        // Assert
        Assert.Same(response, result.Value);
    }

    [Theory]
    [InlineData(true, typeof(NoContentResult))]
    [InlineData(false, typeof(NotFoundResult))]
    public async Task Delete_OnServiceResult_ReturnsExpectedStatus(bool deleted, Type expected)
    {
        // Arrange
        var id = Guid.NewGuid();
        _service.DeleteAsync(id, CancellationToken.None).Returns(deleted);

        // Act
        var result = await _controller.Delete(id, CancellationToken.None);

        // Assert
        Assert.IsType(expected, result);
    }
}
