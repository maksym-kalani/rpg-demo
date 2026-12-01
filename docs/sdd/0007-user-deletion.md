# User deletion — SDD 0007

- Feature: `user-deletion`
- Status: Draft
- PRD: [User deletion PRD](../prd/0006-user-deletion.md)
- PRD source revision: Draft Git blob `dca1a85ab89e6dd72501f38757f1bd0f718236f9`; not an approved revision.
- Codebase inspected at: `03f795d61eb6c68a8670176feecc1b9cdcc12426`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md); [API infrastructure](0010-api-infrastructure.md); [User discovery](0006-user-discovery.md); [User moderation](0008-user-moderation.md).

## Context and constraints

This retrospective Draft describes administrative deletion. The linked PRD remains Draft and has no recorded product approval.
It records limited account scrubbing and access disabling. It does not establish GDPR compliance or total erasure.
It does not promise immediate rejection of every issued access token.

[API infrastructure](0010-api-infrastructure.md) owns common authentication, Identity wiring, and error handling.
[User discovery](0006-user-discovery.md) records current email and deleted-account exposure.
This review used source and test definitions.
Unit tests passed. Complete HTTP and PostgreSQL behavior remains unverified.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Describe the existing retained-row deletion. | Linked records survive, but identifiers and history remain linkable. | User-confirmed retrospective scope; `UsersService.DeleteAsync`, linked below. |
| Keep the current Admin gate and self-delete refusal visible. | The service has no lower-rank target rule for deletion. Another Admin remains a permitted target. | `UsersController.Delete`; `UsersService.DeleteAsync`. |
| Record identifier-based replacement values exactly. | Stable values avoid retaining the original username and email in these fields. They do not provide unlinkable anonymity. | `UsersService.DeleteAsync`. |
| Keep future retention and access guarantees open. | Current code does not prove legal erasure or immediate invalidation of every session. | User-confirmed limits for this Draft. |

## Components and data

### Deletion flow

[UsersService.cs](../../src/Unrolld.Business/Services/UsersService.cs), `DeleteAsync`, performs the deletion.
[AuthContextExtensions.cs](../../src/Unrolld.Business/Helpers/AuthContextExtensions.cs), `GetUserIdOrThrow`, supplies the actor identifier.

The method checks the actor and target before it starts the transaction.

1. Resolve the acting account identifier.
2. Reject a target identifier that equals the acting identifier.
3. Find the target with `UserManager.FindByIdAsync`.
4. Reject a missing target or a target with `DeletedAt` already set.
5. Begin an `AppDbContext` transaction.
6. Remove all role assignments, when any exist.
7. Remove the password through `RemovePasswordAsync`.
8. Set username to `deleted-user-{user.Id}` through `SetUserNameAsync`.
9. Set email to `deleted-{user.Id}@deleted.invalid` through `SetEmailAsync`.
10. Enable lockout through `SetLockoutEnabledAsync`.
11. Set the lockout end to `DateTimeOffset.MaxValue`.
12. Clear `PhoneNumber`, `PhoneNumberConfirmed`, and `TwoFactorEnabled`.
13. Set `DeletedAt` to the current UTC time.
14. Save the user through `UpdateAsync`.
15. Revoke active refresh tokens through `RefreshTokenOps.RevokeAllActiveAsync`.
16. Commit the transaction.

`EnsureSucceededAsync` checks each Identity result. A failed result produces `BusinessValidationException` with the Identity error descriptions.
The transaction groups writes through the configured EF Identity store and shared context.
The tests do not establish actual rollback behavior.

### Changed and retained data

[AppUser.cs](../../src/Unrolld.Data/Entities/AppUser.cs) derives from `IdentityUser`.
`IsDeleted` reads `DeletedAt` presence; it is not an independent deletion command.

| Data | Current deletion effect |
|---|---|
| `Id`, `CreatedAt` | Retain their existing values. |
| `UserName`, `Email` | Replace them with the identifier-based values above. `UserManager` controls related store updates. |
| Password | Call `RemovePasswordAsync`; no replacement password. |
| Roles | Remove all current role assignments. |
| `PhoneNumber` | Set to null. |
| `PhoneNumberConfirmed`, `TwoFactorEnabled` | Set to false. |
| `LockoutEnabled`, `LockoutEnd` | Enable lockout and use `DateTimeOffset.MaxValue`. |
| `DeletedAt` | Set the current UTC timestamp. |
| Active refresh tokens | Mark as revoked for `SecurityRevocation`. |
| Account row, identifier, and ban rows | Retain them. No hard-delete call occurs. |
| Claims, external login rows, and stored Identity tokens | This method does not remove them. |
| Stored two-factor keys and recovery material | This method does not explicitly remove them. Disabling two-factor authentication is a separate change. |
| Expired or previously revoked refresh tokens | This method does not erase them. |

[AppDbContext.cs](../../src/Unrolld.Data/AppDbContext.cs) retains the Identity claims, login, and token entity types.
The deletion method does not traverse other resources, free-text history, logs, or backups.
Retention of those records does not prove that all personal data has disappeared.

Current ban history resolves emails from related user rows.
[UserBanMapper.cs](../../src/Unrolld.Business/Mappers/UserBanMapper.cs), `ToResponse`, therefore shows replacement emails after account deletion.
Deletion does not close an existing ban or insert a deletion ban.

### Refresh tokens and access limits

[RefreshTokenOps.cs](../../src/Unrolld.Business/Services/RefreshTokenOps.cs), `RevokeAllActiveAsync`, selects tokens for the target account.
Its predicate requires `RevokedAt == null` and `ExpiresAt > DateTime.UtcNow`.
It sets `RevokedAt` and `RevokeReason.SecurityRevocation`, then saves when it found tokens.
It does not delete those rows or revoke tokens that another request creates after the selection.

Deletion does not explicitly call `UpdateSecurityStampAsync`.
[Identity v10.0.6 `RemovePasswordAsync`](https://github.com/dotnet/aspnetcore/blob/v10.0.6/src/Identity/Extensions.Core/src/UserManager.cs#L921-L932) removes the password through [`UpdatePasswordHash`](https://github.com/dotnet/aspnetcore/blob/v10.0.6/src/Identity/Extensions.Core/src/UserManager.cs#L2804-L2821), which changes the security stamp.

[ProblemDetailsJwtBearerEvents.cs](../../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs), `TokenValidated`, checks the account and token security stamp.
It does not independently check `DeletedAt` or Identity lockout.
After deletion commits, the next validation rejects a JWT with the old stamp. It does not stop a request that is already running.
The deletion tests do not verify this behavior with the real store and HTTP pipeline.

[AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs), `RefreshTokenAsync`, checks the stored token state.
It does not independently reject a deleted, locked, or banned user before issuing replacement tokens.
Concurrent token issuance and deletion therefore need separate verification.

## Contracts and access control

### Deletion endpoint

[UsersController.cs](../../src/Unrolld.Api/Controllers/UsersController.cs), `Delete`, exposes `DELETE /api/users/{id}`.
`id` is a string route parameter without a GUID constraint or explicit length annotation.
The action returns 204 after service completion and does not return account details.

The controller requires `RequireUser` and the action adds `RequireAdmin`.
[AuthorizationExtensions.cs](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs), `AddAuthorizationPolicies`, gives `RequireAdmin` only to Admin.
The service does not independently verify an Admin role.

Only self-targeting limits deletion targets in this service. It does not compare actor and target ranks.
Another Admin is a permitted target. There is no last-Admin safeguard.
There is no account-restore action in this controller.

### Failures and transaction limits

| Condition | Current result |
|---|---|
| Successful deletion | 204. |
| Missing actor identifier or invalid authentication | 401. |
| Caller lacks the Admin policy | 403. |
| Self-deletion | 400, `CannotDeleteSelf`. |
| Missing target | 404, `UserNotFound`. |
| Target already has `DeletedAt` | 409, `UserAlreadyDeleted`. |
| Identity operation returns failure | 400 with its error descriptions. |
| Unhandled database or other failure | 500 through common handling. |

[ExceptionHandlingMiddleware.cs](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs), `InvokeAsync`, maps these service exception types.
The actor/target checks occur before the transaction. They do not lock the target against later changes.
No explicit serialization, row lock, or retry coordinates deletion with login, role assignment, ban changes, or token issuance.
Identity concurrency handling can cause a write failure. The current tests do not verify that provider behavior.
Identifier-based replacement values can collide with existing account details. Identity validation can then reject deletion.
The service does not retry with a different replacement identifier.

## Migration and rollout

This documentation change needs no application rollout, data purge, or new migration.
[AddAppUserDeletedAt](../../src/Unrolld.Data/Migrations/20260713173327_AddAppUserDeletedAt.cs), `Up`, adds nullable `DeletedAt` to `AspNetUsers`.
The current deletion method preserves account identifiers and relationships.
It does not trigger hard-delete foreign-key actions.

A future erasure or disclosure change needs separate product review, data review, and compatibility review.
No current schema or test result establishes a complete erasure process.

## Requirements coverage and verification

Each PRD criterion has exactly one row below. “Present” identifies an existing test definition, not a fresh execution result.
Service tests below belong to [UsersServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/UsersServiceTests.cs).

| PRD criterion | Design section | Planned verification |
|---|---|---|
| US-0006-AC-01 | [Deletion endpoint](#deletion-endpoint) | Present: [UsersControllerTests.cs](../../tests/Unrolld.Api.Tests/Controllers/UsersControllerTests.cs), `Delete_IsRestrictedToAdminPolicy`. Planned: HTTP role matrix and deletion of another Admin with real Identity. |
| US-0006-AC-02 | [Deletion flow](#deletion-flow) | Present: `DeleteAsync_SelfDelete_ThrowsBusinessValidationException`. Planned: confirm no store write occurs before self-delete rejection. |
| US-0006-AC-03 | [Failures and transaction limits](#failures-and-transaction-limits) | Present: `DeleteAsync_UnknownUserId_ThrowsNotFoundException`; `DeleteAsync_AlreadyDeleted_ThrowsConflictException`. Planned: verify distinct HTTP statuses through the full pipeline. |
| US-0006-AC-04 | [Changed and retained data](#changed-and-retained-data) | Present: `DeleteAsync_ValidTarget_ScrubsPiiAndSetsDeletedAt`. Planned: assert exact replacement values, phone flags, and persisted deleted status with real Identity. |
| US-0006-AC-05 | [Deletion flow](#deletion-flow), [Refresh tokens and access limits](#refresh-tokens-and-access-limits) | Present: `DeleteAsync_ValidTarget_RemovesRoleAssignments`; `DeleteAsync_ValidTarget_ScrubsPiiAndSetsDeletedAt`. Planned: real password removal, empty roles, two-factor disablement, and password-sign-in rejection. |
| US-0006-AC-06 | [Refresh tokens and access limits](#refresh-tokens-and-access-limits) | Present: `DeleteAsync_ValidTarget_RevokesActiveRefreshTokens`. Planned: assert revoke reason, refresh rejection, real stamp effects, and issuance races. No immediate-JWT guarantee follows from the existing test. |
| US-0006-AC-07 | [Changed and retained data](#changed-and-retained-data) | Source evidence: `DeleteAsync` has no hard-delete or related-resource removal. Planned: relational checks for retained user identifiers, ban rows, claims, login rows, and stored Identity tokens. |

[UsersControllerTests.cs](../../tests/Unrolld.Api.Tests/Controllers/UsersControllerTests.cs) also contains `Delete_PassesIdThrough_ReturnsNoContent`.
That direct action test does not prove authentication or data persistence.

`DeleteAsync_ValidTarget_ScrubsPiiAndSetsDeletedAt` checks the deletion marker, null phone, and selected Identity calls.
It does not assert exact replacement username/email values or real password and security-stamp persistence.
Service tests use EF InMemory, substitute `UserManager`, and ignore transaction warnings.
They cannot prove rollback, PostgreSQL constraints, normalized Identity fields, or authenticated JWT rejection.
The solution unit tests passed. Complete HTTP and PostgreSQL behavior remains unverified.

## Open questions and risks

- Product review must define future disclosure, retention periods, and any complete erasure process.
- Identifier-based replacement preserves linkage. It is not a claim of irreversible anonymity.
- Original personal data can remain in history text, Identity records, issued token contents, logs, and backups.
- Existing directory access permits every recognized role to request deleted accounts.
- The current operation lacks a last-Admin safeguard and a deletion-actor audit field.
- Real Identity stamp changes and JWT rejection remain integration-test gaps.
- Overlapping login, refresh, role, ban, and deletion requests can affect access or retained state.
- A ban or lift action can still target a deleted account. Neither action restores the removed password or deletion status.
- Restoration, self-service deletion, and legal compliance remain outside the implemented operation.

## Implementation sequence

This dependency order records the existing design. It does not authorize application changes or test execution.

1. Keep the nullable account deletion marker and existing relationships.
2. Apply the Admin endpoint policy and self-target check.
3. Find the target and reject missing or previously deleted accounts.
4. Group Identity changes and refresh-token revocation in the shared-context transaction.
5. Set the deletion marker and commit all completed writes.
6. Review real Identity, rollback, retention, and access checks before later changes.