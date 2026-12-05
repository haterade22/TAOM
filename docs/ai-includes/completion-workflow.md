# Completion Workflow & Issue/Doc Requirements

Moved from CLAUDE.md (repo-reorg 2026-07-12). This is the existing Claude builder
workflow. For provider-neutral work use [the shared workflow](../../.ai/README.md).
In a shared review packet, the assigned role and shared policy take precedence:
review alone does not authorize fixes, issue changes or additional paid agents.
The maintainer's standing word of 2026-12-03 covers paid dispatch in work he asked for, under
the [shared policy](../../.ai/policy.md#paid-dispatch-authority). The commands below
remain available for authorized Claude builder work; other clients do not need
these slash commands. Codex uses the [operating guide](codex-operating-guide.md)
and repository workflow skills. External writes require task authority, not just
this document.

### Knowledge

Every task, from its start to its report, so that anyone can pick the work up later and every doc stays
true. ADR-011 and CLAUDE.md "Where new knowledge goes" name the home of each kind of fact; the general
form is G6 in [general-agent-rules.md](../reference/general-agent-rules.md#g6-knowledge). Steps 2 and 5
are for work a later reader needs; a change no later reader needs keeps only its commit body.

1. Read the work's record (its `docs/features/<name>.md`, or its issue) and the area rules. Unless no
   later reader needs the work, search the lessons by its terms (`python tools/knowledge.py lessons
   <words>`); name the matches and build them into the plan.
2. Start the record at the first result: `docs/features/<name>.md` from `TEMPLATE.md`, with its
   `## Record`.
3. After each result, before the next step, update the record and the docs it makes false or necessary.
   File a costly mistake or surprise once, by root cause, in its lessons file
   ([how](../reviews/LESSONS-LEARNED.md)); put a method worth repeating where it fires.
4. Before finishing, search the docs, rules and lessons for facts the change made false.
   `python tools/stale_names.py` lists removed names and moved files; `--fact "<old value>"`, once for
   each prose form of an old value, prints the doc and lesson lines that hold it
   ([lesson](../reviews/lessons/misc.md), "Sweep docs for the facts a change alters"). Grep a moved
   folder, and the old value in the code, hints and language files, by hand. Fix each hit that
   states a false fact; a dated or historical line stays.
5. Read the record as a stranger who cannot re-analyze the work: who, what, when, where, why, how, open
   items, dead ends, next step. Fill each gap; mark one that no source settles `unknown` or `undecided`.
6. Report the result, and name the docs you could not change and the checks owed.
7. Then do the follow-ups you found: wrong docs, new or stronger triggers for a lesson, and merges of
   lessons that share a root cause ([how](../reviews/LESSONS-LEARNED.md)). Never delete a lesson because it is old.

A doc claim that looks wrong: check it at its source, and fix it if it is wrong. Mark it `UNVERIFIED`,
with the date, what you checked and what would settle it, only when nobody can check it.

### GitHub Issues — Create for ALL Work

Every feature, bug fix, crash fix or system change gets a GitHub issue before implementation, unless the maintainer waives it for that work. Creating one is public: without a standing word for this work, ask once. A waiver or decline goes in the commit body.

**When to create:**
- Starting a new feature → create issue BEFORE implementation
- Fixing a bug/crash → create issue documenting the problem FIRST
- Work done without an issue → ask the maintainer whether to file one retroactively

**Issue content — be exhaustive:**

An issue opened before the work cannot know its solution, its files or its tests. Start each such section
with `Planned:` and state only what you read; the rewrite before the commit (below) replaces the plan with
what shipped. A crash known only from a log has no reproduction steps: write `UNVERIFIED: no reproduction`.

For **bug/crash fixes**, the issue body MUST include:
1. **Problem** — exact error message, stack trace, reproduction steps
2. **Analysis** — root cause investigation, what was examined, why it happened
3. **Solution** — what was changed and WHY that approach was chosen
4. **Files changed** — list of modified files with one-line descriptions
5. **Testing** — how the fix was verified

For **features**, the issue body MUST include:
1. **Motivation** — why this feature exists, what problem it solves
2. **Design** — architecture decisions, alternatives considered
3. **Implementation** — key files, patterns used, configuration
4. **Testing** — test coverage, how to verify it works

**Before the commit:** re-read the issue body against `git diff --stat` and the untracked files.
The file list (Files changed, or Implementation for a feature) names every shipped file and no
"(planned)" row, and the Solution or Design and the Testing sections describe what ships, not the plan. A body written before the build is a plan, even when it was correct then.

**Lifecycle:** editing a body or adding a progress comment needs no ask (Mike, 2026-10-16); run `python tools/check_public_text.py` on the text first.
- Label issues appropriately (`bug`, `feature`, `crash`, `enhancement`)
- Reference the issue number in commits when possible
- **Close the issue** with `gh issue close` when the work is complete and verified
- A closing keyword closes only the number after it; `tools/check_commit_msg.py` refuses `Closes #1, #2`. Check every issue's state after the push.
- If an in-game check is still owed at close, label the closed issue `triage-needs-ingame`, and
  remove the label once the check is done; a decision still owed is `triage-blocked-decision`.
  Before you add the label, write the check as steps in the feature doc's `## How to verify in game`
  section, and link that section in the closing comment.
  The backlog is a query, visible from every machine and client:
  `gh issue list --state all --label triage-needs-ingame`
- If the maintainer waived the issue, nothing carries that label, so the owed checks must not live only
  in your head: write them in the feature doc's `## How to verify in game` section (one per changed doc),
  note "no issue, waived by <name>" in its changelog line, and put a `Not-tested:` paragraph in the commit
  body that names each check. A translation row still goes on the open translation backlog, #1129 since #763 closed on 2026-11-12 (Arnor elite troops, 2026-11-06).

**Commands:** Use `gh issue create` and `gh issue close` via Bash.

### Feature Documentation — `docs/features/`

Every completed feature MUST have a documentation file at `docs/features/<feature-name>.md`. This is the **knowledge base** that prevents future sessions from re-analyzing solved problems.

**Use template:** `docs/features/TEMPLATE.md`; `tools/lint_docs.py` blocks a new doc without `## How to verify in game`, or without the five
labels of `## Record`.

**Existing examples:** `docs/features/race-age-system.md`, `docs/features/offspring-race-inheritance.md`

**Rule:** If a future session needs to understand a feature, the doc should contain enough detail that ZERO decompilation, code reading, or re-analysis is needed for the conceptual understanding. Code reading is only for the current state of the implementation.

### Completion Workflow

Before closing out a feature or fix, run this sequence. `/ship` runs it for you.

1. `/verify`: build and tests pass.
2. `/deep-review [feature]`: its "Risk tier" sets the lenses, the waves and the outside runs. The outside
   reviewer is Gemini, under the maintainer's standing word ([outside models](../reference/outside-models.md)).
3. Fix confirmed findings. Fix a HIGH in session, or record its deferral.
4. Re-review a fix only as `/deep-review` "Fix-loop guidance" says.
5. `/verify` again: the final build and tests pass.
6. Close out: close the GitHub issue with full details, write or update `docs/features/<name>.md`, and
   write the commit body as the changelog entry (`/release` generates `CHANGELOG.md`). Run
   [Knowledge](#knowledge) steps 4 and 5 first.
7. Clean up before the final report, unasked (Mike, 2026-12-01): scratch files, work claims, pushed or
   merged branches and worktrees, background tasks and every process you started (`python tools/stale_processes.py`),
   browser tabs you opened, stale git remotes, and any
   backup or temp copy left in a folder that ships or gets zipped (move it under `E:\LOTRAOMAssets\_archive`).
   Keep what is the only copy of someone's work, and name it in the report. This applies to every job,
   not only features.
   Many sessions share one PC, and its CPU, RAM and GPU are limited (Mike, 2026-12-02), so for processes:
   - End each one your session started once you have read its result: Blender jobs, Python scripts, test hosts, log
     watchers (`tail -f`, Monitor), the game. Stop it by its own process id, after you read its command line.
     TaskStop leaves the children of a Git Bash script running.
   - Give a job that can hang a time limit (`timeout 2h <command>`), and a watcher an end: the line that closes the log.
   - Name in the report what still runs, why, and when it ends.
   - Never end another session's process, or Mike's. Name it to him with its id.

The issue exists before the closing commit: open it when the work starts, reference it in commit
messages, and close it with the final commit. No hook enforces this.

**Process docs:** `docs/reviews/REVIEW-GUIDE.md` (prompt templates), `docs/reviews/REVIEW-LOG.md` (scoring history)

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/INDEX.md](../INDEX.md)
- [docs/reference/release-process.md](../reference/release-process.md)

<!-- backlinks-end -->
