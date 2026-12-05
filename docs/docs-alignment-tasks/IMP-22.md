# IMP-22 — Add isolated PostgreSQL, real Identity, and complete HTTP test fixtures

- Status: In progress.
- Type: verification.
- Source: [Integration policy](../sdd/0014-integration-test-policy.md).
- Decisions: `DEC-54`, `TECH-16`, `FACT-10`, `FACT-11`.
- Depends on: None.

## Implemented

- [x] Separate `Unrolld.IntegrationTests` project, included in solution-wide CI.
- [x] One isolated PostgreSQL instance per run, with all production migrations applied to a fresh template.
- [x] Independent database clone and Kestrel host per test.
- [x] Real Identity users and HTTP login; database Arrange and Assert.
- [x] One Moderator catalog update test: response, stored fields, cleared cover, unchanged ID and creation time.

## Remaining acceptance

These checks remain deferred:

- [ ] Start the API on an empty database; verify migrations and seeds.
- [ ] Add controlled clocks for expiry and throttling checks.
- [ ] Add barriers for concurrent database operations.
- [ ] Add failure injection before and after commit; verify persisted state.
- [ ] Restart the host with the same database and test keys.
- [ ] Add the feature scenarios in [SDD 0014](../sdd/0014-integration-test-policy.md#requirements-coverage-and-verification).

SMTP checks depend on TECH-12. IMP-23 through IMP-26 remain deferred.

## Sources

- [Integration project](../../tests/Unrolld.IntegrationTests/Unrolld.IntegrationTests.csproj).
- [Catalog update test](../../tests/Unrolld.IntegrationTests/GameSystems/UpdateGameSystemTests.cs).
