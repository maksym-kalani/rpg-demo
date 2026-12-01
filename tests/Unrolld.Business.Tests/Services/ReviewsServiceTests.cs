using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Models.Reviews;
using Unrolld.Business.Services;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Tests.Services;

public class ReviewsServiceTests : IDisposable
{
    private readonly AppDbContext _context = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options);
    private readonly IAuthContext _authContext = Substitute.For<IAuthContext>();
    private readonly UserManager<AppUser> _userManager;
    private readonly ReviewsService _service;

    public ReviewsServiceTests()
    {
        var userStore = Substitute.For<IUserStore<AppUser>>();
        _userManager = Substitute.For<UserManager<AppUser>>(
            userStore, null, null, null, null, null, null, null, null);
        _service = new ReviewsService(_context, _userManager, _authContext, NullLogger<ReviewsService>.Instance);
    }

    public void Dispose() => _context.Dispose();

    [Fact]
    public async Task UpsertAsync_OnFirstReview_CreatesReviewForCaller()
    {
        // Arrange
        var system = Guid.NewGuid();
        await SeedAsync(Review(system, "bob", 2), Review(Guid.NewGuid(), "alice", 5));
        _authContext.UserId.Returns("alice");

        // Act
        var response = await _service.UpsertAsync(new UpsertGameSystemReviewRequest { GameSystemId = system, Score = 4, Body = "Good game" });

        // Assert
        var saved = await _context.GameSystemReviews.SingleAsync(r => r.GameSystemId == system && r.UserId == "alice");
        Assert.Equal(saved.Id, response.Id);
        Assert.Equal("alice-name", response.UserName);
        Assert.False(response.IsAuthorDeleted);
        Assert.Equal(4, saved.Score);
        Assert.Equal("Good game", saved.Body);
        Assert.Equal(saved.CreatedAt, saved.UpdatedAt);
    }

    [Fact]
    public async Task UpsertAsync_OnExistingReview_ReplacesContentWithoutChangingIdentity()
    {
        // Arrange
        var system = Guid.NewGuid();
        var review = Review(system, "alice", 5);
        review.Body = "Old review";
        await SeedAsync(review);
        _authContext.UserId.Returns("alice");

        // Act
        var response = await _service.UpsertAsync(new UpsertGameSystemReviewRequest { GameSystemId = system, Score = 3 });

        // Assert
        var saved = await _context.GameSystemReviews.SingleAsync();
        Assert.Equal(review.Id, response.Id);
        Assert.Equal(DateTime.UnixEpoch, response.CreatedAt);
        Assert.True(response.UpdatedAt > response.CreatedAt);
        Assert.Equal(3, saved.Score);
        Assert.Null(saved.Body);
    }

    [Fact]
    public async Task UpsertAsync_OnUnknownSystem_ThrowsNotFoundException()
    {
        // Arrange
        await SeedAsync(Review(Guid.NewGuid(), "alice", 5));
        _authContext.UserId.Returns("alice");
        var request = new UpsertGameSystemReviewRequest { GameSystemId = Guid.NewGuid(), Score = 3 };

        // Act / Assert
        await Assert.ThrowsAsync<NotFoundException>(() => _service.UpsertAsync(request));
    }

    [Fact]
    public async Task UpsertAsync_OnDeletedAuthor_RejectsWrite()
    {
        // Arrange
        var system = Guid.NewGuid();
        await SeedAsync(Review(system, "alice", 5));
        _authContext.UserId.Returns("alice");
        await MarkAuthorDeletedAsync("alice");
        var request = new UpsertGameSystemReviewRequest { GameSystemId = system, Score = 3 };

        // Act / Assert
        await Assert.ThrowsAsync<AuthenticationException>(() => _service.UpsertAsync(request));
        Assert.Equal(5, (await _context.GameSystemReviews.SingleAsync()).Score);
    }

    [Theory]
    [InlineData("alice", false, true)]
    [InlineData("bob", false, false)]
    [InlineData("bob", true, true)]
    public async Task DeleteAsync_OnOwnerOrModerator_DeletesOnlyTheAddressedReview(string caller, bool canModerate, bool canDelete)
    {
        // Arrange
        var system = Guid.NewGuid();
        var review = Review(system, "alice", 5);
        var other = Review(system, "bob", 3);
        await SeedAsync(review, other);
        _authContext.UserId.Returns(caller);
        _authContext.CanModerateAsync().Returns(canModerate);

        // Act / Assert
        if (canDelete)
            Assert.True(await _service.DeleteAsync(review.Id));
        else
            await Assert.ThrowsAsync<AuthorizationException>(() => _service.DeleteAsync(review.Id));

        Assert.Equal(!canDelete, await _context.GameSystemReviews.AnyAsync(r => r.Id == review.Id));
        Assert.True(await _context.GameSystemReviews.AnyAsync(r => r.Id == other.Id));
        await _authContext.Received(caller == review.UserId ? 0 : 1).CanModerateAsync();
    }

    [Fact]
    public async Task DeleteAsync_OnMissingReview_ReturnsFalse()
    {
        // Arrange
        _authContext.UserId.Returns("alice");

        // Act
        var deleted = await _service.DeleteAsync(Guid.NewGuid());

        // Assert
        Assert.False(deleted);
    }

    [Fact]
    public async Task QueryAsync_OnCombinedFilters_ReturnsOnlyMatchingReviewIncludingCaller()
    {
        // Arrange
        var system = Guid.NewGuid();
        var mine = Review(system, "alice", 4);
        _authContext.UserId.Returns("alice");
        await SeedAsync(mine, Review(system, "bob", 1), Review(Guid.NewGuid(), "alice", 5));

        // Act
        var page = await _service.QueryAsync(new GameSystemReviewQueryRequest { GameSystemId = system, UserId = "alice" });

        // Assert
        var review = Assert.Single(page.Items);
        Assert.Equal(mine.Id, review.Id);
        Assert.Equal("alice-name", review.UserName);
        Assert.Equal(1, page.TotalCount);
    }

    [Fact]
    public async Task QueryAsync_OnDeletedAuthor_ReturnsStoredUsernameAndDeletedFlag()
    {
        // Arrange
        var system = Guid.NewGuid();
        var original = Review(system, "alice", 5);
        original.Body = "A retained review";
        await SeedAsync(original);
        await MarkAuthorDeletedAsync("alice");

        // Act
        var page = await _service.QueryAsync(new GameSystemReviewQueryRequest { UserId = "alice" });
        var summaries = await _service.GetSummariesAsync([system]);

        // Assert
        var review = Assert.Single(page.Items);
        Assert.Equal(original.Id, review.Id);
        Assert.Equal(original.Body, review.Body);
        Assert.True(review.IsAuthorDeleted);
        Assert.Equal("deleted-user-alice", review.UserName);
        var summary = Assert.Single(summaries);
        Assert.Equal(1, summary.ReviewCount);
        Assert.Equal(5d, summary.AverageScore);
    }

    [Fact]
    public async Task QueryAsync_OnUnknownSystem_ReturnsEmptyPage()
    {
        // Arrange
        await SeedAsync(Review(Guid.NewGuid(), "alice", 4));

        // Act
        var page = await _service.QueryAsync(new GameSystemReviewQueryRequest { GameSystemId = Guid.NewGuid() });

        // Assert
        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task QueryAsync_OnTiedScores_PagesByIdAndDefaultsToNewestFirst()
    {
        // Arrange
        var system = Guid.NewGuid();
        var alice = Review(system, "alice", 2);
        var bob = Review(system, "bob", 2);
        var carol = Review(system, "carol", 5);
        carol.CreatedAt = alice.CreatedAt.AddDays(1);
        await SeedAsync(alice, bob, carol);

        // Act
        var byDate = await _service.QueryAsync(new GameSystemReviewQueryRequest { PageSize = 1 });
        var byScore = await _service.QueryAsync(new GameSystemReviewQueryRequest { PageSize = 1, Page = 2, SortBy = "score" });

        // Assert
        Assert.Equal(carol.Id, Assert.Single(byDate.Items).Id);
        Assert.Equal(new[] { alice.Id, bob.Id }.Max(), Assert.Single(byScore.Items).Id);
        Assert.Equal(3, byScore.TotalCount);
    }

    [Fact]
    public async Task GetSummariesAsync_OnMixedIds_PreservesOrderAndDuplicatesWithEmptySummaries()
    {
        // Arrange
        var rated = Guid.NewGuid();
        var unrated = Guid.NewGuid();
        var unknown = Guid.NewGuid();
        await SeedAsync(Review(rated, "alice", 5), Review(rated, "bob", 2));
        _context.GameSystems.Add(new GameSystem { Id = unrated, Name = "Unrated" });
        await _context.SaveChangesAsync();

        // Act
        var summaries = await _service.GetSummariesAsync([unknown, rated, unrated, rated]);

        // Assert
        Assert.Equal(
            [(unknown, 0d, 0), (rated, 3.5, 2), (unrated, 0d, 0), (rated, 3.5, 2)],
            summaries.Select(s => (s.GameSystemId, s.AverageScore, s.ReviewCount)));
    }

    [Fact]
    public async Task GetSummariesAsync_OnEmptyBatch_ReturnsNoSummaries()
    {
        // Arrange / Act
        var summaries = await _service.GetSummariesAsync([]);

        // Assert
        Assert.Empty(summaries);
    }

    [Fact]
    public async Task GetSummariesAsync_OnMoreThan100RepeatedIds_RejectsBatch()
    {
        // Arrange
        var ids = Enumerable.Repeat(Guid.NewGuid(), 101).ToArray();

        // Act / Assert
        await Assert.ThrowsAsync<BusinessValidationException>(() => _service.GetSummariesAsync(ids));
    }

    private async Task SeedAsync(params GameSystemReview[] reviews)
    {
        _context.GameSystems.AddRange(reviews.Select(r => r.GameSystemId).Distinct()
            .Select(id => new GameSystem { Id = id, Name = $"System {id}" }));
        foreach (var userId in reviews.Select(r => r.UserId).Distinct())
        {
            var author = new AppUser { Id = userId, UserName = $"{userId}-name" };
            _context.Users.Add(author);
            _userManager.FindByIdAsync(userId).Returns(author);
        }
        _context.GameSystemReviews.AddRange(reviews);
        await _context.SaveChangesAsync();
    }

    private async Task MarkAuthorDeletedAsync(string userId)
    {
        var author = await _context.Users.SingleAsync(u => u.Id == userId);
        author.UserName = $"deleted-user-{userId}";
        author.DeletedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
    }

    private static GameSystemReview Review(Guid systemId, string userId, int score) => new()
    {
        Id = Guid.NewGuid(),
        GameSystemId = systemId,
        UserId = userId,
        Score = score,
        CreatedAt = DateTime.UnixEpoch,
        UpdatedAt = DateTime.UnixEpoch,
    };
}
