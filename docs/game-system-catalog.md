# Game system catalog: staff acceptance guide

## Content check

Before an Admin or Moderator adds or changes an entry:

1. Confirm that the entry identifies a published game system or a published edition.
2. Exclude variants and homebrew.
3. Search the catalog for the system and edition. Correct an existing entry when appropriate to avoid an accidental duplicate.
4. Check the name, description, and cover image reference before submission.

Staff make this content decision. The API does not detect publication status, variants, homebrew, or accidental duplicates. Duplicate names remain valid. A successful request does not establish content eligibility.

## Access and write behavior

| Caller | List and detail | Create and replace | Permanently delete |
|---|---|---|---|
| Anonymous | 401 | 401 | 401 |
| Authenticated without a recognized role | 403 | 403 | 403 |
| User | Allowed | 403 | 403 |
| Moderator | Allowed | Allowed | 403 |
| Admin | Allowed | Allowed | Allowed |

Staff can change any entry. There is no ownership restriction.

- `PUT /api/game-systems/{id}` replaces all editable details. Omitted `Description` and `CoverImageUrl` values become absent. The ID and creation time stay unchanged.
- Names are not unique. A cover image reference needs to meet the 500-character limit, but it does not need a URL format.
- There is no ETag or catalog version precondition. An older submitted copy can overwrite a completed edit.
- Overlapping writes depend on PostgreSQL timing and affected rows. EF Core tracks changed fields; the API does not promise a serialized whole-document result. An update that loses a race with deletion can produce a generic 500 after a successful lookup. A lookup after deletion produces 404. Neither result is a catalog version conflict.
- Admin deletion removes the stored row permanently. Soft deletion and restore remain in the existing [backlog](kanban.md#backlog). Ratings and reviews retain their dependency on soft deletion.

## Unit checks

[Controller tests](../tests/Unrolld.Api.Tests/Controllers/GameSystemsControllerTests.cs) check the create/update policy attributes and evaluate the configured role policies.
They deny the ordinary User role and allow Moderator and Admin for both actions.
Existing controller and service tests cover their local contracts. No HTTP host, external database, or new test package is required.
These unit checks do not establish complete HTTP or PostgreSQL behavior. That broader verification remains separate work.
