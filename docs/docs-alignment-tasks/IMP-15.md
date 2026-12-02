# IMP-15 — Use one Problem Details contract for all HTTP error paths

- Status: Not started.
- Type: implementation.
- Source: [0010](../sdd/0010-api-infrastructure.md); [0001](../sdd/0001-project-standards.md); [0002](../sdd/0002-account-access.md); [0009](../sdd/0009-shared-list-queries.md).
- Decisions: `DEC-48`, `TECH-10`, `FACT-11`.
- Depends on: None.

**Required work:**

- [ ] Use an explicit shared error response for exceptions, validation/model binding, authentication/challenge, authorization, controller errors, and limiter rejection.
- [ ] Include status and traceId. Use application/problem+json and preserve meaningful HTTP status codes.
- [ ] Cover unmatched routes, unsupported methods/media, malformed JSON, and pipeline-generated errors, not only business exceptions.
- [ ] Map expected provider/concurrency failures safely. Do not expose SQL, stack traces, framework diagnostics, secrets, or arbitrary internal exception messages.

**Acceptance:**

- [ ] Complete HTTP cases cover 400, 401, 403, 404, 405, 409, 415, 429, and safe unexpected 500 responses.
- [ ] Each error has the selected problem content type, matching body/HTTP status, and nonempty traceId.
- [ ] Validation field errors follow the same public envelope without internal exceptions or secret values.
- [ ] Successful results and meaningful status distinctions remain unchanged.

**Current evidence:** [ProblemDetailsHelper.cs](../../src/Unrolld.Api/Helpers/ProblemDetailsHelper.cs); [ExceptionHandlingMiddleware.cs](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs); [RateLimitingExtensions.cs](../../src/Unrolld.Api/Helpers/RateLimitingExtensions.cs); [ExceptionHandlingMiddlewareTests.cs](../../tests/Unrolld.Api.Tests/Middleware/ExceptionHandlingMiddlewareTests.cs).
