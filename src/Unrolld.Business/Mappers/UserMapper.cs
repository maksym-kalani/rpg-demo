using Unrolld.Business.Models.Users;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Mappers;

public static class UserMapper
{
    public static UserResponse ToResponse(this AppUser entity, bool isBanned) => new()
    {
        Id = entity.Id,
        UserName = entity.UserName ?? string.Empty,
        Email = entity.Email ?? string.Empty,
        CreatedAt = entity.CreatedAt,
        Roles = entity.UserRoles.Select(ur => ur.Role.Name!).ToList(),
        IsBanned = isBanned,
        IsDeleted = entity.IsDeleted,
    };
}
