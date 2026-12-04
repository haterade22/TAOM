# RCA: the new stall line would speak at each pause (#1728, 2026-12-03)

Review before the first commit: one Claude agent with the lenses 5 and 2, Codex and Grok, all blind to each other. Only the Claude agent found F1.
The other confirmed points of the three rounds were MEDIUM or LOW; they are listed in the REVIEW-LOG entry of #1728.
The change never ran in a game, so no player saw the false line.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | The new "no mission frame" check of the stall watch counted the time since the last mission frame whenever the mission was `Continuing` and the active state was a `MissionState`. The Escape menu, the options, a question with a pause and Alt-Tab (which opens the Escape menu) keep both true, but the engine then calls `OnIdleTick`, not `OnTick` (`GameStateManager.cs:199-207`), so no frame runs. Each pause of 10 s or more wrote one to three `[MissionStall]` ERROR lines with a stack, and a return from trade, smithy or barber counted the whole visit. The line was made to tell a pause from a freeze, and it said "freeze" for each pause. | A wait the engine makes on purpose read as a stall | The builder packet listed when the line must stay silent (ended mission, exit window, the load, the setting off) and left out the pause. The fact was known: `rca-scenario-event-window-2026-11-15.md` names `ActiveStateDisabledByUser` as a pause that stops time unseen. The tests drove the probe with a delegate that returned true, so no test could see a pause. | The live check also needs `!ActiveStateDisabledByUser`, and the time is measured from the later of the last frame and the last poll at which the check was false. Tests: a pause of 60 s gives no line; a frame that stays out 10 s after the pause gives one; the source pin names `ActiveStateDisabledByUser`. |

## Root-cause pattern

A watch that measures time between engine frames must first list every state in which the engine stops those frames on purpose: a pause, a
state above the mission, the load, the exit. Each one gets a test, and the clock starts again when the state ends. The lesson is in
`docs/reviews/lessons/misc.md`.

## Why each agent missed it

- Codex and Grok read the probe and its tests, which only know a true or false delegate. Neither opened `GameStateManager.OnTick`.
- The Claude agent found it by reading which engine path runs while a menu is open.
- The second wave checked every other route (photo mode, a cinematic, the load, co-op, the mission's own pause flags) against the installed
  engine and found no other state in which a running mission skips its frame on purpose. One route stays UNVERIFIED: whether the engine's
  render-ready check can turn false after the first frame.

FOLLOW-UP no issue: a freeze that starts while a pause menu is open stays silent by design; a liveness stamp in `MissionState.OnIdleTick`
would close it, and the maintainer decides whether that is worth its cost (`simplicity-criterion.md`, a guard for a speculative case).
