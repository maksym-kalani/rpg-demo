# Game system soft delete and restore — PRD 0009

- Feature: `game-system-soft-delete-restore`
- Status: Draft
- Related PRDs/SDDs: [Catalog soft delete and restore SDD](../sdd/0013-game-system-soft-delete-restore.md) (planned); [Global soft delete](../sdd/0012-global-soft-delete.md); [Game system management](0003-game-system-management.md#business-rules); [Game system discovery](0004-game-system-discovery.md#business-rules); [Ratings and reviews](0008-game-system-ratings-and-reviews.md#business-rules).

## Problem and desired outcome

An Admin cannot restore a game system after permanent deletion.
The catalog must let an Admin remove an entry from normal use without losing its details or links.
The Admin must be able to find and restore that entry.

## Users and scenarios

Story ID: `US-0009`.

As an Admin, I want to remove a game system from normal catalog use and restore it if necessary.

- An Admin deletes an active entry, finds it in the deleted-only list, and restores it.
- An authenticated Admin, Moderator, or User continues to browse, view, and edit active entries with the existing permissions.

## Scope

- Replace permanent deletion through the catalog API with soft deletion.
- Keep deleted entries out of normal catalog lists, detail views, and edits.
- Let an Admin list deleted entries and restore them.

The [ratings and reviews story](0008-game-system-ratings-and-reviews.md#scope) can ship only after catalog soft deletion replaces permanent deletion.
The ratings and reviews PRD defines review access while an entry is deleted and after restoration.

## Non-goals

- Permanent deletion, automatic purge, or recovery of entries that earlier permanent deletes removed.
- A combined active and deleted list, a separate deleted-entry detail view, or new response fields.
- Changes to account deletion, ratings and reviews requirements, or user lookup.

## Business rules

1. Only an authenticated Admin can delete or restore a game system or request the deleted-only list.
2. Deletion hides the entry and keeps its identifier, details, creation time, and linked records.
3. The normal list excludes deleted entries from both items and totals. A deleted entry returns `404 Not Found` on a normal detail or edit request.
4. The list uses the normal view when `isDeleted` is absent or false. An Admin can set it to true to select deleted entries only.
5. The deleted-only list uses the existing catalog fields, name search, sorting, and pagination. Its total counts only deleted entries that match the search.
6. An authenticated caller without the Admin role receives `403 Forbidden` for delete, restore, or a deleted-only list request.
7. Deletion of a missing or already deleted entry returns `404 Not Found`. Restoration of a missing or active entry returns `404 Not Found`.
8. Restoration returns the same entry to the normal list and removes it from the deleted-only list. The existing detail and edit permissions apply again.
9. Permissions and behavior for creating, finding, and editing active entries stay unchanged.

## Acceptance criteria

| ID | Given / when | Expected observable result |
|---|---|---|
| US-0009-AC-01 | An authenticated Admin deletes an active entry. | The entry leaves the normal catalog. The product keeps its identifier, details, creation time, and linked records. |
| US-0009-AC-02 | An eligible caller requests the normal list, with `isDeleted` absent or false. | Items and totals include only active entries that match the other list filters. |
| US-0009-AC-03 | An otherwise eligible caller requests details or submits a valid edit for a deleted entry. | The request returns `404 Not Found`. An edit does not change the entry. |
| US-0009-AC-04 | An authenticated Admin requests the list with `isDeleted=true`. | Items and totals include only matching deleted entries. Existing fields, search, sorting, and pagination still apply. |
| US-0009-AC-05 | An authenticated caller without the Admin role requests deletion, restoration, or the deleted-only list. | The request returns `403 Forbidden`. The product makes no change and returns no deleted records. |
| US-0009-AC-06 | A caller without valid authentication requests deletion, restoration, or the deleted-only list. | The product denies access. It makes no change and returns no deleted records. |
| US-0009-AC-07 | An authenticated Admin asks to delete a missing or already deleted entry. | The request returns `404 Not Found`. The product makes no change. |
| US-0009-AC-08 | An authenticated Admin restores a deleted entry. | The same entry becomes visible and editable with the existing permissions. It leaves the deleted-only list. Its identifier, details, creation time, and links remain unchanged. |
| US-0009-AC-09 | An authenticated Admin asks to restore a missing or active entry. | The request returns `404 Not Found`. The product makes no change. |

## Confirmed decisions and precedents

| Decision | User-confirmed answer or explicitly adopted source section |
|---|---|
| Replace permanent deletion with soft deletion. Keep Admin-only deletion. | The user selected `GameSystem` as the first adopter and kept the delete permission from [Game system management](0003-game-system-management.md#business-rules). This story replaces its permanent-delete rule when it ships. |
| Give Admins a deleted-only list and restoration in the first release. | The user selected Admin-only access and restoration in the first release. The user adopted the deleted-only selection from [User discovery](0005-user-discovery.md#business-rules), not its access rules. |
| Keep normal detail and edit access active-only. Keep current list fields and controls. | The user confirmed these rules and reused the [Game system discovery](0004-game-system-discovery.md#business-rules) list behavior. |
| Treat repeat deletion and restoration of an active entry as not found. | The user selected `404 Not Found` for both cases. |
| Keep links and ship soft deletion before reviews. | The user confirmed restoration of the same entry and adopted the release order from [Ratings and reviews](0008-game-system-ratings-and-reviews.md#scope). |

## Open questions

None for this PRD. The catalog SDD will define the API and rollout details.
