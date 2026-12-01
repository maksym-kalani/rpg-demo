---
name: create-sdd
description: Create or revise SDDs through a guided interview.
---

# Create or revise an SDD

## When to use

Use for creating, refining or revising a feature's technical design from its
approved PRD. An SDD owns architectural decisions and implementation guidance,
not new product requirements. Do not implement application code in this skill.

## Interview rules — mandatory

- Always ask the user before drafting or changing an SDD, even when a detailed
  request or a similar design already exists. First confirm the PRD, scope and
  candidate precedents. Read-only research may happen before this interview.
- For every question, offer 2–3 concrete answer options with brief trade-offs and
  an Other/free-text path. Include deferral when useful; do not fabricate equivalent
  alternatives. Mark recommendations explicitly; never select them on the user's behalf.
- Use a structured question tool when available, putting options in its choice fields;
  otherwise use a short numbered question with labeled options. Ask up to three
  independent questions per round; wait before asking questions that depend on an
  unanswered choice. Wait for the user's actual answers before proceeding.
- Never invent requirements, contracts, defaults, limits, design decisions or approval.
  Existing code, a familiar pattern or silence is not consent. Skipped, cancelled or
  unanswered questions remain unresolved; ask again or offer to defer.
- Reuse explicit answers already given, without re-asking settled questions. Still
  perform the initial confirmation and ask about every new, missing, conflicting or
  changed technical decision before adding it to the document.

## Procedure

1. Read AGENTS.md, the [project standards SDD](../../../docs/sdd/0001-project-standards.md),
   the feature's complete PRD and existing PRDs/SDDs across the repository. Inspect
   the closest related implementations and tests. Identify the
   current specifications, candidate patterns, dependencies and mismatches between
   documentation and code; do not assume a legacy plan is an approved specification.
2. Start the mandatory interview. Confirm the target PRD and its approved content,
   the design scope and the related specifications to reuse. If PRD approval cannot
   be established, ask the user to confirm that version, return to PRD refinement,
   or pause. No approved PRD means no completed SDD.
3. Present analogous existing SDD decisions first: component boundaries, persistence,
   contracts, authorization, errors, consistency, migrations and testing as applicable.
   Cite paths/sections and explain fit against the current code and PRD. If no
   relevant SDD exists, say so and ask the user to establish the approach.
4. Ask for explicit decisions in short rounds. Prefer reusing compatible existing
   solutions over introducing parallel abstractions or new dependencies. Confirm
   reuse rather than silently copying it. For a necessary departure, explain the
   incompatibility and alternatives, then wait for the user's choice. Resolve
   conflicting precedents explicitly. Engineering constraints in the project-standards
   SDD remain binding; do not offer a forbidden option as valid or silently override
   that baseline or AGENTS.md.
5. If a technical question changes product behavior, surface it with options and
   route it to the PRD skill. Do not change the PRD here. Resume after the relevant
   product decision and updated PRD are approved; recheck the design's compatibility.
6. Summarize the design decisions, their user answers or explicitly adopted sources,
   trade-offs and remaining questions. Ask whether to use this decision set, revise
   it, or pause. Do not draft until the user confirms. Save an incomplete draft only
   on explicit request, with unresolved decisions left as open questions.
7. Use [the SDD template](templates/sdd.md). Follow the established location and
   structure; otherwise propose `docs/features/<feature-slug>/sdd.md` beside the PRD
   for confirmation. Record the actual PRD source revision and inspected code
   revision; ask if the source is uncommitted or ambiguous rather than invent a SHA.
   Link every PRD acceptance criterion to a design section and a concrete verification
   scenario. Include a dependency-aware implementation sequence, not a code dump.
8. Review architecture, contracts, security, failure/concurrency behavior, migration,
   compatibility and tests where applicable. Check each substantive decision against
   the user's answers and accepted precedents. Ask with options about any new gap
   exposed by review, including whether a section is genuinely not applicable.
9. Present the exact draft or revision diff and ask: approve this version, request
   changes, or leave it as a draft. Approval must be an actual human decision about
   identified content; never self-approve. For a committed document, identify its
   Git revision. A changed PRD invalidates readiness until its impact and SDD are
   reviewed again; changed SDD content requires renewed approval. Stop before coding.

## Verification and pitfalls

- The interview happened; no proposal, skipped answer or implementation detail was
  silently promoted to an approved decision.
- Existing PRDs/SDDs were consulted, cited and reused where compatible after confirmation.
  Departures and conflicting precedents were explained and resolved by the user.
- The SDD covers every PRD criterion without introducing product requirements or
  contradicting shared conventions. Tests are planned, not falsely reported as run.
- Keep process instructions in this skill, not in README, the board or generated
  feature documents. Do not edit those other files unless separately requested.
