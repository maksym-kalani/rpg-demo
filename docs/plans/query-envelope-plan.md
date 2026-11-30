# Universal Query Envelope (Pagination, Filtering, Sorting) — Implementation Plan

## Goal

Introduce a single, reusable request/response contract for every list endpoint:
a `PagedRequest` base class (pagination + sorting inputs, extended per feature
with typed filter properties) and a `PagedResponse<T>` envelope (items + total
count + paging metadata). Migrate the two existing list endpoints
(`GET /api/game-systems`, `GET /api/bans`) onto it, and make it the mandated
pattern for all future list endpoints.

## Current state (what this replaces)

- `GameSystemsController.GetAll` takes `[FromQuery] int page = 1, int pageSize = 20`
  as loose parameters and returns a flat `List<GameSystemResponse>`. No total
  count, no sorting, no filtering. (`src/Unrolld.Api/Controllers/GameSystemsController.cs:15`)
- `BansController.Query` binds `BanQueryRequest` (its own `Page`/`PageSize`
  props plus `TargetUserId`/`IssuerUserId`/`ActiveOnly` filters) and returns a
  flat `List<UserBanResponse>`. `BansService.QueryAsync` silently clamps
  `page`/`pageSize` with `Math.Max` and hardcodes `OrderByDescending(b => b.BannedAt)`.
  (`src/Unrolld.Business/Services/BansService.cs:110`)
- AGENTS.md ("Controllers" section) currently mandates the flat-list shape:
  *"List endpoints take `[FromQuery] int page = 1, [FromQuery] int pageSize = 20`
  and return a flat `List<T>`"*. This plan **changes that convention**; the
  AGENTS.md edit is part of the work, not an afterthought.

## Decisions

- **Envelope, not headers**: paging metadata (`totalCount`, `page`, `pageSize`,
  `totalPages`, `hasNextPage`, `hasPreviousPage`) goes in the response body as
  a `PagedResponse<T>` wrapper, not in `X-Total-Count`-style headers. Bodies
  are self-describing, visible in Swagger, and trivially consumed by any
  client; headers get lost through proxies and client generators.
- **Offset pagination stays**: `page`/`pageSize` (1-based), matching the
  existing convention. No cursor/keyset pagination — table sizes here don't
  justify it (YAGNI); the envelope shape doesn't preclude adding a cursor
  variant later.
- **Filtering stays feature-specific and typed**: each feature's query request
  derives from `PagedRequest` and adds its own optional, strongly-typed filter
  properties (the existing `BanQueryRequest` pattern: `TargetUserId`,
  `IssuerUserId`, `ActiveOnly`). **No generic filter DSL** (`filter=name eq 'x'`,
  OData, sieve-style string parsing) — a string DSL trades compile-time safety
  and validation-attribute support for flexibility nobody has asked for, and
  is an injection-surface to defend. "Universal" here means the *shape* is
  universal; the filter vocabulary is per-endpoint and documented by the
  request type itself in Swagger.
- **Sorting is allowlist-only**: `sortBy` is a string matched
  case-insensitively against a per-entity `SortMap<TEntity>` of registered
  `Expression<Func<TEntity, object>>` key selectors. Never build expressions
  from raw client strings via reflection/`System.Linq.Dynamic` — the allowlist
  is the injection defense and keeps every sortable column a deliberate,
  indexed choice.
- **Unknown `sortBy` throws** `BusinessValidationException` (→ 400 via
  `ExceptionHandlingMiddleware`) listing the supported fields. Fail fast per
  coding style; silently falling back to the default sort hides client bugs.
- **Deterministic ordering**: every sort appends a `ThenBy` tie-breaker
  (entity `Id`) registered on the `SortMap`. Offset pagination over a
  non-unique key (e.g. two bans with identical `BannedAt`) otherwise
  duplicates/drops rows across pages.
- **Default sort is per-feature** and lives in the `SortMap` (field +
  direction), used when `sortBy` is omitted: game systems default to
  `name asc` (current behavior), bans default to `bannedAt desc` (current
  behavior). When `sortBy` *is* provided, `sortDirection` defaults to `asc`.
- **Validate, don't clamp**: `[Range]` DataAnnotations on `Page` (≥ 1) and
  `PageSize` (1–100) replace `BansService`'s silent `Math.Max` clamping.
  `[ApiController]` auto-validates `[FromQuery]`-bound models and returns 400
  `ProblemDetails` before the action runs. `MaxPageSize = 100` is a named
  const on `PagedRequest` — the unbounded-query guard for every list endpoint.
- **`TotalCount` costs one extra query** (`CountAsync` before `Skip/Take`) with
  the same filters applied. Accepted: it's what makes the envelope useful, and
  both tables are small. No `EF.CompileQuery`/window-function tricks (YAGNI).
- **Page beyond the last page** returns an empty `items` with correct
  `totalCount` — not an error. Clients page until `hasNextPage` is false.
- **Placement**: shared contract types (`PagedRequest`, `PagedResponse<T>`,
  `SortDirection`) go in `Business/Models/Common/` (one file per type — first
  cross-feature model folder, mirrors `Models/<Feature>/`). Query-execution
  plumbing (`SortMap<TEntity>`, `PagedQueryExtensions`) goes in
  `Business/Services/` next to `UserBanQueryExtensions`, as static
  extension/helper classes (project precedent; no injected "pagination
  service"). `SortMap` instances are `private static readonly` fields on the
  service that owns the entity.
- **Mapping stays in mappers**: `ToPagedResponseAsync` takes a
  `Func<TEntity, TResponse>` and services pass the existing mapper
  (`b => b.ToResponse()`). Entities never cross the service boundary.
- **Breaking change accepted, no versioning**: response bodies change from
  `[...]` to `{ "items": [...], ... }`. Consumers are Swagger and the test
  suite; this is a demo API with no external clients. No `/v2` routes.
- **`GameSystemQueryRequest` gets one filter** — optional `Name`
  (case-insensitive contains) — so the game-systems endpoint exercises the
  full envelope (filter + sort + page) and serves as the reference
  implementation. No speculative extra filters.

## Contract

### Request (query string)

```
GET /api/game-systems?page=2&pageSize=10&sortBy=createdAt&sortDirection=desc&name=dungeon
GET /api/bans?activeOnly=true&targetUserId=<id>&sortBy=bannedAt&sortDirection=asc
```

- `page` — 1-based, default 1, `[Range(1, int.MaxValue)]`.
- `pageSize` — default 20, `[Range(1, 100)]`.
- `sortBy` — optional; allowlisted per endpoint (see Sort fields below);
  case-insensitive; unknown value → 400 with the supported list in `detail`.
- `sortDirection` — `asc` | `desc` (enum, bound case-insensitively);
  default `asc`; ignored when `sortBy` is omitted (the per-feature default
  sort carries its own direction).
- Everything else on the query string is a feature-specific filter property.

### Response body

```json
{
  "items": [ { "...": "feature response DTO, unchanged" } ],
  "page": 2,
  "pageSize": 10,
  "totalCount": 137,
  "totalPages": 14,
  "hasNextPage": true,
  "hasPreviousPage": true
}
```

### Sort fields per endpoint

| Endpoint | `sortBy` values | Default |
|---|---|---|
| `GET /api/game-systems` | `name`, `createdAt` | `name asc` |
| `GET /api/bans` | `bannedAt`, `bannedUntil` | `bannedAt desc` |

Tie-breaker on both: entity `Id`.

## New files

### `src/Unrolld.Business/Models/Common/SortDirection.cs`

```csharp
namespace Unrolld.Business.Models.Common;

public enum SortDirection
{
    Asc,
    Desc,
}
```

### `src/Unrolld.Business/Models/Common/PagedRequest.cs`

```csharp
using System.ComponentModel.DataAnnotations;

namespace Unrolld.Business.Models.Common;

public class PagedRequest
{
    public const int MaxPageSize = 100;
    public const int DefaultPageSize = 20;

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; set; } = DefaultPageSize;

    public string? SortBy { get; set; }

    public SortDirection SortDirection { get; set; } = SortDirection.Asc;
}
```

### `src/Unrolld.Business/Models/Common/PagedResponse.cs`

```csharp
namespace Unrolld.Business.Models.Common;

public class PagedResponse<T>
{
    public required IReadOnlyList<T> Items { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
    public required int TotalCount { get; init; }

    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}
```

### `src/Unrolld.Business/Services/SortMap.cs`

Allowlist of sortable fields for one entity, plus the default sort and the
deterministic tie-breaker. Built fluently, held as a `static readonly` field
on the owning service.

```csharp
using System.Linq.Expressions;
using Unrolld.Business.Models.Common;

namespace Unrolld.Business.Services;

internal sealed class SortMap<TEntity>(
    string defaultField,
    SortDirection defaultDirection,
    Expression<Func<TEntity, object>> tieBreaker)
{
    private readonly Dictionary<string, Expression<Func<TEntity, object>>> _fields =
        new(StringComparer.OrdinalIgnoreCase);

    public string DefaultField { get; } = defaultField;
    public SortDirection DefaultDirection { get; } = defaultDirection;
    public Expression<Func<TEntity, object>> TieBreaker { get; } = tieBreaker;

    public IReadOnlyCollection<string> SupportedFields => _fields.Keys;

    public SortMap<TEntity> Add(string field, Expression<Func<TEntity, object>> keySelector)
    {
        _fields.Add(field, keySelector);
        return this;
    }

    public bool TryGet(string field, out Expression<Func<TEntity, object>> keySelector) =>
        _fields.TryGetValue(field, out keySelector!);
}
```

Note: the default field must also be `Add`ed; the constructor only records
which registered field is the default. (Alternative — auto-register in the
constructor — rejected so the field/selector pairing is stated once, in one
place, per field.)

### `src/Unrolld.Business/Services/PagedQueryExtensions.cs`

The single execution path every list query goes through: resolve sort →
count → skip/take → map → wrap.

```csharp
using Microsoft.EntityFrameworkCore;
using Unrolld.Business.Constants;
using Unrolld.Business.Exceptions;
using Unrolld.Business.Models.Common;

namespace Unrolld.Business.Services;

internal static class PagedQueryExtensions
{
    public static async Task<PagedResponse<TResponse>> ToPagedResponseAsync<TEntity, TResponse>(
        this IQueryable<TEntity> query,
        PagedRequest request,
        SortMap<TEntity> sortMap,
        Func<TEntity, TResponse> map,
        CancellationToken ct)
    {
        var totalCount = await query.CountAsync(ct);

        var entities = await query
            .ApplySort(request, sortMap)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .ToListAsync(ct);

        return new PagedResponse<TResponse>
        {
            Items = entities.Select(map).ToList(),
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount,
        };
    }

    private static IQueryable<TEntity> ApplySort<TEntity>(
        this IQueryable<TEntity> query,
        PagedRequest request,
        SortMap<TEntity> sortMap)
    {
        var (field, direction) = string.IsNullOrWhiteSpace(request.SortBy)
            ? (sortMap.DefaultField, sortMap.DefaultDirection)
            : (request.SortBy, request.SortDirection);

        if (!sortMap.TryGet(field, out var keySelector))
            throw new BusinessValidationException(string.Format(
                StringConstants.UnsupportedSortField,
                field,
                string.Join(", ", sortMap.SupportedFields)));

        var ordered = direction == SortDirection.Desc
            ? query.OrderByDescending(keySelector)
            : query.OrderBy(keySelector);

        return ordered.ThenBy(sortMap.TieBreaker);
    }
}
```

## Modified files

### `src/Unrolld.Business/Constants/StringConstants.cs`

Add under a new `// Paged queries` group:

```csharp
public const string UnsupportedSortField = "Sort field '{0}' is not supported. Supported fields: {1}.";
```

### `src/Unrolld.Business/Models/GameSystem/GameSystemQueryRequest.cs` (new file, listed here for flow)

```csharp
using Unrolld.Business.Models.Common;

namespace Unrolld.Business.Models.GameSystem;

public class GameSystemQueryRequest : PagedRequest
{
    /// Case-insensitive contains match on Name.
    public string? Name { get; set; }
}
```

### `src/Unrolld.Business/Models/Bans/BanQueryRequest.cs`

Derive from `PagedRequest`; delete its own `Page`/`PageSize`; keep
`TargetUserId`, `IssuerUserId`, `ActiveOnly` untouched.

### `src/Unrolld.Business/Interfaces/IGameSystemService.cs`

```csharp
Task<PagedResponse<GameSystemResponse>> GetAllAsync(GameSystemQueryRequest request, CancellationToken ct = default);
```

### `src/Unrolld.Business/Interfaces/IBansService.cs`

```csharp
Task<PagedResponse<UserBanResponse>> QueryAsync(BanQueryRequest request, CancellationToken ct = default);
```

### `src/Unrolld.Business/Services/GameSystemService.cs`

```csharp
private static readonly SortMap<GameSystem> SortMap =
    new SortMap<GameSystem>(nameof(GameSystem.Name), SortDirection.Asc, g => g.Id)
        .Add(nameof(GameSystem.Name), g => g.Name)
        .Add(nameof(GameSystem.CreatedAt), g => g.CreatedAt);

public async Task<PagedResponse<GameSystemResponse>> GetAllAsync(
    GameSystemQueryRequest request, CancellationToken ct = default)
{
    logger.LogDebug("Retrieving game systems page {Page} size {PageSize}", request.Page, request.PageSize);

    IQueryable<GameSystem> query = context.GameSystems;
    if (!string.IsNullOrWhiteSpace(request.Name))
        query = query.Where(g => g.Name.ToLower().Contains(request.Name.ToLower()));

    var result = await query.ToPagedResponseAsync(request, SortMap, e => e.ToResponse(), ct);
    logger.LogDebug("Retrieved {Count} of {Total} game systems", result.Items.Count, result.TotalCount);
    return result;
}
```

Filter translation note: `ToLower().Contains(...)` translates to
`LOWER(...) LIKE ...` on Postgres **and** works on the EF InMemory provider
used by the test suite. Do not use `EF.Functions.ILike` — it's
Npgsql-specific and throws on the InMemory provider, which would make the
service untestable under the existing test conventions.

### `src/Unrolld.Business/Services/BansService.cs`

`QueryAsync` keeps its `Include`s and filter `Where`s exactly as they are,
then replaces the manual clamp/`OrderByDescending`/`Skip`/`Take`/`Select`
block with:

```csharp
private static readonly SortMap<UserBan> SortMap =
    new SortMap<UserBan>(nameof(UserBan.BannedAt), SortDirection.Desc, b => b.Id)
        .Add(nameof(UserBan.BannedAt), b => b.BannedAt)
        .Add(nameof(UserBan.BannedUntil), b => b.BannedUntil!);

return await query.ToPagedResponseAsync(request, SortMap, b => b.ToResponse(), ct);
```

(`Math.Max` clamping is deleted — `[Range]` validation now rejects bad values
at the controller boundary before the service runs.)

### `src/Unrolld.Api/Controllers/GameSystemsController.cs`

```csharp
[HttpGet]
public async Task<ActionResult<PagedResponse<GameSystemResponse>>> GetAll(
    [FromQuery] GameSystemQueryRequest request, CancellationToken ct)
{
    return await service.GetAllAsync(request, ct);
}
```

### `src/Unrolld.Api/Controllers/BansController.cs`

Only the return type changes: `ActionResult<PagedResponse<UserBanResponse>>`.

### `AGENTS.md`

Replace the list-endpoint bullet in the **Controllers** section with:

> - List endpoints bind a `<Feature>QueryRequest : PagedRequest`
>   (`Business/Models/Common/`) via `[FromQuery]` and return
>   `PagedResponse<TResponse>`. Filters are typed optional properties on the
>   derived request; sorting goes through a `SortMap<TEntity>` allowlist and
>   `IQueryable.ToPagedResponseAsync(...)` (`Business/Services/PagedQueryExtensions.cs`).
>   Never return a flat `List<T>` from a collection endpoint, never sort by a
>   raw client-supplied string, and never exceed `PagedRequest.MaxPageSize`.

## Not in scope

- Cursor/keyset pagination, generic filter DSLs, multi-field sort
  (`sortBy=a,b`), response-field selection (`select=`), and `X-Total-Count`
  headers — all deliberately excluded (YAGNI); the envelope doesn't block any
  of them later.
- Rate limiting changes: both endpoints are already authorized; the count
  query adds no abuse surface beyond what exists.
- No DB migration — no schema change. (If bans sorting on `BannedAt` ever
  slows down, an index is a separate change.)

## Tests (TDD order — write these first)

New: `tests/Unrolld.Business.Tests/Services/PagedQueryExtensionsTests.cs`
(in-memory `AppDbContext` seeded with `GameSystem` rows, per existing test
conventions — fresh GUID-named database per class, `IDisposable`, AAA
comments, xUnit `Assert.*`):

- `ToPagedResponseAsync_OnSecondPage_ReturnsCorrectSliceAndMetadata` —
  7 rows, pageSize 3, page 2 → items 4–6, `TotalCount = 7`, `TotalPages = 3`,
  `HasNextPage = true`, `HasPreviousPage = true`.
- `ToPagedResponseAsync_OnPageBeyondLast_ReturnsEmptyItemsWithTotalCount`.
- `ToPagedResponseAsync_OnNoSortBy_UsesDefaultFieldAndDirection`.
- `ToPagedResponseAsync_OnSortByWithDesc_OrdersDescending`.
- `ToPagedResponseAsync_OnSortByDifferentCasing_Matches` (`"CREATEDAT"`).
- `ToPagedResponseAsync_OnUnknownSortBy_ThrowsBusinessValidationException`
  — assert message lists supported fields.
- `ToPagedResponseAsync_OnEqualSortKeys_OrdersDeterministicallyById` —
  identical `CreatedAt` values, assert page 1 + page 2 cover all rows with no
  duplicates.

New: `tests/Unrolld.Business.Tests/Models/PagedResponseTests.cs` (pure unit,
no DB) — `TotalPages` rounding (0 items → 0 pages; 1 item → 1; 21 items @ 20
→ 2), `HasNextPage`/`HasPreviousPage` edges.

Updated: `GameSystemServiceTests` — `GetAllAsync` calls now build a
`GameSystemQueryRequest`; add `GetAllAsync_OnNameFilter_ReturnsOnlyMatches`
(case-insensitive, substring) and assert envelope metadata on the existing
pagination test. `BansServiceTests.QueryAsync_*` — same mechanical update;
any test that relied on `Math.Max` clamping of page/pageSize is removed
(clamping is gone; range validation is framework behavior at the controller
boundary, not service behavior).

Updated: `GameSystemsControllerTests` / `BansControllerTests` — mock service
returns `PagedResponse<T>`; assert the controller passes the bound request
through unchanged.

## Implementation order

1. `SortDirection`, `PagedRequest`, `PagedResponse<T>` + `PagedResponseTests` (RED → GREEN).
2. `StringConstants.UnsupportedSortField`, `SortMap<TEntity>`,
   `PagedQueryExtensions` + `PagedQueryExtensionsTests` (RED → GREEN).
3. `GameSystemQueryRequest`; migrate `IGameSystemService`/`GameSystemService`/
   `GameSystemsController` + their tests.
4. Migrate `BanQueryRequest`/`IBansService`/`BansService`/`BansController` +
   their tests.
5. AGENTS.md convention update.
6. Full verification.

## Verification

```bash
dotnet build
dotnet test
```

Then manual spot-checks via Swagger (`UseSwaggerInDevelopment`):

- `GET /api/game-systems?pageSize=101` → 400 ProblemDetails (range).
- `GET /api/game-systems?sortBy=nope` → 400 ProblemDetails with supported
  fields in `detail` and a `traceId`.
- `GET /api/game-systems?sortBy=createdAt&sortDirection=desc&name=<substr>` →
  envelope with filtered, sorted items.
- `GET /api/bans?activeOnly=true` (as Moderator) → envelope, default
  `bannedAt desc` order preserved from old behavior.
