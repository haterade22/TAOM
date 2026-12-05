# RCA: crash report cleanup (#1761, review of 2026-12-05)

## Top-line

The cleanup after a player crash fix (`DELETE /crash/<code>` in the report worker, `fetch_crash_report.py --done`
and the `/player-crash` skill) had one HIGH defect before its first commit: the tool read every 404 from the server
as "the report is gone" and went on to close the issue and delete the local copy. The worker also answers 404 to a
login that may not read the report, to its address limiter and to a failed GitHub check. A blind Codex review, the
data flow lens and the tooling lens all found it; a cross-examination confirmed it as HIGH. Codex reported nine
findings, the two lenses fifteen more (some shared). All were checked against the code. The fixes below have tests
that failed first. Nothing reached a player: the route was not deployed and the tool was not committed.

Reviews: Codex (blind, frozen copy of the diff), deep-review Lens 5 Data flow and the Tooling lens, one
cross-examination of the Codex list by a `deep-reviewer`.

## Findings and root causes

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| 1 | HIGH | `run_done` took a 404 from `DELETE /crash/<code>` as "deleted before or expired" and deleted `<out>/<code>`; with `--repo` it also closed the issue with "deleted from the report server" and exited 0. For a GitHub login, `contributorZip` returns the same null for a refused login, the address limiter, a GitHub error or timeout, and a KV throw (Codex F1, Lens 5 trace 2, Tooling M1) | A destructive step on a fallback answer: a REPEAT of "A destructive repair deletes only on positive proof" (`lessons/state-lifecycle-save.md`) | The tool was written from the worker README line "A code that is gone answers 404". The worker tests' fakes never fail: no limiter in the test env, and a GitHub fake that always answers. The download route folds every refusal into one 404 on purpose (no list of live codes), and DELETE reused that answer | `contributorZip` now tells "could not check" (`undefined`) from "denied" (`null`). DELETE answers 503 to the first; the download keeps its single 404. The tool stops on any 404 unless `--repo` says the copy is gone, and then its comment says only that the server has no copy left. Gate: the worker test "DELETE answers 503 and deletes nothing when the contributor check cannot run" and the tool test `test_404_without_repo_stops_before_issue_and_local` |
| 2 | MED | After a 200, the tool never printed the report's repository. When `gh issue list` then failed, the server copy and its metadata were gone, and the skill told the agent to pass "the repository that the first run printed" (Codex F7, Lens 5 trace 4, Tooling M2) | A retry key deleted with the record that held it: a REPEAT of "Give state back to the engine before you delete the record that remembers it" (`lessons/adapters-taleworlds-api.md`) | The repository line was printed only when it differed from `--repo` | Every 200 prints `server: the report's issues are in <repo>`; the skill names that line. Test: `test_gh_list_failure_still_deletes_local_and_exits_1` asserts it |
| 3 | MED | Ten of eleven mutants of the exit-code branches survived the `--done` tests: a failed close, a bad issue entry, unparsable gh output, a network error and no access could all exit 0 (Tooling M3) | Tests written for the happy path | The tests came with the generated diff and pinned outcomes, not the branches | `test_failed_issue_steps_give_exit_1`, `test_network_errors_stop_before_issue_and_local`, `test_main_refuses_before_any_request_without_access_or_with_a_bad_repo`, and one test for each local folder guard |
| 4 | LOW | A started full dump upload stayed open after DELETE until the bucket's one-day rule (Codex F2, rated HIGH there, LOW by the cross-examination) | Cleanup that misses a second store | The delete listed the stored keys, not the open upload | `abortUpload` aborts it; an upload that R2 no longer knows is no error. Test: "DELETE aborts an unfinished full dump upload". A completion that races a DELETE is not guarded: the 26-day bucket rule removes that object |
| 5 | LOW | A 200 whose body is not this delete (`ok` false, another code, no deleted report, a proxy page) still let the cleanup go on (Codex F6) | Trusting a status code alone | The only 200 the route sends is well formed | `_is_delete_answer` checks `ok`, `code` and `deleted.report`; else exit 1 before the issue and local steps |
| 6 | LOW | The issue list stopped at 20 without a word (Codex F5, Tooling L1) | A cap read as a total | Written for the usual one or two issues | Limit 100; at the limit the tool changes nothing and says so. A tally line names what it closed and commented |
| 7 | LOW | A second run commented again on every tracking issue, because the comment holds the code (Lens 5 trace 5) | A write outside the repo that is not idempotent (`data-scripts.md`) | The re-run path was tested for the close only | The comment starts its second paragraph with `Cleanup of <code>:`; the tool reads the comments first and skips an issue that has one |
| 8 | LOW | A connection reset or an incomplete read during DELETE escaped as exit 3, maybe after the server deleted (Tooling L9, Lens 5 trace 4) | An exception list narrower than the I/O | Only `URLError` and `TimeoutError` were caught | `OSError` and `http.client.HTTPException` stop the run with "run the same line again" |
| 9 | LOW | Docs and the skill: exit 1 of a fetch called "no report" (it is also 401, 503 or a network error); exit 0 called "the issue is closed"; follow-up codes left out; the README, tools catalog, feature map and worker headers did not describe DELETE as built (Codex F8, Lens 5 traces 7 and 10, Tooling L1, L2) | Docs written before the edge cases | Written from the plan | All corrected; the skill's hard rule 4 names the follow-up codes |
| 10 | LOW | Small tool defects: the dry run named `--repo` before the server's repository; the repository compare was case-sensitive; the file count walked into a junction; the dry-run test patched a default argument it never reached; a failed fetch left an empty folder (Tooling L3 to L7, Codex F9, Lens 5 trace 10) | Mixed | Mixed | Each fixed with a test |

Not applied, with the reason:

- Codex F3: a missing `DUMPS` binding leaves a stored dump. A dump exists only while the binding exists, so this
  needs an operator to remove the binding from a deployed config; the 26-day bucket rule still removes the object.
- Codex F4: a DELETE within 10 minutes of the report leaves the duplicate entry, and a second report of the same
  crash gets the deleted code. The cleanup runs after a fix, never 10 minutes after the report.
- Lens 5 trace 5: after a DELETE a code can be issued again, and two open issues could end in the same `[code]`
  (about one in 31^5 for each new report and each recent delete).
- Lens 5 trace 6: `--done` with another `--out` than the fetch finds no folder and exits 0. The dry run prints the
  path first.

## Root-cause pattern

Findings 1 and 2 share one cause: the tool treated the server's answer as the whole truth about the server's state.
A 404 had four meanings, and the repository lived only in the record the DELETE removed. Both are repeats of
recorded lessons from other subsystems, so the new lessons entry in `lessons/build-tooling-workflow.md` states
the rule for cleanup tools that call a server, and each finding has a test that fails on the pattern.

## Why each review missed some

- Codex did not report the untested exit-code branches (finding 3) or the second comment (finding 7). It read the
  frozen copy and ran no tests.
- Lens 5 and the Tooling lens did not report the open upload (finding 4), the invalid 200 (finding 5) or the
  duplicate entry (F4). Their briefs pointed at the tool and the route, not at `dump.js` or the duplicate check.
- The cross-examination rated F2 to F6 LOW, which matches the fixes: none of them needs a second wave.
