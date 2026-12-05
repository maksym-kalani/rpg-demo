# IMP-26 — Verify public errors, log masking, throttling, and restart behavior

- Status: Deferred. Do not add integration tests.
- Type: verification.
- Source: [0010](../sdd/0010-api-infrastructure.md); [0002](../sdd/0002-account-access.md); [0001](../sdd/0001-project-standards.md).
- Decisions: `DEC-04`, `DEC-05a`, `DEC-47`, `DEC-48`, `DEC-49`, `DEC-50`, `DEC-51`, `DEC-52`, `DEC-54`, `TECH-09`, `TECH-10`, `TECH-11`, `TECH-12`, `TECH-13`, `TECH-14`, `TECH-16`. Related decisions: `FACT-09`, `FACT-10`, `FACT-11`.
- Depends on: [IMP-14](IMP-14.md), [IMP-15](IMP-15.md), [IMP-17](IMP-17.md), [IMP-18](IMP-18.md), [IMP-19](IMP-19.md), [IMP-20](IMP-20.md), [IMP-22](IMP-22.md)

See [deferred API infrastructure checks](../sdd/0014-integration-test-policy.md#api-infrastructure).

**Current evidence:** [RedactingConsoleFormatterTests.cs](../../tests/Unrolld.Api.Tests/Logging/RedactingConsoleFormatterTests.cs); [RequestLoggingMiddlewareTests.cs](../../tests/Unrolld.Api.Tests/Middleware/RequestLoggingMiddlewareTests.cs); [ExceptionHandlingMiddlewareTests.cs](../../tests/Unrolld.Api.Tests/Middleware/ExceptionHandlingMiddlewareTests.cs); [RateLimitingExtensions.cs](../../src/Unrolld.Api/Extensions/RateLimitingExtensions.cs); [WebApplicationExtensions.cs](../../src/Unrolld.Api/Extensions/WebApplicationExtensions.cs).
