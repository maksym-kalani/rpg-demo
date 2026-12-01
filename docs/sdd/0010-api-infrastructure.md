# API infrastructure — SDD 0010

- Feature: `api-infrastructure`
- Status: Draft
- PRD: Not applicable. This document groups shared API components.
- PRD source revision: Not applicable.
- Codebase inspected at: `03f795d61eb6c68a8670176feecc1b9cdcc12426`
- Related PRDs/SDDs: [Standards](0001-project-standards.md), [Account access](0002-account-access.md), [Shared list queries](0009-shared-list-queries.md).

## Context and constraints

This document groups API composition, authentication, errors, logging, and development tools.
Story SDDs keep their own routes and business behavior.
No endpoint or security change forms part of this documentation work.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Compose services through extension methods. | The entry point stays short. | Existing `Program.cs` and registration helpers. |
| Use bearer authentication and named role policies. | The API shares authentication and endpoint role checks. | Existing auth helpers. |
| Convert typed business exceptions in middleware. | Services do not select HTTP status codes. | Existing exception middleware. |
| Apply an IP-based auth rate limit. | The policy limits auth requests before authentication. Shared IPs share a limit. | Existing rate-limit helper. |
| Keep development UI and API tools conditional. | Static test UI and Swagger do not run through their development branch in production. | Existing development helpers. |

No new infrastructure package or alternative deployment design is selected here.

## Components and data

- `AddData()` registers PostgreSQL and Identity stores.
- `AddBusiness()` registers scoped feature services and binds `JwtSettings`.
- API helpers register JWT authentication, named policies, the auth rate limit, controllers, OpenAPI, and Swagger.
- Startup applies existing database migrations before requests reach controllers.
- The HTTP pipeline uses request logging, exception handling, development tools, rate limiting, authentication, authorization, and controllers.
- Development static files include an OAuth test UI. They do not establish implemented external-login support.

## Contracts and access control

### Authentication and role policies

JWT validation checks issuer, audience, lifetime, signing key, and HMAC-SHA256.
Inbound claim mapping is disabled. Clock skew is zero.
Production startup rejects short keys and the development-key marker.
The guard measures at least 32 characters, not 32 UTF-8 bytes.

`ProblemDetailsJwtBearerEvents` requires `sub` and `stamp` claims.
It loads the account and compares the current security stamp.
It does not directly check deletion, lockout, bans, or current role membership.
Related operations must change the stamp or cancel refresh credentials where their contracts require that behavior.

| Policy | Accepted roles |
|---|---|
| `RequireAdmin` | `Admin`. |
| `RequireModerator` | `Admin`, `Moderator`. |
| `RequireUser` | `Admin`, `Moderator`, `User`. |

### Auth rate limit

The auth controller uses the named `auth` policy.
The policy permits ten requests per one-minute fixed window for each remote IP address.
There is no queue. A missing IP address uses the `unknown` partition.
Rejected requests receive HTTP 429.
There is no custom problem response handler for this rejection.

### Errors and validation

| Failure | HTTP status |
|---|---|
| Password validation or business validation. | 400. |
| Authentication failure. | 401. |
| Authorization failure. | 403. |
| Missing resource. | 404. |
| Conflict. | 409. |
| Unexpected exception. | 500 with a generic message. |

`ProblemDetailsHelper` builds `status`, `title`, `type`, and `traceId`.
Password validation adds an `errors` list.
JWT challenge and forbidden responses also use the helper.
Automatic model validation and controller results can use different framework paths.

The helper sets a problem content type, then calls `WriteAsJsonAsync` without a content-type argument.
Existing middleware tests expect `application/json`.
The code does not establish one uniform content type or body shape for every error path.

### Request logging

Information logs contain request method, path, query string, status, and elapsed time.
Debug logs include selected headers and body text.
The middleware masks `Authorization`, `Cookie`, `Set-Cookie`, `X-Api-Key`, and `X-Auth-Token`.
Its body pattern matches `password`, `token`, `secret`, `apiKey`, `accessToken`, and `refreshToken`.
The match ignores letter case but requires those field names.

It does not mask `currentPassword` or `newPassword`.
It does not sanitize query-string values.
The separate recovery notifier logs the email address and raw reset token at Information level.
The HTTP masking code does not protect that logger.
The middleware buffers the response body in memory before it copies the body to the original stream.

## Migration and rollout

This record adds no application, configuration, or database changes.
Development enables the static test UI and Swagger branches.
Production key checks remain in the authentication helper.
This document contains no real secret values or production connection strings.

## Requirements coverage and verification

No standalone business PRD applies to this shared technical topic.
Story SDDs keep their own criteria and endpoint checks.

| PRD criterion | Design section | Planned verification |
|---|---|---|
| Not applicable: exception conversion. | Errors and validation. | Check `InvokeAsync_OnException_ReturnsExpectedStatusCode`. |
| Not applicable: request logging. | Request logging. | Check header and body masking tests; add checks for the recorded gaps. |
| Not applicable: account identity. | Authentication and role policies. | Check `AuthContextTests`; add complete bearer and policy HTTP tests. |
| Not applicable: auth rate limit. | Auth rate limit. | Run HTTP checks for the window, IP grouping, and rejection. |
| Not applicable: startup composition. | Components and data. | Build the solution and check migrations with PostgreSQL. |

### Sources

- [Entry point](../../src/Unrolld.Api/Program.cs) and [pipeline helpers](../../src/Unrolld.Api/Helpers/WebApplicationExtensions.cs).
- [Authentication](../../src/Unrolld.Api/Helpers/AuthenticationExtensions.cs) and [policies](../../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs).
- [Bearer events](../../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs).
- [Rate limit](../../src/Unrolld.Api/Helpers/RateLimitingExtensions.cs).
- [Exception middleware](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs) and [error helper](../../src/Unrolld.Api/Helpers/ProblemDetailsHelper.cs).
- [Request logging](../../src/Unrolld.Api/Middleware/RequestLoggingMiddleware.cs) and [recovery notifier](../../src/Unrolld.Business/Services/ConsoleNotificationService.cs).
- [Exception tests](../../tests/Unrolld.Api.Tests/Middleware/ExceptionHandlingMiddlewareTests.cs).
- [Logging tests](../../tests/Unrolld.Api.Tests/Middleware/RequestLoggingMiddlewareTests.cs).
- [Auth-context tests](../../tests/Unrolld.Api.Tests/Helpers/AuthContextTests.cs).

These references identify existing tests. They do not assert new execution results.

### OpenAPI dependency

An earlier test run reported NU1903 for `Microsoft.OpenApi` 2.4.1.
Commit `f550ed2` updated the [API package reference](../../src/Unrolld.Api/Unrolld.Api.csproj) for `Microsoft.AspNetCore.OpenApi` to 10.0.15.
The inspected local restore graph resolves `Microsoft.OpenApi` to 2.13.0.
This observation is not a new dependency scan.

## Open questions and risks

- Password fields and recovery tokens can enter logs through the paths above.
- Query strings can contain sensitive data. Response buffering has no explicit size limit here.
- Reverse-proxy address handling can affect the rate-limit partition. This code does not establish a trusted proxy configuration.
- Role assignment does not update the role claims in existing JWTs. See [role administration](0003-role-administration.md#existing-and-new-credentials).
- Direct controller tests do not exercise middleware, model binding, or authentication.
- Identity-backed stamp behavior, rate limiting, and all error paths need complete HTTP tests.
- The application has no explicit positive-range validation for the JWT lifetime and session-limit settings.

## Implementation sequence

1. The application registers data, business, and API services.
2. Startup applies migrations.
3. Request logging wraps the request and response.
4. Exception middleware converts downstream business failures.
5. Development-only UI and API tools run when enabled by the environment.
6. The rate limiter runs before authentication and authorization.
7. Controllers call their feature services.

These steps describe existing composition. They do not authorize deployment or code changes.
