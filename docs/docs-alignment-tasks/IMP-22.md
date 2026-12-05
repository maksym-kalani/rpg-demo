# IMP-22 — Add isolated PostgreSQL, real Identity, and complete HTTP test fixtures

- Status: In progress. The initial foundation does not complete this ticket.
- Type: verification.
- Source: [Integration policy](../sdd/0014-integration-test-policy.md); [0001](../sdd/0001-project-standards.md); [0002](../sdd/0002-account-access.md); [0010](../sdd/0010-api-infrastructure.md); [0003](../sdd/0003-role-administration.md); [0006](../sdd/0006-user-discovery.md); [0007](../sdd/0007-user-deletion.md); [0008](../sdd/0008-user-moderation.md); [0009](../sdd/0009-shared-list-queries.md).
- Decisions: `DEC-54`, `TECH-16`, `FACT-10`, `FACT-11`.
- Depends on: None.

## Initial foundation

The approved initial scope contains documentation, working infrastructure, and one representative catalog update test.
Keep this ticket open. Do not add the remaining scenarios or complete IMP-23 through IMP-26 within this scope.

- [x] Define the integration architecture and rules in [SDD 0014](../sdd/0014-integration-test-policy.md).
- [x] Add `Unrolld.IntegrationTests` to the solution, separate from both unit test projects.
- [x] Start one isolated PostgreSQL instance per run without using development or production storage.
- [x] Apply all production migrations to a fresh template and clone an independent database for each test.
- [x] Run a fresh production API through Kestrel on a dynamic loopback port for each test.
- [x] Create test users through real Identity and obtain bearer tokens through the real HTTP login endpoint.
- [x] Add only `Update_OnValidModeratorRequest_UpdatesStoredGameSystem` as the initial integration scenario.
- [x] Verify its HTTP response and committed catalog state through a fresh context.
- [x] Include both suites in reproducible devenv commands and the existing solution-wide CI command.

The initial scenario must clear an existing optional cover reference and preserve the record ID and creation time.
It does not establish all catalog criteria or full account-access coverage.
No fixed suite duration limit applies.

## Remaining controls and acceptance

The following work remains deferred until separate authorization:

- [ ] Add a dedicated test that starts the real API on an empty database and verifies migrations and unchanged seeds.
- [ ] Provide deterministic clocks where selected expiry and throttling scenarios need them.
- [ ] Provide operation barriers that prove overlapping provider operations.
- [ ] Provide pre-commit and post-commit failure injection and fresh persisted-state checks.
- [ ] Provide host restart with preserved isolated storage and test keys.
- [ ] Add the approved feature, access, privacy, concurrency, and failure scenarios from SDD 0014.
- [ ] Verify the complete fixture controls and follow-up acceptance before closing this ticket.

Use test-only data, signing material, key directories, and transport. Never send real email or use production credentials.
Keep routing, binding, validation, authentication, authorization, middleware, and rate limiting in the production pipeline.
Do not replace PostgreSQL with InMemory or SQLite for provider guarantees.
Do not claim complete coverage from the representative test or temporary infrastructure probes.
SMTP scenarios remain subject to TECH-12 refinement.

## Evidence

- [Integration project](../../tests/Unrolld.IntegrationTests/Unrolld.IntegrationTests.csproj).
- [Representative catalog update test](../../tests/Unrolld.IntegrationTests/GameSystems/UpdateGameSystemTests.cs).
- [Existing business unit tests](../../tests/Unrolld.Business.Tests/Unrolld.Business.Tests.csproj).
- [Existing API unit tests](../../tests/Unrolld.Api.Tests/Unrolld.Api.Tests.csproj).

These links identify implementation scope. They do not replace executed test results or complete the deferred acceptance checks.
