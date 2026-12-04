# RCA: the unattended campaign let the clock run in a menu (#1075, 2026-12-03)

Review before the first commit: Codex and Grok blind, then one Claude agent with the engine's source. Only the last one found F1. The kind
`campaign-load` never ran in a game. The kind `campaign-new` has the same line, but all 22 status samples of the last run of 100 days show the
open map, so no result is wrong.

| # | Sev | Finding | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | A save made in a town menu would have passed as "3 days ran". The engine moves the campaign clock from the time mode alone, and only then skips the parties' thinking while a menu is open. Our driver writes "fast forward" on every tick, so the days passed and no party chose a goal. | A rule of the player's interface taken for a rule of the engine | The feature document said that a menu "stops time", and a lesson says so too. It is true for a player, because the code that opens a menu also writes "stop". The test fake held its clock still in a menu by itself. | The host leaves the time mode alone while a menu is open that is not a wait menu. The fake does what the engine does. A load in a town menu ends as `menu_stuck`, a new campaign as `stalled`. |
| F2 | MEDIUM | The load of a save whose clan is in a kingdom makes the engine save the player's config in the middle of the run, with our temporary value for focus loss in it, and it unlocks three campaign starts for him. | A side effect of an engine call on shared state | The outside models cannot read the engine. | The three flags are held at true during a run and put back at its end, so the engine has nothing to save. |

## Root-cause pattern

F1 is the third case on one day of "the code trusts what normally happens between a write and its use" (the map tour's camera, the save slot of the
probe). Before a driver writes a state on each tick, read every reader of that state for the case that the driver makes possible and a player cannot.
The lesson is in `docs/reviews/lessons/campaign-mechanics.md`.
