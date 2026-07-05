using System.ComponentModel.DataAnnotations;

namespace RpgDemo.Business.Models.Bans;

public class BanUserRequest
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    public DateTime? BannedUntil { get; set; }
}
