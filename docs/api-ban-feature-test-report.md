# API Test Report — Ban Feature

- **API base URL:** `http://localhost:8080`
- **Run timestamp (UTC):** `2026-07-05T15:36:53+00:00`
- **Seeded admin account used:** `admin@rpgdemo.local`
- **Test users prefix:** `20260705153538`

## Scope

Exercised the new `/api/bans` endpoints together with related auth/admin behavior: role authorization, rank checks, model validation, permanent bans, temporary bans, re-ban superseding, unban, query filters, JWT security-stamp invalidation, refresh-token revocation, and banned-login feedback.

## Run Notes

- Successful auth responses had token values redacted in this report.
- Hit auth rate limit during 'Unbanned user can login', waited 65 seconds and retried.

## Scenario Results

| # | Scenario | Expected | Actual | Result | Response excerpt |
|---:|---|---:|---:|:---:|---|
| 1 | Admin login with seeded account | `200` | `200` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>","expiresAt":"<timestamp>"}` |
| 2 | Register user_a | `201` | `201` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>","expiresAt":"<timestamp>"}` |
| 3 | Register user_b | `201` | `201` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>","expiresAt":"<timestamp>"}` |
| 4 | Register user_c | `201` | `201` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>","expiresAt":"<timestamp>"}` |
| 5 | Register moderator_a | `201` | `201` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>","expiresAt":"<timestamp>"}` |
| 6 | Register moderator_b | `201` | `201` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>","expiresAt":"<timestamp>"}` |
| 7 | Admin assigns Moderator to moderator_a | `204` | `204` | PASS | `` |
| 8 | Admin assigns Moderator to moderator_b | `204` | `204` | PASS | `` |
| 9 | Moderator login after role assignment | `200` | `200` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>","expiresAt":"<timestamp>"}` |
| 10 | Anonymous cannot query bans | `401` | `401` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.2", "title": "Authentication required.", "status": 401, "traceId": "00-edd604a3f79ecef9e6b1f48a86a83a31-c12b533af1160c7a-00"}` |
| 11 | Regular user cannot query bans | `403` | `403` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.4", "title": "Insufficient permissions.", "status": 403, "traceId": "00-10cbe31140201e1a0e0e1fe27bb81177-225eae573ea7a855-00"}` |
| 12 | Admin can query bans | `200` | `200` | PASS | `[]` |
| 13 | Moderator can query bans | `200` | `200` | PASS | `[]` |
| 14 | Admin cannot ban self | `400` | `400` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.1", "title": "You cannot ban yourself.", "status": 400, "traceId": "00-898e72c3d693b46b544a0d678f1e79d5-a83f6a68cc0c3191-00"}` |
| 15 | Ban unknown user returns 404 | `404` | `404` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.5", "title": "User '00000000-0000-0000-0000-000000009999' not found.", "status": 404, "traceId": "00-cbfcfd2ecbe26449cc833636c1175681-11ff778ddfeaa976-00"}` |
| 16 | Past BannedUntil rejected | `400` | `400` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.1", "title": "BannedUntil must be a future UTC date.", "status": 400, "traceId": "00-a01be0849702fea989fe3e5622187507-6e170945587b9621-00"}` |
| 17 | Moderator cannot ban another moderator | `403` | `403` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.4", "title": "You don't have privileges to ban or unban this user.", "status": 403, "traceId": "00-9c129ef069dbb713b8f76c507323a7f8-7079657d6c6f9be4-00"}` |
| 18 | Moderator cannot ban admin | `403` | `403` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.4", "title": "You don't have privileges to ban or unban this user.", "status": 403, "traceId": "00-45b0702299d09664a76baeab334397a2-df80ebed86a1d1bb-00"}` |
| 19 | Reason length >500 rejected by model validation | `400` | `400` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.1", "title": "One or more validation errors occurred.", "status": 400, "errors": {"Reason": ["The field Reason must be a string or array type with a maximum length of '500'."]}, "traceId": "00-180f5fbd4f43fbde58b52f8ede6eadda-d254ef23a52f20ba-00"}` |
| 20 | Admin permanently bans user | `204` | `204` | PASS | `` |
| 21 | Active query includes permanent ban | `200` | `200` | PASS | `[{"id": "0d571319-1ecd-4014-9b14-1cf2fdb72471", "userId": "758f383c-79cf-41aa-afa0-546989de0409", "userEmail": "ban-user-a-20260705153538@example.test", "bannedAt": "2026-07-05T15:35:41.680855Z", "bannedUntil": null, "reason": "permanent API test ban", "bannedByEmail": "admin@rpgdemo.local", "unbannedAt": null, "unbannedByEmail": null, "unbanRea...` |
| 22 | Old access token rejected after ban security-stamp rotation | `401` | `401` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.2", "title": "Authentication required.", "status": 401, "traceId": "00-da5e0228a6eb9d115470873e5ac89633-f5a73d08e947c17c-00"}` |
| 23 | Refresh token revoked after ban | `401` | `401` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.2", "title": "Invalid or expired refresh token.", "status": 401, "traceId": "00-f743cdcc1db3b1f0a6b177cfed224d2e-2c272c87699cbae4-00"}` |
| 24 | Banned login with wrong password stays generic | `401` | `401` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.2", "title": "Invalid email or password.", "status": 401, "traceId": "00-2543f27b99e15925b0ba89f1dab21fe1-4b57ed5824705ad0-00"}` |
| 25 | Banned login with correct password shows permanent ban reason | `401` | `401` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.2", "title": "You are permanently banned. Reason: permanent API test ban", "status": 401, "traceId": "00-e7159eef6b50b87b8fc847faa4fe1a19-c208e9f4510b2c4d-00"}` |
| 26 | Re-ban supersedes existing active ban | `204` | `204` | PASS | `` |
| 27 | History shows superseded and new ban | `200` | `200` | PASS | `[{"id": "28f6b6be-cf72-4467-8ec8-84170305a13e", "userId": "758f383c-79cf-41aa-afa0-546989de0409", "userEmail": "ban-user-a-20260705153538@example.test", "bannedAt": "2026-07-05T15:35:42.286604Z", "bannedUntil": "2026-07-05T15:45:42.269478Z", "reason": "temporary superseding API test ban", "bannedByEmail": "admin@rpgdemo.local", "unbannedAt": nul...` |
| 28 | Admin unbans user | `204` | `204` | PASS | `` |
| 29 | Unban non-banned user rejected | `400` | `400` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.1", "title": "User is not currently banned.", "status": 400, "traceId": "00-2b9af8d5cc19c76b54669f336dfaa86d-519834782fce7737-00"}` |
| 30 | Unbanned user can login | `200` | `200` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>","expiresAt":"<timestamp>"}` |
| 31 | Moderator bans regular user | `204` | `204` | PASS | `` |
| 32 | Moderator unbans regular user | `204` | `204` | PASS | `` |
| 33 | Admin temporarily bans user | `204` | `204` | PASS | `` |
| 34 | Temp-banned user login shows temporary ban | `401` | `401` | PASS | `{"type": "https://tools.ietf.org/html/rfc9110#section-15.5.2", "title": "You are banned until 2026-07-05 15:36:50Z. Reason: short temporary API test ban", "status": 401, "traceId": "00-27b8157bbe88e97c023d24b599f77863-1242c4ddb7e12d3d-00"}` |
| 35 | Temp-banned user can login after BannedUntil passes | `200` | `200` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>","expiresAt":"<timestamp>"}` |
| 36 | ActiveOnly excludes naturally expired temp ban | `200` | `200` | PASS | `[]` |
| 37 | History keeps naturally expired temp ban | `200` | `200` | PASS | `[{"id": "06084c63-495d-4efc-ad3c-657c8022cc86", "userId": "42d75da5-25f4-4da4-9cf3-bbaf6fa4cb15", "userEmail": "ban-user-c-20260705153538@example.test", "bannedAt": "2026-07-05T15:36:47.70268Z", "bannedUntil": "2026-07-05T15:36:50.686183Z", "reason": "short temporary API test ban", "bannedByEmail": "admin@rpgdemo.local", "unbannedAt": null, "unb...` |
| 38 | Query by issuer with pagination | `200` | `200` | PASS | `[{"id": "06084c63-495d-4efc-ad3c-657c8022cc86", "userId": "42d75da5-25f4-4da4-9cf3-bbaf6fa4cb15", "userEmail": "ban-user-c-20260705153538@example.test", "bannedAt": "2026-07-05T15:36:47.70268Z", "bannedUntil": "2026-07-05T15:36:50.686183Z", "reason": "short temporary API test ban", "bannedByEmail": "admin@rpgdemo.local", "unbannedAt": null, "unb...` |
| 39 | Query by target and issuer intersection | `200` | `200` | PASS | `[{"id": "9de184a2-8de9-4339-9aa3-c2e7d7417702", "userId": "ce3b6879-1793-45dc-a19e-04cba29c0c7a", "userEmail": "ban-user-b-20260705153538@example.test", "bannedAt": "2026-07-05T15:36:47.63746Z", "bannedUntil": null, "reason": "moderator API test ban", "bannedByEmail": "ban-mod-a-20260705153538@example.test", "unbannedAt": "2026-07-05T15:36:47.67...` |
| 40 | Query clamps invalid page/pageSize to minimum | `200` | `200` | PASS | `[{"id": "06084c63-495d-4efc-ad3c-657c8022cc86", "userId": "42d75da5-25f4-4da4-9cf3-bbaf6fa4cb15", "userEmail": "ban-user-c-20260705153538@example.test", "bannedAt": "2026-07-05T15:36:47.70268Z", "bannedUntil": "2026-07-05T15:36:50.686183Z", "reason": "short temporary API test ban", "bannedByEmail": "admin@rpgdemo.local", "unbannedAt": null, "unb...` |

## Found Bugs / Inconsistencies

- No functional bugs or inconsistencies were found in the tested scenarios.

## Test Data Created

| Logical user | Email | UserId | Final ban state |
|---|---|---|---|
| admin | admin@rpgdemo.local | 00000000-0000-0000-0000-000000000001 | not modified |
| user_a | ban-user-a-20260705153538@example.test | 758f383c-79cf-41aa-afa0-546989de0409 | explicitly unbanned after permanent/re-ban tests |
| user_b | ban-user-b-20260705153538@example.test | ce3b6879-1793-45dc-a19e-04cba29c0c7a | explicitly unbanned after moderator test |
| user_c | ban-user-c-20260705153538@example.test | 42d75da5-25f4-4da4-9cf3-bbaf6fa4cb15 | temporary ban naturally expired |
| moderator_a | ban-mod-a-20260705153538@example.test | a80c4b13-caa5-4d38-8ea5-3b16eb7f3e2a | promoted to Moderator |
| moderator_b | ban-mod-b-20260705153538@example.test | cac744ee-e543-46dc-ab40-92c4bdd273e0 | promoted to Moderator |

## Cleanup

All active bans created by this run were either explicitly unbanned or allowed to expire. Test users and ban-history rows remain in the database for audit/history verification.
