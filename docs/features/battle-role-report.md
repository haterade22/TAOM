# Battle Role Report

## Overview

A button "Roles" on the engine's battle board ([#1726](https://github.com/haterade22/TAOM/issues/1726)). A press covers the two troop lists with a report of how the troop roles did: the best role, weight and troop of each side, how often each role effect landed and who landed it, and one row for each role and each weight. A second press ("Troops") takes it away. It only reads and counts; no battle changes by it.

## Why This Exists

- **Vanilla behavior:** the board shows one line for each troop type of each party, with the men who stand, the kills, the dead, the wounded and the routed.
- **TAOM requirement:** roles ([troop-roles.md](troop-roles.md)) and their effects ([role-effects.md](role-effects.md)) decide battles, and a player wants to see after the fight which of them did.
- **Without this feature:** a player must add up forty troop lines in his head, and he never sees how often a puncture or a suppressing arrow landed.

## What a player sees

| Part | Content |
|---|---|
| Four cards | Best role, best weight, best troop, each with its score, and the most used effect with its count |
| Ten effects | One picture and a count for each `EffectMark`. The hover lists the five roles that used it most |
| Role rows | Men who stand, kills, uses, dead, wounded, routed, score; best score first. A last row "No role" holds the men whose troop has none |
| Weight rows | The same columns without uses, in the order light to colossal, without heroes |

The board is one screen for four cases, and the report is on all of them: the Tab view in a battle, the result, a battle to which the player only sends troops, and Custom Battle. Where no battle was fought on the field, nothing was counted, so the effects, the uses and the fourth card are hidden.

## The score

`100 * (K + 0.25 S + 25 a) / (N + 25)`

`K` is the kills of the group, `S` its men who still stand, `N` its men, and `a` the same value for the whole side, `(K + 0.25 S) / N` of the side. In words: kills, and a quarter for each man who still stands, for 100 men of the group, pulled toward the side's average as if 25 average men stood with the group.

- The pull is there because a small group wins every plain average: three archers with fifteen kills would be the best role of each battle.
- A group can be best only with 5 men or more and with a kill or a loss (`BattleRoleReportBuilder.IsEligible`).
- Heroes, the functions `captain` and `commander`, and men without a role have a row and a score and are never best. A hero's kills would decide the card.
- Two equal scores: more kills, then more men, then the order of the enum (for troops the name).
- One troop in two parties counts as one, by its name and its function.

## What counts as a use

One hit whose effect the victim got. The rule is the same for all ten effects, so a role's uses are the sum over its effects, and a berserker's axe that leaves a bleed and a dent counts two.

| Counts | Does not count |
|---|---|
| A new effect, and a hit that renews or raises a running one | A hit that a stronger running effect refuses |
| A knockdown that a chariot's wheels gave, a won stun | A lost roll, and a man who is calm after Unsteadied |
| | A missile that a shield wall shuts out, a hit on a friend, the health and morale that a running effect takes each second |

`RoleEffectStore.Drain` and `WheelsStore` call `CountUse` on the main thread after the gates and after the stack took the hit. The stun is won on the thread of the blow and counts there. The count goes to the attacker's side and to the function of his troop at that moment.

## Architecture

```
hit hooks -> RoleEffectStore / WheelsStore -> world.CountUse -> TroopRoleRuntime.Uses (RoleUseTable)
engine's ScoreboardBaseVM rows (a man counts once, the engine's own numbers)
        \                                   /
         RoleReportPanel (once a second while open) -> BattleRoleReportBuilder (pure) -> RoleReportSideVM
                                   |
   SPScoreboardRoleReportMixin / CustomBattleScoreboardRoleReportMixin + two prefab inserts into SPScoreboard
```

- The kills and losses come from the engine's board, so the report never disagrees with it. TAOM counts the uses only.
- A mixin names its refresh method, and UIExtenderEx patches it where it is declared. `ScoreboardBaseVM.Tick` is shared, so the two mixins name `OnTick`, which each of the two view models declares. The refresh at the battle's end hangs on the property `IsOver` instead: BannerlordCoop skips `SPScoreboardVM.OnTick` once a simulated battle is over, and an open report would keep the numbers from before the skip.
- `ScoreboardScreenWidget` shows the row of control buttons also without the board, while the player is down. The button sits in a widget that asks for `ShowScoreboard`.
- The panel sits in a widget bound to the mixin's own `TaomRoleReportOpen`, because a widget whose data source is null keeps its default, which is visible.
- The order of the rows changes when the report opens and when the battle ends, not under the reader's eyes.
- The table is zeroed when a battle goes live (`TroopRoleRuntime.GoLive`), so a stun still on its way at the end of a battle cannot count in the next one. The engine takes the board away one frame after the mission is over; the panel keeps no copy for that frame.

## Configuration

None of its own. The button is there while `Enable Troop Roles` is on. With `Enable Role Effects` off no effect acts, so nothing is counted.

## Performance

Estimated, not measured. Closed: UIExtenderEx calls the mixin once for each frame in which the board's view model ticks, and the mixin tests one bool; the prefab's widgets exist while hidden, 20 of them with a small picture that the battle's marks share. Open: one pass over the board's rows a second. In a battle: one interlocked addition for each effect that landed, beside the work that the effect does anyway, and a profile lookup on the main thread. The table has 2 sides, 24 functions and 10 effects of 8 bytes: about 4 KB, one for the process.

## Known limits

- **Men without a role.** A villager or a caravan guard can leave the effects of his race (a goblin's arrow poisons). His effects are not in the counts, because the counts are for each role.
- **Gamepad.** The engine's rows under the open report can still take the focus.
- **Co-op.** Each machine counts the hits of the men it owns (the effects are paid by the victim's owner), so the uses on two machines differ and are not added. The report says "Counted on this machine only." in a co-op session. The kills and losses are the engine's board of that machine.
- **No damage.** Four outside models were asked for a design, and all refused a share of damage. The engine's board has no damage for a troop. A bleed and a poison take health without a blow, and several men can feed one stack, so that health has no one owner; a share without it would be too low for the roles whose work is the wound.
- **No list of the ten best soldiers and no copy on the campaign map.** The board goes away with the battle, and so does the report.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/TroopRoles/Domain/RoleUseTable.cs` | The counts by side, function and effect |
| `Main/Features/TroopRoles/Report/BattleRoleReportBuilder.cs` | The pure builder: sums, score, best groups |
| `Main/Features/TroopRoles/Report/BattleRoleReport.cs`, `ReportTroop.cs` | What goes in and what comes out |
| `Client/Features/TroopRoles/Report/RoleReportPanel.cs` | Open and closed, the refresh, the board's rows read |
| `Client/Features/TroopRoles/Report/RoleReportSideVM.cs`, `RoleReportRowVM.cs`, `RoleReportMarkVM.cs` | The view models; rows stay and numbers change in place |
| `Client/Features/TroopRoles/Report/ScoreboardRoleReportMixins.cs`, `ScoreboardRoleReportPrefabs.cs` | The two mixins, the button and the panel's insert |
| `Main/_Module/GUI/PreFabs/Scoreboard/TaomRoleReport*.xml` | The panel, a side, a row |

## Dependencies

- `TroopRoleRuntime` and `TroopRoleResolver` (TroopRoles): a character's function and weight, in a mission and without one
- `TroopRoleDescriber.EffectMarkName`: an effect's short name is the label before the colon of its trait line, so a translator keeps that colon. The poison has two such lines (missiles and strikes) and takes the effect bar's word "Poisoned"
- `ICoopSessionProvider` (CoopInterop): the co-op sentence

## Tests

- `BattleRoleReportTests`: the score at its borders, who can be best, ties, two parties with one troop, uses
- `RoleUseTableTests`: the counts, two threads, `Clear`
- `ScoreboardRoleReportTests`: both anchors in the installed `SPScoreboard.xml`, each binding on both mixins, the place of the button, nothing built while closed, one refresh a second
- `RoleEffectStoreTests`, `WheelsKnockdownTests`, `RoleEffectHooksTests`: what counts and what does not

## How to verify in game

`tools/ingame_checks/1719.toml` holds the four claims of #1726. Nobody has looked at the screen yet.

1. Custom Battle with archers, pikes, berserkers and a chariot. Hold Tab in the fight, press the right mouse button once for the pointer, and press Roles: the numbers grow once a second.
2. At the result press Roles: the rows sort anew, and the cards name a role, a weight and a troop.
3. A campaign battle with "Send troops": the report has no effects and no uses.
4. Fall in a battle and watch: no Roles button stands on the screen until the board is open.
