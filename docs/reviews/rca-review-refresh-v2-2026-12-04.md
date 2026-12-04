# RCA: deep review v2 of the review refresh, its second review (#1736, 2026-12-04)

**Summary.** The debate of 2026-12-04 rebuilt the review refresh package: escape files as evidence, hidden replay cases, a leak
gate, a second critic pass, a stop on a disputed finding, equal replay runs with decoys and a bootstrap verdict, and three tools
for the review of each change. Gemini built it, and Codex and Grok reviewed it blind (39 findings, all checked and recorded on
[the debate page](debate-deep-review-2026-12-04.md)). The `/deep-review` gate at tier 2 then ran the Data flow and Tooling lenses
on the result. They found 2 HIGH, 12 MEDIUM and 17 LOW findings, each counted once where both lenses reported it. Each one used here was read
in the code; each HIGH and MEDIUM got a test that failed first, and nine lines of the fixes were broken on purpose afterwards: each
break failed its test.
The two HIGHs called for a second wave (Runtime cost, Completeness, Design), and the fixes got an outside re-review by Codex and a
convergence pass. That round found the two HIGH mechanisms again in forms the first fixes missed, plus seven MEDIUM and seven LOW
findings (second table). After its fixes and the convergence fixes, 40 lines of the fixes of all rounds were broken on purpose, one at a time: each break
failed its test.
Nothing was committed before the fixes.

## Findings

| # | Sev | Finding | Category | Found by | Why missed | Preventive action |
|---|---|---|---|---|---|---|
| 1 | HIGH | `review_refresh.py`: a stop that is a verdict (a CRITICAL or HIGH in the second critic pass, a `worse` replay, a disputed finding) was a plain stop, so the next scheduled attempt asked the same models again. A new sample without the HIGH let the change through, and stops never reach the pull request, so the HIGH vanished | A retry that re-rolls a verdict | Lens 5 | The fixes after the blind reviews made the first critics resumable after a repair and left the other verdicts as they were. No test resumed after a stop that is a judgement | A `Verdict` stop spends the attempts, notifies "waits for a person" and leaves a path-free note that the pull request shows after `run --now`; tests resume after each of the three verdicts |
| 2 | HIGH | `review_quote_check.py` read only a bare `QUOTE` line. A made-up quote in a list item, in bold or in backticks, which is the form the skill's own brief shows, was skipped, and the answer passed with exit 0 | A parser that drops what it cannot read | Tooling, Lens 5 | The parser followed the one-line form in its docstring; the tests held only bare lines | The parser reads the list, bold and code forms; any other line that names `QUOTE` with a place is VOID; a quote under 6 characters is VOID |
| 3 | MEDIUM | The new replay verdict refused less than the gate it replaced: the base commit stopped on any case that the old text found and the new one missed, the new rule only on a fall from 3 of 3 to 0 | A gate loosened without a word | Tooling | The verdict was proved against false calls on equal texts in the debate's simulation, not against the stops of the old gate | The old rule is a floor at any number of cases, pinned at 1 and at 4 cases |
| 4 | MEDIUM | A run whose checkout was gone kept the critic findings, the repair flag, the draft flag, the replay verdicts and the reader reports of the old tree | A reset that keeps per-tree state | Lens 5, Tooling | The reset was written for the stage list only | Every per-tree key, the reports and the replay folder go with the checkout |
| 5 | MEDIUM | A repair that `check_change` refused stayed in the tree, and the next attempt ran the gates on it | A resume path that skips the start path's check | Lens 5 | The check ran at the end of each edit round, not at the start of the stage that resumes | The gates stage runs the check first |
| 6 | MEDIUM | The dispute stop needed the exact heading `## Disputed`; `## Disputed findings` passed | An exact match on model text | Lens 5 | The test used the heading of the prompt | Any heading that starts with the word stops the run |
| 7 | MEDIUM | Hidden case names went into the notes, the record and the pull request, and a name such as `career-migration-one-hero` states the defect | A held-out item made public | Lens 5 | The row label was the file stem for both pools | Hidden rows read `hidden-N`; `replay/hidden.txt` in the private run folder maps them |
| 8 | MEDIUM | An escape whose `fixed` commit a person fills in later counted as new again and went back into the pack | An edit counted as an arrival | Lens 5, Tooling | Escapes took the record rule (added or changed); the example file asks for that edit | Escapes count only when added |
| 9 | MEDIUM | One escape file that is not valid TOML (a byte order mark is enough) stopped every scheduled run with exit 2, no file name and no notice, and blocked the resume of a stopped run | A silent stop of an unattended job | Lens 5, Tooling | `due()` parsed outside the run's error handling, and a resume computed it too | The stop names the file and sends a notice; a resume skips `due()` |
| 10 | MEDIUM | The editor was told to write a gate, and the package default `stop` then stopped the run on that gate | A prompt that contradicts the config | Lens 5 | The policy lived in the config and the handover, not in the prompts | The editor and repair prompts carry `{{gate_policy}}` |
| 11 | MEDIUM | `review_route.py` saw only the new path of a moved file: a migration moved into `docs/` routed at tier 3 | Rename detection hides a path | Tooling, Lens 5 | The refresh's own diff already used `--no-renames`; the route's did not | `--no-renames` in the route and in the replay's lens diff |
| 12 | MEDIUM | `review_ledger.py check` accepted an escape whose name has no date, which the refresh never reads | A validator narrower than its reader | Tooling | `check` validated content, the refresh reads names | `check` refuses such a name |
| 13 | MEDIUM | No test read the `routing.toml` that a refresh may edit | A file without a gate | Tooling | The test read only the starter copy, with a hard-coded list | A test loads the routing in use and checks that each checklist has its lens file; the starter list comes from the folder |
| 14 | MEDIUM | `review_ledger.py add -` decoded standard input with the console code page and stored mangled text with exit 0 | Encoding by environment | Tooling | This machine sets `PYTHONIOENCODING`; the package has no such guard | Standard input is read as UTF-8 bytes; a decode error is a usage error |

LOW findings fixed in the same change: a `Replay:` line in list or bold markup, `FINDINGS: 0`, a red gate result lost in a draft
pull request, a typo in `replay --base`, a `--base` that starts with `-`, a `--root` below the top level, the console code page
in all three CLIs, U+2028 and a blank line in the ledger, the dead `ignore_names` parameter, a loose test assertion, and a test
for a leftover checkout of a fixed commit. Not fixed, with the reason: `check` on an empty ledger prints OK (no caller runs it);
the cases come from the main checkout (documented under Known limits).

FOLLOW-UP, no issue: a folder that `worktree remove` cannot delete after a published run, and `--log` opened outside the error
handling, are older than this change and low in impact, because a person sees the folder or the exit code.

## Root cause pattern

Ten of the fourteen have one shape: **the tests held the first form of each input and each path, and the second form went
untested.** A stop was tested once, not on the attempt after it (1, 4, 5, 9). A model's answer was tested in the form of the
prompt, not in the forms a model writes (2, 6, the `Replay:` markup). A file was tested as created, not as edited, moved or saved
with a byte order mark (8, 9, 11, 12). The verdict was tested against the debate's question, not against the gate it replaced (3).

## Why each reviewer missed these

- **Codex and Grok** reviewed the diff blind, as the debate rules ask. They found 39 faults in what each function does once; none
  of the fourteen needs more than one call to show, except 2, 6 and 11, which need an input in a second form.
- **The author** fixed each blind finding with its own test and re-ran the suites. The fixes for the critic resume (Codex F1) were
  scoped to the finding, so the other verdict stops kept the old retry.
- **Lens 5** traced state across attempts, which is its task, and found 1, 4, 5 and 7. **Tooling** ran each CLI with variant
  input on scratch repositories and found 2, 11, 12 and 14.

## Repeats of recorded causes

- Finding 3 repeats "A gate that may only refuse more is proved against the gate it replaces"
  (`lessons/build-tooling-workflow.md`, 2026-11-26). The gate landed with it: the verdict test pins the old rule at 1 and at 4
  cases, so a later change that loosens it fails.
- Finding 5 repeats "A resume path must reuse the start path's availability checks" (`lessons/campaign-mechanics.md`,
  2026-10-14). The gate: `test_a_refused_repair_is_refused_again_before_any_gate_runs`.

## Second round: the second wave, the Codex re-review and the convergence pass

Lens 3 (Runtime cost), Lens 4 (Completeness) and Lens 6 (Design) ran on the files of the two HIGHs. Codex re-reviewed the first
fix batch blind, and one `deep-reviewer` ran the convergence pass on it. Lens 1 is not in scope: no C# and no harness file. Each
row was read in the code, and each HIGH and MEDIUM got a test that failed first.

| # | Sev | Finding | Category | Found by | Why missed | Preventive action |
|---|---|---|---|---|---|---|
| 15 | HIGH | The fix of finding 1 held a verdict only through the attempt counter. After `due.days_between_runs` (7 days) the schedule discarded the waiting run, its checkout and branch, and asked every model again; the new pull request had no verdict note | A retry that re-rolls a verdict (finding 1 again) | Codex, Lens 4, Lens 6, convergence | The fix's test resumed on the next day only, inside the 7 days | `waits` in the run state: every scheduled run ends at once until `run --now`; `status` says so. Test on day 2026-03-09 |
| 16 | HIGH | A made-up quote still passed with exit 0 when bold or code marks broke the look-alike pattern: a bold `QUOTE:` before its place, or the place in backticks | A parser that drops what it cannot read (finding 2 again) | Codex, Lens 4 | The look-alike tests used plain text only | The look-alike pattern runs on the line without bold and code marks |
| 17 | MEDIUM | After a dispute, `run --now` stopped again at once, and nothing told the person to settle the finding in the checkout | A stop with no way out | Lens 4, Lens 6, convergence | The dispute test ended at the stop | The notice names the checkout and the step; a test resumes after a dispute |
| 18 | MEDIUM | The critic answers were kept for the same diff only: a changed prompt or critic model reused the old answer | A cache key narrower than the question | Codex | The cache answered the first review's case, a stop between two critics on one diff | The key is the diff, the prompt and the critics |
| 19 | MEDIUM | The dispute check read only `##` and `###` headings in one case, a deeper heading ended the section, and `- None.` counted as a dispute | An exact match on model text (finding 6 again) | Codex | The tests used the prompt's heading | `disputes()` reads any level and case and ends a section at a heading of its level or higher |
| 20 | MEDIUM | A checkout that is gone left the old `pack` parts: a smaller new pack sent old parts to the readers | A reset that keeps per-tree state (finding 4 again) | Codex | The fix of finding 4 listed state keys and reports, not folders | The `pack` and `replay` folders go with the checkout |
| 21 | MEDIUM | A draft pull request lost the names of the gates that were red when a repair's answer failed | Evidence kept in a local variable across a stop | Codex | The red list lived in one call | The red gates are kept in the state before the repair |
| 22 | MEDIUM | A replay that stopped (a usage limit) asked every case again: with today's two cases, a stop at the last call lost 15 complete answers | A resume that repeats paid work | Lens 3 | The resume of the critic pass was not carried to the replay | The answers stand for the same prompt, checklist, model and case |
| 23 | MEDIUM | Replay prompt paths and checkout names carried the case name, which states the defect (`border-mesh-quadratic`), and a `_fixed` suffix told a decoy run its code was fixed | A held-out item made public (finding 7 again) | Lens 3, Lens 6 | Finding 7 hid the names from the record, not from the model under test | Paths read `case1`, `case2`; `replay/cases.txt` names them |
| 24 | LOW | Notes of a checkout that is gone stayed, one of them false (a draft note on a pull request that was no draft) | A reset that keeps per-tree state | Convergence | As 20 | The notes go, except a verdict's |
| 25 | LOW | `1. Replay: better` and `Replay (4 cases): better` survived the strip of model-written replay claims | A parser of model output | Codex, convergence | As 19 | The pattern takes numbered lines and words before the colon |
| 26 | LOW | A misspelt `gate_policy.untrusted` gave the prompts an empty sentence and stopped only after the paid editor run | A late config check | Lens 6, convergence | The check lived in the gates stage | `gate_policy()` stops at the first prompt |
| 27 | LOW | After `run --now`, the second critic's severe answer was overwritten, while the pull request note still named its file | Evidence overwritten in place | Lens 4 | The verdict note named the live answer file | The severe answers are copied to `verdict<n>_<answer>.md` |
| 28 | LOW | A true quote with its text in backticks was VOID | A parser of model output | Lens 4 | As 16 | The text may stand in backticks; the brief asks for each `QUOTE` on its own line |
| 29 | LOW | The two copies of the text a case keeps out of a checklist (leak gate, replay) differed: one had no guard for an empty `redact` entry | One rule written twice | Lens 6 | The replay copy was added after the gate | `case_needles()` serves both |
| 30 | LOW | The docs missed the verdict hold, the dispute step, the exit codes and the quote forms, and said a stop never reaches the pull request | Docs behind the code | Lens 4, convergence | The docs were written with the first fixes | `review-refresh.md`, `HANDOVER.md`, `tools/README.md` and the starter brief updated |

Applied as design proposals with no defect: Lens 6 proposal 4 (one result path in `review_quote_check.py`). Not applied, with
the reason:

- Lens 3 F2, parallel replay runs: the run time of one replay is not measured, and parallel runs raise the usage-limit risk that
  finding 22 is about.
- Lens 3 F3, the decoy in the same checkout: a small saving against eight model runs per case.
- Lens 6 proposal 5, one `git status -z` parse: base code, and it fails closed (a quoted name stops the run).
- Codex's "a silenced check is a plain stop": the retry asks the editor for a new change, which the same code check judges, so
  no verdict is asked again. Codex's note that `test_the_prompts_hold_only_places_that_the_tool_fills` cannot see a lost
  `gate_policy` fill is true; `test_the_editor_and_the_repair_are_told_the_gate_policy` holds the fill.

The convergence pass also named seven fix lines that no test held (the replay folder delete, the critic digest guard,
`--no-renames` in the lens diff, `added_only` in the pack, the hidden counter before the lens filter, the console reconfigure, the
ledger's `utf-8-sig`). Each has a test now, and the mutation run above breaks each of them.

The Step 4 convergence pass on the second fix batch found no CRITICAL or HIGH, 3 MEDIUM and 9 LOW. Fixed with tests: a kept
replay answer was keyed without the case, so a case whose commit a person corrected between attempts reused the old answers
(the rule of this RCA's own lesson, missed in the same batch); the widened replay-claim strip deleted ordinary record lines
such as `Replay cases are thin: ...`, so it now takes only `verdict`, `result`, `outcome` or `gain` and a parenthesis before
the colon; the read marker fell into a `Disputed` body; `__QUOTE__` passed as no quote; a `worse` verdict lost its rows at
`run --now`; the ledger refused a JSON file with a byte order mark. Docs corrected: `run --now` goes on from the stage that
stopped and has no override for a verdict a person judges false (a follow-up for the maintainer), and the exit codes. Not
fixed: the kept answers are dropped just before a verdict is raised (no producer of a stop between the two was found), and a
red trunk after `run --now` on a run whose checkout is gone deletes the run folder with its verdict notes (rare; keeping it
needs a resumable postponed run that would run the full gates every night).

**Root cause of the second round.** Five of the HIGH and MEDIUM rows (15, 16, 19, 20, 23) are the first round's mechanisms again:
each first fix closed the case its finding showed and its test held that case only. A hold was tested on the next day, not after
the other clock that can end it; a look-alike was tested without markup; a reset was tested on state keys, not on folders. The
first round's lessons stated the rules; the fixes did not test the second form of their own inputs.

## What is codified

- `docs/reviews/lessons/build-tooling-workflow.md`: "A retry is for a step that failed; a verdict waits for a person" and "A
  parser of model output is tested on every form a model writes, and voids a look-alike".
- Machine checks: `SecondReviewTests` in `tools/tests/test_review_refresh.py` (33 tests, for the fixes of both rounds and of
  the convergence passes), the verdict rows in `test_replay_bootstrap_and_small_sample_verdicts`, the edited-escape test in
  `PackTests`, and the route, ledger and quote tests in `tools/tests/test_review_tools.py`.
