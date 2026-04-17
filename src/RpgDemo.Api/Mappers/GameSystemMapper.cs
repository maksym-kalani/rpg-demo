using RpgDemo.Data.Entities;
using RpgDemo.Models;

namespace RpgDemo.Mappers;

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