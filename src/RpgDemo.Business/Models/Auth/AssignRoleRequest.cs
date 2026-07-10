using System.ComponentModel.DataAnnotations;

namespace RpgDemo.Business.Models.Auth;

public class AssignRoleRequest
{
    [Required]
    [MaxLength(256)]
    public string UserName { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = string.Empty;
}