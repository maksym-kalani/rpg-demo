# Users Query Endpoint — Implementation Plan

## Goal

Add a read-only `GET /api/users` endpoint that lists/searches registered
users, reusing the existing generic pagination + sorting envelope
(`PagedRequest`/`PagedResponse`/`SortMap`/`PagedQueryExtensions`, introduced in
`docs/plans/query-envelope-plan.md` and already used by `BansController`/`BansService`
and `GameSystemsController`/`GameSystemService`). Access is restricted to
**Moderator and Admin** roles only. Along the way, `AppUser` gains a real,
`Include()`-able `Roles` collection instead of requiring manual joins against
the Identity role tables every time role data is needed.

## Current state (what this builds on)

- Generic envelope lives in `src/RpgDemo.Business/Models/Common/`:
  `PagedRequest` (`Page`, `PageSize`, `SortBy`, `SortDirection`, max page size
  100) and `PagedResponse<T>` (`Items`, `Page`, `PageSize`, `TotalCount`,
  computed `TotalPages`/`HasNextPage`/`HasPreviousPage`).
- `src/RpgDemo.Business/Services/PagedQueryExtensions.cs` (`internal static`)
  exposes `IQueryable<TEntity>.ToPagedResponseAsync(request, sortMap, map, ct)`
  — does count, sort (via `SortMap<TEntity>`, throwing
  `BusinessValidationException(StringConstants.UnsupportedSortField)` on an
  unknown field), skip/take, and maps to `TResponse`. Being `internal`, it can
  only be called from services inside `RpgDemo.Business` — same constraint
  `BansService` already lives under.
- `src/RpgDemo.Business/Services/SortMap.cs` (`internal sealed`) is a
  case-insensitive field allow-list with a mandatory tie-breaker `ThenBy`, e.g.
  `BansService.cs:24-27`.
- Existing reference implementation to clone from: `BansController.cs` (routes
  `POST /`, `POST /unban`, `GET /`) + `BansService.QueryAsync`
  (`BansService.cs:117-137`).
- Roles/policies: `src/RpgDemo.Business/Models/Auth/AppRoles.cs` defines
  `AppRoles.Admin`/`Moderator`/`User`. `AppPolicies.RequireModerator` is
  already wired in `src/RpgDemo.Api/Helpers/AuthorizationExtensions.cs:12-13`
  as `policy.RequireRole(AppRoles.Admin, AppRoles.Moderator)` — it **already
  grants both roles**, so no new policy is needed; just reuse
  `[Authorize(Policy = AppPolicies.RequireModerator)]` exactly like
  `BansController`.
- `AppUser : IdentityUser` (`src/RpgDemo.Data/Entities/AppUser.cs`) only adds
  `CreatedAt` and `RefreshTokens` — `Id`, `UserName`, `Email` come from
  `IdentityUser`. Since commit `68e229c` (`docs/plans/username-primary-identifier-plan.md`),
  **`UserName` is the primary user-facing identifier**; `Email` is secondary
  (recovery channel only). The new `UserResponse` should expose both but treat
  `UserName` as primary, unlike `UserBanResponse` which still surfaces
  `UserEmail` — a pre-existing inconsistency, not fixed here (see Out of
  Scope).
- `AppDbContext : IdentityDbContext<AppUser>` (`src/RpgDemo.Data/AppDbContext.cs`)
  currently exposes the standard Identity `DbSet<AppUser> Users`,
  `DbSet<IdentityRole> Roles`, `DbSet<IdentityUserRole<string>> UserRoles`
  from the base class, plus `DbSet<UserBan> UserBans`
  (`src/RpgDemo.Data/Entities/UserBan.cs`). `UserBanQueryExtensions.Active(utcNow)`
  (`src/RpgDemo.Business/Services/UserBanQueryExtensions.cs:7-8`) filters to
  currently-active bans and is reused as-is.
- No Users controller exists yet.
- **`AppUser` has no navigation property for its roles today.** The base
  `IdentityDbContext<AppUser>` wires up the `AspNetUserRoles` join table
  internally, but with a *shadow* (nav-property-less) relationship — you
  cannot `.Include(u => u.Roles)` today. Bolting a skip-navigation
  (`HasMany(u => u.Roles).WithMany().UsingEntity<IdentityUserRole<string>>(...)`)
  on top of the base configuration was tried and **rejected**: it targets the
  same `UserId`/`RoleId` foreign keys the base class already claims, and EF
  Core throws at model-build time because a property pair can't back two
  relationships at once. Fixed properly below by giving Identity a named
  `TUserRole` type instead.

## Decisions

- **Give `AppUser` a real `UserRoles` navigation via a custom `TUserRole`
  type**, rather than hand-joining `UserRoles`/`Roles` every time role data is
  needed (see Data Model section). This was prototyped directly in this repo
  to confirm it's safe:
  - Added `AppUserRole : IdentityUserRole<string>` with `User`/`Role` nav
    properties, added `AppUser.UserRoles : ICollection<AppUserRole>`, switched
    `AppDbContext` to the 8-generic-parameter `IdentityDbContext<AppUser,
    IdentityRole, string, IdentityUserClaim<string>, AppUserRole,
    IdentityUserLogin<string>, IdentityRoleClaim<string>,
    IdentityUserToken<string>>` overload, and added
    `AppUserRoleConfiguration` (`IEntityTypeConfiguration<AppUserRole>`)
    re-declaring the `User`/`Role` relationships with named navigations on the
    same foreign keys the base class already sets up.
  - `dotnet build` on the full solution: **0 errors, 0 warnings** — nothing
    else in the codebase (`BansService`, `AuthService`,
    `ServiceCollectionExtensions`'s `AddIdentity<AppUser,
    IdentityRole>().AddEntityFrameworkStores<AppDbContext>()`, etc.) needed to
    change; `AddEntityFrameworkStores` infers the store types from
    `AppDbContext`'s base-class generic arguments automatically.
  - `dotnet ef migrations add` against this change: generated migration had a
    **fully empty `Up`/`Down`** — confirmed no-op, since only navigation
    metadata was added, no columns/keys/tables changed. (The prototype
    migration was removed again after confirming this — a real migration
    still needs to be generated and committed as part of implementing this
    plan; see Data Model section.)
  - This makes `dbContext.Users.Include(u => u.UserRoles).ThenInclude(ur =>
    ur.Role)` work everywhere going forward, not just in this endpoint.
- **Filters kept minimal and moderation-relevant**: `Search` (substring match
  against `UserName` OR `Email`), `Role` (exact role name), `IsBanned`
  (nullable bool — actively banned right now, via `UserBans.Active`). No
  other filters are added since none were requested and none of the
  properties on `AppUser` today would warrant more (YAGNI).
- **Sortable fields**: `UserName` (default, ascending), `Email`, `CreatedAt`
  — tie-breaker `Id`, matching the `SortMap<TEntity>` pattern used by
  `BansService`/`GameSystemService`.
- **Ban status still needs one small follow-up query, not a navigation.**
  Only `Roles` was asked to become a real navigation; adding a `Bans`
  collection to `AppUser` is a separate, bigger change (bans are a
  time-bounded history, not a simple current-state relationship) and out of
  scope here. `IsBanned` per page is resolved with one query scoped to the
  page's user IDs (`dbContext.UserBans.Active(now).Where(b =>
  userIds.Contains(b.UserId))...`), same technique the original draft used
  for roles before this revision.
- **Role filter** now reads naturally through the navigation:
  `query.Where(u => u.UserRoles.Any(ur => ur.Role.Name == request.Role))`.
- **Authorization**: class-level `[Authorize(Policy =
  AppPolicies.RequireModerator)]`, identical to `BansController` — grants
  Admin and Moderator, denies plain `User`.
- **No GET-by-id endpoint.** Only the query/list endpoint was requested; a
  single-user lookup can be added later if needed (see Out of Scope).

## Data Model

### `src/RpgDemo.Data/Entities/AppUserRole.cs` (new)

```csharp
using Microsoft.AspNetCore.Identity;

namespace RpgDemo.Data.Entities;

public class AppUserRole : IdentityUserRole<string>
{
    public AppUser User { get; set; } = null!;
    public IdentityRole Role { get; set; } = null!;
}
```

### `src/RpgDemo.Data/Entities/AppUser.cs`

Add one navigation property:

```csharp
public class AppUser : IdentityUser
{
    public DateTime CreatedAt { get; set; }
    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
    public ICollection<AppUserRole> UserRoles { get; set; } = [];
}
```

### `src/RpgDemo.Data/Configurations/AppUserRoleConfiguration.cs` (new)

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RpgDemo.Data.Entities;

namespace RpgDemo.Data.Configurations;

public class AppUserRoleConfiguration : IEntityTypeConfiguration<AppUserRole>
{
    public void Configure(EntityTypeBuilder<AppUserRole> builder)
    {
        builder.HasOne(ur => ur.User)
            .WithMany(u => u.UserRoles)
            .HasForeignKey(ur => ur.UserId)
            .IsRequired();

        builder.HasOne(ur => ur.Role)
            .WithMany()
            .HasForeignKey(ur => ur.RoleId)
            .IsRequired();
    }
}
```

Picked up automatically via
`builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly)` in
`AppDbContext.OnModelCreating` — same mechanism as `UserBanConfiguration`.

### `src/RpgDemo.Data/AppDbContext.cs`

Change the base type to plug in `AppUserRole` as `TUserRole`:

```csharp
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RpgDemo.Data.Entities;

namespace RpgDemo.Data;

public class AppDbContext : IdentityDbContext<AppUser, IdentityRole, string, IdentityUserClaim<string>, AppUserRole,
    IdentityUserLogin<string>, IdentityRoleClaim<string>, IdentityUserToken<string>>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<GameSystem> GameSystems => Set<GameSystem>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<UserBan> UserBans => Set<UserBan>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
```

`dbContext.UserRoles` changes type from `DbSet<IdentityUserRole<string>>` to
`DbSet<AppUserRole>`. Nothing else references that DbSet's concrete type
today, so this is source-compatible everywhere else in the codebase.

### New EF migration (verified empty)

Run:

```bash
dotnet tool restore
cd src/RpgDemo.Data
dotnet tool run dotnet-ef migrations add AddAppUserRoleNavigation \
  --project . --startup-project ../RpgDemo.Api -o Migrations
```

This was already dry-run in this repo to de-risk the plan — the generated
migration's `Up`/`Down` were both empty, because only entity-model navigation
metadata changed, not any table/column/key. Commit the (empty) migration
anyway, since the model snapshot itself changes and must stay in sync with
what's actually mapped.

## Business Layer

### `src/RpgDemo.Business/Models/Users/` (new folder)

#### `UserQueryRequest.cs`

```csharp
using RpgDemo.Business.Models.Common;

namespace RpgDemo.Business.Models.Users;

public class UserQueryRequest : PagedRequest
{
    public string? Search { get; set; }

    public string? Role { get; set; }

    public bool? IsBanned { get; set; }
}
```

#### `UserResponse.cs`

```csharp
namespace RpgDemo.Business.Models.Users;

public class UserResponse
{
    public string Id { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public IReadOnlyList<string> Roles { get; set; } = [];
    public bool IsBanned { get; set; }
}
```

### `src/RpgDemo.Business/Mappers/UserMapper.cs` (new)

```csharp
using RpgDemo.Business.Models.Users;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Mappers;

public static class UserMapper
{
    public static UserResponse ToResponse(this AppUser entity, bool isBanned) => new()
    {
        Id = entity.Id,
        UserName = entity.UserName ?? string.Empty,
        Email = entity.Email ?? string.Empty,
        CreatedAt = entity.CreatedAt,
        Roles = entity.UserRoles.Select(ur => ur.Role.Name!).ToList(),
        IsBanned = isBanned,
    };
}
```

`entity.UserRoles` and `.Role.Name` now come straight off the navigation —
callers just need to `.Include(u => u.UserRoles).ThenInclude(ur => ur.Role)`
before mapping.

### `src/RpgDemo.Business/Interfaces/IUsersService.cs` (new)

```csharp
using RpgDemo.Business.Models.Common;
using RpgDemo.Business.Models.Users;

namespace RpgDemo.Business.Interfaces;

public interface IUsersService
{
    Task<PagedResponse<UserResponse>> QueryAsync(UserQueryRequest request, CancellationToken ct = default);
}
```

### `src/RpgDemo.Business/Services/UsersService.cs` (new)

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Mappers;
using RpgDemo.Business.Models.Common;
using RpgDemo.Business.Models.Users;
using RpgDemo.Data;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Services;

public class UsersService(AppDbContext dbContext, ILogger<UsersService> logger) : IUsersService
{
    private static readonly SortMap<AppUser> SortMap =
        new SortMap<AppUser>(nameof(AppUser.UserName), SortDirection.Asc, u => u.Id)
            .Add(nameof(AppUser.UserName), u => u.UserName!)
            .Add(nameof(AppUser.Email), u => u.Email!)
            .Add(nameof(AppUser.CreatedAt), u => u.CreatedAt);

    public async Task<PagedResponse<UserResponse>> QueryAsync(UserQueryRequest request, CancellationToken ct = default)
    {
        logger.LogDebug("Querying users");
        var now = DateTime.UtcNow;
        IQueryable<AppUser> query = dbContext.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role);

        if (!string.IsNullOrWhiteSpace(request.Search))
            query = query.Where(u => u.UserName!.Contains(request.Search) || u.Email!.Contains(request.Search));

        if (!string.IsNullOrWhiteSpace(request.Role))
            query = query.Where(u => u.UserRoles.Any(ur => ur.Role.Name == request.Role));

        if (request.IsBanned is { } isBanned)
            query = query.Where(u => dbContext.UserBans.Active(now).Any(b => b.UserId == u.Id) == isBanned);

        var page = await query.ToPagedResponseAsync(request, SortMap, u => u, ct);
        var userIds = page.Items.Select(u => u.Id).ToList();

        var bannedUserIds = (await dbContext.UserBans
                .Active(now)
                .Where(b => userIds.Contains(b.UserId))
                .Select(b => b.UserId)
                .Distinct()
                .ToListAsync(ct))
            .ToHashSet();

        var result = new PagedResponse<UserResponse>
        {
            Items = page.Items
                .Select(u => u.ToResponse(bannedUserIds.Contains(u.Id)))
                .ToList(),
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
        };

        logger.LogDebug("Retrieved {Count} of {Total} users", result.Items.Count, result.TotalCount);
        return result;
    }
}
```

Roles are now loaded via `Include`/`ThenInclude` — no manual `UserRoles`/`Roles`
joins in the service. Only the ban-status lookup remains a small follow-up
query, scoped to the page's user IDs (see Decisions).

### `src/RpgDemo.Business/ServiceCollectionExtensions.cs`

Add one line alongside the existing service registrations:

```csharp
services.AddScoped<IUsersService, UsersService>();
```

## API Layer

### `src/RpgDemo.Api/Controllers/UsersController.cs` (new)

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;
using RpgDemo.Business.Models.Common;
using RpgDemo.Business.Models.Users;

namespace RpgDemo.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = AppPolicies.RequireModerator)]
public class UsersController(IUsersService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResponse<UserResponse>>> Query([FromQuery] UserQueryRequest request, CancellationToken ct)
    {
        return await service.QueryAsync(request, ct);
    }
}
```

## Tests

### `tests/RpgDemo.Business.Tests/Services/UsersServiceTests.cs` (new)

Follow the `BansServiceTests` template (`AppDbContext` on
`UseInMemoryDatabase`, no `UserManager` needed here since `UsersService` only
depends on `AppDbContext` + `ILogger<UsersService>`). Seed `AppUser`,
`IdentityRole`, `AppUserRole` (not the base `IdentityUserRole<string>` — the
DbSet is now `DbSet<AppUserRole>`), and `UserBan` rows directly via
`_context.Users.Add(...)` / `_context.Roles.Add(...)` /
`_context.UserRoles.Add(new AppUserRole { UserId = ..., RoleId = ... })` /
`_context.UserBans.Add(...)` + `SaveChangesAsync()`. Cases (AAA style,
`MethodName_Scenario_ExpectedOutcome` naming):

- `QueryAsync_NoFilters_ReturnsAllUsersSortedByUserNameAscending`
- `QueryAsync_WithSearch_MatchesUserNameOrEmailSubstring`
- `QueryAsync_WithRoleFilter_ReturnsOnlyUsersAssignedThatRole`
- `QueryAsync_WithIsBannedTrue_ReturnsOnlyActivelyBannedUsers`
- `QueryAsync_WithIsBannedFalse_ExcludesActivelyBannedUsers`
- `QueryAsync_ExpiredBan_IsNotTreatedAsActive` (a `UserBan` with
  `BannedUntil` in the past must not count toward `IsBanned = true`)
- `QueryAsync_UnsupportedSortField_ThrowsBusinessValidationException`
- `QueryAsync_PageBeyondResults_ReturnsEmptyItemsWithCorrectTotalCount`
- `QueryAsync_UserWithMultipleRoles_ReturnsAllRoleNamesInResponse`

### `tests/RpgDemo.Api.Tests/Controllers/UsersControllerTests.cs` (new)

Follow `BansControllerTests` (`Substitute.For<IUsersService>()`,
constructor-injects into `UsersController`):

- `Query_PassesRequestThrough_ReturnsEnvelopeFromService`

### Existing tests to sanity-check

`AppUser`/`AppDbContext` gain a new nav property and a wider `IdentityDbContext`
generic signature — re-run `AuthServiceTests` and `BansServiceTests` (both
already use `AppDbContext`) to confirm nothing there broke. No changes to
those tests are expected (they don't reference `TUserRole` directly), but it
was flagged in the prototype build (`dotnet build` on the full solution came
back clean) — running `dotnet test` is the remaining confirmation step for a
real implementation.

## Implementation order

1. `AppUserRole` entity, `AppUser.UserRoles` nav, `AppUserRoleConfiguration`,
   `AppDbContext` generic signature change, new (empty) migration.
2. `dotnet build` + `dotnet test` — confirm no regressions from step 1 alone
   before adding any new endpoint code.
3. `UserQueryRequest`, `UserResponse` (Business/Models/Users).
4. `UserMapper`.
5. `IUsersService`, `UsersService` — write `UsersServiceTests` first per TDD
   (RED), then implement (GREEN).
6. Register `IUsersService` in `ServiceCollectionExtensions`.
7. `UsersController` — write `UsersControllerTests` first (RED), then
   implement (GREEN).
8. Run full test suite; verify coverage.

## Verification

- `dotnet build` — no warnings.
- `dotnet test` — new `UsersServiceTests` and `UsersControllerTests` pass,
  no regressions elsewhere.
- Manual check (or via `docs/*-api-test-report.md`-style live test): a
  `User`-role JWT gets `403` from `GET /api/users`; a `Moderator` or `Admin`
  JWT gets `200` with a correctly paged/sorted `PagedResponse<UserResponse>`.

## Out of Scope (defer)

- A `GET /api/users/{id}` single-user lookup endpoint.
- Adding a `Bans` navigation collection to `AppUser` (bans are a time-bounded
  history with multiple rows per user over time, not a simple current-state
  relationship like roles — a bigger design question than this endpoint
  needs).
- Reconciling `UserBanResponse.UserEmail` (and `BannedByEmail`/
  `UnbannedByEmail`) to use `UserName` instead of `Email`, for consistency
  with the username-primary-identifier migration — pre-existing, unrelated to
  this endpoint.
- Case-insensitive `Search`: this project uses PostgreSQL (`UseNpgsql` in
  `src/RpgDemo.Data/ServiceCollectionExtensions.cs`), whose default collation
  makes `LIKE`/`Contains` case-sensitive — same as EF Core's InMemory test
  provider, so no test/production divergence here. If case-insensitive search
  is wanted later, use `EF.Functions.ILike` (Npgsql-specific) rather than
  `.Contains()`; not done here since it wasn't requested and the existing
  codebase doesn't do case-insensitive matching anywhere else either.
