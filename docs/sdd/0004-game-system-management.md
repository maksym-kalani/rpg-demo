# Game system management — SDD 0004

- Feature: `game-system-management`
- Status: Approved baseline; logging revision draft.
- Approved baseline: Draft Git blob `7a36be69a37fd759dff62d452311d34b29974e48`, approved by the user under REVIEW-01.
- PRD: [Game system management](../prd/0003-game-system-management.md)
- PRD source revision: Approved PRD Git blob `804b1d2c32d9c8c0d445477576e739a88ad2097c`.
- Codebase inspected at: `4e76979`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md), all sections; [Discovery](0005-game-system-discovery.md), Components and data; [API infrastructure](0010-api-infrastructure.md), shared authentication and errors.

## Context and constraints

This document defines target management behavior for `US-GSM` and separates current source evidence from required changes.
Only Admin and Moderator can create or update entries under CAT-01.
Recognized-role discovery and Admin-only permanent deletion remain unchanged.
The user approved this question-free SDD and its PRD under REVIEW-01.
Confirmed decisions authorize this document revision, not implementation or deployment.

The implementation uses the existing API, business, and data layers.
The [project standards](0001-project-standards.md) remain binding.
The [API infrastructure SDD](0010-api-infrastructure.md) owns shared authentication, middleware, and error processing.
The [Discovery SDD](0005-game-system-discovery.md) owns catalog reads and resource-specific queries.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Keep one management story for create, update, and physical delete. | The document records current operations together. It does not add recovery behavior. | The user explicitly confirmed this grouping. |
| Restrict create and update to staff. | Add existing `RequireModerator` to both actions. Keep `RequireUser` on the controller and `RequireAdmin` on deletion. | [Review register](../specification-review.md#confirmed-answers), DEC-22 and CAT-01. |
| Preserve full replacement on update. | The service assigns all editable fields. Omitted optional values clear existing values. | The user adopted observed behavior; `UpdateAsync` supplies the evidence. |
| Preserve physical deletion. | `DeleteAsync` removes the row. No deleted state or restore operation exists. | The user excluded soft deletion and restoration. |
| Keep field limits and reject NUL text. | Limits match storage. Duplicate names and length-valid non-URL cover references remain accepted. | DEC-24, DEC-47, CAT-03, and TECH-09. |
| Staff enforce catalog eligibility. | Published systems and editions only; no classifier, publication schema, report, resolution, or merge workflow. | DEC-23–DEC-24 and CAT-02–CAT-03. |
| Accept overwrites without version checks. | Full replacement remains. No version column, ETag, stale-write rejection, or catalog concurrency retry contract is added. | DEC-44 and TECH-06 option B. |
| Keep this story API-only. | Acceptance criteria establish success. Interfaces and analytics are excluded. | DEC-25–DEC-26 and CAT-04–CAT-06. |
| Keep existing layers and manual mapping. | The source uses a thin controller, one service, `AppDbContext`, and `ToResponse`. No new dependency is needed. | The user requested a retrospective Draft; the project standards describe these patterns. |

## Components and data

### Existing components

| Component | Current responsibility | Source |
|---|---|---|
| `GameSystemsController` | Accept requests and select HTTP results. | [Controller](../../src/Unrolld.Api/Controllers/GameSystemsController.cs) |
| `IGameSystemService` | Declare catalog operations. | [Interface](../../src/Unrolld.Business/Interfaces/IGameSystemService.cs) |
| `GameSystemService` | Create, find, replace, and remove entities. | [Service](../../src/Unrolld.Business/Services/GameSystemService.cs) |
| `GameSystem` | Store catalog fields. | [Entity](../../src/Unrolld.Data/Entities/GameSystem.cs) |
| `AppDbContext` | Expose `GameSystems` and apply model configuration. | [Context](../../src/Unrolld.Data/AppDbContext.cs) |
| `GameSystemMapper.ToResponse` | Copy all five response fields. | [Mapper](../../src/Unrolld.Business/Mappers/GameSystemMapper.cs) |

### Request fields

[CreateGameSystemRequest](../../src/Unrolld.Business/Models/GameSystem/CreateGameSystemRequest.cs) and [UpdateGameSystemRequest](../../src/Unrolld.Business/Models/GameSystem/UpdateGameSystemRequest.cs) have the same editable fields.

| Property | Type | Target validation |
|---|---|---|
| `Name` | `string` | Required; maximum 200 characters; reject whitespace-only values and NUL. |
| `Description` | `string?` | Optional; maximum 2000 characters; reject NUL. |
| `CoverImageUrl` | `string?` | Optional; maximum 500 characters; reject NUL. No address-format check. |

The service copies submitted values without trimming or normalization.
Current requests have the required and maximum-length attributes but no `NoNullByte` attributes.
Add NUL validation before persistence under TECH-09.
The service does not invoke DataAnnotations itself; the API model-validation boundary applies those attributes.
Future direct service callers must provide equivalent validation and authorization boundaries.
No trimming, URL validation, or uniqueness check is added.

### Stored and returned fields

| Property | Persistence | Response |
|---|---|---|
| `Id` | Non-null `uuid` primary key. `CreateAsync` calls `Guid.NewGuid()`. | `Guid Id` |
| `Name` | Non-null `character varying(200)`. No unique index. | `string Name` |
| `Description` | Nullable `character varying(2000)`. | `string? Description` |
| `CoverImageUrl` | Nullable `character varying(500)`. | `string? CoverImageUrl` |
| `CreatedAt` | Non-null `timestamp with time zone`. `CreateAsync` sets `DateTime.UtcNow`. | `DateTime CreatedAt` |

[GameSystemResponse](../../src/Unrolld.Business/Models/GameSystem/GameSystemResponse.cs) exposes only these fields.
The [model snapshot](../../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs) records the column types, limits, nullability, and primary key.
The catalog model has no name uniqueness constraint or dedicated configuration class.
No deleted marker, deleter reference, update timestamp, or concurrency token exists.

### Write behavior

`CreateAsync` adds one entity, saves changes, and maps the saved entity.
`UpdateAsync` uses `FindAsync` and returns null for a missing entry.
For an existing entry, it replaces `Name`, `Description`, and `CoverImageUrl`.
It preserves `Id` and `CreatedAt`.
`DeleteAsync` uses `FindAsync` and returns false for a missing entry.
For an existing entry, it calls `GameSystems.Remove` and saves changes.
It returns true after the save completes.
All database operations accept the supplied `CancellationToken`.

### Content and concurrent writes

Staff apply the published-system and edition rule during maintenance.
The model has no publication classifier or edition hierarchy; neither is required by CAT-02.
Duplicate names remain valid, and no uniqueness migration or merge mechanism is selected.

Updates retain full-replacement request semantics, including clearing omitted optional fields.
There is no client version, ETag, or stale-write precondition for updates or deletes.
A later sequential update can replace an earlier update with older submitted details.
EF tracks changed properties; overlapping saves need not produce a serialized whole-document replacement order.
Concurrent update/update and update/delete outcomes depend on provider timing and affected rows.
A target missing during lookup returns 404. A later database race does not guarantee that same result.
Unexpected race failures use the shared safe error contract, without claiming a version conflict.
TECH-04 account-security coordination does not extend to catalog writes.

## Contracts and access control

### Management endpoints

| Method and route | Request | Success | Missing resource |
|---|---|---|---|
| `POST /api/game-systems` | `CreateGameSystemRequest` body. | 201; `GameSystemResponse`; `CreatedAtAction(nameof(GetById), new { id = created.Id }, created)`. | Not applicable. |
| `PUT /api/game-systems/{id:guid}` | GUID path value and `UpdateGameSystemRequest` body. | 200; `GameSystemResponse`. | 404 from `NotFound()`. |
| `DELETE /api/game-systems/{id:guid}` | GUID path value; no request body contract. | 204; no response body. | 404 from `NotFound()`. |

The controller retains `[ApiController]` and `[Authorize(Policy = AppPolicies.RequireUser)]`.
The target adds `[Authorize(Policy = AppPolicies.RequireModerator)]` to `Create` and `Update`.
The delete action retains `[Authorize(Policy = AppPolicies.RequireAdmin)]`.
[AuthorizationExtensions](../../src/Unrolld.Api/Extensions/AuthorizationExtensions.cs) accepts `Admin`, `Moderator`, and `User` for `RequireUser`.
`RequireModerator` accepts `Admin` or `Moderator`; `RequireAdmin` accepts only `Admin`.
Current create and update actions lack the staff policy and still accept ordinary Users.
The service does not compare an actor with an entry owner.
No ownership boundary is required; future callers still need an authorized boundary.

### Authentication and failures

| Condition | Target contract |
|---|---|
| Missing or invalid authentication | 401 through JWT challenge handling. |
| Authenticated principal without a recognized role | 403 through authorization handling. |
| Ordinary User requests creation or update | 403 before any catalog write. |
| Authenticated caller without `Admin` requests deletion | 403 before the controller calls the service. |
| Invalid request model, including NUL or overlong mapped text | 400 before persistence. |
| Missing update or delete target | Direct controller 404. |
| Duplicate catalog name | No catalog-specific rejection or 409 path. |
| Cover image reference without a valid address format | No format-specific rejection. Length limits still apply. |
| Unexpected exception | Generic 500 through `ExceptionHandlingMiddleware`. |

[ProblemDetailsJwtBearerEvents](../../src/Unrolld.Api/Auth/ProblemDetailsJwtBearerEvents.cs) checks required claims, user existence, and security-stamp equality.
[AuthenticationExtensions](../../src/Unrolld.Api/Extensions/AuthenticationExtensions.cs) configures JWT signature, issuer, audience, and lifetime checks.
The [exception middleware](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs) handles unexpected failures.
The shared [API infrastructure SDD](0010-api-infrastructure.md) describes these mechanisms.

Target errors use the shared explicit Problem Details contract with `traceId` under TECH-10.
Meaningful statuses remain unchanged, without internal exception details.
Current custom errors use [ProblemDetailsHelper](../../src/Unrolld.Api/Errors/ProblemDetailsHelper.cs), while direct `NotFound()` uses framework processing.
The helper calls `WriteAsJsonAsync`; existing middleware tests expect `application/json`.
Uniform HTTP serialization and problem content types remain implementation and verification gaps.
[API infrastructure](0010-api-infrastructure.md#request-logging) defines the Production formatter and its limits under TECH-11.

## Migration and rollout

Staff-only creation and update require no schema change.
Existing ordinary-User clients must stop catalog writes; deployed staff policies return 403 for those requests.
Admin-only deletion, recognized-role reads, routes, response fields, and replacement semantics remain unchanged.
NUL rejection tightens invalid-input handling without changing valid-input behavior.
No version, publication, uniqueness, or soft-delete migration is required.
Staff apply content eligibility without automatic reclassification or duplicate cleanup.
A separate soft-deletion release must precede reviews; this feature keeps current permanent deletion.
Shared error and logging changes follow the API infrastructure rollout.
Startup migrations and the existing privileged seed remain under TECH-14; no separate migration or bootstrap step is introduced.

Existing migration history:

- [InitialCreate](../../src/Unrolld.Data/Migrations/20260417130828_InitialCreate.cs) creates `GameSystems`.
- [AddNameMaxLength](../../src/Unrolld.Data/Migrations/20260417145019_AddNameMaxLength.cs) limits `Name` to 200 characters.
- [AddStringMaxLengths](../../src/Unrolld.Data/Migrations/20260417150003_AddStringMaxLengths.cs) limits `Description` and `CoverImageUrl`.

Runtime configuration uses PostgreSQL through [AddData](../../src/Unrolld.Data/ServiceCollectionExtensions.cs).
This review did not start the application, apply migrations, or access a database.
Existing update behavior is replacement, not PATCH.

## Requirements coverage and verification

TECH-16 approves future automated PostgreSQL and full HTTP tests for this feature under SDD 0001 test conventions.
This approval covers planned verification only, not code, test implementation, or executed results.
Use xUnit, `Assert.*`, NSubstitute, and the existing test-folder and test-name conventions.
Planned full HTTP checks include Problem Details content types, `traceId`, and preserved statuses.
The table maps every PRD criterion exactly once.
Existing tests identify current coverage.
The table also records checks that the current suite does not cover.
Checks marked as gaps remain planned verification.

Source test files:

- [GameSystemServiceTests](../../tests/Unrolld.Business.Tests/Services/GameSystemServiceTests.cs)
- [GameSystemsControllerTests](../../tests/Unrolld.Api.Tests/Controllers/GameSystemsControllerTests.cs)
- [GameSystemMapperTests](../../tests/Unrolld.Business.Tests/Mappers/GameSystemMapperTests.cs)
- [ExceptionHandlingMiddlewareTests](../../tests/Unrolld.Api.Tests/Middleware/ExceptionHandlingMiddlewareTests.cs)

| PRD criterion | Design section | Planned verification |
|---|---|---|
| US-GSM-AC-01 | Contracts and access control | Planned HTTP: Admin and Moderator can create and replace entries, without ownership checks. Current actions lack staff policies. |
| US-GSM-AC-02 | Contracts and access control | Inspect JWT and policy handling. Gap: exercise unauthenticated and unrecognized-role management requests through HTTP. |
| US-GSM-AC-03 | Components and data | Existing: `CreateAsync_WhenCalled_AddsToDbAndSetsIdAndCreatedAt`, `Create_OnSuccess_ReturnsCreatedAtAction`, and `ToResponse_OnEntity_MapsAllFields`. Gap: check omitted optional fields and the HTTP Location header. |
| US-GSM-AC-04 | Components and data; Contracts and access control | Inspect both request models. Gap: exercise required-name cases and exact field-length boundaries through API model validation. |
| US-GSM-AC-05 | Components and data | Existing: `UpdateAsync_WhenItemExists_UpdatesFields` and `Update_OnFound_ReturnsUpdatedItem`. Gap: check optional-field clearing and preserved `Id` and `CreatedAt`. |
| US-GSM-AC-06 | Contracts and access control | Existing: `UpdateAsync_WhenItemNotFound_ReturnsNull` and `Update_OnNotFound_ReturnsNotFound`. |
| US-GSM-AC-07 | Components and data; Contracts and access control | Existing: `DeleteAsync_WhenItemExists_ReturnsTrue` asserts an empty entity set; `Delete_OnSuccess_ReturnsNoContent` checks the controller. Gap: check later discovery access. |
| US-GSM-AC-08 | Contracts and access control | Existing: `DeleteAsync_WhenItemNotFound_ReturnsFalse` and `Delete_OnNotFound_ReturnsNotFound`. |
| US-GSM-AC-09 | Components and data | Inspect service assignments and the model snapshot. Gap: verify duplicate-name creation and update against PostgreSQL. |
| US-GSM-AC-10 | Components and data | Inspect request attributes and service assignments. Gap: exercise a length-valid cover image reference without an address format. |
| US-GSM-AC-11 | Contracts and access control | `Delete_RequiresAdminPolicy` checks the action policy. Planned HTTP: Moderator and User receive 403; stored data remains unchanged. |
| US-GSM-AC-12 | Content and concurrent writes | Planned PostgreSQL: accept sequential stale-copy replacement. Exercise overlapping updates and deletes without asserting version rejection or serialized outcomes. |
| US-GSM-AC-13 | Content and concurrent writes | Planned staff review: confirm published-system and edition eligibility and duplicate-avoidance responsibility. No classifier or uniqueness test is required. |
| US-GSM-AC-14 | Request fields; Authentication and failures | Planned HTTP and PostgreSQL: reject NUL in each editable field before persistence; verify unchanged stored rows. |
| US-GSM-AC-15 | Management endpoints | Planned HTTP: ordinary Users receive 403 for create and update; catalog data remains unchanged, and reads remain authorized. |

Service tests use EF InMemory.
Controller tests directly call controllers with mocked services.
They do not verify live HTTP binding, validation, authorization, routing, serialization, or generated Location headers.
InMemory tests do not verify PostgreSQL constraints, migrations, SQL behavior, or transaction behavior.

## Open questions and risks

- Catalog policy questions are resolved in CAT-01–CAT-06. The user approved this question-free document under REVIEW-01.
- Current create and update actions lack `RequireModerator`; ordinary Users can still write.
- Both write requests lack NUL guards. Their existing field lengths already match mapped storage.
- Current error paths do not establish the uniform Problem Details contract required by TECH-10.
- Physical deletion has no recovery path; soft deletion must ship separately before reviews.
- Published-system eligibility and duplicate avoidance depend on staff, not an automatic classifier or uniqueness constraint.
- Duplicate names and length-valid non-URL covers are accepted intentionally, not validation defects.
- Accepted overwrites can lose edits. Provider-dependent update and delete races lack direct tests.
- No PostgreSQL, full HTTP, application, or test execution occurred during this document revision.

## Implementation sequence

This sequence defines future work. Document approval does not authorize implementation now.

1. Keep controller-level `RequireUser` and deletion-level `RequireAdmin`.
2. Add `RequireModerator` to create and update actions.
3. Add NUL validation to both write models without changing field limits or valid text.
4. Retain replacement, duplicate acceptance, permanent deletion, and the absence of version checks.
5. Integrate shared Problem Details changes.
6. Add approved PostgreSQL and full HTTP checks from the coverage table.
7. Verify read access, replacement clearing, unchanged timestamps, and stored data after denied or invalid writes.
8. Deploy the staff-only contract and retain provider-dependent race limits in client guidance.
