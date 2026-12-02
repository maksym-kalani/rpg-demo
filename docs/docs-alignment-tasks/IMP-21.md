# IMP-21 — Retain the Admin seed and require its manual first-production password change

- Status: Not started.
- Type: operations.
- Source: [0010](../sdd/0010-api-infrastructure.md); [0002](../sdd/0002-account-access.md); [0001](../sdd/0001-project-standards.md).
- Decisions: `DEC-52`, `TECH-14`, `FACT-11`.
- Depends on: [IMP-05](IMP-05.md), [IMP-19](IMP-19.md)

**Required work:**

- [ ] Keep the existing privileged seed and startup migration mechanism unchanged.
- [ ] Add an explicit production-launch prerequisite for one manual seeded-Admin password change.
- [ ] Repeat this first-launch requirement for each fresh production database that recreates the seed.
- [ ] Record the known-seed risk until the manual password change is verified.
- [ ] Do not create a replacement bootstrap or separate migration deployment step. Do not reproduce seed credentials in task records.

**Acceptance:**

- [ ] The production runbook names the manual change and responsible operator without embedding credentials.
- [ ] An authorized first-launch check confirms that the seeded password was changed and older access was terminated.
- [ ] Fresh-database and restart test scenarios preserve existing seeding/migration behavior.
- [ ] No claim of production inspection or password change is made before authorized execution.

**Current evidence:** [20260421184522_SeedAdminUser.cs](../../src/Unrolld.Data/Migrations/20260421184522_SeedAdminUser.cs); [Program.cs](../../src/Unrolld.Api/Program.cs).
