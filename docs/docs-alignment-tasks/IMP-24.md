# IMP-24 — Verify PostgreSQL list matching, ordering, pagination, and expiry semantics

- Status: Not started.
- Type: verification.
- Source: [0009](../sdd/0009-shared-list-queries.md); [0005](../sdd/0005-game-system-discovery.md); [0004](../sdd/0004-game-system-management.md); [0006](../sdd/0006-user-discovery.md); [0008](../sdd/0008-user-moderation.md).
- Decisions: `DEC-44`, `DEC-45`, `DEC-46`, `DEC-47`, `TECH-06`, `TECH-07`, `TECH-08`, `TECH-09`, `FACT-02`, `FACT-03`, `FACT-04`, `FACT-06`, `FACT-11`.
- Depends on: [IMP-08](IMP-08.md), [IMP-12](IMP-12.md), [IMP-13](https://github.com/maksym-kalani/unrolld/pull/10), [IMP-14](IMP-14.md), [IMP-22](IMP-22.md)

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

**Current evidence:** [PagedQueryExtensions.cs](../../src/Unrolld.Business/Services/PagedQueryExtensions.cs); [PagedQueryExtensionsTests.cs](../../tests/Unrolld.Business.Tests/Services/PagedQueryExtensionsTests.cs); [BansService.cs](../../src/Unrolld.Business/Services/BansService.cs).
