# User Ban Feature — Implementation Plan

## Goal

Allow Admin and Moderator users to ban (and unban) other users, with support for
permanent and temporary bans, full ban history, and query endpoints for ban
records.

## Decisions

- **Authorization**: Admin and Moderator can ban/unban and query ban history.
  Role management (`assign-role`) stays Admin-only on `AdminController`.
- **Routing**: New top-level `/api/moderation` namespace (own
  `ModerationController`), separate from `/api/admin`. Leaves room for future
  moderation features (mutes, warnings, etc.) without polluting admin routes.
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
  - Admin can ban/unban Moderator, User. Cannot ban Admin, self.
  - Moderator can ban/unban User. Cannot ban Moderator, Admin, self.
- **Re-banning**: allowed. If an active ban exists, it's auto-closed with
  `UnbanReason = "Superseded by new ban"` before the new row is inserted.
- **Unban reason**: optional.
- **Reason length cap**: 500 chars for both `Reason` and `UnbanReason`.
- **Expired temporary bans**: unlock passively at next login (Identity treats
  `LockoutEnd < UtcNow` as not locked). `UserBan` row keeps `UnbannedAt = null`
  so "expired naturally" stays distinguishable from "explicitly unbanned."
- **Query endpoint**: filters all optional. Allows listing the full table.
  Pagination matches `GameSystemsController` — flat `List<T>` return, `page`
  and `pageSize` query params, defaults `page=1, pageSize=20`.
- **Service split**: ban/unban/query live on `IModerationService`, not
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

### `src/RpgDemo.Business/Models/Moderation/` (new folder)

#### `BanUserRequest.cs`

```csharp
public class BanUserRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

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
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? UnbanReason { get; set; }
}
```

#### `BanQueryRequest.cs`

```csharp
public class BanQueryRequest
{
    [EmailAddress]
    public string? TargetEmail { get; set; }

    [EmailAddress]
    public string? IssuerEmail { get; set; }

    public bool ActiveOnly { get; set; } = false;

    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
```

#### `UserBanResponse.cs`

```csharp
public class UserBanResponse
{
    public Guid Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public DateTime BannedAt { get; set; }
    public DateTime? BannedUntil { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? BannedByUserId { get; set; }
    public string? BannedByEmail { get; set; }      // null if banner was deleted
    public DateTime? UnbannedAt { get; set; }
    public string? UnbannedByUserId { get; set; }
    public string? UnbannedByEmail { get; set; }
    public string? UnbanReason { get; set; }
    public bool IsActive { get; set; }
}
```

### `src/RpgDemo.Business/Mappers/UserBanMapper.cs` (new)

`UserBan → UserBanResponse` extension. Projects emails via navigation
properties (`User.Email`, `BannedByUser?.Email`, `UnbannedByUser?.Email`).
Computes `IsActive` at projection time using the entity's expression.

### `src/RpgDemo.Business/Interfaces/IModerationService.cs` (new)

```csharp
public interface IModerationService
{
    Task BanUserAsync(string actingUserId, BanUserRequest request);
    Task UnbanUserAsync(string actingUserId, UnbanUserRequest request);
    Task<List<UserBanResponse>> QueryAsync(BanQueryRequest request, CancellationToken ct = default);
}
```

### `src/RpgDemo.Business/Services/ModerationService.cs` (new)

Constructor injects `UserManager<AppUser>`, `AppDbContext`. Uses the existing
`AuthorizationException`, `BusinessValidationException`, `NotFoundException`.

**Role-rank helper**:

```csharp
private static int RoleRank(IList<string> roles) =>
    roles.Contains(AppRoles.Admin) ? 3 :
    roles.Contains(AppRoles.Moderator) ? 2 : 1;
```

**`BanUserAsync(actingUserId, request)`**:

1. Find target by email → `NotFoundException`.
2. Reject self-ban → `BusinessValidationException(CannotBanSelf)`.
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

**`UnbanUserAsync(actingUserId, request)`**:

1. Find target by email → `NotFoundException`.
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
2. If `TargetEmail` provided → filter `b => b.User.Email == TargetEmail`.
3. If `IssuerEmail` provided → filter `b => b.BannedByUser != null && b.BannedByUser.Email == IssuerEmail`.
4. If `ActiveOnly` → filter `b => b.UnbannedAt == null && (b.BannedUntil == null || b.BannedUntil > UtcNow)`.
5. `OrderByDescending(b => b.BannedAt)`.
6. `Skip((page - 1) * pageSize).Take(pageSize)`.
7. `.ToListAsync(ct)` → project via `UserBanMapper`.

### `src/RpgDemo.Business/Constants/StringConstants.cs`

Add:

- `CannotBanSelf = "You cannot ban yourself."`
- `InsufficientPrivilegeToBan = "You don't have privileges to ban or unban this user."`
- `BannedUntilMustBeFuture = "BannedUntil must be a future UTC date."`
- `UserNotCurrentlyBanned = "User is not currently banned."`
- `SupersededByNewBan = "Superseded by new ban."`

### `src/RpgDemo.Business/ServiceCollectionExtensions.cs`

Register `IModerationService → ModerationService`.

## API Layer

### `src/RpgDemo.Api/Controllers/ModerationController.cs` (new)

```csharp
[ApiController]
[Route("api/moderation")]
[Authorize(Policy = AppPolicies.RequireModerator)]
public class ModerationController(IModerationService service) : ControllerBase
{
    [HttpPost("ban")]
    public async Task<IActionResult> Ban([FromBody] BanUserRequest request)
    {
        var actingUserId = User.FindFirstValue(JwtRegisteredClaimNames.Sub)!;
        await service.BanUserAsync(actingUserId, request);
        return NoContent();
    }

    [HttpPost("unban")]
    public async Task<IActionResult> Unban([FromBody] UnbanUserRequest request)
    {
        var actingUserId = User.FindFirstValue(JwtRegisteredClaimNames.Sub)!;
        await service.UnbanUserAsync(actingUserId, request);
        return NoContent();
    }

    [HttpGet("bans")]
    public async Task<ActionResult<List<UserBanResponse>>> Query(
        [FromQuery] BanQueryRequest request, CancellationToken ct)
    {
        return await service.QueryAsync(request, ct);
    }
}
```

`AppPolicies.RequireModerator` (`AuthorizationExtensions.cs:11`) already
allows both Admin and Moderator — no new policy needed.

### `src/RpgDemo.Api/Controllers/AdminController.cs`

No change — keeps only `POST /api/admin/assign-role`.

## Tests

### `tests/RpgDemo.Business.Tests/Services/ModerationServiceTests.cs` (new)

**Ban flow:**

- `BanUserAsync_OnUnknownEmail_ThrowsNotFound`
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

- `UnbanUserAsync_OnUnknownEmail_ThrowsNotFound`
- `UnbanUserAsync_WhenNoActiveBan_ThrowsBusinessValidation`
- `UnbanUserAsync_OnInsufficientPrivilege_ThrowsAuthorization`
- `UnbanUserAsync_OnSuccess_SetsUnbannedAt_ClearsLockout_ResetsFailedCount`
- `UnbanUserAsync_OnSuccess_PreservesPriorBanRow`

**Query:**

- `QueryAsync_NoFilters_ReturnsAllBansDescByBannedAt`
- `QueryAsync_WithTargetEmail_ReturnsOnlyMatching`
- `QueryAsync_WithIssuerEmail_ReturnsOnlyMatching`
- `QueryAsync_WithBothFilters_AppliesIntersection`
- `QueryAsync_WithActiveOnly_ExcludesExpired_ExcludesExplicitlyUnbanned`
- `QueryAsync_WithActiveOnly_IncludesPermanentBans_IncludesFutureBannedUntil`
- `QueryAsync_PaginationRespectsPageAndPageSize`
- `QueryAsync_ProjectsEmailsAndIsActiveCorrectly`

**Auth/integration:**

- `LoginAsync_WhenBanned_ThrowsAccountLockedOut` (lives in
  `AuthServiceTests`; verifies existing login path catches the lockout)
- `LoginAsync_WhenTempBanExpired_Succeeds_LeavesUserBanRowWithNullUnbannedAt`

### `tests/RpgDemo.Api.Tests/Controllers/ModerationControllerTests.cs` (new)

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
  2. Duplicate the small block in `ModerationService`.
  Lean: extract — it's the same invariant ("kill the user's active refresh
  tokens") and we don't want it to drift.

## Out of Scope (defer)

- Per-user ban history sub-resource (`GET /api/moderation/users/{email}/bans`).
- Email notification to banned user.
- Auto-close `UserBan` rows when temp ban expires (the `UnbannedAt is null`
  semantics make this unnecessary and would lose information).
- Appeal workflow.
- `PagedResponse<T>` envelope and total counts.
- Moderation features beyond ban/unban (mutes, warnings, kicks) — the
  `/api/moderation` namespace and `IModerationService` leave room for these.