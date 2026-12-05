# IMP-18 — Validate credential options and strengthen signing-key provisioning checks

- Status: Not started.
- Type: implementation.
- Source: [0001](../sdd/0001-project-standards.md); [0002](../sdd/0002-account-access.md); [0010](../sdd/0010-api-infrastructure.md).
- Decisions: `DEC-05`, `DEC-47`, `DEC-51`, `TECH-09`, `TECH-13`, `FACT-09`.
- Depends on: [IMP-04](IMP-04.md)

**Required work:**

- [ ] Validate positive, usable access and refresh lifetimes at startup. Keep the confirmed 15-minute and seven-day defaults.
- [ ] Check signing material against actual cryptographic requirements. Do not treat character count as proof of key strength.
- [ ] Require protected, suitably random signing-key provisioning. Do not claim a length test proves entropy.
- [ ] Retain algorithm, issuer, audience, lifetime, and zero-skew checks. Retain hashed refresh-secret storage.
- [ ] Remove the obsolete count option through IMP-04 rather than adding validation for it.

**Acceptance:**

- [ ] Zero, negative, missing, or unusable credential lifetimes fail before the server accepts requests.
- [ ] Byte-boundary, multibyte, missing-key, development-marker, and approved provisioned-key cases have startup tests.
- [ ] Startup errors contain no signing key or configuration secret values.
- [ ] Refresh-token rows hold hashes only, and issued credentials retain their confirmed lifetimes.

**Current evidence:** [AuthenticationExtensions.cs](../../src/Unrolld.Api/Extensions/AuthenticationExtensions.cs); [JwtSettings.cs](../../src/Unrolld.Business/Configuration/JwtSettings.cs); [ServiceCollectionExtensions.cs](../../src/Unrolld.Business/ServiceCollectionExtensions.cs); [AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs).
