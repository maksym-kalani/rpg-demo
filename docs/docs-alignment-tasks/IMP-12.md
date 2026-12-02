# IMP-12 — Return stable moderation attribution and one ban-evaluation time

- Status: Not started.
- Type: implementation.
- Source: [0008](../sdd/0008-user-moderation.md); [0006](../sdd/0006-user-discovery.md); [0007](../sdd/0007-user-deletion.md); [0009](../sdd/0009-shared-list-queries.md); [0007](../prd/0007-user-moderation.md).
- Decisions: `DEC-27`, `DEC-28`, `DEC-35`, `DEC-37`, `DEC-46`, `MOD-04`, `MOD-06`, `TECH-08`, `FACT-06`.
- Depends on: [IMP-09](https://github.com/maksym-kalani/unrolld/pull/9), [IMP-10](IMP-10.md), [IMP-11](IMP-11.md)

**Required work:**

- [ ] Return stable actor IDs and current display details for non-deleted actors, without old-email snapshots.
- [ ] Apply deleted user attribution to deleted targets and actors without former-identity links.
- [ ] Keep Moderator/Admin history reads across target ranks, separate from lower-rank action permissions.
- [ ] Capture one ban-evaluation instant per response and pass it through filtering and mapping.
- [ ] Keep history text and all resource content unchanged under the deletion content exclusion.

**Acceptance:**

- [ ] A near-expiry response cannot claim an item is inactive when ActiveOnly included it under a different clock read.
- [ ] Current details change with a live actor account, while stable IDs remain the same and no historical email snapshot is stored.
- [ ] Deleted participant responses expose neither former identifiers nor resolvable identity links.
- [ ] Both staff roles can read history for all target ranks; ordinary Users cannot read it.

**Current evidence:** [UserBanMapper.cs](../../src/Unrolld.Business/Mappers/UserBanMapper.cs); [BansService.cs](../../src/Unrolld.Business/Services/BansService.cs); [UserBan.cs](../../src/Unrolld.Data/Entities/UserBan.cs); [UsersService.cs](../../src/Unrolld.Business/Services/UsersService.cs).
