ix # Username Primary Identifier Live API Test Report

- **API base URL:** `http://localhost:8080`
- **Run timestamp (UTC):** `2026-07-10T18:31:40Z`
- **Commit tested:** `018fe0a Switch AuthService and related models/tests from email-based to username-based authentication`
- **Seeded admin account used:** `admin@rpgdemo.local`
- **Result:** 10/12 scenarios passed
- **Unit/integration test suite:** `dotnet test` passed: 114/114 tests

## Scope

Live black-box testing focused on the username-as-primary-identifier change:

- Registration accepts a distinct `userName` and `email`.
- Login uses `userName`, not `email`.
- JWTs expose both `username` and `email` claims.
- Duplicate username/email behavior matches the plan.
- Admin role assignment looks up users by `userName`.
- Forgot-password remains email-based.

## Scenario Results

| # | Scenario | Expected | Actual | Result | Response excerpt |
|---:|---|---:|---:|:---:|---|
| 1 | Admin login uses `userName` field; seed username is email-shaped | `200` | `200` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>",...}` |
| 2 | Register accepts distinct `userName` and `email` | `201` | `201` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>",...}` |
| 3 | Registration JWT contains both `username` and `email` claims | claims present | claims present | PASS | `{"username":"uname-20260710183137","email":"uname-20260710183137@example.test",...}` |
| 4 | Duplicate username with different email returns username conflict | `409` | `409` | PASS | `"Username is already in use."` |
| 5 | Duplicate email with different username returns email conflict | `409` | `201` | **FAIL** | registration succeeded and returned tokens |
| 6 | Login succeeds with username and password | `200` | `200` | PASS | `{"accessToken":"<redacted>","refreshToken":"<redacted>",...}` |
| 7 | Login with email in `userName` field fails when username differs | `401` | `401` | PASS | `"Invalid username or password."` |
| 8 | Login with username and wrong password fails with username wording | `401` | `401` | PASS | `"Invalid username or password."` |
| 9 | Invalid username characters produce validation problem, not password error | `400` | `400` | PASS | `"Username 'bad username!' is invalid..."` |
| 10 | Forgot-password remains email-based for the test email | `200` | `500` | **FAIL** | `"An internal error occurred"` |
| 11 | Admin assign-role accepts `userName` lookup | `204` | `204` | PASS | empty body |
| 12 | Admin assign-role rejects legacy email-only payload | `400` | `400` | PASS | `"The UserName field is required."` |

## Bugs / Inconsistencies Found

### 1. Duplicate email registration is still allowed

The plan expects duplicate email registration to return `409` with `Email is already in use.`. Live API behavior allowed the second account to be created when `email` was reused with a different `userName`.

Evidence:

```sql
select "Email", count(*)
from "AspNetUsers"
where "Email" = 'uname-20260710183137@example.test'
group by "Email";
-- uname-20260710183137@example.test | 2
```

The database also has a non-unique email index:

```text
EmailIndex    CREATE INDEX "EmailIndex" ON public."AspNetUsers" ("NormalizedEmail")
UserNameIndex CREATE UNIQUE INDEX "UserNameIndex" ON public."AspNetUsers" ("NormalizedUserName")
```

Likely fix: explicitly set `options.User.RequireUniqueEmail = true` in `src/RpgDemo.Data/ServiceCollectionExtensions.cs`, and consider how to handle existing duplicate dev/test data before relying on email-based recovery.

### 2. Forgot-password can 500 after duplicate emails exist

After bug #1 created two accounts with the same email, `POST /api/auth/forgot-password` for that email returned `500` instead of `200`.

This appears to be fallout from allowing duplicate emails while `ForgotPasswordAsync` still uses `FindByEmailAsync`. Once email uniqueness is enforced, this path should be retested.

## Test Data Created

| Logical user | UserName | Email | Final state |
|---|---|---|---|
| primary test user | `uname-20260710183137` | `uname-20260710183137@example.test` | created; assigned `Moderator` role |
| duplicate-email bug user | `uname-20260710183137-other` | `uname-20260710183137@example.test` | created unexpectedly |

## Verification Commands

```bash
python3 /tmp/username_api_test.py
dotnet test
```
