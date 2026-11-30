using Microsoft.AspNetCore.Identity;

namespace Unrolld.Data.Entities;

public class AppUserRole : IdentityUserRole<string>
{
    public AppUser User { get; set; } = null!;
    public IdentityRole Role { get; set; } = null!;
}
