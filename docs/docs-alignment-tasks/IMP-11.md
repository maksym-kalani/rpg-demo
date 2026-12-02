# IMP-11 — Enforce independent moderation restrictions and one active ban

- Status: Not started.
- Type: implementation.
- Source: [0008](../sdd/0008-user-moderation.md); [0002](../sdd/0002-account-access.md); [0007](../sdd/0007-user-deletion.md); [0007](../prd/0007-user-moderation.md).
- Decisions: `DEC-32`, `DEC-33`, `DEC-34`, `DEC-36`, `DEC-37`, `MOD-01`, `MOD-02`, `MOD-03`, `MOD-05`, `MOD-06`, `TECH-04`, `FACT-06`.
- Depends on: [IMP-01](IMP-01.md), [IMP-03](IMP-03.md), [IMP-19](IMP-19.md)

**Required work:**

- [ ] Reject ban and lift for deleted accounts. Preserve the existing lower-rank action hierarchy.
- [ ] Keep moderation bans, failed-password lockout, and deletion independent when changing Identity lockout state.
- [ ] Order ban/lift/replacement and related account changes under the common concurrency protocol. Permit at most one active moderation ban.
- [ ] Keep expiry history and require fresh usable credentials after ban expiry/lift. Never restore previously revoked sessions.
- [ ] Keep correct-password-only ban reason/end feedback and generic wrong-password failure. Retain the existing auth limiter.
- [ ] Do not add appeals, conduct workflows, or wider policy features.

**Acceptance:**

- [ ] Sequential ban and lift on deleted targets fail without changing deletion restrictions.
- [ ] Concurrent ban/ban, ban/lift, role/ban, deletion/ban, and failed-password-lockout changes preserve defined serial outcomes.
- [ ] At most one active ban exists after each operation, including legacy-state assessment and expired-but-not-lifted history.
- [ ] After ban/deletion commit, subsequent login, renewal, and authenticated requests fail while restricted.
- [ ] Expired/lifted bans preserve history and do not make old refresh credentials or JWTs usable.

**Current evidence:** [BansService.cs](../../src/Unrolld.Business/Services/BansService.cs); [UserBanConfiguration.cs](../../src/Unrolld.Data/Configurations/UserBanConfiguration.cs); [AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs).
