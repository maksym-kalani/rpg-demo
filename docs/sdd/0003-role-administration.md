# Role administration — SDD 0003

- Feature: `role-administration`
- Status: Approved baseline; logging revision draft.
- Approved baseline: Draft Git blob `dff416bee528a5b48cdb63c4f96954b16c002f7e`, approved by the user under REVIEW-01.
- PRD: [Role administration](../prd/0002-role-administration.md)
- PRD source revision: Approved PRD Git blob `3021d1de6c8167554a0a108366bc501f1cc775a0`.
- Codebase inspected at: `4e76979d3fb6b8e6a7effe6363ae4258407d0809`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md); [Account access](0002-account-access.md); [User deletion](0007-user-deletion.md); [User moderation](0008-user-moderation.md); [API infrastructure](0010-api-infrastructure.md).

## Context and constraints

This SDD defines the target for US-0002 from the [confirmed register](../specification-review.md).
It replaces retrospective permissions that conflict with ROLE-01–ROLE-06.
The user approved the question-free PRD and SDD under REVIEW-01. Approval does not establish implementation completion.
This revision authorizes documentation and future task descriptions, not application changes or test execution.

[Project standards](0001-project-standards.md) remain binding.
Account access owns credential issuance and the shared account-concurrency protocol.
Infrastructure owns JWT authentication, named policies, uniform errors, and [shared logging](0010-api-infrastructure.md#request-logging).
Deletion owns identity removal and shared protection for the last working Admin.
No role-removal, demotion, user-notification, or audit-query story is added.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Keep Admin-only additive assignment. | Existing roles remain. Removal and demotion require a separate story. | Confirmed story boundary; ROLE-01. |
| Identify targets by username. | Identity resolves names. No email or client-selected actor field is added. | Existing nonconflicting request contract; `AssignRoleAsync`. |
| Accept only exact role names. | No case folding or trimming applies to role input. | ROLE-05. |
| Reject all self-assignment and deleted targets. | Lower roles are also forbidden for self-assignment. Assignment cannot restore a deleted account. | ROLE-03 and ROLE-04. |
| Apply permissions through new login or refresh. | Issued role claims and existing sessions remain unchanged. Assignment does not rotate the security stamp. | ROLE-02. |
| Commit a durable audit with each membership addition. | Actor ID, target ID, role, and time are required. Operational logs do not replace this record. | ROLE-06; TECH-15. |
| Use shared EF optimistic concurrency and bounded retries. | All conflicting account transitions participate. No handwritten-SQL exception is approved. | TECH-04. |
| Apply deletion privacy to audit participants. | Deleted attribution is exactly `deleted user`, without former-identity links. No retention period is selected. | USER-01 and USER-02. |
| Approve future PostgreSQL, real Identity, and complete HTTP tests. | This records SDD 0001's required feature-specific PostgreSQL-test approval, not successful execution. | TECH-16. |

## Components and data

### Service boundary

[AdminController](../../src/Unrolld.Api/Controllers/AdminController.cs) calls [IAuthService](../../src/Unrolld.Business/Interfaces/IAuthService.cs).
`AuthService.AssignRoleAsync` coordinates `UserManager<AppUser>`, authenticated actor context, and `AppDbContext`.
The target adds explicit actor resolution and self-target checks.
Never take the actor ID from `AssignRoleRequest`.
Only an authorized Admin boundary may call assignment.
Any future direct caller must supply equivalent authorization, not bypass the controller policy.

Keep cancellation support and safe structured operation logging under SDD 0001.
Do not log request bodies, headers, raw queries, or old identity details.
Membership and audit changes belong in business service logic, not controller code.

### Roles and membership

[AppRoles](../../src/Unrolld.Business/Models/Auth/AppRoles.cs) defines `Admin`, `Moderator`, and `User`.
Use the exact allowlist for assignment, not role rank or a case-insensitive comparison.
[AppUserRole](../../src/Unrolld.Data/Entities/AppUserRole.cs) remains the Identity string-key join entity.
Retain its composite account/role key and required relationships.
Successful assignment adds exactly one missing membership and removes none.
No role seed changes or custom roles are required.

### Durable administrative audit

Persist the successful addition in a separate administrative audit record.
Required values are actor account ID, target account ID, canonical added role, and UTC change time.
Use authenticated actor identity and the resolved target ID, not supplied display text.
Store no password, token, old email snapshot, or request body in the audit.
No user notification is sent.

The audit and membership addition commit in the same database transaction.
If audit persistence fails, roll back the role addition.
If membership persistence fails, create no successful-change audit record.
Retries must not duplicate successful-change records.
Protect audit storage through the administrative access boundary; do not expose it through ordinary account discovery.
This story adds no audit-read endpoint or wider staff permission.

Deleted-account privacy applies to actor and target audit references.
The [deletion SDD](0007-user-deletion.md) governs removal of identifying account references while retaining non-identifying resource attribution.
After deletion, retained attribution must be exactly `deleted user` and must not resolve to the former identity.
Do not preserve an identifying ID through audit exports, joins, or display links after required identity removal.
Do not implement privacy by storing historical identity snapshots elsewhere.
No retention duration, log cleanup period, or backup policy is selected here.

### Concurrency and atomicity

Use the [account-access concurrency protocol](0002-account-access.md#account-concurrency-and-atomic-writes).
Compare and advance account EF concurrency state within the membership/audit transaction.
Do not rotate the security stamp merely to detect concurrent additive-role writes.
The existing account `ConcurrencyStamp` mapping does not establish that every current write participates.

Coordinate assignment with login/refresh issuance, logout/replay, password changes/reset, failed-password lockout, bans/lifts, and deletion.
Re-evaluate actor validity, target deletion, role memberships, and relevant restrictions after each concurrency retry.
Use a finite retry budget; return safe 409 after exhaustion without partial state.
Rollback and reload tracked Identity state before retrying.
Translate Identity concurrency results and EF concurrency exceptions through the same retry policy.
Do not convert a deleted target into an assignable target on retry.
Do not let delayed membership writes recreate roles after deletion commits.

Concurrent duplicate assignment can commit only one membership addition and one successful-change audit.
After reload, the other request receives the ordinary already-assigned 409.
The composite key is a final integrity constraint, not a substitute for defined conflict handling.
Expected membership conflicts must not escape as internal provider details.

The [deletion SDD](0007-user-deletion.md) owns shared cross-account last-working-Admin coordination under TECH-04.
Role additions that affect that invariant participate in its coordination and re-evaluate current account state.
A new Admin membership does not establish working administrative access for a deleted, banned, or otherwise ineligible account.
Per-account versions alone cannot coordinate simultaneous Admin self-deletions.
No process-local lock or handwritten SQL replaces the selected persistent coordination.

## Contracts and access control

### Request and result

| Contract | Target |
|---|---|
| Method and route | `POST api/admin/assign-role`. |
| Body | `AssignRoleRequest` with required `UserName` and `Role`. |
| Username validation | Maximum 256 characters, aligned with storage. Existing Identity normalization remains. |
| Role validation | Exactly `Admin`, `Moderator`, or `User`; no trimming or case normalization. |
| Text validation | Reject NUL and overlong mapped fields before persistence. No silently normalized invalid role is accepted. |
| Actor | Authenticated `sub`, never a request field. |
| Authorization | `AppPolicies.RequireAdmin`. |
| Success | 204 after membership and durable audit commit, without a response body. |

No auth rate-limit attribute currently covers `AdminController`.
The selected authentication limiter is not automatically a role-assignment limiter.
This target adds no new numeric assignment rate limit.

### Assignment and failure order

The full HTTP pipeline validates required fields before service logic.
Within the authorized service boundary, retain target lookup before exact-role validation for otherwise valid requests.

1. Resolve the authenticated actor and target username.
2. If the target is missing, return 404.
3. Validate the exact role name.
4. Reject self-targeting for every role.
5. Reject a deleted target before membership persistence.
6. Load coordinated account state and recheck these preconditions inside the transaction.
7. If membership already exists, return 409 without a successful-change audit.
8. Add the missing membership and verify the Identity result.
9. Persist the administrative audit and coordinated concurrency state.
10. Commit the transaction before returning 204.

| Condition | Target HTTP result |
|---|---|
| Missing authentication, actor, or valid bearer | 401. |
| Caller lacks Admin access | 403. |
| Admin targets their own account | 403. |
| Target does not exist | 404. |
| Invalid model, role spelling, casing, surrounding spaces, NUL, or mapped length | 400. |
| Deleted target, existing membership, or exhausted concurrency retry | 409. |
| Other expected Identity validation failure | Safe 400, without internal store details. |
| Unexpected persistence or audit failure | Generic 500 after rollback. |
| Successful atomic membership and audit addition | 204. |

Use shared Problem Details with `application/problem+json`, `status`, `title`, `type`, and `traceId`.
Authentication, authorization, validation, conflict, and unexpected-error paths must use that contract.
HTTP logs remain separate from the durable administrative audit.

### Authorization hierarchy

| Policy | Accepted roles |
|---|---|
| `RequireAdmin` | `Admin`. |
| `RequireModerator` | `Admin`, `Moderator`. |
| `RequireUser` | `Admin`, `Moderator`, `User`. |

Policies define inherited effective permissions without creating extra membership rows.
A Moderator cannot assign roles even when the target has lower rank.
The self-assignment prohibition applies to Admin, Moderator, and User additions equally.
No new target-rank restriction replaces the confirmed additive-assignment rules.

### Existing and new credentials

Assignment alone does not issue credentials, revoke refresh credentials, or rotate the security stamp.
Existing JWT role claims remain unchanged.
JWT stamp validation must not confuse account concurrency revisions with security-stamp revocation.
After successful assignment, new login or refresh reads current memberships and includes the added role.
A login/refresh already executing during assignment is coordinated through the shared account-state protocol.
A later eligible issuance observes the committed role addition.
Independent logout, replay, password, ban, or deletion transitions can still terminate access under their own contracts.
There is no role-removal or demotion flow in this story.

## Migration and rollout

This documentation revision changes no schema, memberships, credentials, code, or production state.
Future implementation needs durable audit storage and any shared concurrency schema changes.
Use new migrations rather than rewriting deployed migrations.
Do not invent historical assignment actors or timestamps when initializing audit storage.
New successful assignments require complete audit records once this target ships.

Role names, role seeds, membership keys, and the route remain compatible.
Self-assignment and deleted-target requests now fail; clients must handle the defined failures.
Existing credentials need no replacement solely for additive-role assignment.
No `sid`, logical-session, count-cap, role-removal, or user-notification migration is selected.

Integrate audit participant cleanup with deletion before claiming deleted-attribution compliance.
Retain resources without retaining links to the former identity, as specified by deletion.
No separate retention duration can be inferred from durability or current storage.
Shared last-working-Admin protection must include role transitions before the related deletion target can be released.

## Requirements coverage and verification

TECH-16 explicitly approves future automated PostgreSQL, real Identity, and complete HTTP tests for this feature.
This is the approval required by SDD 0001 before automated PostgreSQL integration tests are added.
The approved scope includes concurrency, transactions, stamp behavior, access isolation, and secret-safe logging.
No tests were implemented or executed during this revision.
The following checks remain planned.

| PRD criterion | Design section | Planned verification |
|---|---|---|
| US-0002-AC-01 | Roles and membership; Assignment and failure order. | Use real Identity/PostgreSQL to add each missing role and confirm all existing memberships remain. Verify 204 through HTTP. |
| US-0002-AC-02 | Authorization hierarchy; Request and result. | Exercise anonymous, User, Moderator, and Admin HTTP callers. Verify 401/403, actor context, and no unauthorized writes. |
| US-0002-AC-03 | Assignment and failure order. | Check missing target 404 and retained lookup precedence for otherwise valid requests with unsupported roles. |
| US-0002-AC-04 | Request and result; Assignment and failure order. | Check exact names, alternate casing, leading/trailing spaces, missing values, NUL, and overlong mapped input through HTTP. |
| US-0002-AC-05 | Concurrency and atomicity. | Race duplicate assignments in PostgreSQL. Assert one membership, one successful audit, and ordinary duplicate 409 for the loser. |
| US-0002-AC-06 | Durable administrative audit; Existing and new credentials. | Inject membership/audit failures and prove rollback. Verify unchanged security stamp, old JWT claims, and retained refresh credentials after success. |
| US-0002-AC-07 | Existing and new credentials. | Assign a role, then perform real login and refresh. Verify added claims and newly permitted HTTP actions. |
| US-0002-AC-08 | Assignment and failure order. | Test self-assignment of every role, including missing lower roles and alternate username casing resolving to the actor. |
| US-0002-AC-09 | Assignment and failure order; Concurrency and atomicity. | Check deleted targets and deletion/assignment races. Assert no role recreation or access restoration after deletion commits. |
| US-0002-AC-10 | Durable administrative audit. | Assert exact actor/target IDs, canonical role, UTC time, durable commit, retry deduplication, restricted access, and no notification. |
| US-0002-AC-11 | Concurrency and atomicity. | Race assignment with issuance, revocation, password, lockout, moderation, and deletion. Include cross-account last-working-Admin coordination and exhausted retry responses. |
| US-0002-AC-12 | Durable administrative audit; Migration and rollout. | Delete actor or target and inspect retained audit attribution, joins, and exports. Require `deleted user` without former-identity links. |

### Current implementation evidence

These facts describe source at the recorded revision. They do not override the target contract.

| Source | Observed implementation and target gap |
|---|---|
| [AdminController](../../src/Unrolld.Api/Controllers/AdminController.cs), lines 8–18. | Uses the Admin policy and returns 204. It has no auth-limiter attribute. |
| [AssignRoleRequest](../../src/Unrolld.Business/Models/Auth/AssignRoleRequest.cs). | Requires username and role. Username has a 256-character maximum. Role lacks a DTO maximum or NUL guard. |
| [AuthService](../../src/Unrolld.Business/Services/AuthService.cs), lines 154–172. | Target lookup precedes the exact allowlist, duplicate check, and Identity addition. |
| `AuthService.AssignRoleAsync`, lines 154–172. | Has no actor lookup, self/deleted-target guard, durable audit, encompassing transaction, or explicit shared concurrency retry. |
| [AppUserRoleConfiguration](../../src/Unrolld.Data/Configurations/AppUserRoleConfiguration.cs); [model snapshot](../../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs). | Maps required relationships, composite membership key, and account concurrency stamp. This does not prove coordinated assignment races. |
| [AuthorizationExtensions](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs), lines 9–15. | Defines the Admin/Moderator/User effective policy hierarchy. |
| `AuthService`, lines 249–265; [bearer events](../../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs), lines 12–29. | Issuance reads current roles. Bearer validation checks the stored stamp without reloading roles into issued JWT claims. |
| [UsersService](../../src/Unrolld.Business/Services/UsersService.cs), lines 83–118. | Deletion removes roles but retains identifying account links. It lacks self-service and last-working-Admin coordination. |
| [Exception middleware](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs); [ProblemDetailsHelper](../../src/Unrolld.Api/Helpers/ProblemDetailsHelper.cs). | Maps business failures and adds trace IDs. Other HTTP error paths still need the selected uniform contract. |

### Existing test definitions and limits

[AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs), lines 592–669, contains five assignment unit tests.
They cover successful Identity calls, missing target, invalid role, existing role, and failed Identity addition.
`AssignRoleAsync_OnSuccess_AddsRole` checks the Identity call, not persisted additive membership, audit, or real security-stamp behavior.
The fixture substitutes Identity managers and uses EF InMemory with transaction warnings suppressed.

[AdminControllerTests](../../tests/Unrolld.Api.Tests/Controllers/AdminControllerTests.cs) contains `AssignRole_OnSuccess_ReturnsNoContent`.
It calls the action directly with a substituted service.
It does not establish authorization, automatic model validation, middleware errors, or actual persistence.
`LoginAsync_OnSuccess_ReturnsTokensWithCorrectClaims` checks substituted role issuance, not assignment followed by real login or refresh.

These definitions do not prove PostgreSQL races, transaction rollback, persisted audit, real Identity stamps, old JWT behavior, or complete HTTP enforcement.
The register records an earlier unit-test run. This revision reports no fresh test results.

## Open questions and risks

### Decision state

No role-policy question remains unanswered.
The user approved the question-free documents under REVIEW-01.
TECH-12's deferred SMTP refinement belongs to account recovery and does not add role notifications.

### Known implementation gaps

Self-assignment and deleted-target guards, authenticated actor checks, durable audit, and atomic membership/audit writes need implementation.
All conflicting account paths must participate in EF concurrency and finite retries.
Shared last-working-Admin coordination and deletion-safe audit attribution remain cross-feature implementation dependencies.
Current assignment authorization relies on the controller; future direct callers must not bypass it.
Cancellation and safe structured operation logging remain standards gaps, not approved exceptions.

### Verification limits

Existing unit fixtures do not prove live persistence, HTTP authorization, conflict mapping, or unchanged real Identity security stamps.
No production audit access, retention configuration, deleted-identity cleanup, or last-working-Admin behavior was verified.
These are engineering and verification gaps, not additional unanswered policy choices.

## Implementation sequence

The sequence records required future work and authorizes no implementation during this revision.

1. Integrate the shared account-concurrency protocol and deletion's cross-account last-working-Admin coordination.
2. Add durable audit storage and deletion-safe participant references through new migrations.
3. Add authenticated actor resolution, all-role self-target rejection, deleted-target rejection, and storage-aligned validation.
4. Commit additive membership, concurrency changes, and audit together with checked Identity results and finite retries.
5. Preserve duplicate 409 behavior under races and map expected failures without provider details.
6. Preserve existing security stamps and credentials while including new roles after login or refresh.
7. Apply cancellation support, safe operation logging, and uniform Problem Details without adding user notifications.
8. Add the approved PostgreSQL, real Identity, HTTP, audit, privacy, and secret-safe logging checks.
9. Verify deletion integration and working-Admin invariants before release review.
