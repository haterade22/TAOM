---
name: review-gemini
description: "Use when the maintainer asks for an outside adversarial review, or /ship reaches its outside-review phase with a go-ahead. Writes the blind prompt, dispatches Gemini read-only, cross-examines each finding."
argument-hint: "[optional: feature-name, or the path of a finished review file]"
---

# Outside adversarial review (Gemini)

Gemini 4 Neon through the Antigravity CLI is the outside reviewer (Mike, 2026-11-28, #1648). The choice and every rule below rest on the reviewer benchmark: [review-benchmark.md](../../../docs/features/review-benchmark.md). It runs under his standing word for outside models (2026-12-01, [outside-models.md](../../../docs/reference/outside-models.md)); `/deep-review` Step 0 says when a pass is due.

**Argument:** none means the uncommitted changes plus the last commits of this branch; a feature name means that feature's files; a path to a finished review file means start at Phase 3.

## Phase 1: Scope and the blind prompt

1. List the changed files: `git diff --name-only <base>` plus `git ls-files --others --exclude-standard`. Name the base (a commit or the trunk branch) in one line.
2. Write the diff to `docs/reviews/raw/gemini-review-<feature>-<date>.patch` (the folder is gitignored): `git diff <base> > <that path>`. Untracked files do not appear in a diff: list them in the prompt.
3. Copy [references/prompt.md](references/prompt.md) to `docs/reviews/raw/gemini-review-<feature>-<date>.prompt.md` and fill its three slots: the base, the patch path, and the author's description (the commit message or the issue's Motivation, in the author's words).

**The first pass is blind.** The prompt carries no suspect list, no builder theory and no hint of where to look (`.ai/policy.md` "Independent evidence"). A reviewer that is handed a premise returns it confirmed.

**Do not reword the "How to review" block.** One sentence that punished a wrong finding took a reviewer from 3 or 4 verified problems for each run to 0.1. The template's wording is the tested one; a change to it runs the benchmark first.

Done when: the prompt file exists, holds no suspects, and its three slots are filled.

## Phase 2: Dispatch

```
python tools/gemini_review.py --prompt-file docs/reviews/raw/gemini-review-<feature>-<date>.prompt.md --out docs/reviews/raw/gemini-review-<feature>-<date>.md
```

- Run it with `run_in_background: true` and `timeout: 7200000`. One run took 3 to 10 minutes in the benchmark.
- **Tier 1 (the `/deep-review` tier table): add `--runs 2`** and merge the two finding lists. One run is one sample: a second run finds what the first missed.
- Reviewing a worktree: add `--cwd <worktree>`; the prompt and patch paths are then relative to it.
- Exit codes: 0 an answer for every run; 2 `agy` is missing (report it, do not install it); 3 a run gave no usable answer (read the `INVALID:` line on top of the output); 4 the working tree changed during the run: stop and read `git status` before anything else.
- Never call `agy` by hand for a review. The dispatcher closes three traps that each cost a full run: a denied shell command ends a headless run empty, `--mode plan` changes the task, and the old `gemini` CLI is the wrong client.

**No engine code leaves the machine.** Gemini reads TAOM source only. Its engine-dependent claims come back in `unverified`; settle each one here with `pwsh tools/taom-src.ps1 path <Type>`.

Tell the user once what was dispatched: the feature, the prompt path, the output path and the number of runs. Do not poll; the harness notifies.

Done when: the output file starts with a run record and holds a JSON report.

## Phase 3: Cross-examine, then verify

A finding is a hypothesis (`.claude/rules/evidence-over-claims.md` §A). In the benchmark this step removed a false finding and corrected the judge on two of six verdicts.

1. **Check the known intended states first.** Read `.ai/review-reference.md` "Known intended states". A finding that names one of them is REFUTED with that line.
2. **Cross-examine.** Launch one `deep-reviewer` with [references/cross-exam.md](references/cross-exam.md) and the finding list. It returns CONFIRM, REFUTE or UNVERIFIED for each finding with a quoted line.
3. **Verify what survives.** Re-read the source behind each CONFIRM yourself. A finding rated HIGH or CRITICAL must name the caller or path that makes the fault visible to a player; without it, rate it one level lower.
4. **Report the table** before any fix:

| # | Finding | Gemini severity | Cross-exam | Your verdict | Evidence you read |
|---|---|---|---|---|---|

Then list: confirmed defects (file, line, the change), refuted findings (the line that refutes each), and questions for the maintainer.

Done when: every finding has a verdict with a line you read this turn.

## Phase 4: Fix, record, learn

1. Fix each confirmed defect with its test first. Build and run the changed type's tests after each fix, and the full suite once at the end (`/verify`).
2. A confirmed CRITICAL or HIGH, a defect that reached a player, or a repeated cause gets an RCA: `/deep-review` Step 3e has the rule and the format.
3. A fix for a CRITICAL or HIGH gets one more Gemini pass on the fix diff.
4. **Each refuted finding that can come back** (the reviewer lacked a project rule) adds one line to `.ai/review-reference.md` "Known intended states". Gemini repeated one such finding in 6 of 6 blind runs until the rule was written where a reviewer reads.
5. Add the entry to `docs/reviews/REVIEW-LOG.md`, and a lessons entry under `docs/reviews/lessons/` for a systemic finding.

## Changing the reviewer

A new model, a new effort level or a new prompt wording runs `python tools/review_bench.py` first, with the current reviewer in the same run ([review-benchmark.md](../../../docs/features/review-benchmark.md) "How to test a new model").
