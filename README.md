# Unrolld

RPG campaign management API built with ASP.NET Core and PostgreSQL.

## Prerequisites

- [Nix](https://nixos.org/download) with [devenv](https://devenv.sh/getting-started/)

That's it — devenv provides .NET SDK and PostgreSQL automatically.

## Getting started

### 1. Start services

```bash
devenv up
```

This starts PostgreSQL. Run it in a separate terminal (or use `-d` for detached mode).

### 2. Enter the dev shell

In another terminal:

```bash
devenv shell
```

### 3. Build

```bash
dotnet build Unrolld.sln
```

### 4. Run the API

```bash
dotnet run --project src/Unrolld.Api
```

The API starts at `http://localhost:8080`. Database migrations run automatically on startup.

### 5. Run tests

```bash
dotnet test Unrolld.sln
```

## Code analysis

`dotnet build Unrolld.sln` uses the Microsoft .NET Recommended preset,
SonarAnalyzer.CSharp default enabled rules, and the selected StyleCop rules.
`Directory.Build.props` sets `AnalysisMode=Recommended` and
`TreatWarningsAsErrors=true` for all projects. Compiler and analyzer warnings
fail ordinary local builds and CI Release builds. This includes null dereference
(CS8602), infinite recursion (S2190), and identical operands (S1764).
The Microsoft preset controls Microsoft analyzers, not Sonar rules.
The Sonar NuGet package is not the full SonarQube Sonar way profile.
No SonarQube server or token is required.

Before each commit, run `dotnet format Unrolld.sln --severity error`.
CI runs `dotnet format Unrolld.sln --verify-no-changes --no-restore --severity error`.
The format gate checks error-level rules, including all required style rules.
Build warnings promoted by `TreatWarningsAsErrors` do not become error-level
format diagnostics. This command does not apply unrelated warning-level fixes.

Exceptions in `.editorconfig` have these limits:

- `CA1707` is off only for test source files. Test names use
  `Method_OnCondition_DoesThat`, as required by the project standard.
- `CA1304`, `CA1311`, and `CA1862` are off only in `GameSystemService.cs`
  and `UsersService.cs`. The existing EF search expressions use
  `ToLower().Contains()` for provider translation. A different comparison can
  change search results or fail translation. Local conversions use explicit
  `CurrentCulture`; query expressions keep their existing behavior.
- `S1186` is off only in `20260713164247_AddAppUserRoleNavigation.cs`.
  Its existing `Up` and `Down` methods contain no operations. Adding an
  operation or exception would change migration behavior. The file stays unchanged.

Body masking has a one-second regex timeout. A timeout throws; it does not
log an unmasked body.

## EF Core migrations

Create a new migration:

```bash
dotnet ef migrations add MigrationName --project src/Unrolld.Data --startup-project src/Unrolld.Api
```

Migrations are applied automatically when the API starts.

## Production environment variables

| Variable | Description | Example |
|----------|-------------|---------|
| `ConnectionStrings__DefaultConnection` | PostgreSQL connection string | `Host=db;Port=5432;Database=app;Username=api;Password=secret` |
| `Jwt__Key` | JWT signing key (min 32 bytes, must not contain "dev-key") | |