# IMP-22 — Add isolated PostgreSQL, real Identity, and complete HTTP test fixtures

- Status: Not started.
- Type: verification.
- Source: [0001](../sdd/0001-project-standards.md); [0002](../sdd/0002-account-access.md); [0010](../sdd/0010-api-infrastructure.md); [0003](../sdd/0003-role-administration.md); [0006](../sdd/0006-user-discovery.md); [0007](../sdd/0007-user-deletion.md); [0008](../sdd/0008-user-moderation.md); [0009](../sdd/0009-shared-list-queries.md).
- Decisions: `DEC-54`, `TECH-16`, `FACT-10`, `FACT-11`.
- Depends on: None.

**Required work:**

- [ ] Add isolated PostgreSQL fixtures and real Identity stores/managers using the approved future test scope.
- [ ] Add a complete application HTTP host that runs routing, binding, validation, authentication, authorization, middleware, and rate limiting.
- [ ] Provide deterministic clocks, operation barriers, failure injection, and restart fixtures where the selected contracts require them.
- [ ] Use isolated databases and test transport only. Never send real email or use production credentials.
- [ ] Keep existing unit tests as fast checks, but remove outdated target expectations when implementation changes.

**Acceptance:**

- [ ] The fixture uses PostgreSQL, not InMemory, for relational constraints, transactions, and races.
- [ ] HTTP requests pass through the actual pipeline and persisted Identity state.
- [ ] Tests can restart the host with preserved test keys and inject pre-commit/post-commit failures.
- [ ] CI/devenv instructions run the suites reproducibly without production access or real recipient delivery.

**Current evidence:** [AuthServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs); [Unrolld.Business.Tests.csproj](../../tests/Unrolld.Business.Tests/Unrolld.Business.Tests.csproj); [Unrolld.Api.Tests.csproj](../../tests/Unrolld.Api.Tests/Unrolld.Api.Tests.csproj); [AuthControllerTests.cs](../../tests/Unrolld.Api.Tests/Controllers/AuthControllerTests.cs).
