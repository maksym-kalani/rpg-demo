using System.ComponentModel.DataAnnotations;

namespace RpgDemo.Business.Models.Auth;

public class AssignRoleRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = string.Empty;
}