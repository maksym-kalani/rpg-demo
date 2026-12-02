# IMP-09 — Inventory deletion PII, identity references, preserved resources, and retention boundaries

- Status: Not started.
- Type: operations.
- Source: [0007](../sdd/0007-user-deletion.md); [0006](../sdd/0006-user-discovery.md); [0008](../sdd/0008-user-moderation.md); [0003](../sdd/0003-role-administration.md); [0006](../prd/0006-user-deletion.md).
- Decisions: `DEC-21`, `DEC-27`, `DEC-28`, `USER-01`, `USER-02`, `ROLE-06`, `FACT-05`, `FACT-06`.
- Depends on: None.

**Required work:**

- [ ] Produce a complete inventory of live account PII, normalized values, credentials, Identity claims/logins/tokens, membership, and target/actor references.
- [ ] Map every created or associated resource and administrative audit to an approved cleanup or non-identifying attribution rule.
- [ ] Include future reviews as a preservation obligation, not an instruction to implement the ratings backlog.
- [ ] Keep resource content unchanged, even when it contains user-entered PII. Separate logs, backups, old issued-token copies, and external copies.
- [ ] Record that no log, backup, history, or audit retention period was selected. Obtain separate decisions before imposing a retention period.
- [ ] Specify non-resolvable deleted-user attribution and avoid deterministic replacements that reveal former identifiers.

**Acceptance:**

- [ ] The inventory accounts for every mapped Identity table and every current account FK or serialized account reference.
- [ ] Each inventoried field/reference has a removal, replacement, preservation, or separately deferred disposition.
- [ ] Review and resource content remain explicitly excluded from PII inspection or rewriting.
- [ ] No invented retention period or claim of full anonymity/legal compliance appears in the deletion contract.

**Current evidence:** [AppDbContext.cs](../../src/Unrolld.Data/AppDbContext.cs); [UserBan.cs](../../src/Unrolld.Data/Entities/UserBan.cs); [UsersService.cs](../../src/Unrolld.Business/Services/UsersService.cs).
