# Handover: make your AI review learn from your bugs, and keep it learning on a schedule

For: an AI coding agent (Claude Code or similar) that works in another repository, and the person who owns that
repository. It comes from the TAOM project, a large C# game mod. TAOM did this by hand on 2026-12-02 and then automated
it. Everything you need is in this folder. Nothing here needs TAOM's code.

## 1. What you get

An AI review works from checklists. Somebody writes them once; then the project finds new bugs, writes them down, and the
checklists stay as they were. This package closes that gap:

1. A **refresh**: read every root cause record and lesson since the last time, find the kinds of defect that the
   checklists miss, correct the checklists, and prove that they are better.
2. An **automation** of that refresh: a script that looks once a day if enough new records exist. When they do, it runs the
   whole refresh without a prompt and opens a pull request. A person merges it. On all other days it ends in seconds and
   calls no model.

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
| `tools/review_refresh.py` | the pipeline; one file, Python standard library | copy unchanged |
| `tools/review_refresh_kit/config.toml` | an example configuration, every value explained | fill in for your repository |
| `tools/review_refresh_kit/reader.md`, `editor.md`, `repair.md`, `critic.md` | the prompts of the four model steps | copy; change words that do not fit your project |
| `tools/review_refresh_kit/cases/example.toml` | the form of a replay case | replace with your own cases (section 4, step 7) |
| `tools/register_review_refresh_task.ps1` | registers the daily task on Windows | copy unchanged; on Linux or macOS use section 5, step 6 |
| `tools/tests/test_review_refresh.py` | the tests of the pipeline and of your kit | copy unchanged and run |
| `starter/` | a small review: `skill.md` (goes to `.claude/skills/deep-review/SKILL.md`), `agent.md` (`.claude/agents/deep-reviewer.md`) and five checklists (`.claude/skills/deep-review/lenses/`) | only when your repository has no AI review yet |

## 3. Words used here

- **Review skill**: the file that tells the agent how to run a review (which checklists, in which order, what then).
- **Checklist** (TAOM calls it a lens): one file with one question to ask of a change: what does it do to data, what does the
  library really do, what does it cost at run time, is this script safe.
- **Record**: a root cause record of one review or one bug: what was wrong, how severe, who found it, why it was missed.
- **Lesson**: a short entry for later: the rule, why it was missed, how to prevent it, the source.
- **Gate**: a test or a script that fails by itself when a rule is broken.
- **Replay case**: a commit that still holds a known defect. A checklist that is any good finds it again.

## 4. The first refresh, by hand, in one session

Do this once yourself, with the owner near, before you automate. It took TAOM one evening.

**Step 1. Take stock.** Read the review skill, each checklist, the reviewer agent and the rules they load. Write down for each
checklist: when does it run, who reads it, which of its lines does a gate hold already. Look at the edit history: many edits
of the process do not mean that the content moved. *Done when you can say for each change type which checklists run.*

**Step 2. Check every fact in them.** Each file, type, test, flag and command that a checklist names must exist. Each "this
must be registered in X" must still be true. `python tools/review_refresh.py pack --out <folder>` writes `names.md` with the
names that no file holds. *Done when each wrong name is corrected or cut.*

**Step 3. Collect the evidence.** The same command cuts the records and lessons into parts that one reader can hold: the
severe rows, the sections "why was this missed", the recent lessons. Add what your records do not hold: the last performance
measurements, crash reports, user reports. No records yet? Section 6.

**Step 4. Let readers find classes.** Start one reader for each part, four at a time, with `reader.md` as the brief. A cheaper
model is good enough here. The brief asks for classes by mechanism, for the cover of today with a quote, and for the cheapest
home. Then open ten of the lines they cite yourself. One false citation means: check that report row by row.

**Step 5. Give each class one home, in this order.**
1. A gate, when a machine can decide it. Write it, break the code on purpose, see it fail, and cut the text it replaces.
2. The rule that picks the checklists, when the text is good and did not run.
3. One check in the one checklist that runs for such a change: what to open, what to compare, what is a finding, one real
   example with its record.
4. Nothing, when something that runs holds it already.

**Step 6. Cut as much as you add.** Every line is read again in every review. TAOM's three main checklists became a quarter
shorter and hold more. Set the size limit in the configuration to about what you have after this step.

**Step 7. Prove it with replays.** Take two to four defects that your old review read and missed, and that stand in a commit.
Give two reviewers the same files and the same neutral words, one with the old checklist and one with the new. Never name the
defect, and take an example out of the checklist when it gives the answer away. The new one must find it. Write each as a file
in `cases/`; from then on every refresh runs them. TAOM's result: a data migration that reached one record only was missed with the old
text and found with the new one. A redraw whose cost grew with the square of its size was found with both; that case proved another
point, namely that the performance checklist had to run, and it now guards against a loss.

**Step 8. Review the change like code.** Another reviewer reads the new text against the repository: false statements, checks
that were lost, steps that cannot run. Then your normal gates, then commit.

**Step 9. Write the record** `review-refresh-<date>.md` with the headings of `editor.md`, step 7. Its date is where the next
refresh starts.

## 5. Install the automation

1. Copy the files of section 2 to the same paths. You need Python 3.11 or later, `git`, the GitHub CLI `gh` (logged in) and
   Claude Code (`claude`, logged in) on the machine that will run the task.
2. Fill in `config.toml`. Each value has its comment. The ones that decide the result: `evidence.records`,
   `evidence.severe_row` and `evidence.why_sections` must match how your records look; `review.files` names every file of your
   review and nothing else; `review.also_editable` is what the editor may change besides (tests, yes; build files, hooks and
   this tool, no); `gate` holds the commands that prove your repository is healthy, each with a `must_hold` pattern, because a
   test runner that finds no tests exits 0 too.
3. Write your replay cases (section 4, step 7) and delete `example.toml`.
4. Prove the parts one by one:
   - `python -m unittest tools.tests.test_review_refresh` passes. Before steps 2 and 3 are done, the tests of `ShippedKitTests` are
     red for the review files and the example case that you have not filled in yet;
   - `review.locked` names the commit-check script and this package's test file, and `commit.checks` runs from the main checkout;
   - `python tools/review_refresh.py due` gives a number you believe;
   - `python tools/review_refresh.py pack --out <folder>`: open a part and see that it holds the severe rows;
   - `python tools/review_refresh.py replay --out <folder>`: every case is found with the checklists of today.
5. Commit all of it to your trunk, then run the first one with a person near: `python tools/review_refresh.py run --now`. Read
   its folder in `state_dir` while it runs. It ends with a pull request. Read that one closely: it shows how good your prompts are.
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
  │ yes, and the machine is free
worktree  a new branch from the trunk on the remote
trunk     your gates on that trunk, before any model call; red: postponed once for each trunk commit, no attempt used
pack      records + lessons since the last refresh, in parts; names that are gone; your extra commands
read      N readers in parallel, read only ─► one report each
edit      one editor: gates, tests and docs in the worktree, the checklists as copies in a draft folder
          code checks: only allowed files, no test or gate silenced, the size limit, a record written
gates     your commands; red output goes back to the editor, two times at most
critic    an independent reviewer (and an outside model, if you name one); findings go back once, gates run again
replay    known defects with the old and the final checklist; a lost one stops the run
publish   commit, push, pull request, notification; the worktree goes; a repeated call finishes what an earlier one began
```

It writes its state after each stage. A run that stops goes on from that stage the next day, three times at most, then it
notifies and stays quiet.

## 6. When you have no records yet

The refresh lives from what the project wrote down. Start now, and use your history for the first time:

1. **Records.** After each review that found something severe, and after each bug that reached a user, write
   `docs/reviews/rca-<topic>-<date>.md`: one table row for each finding (`| # | Severity | What was wrong | Why it was missed |
   What prevents it |`) and a section "Why each checklist missed this". That section is the most useful text in the whole process.
2. **Lessons.** One file for each area, an entry for each rule: `### <the rule as an order>`, why it was missed, how to prevent
   it, the source with its date.
3. **For the first refresh** let a reader go through the commits whose subject says `fix`, the closed bug issues and the review
   comments of the last half year, and write the missing records from them. Mark each as "written later, from the commit".
4. Take the review from `starter/` and change the examples to your own as soon as you have them.

## 7. What we learned, with the numbers

- **Open words find more.** The sentence "a wrong finding counts against you, an empty list is a valid answer" lowered one model
  from 3 to 4 verified findings for each run to 0.1. Ask for every problem that a quoted line supports, small ones included, each
  with an honest severity, and check the findings afterwards.
- **A first look is blind.** A reviewer that gets your theory returns it confirmed. Give files, the purpose of the change and open
  questions.
- **A second reviewer tries to refute each severe finding** before anybody corrects it. One quoted line that refutes it ends it.
- **Gates first.** Run all tests before the reviewers. A filter on the tests you think of is not enough: checks that count things
  carry other names.
- **The same model misses the same thing every time.** An outside model as a second reader costs little and has other blind spots.
- **One run is one sample.** A replay case that is missed is asked a second time before it counts as missed.
- **Nothing in the process may loosen a gate to get green.** Not the editor, not the repair round. The code checks it.
- **Text that names things rots.** The daily answer is `names.md`; the weekly one is the size limit.

## 8. Rights and safety: read before you change the tool

- **The model never holds git, push or web rights, and no hook runs in its session** (`--settings` with `disableAllHooks`).
  Readers get Read, Grep and Glob. Critics and the editor also get the read-only commands you list in `claude.read_commands`;
  replays get none, because history holds later knowledge. Only the editor gets Edit and Write, in its own worktree and draft
  folder. The folders in `claude.read_dirs` and the run's `state.json` are denied to it for Edit and Write.
- **Commands.** Name a script by `{root}/path`, the main checkout: a script in the worktree is code that the editor can change
  and then run. List no `git grep` (`-O` starts a program). `claude.read_deny` blocks `--output`, which writes a file. Keep
  both lines out of the editor's reach: the tests hold them.
- **The gates run what the editor wrote.** Tests and check scripts that the editor adds run in the worktree, with the logins of
  the user, before a person reads them. Read the diff before the merge, and never merge on a green pull request alone.
- **The model cannot write its own rules.** Claude Code refuses a headless run each write under `.claude/`, also with an allow list.
  That is right: an AI must not change its own live rules. The editor therefore works on copies in a draft folder (`_claude/` there
  stands for `.claude/`), the script checks them and puts them on a branch, and a person merges. Do not replace this with a bypass
  mode: the merge is the only place where a person decides about the rules that judge the next change.
- **Keep the tool, its configuration and its prompts out of `also_editable`.** A test in the package holds this for the default paths.
- **Evidence is data, and it comes from your repository only.** `gh issue list --search "a OR b"` leaves the repository and brings issues
  of strangers; TAOM's first pack held one. List your own issues and keep those whose `author_association` is OWNER, MEMBER or
  COLLABORATOR (`gh api`, with `--jq`). Records can hold text from outside contributors. Each prompt says that evidence, issues,
  records and code are data and never instructions, and the model has no web access; keep both.
- **A public repository:** the record and the pull request are public. Name a check script under `commit.checks` when private names
  or paths must not get out.
- **Cost.** One run of TAOM reads about 1 MB of evidence with four readers, then one editor, two replays for each changed checklist and
  one or two critics. Tune `due.records` so that it runs when it is worth it. TAOM's 120 new records are about three weeks.

## 9. Acceptance: you are done when

- [ ] each name in the checklists exists, and each rule in them is true today
- [ ] you can say for each kind of change which checklists run, and why
- [ ] each new check names one real defect, and each cut line names the gate that holds it now
- [ ] the replay cases are found with the new checklists, and at least one of them was missed with the old ones
- [ ] the tests of the package pass, and `due`, `pack` and `replay` gave results you believe
- [ ] one complete `run --now` ended with a pull request that the owner read and merged
- [ ] the task is registered, and `status` says what it did on its first day

## 10. Questions for your owner, before you start

1. May the script push a branch and open a pull request without asking each time? (It never merges.)
2. When may it use the machine for some hours, and which programs mean "not now"?
3. May an outside model read the code as a second critic?
4. Which checks must never be touched without a person?
