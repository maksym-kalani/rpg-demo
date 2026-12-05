# IMP-23 — Prove account transaction, revocation, and cross-account race invariants

- Status: Deferred. Do not add integration tests.
- Type: verification.
- Source: [0002](../sdd/0002-account-access.md); [0003](../sdd/0003-role-administration.md); [0007](../sdd/0007-user-deletion.md); [0008](../sdd/0008-user-moderation.md); [0001](../sdd/0001-project-standards.md).
- Decisions: `DEC-03a`, `DEC-05`, `DEC-05a`, `DEC-06`, `DEC-07`, `DEC-08`, `DEC-09`, `DEC-10`, `DEC-11`, `DEC-13`, `DEC-14`, `DEC-17`, `DEC-30`, `DEC-33`, `DEC-34`, `DEC-38`. Related decisions: `DEC-39`, `DEC-40`, `DEC-42`, `DEC-53`, `DEC-54`, `TECH-04`, `TECH-15`, `TECH-16`, `FACT-09`, `FACT-10`, `FACT-11`.
- Depends on: [IMP-01](IMP-01.md), [IMP-02](IMP-02.md), [IMP-03](IMP-03.md), [IMP-04](IMP-04.md), [IMP-05](IMP-05.md), [IMP-07](IMP-07.md), [IMP-10](IMP-10.md), [IMP-11](IMP-11.md), [IMP-22](IMP-22.md)

See [deferred account access checks](../sdd/0014-integration-test-policy.md#account-access).

**Current evidence:** [AuthServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs); [UsersServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/UsersServiceTests.cs); [BansServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/BansServiceTests.cs).
