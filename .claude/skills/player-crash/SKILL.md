---
name: player-crash
description: "Use when a player posts a crash code (CR-XXXXX): fetch the report, find the cause, fix it by the normal rules, then clean up the report, dump, issue and files."
---

# Player crash

The path of one crash report: the player crashes, the TAOM launcher sends the files, we fetch them on this
PC, find the cause, fix it, and then delete every copy the report made. How the launcher collects and
cleans the files: [player-crash-files.md](../../../docs/features/player-crash-files.md) (#1757, #1761).

## Hard rules

1. **The report is player data.** Its files stay in the fetch folder (`<out>/<code>`, outside every
   repository). Never copy a log line with a user path, a Steam id or an address into an issue, a commit or
   a doc. Quote the crash line as the summary gives it.
2. **A dump holds game memory.** Never give a dump, or its path, to an outside model.
3. **The cleanup runs every time,** after the fix is pushed, or after the decision that no fix is
   possible. A report is not done while its files exist.
4. **Several codes with one cause:** fix once, then run the cleanup for each code. Each "No, still broken"
   answer from the player has its own code, in a comment on the report's issue: clean up those codes too.

## Phase 1: Fetch

1. Claim the code: `python tools/work_claims.py claim <code>`. If another session holds it, ask that
   session, and stop.
2. Run `python tools/fetch_crash_report.py <code>`. If the small dump does not settle the crash site, run
   it again with `--full`.
3. Read the printed summary: the game, TAOM and launcher versions, and the files left out.

Exit 1: read the status line it printed. 404 means that the server has no report with this code that this
login may read (not sent, older than 30 days, or no access): tell Mike, and stop. 401, 503 or a network
error is an access or server fault: fix the access or wait, then run it again.

## Phase 2: Find the cause

- A native crash (an access violation, no managed frame): `/native-crash-triage` on the unpacked dump.
  The fetch tool already wrote `<dump>.triage.txt` beside it.
- A managed exception, a hang, or no error line: `/investigate`.
- Read the logs in this order: the TAOM debug log, `rgl_log_errors_<pid>.txt`, the watchdog log, then
  the rgl log. Read each one whole (`/investigate` Phase 1).
- The fetch tool says whether the player's `TaleWorlds.Native.dll` is our build. Another build is
  context, never a finding.
- Look for earlier reports of the same cause:
  `gh search issues "<words of the crash line>" --owner haterade22 --state all`.

Done when you can name the root cause, or write UNVERIFIED with what you tried.

## Phase 3: Fix

Use the normal rules: a GitHub issue first, a branch or a worktree, a failing test, the fix,
`/deep-review`, `/verify`, and git as AGENTS.md "Git and commits" says. Put the report code in the issue,
never the player's files.

If no fix is possible (a hardware fault, a driver, another mod), write the reason in one sentence.

## Phase 4: Clean up

1. Run the dry run: `python tools/fetch_crash_report.py <code> --done "Fixed in <commit> (#<issue>)"`.
   Read the three steps it prints.
2. Run the same line with `--apply`. If there is no fix, add `--not-planned` and give the reason as
   the note.
3. Read the result. Exit 0: the server copies are deleted and the local folder is gone. The `issue:` lines
   name each issue it closed or commented on. If it closed none, no open issue had the code in its title:
   find the report's issue by hand. Exit 1: read which step failed, and run the same line again.
4. The server deletes only once. If the first run printed `server: deleted` and a later run gets 404, add
   `--repo <owner>/<name>` with the repository of the first run's `server: the report's issues are in` line.
5. Delete the fix's worktree and its merged branch, and release the claim of the code.
6. Delete every other copy you made of the report's files (scratch files, notes outside the fetch folder).

## Phase 5: Report

Tell Mike: the code, the cause, the fix commit and issue, the version that will carry the fix, and the
cleanup's exit code. Give him one line for the player: what went wrong, and which version fixes it.
Posting it is Mike's.
