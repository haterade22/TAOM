# RCA: the first claim day of a session, recorded apart (#1715, 2026-12-04)

The change makes the first AI claim day of each campaign session write a `result=skip reason=first-day` line in place of a
pass or fail, because in the first session of a game process the runtime compiles most of the claim code in that frame.
Review before the first commit: two Gemini runs, lenses 2, 3 and 5 and the Tooling lens, then a cross-examination of each
Gemini finding. No finding was CRITICAL or HIGH. This file exists because three findings repeat recorded causes: the
manifest had no test that rendered its real line and judged it (testing-qa.md, 2026-11-12), and `fixed_in` stayed on a commit
before the change (build-tooling-workflow.md, #1121). No build with the change has reached a player.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | LOW | A claim line before day 7 no longer failed the check when it was the first-day skip. The fail pattern read `result=(pass\|fail) day=[0-6] `, and the new line is `result=skip reason=first-day day=N`. A claim day moved to day 6 would have read PASS (Tooling lens, Gemini GA). | A reader not updated for a new result kind | I added a result kind to the emitter and changed the manifest's header, pass reasoning and `needs` text, but did not run each fail pattern against the new line. `IsDue_BeforeTheFirstWeekIsOver_NobodyIsAsked` still guards the code path, so the cross-examination rated it LOW. | The pattern is `result=(pass\|fail\|skip) (reason=\S+ )?day=[0-6] `. `test_a_claim_line_before_day_7_fails_even_as_the_first_day_skip` was RED before the fix and GREEN after. |
| F2 | LOW | `fixed_in` stayed at 11a6c4f61, so builds with the old emitter kept reading FAIL on the day the new rule exempts; the newest real session read FAIL (Tooling lens, Gemini GB). | Repeats a recorded rule: "Use the trunk commit before the work as `fixed_in`" (build-tooling-workflow.md, #1121) | I read that rule as one for a new manifest. This was an edit, but it changes what the check judges, so evidence from older builds no longer answers it. | `fixed_in` is 74a56b064 now, and moves to this change's own commit once it is on origin. The lessons entry now names the edit case. |
| F3 | LOW | No test rendered the claim line through the real `OutcomeLog` and judged it on the real manifest. The C# tests used a substitute `IOutcomeLog`, which renders nothing, and `RepoManifestGateTests` only compiles the patterns and finds the id (Tooling lens, lens 5, Gemini GD). | Repeats testing-qa.md "A verdict manifest needs a test that renders the real line and judges it" (2026-11-12) | The manifest came in with the first #1715 commit with no such test, and this change edited it without adding one. F1 is what that gap let through. | `RecordDay_RenderedLines_AreTheOnesThe1715ManifestTestJudges` renders three lines through the real `OutcomeLog`. `Claims1715Tests` reads those literals from the C# file, judges them on the real manifest and adds six verdict cases. The repo-wide gate is #1742 (see below). |
| F4 | LOW | The latch field was not pinned. `private static bool _claimDayRecorded;` or `= true` kept every test green; the pin read only the method body (Gemini GC, GC2). | A source pin that the cheapest edit passes | The pin checked the call, not the declaration that gives the latch its scope. `test-workflow.md` already says to check each pin against the cheapest edit that brings the defect back. | A second assert matches the declaration line exactly. |
| F5 | LOW | The `needs` text did not say that the 7 days count within one game run, or what a loaded save needs (Tooling lens). | Unclear instruction to the person who plays the check | Written for a new campaign only. | `needs` now gives both cases: to day 14 in a new campaign, or 8 days after a load. |
| F6 | LOW | The stated reason held only for the first session of a process: the runtime compiles once per process, and the skip comes once per session (lenses 2 and 5). | A cause stated wider than its evidence | The four runs were each a first session. | The code comment, the manifest header and realms.md say "in the first session of a game process". |
| F7 | LOW | "The claim code" compiles on day 7 was too wide: the event, gold-buy and restore paths compile on the first day they run, which can be a judged day (lens 2). | Same as F6 | Same as F6. | "Most of the claim code". No code change: no judged day failed on it in four runs. |
| F8 | LOW | In a second campaign of one process, `OutcomeLog` writes no line for a day number and result it has written already, so the promised skip line can be absent (lens 5). | A promise in a doc that the writer does not keep | The once-per-key rule of `OutcomeLog` was not read for this case. | Check 16 and the manifest header say a line comes once per day number and result per game process. The verdict is not affected. |
| F9 | LOW | realms.md said no check had been run, and gave "8 to 11 ms" for the same clans a week later; the logs give 12, 9, 8 and 13 ms (lenses 2 and 5, Gemini GE). | Stale doc text beside new text | I added the measured runs and did not re-read the lines around them. | The line says check 16 was read in four runs before the skip and a run with the skip is owed; the range is 8 to 13 ms. |
| F10 | LOW | The doc and the code comment cited a "campaign B3 trace". The trace is not in the repo, and the repo's only "Campaign B3" is on a siege review page with no compile trace (lens 2). | A citation a reader cannot follow | I cited the run by its name in the run series, not by a file a reader can open. | The name is gone; the doc names the third of the four runs. The trace file stays outside the repo. |
| F11 | MEDIUM | Already on trunk, outside the diff: after a load, the AI clans of the save's weekday can claim twice in one week (lens 2). | Pre-existing | Outside this change. | FOLLOW-UP #1741. |
| F12 | MEDIUM | The first claim day's frame is unchanged at 22 to 26 ms; this change only records it apart. Adding the non-generic claim methods to the map warm-up list may bring it to 15 to 19 ms (lens 3). | Cost left in place | The change set out to judge the day correctly, not to make it faster. | FOLLOW-UP no issue: the frame comes once per game process, and the gain rests on a compile split that nobody measured; offered to the maintainer with this change. |

Not applied: a ceiling on the skip (lens 3), because no build produces a first day near it and a guard for a case that does
not happen needs the maintainer's word (`simplicity-criterion.md`); and a static per-process latch (lens 3), because a static
diagnostic latch is process-scoped where the skip is per session (state-lifecycle-save.md, "A `static bool` diagnostic latch is
process-scoped").

## Root-cause pattern

F1, F2 and F3 are one cause: the change altered what the emitter writes, and I judged it from the writer's side only. The
manifest is the reader of that line. I checked it by reading, never by running it on the new line, and I did not ask whether
the old builds' evidence still answered the changed question. The recorded lesson already says to put the exact rendered lines
in a C# test through the real `OutcomeLog` and to judge the same literals on the real manifest. It recurred because the
manifest shipped without that test, and nothing fails when a manifest has none.

**Gate.** For this manifest the gate lands here: the C# test renders the lines, and the Python test reads the same literals
from the C# file and judges them, so a changed line fails one of them. A repo-wide gate is machine-checkable as a proxy (every
manifest is named by a test), and #1742 holds it. It does not land in this change, because on 2026-12-04 five manifests in
work on other branches (1102, 1731, 1737, 1738, 1740) had no test that names them, and their merges would fail on a gate they
have not seen. 44 of the 75 manifests on this branch have no such test.

`fixed_in` has no machine check: an edit to a header or a `needs` text keeps the evidence valid, and only a person can say
whether an edit changes what the check judges. The nearest check is the Tooling lens of `/deep-review`, which found F2 here.

## Why each agent missed these

- **Lens 2 (engine behaviour)** reported F6, F7, F9, F10 and F11. The manifest's patterns are outside its checks.
- **Lens 3 (runtime cost)** reported F12. A verdict pattern is not a cost.
- **Lens 5 (data flow)** traced the skip line to the verdict reader and reported F3, F6, F8 and F9. It did not run the fail
  patterns against a skip on an early day, so it did not report F1, and it did not report `fixed_in`.
- **Tooling lens** reported F1, F2, F3 and F5 by running the real reader on rendered logs. It did not report the latch pin, so F4
  came from Gemini only.

## Feedback memories to codify

None. The two rules exist; the lessons entries now name this recurrence and the edit case of `fixed_in`.
