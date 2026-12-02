# Live-data deletion inventory

This inventory supplies the data scope for [IMP-09](https://github.com/maksym-kalani/unrolld/pull/9) and the later [IMP-10 implementation](docs-alignment-tasks/IMP-10.md).
It is not a purge, a migration, or proof that current deletion is safe.

## Authority and revision

The approved [deletion PRD](prd/0006-user-deletion.md#business-rules) and [deletion SDD](sdd/0007-user-deletion.md#deletion-inventory-and-invariants) control this inventory.
The [discovery](sdd/0006-user-discovery.md#deleted-entries-and-attribution), [moderation](sdd/0008-user-moderation.md#history-mapping-and-deletion-privacy), and [role audit](sdd/0003-role-administration.md#durable-administrative-audit) rules also apply.
The source baseline is `c4842b24088204d7e47984f2c558b37e30fe5959`.

The inventory covers the current EF relational model and account references in `src/`.
It includes inherited Identity storage, not only fields declared in `AppUser`.
The model has 10 tables, 60 columns, 10 foreign keys, and 13 indexes.
Seven tables are Identity tables. Eight foreign keys point to `AspNetUsers`.
The generated relational table metadata matches the migration snapshot.
No database connection was made for this check.

## Disposition rules

| Code | Required disposition |
|---|---|
| R | Remove the former value or the affected credential/membership row from live account data. Do not keep a recoverable copy in another live table or serialized value. |
| X | Replace deleted-participant attribution with exactly `deleted user`. Remove its former identity reference from storage as well as responses. |
| P | Preserve the resource or shared definition under its existing access rules. Any condition in the field row also applies. |
| S | Separate work outside this account-deletion operation. This is not a promise to erase copies or keep them forever. |

R and X are invariants, not a choice between hard deletion and a tombstone schema.
[SDD 0007](sdd/0007-user-deletion.md#deletion-inventory-and-invariants) leaves that representation to implementation design.
If an anonymous record or replacement value is needed, it must not authenticate or resolve to the former account ID or person.
Do not retain an original-ID lookup map, encrypted recoverable ID, or deterministic hash.
Do not derive replacement names from old IDs, email addresses, or usernames.
The display label is `deleted user`; this does not select a replacement username or email format.
Any required replacement names and normalized names need collision-safe allocation and bounded safe retry or failure.
Repeated-deletion detection must not retain an identity-to-resource bridge.

Preserve all created or associated resources, including histories.
Change account-attribution metadata only. Do not inspect or rewrite resource content for PII.
A reason, review, description, name, or URL can therefore still contain personal text.
Do not claim full anonymity or legal compliance.

## Account and Identity columns

Sources: [context](../src/Unrolld.Data/AppDbContext.cs), [account entity](../src/Unrolld.Data/Entities/AppUser.cs), [Identity setup](../src/Unrolld.Data/ServiceCollectionExtensions.cs), and [snapshot](../src/Unrolld.Data/Migrations/AppDbContextModelSnapshot.cs).
The tables below list every mapped column once. R applies to the deleted account, not unrelated accounts.

### AspNetUsers

| Table | Column | Disposition |
|---|---|---|
| AspNetUsers | `Id` | R. Remove the original account key and every former-identity bridge. A retained anonymous key cannot encode or map back to it. |
| AspNetUsers | `UserName` | R. Remove the old username, including current `deleted-user-{user.Id}` values. Use X for displayed attribution. |
| AspNetUsers | `NormalizedUserName` | R. Remove the old normalized username and ID-derived replacement. Apply the same no-identity and collision rules as `UserName`. |
| AspNetUsers | `Email` | R. Remove the old email, including current `deleted-{user.Id}@deleted.invalid` values. No email snapshot may replace it. |
| AspNetUsers | `NormalizedEmail` | R. Remove the old normalized email and ID-derived replacement. |
| AspNetUsers | `PhoneNumber` | R. Remove the phone value. |
| AspNetUsers | `EmailConfirmed` | R. Remove prior confirmation state; any retained inert account state must not establish confirmed credentials. |
| AspNetUsers | `PhoneNumberConfirmed` | R. Remove prior confirmation state; any retained inert state is unconfirmed. |
| AspNetUsers | `PasswordHash` | R. Remove the password hash, not only access to the password action. |
| AspNetUsers | `SecurityStamp` | R. Invalidate old credentials atomically, then remove the old stamp. Any retained stamp must be fresh and must not make an anonymous record usable. |
| AspNetUsers | `ConcurrencyStamp` | R. Remove the former stamp. Any retained concurrency state must be non-identifying and follow the shared write protocol. It is not an access-revocation stamp. |
| AspNetUsers | `TwoFactorEnabled` | R. Remove enabled state; any retained inert state is disabled. Also remove the stored keys and recovery material below. |
| AspNetUsers | `LockoutEnabled` | R. Remove prior account state. If an anonymous record remains, its inert state cannot permit sign-in or recovery. |
| AspNetUsers | `LockoutEnd` | R. Remove the old lockout time. Do not use lockout alone as deletion or preserve it as an identity resolver. Ban history remains separate. |
| AspNetUsers | `AccessFailedCount` | R. Remove the former account's counter. Any retained inert state must not restore authentication. |
| AspNetUsers | `CreatedAt` | R. Remove the former account registration time from account metadata. This does not remove resource or history creation times. |
| AspNetUsers | `DeletedAt` | P only as non-identifying operational deletion state if such state remains. It must not carry the former key or link retained resources to the former identity. No retention duration is selected. |

`IsDeleted` is computed from `DeletedAt`; it has no mapped column.
There is no global deletion filter in the context.
Ordinary discovery must exclude deleted entries from items and totals.
Staff deleted entries use X and omit or null former IDs and personal fields.
Search, role filters, sorting, and totals must not recover erased identity values.

### Identity dependents and shared definitions

| Table | Column | Disposition |
|---|---|---|
| AspNetUserClaims | `Id` | R. Remove each deleted account claim row. |
| AspNetUserClaims | `UserId` | R. Remove its account link. |
| AspNetUserClaims | `ClaimType` | R. Remove with the row, even if the type itself contains copied identity metadata. |
| AspNetUserClaims | `ClaimValue` | R. Remove with the row, including serialized account details or credentials. |
| AspNetUserLogins | `LoginProvider` | R. Remove the deleted account's external-login row. Preserve unrelated provider configuration. |
| AspNetUserLogins | `ProviderKey` | R. Remove the external account identifier and any local lookup bridge. Provider-side copies are S. |
| AspNetUserLogins | `ProviderDisplayName` | R. Remove the copied provider display value with the row. |
| AspNetUserLogins | `UserId` | R. Remove its account link. |
| AspNetUserTokens | `UserId` | R. Remove all Identity token rows for this account. |
| AspNetUserTokens | `LoginProvider` | R. Remove with each stored token or key row, for every provider. |
| AspNetUserTokens | `Name` | R. Remove all token names and key slots, not only a selected token kind. |
| AspNetUserTokens | `Value` | R. Remove every stored value, including authenticator keys, recovery codes, and external authentication tokens if present. |
| AspNetUserRoles | `UserId` | R. Remove every membership for the deleted account. |
| AspNetUserRoles | `RoleId` | R for the membership row only. Preserve the shared role and other accounts' memberships. |
| AspNetRoles | `Id` | P. Shared role key, not an account key. |
| AspNetRoles | `Name` | P. Shared role definition; current roles are `Admin`, `Moderator`, and `User`. No account attribution is stored here by current source. |
| AspNetRoles | `NormalizedName` | P. Shared normalized role definition. |
| AspNetRoles | `ConcurrencyStamp` | P. Shared role concurrency state, not the deleted account's stamp. |
| AspNetRoleClaims | `Id` | P. Shared role-claim key. Remove an affected row if it serves only as a former-account identity bridge. |
| AspNetRoleClaims | `RoleId` | P. Shared role association, not an account FK. |
| AspNetRoleClaims | `ClaimType` | P for unrelated role metadata. R/X for any structured copied reference to the deleted identity. |
| AspNetRoleClaims | `ClaimValue` | P for unrelated role metadata. R/X for any structured copied reference to the deleted identity. |

Identity setup uses EF stores and default token providers.
The absence of a current external-login or two-factor endpoint does not exclude their mapped storage from deletion.
No application writer to user claims, role claims, user logins, or Identity token values is present at this baseline.
These generic text slots can hold structured identity references without an account FK.
Before IMP-10 acceptance, verify their supported formats and stored metadata, including references to the deleted person in another account's claim rows.
Remove or replace such copied identity metadata without removing unrelated claims or roles.
This account-metadata check is not permission to inspect retained resource content.
Do not assume a generated reset token is a row in `AspNetUserTokens`. The current flow uses the configured Identity provider.

## Application columns

Sources: [refresh entity](../src/Unrolld.Data/Entities/RefreshToken.cs), [ban entity](../src/Unrolld.Data/Entities/UserBan.cs), [catalog entity](../src/Unrolld.Data/Entities/GameSystem.cs), and their [configurations](../src/Unrolld.Data/Configurations).

| Table | Column | Disposition |
|---|---|---|
| RefreshTokens | `Id` | R. Remove the deleted account's credential row, including replay history that would retain a former-identity bridge. |
| RefreshTokens | `UserId` | R. Remove the original account link in active, expired, rotated, and previously revoked rows. |
| RefreshTokens | `Token` | R. Remove every stored token hash. Revocation alone is not identity cleanup. |
| RefreshTokens | `CreatedAt` | R with the credential row. |
| RefreshTokens | `ExpiresAt` | R with the credential row. |
| RefreshTokens | `RevokedAt` | R with the credential row. |
| RefreshTokens | `RevokeReason` | R with the credential row. No token-to-former-account replay resolver may remain. |
| UserBans | `Id` | P. Keep the stable ban resource ID, but not a resolvable former-account link. |
| UserBans | `UserId` | X. Remove the deleted target's account reference and preserve the ban row with anonymous target attribution. |
| UserBans | `BannedByUserId` | X when the issuer is deleted. Preserve a non-deleted issuer's stable ID and use current display details. |
| UserBans | `UnbannedByUserId` | X when the lift or replacement actor is deleted. Preserve a non-deleted actor's stable ID and current display details. Do not confuse an absent actor with a known deleted actor. |
| UserBans | `BannedAt` | P. Keep the action time. |
| UserBans | `BannedUntil` | P. Keep the restriction end, including null for a permanent ban. |
| UserBans | `Reason` | P unchanged. Retained content; no PII inspection or rewriting. |
| UserBans | `UnbannedAt` | P. Keep lift or replacement time; deletion must not lift a ban. |
| UserBans | `UnbanReason` | P unchanged. Retained content; no PII inspection or rewriting. |
| GameSystems | `Id` | P unchanged. Resource identifier; no mapped account owner or creator link exists. |
| GameSystems | `Name` | P unchanged. Retained content, even if it contains a person's name. |
| GameSystems | `Description` | P unchanged. Retained content, even if it contains PII. |
| GameSystems | `CoverImageUrl` | P unchanged. Retained content reference, not a mapped account FK. Do not rewrite embedded identity text in the URL. External files/copies are S. |
| GameSystems | `CreatedAt` | P unchanged. Resource creation time, not account registration metadata. |

`RefreshToken.IsExpired`, `IsRevoked`, and `IsActive`, and `UserBan.IsActive` are computed, not columns.
The current refresh `Token` holds a 64-character SHA-256 hash, not the raw issued secret.
Any future anonymous operational summary needs separate justification and must retain no credential, original account key, or identity lookup bridge.
This does not permit keeping the current refresh rows merely because they are revoked.

## Every mapped relationship

Each relation below targets the principal's `Id` column.
Delete actions describe the current model, not a selected implementation strategy.

| Dependent table | FK column | Principal table | Current delete action | Required disposition |
|---|---|---|---|---|
| AspNetRoleClaims | `RoleId` | AspNetRoles | Cascade | P shared role claims, subject to structured identity cleanup above. Account deletion must not delete the role. |
| AspNetUserClaims | `UserId` | AspNetUsers | Cascade | R affected claim rows. |
| AspNetUserLogins | `UserId` | AspNetUsers | Cascade | R affected external-login rows. |
| AspNetUserRoles | `RoleId` | AspNetRoles | Cascade | P role; R affected account memberships only. |
| AspNetUserRoles | `UserId` | AspNetUsers | Cascade | R affected account memberships. |
| AspNetUserTokens | `UserId` | AspNetUsers | Cascade | R every affected token/key row. |
| RefreshTokens | `UserId` | AspNetUsers | Cascade | R every affected credential row, in all states. |
| UserBans | `UserId` | AspNetUsers | Cascade | X target metadata; P all ban rows. Current cascade is unsafe for a future account-row removal. |
| UserBans | `BannedByUserId` | AspNetUsers | SetNull | X deleted issuer metadata; P ban. Null alone does not specify the required label or distinguish a deleted actor. |
| UserBans | `UnbannedByUserId` | AspNetUsers | SetNull | X deleted lift/replacement actor metadata; P ban. Preserve absent-versus-deleted meaning without an old-ID map. |

The eight CLR navigations are views of these same relations, not extra stored identity fields:
`AppUser.RefreshTokens`, `AppUser.UserRoles`, `AppUserRole.User`, `AppUserRole.Role`, `RefreshToken.User`, `UserBan.User`, `UserBan.BannedByUser`, and `UserBan.UnbannedByUser`.
There are no shadow properties, owned account values, or additional mapped account relations in this baseline model.
The implementation must transform references before any destructive cascade can remove retained history.
Soft deletion does not trigger database delete actions, so it must not rely on `SetNull` to clear actors.

### Keys and indexes

All 10 tables have primary keys.
`AspNetUserLogins` uses (`LoginProvider`, `ProviderKey`), `AspNetUserRoles` uses (`UserId`, `RoleId`), and `AspNetUserTokens` uses (`UserId`, `LoginProvider`, `Name`).
Every other primary key is `Id`.
A primary key containing an account or provider identifier must not survive as an anonymous identity bridge.

| Table | Current index | Columns | Consequence |
|---|---|---|---|
| AspNetRoleClaims | `IX_AspNetRoleClaims_RoleId` | `RoleId` | P shared lookup. |
| AspNetRoles | `RoleNameIndex` | `NormalizedName` | Unique; P shared role names. |
| AspNetUserClaims | `IX_AspNetUserClaims_UserId` | `UserId` | R affected account links. |
| AspNetUserLogins | `IX_AspNetUserLogins_UserId` | `UserId` | R affected account links. |
| AspNetUserRoles | `IX_AspNetUserRoles_RoleId` | `RoleId` | R deleted membership entries, not the role. |
| AspNetUsers | `EmailIndex` | `NormalizedEmail` | Not unique in the current model. R former values; do not infer concurrency-safe email uniqueness from Identity options. |
| AspNetUsers | `UserNameIndex` | `NormalizedUserName` | Unique. R former values; collision-safe replacements if required. |
| RefreshTokens | `IX_RefreshTokens_Token` | `Token` | Unique. R every affected token hash. |
| RefreshTokens | `IX_RefreshTokens_UserId` | `UserId` | R affected account links. |
| UserBans | `IX_UserBans_BannedByUserId` | `BannedByUserId` | X deleted issuers; no former-ID lookup. |
| UserBans | `IX_UserBans_UnbannedByUserId` | `UnbannedByUserId` | X deleted lift/replacement actors. |
| UserBans | `IX_UserBans_UserId` | `UserId` | X deleted targets; preserve history. |
| UserBans | `IX_UserBans_UserId_Active` | `UserId` | Filter is `"UnbannedAt" IS NULL`. X deleted targets; preserve action state. |

Indexes are not independent copies that may retain old values after their rows change.
This statement covers logical live data, not database pages, WAL, snapshots, or backups.

## Source and serialized account references

These are current source paths, not additional EF tables.
No mapped application JSON/blob identity column exists at this baseline.
Identity claims and token values remain generic serialized-metadata slots as described above.

| Surface and source | Current identity or credential reference | Required disposition |
|---|---|---|
| [AuthService](../src/Unrolld.Business/Services/AuthService.cs), `GenerateAccessTokenAsync`; [claim constants](../src/Unrolld.Business/Constants/StringConstants.cs) | JWT `sub` = account ID, `email`, `username`, `stamp`, and role claims. `jti` is a random token ID; issuer, audience, and expiry are token metadata. | R old live account/stamp links; reject subsequent authentication after deletion commits. Already issued token bytes are S and can still contain the old claims. Do not create an authenticatable anonymous replacement. |
| [Bearer validation](../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs); [authentication setup](../src/Unrolld.Api/Helpers/AuthenticationExtensions.cs) | Reads `sub` and `stamp`, looks up the account, and compares the current stamp. Identity password sign-in is also invoked by `AuthService`. | R old credential authority. Prove cutoff with the selected storage transformation and real Identity, including any issued Identity authentication ticket/cookie. A matching old stamp must not authorize a deleted account. |
| [AuthContext](../src/Unrolld.Api/Helpers/AuthContext.cs), [interface](../src/Unrolld.Business/Interfaces/IAuthContext.cs), [helper](../src/Unrolld.Business/Helpers/AuthContextExtensions.cs) | Request-local actor ID from JWT `sub`; used by deletion, moderation, password change, and refresh revocation. | Do not persist a replacement mapping. Revalidate actor and target through the shared write protocol. Already executing requests are not cancelled. |
| [AuthResponse](../src/Unrolld.Business/Models/Auth/AuthResponse.cs); `AuthService.GenerateRefreshTokenAsync`, rotation, revocation, and replay | Serialized access token, raw refresh secret, expiry; stored refresh hash and `UserId` join; token ownership checks. | R every affected stored credential/link, not only active rows. S for client-held response bytes. No replay-history exception to former-identity cleanup. |
| [RefreshTokenRequest](../src/Unrolld.Business/Models/Auth/RefreshTokenRequest.cs) | `RefreshToken`; `UserId` is marked `JsonIgnore`. Its comment says server-set, but current controller does not populate it and service resolves actor separately. | Request-local input, not another store. Do not permit this property to become a persisted identity bridge or a client-selected actor. |
| [Auth request DTOs](../src/Unrolld.Business/Models/Auth), [AuthController](../src/Unrolld.Api/Controllers/AuthController.cs), and `AuthService` | Registration username/email/password; login username/password; forgot/reset email and reset token; password-change current/new passwords. Reset proof is generated through Identity and passed to the notifier. | R local account/credential authority; deny recovery for deleted accounts. No application reset-token table is present. Inputs are request-local; delivered proof and captured request copies are S. Never persist them as deletion lookup history. |
| [UsersController](../src/Unrolld.Api/Controllers/UsersController.cs), [UsersService](../src/Unrolld.Business/Services/UsersService.cs), [UserMapper](../src/Unrolld.Business/Mappers/UserMapper.cs), [UserResponse](../src/Unrolld.Business/Models/Users/UserResponse.cs), [query](../src/Unrolld.Business/Models/Users/UserQueryRequest.cs) | Delete route `id`; list `Id`, `UserName`, `Email`, `CreatedAt`, `Roles`, `IsBanned`, `IsDeleted`; search and role/ban/deletion filters; ID tie-breaker and ban joins. | R former account fields and joins; X staff deleted attribution. Exclude deleted accounts from ordinary items/totals. No old-ID tie-breaker, search hit, role filter, or count may reattach erased identity. Preserve unrelated accounts. |
| [Ban requests](../src/Unrolld.Business/Models/Bans), [BansController](../src/Unrolld.Api/Controllers/BansController.cs), [BansService](../src/Unrolld.Business/Services/BansService.cs), [query helpers](../src/Unrolld.Business/Services/UserBanQueryExtensions.cs) | Request `UserId`; filters `TargetUserId`, `IssuerUserId`; target, issuer, and lift/replacement actor assignments and joins. Replacing a ban writes the actor to `UnbannedByUserId`. | X each deleted participant independently, across all rows and states. Former IDs must not resolve through filters or totals. P unrelated participant IDs and current details. Deletion creates no ban or lift, and later actions reject deleted targets. |
| [UserBanMapper](../src/Unrolld.Business/Mappers/UserBanMapper.cs), [UserBanResponse](../src/Unrolld.Business/Models/Bans/UserBanResponse.cs) | Target `UserId` and joined `UserEmail`; joined `BannedByEmail` and `UnbannedByEmail`. Current response has no actor-ID fields. | X deleted participants with no old ID/email/link. P ban `Id`, reasons, times, state. Non-deleted participant details remain current, not historical email snapshots. Future actor-ID output must use the same rule. |
| [AssignRoleRequest](../src/Unrolld.Business/Models/Auth/AssignRoleRequest.cs), [AdminController](../src/Unrolld.Api/Controllers/AdminController.cs), `AuthService.AssignRoleAsync` | Target lookup by username; canonical role and Identity membership write. No durable administrative-audit entity or writer exists now. | R deleted membership and target lookup values. Future audit participants follow X; the successful role addition's role/time stay P. Do not invent past audit actors or timestamps. |
| [GameSystemService](../src/Unrolld.Business/Services/GameSystemService.cs), [controller](../src/Unrolld.Api/Controllers/GameSystemsController.cs), [mappers](../src/Unrolld.Business/Mappers/GameSystemMapper.cs) | Catalog create/update/delete uses resource IDs, not creator/owner account references. Authorization uses role policies. | P all catalog rows and content during account deletion. Do not infer a missing owner relationship from the authenticated caller or add one in this task. |
| [Interfaces](../src/Unrolld.Business/Interfaces), [role policies](../src/Unrolld.Api/Helpers/AuthorizationExtensions.cs), [roles](../src/Unrolld.Business/Models/Auth/AppRoles.cs), [composition](../src/Unrolld.Api/Program.cs), [paged query helper](../src/Unrolld.Business/Services/PagedQueryExtensions.cs) | Service contracts and role names; request-local entity projections. No additional identity store. | Preserve shared contracts/configuration except later implementation changes needed for the rules above. Do not add a session store or hidden identity mapping. |

## Retained resources and future obligations

| Resource or association | Current evidence | Required rule |
|---|---|---|
| Game systems and their content | Five mapped columns; no creator, owner, author, participant, assignment, or account-association FK. | P unchanged. No existing attribution field needs replacement. Future account relationships must join this inventory before release. |
| Ban history | Current `UserBans` target and two actor relations. | P all ban rows, reasons, times, and state. X only the deleted participants. Preserve existing staff visibility. |
| Role membership | Current `AspNetUserRoles`. | R permission-bearing memberships. Do not treat them as retained permission grants. The separate administrative history is P once implemented. |
| Administrative role audit | Required by SDD 0003; no mapped audit table now. Future fields are actor, target, canonical role, and UTC time. | P the audit record, role, and time; X each deleted actor/target. No former ID, old-email snapshot, resolver, export link, or join may remain. This is an implementation obligation, not a claim of current storage. |
| Reviews and ratings | [PRD 0008](prd/0008-game-system-ratings-and-reviews.md) is backlog; no mapped review or rating entity exists. | P future review/resource rows and review content unchanged; X deleted author attribution. Do not implement ratings, reviews, or new policy in IMP-09. |

The review PRD currently spells its label `Deleted user`.
This inventory uses the deletion SDD's required exact label `deleted user`.
Resolve that display-text difference before review implementation; do not change approved specifications or implement reviews in this task.

| Future resource or association | Current evidence | Required rule |
|---|---|---|
| Other future created or associated resources | No other mapped domain table or account association exists now. | Inventory creator, owner, author, participant, membership, assignment, and serialized account metadata before release. Preserve resources and visibility; remove credentials/permissions and apply X without an identity bridge. |
| Shared working-Admin/concurrency state | Required by SDD 0007; exact new storage not selected. | Any future fields or participant references must join this inventory. Coordination cannot retain a former-account map after deletion. |

## Separate operational boundaries

No log, backup, history, or audit retention period has been selected.
Preserving history in this operation is not a retention schedule.
Obtain separate decisions before imposing any duration or purge policy.

| Surface | Current source or boundary | Disposition |
|---|---|---|
| HTTP and application logs | [RequestLoggingMiddleware](../src/Unrolld.Api/Middleware/RequestLoggingMiddleware.cs) currently logs raw paths/queries and selected-masked bodies/headers. `UsersService` and `BansService` log IDs. [Exception middleware](../src/Unrolld.Api/Middleware/ExceptionHandlingMiddleware.cs) logs exception objects; account errors can contain IDs or names. Catalog logs can include resource names. | S for existing copies. New requests must follow metadata-only HTTP logs and secret-safe logging under [SDD 0010](sdd/0010-api-infrastructure.md#request-logging). Do not copy former identity into new deletion logs or treat logs as the administrative audit. |
| Recovery notification copies | [ConsoleNotificationService](../src/Unrolld.Business/Services/ConsoleNotificationService.cs) currently logs email and raw reset token; [notifier interface](../src/Unrolld.Business/Interfaces/INotificationService.cs) passes both. | S existing log or delivered copies; R local credential authority. Secret-safe notification/logging correction remains separate. This document sends no email. |
| Issued JWTs, refresh/reset proof, Identity tickets/cookies, and API responses | Held by clients, browsers, recipients, or captured traffic. [Swagger setup](../src/Unrolld.Api/Helpers/SwaggerExtensions.cs) accepts bearer tokens. | S old bytes and external copies. R their authority after deletion through current committed account state. Do not claim remote erasure or cancellation of requests already executing. |
| Development OAuth helper | [oauth-test.html](../src/Unrolld.Api/wwwroot/oauth-test.html) uses `localStorage` keys `oauth-test:accessToken`, `oauth-test:refreshToken`, and `oauth-test:${id}` for its eight input fields. Those include `googleIdToken`, `discordCode`, and serialized `telegramPayload`. `sessionStorage` holds `oauth-test:discordState`; callback URL parameters hold code/state. Output can display copied auth responses. | S browser storage, URL/history, clipboard, and provider copies. The clear-tokens button removes only the access/refresh keys, not the other saved inputs. These are not server EF rows. The helper calls planned external endpoints; current API controllers do not implement those endpoints. |
| Provider-side accounts and objects | Mapped Identity external-login/token slots exist, but no current application external-auth endpoint or provider data store exists. | R local linked credentials if present. S provider accounts, previously issued provider tokens, and external resource copies; no provider-side revocation/erasure promise is selected. |
| Backups, replicas, WAL, snapshots, and exports already outside the live operation | No deletion retention configuration is selected in these specs. | S separate operational decisions. New authentication must read authoritative committed state, not a lagging copy. A live application export or projection must still apply X; calling live identity metadata an export does not exempt it. |
| Migration and source history, static seeds, test fixtures, build outputs | [Migrations](../src/Unrolld.Data/Migrations) include static role/account seeds. Applied schema history records migration IDs and versions, not per-user audit. Tests use fixtures, not a production account inventory. | S source/history cleanup. Do not rewrite deployed migrations or change the selected seed policy. Any seed-created live account and membership still receive the same deletion rules when eligible. |
| Shared application secrets and runtime infrastructure | JWT signing settings, Identity DataProtection keys, provider configuration, and IP-keyed [rate limiting](../src/Unrolld.Api/Helpers/RateLimitingExtensions.cs) are not per-account EF records. | P shared configuration/keys for unrelated users; S separate operational lifecycle decisions. Do not destroy shared keys as a substitute for account deletion or claim that this erases old token contents. |

## Evidence and maintenance

The metadata check constructed `AppDbContext` with the real Npgsql provider and read `IDesignTimeModel.Model.GetRelationalModel()`.
It initialized the real `IMigrationsAssembly.ModelSnapshot` and compared tables, columns, types/nullability, primary keys, foreign keys/delete actions, and indexes/filters.
It found 10 tables, 60 columns, 10 foreign keys (8 account FKs), 13 indexes, and 8 navigations, with no shadow properties.
All relational table metadata matched the snapshot. Eleven migrations were inspected, including the no-operation navigation migration and both seed migrations.
This verifies schema coverage, not deployed data contents or deletion execution.

The scratch evidence set is `unrolld-imp09-*`: `model/Inventory.csproj`, `model/Program.cs`, `model.json`, `snapshot.json`, `model-summary.json`, `verify.py`, `verification.json`, and `source-scan.json`.
It is local review evidence, not a required repository path or a production artifact.
The verifier compares every field, relation, and index row above against the generated metadata, checks relative links, and records source-reference scan coverage.
It does not prove privacy from a keyword scan alone.
Source review traced the current account/credential writers, query joins/filters, DTOs/mappers, auth claims, notifier, logging paths, development browser copies, and migration seeds.

Before IMP-10 acceptance:

1. Select and document a storage transformation that meets every R/X/P rule without an original-ID bridge. Reconcile repeated-deletion detection and staff deleted entries with that transformation.
2. Re-run the real-model comparison on the implementation revision. Add every new audit, coordination, resource, and serialized identity reference.
3. Assess existing ID-derived deleted-account values and all historical credential states. Do not assume the current `DeletedAt` migration performs cleanup.
4. Prove atomic cleanup, resource/content preservation, exact `deleted user` attribution, safe filters/exports, and access cutoff. Use the approved implementation-verification scope.
5. Verify concurrent issuance, role, moderation, password, lockout, recovery, and last-working-Admin transitions cannot restore erased identity or access. This inventory supplies coverage, not those implementation results.
