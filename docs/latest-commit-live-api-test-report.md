# Latest Commit Live API Test Report

- **API base URL:** `http://localhost:8080`
- **Run timestamp (UTC):** `2026-07-10T17:58:43Z`
- **Latest commit tested:** ``edbc366 Refactor user authentication and authorization to replace `ClaimsPrincipal` usage with `IAuthContext` ``
- **Seeded admin account used:** `admin@rpgdemo.local`
- **Result:** 21/21 scenarios passed

## Scope

Live black-box testing against the running API, focused on the latest commit's switch from passing `ClaimsPrincipal` into services to resolving the acting user through `IAuthContext`.

Primary risk areas covered:

- Current-user resolution in `ChangePasswordAsync`, `RevokeRefreshTokenAsync`, and ban/unban flows.
- JWT claim-shape edge cases around the raw `sub` claim used by `AuthContext`.
- Security-stamp invalidation after password changes and bans.
- Refresh-token ownership and revocation behavior.
- Authorization boundaries for anonymous, regular user, and admin requests.

## Run Notes

- Auth response tokens and refresh tokens were redacted from captured excerpts.
- The run waited 65 seconds before starting to avoid contamination from the fixed-window auth rate limiter.
- Test users were intentionally left in the dev database as audit/test data.
- A temporary ban created for User A was best-effort cleaned up via `/api/bans/unban` in the test script `finally` block.

## Scenario Results

| # | Scenario | Expected | Actual | Result | Response excerpt |
|---:|---|---:|---:|:---:|---|
| 1 | Admin login with seeded credential | `200` | `200` | PASS | `{"accessToken": "<redacted>", "refreshToken": "<redacted>", "expiresAt": "2026-07-10T18:13:42.0632736Z"}` |
| 2 | Register user A for auth-context/security-stamp checks | `201` | `201` | PASS | `{"accessToken": "<redacted>", "refreshToken": "<redacted>", "expiresAt": "2026-07-10T18:13:42.1838018Z"}` |
| 3 | Register user B for revoke ownership checks | `201` | `201` | PASS | `{"accessToken": "<redacted>", "refreshToken": "<redacted>", "expiresAt": "2026-07-10T18:13:42.2462968Z"}` |
| 4 | Anonymous request to moderator-only bans endpoint is challenged | `401` | `401` | PASS | `{"title": "Authentication required.", "status": 401, ...}` |
| 5 | Regular user token authenticates but lacks moderator role | `403` | `403` | PASS | `{"title": "Insufficient permissions.", "status": 403, ...}` |
| 6 | Forged valid-signature JWT without `sub` is rejected before AuthContext use | `401` | `401` | PASS | `{"title": "Authentication required.", "status": 401, ...}` |
| 7 | Forged valid-signature JWT with `sub` but missing security stamp is rejected | `401` | `401` | PASS | `{"title": "Authentication required.", "status": 401, ...}` |
| 8 | JWT containing only `nameidentifier`, not raw `sub`, is rejected | `401` | `401` | PASS | `{"title": "Authentication required.", "status": 401, ...}` |
| 9 | Bearer-authenticated user changes own password via `IAuthContext` user id | `204` | `204` | PASS | `` |
| 10 | Old access token is rejected after password-change security-stamp update | `401` | `401` | PASS | `{"title": "Authentication required.", "status": 401, ...}` |
| 11 | Old refresh token is revoked after password change | `401` | `401` | PASS | `{"title": "Invalid or expired refresh token.", "status": 401, ...}` |
| 12 | User A can login with new password after change | `200` | `200` | PASS | `{"accessToken": "<redacted>", "refreshToken": "<redacted>", "expiresAt": "2026-07-10T18:13:42.7672816Z"}` |
| 13 | New access token can call `RequireUser` endpoint | `200` | `200` | PASS | `{"items": [], "page": 1, "pageSize": 20, "totalCount": 0, ...}` |
| 14 | User B cannot revoke admin's refresh token | `403` | `403` | PASS | `{"title": "Token does not belong to the current user.", "status": 403, ...}` |
| 15 | User B revokes own refresh token using `IAuthContext` user id | `204` | `204` | PASS | `` |
| 16 | Revoked own refresh token cannot be used | `401` | `401` | PASS | `{"title": "Invalid or expired refresh token.", "status": 401, ...}` |
| 17 | Admin cannot ban self because acting user id is resolved from `IAuthContext` | `400` | `400` | PASS | `{"title": "You cannot ban yourself.", "status": 400, ...}` |
| 18 | Admin bans User A using controller/service path without `ClaimsPrincipal` parameter | `204` | `204` | PASS | `` |
| 19 | Banned User A new token is rejected after ban security-stamp update | `401` | `401` | PASS | `{"title": "Authentication required.", "status": 401, ...}` |
| 20 | Active ban query finds User A ban | `200` | `200` | PASS | `{"items": [{"id": "ea32878e-bcd8-48bb-be8d-b6e19a9a8e21", "userId": "00dd2a4a-7975-4f28-ac7e-7be1265a764b", ...}], ...}` |
| 21 | Unsupported ban sort field returns validation problem, not raw dynamic sort | `400` | `400` | PASS | `{"title": "Sort field 'NotAColumn' is not supported. Supported fields: BannedAt, BannedUntil.", "status": 400, ...}` |

## Edge Cases Specifically Exercised

- A correctly signed dev JWT with no `sub` claim.
- A correctly signed dev JWT with `sub` but no `stamp` claim.
- A correctly signed dev JWT using the legacy/nameidentifier claim instead of raw `sub`.
- Reusing old access and refresh tokens after a security-stamp-changing password update.
- Attempting to revoke another user's refresh token.
- Self-ban prevention through acting-user lookup from `IAuthContext`.
- Ban-induced security-stamp invalidation of an already-issued access token.
- Unsupported sort-field validation on the ban query endpoint.

## Found Bugs / Inconsistencies

No functional bugs or inconsistencies were found in the tested scenarios.

## Test Data Created

| Logical user | Email | UserId | Final state |
|---|---|---|---|
| admin | `admin@rpgdemo.local` | `00000000-0000-0000-0000-000000000001` | Not modified |
| user A | `authctx-a-20260710175841@example.test` | `00dd2a4a-7975-4f28-ac7e-7be1265a764b` | Password changed during test; temporary ban was best-effort unbanned in cleanup |
| user B | `authctx-b-20260710175841@example.test` | `aeb871e0-b96c-4254-9431-34b5619808e2` | Own refresh token revoked during test |

## Cleanup

The script attempted to unban User A in a `finally` block after the ban/security-stamp checks. Test users and historical token/ban records remain in the development database.
