using System.ComponentModel.DataAnnotations;

namespace Unrolld.Business.Models.Auth;

public class LoginRequest
{
    [Required]
    [MaxLength(256)]
    public string UserName { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}
