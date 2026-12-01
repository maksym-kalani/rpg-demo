# Game system management — SDD 0004

- Feature: `game-system-management`
- Status: Draft
- PRD: [Game system management](../prd/0003-game-system-management.md)
- PRD source revision: Draft Git blob `473e55a8ad328d1bad58a8eb1e9de019b5cfe433`; not an approved revision.
- Codebase inspected at: `e850f14c1da739f232fc2e5f3c6e4f0addf5b7ef` and the working-tree changes for Admin-only deletion.
- Related PRDs/SDDs: [Project standards](0001-project-standards.md), all sections; [Discovery](0005-game-system-discovery.md), Components and data; [API infrastructure](0010-api-infrastructure.md), shared authentication and errors.

## Context and constraints

This Draft describes management behavior for `US-GSM`.
The user confirmed Admin-only permanent deletion and no change to creation, update, or discovery access.
Neither this SDD nor its source PRD has human approval.
The draft source revision identifies the PRD content, not an approved product baseline.

The implementation uses the existing API, business, and data layers.
The [project standards](0001-project-standards.md) remain binding.
The [API infrastructure SDD](0010-api-infrastructure.md) owns shared authentication, middleware, and error processing.
The [Discovery SDD](0005-game-system-discovery.md) owns catalog reads and resource-specific queries.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Keep one management story for create, update, and physical delete. | The document records current operations together. It does not add recovery behavior. | The user explicitly confirmed this grouping. |
| Limit deletion to Admins. | The delete action adds the existing `RequireAdmin` policy. `RequireUser` still applies to the entire controller. | The user confirmed Admin-only deletion and no change to other catalog access. |
| Preserve full replacement on update. | The service assigns all editable fields. Omitted optional values clear existing values. | The user adopted observed behavior; `UpdateAsync` supplies the evidence. |
| Preserve physical deletion. | `DeleteAsync` removes the row. No deleted state or restore operation exists. | The user excluded soft deletion and restoration. |
| Keep the existing field constraints. | Names need not be unique. Cover image references have length validation but no URL-format validation. | The user adopted observed behavior and excluded new constraints. |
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

| Property | Type | Observed validation |
|---|---|---|
| `Name` | `string` | `[Required]`, `[MaxLength(200)]`; missing, empty, and whitespace-only values fail API model validation. |
| `Description` | `string?` | Optional; `[MaxLength(2000)]`. |
| `CoverImageUrl` | `string?` | Optional; `[MaxLength(500)]`; no `[Url]` or other address-format check. |

The service copies submitted values without trimming or normalization.
Neither request applies `NoNullByte`.
The service does not invoke DataAnnotations itself.
The API model-validation boundary applies those attributes.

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

## Contracts and access control

### Management endpoints

| Method and route | Request | Success | Missing resource |
|---|---|---|---|
| `POST /api/game-systems` | `CreateGameSystemRequest` body. | 201; `GameSystemResponse`; `CreatedAtAction(nameof(GetById), new { id = created.Id }, created)`. | Not applicable. |
| `PUT /api/game-systems/{id:guid}` | GUID path value and `UpdateGameSystemRequest` body. | 200; `GameSystemResponse`. | 404 from `NotFound()`. |
| `DELETE /api/game-systems/{id:guid}` | GUID path value; no request body contract. | 204; no response body. | 404 from `NotFound()`. |

The controller uses `[ApiController]` and `[Authorize(Policy = AppPolicies.RequireUser)]`.
The delete action also uses `[Authorize(Policy = AppPolicies.RequireAdmin)]`.
[AuthorizationExtensions](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs) accepts `Admin`, `Moderator`, and `User` for `RequireUser`.
`RequireAdmin` accepts only callers with the `Admin` role.
The service does not compare an actor with an entry owner.

### Authentication and failures

| Condition | Observed contract |
|---|---|
| Missing or invalid authentication | 401 through JWT challenge handling. |
| Authenticated principal without a recognized role | 403 through authorization handling. |
| Authenticated caller without `Admin` requests deletion | 403 before the controller calls the service. |
| Invalid request model | Automatic 400 through `[ApiController]` model validation. |
| Missing update or delete target | Direct controller 404. |
| Duplicate catalog name | No catalog-specific rejection or 409 path. |
| Cover image reference without a valid address format | No format-specific rejection. Length limits still apply. |
| Unexpected exception | Generic 500 through `ExceptionHandlingMiddleware`. |

[ProblemDetailsJwtBearerEvents](../../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs) checks required claims, user existence, and security-stamp equality.
[AuthenticationExtensions](../../src/Unrolld.Api/Helpers/AuthenticationExtensions.cs) configures JWT signature, issuer, audience, and lifetime checks.
The [exception middleware](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs) handles unexpected failures.
The shared [API infrastructure SDD](0010-api-infrastructure.md) describes these mechanisms.

Custom errors use ProblemDetails-shaped JSON with `traceId` through [ProblemDetailsHelper](../../src/Unrolld.Api/Helpers/ProblemDetailsHelper.cs).
Direct `NotFound()` results follow framework processing instead.
The helper calls `WriteAsJsonAsync`; existing middleware tests expect `application/json`.
This document does not promise `application/problem+json` for every failure.

## Migration and rollout

Admin-only deletion requires no schema change.
After deployment, authenticated clients that lack the `Admin` role receive 403 for deletion requests.
The route and responses for Admins do not change.

Existing migration history:

- [InitialCreate](../../src/Unrolld.Data/Migrations/20260417130828_InitialCreate.cs) creates `GameSystems`.
- [AddNameMaxLength](../../src/Unrolld.Data/Migrations/20260417145019_AddNameMaxLength.cs) limits `Name` to 200 characters.
- [AddStringMaxLengths](../../src/Unrolld.Data/Migrations/20260417150003_AddStringMaxLengths.cs) limits `Description` and `CoverImageUrl`.

Runtime configuration uses PostgreSQL through [AddData](../../src/Unrolld.Data/ServiceCollectionExtensions.cs).
This review did not start the application, apply migrations, or access a database.
Existing update behavior is replacement, not PATCH.

## Requirements coverage and verification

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
| US-GSM-AC-01 | Contracts and access control | Inspect the controller and `RequireUser`. Gap: exercise create and update with each recognized role through HTTP. |
| US-GSM-AC-02 | Contracts and access control | Inspect JWT and policy handling. Gap: exercise unauthenticated and unrecognized-role management requests through HTTP. |
| US-GSM-AC-03 | Components and data | Existing: `CreateAsync_WhenCalled_AddsToDbAndSetsIdAndCreatedAt`, `Create_OnSuccess_ReturnsCreatedAtAction`, and `ToResponse_OnEntity_MapsAllFields`. Gap: check omitted optional fields and the HTTP Location header. |
| US-GSM-AC-04 | Components and data; Contracts and access control | Inspect both request models. Gap: exercise required-name cases and exact field-length boundaries through API model validation. |
| US-GSM-AC-05 | Components and data | Existing: `UpdateAsync_WhenItemExists_UpdatesFields` and `Update_OnFound_ReturnsUpdatedItem`. Gap: check optional-field clearing and preserved `Id` and `CreatedAt`. |
| US-GSM-AC-06 | Contracts and access control | Existing: `UpdateAsync_WhenItemNotFound_ReturnsNull` and `Update_OnNotFound_ReturnsNotFound`. |
| US-GSM-AC-07 | Components and data; Contracts and access control | Existing: `DeleteAsync_WhenItemExists_ReturnsTrue` asserts an empty entity set; `Delete_OnSuccess_ReturnsNoContent` checks the controller. Gap: check later discovery access. |
| US-GSM-AC-08 | Contracts and access control | Existing: `DeleteAsync_WhenItemNotFound_ReturnsFalse` and `Delete_OnNotFound_ReturnsNotFound`. |
| US-GSM-AC-09 | Components and data | Inspect service assignments and the model snapshot. Gap: verify duplicate-name creation and update against PostgreSQL. |
| US-GSM-AC-10 | Components and data | Inspect request attributes and service assignments. Gap: exercise a length-valid cover image reference without an address format. |
| US-GSM-AC-11 | Contracts and access control | `Delete_RequiresAdminPolicy` checks the action policy. Gap: verify that HTTP requests from Moderators and Users return 403 and leave the entry unchanged. |

Service tests use EF InMemory.
Controller tests directly call controllers with mocked services.
They do not verify live HTTP binding, validation, authorization, routing, serialization, or generated Location headers.
InMemory tests do not verify PostgreSQL constraints, migrations, SQL behavior, or transaction behavior.

## Open questions and risks

- The PRD leaves broader outcomes, success measures, content rules, and correction responsibilities unresolved.
- Draft status does not establish approval for future changes.
- Physical deletion has no recovery path in this implementation.
- Duplicate names and unrestricted cover image reference formats are current behavior, not missing proposed checks.
- Catalog strings have no null-byte guard. Provider-specific failures remain untested.
- No concurrency token or conditional update exists. Concurrent update and delete outcomes lack direct tests.
- PostgreSQL and live HTTP behavior remain unverified in this task.

## Implementation sequence

1. Keep `RequireUser` on `GameSystemsController`.
2. Add the existing `RequireAdmin` policy to `GameSystemsController.Delete` only.
3. Check the delete policy with `Delete_RequiresAdminPolicy`.
4. Check the unchanged service and controller behavior with the existing tests.