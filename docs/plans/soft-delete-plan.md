# Game System Soft Delete — Implementation Plan

## Goal

Replace the hard delete of `GameSystem` with soft deletion: `DELETE` marks the
row (`DeletedAt` + `DeletedByUserId`) instead of removing it, an EF Core global
query filter hides marked rows from every normal query, and moderators get a
trash view (`GET /api/game-systems/deleted`) plus a restore endpoint
(`POST /api/game-systems/{id}/restore`). This also establishes the repo-wide
soft-delete pattern (`ISoftDeletable` + per-entity query filter) that future
entities adopt.

## Current state (what this replaces)

- `GameSystemService.DeleteAsync` hard-deletes via
  `context.GameSystems.Remove(existing)` and returns `bool`
  (`src/Unrolld.Business/Services/GameSystemService.cs:75`). Deleted data is
  unrecoverable.
- `DELETE /api/game-systems/{id}` → `NoContent()`/`NotFound()`
  (`src/Unrolld.Api/Controllers/GameSystemsController.cs:42`), reachable by any
  authenticated user (controller-level `AppPolicies.RequireUser`).
- `GameSystem` has **no** `IEntityTypeConfiguration<T>` class today (data
  annotations only, no indexes beyond the PK) — this plan adds its first one.
- `GetByIdAsync`/`UpdateAsync`/`DeleteAsync` all load via
  `context.GameSystems.FindAsync([id], ct)`.
- No other entity is ever hard-deleted: `UserBan` is append-only audit history,
  `RefreshToken` has its own lifecycle (revocation), `AppUser` is never deleted.

## Decisions

- **Timestamp is the state, no `IsDeleted` bool**: live means
  `DeletedAt == null`. This is the existing project idiom — `UserBan` models
  "active" as `UnbannedAt == null` (entity computed property + the
  `IX_UserBans_UserId_Active` filtered index). A separate bool column would be
  a second source of truth to keep in sync for zero benefit.
- **`ISoftDeletable` interface in `Data/Entities/`** with `DeletedAt` and
  `DeletedByUserId`. With one implementor it is deliberately thin — its job is
  to *name* the pattern (greppable, referenced from AGENTS.md), not to power
  generic machinery. The `DeletedByUser` navigation stays on the entity, not
  the interface (navigations are per-entity concerns).
- **Global query filter, registered per entity config**:
  `builder.HasQueryFilter(g => g.DeletedAt == null)` in a new
  `GameSystemConfiguration`. Every LINQ query — including the `CountAsync`
  inside `ToPagedResponseAsync` — excludes deleted rows with no call-site
  changes. **No reflection/convention loop** over `ISoftDeletable` types in
  `OnModelCreating`: AGENTS.md mandates dedicated configuration classes, and
  one explicit line per entity beats a generic expression-tree builder for a
  pattern with one (eventually few) adopters.
- **`IgnoreQueryFilters()` only where deleted data is the point**: exactly two
  service methods (`GetDeletedAsync`, `RestoreAsync`) may bypass the filter,
  via the named `OnlyDeleted()` extension where possible. Never in controllers,
  never as a "just in case" escape hatch.
- **Replace `FindAsync` with `FirstOrDefaultAsync(g => g.Id == id)`** in
  `GetByIdAsync`/`UpdateAsync`/`DeleteAsync`. `FindAsync` short-circuits to the
  change tracker: an already-tracked soft-deleted instance (seeded in a test
  sharing the service's context, or loaded earlier via `IgnoreQueryFilters()`)
  would be returned **bypassing the query filter**. `FirstOrDefaultAsync`
  always evaluates the filter against the store, so a deleted row is reliably
  invisible regardless of tracker state.
- **Actor is recorded, no `UserManager` lookup**: `DeleteAsync` gains a
  `ClaimsPrincipal actingUserPrincipal` first parameter (exact `BansService`
  precedent; the controller passes `User`) and stores
  `actingUserPrincipal.GetUserId()`. The id comes from a security-stamp-
  validated JWT, so no existence check is needed. FK to `AspNetUsers` with
  `OnDelete(SetNull)` and an `AppUser? DeletedByUser` navigation mirror
  `UserBan.BannedByUser`, letting the trash view show the deleter's email the
  way `UserBanResponse.BannedByEmail` does.
- **Authorization: delete stays User-level, trash/restore are Moderator**.
  `DELETE` keeps the controller-level `RequireUser` policy (unchanged behavior;
  redesigning who may delete is out of scope). `GET /deleted` and
  `POST /{id}/restore` carry action-level
  `[Authorize(Policy = AppPolicies.RequireModerator)]` — multiple `[Authorize]`
  attributes AND-combine, so the action policy tightens on top of the
  controller policy. Model: users can delete; moderators can inspect and
  recover. Matches bans being a Moderator feature.
- **Trash view is a separate endpoint, not `includeDeleted=true`**: a query
  parameter that flips authorization would force ad-hoc role checks inside the
  controller/service, which AGENTS.md forbids ("don't check roles ad hoc — add
  a policy"). A dedicated action gets a declarative policy attribute and its
  own response type.
- **Dedicated `DeletedGameSystemResponse`** (adds `DeletedAt`,
  `DeletedByEmail`) instead of nullable soft-delete fields on
  `GameSystemResponse` — the public contract stays untouched and the trash DTO
  follows the `UserBanResponse` actor-email precedent.
- **Restore semantics mirror unban**: unknown id → `null` → 404 ("not found"
  is a normal outcome, per the `bool`/`T?` convention); id exists but is *not*
  deleted → `BusinessValidationException` → 400 (the `UserNotCurrentlyBanned`
  precedent — the caller's assumption about state is wrong, and that is worth
  distinguishing from "never existed"). Successful restore returns the live
  resource (200 with body, same shape as `Update`).
- **Restore clears `DeletedAt` and `DeletedByUserId`** — the row returns to
  plain live state. Preserving who-deleted-what across restores is an audit-log
  feature, explicitly out of scope.
- **Deleting an already-deleted id returns `false` → 404**: the filter hides
  it, identical to the current hard-delete behavior for a missing row. No
  special "already deleted" error (indistinguishable from absent by design).
- **Second `SortMap` for the trash view**, defaulting to `deletedAt desc`
  (recycle-bin ordering: most recently deleted first) with `name`, `createdAt`,
  `deletedAt` fields. The public list's `SortMap` is untouched, so
  `sortBy=deletedAt` stays invalid (400) on `GET /api/game-systems` — deleted
  metadata does not leak into the public contract.
- **`GameSystemQueryExtensions`** (the `UserBanQueryExtensions` precedent):
  the name filter moves out of `GetAllAsync` into `WhereNameContains`, shared
  with `GetDeletedAsync`; `OnlyDeleted()` names the filter bypass. Static
  extension class in `Business/Services/`, not an injected helper.
- **No new indexes**: no unique index exists on `Name` (verified against the
  model snapshot), so there is no partial-unique-index (`WHERE "DeletedAt" IS
  NULL`) dance, and a partial index on `DeletedAt` for two small tables is
  YAGNI. EF adds the FK index on `DeletedByUserId` by convention. **If `Name`
  uniqueness is ever introduced, it must be a filtered index excluding deleted
  rows** — recorded here so that future plan doesn't trip over trash rows.
- **Hard delete is removed entirely** — no purge endpoint, no retention job
  (YAGNI). If a row ever truly must go, that is a SQL operation, not an API
  feature.

## Contract

### Endpoints

```
DELETE /api/game-systems/{id}            (RequireUser, unchanged route/shape)
  204 NoContent  — row soft-deleted
  404 NotFound   — unknown id OR already deleted

POST /api/game-systems/{id}/restore      (RequireModerator)
  200 OK         — GameSystemResponse of the restored row
  404 NotFound   — id does not exist at all
  400 ProblemDetails — id exists but is not deleted (GameSystemNotDeleted)

GET /api/game-systems/deleted            (RequireModerator)
  200 OK — PagedResponse<DeletedGameSystemResponse>
  Query string: page/pageSize/sortBy/sortDirection/name (GameSystemQueryRequest)
  sortBy ∈ { name, createdAt, deletedAt }, default deletedAt desc
```

`GET /api/game-systems/deleted` does not collide with `GET
/api/game-systems/{id:guid}` — the `:guid` constraint rejects `deleted`.

Existing `GET`/`GET {id}`/`POST`/`PUT` are behaviorally unchanged except that
soft-deleted rows are invisible to them (404 / excluded from lists and
`totalCount`).

### Trash item body

```json
{
  "id": "…", "name": "…", "description": "…", "coverImageUrl": "…",
  "createdAt": "2026-07-06T10:00:00Z",
  "deletedAt": "2026-07-06T12:34:56Z",
  "deletedByEmail": "moderator@example.com"
}
```

## New files

### `src/Unrolld.Data/Entities/ISoftDeletable.cs`

```csharp
namespace Unrolld.Data.Entities;

/// <summary>
/// Soft-deleted via a global query filter: DeletedAt == null means live.
/// Implementors register HasQueryFilter(e => e.DeletedAt == null) in their
/// IEntityTypeConfiguration.
/// </summary>
public interface ISoftDeletable
{
    DateTime? DeletedAt { get; set; }
    string? DeletedByUserId { get; set; }
}
```

### `src/Unrolld.Data/Configurations/GameSystemConfiguration.cs`

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Unrolld.Data.Entities;

namespace Unrolld.Data.Configurations;

public class GameSystemConfiguration : IEntityTypeConfiguration<GameSystem>
{
    public void Configure(EntityTypeBuilder<GameSystem> builder)
    {
        builder.HasKey(g => g.Id);

        builder.HasQueryFilter(g => g.DeletedAt == null);

        builder.HasOne(g => g.DeletedByUser)
            .WithMany()
            .HasForeignKey(g => g.DeletedByUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
```

(Picked up automatically by `ApplyConfigurationsFromAssembly` in
`AppDbContext.OnModelCreating` — no `AppDbContext` change.)

### `src/Unrolld.Business/Models/GameSystem/DeletedGameSystemResponse.cs`

```csharp
namespace Unrolld.Business.Models.GameSystem;

public class DeletedGameSystemResponse
{
    public Guid Id { get; set; }
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? CoverImageUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedByEmail { get; set; }
}
```

### `src/Unrolld.Business/Services/GameSystemQueryExtensions.cs`

```csharp
using Microsoft.EntityFrameworkCore;
using Unrolld.Data.Entities;

namespace Unrolld.Business.Services;

internal static class GameSystemQueryExtensions
{
    // ToLower().Contains translates to LOWER(...) LIKE on Npgsql and also runs
    // on the InMemory provider; EF.Functions.ILike is Npgsql-only and would
    // break the test suite.
    public static IQueryable<GameSystem> WhereNameContains(this IQueryable<GameSystem> query, string? name) =>
        string.IsNullOrWhiteSpace(name)
            ? query
            : query.Where(g => g.Name.ToLower().Contains(name.ToLower()));

    public static IQueryable<GameSystem> OnlyDeleted(this IQueryable<GameSystem> query) =>
        query.IgnoreQueryFilters().Where(g => g.DeletedAt != null);
}
```

## Modified files

### `src/Unrolld.Data/Entities/GameSystem.cs` (full new contents)

```csharp
using System.ComponentModel.DataAnnotations;

namespace Unrolld.Data.Entities;

public class GameSystem : ISoftDeletable
{
    public Guid Id { get; set; }

    [MaxLength(200)]
    public string Name { get; set; } = default!;
    [MaxLength(2000)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string? CoverImageUrl { get; set; }
    public DateTime CreatedAt { get; set; }

    public DateTime? DeletedAt { get; set; }
    public string? DeletedByUserId { get; set; }
    public AppUser? DeletedByUser { get; set; }
}
```

### `src/Unrolld.Business/Constants/StringConstants.cs`

Add a new group after `// Bans`:

```csharp
// Game systems
public const string GameSystemNotDeleted = "Game system '{0}' is not deleted.";
```

### `src/Unrolld.Business/Interfaces/IGameSystemService.cs`

Add `using System.Security.Claims;`. Replace the `DeleteAsync` signature and
append the two new methods:

```csharp
Task<bool> DeleteAsync(ClaimsPrincipal actingUserPrincipal, Guid id, CancellationToken ct = default);
Task<GameSystemResponse?> RestoreAsync(Guid id, CancellationToken ct = default);
Task<PagedResponse<DeletedGameSystemResponse>> GetDeletedAsync(GameSystemQueryRequest request, CancellationToken ct = default);
```

### `src/Unrolld.Business/Mappers/GameSystemMapper.cs`

Add:

```csharp
public static DeletedGameSystemResponse ToDeletedResponse(this GameSystem entity) => new()
{
    Id = entity.Id,
    Name = entity.Name,
    Description = entity.Description,
    CoverImageUrl = entity.CoverImageUrl,
    CreatedAt = entity.CreatedAt,
    DeletedAt = entity.DeletedAt,
    DeletedByEmail = entity.DeletedByUser?.Email,
};
```

### `src/Unrolld.Business/Services/GameSystemService.cs`

New usings: `System.Security.Claims`, `Microsoft.EntityFrameworkCore`,
`Unrolld.Business.Constants`, `Unrolld.Business.Exceptions`.

Add the trash sort map next to the existing `SortMap` field:

```csharp
private static readonly SortMap<GameSystem> DeletedSortMap =
    new SortMap<GameSystem>(nameof(GameSystem.DeletedAt), SortDirection.Desc, g => g.Id)
        .Add(nameof(GameSystem.Name), g => g.Name)
        .Add(nameof(GameSystem.CreatedAt), g => g.CreatedAt)
        .Add(nameof(GameSystem.DeletedAt), g => g.DeletedAt!);
```

`GetAllAsync` — the inline name filter becomes:

```csharp
IQueryable<GameSystem> query = context.GameSystems.WhereNameContains(request.Name);
```

`GetByIdAsync` and `UpdateAsync` — replace
`await context.GameSystems.FindAsync([id], ct)` with

```csharp
await context.GameSystems.FirstOrDefaultAsync(g => g.Id == id, ct)
```

(see the `FindAsync` decision above; behavior is otherwise identical).

`DeleteAsync` — full replacement:

```csharp
public async Task<bool> DeleteAsync(ClaimsPrincipal actingUserPrincipal, Guid id, CancellationToken ct = default)
{
    logger.LogDebug("Soft-deleting game system {Id}", id);
    var existing = await context.GameSystems.FirstOrDefaultAsync(g => g.Id == id, ct);
    if (existing is null)
    {
        logger.LogDebug("Game system {Id} not found for deletion", id);
        return false;
    }

    existing.DeletedAt = DateTime.UtcNow;
    existing.DeletedByUserId = actingUserPrincipal.GetUserId();
    await context.SaveChangesAsync(ct);
    logger.LogDebug("Soft-deleted game system {Id}", id);
    return true;
}
```

New methods:

```csharp
public async Task<GameSystemResponse?> RestoreAsync(Guid id, CancellationToken ct = default)
{
    logger.LogDebug("Restoring game system {Id}", id);
    var existing = await context.GameSystems
        .IgnoreQueryFilters()
        .FirstOrDefaultAsync(g => g.Id == id, ct);
    if (existing is null)
    {
        logger.LogDebug("Game system {Id} not found for restore", id);
        return null;
    }

    if (existing.DeletedAt is null)
        throw new BusinessValidationException(string.Format(StringConstants.GameSystemNotDeleted, id));

    existing.DeletedAt = null;
    existing.DeletedByUserId = null;
    await context.SaveChangesAsync(ct);
    logger.LogDebug("Restored game system {Id}", id);
    return existing.ToResponse();
}

public async Task<PagedResponse<DeletedGameSystemResponse>> GetDeletedAsync(GameSystemQueryRequest request, CancellationToken ct = default)
{
    logger.LogDebug("Retrieving deleted game systems page {Page} size {PageSize}", request.Page, request.PageSize);

    var query = context.GameSystems
        .OnlyDeleted()
        .Include(g => g.DeletedByUser)
        .WhereNameContains(request.Name);

    var result = await query.ToPagedResponseAsync(request, DeletedSortMap, e => e.ToDeletedResponse(), ct);
    logger.LogDebug("Retrieved {Count} of {Total} deleted game systems", result.Items.Count, result.TotalCount);
    return result;
}
```

### `src/Unrolld.Api/Controllers/GameSystemsController.cs`

`Delete` passes the acting principal; two new actions. No new usings needed
(`Microsoft.AspNetCore.Authorization` and `Unrolld.Business.Models.Auth` are
already imported).

```csharp
[HttpDelete("{id:guid}")]
public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
{
    var deleted = await service.DeleteAsync(User, id, ct);
    return deleted ? NoContent() : NotFound();
}

[HttpPost("{id:guid}/restore")]
[Authorize(Policy = AppPolicies.RequireModerator)]
public async Task<ActionResult<GameSystemResponse>> Restore(Guid id, CancellationToken ct)
{
    var result = await service.RestoreAsync(id, ct);
    return result is null ? NotFound() : result;
}

[HttpGet("deleted")]
[Authorize(Policy = AppPolicies.RequireModerator)]
public async Task<ActionResult<PagedResponse<DeletedGameSystemResponse>>> GetDeleted(
    [FromQuery] GameSystemQueryRequest request, CancellationToken ct)
{
    return await service.GetDeletedAsync(request, ct);
}
```

### `AGENTS.md`

Append to the **Entities & EF Core** section:

> - Soft-deletable entities implement `ISoftDeletable` (`Data/Entities/`) and
>   register `HasQueryFilter(e => e.DeletedAt == null)` in their
>   `IEntityTypeConfiguration<T>`; `DeletedAt == null` **is** the liveness
>   state — never add a redundant `IsDeleted` column. Deletion sets
>   `DeletedAt`/`DeletedByUserId` instead of calling `Remove(...)`.
>   `IgnoreQueryFilters()` is allowed only in service methods whose purpose is
>   deleted data (trash listing, restore). Load filtered entities with
>   `FirstOrDefaultAsync(e => e.Id == id)`, not `FindAsync` — `FindAsync` can
>   return a tracked soft-deleted instance, bypassing the filter. If a
>   soft-deletable entity ever gets a unique index, it must be filtered with
>   `WHERE "DeletedAt" IS NULL`.

## Migration

After the entity/configuration changes compile:

```bash
dotnet tool restore
dotnet ef migrations add AddGameSystemSoftDelete --project src/Unrolld.Data --startup-project src/Unrolld.Api
```

Expected generated `Up` (eyeball, don't hand-edit):

- `AddColumn` `DeletedAt` — `timestamp with time zone`, nullable.
- `AddColumn` `DeletedByUserId` — `text`, nullable.
- `CreateIndex` `IX_GameSystems_DeletedByUserId` (FK index by convention).
- `AddForeignKey` `GameSystems.DeletedByUserId → AspNetUsers.Id`,
  `onDelete: SetNull`.

`Down` drops them in reverse. The query filter is client-side model metadata —
it produces no migration operations. Migrations apply automatically on startup
(`app.ApplyMigrations()`); nothing manual against a running DB.

## Not in scope

- Soft delete for other entities: `UserBan` is append-only audit history (bans
  are *ended*, never deleted), `RefreshToken` already has its lifecycle
  (revocation + reasons), `AppUser` deletion is a GDPR/anonymization feature of
  its own. They adopt `ISoftDeletable` only when a real requirement appears.
- Purge (hard-delete) endpoint or retention/auto-purge job — YAGNI.
- A deletion audit trail that survives restore (restore wipes
  `DeletedAt`/`DeletedByUserId` by design).
- Cascading soft delete — `GameSystem` has no dependents; the first
  soft-deletable entity with children must decide cascade semantics in its own
  plan.
- Changing who may `DELETE` (stays at the controller-level `RequireUser`
  policy).
- Name uniqueness / filtered unique indexes — no uniqueness exists today (see
  Decisions for the constraint on whoever adds it).

## Tests (TDD order — write these first)

Conventions as everywhere: xUnit `Assert.*`, AAA comments, InMemory
`AppDbContext` with a fresh GUID-named database per class, `IDisposable`;
NSubstitute only in controller tests. `InternalsVisibleTo` already exposes
internal types (`GameSystemQueryExtensions`) to `Unrolld.Business.Tests`.

### `tests/Unrolld.Business.Tests/Services/GameSystemServiceTests.cs` (update + extend)

Mechanical update: existing `DeleteAsync(id)` calls become
`DeleteAsync(Principal("actor-1"), id)`. Copy the `Principal(string? userId)`
helper from `BansServiceTests` (builds a `ClaimsPrincipal` with a
`JwtRegisteredClaimNames.Sub` claim).

New tests (seed deleted rows by setting `DeletedAt`/`DeletedByUserId` directly
on the seeded entity):

- `DeleteAsync_OnExistingId_SetsDeletedAtAndDeletedByUserId` — returns `true`;
  assert fields via `_context.GameSystems.IgnoreQueryFilters()`.
- `DeleteAsync_OnAlreadyDeletedId_ReturnsFalse`.
- `GetAllAsync_OnDeletedRows_ExcludesThemFromItemsAndTotalCount`.
- `GetByIdAsync_OnDeletedId_ReturnsNull`.
- `UpdateAsync_OnDeletedId_ReturnsNull`.
- `RestoreAsync_OnDeletedId_ClearsDeletionFieldsAndReturnsResponse` — also
  assert the row is visible to `GetAllAsync` again.
- `RestoreAsync_OnUnknownId_ReturnsNull`.
- `RestoreAsync_OnLiveId_ThrowsBusinessValidationException` — assert message
  contains the id (`GameSystemNotDeleted`).
- `GetDeletedAsync_OnMixedRows_ReturnsOnlyDeleted`.
- `GetDeletedAsync_OnNoSortBy_OrdersByDeletedAtDescending`.
- `GetDeletedAsync_OnNameFilter_ReturnsOnlyMatchingDeleted` (case-insensitive
  substring).
- `GetDeletedAsync_OnDeleterUser_MapsDeletedByEmail` — seed an `AppUser` row,
  point `DeletedByUserId` at it, assert `DeletedByEmail`; also cover the
  null-deleter → null-email case.

### `tests/Unrolld.Business.Tests/Mappers/GameSystemMapperTests.cs` (extend)

- `ToDeletedResponse_OnDeletedEntityWithDeleter_MapsAllFields`.
- `ToDeletedResponse_OnNullDeletedByUser_MapsNullEmail`.

### `tests/Unrolld.Api.Tests/Controllers/GameSystemsControllerTests.cs` (update + extend)

Delete tests now need a principal on the controller:

```csharp
_controller.ControllerContext = new ControllerContext
{
    HttpContext = new DefaultHttpContext { User = principal }
};
```

- Update existing `Delete_*` tests: assert the service receives the
  controller's `User` and the id.
- `Restore_OnServiceReturnsResponse_ReturnsResponse`.
- `Restore_OnServiceReturnsNull_ReturnsNotFound`.
- `GetDeleted_OnRequest_PassesItThroughAndReturnsPagedResponse`.

No service-level authorization tests — policies are attribute metadata
enforced by the pipeline, consistent with how existing controller tests treat
`[Authorize]`.

## Implementation order

1. `ISoftDeletable`, `GameSystem` entity fields, `GameSystemConfiguration`;
   `dotnet build`; generate + eyeball the `AddGameSystemSoftDelete` migration.
2. `StringConstants.GameSystemNotDeleted`, `DeletedGameSystemResponse`,
   `GameSystemMapper.ToDeletedResponse` + mapper tests (RED → GREEN).
3. `GameSystemQueryExtensions`; service test updates + new service tests (RED);
   `IGameSystemService` + `GameSystemService` changes (GREEN).
4. Controller changes + controller tests (RED → GREEN).
5. AGENTS.md bullet.
6. Full verification below.

## Verification

```bash
dotnet build
dotnet test
```

Then manual spot-checks via Swagger (`UseSwaggerInDevelopment`), using the
seeded admin (Admin satisfies `RequireModerator`) and a fresh registered user:

- As User: `POST /api/game-systems` → create one; `DELETE /api/game-systems/{id}`
  → 204; repeat `DELETE` → 404; `GET /api/game-systems/{id}` → 404; list →
  item absent and `totalCount` decremented.
- As User: `GET /api/game-systems/deleted` → 403; `POST
  /api/game-systems/{id}/restore` → 403.
- As Admin: `GET /api/game-systems/deleted` → envelope, newest `deletedAt`
  first, `deletedByEmail` populated; `?sortBy=name&name=<substr>` works;
  `?sortBy=bogus` → 400 listing `Name, CreatedAt, DeletedAt`.
- As Admin: `POST /api/game-systems/{id}/restore` → 200 with body; row back in
  the public list; restore again → 400 ProblemDetails with the
  `GameSystemNotDeleted` message and a `traceId`; restore a random GUID → 404.
- Public list sanity: `GET /api/game-systems?sortBy=deletedAt` → 400
  (trash-only sort field does not leak into the public endpoint).
