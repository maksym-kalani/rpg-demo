# IMP-20 — Configure one-instance HTTPS, trusted proxies, and persistent protected keys

- Status: Not started.
- Type: implementation.
- Source: [0010](../sdd/0010-api-infrastructure.md); [0002](../sdd/0002-account-access.md); [0001](../sdd/0001-project-standards.md).
- Decisions: `DEC-36`, `DEC-51`, `TECH-13`, `MOD-05`, `FACT-09`, `FACT-11`.
- Depends on: [IMP-18](IMP-18.md), [IMP-16](https://github.com/maksym-kalani/unrolld/pull/11)

**Required work:**

- [ ] Define and configure the approved single-API-instance deployment model.
- [ ] Configure HTTPS handling and trusted proxies before client-IP rate partitioning. Do not trust arbitrary forwarded headers.
- [ ] Persist DataProtection keys across restarts with protected storage and consistent application identity.
- [ ] Protect JWT signing material and retain stable key configuration across the required restart checks.
- [ ] Keep the existing ten-per-minute per-IP fixed-window limiter and zero queue. Do not add distributed rate-limit infrastructure.

**Acceptance:**

- [ ] The documented and tested topology has exactly one API instance and an explicit trusted proxy allowlist.
- [ ] Trusted forwarding yields the correct client-IP partition. Untrusted spoofed forwarded addresses cannot evade limits.
- [ ] A reset token remains verifiable after a process restart using the same protected DataProtection key store.
- [ ] HTTPS origin handling is correct through the trusted proxy. Key files and signing material are not publicly exposed or logged.
- [ ] An isolated deployment test distinguishes source configuration from actual runtime enforcement.

**Current evidence:** [RateLimitingExtensions.cs](../../src/Unrolld.Api/Helpers/RateLimitingExtensions.cs); [Program.cs](../../src/Unrolld.Api/Program.cs); [ServiceCollectionExtensions.cs](../../src/Unrolld.Data/ServiceCollectionExtensions.cs).
