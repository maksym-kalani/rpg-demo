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

`dotnet build Unrolld.sln` runs StyleCop and SonarAnalyzer.CSharp in all projects.
The CI build uses the same rules. The error rules in `.editorconfig` include
compiler null-dereference detection (CS8602) and Sonar checks for infinite
recursion (S2190) and identical operands (S1764).
Advisory Sonar findings remain build warnings.
No SonarQube server or token is required.

Before each commit, run `dotnet format Unrolld.sln --severity error`.
CI runs `dotnet format Unrolld.sln --verify-no-changes --no-restore --severity error`.
The format gate checks error-level rules, including all required style rules.
It does not apply fixes for advisory Sonar warnings.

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