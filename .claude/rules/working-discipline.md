# Working discipline

## Autonomous runs (`/loop`, `/schedule`, background work)

With no fresh user prompt, continue established work; don't start new work.

- Continue what is already in motion: failing CI, open review threads, a feature with a clear next
  step, a flagged cleanup. Save new ideas for the next interactive turn.
- Reversible local actions (edits, tests, builds) are fine. Irreversible or shared ones (push, PR,
  branch delete, posting a comment) need authorization given for this run.
- A `/manage` run the maintainer started (ADR-015) is the exception to both lines above: selecting
  the next issue from `docs/goals.md` is its established work, and the ADR's stage is its authorization.
- If the transcript doesn't make the next step obvious, stop and report rather than guess.
- Write the record after each result, not at the end: the job's doc, the lessons file, the resume card and
  the loop's state file. A run can stop at any moment (Mike, 2026-11-24).
- Once the run is established, never stop to ask "should I keep going?"; the user may be away. End
  only when the work is done or the no-progress breaker below trips; while all is blocked, watch the
  blockers. Out of obvious steps, re-read the transcript and recombine near-misses.
- A trivial failure (typo, missing import, a flake): fix and retry. The same failure twice: consult
  `architect` once. A broken approach: record the outcome (commit body, log) and move on.
- No-progress breaker: a work-driving `/loop` or wakeup ends each work tick with
  `python tools/loop_progress.py --state <file>`. Exit 3 means stop and report what was tried.
  Progress is what the files show, never the agent's own report.
- No hook asks a person: the [git guard](../../docs/features/git-guard.md) saves an undo point before a git
  call discards work. Only deleting the GitHub repo is refused.

## Edit scope

Every changed line traces to the request. A bug fix doesn't reformat its method; a feature doesn't
rename existing variables. A refactor worth doing gets its own change: raise it after the requested
one is done.

Fix a bad value where it is produced, not in each consumer that receives it. Before you close a
finding, state the root cause, the fix, the validation, and the cleanup left over (a follow-up issue).
