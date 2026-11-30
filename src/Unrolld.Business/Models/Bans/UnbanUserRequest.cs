using System.ComponentModel.DataAnnotations;

namespace Unrolld.Business.Models.Bans;

public class UnbanUserRequest
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? UnbanReason { get; set; }
}
