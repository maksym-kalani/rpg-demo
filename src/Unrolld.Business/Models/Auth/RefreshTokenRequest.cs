using System.ComponentModel.DataAnnotations;

namespace Unrolld.Business.Models.Auth;

public class RefreshTokenRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public string? UserId { get; set; }
}
