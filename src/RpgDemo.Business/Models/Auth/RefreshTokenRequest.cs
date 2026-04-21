using System.ComponentModel.DataAnnotations;

namespace RpgDemo.Business.Models.Auth;

public class RefreshTokenRequest
{
    [Required]
    public string RefreshToken { get; set; } = string.Empty;

    /// <summary>
    /// Set server-side from JWT claims. Not deserialized from the request body.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? UserId { get; set; }
}