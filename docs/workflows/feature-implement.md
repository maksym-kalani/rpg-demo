# Implement a specified feature

Use this workflow only to implement and verify approved behavior and design.
Follow the shared [spec-driven development rules](../features/README.md).

## Inputs and gate

- Feature slug and both specification files.
- Verifiable human approval records and reviewed revisions for each document.
- Current codebase and the approved SDD's implementation sequence.

Before editing application code:

1. Read AGENTS.md, both complete specifications and their approval evidence.
2. Compare each current file, including local edits, with its approved revision.
   Confirm the SDD's PRD source resolves to the current approved PRD content.
3. Check that all PRD criteria have design and verification coverage, blocking
   questions are resolved, and prerequisite features are actually available.
4. Inspect code changes since design and verify that the decisions remain applicable.
   Stop on stale/unverifiable approvals, missing dependencies or material drift.
   Describe the blocker and route it to the PRD or SDD workflow; do not approve or
   revise the specifications yourself to bypass the gate.

## Procedure

1. Isolate the work on an appropriate feature branch and mark the story Implementing.
2. Implement the SDD's vertical slices incrementally, adding tests for expected and
   failure behavior and preserving the repository's engineering conventions.
3. Choose routine local implementation details independently within the approved
   design. A behavior/scope change returns to PRD; an architectural or contract
   change returns to SDD. Stop affected work, obtain updated approval, then repeat
   the gate before continuing. Do not retrofit the docs to excuse accidental behavior.
4. Run project-correct build, tests, formatting and configured static analysis.
   Exercise relevant migrations and integration paths in an isolated environment;
   unit doubles do not prove provider-specific behavior. Execute planned manual
   checks when they cannot be automated, or report them as unverified blockers.
5. Verify every PRD acceptance criterion, including denied and failure paths. Record
   actual outcomes, the tested commit and durable evidence outside the approved
   documents. Distinguish planned tests from executed passing checks.
6. Review the complete diff for scope and convention compliance. Mark the story Done
   only when every required criterion/check passes and link implementation and
   verification evidence. Report remaining blockers instead of claiming completion.

## Exit criteria

Implementation matching the approved PRD and SDD, backed by executed verification,
or an honest partial result identifying outstanding criteria. PR creation, merge
and deployment follow the requested delivery scope; none is authorized merely by
an approved design.
