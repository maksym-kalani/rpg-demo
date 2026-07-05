# User Ban Feature — Implementation Plan

## Goal

Allow Admin and Moderator users to ban (and unban) other users, with support for
permanent and temporary bans, full ban history, and query endpoints for ban
records.

## Decisions

- **Authorization**: Admin and Moderator can ban/unban and query ban history.
  Role management (`assign-role`) stays Admin-only on `AdminController`.
- **Routing**: Dedicated `/api/bans` resource (own `BansController`), separate
  from `/api/admin`. Ban/unban/query are modeled as operations on the bans
  collection: `POST /api/bans` (create a ban), `POST /api/bans/unban` (end the
  active ban — not a REST verb on the collection, so an explicit action path),
  `GET /api/bans` (query). Kebab plural resource matches the `api/game-systems`
  convention.
- **Mechanism**: Reuse ASP.NET Identity's built-in `LockoutEnd` for the
  auth-layer block. `LockoutEnd = DateTimeOffset.MaxValue` = permanent; future
  date = temporary.
- **History**: New `UserBans` table — one row per ban event, with explicit
  unban tracking. No denormalized audit fields on `AppUser`.
- **Token invalidation on ban**: `UpdateSecurityStampAsync` kills outstanding
  JWTs (existing `ProblemDetailsJwtBearerEvents.TokenValidated` enforces stamp
  match). Active refresh tokens are revoked.
- **Temporary bans**: supported via optional `BannedUntil` (null = permanent).
- **Role-rank rule**: Admin (3) > Moderator (2) > User (1). Actor can only
  ban/unban targets with **strictly lower rank**. Self-ban always rejected.
  Ranking is centralized in `AppRoles.RankOf(IList<string>)` (next to the role
  constants), not a per-service helper. The controller's `RequireModerator`
  policy is the coarse gate; the rank comparison is target-dependent business
  logic, so it lives in the service — this is the intended exception to
  AGENTS.md's "no ad-hoc role checks in services."
  - Admin can ban/unban Moderator, User. Cannot ban Admin, self.
  - Moderator can ban/unban User. Cannot ban Moderator, Admin, self.
- **Re-banning**: allowed. If an active ban exists, it's auto-closed with
  `UnbanReason = "Superseded by new ban"` before the new row is inserted.
- **Unban reason**: optional.
- **Reason length cap**: 500 chars for both `Reason` and `UnbanReason`.
- **Expired temporary bans**: unlock passively at next login (Identity treats
  `LockoutEnd < UtcNow` as not locked). `UserBan` row keeps `UnbannedAt = null`
  so "expired naturally" stays distinguishable from "explicitly unbanned."
- **Login ban feedback**: when login hits a lockout, ban details are surfaced
  **only after the password is verified** — so only the account owner sees them.
  Identity's lockout pre-check skips password verification, so on the lockout
  branch we call `CheckPasswordAsync` explicitly. A wrong password (or unknown
  email) returns the generic `InvalidEmailOrPassword` and reveals **nothing**.
  With a correct password we look up the active `UserBan`: if banned, the message
  carries the **reason** and the **end** (permanent, or a UTC timestamp); if it's
  an ordinary failed-password lockout (no active ban), the generic
  `AccountLockedOut` is returned. **Residual tradeoff**: verifying the password
  during lockout re-enables a password-correctness oracle that plain lockout
  would otherwise mask (correct vs wrong password now yield different responses
  on a locked/banned account). Bounded by the per-IP auth rate limit
  (`RateLimitingExtensions.AuthPolicy`), and access is never granted while
  locked. Still, don't put anything in `Reason` you wouldn't show the banned
  user.
- **Target identifier**: operations key the **target user by `UserId`** (the
  `AspNetUsers.Id` string), not email. Lookups use `userManager.FindByIdAsync`
  (already the precedent — `AuthService.GetUserAsync`, `AuthService.cs:221`).
  Query filters are `TargetUserId` / `IssuerUserId`. No `[EmailAddress]`
  validation on inputs; an unknown id falls through to `NotFoundException`.
- **Acting identifier**: the acting moderator's id is **never** a contract
  field. It's resolved from the JWT `Sub` claim inside the service via the same
  `GetUserAsync(ClaimsPrincipal)` logic `AuthService` uses. The controller
  passes `User` straight through.
- **Unban keys on `UserId`**: "lift the current ban on this user" — symmetric
  with ban, and matches the one-active-ban-per-user model. Not keyed on the
  ban-row `Id` (that would add an "isn't the active ban" edge case for no gain).
- **Query endpoint**: filters all optional. Allows listing the full table.
  Pagination matches `GameSystemsController` — flat `List<T>` return, `page`
  and `pageSize` query params, defaults `page=1, pageSize=20`.
- **Service split**: ban/unban/query live on `IBansService`, not
  `IAuthService`. Keeps `IAuthService` focused on auth/identity.

## Data Model

### `src/RpgDemo.Data/Entities/UserBan.cs` (new)

```csharp
public class UserBan
{
    public Guid Id { get; set; }

    public string UserId { get; set; } = string.Empty;
    public AppUser User { get; set; } = null!;

    public DateTime BannedAt { get; set; }
    public DateTime? BannedUntil { get; set; }   // null = permanent
    public string Reason { get; set; } = string.Empty;

    public string? BannedByUserId { get; set; }
    public AppUser? BannedByUser { get; set; }

    public DateTime? UnbannedAt { get; set; }    // null = never explicitly unbanned
    public string? UnbannedByUserId { get; set; }
    public AppUser? UnbannedByUser { get; set; }
    public string? UnbanReason { get; set; }

    public bool IsActive =>
        UnbannedAt is null && (BannedUntil is null || BannedUntil > DateTime.UtcNow);
}
```

Key invariant: a row with `UnbannedAt = null` and `BannedUntil < UtcNow` =
**expired naturally**. A row with `UnbannedAt != null` = **explicitly
unbanned**. Both are inactive, but distinguishable in history.

### `src/RpgDemo.Data/Configurations/UserBanConfiguration.cs` (new)

- `Reason` → `HasMaxLength(500)`, required.
- `UnbanReason` → `HasMaxLength(500)`, nullable.
- `UserId` → FK to `AspNetUsers.Id`, **cascade delete** (hard-deleting a user
  drops their bans).
- `BannedByUserId`, `UnbannedByUserId` → nullable FK to `AspNetUsers.Id` with
  `OnDelete.SetNull` (admin deletion must not cascade through bans).
- Index on `UserId`.
- Partial index `(UserId) WHERE "UnbannedAt" IS NULL` (Postgres) for fast
  active-ban lookup via `HasFilter("\"UnbannedAt\" IS NULL")`.

### `src/RpgDemo.Data/AppDbContext.cs`

- Add `public DbSet<UserBan> UserBans => Set<UserBan>();`.
- Ensure `UserBanConfiguration` is applied.

### New EF migration: `AddUserBansTable`

Creates `UserBans` table + FKs + indexes. Runs on startup via existing
`db.Database.Migrate()`.

### `src/RpgDemo.Data/Entities/AppUser.cs`

No changes — all state lives in `UserBans`.

## Business Layer

### `src/RpgDemo.Business/Models/Bans/` (new folder)

#### `BanUserRequest.cs`

```csharp
public class BanUserRequest
{
    [Required]
    public string UserId { get; set; } = string.Empty;   // AspNetUsers.Id of the target

    [Required, MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    // null = permanent; must be future UTC if provided.
    public DateTime? BannedUntil { get; set; }
}
```

#### `UnbanUserRequest.cs`

```csharp
public class UnbanUserRequest
{
    [Required]
    public string UserId { get; set; } = string.Empty;   // AspNetUsers.Id of the target

    [MaxLength(500)]
    public string? UnbanReason { get; set; }
}
```

#### `BanQueryRequest.cs`

```csharp
public class BanQueryRequest
{
    public string? TargetUserId { get; set; }

    public string? IssuerUserId { get; set; }

    public bool ActiveOnly { get; set; } = false;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
```

#### `UserBanResponse.cs`

```csharp
public class UserBanResponse
{
    public Guid Id { get; set; }                          // ban row id
    public string UserId { get; set; } = string.Empty;    // operational key (re-ban/unban)
    public string UserEmail { get; set; } = string.Empty; // display
    public DateTime BannedAt { get; set; }
    public DateTime? BannedUntil { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? BannedByEmail { get; set; }            // display only; null if banner deleted
    public DateTime? UnbannedAt { get; set; }
    public string? UnbannedByEmail { get; set; }          // display only
    public string? UnbanReason { get; set; }
    public bool IsActive { get; set; }
}
```

The target carries both `UserId` (the operational key clients act on) and
`UserEmail` (display). The actors (`BannedBy*`/`UnbannedBy*`) are display-only —
no operation is keyed on them — so they surface as email alone. The three actor
GUID fields (`UserId`-paired) are intentionally omitted to keep the response
lean; add them back only if a client ever needs to act on the banner.

### `src/RpgDemo.Business/Mappers/UserBanMapper.cs` (new)

`UserBan → UserBanResponse` extension. Maps `UserId` directly and projects
display emails via navigation properties (`User.Email`, `BannedByUser?.Email`,
`UnbannedByUser?.Email`). Computes `IsActive` at projection time using the
entity's expression.

### `src/RpgDemo.Business/Models/Auth/AppRoles.cs`

Add a static `RankOf` helper alongside the existing role constants, so the fixed
`Admin > Moderator > User` hierarchy lives with the role model it describes
(AGENTS.md: "Role model is fixed... (`AppRoles`)") rather than being redefined
per feature:

```csharp
public static int RankOf(IList<string> roles) =>
    roles.Contains(Admin) ? 3 :
    roles.Contains(Moderator) ? 2 : 1;
```

Takes the **highest** rank when a user holds multiple roles (Identity allows
this — `AddToRoleAsync` never strips lower roles). Role-less users fall to `1`.

### `src/RpgDemo.Business/Interfaces/IBansService.cs` (new)

```csharp
public interface IBansService
{
    Task BanUserAsync(ClaimsPrincipal actingUserPrincipal, BanUserRequest request, CancellationToken ct = default);
    Task UnbanUserAsync(ClaimsPrincipal actingUserPrincipal, UnbanUserRequest request, CancellationToken ct = default);
    Task<List<UserBanResponse>> QueryAsync(BanQueryRequest request, CancellationToken ct = default);
}
```

### `src/RpgDemo.Business/Services/BansService.cs` (new)

Constructor injects `UserManager<AppUser>`, `AppDbContext`,
`ILogger<BansService>`. Uses the existing `AuthorizationException`,
`BusinessValidationException`, `NotFoundException`. `LogDebug` around the
start/outcome of each operation (ban, unban, query), structured placeholders —
matching `GameSystemService`.

Resolves `actingUserId` from `actingUserPrincipal` the same way
`AuthService.GetUserAsync(ClaimsPrincipal)` does (`Sub` claim), rather than the
controller extracting it — mirrors the `RevokeRefreshTokenAsync`/
`ChangePasswordAsync` pattern on `IAuthService`.

Rank comparisons use the shared `AppRoles.RankOf(IList<string>)` helper (see
below) — not a private method — so the fixed hierarchy has one home. Roles are
loaded via `userManager.GetRolesAsync(user)`.

**`BanUserAsync(actingUserPrincipal, request, ct)`**:

0. Resolve `actingUserId` from `actingUserPrincipal` (`Sub` claim).
1. Reject self-ban early → if `request.UserId == actingUserId`,
   `BusinessValidationException(CannotBanSelf)` (before any DB hit).
2. Find target via `userManager.FindByIdAsync(request.UserId)` →
   `NotFoundException` if null.
3. Load actor + target roles; if `targetRank >= actorRank` →
   `AuthorizationException(InsufficientPrivilegeToBan)`.
4. If `BannedUntil` provided and `<= UtcNow` →
   `BusinessValidationException(BannedUntilMustBeFuture)`.
5. In a DB transaction:
   - Find existing active ban for target. If any, close it:
     `UnbannedAt = UtcNow`, `UnbannedByUserId = actingUserId`,
     `UnbanReason = "Superseded by new ban"`.
   - Insert new `UserBan` row.
   - `SetLockoutEnabledAsync(user, true)`.
   - `SetLockoutEndDateAsync(user, request.BannedUntil ?? DateTimeOffset.MaxValue)`.
   - `UpdateSecurityStampAsync(user)`.
   - Revoke all active refresh tokens for the user (extract
     `RevokeAllActiveRefreshTokensAsync` from `AuthService` into a shared
     internal helper, or duplicate the small block here — see "Open" below).

**`UnbanUserAsync(actingUserPrincipal, request, ct)`**:

0. Resolve `actingUserId` from `actingUserPrincipal` (`Sub` claim).
1. Find target via `userManager.FindByIdAsync(request.UserId)` →
   `NotFoundException` if null.
2. Role-rank check (moderator cannot unban an admin-banned user) — same as ban.
3. Find active ban row. If none →
   `BusinessValidationException(UserNotCurrentlyBanned)`.
4. Set `UnbannedAt = UtcNow`, `UnbannedByUserId = actingUserId`,
   `UnbanReason = request.UnbanReason`.
5. `SetLockoutEndDateAsync(user, null)`.
6. `ResetAccessFailedCountAsync(user)`.
7. Do **not** rotate security stamp — old JWTs were already killed at ban time.

**`QueryAsync(request, ct)`**:

1. Start with `dbContext.UserBans.Include(b => b.User).Include(b => b.BannedByUser).Include(b => b.UnbannedByUser).AsQueryable()`.
2. If `TargetUserId` provided → filter `b => b.UserId == TargetUserId`.
3. If `IssuerUserId` provided → filter `b => b.BannedByUserId == IssuerUserId`.
4. If `ActiveOnly` → filter `b => b.UnbannedAt == null && (b.BannedUntil == null || b.BannedUntil > UtcNow)`.
5. `OrderByDescending(b => b.BannedAt)`.
6. `Skip((page - 1) * pageSize).Take(pageSize)`.
7. `.ToListAsync(ct)` → project via `UserBanMapper`.

### `src/RpgDemo.Business/Services/AuthService.cs` (`LoginAsync` change)

Replace the current blanket lockout throw with a branch that explains a ban —
but only after confirming the caller owns the account by verifying the password.
`AuthService` already holds `AppDbContext`, so it queries `UserBans` directly
(same active-ban predicate as `BansService` — see "Open" below):

```csharp
if (result.IsLockedOut)
{
    var lockedUser = await userManager.FindByEmailAsync(request.Email);

    // Reveal ban details only to the account owner: require a correct password.
    // Identity's lockout pre-check returns before verifying the password, so
    // check it explicitly here. CheckPasswordAsync does not touch lockout state.
    if (lockedUser is null || !await userManager.CheckPasswordAsync(lockedUser, request.Password))
        throw new AuthenticationException(StringConstants.InvalidEmailOrPassword);

    var activeBan = await dbContext.UserBans
        .Where(b => b.UserId == lockedUser.Id && b.UnbannedAt == null
                    && (b.BannedUntil == null || b.BannedUntil > DateTime.UtcNow))
        .OrderByDescending(b => b.BannedAt)
        .FirstOrDefaultAsync();

    if (activeBan is null)
        throw new AuthenticationException(StringConstants.AccountLockedOut); // failed-password lockout

    throw new AuthenticationException(activeBan.BannedUntil is null
        ? string.Format(StringConstants.BannedPermanently, activeBan.Reason)
        : string.Format(StringConstants.BannedTemporarily, activeBan.BannedUntil, activeBan.Reason));
}
```

- **Password is verified first**: a wrong password (or unknown email) short-
  circuits to the generic `InvalidEmailOrPassword`; ban details never leak to
  non-owners.
- `CheckPasswordAsync` verifies the hash **without** incrementing the failed-
  access count or altering `LockoutEnd`, so it doesn't perturb existing lockout
  accounting.
- The `UserBans` query runs **only** past the password gate on the lockout
  branch — the hot path of a successful login is untouched.
- `OrderByDescending(BannedAt)` picks the most recent active ban (there is at
  most one under the re-ban-supersedes rule, but ordering is defensive).
- Still throws `AuthenticationException` → 401 `ProblemDetails`, unchanged status.

### `src/RpgDemo.Business/Constants/StringConstants.cs`

Add:

- `BannedPermanently = "You are permanently banned. Reason: {0}"`
- `BannedTemporarily = "You are banned until {0:u}. Reason: {1}"`
- `CannotBanSelf = "You cannot ban yourself."`
- `InsufficientPrivilegeToBan = "You don't have privileges to ban or unban this user."`
- `BannedUntilMustBeFuture = "BannedUntil must be a future UTC date."`
- `UserNotCurrentlyBanned = "User is not currently banned."`
- `SupersededByNewBan = "Superseded by new ban."`

### `src/RpgDemo.Business/ServiceCollectionExtensions.cs`

Register `IBansService → BansService`.

## API Layer

### `src/RpgDemo.Api/Controllers/BansController.cs` (new)

```csharp
namespace RpgDemo.Controllers;

[ApiController]
[Route("api/bans")]
[Authorize(Policy = AppPolicies.RequireModerator)]
public class BansController(IBansService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Ban([FromBody] BanUserRequest request, CancellationToken ct)
    {
        await service.BanUserAsync(User, request, ct);
        return NoContent();
    }

    [HttpPost("unban")]
    public async Task<IActionResult> Unban([FromBody] UnbanUserRequest request, CancellationToken ct)
    {
        await service.UnbanUserAsync(User, request, ct);
        return NoContent();
    }

    [HttpGet]
    public async Task<ActionResult<List<UserBanResponse>>> Query(
        [FromQuery] BanQueryRequest request, CancellationToken ct)
    {
        return await service.QueryAsync(request, ct);
    }
}
```

Controller passes `User` (the `ClaimsPrincipal`) straight through — no claim
extraction in the controller — matching `AuthController.Revoke`/
`ChangePassword` (`authService.RevokeRefreshTokenAsync(User, request)`).

`AppPolicies.RequireModerator` (`AuthorizationExtensions.cs:11`) already
allows both Admin and Moderator — no new policy needed.

### `src/RpgDemo.Api/Controllers/AdminController.cs`

No change — keeps only `POST /api/admin/assign-role`.

## Tests

### `tests/RpgDemo.Business.Tests/Services/BansServiceTests.cs` (new)

**Ban flow:**

- `BanUserAsync_OnUnknownUserId_ThrowsNotFound`
- `BanUserAsync_OnSelfBan_ThrowsBusinessValidation`
- `BanUserAsync_OnPastBannedUntil_ThrowsBusinessValidation`
- `BanUserAsync_AdminBanningModerator_Succeeds`
- `BanUserAsync_AdminBanningUser_Succeeds`
- `BanUserAsync_AdminBanningAdmin_ThrowsAuthorization`
- `BanUserAsync_ModeratorBanningUser_Succeeds`
- `BanUserAsync_ModeratorBanningModerator_ThrowsAuthorization`
- `BanUserAsync_ModeratorBanningAdmin_ThrowsAuthorization`
- `BanUserAsync_OnPermanent_InsertsRow_SetsLockoutToMaxValue_RotatesStamp_RevokesRefreshTokens`
- `BanUserAsync_OnTemporary_InsertsRow_SetsLockoutToBannedUntil`
- `BanUserAsync_WhenActiveBanExists_ClosesPriorBanAsSuperseded_InsertsNewRow`

**Unban flow:**

- `UnbanUserAsync_OnUnknownUserId_ThrowsNotFound`
- `UnbanUserAsync_WhenNoActiveBan_ThrowsBusinessValidation`
- `UnbanUserAsync_OnInsufficientPrivilege_ThrowsAuthorization`
- `UnbanUserAsync_OnSuccess_SetsUnbannedAt_ClearsLockout_ResetsFailedCount`
- `UnbanUserAsync_OnSuccess_PreservesPriorBanRow`

**Query:**

- `QueryAsync_NoFilters_ReturnsAllBansDescByBannedAt`
- `QueryAsync_WithTargetUserId_ReturnsOnlyMatching`
- `QueryAsync_WithIssuerUserId_ReturnsOnlyMatching`
- `QueryAsync_WithBothFilters_AppliesIntersection`
- `QueryAsync_WithActiveOnly_ExcludesExpired_ExcludesExplicitlyUnbanned`
- `QueryAsync_WithActiveOnly_IncludesPermanentBans_IncludesFutureBannedUntil`
- `QueryAsync_PaginationRespectsPageAndPageSize`
- `QueryAsync_ProjectsEmailsAndIsActiveCorrectly`

**Auth/integration:**

(these live in `AuthServiceTests`)

- `LoginAsync_WhenPermanentlyBanned_ThrowsWithReason`
- `LoginAsync_WhenTemporarilyBanned_ThrowsWithReasonAndBannedUntil`
- `LoginAsync_WhenFailedPasswordLockout_ThrowsGenericAccountLockedOut` (no active
  `UserBan` → falls back to the generic message, not a ban message)
- `LoginAsync_WhenTempBanExpired_Succeeds_LeavesUserBanRowWithNullUnbannedAt`

### `tests/RpgDemo.Api.Tests/Controllers/BansControllerTests.cs` (new)

- `Ban_OnSuccess_ReturnsNoContent_PassesActingUserIdFromSub`
- `Unban_OnSuccess_ReturnsNoContent_PassesActingUserIdFromSub`
- `Query_PassesRequestThrough_ReturnsList`

## "Is currently banned?" Derivation Rule

Two equivalent definitions:

- **Auth layer (fast path)**: `LockoutEnd > UtcNow` — what Identity itself
  uses.
- **Audit/query layer (canonical)**:
  `UserBans.Any(b => b.UserId == x && b.UnbannedAt is null && (b.BannedUntil is null || b.BannedUntil > UtcNow))`.

Both should always agree. If they ever diverge, the bug is on the write path —
something failed to update one side.

## Edge Cases & Notes

- **`UnbannedAt is null` after expiry is intentional** — preserves the
  "expired naturally" vs "explicitly unbanned" distinction in the audit log.
- **FK delete semantics**:
  - `UserId` cascade — hard-deleting a user drops their bans.
  - `BannedByUserId` / `UnbannedByUserId` SET NULL — admin deletion must not
    cascade through bans.
- **Re-ban supersedes**: closing the prior active ban with a system-generated
  `UnbanReason = "Superseded by new ban"` keeps the timeline linear.
- **No stamp rotation on unban**: old JWTs were already killed at ban time.
- **Reason length cap (500)**: matches existing `AddStringMaxLengths`
  convention.
- **Postgres partial index** keeps active-ban lookups fast as the table grows.
- **Pagination is flat-list** (matches `GameSystemsController`): client gets
  a `List<UserBanResponse>`, no envelope. Upgrade to `PagedResponse<T>` later
  if/when a mod UI needs "X of Y" counts.

## Open / Refactor Hooks

- **`RevokeAllActiveRefreshTokensAsync`** currently lives as a private method
  on `AuthService`. The ban flow needs the same logic. Two options:
  1. Make the helper `internal static` on a shared class (e.g.
     `RefreshTokenOps`) consumed by both services.
  2. Duplicate the small block in `BansService`.
  Lean: extract — it's the same invariant ("kill the user's active refresh
  tokens") and we don't want it to drift.
- **Active-ban predicate** now has three callers: `BansService` (find/close
  active ban), `QueryAsync` (`ActiveOnly` filter), and `LoginAsync` (ban
  feedback). Extract it into a static query extension —
  `IQueryable<UserBan>.ActiveForUser(string userId)` (or `.Active()`) — so the
  `UnbannedAt == null && (BannedUntil == null || BannedUntil > UtcNow)` rule has
  a single definition. Matches the preference for static extensions over
  per-service duplication; keeps the two "is banned?" views from diverging.

## Out of Scope (defer)

- Per-user ban history sub-resource (`GET /api/bans/users/{userId}`).
- Email notification to banned user.
- Auto-close `UserBan` rows when temp ban expires (the `UnbannedAt is null`
  semantics make this unnecessary and would lose information).
- Appeal workflow.
- `PagedResponse<T>` envelope and total counts.
- Moderation features beyond ban/unban (mutes, warnings, kicks) — these would
  get their own resource/service (e.g. `/api/mutes`, `IMutesService`) rather
  than expanding `BansController`/`IBansService`, which stay ban-specific.