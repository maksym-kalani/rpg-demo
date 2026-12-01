# Account access — SDD 0002

- Feature: `account-access`
- Status: Draft
- PRD: [Account access](../prd/0001-account-access.md)
- PRD source revision: Draft Git blob `ff3ecfec753e75de113574e2f4b6e2e9e89a9ae6`; not an approved revision.
- Codebase inspected at: `03f795d61eb6c68a8670176feecc1b9cdcc12426`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md); [Role administration](0003-role-administration.md); [API infrastructure](0010-api-infrastructure.md)

## Context and constraints

This document records the inspected implementation for US-0001.
The user confirmed the story grouping and retrospective migration.
The user did not approve each observed behavior as future product policy.
The PRD and SDD remain Drafts.

[Project standards](0001-project-standards.md) remain binding.
The risks below identify implementation differences, not approved exceptions.
The API infrastructure SDD covers shared authentication wiring, error responses, request logging, and rate limiting.

The solution unit tests passed during documentation checks.
Their test doubles do not prove complete provider behavior.

## Decisions and alternatives

The table records existing choices, not newly approved decisions.

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Group registration, login, sessions, password change, and recovery. | These operations form one account-access story. | The user confirmed this grouping and authorized retrospective Drafts. |
| Record username login and email recovery. | The implementation separates login identity from recovery lookup. Alternative identity policies remain open. | Observed in [AuthService](../../src/Unrolld.Business/Services/AuthService.cs). |
| Record rotating refresh tokens and a session limit. | Rotation replaces renewal credentials. Revocation does not always invalidate existing JWTs. | Observed in [AuthService](../../src/Unrolld.Business/Services/AuthService.cs) and [RefreshTokenOps](../../src/Unrolld.Business/Services/RefreshTokenOps.cs). |
| Record Identity password operations. | Framework services supply password validation, lockout, and reset-token behavior. Mocked tests do not prove provider behavior. | Observed in [Identity configuration](../../src/Unrolld.Data/ServiceCollectionExtensions.cs). |
| Mark recovery delivery incomplete. | The registered notification service logs reset tokens instead of delivering them to users. | Observed in [business registration](../../src/Unrolld.Business/ServiceCollectionExtensions.cs) and [ConsoleNotificationService](../../src/Unrolld.Business/Services/ConsoleNotificationService.cs). |

## Components and data

### Service boundary

[AuthController](../../src/Unrolld.Api/Controllers/AuthController.cs) calls [IAuthService](../../src/Unrolld.Business/Interfaces/IAuthService.cs).
[AuthService](../../src/Unrolld.Business/Services/AuthService.cs) uses Identity managers and `AppDbContext` directly.
It also uses `IAuthContext`, `INotificationService`, and `IOptions<JwtSettings>`.
[Business registration](../../src/Unrolld.Business/ServiceCollectionExtensions.cs) registers these business services with scoped lifetimes.

[AuthContext](../../src/Unrolld.Api/Helpers/AuthContext.cs) reads the JWT `sub` claim.
[AuthContextExtensions](../../src/Unrolld.Business/Helpers/AuthContextExtensions.cs) throws when the user identifier is absent.
`GetCurrentUserAsync` also rejects identifiers that Identity cannot resolve.
The service does not use the ignored `RefreshTokenRequest.UserId` property.

### Identity and refresh records

[AppUser](../../src/Unrolld.Data/Entities/AppUser.cs) extends `IdentityUser` with `CreatedAt`, `DeletedAt`, and navigation collections.
Identity uses string user identifiers.
[AppDbContext](../../src/Unrolld.Data/AppDbContext.cs) applies Identity mappings and separate entity configurations.

The [model snapshot](../../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs) gives username and email columns a 256-character maximum.
`NormalizedUserName` has a unique index.
`NormalizedEmail` has a non-unique index.
`AppUser.ConcurrencyStamp` is a concurrency token.
`RequireUniqueEmail = true` supplies an Identity validation check, not a database uniqueness constraint.

[RefreshToken](../../src/Unrolld.Data/Entities/RefreshToken.cs) contains `Id`, `Token`, `CreatedAt`, `ExpiresAt`, `RevokedAt`, `RevokeReason`, and `UserId`.
`IsActive` requires no revocation and an expiry strictly after the current UTC time.
[RefreshTokenConfiguration](../../src/Unrolld.Data/Configurations/RefreshTokenConfiguration.cs) makes `Token` required, unique, and at most 64 characters.
It stores `RevokeReason` as a string with a 32-character maximum.
The required user relationship uses cascade deletion.
Refresh records have no concurrency token or token-family relationship.

The service generates 64 random bytes and returns their Base64 representation.
It stores only the lowercase SHA-256 hexadecimal hash.
It creates a new refresh record and expiry for each successful issuance.

### Settings

| Setting | Class default | Repository configuration or explicit registration |
|---|---|---|
| Access lifetime | 15 minutes | [Base settings](../../src/Unrolld.Api/appsettings.json) and Development settings specify 15 minutes. |
| Refresh lifetime | 7 days | Base settings and Development settings specify 7 days. |
| Active refresh limit | 5 | Base settings specify 5. Development settings do not override this limit. |
| Failed password attempts | Framework option | [Identity registration](../../src/Unrolld.Data/ServiceCollectionExtensions.cs) explicitly sets 5. |
| Lockout duration | Framework option | Identity registration explicitly sets 15 minutes and enables lockout for new users. |
| Password policy | Framework option | Identity registration requires 8 characters, a digit, lowercase, uppercase, and a non-alphanumeric character. |
| Reset-token lifetime | Framework option | Identity registration sets `DataProtectionTokenProviderOptions.TokenLifespan` to one hour. |
| Authentication request limit | No options class | [RateLimitingExtensions](../../src/Unrolld.Api/Helpers/RateLimitingExtensions.cs) sets 10 requests per minute, per remote IP, without a queue. |

[JwtSettings](../../src/Unrolld.Business/Configuration/JwtSettings.cs) supplies the class defaults.
Deployment configuration can override JWT settings.
The implementation does not validate positive lifetime or session-limit values.
Username character checks and normalization use inherited Identity behavior.
The repository does not configure a separate username character set.

## Contracts and access control

### Requests and responses

All endpoints below use POST and request bodies.
All listed request fields have `[Required]`.
Names preserve the C# identifiers; normal ASP.NET JSON naming applies.

| Endpoint | Request fields | Access | Success |
|---|---|---|---|
| `api/auth/register` | `UserName`, `Email`, `Password` | Anonymous | 201 with `AuthResponse`. |
| `api/auth/login` | `UserName`, `Password` | Anonymous | 200 with `AuthResponse`. |
| `api/auth/refresh` | `RefreshToken` | Anonymous | 200 with `AuthResponse`. |
| `api/auth/forgot-password` | `Email` | Anonymous | Empty 200. |
| `api/auth/reset-password` | `Email`, `Token`, `NewPassword` | Anonymous | Empty 200. |
| `api/auth/revoke` | `RefreshToken` | Authenticated | 204. |
| `api/auth/change-password` | `CurrentPassword`, `NewPassword` | Authenticated | 204. |

[AuthController](../../src/Unrolld.Api/Controllers/AuthController.cs) applies the authentication rate-limit policy to all these endpoints.
`AuthResponse` contains `AccessToken`, `RefreshToken`, and `ExpiresAt`.
The response does not contain refresh expiry, a user profile, or a session identifier.

| Request model | Additional validation |
|---|---|
| [RegisterRequest](../../src/Unrolld.Business/Models/Auth/RegisterRequest.cs) | `UserName`: maximum 256. `Email`: email format. `Password`: minimum 8, without a DTO maximum. |
| [LoginRequest](../../src/Unrolld.Business/Models/Auth/LoginRequest.cs) | `UserName`: maximum 256. `Password`: no DTO length limit. |
| [RefreshTokenRequest](../../src/Unrolld.Business/Models/Auth/RefreshTokenRequest.cs) | No token length limit. `UserId` has `[JsonIgnore]`. |
| [ForgotPasswordRequest](../../src/Unrolld.Business/Models/Auth/ForgotPasswordRequest.cs) | Email format, without a DTO length maximum. |
| [ResetPasswordRequest](../../src/Unrolld.Business/Models/Auth/ResetPasswordRequest.cs) | Email format. `NewPassword`: maximum 128. `Token`: no length maximum. |
| [ChangePasswordRequest](../../src/Unrolld.Business/Models/Auth/ChangePasswordRequest.cs) | `CurrentPassword` and `NewPassword`: maximum 128 each. |

### Registration and login

`RegisterAsync` copies the requested username and email into a new user.
It calls `CreateAsync`, attempts the `User` role assignment, and issues credentials.
It does not require email confirmation in this flow.
It does not check the role-assignment result.

Duplicate username takes precedence over duplicate email and produces 409.
Duplicate email also produces 409.
Any error code beginning with `Password` produces a password-validation error with all returned descriptions.
Other Identity errors produce a business-validation error.

`LoginAsync` calls `PasswordSignInAsync` with `isPersistent: false` and `lockoutOnFailure: true`.
It uses `UserName`, without an email fallback.
Non-success results normally produce a general 401 failure.

For a locked account, the service checks the supplied password separately.
A wrong password produces the general failure, without ban details.
A correct password permits the lockout message or the latest active ban details.
[UserBanQueryExtensions](../../src/Unrolld.Business/Services/UserBanQueryExtensions.cs) selects bans without `UnbannedAt` and with no expiry or a future expiry.
Successful login does not independently check bans or update expired ban history.

### JWT validation

`GenerateAccessTokenAsync` includes `sub`, `email`, `username`, `jti`, `stamp`, and role claims.
It signs the JWT with HMAC-SHA256.
The service calculates response `ExpiresAt` separately from JWT expiry.

[AuthenticationExtensions](../../src/Unrolld.Api/Helpers/AuthenticationExtensions.cs) validates issuer, audience, lifetime, key, and algorithm.
It disables inbound claim mapping and sets zero clock skew.
Its non-development guard checks key character length, not UTF-8 byte length.

[ProblemDetailsJwtBearerEvents](../../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs) checks `sub` and `stamp` against the current user.
It does not independently check lockout, bans, deletion, or current roles.
In [ASP.NET Core Identity v10.0.6](https://github.com/dotnet/aspnetcore/blob/v10.0.6/src/Identity/Extensions.Core/src/UserManager.cs#L2804-L2821), password changes and resets update the security stamp.
After the store saves the new stamp, the next validation rejects a JWT with the old stamp.
The inspected tests do not verify this behavior through HTTP with the real Identity store.

### Renewal and revocation

`RefreshTokenAsync` hashes the submitted credential and loads its record with the user.
A revoked `Rotated` record triggers all-active refresh revocation and a reuse-detected 401.
This check precedes expiry validation.
An expired rotated record can therefore trigger reuse detection while that record remains stored.
Other missing, expired, or revoked records produce 401.

For a valid record, the service starts a transaction after the lookup.
It marks the old record `Rotated`, saves, issues replacement credentials, and commits.
It then deletes expired records and non-rotated revoked records for that user.
Expiry cleanup also removes expired rotated records.
Cleanup exceptions can produce 500 after the rotation has committed.

Issuance retains the newest active refresh records within the configured limit.
It marks excess older records `SecurityRevocation` before saving the new record.
The limit counts refresh records, not devices or access JWTs.

`RevokeRefreshTokenAsync` first rejects missing or inactive credentials with 401.
It then resolves the authenticated user and checks ownership.
Another user's active credential produces 403.
An owned active credential becomes `UserRevoked` and produces 204.
Repeated revocation produces 401, not an idempotent success.

[RefreshTokenOps](../../src/Unrolld.Business/Services/RefreshTokenOps.cs) changes only unrevoked, unexpired records.
Reuse detection, limit eviction, and explicit revocation do not explicitly update the security stamp.
Those operations do not guarantee immediate rejection of existing JWTs.
Refresh does not independently check lockout, bans, deletion, or security stamps.

### Password change and recovery

`ChangePasswordAsync` resolves the current user from `sub`.
It checks the current password through `CheckPasswordSignInAsync` with lockout enabled.
A locked account or wrong current password produces 401.
A transaction then spans `ChangePasswordAsync`, active refresh revocation, and commit.
A failed Identity change result produces password-validation 400.
The initial password check occurs before that transaction.

`ForgotPasswordAsync` looks up the account by email.
A missing account returns normally.
For an existing account, the service passes the generated reset token to `INotificationService`.
Neither recovery method checks email confirmation, lockout, ban status, or deletion status.
[ConsoleNotificationService](../../src/Unrolld.Business/Services/ConsoleNotificationService.cs) only logs the email and raw token at Information level.
It does not send an email or provide a recovery page.
Notification or token-generation exceptions can produce 500.

`ResetPasswordAsync` uses email, token, and new password with Identity.
Missing accounts and non-password failures produce the same generic 400.
Password failures produce password-validation 400.
Success revokes active refresh records and returns 200, without replacement credentials.
No transaction spans the password reset and refresh revocation.
[Identity v10.0.6 `ResetPasswordAsync`](https://github.com/dotnet/aspnetcore/blob/v10.0.6/src/Identity/Extensions.Core/src/UserManager.cs#L1035-L1057) does not clear lockout.

### Error responses

[ExceptionHandlingMiddleware](../../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs) maps authentication, authorization, conflict, and business failures to 401, 403, 409, and 400.
Password errors return 400 with an `errors` list.
Unhandled errors return generic 500.
[ProblemDetailsHelper](../../src/Unrolld.Api/Helpers/ProblemDetailsHelper.cs) adds `status`, `title`, `type`, and `traceId`.
Automatic model validation uses framework responses.
Rate limiting sets 429 without a custom error-body handler.

## Migration and rollout

This retrospective migration changes documentation only.
It requires no application deployment, schema migration, dependency change, or credential migration.
This record does not change application or database behavior.

The inspected [startup composition](../../src/Unrolld.Api/Program.cs) already calls automatic database migration.
This observation does not authorize another deployment or migration.
Any behavioral correction needs a separate reviewed change and updated requirements where applicable.

## Requirements coverage and verification

Each row maps one PRD criterion exactly.
Existing unit checks passed. Additional provider and HTTP checks remain planned.
The linked test classes contain the exact method names shown.

| PRD criterion | Design section | Planned verification |
|---|---|---|
| US-0001-AC-01 | [Registration and login](#registration-and-login) | Review `RegisterAsync_OnSuccess_ReturnsTokensAndCreatesUserWithRequestedUserName` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Review `Register_OnSuccess_Returns201WithResponse` in [AuthControllerTests](../../tests/Unrolld.Api.Tests/Controllers/AuthControllerTests.cs). |
| US-0001-AC-02 | [Registration and login](#registration-and-login) | Review `RegisterAsync_OnDuplicateUserName_ThrowsUsernameAlreadyInUse`, `RegisterAsync_OnDuplicateEmail_ThrowsEmailAlreadyInUse`, and `RegisterAsync_OnFailure_ThrowsPasswordValidationException` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Add real-provider uniqueness checks. |
| US-0001-AC-03 | [Registration and login](#registration-and-login) | Review `LoginAsync_OnSuccess_ReturnsTokensWithCorrectClaims` and `LoginAsync_OnInvalidCredentials_ThrowsUnauthorized` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Check real username normalization and rejection of email-only login. |
| US-0001-AC-04 | [Registration and login](#registration-and-login) | Review `LoginAsync_OnLockedOutAccount_ThrowsWithLockoutMessage`, `LoginAsync_WhenPermanentlyBanned_ThrowsWithReason`, and `LoginAsync_WhenLockedOutWithWrongPassword_ThrowsInvalidUsernameOrPassword` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Add real Identity checks for lockout and ban disclosure. |
| US-0001-AC-05 | [Renewal and revocation](#renewal-and-revocation) | Review `RefreshTokenAsync_OnValidToken_RevokesOldAndCreatesNew` and `RefreshTokenAsync_OnRevokedToken_RevokesAllUserTokensAndThrows` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Add concurrent rotation and expired-rotated checks. |
| US-0001-AC-06 | [Settings](#settings); [Renewal and revocation](#renewal-and-revocation) | Add session-limit and oldest-record eviction checks. No dedicated limit test exists in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Check JWT validity separately. |
| US-0001-AC-07 | [Renewal and revocation](#renewal-and-revocation) | Review `RevokeRefreshTokenAsync_OnOwnToken_RevokesSuccessfully`, `RevokeRefreshTokenAsync_OnTokenOwnedByDifferentUser_ThrowsForbidden`, and `RevokeRefreshTokenAsync_OnAlreadyRevokedToken_ThrowsUnauthorized` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). |
| US-0001-AC-08 | [Password change and recovery](#password-change-and-recovery) | Review `ChangePasswordAsync_OnSuccess_ChangesPasswordAndRevokesAllRefreshTokens` and `ChangePasswordAsync_OnWeakNewPassword_ThrowsPasswordValidationException` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Add transaction and security-stamp checks with real providers. |
| US-0001-AC-09 | [Password change and recovery](#password-change-and-recovery) | Review `ForgotPasswordAsync_OnExistingUser_SendsNotification` and `ForgotPasswordAsync_OnNonexistentUser_DoesNotSendNotification` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Check equal ordinary responses and incomplete delivery separately. |
| US-0001-AC-10 | [Password change and recovery](#password-change-and-recovery) | Review `ResetPasswordAsync_OnValidToken_Succeeds`, `ResetPasswordAsync_OnInvalidToken_ThrowsBusinessValidationException`, and `ResetPasswordAsync_OnSuccess_RevokesAllActiveRefreshTokens` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Add real-token expiry and password checks. |
| US-0001-AC-11 | [Requests and responses](#requests-and-responses); [Password change and recovery](#password-change-and-recovery) | Review `ChangePasswordAsync_OnWrongCurrentPassword_ThrowsAuthenticationException` and `ChangePasswordAsync_OnLockedOutAccount_ThrowsWithLockoutMessage` in [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs). Add HTTP authentication and actual lockout-count checks. |

[AuthContextTests](../../tests/Unrolld.Api.Tests/Helpers/AuthContextTests.cs) includes `UserId_WhenSubClaimPresent_ReturnsClaimValue` and `UserId_WhenSubClaimMissing_ReturnsNull`.
It also includes `UserId_WhenNoHttpContext_ReturnsNull`.
These checks cover claim reading, not authentication enforcement.

## Open questions and risks

### Security and delivery

- The notification service logs raw reset tokens at Information level. This exposes recovery credentials to log readers.
- [RequestLoggingMiddleware](../../src/Unrolld.Api/Middleware/RequestLoggingMiddleware.cs) matches exact sensitive property names, not `currentPassword` or `newPassword`.
- Debug request logging can expose password-change and reset passwords. Development configuration enables Debug logging.
- The service has no user-facing recovery delivery. A 200 response does not prove delivery.
- Ordinary revoke, reuse detection, and session-limit eviction do not immediately invalidate access JWTs.
- The reuse error states that all sessions ended, but the code only revokes active refresh records.
- The service does not independently reject banned or deleted users during refresh or reset.
- The product owner must decide delivery, session termination, lockout, and recovery eligibility policy.

### Atomicity and concurrency

- Registration does not wrap account creation, default-role assignment, and token creation in one transaction.
- Registration ignores `AddToRoleAsync` failure and can issue credentials without the expected default role.
- Reset can change the password before refresh revocation fails.
- Refresh reads token state before its transaction and has no conditional update or record concurrency token.
- Concurrent refreshes can defeat single-use expectations. Concurrent issuance can exceed the session limit.
- Session-limit eviction has no per-user lock. Equal creation times have no explicit tie-breaker.
- Cleanup runs after refresh commit without exception handling. A failure can withhold credentials after the old credential stops working.
- Rotated history lasts only until expiry cleanup removes it. No background cleanup appears in this flow.
- Email uniqueness lacks a database constraint. Concurrent duplicate-email behavior remains unverified.

### Validation and provider evidence

- Registration accepts passwords above 128 characters. Password change rejects current passwords above 128 characters.
- Email DTOs lack the mapped 256-character maximum. Provider failures can differ from normal validation errors.
- [AuthServiceTests](../../tests/Unrolld.Business.Tests/Services/AuthServiceTests.cs) substitutes Identity managers and uses EF InMemory.
- That fixture suppresses transaction-ignored warnings. It cannot establish PostgreSQL transaction or concurrency behavior.
- Controller tests call actions directly. They do not prove authorization, automatic validation, rate limiting, or middleware integration.
- Real-store security-stamp persistence, JWT rejection, reset-token single use, token expiry, and data-protection key persistence need integration checks.
- `PasswordSignInAsync` can involve framework sign-in behavior. The audit does not establish a cookie-free login contract.
- Normalization, lockout counters, and two-factor behavior still need integration checks.

### Standards differences

Auth methods omit cancellation tokens and operation logging required by the current project standards.
The service constructs `AuthResponse` inline instead of using a mapper.
Identity string identifiers follow the explicit Identity exception in the updated standards.
The reset transaction, email length validation, key-length wording, and logging gaps need review against shared standards.
These observations do not authorize exceptions or fixes.

## Implementation sequence

This sequence shows existing component dependencies, not a verified development history or a new implementation plan.

1. Identity supplies account persistence, password checks, lockout, and reset-token services.
2. `AuthService` coordinates those services with refresh records and the notification service.
3. Credential issuance reads current roles and creates access and refresh tokens.
4. `AuthController` exposes the account operations through the shared HTTP pipeline.
5. Existing unit tests substitute Identity managers and exercise selected service and controller paths.