---
name: create-prd
description: Create or revise PRDs through a guided interview.
---

# Create or revise a PRD

## When to use

Use for creating, refining or revising a feature's product requirements. A PRD owns
business behavior only, not technical architecture or implementation. Do not create
an SDD or application code in this skill.

## Interview rules — mandatory

- Always ask the user before drafting or changing a PRD, even when the initial
  request looks complete. First summarize the supplied intent and confirm the scope
  and relevant precedents. Read-only research may happen before this interview.
- For every question, offer 2–3 concrete answer options with brief consequences and
  an Other/free-text path. Include deferral when useful; never invent meaningless
  alternatives just to fill a list. Mark a recommendation explicitly, not as consent.
- Use a structured question tool when available, putting options in its choice fields;
  otherwise use a short numbered question with labeled options. Ask up to three
  independent questions per round; ask dependent questions after their prerequisite
  answer. Wait for the user's actual answers before proceeding.
- Never pick an answer, invent a rule, infer consent from silence, or convert an
  example, recommendation or unanswered question into a requirement. Skipped,
  cancelled or unanswered questions remain unresolved. Ask again or offer to defer.
- Reuse explicit answers already given; do not repeatedly ask the same settled
  question. Still perform the initial scope confirmation and ask about every new,
  missing, conflicting or changed product decision before adding it to the document.

## Procedure

1. Read AGENTS.md and discover existing PRDs and SDDs throughout the repository,
   not only in one folder. Read the closest related documents before asking design
   questions. Record their paths and relevant sections; distinguish approved/current
   specifications from drafts, superseded documents and legacy implementation plans.
2. Start the mandatory interview. Present the understood goal, target document and
   closest precedents. Ask whether to reuse the analogous product rules, adjust them,
   or define different behavior. If no PRD/SDD exists, say so and ask the user to
   establish the baseline; do not relabel legacy plans as approved specifications.
3. Clarify actors, scenarios, scope/non-goals, permissions, visibility, validation,
   failure behavior and observable acceptance criteria in short rounds. Propose
   analogous rules from existing PRDs first when they fit, citing their sources.
   Use SDDs only as context for product implications, not to prescribe technology.
4. Prefer consistent terminology, states and behavior across features. Explain why a
   precedent fits or does not fit. Ask before adopting a precedent for a new feature
   or departing from it; neither reuse nor novelty is an automatic decision. If
   precedents conflict, show the conflict and ask which should govern.
5. Summarize the proposed decisions, their user answers or explicitly adopted source
   sections, and any remaining questions. Ask whether to use this decision set,
   revise it, or pause. Do not draft until the user confirms. Save an incomplete
   draft only if the user explicitly chooses that option; keep gaps as open questions.
6. Use [the PRD template](templates/prd.md). Follow the established document location
   and structure where possible; otherwise propose
   `docs/features/<feature-slug>/prd.md` for confirmation. Write only confirmed
   behavior, with stable feature-prefixed acceptance-criterion IDs. On revision,
   preserve unaffected requirements and IDs; identify affected SDDs for later review.
7. Check that every substantive statement is supported by an explicit user answer
   or an existing specification the user agreed to reuse. Remove technical choices
   and unsupported assumptions. Check denied/failure scenarios and testability.
   If checking exposes another decision, ask with options and wait; do not fill it in.
8. Present the exact draft or revision diff and ask: approve this version, request
   changes, or leave it as a draft. Approval must be an actual human decision about
   the identified content; never self-approve or treat writing/merging as approval.
   For a committed document, identify its Git revision. Later edits require review
   again; a changed PRD also requires review of dependent SDDs. Stop after the PRD.

## Verification and pitfalls

- The interview happened and each proposed decision has a real answer or explicitly
  accepted precedent. An unanswered question is not a default.
- Related PRDs/SDDs were inspected and cited; departures were explained and confirmed.
- The document contains only product requirements and observable acceptance criteria.
- Unresolved matters remain visible; draft, approved and implemented are distinct.
- Do not change the story board, architecture conventions or other specifications
  merely to record this process unless separately requested.
