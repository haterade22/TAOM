# Debate: general agent rules (2026-12-04)

**Question.** Can Mike's two rules of 2026-12-03 (work on unblocked tasks and watch the blockers; pack
each costly run so one run answers what ten would) become one wording each, at most 400 characters,
that works in any repository and any AI client?

**Result.** Yes: [general-agent-rules.md](../reference/general-agent-rules.md), cores of 396 and 399
characters, details of 116 and 120 words, tested on the
[55-scenario set](../reference/general-agent-rules-scenarios.md). In round 9, Codex, Kimi and Gemini
found no failing scenario; Grok proposed only a length fit.

## Method

- Two blind plans: Claude's and a fresh architect's that saw only the facts file. Gemini, Codex, Kimi
  and Grok each attacked both and had to write a better pair (round 1).
- Rounds 2 to 7: each model attacked the current candidate and answered CHANGE (exact old and new
  words, and the scenario it fixes) or NO CHANGE. Claude checked every claim against the text and
  merged the confirmed ones. Mike removed the planned cap of 5 rounds during round 5.
- Rounds 8 and 9: Mike's rule from round 7 on. A change is applied only when all four models accept
  it; on a split, Claude decides as senior. The proposals went out unsigned.
- Each character count was measured with Python `len()`. Several counts the models stated were wrong
  (three round-1 cores were 403 to 436 characters while claimed under 400).

## What each round changed

| Round | Result | Main changes |
|---|---|---|
| 1 | 4 plans | Ownership check before a task; "a doubt you can undo is not a blocker"; a result within noise is inconclusive; launch early when later work depends on the answer |
| 2 | all CHANGE | A claim, not only a check (race between two agents); launch before access ends, not when it ends; one agent launches a shared run; pack only when it saves cost |
| 3 | all CHANGE | The resume clause was lost in a trim and put back; ask any owner, person or agent; three named launch triggers; a silent partner; a repeat budget |
| 4 | Codex: NO CHANGE on Rule A | "Delay risks rework" (any check can force rework of its own work); claim as you start and release; pack unless a split costs less (one run is the default) |
| 5 | all CHANGE, narrow | "A running job needs none"; "all checks due by a deadline"; "no untested probe"; reuse a run already under way |
| 6 | all CHANGE, narrow | "Agree", not "name", a launcher; recheck all blockers; a check blocked past the deadline does not hold the launch; the run must fit access |
| 7 | Codex: no core change | Authorized acts are not person-only; prerequisites before the riskiest check; pending batches; tooling, not only probes |
| 8 | vote on 15 | 9 applied by all four; 2 rejected by all four; 4 split, all rejected by Claude with reasons |
| 9 | vote on 5 | 4 applied by all four; 1 rejected 3 to 1; three models NEW: NONE |

## Split votes Claude decided

- C2 "not your running job" (3 against): the detail already passed A4, and "your" adds a misreading
  for another agent's job.
- C14 "watch pending batches like blockers" (2 to 2): a blocker may be left unwatched, so B30 still
  lost the launch. Replaced by "Watch or hand off pending batches" (4 for, round 9).
- C15 delete the cheap test (3 against): B5 needs it. Replaced by "Test tooling cheaply first."
- C16 a length cut (3 for): "waiting work" reads as queued work and reverses B10.
- T1 "skip running jobs" (3 against): it reads as "do not watch the job". The final fit keeps "resume
  each" and says "running jobs need no ask".

## Refused, with the reason

- "A fix the agent recommended is not assigned work" (Codex, round 1): Mike fixed the opposite; the
  agent is meant to be the subject-matter expert.
- A separate third rule for ownership (Gemini, round 1): it belongs in Rule A, by Mike's decision.
- Launch only when "all movable work needs it" (Gemini, round 5): it breaks B2, where the next step
  waits on a run while other work moves.
- A preset cap on watching a blocker (Gemini, round 5): it contradicts Mike's rule to watch blockers
  until they clear; the pace rule already bounds the cost.

## Dead ends

- Plan B of round 1 (Claude's) broke its own cap: 436 and 422 characters, written as "about 390".
- Each trim to fit 400 characters risked losing a clause: the resume clause (round 3) and "all" in
  "recheck all" (round 6) were lost this way and found by the models. Recount and re-read the whole
  core after every trim.

## Owed

- TAOM's own versions (AGENTS.md "Before each task", work-claims.md step 3, `/game-run` Phase 1) do not
  yet carry every point of the general text. Folding it in needs room in the always-loaded budget.
- The same process for the other standing rules, as Mike asked.
- Decision ledger: d-20261204143901-12d7 (round protocol), d-20261204161626-a7a9 (no cap),
  d-20261204164518-35af (unanimity).
