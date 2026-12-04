# Review refresh

## Overview

A scheduled job that keeps the lenses of `/deep-review` true to what the project has learned. It reads the root cause records and lessons since the last refresh, finds the kinds of defect that the lenses miss, has the lenses corrected on a branch, proves them, and opens a pull request. The maintainer merges it. Nobody has to ask for it.

## Why This Exists

- **Before:** the lens files were created on 2026-09-18. Most of their later edits changed the process (who reviews, when, at what cost). By 2026-12-02 the project had written 521 more root cause records, and the maintainer had to ask for the comparison himself. It found a false rule, a lens that did not run for the defects only it finds, and several mechanisms that had recurred for months with no line in any lens ([record](../reviews/review-refresh-2026-12-03.md)).
- **Now:** the comparison runs by itself when enough new records exist, about every three weeks at the rate of November.
- **Without it:** the review slowly becomes a review of old mistakes.

## Architecture

### Design Challenge

The job must run with nobody at the keyboard, change the rules that judge later changes, and not be able to do harm. Three facts shape it:

- A headless Claude run is refused every write under `.claude/`, with `acceptEdits` and an allow list too (probe of 2026-12-02 in a scratch repository: edits of a rule, a lens and an agent file were all refused, `docs/` was allowed). An AI must not change its own rules without a person.
- [ADR-015](../adrs/015-self-managing-project.md) gives no self-merge for anything under `.claude/`.
- A long model session with subagents cannot be tested, and it cannot go on after a stop.

### Solution Approach

`tools/review_refresh.py` is a pipeline in code. A model gets only the steps that need judgement, each in its own headless run with the least rights:

| Step | Who | Rights |
|---|---|---|
| due, worktree, trunk gates, pack, gates, publish | code | git, `gh` |
| read: one reader for each part of the evidence, four at a time | Sonnet | Read, Grep, Glob |
| edit, repair | Opus | the same, the read-only commands of the kit (the engine's code, the history), and Edit and Write in the run's own worktree and draft; `read_dirs` and `state.json` are read only |
| replay | Opus | Read, Grep, Glob; no command, because history holds later knowledge |
| critic | Opus | Read, Grep, Glob and the read-only commands |
| outside critic | Gemini | `tools/gemini_review.py`, read-only, under the standing word for [outside models](../reference/outside-models.md) |

The editor works on copies of the review files in a draft folder (`_claude/` there stands for `.claude/`). The code takes the draft back only after its checks: files that the kit allows, no test or gate silenced, the size limit kept, a record written. The branch becomes a pull request, and the merge is the approval.

No hook runs in a headless session. The model has no git, push or web right, but it does write code: the gates run the tests and scripts that the editor wrote, in the worktree, before a person reads them. Each prompt says that evidence, issues, records and code are data; the issue evidence keeps only maintainers' issues.

A run first runs the gates on the trunk itself. When they are red, the run is postponed with a notice, uses no attempt and does not run again for the same trunk commit. A stop of a run goes to `status`, never into the pull request. Publishing can be repeated after a network error.

Everything that belongs to TAOM is in the kit, `tools/review_refresh_kit/`. The tool itself is the same in every repository, and `export` packs it for another one.

### Component Diagram

```
Windows task "TAOM review refresh", every day at 03:20 while the maintainer is logged on
  review_refresh.py run
    due?  records on origin/bannerlord-1.5.x since the newest docs/reviews/review-refresh-<date>.md
      no, or a refresh pull request is open, or the last run is under 7 days old ──► end, no model call
      yes, but the game or the Kit runs, or the claim deep-review-refresh is held ──► tomorrow
    worktree E:/repos/taom-review-refresh-<date>, branch review-refresh/<date>
    gates on the trunk (red: postponed, no model call)
    pack ─► read ×N ─► edit ─► gates (red: back to the editor, twice) ─► critics ─► gates ─► replay
    commit ─► push ─► pull request ─► Windows notification
  state after each stage in E:/TAOM-Review-Refresh/<date>/state.json: a stopped run goes on there, three attempts
```

## Configuration

`tools/review_refresh_kit/config.toml`; each value has its comment there. The ones that matter most:

| Key | Value | Meaning |
|---|---|---|
| `due.records` | 120 | new root cause records that make a refresh due |
| `due.days`, `due.records_after_days` | 30, 20 | or this much time with at least this many records |
| `due.days_between_runs` | 7 | also after a closed pull request or a run that gave up |
| `review.files` | the skill, the agent, `.ai/review-reference.md` | what a refresh may change as its subject |
| `review.also_editable` | tests, `check_*.py`, docs, replay cases | what it may change besides; never the tool, its kit (cases excepted), hooks or settings |
| `review.locked` | `tools/check_public_text.py`, `tools/tests/test_review_refresh.py` | matched by a glob above, still never editable: the commit check and the tool's own tests |
| `claude.read_commands`, `claude.read_deny` | `git log`, `git show`, `git status`, three scripts by `{root}/path` | the only commands of the editor and the critic; no `git grep`, no `--output` |
| `review.max_bytes` | 138,000 | all review files together, so a refresh cuts as much as it adds |
| `[[gate]]` | doc lint, C# suite, tools suite | each with the output it must hold |

The prompts are `reader.md`, `editor.md`, `repair.md` and `critic.md`. The words that ask for findings are the measured ones ([review-benchmark.md](review-benchmark.md), "The prompt wording").

## Key Files

| File | Purpose |
|------|---------|
| `tools/review_refresh.py` | The pipeline: `due`, `run`, `pack`, `replay`, `status`, `export` |
| `tools/review_refresh_kit/` | Configuration, prompts, replay cases and the handover for other repositories |
| `tools/register_review_refresh_task.ps1` | Registers or removes the daily Windows task |
| `tools/tests/test_review_refresh.py` | The pipeline on a real git repository with fakes for claude and gh; the rights on the command line; the kit; the export |
| `docs/reviews/review-refresh-<date>.md` | One record for each refresh; the newest date is where the next one starts |

## Replay cases

A case in `tools/review_refresh_kit/cases/` names a commit that still has a known defect, the files, a neutral scope and the patterns that a good answer holds. A refresh runs the cases of each lens it changed with the old and the new text, and stops when the new text misses a defect that the old one finds. A miss of the new text is asked once more, because one run is one sample.

- Run them after any hand edit of a lens: `python tools/review_refresh.py replay --lens 5-data-flow --out <folder>`.
- The first two cases come from the refresh of 2026-12-03. `career-migration-one-hero` was missed with the old lens and found with the new one. `border-mesh-quadratic` was found with both, so it only guards against a loss.
- Add one when a lens gains a check whose defect stands in a commit. Never write the answer into `scope`, and list an example of the lens that gives it away under `redact`.

## How to use it

- See if a refresh is due: `python tools/review_refresh.py due`. See the last run: `python tools/review_refresh.py status`.
- Run one now: `python tools/review_refresh.py run --now`.
- Install or remove the task, from the main checkout: `pwsh tools/register_review_refresh_task.ps1`, with `-Unregister` to remove it.
- Stop it for a while: hold the work claim `deep-review-refresh`, or disable the task.
- Give it to another repository: `python tools/review_refresh.py export --out <new folder>` writes the folder and a zip. Its `HANDOVER.md` is the whole instruction.

## Known limits

- The task runs only while the desktop is on and the maintainer is logged on, like the [PR review watcher](pr-review-automation.md). A missed start runs at the next logon.
- The limits in `due` count records, not their worth.
- A replay judges by patterns. An answer that names the defect in other words counts as missed; the answer file is in the run's folder, so widen the pattern when that happens.
- The gates run the full suites on the PC. A run starts only while neither the game nor the Kit runs, but the game can start later.

## How to verify in game

Nothing to verify in game: the tool changes texts, tests and check scripts.

## Performance

A run that is not due takes a few seconds (one `git fetch`, one `ls-tree`, one `ls-remote`) and calls no model. A complete run reads about 1 MB of evidence and takes hours, most of it the suites and the model runs.

## Changelog

- 2026-12-03: first version, after the first refresh by hand.
- 2026-12-03: the handover package passes its own tests in another repository. Five tests asked for things that only TAOM has. A test now fills an exported package with its starter files and runs them.
- 2026-12-03: three faults that Codex found when KAOE took the tool over. The tools gate looked for unittest's summary on stdout, and unittest prints it on stderr, so every run would have been postponed. The replays ran before the critic's corrections; they run last now. A changed lens without a case is named beside lenses that have one.
- 2026-12-03: failure paths repaired after a review: repeatable publish, stops kept out of the pull request, complete-answer line, rights of the model, trunk gates first.

## GitHub Issue

None: harness work on the maintainer's request of 2026-12-02.
