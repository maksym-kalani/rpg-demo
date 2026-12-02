# IMP-04 — Remove all credential-count limits and count-based eviction

- Status: Not started.
- Type: implementation.
- Source: [0002](../sdd/0002-account-access.md); [0010](../sdd/0010-api-infrastructure.md); [0001](../prd/0001-account-access.md).
- Decisions: `DEC-05`, `DEC-15`, `DEC-40`, `AUTH-09`, `TECH-09`.
- Depends on: [IMP-03](IMP-03.md)

**Required work:**

- [ ] Remove MaxActiveSessionsPerUser from options, settings, configuration examples, and count-based issuance logic.
- [ ] Remove cap and eviction assumptions from application tests. Keep request rate limits and credential expiry.

**Acceptance:**

- [ ] Six or more concurrent valid logins issue usable credentials without rejecting or evicting another credential because of count.
- [ ] Refresh rotation does not count or evict unrelated active credentials.
- [ ] Source and settings contain no active-session count setting or count-limit enforcement.

**Current evidence:** [JwtSettings.cs](../../src/Unrolld.Business/Configuration/JwtSettings.cs); [AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs); [appsettings.json](../../src/Unrolld.Api/appsettings.json).
