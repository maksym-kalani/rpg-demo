namespace RpgDemo.Business.Models.Auth;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Moderator = "Moderator";
    public const string User = "User";
}

public static class AppPolicies
{
    public const string RequireAdmin = "RequireAdmin";
    public const string RequireModerator = "RequireModerator";
    public const string RequireUser = "RequireUser";
}