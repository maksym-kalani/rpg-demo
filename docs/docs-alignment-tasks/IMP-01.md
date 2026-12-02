# IMP-01 — Coordinate every conflicting account write with EF Core state and bounded retries

- Status: Not started.
- Type: implementation.
- Source: [0001](../sdd/0001-project-standards.md); [0002](../sdd/0002-account-access.md); [0003](../sdd/0003-role-administration.md); [0007](../sdd/0007-user-deletion.md); [0008](../sdd/0008-user-moderation.md).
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

**Current evidence:** [AppDbContextModelSnapshot.cs](../../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs); [AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs); [BansService.cs](../../src/Unrolld.Business/Services/BansService.cs); [UsersService.cs](../../src/Unrolld.Business/Services/UsersService.cs).
