# IMP-07 — Check role actors and persist durable additive-role audit records

- Status: Not started.
- Type: implementation.
- Source: [0003](../sdd/0003-role-administration.md); [0002](../sdd/0002-account-access.md); [0007](../sdd/0007-user-deletion.md); [0002](../prd/0002-role-administration.md).
- Decisions: `DEC-16`, `DEC-17`, `DEC-18`, `DEC-19`, `DEC-20`, `DEC-21`, `DEC-53`, `ROLE-01`, `ROLE-02`, `ROLE-03`, `ROLE-04`, `ROLE-05`, `ROLE-06`, `FACT-07`, `TECH-04`, `TECH-15`.
- Depends on: [IMP-01](IMP-01.md), [IMP-09](https://github.com/maksym-kalani/unrolld/pull/9)

**Required work:**

- [ ] Pass or resolve trusted authenticated actor identity at the business boundary. Enforce Admin authority for every caller.
- [ ] Reject all self-assignment and assignment to deleted accounts. Retain exact Admin, Moderator, and User names.
- [ ] Persist actor ID, target account ID, added role, and change time in a durable audit with the membership change.
- [ ] Define protected audit access and deletion-compatible attribution. Keep unresolved retention periods explicit.
- [ ] Keep assignment additive. Do not revoke old JWTs only to refresh added claims, add role removal, or send user notices.

**Acceptance:**

- [ ] Non-Admin callers, self-assignment, deleted targets, invalid casing/spaces, and duplicate membership have defined safe failures.
- [ ] A membership or audit persistence fault leaves neither partial membership nor partial successful audit.
- [ ] Existing JWT claims remain unchanged; login and refresh include the added persisted role.
- [ ] Concurrent same-role assignment has one membership and a defined duplicate/conflict outcome without duplicate success audits.
- [ ] Deleted audit participants cannot be linked to former identities. Audit reads are restricted as the approved design requires.

**Current evidence:** [AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs); [AdminController.cs](../../src/Unrolld.Api/Controllers/AdminController.cs); [AppDbContext.cs](../../src/Unrolld.Data/AppDbContext.cs).
