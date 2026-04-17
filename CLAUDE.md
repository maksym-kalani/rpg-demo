# Project conventions

## Environment
- devenv (Nix) provides .NET SDK, Postgres, Podman — user is already in devenv shell, run commands directly (no `devenv shell --` prefix)
- Rider is the IDE, launched from devenv shell
- dotnet-ef is installed as a local tool (`dotnet tool restore` to set up)

## Architecture
- **RpgDemo.Data** — EF Core DbContext, entities, migrations
- **RpgDemo.Business** — services, interfaces, models, mappers; depends on Data
- **RpgDemo.Api** — controllers, Program.cs; depends on Business and Data
- Each project has a `ServiceCollectionExtensions.cs` with `.AddData()` / `.AddBusiness()` extension methods — all DI registrations live in the corresponding project, not in Program.cs

## Coding style
- Manual mapping via extension methods (e.g. `.ToApiModel()`, `.ToEntity()`) in `Mappers/` folder — no auto-mapping libraries
- API models are separate from DB entities, mapped at the service level
- Primary constructor injection for services and controllers
- REST controllers use plural resource names (e.g. `GameSystemsController` → `/api/game-systems`)
- Connection strings go in `appsettings.Development.json`, not just env vars

## Testing
- xUnit, no FluentAssertions (paid)
- NSubstitute for mocking (when needed)
- In-memory EF Core provider for service tests
- Test naming: `Method_OnCondition_DoesThat`
- Test files organized in folders mirroring source (e.g. `Services/`, `Mappers/`)

## Config
- Don't install global dotnet tools — use local tool manifest or devenv.nix
- Migrations run on app startup via `db.Database.Migrate()`