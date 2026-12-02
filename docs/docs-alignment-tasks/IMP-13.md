# IMP-13 — Restrict catalog writes to staff and preserve accepted catalog behavior

- Status: Not started.
- Type: implementation.
- Source: [0004](../sdd/0004-game-system-management.md); [0005](../sdd/0005-game-system-discovery.md); [0003](../prd/0003-game-system-management.md); [0004](../prd/0004-game-system-discovery.md).
- Decisions: `DEC-22`, `DEC-23`, `DEC-24`, `DEC-25`, `DEC-26`, `DEC-44`, `CAT-01`, `CAT-02`, `CAT-03`, `CAT-04`, `CAT-05`, `CAT-06`, `TECH-06`, `FACT-01`, `FACT-02`.
- Depends on: None.

**Required work:**

- [ ] Require Admin or Moderator for catalog create and edit. Retain recognized-role reads and Admin-only physical deletion in this phase.
- [ ] Keep published systems and editions as a staff content rule. Exclude variants/homebrew without inventing automatic classification.
- [ ] Keep full replacement, duplicate-name acceptance, length-valid non-URL cover references, and accepted later-write overwrites.
- [ ] Do not add ETag/version checks, uniqueness constraints, merge/report workflows, UI, or usage analytics.
- [ ] Keep soft deletion/restore and ratings in their existing backlog entries, with their existing dependency.

**Acceptance:**

- [ ] Complete HTTP authorization tests deny ordinary User create/update while allowing both staff roles.
- [ ] Recognized-role list/detail reads and Admin-only delete retain their accepted authorization results.
- [ ] Valid replacement clears omitted optional details. Duplicate names and length-valid non-URL covers remain accepted.
- [ ] Concurrent writes are not rejected for an invented catalog version. Provider-dependent outcomes remain explicit.
- [ ] Staff-facing acceptance guidance states the published-system/edition content rule without claiming automatic detection.

**Current evidence:** [GameSystemsController.cs](../../src/Unrolld.Api/Controllers/GameSystemsController.cs); [GameSystemService.cs](../../src/Unrolld.Business/Services/GameSystemService.cs).
