# IMP-09 — Inventory deletion PII, identity references, preserved resources, and retention boundaries

- Status: Completed. The inventory is delivered; deletion implementation remains IMP-10.
- Type: operations.
- Source: [0007](../sdd/0007-user-deletion.md); [0006](../sdd/0006-user-discovery.md); [0008](../sdd/0008-user-moderation.md); [0003](../sdd/0003-role-administration.md); [0006](../prd/0006-user-deletion.md).
- Decisions: `DEC-21`, `DEC-27`, `DEC-28`, `USER-01`, `USER-02`, `ROLE-06`, `FACT-05`, `FACT-06`.
- Depends on: None.

**Required work:**

- [x] Produce a complete inventory of live account PII, normalized values, credentials, Identity claims/logins/tokens, membership, and target/actor references.
- [x] Map every created or associated resource and administrative audit to an approved cleanup or non-identifying attribution rule.
- [x] Include future reviews as a preservation obligation, not an instruction to implement the ratings backlog.
- [x] Keep resource content unchanged, even when it contains user-entered PII. Separate logs, backups, old issued-token copies, and external copies.
- [x] Record that no log, backup, history, or audit retention period was selected. Obtain separate decisions before imposing a retention period.
- [x] Specify non-resolvable deleted-user attribution and avoid deterministic replacements that reveal former identifiers.

**Acceptance:**

- [x] The inventory accounts for every mapped Identity table and every current account FK or serialized account reference.
- [x] Each inventoried field/reference has a removal, replacement, preservation, or separately deferred disposition.
- [x] Review and resource content remain explicitly excluded from PII inspection or rewriting.
- [x] No invented retention period or claim of full anonymity/legal compliance appears in the deletion contract.

**Current evidence:** [AppDbContext.cs](../../src/Unrolld.Data/AppDbContext.cs); [UserBan.cs](../../src/Unrolld.Data/Entities/UserBan.cs); [UsersService.cs](../../src/Unrolld.Business/Services/UsersService.cs).

**Delivered inventory:** [Live-data deletion inventory](../deletion-data-inventory.md). It covers all current columns and relations, serialized/request/output references, retained resources, future audit/review obligations, and separate operational copies. It does not select a hard-delete or tombstone schema.

**Review evidence:**

- Baseline: `c4842b24088204d7e47984f2c558b37e30fe5959`.
- The scratch harness references the real Data project, constructs the Npgsql relational model without a database connection, and compares it with the initialized EF migration snapshot.
- The field/reference checker covers 10 tables (7 Identity), 60 column dispositions, 10 foreign keys (8 account FKs), 13 indexes, and 8 CLR navigations. The relational table metadata matches the snapshot. All 11 migration bodies were inspected.
- Source scan: 106 tracked C#/HTML/JSON files; 75 files have matching account/credential terms (59 outside migrations). Source review distinguishes stored references from contracts, shared configuration, logging, and browser copies.
- The relative-link check passed for all 67 links in the two changed documents. `git diff --check` passed. `dotnet format Unrolld.sln` passed through the project devenv shell and made no tracked source changes.
- Local evidence is saved under `unrolld-imp09-*` in the review scratch directory: model harness, model/snapshot JSON, summary, source scan, verifier, and verification JSON. These files contain schema/source evidence, not production account data.
- Independent review and the repeated model/source check passed. Completion covers the inventory only, not application changes or deployed cleanup.
