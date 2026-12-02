# IMP-08 — Separate ordinary and staff account-directory contracts

- Status: Not started.
- Type: implementation.
- Source: [0006](../sdd/0006-user-discovery.md); [0009](../sdd/0009-shared-list-queries.md); [0007](../sdd/0007-user-deletion.md); [0005](../prd/0005-user-discovery.md).
- Decisions: `DEC-02`, `DEC-02a`, `DEC-31`, `DEC-43`, `DEC-45`, `DEC-46`, `USER-05`, `TECH-05`, `TECH-07`, `TECH-08`.
- Depends on: [IMP-14](IMP-14.md), [IMP-15](IMP-15.md)

**Required work:**

- [ ] Provide separate typed ordinary and Moderator/Admin requests and responses with explicit authorized boundaries.
- [ ] Limit ordinary results to account ID, username, and creation time. Search usernames only and sort on visible fields.
- [ ] Return HTTP 403 for ordinary attempts to use protected filters or sorts. Do not silently ignore them or let them affect totals.
- [ ] Restrict email search, service filters, statuses, roles, and deleted-account discovery to staff.
- [ ] Keep authenticated recognized-role access. Do not add public profiles, anonymous access, avatars, or user lookup by ID.

**Acceptance:**

- [ ] Ordinary JSON contains exactly the three approved account fields and excludes deleted accounts.
- [ ] Every protected query input, including false-valued status filters and protected sort names, fails with 403 before result evaluation.
- [ ] Email-only matches do not affect ordinary items or totals. Staff contracts retain permitted search and filters.
- [ ] All recognized roles receive only their authorized contract through complete HTTP tests.

**Current evidence:** [UsersController.cs](../../src/Unrolld.Api/Controllers/UsersController.cs); [UsersService.cs](../../src/Unrolld.Business/Services/UsersService.cs); [UserMapper.cs](../../src/Unrolld.Business/Mappers/UserMapper.cs).
