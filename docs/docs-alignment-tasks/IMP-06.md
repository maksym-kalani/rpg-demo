# IMP-06 — Complete deferred SMTP and external reset-page design, then implement the adapter

- Status: Deferred: TECH-12; final recovery-design approval required.
- Type: deferred.
- Source: [0002](../sdd/0002-account-access.md); [0010](../sdd/0010-api-infrastructure.md); [0001](../prd/0001-account-access.md).
- Decisions: `DEC-04`, `DEC-12`, `DEC-50`, `DEC-54`, `AUTH-06`, `TECH-12`, `TECH-16`.
- Depends on: [IMP-05](IMP-05.md), [IMP-16](https://github.com/maksym-kalani/unrolld/pull/11), [IMP-18](IMP-18.md)

**Required work:**

- [ ] Wait for an explicit resumption of TECH-12. Record approved sender, SMTP transport, trusted external HTTPS origin, and safe client token handoff.
- [ ] Keep INotificationService. Add the approved configurable SMTP adapter only after refinement and final approval.
- [ ] Keep delivery synchronous and normalize failures without disclosing account existence.
- [ ] Never build the reset origin from arbitrary request Host. Do not assume the unapproved URL-fragment proposal.
- [ ] Do not add UI, an asynchronous delivery queue, or a new email-provider architecture.

**Acceptance:**

- [ ] The identified TECH-12 refinement is approved before adapter implementation starts.
- [ ] Adapter tests use controlled transport doubles or an isolated test SMTP endpoint, not real recipient delivery.
- [ ] Configuration and message construction use the approved trusted HTTPS page and sender.
- [ ] Success/failure, cancellation, and transport faults preserve the public privacy contract and expose no tokens or SMTP credentials in logs.

**Current evidence:** [INotificationService.cs](../../src/Unrolld.Business/Interfaces/INotificationService.cs); [ConsoleNotificationService.cs](../../src/Unrolld.Business/Services/ConsoleNotificationService.cs); [ServiceCollectionExtensions.cs](../../src/Unrolld.Business/ServiceCollectionExtensions.cs).
