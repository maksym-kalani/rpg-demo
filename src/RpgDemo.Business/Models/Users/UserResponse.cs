namespace RpgDemo.Business.Models.Users;

public class UserResponse
{
    public string Id { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public IReadOnlyList<string> Roles { get; set; } = [];
    public bool IsBanned { get; set; }
    public bool IsDeleted { get; set; }
}
