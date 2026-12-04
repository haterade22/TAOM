# RCA: weak town camps that lift and restart their siege (#1688), 2026-12-04

## Top-line

The weak town siege (`8c5a2636d`, on trunk 2026-12-04) held a standing weak camp by `WeakCampFactor` 0.65. The first
200-day campaign on that build (B3, build `aed2271e0`, nobody played) had 74 of 131 town sieges lifted under half a day
after their start with no battle, every one started again by the same realm within a day. One Gundabad camp started and
lifted the siege of one Arthedain town 23 times, only while a castle of its own was besieged. 22 castle sieges ended the
same way, 21 of them restarted within a day, mostly in step with a flipping town siege of the enemy. The towns never ran
short of food, so the weak siege took no more towns than before (5 in 200 days, against 6). The fault was found by the
campaign run, not by a review. Whether a player build holds `8c5a2636d` is UNVERIFIED; no release step ran in this job.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| F1 | HIGH | A standing weak camp scored 0.33 to 0.50 of the score with which the same siege starts (simulator, a town camp at 1.0 to 1.49 times the defence estimate). The start is high because the entry probe asks the engine at 2 times the army's strength, where the power term `min(2, strength / estimate)` reaches its cap, and the engine adds 1.3 for the party's own target. Any option between the two scores made the camp leave; the town then scored at its start value again, and the camp came back. | A hysteresis rule tested for the stay, not for the switch back | Scenario y ("leave for the besieged own castle or town") judged one choice: the camp leaves. 7 of its 12 cases then lose to a restart from the camp. The lesson of 2026-11-30 asks for a run of choices near the edge; the scenario had one. | `WeakCampFactor` 2.0, and since F3 a hold that is never below the start. Gates that fail on the pattern: `WeakCampHoldTerm_DefaultConfig_StandingWeakCampHoldsTheScoreThatStartedIt` (C#, rows for the starve attempt and for aggression 2, 3 and 6) and `test_standing_weak_camp_hold_covers_aggression_six` (simulator). Simulator scenario `aa` "no flip" (a standing camp may leave only for an option that a restart from the camp does not beat) failed 50 of 60 cases with the hold of 0.65 before the F3 rule |
| F3 | MEDIUM | Found by the review of the fix, before any build: the MCM scale of evil aggression (0.5 to 3.0, `ArmyTargetingSettingsProvider.cs:58-59`) multiplies Mordor's and Isengard's factor of 2.0 (`ArmyTargetingService.cs:105`), so a rung-1 camp at a Last Stronghold town starts on more than 2 times its strength, and `WeakCampFactor` 2.0 no longer keeps its stay at its start. | F1 again, by a second input | The first fix chose one value for the shipped realms and did not follow the factor to the setting that scales it. | The hold is now the larger of `WeakCampFactor` and the value that keeps the stay at the start for the party's own factor (`TargetLadderService.WeakCampHoldTerm`); test rows at aggression 3 and 6, and a simulator test at 6 |
| F2 | MEDIUM | The war ledger report had no count of sieges that end within hours with no battle, so the first runs with the weak siege could not show F1 without a scratch script. | A measure that the fault needs did not exist | The report counted lengths by median and the share under 4 days, which a flip inflates without naming it. | `analyze_war_ledger.py` prints "quick lifts" (under half a day, no battle) by kind with the most repeated fort and besieger, and two flat metrics |

## Root cause

The two scores of one decision, to start and to stay, were built at different places with different inputs (the probe's
raised strength and the 1.3 at the start; the camp's strength, the 4 and the hold at the stay), and each was checked
alone. A camp is stable only when the stay is at least the start for the same target. That is now a test, a
scenario and, since F3, a rule in the code: the hold is never below the start for the party's own factor. A rule that
changes either score (the home-siege damper of the same change) applies the same factor to both.

## Why each agent missed it

- The outside reviews of `8c5a2636d` (Codex, Kimi, Grok, blind) and the Data flow lens checked that a standing weak camp
  keeps its class and its rung, and that the hold sits where the cohesion does not read it. None compared the stay with
  the start of the same siege: the packets asked whether the camp leaves for a defence, not whether it comes back.
- The simulator held the rule to 26 scenarios, all of single choices; none moved an army and asked again.

## What to codify

The testing-qa lesson of 2026-11-30 already holds the rule. Its new entry names the case that hid it: a scenario of
one choice passes a flip.
