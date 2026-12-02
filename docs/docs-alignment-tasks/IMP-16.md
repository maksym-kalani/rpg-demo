# IMP-16 — Make all HTTP logs metadata-only and remove secret logging from every path

- Status: Completed for repository-owned API logging. External deployment verification remains IMP-20 and IMP-26.
- Type: implementation.
- Source: [0010](../sdd/0010-api-infrastructure.md); [0002](../sdd/0002-account-access.md); [0001](../sdd/0001-project-standards.md); [0003](../sdd/0003-role-administration.md).
- Decisions: `DEC-04`, `DEC-49`, `TECH-11`, `AUTH-06`, `FACT-08`, `FACT-11`.
- Depends on: None.

**Required work:**

- [x] Record only HTTP method, safe route template, status, duration, and traceId for every route and outcome.
- [x] Remove request/response body logging, raw queries, header values, raw path identifiers, and unnecessary response buffering.
- [x] Remove raw reset-token logging immediately within this work unit, independent of deferred SMTP completion.
- [x] Inspect application, framework HTTP, Identity, EF, proxy, notification, exception, and any analytics configuration for secret exposure.
- [x] Keep structured operation metadata and durable administrative audit separate. Never treat audit requirements as permission to log secrets.

**Acceptance:**

- [x] At every enabled log level, sentinel passwords, current/new passwords, reset/access/refresh tokens, email values, and SMTP credentials do not appear.
- [x] Success, validation, auth failure, throttling, cancellation, persistence failure, and notifier failure use safe metadata paths.
- [x] HTTP logs contain route templates rather than raw identifiers. Unmatched paths use a safe fixed fallback.
- [x] Owned logger configuration cannot reintroduce raw queries, bodies, or header values. No reverse-proxy configuration is owned by this repository.
- [x] Removing logging buffers preserves streaming responses and error responses.

**Current evidence:** [RequestLoggingMiddleware.cs](../../src/Unrolld.Api/Middleware/RequestLoggingMiddleware.cs); [ConsoleNotificationService.cs](../../src/Unrolld.Business/Services/ConsoleNotificationService.cs); [ExceptionHandlingMiddleware.cs](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs); [appsettings.Development.json](../../src/Unrolld.Api/appsettings.Development.json).

## Implementation evidence

- HTTP completion events contain only `Method`, `Route`, `StatusCode`, `DurationMs`, and `TraceId`. Route metadata supplies the template. Unmatched requests use `<unmatched>`. Unknown HTTP methods use `<other>` so an extension method cannot carry a submitted secret into logs.
- The middleware does not read or replace either body stream. Its completion event also runs after failures. Client cancellation records status `499` in the log only and propagates cancellation. A started response keeps its status and stream; its failure propagates without an added error body.
- Exception events use fixed operation text and a trace ID, without exception objects or messages. Existing public business-error bodies are unchanged. IMP-15 owns the public error contract.
- Notification output states that transport is not configured and delivery did not occur. It does not include the recipient or reset token. This remains a stub, not SMTP delivery. TECH-12 remains deferred.
- Catalog, deletion, and ban operation logs exclude submitted names and identifiers. Numeric page and count metadata remains. Durable administrative audit records are not changed or replaced by these diagnostic events.
- `AddSecretSafeLogging` permits only `Unrolld.*` categories through the API logging factory. The filter gates every provider-specific rule after configuration, including configuration reloads. This suppresses framework raw-target scopes, HTTP diagnostics, Identity messages, EF/Npgsql errors, and third-party diagnostics at all levels. Both owned appsettings files also disable `Microsoft`, `System`, and `Npgsql` diagnostics. This deliberately removes framework troubleshooting detail; use the safe application completion and failure events instead. A new diagnostic category or provider needs a privacy review before it is enabled.
- `AddData` does not enable EF sensitive-data or detailed-error logging. No extra HTTP logging, custom analytics sink, or reverse-proxy access-log configuration was found in the owned application composition or Dockerfile.

### Regression coverage

- [Request middleware tests](../../tests/Unrolld.Api.Tests/Middleware/RequestLoggingMiddlewareTests.cs) check the exact structured field set, route templates, unread non-seekable requests, unchanged stream references, and escaping exceptions/cancellation.
- [Exception tests](../../tests/Unrolld.Api.Tests/Middleware/ExceptionHandlingMiddlewareTests.cs) check each mapped exception, persistence/notifier-style inner exceptions, cancellation, and started-response failures without logging exception objects.
- These checks invoke individual components directly. No HTTP host, database fixture, or extra test dependency is added. They do not prove complete HTTP, PostgreSQL, proxy, or deployment behavior.
- [Logging configuration tests](../../tests/Unrolld.Api.Tests/Helpers/SecretSafeLoggingExtensionsTests.cs) check provider overrides, configuration reload, the no-rules fallback, all levels from Trace to Critical, and the effective EF diagnostic flags.
- [Business operation tests](../../tests/Unrolld.Business.Tests/Services/SecretSafeOperationLoggingTests.cs) and [notification tests](../../tests/Unrolld.Business.Tests/Services/ConsoleNotificationServiceTests.cs) capture sentinel-bearing operation inputs independently of HTTP masking.

The Release build and 156 unit checks passed. Independent code review found no blocking security or logic issues.

### Deployment boundary

The changes implement the owned API logging policy. Unit checks cover its individual components, not complete HTTP or deployment behavior. No deployed proxy, ingress, collector, APM agent, container log driver, database-server log, or external analytics service was inspected or changed. No repository-owned reverse-proxy configuration exists to harden here. External proxy behavior therefore remains unverified, not complete. IMP-20 and IMP-26 must verify the actual deployment and each external log sink before release. A process-level exception dump or an externally added diagnostic listener is outside the API `ILogger` filter; deployment verification must check those outputs too. No production-hardening or retention-policy claim is made.