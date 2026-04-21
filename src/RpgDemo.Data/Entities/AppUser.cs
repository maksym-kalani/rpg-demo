using Microsoft.AspNetCore.Identity;

namespace RpgDemo.Data.Entities;

public class AppUser : IdentityUser
{
    public DateTime CreatedAt { get; set; }
    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
}