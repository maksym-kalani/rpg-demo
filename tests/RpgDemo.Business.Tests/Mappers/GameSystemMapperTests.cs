using RpgDemo.Business.Mappers;
using RpgDemo.Business.Models;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Tests.Mappers;

public class GameSystemMapperTests
{
    [Fact]
    public void ToApiModel_WhenCalled_MapsAllProperties()
    {
        var entity = new GameSystem
        {
            Id = Guid.NewGuid(),
            Name = "D&D 5e",
            Description = "Fantasy RPG",
            CoverImageUrl = "https://example.com/cover.png",
            CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
        };

        var model = entity.ToApiModel();

        Assert.Equal(entity.Id, model.Id);
        Assert.Equal(entity.Name, model.Name);
        Assert.Equal(entity.Description, model.Description);
        Assert.Equal(entity.CoverImageUrl, model.CoverImageUrl);
        Assert.Equal(entity.CreatedAt, model.CreatedAt);
    }

    [Fact]
    public void ToEntity_WhenCalled_MapsAllProperties()
    {
        var model = new GameSystemModel
        {
            Id = Guid.NewGuid(),
            Name = "Pathfinder 2e",
            Description = "Tactical RPG",
            CoverImageUrl = "https://example.com/pf2e.png",
            CreatedAt = new DateTime(2025, 6, 15, 0, 0, 0, DateTimeKind.Utc),
        };

        var entity = model.ToEntity();

        Assert.Equal(model.Id, entity.Id);
        Assert.Equal(model.Name, entity.Name);
        Assert.Equal(model.Description, entity.Description);
        Assert.Equal(model.CoverImageUrl, entity.CoverImageUrl);
        Assert.Equal(model.CreatedAt, entity.CreatedAt);
    }
}