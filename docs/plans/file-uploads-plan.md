# File Uploads Feature — Implementation Plan

## Goal

Support four categories of uploaded files:

| Category | Attached to | Cardinality | Read access |
|----------|-------------|-------------|-------------|
| Profile picture | `AppUser` (self) | one per user, replace on upload | public |
| Game system icon | `GameSystem` | one per system, replace on upload | public |
| Game system background | `GameSystem` | one per system, replace on upload | public |
| Game file (docs/PDFs) | `GameSystem` | many per system | authenticated |

## Decisions (confirmed with the user)

- **Storage: local filesystem** behind an `IFileStorage` abstraction
  (`LocalFileStorage`), root path from config. Cloud/S3 can be swapped in later
  without touching services. Rejected: MinIO (extra infra for a demo), Postgres
  `bytea` (bloats the DB, poor fit for 50 MB files).
- **Game files are documents/PDFs, ≤ 50 MB.** PDF-only allowlist initially
  (magic bytes `%PDF`); the allowlist is a constant table, trivially extensible.
  At ≤ 50 MB, standard `IFormFile` binding is fine (ASP.NET buffers large
  bodies to temp disk itself) — no custom multipart streaming.
- **Images public, game files auth-only.** Image GETs are `[AllowAnonymous]`
  with `ETag` + `Cache-Control: public`; game file download/list require
  `RequireUser`.
- **Validate only, no image processing.** Checks: size cap per category,
  extension allowlist, declared `Content-Type` allowlist, and **magic-byte
  sniffing** — all three must agree. Original bytes stored untouched. No
  ImageSharp dependency.

## Decisions (from repo conventions)

- **Upload/delete authorization**: profile picture — the authenticated user,
  self only (no admin override endpoint). Game-system assets — `RequireUser`,
  matching `GameSystemsController`, which already lets any authenticated user
  create/update/delete game systems. If game systems get an admin gate later,
  these endpoints inherit the same policy change.
- **Files are served through controller actions, not `UseStaticFiles`** on the
  upload root: keeps auth on game files, lets us set `Content-Disposition`
  with the original filename, and never exposes storage paths. The
  `File(stream, contentType, lastModified, entityTag)` overload gives free
  `304 Not-Modified` handling.
- **Client filenames never touch the disk.** On-disk name is
  `{category}/{Guid}` (extension-less); the original filename lives only in
  the DB and is emitted via `Content-Disposition` on download. This removes
  path traversal / weird-character concerns by construction; `LocalFileStorage`
  still asserts the resolved path stays under the root as defense in depth.
- **Single-slot replace semantics** (profile picture, icon, background): write
  the new disk file → insert new row + delete old row → `SaveChanges` → only
  then best-effort delete the old disk file. A crash mid-sequence can orphan a
  disk file but never dangle a DB row pointing at nothing. Orphan sweep is out
  of scope.
- **`GameSystem.CoverImageUrl` stays untouched** — it's a URL string, a
  different mechanism. Consolidating it into the background asset is out of
  scope (note: `docs/plans/soft-delete-plan.md` also touches `GameSystem`; whichever
  lands second rebases its migration).
- **One new table (`StoredFiles`) for all categories** rather than
  per-category tables or FK columns on `AppUser`/`GameSystem` — one metadata
  shape, one mapper, uniqueness enforced by partial indexes.
- **New DB rows use the existing envelope rules**: the game-file list endpoint
  binds a `StoredFileQueryRequest : PagedRequest`, sorts via `SortMap<StoredFile>`,
  returns `PagedResponse<FileResponse>` (never a flat list).
- **Failures** reuse `BusinessValidationException` (400) for invalid uploads
  and `NotFoundException`/`null` translation for missing files; messages go in
  `StringConstants` (see Step 2).

## Data model

### `src/RpgDemo.Data/Entities/FileCategory.cs` (new)

```csharp
namespace RpgDemo.Data.Entities;

public enum FileCategory
{
    ProfilePicture,
    GameSystemIcon,
    GameSystemBackground,
    GameFile
}
```

### `src/RpgDemo.Data/Entities/StoredFile.cs` (new)

```csharp
namespace RpgDemo.Data.Entities;

public class StoredFile
{
    public Guid Id { get; set; }

    public FileCategory Category { get; set; }

    public string FileName { get; set; } = string.Empty;      // original client name, download only
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string StoragePath { get; set; } = string.Empty;   // relative to FileStorageSettings.RootPath

    public string? OwnerUserId { get; set; }                  // set for ProfilePicture
    public AppUser? OwnerUser { get; set; }

    public Guid? GameSystemId { get; set; }                   // set for the three game-system categories
    public GameSystem? GameSystem { get; set; }

    public string? UploadedByUserId { get; set; }             // audit; SetNull on user deletion
    public AppUser? UploadedByUser { get; set; }

    public DateTime CreatedAt { get; set; }
}
```

### `src/RpgDemo.Data/Configurations/StoredFileConfiguration.cs` (new)

`IEntityTypeConfiguration<StoredFile>` (separate file per repo rule):

- `Category` → `.HasConversion<string>().HasMaxLength(30)` (enum-as-string,
  matches `RevokeReason`).
- `FileName` → `HasMaxLength(255)`, required. `ContentType` →
  `HasMaxLength(100)`, required. `StoragePath` → `HasMaxLength(500)`, required.
- `OwnerUserId` → FK to `AspNetUsers`, **cascade** (deleting a user drops their
  avatar row). `GameSystemId` → FK to `GameSystems`, **cascade**.
  `UploadedByUserId` → FK to `AspNetUsers`, **SetNull**.
- Partial **unique** index on `OwnerUserId` with
  `HasFilter("\"Category\" = 'ProfilePicture'")` — one avatar per user.
- Partial **unique** index on `(GameSystemId, Category)` with
  `HasFilter("\"Category\" IN ('GameSystemIcon', 'GameSystemBackground')")` —
  one icon + one background per system (game files excluded, they're many).
- Plain index on `(GameSystemId, Category)` for the game-file list query.

The replace logic in the services is the primary enforcement; these indexes
are the concurrency backstop.

`AppDbContext`: add `public DbSet<StoredFile> StoredFiles => Set<StoredFile>();`.

**Migration**: `dotnet ef migrations add AddStoredFilesTable --project src/RpgDemo.Data --startup-project src/RpgDemo.Api` (local tool; `dotnet tool restore` first if needed). No seed data.

## Endpoints

| Method + route | Auth | Body / returns |
|---|---|---|
| `PUT api/profile-pictures` | RequireUser (self) | multipart `file` → `200 FileResponse` |
| `GET api/profile-pictures/{userId}` | anonymous | image bytes, `ETag`, `Cache-Control: public, max-age=3600`; `404` if none |
| `DELETE api/profile-pictures` | RequireUser (self) | `204` / `404` |
| `PUT api/game-systems/{id}/icon` | RequireUser | multipart `file` → `200 FileResponse` |
| `GET api/game-systems/{id}/icon` | anonymous | image bytes (same caching) |
| `DELETE api/game-systems/{id}/icon` | RequireUser | `204` / `404` |
| `PUT api/game-systems/{id}/background` | RequireUser | same as icon |
| `GET api/game-systems/{id}/background` | anonymous | same as icon |
| `DELETE api/game-systems/{id}/background` | RequireUser | `204` / `404` |
| `POST api/game-systems/{id}/files` | RequireUser | multipart `file` → `201 FileResponse` + Location |
| `GET api/game-systems/{id}/files` | RequireUser | `PagedResponse<FileResponse>` (`StoredFileQueryRequest`) |
| `GET api/game-systems/{id}/files/{fileId}` | RequireUser | PDF stream, `Content-Disposition: attachment; filename=<original>` |
| `DELETE api/game-systems/{id}/files/{fileId}` | RequireUser | `204` / `404` |

Unknown `{id}` → `NotFoundException` from the service. Missing/invalid file
part → `BusinessValidationException`.

---

## Implementation steps

### Step 1 — Data layer

Add `FileCategory`, `StoredFile`, `StoredFileConfiguration`, the `DbSet`, and
the `AddStoredFilesTable` migration as specified under **Data model**.

### Step 2 — `StringConstants` additions

`src/RpgDemo.Business/Constants/StringConstants.cs` — new group:

```csharp
    // File uploads
    public const string FileMissing = "No file was provided.";
    public const string FileTooLarge = "The file exceeds the maximum allowed size of {0} bytes.";
    public const string UnsupportedFileType = "File type is not allowed here. Allowed: {0}.";
    public const string FileNotFound = "The requested file was not found.";
```

(Grep for an existing "game system not found" constant and reuse it for
unknown `{id}`; add one to the Game systems group if none exists.)

### Step 3 — Settings

**New** `src/RpgDemo.Business/Configuration/FileStorageSettings.cs`:

```csharp
namespace RpgDemo.Business.Configuration;

public class FileStorageSettings
{
    public const string SectionName = "FileStorage";

    public string RootPath { get; set; } = string.Empty;
    public long MaxProfilePictureBytes { get; set; } = 5 * 1024 * 1024;
    public long MaxIconBytes { get; set; } = 1 * 1024 * 1024;
    public long MaxBackgroundBytes { get; set; } = 10 * 1024 * 1024;
    public long MaxGameFileBytes { get; set; } = 50 * 1024 * 1024;
}
```

**Edit** `src/RpgDemo.Api/appsettings.json` — add
`"FileStorage": { "RootPath": "" }` (placeholder, like the connection string).
**Edit** `appsettings.Development.json` — `"RootPath": "uploads"` (relative
paths resolve against the content root in `LocalFileStorage`). Add `uploads/`
to `.gitignore`.

### Step 4 — Storage abstraction

**New** `src/RpgDemo.Business/Interfaces/IFileStorage.cs`:

```csharp
namespace RpgDemo.Business.Interfaces;

public interface IFileStorage
{
    Task SaveAsync(string relativePath, Stream content, CancellationToken cancellationToken);
    Stream? OpenRead(string relativePath);
    void Delete(string relativePath);
}
```

**New** `src/RpgDemo.Business/Services/LocalFileStorage.cs`:

```csharp
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RpgDemo.Business.Configuration;
using RpgDemo.Business.Interfaces;

namespace RpgDemo.Business.Services;

public class LocalFileStorage(
    IOptions<FileStorageSettings> settings,
    ILogger<LocalFileStorage> logger) : IFileStorage
{
    private readonly string _root = Path.GetFullPath(settings.Value.RootPath);

    public async Task SaveAsync(string relativePath, Stream content, CancellationToken cancellationToken)
    {
        var fullPath = ResolveSafe(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using var target = File.Create(fullPath);
        await content.CopyToAsync(target, cancellationToken);
    }

    public Stream? OpenRead(string relativePath)
    {
        var fullPath = ResolveSafe(relativePath);
        return File.Exists(fullPath) ? File.OpenRead(fullPath) : null;
    }

    public void Delete(string relativePath)
    {
        var fullPath = ResolveSafe(relativePath);

        // Best-effort: a missing physical file must not fail the operation
        // that already committed its DB state.
        try
        {
            File.Delete(fullPath);
        }
        catch (IOException ex)
        {
            logger.LogWarning(ex, "Failed to delete stored file {Path}", relativePath);
        }
    }

    // Paths are server-generated (category/guid), so escaping the root should
    // be impossible — this guard is defense in depth, not input validation.
    private string ResolveSafe(string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_root, relativePath));
        if (!fullPath.StartsWith(_root, StringComparison.Ordinal))
            throw new InvalidOperationException($"Path '{relativePath}' escapes the storage root.");

        return fullPath;
    }
}
```

### Step 5 — Validation ops (static)

**New** `src/RpgDemo.Business/Services/FileValidationOps.cs` — pure static
class (repo preference; no dependencies). One allowlist table per category:

```csharp
using Microsoft.AspNetCore.Http;
using RpgDemo.Business.Constants;
using RpgDemo.Business.Exceptions;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Services;

internal static class FileValidationOps
{
    private sealed record AllowedType(string Extension, string ContentType, byte[][] MagicPrefixes);

    private static readonly AllowedType[] ImageTypes =
    [
        new(".png", "image/png", [[0x89, 0x50, 0x4E, 0x47]]),
        new(".jpg", "image/jpeg", [[0xFF, 0xD8, 0xFF]]),
        new(".jpeg", "image/jpeg", [[0xFF, 0xD8, 0xFF]]),
        new(".webp", "image/webp", [[0x52, 0x49, 0x46, 0x46]])   // "RIFF"; bytes 8-11 must be "WEBP", checked below
    ];

    private static readonly AllowedType[] DocumentTypes =
    [
        new(".pdf", "application/pdf", [[0x25, 0x50, 0x44, 0x46]])  // "%PDF"
    ];

    public static AllowedType[] TypesFor(FileCategory category) =>
        category == FileCategory.GameFile ? DocumentTypes : ImageTypes;

    /// <summary>
    /// Throws BusinessValidationException unless the file is non-empty, within
    /// maxBytes, and its extension, declared content type, and leading magic
    /// bytes all agree on one allowed type. Returns the matched content type.
    /// </summary>
    public static async Task<string> ValidateAsync(
        IFormFile? file, FileCategory category, long maxBytes, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
            throw new BusinessValidationException(StringConstants.FileMissing);

        if (file.Length > maxBytes)
            throw new BusinessValidationException(string.Format(StringConstants.FileTooLarge, maxBytes));

        var types = TypesFor(category);
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        var match = types.FirstOrDefault(t =>
            t.Extension == extension &&
            string.Equals(t.ContentType, file.ContentType, StringComparison.OrdinalIgnoreCase));

        if (match is null || !await MatchesMagicBytesAsync(file, match, cancellationToken))
            throw new BusinessValidationException(string.Format(
                StringConstants.UnsupportedFileType,
                string.Join(", ", types.Select(t => t.Extension).Distinct())));

        return match.ContentType;
    }

    private static async Task<bool> MatchesMagicBytesAsync(
        IFormFile file, AllowedType type, CancellationToken cancellationToken)
    {
        var header = new byte[12];
        await using var stream = file.OpenReadStream();
        var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);

        var prefixMatched = type.MagicPrefixes.Any(p =>
            read >= p.Length && header.AsSpan(0, p.Length).SequenceEqual(p));

        if (!prefixMatched)
            return false;

        // WebP: RIFF container must actually declare WEBP at offset 8.
        return type.Extension != ".webp" ||
               (read >= 12 && "WEBP"u8.SequenceEqual(header.AsSpan(8, 4)));
    }
}
```

### Step 6 — DTOs, query request, mapper

`src/RpgDemo.Business/Models/Files/` (new folder, one file per type):

`FileResponse.cs`:

```csharp
namespace RpgDemo.Business.Models.Files;

public class FileResponse
{
    public Guid Id { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public string Category { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
```

`StoredFileQueryRequest.cs` — `: PagedRequest`, no extra filters initially
(category/system come from the route). Sorting allowlist via
`SortMap<StoredFile>`: `fileName`, `sizeBytes`, `createdAt` (default
`createdAt` desc) — mirror `GameSystemQueryRequest` + its sort map.

`FileDownload.cs` — service→controller transfer shape (not serialized):

```csharp
namespace RpgDemo.Business.Models.Files;

public sealed record FileDownload(Stream Content, string ContentType, string FileName, Guid FileId, DateTime CreatedAt);
```

**New** `src/RpgDemo.Business/Mappers/StoredFileMapper.cs` — classic
`.ToResponse()` extension (`Category` via `.ToString()`), matching
`GameSystemMapper`.

### Step 7 — Services

Two services, one per controller (repo rule), sharing `IFileStorage` +
`FileValidationOps` + a small shared internal helper for the write/replace
sequence.

**New** `src/RpgDemo.Business/Services/StoredFileOps.cs` (internal static) —
the shared upload/replace/delete core so the two services stay thin:

```csharp
// SaveNewAsync: validate → build StoredFile row (Guid id,
//   StoragePath = $"{category-kebab}/{id}") → storage.SaveAsync →
//   dbContext.StoredFiles.Add → SaveChangesAsync; on SaveChanges failure,
//   best-effort storage.Delete of the new path, rethrow.
// ReplaceSingleSlotAsync: load existing row for the slot (owner+category or
//   gameSystem+category) → SaveNewAsync for the new file, removing the old
//   row in the same SaveChanges → after success, storage.Delete(old path).
// DeleteAsync: remove row → SaveChanges → storage.Delete(path); returns
//   false when no row exists (bool contract, matches repo convention for
//   expected not-found on delete).
```

**New** `IProfilePictureService` / `ProfilePictureService`:

```csharp
public interface IProfilePictureService
{
    Task<FileResponse> UploadAsync(ClaimsPrincipal userPrincipal, IFormFile file, CancellationToken ct);
    Task<FileDownload?> GetAsync(string userId, CancellationToken ct);
    Task<bool> DeleteAsync(ClaimsPrincipal userPrincipal, CancellationToken ct);
}
```

`UploadAsync` resolves the acting user from the JWT `Sub` claim (same
`GetUserId()` helper `AuthService` uses — the target is never a contract
field), validates with `MaxProfilePictureBytes`, then
`ReplaceSingleSlotAsync`. `GetAsync` returns `null` → controller `404`.
`LogDebug` start/outcome per repo logging convention.

**New** `IGameSystemAssetService` / `GameSystemAssetService`:

```csharp
public interface IGameSystemAssetService
{
    Task<FileResponse> UploadSlotAsync(Guid gameSystemId, FileCategory category, ClaimsPrincipal user, IFormFile file, CancellationToken ct);   // icon | background
    Task<FileDownload?> GetSlotAsync(Guid gameSystemId, FileCategory category, CancellationToken ct);
    Task<bool> DeleteSlotAsync(Guid gameSystemId, FileCategory category, CancellationToken ct);

    Task<FileResponse> AddGameFileAsync(Guid gameSystemId, ClaimsPrincipal user, IFormFile file, CancellationToken ct);
    Task<PagedResponse<FileResponse>> GetGameFilesAsync(Guid gameSystemId, StoredFileQueryRequest request, CancellationToken ct);
    Task<FileDownload?> GetGameFileAsync(Guid gameSystemId, Guid fileId, CancellationToken ct);
    Task<bool> DeleteGameFileAsync(Guid gameSystemId, Guid fileId, CancellationToken ct);
}
```

Every method first verifies the game system exists (`NotFoundException` with
the game-system message otherwise). Size caps per category from settings.
The list method uses the standard `ToPagedResponseAsync` + `SortMap` pipeline.

### Step 8 — DI + config binding

**Edit** `src/RpgDemo.Business/ServiceCollectionExtensions.cs`:

```csharp
        services.Configure<FileStorageSettings>(configuration.GetSection(FileStorageSettings.SectionName));
        services.AddScoped<IFileStorage, LocalFileStorage>();
        services.AddScoped<IProfilePictureService, ProfilePictureService>();
        services.AddScoped<IGameSystemAssetService, GameSystemAssetService>();
```

### Step 9 — Controllers

**New** `src/RpgDemo.Api/Controllers/ProfilePicturesController.cs` — route
`api/profile-pictures`, `[Authorize(Policy = AppPolicies.RequireUser)]`:

```csharp
    [HttpPut]
    [RequestSizeLimit(6 * 1024 * 1024)]                       // cap + multipart overhead
    public async Task<ActionResult<FileResponse>> Upload(IFormFile file, CancellationToken ct)
        => await profilePictureService.UploadAsync(User, file, ct);

    [AllowAnonymous]
    [HttpGet("{userId}")]
    public async Task<IActionResult> Get(string userId, CancellationToken ct)
    {
        var download = await profilePictureService.GetAsync(userId, ct);
        if (download is null)
            return NotFound();

        Response.Headers.CacheControl = "public, max-age=3600";
        return File(download.Content, download.ContentType,
            lastModified: download.CreatedAt,
            entityTag: new EntityTagHeaderValue($"\"{download.FileId}\""));   // free 304 handling
    }

    [HttpDelete]
    public async Task<IActionResult> Delete(CancellationToken ct)
        => await profilePictureService.DeleteAsync(User, ct) ? NoContent() : NotFound();
```

(`EntityTagHeaderValue` from `Microsoft.Net.Http.Headers`. The ETag is the
file's Guid — replacement mints a new Guid, so stale caches miss correctly.)

**New** `src/RpgDemo.Api/Controllers/GameSystemAssetsController.cs` — route
`api/game-systems/{gameSystemId:guid}`, `[Authorize(Policy =
AppPolicies.RequireUser)]`, injecting `IGameSystemAssetService`:

- `PUT icon` / `PUT background` → `UploadSlotAsync` with the matching
  `FileCategory`, `[RequestSizeLimit]` of cap + 1 MB overhead each.
- `GET icon` / `GET background` → `[AllowAnonymous]`, same `File(...)` +
  caching pattern as the avatar GET.
- `DELETE icon` / `DELETE background` → `204`/`404`.
- `POST files` → `[RequestSizeLimit(51 * 1024 * 1024)]`, returns
  `CreatedAtAction(nameof(GetGameFile), ...)`.
- `GET files` → `[FromQuery] StoredFileQueryRequest` →
  `PagedResponse<FileResponse>`.
- `GET files/{fileId:guid}` (`GetGameFile`) → `File(download.Content,
  download.ContentType, fileDownloadName: download.FileName)` —
  `fileDownloadName` sets `Content-Disposition: attachment` with the original
  name (framework-escaped). No public caching headers on auth'd content.
- `DELETE files/{fileId:guid}` → `204`/`404`.

Kestrel's default body limit is ~28.6 MB — the per-endpoint
`[RequestSizeLimit]` on `POST files` **raises** it for that action only; no
global limit change.

### Step 10 — Tests

Mirror existing harnesses (xUnit `Assert.*`, NSubstitute, InMemory context per
class, AAA comments, `Method_OnCondition_DoesThat`).

**`tests/RpgDemo.Business.Tests/Services/FileValidationOpsTests.cs`** — build
`IFormFile` fakes from in-memory byte arrays (`FormFile` over a
`MemoryStream`):

- `ValidateAsync_OnValidPng_ReturnsContentType`
- `ValidateAsync_OnValidPdfForGameFile_ReturnsContentType`
- `ValidateAsync_OnNullOrEmptyFile_ThrowsFileMissing`
- `ValidateAsync_OnOversizedFile_ThrowsFileTooLarge`
- `ValidateAsync_OnExtensionContentTypeMismatch_Throws` (`.png` declared as `application/pdf`)
- `ValidateAsync_OnWrongMagicBytes_Throws` (PDF bytes named `.png`)
- `ValidateAsync_OnRiffWithoutWebpMarker_Throws`
- `ValidateAsync_OnPdfUploadedAsImageCategory_Throws`

**`tests/RpgDemo.Business.Tests/Services/LocalFileStorageTests.cs`** — real
temp directory (`Directory.CreateTempSubdirectory()`), cleaned in `Dispose`:
save→read roundtrip, delete removes, delete of missing path doesn't throw,
`../escape` path throws.

**`tests/RpgDemo.Business.Tests/Services/ProfilePictureServiceTests.cs`** and
**`GameSystemAssetServiceTests.cs`** — substituted `IFileStorage`, real
InMemory `AppDbContext`:

- upload creates row with expected category/owner + calls `SaveAsync`
- re-upload replaces: one row remains, old path `Delete` received after save
- upload for unknown game system throws `NotFoundException`
- oversized/wrong-type file throws and **no** row is added
- `GetAsync`/`GetSlotAsync` on missing file returns null
- game-file list returns `PagedResponse` respecting page/pageSize/sort
- `DeleteAsync` returns false when nothing stored, true + storage `Delete` when stored

**`tests/RpgDemo.Api.Tests/Controllers/ProfilePicturesControllerTests.cs`** and
**`GameSystemAssetsControllerTests.cs`** — mock the service interface: upload
returns response; GET with null download → `NotFoundResult`; GET with download
→ `FileStreamResult` with expected content type; delete true/false →
`204`/`404`.

### Step 11 — Verification

```bash
dotnet build
dotnet test
```

Manual smoke (dev server, `uploads/` root):

1. Login as the seeded admin → `PUT /api/profile-pictures` with a real PNG →
   `200` with metadata; file exists under `uploads/profile-picture/`.
2. `GET /api/profile-pictures/{adminUserId}` **without** a token → `200`,
   `Content-Type: image/png`, `ETag` present; repeat with `If-None-Match` →
   `304`.
3. Re-upload a different PNG → `200`; old file gone from disk, one
   `StoredFiles` row for the user, new `ETag`.
4. Upload a PDF renamed to `.png` → `400` with the unsupported-type message.
5. Create a game system → `POST .../files` with a 40 MB PDF → `201`;
   `GET .../files` → paged envelope; `GET .../files/{id}` without token →
   `401`; with token → PDF with `Content-Disposition: attachment`.
6. `DELETE` the game system → `StoredFiles` rows cascade-deleted (disk
   orphans acceptable, documented).

## Out of scope (deliberately)

- Cloud/S3 storage backends (the `IFileStorage` seam is the extension point).
- Image resizing, thumbnails, EXIF stripping, format conversion.
- Orphaned-disk-file sweep job (crash windows and game-system cascade deletes
  can leave stray files; a cleanup task can diff disk vs `StoredFiles` later).
- Migrating `GameSystem.CoverImageUrl` onto the background asset.
- Per-user storage quotas and upload rate limiting.
- Virus scanning (magic-byte + type validation only; PDFs are stored and
  served with `attachment` disposition, never rendered server-side).
