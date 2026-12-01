# User discovery — PRD 0005

- Feature: `user-discovery`
- Status: Draft
- Related PRDs/SDDs: [User discovery SDD](../sdd/0006-user-discovery.md), all sections; [User deletion PRD](0006-user-deletion.md), Business rules; [User moderation PRD](0007-user-moderation.md), Business rules.

## Problem and desired outcome

Users need to find other people to play with.

## Users and scenarios

**US-0005**

As a user, I want to find other users so that I can find people to play with.

- A User searches for another account by username or email.
- A Moderator or Admin finds accounts by role or ban status.
- Any recognized authenticated role can request the deleted-account view.

Here, recognized roles are User, Moderator, and Admin.

## Scope

- Account search and filtered lists.
- Current account details and status in search results.
- Result order and pages.
- Access rules and input limits for this list.

## Non-goals

- A public profile or a single-account detail view.
- Changes to disclosure or retention policy.
- Account deletion, role changes, or moderation actions.
- A combined view of deleted and non-deleted accounts.

## Business rules

1. User, Moderator, and Admin can use the directory after authentication.
2. Each result shows the account identifier, username, email, creation time, assigned roles, ban status, and deletion status.
3. The same details appear for each recognized role. The product does not hide email or roles from ordinary Users.
4. Search matches part of a username or email without case sensitivity.
5. The role filter matches an exact role name. Multiple filters apply together.
6. Ban status refers to a current moderation ban. An expired or lifted ban does not count as current.
7. The normal view excludes deleted accounts. An explicit deleted-account filter returns only deleted accounts.
8. Each recognized role can use that filter. This current exposure does not establish an approved future privacy policy.
9. Default order uses username, ascending. Callers can also order by email or creation time, ascending or descending.
10. Pages contain up to 100 accounts. The default page contains up to 20 accounts.
11. Search text and role text each permit up to 256 characters. Neither permits a null character.
12. The product ignores blank search and role filters. It does not remove surrounding spaces from other filter text.

## Acceptance criteria

| ID | Given / when | Expected observable result |
|---|---|---|
| US-0005-AC-01 | A caller requests the directory. | User, Moderator, and Admin can access it after authentication. Other callers cannot access it. |
| US-0005-AC-02 | A recognized role receives an account result. | The result includes identifier, username, email, creation time, all roles, ban status, and deletion status. The role does not change these fields. |
| US-0005-AC-03 | A caller searches by part of a username or email. | The list includes matching accounts without case sensitivity. A blank search does not filter the list. |
| US-0005-AC-04 | A caller supplies a role filter with other filters. | Each result has that exact role and meets the other filters. A blank role does not filter the list. |
| US-0005-AC-05 | A caller selects banned or non-banned accounts. | The list uses current moderation bans. Expired and lifted bans do not count as current. |
| US-0005-AC-06 | A caller selects deleted accounts or uses the normal view. | Each recognized role can select deleted accounts only. Without that selection, the list excludes deleted accounts. |
| US-0005-AC-07 | A caller selects an allowed result order or leaves it unspecified. | The product supports username, email, and creation time in either direction. The default order uses username, ascending. |
| US-0005-AC-08 | A caller requests a valid page. | The product returns that page and result totals. A page beyond the results contains no accounts. |
| US-0005-AC-09 | A caller exceeds text limits, includes a null character, or supplies invalid list controls. | The product rejects the request. Pages start at one, and page size must stay between one and 100. |

## Confirmed decisions and precedents

| Decision | User-confirmed answer or explicitly adopted source section |
|---|---|
| Signed-in Users, Moderators, and Admins can search accounts. | Current business behavior. |
| Each role sees the same account details. | Current business behavior; future disclosure policy remains open. |
| Deleted accounts require an explicit filter. | Current business behavior. |

## Open questions

### Current behavior

Ordinary Users can see email addresses, roles, and account status. They can search by email address.
The directory excludes deleted accounts by default. All recognized roles can request them.
The product does not have a separate public profile.
See the [user discovery SDD](../sdd/0006-user-discovery.md#contracts-and-access-control) for the source evidence.

### Product decisions

- Should ordinary Users continue to see email, roles, and account status?
- Should ordinary Users continue to search by email?
- Should deleted-account discovery remain available to every recognized role?
- What future disclosure and retention policy should govern these fields?
- Should discovery later use separate public profile details?