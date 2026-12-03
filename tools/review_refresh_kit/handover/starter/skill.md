---
name: deep-review
description: Use before every commit that changes code. Picks checklists by the risk of the change, runs independent reviewers, refutes severe findings before anyone fixes them, and records what was missed.
---

# Deep review

Run this after a feature or a fix is complete and before the commit. The reviewers only read. You, the orchestrator, change code.

## 1. Gates first

Run all tests and linters on this exact change. A red gate is fixed before any reviewer starts: a machine is better than a
reviewer at a rule. Write the commands of this repository here: `<test command>`, `<lint command>`.

## 2. Scope

List the changed files, untracked ones too, the files generated from a changed source, and the callers of each changed public
member outside the change. Say the purpose of the change in two sentences, in the author's words.

## 3. Risk tier: which checklists run

Take the highest tier that any changed file reaches, and say why.

| Tier | The change touches | Checklists |
|---|---|---|
| 1 | saved data or a migration, concurrency, money or permissions, a patch or override of a library, code in a hot path, a network contract | data-flow, library-behaviour, runtime-cost; tests-and-tools for scripts |
| 2 | other code, tests, build and release scripts, user interface | data-flow; library-behaviour for user interface; tests-and-tools for scripts |
| 3 | documentation and comments only | none: the linters and one read |

When a first-wave finding is confirmed as CRITICAL or HIGH, run the checklists that the tier left out, on the files involved.

## 4. Launch

One `deep-reviewer` for each checklist, at most four at a time, with this brief and nothing else:

```
Checklist: read .claude/skills/deep-review/lenses/<file> first; it is your whole task and its output format.
FILES: <the list>
SCOPE NOTES: <the purpose; callers outside the change; decisions the owner made. Your own doubts as questions, never as facts.>
```

Change no file while a reviewer reads it.

## 5. Refute before you fix

For each CRITICAL or HIGH start one more reviewer with only the finding, and ask it to refute it with a quoted line. A refuted
finding is dropped and named in the report with that line. Check each other finding in the code yourself.

## 6. Fix, prove, record

1. Fix defects before improvements. Each fix has a test that fails without it. A fix answers the harm, not only the example: list
   every route to the bad write.
2. Run all gates again. Review the fix of a severe finding like new code.
3. Write `docs/reviews/rca-<topic>-<date>.md` for each CRITICAL or HIGH and for each bug that reached a user: a table (severity,
   what was wrong, why it was missed, what prevents it) and a section "Why each checklist missed this".
4. Write a lesson for a cause that can come back: `docs/reviews/lessons/<area>.md`, `### <the rule>`, why missed, how to prevent,
   source with its date. These two are what the next refresh of this review reads.
