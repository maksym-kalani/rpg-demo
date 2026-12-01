# Project standards — SDD 0001

- Feature: `project-standards`
- Status: Draft
- PRD: Not applicable. This document defines shared technical standards, not a business story.
- PRD source revision: Not applicable.
- Codebase inspected at: `03f795d61eb6c68a8670176feecc1b9cdcc12426`
- Related PRDs/SDDs: [Shared list queries](0009-shared-list-queries.md), [API infrastructure](0010-api-infrastructure.md).

## Context and constraints

This document holds the project's shared engineering conventions.
The conventions came from the existing project rules.
This document does not approve new business behavior.
Some current methods do not meet every convention. The risks section records known differences.

### Project terms

| Technical name | Meaning |
|---|---|
| PRD | Requirements for one business user story. |
| SDD | Technical design for a user story or shared technical topic. |
| API | The HTTP interface of the application. |
| DTO | A request or response data type, separate from a stored entity. |
| EF Core | The database access library that the services use. |
| Identity | The account, password, and role components from ASP.NET Core. |
| JWT | A signed access token with account and role claims. |
| refresh token | A secret that permits session renewal. |
| security stamp | An account value that permits the server to reject older access tokens. |
| middleware | A component in the HTTP request pipeline. |
| pagination | Selection of one result page and its count data. |

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Keep three project layers. | The dependency chain separates data, business logic, and HTTP behavior. | Existing solution structure. |
| Use EF Core directly in services. | This avoids a repository wrapper. It also binds services to EF Core. | Existing service convention. |
| Use explicit mappers. | Field mapping stays visible. Each change can require mapper changes. | Existing mapper convention. |
| Use typed business exceptions. | HTTP middleware owns status conversion. | Existing error convention. |
| Use named role policies. | Endpoint access stays separate from role storage. | Existing authorization convention. |
| Keep provider limits visible. | In-memory tests do not prove PostgreSQL behavior. | Existing tests and the code audit. |

## Components and data

### Solution structure

```text
Unrolld.Data <- Unrolld.Business <- Unrolld.Api
```

- `Unrolld.Data` owns entities, EF configuration, migrations, and `AppDbContext`. It contains no business logic.
- `Unrolld.Business` owns services, interfaces, DTOs, mappers, exceptions, constants, and configuration types.
- `Unrolld.Api` owns controllers, pipeline helpers, middleware, and HTTP constants.
- Dependencies follow the chain above. Reverse references are not permitted.
- Services use `AppDbContext` directly. The project has no repository or unit-of-work wrapper.
- Use EF Core LINQ for queries. Use tracked entities and `SaveChangesAsync` for writes. Do not add handwritten SQL unless the user approves an exception in the feature SDD.

### Dependency injection

- Each layer has a `ServiceCollectionExtensions` class. The data and business methods are `AddData()` and `AddBusiness()`.
- `Program.cs` composes the application with extension methods. It does not contain business logic or inline middleware.
- Business services use scoped lifetimes. API setup uses static helper classes with `Add*` and `Use*` methods.
- C# 14 `extension(Type x)` blocks group extensions for external types.
- Single-purpose helpers and entity mappers can use classic `this` extension methods.

### Entities and persistence

- Entities belong in `Data/Entities/`. They hold data and simple computed properties.
- Entity configuration belongs in separate `IEntityTypeConfiguration<T>` classes under `Data/Configurations/`.
- `ApplyConfigurationsFromAssembly(...)` loads those classes. `OnModelCreating` does not hold inline entity configuration or seed data.
- Seed rows belong in EF migrations. `Up` inserts them; `Down` removes them.
- Enums use strings with a maximum length. `RevokeReason` is an existing example.
- Domain entities use service-generated `Guid` keys. Identity accounts and roles use string keys.
- Atomic multi-step writes use database transactions. The risks section identifies current exceptions.

### Configuration

- Options classes belong in `Business/Configuration/`. Each class has a `SectionName` constant and uses `IOptions<T>`.
- `JwtSettings` is the current example.
- Tools belong in the local .NET tool manifest or `devenv.nix`. Global .NET tool installation is not permitted.

## Contracts and access control

### Controllers

- Controllers use `[ApiController]` and plural kebab-case routes, such as `api/game-systems`.
- Primary constructors inject service interfaces. Controller actions call services and select HTTP results.
- Controllers do not catch business exceptions. The exception middleware converts them to HTTP errors.
- Named policies control role access. Anonymous auth actions use `[AllowAnonymous]`.
- List actions use typed requests based on `PagedRequest` and return `PagedResponse<T>`.
- Sorting uses an allowed-field map. Client strings must not become unchecked sort expressions.
- Database actions accept `CancellationToken` under the convention. Auth actions currently differ.
- Auth actions use the named auth rate limit.

### Services

- Each service implements its own `I<Name>Service` interface. Service names use `<Name>Service`.
- Primary constructors inject dependencies.
- Use `UserManager<AppUser>.FindByIdAsync` to look up an account by ID. Use EF Core for account lists and filters.
- Business failures use typed exceptions. Normal absent-result cases can return null or false where the contract defines that behavior.
- Structured `LogDebug` messages describe operations. They use placeholders, not string interpolation.
- Comments explain security reasons and non-obvious constraints. They do not repeat routine CRUD operations.
- Transactions cover writes that must succeed together. Password change, refresh rotation, bans, and account deletion have transaction code.

### Models and mapping

- Use classes, not C# `record` types, for DTOs. Put one type per file in `Business/Models/<Feature>/`.
- Request names use `<Verb><Feature>Request`; response names use `<Feature>Response`.
- Entities and DTOs remain separate. Mapper classes belong in `Business/Mappers/`.
- Services call `.ToResponse()` or `.ToEntity()`. Controllers do not map entities.
- AutoMapper and Mapster are not project conventions.
- Requests use DataAnnotations. Field length rules should match storage limits.

### Errors

- Business exception types belong in `Business/Exceptions/`.
- HTTP middleware maps authentication, authorization, missing-resource, conflict, validation, and unexpected failures.
- User-facing messages use `StringConstants`, grouped by feature. Parameterized messages use `string.Format` placeholders.
- Unexpected errors do not expose exception details to the client.
- The shared error helper adds `traceId`. Other response paths do not all use that helper.

### Security

- JWT access tokens use HMAC-SHA256, explicit algorithm validation, disabled inbound mapping, and zero clock skew.
- Production startup checks the key's character count and rejects the development-key marker.
- Token validation compares the account's current security stamp with its token claim.
- Refresh secrets use 64 random bytes. Storage holds a SHA-256 hash, not the raw secret.
- Rotation and the active-token limit follow [account access](0002-account-access.md).
- The recognized roles are `Admin`, `Moderator`, and `User`.
- Endpoint policies control role access. Moderation also checks the target's role rank.
- Identity configuration owns password strength and failed-sign-in lockout settings.
- Request logging masks selected headers and body fields. It is not a complete secret filter.
- Production `appsettings.json` holds empty secret fields. Development values do not belong in new documentation.

### Naming

- Namespaces follow their project and feature folders. Existing controllers and middleware use `Unrolld.Controllers` and `Unrolld.Middleware`.
- Use file-scoped namespaces. Put `using` directives before the namespace.
- Interfaces start with `I`. Async method names end with `Async`.
- Existing boolean and nullable service results distinguish normal absence from business failures.

## Migration and rollout

This documentation change adds no application code or database migration.
The application applies existing migrations during startup.
Seed changes remain in migrations rather than `HasData(...)` calls.
No feature in this document authorizes a production data change.

## Requirements coverage and verification

No standalone PRD applies to these technical conventions.
Story SDDs own their business-criterion coverage.

| PRD criterion | Design section | Planned verification |
|---|---|---|
| Not applicable: layer boundaries. | Components and data. | Check project references and the solution build. |
| Not applicable: mapping and validation. | Contracts and access control. | Check mapper and request tests. Compare length rules with storage. |
| Not applicable: access and errors. | Contracts and access control. | Check policy, auth-context, and exception middleware tests. |
| Not applicable: persistence behavior. | Components and data. | Use manual PostgreSQL checks as needed for transactions, constraints, and migrations. |

### Test conventions

- Tests use xUnit and `Assert.*`, not FluentAssertions.
- NSubstitute supplies test doubles where a real in-memory implementation is not practical.
- Service tests use a fresh EF InMemory database per test instance. Test classes dispose of their contexts.
- Test folders follow source folders.
- Test names use `Method_OnCondition_DoesThat`. Test bodies use Arrange, Act, and Assert sections.
- Controller unit tests do not prove the complete HTTP pipeline.
- In-memory tests do not prove PostgreSQL transactions or query translation.
- Do not add automated PostgreSQL integration tests unless the user approves them in the feature SDD. Record any database behavior that the unit tests do not verify.

### Sources

- [API composition](../../src/Unrolld.Api/Program.cs).
- [Business registration](../../src/Unrolld.Business/ServiceCollectionExtensions.cs).
- [Data registration](../../src/Unrolld.Data/ServiceCollectionExtensions.cs).
- [Database context](../../src/Unrolld.Data/AppDbContext.cs).
- [Business tests](../../tests/Unrolld.Business.Tests/Unrolld.Business.Tests.csproj).
- [API tests](../../tests/Unrolld.Api.Tests/Unrolld.Api.Tests.csproj).

## Open questions and risks

- Auth methods lack cancellation parameters and structured operation logs.
- `AuthResponse` uses inline construction. Some auth request limits do not match storage limits.
- Password reset does not wrap all writes in one transaction.
- The production key guard counts characters, not UTF-8 bytes.
- Request masking omits `currentPassword` and `newPassword`. The recovery notifier logs the raw reset token.
- The validator rejects a JWT with an old security stamp. It does not stop a request that is already running.
- See [account access](0002-account-access.md#jwt-validation), [role assignment](0003-role-administration.md#existing-and-new-credentials), and [user deletion](0007-user-deletion.md#refresh-tokens-and-access-limits) for the source findings and remaining test gaps.
- These differences need separate code decisions. This SDD does not silently correct them or approve them.

## Implementation sequence

The current application registers data services, business services, and API services in that order.
Startup applies migrations before requests reach controllers.
Controller actions call services. Services use the data context and return mapped responses.
This record changes documentation only. It does not add implementation tasks.
