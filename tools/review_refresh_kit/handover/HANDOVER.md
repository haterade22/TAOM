# Handover: make your AI review learn from your bugs, and keep it learning on a schedule

For: an AI coding agent (Claude Code or similar) that works in another repository, and the person who owns that
repository. It comes from the TAOM project, a large C# game mod. TAOM did this by hand on 2026-12-02 and then automated
it. Everything you need is in this folder. Nothing here needs TAOM's code.

## 1. What you get

An AI review works from checklists. Somebody writes them once; then the project finds new bugs, writes them down, and the
checklists stay as they were. This package closes that gap:

1. A **refresh**: read every new escape file, root cause record and lesson since the last time (plus ledger statistics),
   find the kinds of defect that the checklists miss, update at most one checklist's checks (plus routing, gates and name
   fixes), and test the change with repeated replays.
2. An **automation** of that refresh: a script that checks once a day if enough new escapes exist (or one CRITICAL escape
   that reached a user, or the configured fallback). When due, it runs the whole refresh without a prompt and opens a pull
   request (or stops for a person when the editor writes code, depending on `gate_policy.untrusted`). A person merges it.
   On all other days it ends in seconds and calls no model.

What TAOM's first refresh found in 521 records of eleven weeks, so that you know what to look for at home:

- **The right checklist existed and did not run.** Frame-time defects that were rated severe had come from the performance
  checklist alone, and the rule that picks checklists started it only after another one had found something severe.
- **The checklists checked what machines check.** Pages of text asked the reviewer to prove that a method exists. The
  compiler and three tests do that. The defects that passed were about what the method does, when it runs and what arrives.
- **One rule was false.** It demanded a registration in a file that new code no longer uses, so it produced a severe false
  finding for each correct change.
- **The performance text aimed at the wrong cost.** It listed small allocations. Measurements of the same week showed that
  garbage collection took 0.12 % of the time; users met single long frames, a search that grows exponentially, slow loads
  and memory that stayed.
- **The same mechanisms came back for months with no line in any checklist:** what an old save holds; a patch that skips
  more than it means to; a guard on one caller of three; a test double that is kinder than the real library; a checker that
  reads the list of the thing it checks.

## 2. What is in this folder

| Path | What it is | What you do with it |
|---|---|---|
| `HANDOVER.md` | this file | read it whole, then follow section 4 or 5 |
| `tools/review_refresh.py` | the refresh pipeline; one file, Python standard library | copy unchanged |
| `tools/review_route.py` | reads `routing.toml` and prints the tier, checklists and whole-change setting | copy unchanged |
| `tools/review_ledger.py` | appends review lines to `docs/reviews/ledger/<yyyy-mm>.jsonl` and computes `stats` | copy unchanged |
| `tools/review_quote_check.py` | verifies every `QUOTE` line from a verifier against the checkout | copy unchanged |
| `tools/review_refresh_kit/config.toml` | an example configuration, every value explained | fill in for your repository |
| `tools/review_refresh_kit/reader.md`, `editor.md`, `repair.md`, `critic.md` | the prompts of the four model steps | copy; change words that do not fit your project |
| `tools/review_refresh_kit/cases/example.toml` | the form of a replay case | replace with your own cases (section 4, step 7) |
| `docs/reviews/escapes/example.toml` | the form of an escape file | keep as a template; commit one file per escape |
| `tools/register_review_refresh_task.ps1` | registers the daily task on Windows | copy unchanged; on Linux or macOS use section 5, step 6 |
| `tools/tests/test_review_refresh.py` | the tests of the pipeline and of your kit | copy unchanged and run |
| `tools/tests/test_review_tools.py` | the tests of routing, ledger and quote check | copy unchanged and run |
| `starter/` | a small review: `skill.md` (goes to `.claude/skills/deep-review/SKILL.md`), `starter/routing.toml` (`.claude/skills/deep-review/routing.toml`), `agent.md` (`.claude/agents/deep-reviewer.md`) and five checklists in `starter/checklists/` (`.claude/skills/deep-review/lenses/`) | only when your repository has no AI review yet |

## 3. Words used here

- **Review skill**: the file that tells the agent how to run a review (scope, gates, routing, reviewers, verifier, fix, ledger, escapes).
- **Routing**: the rules in `routing.toml`, run by `tools/review_route.py`, that choose the risk tier, the checklists and
  whether a whole-change reviewer runs for a change.
- **Checklist** (TAOM calls it a lens): one file with one question to ask of a change: what does it do to data, what does the
  library really do, what does it cost at run time, is this script safe.
- **Check id**: a stable bold identifier at the start of each numbered check (such as `DF-4`), or `whole` for the whole-change
  reviewer. It never changes when wording changes, and a removed id is never reused.
- **Ledger**: the append-only monthly file `docs/reviews/ledger/<yyyy-mm>.jsonl`, written by `tools/review_ledger.py add`, with
  one JSON line per review (tier, checklists, baseline failures, reviewers and findings with verdicts).
- **Escape**: a defect found after its change passed review, recorded by a person in `docs/reviews/escapes/<yyyy-mm-dd>-<slug>.toml`
  with its commits, files, severity, mechanism, `reached_user`, `review` id, `exposed`, `should_have` and `gate_possible`.
- **Verifier**: a fresh read-only reviewer (another model family when configured) that receives every CRITICAL, HIGH and MEDIUM
  finding in batches of at most eight and answers `CONFIRMED`, `REFUTED` (with `QUOTE` lines checked by `tools/review_quote_check.py`)
  or `UNVERIFIED`.
- **Record**: a root cause record of one review or one bug: what was wrong, how severe, who found it, why it was missed.
- **Lesson**: a short entry for later: the rule, why it was missed, how to prevent it, the source.
- **Gate**: a test or a script that fails by itself when a rule is broken.
- **Replay case**: a commit that still holds a known defect, written by a person to test whether a checklist finds it.
- **Hidden case**: a replay case kept in a folder outside the repository (`replay.hidden_dir`) that every model run is denied
  from reading or writing, so the editor cannot tune a checklist to it.
- **Decoy**: the fix commit (`fixed`) of a replay case, where the defect is gone. Both texts run once on it to catch checklists
  that report the fixed code as still broken.

## 4. The first refresh, by hand, in one session

Do this once yourself, with the owner near, before you automate. It took TAOM one evening.

**Step 1. Take stock.** Read the review skill, `routing.toml`, each checklist, the reviewer agent and the rules they load. Write
down for each checklist: when does it run, who reads it, which of its lines does a gate hold already. Look at the edit history:
many edits of the process do not mean that the content moved. *Done when `review_route.py` names the right checklists for each change type.*

**Step 2. Check every fact in them.** Each file, type, test, flag and command that a checklist names must exist. Each "this
must be registered in X" must still be true. `python tools/review_refresh.py pack --out <folder>` writes `names.md` with the
names that no file holds. *Done when each wrong name is corrected or cut.*

**Step 3. Collect the evidence.** The same command puts the new escape files first, then cuts the records and lessons into parts
that one reader can hold: the severe rows, the sections "why was this missed", the recent lessons. Add ledger statistics and what
your files do not hold: the last performance measurements, crash reports, user reports. No escapes or records yet? Section 6.

**Step 4. Let readers find classes.** Start one reader for each part, four at a time, with `reader.md` as the brief. A cheaper
model is good enough here. The brief asks for classes by mechanism, distinct incident counts (count each incident once), the
escapes and their `should_have` ids, the cover of today with a quote, and the cheapest home. Then open ten of the lines they
cite yourself. One false citation means: check that report row by row.

**Step 5. Give each class one home, in this order.**
1. A gate, when a machine can decide it. Write it, break the code on purpose, see it fail, and cut the text it replaces.
2. `routing.toml` (the rule that picks the checklists), when the text is good and did not run.
3. One check in the one checklist that runs for such a change: what to open, what to compare, what is a finding, with a new
   stable check id. Change the checks of at most one checklist in substance in one refresh, and keep example strings from any
   replay case out of the checklist.
4. Nothing, when something that runs holds it already.

**Step 6. Cut as much as you add.** Every line is read again in every review. TAOM's three main checklists became a quarter
shorter and hold more. Never cut text only because no record ever used it: a checklist that did not run has no records. For
each deleted check, write `replaced-by: <gate or check id>` or a person's word in the record. Set `review.max_bytes` in the
configuration to about what you have after this step.

**Step 7. Prove it with replays.** A person writes the replay cases (never the editor), from defects that a review read and
missed and that stand in a commit. Put them in `tools/review_refresh_kit/cases/` and, when you want held-out checks, in a
hidden folder outside the repository (`replay.hidden_dir`). Each case names the defect commit, the files, a neutral scope that
never hints at the defect, `expect` patterns, `samples`, `not_samples` (wrong answers that must not count), optional `region`
and `redact`, and `fixed` (the fix commit used as a decoy). Run the old and the new text the same number of times
(`replay.runs`, default 3), plus once each on `fixed` when set. A run counts as found only when one finding block names a file
of the case and matches every `expect` pattern. With 4 or more cases for a changed checklist, a case-level bootstrap (2,000
resamples, 95 % interval, 10-point threshold) gives one of three verdicts: `better`, `worse` (stops the run) or `inconclusive`.
At any number of cases, a case that the old text found at least once and the new text never finds is `worse`. Otherwise
1 to 3 cases give `too few cases`, and none gives `unproved`. A new text whose decoy hits exceed the old text's by 2 or more is also `worse`. The old text is the one at the
trunk commit that the run read. A new checklist has no old text: its old runs show `-`, and its verdict is `no old text`.
Hidden cases show as `hidden-1`, `hidden-2` in the record and the pull request, because a case name tells its defect; the
numbers do not depend on `--lens`. The replay prompts, answer files and checkouts carry only `case1`, `case2` and so on, so
that no model reads a case's name; `replay/cases.txt` in the run folder names them.

**Step 8. Review the change like code.** Another reviewer reads the diff and changed checklist first, forms its own view, and
only then reads the record's reasons: false statements, lost checks, steps that cannot run, loosened gates. If a repair round
changes anything, the critic reads the final diff once more. Then run your normal gates and commit.

**Step 9. Write the record** `review-refresh-<date>.md` with the headings of `editor.md`, step 7. Do not claim a replay gain in
the summary: the script appends `## Replay (written by the script)` and adds the verdict line to the commit summary. The
record's date is where the next refresh starts.

## 5. Install the automation

1. Copy the files of section 2 to the same paths. If you use `starter/`, copy `starter/skill.md` to
   `.claude/skills/deep-review/SKILL.md`, `starter/routing.toml` to `.claude/skills/deep-review/routing.toml`, `starter/agent.md`
   to `.claude/agents/deep-reviewer.md`, and `starter/checklists/*.md` to `.claude/skills/deep-review/lenses/`. Create
   `docs/reviews/ledger/` and `docs/reviews/escapes/` (keeping `docs/reviews/escapes/example.toml`). You need Python 3.11 or
   later, `git`, the GitHub CLI `gh` (logged in) and Claude Code (`claude`, logged in) on the machine that will run the task.
2. Fill in `config.toml`. Each value has its comment. The keys that decide the run:
   - `evidence.escapes` (for example `["docs/reviews/escapes/*.toml"]`) and `due.escapes` (how many new escapes make a refresh
     due; one CRITICAL escape with `reached_user = true`, or `due.days` with at least one escape, also makes it due; `due.records`
     is an optional fallback);
   - `evidence.records`, `evidence.severe_row` and `evidence.why_sections` when you also keep root cause records, and an optional
     `[[evidence.command]]` running `python {root}/tools/review_ledger.py stats`;
   - `review.files` (every file of your review, including `.claude/skills/deep-review/routing.toml`, and nothing else),
     `review.also_editable` (never list `cases/`; the script blocks changes under `cases/` in all cases), and `review.silenced`
     (which also catches removed assertions);
   - `replay.runs` (equal runs per case for old and new text, default 3) and `replay.hidden_dir` (optional folder outside the
     repository for hidden cases; a value that names no folder, or a folder inside the repository, stops the run);
   - `gate_policy.untrusted` (`"stop"`, `"draft"` or `"run"`; default `"stop"`; any other value stops the run before the first
     model call), and `[[gate]]` commands with `must_hold` patterns,
     because a test runner that finds no tests exits 0 too.
3. Write your replay cases by hand (section 4, step 7) and delete `tools/review_refresh_kit/cases/example.toml`.
4. Prove the parts one by one:
   - `python -m unittest tools.tests.test_review_refresh tools.tests.test_review_tools` passes. Before steps 2 and 3 are done,
     `ShippedKitTests` is red for the review files and the example case that you have not filled in yet;
   - `python tools/review_route.py --base <base>` prints the expected tier and checklists from `routing.toml`;
   - `review.locked` names the commit-check script, this package's test files and every script that a git hook runs from the
     worktree (the publish commit runs the hooks, also under `draft`), and `commit.checks` runs from the main checkout;
   - `python tools/review_refresh.py due` reports both escape and record counts you believe;
   - `python tools/review_refresh.py pack --out <folder>`: open a part and see new escapes first, then severe rows and lessons;
   - `python tools/review_refresh.py replay --out <folder>`: every case runs `replay.runs` times with the checklists of today
     (plus its decoy when `fixed` is set), and each case is found at least once. `--base <commit>` also runs the checklists of
     that commit, but only for the cases whose checklist differs there.
5. Commit all of it to your trunk, then run the first one with a person near: `python tools/review_refresh.py run --now`. Read
   its folder in `state_dir` while it runs. It ends with a pull request (or stops for a person if code changed and `gate_policy.untrusted = "stop"`). Read that pull request closely: it shows how good your prompts are.
6. Register the daily task, from the main checkout and not from a linked worktree:
   - Windows: `pwsh tools/register_review_refresh_task.ps1 -At 03:20`
   - Linux or macOS, with `crontab -e`:
     `20 3 * * * cd /path/to/repo && python3 tools/review_refresh.py run --log "$HOME/.review-refresh.log"`. Cron has a short
     PATH: name the folders of `gh` and `claude` in it.
7. Tell the person what comes to them: a notification and a pull request some times a year, and nothing else. `status` shows the
   last run. A closed pull request is an answer too: only an open one blocks a new run, and the tool waits `days_between_runs`
   days before it tries again.

What one run does, so that you can follow it:

```
due? ─ no ─► end (no model call)
  │ yes (new escapes, a critical user escape, or days + escape), and the machine is free
worktree  a new branch from the trunk on the remote
trunk     your gates on that trunk, before any model call; red: postponed once for each trunk commit, no attempt used
pack      new escapes first, then records + lessons since the last refresh, in parts; names.md; extra commands (ledger stats)
read      N readers in parallel, read only, hidden cases denied ─► one report each
edit      one editor: at most one checklist's checks in substance, plus routing, gates and name fixes; checklists in a draft folder
          code checks: only allowed files (never cases/), no test or assertion silenced, size limit, leak gate, record written
gates     if code changed, gate_policy.untrusted decides: stop (default), draft (skip local gates, open draft PR), or run;
          under stop and draft the files git ignores in the worktree are deleted before a gate runs (no check sees them);
          when run, red output goes back to the editor, two times at most
critic    independent reviewer (and any configured outside critic; an outside answer without FINDINGS: and REVIEW COMPLETE
          stops the run); findings go back once (a disputed finding stops the run), gates run again, then critic reads the
          final diff once more; a CRITICAL or HIGH there stops the run; a resumed run goes on after the repair;
          a verdict stop (second-pass CRITICAL or HIGH, a dispute, a worse replay) holds every scheduled run until run --now
          or run --overrule REASON
replay    visible + hidden cases, replay.runs tries each for old and new, plus decoys on fixed commits;
          bootstrap (4+ cases) gives better, worse or inconclusive; worse stops the run; script writes replay section and verdict
publish   commit, push, pull request (--draft when code changed under untrusted = "draft", or after an overrule),
          notification; the worktree goes
```

It writes its state after each stage. A run that stops goes on from that stage the next day, three times at most, then it
notifies and stays quiet. The answers of a critic pass or a replay that stopped stand at the next attempt while the question
is the same (the diff, the prompt, the checklist text, the model and the case). A run whose checkout is gone starts every model step
again and deletes its pack and replay folders.

A verdict stop (a CRITICAL or HIGH in the second critic pass, a dispute, a `worse` replay) holds every scheduled run, also
after `days_between_runs`, until a person acts. The notice names the run's checkout, and `status` says that the run waits. If
the person accepts the verdict, they change the files in that checkout (after a dispute: settle the finding and delete the
`Disputed` section of the record). Then `python tools/review_refresh.py run --now` goes on from the stage that stopped: after a
critic verdict or a dispute, the gates and the second critic pass run again on the checkout as it stands; after a `worse`
replay, the replay runs again. If the person judges the verdict false, `run --overrule "<reason>"` goes on past it: a critic
verdict or a `worse` replay counts as passed and asks no model again (a dispute counts as settled, and the gates and the
second critic pass still run), the pull request is a draft, and its body names the verdict and the reason. A later verdict waits again. The second critic's severe answers stay in the run folder as `verdict<n>_<answer>.md`, and a `worse`
verdict carries its replay rows.

Exit codes: `due` 0 due, 1 not due, 2 the configuration, the machine or an escape file cannot be used; `run` 0 done, nothing
to do, postponed or waiting for a person, 1 a run stopped (also on a value that only the run reads, `gate_policy.untrusted`), 2
the configuration, the machine or an escape file cannot be used before a run starts, or `--overrule` cannot apply (an empty
reason, nothing waits, a wait from before this version, or a checkout that is gone).

## 6. When you have no records yet

The refresh lives from what the project wrote down. Start now, and use your history for the first time:

1. **Ledger.** After every review, run `python tools/review_ledger.py add` to append one line to
   `docs/reviews/ledger/<yyyy-mm>.jsonl`.
2. **Escapes.** Whenever a defect is found after its change passed review, commit
   `docs/reviews/escapes/<yyyy-mm-dd>-<slug>.toml` (copy `docs/reviews/escapes/example.toml`). The date in the name is how
   the refresh counts it, and `review_ledger.py check` refuses a name without one. Escape files replace prose
   "Why each checklist missed this" sections as the main input to the refresh.
3. **Lessons.** One file for each area, an entry for each rule: `### <the rule as an order>`, why it was missed, how to prevent
   it, the source with its date.
4. **For the first refresh** let a reader go through the commits whose subject says `fix`, the closed bug issues and the review
   comments of the last half year, and draft initial escape files (which a person checks and commits) or records marked "written
   later, from the commit".
5. Take the review from `starter/` (including `routing.toml`) and change the rules and examples to your own as soon as you have
   them.

## 7. What we learned, with the numbers

- **Open words find more.** The sentence "a wrong finding counts against you, an empty list is a valid answer" lowered one model
  from 3 to 4 verified findings for each run to 0.1. Ask for every problem that a quoted line supports, small ones included, each
  with an honest severity, and verify the findings afterwards.
- **A first look is blind.** A reviewer that gets your theory returns it confirmed. Give files, the purpose of the change and open
  questions.
- **Verify findings and check every refutation quote.** A fresh verifier checks every CRITICAL, HIGH and MEDIUM finding in batches
  of at most eight. A refutation must quote every route the finding names (one guarded caller does not clear another route), and
  `tools/review_quote_check.py` checks each quote word for word in its file before any finding is dropped.
- **Gates first.** Run all tests before the reviewers. A filter on the tests you think of is not enough: checks that count things
  carry other names. A gate already red on `<base>` is recorded as a baseline failure so it does not stall the review; a gate this
  change turns red is fixed first.
- **Measure a second reviewer's joined gain before you choose it.** On one change (16 verified problems, 5 runs per model), a
  second Claude run added 1.70 verified problems over one Claude run (5.00 to 6.70), adding a Codex run added 3.24 (to 8.24), and
  two Codex runs added 3.10 over one Claude run (to 8.10). The gain came from the second reviewer's strength on that change, not
  from a different model family alone. Measure the joined gain on your own changes before setting `whole_change.model`.
- **Replays need equal runs and a case bootstrap.** Giving the old text one try and the new text two tries called equal texts
  better in 37.5 % of cases at a find chance of 0.5, and in 94 % of refreshes with 6 cases. Running both texts the same number of
  times (`replay.runs`, default 3) and judging 4 or more cases with a case-level bootstrap (95 % interval, 10-point threshold)
  holds false calls on equal texts to about 5 to 7 % (6 % better and 7 % worse at 4 cases; 5 % and 5 % at 8 cases).
- **Nothing in the process may loosen a gate to get green.** Not the editor, not the repair round. The code checks it, including
  removed assertions.
- **Text that names things rots.** The daily answer is `names.md`; the weekly one is the size limit.

## 8. Rights and safety: read before you change the tool

- **The model never holds git, push or web rights, and no hook runs in its session** (`--settings` with `disableAllHooks`).
  Readers get Read, Grep and Glob. Critics and the editor also get the read-only commands you list in `claude.read_commands`;
  replays get none, because history holds later knowledge. Only the editor gets Edit and Write, in its own worktree and draft
  folder. The folders in `claude.read_dirs` and the run's `state.json` are denied to it for Edit and Write.
- **Commands.** Name a script by `{root}/path`, the main checkout: a script in the worktree is code that the editor can change
  and then run. List no `git grep` (`-O` starts a program). `claude.read_deny` blocks `--output`, which writes a file. Keep
  both lines out of the editor's reach: the tests hold them.
- **Untrusted code (`gate_policy.untrusted`, default `stop`).** Tests and check scripts that the editor writes are untrusted
  code: running local gates executes them in the worktree with the user's logins before a person reads them. `stop` is therefore
  the default: whenever the editor changes any code file (anything other than review files, `*.md`, the record and `cases/`),
  the run stops and names those files for a person to inspect. Set `"draft"` to skip local gates on model-written code and open
  a draft pull request so CI runs them in isolation, or `"run"` to run local gates as before. The editor and repair prompts
  name the policy (`{{gate_policy}}`), so a model does not write a gate that the policy then stops. Read the diff before the merge, and
  never merge on a green pull request alone.
- **Hidden cases and their deny rules.** The refresh cannot write `cases/` (`check_change` stops any change there regardless of
  `also_editable`). Store held-out cases in a folder outside the repository named by `replay.hidden_dir`. Every Claude run
  (reader, editor, repair, critic and replay) receives deny rules for that folder (`Read`, `Grep`, `Glob`, `Edit`, `Write`). An
  outside critic (`[[critic]]`) is another program that these rules do not reach: run it in a sandbox that cannot read that
  folder. A leak gate stops the run when a change adds to a checklist any case's `redact` string or a `samples` line longer than
  20 characters, from either pool. Text that a person wrote there before may stay: the replay removes the `redact` strings and those sample lines.
- **Quote check.** In per-change reviews, `tools/review_quote_check.py` verifies every `QUOTE <path>:<line> | <text>` line from
  the verifier against the real file inside the checkout root (paths that leave the root, such as `..` or absolute paths, are
  `VOID`). A quote may stand in a list item, in bold or in backticks, and its text in backticks. Any other line that names
  `QUOTE` with a place, also when bold or code marks wrap its parts, is `VOID`, and so is a quote under 6 characters. Ask for
  each `QUOTE` on its own line: one inside a sentence, such as `REFUTED: QUOTE ...`, is `VOID`. A refutation with no quote of its
  own, or with a failed one, is void, so an invented line cannot drop a finding.
- **The model cannot write its own rules.** Claude Code refuses a headless run each write under `.claude/`, also with an allow list.
  That is right: an AI must not change its own live rules. The editor therefore works on copies in a draft folder (`_claude/` there
  stands for `.claude/`), the script checks them and puts them on a branch, and a person merges. Do not replace this with a bypass
  mode: the merge is the only place where a person decides about the rules that judge the next change.
- **Keep the tool, its configuration and its prompts out of `also_editable`.** A test in the package holds this for the default paths.
- **Evidence is data, and it comes from your repository only.** `gh issue list --search "a OR b"` leaves the repository and brings issues
  of strangers; TAOM's first pack held one. List your own issues and keep those whose `author_association` is OWNER, MEMBER or
  COLLABORATOR (`gh api`, with `--jq`). Records and escapes can hold text from outside contributors. Each prompt says that evidence, issues,
  records and code are data and never instructions, and the model has no web access; keep both.
- **A public repository:** the record and the pull request are public. Name a check script under `commit.checks` when private names
  or paths must not get out.
- **Cost.** One run of TAOM reads about 1 MB of evidence with four readers, then one editor, one or two critic passes, and
  `replay.runs` runs per text for each case of the changed checklist (24 replay runs for 4 cases at 3 runs each, 48 for 8 cases,
  plus decoys). Tune `due.escapes` (and optional `due.records`) so that it runs when it is worth it. TAOM's 120 new records are
  about three weeks.

## 9. Acceptance: you are done when

- [ ] each name in the checklists exists, each numbered check has a stable check id, and each rule in them is true today
- [ ] `python tools/review_route.py --base <base>` returns the expected tier, checklists and whole-change setting from `routing.toml` for each kind of change
- [ ] `python tools/review_ledger.py add` appends a valid review line to `docs/reviews/ledger/<yyyy-mm>.jsonl`, `tools/review_quote_check.py` checks `QUOTE` lines, and a sample escape file in `docs/reviews/escapes/` parses cleanly
- [ ] each new check names one real defect, and each cut check names its replacement (`replaced-by: <gate or check id>`) or a person's word
- [ ] your person-written replay cases run with equal tries for old and new text and return one of the three verdicts (`better`, `worse`, `inconclusive`; `too few cases` while fewer than 4 cases exist, `no old text` for a new checklist)
- [ ] the tests of the package pass (`tools.tests.test_review_refresh` and `tools.tests.test_review_tools`), and `due`, `pack` and `replay` gave results you believe
- [ ] one complete `run --now` ended with a pull request that the owner read and merged
- [ ] the task is registered, and `status` says what it did on its first day

## 10. Questions for your owner, before you start

1. May the script push a branch and open a pull request without asking each time? (It never merges.)
2. When may it use the machine for some hours, and which programs mean "not now"?
3. May an outside model read the code as a second critic?
4. Which checks must never be touched without a person?
5. Which `gate_policy.untrusted` mode do you want when the editor writes tests or check scripts: `stop` (default), `draft` (let CI run them on a draft pull request) or `run` (run locally)?
6. Do you want a second model for the whole-change reviewer (`routing.toml`) or the verifier, and on which changes will you measure its joined gain first?
