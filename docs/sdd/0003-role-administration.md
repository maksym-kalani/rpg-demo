# Role administration — SDD 0003

- Feature: `role-administration`
- Status: Draft
- PRD: [Role administration](../prd/0002-role-administration.md)
- PRD source revision: Draft Git blob `9794f0e0f6e0e5f627763b97f33bee10d3ec376f`; not an approved revision.
- Codebase inspected at: `03f795d61eb6c68a8670176feecc1b9cdcc12426`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md); [Account access](0002-account-access.md); [API infrastructure](0010-api-infrastructure.md)

## Context and constraints

This document records the inspected implementation for US-0002.
The user confirmed a separate additive-role story and authorized retrospective documentation.
The user did not approve every observed behavior as future policy.
Both the PRD and SDD remain Drafts.

[Project standards](0001-project-standards.md) remain binding.
The API infrastructure SDD covers shared JWT validation, policy registration, and errors.
The account-access SDD covers credential issuance and renewal.
Complete HTTP and PostgreSQL behavior remains unverified.

## Decisions and alternatives

The table records existing choices, not newly approved decisions.

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Give additive role administration its own story. | Assignment differs from account access. Shared token behavior remains in the account-access SDD. | The user confirmed this grouping for retrospective Drafts. |
| Identify targets by username. | Identity resolves the name. The endpoint does not accept a separate email or account identifier field. | Observed in [AssignRoleAsync](../../src/Unrolld.Business/Services/AuthService.cs). |
| Add roles without replacement. | Existing memberships remain. Removal and demotion require separate product decisions. | Observed in [AuthService](../../src/Unrolld.Business/Services/AuthService.cs). |
| Use named role policies. | Policies provide the implemented Admin, Moderator, and User access hierarchy. | Observed in [AuthorizationExtensions](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs). |
| Leave existing credentials unchanged after assignment. | Fresh credentials can include current roles. Assignment does not explicitly revoke sessions or update the security stamp. | Observed in [AuthService](../../src/Unrolld.Business/Services/AuthService.cs). |

## Components and data

[AdminController](../../src/Unrolld.Api/Controllers/AdminController.cs) depends on [IAuthService](../../src/Unrolld.Business/Interfaces/IAuthService.cs).
It calls `AssignRoleAsync` and returns `NoContent()`.
[AuthService](../../src/Unrolld.Business/Services/AuthService.cs) uses `UserManager<AppUser>` for lookup, membership checks, and assignment.
The method does not authorize the caller itself.

[AppRoles](../../src/Unrolld.Business/Models/Auth/AppRoles.cs) defines `Admin`, `Moderator`, and `User`.
It also defines `AppPolicies` and `RankOf`.
`AssignRoleAsync` uses an exact role-name allowlist, not `RankOf`.

[AppUserRole](../../src/Unrolld.Data/Entities/AppUserRole.cs) extends `IdentityUserRole<string>`.
[AppUserRoleConfiguration](../../src/Unrolld.Data/Configurations/AppUserRoleConfiguration.cs) supplies required user and role relationships.
[AppDbContext](../../src/Unrolld.Data/AppDbContext.cs) uses this Identity join type.
The [model snapshot](../../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs) maps the composite `UserId` and `RoleId` key.
It also maps `AppUser.ConcurrencyStamp` as a concurrency token.
[SeedRoles](../../src/Unrolld.Data/Migrations/20260417164655_SeedRoles.cs) supplies the three role records.

The application supports multiple role memberships per user.
Assignment does not remove existing membership records.
No explicit transaction spans target lookup, membership checking, and assignment.
Identity supplies the membership persistence operation.

## Contracts and access control

### Request and result

| Contract | Implemented value |
|---|---|
| Method and route | `POST api/admin/assign-role` |
| Request | [AssignRoleRequest](../../src/Unrolld.Business/Models/Auth/AssignRoleRequest.cs) with `UserName` and `Role`. |
| Validation | Both fields required. `UserName` has a 256-character maximum. `Role` has no DTO maximum. |
| Authorization | Controller-level `[Authorize(Policy = AppPolicies.RequireAdmin)]`. |
| Success | 204, without a response body. |

No authentication rate-limit attribute appears on this controller.
The shared authentication rate-limit policy does not automatically cover this endpoint.

### Assignment and failure order

1. `AssignRoleAsync` resolves the account through `FindByNameAsync`.
2. A missing account causes `NotFoundException` and HTTP 404.
3. The method checks exact role names against `Admin`, `Moderator`, and `User`.
4. An unsupported role causes `BusinessValidationException` and HTTP 400.
5. `IsInRoleAsync` checks existing membership.
6. Existing membership causes `ConflictException` and HTTP 409.
7. `AddToRoleAsync` adds the membership.
8. A failed Identity result causes `BusinessValidationException` and HTTP 400 with joined error descriptions.
9. Successful assignment returns HTTP 204.

Target lookup precedes role validation.
An unknown target therefore produces 404 even when the requested role is invalid.
The method has no self-assignment, deleted-account, or target-rank check.
These absences are observations, not approved permissions policy.

[ExceptionHandlingMiddleware](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs) supplies the exception-to-status mapping.
[ProblemDetailsHelper](../../src/Unrolld.Api/Helpers/ProblemDetailsHelper.cs) supplies `status`, `title`, `type`, and `traceId`.
Unhandled failures produce a generic 500.
Automatic request validation uses framework responses.

### Authorization hierarchy

[AuthorizationExtensions](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs) configures these policies:

| Policy | Accepted roles |
|---|---|
| `RequireAdmin` | `Admin` |
| `RequireModerator` | `Admin`, `Moderator` |
| `RequireUser` | `Admin`, `Moderator`, `User` |

[AuthenticationExtensions](../../src/Unrolld.Api/Helpers/AuthenticationExtensions.cs) selects JWT authentication.
[ProblemDetailsJwtBearerEvents](../../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs) returns 401 for failed authentication and 403 for insufficient permissions.
Direct controller tests do not exercise these policies.

### Existing and new credentials

Assignment does not revoke refresh tokens or issue replacement credentials.
[Identity v10.0.6 `AddToRoleAsync`](https://github.com/dotnet/aspnetcore/blob/v10.0.6/src/Identity/Extensions.Core/src/UserManager.cs#L1307-L1336) adds the membership and saves the account without changing the security stamp.
The validation callback compares the security stamp but does not reload current roles into existing JWTs.
Assignment alone neither invalidates an existing JWT nor changes its role claims.

`GenerateAccessTokenAsync` reads current memberships with `GetRolesAsync` during new login or refresh.
A new JWT includes the added role if that membership is still present.
The inspected tests do not verify either path through HTTP with the real Identity store.
The implementation has no role removal or demotion endpoint in this flow.

## Migration and rollout

This retrospective migration changes documentation only.
It needs no application deployment, schema migration, new role seed, or credential replacement.
Existing migrations already define the role records and membership structure.
Complete HTTP and PostgreSQL behavior remains unverified.

Any change to role names, assignment permissions, or credential invalidation needs a separate product decision.
This Draft does not authorize such changes.

## Requirements coverage and verification

Each row maps one PRD criterion exactly.
The linked test classes contain the exact method names shown.
Existing unit checks passed. Additional provider and HTTP checks remain planned.

| PRD criterion | Design section | Planned verification |
|---|---|---|
| US-0002-AC-01 | [Components and data](#components-and-data); [Assignment and failure order](#assignment-and-failure-order) | Review `AssignRoleAsync_OnSuccess_AddsRole` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Review `AssignRole_OnSuccess_ReturnsNoContent` in [AdminControllerTests](../../tests/Unrolld.Api.Tests/Controllers/AdminControllerTests.cs). Add a real-store check that existing memberships remain. |
| US-0002-AC-02 | [Authorization hierarchy](#authorization-hierarchy) | Add HTTP checks for unauthenticated, User, Moderator, and Admin callers. Existing direct controller tests do not exercise authorization. |
| US-0002-AC-03 | [Assignment and failure order](#assignment-and-failure-order) | Review `AssignRoleAsync_OnUserNotFound_ThrowsNotFoundException` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). |
| US-0002-AC-04 | [Assignment and failure order](#assignment-and-failure-order) | Review `AssignRoleAsync_OnInvalidRole_ThrowsValidationException` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Add lowercase, whitespace, and missing-field checks. |
| US-0002-AC-05 | [Assignment and failure order](#assignment-and-failure-order) | Review `AssignRoleAsync_OnDuplicateRole_ThrowsConflictException` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Add concurrent duplicate-assignment checks with PostgreSQL. |
| US-0002-AC-06 | [Existing and new credentials](#existing-and-new-credentials); [Assignment and failure order](#assignment-and-failure-order) | Review `AssignRoleAsync_OnAddToRoleFailure_ThrowsValidationException` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Add real-stamp, existing-JWT, and refresh-retention checks. |
| US-0002-AC-07 | [Existing and new credentials](#existing-and-new-credentials) | Review `LoginAsync_OnSuccess_ReturnsTokensWithCorrectClaims` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Add end-to-end assignment followed by login and refresh. |

## Open questions and risks

- The product owner must decide whether assignment should immediately change existing access.
- Removal, demotion, self-assignment restrictions, deleted-account restrictions, and user notices remain product questions.
- The method enforces no caller permissions itself. Other callers must supply an authorized boundary.
- Concurrent requests can pass the membership check together. Identity or database failures can then differ from the ordinary duplicate response.
- The composite membership key prevents duplicate records, but mocked tests do not establish concurrent error behavior.
- [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs) substitutes `UserManager` and `SignInManager` and uses EF InMemory.
- The assignment success test checks the Identity call, not persisted additive membership or security-stamp behavior.
- [AdminControllerTests](../../tests/Unrolld.Api.Tests/Controllers/AdminControllerTests.cs) calls the action directly with a substituted service.
- That test does not establish authorization, model validation, middleware errors, or actual role persistence.
- No dedicated inspected check proves old-JWT behavior after assignment or new-role inclusion after a real refresh.
- `AuthService` omits cancellation tokens and operation logging required by the current project standards.
- Identity string identifiers follow the updated standards. The remaining differences do not authorize standards exceptions.

## Implementation sequence

This sequence shows existing component dependencies, not a verified development history or a new implementation plan.

1. Identity mappings and the role seed supply roles and membership records.
2. Named policies select the roles that can access each protected operation.
3. `AssignRoleAsync` validates the target and role before the Identity membership write.
4. `AdminController` applies the Admin policy and returns the assignment result.
5. Later credential issuance reads the current role memberships.