using RpgDemo.Business.Models.Bans;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Mappers;

public static class UserBanMapper
{
    public static UserBanResponse ToResponse(this UserBan entity) => new()
    {
        Id = entity.Id,
        UserId = entity.UserId,
        UserEmail = entity.User.Email ?? string.Empty,
        BannedAt = entity.BannedAt,
        BannedUntil = entity.BannedUntil,
        Reason = entity.Reason,
        BannedByEmail = entity.BannedByUser?.Email,
        UnbannedAt = entity.UnbannedAt,
        UnbannedByEmail = entity.UnbannedByUser?.Email,
        UnbanReason = entity.UnbanReason,
        IsActive = entity.IsActive,
    };
}
