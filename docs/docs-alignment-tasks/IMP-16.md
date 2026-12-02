# IMP-16 — Make all HTTP logs metadata-only and remove secret logging from every path

- Status: Not started.
- Type: implementation.
- Source: [0010](../sdd/0010-api-infrastructure.md); [0002](../sdd/0002-account-access.md); [0001](../sdd/0001-project-standards.md); [0003](../sdd/0003-role-administration.md).
- Decisions: `DEC-04`, `DEC-49`, `TECH-11`, `AUTH-06`, `FACT-08`, `FACT-11`.
- Depends on: None.

**Required work:**

- [ ] Record only HTTP method, safe route template, status, duration, and traceId for every route and outcome.
- [ ] Remove request/response body logging, raw queries, header values, raw path identifiers, and unnecessary response buffering.
- [ ] Remove raw reset-token logging immediately within this work unit, independent of deferred SMTP completion.
- [ ] Inspect application, framework HTTP, Identity, EF, proxy, notification, exception, and any analytics configuration for secret exposure.
- [ ] Keep structured operation metadata and durable administrative audit separate. Never treat audit requirements as permission to log secrets.

**Acceptance:**

- [ ] At every enabled log level, sentinel passwords, current/new passwords, reset/access/refresh tokens, email values, and SMTP credentials do not appear.
- [ ] Success, validation, auth failure, throttling, cancellation, persistence failure, and notifier failure use safe metadata paths.
- [ ] HTTP logs contain route templates rather than raw identifiers. Unmatched paths use a safe fixed fallback.
- [ ] Framework and proxy configuration cannot reintroduce raw queries, bodies, or header values.
- [ ] Removing logging buffers preserves streaming responses and error responses.

**Current evidence:** [RequestLoggingMiddleware.cs](../../src/Unrolld.Api/Middleware/RequestLoggingMiddleware.cs); [ConsoleNotificationService.cs](../../src/Unrolld.Business/Services/ConsoleNotificationService.cs); [ExceptionHandlingMiddleware.cs](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs); [appsettings.Development.json](../../src/Unrolld.Api/appsettings.Development.json).
