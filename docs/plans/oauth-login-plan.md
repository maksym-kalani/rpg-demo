# OAuth / External Login Feature — Implementation Plan

## Goal

Let users sign in (and implicitly register) with **Google**, **Discord**, and
**Telegram**. A successful external login returns the same `AuthResponse`
(access JWT + rotating refresh token) as password login, and plugs into the
existing refresh/revoke/ban machinery unchanged.

## Context

Current auth (`src/RpgDemo.Business/Services/AuthService.cs`):

- ASP.NET Identity (`AppUser : IdentityUser`) + JWT (HMAC-SHA256, security-stamp
  claim) + hashed rotating refresh tokens with reuse detection.
- Identity's `AspNetUserLogins` table **already exists** (created by the
  `20260417164642_AddIdentityAndRefreshTokens` migration) and is unused — it is
  exactly the external-login link table we need. **No new migration required.**
- Bans ride on Identity lockout; login surfaces ban details only after account
  ownership is proven (see `docs/plans/ban-feature-plan.md`).

## Decisions

- **Flow model: server-side credential verification, not ASP.NET remote OAuth
  handlers.** The API is a stateless JWT backend with no cookie schemes and no
  server-rendered pages, so `AddGoogle()`/`AddOAuth()` (which need an external
  cookie scheme and correlation cookies) are a poor fit. Additionally, Telegram
  is **not OAuth at all** (it's a signed widget payload), so a uniform pattern
  of *"client obtains provider proof → POSTs it to us → we verify it
  server-side against the provider → we mint our own tokens"* keeps all three
  providers symmetrical:
  - **Google** — client (Google Identity Services) obtains an **ID token**;
    we validate its signature/issuer/audience/expiry via `Google.Apis.Auth`
    (`GoogleJsonWebSignature.ValidateAsync`, JWKS cached by the library).
  - **Discord** — client runs the authorization-code redirect and POSTs us the
    **code**; we exchange it at `https://discord.com/api/oauth2/token` using
    the client secret + configured `redirect_uri`, then fetch
    `users/@me` (scopes `identify email`). Discord's OIDC `id_token` variant is
    rejected — the code exchange is the canonical, best-documented flow.
  - **Telegram** — client uses the **Telegram Login Widget** and forwards its
    payload verbatim; we recompute the HMAC-SHA256 over the
    `data_check_string` with `SHA256(bot_token)` as key, constant-time compare
    the `hash`, and enforce `auth_date` freshness.
- **Endpoints**: new `ExternalAuthController`, route `api/auth/external`,
  `[EnableRateLimiting(RateLimitingExtensions.AuthPolicy)]` (unauthenticated,
  abuse-prone — same policy as `api/auth`). One `[AllowAnonymous]` POST per
  provider with a **provider-specific typed request DTO** (the payloads share
  nothing; a generic `{provider, blob}` endpoint would just push validation
  into strings):
  - `POST api/auth/external/google` — `{ "idToken": "..." }`
  - `POST api/auth/external/discord` — `{ "code": "...", "codeVerifier": null }`
  - `POST api/auth/external/telegram` — the widget payload (snake_case keys)
  All return `200 OK` with `AuthResponse`.
- **Link storage**: Identity's built-in external logins
  (`userManager.FindByLoginAsync` / `AddLoginAsync`, `AspNetUserLogins` table).
  `LoginProvider` = `"Google"` / `"Discord"` / `"Telegram"` (constants in
  `ExternalProviders`), `ProviderKey` = Google `sub` / Discord `id` / Telegram
  `id`. No custom link table, no columns on `AppUser`.
- **Account matching rules** (in order):
  1. `FindByLoginAsync(provider, key)` hit → sign that user in.
  2. No hit, provider supplied a **verified** email that matches an existing
     user → **auto-link** (`AddLoginAsync`) and sign in. Auto-link only on
     *verified* email (Google `email_verified`, Discord `verified`) — linking
     on an unverified email is an account-takeover vector. Telegram never
     provides email, so it never auto-links.
  3. Otherwise → **create** a new user (see below), link, sign in.
- **New external users**: `UserName` = verified email if present, else
  `"{provider}_{providerKey}"` lowercased (e.g. `telegram_123456789` — digits
  only, always passes Identity's allowed-username-characters check; we do
  *not* use the Telegram/Discord display username: mutable and collision-prone).
  `Email` is stored **only when verified** (an unverified email on `AppUser`
  would poison `FindByEmailAsync` for password reset and future auto-links);
  `EmailConfirmed = true` when stored. Created via `userManager.CreateAsync(user)`
  **without password** (`PasswordHash = null`), then `AddToRoleAsync(user,
  AppRoles.User)` — same default role as `RegisterAsync`.
  - Consequence: password-only flows (`change-password`, `forgot-password`)
    naturally no-op/fail for password-less accounts. A "set a password"
    endpoint (`AddPasswordAsync`) is **out of scope**.
- **Bans/lockout respected**: after resolving the user, check
  `userManager.IsLockedOutAsync(user)`. A successful provider verification
  proves account ownership (same trust level as a correct password), so it is
  safe to surface ban details — reuse the exact message logic from
  `AuthService.LoginAsync` by extracting it into `BanMessageOps` (see Step 3).
- **Token issuance shared, not duplicated**: extract `AuthService`'s private
  `GenerateAuthResponseAsync` / `GenerateAccessTokenAsync` /
  `GenerateRefreshTokenAsync` / `HashToken` into an internal static `TokenOps`
  class (precedent: `RefreshTokenOps`). Both `AuthService` and the new
  `ExternalAuthService` call it; session cap, hashing, rotation, and
  security-stamp claim behavior stay identical for external users.
- **Service split**: new `IExternalAuthService` / `ExternalAuthService` —
  keeps `IAuthService` focused, matches the `IBansService` precedent, and the
  controller-gets-one-service rule.
- **Provider verifier seams** (for testability with NSubstitute):
  - `IGoogleIdTokenValidator` — thin wrapper over the static
    `GoogleJsonWebSignature.ValidateAsync` (unmockable otherwise).
  - `IDiscordOAuthClient` — typed `HttpClient` doing code exchange + `users/@me`.
  - `TelegramLoginValidator` — **static** class; pure crypto over the request +
    bot token, no dependencies, so no interface (matches the repo preference
    for static ops over injected single-method services).
- **Config**: `ExternalAuthSettings` (`SectionName = "ExternalAuth"`) with
  nested `Google { ClientId }`, `Discord { ClientId, ClientSecret, RedirectUri }`,
  `Telegram { BotToken, AuthExpirationSeconds }`. `redirect_uri` for Discord is
  **server config, never client input** (a client-supplied value would let an
  attacker replay codes issued to other redirect URIs). Real values go in
  `appsettings.Development.json`; `appsettings.json` ships empty placeholders,
  same as `Jwt:Key`.
- **Unconfigured provider**: request against a provider whose settings are
  empty throws `BusinessValidationException(StringConstants
  .ExternalProviderNotConfigured)` → 400. No production startup guard: unlike
  the JWT key, providers are optional features.
- **Failure mapping**: any provider-side rejection (bad signature, expired
  `auth_date`, failed code exchange, unverifiable token) →
  `AuthenticationException(StringConstants.InvalidExternalToken)` → 401. Don't
  leak provider error bodies to the client; log them at Debug.
- **`CancellationToken`** on every new controller action and service method
  (AGENTS.md rule; the older `AuthController` actions predate it — do not
  retrofit them in this change).

## Data model

No schema changes. Links live in the existing `AspNetUserLogins` table via
`UserManager` APIs.

## Client flows (for reference — frontend/API consumers)

| Provider | Client obtains | Sends us |
|----------|----------------|----------|
| Google | ID token from Google Identity Services (`credential` in the GIS callback) | `{ "idToken": "<jwt>" }` |
| Discord | Authorization code from `https://discord.com/oauth2/authorize?...&scope=identify%20email&redirect_uri=<configured>` | `{ "code": "<code>" }` (+ `codeVerifier` if PKCE was used) |
| Telegram | Login Widget callback object `{id, first_name, last_name?, username?, photo_url?, auth_date, hash}` | that object, verbatim (snake_case keys) |

---

## Implementation steps

### Step 0 — Package

```bash
dotnet add src/RpgDemo.Business/RpgDemo.Business.csproj package Google.Apis.Auth
```

(Latest stable; used only for Google ID-token validation with cached JWKS.)
`AddHttpClient` and `System.Net.Http.Json` come from the
`Microsoft.AspNetCore.App` framework reference that already flows transitively
from `RpgDemo.Data` — no other packages.

### Step 1 — `StringConstants` additions

`src/RpgDemo.Business/Constants/StringConstants.cs` — append a new group at the
end of the class:

```csharp
    // External login
    public const string InvalidExternalToken = "The {0} sign-in could not be verified.";
    public const string ExternalProviderNotConfigured = "{0} login is not configured.";
```

### Step 2 — Settings + appsettings

**New** `src/RpgDemo.Business/Configuration/ExternalAuthSettings.cs`:

```csharp
namespace RpgDemo.Business.Configuration;

public class ExternalAuthSettings
{
    public const string SectionName = "ExternalAuth";

    public GoogleAuthSettings Google { get; set; } = new();
    public DiscordAuthSettings Discord { get; set; } = new();
    public TelegramAuthSettings Telegram { get; set; } = new();
}

public class GoogleAuthSettings
{
    public string ClientId { get; set; } = string.Empty;
}

public class DiscordAuthSettings
{
    public string ClientId { get; set; } = string.Empty;
    public string ClientSecret { get; set; } = string.Empty;
    public string RedirectUri { get; set; } = string.Empty;
}

public class TelegramAuthSettings
{
    public string BotToken { get; set; } = string.Empty;
    public int AuthExpirationSeconds { get; set; } = 86400;
}
```

(One file is acceptable here — the nested classes are one cohesive options
graph bound as a unit, mirroring how `JwtSettings` groups its knobs.)

**Edit** `src/RpgDemo.Api/appsettings.json` — add after the `"Jwt"` section:

```json
  "ExternalAuth": {
    "Google": { "ClientId": "" },
    "Discord": { "ClientId": "", "ClientSecret": "", "RedirectUri": "" },
    "Telegram": { "BotToken": "", "AuthExpirationSeconds": 86400 }
  },
```

**Edit** `src/RpgDemo.Api/appsettings.Development.json` — same section with
real dev credentials (secrets belong here, never in `appsettings.json`).

### Step 3 — Extract shared ops from `AuthService` (refactor, no behavior change)

**New** `src/RpgDemo.Business/Services/TokenOps.cs` — move the four private
members from `AuthService.cs:232-315` verbatim into an internal static class,
parameterizing the instance state (match `RefreshTokenOps` visibility/style):

```csharp
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using RpgDemo.Business.Constants;
using RpgDemo.Business.Configuration;
using RpgDemo.Business.Models.Auth;
using RpgDemo.Data;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Services;

internal static class TokenOps
{
    public static async Task<AuthResponse> IssueTokensAsync(
        UserManager<AppUser> userManager,
        AppDbContext dbContext,
        JwtSettings jwtSettings,
        AppUser user)
    {
        var accessToken = await GenerateAccessTokenAsync(userManager, jwtSettings, user);
        var (_, rawToken) = await GenerateRefreshTokenAsync(dbContext, jwtSettings, user);

        return new AuthResponse
        {
            AccessToken = accessToken,
            RefreshToken = rawToken,
            ExpiresAt = DateTime.UtcNow.AddMinutes(jwtSettings.AccessTokenExpirationMinutes)
        };
    }

    public static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexStringLower(bytes);
    }

    // GenerateAccessTokenAsync / GenerateRefreshTokenAsync: bodies moved
    // unchanged from AuthService.cs:245-309, with `_jwtSettings` →
    // `jwtSettings`, `userManager`/`dbContext` as parameters.
}
```

**New** `src/RpgDemo.Business/Services/BanMessageOps.cs` — extract the ban
message lookup from the lockout branch (`AuthService.cs:66-76`):

```csharp
using Microsoft.EntityFrameworkCore;
using RpgDemo.Business.Constants;
using RpgDemo.Data;

namespace RpgDemo.Business.Services;

internal static class BanMessageOps
{
    // Callers must have proven account ownership (correct password or a
    // verified external login) before surfacing this message — see
    // docs/plans/ban-feature-plan.md "Login ban feedback".
    public static async Task<string> GetLockoutMessageAsync(
        AppDbContext dbContext, string userId, CancellationToken cancellationToken = default)
    {
        var activeBan = await dbContext.UserBans
            .ActiveForUser(userId, DateTime.UtcNow)
            .OrderByDescending(b => b.BannedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeBan is null)
            return StringConstants.AccountLockedOut;

        return activeBan.BannedUntil is null
            ? string.Format(StringConstants.BannedPermanently, activeBan.Reason)
            : string.Format(StringConstants.BannedTemporarily, activeBan.BannedUntil, activeBan.Reason);
    }
}
```

**Edit** `src/RpgDemo.Business/Services/AuthService.cs`:

- `LoginAsync` lockout branch (`AuthService.cs:66-76`) → after the
  `CheckPasswordAsync` guard, replace the ban lookup + both `throw`s with:
  `throw new AuthenticationException(await BanMessageOps.GetLockoutMessageAsync(dbContext, lockedUser.Id));`
- Replace call sites: `GenerateAuthResponseAsync(user)` (`AuthService.cs:49,
  85, 111`) → `TokenOps.IssueTokensAsync(userManager, dbContext, _jwtSettings,
  user)`; `HashToken(...)` (`AuthService.cs:90, 130`) → `TokenOps.HashToken(...)`.
- Delete the four private members (`AuthService.cs:232-315`) and now-unused
  `using`s (`JwtSecurityToken` etc. move to `TokenOps`).
- Existing `AuthServiceTests` must pass unchanged (the tests hash tokens with
  their own local helper, so nothing to touch there).

### Step 4 — Request models + provider constants

All under `src/RpgDemo.Business/Models/Auth/`, one file per type.

`GoogleLoginRequest.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace RpgDemo.Business.Models.Auth;

public class GoogleLoginRequest
{
    [Required]
    public string IdToken { get; set; } = string.Empty;
}
```

`DiscordLoginRequest.cs`:

```csharp
using System.ComponentModel.DataAnnotations;

namespace RpgDemo.Business.Models.Auth;

public class DiscordLoginRequest
{
    [Required]
    public string Code { get; set; } = string.Empty;

    public string? CodeVerifier { get; set; }   // PKCE, optional
}
```

`TelegramLoginRequest.cs` — binds the widget payload verbatim, so keys are
snake_case via `JsonPropertyName` (`[Range]` instead of `[Required]` on the
value-typed fields, which are never null):

```csharp
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace RpgDemo.Business.Models.Auth;

public class TelegramLoginRequest
{
    [JsonPropertyName("id")]
    [Range(1, long.MaxValue)]
    public long Id { get; set; }

    [JsonPropertyName("first_name")]
    public string? FirstName { get; set; }

    [JsonPropertyName("last_name")]
    public string? LastName { get; set; }

    [JsonPropertyName("username")]
    public string? Username { get; set; }

    [JsonPropertyName("photo_url")]
    public string? PhotoUrl { get; set; }

    [JsonPropertyName("auth_date")]
    [Range(1, long.MaxValue)]
    public long AuthDate { get; set; }

    [JsonPropertyName("hash")]
    [Required, MaxLength(64)]
    public string Hash { get; set; } = string.Empty;
}
```

`ExternalProviders.cs` (values are persisted as `AspNetUserLogins.LoginProvider`
— treat as frozen once shipped):

```csharp
namespace RpgDemo.Business.Models.Auth;

public static class ExternalProviders
{
    public const string Google = "Google";
    public const string Discord = "Discord";
    public const string Telegram = "Telegram";
}
```

`ExternalUserInfo.cs` — normalized shape all three verifiers produce:

```csharp
namespace RpgDemo.Business.Models.Auth;

public sealed record ExternalUserInfo(
    string Provider,
    string ProviderKey,
    string? Email,
    bool EmailVerified);
```

`DiscordUser.cs` + `DiscordTokenResponse.cs` — Discord API DTOs:

```csharp
using System.Text.Json.Serialization;

namespace RpgDemo.Business.Models.Auth;

public sealed record DiscordUser(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("username")] string Username,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("verified")] bool? Verified);
```

```csharp
using System.Text.Json.Serialization;

namespace RpgDemo.Business.Models.Auth;

public sealed record DiscordTokenResponse(
    [property: JsonPropertyName("access_token")] string AccessToken);
```

### Step 5 — `TelegramLoginValidator` (static, pure)

**New** `src/RpgDemo.Business/Services/TelegramLoginValidator.cs`:

```csharp
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using RpgDemo.Business.Models.Auth;

namespace RpgDemo.Business.Services;

internal static class TelegramLoginValidator
{
    // Telegram Login Widget verification: data_check_string is every received
    // field except `hash`, sorted by key, joined with '\n' as "key=value";
    // the signing key is SHA256(bot_token); comparison must be constant-time.
    // https://core.telegram.org/widgets/login#checking-authorization
    public static bool IsValid(
        TelegramLoginRequest request, string botToken, TimeSpan maxAge, DateTime utcNow)
    {
        var fields = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["auth_date"] = request.AuthDate.ToString(CultureInfo.InvariantCulture),
            ["id"] = request.Id.ToString(CultureInfo.InvariantCulture)
        };

        if (request.FirstName is not null) fields["first_name"] = request.FirstName;
        if (request.LastName is not null) fields["last_name"] = request.LastName;
        if (request.Username is not null) fields["username"] = request.Username;
        if (request.PhotoUrl is not null) fields["photo_url"] = request.PhotoUrl;

        var dataCheckString = string.Join('\n', fields.Select(kv => $"{kv.Key}={kv.Value}"));
        var secretKey = SHA256.HashData(Encoding.UTF8.GetBytes(botToken));
        var computedHash = HMACSHA256.HashData(secretKey, Encoding.UTF8.GetBytes(dataCheckString));

        byte[] providedHash;
        try
        {
            providedHash = Convert.FromHexString(request.Hash);
        }
        catch (FormatException)
        {
            return false;
        }

        if (!CryptographicOperations.FixedTimeEquals(computedHash, providedHash))
            return false;

        var authTime = DateTimeOffset.FromUnixTimeSeconds(request.AuthDate).UtcDateTime;
        return authTime <= utcNow.AddMinutes(5) && utcNow - authTime <= maxAge;
    }
}
```

(`utcNow` is a parameter so tests control the clock; the 5-minute forward
allowance covers clock skew.)

### Step 6 — `IGoogleIdTokenValidator`

**New** `src/RpgDemo.Business/Interfaces/IGoogleIdTokenValidator.cs`:

```csharp
using RpgDemo.Business.Models.Auth;

namespace RpgDemo.Business.Interfaces;

public interface IGoogleIdTokenValidator
{
    /// <summary>Validates signature, issuer, audience and expiry; returns null when invalid.</summary>
    Task<ExternalUserInfo?> ValidateAsync(string idToken, CancellationToken cancellationToken);
}
```

**New** `src/RpgDemo.Business/Services/GoogleIdTokenValidator.cs`:

```csharp
using Google.Apis.Auth;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RpgDemo.Business.Configuration;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;

namespace RpgDemo.Business.Services;

public class GoogleIdTokenValidator(
    IOptions<ExternalAuthSettings> settings,
    ILogger<GoogleIdTokenValidator> logger) : IGoogleIdTokenValidator
{
    public async Task<ExternalUserInfo?> ValidateAsync(string idToken, CancellationToken cancellationToken)
    {
        try
        {
            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken,
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = [settings.Value.Google.ClientId]
                });

            return new ExternalUserInfo(
                ExternalProviders.Google,
                payload.Subject,
                payload.Email,
                payload.EmailVerified);
        }
        catch (InvalidJwtException ex)
        {
            logger.LogDebug(ex, "Google ID token validation failed");
            return null;
        }
    }
}
```

### Step 7 — `IDiscordOAuthClient` (typed HttpClient)

**New** `src/RpgDemo.Business/Interfaces/IDiscordOAuthClient.cs`:

```csharp
using RpgDemo.Business.Models.Auth;

namespace RpgDemo.Business.Interfaces;

public interface IDiscordOAuthClient
{
    /// <summary>Exchanges the authorization code and fetches the Discord user; returns null when the exchange fails.</summary>
    Task<DiscordUser?> GetUserAsync(string code, string? codeVerifier, CancellationToken cancellationToken);
}
```

**New** `src/RpgDemo.Business/Services/DiscordOAuthClient.cs`:

```csharp
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RpgDemo.Business.Configuration;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;

namespace RpgDemo.Business.Services;

public class DiscordOAuthClient(
    HttpClient httpClient,
    IOptions<ExternalAuthSettings> settings,
    ILogger<DiscordOAuthClient> logger) : IDiscordOAuthClient
{
    public async Task<DiscordUser?> GetUserAsync(
        string code, string? codeVerifier, CancellationToken cancellationToken)
    {
        var discord = settings.Value.Discord;

        var form = new Dictionary<string, string>
        {
            ["client_id"] = discord.ClientId,
            ["client_secret"] = discord.ClientSecret,
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            // Configured server-side on purpose: a client-supplied redirect_uri
            // would allow replaying codes issued to other redirect targets.
            ["redirect_uri"] = discord.RedirectUri
        };

        if (codeVerifier is not null)
            form["code_verifier"] = codeVerifier;

        using var tokenResponse = await httpClient.PostAsync(
            "oauth2/token", new FormUrlEncodedContent(form), cancellationToken);

        if (!tokenResponse.IsSuccessStatusCode)
        {
            logger.LogDebug("Discord code exchange failed with status {Status}", tokenResponse.StatusCode);
            return null;
        }

        var token = await tokenResponse.Content
            .ReadFromJsonAsync<DiscordTokenResponse>(cancellationToken);
        if (token is null)
            return null;

        using var userRequest = new HttpRequestMessage(HttpMethod.Get, "users/@me");
        userRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);

        using var userResponse = await httpClient.SendAsync(userRequest, cancellationToken);
        if (!userResponse.IsSuccessStatusCode)
        {
            logger.LogDebug("Discord users/@me failed with status {Status}", userResponse.StatusCode);
            return null;
        }

        return await userResponse.Content.ReadFromJsonAsync<DiscordUser>(cancellationToken);
    }
}
```

### Step 8 — `IExternalAuthService` / `ExternalAuthService`

**New** `src/RpgDemo.Business/Interfaces/IExternalAuthService.cs`:

```csharp
using RpgDemo.Business.Models.Auth;

namespace RpgDemo.Business.Interfaces;

public interface IExternalAuthService
{
    Task<AuthResponse> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken cancellationToken);
    Task<AuthResponse> LoginWithDiscordAsync(DiscordLoginRequest request, CancellationToken cancellationToken);
    Task<AuthResponse> LoginWithTelegramAsync(TelegramLoginRequest request, CancellationToken cancellationToken);
}
```

**New** `src/RpgDemo.Business/Services/ExternalAuthService.cs`:

```csharp
using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RpgDemo.Business.Constants;
using RpgDemo.Business.Configuration;
using RpgDemo.Business.Exceptions;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;
using RpgDemo.Data;
using RpgDemo.Data.Entities;

namespace RpgDemo.Business.Services;

public class ExternalAuthService(
    UserManager<AppUser> userManager,
    AppDbContext dbContext,
    IOptions<JwtSettings> jwtSettings,
    IOptions<ExternalAuthSettings> externalSettings,
    IGoogleIdTokenValidator googleValidator,
    IDiscordOAuthClient discordClient,
    ILogger<ExternalAuthService> logger) : IExternalAuthService
{
    private readonly JwtSettings _jwtSettings = jwtSettings.Value;
    private readonly ExternalAuthSettings _externalSettings = externalSettings.Value;

    public async Task<AuthResponse> LoginWithGoogleAsync(
        GoogleLoginRequest request, CancellationToken cancellationToken)
    {
        RequireConfigured(_externalSettings.Google.ClientId, ExternalProviders.Google);

        var info = await googleValidator.ValidateAsync(request.IdToken, cancellationToken)
            ?? throw InvalidToken(ExternalProviders.Google);

        return await SignInExternalAsync(info, cancellationToken);
    }

    public async Task<AuthResponse> LoginWithDiscordAsync(
        DiscordLoginRequest request, CancellationToken cancellationToken)
    {
        RequireConfigured(_externalSettings.Discord.ClientSecret, ExternalProviders.Discord);

        var discordUser = await discordClient.GetUserAsync(
                request.Code, request.CodeVerifier, cancellationToken)
            ?? throw InvalidToken(ExternalProviders.Discord);

        var info = new ExternalUserInfo(
            ExternalProviders.Discord,
            discordUser.Id,
            discordUser.Email,
            discordUser.Verified == true);

        return await SignInExternalAsync(info, cancellationToken);
    }

    public async Task<AuthResponse> LoginWithTelegramAsync(
        TelegramLoginRequest request, CancellationToken cancellationToken)
    {
        var telegram = _externalSettings.Telegram;
        RequireConfigured(telegram.BotToken, ExternalProviders.Telegram);

        var maxAge = TimeSpan.FromSeconds(telegram.AuthExpirationSeconds);
        if (!TelegramLoginValidator.IsValid(request, telegram.BotToken, maxAge, DateTime.UtcNow))
            throw InvalidToken(ExternalProviders.Telegram);

        // Telegram never supplies an email — no auto-link path.
        var info = new ExternalUserInfo(
            ExternalProviders.Telegram,
            request.Id.ToString(CultureInfo.InvariantCulture),
            Email: null,
            EmailVerified: false);

        return await SignInExternalAsync(info, cancellationToken);
    }

    private async Task<AuthResponse> SignInExternalAsync(
        ExternalUserInfo info, CancellationToken cancellationToken)
    {
        logger.LogDebug("External login attempt via {Provider}", info.Provider);

        var user = await userManager.FindByLoginAsync(info.Provider, info.ProviderKey);

        // Auto-link strictly on provider-verified email — linking on an
        // unverified email would let an attacker claim someone else's account.
        if (user is null && info is { Email: not null, EmailVerified: true })
        {
            user = await userManager.FindByEmailAsync(info.Email);
            if (user is not null)
                await AddLoginAsync(user, info);
        }

        user ??= await CreateExternalUserAsync(info);

        if (await userManager.IsLockedOutAsync(user))
        {
            // Provider verification proves ownership, so ban details are safe
            // to reveal here — same rule as password login.
            throw new AuthenticationException(
                await BanMessageOps.GetLockoutMessageAsync(dbContext, user.Id, cancellationToken));
        }

        var response = await TokenOps.IssueTokensAsync(userManager, dbContext, _jwtSettings, user);
        logger.LogDebug("External login via {Provider} succeeded for user {UserId}", info.Provider, user.Id);
        return response;
    }

    private async Task<AppUser> CreateExternalUserAsync(ExternalUserInfo info)
    {
        var hasVerifiedEmail = info is { Email: not null, EmailVerified: true };

        var user = new AppUser
        {
            UserName = hasVerifiedEmail
                ? info.Email
                : $"{info.Provider.ToLowerInvariant()}_{info.ProviderKey}",
            Email = hasVerifiedEmail ? info.Email : null,
            EmailConfirmed = hasVerifiedEmail,
            CreatedAt = DateTime.UtcNow
        };

        var result = await userManager.CreateAsync(user);
        if (!result.Succeeded)
        {
            var duplicateErrors = new[] { "DuplicateUserName", "DuplicateEmail" };
            if (result.Errors.Any(e => duplicateErrors.Contains(e.Code)))
                throw new ConflictException(StringConstants.EmailAlreadyInUse);

            throw new BusinessValidationException(
                string.Join(", ", result.Errors.Select(e => e.Description)));
        }

        await userManager.AddToRoleAsync(user, AppRoles.User);
        await AddLoginAsync(user, info);

        return user;
    }

    private async Task AddLoginAsync(AppUser user, ExternalUserInfo info)
    {
        var result = await userManager.AddLoginAsync(
            user, new UserLoginInfo(info.Provider, info.ProviderKey, info.Provider));

        if (!result.Succeeded)
            throw InvalidToken(info.Provider);
    }

    private static void RequireConfigured(string settingValue, string provider)
    {
        if (string.IsNullOrEmpty(settingValue))
            throw new BusinessValidationException(
                string.Format(StringConstants.ExternalProviderNotConfigured, provider));
    }

    private static AuthenticationException InvalidToken(string provider) =>
        new(string.Format(StringConstants.InvalidExternalToken, provider));
}
```

### Step 9 — DI registration

**Edit** `src/RpgDemo.Business/ServiceCollectionExtensions.cs` — inside
`AddBusiness`, after the `JwtSettings` line:

```csharp
        services.Configure<ExternalAuthSettings>(configuration.GetSection(ExternalAuthSettings.SectionName));
```

and with the other service registrations:

```csharp
        services.AddScoped<IExternalAuthService, ExternalAuthService>();
        services.AddScoped<IGoogleIdTokenValidator, GoogleIdTokenValidator>();
        services.AddHttpClient<IDiscordOAuthClient, DiscordOAuthClient>(client =>
            client.BaseAddress = new Uri("https://discord.com/api/"));
```

(Trailing slash on the base address matters — relative `oauth2/token` resolves
against it.)

### Step 10 — `ExternalAuthController`

**New** `src/RpgDemo.Api/Controllers/ExternalAuthController.cs`:

```csharp
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RpgDemo.Api.Helpers;
using RpgDemo.Business.Interfaces;
using RpgDemo.Business.Models.Auth;

namespace RpgDemo.Controllers;

[ApiController]
[Route("api/auth/external")]
[EnableRateLimiting(RateLimitingExtensions.AuthPolicy)]
public class ExternalAuthController(IExternalAuthService externalAuthService) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("google")]
    public async Task<ActionResult<AuthResponse>> Google(
        [FromBody] GoogleLoginRequest request, CancellationToken cancellationToken)
    {
        var response = await externalAuthService.LoginWithGoogleAsync(request, cancellationToken);
        return Ok(response);
    }

    [AllowAnonymous]
    [HttpPost("discord")]
    public async Task<ActionResult<AuthResponse>> Discord(
        [FromBody] DiscordLoginRequest request, CancellationToken cancellationToken)
    {
        var response = await externalAuthService.LoginWithDiscordAsync(request, cancellationToken);
        return Ok(response);
    }

    [AllowAnonymous]
    [HttpPost("telegram")]
    public async Task<ActionResult<AuthResponse>> Telegram(
        [FromBody] TelegramLoginRequest request, CancellationToken cancellationToken)
    {
        var response = await externalAuthService.LoginWithTelegramAsync(request, cancellationToken);
        return Ok(response);
    }
}
```

### Step 11 — Tests

Mirror the existing harnesses (xUnit, `Assert.*`, NSubstitute, InMemory
`AppDbContext` per class, AAA comments, `Method_OnCondition_DoesThat` names).

**New** `tests/RpgDemo.Business.Tests/Services/TelegramLoginValidatorTests.cs`
— pure unit tests; build valid payloads by computing the HMAC in the test with
a fixed fake bot token (same algorithm, inverted):

- `IsValid_OnCorrectHash_ReturnsTrue` (all optional fields present)
- `IsValid_OnCorrectHashWithOnlyRequiredFields_ReturnsTrue` (no first/last/username/photo)
- `IsValid_OnTamperedField_ReturnsFalse` (flip `username` after signing)
- `IsValid_OnWrongBotToken_ReturnsFalse`
- `IsValid_OnMalformedHexHash_ReturnsFalse`
- `IsValid_OnExpiredAuthDate_ReturnsFalse` (`utcNow` far past `auth_date`)
- `IsValid_OnFutureAuthDateBeyondSkew_ReturnsFalse`

**New** `tests/RpgDemo.Business.Tests/Services/ExternalAuthServiceTests.cs` —
construct like `AuthServiceTests` (`AuthServiceTests.cs:30-59`): substituted
`UserManager<AppUser>`, real InMemory `AppDbContext`, `Options.Create` for both
settings, substituted `IGoogleIdTokenValidator` / `IDiscordOAuthClient`,
`NullLogger`. Core cases:

- `LoginWithGoogleAsync_OnInvalidIdToken_ThrowsAuthenticationException` (validator returns null)
- `LoginWithGoogleAsync_OnUnconfiguredProvider_ThrowsBusinessValidationException` (empty ClientId)
- `LoginWithGoogleAsync_OnLinkedUser_ReturnsTokens` (`FindByLoginAsync` hit; assert `AuthResponse` fields set and a `RefreshTokens` row exists)
- `LoginWithGoogleAsync_OnVerifiedEmailMatchingExistingUser_LinksLoginAndReturnsTokens` (assert `AddLoginAsync` received)
- `LoginWithGoogleAsync_OnUnverifiedEmail_CreatesNewUserInsteadOfLinking` (existing user with same email; assert `CreateAsync` received, no link to the existing user)
- `LoginWithGoogleAsync_OnNewUser_CreatesUserWithUserRoleAndLogin` (assert `AddToRoleAsync(user, AppRoles.User)` and `AddLoginAsync` received; `EmailConfirmed` true)
- `LoginWithGoogleAsync_OnBannedUser_ThrowsWithBanReason` (`IsLockedOutAsync` true + active `UserBan` row in context → message contains reason)
- `LoginWithGoogleAsync_OnLockedOutUserWithoutBan_ThrowsAccountLockedOut`
- `LoginWithDiscordAsync_OnFailedCodeExchange_ThrowsAuthenticationException` (client returns null)
- `LoginWithDiscordAsync_OnUnverifiedDiscordEmail_DoesNotStoreEmail` (created user has null `Email`, username `discord_<id>`)
- `LoginWithTelegramAsync_OnInvalidHash_ThrowsAuthenticationException`
- `LoginWithTelegramAsync_OnValidPayload_CreatesUserWithoutEmail` (sign payload in-test with the fake bot token; username `telegram_<id>`)
- `LoginWithTelegramAsync_OnUnconfiguredBotToken_ThrowsBusinessValidationException`

**New** `tests/RpgDemo.Api.Tests/Controllers/ExternalAuthControllerTests.cs` —
mock `IExternalAuthService`, mirror `AuthControllerTests`: each action returns
`200 OK` with the service's `AuthResponse` and passes the request through.

**Existing tests**: `AuthServiceTests` must stay green after Step 3 (pure
extraction). No other suites are touched.

### Step 12 — Verification

```bash
dotnet build
dotnet test
```

Manual smoke (API only, no real provider credentials needed):

1. `POST /api/auth/external/google` with `{"idToken":"garbage"}` → `401`,
   ProblemDetails with `The Google sign-in could not be verified.` and `traceId`.
2. Same call with `ExternalAuth:Google:ClientId` empty → `400`
   `Google login is not configured.`
3. `POST /api/auth/external/telegram` with a payload self-signed using the dev
   `BotToken` from `appsettings.Development.json` (compute the HMAC with a
   scratch script, same algorithm as the validator) → `200` with
   access/refresh tokens; call `POST /api/auth/refresh` with the returned
   refresh token → `200` (proves external users ride the normal token
   machinery); repeat the same telegram login → `200`, same user (check
   `AspNetUsers` has one `telegram_<id>` row, `AspNetUserLogins` has one link).
4. Rate limiting: hammer `POST /api/auth/external/google` past the
   `AuthPolicy` window → `429`.
5. With real dev credentials (optional): full Google GIS / Discord redirect
   round-trip from a scratch HTML page pointing at the dev `RedirectUri`.

### Step 13 (optional, if AGENTS.md is being kept current) — docs

Append to the AGENTS.md **Security** section: external logins verify provider
proof server-side (`Google.Apis.Auth`, Discord code exchange, Telegram HMAC),
link via `AspNetUserLogins`, auto-link only on provider-verified email, and
never accept a client-supplied `redirect_uri`.

## Out of scope (deliberately)

- Unlink / list-linked-providers endpoints.
- "Set a password" (`AddPasswordAsync`) for external-only accounts.
- Syncing provider profile data (avatar, display name) onto `AppUser`.
- Apple/GitHub/etc. providers; ASP.NET remote OAuth handler integration.
- Refresh-token storage of Discord's own tokens (we discard them after
  `users/@me` — we only need identity, not ongoing Discord API access).