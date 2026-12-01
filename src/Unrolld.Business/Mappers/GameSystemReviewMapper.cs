using Unrolld.Business.Models.Reviews;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Mappers;

public static class GameSystemReviewMapper
{
    public static GameSystemReviewResponse ToResponse(this GameSystemReview entity, string? userName, bool isAuthorDeleted = false) => new()
    {
        Id = entity.Id,
        GameSystemId = entity.GameSystemId,
        UserId = entity.UserId,
        UserName = userName ?? string.Empty,
        IsAuthorDeleted = isAuthorDeleted,
        Score = entity.Score,
        Body = entity.Body,
        CreatedAt = entity.CreatedAt,
        UpdatedAt = entity.UpdatedAt,
    };
}
