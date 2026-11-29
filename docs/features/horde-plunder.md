# Horde Plunder

## Overview

Gundabad, the Misty Mountain Orcs, the Goblins (culture `goblin`) and Blue Craig live off plunder. When a party of one
of these cultures raids a village, it takes twice the gold and loot, carries off 20 extra grain when the village is
looted, and its player earns twice the special resource per raid (War Spoils in these realms). AI lords of these four kingdoms also score raid targets 1.5 times higher, so they
choose raids more often.

## Why This Exists

- **Vanilla behavior:** a raid pays every realm alike: 4 gold per lost hearth to the raid leader, a 50% keep chance on
  each drawn item, the village's production goods and a common-loot roll, all scaled by one loot multiplier (1 plus
  the army leader's Mercy trait effect). TAOM's special resources paid a flat `per_raid="100"`, the same War Spoils
  rate Mordor, Isengard and Dol Guldur get.
- **TAOM requirement:** the northern orc and goblin realms should feed their armies by raiding (maintainer request
  #1645, 2026-11-28). The maintainer chose no new upkeep penalty: the existing Gundabad wage (+10%), Misty Mountain
  food consumption (+15%) and Goblin food consumption (+20%, `taom_goblin_food_consumption`, which Blue Craig shares)
  feats stay the only downside.
- **Without this feature:** nothing in the reward or the AI pushes these realms to raid more than any other faction.

## Architecture

### Design Challenge

The engine has one loot multiplier, read four ways in `RaidEventComponent.Update` (v1.5.7): village gold (:347,
hearth lost x `GoldRewardForEachLostHearth` x m, paid to the attacker leader's hero), the keep chance of each drawn
item (:420, 0.5 x m with the drawing party's m, so m of 2 or more keeps every drawn item), the production goods (:445,
linear in m) and the common-loot roll (:464, 0.25 x m per lost hearth, grain is in its pool). `GoldRewardForEachLostHearth`
is a property with no party, so gold cannot be scaled per culture apart from the rest. Food from a raid depends on
the village's goods, so a reliable food bonus needs its own grant.

### Solution Approach

One config file and one service (`HordePlunderService`) own four levers, each on an existing extension point:

| Lever | Extension point | Key |
|---|---|---|
| Loot (gold, items, goods, common loot) | `TaomRaidModel.GetRaidLootMultiplier` multiplies vanilla's value before the career `RaidLoot` passive | receiving party's culture, resolved by `CultureFeatAdapter.ResolvePartyCulture` (leader hero first) |
| Grain | `HordePlunderBehavior` on `RaidCompletedEvent` adds `DefaultItems.Grain` to the attacker leader party | same culture; only when the attacker won and the village is Looted (#770, #774) |
| Special resource | `SpecialResourceService.RaidPay` multiplies `per_raid` of whichever resource the hero earns (War Spoils in these realms; a horde-culture player serving another realm gets that realm's resource doubled) | the earning hero's culture; other cultures on the same resource keep the flat rate |
| AI raid desire | `ArmyTargetingService.ApplyTargetScoreModifiers`, `Raider` case | kingdom (`MapFaction.StringId`); a zero or non-finite base score returns unchanged |

The service answers "no bonus" (factor 1, zero grain) unless the master switch is on, the side switch for the party
is on, and the culture or kingdom is listed. A party a human player drives (`IPlayerControlQuery.OfParty`, a co-op
guest's included) counts as the player's; every other party counts as AI. Special resources are earned by players
only, so they follow the player switch. The grain message shows only on the local player's own party.

The raider factor sits before the strategic-AI master switch: it is this feature's own trait, gated by its own
switches, and vanilla still decides reach (`GetDistanceScoreForRaiding` zeroes raiders past 5 town gaps).

### Known limit

Vanilla AI does not choose a raid when its food lasts fewer days than the global
`MobilePartyAIModel.NeededFoodsInDaysThresholdForRaid` (`AiMilitaryBehavior.GetFoodScoreForActionType`). A starving AI
orc party therefore still does not choose to raid. Changing that needs a per-party hook and is out of scope.

### Component Diagram

```
configs/horde_plunder.json        MCM World/Horde Plunder
        |                                  |
HordePlunderConfigProvider    HordePlunderSettingsProvider
         \                               /
               HordePlunderService
      /            |             |              \
TaomRaidModel  HordePlunder  SpecialResource  ArmyTargeting
(loot)         Behavior      Service          Service
               (grain)       (War Spoils)     (raid score)
```

## Configuration

### Config File: `Main/_Module/ModuleData/configs/horde_plunder.json`

| Field | Type | Description |
|-------|------|-------------|
| `Enabled`, `ApplyToPlayer`, `ApplyToAi` | bool | Used only when MCM is not loaded; with MCM the three switches start on |
| `Cultures.<id>.LootMultiplier` | float, 1 to 10 | Factor on the engine's raid loot multiplier |
| `Cultures.<id>.FoodPerRaid` | int, 0 to 500 | Grain added when the raid loots the village |
| `Cultures.<id>.ResourceRaidMultiplier` | float, 1 to 10 | Factor on the special resource's `per_raid` |
| `KingdomRaidScoreMultipliers.<id>` | float, 1 to 10 | Factor on the kingdom's AI raid target score |

A value outside its range, NaN or infinite reverts to no bonus with a warning; a bad kingdom factor drops its row. A
missing file lists nothing, so the feature is inert. The provider is a singleton: an edit needs a game restart.

### Current Values

| Culture and kingdom | Loot | Grain | War Spoils | AI raid score |
|---|---|---|---|---|
| `gundabad`, `mistymountainorcs`, `goblin`, `bluecraig` | x2 | +20 | x2 (100 to 200) | x1.5 |

Loot x2 is the point where every drawn item is kept, so for these cultures the career `RaidLoot` passive adds nothing to
drawn items; it still raises the gold, the production goods and the common-loot roll. These are the first proposal; tune them after the in-game check.
Blue Craig sits on a closed land-navigation island (army-targeting.md), so its raid score factor rarely matters.

### MCM

World/Horde Plunder: Enable Horde Plunder, Apply To Player, Apply To AI Lords (all on by default, live, no restart).

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/HordePlunder/HordePlunderService.cs` | Every decision |
| `Main/Features/HordePlunder/HordePlunderConfig.cs`, `HordePlunderConfigProvider.cs` | Config and its validation |
| `Main/Features/HordePlunder/HordePlunderSettingsProvider.cs` | MCM over JSON, read on the raid hot path |
| `Main/Features/HordePlunder/Hooks/HordePlunderBehavior.cs` | The grain grant on `RaidCompletedEvent` |
| `Main/Features/HordePlunder/HordePlunderModule.cs`, `HordePlunderIoC.cs` | Wiring |
| `Main/Features/CulturalFeats/Models/TaomRaidModel.cs` | Loot factor |
| `Main/Features/SpecialResources/SpecialResourceService.cs` | `RaidPay` |
| `Main/Features/ArmyTargeting/ArmyTargetingService.cs` | `Raider` case |
| `Main/_Module/ModuleData/configs/horde_plunder.json` | Configuration data |

## Dependencies

- `ICoopSessionProvider`: the grain grant writes a saved roster, so it runs on the authority only.
- `IOutcomeLog`: the `taom.horde-plunder.food-grant` check line.

## Tests

- `TAOM.Tests/Features/HordePlunder/HordePlunderServiceTests.cs`: every switch, listed and unlisted keys, the raid
  food decision, NaN and negative base multipliers.
- `TAOM.Tests/Features/HordePlunder/HordePlunderConfigProviderTests.cs`: one test per validation rule.
- `TAOM.Tests/Features/HordePlunder/HordePlunderShippedConfigTests.cs`: every shipped key is a live culture or kingdom,
  the file loads with no warning, all four realms carry a bonus.
- `TAOM.Tests/Features/ArmyTargeting/HordePlunderRaiderScoreTests.cs` and
  `TAOM.Tests/Features/SpecialResources/SpecialResourceHordePlunderTests.cs`: the two consumers.
- `TAOM.Tests/Features/HordePlunder/HordePlunderWiringTests.cs`: the production registrations inject the optional
  service into both consumers.
- `CampaignHotPathSettingsProvidersTests`: the settings provider reads MCM through, and resolves from a container.

## How to verify in game

**Preconditions:** a Gundabad (or Misty Mountain Orcs, Goblins, Blue Craig) character at war with a realm that has
villages; MCM Horde Plunder on.

1. Raid a village to the end. The game shows "Your horde carries off 20 grain from the burning village." and the log
   has `[Check] id=taom.horde-plunder.food-grant result=pass culture=<id> grain=20 player=True`.
2. Compare the plunder gold message and the `[SpecRes] RAID: +200 War Spoils` log line with a raid by a non-horde
   character (+100). Gold per hearth doubles; only a person can compare the loot screen.
3. Over 30 in-game days, count AI raids by these realms against a save with Apply To AI Lords off. Only a person can
   judge the raid count; no log line counts it.

## Changelog

- 2026-11-28 (#1645): first version.

## GitHub Issue

- **Issue:** #1645: [Horde Plunder: orc and goblin realms gain more from raids, and raid more](https://github.com/haterade22/TAOM/issues/1645)
- **Status:** Closed 2026-11-28 (merged at 0ca90eacc); in-game check owed (`triage-needs-ingame`)
