# IMP-24 — Verify PostgreSQL list matching, ordering, pagination, and expiry semantics

- Status: Deferred. Do not add integration tests.
- Type: verification.
- Source: [0009](../sdd/0009-shared-list-queries.md); [0005](../sdd/0005-game-system-discovery.md); [0004](../sdd/0004-game-system-management.md); [0006](../sdd/0006-user-discovery.md); [0008](../sdd/0008-user-moderation.md).
- Decisions: `DEC-44`, `DEC-45`, `DEC-46`, `DEC-47`, `TECH-06`, `TECH-07`, `TECH-08`, `TECH-09`, `FACT-02`, `FACT-03`, `FACT-04`, `FACT-06`, `FACT-11`.
- Depends on: [IMP-08](IMP-08.md), [IMP-12](IMP-12.md), [IMP-13](IMP-13.md), [IMP-14](IMP-14.md), [IMP-22](IMP-22.md)

See [deferred shared list checks](../sdd/0014-integration-test-policy.md#shared-list-queries) and [catalog management](../sdd/0014-integration-test-policy.md#catalog-management).

**Current evidence:** [PagedQueryExtensions.cs](../../src/Unrolld.Business/Services/PagedQueryExtensions.cs); [PagedQueryExtensionsTests.cs](../../tests/Unrolld.Business.Tests/Services/PagedQueryExtensionsTests.cs); [BansService.cs](../../src/Unrolld.Business/Services/BansService.cs).
