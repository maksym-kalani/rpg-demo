# IMP-13 — Restrict catalog writes to staff and preserve accepted catalog behavior

- Status: Completed. Staff-only create/update implementation is ready for merge.
- Type: implementation.
- Source: [0004](../sdd/0004-game-system-management.md); [0005](../sdd/0005-game-system-discovery.md); [0003](../prd/0003-game-system-management.md); [0004](../prd/0004-game-system-discovery.md).
- Decisions: `DEC-22`, `DEC-23`, `DEC-24`, `DEC-25`, `DEC-26`, `DEC-44`, `CAT-01`, `CAT-02`, `CAT-03`, `CAT-04`, `CAT-05`, `CAT-06`, `TECH-06`, `FACT-01`, `FACT-02`.
- Depends on: None.

**Required work:**

- [x] Require Admin or Moderator for catalog create and edit. Retain recognized-role reads and Admin-only physical deletion in this phase.
- [x] Keep published systems and editions as a staff content rule. Exclude variants/homebrew without inventing automatic classification.
- [x] Keep full replacement, duplicate-name acceptance, length-valid non-URL cover references, and accepted later-write overwrites.
- [x] Do not add ETag/version checks, uniqueness constraints, merge/report workflows, UI, or usage analytics.
- [x] Keep soft deletion/restore and ratings in their existing backlog entries, with their existing dependency.

**Acceptance:**

- [x] Unit checks verify create/update policy attributes and deny the ordinary User role while allowing both staff roles.
- [x] Recognized-role list/detail reads and Admin-only delete retain their accepted authorization results.
- [x] Valid replacement clears omitted optional details. Duplicate names and length-valid non-URL covers remain accepted.
- [x] Concurrent writes are not rejected for an invented catalog version. Provider-dependent outcomes remain explicit.
- [x] Staff-facing acceptance guidance states the published-system/edition content rule without claiming automatic detection.

**Current evidence:** [GameSystemsController.cs](../../src/Unrolld.Api/Controllers/GameSystemsController.cs); [GameSystemService.cs](../../src/Unrolld.Business/Services/GameSystemService.cs).

**Implementation evidence:** [Controller and role-policy unit checks](../../tests/Unrolld.Api.Tests/Controllers/GameSystemsControllerTests.cs); [existing service unit checks](../../tests/Unrolld.Business.Tests/Services/GameSystemServiceTests.cs); [staff guidance](../game-system-catalog.md).
No integration fixture, PostgreSQL cluster, HTTP test host, entry-point hook, or new package is added.
The Release build and 151 unit checks passed, including ten new policy cases. Full HTTP and provider verification remains separate work.
