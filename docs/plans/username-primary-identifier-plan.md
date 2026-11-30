# Username as Primary User Identifier — Implementation Plan

## Goal

Today registration, login, and admin role-assignment all identify a user by
**email** (`UserName` is silently set equal to `Email` at registration, so it
has never been a real, independent field). This plan makes **username** the
primary user-facing identifier: registration collects a distinct `UserName`,
login authenticates by `UserName` + password, and admin role-assignment looks
up by `UserName`. Email stays on the account (still required, still unique)
purely as the recovery/notification channel — forgot-password and
reset-password keep working by email, unchanged.

## Current state (what this replaces)

- `AppUser : IdentityUser` has no custom fields beyond `CreatedAt` and
  `RefreshTokens` (`src/Unrolld.Data/Entities/AppUser.cs`). `UserName` and
  `Email` are both inherited, both `nvarchar(256)`.
- `RegisterAsync` sets `UserName = request.Email` — there is no independent
  username today (`src/Unrolld.Business/Services/AuthService.cs:33`).
- `LoginAsync` signs in via
  `signInManager.PasswordSignInAsync(request.Email, request.Password, ...)`
  and looks the user up twice via `userManager.FindByEmailAsync(request.Email)`
  (`AuthService.cs:55-56,60,83`).
- `AssignRoleAsync` looks the target user up via
  `userManager.FindByEmailAsync(request.Email)` (`AuthService.cs:149`).
- `ForgotPasswordAsync`/`ResetPasswordAsync` also use
  `FindByEmailAsync(request.Email)` (`AuthService.cs:169,179`) — this is
  correct today and stays correct: the reset token has to reach the user's
  inbox, so email is the only sensible lookup key for that flow.
- `GenerateAccessTokenAsync` puts `JwtRegisteredClaimNames.Email` on every
  access token (`AuthService.cs:249`); `sub` is already `user.Id`
  (`AuthService.cs:248`) and `NameClaimType` is mapped to `sub`
  (`src/Unrolld.Api/Helpers/AuthenticationExtensions.cs:38`) — internal
  identity (the GUID) is untouched by this change.
- DTOs with an `Email` field and `[EmailAddress]` validation:
  `LoginRequest`, `RegisterRequest`, `AssignRoleRequest` (all in
  `src/Unrolld.Business/Models/Auth/`). `ForgotPasswordRequest` and
  `ResetPasswordRequest` also have `Email` — these two are unchanged by this
  plan (see Decisions).
- Schema is already ready for this: the `20260417164642_AddIdentityAndRefreshTokens`
  migration creates a **unique** index on `NormalizedUserName`
  (`UserNameIndex`) and only a non-unique index on `NormalizedEmail`
  (`EmailIndex`). **No new migration is needed** — uniqueness on `Email` is
  enforced by `IdentityOptions.User.RequireUniqueEmail`, not by a DB index.
  **Correction (found via live API testing, see
  `docs/username-primary-identifier-api-test-report.md`): this defaults to
  `false` in ASP.NET Core Identity, not `true`.** Left unset, two accounts
  could register with the same email, and `FindByEmailAsync` (which the EF
  Core `UserStore` implements via `SingleOrDefaultAsync`) would then throw on
  the password-reset lookup instead of resolving to one account. Fixed by
  explicitly setting `options.User.RequireUniqueEmail = true;` in
  `src/Unrolld.Data/ServiceCollectionExtensions.cs`'s `IdentityOptions`
  configuration.
- `docs/plans/oauth-login-plan.md` (not yet implemented — planning doc only) has its
  own external-login `UserName = verified email` logic and a `FindByEmailAsync`
  account-linking lookup. Out of scope here; whoever implements that plan next
  must decide how OAuth-created accounts get a username (e.g. derive a unique
  handle from the provider profile) instead of copying email.

## Decisions

- **Registration gets a real `UserName` field.** `RegisterRequest` adds
  `UserName` (required); `Email` stays required too. `RegisterAsync` sets
  `UserName = request.UserName` instead of `UserName = request.Email`. Losing
  the auto-derivation is the whole point of this change.
- **Login authenticates by username, not email.** `LoginRequest.Email` →
  `LoginRequest.UserName` (drop `[EmailAddress]`, keep `[Required]`, add
  `[MaxLength(256)]` mirroring the entity column).
  `signInManager.PasswordSignInAsync` and both `FindByEmailAsync` calls in
  `LoginAsync` switch to `request.UserName` / `FindByNameAsync`.
- **Admin role-assignment looks up by username.** `AssignRoleRequest.Email` →
  `AssignRoleRequest.UserName`; `FindByEmailAsync` → `FindByNameAsync`. Same
  rationale — an admin identifying "which account" should use the same handle
  everyone else sees, not their private email.
- **Forgot/reset password stay email-based — deliberately out of scope.**
  These flows exist to reach an account the user can no longer log into; the
  only channel that works for that is email, so `ForgotPasswordRequest` and
  `ResetPasswordRequest` keep their `Email` field and `FindByEmailAsync`
  lookup unchanged. This is a scope boundary, not an oversight: "identify the
  user" (login, registration, admin lookup) changes to username; "how do we
  reach the user out-of-band" (password recovery) does not.
- **Duplicate registration errors split into two distinct messages.** Today
  `RegisterAsync` collapses `DuplicateUserName`/`DuplicateEmail` into one
  `EmailAlreadyInUse` message because both were always caused by the same
  input (email doubling as username). Now they're independent fields that can
  each collide on their own, so they need independent messages:
  `DuplicateUserName` → new `StringConstants.UsernameAlreadyInUse`;
  `DuplicateEmail` → existing `StringConstants.EmailAlreadyInUse`.
- **`RegisterAsync` gains a fallback branch for non-duplicate Identity
  errors.** Previously `UserName` was always a valid email address (validated
  client-side by `[EmailAddress]`), so Identity's `InvalidUserName` error
  (raised when a username contains characters outside
  `IdentityOptions.User.AllowedUserNameCharacters`, default
  `abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+`) could
  never actually fire — any error that reached the `else` branch was
  incorrectly assumed to be password-related. With a free-typed `UserName`
  field that assumption breaks. Fix: only route `Code.StartsWith("Password")`
  errors to `PasswordValidationException`; everything else (chiefly
  `InvalidUserName`/`InvalidEmail`) goes to `BusinessValidationException`
  using Identity's own error descriptions — mirrors the exact pattern already
  used in `ResetPasswordAsync` (`AuthService.cs:186-192`). No new regex/length
  validation is introduced on the DTO; Identity's own character-set check
  already covers it, and adding a second, possibly-inconsistent client-side
  rule would be redundant.
- **JWT gains a `username` claim, `Email` claim is kept.** Add
  `new(StringConstants.UserNameClaim, user.UserName!)` alongside the existing
  `Email` claim in `GenerateAccessTokenAsync` — mirrors the existing
  short-custom-claim-type pattern already used for `SecurityStampClaim =
  "stamp"`. Nothing about token validation, `sub`, or `NameClaimType` changes;
  this only makes the username available to clients without a round trip.
- **`InvalidEmailOrPassword` renamed to `InvalidUsernameOrPassword`.** Login
  failures now reference username, not email, in every message
  (`AuthService.cs:65,81,84`).
- **Not touching `UserBanMapper`/`UserBanResponse`.** Those expose
  `UserEmail`/`BannedByEmail`/`UnbannedByEmail` for admin display, which is a
  cosmetic/reporting concern, not an identification mechanism — out of scope
  (optional future follow-up if the ban UI wants usernames too).

## Modified files

### `src/Unrolld.Business/Models/Auth/RegisterRequest.cs` (full new contents)

```csharp
using System.ComponentModel.DataAnnotations;

namespace Unrolld.Business.Models.Auth;

public class RegisterRequest
{
    [Required]
    [MaxLength(256)]
    public string UserName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MinLength(8)]
    public string Password { get; set; } = string.Empty;
}
```

### `src/Unrolld.Business/Models/Auth/LoginRequest.cs` (full new contents)

```csharp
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
```

### `src/Unrolld.Business/Models/Auth/AssignRoleRequest.cs` (full new contents)

```csharp
using System.ComponentModel.DataAnnotations;

namespace Unrolld.Business.Models.Auth;

public class AssignRoleRequest
{
    [Required]
    [MaxLength(256)]
    public string UserName { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = string.Empty;
}
```

`ForgotPasswordRequest.cs` and `ResetPasswordRequest.cs` are **not modified**.

### `src/Unrolld.Business/Constants/StringConstants.cs`

In the `// Authentication` group, replace/add:

```csharp
// Authentication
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
```

(`InvalidEmailOrPassword` is removed — replaced by `InvalidUsernameOrPassword`.
`EmailAlreadyInUse` stays, for the `DuplicateEmail` branch.)

### `src/Unrolld.Business/Services/AuthService.cs`

`RegisterAsync` — full replacement:

```csharp
public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
{
    var user = new AppUser
    {
        UserName = request.UserName,
        Email = request.Email,
        CreatedAt = DateTime.UtcNow
    };

    var result = await userManager.CreateAsync(user, request.Password);
    if (!result.Succeeded)
    {
        if (result.Errors.Any(e => e.Code == "DuplicateUserName"))
            throw new ConflictException(StringConstants.UsernameAlreadyInUse);
        if (result.Errors.Any(e => e.Code == "DuplicateEmail"))
            throw new ConflictException(StringConstants.EmailAlreadyInUse);

        var hasPasswordErrors = result.Errors.Any(e =>
            e.Code.StartsWith("Password", StringComparison.Ordinal));
        if (hasPasswordErrors)
            throw new PasswordValidationException(result.Errors.Select(e => e.Description));

        throw new BusinessValidationException(string.Join(" ", result.Errors.Select(e => e.Description)));
    }

    await userManager.AddToRoleAsync(user, AppRoles.User);

    return await GenerateAuthResponseAsync(user);
}
```

`LoginAsync` — full replacement:

```csharp
public async Task<AuthResponse> LoginAsync(LoginRequest request)
{
    var result = await signInManager.PasswordSignInAsync(
        request.UserName, request.Password, isPersistent: false, lockoutOnFailure: true);

    if (result.IsLockedOut)
    {
        var lockedUser = await userManager.FindByNameAsync(request.UserName);

        // Reveal ban details only to the account owner. Identity returns locked out
        // before checking the password, so verify it explicitly without updating lockout state.
        if (lockedUser is null || !await userManager.CheckPasswordAsync(lockedUser, request.Password))
            throw new AuthenticationException(StringConstants.InvalidUsernameOrPassword);

        var activeBan = await dbContext.UserBans
            .ActiveForUser(lockedUser.Id, DateTime.UtcNow)
            .OrderByDescending(b => b.BannedAt)
            .FirstOrDefaultAsync();

        if (activeBan is null)
            throw new AuthenticationException(StringConstants.AccountLockedOut);

        throw new AuthenticationException(activeBan.BannedUntil is null
            ? string.Format(StringConstants.BannedPermanently, activeBan.Reason)
            : string.Format(StringConstants.BannedTemporarily, activeBan.BannedUntil, activeBan.Reason));
    }

    if (!result.Succeeded)
        throw new AuthenticationException(StringConstants.InvalidUsernameOrPassword);

    var user = await userManager.FindByNameAsync(request.UserName)
        ?? throw new AuthenticationException(StringConstants.InvalidUsernameOrPassword);

    return await GenerateAuthResponseAsync(user);
}
```

`AssignRoleAsync` — first line changes:

```csharp
public async Task AssignRoleAsync(AssignRoleRequest request)
{
    var user = await userManager.FindByNameAsync(request.UserName)
        ?? throw new NotFoundException(string.Format(StringConstants.UserNotFound, request.UserName));

    // ...unchanged from here...
}
```

`ForgotPasswordAsync`/`ResetPasswordAsync` — **unchanged** (still
`FindByEmailAsync(request.Email)`).

`GenerateAccessTokenAsync` — add the username claim:

```csharp
var claims = new List<Claim>
{
    new(JwtRegisteredClaimNames.Sub, user.Id),
    new(JwtRegisteredClaimNames.Email, user.Email!),
    new(StringConstants.UserNameClaim, user.UserName!),
    new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
    new(StringConstants.SecurityStampClaim, user.SecurityStamp ?? string.Empty)
};
```

## No migration required

`AppUser`'s columns and indexes (`NormalizedUserName` unique, `NormalizedEmail`
non-unique) are unchanged by this plan — this is a DTO/service-layer change
only. Do not add an EF migration for it.

## Tests (update existing, TDD order — adjust failing assertions first)

Conventions as everywhere: xUnit `Assert.*`, AAA comments, NSubstitute for
`UserManager`/`SignInManager` mocks (the existing pattern in these test
files).

### `tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs`

Mechanical, repo-wide-in-this-file rename across every login/assign-role test:
- Every `new LoginRequest { Email = "a@b.com", ... }` → `new LoginRequest {
  UserName = "...", ... }` — pick a plain username (e.g. `"auser"`), not an
  email shape, so the test can't accidentally pass because the value happens
  to look like an email.
- Every `_userManager.FindByEmailAsync("a@b.com")` tied to a login/assign-role
  test → `_userManager.FindByNameAsync("auser")`.
- Every `_signInManager.PasswordSignInAsync("a@b.com", ...)` →
  `_signInManager.PasswordSignInAsync("auser", ...)`.
- Seeded `new AppUser { UserName = "a@b.com", Email = "a@b.com" }` in
  login/assign-role tests → `new AppUser { UserName = "auser", Email =
  "a@b.com" }` (username and email now genuinely differ — this is the case
  most worth covering, since it's the one the current code can't express).
- Assertions/messages referencing `"Invalid email or password"` →
  `StringConstants.InvalidUsernameOrPassword`.
- `new AssignRoleRequest { Email = "a@b.com", ... }` → `new AssignRoleRequest
  { UserName = "auser", ... }`.

Leave untouched: every `ForgotPasswordAsync`/`ResetPasswordAsync` test (still
`Email`, still `FindByEmailAsync`), and the ban-detail tests' use of
`UserEmail` where they assert against `UserBan` entities directly (unrelated
to login identifier).

Register test updates and new tests:
- `RegisterAsync_...` tests: add `UserName = "newuser"` to every
  `RegisterRequest`; assert the created `AppUser.UserName` equals the request
  `UserName`, not `Email`.
- New: `RegisterAsync_OnDuplicateUserName_ThrowsUsernameAlreadyInUse` — seed a
  user with `UserName = "taken"`, register with the same `UserName` and a
  different `Email`, assert `ConflictException` with
  `StringConstants.UsernameAlreadyInUse`.
- New: `RegisterAsync_OnDuplicateEmail_ThrowsEmailAlreadyInUse` — seed a user
  with `Email = "taken@x.com"`, register with the same `Email` and a
  different `UserName`, assert `ConflictException` with
  `StringConstants.EmailAlreadyInUse`.
- New: `RegisterAsync_OnInvalidUserNameCharacters_ThrowsBusinessValidationException`
  — register with `UserName = "bad username!"` (space + `!` are outside
  Identity's default `AllowedUserNameCharacters`), assert
  `BusinessValidationException` (not `PasswordValidationException`).
- Login JWT-claims test: keep the existing `Email` claim assertion, add
  `Assert.Equal("auser", jwt.Claims.First(c => c.Type ==
  StringConstants.UserNameClaim).Value)`.

### `tests/Unrolld.Api.Tests/Controllers/AuthControllerTests.cs`

- `RegisterRequest { Email = "test@example.com", Password = "..." }` → add
  `UserName = "testuser"`.
- `LoginRequest { Email = "test@example.com", Password = "..." }` →
  `LoginRequest { UserName = "testuser", Password = "..." }`. These tests mock
  `IAuthService` directly, so no `FindBy*Async` changes needed here — just the
  DTO shape.

### `tests/Unrolld.Api.Tests/Controllers/AdminControllerTests.cs`

- `AssignRoleRequest { Email = "test@example.com", Role = ... }` →
  `AssignRoleRequest { UserName = "testuser", Role = ... }`.

## Implementation order

1. `StringConstants` changes (add `UsernameAlreadyInUse`, `UserNameClaim`,
   rename `InvalidEmailOrPassword` → `InvalidUsernameOrPassword`) — this will
   break the build wherever the old name is referenced, surfacing every call
   site that needs updating.
2. DTOs: `RegisterRequest`, `LoginRequest`, `AssignRoleRequest`.
3. `AuthService.cs`: `RegisterAsync`, `LoginAsync`, `AssignRoleAsync`,
   `GenerateAccessTokenAsync`. Leave `ForgotPasswordAsync`/`ResetPasswordAsync`
   untouched.
4. Update existing tests to match new DTO shapes and mock setups (RED after
   step 2-3, fix to GREEN here).
5. Add the new register-duplicate/invalid-username tests and the JWT
   username-claim assertion.
6. Full verification below.

## Verification

```bash
dotnet build
dotnet test
```

Manual spot-check via Swagger (`UseSwaggerInDevelopment`):

- `POST /api/auth/register` with `{ "userName": "alice", "email":
  "alice@example.com", "password": "Str0ng!Pass1" }` → 201, returns tokens.
- `POST /api/auth/register` again with the same `userName` but a different
  `email` → 409, `"Username is already in use."`.
- `POST /api/auth/register` again with the same `email` but a different
  `userName` → 409, `"Email is already in use."`.
- `POST /api/auth/login` with `{ "userName": "alice", "password":
  "Str0ng!Pass1" }` → 200, decode the access token and confirm both `email`
  and `username` claims are present.
- `POST /api/auth/login` with `{ "userName": "alice", "password": "wrong" }`
  → 401, `"Invalid username or password."`.
- `POST /api/admin/assign-role` (as Admin) with `{ "userName": "alice",
  "role": "Moderator" }` → 200/204, role applied.
- `POST /api/auth/forgot-password` with `{ "email": "alice@example.com" }` →
  200, reset email flow works exactly as before (unaffected by this change).
