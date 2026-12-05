# Integration test policy — SDD 0014

- Feature: `integration-test-policy`
- Status: Draft. Integration tests are deferred and not authorized.
- PRD: Not applicable. This document collects deferred verification across the solution.
- PRD source revision: Not applicable.
- Codebase inspected at: `1fa75414ed035539646e45ff604155f2535ddb0c`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md#test-conventions), [Unit test policy](0013-unit-test-policy.md), and the feature SDDs linked below.

## Context and constraints

[SDD 0013](0013-unit-test-policy.md) is the only standard for unit tests in the solution.
Only unit tests can be added now. Do not add integration tests, fixtures, projects, or CI jobs.
This draft collects deferred integration checks. It does not authorize their implementation or execution.
The [TECH-16 record](../specification-review.md#tech-16--which-future-verification-scope-is-approved) describes the earlier scope approval, not present authorization.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Defer all integration testing. | The solution can add only unit tests. Behavior that needs real dependencies remains unverified. | User directed that only unit tests can be added. |
| Keep the deferred checks in this draft. | A later decision can use this inventory without copying rules into each feature SDD. | User confirmed centralization. |
| Preserve product requirements and source evidence. | Moving a check does not change its expected behavior or show that it passed. | User confirmed the documentation scope. |
| Keep real-provider and full HTTP checks outside the unit suite. | Unit tests do not establish provider semantics, real Identity behavior, or pipeline behavior. | [SDD 0013](0013-unit-test-policy.md) and the prior TECH-16 scope. |

## Components and data

### Deferred fixtures and controls

The earlier [IMP-22](../docs-alignment-tasks/IMP-22.md) plan assumed these components if work resumes:

- Isolated PostgreSQL databases and real Identity stores and managers. Do not substitute EF InMemory for relational constraints, transactions, or races.
- An application host with routing, binding, validation, authentication, authorization, middleware, and rate limiting. The host needs real persisted Identity state.
- Controlled clocks, operation barriers, and failure injection before and after commit. Restart scenarios need preserved test keys.
- Test-only data, keys, and transport. Do not connect to production or send email to real recipients.
- Reproducible local and CI execution without production access. The fixture technology, project layout, and execution commands are not selected.

## Contracts and access control

This draft does not change API contracts, access rules, schema, or operational requirements.
The source PRDs and feature SDDs still define those contracts. Do not treat an unexecuted check as evidence.
No integration fixture may use production credentials or change a live account.
SMTP adapter checks remain blocked on TECH-12. Use a controlled test transport if authorization is granted later.
Provider and host tests would not replace the separate deployment checks.

## Migration and rollout

No test implementation, build change, deployment, or data migration applies to this documentation change.
The existing build and unit test commands stay active. There is no separate integration suite or CI job to disable.
The unit test cleanup removes EF InMemory cases and cases that compose framework services. It retains isolated checks.

## Requirements coverage and verification

No standalone business PRD applies. The tables retain the deferred checks and their source criteria.
All checks below are deferred. No check is reported as executed or passed.

### Account access

Source: [SDD 0002](0002-account-access.md#requirements-coverage-and-verification).

| PRD criterion | Design section | Deferred check |
|---|---|---|
| US-0001-AC-01 | Registration and login; account concurrency and atomic writes. | Verify that real Identity registration writes username, email, default User membership, and credentials in one PostgreSQL transaction. |
| US-0001-AC-02 | Settings and validation; registration and login. | Check distinct duplicate errors, normalized-name and email races, strength limits, and unique-index conflict mapping through HTTP. |
| US-0001-AC-03 | Registration and login. | Check real username normalization, successful login claims, wrong passwords, and absence of a separate email-login option. |
| US-0001-AC-04 | Registration and login; JWT validation. | Check failed-password lockout, permanent and temporary bans, deletion, and disclosure only after correct password proof through HTTP. |
| US-0001-AC-05 | Renewal and revocation. | Check rotation, invalid records, concurrent use, replay stamp persistence, and termination commit before replay failure. |
| US-0001-AC-06 | Settings and validation; renewal and revocation. | Issue more than five credentials. Check that no count rejection, eviction, or replacement cap applies. |
| US-0001-AC-07 | Requests and responses; renewal and revocation. | Send authenticated logout without a body. Check old bearer and refresh credentials fail for that account only. |
| US-0001-AC-08 | Password change and recovery. | Check current-password proof and atomic password, stamp, and refresh changes. Check that the caller must sign in again. |
| US-0001-AC-09 | Password change and recovery. | Check eligible notification and indistinguishable outcomes for absent, banned, and deleted accounts. Defer adapter cases until TECH-12. |
| US-0001-AC-10 | Password change and recovery. | Check real reset tokens, invalid, expired, and reused tokens, password validation, and termination of all prior credentials. |
| US-0001-AC-11 | Settings and validation; requests and responses. | Check anonymous logout and password-change rejection. Check five real failures cause a 15-minute lockout. Check HTTP throttling. |
| US-0001-AC-12 | Settings and validation. | Check 7/8/128/129-character password boundaries, each strength category, and absence of truncation. |
| US-0001-AC-13 | Settings and validation; renewal and revocation. | Check JWT and response expiry, seven-day refresh expiry, sliding renewal, and absence of an absolute-age limit. |
| US-0001-AC-14 | Password change and recovery. | Check both recovery paths before and after ban or deletion. Include tokens issued before the restriction. |
| US-0001-AC-15 | Password change and recovery. | Check that an eligible reset clears the failed-password counter and lockout but preserves independent restrictions. |
| US-0001-AC-16 | Password change and recovery; registration and login. | Check no confirmation prerequisite, one-hour expiry, and single use with persistent DataProtection keys. |
| US-0001-AC-17 | Account concurrency and atomic writes; JWT validation. | Race login and refresh against logout, replay, password change, and reset. Also race against ban, lift, deletion, role changes, and failed-password writes. Check access cutoff. |
| US-0001-AC-18 | Error responses and secret protection. | Check HTTP errors and captured logs at all levels, including proxy, adapter, and exception failure paths. |
| US-0001-AC-19 | Account concurrency and atomic writes; renewal and revocation. | Inject default-role, credential, password, commit, and cleanup failures. Check rollback or preservation of a committed rotation response. |
| US-0001-AC-20 | Password change and recovery; error responses and secret protection. | After TECH-12, simulate SMTP failures without real email. Compare public results across existence and eligibility states. |
| US-0001-AC-21 | Renewal and revocation. | Replay just before, at, and after original expiry. Check retained rows, cleanup, and preservation of later credentials after expired replay. |

The earlier [IMP-23](../docs-alignment-tasks/IMP-23.md) plan also covers these shared scenarios:

- Use barriers for refresh/refresh, refresh/logout, refresh/replay, refresh/ban, login/deletion, reset/restriction, and role/moderation races.
- Inject failures in registration, default membership, credentials, password changes, role audit, deletion, and moderation. Check no partial result commits.
- Check bounded retries and safe terminal conflicts. Check that failed-password counters and lockout persist when the public operation fails authentication.
- Check all-role self-deletion and last-working-Admin coordination across accounts. Check that concurrent moderation leaves at most one active ban.
- Observe existing real Identity cookie and two-factor outcomes without adding features or treating those observations as new requirements.

### Role administration

Source: [SDD 0003](0003-role-administration.md#requirements-coverage-and-verification).

| PRD criterion | Design section | Deferred check |
|---|---|---|
| US-0002-AC-01 | Roles and membership; assignment and failure order. | Add each missing role with real Identity and PostgreSQL. Check preserved memberships and HTTP 204. |
| US-0002-AC-02 | Authorization hierarchy; request and result. | Exercise anonymous, User, Moderator, and Admin callers. Check 401/403, actor context, and no unauthorized writes. |
| US-0002-AC-03 | Assignment and failure order. | Check missing target 404 and lookup precedence for otherwise valid requests with unsupported roles. |
| US-0002-AC-04 | Request and result; assignment and failure order. | Check exact names, case changes, surrounding spaces, missing values, NUL, and overlong mapped input through HTTP. |
| US-0002-AC-05 | Concurrency and atomicity. | Race duplicate assignments. Check one membership, one successful audit, and 409 for the other caller. |
| US-0002-AC-06 | Durable administrative audit; existing and new credentials. | Inject membership and audit failures. Check rollback and that successful assignments preserve stamps, old JWT claims, and refresh credentials. |
| US-0002-AC-07 | Existing and new credentials. | Assign a role. Check new claims and permitted HTTP actions after real login or renewal. |
| US-0002-AC-08 | Assignment and failure order. | Check every self-assignment, including lower missing roles and alternate username casing. |
| US-0002-AC-09 | Assignment and failure order; concurrency and atomicity. | Race assignment with deletion. Check no membership recreation or restored access after deletion. |
| US-0002-AC-10 | Durable administrative audit. | Check actor and target IDs, canonical role, UTC time, durable commit, deduplication, access restrictions, and no notification. |
| US-0002-AC-11 | Concurrency and atomicity. | Race assignment with issuance, revocation, password, lockout, moderation, and deletion. Check Admin coordination and exhausted retries. |
| US-0002-AC-12 | Durable administrative audit; migration and rollout. | Delete actor or target. Check retained joins and exports use `deleted user` without former-identity links. |

### Catalog management

Source: [SDD 0004](0004-game-system-management.md#requirements-coverage-and-verification).

| PRD criterion | Design section | Deferred check |
|---|---|---|
| US-GSM-AC-01–02 | Contracts and access control. | Check Admin and Moderator create and replace without ownership checks. Check anonymous and unrecognized-role rejection. |
| US-GSM-AC-03–05 | Components and data; contracts and access control. | Check omitted and cleared optional fields, HTTP Location, required names, length limits, and preserved `Id` and `CreatedAt`. |
| US-GSM-AC-07 | Components and data; contracts and access control. | Check later discovery access after deletion. |
| US-GSM-AC-09–10 | Components and data. | Check duplicate-name writes in PostgreSQL. Accept a length-valid cover image reference that is not an address. |
| US-GSM-AC-11 | Contracts and access control. | Check Moderator and User receive 403 on deletion. Check stored data remains unchanged. |
| US-GSM-AC-12 | Content and concurrent writes. | Check stale-copy replacement and overlapping update/delete outcomes. Do not require ETags, version rejection, or serialized outcomes. |
| US-GSM-AC-14–15 | Request fields; authentication and failures; management endpoints. | Check HTTP NUL rejection and unchanged rows. Check ordinary write rejection and retained read access. |

The staff review for US-GSM-AC-13 is not an integration test. The feature SDD retains it.

### Catalog discovery

Source: [SDD 0005](0005-game-system-discovery.md#requirements-coverage-and-verification).

| PRD criterion | Design section | Deferred check |
|---|---|---|
| US-GSD-AC-01–02 | Contracts and access control. | Exercise both routes with every recognized role. Check denial for anonymous callers and unrecognized roles. |
| US-GSD-AC-04 | Contracts and access control. | Check blank input, preserved spaces, and exclusion of description-only matches. |
| US-GSD-AC-07–08 | Contracts and access control. | Check all catalog sort fields and directions. Check API page-size bounds and the 100-entry limit. |
| US-GSD-AC-10 | Contracts and access control. | Check binding, invalid ranges, sorts, and offset overflow through HTTP. |
| US-GSD-AC-11 | List response and totals. | Interleave writes between count and item reads and between pages. Do not require snapshot behavior. |
| US-GSD-AC-12 | Catalog query fields; access and failures. | Reject NUL and undefined enum values, including when `SortBy` is blank. Check that rejection occurs before query execution. |

### Account discovery

Source: [SDD 0006](0006-user-discovery.md#requirements-coverage-and-verification).

| PRD criterion | Design section | Deferred check |
|---|---|---|
| US-0005-AC-01 | Directory contract. | Exercise both contracts with anonymous, invalid-token, roleless, User, Moderator, and Admin requests. |
| US-0005-AC-02 | Target query separation. | Check exact ordinary JSON keys and types. Check private fields only appear in the staff contract. |
| US-0005-AC-03–04 | Matching and ban status. | Check ordinary username-only and staff email matching. Check blanks, case, Unicode, spaces, exact role matching, unknown roles, combinations, and totals. |
| US-0005-AC-05 | Matching and ban status. | Use a fixed clock for active, expired, lifted, permanent, and exact-end cases. Check one evaluation time. |
| US-0005-AC-06 | Deleted entries and attribution; protected-input gate. | Check ordinary 403 and staff deleted-only, false, and default filters. Check deleted users never affect ordinary totals. |
| US-0005-AC-07–08 | Ordering and pagination. | Check permitted sorts, equal keys, default direction, ordinary email-sort denial, page bounds, empty pages, and totals during concurrent writes. |
| US-0005-AC-09 | Validation, errors, and logs. | Check 256/257-character input, NUL, enums, sorts, page bounds, and overflow through HTTP. |
| US-0005-AC-10 | Protected-input gate. | Check protected keys with varied case, empty, whitespace, false, repeated, and malformed values. Check 403 without reads. |
| US-0005-AC-11 | Deleted entries and attribution. | Check persisted deletion and staff output use `deleted user` without old IDs, emails, or resolvable links. |

### Account deletion

Source: [SDD 0007](0007-user-deletion.md#requirements-coverage-and-verification).

| PRD criterion | Design section | Deferred check |
|---|---|---|
| US-0006-AC-01–02 | Deletion endpoint; deletion flow. | Exercise the caller and target role matrix. Reject Admin targets, forged identities, and target substitution. Check authenticated self-deletion for every role. |
| US-0006-AC-03–04 | Deletion inventory and invariants; failures and transaction limits. | Check missing and repeated deletion. Seed every inventoried PII field and relationship. Check no original, normalized, deterministic, or former-ID links remain. |
| US-0006-AC-05 | Deletion inventory and invariants; deletion flow. | Check removal of usable passwords, roles, claims, logins, Identity tokens, authenticator and recovery data, and historical refresh credentials. |
| US-0006-AC-06 | Refresh tokens and access limits. | Check HTTP login, refresh, and bearer rejection after commit. Race issuance and distinguish requests that were already running. |
| US-0006-AC-07–08 | Attribution across retained histories. | Check counts, text, and access for retained resources. Check `deleted user` for target, issuer, lift, and audit actors without former IDs or emails. |
| US-0006-AC-09–10 | Last working Admin coordination; shared account-write coordination. | Race Admin self-deletions and other eligibility changes. Cover unusable or locked Admins. Check bounded retries, safe 409, and valid serial outcomes. |
| US-0006-AC-11 | Deletion flow; deletion inventory and invariants. | Inject failures at each Identity, attribution, and credential write. Check rollback and safe handling of normalized replacement collisions. |
| US-0006-AC-12 | Deletion flow; refresh tokens and access limits. | Check that ban, lift, reset, or expiry cannot restore a deleted account. Check unchanged state after denial. |

### Moderation

Source: [SDD 0008](0008-user-moderation.md#requirements-coverage-and-verification).

| PRD criterion | Design section | Deferred check |
|---|---|---|
| US-0007-AC-01–02 | Endpoints and target hierarchy; failures. | Check all role and rank pairs for ban, lift, and history. Check self-target rejection, missing actors and targets, and unchanged persisted state. |
| US-0007-AC-03 | Request validation. | Check required and blank values, 500/501-character limits, NUL, identifier limits, enum, page, and exact-end validation through HTTP. |
| US-0007-AC-04–05 | Coordinated ban creation and replacement; shared concurrency and atomicity. | Check real Identity permanent and temporary bans and persisted fields. Inject multiwrite failures and race ban/ban and ban/lift. Check replacement attribution, bounded retries, and 409. |
| US-0007-AC-06 | Access invalidation and login feedback. | Check login, refresh, and bearer rejection after commit, issuance races, and already-running requests. Check lift or expiry does not revive old credentials. |
| US-0007-AC-07–08 | Coordinated lifting and independent restrictions; active status and natural expiry. | Check lift metadata, counter reset, missing active ban, and retained independent restrictions. Check exact-end and neighboring times without lift metadata. |
| US-0007-AC-09–10 | History mapping and deletion privacy; history query and order. | Check target, issuer, and active filters. Check current details, stable identifiers, and no old-email snapshots. Check sorts, equal keys, null ends, UUID order, and pages. |
| US-0007-AC-11 | Access invalidation and login feedback. | Check real Identity feedback with correct and wrong passwords. Check the HTTP ten-per-minute IP limit, trusted forwarding, no queue, and 429 Problem Details. |
| US-0007-AC-12–13 | Coordinated lifting and independent restrictions; failures; history mapping and deletion privacy. | Deny writes to deleted targets during deletion races. Check retained rows and `deleted user` for target, issuer, and lift actors without former-identity links. |
| US-0007-AC-14–15 | Shared concurrency and atomicity; active status and natural expiry; history query and order. | Race shared account writes and check rollback, independent restrictions, and Admin access. Check one evaluation time and provider-specific expiry, Unicode, null, and UUID behavior. |

The earlier [IMP-25](../docs-alignment-tasks/IMP-25.md) plan spans HTTP access and privacy across these features.
Check denial without leaks in items, totals, sort order, validation, or alternate routes. Check preserved resource content and moderation text after deletion.
These checks do not add profile, ratings, appeal, catalog UI, or external-login features.

### Shared list queries

Sources: [SDD 0009](0009-shared-list-queries.md#requirements-coverage-and-verification) and [IMP-24](../docs-alignment-tasks/IMP-24.md).

- Check HTTP envelope serialization, default page 1 and size 20, sizes 1–100, and empty and beyond-last pages.
- Check invalid binding, sorts, NUL, enums, and offset overflow.
- Check default sorts, both directions, blank fields, PostgreSQL UUID ties, Unicode case behavior, retained spaces, and nullable `BannedUntil`.
- Check separate count and item reads with interleaved writes. Do not require frozen totals or page membership.
- Check one ban-evaluation time for filtering and display, including exact expiry.
- Check ordinary-user protected filters and sorts return 403 without changing totals or items.
- Check mapped-field boundaries through HTTP and stored rows. Do not require silent truncation or address-format validation for cover images.

### API infrastructure

Sources: [SDD 0010](0010-api-infrastructure.md#requirements-coverage-and-verification) and [IMP-26](../docs-alignment-tasks/IMP-26.md).

- Verify old JWTs fail after each terminating operation. Race renewal against termination with real Identity and PostgreSQL.
- Check binding, validation, 401, 403, 404, 409, 429, and 500 through HTTP. Check `application/problem+json`, status, `traceId`, and no internal details.
- Check protected directory inputs return 403 without count or item disclosure.
- Check environment-specific console formatting and default log levels. Check named password, token, and email fields in messages, state, and scopes.
- Check account-access output paths for password and recovery credential secrecy separately from formatter behavior.
- Check the eleventh request per IP in a window returns 429 without a queue. Check trusted forwarding, untrusted header rejection, and independent client IP partitions.
- Check HTTPS and protected signing material in an isolated, single-instance host. Check reset-token validity across restart with persistent DataProtection keys.
- Check rejected credential lifetimes and signing keys, including byte and multibyte boundaries, missing keys, and the development marker. Length does not establish entropy.
- Check startup migrations and unchanged seeding on isolated fresh and upgraded databases and across restarts. The first production password change remains an operational step.
- Wait for TECH-12 and separate test authorization. Then check the SMTP adapter with a controlled transport or isolated test SMTP endpoint.
- Distinguish source configuration from actual runtime enforcement. Report blocked cases, source observations, results, and unverified deployment requirements separately.

## Open questions and risks

Integration tests have no implementation authorization. No fixture, test runner, or CI integration is selected.
Provider behavior, real Identity behavior, HTTP enforcement, and delivery behavior remain unverified by this draft.
No product requirement, historical test result, or release condition changes because these checks are deferred.

The active suite does not cover these paths removed during cleanup:

- Storage-dependent account issuance, bans at sign-in, refresh rotation and revocation, and successful password changes and resets.
- Persisted catalog writes and reads, account deletion, moderation writes and history, and list-query execution.
- API route policy enforcement, rate-limit callback registration, host formatter selection, and combined middleware error and logging behavior.

## Implementation sequence

1. Keep integration tests deferred. Add only unit tests under SDD 0013.
2. If the user authorizes integration tests later, review this draft and select the fixture and execution rules.
3. If the user approves that design, implement only the authorized checks with isolated test resources.
4. Report results separately from deferred checks and from source inspection.
