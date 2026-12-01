# User moderation — SDD 0008

- Feature: `user-moderation`
- Status: Draft
- PRD: [User moderation PRD](../prd/0007-user-moderation.md)
- PRD source revision: Draft Git blob `30be9750d4f48f6cf25ac1bcd554225c7a8d3b67`; not an approved revision.
- Codebase inspected at: `03f795d61eb6c68a8670176feecc1b9cdcc12426`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md); [Shared list queries](0009-shared-list-queries.md); [API infrastructure](0010-api-infrastructure.md); [User discovery](0006-user-discovery.md); [User deletion](0007-user-deletion.md).

## Context and constraints

This retrospective Draft covers ban creation, ban lifting, and ban history as one story.
The linked PRD remains Draft. Its source blob identifies content, not product approval.
The user confirmed this grouping and requested no new policy from earlier technical designs.

[Shared list queries](0009-shared-list-queries.md) owns common list controls and page metadata.
[API infrastructure](0010-api-infrastructure.md) owns authentication, Identity wiring, and common error handling.
This document records feature behavior and its source limits.

The review used code and test definitions.
Unit tests passed. Complete HTTP and PostgreSQL behavior remains unverified.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Keep ban, lift, and history in one story. | They share target access rules and retained ban records. | User-confirmed grouping. |
| Record strict lower-rank targeting. | The endpoint policy supplies the actor gate. The service compares current actor and target roles. | `BansController`; `BansService.EnsureCanActOnAsync`; `AppRoles.RankOf`, linked below. |
| Record replacement instead of rejecting an existing ban. | Sequential replacement keeps history and changes the current restriction. It does not prevent concurrent active rows. | `BansService.BanUserAsync`. |
| Keep natural expiry distinct from an explicit lift. | Expiry changes current status without an actor or lift timestamp. | `UserBanQueryExtensions.Active`; `UserBan.IsActive`. |
| Keep future concurrency, disclosure, and retention choices open. | Current behavior does not establish approved policy or a unique-active-ban guarantee. | User-confirmed retrospective scope and explicit limits. |

## Components and data

### Ban records and relationships

[UserBan.cs](../../src/Unrolld.Data/Entities/UserBan.cs) defines the ban record.
It stores `Id`, `UserId`, `BannedAt`, `BannedUntil`, `Reason`, and `BannedByUserId`.
It also stores `UnbannedAt`, `UnbannedByUserId`, and `UnbanReason`.
`IsActive` computes current status; it does not store a separate status flag.

[UserBanConfiguration.cs](../../src/Unrolld.Data/Configurations/UserBanConfiguration.cs), `Configure`, defines these relationships and constraints.

| Item | Current mapping |
|---|---|
| Primary key | `Id`, a GUID that the service creates. |
| `Reason` | Required; maximum 500 characters. |
| `UnbanReason` | Optional; maximum 500 characters. |
| Target `UserId` | Required user relationship; hard deletion cascades to target bans. |
| `BannedByUserId` | Optional user relationship; hard deletion sets it to null. |
| `UnbannedByUserId` | Optional user relationship; hard deletion sets it to null. |
| User lookup index | `IX_UserBans_UserId`. |
| Partial index | `IX_UserBans_UserId_Active`, filtered by `"UnbannedAt" IS NULL`. It is not unique. |

The partial index also includes naturally expired rows without an explicit lift.
It does not enforce one active ban per account.
Account soft-deletion triggers none of these hard-delete actions.

### Ban creation and replacement

[BansService.cs](../../src/Unrolld.Business/Services/BansService.cs), `BanUserAsync`, implements the operation.

1. Resolve the acting identifier through `IAuthContext`.
2. Reject self-banning.
3. Capture the current UTC time.
4. Relabel a supplied `BannedUntil` with `DateTimeKind.Utc`.
5. Reject an end time at or before the captured time.
6. Find the actor and target through `UserManager`.
7. Check the target rank through `EnsureCanActOnAsync`.
8. Begin an `AppDbContext` transaction.
9. Find the latest active target ban by `BannedAt` descending.
10. Close that entry, when present, with the current time and actor.
11. Set its `UnbanReason` to `StringConstants.SupersededByNewBan`.
12. Add a new `UserBan` with a new GUID.
13. Enable target lockout.
14. Set lockout end to the supplied end or `DateTimeOffset.MaxValue`.
15. Rotate the target security stamp through `UpdateSecurityStampAsync`.
16. Revoke active refresh tokens through `RefreshTokenOps.RevokeAllActiveAsync`.
17. Save the context and commit the transaction.

The replacement reason is `Superseded by new ban`.
The service closes only the latest active row, not every matching row.
It preserves older expired and lifted records.
It does not remove roles or the password.

`DateTime.SpecifyKind` relabels the value; it does not explicitly convert an offset to UTC.
The service imposes no maximum duration.
The service validates Identity results through `EnsureSucceededAsync`.
A failed Identity result becomes `BusinessValidationException` with its error descriptions.

### Ban lifting

`BansService.UnbanUserAsync` resolves the actor, finds the target, and checks the same target hierarchy.
It has no separate self-unban check; equal-rank rejection prevents self-unbanning.

1. Begin a transaction.
2. Capture the current UTC time.
3. Find the latest active ban for the target.
4. Reject the request when no active ban exists.
5. Set `UnbannedAt`, `UnbannedByUserId`, and the optional `UnbanReason`.
6. Clear Identity lockout end through `SetLockoutEndDateAsync(target, null)`.
7. Reset the failed-access count through `ResetAccessFailedCountAsync`.
8. Save the context and commit the transaction.

The method leaves lockout enabled. It does not rotate the security stamp or restore revoked refresh tokens.
It does not restore roles or passwords, or clear account deletion status.
It rejects lifting a naturally expired ban because that ban is no longer active.

### Active status and natural expiry

[UserBanQueryExtensions.cs](../../src/Unrolld.Business/Services/UserBanQueryExtensions.cs), `Active`, defines the query condition.
`ActiveForUser` adds the target identifier filter.

```csharp
b.UnbannedAt == null && (b.BannedUntil == null || b.BannedUntil > utcNow)
```

`UserBan.IsActive` uses the same condition with a fresh `DateTime.UtcNow` value.
The end-time comparison is strict. Equality makes a temporary ban inactive.
Natural expiry does not set lift metadata or modify the record through a scheduled task here.
Identity lockout uses its end time for password-sign-in behavior.
Old revoked sessions remain revoked after expiry or an explicit lift.

### Access invalidation and login feedback

Ban creation explicitly changes the security stamp and revokes active refresh tokens.
[RefreshTokenOps.cs](../../src/Unrolld.Business/Services/RefreshTokenOps.cs), `RevokeAllActiveAsync`, marks unrevoked, unexpired tokens as `SecurityRevocation`.
It does not erase the token rows.

[ProblemDetailsJwtBearerEvents.cs](../../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs), `TokenValidated`, checks the current stored stamp against the JWT stamp.
It does not independently inspect active bans, lockout, or `DeletedAt`.
The next authentication rejects an old mismatching stamp. Already executing requests do not undergo retroactive authentication.
Ban tests assert the stamp-update call, not full JWT rejection through the pipeline.

[AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs), `LoginAsync`, uses Identity password sign-in.
On a locked-out result, it separately checks the password before it loads ban details.
A wrong password receives generic invalid-credential feedback.
A correct password receives the active ban reason and permanent or temporary end information, without access.
Without an active ban, that path reports ordinary account lockout.
This feedback distinguishes correct from wrong passwords during lockout. It does not grant access.

`AuthService.RefreshTokenAsync` checks stored-token activity, not current account lockout, ban status, or deletion status.
Concurrent issuance and revocation need separate verification.

### History mapping

[BansService.QueryAsync](../../src/Unrolld.Business/Services/BansService.cs) includes target, issuer, and lift-actor user relationships.
[UserBanMapper.cs](../../src/Unrolld.Business/Mappers/UserBanMapper.cs), `ToResponse`, builds [UserBanResponse](../../src/Unrolld.Business/Models/Bans/UserBanResponse.cs).

| Field | Current value |
|---|---|
| `Id`, `UserId` | Ban identifier and target account identifier. |
| `UserEmail` | Current target email; empty string when null. |
| `BannedAt`, `BannedUntil`, `Reason` | Ban time, optional end, and reason. |
| `BannedByEmail` | Current issuer email, or null when unavailable. |
| `UnbannedAt`, `UnbanReason` | Optional explicit lift or replacement details. |
| `UnbannedByEmail` | Current lift actor email, or null when unavailable. |
| `IsActive` | Computed current state. |

The response omits issuer and lift-actor identifiers, although the entity stores them.
It uses current emails, not original snapshots.
Account deletion therefore changes displayed history emails to the replacement values.
An expiry between query filtering and mapping can produce an inactive response item in an active-only query.

## Contracts and access control

### Endpoints and target hierarchy

[BansController.cs](../../src/Unrolld.Api/Controllers/BansController.cs) applies `RequireModerator` to all actions.
[AuthorizationExtensions.cs](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs), `AddAuthorizationPolicies`, permits Admin or Moderator.

| Endpoint | Input | Success |
|---|---|---|
| `POST /api/bans` | `BanUserRequest` body. | 204. |
| `POST /api/bans/unban` | `UnbanUserRequest` body. | 204. |
| `GET /api/bans` | `BanQueryRequest` query parameters. | 200, `PagedResponse<UserBanResponse>`. |

[AppRoles.cs](../../src/Unrolld.Business/Models/Auth/AppRoles.cs), `RankOf`, assigns Admin 3, Moderator 2, and all other cases 1.
The highest recognized assigned role determines the result. Roleless or unknown-role accounts fall back to 1.
`EnsureCanActOnAsync` rejects target rank greater than or equal to actor rank.

Admin can target Moderator or User. Moderator can target User. Neither can target an equal or higher rank.
This comparison also governs lifting. History queries have no target-rank restriction.
The actor comes from `IAuthContext`, never from a request field.
The service does not independently repeat the endpoint's Moderator/Admin policy gate.
Neither write method explicitly rejects a deleted target.

### Request validation

[BanUserRequest.cs](../../src/Unrolld.Business/Models/Bans/BanUserRequest.cs) and [UnbanUserRequest.cs](../../src/Unrolld.Business/Models/Bans/UnbanUserRequest.cs) define write inputs.

| Input | Current constraint |
|---|---|
| Ban `UserId` | Required string. No explicit maximum length or identifier format. |
| Ban `Reason` | Required string. Maximum 500 characters. |
| Ban `BannedUntil` | Optional `DateTime`; service requires a future value after UTC relabelling. |
| Unban `UserId` | Required string. No explicit maximum length or identifier format. |
| `UnbanReason` | Optional string. Maximum 500 characters. |

These DTOs do not use `NoNullByte`.
Required and length attributes rely on the API validation pipeline. Direct service calls do not execute those attributes.
The service does not trim reasons.

### History query and order

[BanQueryRequest.cs](../../src/Unrolld.Business/Models/Bans/BanQueryRequest.cs) supplies three feature filters.

| Input | Current behavior |
|---|---|
| `TargetUserId` | Optional exact target identifier. Whitespace-only values do not filter results. |
| `IssuerUserId` | Optional exact ban-issuer identifier, not the lift actor. Whitespace-only values do not filter results. |
| `ActiveOnly` | Defaults to false. True applies `Active(DateTime.UtcNow)`. False includes all states. |

These filters combine with AND. Identifier filters have no explicit length, NUL, or format annotations.
The endpoint has no reason search, date filter, lift-actor filter, or deleted-account filter.

Sort fields are `BannedAt` and `BannedUntil`. Default order uses `BannedAt` descending, with `Id` ascending as tie-breaker.
An explicit sort field uses request direction, whose default is ascending.
Without a sort field, request direction alone does not override the default.
Null end-time ordering depends on the provider.
Shared paging bounds, offset checks, sort-name handling, and envelope fields belong to [Shared list queries](0009-shared-list-queries.md).

### Failures

| Condition | HTTP status |
|---|---|
| Invalid body/query model, required input, or reason length | 400 |
| Self-ban or non-future end time | 400 |
| No active ban during lifting | 400 |
| Failed Identity operation or unsupported list controls | 400 |
| Missing actor, invalid token, or absent authentication | 401 |
| Endpoint role denial or equal/higher target rank, including self-unban | 403 |
| Missing target account | 404 |
| Unhandled failure | 500 |

An existing active ban does not cause 409. The service replaces its latest active entry instead.
[ExceptionHandlingMiddleware.cs](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs), `InvokeAsync`, owns service exception mapping.

## Migration and rollout

This documentation change needs no application rollout, data rewrite, or new migration.
[AddUserBansTable](../../src/Unrolld.Data/Migrations/20260705151426_AddUserBansTable.cs), `Up`, creates the table, relationships, and indexes.
It stores the ban timestamps as PostgreSQL `timestamp with time zone` values.
The active lookup index is filtered, not unique.

A later concurrency guarantee needs separate design and data review.
Existing duplicate active rows could need repair before any unique constraint can apply.
This Draft does not select that repair or constraint.

## Requirements coverage and verification

Each PRD criterion has exactly one row below. “Present” means the test definition exists, not that this review executed it.
Unless another path appears, tests below belong to [BansServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/BansServiceTests.cs).

| PRD criterion | Design section | Planned verification |
|---|---|---|
| US-0007-AC-01 | [Endpoints and target hierarchy](#endpoints-and-target-hierarchy) | Present: `BanUserAsync_AdminBanningModerator_Succeeds`; `BanUserAsync_ModeratorBanningModerator_ThrowsAuthorization`. Planned: full HTTP role matrix and all actor/target ranks for ban and lift. |
| US-0007-AC-02 | [Endpoints and target hierarchy](#endpoints-and-target-hierarchy), [Failures](#failures) | Present: `BanUserAsync_OnSelfBan_ThrowsBusinessValidation`; `BanUserAsync_OnUnknownUserId_ThrowsNotFound`. Planned: self-unban, missing unban target, and missing actor checks. |
| US-0007-AC-03 | [Request validation](#request-validation) | Present: `BanUserAsync_OnPastBannedUntil_ThrowsBusinessValidation`. Planned: HTTP required-field and 500/501-character checks, exact end-time equality, UTC relabelling, and malformed input. |
| US-0007-AC-04 | [Ban creation and replacement](#ban-creation-and-replacement) | Present: `BanUserAsync_AdminBanningModerator_Succeeds`. Planned: assert persisted temporary and permanent record fields with real Identity. |
| US-0007-AC-05 | [Ban creation and replacement](#ban-creation-and-replacement) | Present: `BanUserAsync_WhenActiveBanExists_ClosesPriorBanAsSuperseded_InsertsNewRow`. Planned: assert replacement actor and timestamp; inspect duplicate-active and overlapping requests. |
| US-0007-AC-06 | [Access invalidation and login feedback](#access-invalidation-and-login-feedback), [Ban lifting](#ban-lifting) | Present: `BanUserAsync_AdminBanningModerator_Succeeds` asserts `UpdateSecurityStampAsync`. Planned: JWT rejection, refresh revocation, and no old-session revival after lift or expiry with real Identity. |
| US-0007-AC-07 | [Ban lifting](#ban-lifting) | Present: `UnbanUserAsync_OnSuccess_SetsUnbannedAt_ClearsLockout_ResetsFailedCount`; `UnbanUserAsync_WhenNoActiveBan_ThrowsBusinessValidation`. Planned: real store persistence and expired-only target rejection. |
| US-0007-AC-08 | [Active status and natural expiry](#active-status-and-natural-expiry) | Present: `QueryAsync_WithActiveOnly_ExcludesExpired_ExcludesExplicitlyUnbanned`. Also present: [AuthServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs), `LoginAsync_WhenTempBanExpired_Succeeds_LeavesUserBanRowWithNullUnbannedAt`. Planned: actual Identity expiry and exact-time boundaries. |
| US-0007-AC-09 | [History mapping](#history-mapping), [History query and order](#history-query-and-order) | Present: `QueryAsync_WithActiveOnly_ExcludesExpired_ExcludesExplicitlyUnbanned`. Planned: combined target/issuer filters, all fields, nullable actors, and changed or deleted account emails. |
| US-0007-AC-10 | [History query and order](#history-query-and-order) | Present: `QueryAsync_PaginationRespectsPageAndPageSize`. Planned: both allowed sort fields, both directions, equal keys, null ends, and page bounds. Shared helper checks belong to SDD 0009. |
| US-0007-AC-11 | [Access invalidation and login feedback](#access-invalidation-and-login-feedback) | Present in [AuthServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs): `LoginAsync_WhenPermanentlyBanned_ThrowsWithReason`; `LoginAsync_WhenTemporarilyBanned_ThrowsWithReasonAndBannedUntil`; `LoginAsync_WhenLockedOutWithWrongPassword_ThrowsInvalidUsernameOrPassword`. Planned: real Identity sign-in and response checks. |

[BansControllerTests.cs](../../tests/Unrolld.Api.Tests/Controllers/BansControllerTests.cs) contains these direct-action tests:

- `Ban_OnSuccess_ReturnsNoContent_PassesRequestToService`.
- `Unban_OnSuccess_ReturnsNoContent_PassesRequestToService`.
- `Query_PassesRequestThrough_ReturnsEnvelopeFromService`.

Service tests use EF InMemory, substitute `UserManager`, and ignore transaction warnings.
They do not prove PostgreSQL transactions, foreign-key actions, index behavior, or real Identity access changes.
The natural-expiry login test substitutes a successful sign-in result. It does not exercise Identity's expiry calculation.
Controller tests do not execute authorization, body validation, or JWT events.
No fresh execution results support this Draft.

## Open questions and risks

- Product review must decide future moderation, disclosure, and history-retention policy.
- Each ban and lift uses a transaction. The service does not explicitly lock the target or serialize requests.
- The filtered index on `UserId` is not unique. Replacement and lifting select only the latest active row, so duplicate active rows can remain.
- With duplicates, lifting can clear Identity lockout while another active ban row remains.
- Ban, lift, deletion, and role changes can overlap after target and rank checks.
- Refresh issuance can overlap token revocation. The refresh method lacks an independent account-state gate.
- Ban status and Identity lockout can diverge after overlapping operations or separate password-lockout changes.
- The service can target deleted accounts. A lift does not restore their password, roles, or deletion status.
- Current account emails change history presentation. They do not provide immutable actor attribution.
- Nullable end-time order and UTC handling need relational-provider checks.
- An expiry boundary can separate active filtering from `IsActive` response mapping.
- Correct-password ban feedback creates a password-correctness distinction during lockout.
- Real Identity, rollback-on-failure, JWT rejection, and concurrent-request behavior remain verification gaps.

## Implementation sequence

This dependency order records existing components. It does not authorize application changes or test execution.

1. Define `UserBan` and its relationships, limits, and lookup indexes.
2. Share the active-ban predicate between directory, moderation, and login queries.
3. Apply the Moderator endpoint policy and strict lower-rank service check.
4. Implement transactional replacement, lockout, stamp rotation, and refresh-token revocation.
5. Implement transactional lifting and retain natural-expiry history.
6. Map current related emails into history responses.
7. Expose history filters and feature sorts through shared paging.
8. Review Identity and relational verification gaps before later changes.