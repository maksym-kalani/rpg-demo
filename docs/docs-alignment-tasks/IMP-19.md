# IMP-19 — Assess schema and credential compatibility under retained startup migrations

- Status: Not started.
- Type: operations.
- Source: [0002](../sdd/0002-account-access.md); [0007](../sdd/0007-user-deletion.md); [0008](../sdd/0008-user-moderation.md); [0010](../sdd/0010-api-infrastructure.md); [0001](../sdd/0001-project-standards.md).
- Decisions: `DEC-06`, `DEC-41`, `DEC-42`, `DEC-52`, `DEC-53`, `TECH-03`, `TECH-04`, `TECH-14`, `TECH-15`, `FACT-05`, `FACT-11`.
- Depends on: None.

**Required work:**

- [ ] Assess deployment compatibility for normalized-email uniqueness, account coordination, deletion references, audit records, and moderation-state changes.
- [ ] Define safe handling of existing normalized-email duplicates and conflicting active-ban rows before new schema constraints are applied.
- [ ] Assess potentially incompatible existing passwords without truncation or an unapproved password-policy exception.
- [ ] Use additive migrations where required and retain startup application. Do not add a separate deployment migration step.
- [ ] Do not force sign-in only for a rejected sid migration. Assess any other credential incompatibility on its own evidence.
- [ ] Perform no production inspection or data changes without separate authorization.

**Acceptance:**

- [ ] Fresh and representative upgraded database cases have an explicit compatibility plan and future migration tests.
- [ ] Existing duplicate data is not silently deleted or merged. Any required resolution is approved before rollout.
- [ ] The plan preserves the privileged seed migration and retained resource content.
- [ ] Operational notes separate required manual work from automatic startup migration and make no claim of completed production changes.

**Current evidence:** [Program.cs](../../src/Unrolld.Api/Program.cs); [WebApplicationExtensions.cs](../../src/Unrolld.Api/Helpers/WebApplicationExtensions.cs); [AppDbContextModelSnapshot.cs](../../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs); [RegisterRequest.cs](../../src/Unrolld.Business/Models/Auth/RegisterRequest.cs).
