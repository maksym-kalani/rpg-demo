# User discovery — SDD 0006

- Feature: `user-discovery`
- Status: Draft
- PRD: [User discovery PRD](../prd/0005-user-discovery.md)
- PRD source revision: Draft Git blob `2803b64aba5ca1bfb8f556c56057433b2c914b4f`; not an approved revision.
- Codebase inspected at: `03f795d61eb6c68a8670176feecc1b9cdcc12426`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md); [Shared list queries](0009-shared-list-queries.md); [API infrastructure](0010-api-infrastructure.md); [User deletion](0007-user-deletion.md); [User moderation](0008-user-moderation.md).

## Context and constraints

This retrospective Draft records the implemented directory. It does not approve continued disclosure or introduce new business rules.
The linked PRD remains Draft. The source revision identifies its exact content, not human approval.

Shared list controls belong to [Shared list queries](0009-shared-list-queries.md).
Authentication, validation handling, and error infrastructure belong to [API infrastructure](0010-api-infrastructure.md).
This document records only their directory-specific use.

The review used source and existing test definitions.
Unit tests passed. Complete HTTP and PostgreSQL behavior remains unverified.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Record the current directory without changing disclosure. | Every recognized role currently receives email, roles, and account status. Future disclosure remains open. | User-confirmed retrospective scope; `UsersController.Query` and `UserMapper.ToResponse`, linked below. |
| Keep one PRD/SDD pair for discovery. | Deletion and moderation retain their own story boundaries. | User-confirmed document grouping. |
| Reuse the shared list contract. | The current query uses the existing sort map and paging helper. | `UsersService.QueryAsync`; [Shared list queries](0009-shared-list-queries.md). |
| Record implementation evidence, not new approval. | Source behavior can establish current behavior, not approved product intent. | User-confirmed Draft status and separate technical evidence. |

## Components and data

### Directory query

[UsersService.cs](../../src/Unrolld.Business/Services/UsersService.cs), `QueryAsync`, contains the filter and paging flow.
It captures one UTC time before the query. It loads users without tracking and includes `UserRoles.Role`.

1. Apply the non-blank username-or-email search.
2. Apply the non-blank role filter.
3. Apply the optional current-ban filter.
4. Select deleted or non-deleted accounts.
5. Read the requested page through the shared helper.
6. Resolve current-ban flags for that page.
7. Map each account to `UserResponse`.

`IsBanned=true` reuses the page identifiers as banned identifiers.
`IsBanned=false` supplies an empty banned set.
Without that filter, a separate query finds distinct actively banned identifiers for the page.

[UserBanQueryExtensions.cs](../../src/Unrolld.Business/Services/UserBanQueryExtensions.cs), `Active`, uses this condition:

```csharp
b.UnbannedAt == null && (b.BannedUntil == null || b.BannedUntil > utcNow)
```

General Identity lockout does not determine `IsBanned`.

### Response mapping

[UserMapper.cs](../../src/Unrolld.Business/Mappers/UserMapper.cs), `ToResponse`, maps these fields.
[UserResponse.cs](../../src/Unrolld.Business/Models/Users/UserResponse.cs) defines the response.

| Field | Current value |
|---|---|
| `Id` | Retained account identifier. |
| `UserName` | Current username; empty string when null. |
| `Email` | Current email; empty string when null. |
| `CreatedAt` | Account creation time. |
| `Roles` | All included role names. The mapper does not sort or hide them. |
| `IsBanned` | Current moderation-ban flag from the service. |
| `IsDeleted` | `DeletedAt` presence. |

The mapper does not branch by caller role. Ordinary Users receive the same fields as Moderator and Admin.
The response excludes phone details, password data, security stamps, and the deletion timestamp.
Deleted accounts show their current stored details, not a separate history snapshot.

### Role and deletion data

[AppUser.cs](../../src/Unrolld.Data/Entities/AppUser.cs) defines `CreatedAt`, `DeletedAt`, `IsDeleted`, and `UserRoles`.
[AppUserRole.cs](../../src/Unrolld.Data/Entities/AppUserRole.cs) connects users and roles.
[AppUserRoleConfiguration.cs](../../src/Unrolld.Data/Configurations/AppUserRoleConfiguration.cs) defines the required relationships.
[AppDbContext.cs](../../src/Unrolld.Data/AppDbContext.cs) uses the custom Identity role-join type.

The directory applies its own deletion condition. `AppDbContext` does not define a global account-deletion query filter.

## Contracts and access control

### Directory contract

[UsersController.cs](../../src/Unrolld.Api/Controllers/UsersController.cs), `Query`, exposes `GET /api/users`.
It binds `UserQueryRequest` from query parameters and returns `PagedResponse<UserResponse>` with status 200.

The controller uses `AppPolicies.RequireUser`.
[AuthorizationExtensions.cs](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs), `AddAuthorizationPolicies`, accepts Admin, Moderator, or User.
Authentication without one of these roles does not grant directory access.

Each permitted role can query emails and use `IsDeleted=true`.
No field-level policy or separate permission protects the deleted-account query.
There is no `GET /api/users/{id}` action in this controller.

### Inputs and filters

[UserQueryRequest.cs](../../src/Unrolld.Business/Models/Users/UserQueryRequest.cs) defines all feature filters.

| Input | Current behavior |
|---|---|
| `Search` | Optional. Maximum 256 characters. Rejects NUL. Matches a substring of username or email after lowercasing. |
| `Role` | Optional. Maximum 256 characters. Rejects NUL. Compares `Role.Name` by exact equality. |
| `IsBanned` | Optional boolean. True selects current bans; false excludes them; absent does not filter them. |
| `IsDeleted` | Optional boolean. True selects deleted accounts only. False or absent selects non-deleted accounts only. |

Whitespace-only search and role values do not filter the query.
Other values retain surrounding spaces. The role filter has no recognized-role allowlist or case normalization.
All supplied filters combine with AND. Search combines username and email with OR.
There is no filter value that includes both deletion states.

[NoNullByteAttribute.cs](../../src/Unrolld.Business/Models/Common/NoNullByteAttribute.cs), `IsValid`, rejects the null character.
It accepts null and empty text.

### List controls and failures

The feature sort allowlist contains `UserName`, `Email`, and `CreatedAt`.
Default order uses `UserName` ascending. The tie-breaker uses `Id` ascending.
Field names are case-insensitive through the shared sort map.

The inherited controls and envelope follow [Shared list queries](0009-shared-list-queries.md).
`Page` defaults to 1. `PageSize` defaults to 20 and permits 1 through 100.
Without `SortBy`, the helper uses the default field and direction together. `SortDirection` alone does not override that default.
A page beyond the results returns empty `Items` with the result count.

| Condition | HTTP status |
|---|---|
| Successful query | 200 |
| Invalid model, unsupported sort field, or page-offset overflow | 400 |
| Missing or invalid authentication | 401 |
| Authenticated caller lacks a recognized role | 403 |
| Unhandled failure | 500 |

[ExceptionHandlingMiddleware.cs](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs), `InvokeAsync`, maps service failures.
The API infrastructure owns authentication challenges and automatic model-validation responses.

## Migration and rollout

This documentation change needs no application rollout, data rewrite, or new migration.
Existing migration [AddAppUserRoleNavigation](../../src/Unrolld.Data/Migrations/20260713164247_AddAppUserRoleNavigation.cs) has empty `Up` and `Down` methods.
It records navigation changes without new table columns.
[AddAppUserDeletedAt](../../src/Unrolld.Data/Migrations/20260713173327_AddAppUserDeletedAt.cs) adds the nullable account deletion timestamp.

The current contract remains unchanged. Any later disclosure change needs separate product review and compatibility review.

## Requirements coverage and verification

Each PRD criterion has exactly one row below. “Present” means a test definition exists, not that it passed this review.
All test references below use [UsersServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/UsersServiceTests.cs), unless another path appears.

| PRD criterion | Design section | Planned verification |
|---|---|---|
| US-0005-AC-01 | [Directory contract](#directory-contract) | Present: [UsersControllerTests.cs](../../tests/Unrolld.Api.Tests/Controllers/UsersControllerTests.cs), `Controller_IsAvailableToEveryRole`. Planned: authenticated HTTP role matrix, including no recognized role. |
| US-0005-AC-02 | [Response mapping](#response-mapping) | Present: `QueryAsync_UserWithMultipleRoles_ReturnsAllRoleNamesInResponse`. Planned: assert every response field for each recognized role, including email and deleted status. |
| US-0005-AC-03 | [Inputs and filters](#inputs-and-filters) | Present: `QueryAsync_WithSearch_MatchesUserNameOrEmailSubstring`; `QueryAsync_WithSearchDifferentCasing_MatchesRegardlessOfCase`. Planned: blank and surrounding-space cases against PostgreSQL. |
| US-0005-AC-04 | [Inputs and filters](#inputs-and-filters) | Present: `QueryAsync_WithRoleFilter_ReturnsOnlyUsersAssignedThatRole`. Planned: combined filters, exact role casing, blank values, and unknown role names. |
| US-0005-AC-05 | [Directory query](#directory-query) | Present: `QueryAsync_WithIsBannedTrue_ReturnsOnlyActivelyBannedUsers`; `QueryAsync_WithIsBannedFalse_ExcludesActivelyBannedUsers`; `QueryAsync_ExpiredBan_IsNotTreatedAsActive`. Planned: explicitly lifted bans and exact expiry boundaries. |
| US-0005-AC-06 | [Inputs and filters](#inputs-and-filters) | Present: `QueryAsync_NoIsDeletedFilter_ExcludesDeletedUsers`; `QueryAsync_WithIsDeletedTrue_ReturnsOnlyDeletedUsers`. Planned: `IsDeleted=false` and ordinary-User HTTP access to deleted results. |
| US-0005-AC-07 | [List controls and failures](#list-controls-and-failures) | Present: `QueryAsync_NoFilters_ReturnsAllUsersSortedByUserNameAscending`. Planned: each feature sort in both directions and equal-key ordering. Shared helper checks belong to SDD 0009. |
| US-0005-AC-08 | [List controls and failures](#list-controls-and-failures) | Present: `QueryAsync_PageBeyondResults_ReturnsEmptyItemsWithCorrectTotalCount`. Planned: multiple pages, totals, and page-size boundaries. |
| US-0005-AC-09 | [Inputs and filters](#inputs-and-filters), [List controls and failures](#list-controls-and-failures) | Present: `QueryAsync_UnsupportedSortField_ThrowsBusinessValidationException`. Planned: HTTP checks for 256/257 characters, NUL, invalid booleans, page bounds, and offset overflow. |

[UsersControllerTests.cs](../../tests/Unrolld.Api.Tests/Controllers/UsersControllerTests.cs) also contains `Query_PassesRequestThrough_ReturnsEnvelopeFromService`.
[NoNullByteAttributeTests.cs](../../tests/Unrolld.Business.Tests/Models/Common/NoNullByteAttributeTests.cs) tests valid text, NUL, null, and empty text.
These checks do not prove HTTP binding or PostgreSQL behavior.

`UsersServiceTests` uses EF InMemory. It substitutes `UserManager` and ignores transaction warnings.
Controller tests call actions directly or inspect attributes. They do not execute authentication or model validation.
No fresh execution results support this Draft.

## Open questions and risks

- The directory uses the same account fields for all recognized roles. There is no separate public profile response.
- Product review must decide which fields users can see or search, and who can request deleted accounts.
- PostgreSQL collation and Unicode casing can differ from EF InMemory behavior.
- Leading and trailing spaces can prevent otherwise expected matches.
- Count, page retrieval, and ban lookup use separate reads. Concurrent writes can change their results.
- The captured ban time does not provide a database snapshot across those reads.
- Deleted accounts remain linkable through retained identifiers and deterministic replacement details.
- Directory disclosure is current evidence, not an approved privacy policy.

## Implementation sequence

This order describes component dependencies. It does not authorize new code or test execution.

1. Define the account-role navigation and deletion marker.
2. Compose the account filters in `UsersService.QueryAsync`.
3. Apply the shared sort and page helper.
4. Resolve page-specific ban flags and map `UserResponse`.
5. Expose the query under `RequireUser`.
6. Review the verification rows before any later implementation change.