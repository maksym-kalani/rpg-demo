# IMP-23 — Prove account transaction, revocation, and cross-account race invariants

- Status: Not started.
- Type: verification.
- Source: [0002](../sdd/0002-account-access.md); [0003](../sdd/0003-role-administration.md); [0007](../sdd/0007-user-deletion.md); [0008](../sdd/0008-user-moderation.md); [0001](../sdd/0001-project-standards.md).
- Decisions: `DEC-03a`, `DEC-05`, `DEC-05a`, `DEC-06`, `DEC-07`, `DEC-08`, `DEC-09`, `DEC-10`, `DEC-11`, `DEC-13`, `DEC-14`, `DEC-17`, `DEC-30`, `DEC-33`, `DEC-34`, `DEC-38`. Related decisions: `DEC-39`, `DEC-40`, `DEC-42`, `DEC-53`, `DEC-54`, `TECH-04`, `TECH-15`, `TECH-16`, `FACT-09`, `FACT-10`, `FACT-11`.
- Depends on: [IMP-01](IMP-01.md), [IMP-02](IMP-02.md), [IMP-03](IMP-03.md), [IMP-04](IMP-04.md), [IMP-05](IMP-05.md), [IMP-07](IMP-07.md), [IMP-10](IMP-10.md), [IMP-11](IMP-11.md), [IMP-22](IMP-22.md)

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

**Current evidence:** [AuthServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs); [UsersServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/UsersServiceTests.cs); [BansServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/BansServiceTests.cs).
