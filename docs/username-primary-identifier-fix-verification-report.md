# Username Primary Identifier Fix Verification Report

- **API base URL:** `http://localhost:8080`
- **Run timestamp (UTC):** `2026-07-10T18:37:03Z`
- **Commit tested:** `018fe0a Switch AuthService and related models/tests from email-based to username-based authentication`
- **Fix verified:** `options.User.RequireUniqueEmail = true` in `src/RpgDemo.Data/ServiceCollectionExtensions.cs`
- **Live API result:** 12/12 scenarios passed
- **Automated test suite:** `dotnet test` passed: 114/114 tests

## Summary

The previous duplicate-email and forgot-password failures are resolved in the live API run.

## Scenario Results

| # | Scenario | Expected | Actual | Result |
|---:|---|---:|---:|:---:|
| 1 | Admin login uses `userName` field | `200` | `200` | PASS |
| 2 | Register accepts distinct `userName` and `email` | `201` | `201` | PASS |
| 3 | Registration JWT contains both `username` and `email` claims | claims present | claims present | PASS |
| 4 | Duplicate username with different email returns username conflict | `409` | `409` | PASS |
| 5 | Duplicate email with different username returns email conflict | `409` | `409` | PASS |
| 6 | Login succeeds with username and password | `200` | `200` | PASS |
| 7 | Login with email in `userName` field fails when username differs | `401` | `401` | PASS |
| 8 | Login with username and wrong password fails with username wording | `401` | `401` | PASS |
| 9 | Invalid username characters produce validation problem | `400` | `400` | PASS |
| 10 | Forgot-password remains email-based | `200` | `200` | PASS |
| 11 | Admin assign-role accepts `userName` lookup | `204` | `204` | PASS |
| 12 | Admin assign-role rejects legacy email-only payload | `400` | `400` | PASS |

## Commands Run

```bash
python3 /tmp/username_api_test.py
dotnet test
```

## Test Data Created

| UserName | Email | Final state |
|---|---|---|
| `uname-20260710183700` | `uname-20260710183700@example.test` | created; assigned `Moderator` role |

## Notes

The prior failed duplicate-email scenario now returns `409` with `Email is already in use.`. Because duplicate email creation is prevented, the forgot-password check for the same email now returns `200` as expected.
