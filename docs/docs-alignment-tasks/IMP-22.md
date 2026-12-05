# IMP-22 — Add isolated PostgreSQL, real Identity, and complete HTTP test fixtures

- Status: Deferred. Do not add integration tests.
- Type: verification.
- Source: [0001](../sdd/0001-project-standards.md); [0002](../sdd/0002-account-access.md); [0010](../sdd/0010-api-infrastructure.md); [0003](../sdd/0003-role-administration.md); [0006](../sdd/0006-user-discovery.md); [0007](../sdd/0007-user-deletion.md); [0008](../sdd/0008-user-moderation.md); [0009](../sdd/0009-shared-list-queries.md).
- Decisions: `DEC-54`, `TECH-16`, `FACT-10`, `FACT-11`.
- Depends on: None.

See [deferred fixtures and controls](../sdd/0014-integration-test-policy.md#deferred-fixtures-and-controls).

**Current evidence:** [AuthServiceTests.cs](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs); [Unrolld.Business.Tests.csproj](../../tests/Unrolld.Business.Tests/Unrolld.Business.Tests.csproj); [Unrolld.Api.Tests.csproj](../../tests/Unrolld.Api.Tests/Unrolld.Api.Tests.csproj); [AuthControllerTests.cs](../../tests/Unrolld.Api.Tests/Controllers/AuthControllerTests.cs).
