# Prepare a feature SDD

Use this workflow only to design an approved feature. Follow the shared
[spec-driven development rules](../features/README.md).

## Inputs and gate

- Feature slug, approved PRD and its recorded source revision and human decision.
- Current codebase, AGENTS.md and related technical designs.

Before design, establish the PRD's approval evidence and compare its current contents
with the reviewed revision. Stop if approval is absent, unverifiable or stale.

## Procedure

1. Inspect the relevant code, tests, data model and integration points at a recorded
   commit. Read related specifications and identify concurrent or prerequisite work.
   Do not infer that a legacy plan still matches the implementation.
2. Map each PRD acceptance criterion to affected behavior and components. If the
   PRD leaves a consequential product choice unresolved, return it to the PRD
   workflow; do not decide it silently in technical design.
3. Draft `docs/features/<feature-slug>/sdd.md` from the
   [SDD template](../templates/sdd.md). Record the approved PRD source commit and
   inspected code commit. Describe significant decisions, alternatives, contracts,
   data changes, security, compatibility and recovery as applicable.
4. Include complete PRD-to-design-to-verification coverage and an ordered
   implementation sequence. Check integration behavior, concurrency and failures
   where relevant. Avoid implementation dumps and unnecessary private API details.
5. Resolve blocking technical questions and request decisions on significant
   trade-offs. Recheck the PRD approval and code drift before committing the design
   candidate. Present the SDD path and full commit SHA for separate human approval.
   Do not change the PRD, engineering conventions or application code in this flow.
6. Only after an explicit human decision, record SDD approval evidence in the story
   board. Confirm both documents are unchanged, compatible and unblocked before
   marking the story SDD ready. Otherwise record the specific blocker.

## Exit criteria

Either a design draft with explicit blockers, or an SDD approved for the exact PRD
revision with every acceptance criterion covered. Stop after design; implementation
requires its own request and preflight.
