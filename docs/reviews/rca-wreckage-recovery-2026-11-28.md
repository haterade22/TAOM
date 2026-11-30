# RCA: Wreckage Recovery review findings (#1644, 2026-11-28)

The first build of Wreckage Recovery (Patch178) capped vanilla's rolled "survivors found" count at the number of recoverable wounded. That cap could set the count to 1, a value vanilla never produces (its smallest roll is 2), and vanilla's count formula then saved nobody. The Gemini adversarial pass rated this and its empty-reward consequence HIGH; Lens 5 and Lens 2 rated the same defect MEDIUM. All three found it on their own. None reached a player: the change was never committed before the fix.

## Findings

| # | Sev | Bug | Category | Why missed | Preventive action |
|---|---|---|---|---|---|
| 1 | HIGH (Gemini), MEDIUM (Lens 5, Lens 2) | With 1 recoverable wounded, `CapRolled` set the found count to 1. `GetEffectiveTroopCountToRecover(1)` returns `Round(0.4) + Round(Map(skill + 1, 0, 150, 0, 1))`, which is 0 for Medicine 0 to 74 (`MathF.Round` rounds half to even; v1.5.7 :1133-1135). The menu said "1 wounded survivors ... only 0 can be saved" and the player waited 2 hours for nothing. | Value fed back into vanilla | The builder checked that the cap never exceeds the pool, not what vanilla's downstream formula does with each value the cap can now produce. Vanilla's smallest roll is 2, so the formula was never called with 1. | `WreckageRecoveryRules.CanOffer` needs 2 recoverable (vanilla's smallest roll), with a test per edge. Lessons entry extends the #1430 rule to a cap. |
| 2 | HIGH (Gemini), MEDIUM (Lens 5, Lens 2) | When the reward drew nothing (finding 1, or a pool that shrank after the player accepted: a lost battle lowers the tier limit, a setting or the clan's kingdom changed), the prefix still added "some wounded troops" and logged a Pass with `recovered=0`. Dropping the line alone would leave the results menu with no explanation, where vanilla asserts and shows no option (:1007-1022). | Replaced method skips a vanilla invariant | The replacement copied vanilla's happy path. Vanilla's own body never reaches an empty draw because its list is never empty when the condition passed. | The empty draw adds vanilla's `{=raa8Qxeh}nothing of value` and logs `Outcomes.Skip`. |
| 3 | MEDIUM | `WreckageRecoveryAccess.Surgeon(null, skill)` called `GetHeroWithHighestSkill(null, ...)`, which reads `party.MemberRoster` and throws. | Null fallback through a throwing helper | `party?.EffectiveSurgeon ?? helper(party)` looked null-safe; the fallback takes the same null. | Null party returns null before the fallback. |
| 4 | MEDIUM | The feature doc's in-game steps asked the tester to search the site of his own battle, which the engine never creates (`CanMapEventCreateWreckage` rejects `IsPlayerMapEvent`, :551), and did not require a kingdom (a kingdomless clan has no desertion rule). | Doc claim not read against the engine | The steps were written from the feature, not from the code that creates the precondition. | Steps rewritten from :551 and `DesertionRecruitGuard.TryOwner`. |
| 5 | LOW | Transpiler lookups could be null (name-only lookup of `GetHeroWithHighestSkill`), and `CodeInstruction.Calls(null)` throws instead of soft-failing; the fault log said "keeping vanilla's answer" where vanilla was skipped; seven reflection sites and five patch targets were not catalogued. | Gate and catalogue gaps | Routine items a first wave at tier 1 does not cover. | Fixed in this change: explicit parameter types, null guards, `Fault(vanillaRuns)`, Category B rows, snapshot regenerated. |

## Root-cause pattern

Findings 1 and 2 share one cause: a new value enters vanilla code that vanilla's own callers never produce. Finding 1 is a count of 1 into a formula built for 2 or more; finding 2 is an empty draw into a results menu that needs a line. This repeats the #1430 lesson ("A value a transpiler hands back into vanilla's control flow can hit vanilla's sentinel", `lessons/harmony-il.md`), where a planner returned 0 into vanilla's "target full" branch. That lesson names special values (0, -1, null, empty) but not the low end of a range vanilla never reaches.

## Why each agent missed these

- **The builder:** tested the rules (the cap never exceeds the pool) and the binding, but traced no value from the cap through `GetEffectiveTroopCountToRecover`.
- **Lens 5 and Lens 2** found findings 1 and 2. Gemini found them too, plus findings 3, 4 and part of 5.
- **Second wave (Lenses 1, 3, 4, 6)** ran on the fixed code. Lens 3 found no cost. Lens 6 turned the condition prefix into a postfix that only narrows vanilla's answer. Lens 4 found that `Draw_WeighsEachTypeByItsCount` passed for a draw that ignores counts, and named four engine-free boundary tests. Lens 1 found the empty-draw branch untested and a wrong "Missing:" text on the new reflection rows. All were applied before the commit.
- **Not caught by any lens until Gemini:** finding 3 (`Surgeon(null)`) and finding 4 (the in-game steps).

## Feedback memories to codify

None new. The lessons entry in `docs/reviews/lessons/harmony-il.md` widens the #1430 rule to cover a cap or clamp that moves a vanilla input outside the range vanilla produces.
