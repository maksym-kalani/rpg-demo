# Shared list queries — SDD 0009

- Feature: `shared-list-queries`
- Status: Draft
- PRD: Not applicable. This shared technical topic supports several business stories.
- PRD source revision: Not applicable.
- Codebase inspected at: `03f795d61eb6c68a8670176feecc1b9cdcc12426`
- Related PRDs/SDDs: [Standards](0001-project-standards.md), [Catalog discovery](0005-game-system-discovery.md), [User discovery](0006-user-discovery.md), [Moderation](0008-user-moderation.md).

## Context and constraints

Catalog, user, and ban lists share page selection and sorting code.
Each resource applies its own filters before it calls the shared code.
This document describes the current mechanism. The story SDDs define their own business coverage.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Share the request and response envelope. | Callers receive the same page fields. | Existing `PagedRequest` and `PagedResponse<T>`. |
| Map accepted sort names to expressions. | The server controls the available fields. | Existing `SortMap<TEntity>`. |
| Add an ID tie-breaker. | Equal primary keys have a defined secondary order. | Existing query helper. |
| Count before page selection. | The response retains the filtered total. The two reads can observe different data. | Existing query helper. |
| Map after materialization. | Ordinary mapper functions can run in memory. | Existing query helper. |

No new query library or alternative design is selected here.

## Components and data

- `PagedRequest` contains `Page`, `PageSize`, `SortBy`, and `SortDirection`.
- The default page is 1. The default size is 20. Model validation accepts sizes from 1 through 100.
- Page numbers start at 1. The helper does not repeat model validation.
- `PagedResponse<T>` contains `Items`, `Page`, `PageSize`, and `TotalCount`.
- It computes `TotalPages`, `HasNextPage`, and `HasPreviousPage`.
- An empty result has zero total pages. `HasPreviousPage` depends on the requested page, not the result count.
- `SortMap<TEntity>` stores allowed expressions, the default field and direction, and the ID tie-breaker.
- `NoNullByteAttribute` rejects embedded NUL characters. Only `Search` and `Role` on [UserQueryRequest](../../src/Unrolld.Business/Models/Users/UserQueryRequest.cs) use it.

## Contracts and access control

### Resource settings

| Resource | Accepted sort fields | Default sort | Resource filters |
|---|---|---|---|
| Game systems | `Name`, `CreatedAt`. | `Name Asc`. | Name substring. |
| Users | `UserName`, `Email`, `CreatedAt`. | `UserName Asc`. | Search, role, ban state, deletion state. |
| Bans | `BannedAt`, `BannedUntil`. | `BannedAt Desc`. | Target account, issuer account, active state. |

Missing or blank `SortBy` selects both the default field and its default direction.
In that case, `SortDirection` alone has no effect.
An explicit sort field uses the request direction. Its default is `Asc`.
Sort field comparison ignores letter case. Nonblank values keep their spaces.
Only `Desc` selects descending order inside the helper.
The ID tie-breaker always uses ascending order.

An unknown sort field causes business validation failure and HTTP 400.
The offset uses a 64-bit value. An offset above `int.MaxValue` causes HTTP 400.
A page beyond the last result returns no items but retains the filtered total.
It does not produce HTTP 404.

Controllers own authentication, role policies, and model validation.
The shared query helper does not enforce resource permissions.
See [API infrastructure](0010-api-infrastructure.md) for common error handling.

## Migration and rollout

This documentation change adds no schema changes or query deployment.
The three list services already use the shared helper.
The runtime uses PostgreSQL through Npgsql. Unit tests use EF InMemory.
No search index or database collation change forms part of this record.

## Requirements coverage and verification

This technical topic has no standalone business PRD.
Its consumers keep their acceptance criteria in their own PRDs and SDDs.

| PRD criterion | Design section | Planned verification |
|---|---|---|
| Not applicable: page shape. | Components and data. | Check `PagedResponseTests` and page-slice tests. |
| Not applicable: sort defaults. | Contracts and access control. | Check `ToPagedResponseAsync_OnNoSortBy_UsesDefaultFieldAndDirection`. |
| Not applicable: equal primary values. | Contracts and access control. | Check `ToPagedResponseAsync_OnEqualSortKeys_OrdersDeterministicallyById`. |
| Not applicable: invalid sort and offset. | Contracts and access control. | Check the unknown-sort and offset-overflow tests. |
| Not applicable: empty later page. | Contracts and access control. | Check `ToPagedResponseAsync_OnPageBeyondLast_ReturnsEmptyItemsWithTotalCount`. |

### Sources

- [Request](../../src/Unrolld.Business/Models/Common/PagedRequest.cs) and [response](../../src/Unrolld.Business/Models/Common/PagedResponse.cs).
- [Sort map](../../src/Unrolld.Business/Services/SortMap.cs) and [query helper](../../src/Unrolld.Business/Services/PagedQueryExtensions.cs).
- [NUL validation](../../src/Unrolld.Business/Models/Common/NoNullByteAttribute.cs).
- [Query tests](../../tests/Unrolld.Business.Tests/Services/PagedQueryExtensionsTests.cs).
- [Response tests](../../tests/Unrolld.Business.Tests/Models/PagedResponseTests.cs).
- [NUL tests](../../tests/Unrolld.Business.Tests/Models/Common/NoNullByteAttributeTests.cs).

These references identify existing tests. They do not assert new execution results.

## Open questions and risks

- Count and item queries do not share a snapshot transaction. Concurrent writes can change their relationship.
- Lowercase matching can depend on the database provider and collation.
- Nullable-field and UUID sort behavior can differ between providers.
- NUL validation does not cover all resource fields.
- No explicit enum validator protects `SortDirection` inside the helper.
- PostgreSQL translation, constraints, and concurrent reads need provider tests. In-memory results do not prove them.

## Implementation sequence

1. The resource service applies its filters.
2. The helper counts the filtered rows.
3. The helper checks the page offset.
4. It applies the selected sort and ascending ID tie-breaker.
5. It selects the requested page and materializes its entities.
6. It maps the entities and returns the common response envelope.

These steps describe the existing code. They do not request a redesign.
