# IMP-03 — Complete stamp-based logout, replay termination, and atomic refresh rotation

- Status: Not started.
- Type: implementation.
- Source: [0002](../sdd/0002-account-access.md); [0010](../sdd/0010-api-infrastructure.md); [0008](../sdd/0008-user-moderation.md); [0007](../sdd/0007-user-deletion.md); [0001](../prd/0001-account-access.md).
- Decisions: `DEC-03`, `DEC-03a`, `DEC-05`, `DEC-10`, `DEC-13`, `DEC-14`, `DEC-33`, `DEC-38`, `DEC-39`, `DEC-41`, `DEC-53`, `AUTH-07`, `AUTH-08`, `TECH-01`, `TECH-02`, `TECH-03`, `TECH-04`, `TECH-15`.
- Depends on: [IMP-01](IMP-01.md)

**Required work:**

- [ ] Keep POST api/auth/revoke. Select the account from authenticated identity and require no refresh-token body.
- [ ] Atomically change the security stamp and revoke all active refresh credentials for logout and eligible rotated-token replay.
- [ ] Detect rotated-token replay only before that token's original expiry. Commit termination before returning its authentication failure.
- [ ] Re-check current account restrictions during login and renewal. Concurrent issuance must not restore access after termination.
- [ ] Make refresh single-use under the account concurrency protocol. Preserve hashed storage, 15-minute access, seven-day sliding refresh, and no absolute session age.
- [ ] Use bounded cleanup after rotation. Cleanup failure must not withhold an already committed successful token response.

**Acceptance:**

- [ ] After logout or replay termination completes, old JWTs and active refresh credentials fail on all devices. In-flight requests are not cancelled.
- [ ] A replay at or after original expiry cannot terminate later sessions. Retained expired history does not extend this window.
- [ ] An explicitly revoked non-rotated token fails without an unintended replay side effect.
- [ ] Concurrent refresh/refresh and refresh/termination tests cannot return access usable after the committed cutoff.
- [ ] A cleanup fault returns the committed rotation response and leaves cleanup retryable without secret logs.

**Current evidence:** [AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs); [AuthController.cs](../../src/Unrolld.Api/Controllers/AuthController.cs); [ProblemDetailsJwtBearerEvents.cs](../../src/Unrolld.Api/Helpers/ProblemDetailsJwtBearerEvents.cs).
