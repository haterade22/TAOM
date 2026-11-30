# Wreckage Recovery

## Overview

After a battle, the player can search the battle site. One possible result is "recover troops": wounded survivors who join the party. TAOM limits that result to the wounded the party can keep, no more of each troop than fell wounded, and lets the party's surgeon decide how many survive.

## Why This Exists

- **Vanilla behavior (v1.5.7):** `BattleWreckageCampaignBehavior.ApplyRecoverTroopsReward` builds a list of troop types from the wounded and the dead of both sides, then picks random elements of that list without reading how many of each fell. `RecoverTroopsCondition` passes when only dead troops qualify. The found count is rolled (2-5, 5-10 or 10-15 by wreckage size) with no reference to the wounded. The skill check uses the party member with the highest Medicine, not `MobileParty.EffectiveSurgeon`.
- **TAOM requirement:** a Gondor party that searches a battle against Isengard must not receive Uruk-hai; the dead stay dead; and the troops a party takes in after a battle follow the same rule as prisoners, volunteers and mercenaries.
- **Without this feature:** other-side troops join through `PartyScreenHelper.OpenScreenAsReceiveTroops`, a path no TAOM recruitment gate sees. With alignment desertion on they leave on the next daily tick; with it off they stay.

## Architecture

### Design Challenge

The whole result is private to `BattleWreckageCampaignBehavior`, and `GameMenu.SwitchToMenu` runs the decision menu's init before `CalculateAndShowRecoverTroopsDecision` returns, so a postfix on that method would come too late to cap the count the menu shows.

### Solution Approach

One Harmony category, `Patch178_WreckageRecovery` (GameInit), declared by `WreckageRecoveryModule`:

| Patch | Target (private, v1.5.7) | What it does |
|---|---|---|
| `Patch178_RecoverCondition` | `RecoverTroopsCondition(BattleWreckage)` | Postfix: narrows vanilla's true to at least two recoverable wounded, so vanilla otherwise picks another result |
| `Patch178_RecoverRollCap` | `CalculateAndShowRecoverTroopsDecision()` | Transpiler: caps the `MBRandom.RandomInt(min, max)` roll at the recoverable wounded |
| `Patch178_RecoverSurgeon` | `GetEffectiveTroopCountToRecover(int)` | Transpiler: swaps `MobilePartyHelper.GetHeroWithHighestSkill` for the party surgeon |
| `Patch178_RecoverReward` | `ApplyRecoverTroopsReward()` | Prefix, replaces vanilla: draws from the pool without replacement, Medicine XP to the surgeon |
| `Patch178_RecoverMenuText` | `game_menu_recover_troops_decision_init(MenuCallbackArgs)` | Postfix: the decision text names the surgeon |

The rules are pure and tested in `WreckageRecoveryRules`. A troop is recoverable when it is wounded (a dead roster is never read), not a hero, at or below vanilla's tier limit, and `IDesertionRecruitGuard.WouldDesertFromParty(MainParty, troop)` is false. The same troop in both sides' rosters is one entry, with the counts summed. The guard is the rule prisoner recruitment, volunteers and tavern mercenaries use, so with alignment desertion off, other-side wounded can still join, as other-side prisoners can be recruited.

The surgeon is `MobileParty.EffectiveSurgeon`: the assigned surgeon while that hero is in the party, otherwise the leader. With no surgeon assigned, the player's own Medicine decides, as in every other healing path; vanilla used the best healer in the party.

### Co-op

BannerlordCoop prefixes `BattleWreckageCampaignBehavior.RegisterEvents` to return false (`GameInterface/Services/CampaignService/Patches/BattleWreckageCampaignBehaviorPatches.cs`), so no wreckage exists in co-op and these patches never run there.

## Configuration

None. No setting, no data file, no save data.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/WreckageRecovery/WreckageRecoveryRules.cs` | The pool, the cap and the draw |
| `Main/Features/WreckageRecovery/WreckageRecoveryModule.cs` | Feature module and patch category |
| `Main/Features/WreckageRecovery/Hooks/WreckageRecoveryAccess.cs` | Engine boundary: private members, the surgeon, the roll cap |
| `Main/Features/WreckageRecovery/Hooks/Patch178_RecoverTroops.cs` | Condition postfix, reward prefix, menu text postfix |
| `Main/Features/WreckageRecovery/Hooks/Patch178_RecoverTranspilers.cs` | Roll cap and surgeon transpilers |

## Dependencies

- `IDesertionRecruitGuard` (AlignmentDesertion): whether a troop would desert the main party

## Tests

- `TAOM.Tests/Features/WreckageRecovery/WreckageRecoveryRulesTests.cs`: wounded only, tier limit, heroes, deserters, merged sides, the cap, the draw without replacement
- `TAOM.Tests/Features/WreckageRecovery/WreckageRecoveryBindingTests.cs`: the private members, the `wreckage` parameter name, each transpiler's single anchor, its soft-fail on zero or two anchors and its second pass, the category applied to the installed engine, and the module wiring

## How to verify in game

**Preconditions:** single player, the player's clan in a Free Peoples kingdom (a kingdomless clan has no desertion rule, so nothing is filtered), alignment desertion on (the default). Medicine 150 or more on the surgeon shows every survivor as saved. The engine makes a battle site only from a field battle the player is not in (`CanMapEventCreateWreckage`, v1.5.7 :551), so the test needs a battle between AI parties.

1. Find a battle site left by a field battle between a Free and an Evil AI party, move onto it and choose to investigate it. Repeat on new sites until the result is "recover troops". The decision text names your surgeon ("As your party's surgeon, ..."), and the number found is no more than the wounded of your own side's alignment.
2. Assign a companion with some Medicine as the party's surgeon and repeat step 1: the text names that companion instead of "you". Accept and wait. The "Recovered Troops" screen offers only troops of your own alignment side, and the log has `[Check] id=taom.wreckage-recovery.reward result=pass recovered=<n> recoverable=<m>` with `n <= m`.
3. A site where fewer than two wounded of your side fell never offers "recover troops".

An empty draw (the pool shrank after you accepted) writes `result=skip` and the results say "nothing of value"; this branch is hard to reach on purpose and is not in the steps above. A failed patch writes `[Swallowed] feature=WreckageRecovery site=<site>`; a transpiler that did not find its anchor logs `[WreckageRecovery] <site>: ...; that part keeps vanilla's behaviour`.

## Changelog

- 2026-11-28: added (#1644).

## GitHub Issue

- **Issue:** #1644: [Battle wreckage troop recovery revives the dead and recruits the other side](https://github.com/haterade22/TAOM/issues/1644)
- **Status:** Open
