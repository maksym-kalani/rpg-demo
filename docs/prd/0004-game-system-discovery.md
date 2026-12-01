# Game system discovery — PRD 0004

- Feature: `game-system-discovery`
- Status: Draft
- Related PRDs/SDDs: [Discovery SDD](../sdd/0005-game-system-discovery.md), all sections; [Management PRD](0003-game-system-management.md), Business rules.

## Problem and desired outcome

Users need to find game systems and inspect their details.
Name search, result order, and pages help users inspect the catalog.

## Users and scenarios

Story ID: `US-GSD`.

As an authenticated user with a recognized role, I want to browse and search game systems and inspect their details.

Recognized roles are Admin, Moderator, and User.
A user can browse a page, search by name, change the order, and inspect one entry.

## Scope

- Catalog browsing and name search.
- Detail access for one catalog entry.
- Ordering by name or creation time.
- Page selection, result totals, and page navigation information.
- Invalid query and missing-entry results.

## Non-goals

- Anonymous discovery.
- Search within descriptions or cover image references.
- Full-text search, relevance ranking, or extra filters.
- Deleted-entry lists and restoration.
- Ratings, reviews, favorites, uploads, and session links.
- Changes to catalog management rules.

## Business rules

1. Every authenticated Admin, Moderator, and User can browse, search, and inspect entries.
2. A person without valid authentication or a recognized role cannot use catalog discovery.
3. Each result provides the entry reference, name, optional description, optional cover image reference, and creation time.
4. Name search matches any contained text without case sensitivity.
5. An omitted, empty, or whitespace-only search does not restrict results.
6. A nonblank search retains its spaces.
7. The product does not search other fields.
8. The default order is name ascending.
9. An explicit order can use name or creation time, ascending or descending.
10. Without a selected order field, the product uses the complete default order.
11. Equal primary values use a stable secondary order for an unchanged catalog.
12. The default page is 1, and the default page size is 20.
13. Page numbers start at 1. Page sizes range from 1 through 100.
14. Result totals count all matching entries before page selection.
15. An empty or beyond-last page returns no entries and keeps the matching total.
16. Zero matches produce zero total pages.
17. A next page exists when the requested page number is below the total page count.
18. Previous-page information depends only on whether the requested page number exceeds 1.
19. A missing individual entry produces a missing-entry result.
20. Unsupported ordering and invalid page requests produce validation failures.

## Acceptance criteria

| ID | Given / when | Expected observable result |
|---|---|---|
| US-GSD-AC-01 | An authenticated Admin, Moderator, or User browses, searches, or inspects an entry. | Each recognized role can use discovery. |
| US-GSD-AC-02 | A person lacks valid authentication or an authenticated user lacks a recognized role. | The person cannot browse, search, or inspect catalog entries. |
| US-GSD-AC-03 | A user browses or searches the catalog. | Each result supplies the entry reference, name, optional description, optional cover image reference, and creation time. |
| US-GSD-AC-04 | A user supplies a name search or leaves it blank. | Nonblank search matches name substrings without case sensitivity and retains spaces. Omitted, empty, and whitespace-only searches do not restrict results. |
| US-GSD-AC-05 | A user requests an existing individual entry. | The user receives that entry's reference, name, optional description, optional cover image reference, and creation time. |
| US-GSD-AC-06 | A user requests an individual entry that does not exist. | The product reports that the entry is missing. |
| US-GSD-AC-07 | A user selects name or creation-time ordering, or omits the order field. | Explicit ordering supports both directions. An omitted field uses name ascending. Equal primary values retain a stable secondary order for an unchanged catalog. |
| US-GSD-AC-08 | A user omits page controls or selects valid page controls. | Defaults are page 1 and 20 entries. The product returns the selected page and page size. Valid sizes range from 1 through 100. |
| US-GSD-AC-09 | A query has matching entries, no matches, or a page beyond the last page. | Totals describe all matches. Empty pages retain totals. Navigation information follows the stated page-number rules. Zero matches produce zero total pages. |
| US-GSD-AC-10 | A user selects unsupported ordering or an invalid page request. | The query fails validation instead of silently replacing the invalid selection. |

## Confirmed decisions and precedents

| Decision | User-confirmed answer or explicitly adopted source section |
|---|---|
| One discovery story covers browse, name search, detail, sort, and page behavior. | The user explicitly confirmed this grouping. |
| Discovery serves every recognized authenticated role. | The user directed preservation of current business behavior. The Discovery SDD records the current access policy. |
| Current search, ordering, and page behavior remain unchanged. | The user explicitly directed preservation of observed business behavior. |
| Management remains a separate story. | The user explicitly grouped creation, changes, and permanent deletion in the Management PRD. |

## Open questions

### Current behavior

A search with no matches succeeds and returns an empty list with a total of zero.
The current implementation does not define what a product page shows for this result.
See the [discovery SDD](../sdd/0005-game-system-discovery.md#contracts-and-access-control) for the source evidence.

### Product decisions

- Which discovery success measures should apply?
- What user-facing terms should distinguish catalog game systems from other game records?
- What presentation should users receive when a search has no matches?
