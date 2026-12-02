# IMP-14 — Validate every applicable input before persistence

- Status: Not started.
- Type: implementation.
- Source: [0001](../sdd/0001-project-standards.md); [0002](../sdd/0002-account-access.md); [0003](../sdd/0003-role-administration.md); [0004](../sdd/0004-game-system-management.md); [0005](../sdd/0005-game-system-discovery.md); [0006](../sdd/0006-user-discovery.md); [0008](../sdd/0008-user-moderation.md); [0009](../sdd/0009-shared-list-queries.md); [0010](../sdd/0010-api-infrastructure.md).
- Decisions: `DEC-06`, `DEC-47`, `TECH-09`, `FACT-03`, `FACT-08`, `FACT-09`.
- Depends on: None.

**Required work:**

- [ ] Inventory every request field and its mapped storage limit. Apply the same pre-persistence contract to create, edit, auth, list, and moderation inputs.
- [ ] Reject undefined enum values, NUL text, and values above mapped limits before any persistence attempt.
- [ ] Align email and normalized Identity-field validation with storage. Enforce the confirmed password bounds without truncation.
- [ ] Cover filter text, sort text, role inputs, reasons, IDs where applicable, and all catalog text fields.
- [ ] Preserve valid substring, casing, spacing, optional-field, and page semantics. Do not add cover-address format validation.

**Acceptance:**

- [ ] Boundary tests cover maximum length, maximum plus one, NUL, undefined numeric enums, malformed enums, required fields, and valid optional nulls.
- [ ] Invalid requests produce safe validation errors without storage writes or provider exceptions.
- [ ] The same password composition and 8-128 policy apply to password setting. Login/current-password inputs never accept truncation.
- [ ] Page defaults remain 1/20 and sizes remain 1-100. Unsupported sorts still fail.
- [ ] Service entry points cannot bypass the documented pre-persistence validation boundary.

**Current evidence:** [PagedRequest.cs](../../src/Unrolld.Business/Models/Common/PagedRequest.cs); [UserQueryRequest.cs](../../src/Unrolld.Business/Models/Users/UserQueryRequest.cs); [RegisterRequest.cs](../../src/Unrolld.Business/Models/Auth/RegisterRequest.cs); [LoginRequest.cs](../../src/Unrolld.Business/Models/Auth/LoginRequest.cs); [CreateGameSystemRequest.cs](../../src/Unrolld.Business/Models/GameSystem/CreateGameSystemRequest.cs).
