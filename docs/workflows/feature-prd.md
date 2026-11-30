# Prepare a feature PRD

Use this workflow only to define product behavior. Follow the shared
[spec-driven development rules](../features/README.md).

## Inputs

- Feature idea or proposed behavior change and a stable feature slug.
- Relevant product context, existing specifications and story board entries.

## Procedure

1. Read the story board, related PRDs and any relevant legacy plans. Treat existing
   code and plans as context, not automatic proof of intended product behavior.
2. Identify actors, goals, scope and unknowns. Ask short rounds of questions only
   where the answers materially affect requirements. Label proposals explicitly.
3. Draft `docs/features/<feature-slug>/prd.md` from the
   [PRD template](../templates/prd.md). Keep technical choices out of it. Create or
   update the matching story row in Discovery and link the draft.
4. Check happy, denied, alternative and failure journeys. Give acceptance criteria
   stable feature-prefixed IDs; remove ambiguity, contradictions and untestable
   wording. Resolve every blocking product question. Keep genuinely unresolved
   matters visible rather than inventing answers.
5. Commit the candidate and present the file path and full commit SHA for human
   approval. Stop at this boundary; do not generate an SDD or modify application
   code. If approval is withheld, keep the document draft and iterate.
6. Only after an explicit human decision, record the approved revision, approver,
   date and evidence in the story board. Recheck that the file is unchanged before
   marking the story PRD ready. For revised features, apply downstream invalidation
   rules before resuming design or implementation.

## Exit criteria

Either a clearly identified draft with blockers, or a complete PRD with verifiable
human approval of its exact contents. An approved PRD does not authorize technical
design or implementation without a separate request for that workflow.
