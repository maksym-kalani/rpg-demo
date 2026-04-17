using RpgDemo.Business.Models;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Mappers;

public static class GameSystemMapper
{
    public static GameSystemModel ToApiModel(this GameSystem entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Description = entity.Description,
        CoverImageUrl = entity.CoverImageUrl,
        CreatedAt = entity.CreatedAt,
    };

    public static GameSystem ToEntity(this GameSystemModel model) => new()
    {
        Id = model.Id,
        Name = model.Name,
        Description = model.Description,
        CoverImageUrl = model.CoverImageUrl,
        CreatedAt = model.CreatedAt,
    };
}