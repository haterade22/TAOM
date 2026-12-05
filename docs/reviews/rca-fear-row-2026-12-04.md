# RCA: morale drains on the crosshair plate (#1748), 2026-12-04

The deep review of Suppressed and Demoralised on the crosshair plate (risk tier 1: the read runs each HUD frame while the
plate shows) found no CRITICAL or HIGH defect. Two MEDIUM findings get this file: the plate's hide rule rested on an engine
behaviour nobody read, and the in-game check step 9 again named a hit that cannot show the effect, the third time for a
check step in this area. Lenses 2, 3 and 5, two Gemini runs, a blind Codex review and a blind Grok review reported; one cross-examiner confirmed seven of the eight merged outside findings and refuted one (the hidden-plate gate). Every
confirmed finding was fixed before the commit and is listed below the table.

## Findings

| # | Sev | Bug | Category | Why Missed | Preventive Action |
|---|---|---|---|---|---|
| 1 | MEDIUM | `RoleEffectStore.TryHeldFear` hid the drain when the man's morale was at `EffectLimits.MoraleFloor` (10) or under, on the belief that the drain "takes nothing" there. The engine gives back 0.4 morale a second to a man under half his start morale (`CommonAIComponent.OnTickParallel`, v1.5.7), and the start morale is 15 to 100, so most men rise above 10 within one agent tick and the next payment takes it back. The icon would have stayed while the doc and step 9 said it goes, and a HUD frame between a payment and the recovery tick could hide it for one frame, so the plate could jump 28 units once a second. | Engine behaviour / design premise | The design and the Gemini build packet stated the premise as a fact; the unit tests pass morale in as a number, and the fake world has no recovery. Lenses 2 and 5 found it by reading the engine's morale code. | The gate is now `morale >= 0f` (not a number and infinity refuse): the plate shows the drain while the store holds it and hides it only for a man who runs or has no morale. The test `TryHeldFear_RefusesAManWhoRunsOrHasNoMorale_AndShowsTheDrainAtAndUnderTheFloor` pins 0, 9.9, 10 and 10.1 as shown. |
| 2 | MEDIUM (cross-examiner: LOW) | `battle-hud.md` step 9 said a melee hit of an orc, goblin or pale Uruk character leaves "Poison Delivered". The race row's `poison` acts only on a missile that wounds (`TroopRoleHooks.NoteMissileHit`); a melee hit posts only `poisonBlade`, which these races do not have. A tester who followed the step would see no poison line and fail a feature that works. | Feature doc / in-game check | The #1746 fix for this same step took the race row from the data but not the hook that reads it. Gemini run 1 found it from `troop_roles.json` and the hook. | Step 9 now splits the two: melee for Demoralised, a bow or thrown weapon for Poison, and names the hook. No machine checks a prose step; the lessons entry now says to name the hook that posts the effect, not only the data row. |

## Repeats of recorded causes

- Finding 2 repeats `docs/reviews/rca-effect-hud-2026-12-04.md` finding 2 and
  `docs/reviews/rca-long-defeat-kill-feed-2026-11-13.md` finding 1. The recurrence line in `docs/reviews/lessons/testing-qa.md`
  ("An in-game check names the log line it expects and traces the trigger that produces it") records the step this time
  missed: the trigger is the hook that posts the effect, not the data row that defines it.
- Finding 1 matches `docs/reviews/lessons/gamemodels-services.md` "A morale drain is an effect only where the morale model
  lets the agent panic": a morale rule that holds in the store's arithmetic is checked against the engine's own morale code.

## Other confirmed findings (fixed, no RCA of their own)

- Test gaps: no read while another man's drain keeps the count above zero, another agent at the drained index or a bad
  index (Codex, Gemini); the `FearOn` pin checked order but not the negations (Codex, both Gemini runs); the reset test did
  not show the next target's seconds (Codex, Gemini run 2); the store's no-allocation test did not read the two fear
  reads (both Gemini runs); the allocation check of `TargetFearStateTests` passed with no counter (lens 3).
- `TargetFearState.Reset` threw away the seconds text that belongs to its whole second, not to a target; and a guard that
  could never run (a positive value rounds up to at least 1) is gone (lenses 3 and 5).
- The cost paragraph did not name the second victim check for a target with a drain (lenses 2, 3 and 5).
- Stale summaries: `EffectMark` and the Battle HUD row of `feature-map.md` (Gemini run 1).

## Why each agent missed these

- **The author (me) and the Gemini build:** took "the drain takes nothing at the floor" from the store's code without the
  engine's, and wrote step 9 from the data row without the hook.
- **Codex (blind):** read only the copied TAOM files, so neither the engine's recovery nor `troop_roles.json` was in reach.
- **Lens 3:** costs only; it did not read the morale gate's premise.

## Feedback memories to codify

None. The lessons entries hold both causes.
