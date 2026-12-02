# User moderation — PRD 0007

- Feature: `user-moderation`
- Status: Approved
- Approved requirements: Draft Git blob `6f4f25ab983a43e5c4d429c9b96a646756542e51`, approved by the user under REVIEW-01.
- Related PRDs/SDDs: [User moderation SDD](../sdd/0008-user-moderation.md); [User discovery PRD](0005-user-discovery.md#business-rules); [User deletion PRD](0006-user-deletion.md#business-rules).

## Problem and desired outcome

Moderators need to control account access and keep a privacy-safe history of restrictions.
Overlapping account changes must not bypass those restrictions.

## Users and scenarios

**US-0007**

As a Moderator or Admin, I want to ban users, lift bans, and inspect history so that I can control account access.

- A Moderator bans a User for a stated reason.
- An Admin bans a User or Moderator.
- A permitted actor replaces or lifts a current ban.
- Staff review current and previous bans across target ranks.
- A temporary ban expires without an explicit lift.

## Scope

- Temporary and permanent bans, replacement, explicit lifting, and expiry.
- At most one active moderation ban per account.
- Access effects, authorized history, and privacy-safe attribution.
- Safe outcomes under conflicting account changes.

## Non-goals

- Appeals or broader conduct policy.
- Role removal, password removal, account deletion, or restoration.
- Deletion of ban history.
- Restoration of old sessions after a ban ends.
- New history-retention periods.
- Cancellation of requests already executing.

## Business rules

1. Only Moderator and Admin can issue bans, lift bans, or inspect history.
2. Admin ranks above Moderator, and Moderator ranks above User. The highest assigned role determines rank.
3. Ban and lift actions require a lower-ranked target. The product rejects self-bans and self-unbanning.
4. Both ban and lift actions reject deleted accounts, even when their remaining rank would otherwise permit the action.
5. A ban requires an account identifier and reason. Reasons permit up to 500 characters.
6. A temporary ban requires a future end time. A ban without an end remains permanent until lifted or replaced.
7. A new ban closes the current active ban as replaced and adds a new history entry.
8. Conflicting changes have a defined order or conflict result. At most one moderation ban is active for each account.
9. A ban keeps the account password and roles but ends its existing sessions.
10. After ban completion, subsequent login, renewal, and authentication fail while the ban applies. Already executing requests are not cancelled.
11. An explicit lift requires a current ban. Its optional reason permits up to 500 characters.
12. A successful lift records its actor, time, and optional reason. It clears ban-related lockout and the failed-sign-in count.
13. Lift and expiry must not clear deletion or bypass another independent restriction. They do not restore old sessions.
14. Natural expiry ends current-ban status without a lift actor or lift time. History remains.
15. Staff can read history across target ranks. Write hierarchy rules do not restrict history reads.
16. Non-deleted participants have stable identifiers and current display details. Attribution does not store old-email snapshots.
17. Deleted participants appear exactly as `deleted user`, without former identifiers or resolvable former-identity links.
18. History shows ban identifiers, reasons, times, and current status. Filters support target, issuer, and current-only selection.
19. History filters cannot recover links to deleted participants. They combine without bypassing deletion privacy.
20. Default history order shows the latest ban first. Ban-time and end-time sorts support both directions with stable unchanged-data ordering.
21. Pages contain up to 100 entries. The default starts at page one and contains up to 20 entries.
22. Totals and items need not share a snapshot. Concurrent writes can change totals, membership, and later pages.
23. Filtering and displayed status use one ban-evaluation time per response. A ban is inactive at its exact end time.
24. Login reveals ban reason and end information only after a correct password. Wrong passwords receive generic failure.
25. Authentication attempts are throttled to ten per minute per IP, without a queue, for the selected deployment.
26. Role, deletion, credential, failed-password lockout, and recovery changes cannot bypass an independent restriction.
27. Invalid text, NUL, overlong fields, and invalid list controls fail before changes are saved.
28. Related moderation, account, and credential changes commit together or leave the prior state unchanged.

## Acceptance criteria

| ID | Given / when | Expected observable result |
|---|---|---|
| US-0007-AC-01 | A caller requests moderation or history. | Only Moderator and Admin proceed. Ban and lift require a lower-ranked target. History reads remain available across target ranks. |
| US-0007-AC-02 | An actor selects their own account or a missing target. | Self-ban and self-unban fail. Missing targets receive a missing-account result. |
| US-0007-AC-03 | An actor submits ban, lift, or history inputs. | Required fields, 500-character reason limits, future end times, account-identifier lengths, NUL rejection, and valid list controls are enforced. |
| US-0007-AC-04 | An actor issues a valid ban. | History records target, issuer, reason, ban time, and optional end. No end means permanent. All related changes commit together. |
| US-0007-AC-05 | A new ban replaces an active ban, including during conflicting requests. | The prior entry records replacement, and history keeps both entries. At most one ban is active; conflicts have a defined result. |
| US-0007-AC-06 | A ban completes and later ends. | Subsequent login, renewal, and authentication fail while restricted. Already executing requests need not stop. Ending the ban does not restore old sessions. |
| US-0007-AC-07 | An actor lifts a current ban or requests a lift without one. | A valid lift records its details and clears ban lockout and failed-sign-in count. Other restrictions remain. Without an active ban, the request fails. |
| US-0007-AC-08 | A temporary ban reaches its exact end time. | It becomes inactive without lift metadata. History remains, and other restrictions still apply. |
| US-0007-AC-09 | Staff query history with target, issuer, or current-only filters. | Results meet supplied filters and show reasons, times, status, stable participant IDs, and current details, subject to deleted-participant privacy. |
| US-0007-AC-10 | Staff select history order and a valid page. | Ban-time and end-time orders work in both directions. Default order is newest first. Unchanged data is stable; concurrent writes can change totals and pages. |
| US-0007-AC-11 | A banned account owner attempts sign-in. | Only a correct password permits ban reason and end feedback, never access. Wrong passwords receive generic failure. Attempts are throttled. |
| US-0007-AC-12 | Staff attempt to ban or lift a deleted account. | Both actions fail without account, credential, or history changes. |
| US-0007-AC-13 | Staff read history after a participant's deletion. | Attribution is exactly `deleted user`, without former IDs or resolvable identity links. Non-deleted participants retain stable IDs and current details. |
| US-0007-AC-14 | Moderation overlaps deletion, roles, issuance, password, lockout, or recovery operations. | Operations have a defined order or conflict result. No independent restriction is bypassed, and no partial multiwrite operation commits. |
| US-0007-AC-15 | A response crosses a ban-expiry boundary during processing. | Filtering and displayed status use one evaluation time. Database-specific ordering follows the authoritative implementation, not assumed universal behavior. |

## Confirmed decisions and precedents

| Decision | User-confirmed answer or explicitly adopted source section |
|---|---|
| Keep ban, lift, expiry, access effects, and history in one story. | [MOD-06](../specification-review.md#mod-06--are-appeals-or-broader-moderation-policy-included). |
| Preserve lower-rank actions; reject deleted targets. | Existing hierarchy; [MOD-01](../specification-review.md#mod-01--may-ban-or-lift-actions-target-deleted-accounts). |
| Enforce post-completion access cutoff and one active ban under conflicts. | [MOD-02](../specification-review.md#mod-02--what-access-cutoff-must-bans-and-deletion-provide) and MOD-03. |
| Allow cross-rank staff history with privacy-safe current attribution. | [MOD-04](../specification-review.md#mod-04--what-attribution-and-access-should-moderation-history-provide), USER-01, and USER-02. |
| Keep correct-password-only feedback with explicit throttling. | [MOD-05](../specification-review.md#mod-05--what-feedback-should-a-banned-user-receive-during-login) and TECH-13. |
| Permit non-snapshot lists; preserve matching semantics and one response time. | [TECH-07](../specification-review.md#tech-07--must-list-totals-and-page-items-share-a-snapshot) and TECH-08. |
| Require coordinated atomic changes and safe validation. | [TECH-04](../specification-review.md#tech-04--how-are-concurrent-account-transitions-coordinated), TECH-09, and TECH-15. |

## Open questions

No moderation policy question remains in the register. Appeals and broader conduct policy remain separate work.
No history-retention period is selected.
The user approved this question-free document under [REVIEW-01](../specification-review.md#review-01--approve-the-identified-final-specification-revision). Document approval is separate from implementation completion.
