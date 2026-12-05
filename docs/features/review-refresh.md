# Review refresh

## Overview

A scheduled job that keeps the lenses of `/deep-review` true to what the project has learned. It reads the escape files (defects found after their change passed review), the root cause records and the lessons since the last refresh, finds the kinds of defect that the lenses miss, has one lens corrected on a branch, replays known defects against the old and the new text, and opens a pull request. The maintainer merges it. Nobody has to ask for it.

Since 2026-12-04 (#1736) the package also carries three small tools for the review of each change: `tools/review_route.py` (routing by rule), `tools/review_ledger.py` (one JSON line per review, escape files, statistics) and `tools/review_quote_check.py` (a refutation quote must stand in the file). The reasons and the numbers: [debate-deep-review-2026-12-04.md](../reviews/debate-deep-review-2026-12-04.md).

## Why This Exists

- **Before:** the lens files were created on 2026-09-18. Most of their later edits changed the process (who reviews, when, at what cost). By 2026-12-02 the project had written 521 more root cause records, and the maintainer had to ask for the comparison himself. It found a false rule, a lens that did not run for the defects only it finds, and several mechanisms that had recurred for months with no line in any lens ([record](../reviews/review-refresh-2026-12-03.md)).
- **Now:** the comparison runs by itself when enough new records or escape files exist, about every three weeks at the rate of November.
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
| critic, once more after a repair | Opus | Read, Grep, Glob and the read-only commands |
| outside critic | Gemini | `tools/gemini_review.py`, read-only, under the standing word for [outside models](../reference/outside-models.md); no answer, or one without its `FINDINGS:` line and the end line `REVIEW COMPLETE`, stops the run. The answer file of an earlier attempt is deleted before each call |

Every Claude run is denied the folder `replay.hidden_dir` (Read, Grep, Glob, Edit, Write), where held-out cases can live outside the repository. A `hidden_dir` that is set but is no folder, or that lies inside the repository, stops the run: the replay would go on with the visible cases only.

A critic report that says `FINDINGS: none` or `FINDINGS: 0` and then lists a finding has a finding. A finding whose severity cannot be read counts as CRITICAL or HIGH, so a person reads it. A stopped run that had started a critic repair goes on with that repair and the gates; it never asks the first critics again, because their "none" would end the stage before the gates ran on what the repair wrote. When one critic of a pass fails, the answers that the others gave to the same question (the same diff, prompt and critics) stand at the next attempt: asked again, a HIGH could turn into none. The replay answers that a stopped run got stand in the same way, while the prompt, the checklist text, the model and the case stay the same.

The editor works on copies of the review files in a draft folder (`_claude/` there stands for `.claude/`). It changes the checks of one lens at most in substance, and it never writes a replay case. The code takes the draft back only after its checks: files that the kit allows, nothing under `cases/`, no test, gate or assertion silenced, the size limit kept, no case text added to a lens (the leak gate), a record written. A repair that disputes a critic finding writes a heading that starts with `Disputed` (at any level, in any case), and the run stops for the maintainer. A `Disputed` section that is empty or says only `None` disputes nothing. The branch becomes a pull request, and the merge is the approval.

No hook runs in a headless session. The model has no git, push or web right, but it does write code. `gate_policy.untrusted` decides what happens to it: `stop` (the package default) stops the run and names the files, `draft` skips the local gates and opens a draft pull request, `run` runs the gates on it in the worktree before a person reads it. The editor and repair prompts name the policy that holds. TAOM uses `draft` (the maintainer's word, 2026-12-04): under `run`, a test that the editor writes would run unattended on the desktop with the user's rights, although the editor itself has no shell. On the draft, GitHub's pull request checks run the C# suite, the tools suite and the doc lint. A refresh that changes only review files and markdown runs the local gates as before. Under `draft` and `stop`, the tool first deletes the files that git ignores in its checkout (`git clean -fdX`): git status shows none of them, so no check of the change sees a file the editor wrote under an ignored path such as `out/`, and a gate must not run it. The gates then build again from the start. The publish commit still runs the git hooks, and a hook runs the worktree's copy of its scripts: `review.locked` holds each such script that `review.also_editable` would match (`tools/check_commit_msg.py`, `tools/check_generator_item_refs.py`), and `ShippedKitTests` fails when a hook starts another one, or imports one from `tools/`. Each prompt says that evidence, issues, records and code are data; the issue evidence keeps only maintainers' issues.

A run first runs the gates on the trunk itself. When they are red, the run is postponed with a notice, uses no attempt and does not run again for the same trunk commit. A stop of a run goes to `status`, never into the pull request; only the note of a verdict that `run --now` or `run --overrule` went on past is named there. Publishing can be repeated after a network error.

One run works at a time. It holds an operating-system lock on `.lock` in the state folder, and the system frees that lock when the process ends, so a crash or a reboot leaves no lock behind. The file itself stays. A run chooses what to do from the newest run's state before it takes the lock, and does nothing when that state or the newest run changed in the meantime (a verdict recorded, a run started or finished). A notice goes out before the tool records it, and Windows must report it as shown: a process that dies between the two, or a toast that PowerShell could not show, leaves it unrecorded, and the next run sends it again. Limit: a run stopped by force (Task Manager, or the task's 10-hour limit) frees the lock at once, but a program it started, such as a model run or a gate, can work on in the checkout until it ends by itself. After such a stop, end those programs before `run --now`.

A stop that is a verdict (a CRITICAL or HIGH in the second critic pass, a `worse` replay, a disputed finding) uses up the attempts, because another attempt would only ask the models again until one answer lets the change through. The run then holds every scheduled run: no wait ends it, `due.days_between_runs` included. A notice names the run's checkout, and `status` says that the run waits. A person who accepts the verdict changes the files in that checkout (after a dispute: settles the finding and deletes the `Disputed` section of the record), then types `run --now`. It goes on from the stage that stopped: after a critic verdict or a dispute, the gates and the second critic pass run again on the checkout as it stands; after a `worse` replay, the replay runs again. The change checks run in each case. A person who judges the verdict false types `run --overrule "<reason>"` instead: after a critic verdict or a `worse` replay, the stage that stopped counts as passed and asks no model again; after a dispute, the finding counts as settled, and the gates and the second critic pass still run. The pull request is a draft, and its body names the verdict and the reason. A later verdict in the same run waits again. An overrule is refused when nothing waits, when the reason is empty, when the wait comes from a version without verdict kinds (`run --now` then goes on), and when the run's checkout is gone (the run would start again, and its verdict with it). It checks this again under the lock, and also refuses when the verdict it read changed (a later verdict with the same text included) or another run took its place in the meantime, so the reason applies only to the verdict its person read. The second critic's severe answers stay in the run folder as `verdict<n>_<answer>.md`, because `run --now` asks again into the same file, and a `worse` verdict carries its replay rows; the pull request names the earlier verdict. Before a gate runs, the checks of the change run again, so a repair that an earlier attempt refused never reaches a gate. A run whose checkout is gone starts again with new readers, a new first critic pass and new replays: the tool deletes its `pack` and `replay` folders and its notes, and keeps only the notes of a verdict and of its overrule. A draft pull request names the gates that were red before a repair, also when that repair's answer failed.

Everything that belongs to TAOM is in the kit, `tools/review_refresh_kit/`. The tool itself is the same in every repository, and `export` packs it for another one.

### Component Diagram

```
Windows task "TAOM review refresh", every day at 03:20 while the maintainer is logged on
  review_refresh.py run
    due?  escape files and records on origin/bannerlord-1.5.x since the newest docs/reviews/review-refresh-<date>.md
      no, or a refresh pull request is open, or the last run is under 7 days old ──► end, no model call
      yes, but the game or the Kit runs, or the claim deep-review-refresh is held ──► tomorrow
    worktree E:/repos/taom-review-refresh-<date>, branch review-refresh/<date>
    gates on the trunk (red: postponed, no model call)
    pack (escapes first) ─► read ×N ─► edit ─► gates (red: back to the editor, twice) ─► critics ─► repair
      ─► gates ─► critics once more ─► replay (3 runs per text and case, decoys, a verdict for each changed lens)
    commit ─► push ─► pull request ─► Windows notification
  state after each stage in E:/TAOM-Review-Refresh/<date>/state.json: a stopped run goes on there, three attempts;
  a verdict (second critic CRITICAL or HIGH, replay worse, a dispute) holds every scheduled run until run --now
  or run --overrule REASON
```

## Configuration

`tools/review_refresh_kit/config.toml`; each value has its comment there. The ones that matter most:

| Key | Value | Meaning |
|---|---|---|
| `due.escapes`, `evidence.escapes` | 3, `docs/reviews/escapes/*.toml` | escape files added since the last read commit (a later edit, such as the `fixed` commit, does not count again) that make a refresh due; one CRITICAL escape that reached a user, or `due.days` with one escape, does too. When the due check reads an escape that is not valid TOML, it stops with the file's name and a notice; a stopped run that goes on skips the due check |
| `due.records` | 120 | new root cause records that make a refresh due |
| `due.days`, `due.records_after_days` | 30, 20 | or this much time with at least this many records |
| `due.days_between_runs` | 7 | also after a closed pull request or a run that gave up |
| `review.files` | the skill, the agent, `.ai/review-reference.md` | what a refresh may change as its subject |
| `review.also_editable` | tests, `check_*.py`, docs | what it may change besides; never the tool, its kit, its replay cases, hooks or settings |
| `review.silenced` | removed tests and asserts, skips, exemptions | a changed line outside the review files that matches stops the run |
| `replay.runs`, `replay.hidden_dir` | 3, empty | runs per text and case; an optional folder of held-out cases, which must exist outside the repository. Their rows read `hidden-1`, `hidden-2` in the record and the pull request, whatever `--lens` selects; `replay/hidden.txt` in the run folder gives the names |
| `gate_policy.untrusted` | `draft` | what happens to code the editor wrote: `stop`, `draft` or `run`; any other value stops the run before the first model call |
| `review.locked` | `tools/check_public_text.py`, `tools/tests/test_review_refresh.py`, `tools/tests/test_review_tools.py`, `tools/check_commit_msg.py`, `tools/check_generator_item_refs.py` | matched by a glob above, still never editable: the commit check, the tools' own tests, and the scripts that a git hook runs from the worktree |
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
| `tools/review_route.py` | The tier, the lenses and the whole-change reviewer of a change, from `routing.toml` |
| `tools/review_ledger.py` | `add`, `check` and `stats` for the review ledger (`docs/reviews/ledger/<yyyy-mm>.jsonl`) and the escape files; `check` refuses an escape whose name holds no date, which the refresh would never read |
| `tools/review_quote_check.py` | Checks each `QUOTE <path>:<line> \| <text>` line of a verifier against the file, also in a list item, in bold or in backticks, with the text in backticks too; a failed quote, a quote under 6 characters, or another line that names `QUOTE` with a place voids the refutation, also when bold or code marks wrap its parts |
| `tools/tests/test_review_tools.py` | The tests of those three tools, on real temporary git repositories |
| `docs/reviews/review-refresh-<date>.md` | One record for each refresh; the newest date is where the next one starts |

## Replay cases

A case in `tools/review_refresh_kit/cases/` names a commit that still has a known defect, the files, a neutral scope, the patterns that a good answer holds, and optionally `fixed` (the commit that fixed it), `region`, `samples` and `not_samples`. A person writes each case; a refresh may not change them.

A refresh runs the cases of each lens it changed `replay.runs` times with the old text and as often with the new one. The old text is the one at the trunk commit that the run read, so a trunk that moves while a stopped run waits changes nothing. A deleted or renamed lens counts as changed. A run counts as found only when one `FINDING <n>:` block of the answer matches every pattern and names a file of the case. A line that ends with `?` counts for nothing: a guess put as a question is no finding. On `fixed`, each text runs once more as a decoy, where a hit is a false finding. The prompts, answer files and checkouts of the replay carry only `case1`, `case2` and so on, in the order of the cases, so that no model reads a case's name; `replay/cases.txt` in the run folder gives the names. The script then writes the verdict of each changed lens into the record and the commit body:

- A case that the old text found at least once and the new text never finds: `worse`, at any number of cases. That was the rule before #1736, and the verdict never refuses less than it did.
- 4 or more cases: a bootstrap over the cases (2,000 resamples, seed 1736) gives `better`, `worse` or `inconclusive`, with 10 points as the smallest change that counts.
- 1 to 3 cases otherwise: `too few cases`. No case: `unproved`.
- A new lens has no old text: its rows show `-` for the old runs, and its verdict is `no old text`.
- 2 or more decoy hits more with the new text than with the old one: `worse`. A `worse` verdict stops the run for a person.

The script writes its parts of the record last, after every repair: the replay section and the one line `Read up to trunk commit: <sha>` where the next refresh starts. It deletes any `Replay:` line, also in a list item or in bold, and any other such marker that a model wrote.

Before #1736 the old text had one run and the new one two, which called equal texts better in 37.5 % of cases at a find chance of 0.5 (`sim.py` of the debate). The bootstrap holds false calls at about 5 to 7 % from 4 cases.

- Run them after any hand edit of a lens: `python tools/review_refresh.py replay --lens 5-data-flow --out <folder>`.
- The first two cases come from the refresh of 2026-12-03. `career-migration-one-hero` was missed with the old lens and found with the new one. `border-mesh-quadratic` was found with both, so it only guards against a loss.
- Add one when a lens gains a check whose defect stands in a commit. Never write the answer into `scope`, and list an example of the lens that gives it away under `redact`. `ShippedKitTests` checks that each `samples` entry counts as found and each `not_samples` entry does not, with the judge that the replay uses.

## How to use it

- See if a refresh is due: `python tools/review_refresh.py due` (exit 0 due, 1 not due, 2 the configuration, the machine or an escape file cannot be used). See the last run: `python tools/review_refresh.py status`.
- Run one now: `python tools/review_refresh.py run --now`. `run` exits 0 when it is done, has nothing to do, is postponed or waits for a person; 1 when a run stopped, also on a configuration value that only the run reads (`gate_policy.untrusted`); 2 when the configuration, the machine or an escape file cannot be used before a run starts, and when `--overrule` cannot apply: an empty reason, nothing waits, a wait from before this version, or a checkout that is gone.
- Go on with a run that waits for a person: change the files in the checkout that the notice names if you accept the verdict, then `run --now`. If you judge the verdict false: `python tools/review_refresh.py run --overrule "<reason>"`.
- Install or remove the task, from the main checkout: `pwsh tools/register_review_refresh_task.ps1`, with `-Unregister` to remove it.
- Stop it for a while: hold the work claim `deep-review-refresh`, or disable the task.
- Give it to another repository: `python tools/review_refresh.py export --out <new folder>` writes the folder and a zip. Its `HANDOVER.md` is the whole instruction.

## Known limits

- The task runs only while the desktop is on and the maintainer is logged on, like the [PR review watcher](pr-review-automation.md). A missed start runs at the next logon.
- The limits in `due` count records and escape files, not their worth. TAOM has no escape file yet, and no TAOM tool writes one: a person writes it from `handover/escape.example.toml`. Until the first one is committed, only the record rules make a refresh due.
- Each lens has one case today, so a replay verdict is `too few cases` unless the new text never finds a case that the old text found. With one case for a lens, the decoy rule (2 hits more) cannot fire; the decoy rows stay in the record for a person. The bootstrap needs 4 cases for a lens.
- The cases come from the kit in the main checkout, which the scheduled task fetches but never pulls: a case merged on the trunk is replayed after the next pull.
- A replay judges by patterns. An answer that names the defect in other words counts as missed; the answer file is in the run's folder, so widen the pattern when that happens.
- TAOM's own `/deep-review` does not call `review_route.py`, `review_ledger.py` or `review_quote_check.py` yet. They ship in the package; adopting them in TAOM's skill is a separate change.
- An outside critic is its own program: the deny rules for `replay.hidden_dir` reach only Claude runs.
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
- 2026-12-04 (#1736): deep review v2 from the debate of the same day. Escape files as the first evidence, cases that only a person writes, hidden cases, a leak gate, `gate_policy.untrusted`, a second critic pass, a stop on a disputed finding, replays with equal runs, a per-block judge, decoys and a bootstrap verdict; three new tools for the review of each change, and the texts of the package rewritten with stable check ids.
- 2026-12-04 (#1736): fixes after blind reviews by Codex and Grok. A resumed critic stage runs the gates on its repair; the replay compares with the commit the run read; an outside answer must be complete and new; a report that says none and lists a finding has one; a missing hidden folder stops the run; a new lens gets `no old text` in place of old runs that never happened; the script writes the read marker after every repair; changed lenses come from the git diff, deletions included; file names with characters that git quotes stay whole; the ledger keeps a correction in its month; a question is no finding for the replay judge; a leftover replay checkout is never judged; the replay hides a sample line that a person left in a checklist, as it hides the `redact` strings.
- 2026-12-04 (#1736): fixes after `/deep-review` (Data flow and Tooling lenses). A stop that is a verdict waits for a person; the answers of a critic pass that stopped halfway stand; a checkout that is gone starts every model step again; a refused repair is refused before a gate runs; a replay verdict never refuses less than the rule it replaced; hidden cases show as numbers; an edited escape does not count again, and a broken one stops the run with its name; the prompts name the gate policy; the quote check reads list and code forms and voids what it cannot read; routing sees both paths of a move; the ledger reads standard input as UTF-8 and refuses an escape name without a date.
- 2026-12-04 (#1736): the two decisions the issue left to the maintainer. TAOM's `gate_policy.untrusted` is `draft`, and `run --overrule REASON` goes on past a verdict that a person judges false, as a draft pull request.
- 2026-12-04 (#1736): fixes after the second wave of `/deep-review` (Runtime cost, Completeness, Design), a re-review by Codex and a convergence pass. A verdict holds every scheduled run until `run --now`, and a person settles a dispute in the run's checkout; a critic answer stands only for the same diff, prompt and critics, and a replay answer for the same prompt, checklist, model and case; a checkout that is gone takes its pack, its replay folder and its notes, except a verdict's; replay prompts and paths carry case numbers, never case names; a draft names the gates that were red before a repair whose answer failed; a misspelt gate policy stops before any model call; a dispute heading counts at any level and case; a numbered replay claim is stripped; the quote check voids look-alikes in bold or code marks and reads a quoted text in code marks. The convergence pass then narrowed the strip of replay claims so that ordinary lines of the record stay, and a `worse` verdict carries its replay rows.
- 2026-12-04 (#1752): five older defects that the blind reviews of #1736 found. The notice for a run that gave up is written under its own short lock and never in a dry run, so a state read before the lock no longer overwrites a run's progress, and a dry run that cannot tell if a refresh is due sends no notice either; the critic's diff keeps git's line ends (text mode made a CRLF line CR CR LF); a main checkout path with a space or an apostrophe is quoted in each read command and its allow rule, unless the template quotes it already, and every `{root}` in a word is filled; two tests that could not fail now fail when the old draft is adopted or a failed removal of a checkout stops the run.
- 2026-12-04 (#1753): five timing races between two processes of the tool. The lock is an operating-system file lock that ends with its process; before, a run deleted a lock file older than 12 hours and made a new one, so two runs could both judge it stale, and after a reboot every run waited 12 hours. Under the lock a run checks that the newest run and its state are as it read them, so a verdict recorded in the meantime still waits for a person, and a run started in the meantime is not buried by a second run of the day. An overrule goes on only with the verdict and the checkout that its person saw; a later verdict with the same text counts as another verdict. A notice goes out before the tool records it, and a toast that Windows did not show is not recorded, so the next run sends it again.

## GitHub Issue

None for the first version: harness work on the maintainer's request of 2026-12-02. Deep review v2: [#1736](https://github.com/haterade22/TAOM/issues/1736).
