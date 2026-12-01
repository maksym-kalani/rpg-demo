# Game system management — PRD 0003

- Feature: `game-system-management`
- Status: Draft
- Related PRDs/SDDs: [Management SDD](../sdd/0004-game-system-management.md), all sections; [Discovery PRD](0004-game-system-discovery.md), Business rules.

## Problem and desired outcome

Users maintain the catalog of game systems.
They can add entries, correct their details, and remove entries from discovery.

## Users and scenarios

Story ID: `US-GSM`.

As an authenticated user with a recognized role, I want to create, change, and permanently delete game systems.

Recognized roles are Admin, Moderator, and User.
Each role can manage any catalog entry.
A user can add an entry, replace its details, or permanently remove it.

## Scope

- One story covers creation, full replacement of editable details, and permanent deletion.
- Editable details comprise the name, description, and cover image reference.
- The product records the creation time and preserves it during changes.
- Users receive success results or failures for invalid input and missing entries.

## Non-goals

- Soft deletion, deleted-entry lists, and restoration.
- Unique catalog names or duplicate prevention.
- Cover image address validation or image uploads.
- Session links, campaigns, ratings, reviews, and favorites.
- Anonymous catalog management.
- New content policies or success measures.

## Business rules

1. Every authenticated user with an Admin, Moderator, or User role can create, change, and permanently delete any entry.
2. Users without valid authentication cannot manage entries.
3. Authenticated users without a recognized role cannot manage entries.
4. Each creation and change requires a name that contains a non-whitespace character.
5. The name limit is 200 characters.
6. The optional description limit is 2000 characters.
7. The optional cover image reference limit is 500 characters.
8. A change replaces all editable details.
9. Omitted optional details become absent after a change.
10. A change preserves the entry reference and creation time.
11. Deletion permanently removes the entry from the catalog.
12. A missing entry causes a change or deletion to fail.
13. Different entries can have the same name.
14. The product does not check the address format of a cover image reference.

## Acceptance criteria

| ID | Given / when | Expected observable result |
|---|---|---|
| US-GSM-AC-01 | An authenticated Admin, Moderator, or User creates, changes, or deletes any entry. | Each recognized role can perform the operation. Entry ownership does not restrict access. |
| US-GSM-AC-02 | A person lacks valid authentication or an authenticated user lacks a recognized role. | The person cannot create, change, or delete catalog entries. |
| US-GSM-AC-03 | A user creates an entry with a valid name and optional details. | The catalog contains a distinct entry with the supplied details and a recorded creation time. Omitted optional details remain absent. |
| US-GSM-AC-04 | A creation or change has a missing, empty, or whitespace-only name, or exceeds a field limit. | The request fails validation. Limits are 200 name characters, 2000 description characters, and 500 cover image reference characters. |
| US-GSM-AC-05 | A user changes an existing entry with valid details. | All editable details take the supplied values. Omitted optional details become absent. The entry reference and creation time remain unchanged. |
| US-GSM-AC-06 | A user changes an entry that does not exist. | The change fails because the entry is missing. |
| US-GSM-AC-07 | A user deletes an existing entry. | The product permanently removes the entry. Normal catalog browsing and detail access no longer return it. |
| US-GSM-AC-08 | A user deletes an entry that does not exist. | The deletion fails because the entry is missing. |
| US-GSM-AC-09 | A user creates or changes an entry with another entry's name. | The product does not reject the request because the name already exists. |
| US-GSM-AC-10 | A cover image reference meets the length limit but does not have an address format. | The product does not reject the request because of its address format. |

## Confirmed decisions and precedents

| Decision | User-confirmed answer or explicitly adopted source section |
|---|---|
| One management story covers creation, changes, and physical deletion. | The user explicitly confirmed this retrospective grouping. |
| Every recognized authenticated role can perform all management operations. | The user explicitly confirmed Admin, Moderator, and User access. This decision replaces the earlier admin-only story wording. |
| Current business behavior supplies the remaining rules. | The user directed preservation of observed behavior. The Management SDD records source evidence. |
| Discovery remains a separate story. | The user explicitly separated browse, name search, detail, sort, and page behavior. |

## Open questions

- What broader business outcome should catalog management support?
- Which success measures should apply?
- What content rules should apply beyond the observed field limits?
- Who handles incorrect or duplicate catalog entries?

These questions remain unresolved.
They do not add requirements to this Draft.
