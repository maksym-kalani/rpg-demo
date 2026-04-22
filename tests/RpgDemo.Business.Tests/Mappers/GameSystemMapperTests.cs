using RpgDemo.Business.Mappers;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Tests.Mappers;

public class GameSystemMapperTests
{
    [Fact]
    public void ToResponse_OnEntity_MapsAllFields()
    {
        // Arrange
        var entity = new GameSystem
        {
            Id = Guid.NewGuid(),
            Name = "D&D 5e",
            Description = "Fantasy RPG",
            CoverImageUrl = "https://example.com/cover.png",
            CreatedAt = new DateTime(2025, 1, 15, 10, 30, 0, DateTimeKind.Utc),
        };

        // Act
        var result = entity.ToResponse();

        // Assert
        Assert.Equal(entity.Id, result.Id);
        Assert.Equal(entity.Name, result.Name);
        Assert.Equal(entity.Description, result.Description);
        Assert.Equal(entity.CoverImageUrl, result.CoverImageUrl);
        Assert.Equal(entity.CreatedAt, result.CreatedAt);
    }
}
