namespace Unrolld.Business.Constants;

public static class StringConstants
{
    public const string EmailAlreadyInUse = "Email is already in use.";
    public const string UsernameAlreadyInUse = "Username is already in use.";
    public const string AccountLockedOut = "Account is locked out. Please try again later.";
    public const string InvalidUsernameOrPassword = "Invalid username or password.";
    public const string TokenReuseDetected = "Token reuse detected. All sessions have been revoked.";
    public const string InvalidOrExpiredRefreshToken = "Invalid or expired refresh token.";
    public const string TokenDoesNotBelongToUser = "Token does not belong to the current user.";
    public const string UserIdNotFoundInToken = "User ID not found in token.";
    public const string BannedPermanently = "You are permanently banned. Reason: {0}";
    public const string BannedTemporarily = "You are banned until {0:u}. Reason: {1}";
    public const string UserNameClaim = "username";

    public const string PasswordResetFailed = "Password reset failed.";
    public const string PasswordResetTokenSubject = "Password Reset";

    public const string IncorrectCurrentPassword = "Current password is incorrect.";

    public const string PasswordValidationFailed = "Password validation failed.";

    public const string AuthenticationRequired = "Authentication required.";
    public const string InsufficientPermissions = "Insufficient permissions.";
    public const string JwtKeyTooShort = "JWT key must be at least 32 bytes in production.";
    public const string DevJwtKeyInProduction = "Development JWT key must not be used in production.";
    public const string SecurityStampClaim = "stamp";

    public const string InternalError = "An internal error occurred";
    public const string UserNotFound = "User '{0}' not found.";
    public const string InvalidRole = "Invalid role '{0}'. Valid roles: {1}";
    public const string UserAlreadyHasRole = "User already has role '{0}'.";

    public const string UnsupportedSortField = "Sort field '{0}' is not supported. Supported fields: {1}.";
    public const string PageTooLarge = "Requested page is too large.";

    public const string CannotBanSelf = "You cannot ban yourself.";
    public const string InsufficientPrivilegeToBan = "You don't have privileges to ban or unban this user.";
    public const string BannedUntilMustBeFuture = "BannedUntil must be a future UTC date.";
    public const string UserNotCurrentlyBanned = "User is not currently banned.";
    public const string SupersededByNewBan = "Superseded by new ban.";

    public const string CannotDeleteSelf = "You cannot delete your own account.";
    public const string UserAlreadyDeleted = "User is already deleted.";
}
