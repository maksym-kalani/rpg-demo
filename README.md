# RpgDemo

RPG campaign management API built with ASP.NET Core and PostgreSQL.

## Prerequisites

- [Nix](https://nixos.org/download) with [devenv](https://devenv.sh/getting-started/)

That's it — devenv provides .NET SDK, PostgreSQL, and Podman automatically.

## Getting started

### 1. Start services

```bash
devenv up
```

This starts PostgreSQL and the Podman socket. Run it in a separate terminal (or use `-d` for detached mode).

### 2. Enter the dev shell

In another terminal:

```bash
devenv shell
```

### 3. Restore local tools

```bash
dotnet tool restore
```

### 4. Build

```bash
dotnet build
```

### 5. Run the API

```bash
dotnet run --project src/RpgDemo.Api
```

The API starts at `http://localhost:8080`. Database migrations run automatically on startup.

### 6. Run tests

```bash
dotnet test
```

## EF Core migrations

Create a new migration:

```bash
dotnet ef migrations add MigrationName --project src/RpgDemo.Data --startup-project src/RpgDemo.Api
```

Migrations are applied automatically when the API starts.