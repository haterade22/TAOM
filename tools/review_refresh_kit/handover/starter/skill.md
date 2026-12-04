---
name: deep-review
description: Use before every commit that changes code. Routes checklists by rule, runs blind reviewers, verifies severe and medium findings with checked quotes, and logs the review to a ledger.
---

# Deep review

Run this after a feature or a fix is complete and before the commit. The reviewers only read. You, the orchestrator, change code.

## 1. Scope

Freeze the review at a base commit (`<base>`) and a head (`<sha>` or `WORKTREE`). List the changed files, untracked ones too, the files generated from a changed source, and the callers of each changed public member outside the change. Say the purpose of the change in two sentences, in the author's words.

Save the diff to a file outside the change (`git add --intent-to-add --all`, then `git diff <base> > <diff file>` in a temporary or ignored folder). The reviewers only read files: without it, they cannot see a deleted guard or a deleted file.

## 2. Gates

Run all tests and linters on this exact change. Write the commands of this repository here: `<test command>`, `<lint command>`.

- Compare failures by name (the test or the lint rule and its file), never by the exit code of a gate: a suite that is red on `<base>` and on the change can hide a new failure.
- A failure that is also on `<base>` is a baseline failure: record its name in `baseline_failures` and continue the review.
- A failure that is not on `<base>` is this change's. Fix it before any reviewer starts: a machine is better than a reviewer at a rule.

## 3. Routing

Run `python tools/review_route.py --base <base>`. It reads `.claude/skills/deep-review/routing.toml` and prints the tier, each routed checklist with the rule and file that chose it, and whether a whole-change reviewer runs.

- A changed path that no rule and no documentation glob names falls into `[default]` (tier 1).
- Tier 3 requires every changed file to match a `[docs]` glob and no `[[rule]]`: a rule that names a file wins, so `tools/README.md` routes as a script. Tier 3 runs no checklists: the linters and one read are enough.
- Exit 3 means there are no changed files (`UNCHECKED: no change`).

## 4. Launch reviewers

Change no file while any reviewer reads it. Every reviewer runs with `Read`, `Grep` and `Glob` only. Each finding carries a stable check id (such as `DF-4`) or `whole`.

Run one `deep-reviewer` for each routed checklist, at most four at a time, with this brief and nothing else:

```
Checklist: read .claude/skills/deep-review/lenses/<file> first; it is your whole task and its output format.
FILES: <the list>
DIFF: <the saved diff file; read it for what the change removed>
SCOPE NOTES: <the purpose; callers outside the change; decisions the owner made. Your own doubts as questions, never as facts.>
```

At tiers 1 and 2 (when `review_route.py` reports `whole_change`), also run one blind whole-change reviewer with no checklist. Use the model configured in `routing.toml` (`whole_change.model`, chosen by a measured joined gain), or the default reviewer model when empty. Give it this brief and nothing else:

```
Review the whole change with no checklist. Report every problem that a quoted line supports, using check id `whole` in your finding lines.
FILES: <the list>
DIFF: <the saved diff file; read it for what the change removed>
SCOPE NOTES: <the purpose; callers outside the change; decisions the owner made. Your own doubts as questions, never as facts.>
```

## 5. Verify findings

Send every CRITICAL, HIGH and MEDIUM finding, in batches of at most eight, to one fresh read-only verifier (another model family when configured; `Read`, `Grep` and `Glob` only). Give it this brief:

```
Verify each finding below against the checkout at <checkout>. Answer one verdict per finding:
- CONFIRMED: name the trigger and the execution path to the harm.
- REFUTED: list one or more `QUOTE <path>:<line> | <text>` lines, each on its own line, that cover every route the finding names. One guarded caller does not refute an unguarded route.
- UNVERIFIED: name the test, run or file that would settle it.
FINDINGS: <at most eight findings>
```

Save each verifier answer to a file and run `python tools/review_quote_check.py <answer file> --root <checkout>`. It checks every `QUOTE` line word for word in its file, within 3 lines of `<line>`; a `QUOTE` inside a sentence is `VOID`. A `REFUTED` verdict is void, and its finding stands, when it has no `QUOTE` line of its own or when any of its lines is `VOID` (exit 1). Exit 2 means the tool did not run: every refutation in that answer is unchecked, and it blocks as UNVERIFIED does. Check LOW findings in the code yourself.

**What blocks a merge:**

- Any gate that this change turned red.
- Any CONFIRMED CRITICAL or HIGH finding, until it is fixed.
- Any CRITICAL or HIGH finding whose `REFUTED` verdict is void (no `QUOTE` line, or a `VOID` line) or unchecked (`review_quote_check.py` exit 2).
- Any UNVERIFIED CRITICAL or HIGH finding, until a test or a person settles it.

## 6. Fix and re-check

1. Fix defects before improvements. Each fix has a test that fails without it. A fix answers the harm, not only the example: list every route to the bad write.
2. Run all gates again.
3. Have the fix of each severe finding (CRITICAL or HIGH) read once more by the checklist that found it (or by the whole-change reviewer if `whole` found it).

## 7. Record the review

1. Write this review as one JSON object to a file and run `python tools/review_ledger.py add <review.json>` (or `-` to read standard input). It appends one line to `docs/reviews/ledger/<yyyy-mm>.jsonl` (month from `date`). Include `id`, `date`, `base`, `head`, `tier`, `checklists`, `baseline_failures` (when any), `reviewers` (each with `role` in `checklist`, `whole`, `verifier`, `checklist` name or `null`, `model`, and optional `seconds`, `tokens`), and `findings` (each with `check`, `severity`, `file`, `line`, `verdict` in `CONFIRMED`, `REFUTED`, `UNVERIFIED`, and optional `verdict_by`, `fixed_by`). To correct a logged review, append a new line with the same `id` and `"corrects": true`.
2. Write `docs/reviews/rca-<topic>-<date>.md` for each CONFIRMED CRITICAL or HIGH and for each bug that reached a user: a table (severity, what was wrong, the check id that found it or should have found it, what prevents it) and a section "Why each checklist missed this".
3. Write a lesson for any cause that can come back: `docs/reviews/lessons/<area>.md`, `### <the rule>`, why missed, how to prevent, source with its date.

The next refresh of this review reads the escape files first, then these records and lessons.

## 8. Record escapes

When a defect is found after its change passed review, commit an escape file at `docs/reviews/escapes/<yyyy-mm-dd>-<slug>.toml` (the date is the day it was found; a model may draft it, a person commits it). Copy `docs/reviews/escapes/example.toml` and fill in every required key: `introduced`, `fixed`, `files`, `severity`, `mechanism`, `reached_user`, `found_by`, `review` (the ledger id or `"unknown"`), `exposed` (`"yes"`, `"no"`, `"unknown"`), `should_have` (a check id, `"new-mechanism"`, or `"unknown"`), and `gate_possible` (`"yes"`, `"no"`, `"unknown"`). Escape files are the primary input to the next refresh of this review.
