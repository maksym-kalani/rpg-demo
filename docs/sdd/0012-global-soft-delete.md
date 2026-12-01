# Global soft delete — SDD 0012

- Feature: `global-soft-delete`
- Status: Draft
- PRD: Not applicable. This document defines a shared technical pattern, not a business story.
- PRD source revision: Not applicable.
- Codebase inspected at: `c6ab06c569b0d4ce3c42df5e4fddf058bd2801f9`
- Related PRDs/SDDs: [Project standards](0001-project-standards.md), Entities and persistence; [Shared list queries](0009-shared-list-queries.md), Contracts and access control; [User discovery](0006-user-discovery.md), Inputs and filters; [User deletion](0007-user-deletion.md), Deletion flow; [Game system management](0004-game-system-management.md), Write behavior; [Ratings and reviews](../prd/0008-game-system-ratings-and-reviews.md), Business rules.

## Context and constraints

Soft deletion keeps a database row but excludes it from normal queries.
The pattern applies only to entity types that implement `ISoftDeletable`.
The interface and filter do not define who can delete, read, or restore a row.

[UsersService](../../src/Unrolld.Business/Services/UsersService.cs) applies its own deletion predicate to the user list and sets the account deletion timestamp explicitly.
[GameSystemService](../../src/Unrolld.Business/Services/GameSystemService.cs) removes catalog rows today.
`GameSystem` is the planned first adopter. This design does not change `AppUser` or its existing `DeletedAt` column.
The catalog story PRD and SDD will define the catalog API and its rollout.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Use `ISoftDeletable` with nullable `DeletedAt`. | One property stores the deletion state and time. Other entities keep their current behavior. | User-confirmed shared design. |
| Register one named EF Core filter per soft-deletable entity type. | Ordinary queries need no extra predicate. A query can disable one filter without disabling filters on related types. | User-confirmed shared design; EF Core 10. |
| Use an explicit deleted-only list option where a story permits it. | Omission or `false` keeps the normal view. `true` selects deleted rows only. | User-confirmed design; [User discovery](0006-user-discovery.md#inputs-and-filters). |
| Set or clear the timestamp in the feature service. | The service controls each write and its related changes. EF does not convert `Remove` into an update. | User-confirmed design; [User deletion](0007-user-deletion.md#deletion-flow) supplies the explicit-write example. |
| Plan `GameSystem` as the first adopter. | The approved reviews PRD requires catalog soft deletion before reviews can ship. | User-confirmed scope; [Ratings and reviews](../prd/0008-game-system-ratings-and-reviews.md#scope). |

## Components and data

- `Unrolld.Data` owns `ISoftDeletable`. The interface declares a readable and writable `DateTime? DeletedAt` property.
- Map the property to nullable PostgreSQL `deleted_at` with type `timestamp with time zone`.
- `NULL` means the row is active. A UTC timestamp means the row is deleted.
- [AppDbContext](../../src/Unrolld.Data/AppDbContext.cs) calls a shared registration method after `ApplyConfigurationsFromAssembly`.
- The method maps the deletion property and registers `DeletedAt == null` for each mapped type that implements the interface.
- Use a distinct and stable filter name for each type. Keep the name available to the approved queries that use it.

For deletion, the service sets `DeletedAt` to the current UTC time and calls `SaveChangesAsync`.
For restoration, if the story permits it, the service sets `DeletedAt` to null and calls `SaveChangesAsync`.
These operations keep the row and its key. They do not automatically delete or restore related rows.

## Contracts and access control

Normal queries use the EF Core filter. Use filtered LINQ for lookups that enforce the deletion state.
`FindAsync` can return a tracked entity without running a database query.

Only an explicitly authorized operation can disable a soft-delete filter.
Use the named overload of `IgnoreQueryFilters` for the target type. Do not use the parameterless overload for this purpose.
Apply `DeletedAt != null` when the operation must select only deleted rows.
A query filter does not replace the endpoint policy or the story's access checks.

Where the story permits the list option, expose `IsDeleted` on the resource request, not on `PagedRequest`.
If the option is absent or false, use the normal query. If it is true, authorize the request before building the deleted-only query.
Apply deletion state and other resource filters before counting or selecting a page.
Reuse the [shared list query contract](0009-shared-list-queries.md). This pattern does not add a combined view or expose `DeletedAt` in responses.

## Migration and rollout

This SDD adds no application code or migration.
When an entity adopts the pattern, add its nullable `deleted_at` column through an EF migration.
For `GameSystem`, existing rows start with `NULL`. The migration cannot recover rows that earlier deletes removed.
Apply the migration before the application uses the new column. Do not run the old physical-delete path after the soft-delete rollout.
Follow the [project standards](0001-project-standards.md#migration-and-rollout) for migration deployment.

## Requirements coverage and verification

No standalone business PRD applies. Each adopter maps its product criteria in its own SDD.
The checks below are planned for implementation. This document does not record test results.

| PRD criterion | Design section | Planned verification |
|---|---|---|
| Not applicable: default filter. | [Components and data](#components-and-data) | Check that a normal list and a LINQ key lookup exclude a deleted row. Check lookup with a deleted row already tracked. |
| Not applicable: selective override. | [Contracts and access control](#contracts-and-access-control) | Check that a deleted-only query returns deleted rows and leaves an unrelated named filter enabled. |
| Not applicable: paging and access. | [Contracts and access control](#contracts-and-access-control) | Check that the selected view controls both items and totals. Check that a caller without permission cannot request the deleted-only view. |
| Not applicable: retained data. | [Components and data](#components-and-data) | Check that deletion preserves the row and key. If supported, check that restoration makes the same row visible again. |
| Not applicable: provider behavior. | [Migration and rollout](#migration-and-rollout) | Check the nullable column, existing rows, and filter translation manually in PostgreSQL. |

## Open questions and risks

- A required navigation can produce an inner join that hides a dependent row when its principal has a filter. Check each affected query.
- An unfiltered dependent query does not enforce its parent's deletion state. The reviews SDD must enforce the game system state for all review operations.
- `Remove`, bulk deletion, and hard-delete cascades can still remove rows. Review existing delete paths and foreign keys before adoption.
- A filter does not coordinate concurrent writes. The adopter's SDD must address conflicting delete, restore, and update operations.
- EF Core applies global filters at the root of an inheritance hierarchy. The first adopter does not use entity inheritance.

## Implementation sequence

1. Define `ISoftDeletable` in `Unrolld.Data`.
2. Add the shared property mapping and named-filter registration to the EF model.
3. After the catalog story is approved, adopt the interface on `GameSystem` and generate the migration.
4. Replace physical deletion with an explicit timestamp update.
5. Apply filtered lookups to normal reads and edits.
6. Add only the deleted-only read and restore operations that the catalog story permits.
7. Verify the migration, read paths, access rules, and retained data before rollout.
