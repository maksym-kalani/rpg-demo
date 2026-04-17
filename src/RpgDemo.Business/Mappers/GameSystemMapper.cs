using RpgDemo.Data.Entities;
using RpgDemo.Business.Models.GameSystem;

namespace RpgDemo.Business.Mappers;

public static class GameSystemMapper
{
    public static GameSystemResponse ToResponse(this GameSystem entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Description = entity.Description,
        CoverImageUrl = entity.CoverImageUrl,
        CreatedAt = entity.CreatedAt,
    };
}