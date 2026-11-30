# <Feature name> — PRD

- Feature: `<feature-slug>`
- Related stories: <links to story board rows or related PRDs>

> Template: replace instructions and placeholders before review. Approval status,
> reviewed commit and decision evidence belong in the story board, not this file.

## Problem and desired outcome

Describe the user problem, why it matters, and the observable outcome. Include a
success measure when useful; do not invent usage targets or business facts.

## Users and scenarios

Identify actors, their goals, prerequisites, the main journey, and relevant
alternative or failure journeys. Describe behavior, not screens or API routes
unless a specific user-facing interaction is itself a product requirement.

## Scope

State what this feature delivers and its dependencies on other product behavior.

## Non-goals

Explicitly exclude adjacent capabilities that are not part of this delivery.

## Business rules

Describe permissions, visibility, state transitions, validation and failure behavior
in product language. Include relevant privacy, retention and measurable service
expectations without prescribing their implementation. Distinguish confirmed
requirements from unresolved proposals.

## Acceptance criteria

Use stable, feature-prefixed IDs such as `AVATAR-AC-01`; never renumber existing IDs
or reuse a removed ID for a different requirement. Every criterion must be
observable and independently verifiable. Cover relevant denied and failure paths.

| ID | Given / when | Expected observable result |
|---|---|---|
| <PREFIX-AC-01> | <precondition and action> | <verifiable outcome> |

## Open questions

For each question, state its impact and whether it blocks approval. Resolve every
blocking question before requesting approval; write `None` when there are none.
Do not silently turn an assumption into a confirmed requirement.
