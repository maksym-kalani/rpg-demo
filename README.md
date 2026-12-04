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

### Style policy

The style source is the [dotnet/docs `.editorconfig`](https://github.com/dotnet/docs/blob/657306b1f59a35e9bcf1d7905bd9ee02174075b6/.editorconfig)
(commit `657306b1f59a35e9bcf1d7905bd9ee02174075b6`, blob
`783b1c0ec29b86057ca5f5e86179d439bae4e30f`). This is an Unrolld profile,
not a universal Microsoft standard.

`.editorconfig` imports all C# settings and the shared .NET style and naming
settings from that snapshot. Shared whitespace settings apply to C# files.
Suggestion and refactoring levels stay unchanged except for required constant
naming, using placement, and namespace style. Encoding and legal policy
stay unchanged. Other language rules, analyzer category settings, diagnostic
exceptions, and the CA1802 API-surface setting are not imported. The shared
unused-parameter style setting is imported.

Unrolld requires spaces, Allman brace placement, outside-namespace usings,
and file-scoped namespaces. Native naming rules require PascalCase for
namespaces, types, methods, properties, events, and visible fields. Interface
names require `I` followed by PascalCase. These rules use standard Microsoft
naming configuration. PascalCase checks are stricter than initial-uppercase
checks. All constant fields require PascalCase, including nonpublic constants.
The installed SDK applies this requirement before the optional field-prefix
rules. Private nonconstant static and instance field prefixes remain suggestions.

StyleCop supplies only SA1300. Native naming checks do not check enum members,
and the installed Sonar analyzer does not reject a lowercase enum member.
SA1300 keeps this required coverage. It also checks other element names because
the rule has no enum-only scope. The category settings disable all other
StyleCop rules. SA0001 stays suppressed because XML file generation is not
required; interface documentation follows `AGENTS.md`.

Native formatting checks replace SA1027 and SA1500. Native naming checks
(IDE1006) check namespaces and members and replace SA1302 for interface names.
These native naming and whitespace rules use the CI formatter gate; editor
suggestions alone do not enforce this policy. SA1300 also fails builds.
IDE0055 is reported as `WHITESPACE` by `dotnet format`. Using placement
(IDE0065) and namespace style (IDE0161) also fail builds.

### Quality checks

`dotnet build Unrolld.sln` uses the Microsoft .NET Recommended preset and
SonarAnalyzer.CSharp default enabled rules.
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

- `CA1848` is off for C# files. Logs use direct `ILogger` calls instead of
  separate source-generated methods for each message.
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