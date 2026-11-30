# <Feature name> — SDD

- Feature: `<feature-slug>`
- PRD: [Product requirements](prd.md)
- PRD source commit: `<full-approved-prd-commit-sha>`
- Codebase inspected at: `<full-code-commit-sha>`
- Related designs: <links, or None>

> Template: replace instructions and placeholders before review. Approval status,
> reviewed commit and decision evidence belong in the story board, not this file.
> Reference PRD criterion IDs instead of restating product requirements.

## Context and constraints

Identify existing components, relevant conventions, dependencies and integration
points. Separate inspected implementation from proposed changes. Include the
impact of related feature work and any dependency that blocks implementation.

## Decisions and alternatives

For each significant decision, give its rationale, meaningful alternatives and
trade-offs. Stay within the PRD and AGENTS.md; surface any required change to either
for separate approval. Do not prescribe routine private method names or paste a
full implementation.

## Components and data

Describe affected boundaries, responsibilities, entities, relationships, constraints,
indexes and invariants. Include concurrency, atomicity and failure recovery where
relevant. State explicitly when no persistent data changes are needed.

## Contracts and access control

Specify relevant routes, request/response shapes, validation, authorization and error
contracts. Explain how PRD permissions and visibility are enforced; include security
and privacy implications. Link a maintained schema instead of duplicating it when
one already provides the exact contract.

## Migration and rollout

Cover compatibility, migrations, existing data, configuration, observability and
recovery/rollback limits. Identify rollout ordering and dependent work. Do not
assume destructive data changes are reversible or authorize deployment here.

## Requirements coverage and verification

Include every PRD acceptance criterion, with the design section that satisfies it
and a concrete planned test or manual procedure. Add technical invariant tests
where necessary; do not treat them as new product requirements. Include relevant
integration tests for database or framework behavior that unit doubles cannot prove.

| PRD criterion | Design section | Planned verification |
|---|---|---|
| <PREFIX-AC-01> | <section link> | <test scenario or manual procedure> |

## Open questions and risks

Record impacts, mitigations and which questions block implementation. Resolve
blocking design questions before approval; write `None` when there are none.

## Implementation sequence

List ordered, dependency-aware vertical slices and their checks. Keep the work
small enough to verify incrementally. Tasks belong here, not in a mandatory third
specification. Verification results belong in the board or linked execution evidence,
so recording results does not mutate the approved design.
