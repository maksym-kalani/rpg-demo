# Spec-driven development

Non-trivial features use two specifications and three separately requested workflows:

```text
Idea -> PRD -> human approval -> SDD -> human approval -> implementation -> verification
```

## Entry points

These are repository instructions, not installed commands or automatic triggers.
Ask an agent to follow exactly one workflow, naming the feature and its inputs:

- [Prepare a PRD](../workflows/feature-prd.md): describe the intended product behavior.
- [Prepare an SDD](../workflows/feature-sdd.md): design the approved behavior against the current codebase.
- [Implement a feature](../workflows/feature-implement.md): implement and verify the approved specifications.

For example: "Follow docs/workflows/feature-prd.md for profile-avatar. Users should
be able to replace their own avatar." Finishing a workflow does not authorize the
next one. Product and technical approvals are separate decisions.

## Files and ownership

Use `docs/features/<feature-slug>/prd.md` and `sdd.md`, with a stable lowercase
kebab-case slug. Start from the [PRD template](../templates/prd.md) and
[SDD template](../templates/sdd.md). Create the feature directory when its PRD starts.

| Document | Owns | Does not own |
|---|---|---|
| PRD | Problem, users, scenarios, scope, business rules, observable acceptance criteria | Database schema, routes, classes, libraries, implementation tasks |
| SDD | Architecture, contracts, data changes, trade-offs, rollout, verification, implementation sequence | New product requirements or silent changes to approved behavior |

Permissions, visibility, failure behavior and measurable product constraints belong
in the PRD when they affect users. Their technical enforcement belongs in the SDD.
Keep implementation tasks inside the SDD; no mandatory third specification or
`tasks.md`. Do not paste a proposed implementation into the design document.

[AGENTS.md](../../AGENTS.md) remains the source of shared engineering conventions.
Reference those conventions instead of copying them into every SDD. An SDD cannot
silently override them; propose and obtain approval for an explicit convention
change before implementation. Mark non-applicable template sections `Not applicable`
with a short reason; remove template instructions and unresolved placeholders
before requesting approval.

## Approval and document revisions

A document has a review status of `draft`, `approved`, or `superseded`, independent
of the feature's delivery state. Record each document's status and approval in the
matching row of [the story board](../user-stories.md), not in the document itself:

- Document path and full Git commit SHA containing the reviewed file.
- For approval: the human approver, date, and evidence identifying that exact revision
  (a review permalink or a concise record of an explicit human decision).
- For supersession: the replacement revision when available.

Commit a candidate before requesting approval. The source commit is recorded
outside the approved document, avoiding a self-referential commit field. One
approval may cover several explicitly named files, but never unnamed future edits.
Do not copy private discussion transcripts into the repository.

An agent may record an actual human decision; it cannot manufacture approval.
A board label, an agent-authored decision record, a merged documentation PR, or
passing checks alone is not proof of human approval. The recorded decision must
be available to the implementer; if its evidence cannot be established, stop and
request confirmation of the exact revision. Human approval in the working
conversation is valid; a GitHub review by the PR author is not required.

The SDD records the full source commit of its approved PRD. Before using either
approval, compare the entire current file with the file at the approved commit:

```bash
git diff --exit-code <approved-commit> -- docs/features/<feature-slug>/prd.md
git diff --exit-code <approved-commit> -- docs/features/<feature-slug>/sdd.md
```

Use each document's own approved commit. Empty diffs are required, including local
edits. The SDD's PRD source must resolve to the currently approved PRD content;
commits may differ only when that file's contents are identical. Compare content,
not just branch names or whether the commit is an ancestor. Approval-record-only
edits to the board do not alter the approved documents.

Any document edit requires renewed approval of that document, including editorial
edits. A PRD edit also makes the dependent SDD unready until its impact is reviewed,
its PRD reference is updated, and its design is reapproved. An SDD-only edit does
not require PRD reapproval unless product behavior changes. Recheck changed code
and related specifications for design drift even when document contents match.
For a revision of delivered behavior, keep the prior approved revision in Git;
treat the changed document as draft until the replacement is approved.

## Delivery state

The story board is the only delivery tracker; do not create a parallel status file.

| Board state | Entry condition |
|---|---|
| Backlog | Idea captured; no specification work started |
| Discovery | PRD or SDD being drafted or revised; link available drafts |
| PRD ready | Current PRD explicitly approved; no approved current SDD yet |
| SDD ready | Both current documents explicitly approved and mutually consistent |
| Implementing | Approved design is being implemented |
| Done | Every acceptance criterion verified; implementation and verification evidence linked |

While an initial SDD is drafted, a story may remain PRD ready. A material design
blocker returns work to Discovery. For changed delivered features, the row tracks
the new work; preserve links to evidence of the previous delivered version.
Capture verification evidence as concise test/smoke outcomes with the tested commit
in the board or a linked durable artifact; do not expand PR descriptions into test
logs. If a required check is blocked, report it and do not mark the feature Done.

## Existing plans and bounded changes

`docs/plans/` is legacy reference material. Existing plans and board statuses do
not establish PRD/SDD approval. Keep their links and historical evidence intact.
When resuming a planned feature, extract product intent into a draft PRD, compare
the technical material with current code, then run both approval gates. Do not bulk
migrate old plans or infer intended behavior from implemented code alone. After
migration, link the replacement specifications from the old plan so it is no longer
an alternative source of current requirements.

Apply this process to new capabilities and changes to observable behavior or
architecture. A bounded fix restoring already approved behavior, or a mechanical
refactor within the approved design, can reference existing specifications without
new documents. Do not use that exception to introduce new requirements. If there
is no approved baseline, establish the intended behavior with the human first.

This initial workflow is manually enforced. No CLI, agent-harness integration,
approval bot or CI validator is installed by these documents. Future automation can
check structure, references and coverage links; it cannot prove semantic correctness
or replace human approval.
