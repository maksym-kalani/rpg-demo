using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using Unrolld.Business.Constants;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Helpers;
using Unrolld.Business.Interfaces;
using Unrolld.Business.Mappers;
using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.Reviews;
using Unrolld.Data;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Services;

public class ReviewsService(
    AppDbContext dbContext,
    UserManager<AppUser> userManager,
    IAuthContext authContext,
    ILogger<ReviewsService> logger) : IReviewsService
{
    private const int MaxSummaryBatchSize = 100;

    private static readonly SortMap<GameSystemReview> SortMap =
        new SortMap<GameSystemReview>(nameof(GameSystemReview.CreatedAt), SortDirection.Desc, r => r.Id)
            .Add(nameof(GameSystemReview.CreatedAt), r => r.CreatedAt)
            .Add(nameof(GameSystemReview.Score), r => r.Score);

    public async Task<GameSystemReviewResponse> UpsertAsync(UpsertGameSystemReviewRequest request, CancellationToken ct = default)
    {
        var userId = authContext.GetUserIdOrThrow();
        if (request.GameSystemId is not { } gameSystemId || gameSystemId == Guid.Empty)
            throw new BusinessValidationException(StringConstants.ReviewGameSystemIdRequired);

        logger.LogDebug("Saving review for game system {GameSystemId} by user {UserId}", gameSystemId, userId);
        var author = await userManager.FindByIdAsync(userId);
        if (author is null || author.IsDeleted)
            throw new AuthenticationException(StringConstants.AuthenticationRequired);

        if (!await dbContext.GameSystems.AnyAsync(g => g.Id == gameSystemId, ct))
            throw new NotFoundException(string.Format(StringConstants.ReviewGameSystemNotFound, gameSystemId));

        var review = await dbContext.GameSystemReviews.SingleOrDefaultAsync(
            r => r.GameSystemId == gameSystemId && r.UserId == userId, ct);
        var now = DateTime.UtcNow;
        if (review is null)
        {
            review = new GameSystemReview
            {
                Id = Guid.NewGuid(),
                GameSystemId = gameSystemId,
                UserId = userId,
                CreatedAt = now,
            };
            dbContext.GameSystemReviews.Add(review);
        }
        else
        {
            // A replacement must write these fields even if they match the values we read.
            var entry = dbContext.Entry(review);
            entry.Property(r => r.Score).IsModified = true;
            entry.Property(r => r.Body).IsModified = true;
            entry.Property(r => r.UpdatedAt).IsModified = true;
        }

        review.Score = request.Score;
        review.Body = request.Body;
        review.UpdatedAt = now;
        await EnsureSucceededAsync(gameSystemId, ct);

        logger.LogDebug("Saved review {ReviewId}", review.Id);
        return review.ToResponse(author.UserName);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        logger.LogDebug("Deleting review {ReviewId}", id);
        var userId = authContext.GetUserIdOrThrow();
        var review = await dbContext.GameSystemReviews.FindAsync([id], ct);
        if (review is null)
        {
            logger.LogDebug("Review {ReviewId} not found for deletion", id);
            return false;
        }

        if (review.UserId != userId && !await authContext.CanModerateAsync())
            throw new AuthorizationException(StringConstants.CannotDeleteReview);

        dbContext.GameSystemReviews.Remove(review);
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            logger.LogDebug("Review {ReviewId} was already removed", id);
            return false;
        }

        logger.LogDebug("Deleted review {ReviewId}", id);
        return true;
    }

    public async Task<PagedResponse<GameSystemReviewResponse>> QueryAsync(GameSystemReviewQueryRequest request, CancellationToken ct = default)
    {
        logger.LogDebug("Querying reviews page {Page} size {PageSize}", request.Page, request.PageSize);
        IQueryable<GameSystemReview> query = dbContext.GameSystemReviews.AsNoTracking().Include(r => r.User);
        if (request.GameSystemId is { } gameSystemId)
            query = query.Where(r => r.GameSystemId == gameSystemId);
        if (request.UserId is { } userId)
            query = query.Where(r => r.UserId == userId);

        var result = await query.ToPagedResponseAsync(request, SortMap, r => r.ToResponse(r.User.UserName, r.User.IsDeleted), ct);
        logger.LogDebug("Retrieved {Count} of {Total} reviews", result.Items.Count, result.TotalCount);
        return result;
    }

    public async Task<List<GameSystemRatingSummaryResponse>> GetSummariesAsync(IReadOnlyCollection<Guid> gameSystemIds, CancellationToken ct = default)
    {
        logger.LogDebug("Querying rating summaries for {Count} game system IDs", gameSystemIds.Count);
        if (gameSystemIds.Count == 0)
            return [];
        if (gameSystemIds.Count > MaxSummaryBatchSize)
            throw new BusinessValidationException(string.Format(StringConstants.ReviewSummaryBatchTooLarge, MaxSummaryBatchSize));

        var summaries = await dbContext.GameSystemReviews.AsNoTracking()
            .Where(r => gameSystemIds.Contains(r.GameSystemId))
            .GroupBy(r => r.GameSystemId)
            .Select(g => new GameSystemRatingSummaryResponse
            {
                GameSystemId = g.Key,
                AverageScore = g.Average(r => (double)r.Score),
                ReviewCount = g.Count(),
            })
            .ToDictionaryAsync(s => s.GameSystemId, ct);

        logger.LogDebug("Found reviews for {Count} game systems", summaries.Count);
        return gameSystemIds.Select(id => summaries.GetValueOrDefault(id) ?? new GameSystemRatingSummaryResponse
        {
            GameSystemId = id,
        }).ToList();
    }

    private async Task EnsureSucceededAsync(Guid gameSystemId, CancellationToken ct)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "FK_GameSystemReviews_GameSystems_GameSystemId" })
        {
            throw new NotFoundException(string.Format(StringConstants.ReviewGameSystemNotFound, gameSystemId));
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_GameSystemReviews_GameSystemId_UserId" })
        {
            throw new ConflictException(StringConstants.ReviewChangedConcurrently);
        }
    }
}
