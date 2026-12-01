# Game system discovery — SDD 0005

- Feature: `game-system-discovery`
- Status: Draft
- PRD: [Game system discovery](../prd/0004-game-system-discovery.md)
- PRD source revision: Draft Git blob `dd89e21adf80da797b0a47b133dc24aceeffcfae`; not an approved revision.
- Codebase inspected at: `03f795d61eb6c68a8670176feecc1b9cdcc12426`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md), all sections; [Management](0004-game-system-management.md), Components and data; [Shared list queries](0009-shared-list-queries.md), shared query contracts; [API infrastructure](0010-api-infrastructure.md), authentication and errors.

## Context and constraints

This retrospective Draft describes implemented discovery behavior for `US-GSD`.
The user confirmed the browse, name-search, detail, sort, and page grouping.
The user directed preservation of observed business behavior.
Neither this SDD nor its source PRD has human approval.
The draft source revision identifies the PRD content, not an approved product baseline.

The [project standards](0001-project-standards.md) remain binding.
The [shared list query SDD](0009-shared-list-queries.md) owns the common page, sort, validation, and response implementation.
The [API infrastructure SDD](0010-api-infrastructure.md) owns shared authentication and error processing.
This document specifies catalog-specific use of those components.
It does not propose application changes.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Keep discovery separate from management. | One discovery story covers list and detail reads. It does not change write behavior. | The user explicitly confirmed this grouping. |
| Preserve recognized-role access. | The controller applies `RequireUser` to both read actions. Anonymous discovery does not exist. | The user adopted observed business behavior. |
| Preserve name-only substring search. | `GetAllAsync` filters `Name` through lowercase substring matching. It does not search descriptions. | The user adopted observed behavior and excluded extra search behavior. |
| Reuse the shared query components. | The service already uses `PagedRequest`, `SortMap`, and `ToPagedResponseAsync`. No parallel query design is needed. | The user requested a shared technical SDD and a retrospective catalog SDD. |
| Preserve current sorting and empty-page behavior. | The implementation uses explicit sort keys, a fixed default, an ascending identifier tie-breaker, and totals for empty pages. | The user directed preservation of actual business behavior. |

## Components and data

### Existing components

| Component | Current responsibility | Source |
|---|---|---|
| `GameSystemsController.GetAll` | Bind query fields and return the service envelope. | [Controller](../../src/Unrolld.Api/Controllers/GameSystemsController.cs) |
| `GameSystemsController.GetById` | Return a resource or `NotFound()`. | [Controller](../../src/Unrolld.Api/Controllers/GameSystemsController.cs) |
| `GameSystemService.GetAllAsync` | Apply the name filter and catalog sort map. Call the shared query helper. | [Service](../../src/Unrolld.Business/Services/GameSystemService.cs) |
| `GameSystemService.GetByIdAsync` | Find the entity by GUID and map it. Return null when missing. | [Service](../../src/Unrolld.Business/Services/GameSystemService.cs) |
| `GameSystemQueryRequest` | Add `Name` to `PagedRequest`. | [Query model](../../src/Unrolld.Business/Models/GameSystem/GameSystemQueryRequest.cs) |
| `GameSystemMapper.ToResponse` | Copy all catalog response fields. | [Mapper](../../src/Unrolld.Business/Mappers/GameSystemMapper.cs) |

The service reads `AppDbContext.GameSystems`.
No catalog soft-delete state or global query filter exists.
Management physically removes deleted rows.
The [Management SDD](0004-game-system-management.md) owns the entity and migration details.

### Response fields and stored limits

[GameSystemResponse](../../src/Unrolld.Business/Models/GameSystem/GameSystemResponse.cs) contains these fields.
The limits describe stored values, not limits on the name-search input.

| Property | Response type | Stored constraint |
|---|---|---|
| `Id` | `Guid` | Non-null UUID primary key. |
| `Name` | `string` | Non-null; maximum 200 characters; not unique. |
| `Description` | `string?` | Nullable; maximum 2000 characters. |
| `CoverImageUrl` | `string?` | Nullable; maximum 500 characters; no URL-format validation. |
| `CreatedAt` | `DateTime` | Non-null timestamp with time zone; creation uses UTC. |

The [entity](../../src/Unrolld.Data/Entities/GameSystem.cs) and [model snapshot](../../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs) supply these constraints.
The mapper does not add derived catalog fields.

## Contracts and access control

### Read endpoints

| Method and route | Request | Success | Missing resource |
|---|---|---|---|
| `GET /api/game-systems` | `[FromQuery] GameSystemQueryRequest`. | 200; `PagedResponse<GameSystemResponse>`. | An empty result is 200, not 404. |
| `GET /api/game-systems/{id:guid}` | GUID path value. | 200; `GameSystemResponse`. | 404 from `NotFound()`. |

Both actions pass the supplied `CancellationToken` to the service.
`GetByIdAsync` uses `FindAsync([id], ct)`.
Malformed path values cannot match the `{id:guid}` route constraint.
No live routing test was performed.

### Catalog query fields

| Property | Type and default | Observed behavior |
|---|---|---|
| `Name` | `string?`; null. | Lowercase substring match on `GameSystem.Name`. Null, empty, or whitespace-only input adds no filter. Nonblank input is not trimmed. |
| `Page` | `int`; 1. | `[Range(1, int.MaxValue)]`. The shared helper also rejects offsets above `int.MaxValue`. |
| `PageSize` | `int`; 20. | `[Range(1, 100)]`; no clamping. |
| `SortBy` | `string?`; null. | Supported keys are `Name` and `CreatedAt`, with case-insensitive key lookup. |
| `SortDirection` | `SortDirection`; `Asc`. | Defined values are `Asc` and `Desc`. An omitted sort field selects the resource default direction instead. |

`Name` has no length validator and no `NoNullByte` attribute.
The 200-character stored-name limit does not restrict search input.
The service does not search `Description` or `CoverImageUrl`.
A blank `SortBy` selects `Name Asc`.
An explicit `SortBy` is not trimmed.
Explicit primary sorting supports both directions.
Equal primary values use `ThenBy(g => g.Id)`, always ascending.
The query request has no dedicated enum validator.
The [shared list query SDD](0009-shared-list-queries.md) owns direction handling and offset validation details.

Supporting sources:

- [PagedRequest](../../src/Unrolld.Business/Models/Common/PagedRequest.cs)
- [SortDirection](../../src/Unrolld.Business/Models/Common/SortDirection.cs)
- [SortMap](../../src/Unrolld.Business/Services/SortMap.cs)
- [PagedQueryExtensions](../../src/Unrolld.Business/Services/PagedQueryExtensions.cs)

### List response and totals

The service filters the catalog before it calls `ToPagedResponseAsync`.
The shared helper counts all matches before it selects the requested page.
It maps only the materialized page through `ToResponse`.

| Response property | Catalog contract |
|---|---|
| `Items` | Requested page of `GameSystemResponse` values. |
| `Page` | Requested page number. |
| `PageSize` | Requested page size. |
| `TotalCount` | Count of all matching catalog entries before pagination. |
| `TotalPages` | Ceiling of `TotalCount / PageSize`; zero when no entries match. |
| `HasNextPage` | `Page < TotalPages`. |
| `HasPreviousPage` | `Page > 1`, including empty and beyond-last pages. |

A search with no matches returns HTTP 200 with empty `Items` and `TotalCount` of zero.
A page beyond the last page has empty `Items` and keeps `TotalCount`.
The API does not define a product UI for either result.
[PagedResponse](../../src/Unrolld.Business/Models/Common/PagedResponse.cs) defines the derived metadata.
The [shared list query SDD](0009-shared-list-queries.md) owns the common implementation and its consistency limits.

### Access and failures

The controller applies `[Authorize(Policy = AppPolicies.RequireUser)]` to both read actions.
[AuthorizationExtensions](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs) accepts `Admin`, `Moderator`, and `User` for this policy.
The service applies no ownership or extra role restriction.

| Condition | Observed contract |
|---|---|
| Missing or invalid authentication | 401 through JWT challenge handling. |
| Authenticated principal without a recognized role | 403 through authorization handling. |
| Invalid query binding or range validation | 400 through framework model validation. |
| Unsupported `SortBy` | 400 through `BusinessValidationException` and shared middleware. |
| Page offset above `int.MaxValue` | 400 through `BusinessValidationException` and shared middleware. |
| Missing detail target | Direct controller 404. |
| Empty list or beyond-last page | 200 with an empty envelope page and retained totals. |
| Unexpected exception | Generic 500 through shared middleware. |

[StringConstants](../../src/Unrolld.Business/Constants/StringConstants.cs) defines the shared query error messages.
The unsupported-field message is `Sort field '{0}' is not supported. Supported fields: {1}.`.
The catalog map supplies `Name, CreatedAt` as supported fields.
The page-offset message is `Requested page is too large.`.

[ProblemDetailsJwtBearerEvents](../../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs) checks required claims, user existence, and security-stamp equality.
The [API infrastructure SDD](0010-api-infrastructure.md) owns JWT checks and shared error output.
Business exceptions use ProblemDetails-shaped JSON with `traceId` through [ExceptionHandlingMiddleware](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs).
Direct `NotFound()` results follow framework processing.
The current helper calls `WriteAsJsonAsync`; existing middleware tests expect `application/json`.
This document does not promise one media type for every error source.

## Migration and rollout

This document requires no schema migration or application rollout.
The existing catalog schema already supports these reads.
The [Management SDD](0004-game-system-management.md) records the relevant migrations and field limits.
The retrospective documents do not change existing query parameters, defaults, or response fields.
This documentation change does not start the application, apply migrations, or access PostgreSQL.

## Requirements coverage and verification

The table maps every PRD criterion exactly once.
Existing tests identify current coverage.
The table also records checks that the current suite does not cover.
Checks marked as gaps remain planned verification.

Source test files:

- [GameSystemServiceTests](../../tests/Unrolld.Business.Tests/Services/GameSystemServiceTests.cs)
- [GameSystemsControllerTests](../../tests/Unrolld.Api.Tests/Controllers/GameSystemsControllerTests.cs)
- [GameSystemMapperTests](../../tests/Unrolld.Business.Tests/Mappers/GameSystemMapperTests.cs)
- [PagedQueryExtensionsTests](../../tests/Unrolld.Business.Tests/Services/PagedQueryExtensionsTests.cs)
- [PagedResponseTests](../../tests/Unrolld.Business.Tests/Models/PagedResponseTests.cs)

| PRD criterion | Design section | Planned verification |
|---|---|---|
| US-GSD-AC-01 | Contracts and access control | Inspect `RequireUser` and both read actions. Gap: exercise both endpoints with each recognized role through HTTP. |
| US-GSD-AC-02 | Contracts and access control | Inspect authentication and policy handling. Gap: exercise unauthenticated and unrecognized-role discovery requests through HTTP. |
| US-GSD-AC-03 | Components and data; Contracts and access control | Existing: `GetAllAsync_WhenItemsExist_ReturnsAllItemsWithEnvelopeMetadata`, `GetAll_PassesRequestThrough_ReturnsEnvelopeFromService`, and `ToResponse_OnEntity_MapsAllFields`. |
| US-GSD-AC-04 | Contracts and access control | Existing: `GetAllAsync_OnNameFilter_ReturnsOnlyMatches`. Gap: check blank input, retained spaces, and exclusion of description-only matches. |
| US-GSD-AC-05 | Components and data; Contracts and access control | Existing: `GetByIdAsync_WhenItemExists_ReturnsItem`, `GetById_OnFound_ReturnsItem`, and `ToResponse_OnEntity_MapsAllFields`. |
| US-GSD-AC-06 | Contracts and access control | Existing: `GetByIdAsync_WhenItemNotFound_ReturnsNull` and `GetById_OnNotFound_ReturnsNotFound`. |
| US-GSD-AC-07 | Contracts and access control | Existing: `ToPagedResponseAsync_OnNoSortBy_UsesDefaultFieldAndDirection`, `ToPagedResponseAsync_OnSortByWithDesc_OrdersDescending`, `ToPagedResponseAsync_OnSortByDifferentCasing_Matches`, and `ToPagedResponseAsync_OnEqualSortKeys_OrdersDeterministicallyById`. Gap: check the complete catalog sort matrix. |
| US-GSD-AC-08 | Contracts and access control | Existing: `GetAllAsync_WhenItemsExist_ReturnsAllItemsWithEnvelopeMetadata` and `ToPagedResponseAsync_OnSecondPage_ReturnsCorrectSliceAndMetadata`. Gap: exercise API size boundaries and the 100-entry limit. |
| US-GSD-AC-09 | Contracts and access control | Existing: `GetAllAsync_WhenNoData_ReturnsEmptyEnvelope`, `ToPagedResponseAsync_OnPageBeyondLast_ReturnsEmptyItemsWithTotalCount`, `TotalPages_OnVariousCounts_RoundsUpToFullPages`, and `HasNextAndPreviousPage_OnPagePosition_ReflectNeighbouringPages`. |
| US-GSD-AC-10 | Contracts and access control | Existing: `ToPagedResponseAsync_OnUnknownSortBy_ThrowsBusinessValidationException` and `ToPagedResponseAsync_OnPageOffsetOverflow_ThrowsBusinessValidationException`. Gap: check invalid query inputs through live API validation and middleware. |

Service and query-helper tests use EF InMemory.
Controller tests directly call controllers with mocked services.
They do not verify live HTTP authorization, query binding, model validation, routing, or serialization.
The equal-key test checks coverage without duplicate entries across two pages.
It does not establish PostgreSQL UUID ordering equivalence.
No test result in this document represents a new execution.

## Open questions and risks

- The PRD leaves success measures, user-facing catalog terms, and empty-result presentation unresolved.
- Draft status does not establish approval for future behavior changes.
- PostgreSQL supplies runtime query behavior; InMemory does not verify SQL translation, collation, case folding, or UUID ordering.
- Search input has no null-byte guard. Provider-specific failures remain untested.
- Count and page reads use separate queries. Concurrent writes can make their results inconsistent.
- The identifier tie-breaker stabilizes an unchanged result set, not pages across concurrent writes.
- No live HTTP or PostgreSQL verification occurred in this task.

## Implementation sequence

The feature already exists.
This ordered sequence describes its implemented structure, not new work authorization.

1. Expose `GameSystemQueryRequest` and the catalog response fields.
2. Define the `Name` and `CreatedAt` sort keys with `Name Asc` as the default.
3. Apply the optional name substring filter in `GetAllAsync`.
4. Call the shared page helper and map the selected entities.
5. Implement detail lookup with `GetByIdAsync`.
6. Expose both read actions under `RequireUser`.
7. Check service, mapper, controller, and shared query behavior with the existing tests.
8. Verify the documented provider and live HTTP gaps separately before any stronger verification claim.