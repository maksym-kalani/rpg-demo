# Game system discovery — SDD 0005

- Feature: `game-system-discovery`
- Status: Approved
- Approved design: Draft Git blob `125aaa6ebe61762c7a2114322e659f0e0dac8798`, approved by the user under REVIEW-01.
- PRD: [Game system discovery](../prd/0004-game-system-discovery.md)
- PRD source revision: Approved PRD Git blob `615208155aa0d4549be9457329e85f441f94beb0`.
- Codebase inspected at: `4e76979`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md), all sections; [Management](0004-game-system-management.md), Components and data; [Shared list queries](0009-shared-list-queries.md), shared query contracts; [API infrastructure](0010-api-infrastructure.md), authentication and errors.

## Context and constraints

This document defines target discovery behavior for `US-GSD` and records current implementation evidence.
The user confirmed the browse, name-search, detail, sort, and page grouping.
CAT-01 preserves reads for Admin, Moderator, and User; only catalog writes become staff-only.
The user approved this question-free SDD and its PRD under REVIEW-01.
Confirmed choices authorize specification changes, not implementation or deployment.

The [project standards](0001-project-standards.md) remain binding.
The [shared list query SDD](0009-shared-list-queries.md) owns the common page, sort, validation, and response implementation.
The [API infrastructure SDD](0010-api-infrastructure.md) owns shared authentication and error processing.
This document specifies catalog-specific use of those components.
It identifies required validation and shared-infrastructure changes without authorizing their implementation.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Keep discovery separate from management. | One discovery story covers list and detail reads. It does not change write behavior. | The user explicitly confirmed this grouping. |
| Preserve recognized-role access. | The controller applies `RequireUser` to both read actions. Anonymous discovery does not exist. | The user adopted observed business behavior. |
| Preserve name-only substring search. | `GetAllAsync` filters `Name` through lowercase substring matching. It does not search descriptions. | The user adopted observed behavior and excluded extra search behavior. |
| Reuse the shared query components. | The service already uses `PagedRequest`, `SortMap`, and `ToPagedResponseAsync`. No parallel query design is needed. | The user requested a shared technical SDD and a retrospective catalog SDD. |
| Preserve sorting and empty-page behavior. | Explicit sort keys, the complete default, ascending ID ties, and count-derived metadata remain. | Existing behavior; DEC-45–DEC-46 and TECH-07–TECH-08. |
| Permit non-snapshot lists. | Count and item reads can observe different data. Later pages can change during writes. | [Review register](../specification-review.md#confirmed-answers), DEC-45 and TECH-07 option A. |
| Keep PostgreSQL authoritative. | Lowercase substring and no-trim rules remain; Unicode, null, and UUID behavior is provider-specific. | DEC-46 and TECH-08 option A. |
| Reject unsafe invalid input. | NUL text and invalid enums fail validation; mapped write limits remain storage-aligned. | DEC-47 and TECH-09 option A. |
| Keep discovery API-only. | Observable acceptance criteria measure success. Interface terminology, empty-state presentation, and analytics remain excluded. | CAT-04–CAT-06. |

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

| Property | Type and default | Target behavior |
|---|---|---|
| `Name` | `string?`; null. | Lowercase substring match on `GameSystem.Name`. Null, empty, or whitespace-only input adds no filter. Nonblank input is not trimmed. |
| `Page` | `int`; 1. | `[Range(1, int.MaxValue)]`. The shared helper also rejects offsets above `int.MaxValue`. |
| `PageSize` | `int`; 20. | `[Range(1, 100)]`; no clamping. |
| `SortBy` | `string?`; null. | Supported keys are `Name` and `CreatedAt`, with case-insensitive key lookup. |
| `SortDirection` | `SortDirection`; `Asc`. | Defined values are `Asc` and `Desc`. An omitted sort field selects the resource default direction instead. |

Current `Name` has no length validator and no `NoNullByte` attribute.
The target rejects NUL in `Name` and other query text before provider execution.
The 200-character stored-name limit does not restrict search input because the search value is not stored.
Mapped write-field validation remains in the [Management SDD](0004-game-system-management.md#request-fields).
The service does not search `Description` or `CoverImageUrl`.
A blank `SortBy` selects `Name Asc`.
An explicit `SortBy` is not trimmed.
Explicit primary sorting supports both directions.
Equal primary values use `ThenBy(g => g.Id)`, always ascending.
The current query request has no dedicated enum validator.
The target rejects undefined numeric or textual `SortDirection` values with HTTP 400, even when `SortBy` is blank.
Defined directions still leave the complete default unchanged when the sort field is blank.
The [shared list query SDD](0009-shared-list-queries.md) owns direction handling and offset validation details.

PostgreSQL and its configured collation define Unicode lowercasing, substring matching, null ordering, and UUID ordering.
EF InMemory comparisons do not establish universal equivalence.
No locale-independent normalization, explicit null-order override, or search-library change is selected.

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
| `TotalCount` | Count of matching entries from the separate count read before page selection. |
| `TotalPages` | Ceiling of `TotalCount / PageSize`; zero when no entries match. |
| `HasNextPage` | `Page < TotalPages`. |
| `HasPreviousPage` | `Page > 1`, including empty and beyond-last pages. |

For unchanged data, no matches return HTTP 200 with empty `Items` and `TotalCount` of zero.
A page beyond the last page has empty `Items` and keeps the count-read `TotalCount`.
Count and item queries do not share a snapshot.
Concurrent writes can change totals and result membership, including between reads within one response.
Later pages can repeat or omit entries after concurrent changes.
The ascending ID tie-breaker stabilizes unchanged data only; it does not freeze traversal.
The API does not define a product UI for either empty result.
[PagedResponse](../../src/Unrolld.Business/Models/Common/PagedResponse.cs) defines the derived metadata.
The [shared list query SDD](0009-shared-list-queries.md) owns the common implementation and its consistency limits.

### Access and failures

The controller applies `[Authorize(Policy = AppPolicies.RequireUser)]` to both read actions.
[AuthorizationExtensions](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs) accepts `Admin`, `Moderator`, and `User` for this policy.
The service applies no ownership or extra role restriction.

| Condition | Target contract |
|---|---|
| Missing or invalid authentication | 401 through JWT challenge handling. |
| Authenticated principal without a recognized role | 403 through authorization handling. |
| Invalid binding, range, enum, or NUL text | 400 before provider execution. |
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
Target failures use the explicit Problem Details contract with `traceId` under TECH-10 and the API infrastructure SDD.
Current business errors use [ExceptionHandlingMiddleware](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs); direct `NotFound()` uses framework processing.
The helper calls `WriteAsJsonAsync`; existing middleware tests expect `application/json`.
Uniform serialization and problem content types remain implementation and full HTTP verification gaps.
TECH-11 requires metadata-only HTTP logs without bodies, raw queries, or header values.

## Migration and rollout

The existing catalog schema supports the target reads without a migration.
The [Management SDD](0004-game-system-management.md) records existing migrations and mapped field limits.
Routes, valid query parameters, defaults, and response fields remain unchanged.
NUL and invalid-enum rejection tighten invalid-input handling; clients must correct invalid requests.
No snapshot transaction, cursor contract, collation migration, or search index is added.
Shared validation, error, and logging changes require an application rollout after approval.
Catalog staff-only write rollout does not change ordinary-User discovery.
Startup migrations remain under TECH-14; no separate migration step is introduced.
This revision does not start the application, apply migrations, access PostgreSQL, or run tests.

## Requirements coverage and verification

TECH-16 approves future automated PostgreSQL and full HTTP tests for this feature under SDD 0001 test conventions.
This approval covers planned verification only, not test implementation or successful results.
Use xUnit, `Assert.*`, NSubstitute, and existing test-folder and test-name conventions.
Planned full HTTP checks include Problem Details content types, `traceId`, preserved statuses, and metadata-only logging.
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
| US-GSD-AC-10 | Contracts and access control | Existing: `ToPagedResponseAsync_OnUnknownSortBy_ThrowsBusinessValidationException` and `ToPagedResponseAsync_OnPageOffsetOverflow_ThrowsBusinessValidationException`. Planned HTTP: verify invalid binding, ranges, sorts, and offsets. |
| US-GSD-AC-11 | List response and totals | Planned PostgreSQL: exercise writes between reads and pages. Verify count-derived metadata without asserting a shared snapshot or frozen membership. |
| US-GSD-AC-12 | Catalog query fields; Access and failures | Planned HTTP: reject NUL in query text and undefined enum values, including blank `SortBy`. Verify validation precedes provider execution. |

Service and query-helper tests use EF InMemory.
Controller tests directly call controllers with mocked services.
They do not verify live HTTP authorization, query binding, model validation, routing, or serialization.
The equal-key test checks coverage without duplicate entries across two pages.
It does not establish PostgreSQL UUID ordering equivalence.
No test result in this document represents a new execution.

## Open questions and risks

- CAT-04–CAT-06 resolve success measures and interface scope. The user approved this question-free document under REVIEW-01.
- Current catalog search lacks NUL validation; shared `SortDirection` lacks explicit enum validation.
- PostgreSQL is authoritative. SQL translation, Unicode case folding, null ordering, and UUID ordering need provider tests.
- Count and page reads intentionally remain separate. Concurrent writes can change their relationship.
- The identifier tie-breaker stabilizes unchanged data, not traversal during writes.
- Shared uniform errors and metadata-only HTTP logging remain implementation dependencies.
- No PostgreSQL, full HTTP, application, or test execution occurred during this document revision.

## Implementation sequence

This sequence defines future work. Document approval does not authorize implementation now.

1. Retain `RequireUser`, response fields, detail lookup, and existing sort maps.
2. Add NUL checks to catalog query text and enum validation to the shared request boundary.
3. Keep lowercase substring matching and current blank-input and no-trim rules.
4. Keep separate count and page reads with ascending ID ties.
5. Integrate shared Problem Details and metadata-only HTTP logging changes.
6. Add approved PostgreSQL checks for Unicode, null, UUID, ordering, and concurrent page changes.
7. Add approved full HTTP checks for roles, binding, routing, validation, serialization, and empty results.
8. Roll out validation changes without promising snapshot traversal or universal provider equivalence.
