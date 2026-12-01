# User moderation — PRD 0007

- Feature: `user-moderation`
- Status: Draft
- Related PRDs/SDDs: [User moderation SDD](../sdd/0008-user-moderation.md), all sections; [User discovery PRD](0005-user-discovery.md), Business rules; [User deletion PRD](0006-user-deletion.md), Business rules.

## Problem and desired outcome

Moderators need to control account access and keep a history of restrictions.

## Users and scenarios

**US-0007**

As a Moderator or Admin, I want to ban users, lift bans, and inspect ban history so that I can control account access.

- A Moderator bans a User for a stated reason.
- An Admin bans a User or Moderator.
- A permitted actor replaces a current ban or lifts it after review.
- A permitted actor reviews current and previous bans.
- A temporary ban reaches its end without an explicit lift action.

## Scope

- Temporary and permanent bans.
- Ban replacement and explicit lifting.
- Current-ban status and retained history.
- Target permissions, access effects, and history search.

## Non-goals

- An appeal workflow or a new moderation policy.
- Role removal, password removal, or account deletion.
- Deletion of ban history.
- Restoration of old sessions after a ban ends.
- A guarantee of one active ban when requests overlap.

## Business rules

1. Only Moderator and Admin can issue bans, lift bans, or inspect ban history.
2. Admin ranks above Moderator, and Moderator ranks above User. The highest assigned role determines rank.
3. An actor can ban or lift a ban only for a lower-ranked target.
4. The product rejects self-bans. The rank rule also prevents self-unbanning.
5. A ban needs an account identifier and a reason. A reason can contain up to 500 characters.
6. A temporary ban needs a future end time. A ban without an end time remains permanent until an actor lifts or replaces it.
7. A new ban closes the most recent active ban and adds a new history entry during normal sequential use.
8. The previous entry records replacement as its end reason. Overlapping requests have no guarantee of one active ban.
9. A ban blocks normal password sign-in and withdraws active session renewal. The account keeps its roles and password.
10. An explicit lift needs a current ban. Its reason is optional and can contain up to 500 characters.
11. A successful lift records the actor, time, and optional reason. It clears the account lockout and failed-sign-in count.
12. Natural expiry ends current-ban status without a lift actor or lift time. The history entry remains.
13. Neither an explicit lift nor natural expiry restores old sessions.
14. History shows target email, issuer email, and lift-actor email when available. These values reflect current account details.
15. History also shows identifiers, reasons, times, and current-ban status. Filters support target, issuer, and current bans only.
16. Default history order shows the latest ban first. Callers can order by ban time or end time in either direction.
17. History uses pages of up to 100 entries. The default page contains up to 20 entries.
18. After correct password verification, a banned account owner can receive the ban reason and end information during sign-in.
19. A wrong password does not reveal ban details.

## Acceptance criteria

| ID | Given / when | Expected observable result |
|---|---|---|
| US-0007-AC-01 | A caller requests moderation or ban history. | Only Moderator and Admin can proceed. Ban and lift actions require a lower-ranked target. |
| US-0007-AC-02 | An actor selects their own account or a missing target. | The product rejects self-banning and self-unbanning. It reports a missing target when the account does not exist. |
| US-0007-AC-03 | An actor submits ban or lift details. | Bans require a target and reason. Lift actions require a target. Reasons cannot exceed 500 characters. A temporary end must be future. |
| US-0007-AC-04 | An actor issues a valid ban. | History records the target, issuer, reason, ban time, and optional end time. No end time means a permanent ban. |
| US-0007-AC-05 | An actor issues a new ban during an active ban. | The product closes the most recent active entry as replaced and adds a new entry. History keeps both entries. |
| US-0007-AC-06 | A ban starts and later ends. | The ban blocks normal password sign-in and withdraws active session renewal. Its end does not restore old sessions. |
| US-0007-AC-07 | An actor lifts a current ban or requests a lift without one. | A successful lift records its details and clears lockout and failed-sign-in count. Without a current ban, the product rejects the request. |
| US-0007-AC-08 | A temporary ban reaches its end. | The ban becomes inactive without a lift actor or lift time. History keeps the entry. |
| US-0007-AC-09 | An actor queries history with target, issuer, or current-only filters. | Results meet all supplied filters and show current emails, reasons, times, identifiers, and current-ban status. |
| US-0007-AC-10 | An actor selects history order and a valid page. | The product supports ban-time or end-time order and returns page totals. The default shows the latest ban first. |
| US-0007-AC-11 | A banned account owner attempts sign-in. | A correct password permits ban feedback, not access. A wrong password receives no ban details. |

## Confirmed decisions and precedents

| Decision | User-confirmed answer or explicitly adopted source section |
|---|---|
| Bans, lifts, and history form one business story. | Confirmed story scope. |
| Write actions require a lower-ranked target. | Current business behavior. |
| Expiry retains history and does not restore old sessions. | Current business behavior. |
| Overlapping requests have no single-active-ban guarantee. | Known limit of the current operation. |

## Open questions

### Current behavior

Moderators and Admins can read ban history. It shows current email addresses, not the addresses from the time of the action.
Staff can ban a deleted account or lift its ban if the account has a lower rank.
Overlapping ban and lift requests have no guaranteed order or result.
Sign-in shows ban details only after a correct password check.
See the [user moderation SDD](../sdd/0008-user-moderation.md#open-questions-and-risks) for the source evidence.

### Product decisions

- What future moderation, disclosure, and history-retention policy should apply?
- Should history keep original actor details or continue to show current account details?
- Should moderation actions reject deleted accounts?
- What result should overlapping ban and lift requests guarantee?
- Should future ban feedback change the current password-verification trade-off?