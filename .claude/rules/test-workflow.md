---
paths:
  - "TAOM.Tests/**"
  - "**/*Tests.cs"
  - "**/*Test.cs"
  - "tools/tests/**"
---

# Testing Rules (TDD Mandatory)

## Workflow: RED -> GREEN -> REFACTOR
1. Write a failing test FIRST (verify RED state, unless the paragraph below says not to run it)
2. Write minimum production code to pass (GREEN)
3. Refactor while keeping tests green

**Never run a test whose failure you can name before it starts** (Mike, 2026-11-30). Examples: the
type or module it calls does not exist yet, the test is red on record, a skill says red is expected.
Three cases:

- The fix is small: fix the cause, then run the test.
- The fix is too large for your task, and the task does not need it: skip the run, write
  `not run: <test>, <reason>` in your next message and in the report, and go on.
- The task needs the fix: make it, or stop and report the blocker. Never go on past it.

A cause outside the repo's tracked files follows `environment-failures.md`. Still run RED when the
test could pass by accident: the code under test exists, or the test pins a bug in present
behaviour. A skipped run is never evidence; the GREEN run and the full suite at the work-item
boundary stay. The full suite runs unfiltered: a test you skipped that fails there is reported with
its `not run` reason as a known failure and does not block the task. Any other failure blocks.

Judge every test by the two-edit test: break the behaviour (it must fail), change only the internals (it must pass); see `4-completeness.md` item 9 in `.claude/skills/deep-review/lenses/`.

For `tools/tests/**` (Python `unittest`), this file applies and `tests.md` does not: a test
method must be named `test_*` or it never runs.

A gate (a test that lints or audits the repo) is proven on the states it will meet, not the one it
was written in: a fresh checkout (`git check-attr text eol` on every file its tool reads), an
untracked new file, a deleted one, a non-ASCII path, a folder whose case on disk differs from git's
(so a path key compares with `OrdinalIgnoreCase`), a run from a subfolder, a missing tool, and an
empty input that must not read as a pass (lesson in `docs/reviews/lessons/build-tooling-workflow.md`).

## Coverage Requirements

Every decision path in a service or engine has a test, judged by the two-edit test. No coverage percentage is measured or claimed.

A test comment or failure message that states an effect (what breaks, what imports, what the engine then does) rests on the line that produces the effect, read at both ends of the data flow. A production comment, a plan or a report is a claim, not that line (`docs/reviews/rca-external-mod-contract-tests-2026-11-13.md`).

A source-text test pins wiring only: this entry point calls that function, with these inputs, in this order. The decision itself goes in a pure type with behaviour tests. Check each pin against the cheapest edit that brings the defect back and keeps the pinned text (`docs/reviews/rca-muster-captain-2026-11-13.md`).
