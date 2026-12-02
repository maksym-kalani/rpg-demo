# Kanban

This board records implementation status against the revised target, not document approval.
Seven target stories remain partially implemented. Their earlier completion labels described narrower baseline behavior.
Question-free specifications are Approved under REVIEW-01. PRD 0001, SDD 0002, and SDD 0010 remain Draft for deferred SMTP details.
Inherited Approved SDD 0011, StyleCop enforcement, remains unchanged.
Existing unit tests do not prove complete HTTP, PostgreSQL, email, or production behavior.

[Specification review](specification-review.md) records confirmed choices, current evidence, and the pending exact-revision approval.
The alignment section contains 26 pending tasks: 17 implementation, five verification, three operations, and one deferred SMTP task.
No alignment task is complete or started. Implementation must use approved linked contracts; unresolved SMTP details still require TECH-12 refinement.
No alignment task is implemented by this documentation revision.

## Partially implemented

| Story | Product requirements | Technical design | Target gap tasks |
|---|---|---|---|
| Account access and email recovery. | [PRD 0001](prd/0001-account-access.md). | [SDD 0002](sdd/0002-account-access.md). | IMP-01–06, IMP-14–20, IMP-22–23, IMP-26. SMTP remains deferred. |
| Additive role administration. | [PRD 0002](prd/0002-role-administration.md). | [SDD 0003](sdd/0003-role-administration.md). | IMP-01, IMP-07, IMP-09, IMP-14–17, IMP-22–23, IMP-25. |
| Staff manage catalog entries. | [PRD 0003](prd/0003-game-system-management.md). | [SDD 0004](sdd/0004-game-system-management.md). | IMP-13–16, IMP-22, IMP-24–26. Reads remain available to all recognized roles. |
| Signed-in catalog discovery. | [PRD 0004](prd/0004-game-system-discovery.md). | [SDD 0005](sdd/0005-game-system-discovery.md). | IMP-14–16, IMP-22, IMP-24–26. Existing query behavior remains subject to shared target checks. |
| Ordinary and staff account discovery. | [PRD 0005](prd/0005-user-discovery.md). | [SDD 0006](sdd/0006-user-discovery.md). | IMP-08–10, IMP-12, IMP-14–16, IMP-22, IMP-24–26. |
| Administrative and self-service account deletion. | [PRD 0006](prd/0006-user-deletion.md). | [SDD 0007](sdd/0007-user-deletion.md). | IMP-01, IMP-03, IMP-09–10, IMP-14–16, IMP-19, IMP-22–23, IMP-25–26. |
| Moderation actions and history. | [PRD 0007](prd/0007-user-moderation.md). | [SDD 0008](sdd/0008-user-moderation.md). | IMP-01, IMP-03, IMP-09–12, IMP-14–16, IMP-19, IMP-22–26. |

## Technical foundations

| Topic | Technical design | Status |
|---|---|---|
| Project standards and coordinated account writes. | [SDD 0001](sdd/0001-project-standards.md). | Existing conventions; target alignment remains pending. |
| Shared lists and provider semantics. | [SDD 0009](sdd/0009-shared-list-queries.md). | Existing helper; validation, shared time, and provider checks remain pending. |
| API errors, logging, authentication, and deployment prerequisites. | [SDD 0010](sdd/0010-api-infrastructure.md). | Existing components do not yet satisfy all revised contracts. |
| C# code style checks. | [SDD 0011](sdd/0011-stylecop-enforcement.md). | Implemented upstream. Selected rules cover handwritten application and test code, not generated files. |

## Target alignment tasks

Dependencies name prerequisite work, not completed work. Acceptance checks below are future requirements, not executed results.
Operational tasks require separate authorization before production access or changes.
The existing limiter and stamp validator must be retained and completed, not recreated as absent features.

### IMP-01 — Coordinate every conflicting account write with EF Core state and bounded retries

- Status: Not started.
- Type: implementation.
- Source: [0001](sdd/0001-project-standards.md); [0002](sdd/0002-account-access.md); [0003](sdd/0003-role-administration.md); [0007](sdd/0007-user-deletion.md); [0008](sdd/0008-user-moderation.md).
- Decisions: `DEC-03a`, `DEC-30`, `DEC-33`, `DEC-34`, `DEC-38`, `DEC-42`, `DEC-53`, `TECH-04`, `TECH-15`, `MOD-03`, `USER-04`.
- Depends on: None.

**Required work:**

- [ ] Define one EF Core optimistic concurrency protocol for every conflicting account write. Use bounded retries and a safe terminal conflict.
- [ ] Include login issuance, refresh, logout, replay, password changes, and resets. Include failed-password counters, lockout, bans, lifts, expiry effects, roles, and deletion.
- [ ] Re-read account restrictions, actor authority, target state, and credential state inside each retried operation.
- [ ] Use shared persisted EF coordination for changes that can affect the last working Admin across different accounts.
- [ ] Commit related writes together. Do not use handwritten SQL, sid, logical sessions, an external cache, or a handwritten lock exception.
- [ ] Persist intended failed-password and lockout transitions before failure responses. Do not discard them through exception-triggered rollback.

**Acceptance:**

- [ ] Maintain an explicit participation matrix for all account and credential write paths, including Identity-managed writes.
- [ ] Real PostgreSQL races have a valid serial outcome or a defined conflict after a bounded retry count.
- [ ] Concurrent self-deletions of the remaining working Admins cannot remove all working administrative access.
- [ ] Login failures, restrictions, role changes, and deletion cannot bypass the shared Admin guard or independent account restrictions.
- [ ] Retry failures do not duplicate credentials, memberships, moderation records, or durable audits.

**Current evidence:** [AppDbContextModelSnapshot.cs](../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs); [AuthService.cs](../src/Unrolld.Business/Services/AuthService.cs); [BansService.cs](../src/Unrolld.Business/Services/BansService.cs); [UsersService.cs](../src/Unrolld.Business/Services/UsersService.cs).

### IMP-02 — Commit registration and default membership atomically with normalized-email uniqueness

- Status: Not started.
- Type: implementation.
- Source: [0001](sdd/0001-project-standards.md); [0002](sdd/0002-account-access.md); [0001](prd/0001-account-access.md).
- Decisions: `DEC-07`, `DEC-11`, `DEC-53`, `AUTH-01`, `AUTH-05`, `TECH-15`.
- Depends on: `IMP-01`, `IMP-19`

**Required work:**

- [ ] Wrap account creation, checked User membership assignment, and credential persistence in one business transaction.
- [ ] Enforce uniqueness on the real Identity-normalized email in PostgreSQL. Map expected unique conflicts to the distinct email or username contract.
- [ ] Assess existing duplicate normalized emails before adding the constraint. Use new migrations; do not rewrite applied migrations.
- [ ] Keep registration without separate email confirmation.

**Acceptance:**

- [ ] A forced membership or token-persistence failure leaves no partial account, role, or credential records.
- [ ] Concurrent registrations with the same normalized email produce exactly one account and one explicit duplicate-email result.
- [ ] Concurrent duplicate usernames produce the distinct username conflict, without database details.
- [ ] Successful registration persists User membership before it returns usable access and refresh credentials.

**Current evidence:** [AuthService.cs](../src/Unrolld.Business/Services/AuthService.cs); [ServiceCollectionExtensions.cs](../src/Unrolld.Data/ServiceCollectionExtensions.cs); [AppDbContextModelSnapshot.cs](../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs).

### IMP-03 — Complete stamp-based logout, replay termination, and atomic refresh rotation

- Status: Not started.
- Type: implementation.
- Source: [0002](sdd/0002-account-access.md); [0010](sdd/0010-api-infrastructure.md); [0008](sdd/0008-user-moderation.md); [0007](sdd/0007-user-deletion.md); [0001](prd/0001-account-access.md).
- Decisions: `DEC-03`, `DEC-03a`, `DEC-05`, `DEC-10`, `DEC-13`, `DEC-14`, `DEC-33`, `DEC-38`, `DEC-39`, `DEC-41`, `DEC-53`, `AUTH-07`, `AUTH-08`, `TECH-01`, `TECH-02`, `TECH-03`, `TECH-04`, `TECH-15`.
- Depends on: `IMP-01`

**Required work:**

- [ ] Keep POST api/auth/revoke. Select the account from authenticated identity and require no refresh-token body.
- [ ] Atomically change the security stamp and revoke all active refresh credentials for logout and eligible rotated-token replay.
- [ ] Detect rotated-token replay only before that token's original expiry. Commit termination before returning its authentication failure.
- [ ] Re-check current account restrictions during login and renewal. Concurrent issuance must not restore access after termination.
- [ ] Make refresh single-use under the account concurrency protocol. Preserve hashed storage, 15-minute access, seven-day sliding refresh, and no absolute session age.
- [ ] Use bounded cleanup after rotation. Cleanup failure must not withhold an already committed successful token response.

**Acceptance:**

- [ ] After logout or replay termination completes, old JWTs and active refresh credentials fail on all devices. In-flight requests are not cancelled.
- [ ] A replay at or after original expiry cannot terminate later sessions. Retained expired history does not extend this window.
- [ ] An explicitly revoked non-rotated token fails without an unintended replay side effect.
- [ ] Concurrent refresh/refresh and refresh/termination tests cannot return access usable after the committed cutoff.
- [ ] A cleanup fault returns the committed rotation response and leaves cleanup retryable without secret logs.

**Current evidence:** [AuthService.cs](../src/Unrolld.Business/Services/AuthService.cs); [AuthController.cs](../src/Unrolld.Api/Controllers/AuthController.cs); [ProblemDetailsJwtBearerEvents.cs](../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs).

### IMP-04 — Remove all credential-count limits and count-based eviction

- Status: Not started.
- Type: implementation.
- Source: [0002](sdd/0002-account-access.md); [0010](sdd/0010-api-infrastructure.md); [0001](prd/0001-account-access.md).
- Decisions: `DEC-05`, `DEC-15`, `DEC-40`, `AUTH-09`, `TECH-09`.
- Depends on: `IMP-03`

**Required work:**

- [ ] Remove MaxActiveSessionsPerUser from options, settings, configuration examples, and count-based issuance logic.
- [ ] Remove cap and eviction assumptions from application tests. Keep request rate limits and credential expiry.

**Acceptance:**

- [ ] Six or more concurrent valid logins issue usable credentials without rejecting or evicting another credential because of count.
- [ ] Refresh rotation does not count or evict unrelated active credentials.
- [ ] Source and settings contain no active-session count setting or count-limit enforcement.

**Current evidence:** [JwtSettings.cs](../src/Unrolld.Business/Configuration/JwtSettings.cs); [AuthService.cs](../src/Unrolld.Business/Services/AuthService.cs); [appsettings.json](../src/Unrolld.Api/appsettings.json).

### IMP-05 — Apply password and recovery policy with atomic account-wide termination

- Status: Not started.
- Type: implementation.
- Source: [0002](sdd/0002-account-access.md); [0008](sdd/0008-user-moderation.md); [0007](sdd/0007-user-deletion.md); [0001](prd/0001-account-access.md).
- Decisions: `DEC-04`, `DEC-05a`, `DEC-06`, `DEC-07`, `DEC-08`, `DEC-09`, `DEC-10`, `DEC-12`, `AUTH-01`, `AUTH-02`, `AUTH-03`, `AUTH-04`, `AUTH-06`, `TECH-15`, `FACT-10`.
- Depends on: `IMP-01`, `IMP-03`, `IMP-14`

**Required work:**

- [ ] Reject recovery request and completion for banned or deleted accounts without exposing account eligibility in the public response.
- [ ] Clear only failed-password lockout and its counter after a successful reset. Preserve bans and deletion restrictions.
- [ ] Commit password change/reset, required security-stamp effects, lockout updates, and refresh revocation atomically.
- [ ] End every session after change/reset, including the current session. Require a new login.
- [ ] Keep the confirmed password composition, 8-128 character policy, one-hour reset expiry, and no separate email confirmation.
- [ ] Keep synchronous notification and safe failure boundaries. Do not select deferred SMTP or token-handoff details.

**Acceptance:**

- [ ] Reset of a merely failed-password-locked account succeeds with a valid token, clears the counter, and does not bypass a concurrent ban/deletion.
- [ ] Banned/deleted accounts cannot request or complete a usable recovery operation.
- [ ] A revocation or lockout-write fault rolls back the password and all related writes.
- [ ] Old JWTs and refresh credentials fail after a successful change/reset. Used reset tokens cannot succeed again with real Identity.
- [ ] Unknown, ineligible, and delivery-failure paths obey the approved safe disclosure contract; unresolved SMTP details remain blocked.

**Current evidence:** [AuthService.cs](../src/Unrolld.Business/Services/AuthService.cs); [ServiceCollectionExtensions.cs](../src/Unrolld.Data/ServiceCollectionExtensions.cs).

### IMP-06 — Complete deferred SMTP and external reset-page design, then implement the adapter

- Status: Deferred: TECH-12; final recovery-design approval required.
- Type: deferred.
- Source: [0002](sdd/0002-account-access.md); [0010](sdd/0010-api-infrastructure.md); [0001](prd/0001-account-access.md).
- Decisions: `DEC-04`, `DEC-12`, `DEC-50`, `DEC-54`, `AUTH-06`, `TECH-12`, `TECH-16`.
- Depends on: `IMP-05`, `IMP-16`, `IMP-18`

**Required work:**

- [ ] Wait for an explicit resumption of TECH-12. Record approved sender, SMTP transport, trusted external HTTPS origin, and safe client token handoff.
- [ ] Keep INotificationService. Add the approved configurable SMTP adapter only after refinement and final approval.
- [ ] Keep delivery synchronous and normalize failures without disclosing account existence.
- [ ] Never build the reset origin from arbitrary request Host. Do not assume the unapproved URL-fragment proposal.
- [ ] Do not add UI, an asynchronous delivery queue, or a new email-provider architecture.

**Acceptance:**

- [ ] The identified TECH-12 refinement is approved before adapter implementation starts.
- [ ] Adapter tests use controlled transport doubles or an isolated test SMTP endpoint, not real recipient delivery.
- [ ] Configuration and message construction use the approved trusted HTTPS page and sender.
- [ ] Success/failure, cancellation, and transport faults preserve the public privacy contract and expose no tokens or SMTP credentials in logs.

**Current evidence:** [INotificationService.cs](../src/Unrolld.Business/Interfaces/INotificationService.cs); [ConsoleNotificationService.cs](../src/Unrolld.Business/Services/ConsoleNotificationService.cs); [ServiceCollectionExtensions.cs](../src/Unrolld.Business/ServiceCollectionExtensions.cs).

### IMP-07 — Check role actors and persist durable additive-role audit records

- Status: Not started.
- Type: implementation.
- Source: [0003](sdd/0003-role-administration.md); [0002](sdd/0002-account-access.md); [0007](sdd/0007-user-deletion.md); [0002](prd/0002-role-administration.md).
- Decisions: `DEC-16`, `DEC-17`, `DEC-18`, `DEC-19`, `DEC-20`, `DEC-21`, `DEC-53`, `ROLE-01`, `ROLE-02`, `ROLE-03`, `ROLE-04`, `ROLE-05`, `ROLE-06`, `FACT-07`, `TECH-04`, `TECH-15`.
- Depends on: `IMP-01`, `IMP-09`

**Required work:**

- [ ] Pass or resolve trusted authenticated actor identity at the business boundary. Enforce Admin authority for every caller.
- [ ] Reject all self-assignment and assignment to deleted accounts. Retain exact Admin, Moderator, and User names.
- [ ] Persist actor ID, target account ID, added role, and change time in a durable audit with the membership change.
- [ ] Define protected audit access and deletion-compatible attribution. Keep unresolved retention periods explicit.
- [ ] Keep assignment additive. Do not revoke old JWTs only to refresh added claims, add role removal, or send user notices.

**Acceptance:**

- [ ] Non-Admin callers, self-assignment, deleted targets, invalid casing/spaces, and duplicate membership have defined safe failures.
- [ ] A membership or audit persistence fault leaves neither partial membership nor partial successful audit.
- [ ] Existing JWT claims remain unchanged; login and refresh include the added persisted role.
- [ ] Concurrent same-role assignment has one membership and a defined duplicate/conflict outcome without duplicate success audits.
- [ ] Deleted audit participants cannot be linked to former identities. Audit reads are restricted as the approved design requires.

**Current evidence:** [AuthService.cs](../src/Unrolld.Business/Services/AuthService.cs); [AdminController.cs](../src/Unrolld.Api/Controllers/AdminController.cs); [AppDbContext.cs](../src/Unrolld.Data/AppDbContext.cs).

### IMP-08 — Separate ordinary and staff account-directory contracts

- Status: Not started.
- Type: implementation.
- Source: [0006](sdd/0006-user-discovery.md); [0009](sdd/0009-shared-list-queries.md); [0007](sdd/0007-user-deletion.md); [0005](prd/0005-user-discovery.md).
- Decisions: `DEC-02`, `DEC-02a`, `DEC-31`, `DEC-43`, `DEC-45`, `DEC-46`, `USER-05`, `TECH-05`, `TECH-07`, `TECH-08`.
- Depends on: `IMP-14`, `IMP-15`

**Required work:**

- [ ] Provide separate typed ordinary and Moderator/Admin requests and responses with explicit authorized boundaries.
- [ ] Limit ordinary results to account ID, username, and creation time. Search usernames only and sort on visible fields.
- [ ] Return HTTP 403 for ordinary attempts to use protected filters or sorts. Do not silently ignore them or let them affect totals.
- [ ] Restrict email search, service filters, statuses, roles, and deleted-account discovery to staff.
- [ ] Keep authenticated recognized-role access. Do not add public profiles, anonymous access, avatars, or user lookup by ID.

**Acceptance:**

- [ ] Ordinary JSON contains exactly the three approved account fields and excludes deleted accounts.
- [ ] Every protected query input, including false-valued status filters and protected sort names, fails with 403 before result evaluation.
- [ ] Email-only matches do not affect ordinary items or totals. Staff contracts retain permitted search and filters.
- [ ] All recognized roles receive only their authorized contract through complete HTTP tests.

**Current evidence:** [UsersController.cs](../src/Unrolld.Api/Controllers/UsersController.cs); [UsersService.cs](../src/Unrolld.Business/Services/UsersService.cs); [UserMapper.cs](../src/Unrolld.Business/Mappers/UserMapper.cs).

### IMP-09 — Inventory deletion PII, identity references, preserved resources, and retention boundaries

- Status: Not started.
- Type: operations.
- Source: [0007](sdd/0007-user-deletion.md); [0006](sdd/0006-user-discovery.md); [0008](sdd/0008-user-moderation.md); [0003](sdd/0003-role-administration.md); [0006](prd/0006-user-deletion.md).
- Decisions: `DEC-21`, `DEC-27`, `DEC-28`, `USER-01`, `USER-02`, `ROLE-06`, `FACT-05`, `FACT-06`.
- Depends on: None.

**Required work:**

- [ ] Produce a complete inventory of live account PII, normalized values, credentials, Identity claims/logins/tokens, membership, and target/actor references.
- [ ] Map every created or associated resource and administrative audit to an approved cleanup or non-identifying attribution rule.
- [ ] Include future reviews as a preservation obligation, not an instruction to implement the ratings backlog.
- [ ] Keep resource content unchanged, even when it contains user-entered PII. Separate logs, backups, old issued-token copies, and external copies.
- [ ] Record that no log, backup, history, or audit retention period was selected. Obtain separate decisions before imposing a retention period.
- [ ] Specify non-resolvable deleted-user attribution and avoid deterministic replacements that reveal former identifiers.

**Acceptance:**

- [ ] The inventory accounts for every mapped Identity table and every current account FK or serialized account reference.
- [ ] Each inventoried field/reference has a removal, replacement, preservation, or separately deferred disposition.
- [ ] Review and resource content remain explicitly excluded from PII inspection or rewriting.
- [ ] No invented retention period or claim of full anonymity/legal compliance appears in the deletion contract.

**Current evidence:** [AppDbContext.cs](../src/Unrolld.Data/AppDbContext.cs); [UserBan.cs](../src/Unrolld.Data/Entities/UserBan.cs); [UsersService.cs](../src/Unrolld.Business/Services/UsersService.cs).

### IMP-10 — Implement safe self-service deletion and complete live identity cleanup

- Status: Not started.
- Type: implementation.
- Source: [0007](sdd/0007-user-deletion.md); [0006](sdd/0006-user-discovery.md); [0008](sdd/0008-user-moderation.md); [0003](sdd/0003-role-administration.md); [0006](prd/0006-user-deletion.md).
- Decisions: `DEC-27`, `DEC-28`, `DEC-29`, `DEC-30`, `DEC-33`, `DEC-53`, `USER-01`, `USER-02`, `USER-03`, `USER-04`, `MOD-02`, `FACT-05`, `TECH-04`, `TECH-15`.
- Depends on: `IMP-01`, `IMP-03`, `IMP-09`, `IMP-19`

**Required work:**

- [ ] Add the approved authenticated self-service contract for every recognized role. Derive the target from trusted actor identity.
- [ ] Allow administrative deletion of User/Moderator targets, but reject another account with any Admin membership.
- [ ] Apply the completed live-data inventory atomically. Remove PII, credentials, and references to former identity without deleting associated resources.
- [ ] Use deleted user attribution without a resolvable former-identity link in directory, history, and administrative audit projections.
- [ ] Prevent replacement-name collisions. Do not use former account IDs in publicly resolvable replacement details.
- [ ] Apply stamp/refresh cutoff and shared last-working-Admin coordination. No restoration is added.

**Acceptance:**

- [ ] Each recognized role can delete only its own account through the self-service boundary; forged target input cannot select another account.
- [ ] Admin deletion of another Admin fails even if that target also has lower roles.
- [ ] Concurrent remaining-Admin self-deletions preserve working administrative access.
- [ ] PII and identity-reference inventory checks pass while all resource rows and content remain unchanged.
- [ ] Fault injection rolls back all scrub, credential, role, and reference writes. New authentication and renewal fail after commit.
- [ ] Deleted history/audit participants use deleted user without the former account ID, email, or resolvable link.

**Current evidence:** [UsersService.cs](../src/Unrolld.Business/Services/UsersService.cs); [UsersController.cs](../src/Unrolld.Api/Controllers/UsersController.cs); [UserBanConfiguration.cs](../src/Unrolld.Data/Configurations/UserBanConfiguration.cs).

### IMP-11 — Enforce independent moderation restrictions and one active ban

- Status: Not started.
- Type: implementation.
- Source: [0008](sdd/0008-user-moderation.md); [0002](sdd/0002-account-access.md); [0007](sdd/0007-user-deletion.md); [0007](prd/0007-user-moderation.md).
- Decisions: `DEC-32`, `DEC-33`, `DEC-34`, `DEC-36`, `DEC-37`, `MOD-01`, `MOD-02`, `MOD-03`, `MOD-05`, `MOD-06`, `TECH-04`, `FACT-06`.
- Depends on: `IMP-01`, `IMP-03`, `IMP-19`

**Required work:**

- [ ] Reject ban and lift for deleted accounts. Preserve the existing lower-rank action hierarchy.
- [ ] Keep moderation bans, failed-password lockout, and deletion independent when changing Identity lockout state.
- [ ] Order ban/lift/replacement and related account changes under the common concurrency protocol. Permit at most one active moderation ban.
- [ ] Keep expiry history and require fresh usable credentials after ban expiry/lift. Never restore previously revoked sessions.
- [ ] Keep correct-password-only ban reason/end feedback and generic wrong-password failure. Retain the existing auth limiter.
- [ ] Do not add appeals, conduct workflows, or wider policy features.

**Acceptance:**

- [ ] Sequential ban and lift on deleted targets fail without changing deletion restrictions.
- [ ] Concurrent ban/ban, ban/lift, role/ban, deletion/ban, and failed-password-lockout changes preserve defined serial outcomes.
- [ ] At most one active ban exists after each operation, including legacy-state assessment and expired-but-not-lifted history.
- [ ] After ban/deletion commit, subsequent login, renewal, and authenticated requests fail while restricted.
- [ ] Expired/lifted bans preserve history and do not make old refresh credentials or JWTs usable.

**Current evidence:** [BansService.cs](../src/Unrolld.Business/Services/BansService.cs); [UserBanConfiguration.cs](../src/Unrolld.Data/Configurations/UserBanConfiguration.cs); [AuthService.cs](../src/Unrolld.Business/Services/AuthService.cs).

### IMP-12 — Return stable moderation attribution and one ban-evaluation time

- Status: Not started.
- Type: implementation.
- Source: [0008](sdd/0008-user-moderation.md); [0006](sdd/0006-user-discovery.md); [0007](sdd/0007-user-deletion.md); [0009](sdd/0009-shared-list-queries.md); [0007](prd/0007-user-moderation.md).
- Decisions: `DEC-27`, `DEC-28`, `DEC-35`, `DEC-37`, `DEC-46`, `MOD-04`, `MOD-06`, `TECH-08`, `FACT-06`.
- Depends on: `IMP-09`, `IMP-10`, `IMP-11`

**Required work:**

- [ ] Return stable actor IDs and current display details for non-deleted actors, without old-email snapshots.
- [ ] Apply deleted user attribution to deleted targets and actors without former-identity links.
- [ ] Keep Moderator/Admin history reads across target ranks, separate from lower-rank action permissions.
- [ ] Capture one ban-evaluation instant per response and pass it through filtering and mapping.
- [ ] Keep history text and all resource content unchanged under the deletion content exclusion.

**Acceptance:**

- [ ] A near-expiry response cannot claim an item is inactive when ActiveOnly included it under a different clock read.
- [ ] Current details change with a live actor account, while stable IDs remain the same and no historical email snapshot is stored.
- [ ] Deleted participant responses expose neither former identifiers nor resolvable identity links.
- [ ] Both staff roles can read history for all target ranks; ordinary Users cannot read it.

**Current evidence:** [UserBanMapper.cs](../src/Unrolld.Business/Mappers/UserBanMapper.cs); [BansService.cs](../src/Unrolld.Business/Services/BansService.cs); [UserBan.cs](../src/Unrolld.Data/Entities/UserBan.cs); [UsersService.cs](../src/Unrolld.Business/Services/UsersService.cs).

### IMP-13 — Restrict catalog writes to staff and preserve accepted catalog behavior

- Status: Not started.
- Type: implementation.
- Source: [0004](sdd/0004-game-system-management.md); [0005](sdd/0005-game-system-discovery.md); [0003](prd/0003-game-system-management.md); [0004](prd/0004-game-system-discovery.md).
- Decisions: `DEC-22`, `DEC-23`, `DEC-24`, `DEC-25`, `DEC-26`, `DEC-44`, `CAT-01`, `CAT-02`, `CAT-03`, `CAT-04`, `CAT-05`, `CAT-06`, `TECH-06`, `FACT-01`, `FACT-02`.
- Depends on: None.

**Required work:**

- [ ] Require Admin or Moderator for catalog create and edit. Retain recognized-role reads and Admin-only physical deletion in this phase.
- [ ] Keep published systems and editions as a staff content rule. Exclude variants/homebrew without inventing automatic classification.
- [ ] Keep full replacement, duplicate-name acceptance, length-valid non-URL cover references, and accepted later-write overwrites.
- [ ] Do not add ETag/version checks, uniqueness constraints, merge/report workflows, UI, or usage analytics.
- [ ] Keep soft deletion/restore and ratings in their existing backlog entries, with their existing dependency.

**Acceptance:**

- [ ] Complete HTTP authorization tests deny ordinary User create/update while allowing both staff roles.
- [ ] Recognized-role list/detail reads and Admin-only delete retain their accepted authorization results.
- [ ] Valid replacement clears omitted optional details. Duplicate names and length-valid non-URL covers remain accepted.
- [ ] Concurrent writes are not rejected for an invented catalog version. Provider-dependent outcomes remain explicit.
- [ ] Staff-facing acceptance guidance states the published-system/edition content rule without claiming automatic detection.

**Current evidence:** [GameSystemsController.cs](../src/Unrolld.Api/Controllers/GameSystemsController.cs); [GameSystemService.cs](../src/Unrolld.Business/Services/GameSystemService.cs).

### IMP-14 — Validate every applicable input before persistence

- Status: Not started.
- Type: implementation.
- Source: [0001](sdd/0001-project-standards.md); [0002](sdd/0002-account-access.md); [0003](sdd/0003-role-administration.md); [0004](sdd/0004-game-system-management.md); [0005](sdd/0005-game-system-discovery.md); [0006](sdd/0006-user-discovery.md); [0008](sdd/0008-user-moderation.md); [0009](sdd/0009-shared-list-queries.md); [0010](sdd/0010-api-infrastructure.md).
- Decisions: `DEC-06`, `DEC-47`, `TECH-09`, `FACT-03`, `FACT-08`, `FACT-09`.
- Depends on: None.

**Required work:**

- [ ] Inventory every request field and its mapped storage limit. Apply the same pre-persistence contract to create, edit, auth, list, and moderation inputs.
- [ ] Reject undefined enum values, NUL text, and values above mapped limits before any persistence attempt.
- [ ] Align email and normalized Identity-field validation with storage. Enforce the confirmed password bounds without truncation.
- [ ] Cover filter text, sort text, role inputs, reasons, IDs where applicable, and all catalog text fields.
- [ ] Preserve valid substring, casing, spacing, optional-field, and page semantics. Do not add cover-address format validation.

**Acceptance:**

- [ ] Boundary tests cover maximum length, maximum plus one, NUL, undefined numeric enums, malformed enums, required fields, and valid optional nulls.
- [ ] Invalid requests produce safe validation errors without storage writes or provider exceptions.
- [ ] The same password composition and 8-128 policy apply to password setting. Login/current-password inputs never accept truncation.
- [ ] Page defaults remain 1/20 and sizes remain 1-100. Unsupported sorts still fail.
- [ ] Service entry points cannot bypass the documented pre-persistence validation boundary.

**Current evidence:** [PagedRequest.cs](../src/Unrolld.Business/Models/Common/PagedRequest.cs); [UserQueryRequest.cs](../src/Unrolld.Business/Models/Users/UserQueryRequest.cs); [RegisterRequest.cs](../src/Unrolld.Business/Models/Auth/RegisterRequest.cs); [LoginRequest.cs](../src/Unrolld.Business/Models/Auth/LoginRequest.cs); [CreateGameSystemRequest.cs](../src/Unrolld.Business/Models/GameSystem/CreateGameSystemRequest.cs).

### IMP-15 — Use one Problem Details contract for all HTTP error paths

- Status: Not started.
- Type: implementation.
- Source: [0010](sdd/0010-api-infrastructure.md); [0001](sdd/0001-project-standards.md); [0002](sdd/0002-account-access.md); [0009](sdd/0009-shared-list-queries.md).
- Decisions: `DEC-48`, `TECH-10`, `FACT-11`.
- Depends on: None.

**Required work:**

- [ ] Use an explicit shared error response for exceptions, validation/model binding, authentication/challenge, authorization, controller errors, and limiter rejection.
- [ ] Include status and traceId. Use application/problem+json and preserve meaningful HTTP status codes.
- [ ] Cover unmatched routes, unsupported methods/media, malformed JSON, and pipeline-generated errors, not only business exceptions.
- [ ] Map expected provider/concurrency failures safely. Do not expose SQL, stack traces, framework diagnostics, secrets, or arbitrary internal exception messages.

**Acceptance:**

- [ ] Complete HTTP cases cover 400, 401, 403, 404, 405, 409, 415, 429, and safe unexpected 500 responses.
- [ ] Each error has the selected problem content type, matching body/HTTP status, and nonempty traceId.
- [ ] Validation field errors follow the same public envelope without internal exceptions or secret values.
- [ ] Successful results and meaningful status distinctions remain unchanged.

**Current evidence:** [ProblemDetailsHelper.cs](../src/Unrolld.Api/Helpers/ProblemDetailsHelper.cs); [ExceptionHandlingMiddleware.cs](../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs); [RateLimitingExtensions.cs](../src/Unrolld.Api/Helpers/RateLimitingExtensions.cs); [ExceptionHandlingMiddlewareTests.cs](../tests/Unrolld.Api.Tests/Middleware/ExceptionHandlingMiddlewareTests.cs).

### IMP-16 — Make all HTTP logs metadata-only and remove secret logging from every path

- Status: Not started.
- Type: implementation.
- Source: [0010](sdd/0010-api-infrastructure.md); [0002](sdd/0002-account-access.md); [0001](sdd/0001-project-standards.md); [0003](sdd/0003-role-administration.md).
- Decisions: `DEC-04`, `DEC-49`, `TECH-11`, `AUTH-06`, `FACT-08`, `FACT-11`.
- Depends on: None.

**Required work:**

- [ ] Record only HTTP method, safe route template, status, duration, and traceId for every route and outcome.
- [ ] Remove request/response body logging, raw queries, header values, raw path identifiers, and unnecessary response buffering.
- [ ] Remove raw reset-token logging immediately within this work unit, independent of deferred SMTP completion.
- [ ] Inspect application, framework HTTP, Identity, EF, proxy, notification, exception, and any analytics configuration for secret exposure.
- [ ] Keep structured operation metadata and durable administrative audit separate. Never treat audit requirements as permission to log secrets.

**Acceptance:**

- [ ] At every enabled log level, sentinel passwords, current/new passwords, reset/access/refresh tokens, email values, and SMTP credentials do not appear.
- [ ] Success, validation, auth failure, throttling, cancellation, persistence failure, and notifier failure use safe metadata paths.
- [ ] HTTP logs contain route templates rather than raw identifiers. Unmatched paths use a safe fixed fallback.
- [ ] Framework and proxy configuration cannot reintroduce raw queries, bodies, or header values.
- [ ] Removing logging buffers preserves streaming responses and error responses.

**Current evidence:** [RequestLoggingMiddleware.cs](../src/Unrolld.Api/Middleware/RequestLoggingMiddleware.cs); [ConsoleNotificationService.cs](../src/Unrolld.Business/Services/ConsoleNotificationService.cs); [ExceptionHandlingMiddleware.cs](../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs); [appsettings.Development.json](../src/Unrolld.Api/appsettings.Development.json).

### IMP-17 — Close remaining auth cancellation, mapping, and structured-operation standards gaps

- Status: Not started.
- Type: implementation.
- Source: [0001](sdd/0001-project-standards.md); [0002](sdd/0002-account-access.md); [0003](sdd/0003-role-administration.md); [0004](sdd/0004-game-system-management.md); [0010](sdd/0010-api-infrastructure.md).
- Decisions: `FACT-08`, `DEC-49`, `TECH-11`, `TECH-15`.
- Depends on: `IMP-16`

**Required work:**

- [ ] Add cancellation parameters through auth/admin controllers, interfaces, service methods, and supported EF/notification operations.
- [ ] Honor cancellation at safe operation boundaries. Do not claim Identity APIs accept cancellation when they do not.
- [ ] Use explicit mappers for auth response construction and other identified entity/DTO mapping gaps.
- [ ] Add structured operation logs without credentials, request payloads, or private values. Follow the metadata and audit separation.
- [ ] Close transaction and storage-validation gaps through their dedicated tasks, without silently approving standards exceptions.

**Acceptance:**

- [ ] Cancellation reaches supported database and transport calls and cannot leave partial committed account operations.
- [ ] Auth response mapper tests cover token fields and expiry without logging secret values.
- [ ] Structured operation logs use placeholders and safe metadata at approved levels.
- [ ] Source review shows no remaining FACT-08 gap without an explicit task or approved resolution.

**Current evidence:** [IAuthService.cs](../src/Unrolld.Business/Interfaces/IAuthService.cs); [AuthController.cs](../src/Unrolld.Api/Controllers/AuthController.cs); [AdminController.cs](../src/Unrolld.Api/Controllers/AdminController.cs); [AuthService.cs](../src/Unrolld.Business/Services/AuthService.cs); [GameSystemService.cs](../src/Unrolld.Business/Services/GameSystemService.cs).

### IMP-18 — Validate credential options and strengthen signing-key provisioning checks

- Status: Not started.
- Type: implementation.
- Source: [0001](sdd/0001-project-standards.md); [0002](sdd/0002-account-access.md); [0010](sdd/0010-api-infrastructure.md).
- Decisions: `DEC-05`, `DEC-47`, `DEC-51`, `TECH-09`, `TECH-13`, `FACT-09`.
- Depends on: `IMP-04`

**Required work:**

- [ ] Validate positive, usable access and refresh lifetimes at startup. Keep the confirmed 15-minute and seven-day defaults.
- [ ] Check signing material against actual cryptographic requirements. Do not treat character count as proof of key strength.
- [ ] Require protected, suitably random signing-key provisioning. Do not claim a length test proves entropy.
- [ ] Retain algorithm, issuer, audience, lifetime, and zero-skew checks. Retain hashed refresh-secret storage.
- [ ] Remove the obsolete count option through IMP-04 rather than adding validation for it.

**Acceptance:**

- [ ] Zero, negative, missing, or unusable credential lifetimes fail before the server accepts requests.
- [ ] Byte-boundary, multibyte, missing-key, development-marker, and approved provisioned-key cases have startup tests.
- [ ] Startup errors contain no signing key or configuration secret values.
- [ ] Refresh-token rows hold hashes only, and issued credentials retain their confirmed lifetimes.

**Current evidence:** [AuthenticationExtensions.cs](../src/Unrolld.Api/Helpers/AuthenticationExtensions.cs); [JwtSettings.cs](../src/Unrolld.Business/Configuration/JwtSettings.cs); [ServiceCollectionExtensions.cs](../src/Unrolld.Business/ServiceCollectionExtensions.cs); [AuthService.cs](../src/Unrolld.Business/Services/AuthService.cs).

### IMP-19 — Assess schema and credential compatibility under retained startup migrations

- Status: Not started.
- Type: operations.
- Source: [0002](sdd/0002-account-access.md); [0007](sdd/0007-user-deletion.md); [0008](sdd/0008-user-moderation.md); [0010](sdd/0010-api-infrastructure.md); [0001](sdd/0001-project-standards.md).
- Decisions: `DEC-06`, `DEC-41`, `DEC-42`, `DEC-52`, `DEC-53`, `TECH-03`, `TECH-04`, `TECH-14`, `TECH-15`, `FACT-05`, `FACT-11`.
- Depends on: None.

**Required work:**

- [ ] Assess deployment compatibility for normalized-email uniqueness, account coordination, deletion references, audit records, and moderation-state changes.
- [ ] Define safe handling of existing normalized-email duplicates and conflicting active-ban rows before new schema constraints are applied.
- [ ] Assess potentially incompatible existing passwords without truncation or an unapproved password-policy exception.
- [ ] Use additive migrations where required and retain startup application. Do not add a separate deployment migration step.
- [ ] Do not force sign-in only for a rejected sid migration. Assess any other credential incompatibility on its own evidence.
- [ ] Perform no production inspection or data changes without separate authorization.

**Acceptance:**

- [ ] Fresh and representative upgraded database cases have an explicit compatibility plan and future migration tests.
- [ ] Existing duplicate data is not silently deleted or merged. Any required resolution is approved before rollout.
- [ ] The plan preserves the privileged seed migration and retained resource content.
- [ ] Operational notes separate required manual work from automatic startup migration and make no claim of completed production changes.

**Current evidence:** [Program.cs](../src/Unrolld.Api/Program.cs); [WebApplicationExtensions.cs](../src/Unrolld.Api/Helpers/WebApplicationExtensions.cs); [AppDbContextModelSnapshot.cs](../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs); [RegisterRequest.cs](../src/Unrolld.Business/Models/Auth/RegisterRequest.cs).

### IMP-20 — Configure one-instance HTTPS, trusted proxies, and persistent protected keys

- Status: Not started.
- Type: implementation.
- Source: [0010](sdd/0010-api-infrastructure.md); [0002](sdd/0002-account-access.md); [0001](sdd/0001-project-standards.md).
- Decisions: `DEC-36`, `DEC-51`, `TECH-13`, `MOD-05`, `FACT-09`, `FACT-11`.
- Depends on: `IMP-18`, `IMP-16`

**Required work:**

- [ ] Define and configure the approved single-API-instance deployment model.
- [ ] Configure HTTPS handling and trusted proxies before client-IP rate partitioning. Do not trust arbitrary forwarded headers.
- [ ] Persist DataProtection keys across restarts with protected storage and consistent application identity.
- [ ] Protect JWT signing material and retain stable key configuration across the required restart checks.
- [ ] Keep the existing ten-per-minute per-IP fixed-window limiter and zero queue. Do not add distributed rate-limit infrastructure.

**Acceptance:**

- [ ] The documented and tested topology has exactly one API instance and an explicit trusted proxy allowlist.
- [ ] Trusted forwarding yields the correct client-IP partition. Untrusted spoofed forwarded addresses cannot evade limits.
- [ ] A reset token remains verifiable after a process restart using the same protected DataProtection key store.
- [ ] HTTPS origin handling is correct through the trusted proxy. Key files and signing material are not publicly exposed or logged.
- [ ] An isolated deployment test distinguishes source configuration from actual runtime enforcement.

**Current evidence:** [RateLimitingExtensions.cs](../src/Unrolld.Api/Helpers/RateLimitingExtensions.cs); [Program.cs](../src/Unrolld.Api/Program.cs); [ServiceCollectionExtensions.cs](../src/Unrolld.Data/ServiceCollectionExtensions.cs).

### IMP-21 — Retain the Admin seed and require its manual first-production password change

- Status: Not started.
- Type: operations.
- Source: [0010](sdd/0010-api-infrastructure.md); [0002](sdd/0002-account-access.md); [0001](sdd/0001-project-standards.md).
- Decisions: `DEC-52`, `TECH-14`, `FACT-11`.
- Depends on: `IMP-05`, `IMP-19`

**Required work:**

- [ ] Keep the existing privileged seed and startup migration mechanism unchanged.
- [ ] Add an explicit production-launch prerequisite for one manual seeded-Admin password change.
- [ ] Repeat this first-launch requirement for each fresh production database that recreates the seed.
- [ ] Record the known-seed risk until the manual password change is verified.
- [ ] Do not create a replacement bootstrap or separate migration deployment step. Do not reproduce seed credentials in task records.

**Acceptance:**

- [ ] The production runbook names the manual change and responsible operator without embedding credentials.
- [ ] An authorized first-launch check confirms that the seeded password was changed and older access was terminated.
- [ ] Fresh-database and restart test scenarios preserve existing seeding/migration behavior.
- [ ] No claim of production inspection or password change is made before authorized execution.

**Current evidence:** [20260421184522_SeedAdminUser.cs](../src/Unrolld.Data/Migrations/20260421184522_SeedAdminUser.cs); [Program.cs](../src/Unrolld.Api/Program.cs).

### IMP-22 — Add isolated PostgreSQL, real Identity, and complete HTTP test fixtures

- Status: Not started.
- Type: verification.
- Source: [0001](sdd/0001-project-standards.md); [0002](sdd/0002-account-access.md); [0010](sdd/0010-api-infrastructure.md); [0003](sdd/0003-role-administration.md); [0006](sdd/0006-user-discovery.md); [0007](sdd/0007-user-deletion.md); [0008](sdd/0008-user-moderation.md); [0009](sdd/0009-shared-list-queries.md).
- Decisions: `DEC-54`, `TECH-16`, `FACT-10`, `FACT-11`.
- Depends on: None.

**Required work:**

- [ ] Add isolated PostgreSQL fixtures and real Identity stores/managers using the approved future test scope.
- [ ] Add a complete application HTTP host that runs routing, binding, validation, authentication, authorization, middleware, and rate limiting.
- [ ] Provide deterministic clocks, operation barriers, failure injection, and restart fixtures where the selected contracts require them.
- [ ] Use isolated databases and test transport only. Never send real email or use production credentials.
- [ ] Keep existing unit tests as fast checks, but remove outdated target expectations when implementation changes.

**Acceptance:**

- [ ] The fixture uses PostgreSQL, not InMemory, for relational constraints, transactions, and races.
- [ ] HTTP requests pass through the actual pipeline and persisted Identity state.
- [ ] Tests can restart the host with preserved test keys and inject pre-commit/post-commit failures.
- [ ] CI/devenv instructions run the suites reproducibly without production access or real recipient delivery.

**Current evidence:** [AuthServiceTests.cs](../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs); [Unrolld.Business.Tests.csproj](../tests/Unrolld.Business.Tests/Unrolld.Business.Tests.csproj); [Unrolld.Api.Tests.csproj](../tests/Unrolld.Api.Tests/Unrolld.Api.Tests.csproj); [AuthControllerTests.cs](../tests/Unrolld.Api.Tests/Controllers/AuthControllerTests.cs).

### IMP-23 — Prove account transaction, revocation, and cross-account race invariants

- Status: Not started.
- Type: verification.
- Source: [0002](sdd/0002-account-access.md); [0003](sdd/0003-role-administration.md); [0007](sdd/0007-user-deletion.md); [0008](sdd/0008-user-moderation.md); [0001](sdd/0001-project-standards.md).
- Decisions: `DEC-03a`, `DEC-05`, `DEC-05a`, `DEC-06`, `DEC-07`, `DEC-08`, `DEC-09`, `DEC-10`, `DEC-11`, `DEC-13`, `DEC-14`, `DEC-17`, `DEC-30`, `DEC-33`, `DEC-34`, `DEC-38`. Related decisions: `DEC-39`, `DEC-40`, `DEC-42`, `DEC-53`, `DEC-54`, `TECH-04`, `TECH-15`, `TECH-16`, `FACT-09`, `FACT-10`, `FACT-11`.
- Depends on: `IMP-01`, `IMP-02`, `IMP-03`, `IMP-04`, `IMP-05`, `IMP-07`, `IMP-10`, `IMP-11`, `IMP-22`

**Required work:**

- [ ] Run real-store failure tests for account creation/default role/credentials, password reset/change, role audit, deletion, and moderation.
- [ ] Run barrier-controlled refresh/refresh, refresh/logout, refresh/replay, refresh/ban, login/deletion, reset/restriction, and role/moderation races.
- [ ] Exercise failed-password counters, lockout transitions, all-role self-deletion, and shared last-working-Admin coordination across different accounts.
- [ ] Verify Identity normalization, stamp persistence, reset expiry/single use, and existing cookie/two-factor outcomes without adding new authentication stories.
- [ ] Test bounded retries, safe terminal conflicts, replay commits before failure, and successful rotation despite cleanup failure.

**Acceptance:**

- [ ] Only permitted serial outcomes occur, and retry counts remain bounded.
- [ ] No incomplete operation leaves a committed partial account, membership, credential, audit, or scrub result.
- [ ] Post-cutoff JWTs and refresh attempts cannot regain access through a concurrent operation.
- [ ] A sixth login does not evict valid credentials. Sliding refresh and original-expiry replay boundaries hold.
- [ ] No race removes the last working administrative access or leaves more than one active ban.
- [ ] Test reports distinguish observed real Identity cookie/two-factor behavior from unapproved new product scope.
- [ ] Failed-password counters and lockout persist correctly when the public operation returns an authentication failure.

**Current evidence:** [AuthServiceTests.cs](../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs); [UsersServiceTests.cs](../tests/Unrolld.Business.Tests/Services/UsersServiceTests.cs); [BansServiceTests.cs](../tests/Unrolld.Business.Tests/Services/BansServiceTests.cs).

### IMP-24 — Verify PostgreSQL list matching, ordering, pagination, and expiry semantics

- Status: Not started.
- Type: verification.
- Source: [0009](sdd/0009-shared-list-queries.md); [0005](sdd/0005-game-system-discovery.md); [0004](sdd/0004-game-system-management.md); [0006](sdd/0006-user-discovery.md); [0008](sdd/0008-user-moderation.md).
- Decisions: `DEC-44`, `DEC-45`, `DEC-46`, `DEC-47`, `TECH-06`, `TECH-07`, `TECH-08`, `TECH-09`, `FACT-02`, `FACT-03`, `FACT-04`, `FACT-06`, `FACT-11`.
- Depends on: `IMP-08`, `IMP-12`, `IMP-13`, `IMP-14`, `IMP-22`

**Required work:**

- [ ] Add PostgreSQL cases for substring matching, case conversion, retained spaces, Unicode, null ordering, and UUID tie-breakers.
- [ ] Cover catalog, ordinary/staff directory, and moderation lists with their authorized fields and defaults.
- [ ] Verify one ban-evaluation instant for filtering and displayed status, including exact expiry boundaries.
- [ ] Keep separate count/item reads and accepted page movement under writes. Do not add a shared snapshot requirement.
- [ ] Check accepted catalog replacement/overwrite semantics without ETag or version-conflict requirements.

**Acceptance:**

- [ ] Unchanged datasets have stable order, correct default field/direction, and deterministic ID ties.
- [ ] Page 1/20 defaults, sizes 1-100, empty results, beyond-last pages, unsupported sorts, and offset overflow have defined outcomes.
- [ ] Provider-specific matching and ordering results are recorded without claiming universal Unicode equivalence.
- [ ] Concurrent list writes are tested without requiring frozen totals or page membership.
- [ ] Expiry-boundary status and filtering agree within each response.

**Current evidence:** [PagedQueryExtensions.cs](../src/Unrolld.Business/Services/PagedQueryExtensions.cs); [PagedQueryExtensionsTests.cs](../tests/Unrolld.Business.Tests/Services/PagedQueryExtensionsTests.cs); [BansService.cs](../src/Unrolld.Business/Services/BansService.cs).

### IMP-25 — Verify HTTP role boundaries, directory privacy, deletion, and moderation

- Status: Not started.
- Type: verification.
- Source: [0002](sdd/0002-account-access.md); [0003](sdd/0003-role-administration.md); [0004](sdd/0004-game-system-management.md); [0005](sdd/0005-game-system-discovery.md); [0006](sdd/0006-user-discovery.md); [0007](sdd/0007-user-deletion.md); [0008](sdd/0008-user-moderation.md).
- Decisions: `DEC-02`, `DEC-02a`, `DEC-16`, `DEC-17`, `DEC-18`, `DEC-19`, `DEC-20`, `DEC-21`, `DEC-22`, `DEC-27`, `DEC-28`, `DEC-29`, `DEC-30`, `DEC-31`, `DEC-32`, `DEC-33`. Related decisions: `DEC-35`, `DEC-36`, `DEC-43`, `DEC-54`, `TECH-05`, `TECH-16`, `FACT-07`, `FACT-11`.
- Depends on: `IMP-03`, `IMP-05`, `IMP-07`, `IMP-08`, `IMP-10`, `IMP-11`, `IMP-12`, `IMP-13`, `IMP-14`, `IMP-15`, `IMP-22`

**Required work:**

- [ ] Run anonymous, roleless, User, Moderator, and Admin requests through the complete HTTP host.
- [ ] Verify exact ordinary-directory JSON fields, username-only search, and 403 for every protected filter/sort attempt.
- [ ] Verify staff-only catalog writes, additive role actor restrictions, claim-renewal timing, and durable role audit outcomes.
- [ ] Verify authenticated all-role self-deletion, lower-role administrative deletion, preserved resource content, and deleted-participant anonymity boundaries.
- [ ] Verify moderation action ranks, cross-rank staff history reads, deleted-target rejection, and correct-password-only ban feedback.

**Acceptance:**

- [ ] Protected data and service filters cannot leak through items, totals, sorting, validation details, or alternative routes.
- [ ] Invalid actor/target combinations fail with meaningful safe statuses and no persistence changes.
- [ ] All retained resources and moderation text remain unchanged after account deletion.
- [ ] Fresh HTTP authentication after each termination/restriction commit rejects old credentials.
- [ ] The test matrix adds no profile, ratings, appeal, catalog UI, or external-login story.

**Current evidence:** [UsersControllerTests.cs](../tests/Unrolld.Api.Tests/Controllers/UsersControllerTests.cs); [AdminControllerTests.cs](../tests/Unrolld.Api.Tests/Controllers/AdminControllerTests.cs); [GameSystemsControllerTests.cs](../tests/Unrolld.Api.Tests/Controllers/GameSystemsControllerTests.cs).

### IMP-26 — Verify public errors, secret-safe logs, throttling, and restart deployment behavior

- Status: Not started.
- Type: verification.
- Source: [0010](sdd/0010-api-infrastructure.md); [0002](sdd/0002-account-access.md); [0001](sdd/0001-project-standards.md).
- Decisions: `DEC-04`, `DEC-05a`, `DEC-47`, `DEC-48`, `DEC-49`, `DEC-50`, `DEC-51`, `DEC-52`, `DEC-54`, `TECH-09`, `TECH-10`, `TECH-11`, `TECH-12`, `TECH-13`, `TECH-14`, `TECH-16`. Related decisions: `FACT-09`, `FACT-10`, `FACT-11`.
- Depends on: `IMP-14`, `IMP-15`, `IMP-16`, `IMP-17`, `IMP-18`, `IMP-19`, `IMP-20`, `IMP-22`

**Required work:**

- [ ] Add complete HTTP problem-envelope checks for all error producers and safe provider/concurrency failures.
- [ ] Capture logs at Information and Debug for every success/failure path, including framework, notifier, exception, and configured proxy paths.
- [ ] Verify the eleventh auth request in one IP window is rejected with 429, no queue, and the shared problem response.
- [ ] Verify trusted/untrusted forwarding, HTTPS handling, protected key storage, and reset-token validity across process restart.
- [ ] Verify startup migrations and unchanged seeding on isolated fresh/upgraded databases. Keep the real manual production password change operational.
- [ ] Add adapter-specific delivery tests only after TECH-12 approval. Until then, mark those cases blocked, not passed.

**Acceptance:**

- [ ] Every HTTP error has application/problem+json, status, and traceId without internal details.
- [ ] No sentinel secret, body, raw query, raw header value, or unsafe route identifier appears in captured HTTP logs.
- [ ] Different trusted client IPs receive independent ten-per-minute partitions; untrusted forwarded headers cannot change partitions.
- [ ] Restart tests prove persistent DataProtection behavior and protected stable JWT-key handling in the approved single-instance topology.
- [ ] The report separates executed checks, blocked SMTP cases, source observations, and any unverified deployment requirements.

**Current evidence:** [RequestLoggingMiddlewareTests.cs](../tests/Unrolld.Api.Tests/Middleware/RequestLoggingMiddlewareTests.cs); [ExceptionHandlingMiddlewareTests.cs](../tests/Unrolld.Api.Tests/Middleware/ExceptionHandlingMiddlewareTests.cs); [RateLimitingExtensions.cs](../src/Unrolld.Api/Helpers/RateLimitingExtensions.cs); [WebApplicationExtensions.cs](../src/Unrolld.Api/Helpers/WebApplicationExtensions.cs).

## Backlog

| Story or capability | Notes |
|---|---|
| As a user, I want to log in via Google, Discord, or Telegram so that I don't need a separate password. | External-provider sign-in is not implemented. |
| As a user, I want to set up a public profile with a nickname, avatar, and links so that others can learn about me. | Profile editing and file upload are not implemented. |
| As a user, I want to attach photos to a session so that I can share memories from the game. | Session photo attachment is not implemented. |
| As a user, I want to leave a rating and review for a game system so that others can see my opinion. | Not implemented. [PRD 0008](prd/0008-game-system-ratings-and-reviews.md). Game system soft deletion must ship first. |
| As a GM, I want to create a campaign so that I can organize a series of sessions. | Not implemented. |
| As a user, I want to create a oneshot session so that I can find players for a one-time game. | Not implemented. |
| As a GM, I want to schedule recurring sessions for a campaign so that players know when we meet. | Not implemented. |
| As a player, I want to apply to join a campaign or oneshot so that the GM can review my request. | Not implemented. |
| As a GM, I want to review and resolve player applications so that I control who joins my game. | Not implemented. |
| As a GM, I want to invite a specific player to my game so that I can recruit players directly. | Not implemented. |
| As a user, I want to receive in-app notifications so that I know when something requires my attention. | Not implemented. |
| As a user, I want to see free slots in my calendar so that I can plan when I am available to play. | Not implemented. |
| As a user, I want to see my favorite games on my profile so that others know what I enjoy playing. | Not implemented. |
| As a user, I want to send a friend request to another user so that we can connect on the platform. | Not implemented. |
| As a user, I want to accept or decline a friend request so that I control who I'm connected with. | Not implemented. |
| As a user, I want to see my list of friends so that I can keep track of people I play with. | Not implemented. |
| As a user, I want to leave a comment on a game so that I can share thoughts beyond a formal review. | Not implemented. |
| As a user, I want to leave a comment on a session so that I can share notes or impressions after playing. | Not implemented. |
| As a user, I want to see stats about my sessions and games played on my profile so that I can track my activity. | Not implemented. |
| As a user, I want to mark a session as cancelled so that participants know it's not happening. | Not implemented. |
| As a user, I want to create or attend an event (meetup, festival, kickstarter) so that I can discover and join real-world TTRPG events. | Not implemented. |
| As a user, I want a feed of friend activity so that I stay up to date. The feed includes played sessions, planned sessions, added games, and created campaigns. | Not implemented. |
| Game system soft delete / restore. | Current catalog deletion is physical and requires the Admin role. Restore is not implemented. |
| Look up a user by ID. | Add a separate endpoint after game system soft deletion. This endpoint is not part of ratings and reviews. |
