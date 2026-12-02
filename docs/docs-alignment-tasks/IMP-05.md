# IMP-05 — Apply password and recovery policy with atomic account-wide termination

- Status: Not started.
- Type: implementation.
- Source: [0002](../sdd/0002-account-access.md); [0008](../sdd/0008-user-moderation.md); [0007](../sdd/0007-user-deletion.md); [0001](../prd/0001-account-access.md).
- Decisions: `DEC-04`, `DEC-05a`, `DEC-06`, `DEC-07`, `DEC-08`, `DEC-09`, `DEC-10`, `DEC-12`, `AUTH-01`, `AUTH-02`, `AUTH-03`, `AUTH-04`, `AUTH-06`, `TECH-15`, `FACT-10`.
- Depends on: [IMP-01](IMP-01.md), [IMP-03](IMP-03.md), [IMP-14](IMP-14.md)

**Required work:**

- [ ] Reject recovery request and completion for banned or deleted accounts without exposing account eligibility in the public response.
- [ ] Clear only failed-password lockout and its counter after a successful reset. Preserve bans and deletion restrictions.
- [ ] Commit password change/reset, required security-stamp effects, lockout updates, and refresh revocation atomically.
- [ ] End every session after change/reset, including the current session. Require a new login.
- [ ] Keep the confirmed password composition, 8-128 character policy, one-hour reset expiry, and no separate email confirmation.
- [ ] Keep synchronous notification and safe failure boundaries. Do not select deferred SMTP or token-handoff details.

**Acceptance:**

- [ ] Reset of a merely failed-password-locked account succeeds with a valid token, clears the counter, and does not bypass a concurrent ban/deletion.
- [ ] Banned/deleted accounts cannot request or complete a usable recovery operation.
- [ ] A revocation or lockout-write fault rolls back the password and all related writes.
- [ ] Old JWTs and refresh credentials fail after a successful change/reset. Used reset tokens cannot succeed again with real Identity.
- [ ] Unknown, ineligible, and delivery-failure paths obey the approved safe disclosure contract; unresolved SMTP details remain blocked.

**Current evidence:** [AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs); [ServiceCollectionExtensions.cs](../../src/Unrolld.Data/ServiceCollectionExtensions.cs).
