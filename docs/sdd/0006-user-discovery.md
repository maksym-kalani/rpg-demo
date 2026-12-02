# User discovery — SDD 0006

- Feature: `user-discovery`
- Status: Approved
- Approved design: Draft Git blob `cedf5a08fd382390dd8c0e29d8b582ecb4927e6f`, approved by the user under REVIEW-01.
- PRD: [User discovery PRD](../prd/0005-user-discovery.md)
- PRD source revision: Approved PRD Git blob `96ea80b2c9013fb7e4a67d2ba05c429bf9287b67`.
- Codebase inspected at: `4e76979d3fb6b8e6a7effe6363ae4258407d0809`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md); [Shared list queries](0009-shared-list-queries.md); [API infrastructure](0010-api-infrastructure.md); [User deletion](0007-user-deletion.md); [User moderation](0008-user-moderation.md).

## Context and constraints

This document defines the confirmed target, not continued approval of the current shared directory contract.
The [review register](../specification-review.md#confirmed-answers) supplies the policy answers. Its full answers take precedence over recommendations.
The user approved the question-free PRD and SDD under REVIEW-01. This documentation revision authorizes no implementation or test changes.
Shared list behavior remains in SDD 0009. SDD 0010 owns shared authentication, errors, and HTTP logging.

### Current-code evidence

[UsersController](../../src/Unrolld.Api/Controllers/UsersController.cs), `Query`, exposes `GET /api/users` under `RequireUser`.
[Authorization policies](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs) admit Admin, Moderator, and User through that policy.
[UsersService](../../src/Unrolld.Business/Services/UsersService.cs), `QueryAsync`, uses one request type and one response type.
It searches usernames or emails, includes roles, and permits ban and deletion filters for every recognized role.
[UserMapper](../../src/Unrolld.Business/Mappers/UserMapper.cs) returns `Id`, `UserName`, `Email`, `CreatedAt`, `Roles`, `IsBanned`, and `IsDeleted`.
The current service already captures one UTC time for its ban queries and displayed flags.
It does not provide the required ordinary/staff isolation or deleted-identity privacy.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Separate ordinary and staff typed contracts. | A narrow ordinary DTO prevents accidental private-field serialization. A separate staff action preserves administration capabilities. | DEC-02, DEC-02a, DEC-43; TECH-05. |
| Reject protected ordinary inputs with 403. | Ignoring unknown query properties would permit silent capability attempts. Checks must precede query execution and binding failures. | TECH-05 full answer. |
| Preserve staff username-or-email search. | Username-only search applies to ordinary discovery, not staff discovery. | TECH-05 full answer. |
| Enforce deleted-participant privacy in every contract. | Staff access does not authorize a link to the former identity. | USER-01, USER-02, MOD-04. |
| Permit non-snapshot lists with deterministic ordering. | Stable tie-breakers support unchanged data, not frozen traversal during writes. | TECH-07. |
| Use PostgreSQL semantics and one response time. | InMemory cannot establish Unicode, null, or UUID behavior. | TECH-08. |

## Components and data

### Target query separation

The ordinary query uses a dedicated request class, response class, mapper, and sort allowlist.
Its result item has exactly `Id`, `UserName`, and `CreatedAt`.
It must not inherit private response fields or serialize empty private-field placeholders.
The ordinary request contains `Search` and shared page/sort controls only.
The query always requires `DeletedAt == null` and searches `UserName` only.
Private fields must not influence ordinary search, filters, totals, projection, or ordering.

The staff query uses a separate typed request and response.
For non-deleted accounts, the staff item includes the seven currently exposed fields.
Staff filters retain `Role`, `IsBanned`, and `IsDeleted`; staff search retains username-or-email matching.
This design does not add unspecified service filters. Any future protected capability requires explicit staff authorization.
Ordinary page controls remain available and are not service filters.

Role navigation is needed only for staff fields and staff role filtering.
[AppUser](../../src/Unrolld.Data/Entities/AppUser.cs) and [AppDbContext](../../src/Unrolld.Data/AppDbContext.cs) currently have no global deletion filter.
Each query must therefore apply its own audience and deletion constraints.

### Deleted entries and attribution

Ordinary results and ordinary totals exclude deleted accounts without exception.
Staff default results also exclude deleted accounts. `IsDeleted=true` selects only deleted entries; false selects only non-deleted entries.
No filter combines both states.
Deleted entries use exactly `deleted user` for account attribution.
Their typed representation must omit or null former account IDs and personal fields.
It must not expose deterministic replacement names or links derived from the former account ID.
Storage cleanup, not response masking alone, must remove identity bridges under [SDD 0007](0007-user-deletion.md#deletion-inventory-and-invariants).
An anonymous storage key cannot resolve to the former person or former account ID.
The storage inventory must establish which non-identifying operational fields can remain before implementation.
Staff search and role filters cannot recover erased identity values through deleted entries or totals.
No historic email snapshot is introduced.

### Matching and ban status

Search and role text permit 256 characters and reject NUL.
Whitespace-only values do not filter staff queries. Ordinary whitespace-only search also has no effect.
Other values retain surrounding spaces. Search retains the current lowercase substring algorithm.
Role filtering uses exact equality without trimming, role-name normalization, or a new recognized-role allowlist.
All staff filters combine with AND; staff search combines username and email with OR.

PostgreSQL is authoritative for provider-specific matching and ordering.
Tests must cover Unicode, nulls, and UUIDs without claiming universal equivalence across providers.
Current [active-ban queries](../../src/Unrolld.Business/Services/UserBanQueryExtensions.cs) use this predicate:

```csharp
b.UnbannedAt == null && (b.BannedUntil == null || b.BannedUntil > evaluationTime)
```

Each response captures one `evaluationTime` for ban filters and response flags.
General failed-password lockout does not make `IsBanned` true.
Equality at `BannedUntil` makes the ban inactive.
The mapper must accept evaluated status, not obtain another clock reading.
One evaluation time does not make the separate database reads a snapshot.

### Ordering and pagination

| Contract | Sort allowlist | Default | Tie-breaker |
|---|---|---|---|
| Ordinary | `UserName`, `CreatedAt`. | `UserName` ascending. | `Id` ascending for non-deleted accounts. |
| Staff | `UserName`, `Email`, `CreatedAt`. | `UserName` ascending. | Stable internal non-identifying key for deleted entries; account `Id` otherwise. |

Sort names remain case-insensitive. Both directions are available for each allowed field.
Without `SortBy`, the complete default applies; direction alone does not override it.
The tie-breaker is internal ordering, not permission to expose a deleted person's former identifier.
Pages start at 1, default to 20 items, and permit sizes 1–100.
The [shared helper](../../src/Unrolld.Business/Services/PagedQueryExtensions.cs) supplies counts, bounds, and the page envelope.
`PagedResponse<T>` retains `Items`, `Page`, `PageSize`, `TotalCount`, `TotalPages`, `HasNextPage`, and `HasPreviousPage`.
Beyond-range pages contain no items and still report the applicable count.
Offset overflow remains a validation failure.
Count and page reads need not share a transaction snapshot.
Concurrent writes can change totals, membership, flags, and later pages. Unchanged data retains stable ordering.
This list tolerance does not weaken account-access checks.

## Contracts and access control

### Directory contract

The target retains `GET /api/users` for the ordinary typed contract.
A distinct staff directory action must use the separate staff types and `RequireModerator` policy.
The staff route name is an implementation detail to record before changing the public API.
It must not select a response type from an untrusted client flag.
Recognized roles can use the ordinary action; only Moderator and Admin can use the staff action.
Neither action grants anonymous access or creates a profile detail API.

### Protected-input gate

Ordinary-User requests must inspect raw query keys and sort intent before model validation discards unknown fields.
The gate recognizes protected capabilities, including `Role`, `IsBanned`, `IsDeleted`, email filtering, and `SortBy=Email`.
Names follow the same case-insensitive handling as query binding and sort lookup.
Presence is sufficient for protected filters, including empty, whitespace, false, repeated, malformed, or otherwise ignored values.
Malformed protected booleans must produce 403 for ordinary Users, not a binding-driven 400.
Other protected role, status, service, or deleted-discovery inputs follow the same gate.
The gate must reject before count or item queries execute.
The typed service boundary must also prevent ordinary queries from accepting staff filters.
A forged staff request cannot silently affect ordinary items or totals.
Authentication and role denial remain separate from ordinary public-input validation.

### Validation, errors, and logs

Permitted inputs reject invalid enum values, NUL text, overlong mapped fields, and unsupported sorts before query execution.
Protected ordinary attempts retain their 403 priority even when the supplied protected value is invalid.

| Condition | Target HTTP result |
|---|---|
| Successful authorized query | 200, audience-specific typed page. |
| Invalid permitted input, unsupported public sort, or offset overflow | 400. |
| Missing or invalid authentication | 401. |
| No recognized role, staff-action denial, or protected ordinary input | 403. |
| Unexpected failure | 500, without internal details. |

TECH-10 requires one explicit Problem Details shape with `traceId`, including validation, authentication, and rate-limit failures.
TECH-11 permits only method, safe route template, status, duration, and `traceId` in HTTP logs.
Raw query values, bodies, and header values must not enter logs.
Staff email searches therefore must not appear in HTTP logs.

## Migration and rollout

This documentation task changes no API, schema, or data.
The target ordinary contract intentionally removes formerly exposed private fields and capabilities.
Client compatibility work must accompany the future contract split; the old broad ordinary response is not an approved fallback.
Deletion rollout must coordinate staff projections with identity-link cleanup.
Existing deletion markers and role navigation do not prove compliant anonymous attribution.
Startup migrations remain the selected deployment mechanism under TECH-14.

## Requirements coverage and verification

TECH-16 explicitly approves future automated PostgreSQL, real Identity, and complete HTTP tests under SDD 0001.
This approval is for planned scope only. No target tests were implemented or executed during this revision.
The register records earlier unit-test results; those results do not establish the revised target.

| PRD criterion | Design section | Planned verification |
|---|---|---|
| US-0005-AC-01 | [Directory contract](#directory-contract). | Complete HTTP matrix: anonymous, invalid token, no recognized role, User, Moderator, and Admin on both contracts. |
| US-0005-AC-02 | [Target query separation](#target-query-separation). | Assert exact ordinary JSON keys and typed schema; assert staff private fields only on the staff contract. |
| US-0005-AC-03 | [Matching and ban status](#matching-and-ban-status). | PostgreSQL username-only ordinary search; staff email matches; blank, case, Unicode, and surrounding-space cases. Compare totals as well as items. |
| US-0005-AC-04 | [Matching and ban status](#matching-and-ban-status). | PostgreSQL exact role matching, blank staff values, unknown roles, casing, and combined filters. |
| US-0005-AC-05 | [Matching and ban status](#matching-and-ban-status). | Fixed-clock active, expired, lifted, permanent, and exact-end cases. Assert one time for filters and flags. |
| US-0005-AC-06 | [Deleted entries and attribution](#deleted-entries-and-attribution), [Protected-input gate](#protected-input-gate). | HTTP ordinary 403; staff deleted-only, false, and default queries. Check ordinary totals never include deleted entries. |
| US-0005-AC-07 | [Ordering and pagination](#ordering-and-pagination). | PostgreSQL every permitted field and direction; repeated equal-key ordering; default direction; email-sort denial for ordinary Users. |
| US-0005-AC-08 | [Ordering and pagination](#ordering-and-pagination). | Page bounds, empty pages, envelope totals, and concurrent writes without asserting shared snapshots. |
| US-0005-AC-09 | [Validation, errors, and logs](#validation-errors-and-logs). | Complete HTTP 256/257-character, NUL, invalid enum, unsupported sort, page-size, page-number, and overflow cases. |
| US-0005-AC-10 | [Protected-input gate](#protected-input-gate). | HTTP protected-key casing, empty, whitespace, false, repeated, and malformed values; assert 403 and no count/item execution. |
| US-0005-AC-11 | [Deleted entries and attribution](#deleted-entries-and-attribution). | PostgreSQL deletion fixtures and HTTP staff output; assert exact `deleted user`, no old IDs, email snapshots, or resolvable identity bridges. |

### Existing verification evidence

[UsersServiceTests](../../tests/Unrolld.Business.Tests/Services/UsersServiceTests.cs) contains current-contract query and deletion tests.
Examples include `QueryAsync_WithSearch_MatchesUserNameOrEmailSubstring` and `QueryAsync_UserWithMultipleRoles_ReturnsAllRoleNamesInResponse`.
Those definitions demonstrate the old broad contract, not ordinary/staff isolation.
Other existing tests cover default order, role/ban/deletion filters, unsupported sorts, and beyond-range pages.
[UsersControllerTests](../../tests/Unrolld.Api.Tests/Controllers/UsersControllerTests.cs) checks policy attributes and direct action forwarding.
Service tests use EF InMemory and substituted Identity services. Controller tests do not execute the complete HTTP pipeline.
No existing definition proves PostgreSQL matching, deleted-identity cleanup, or protected raw-query rejection.
Shared error and logging checks must include secret-safe staff searches and actual Problem Details content types.

## Open questions and risks

- No discovery question remains open. The user approved this question-free document under REVIEW-01.
- Current DTOs, controller actions, service methods, and mappers still expose the broad shared contract.
- Raw-query capability checks and separate typed service paths are implementation gaps.
- Staff route naming and the anonymous deleted-entry storage representation require implementation design detail, not new disclosure policy.
- Staff deletion discovery depends on the complete account-data inventory in SDD 0007.
- PostgreSQL Unicode, null, UUID, ordering, and concurrency checks remain planned, not proven.
- Protected-input rejection must precede model binding failures and database reads.
- Fixed evaluation time prevents clock disagreement, not changes caused by independent writes.

## Implementation sequence

This sequence describes future dependencies. It authorizes no implementation during documentation work.

1. Complete the account-data inventory and deleted-attribution contract from SDD 0007.
2. Define separate ordinary and staff request, response, mapper, and service types.
3. Add protected-input authorization before binding failures and query execution.
4. Apply audience-specific search, deletion rules, projections, and sort maps.
5. Preserve shared paging and one ban-evaluation time per response.
6. Add the planned PostgreSQL, real Identity, HTTP, error, and logging checks after implementation authorization.
7. Review compatibility and exact PRD binding before requesting final approval.
