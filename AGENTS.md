# AGENTS.md

Rules extracted from the current state of this repository. This is a curated
codebase — deviations from these patterns should be treated as bugs, not as
stylistic freedom. When in doubt, grep for a precedent in the existing code
before inventing a new pattern.

## Environment

- devenv (Nix) provides the .NET SDK, Postgres, and Podman. The user is already inside the devenv shell — run commands directly, no `devenv shell --` prefix needed.
- Rider is the IDE, launched from within the devenv shell.
- `dotnet-ef` is a local tool (declared in `dotnet-tools.json`); run `dotnet tool restore` to set it up. Never install it globally.

## Solution structure

Three projects, strict one-way dependency chain:

```
Unrolld.Data  <-  Unrolld.Business  <-  Unrolld.Api
```

- **Unrolld.Data** — `AppDbContext`, entities, `IEntityTypeConfiguration<T>` configs, EF migrations. No business logic.
- **Unrolld.Business** — services, interfaces, DTOs (`Models/`), mappers, exceptions, constants, config option classes. Depends on Data (uses `AppDbContext` and entities directly from services — no repository layer).
- **Unrolld.Api** — controllers, ASP.NET pipeline wiring (`Program.cs`, `Helpers/`, `Middleware/`), constants that are purely HTTP-shaped (e.g. `RfcTypes`).

Never add a reverse reference (e.g. Data referencing Business, or Business referencing Api types).

## Dependency injection

- Each project owns a `ServiceCollectionExtensions.cs` with one extension method: `AddData()`, `AddBusiness()`. `Program.cs` only calls these plus API-specific `Add*`/`Use*` extensions (`AddJwtAuthentication`, `AddAuthorizationPolicies`, `AddAuthRateLimiting`, `UseAppMiddleware`, `ApplyMigrations`, `UseSwaggerInDevelopment`).
- `Program.cs` stays a thin composition list — no inline configuration, no inline middleware lambdas beyond the extension calls.
- All services registered `AddScoped`.
- New cross-cutting API setup (auth, rate limiting, swagger, etc.) gets its own static extension class in `Api/Helpers/`, named `<Thing>Extensions`, exposing `Add<Thing>()` / `Use<Thing>()`.
- New C# 14 `extension(Type x) { ... }` blocks are used for extension methods over framework types you don't own (see `WebApplicationExtensions`). Use this form when adding multiple related extension methods on the same external type; use classic `this T x` extension methods for mappers and single-purpose helpers (see `GameSystemMapper`).

## Controllers

- `[ApiController]`, `[Route("api/<plural-kebab-resource>")]` (e.g. `api/game-systems`, `api/auth`, `api/admin`).
- Primary constructor injection of the single service interface the controller needs: `public class FooController(IFooService service) : ControllerBase`.
- Controllers are thin: call the service, translate `null`/`bool` results to `NotFound()`/`NoContent()`, nothing else. No try/catch — business exceptions are translated to `ProblemDetails` by `ExceptionHandlingMiddleware`.
- `[Authorize(Policy = AppPolicies.Require<Role>)]` at the controller level; `[AllowAnonymous]` per-action for public endpoints (register/login/refresh/forgot-password/reset-password).
- List endpoints bind a `<Feature>QueryRequest : PagedRequest` (`Business/Models/Common/`) via `[FromQuery]` and return `PagedResponse<TResponse>`. Filters are typed optional properties on the derived request; sorting goes through a `SortMap<TEntity>` allowlist and `IQueryable.ToPagedResponseAsync(...)` (`Business/Services/PagedQueryExtensions.cs`). Never return a flat `List<T>` from a collection endpoint, never sort by a raw client-supplied string, and never exceed `PagedRequest.MaxPageSize`.
- `CancellationToken` is a parameter on every controller/service async method that hits the DB.
- Auth endpoints carry `[EnableRateLimiting(RateLimitingExtensions.AuthPolicy)]` at the controller level.

## Services

- Concrete class implements one interface from `Business/Interfaces/`, named `I<Name>Service` / `<Name>Service`.
- Primary constructor injection, e.g. `public class GameSystemService(AppDbContext context, ILogger<GameSystemService> logger) : IGameSystemService`.
- Services talk to `AppDbContext` directly — **no repository/unit-of-work abstraction**. Do not introduce one.
- Business-rule failures throw typed exceptions (see below), never return error codes or tuples.
- `LogDebug` around the start/outcome of each operation, with structured placeholders (`logger.LogDebug("Retrieving game system {Id}", id)`), not string interpolation.
- Multi-step writes that must be atomic (password change, token rotation) wrap in `await using var transaction = await dbContext.Database.BeginTransactionAsync();` and `CommitAsync()` explicitly.
- Security-sensitive comments explain *why*, not what (see token-rotation/reuse-detection comments in `AuthService`) — follow that bar, don't over-comment routine CRUD.

## Models / DTOs

- API request/response types live in `Business/Models/<Feature>/`, one file per type, named `<Verb><Feature>Request` / `<Feature>Response`.
- DTOs are separate from entities; mapping happens only in `Business/Mappers/` via `.ToResponse()` / `.ToEntity()` extension methods, one static mapper class per entity (`GameSystemMapper`). Never map inline in a service or controller.
- No auto-mapping libraries (AutoMapper, Mapster, etc.) — manual mapping only. Mapping is invoked from the service layer (the service calls `.ToResponse()`); controllers never touch entities.
- Validation is `System.ComponentModel.DataAnnotations` on request models (`[Required]`, `[MaxLength]`, `[EmailAddress]`, `[MinLength]`) — mirror the `[MaxLength]` used on the entity property.

## Entities & EF Core

- Entities in `Data/Entities/`, plain classes, no behavior beyond simple computed properties (`RefreshToken.IsActive`).
- Table/column configuration goes in a dedicated `IEntityTypeConfiguration<T>` class under `Data/Configurations/`, applied via `builder.ApplyConfigurationsFromAssembly(...)` in `AppDbContext.OnModelCreating`. Do not configure entities inline in `OnModelCreating` and do not use `HasData(...)` in `OnModelCreating`.
- **Seed data goes in its own EF migration** (`migrationBuilder.InsertData(...)` in `Up`, matching `DeleteData(...)` in `Down`), not in `OnModelCreating`. See `SeedRoles`, `SeedAdminUser`.
- Enums stored as strings via `.HasConversion<string>().HasMaxLength(n)` (see `RevokeReason` on `RefreshToken`), not as ints.
- `Guid` primary keys, generated in the service (`Guid.NewGuid()`), not by the database.
- Migrations run automatically on startup (`app.ApplyMigrations()` → `db.Database.Migrate()`), never applied manually against a running deployment.

## Errors

- Business/domain failures are custom exceptions in `Business/Exceptions/`, one per failure kind: `NotFoundException`, `ConflictException`, `AuthenticationException`, `AuthorizationException`, `BusinessValidationException`, `PasswordValidationException` (carries `Errors` list). Prefer a primary-constructor one-liner (`public class NotFoundException(string message) : Exception(message);`) unless the exception needs extra state.
- `ExceptionHandlingMiddleware` is the single place that maps exception type → HTTP status + `ProblemDetails` (via `ProblemDetailsHelper.WriteAsync`). Never write ad-hoc `StatusCode(...)` error responses from a controller for a condition that already has an exception type — throw instead.
- All error messages are constants in `Business/Constants/StringConstants.cs`, grouped by feature with a `// Comment` header per group; parameterized via `string.Format` placeholders (`"User '{0}' not found."`). No inline string literals for user-facing error text.
- Unhandled exceptions fall through to a generic 500 with `StringConstants.InternalError` — never leak exception details to the client.
- Every error response includes a `traceId` extension (`Activity.Current?.Id ?? context.TraceIdentifier`) for correlation with logs.

## Security

- JWT auth: HMAC-SHA256, `MapInboundClaims = false`, explicit `ValidAlgorithms`, `ClockSkew = TimeSpan.Zero`. Production startup throws if the JWT key is short (<32 bytes) or looks like the dev key (`"dev-key"` substring) — keep that guard when touching `AuthenticationExtensions`.
- Every access token carries a security-stamp claim (`StringConstants.SecurityStampClaim`); `ProblemDetailsJwtBearerEvents.TokenValidated` rejects tokens whose stamp doesn't match the current `AppUser.SecurityStamp`. Any action that should invalidate all outstanding JWTs (password change/reset) must go through `UserManager` calls that bump the security stamp.
- Refresh tokens: random 64-byte token, only the SHA-256 hash is persisted (`HashToken`), rotated on every refresh, reuse of a rotated token revokes all active sessions for that user (`RevokeReason.SecurityRevocation`). Max active sessions per user is capped (`JwtSettings.MaxActiveSessionsPerUser`), oldest sessions evicted first.
- Role model is fixed: `Admin > Moderator > User` (`AppRoles`), enforced via named authorization policies (`AppPolicies.RequireAdmin/RequireModerator/RequireUser`) applied at the controller level. Don't check roles ad hoc inside a service/controller — add a policy.
- Password policy and lockout are centralized in `Unrolld.Data.ServiceCollectionExtensions` (`IdentityOptions`) — don't duplicate password rules elsewhere.
- Auth endpoints are rate-limited (`RateLimitingExtensions.AuthPolicy`, fixed window, per-IP). Apply the same policy to any new unauthenticated, abuse-prone endpoint.
- `RequestLoggingMiddleware` redacts sensitive headers (`Authorization`, `Cookie`, `Set-Cookie`, `X-Api-Key`, `X-Auth-Token`) and sensitive JSON body fields (`password`, `token`, `secret`, `apiKey`, `accessToken`, `refreshToken`) before logging at Debug level. Extend the `SensitiveHeaders`/`SensitiveBodyFieldsPattern` set rather than adding new logging that could leak secrets.
- Connection strings and secrets live in `appsettings.Development.json`; `appsettings.json` ships empty placeholders (`"Key": ""`, `"DefaultConnection": ""`).

## Naming

- Namespaces: `Unrolld.Data`, `Unrolld.Data.Entities`, `Unrolld.Data.Configurations`, `Unrolld.Business`, `Unrolld.Business.Interfaces`, `Unrolld.Business.Services`, `Unrolld.Business.Models.<Feature>`, `Unrolld.Business.Mappers`, `Unrolld.Business.Exceptions`, `Unrolld.Business.Constants`, `Unrolld.Business.Configuration`, `Unrolld.Api.Helpers`, `Unrolld.Middleware`, `Unrolld.Controllers` (note: controllers/middleware use the shorter `Unrolld.Controllers`/`Unrolld.Middleware`, not `Unrolld.Api.Controllers`).
- File-scoped namespaces everywhere, `using` directives before the namespace.
- Interfaces `I<Name>`, async methods suffixed `Async`, boolean-/nullable-returning delete/update methods return `bool`/`T?` rather than throwing when "not found" is a normal, expected outcome for that operation (contrast with auth flows, where "not found" throws).

## Git conventions

### Commit and PR titles

- Use Conventional Commits: `type(scope): short English description`. The scope is optional; omit it when no single area fits.
- Choose the type by the purpose of the change, not the file extension:

  | Type | Purpose |
  | --- | --- |
  | `feat` | New feature or capability |
  | `fix` | Bug or security fix |
  | `refactor` | Restructuring without behavior changes |
  | `perf` | Performance or resource-use improvement |
  | `docs` | Documentation only |
  | `test` | Tests only |
  | `style` | Formatting only, not visual UI changes |
  | `build` | Build or packaging mechanism |
  | `ci` | CI/CD pipelines |
  | `chore` | Routine maintenance, dependency or lock updates |
  | `revert` | Reverting an earlier change |

- A dependency update that fixes a specific failure is `fix`, not automatically `chore`.
- Use the narrowest meaningful, consistent scope: a component such as `auth`, `users`, `bans`, or `game-systems`; `deps` for cross-cutting dependency changes.
- Use `!` only for an incompatibility requiring consumer adaptation, not a large diff or a deployment. Explain the break and migration in the body.
- Examples: `fix(auth): reject expired refresh tokens`, `chore(deps): update NuGet packages`, `docs: document naming conventions`.

### No agent signatures in commits

- Coding agents must not add their own names, signatures, credits, or attribution to commit subjects or bodies, including merge and squash commit messages.
- Do not add agent attribution such as `Co-authored-by`, `Signed-off-by`, or `Generated by` trailers. Preserve legitimate human authorship and attribution; do not set an agent as the Git author or committer.

### Branch names

- Name new work branches `type/short-kebab-case-description`, using the same purpose-based types as commit titles.
- Use lowercase English words and include the component when it clarifies the change: `fix/auth-refresh-token-expiry`, `feat/users-public-profile`, `docs/git-naming-conventions`.
- Keep names descriptive and free of spaces, personal prefixes, and agent or tool names. Leave automation-managed branch names unchanged.

### PR descriptions

- Write a short, self-contained English body, normally one to three bullets describing the actual technical changes. Add a reason or migration caveat only when needed to understand or use the change.
- Run the relevant validation before opening the PR. Do not add routine Verification/Test Plan sections, test checklists, command transcripts, or repeated non-goals to the description.
- Disclose substantive risks and validation blockers; brevity must not hide an unmet required check. Follow any required repository contribution fields.
- Keep private conversation context out of PR descriptions and commit messages: describe the resulting change, not user instructions, screenshots, personal preferences, task history, agent orchestration, or local evidence paths.

## Testing

- xUnit, `Assert.*` directly — **no FluentAssertions** (it's a paid library).
- NSubstitute for mocks (`Substitute.For<IThing>()`), only when a real in-memory implementation isn't practical (controllers mock the service interface; services under test use a real in-memory `AppDbContext` instead of mocking it).
- EF Core InMemory provider per test class, one fresh `Guid.NewGuid().ToString()` database per test class instance, disposed via `IDisposable`.
- Test project/folder structure mirrors source: `tests/Unrolld.Business.Tests/Services/...`, `tests/Unrolld.Business.Tests/Mappers/...`, `tests/Unrolld.Api.Tests/Controllers/...`, `tests/Unrolld.Api.Tests/Middleware/...`.
- Test naming: `Method_OnCondition_DoesThat` (e.g. `LoginAsync_OnLockedOutAccount_ThrowsWithLockoutMessage`).
- Arrange/Act/Assert comments inside each test body.

## Config

- Options bound via `IOptions<T>` from a dedicated class in `Business/Configuration/` with a `SectionName` const (see `JwtSettings`).
- Don't install global dotnet tools — use the local tool manifest (`dotnet-tools.json`) or `devenv.nix`.

## Spec-driven development

- Follow [the specification lifecycle](docs/features/README.md) for non-trivial features and changes to product behavior or architecture. Store each feature's product requirements in `docs/features/<feature-slug>/prd.md` and technical design in `sdd.md` beside it.
- PRDs contain business/product behavior only: users, scope, scenarios, rules and stable, observable acceptance criteria. SDDs own architectural decisions, data/API contracts, trade-offs, verification strategy and implementation sequence. Do not introduce new product requirements in an SDD.
- Run one explicitly requested workflow at a time: [prepare PRD](docs/workflows/feature-prd.md), [prepare SDD](docs/workflows/feature-sdd.md), or [implement](docs/workflows/feature-implement.md). Finish at the workflow's boundary; generating a document does not authorize the next phase.
- Require separate, explicit human approval of the PRD and SDD at recorded Git revisions. Before design or implementation, verify the relevant approval evidence and unchanged file contents. A status label, merged documentation or passing checks alone is not approval. Never self-approve or silently rewrite the specifications to match implementation.
- Keep `docs/user-stories.md` as the sole product Kanban board, with specification links, document review statuses, approval evidence and delivery/verification evidence. Do not require a separate `tasks.md`; implementation tasks belong in the SDD.
- Treat `docs/plans/` as legacy reference, not approved specifications. Preserve historical links and migrate a plan through both review gates when its feature is resumed; do not bulk-convert or retroactively claim approval.
- Shared engineering rules in this file remain authoritative. If a feature needs to change them, propose that change explicitly rather than overriding them in its SDD.