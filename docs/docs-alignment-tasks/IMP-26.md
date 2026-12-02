# IMP-26 — Verify public errors, secret-safe logs, throttling, and restart deployment behavior

- Status: Not started.
- Type: verification.
- Source: [0010](../sdd/0010-api-infrastructure.md); [0002](../sdd/0002-account-access.md); [0001](../sdd/0001-project-standards.md).
- Decisions: `DEC-04`, `DEC-05a`, `DEC-47`, `DEC-48`, `DEC-49`, `DEC-50`, `DEC-51`, `DEC-52`, `DEC-54`, `TECH-09`, `TECH-10`, `TECH-11`, `TECH-12`, `TECH-13`, `TECH-14`, `TECH-16`. Related decisions: `FACT-09`, `FACT-10`, `FACT-11`.
- Depends on: [IMP-14](IMP-14.md), [IMP-15](IMP-15.md), [IMP-16](https://github.com/maksym-kalani/unrolld/pull/11), [IMP-17](IMP-17.md), [IMP-18](IMP-18.md), [IMP-19](IMP-19.md), [IMP-20](IMP-20.md), [IMP-22](IMP-22.md)

**Required work:**

- [ ] Add complete HTTP problem-envelope checks for all error producers and safe provider/concurrency failures.
- [ ] Capture logs at Information and Debug for every success/failure path, including framework, notifier, exception, and configured proxy paths.
- [ ] Verify the eleventh auth request in one IP window is rejected with 429, no queue, and the shared problem response.
- [ ] Verify trusted/untrusted forwarding, HTTPS handling, protected key storage, and reset-token validity across process restart.
- [ ] Verify startup migrations and unchanged seeding on isolated fresh/upgraded databases. Keep the real manual production password change operational.
- [ ] Add adapter-specific delivery tests only after TECH-12 approval. Until then, mark those cases blocked, not passed.

**Acceptance:**

- [ ] Every HTTP error has application/problem+json, status, and traceId without internal details.
- [ ] No sentinel secret, body, raw query, raw header value, or unsafe route identifier appears in captured HTTP logs.
- [ ] Different trusted client IPs receive independent ten-per-minute partitions; untrusted forwarded headers cannot change partitions.
- [ ] Restart tests prove persistent DataProtection behavior and protected stable JWT-key handling in the approved single-instance topology.
- [ ] The report separates executed checks, blocked SMTP cases, source observations, and any unverified deployment requirements.

**Current evidence:** [RequestLoggingMiddlewareTests.cs](../../tests/Unrolld.Api.Tests/Middleware/RequestLoggingMiddlewareTests.cs); [ExceptionHandlingMiddlewareTests.cs](../../tests/Unrolld.Api.Tests/Middleware/ExceptionHandlingMiddlewareTests.cs); [RateLimitingExtensions.cs](../../src/Unrolld.Api/Helpers/RateLimitingExtensions.cs); [WebApplicationExtensions.cs](../../src/Unrolld.Api/Helpers/WebApplicationExtensions.cs).
