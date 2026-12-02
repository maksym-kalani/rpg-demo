# IMP-17 — Close remaining auth cancellation, mapping, and structured-operation standards gaps

- Status: Not started.
- Type: implementation.
- Source: [0001](../sdd/0001-project-standards.md); [0002](../sdd/0002-account-access.md); [0003](../sdd/0003-role-administration.md); [0004](../sdd/0004-game-system-management.md); [0010](../sdd/0010-api-infrastructure.md).
- Decisions: `FACT-08`, `DEC-49`, `TECH-11`, `TECH-15`.
- Depends on: [IMP-16](https://github.com/maksym-kalani/unrolld/pull/11)

**Required work:**

- [ ] Add cancellation parameters through auth/admin controllers, interfaces, service methods, and supported EF/notification operations.
- [ ] Honor cancellation at safe operation boundaries. Do not claim Identity APIs accept cancellation when they do not.
- [ ] Use explicit mappers for auth response construction and other identified entity/DTO mapping gaps.
- [ ] Add structured operation logs without credentials, request payloads, or private values. Follow the metadata and audit separation.
- [ ] Close transaction and storage-validation gaps through their dedicated tasks, without silently approving standards exceptions.

**Acceptance:**

- [ ] Cancellation reaches supported database and transport calls and cannot leave partial committed account operations.
- [ ] Auth response mapper tests cover token fields and expiry without logging secret values.
- [ ] Structured operation logs use placeholders and safe metadata at approved levels.
- [ ] Source review shows no remaining FACT-08 gap without an explicit task or approved resolution.

**Current evidence:** [IAuthService.cs](../../src/Unrolld.Business/Interfaces/IAuthService.cs); [AuthController.cs](../../src/Unrolld.Api/Controllers/AuthController.cs); [AdminController.cs](../../src/Unrolld.Api/Controllers/AdminController.cs); [AuthService.cs](../../src/Unrolld.Business/Services/AuthService.cs); [GameSystemService.cs](../../src/Unrolld.Business/Services/GameSystemService.cs).
