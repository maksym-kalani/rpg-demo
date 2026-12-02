# IMP-02 — Commit registration and default membership atomically with normalized-email uniqueness

- Status: Not started.
- Type: implementation.
- Source: [0001](../sdd/0001-project-standards.md); [0002](../sdd/0002-account-access.md); [0001](../prd/0001-account-access.md).
- Decisions: `DEC-07`, `DEC-11`, `DEC-53`, `AUTH-01`, `AUTH-05`, `TECH-15`.
- Depends on: [IMP-01](IMP-01.md), [IMP-19](IMP-19.md)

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

**Current evidence:** [AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs); [ServiceCollectionExtensions.cs](../../src/Unrolld.Data/ServiceCollectionExtensions.cs); [AppDbContextModelSnapshot.cs](../../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs).
