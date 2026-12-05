# IMP-25 — Verify HTTP role boundaries, directory privacy, deletion, and moderation

- Status: Deferred. Do not add integration tests.
- Type: verification.
- Source: [0002](../sdd/0002-account-access.md); [0003](../sdd/0003-role-administration.md); [0004](../sdd/0004-game-system-management.md); [0005](../sdd/0005-game-system-discovery.md); [0006](../sdd/0006-user-discovery.md); [0007](../sdd/0007-user-deletion.md); [0008](../sdd/0008-user-moderation.md).
- Decisions: `DEC-02`, `DEC-02a`, `DEC-16`, `DEC-17`, `DEC-18`, `DEC-19`, `DEC-20`, `DEC-21`, `DEC-22`, `DEC-27`, `DEC-28`, `DEC-29`, `DEC-30`, `DEC-31`, `DEC-32`, `DEC-33`. Related decisions: `DEC-35`, `DEC-36`, `DEC-43`, `DEC-54`, `TECH-05`, `TECH-16`, `FACT-07`, `FACT-11`.
- Depends on: [IMP-03](IMP-03.md), [IMP-05](IMP-05.md), [IMP-07](IMP-07.md), [IMP-08](IMP-08.md), [IMP-10](IMP-10.md), [IMP-11](IMP-11.md), [IMP-12](IMP-12.md), [IMP-13](IMP-13.md), [IMP-14](IMP-14.md), [IMP-15](IMP-15.md), [IMP-22](IMP-22.md)

See [deferred feature and access checks](../sdd/0014-integration-test-policy.md#requirements-coverage-and-verification).

**Current evidence:** [UsersControllerTests.cs](../../tests/Unrolld.Api.Tests/Controllers/UsersControllerTests.cs); [AdminControllerTests.cs](../../tests/Unrolld.Api.Tests/Controllers/AdminControllerTests.cs); [GameSystemsControllerTests.cs](../../tests/Unrolld.Api.Tests/Controllers/GameSystemsControllerTests.cs).
