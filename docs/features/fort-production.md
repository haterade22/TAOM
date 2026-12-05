# Fort Production

## Overview

Two levers change how much a village makes each day. A castle's villages get a bonus while the castle has a real garrison and is not under siege. Four cultures get production feats by owner clan culture: Gondor food, Rohan horses, Isengard war goods, Mordor food and war goods. Both levers act inside `TaomVillageProductionModel`, on the daily production number the engine already computes.

## Why This Exists

- **Vanilla behavior:** a village's daily output depends on its type, hearth level, roads and culture feats. A castle village makes the same as a town village.
- **TAOM requirement:** castles and towns should be comparable in value, and the kingdoms should differ in what their land produces (Rohan horses, Gondor food, Isengard iron and wood, Mordor both). Decisions are in `docs/reviews/garrison-siege-ai-2026-12-02.md` and issue #1689.
- **Without this feature:** a median castle's village value is below a median town's, and no feat gives a kingdom of ours a horse, food or war-goods identity (Mordor and Gundabad had grain bonuses).

The research is summed up in the [review page](../reviews/garrison-siege-ai-2026-12-02.md). Its main finding: castle village goods never reach the castle. They become the owner clan's gold and the trade-bound town's market stock, so the castle bonus changes income and town markets, not castle food or siege length.

## Architecture

### Design Challenge

The production model returns an `ExplainedNumber`. Both levers must add factors to it (factors add, they do not multiply), the model body must stay a boundary conversion plus direct delegates (gamemodels.md rule 4), and the service must not see sealed TaleWorlds types (ADR-007).

### Solution Approach

`TaomVillageProductionModel.CalculateDailyProductionAmount` calls the base model, passes the item's class to the culture feat service, then passes a `BoundFortFacts` (a readonly struct, no allocation) to `FortProductionService.ApplyCastleVillageBonus`.

- `BoundFortFacts` holds three facts about the village's bound settlement: castle, garrison men, under siege. Reads use `?.` because engine getters can dereference null.
- The item class (`Food`, `Horses`, `WarGoods`, `Other`) comes from `VillageProductionClassifier.Classify(item)`. Food is any item whose `ItemCategory.Properties` is `BonusToFoodStores` (grain, fish, meat, cheese, butter, grape, olives, date fruit, beer; `DefaultItemCategories.cs:349-356, 370`). Livestock (cow, sheep, hog) has property `None` (`DefaultItemCategories.cs:377-379`), so it is `Other`. Horses are the category ids `horse`, `war_horse`, `noble_horse` and `sumpter_horse`. War goods are `iron` and `hardwood` (the C# member `Wood` has id `hardwood`, `DefaultItemCategories.cs:294`).
- The castle bonus applies when `enabled`, the bound settlement is a castle, it is not under siege, and its garrison has at least `castleMinGarrisonMen` men. It adds `castleVillageBonus` as a factor, so it stacks additively with roads and feats: Erebor +0.1 and a castle +0.25 is 1.35 times base, not 1.375.
- There is no "base is positive" gate. `AddFactor` computes `base + base * factor`, so a zero or NaN base stays zero or NaN with or without the gate. No test could tell the two apart.

Feats stay feats because the player-facing text lives on the culture and one XML line undoes each. The castle bonus is not a culture property, so it is config.

### Component Diagram

```
fort_production.json            taom_spcultures.xml / spcultures.xslt
        |                                   |
FortProductionConfigProvider        culture feat ids
        |                                   |
FortProductionService           CulturalFeatsService
   (castle bonus)               (ApplyVillageProductionFeats)
        \                                  /
         TaomVillageProductionModel (engine reads at the boundary)
                      |
        DefaultVillageProductionCalculatorModel
```

## Configuration

### Config File: `Main/_Module/ModuleData/configs/fort_production.json`

| Field | Type | Description |
|-------|------|-------------|
| `enabled` | bool | Master switch for the castle bonus. |
| `castleVillageBonus` | float, finite, 0 to 2 | Factor added to a castle village's daily production. |
| `castleMinGarrisonMen` | int, 0 to 5000 | Men the bound castle's garrison needs before the bonus applies. |

An invalid value reverts to its default with a warning, and one summary warning follows. The provider is a singleton: edit the file, then restart Bannerlord.

### Current Values

| Field | Value | Note |
|-------|-------|------|
| `enabled` | true | |
| `castleVillageBonus` | 0.25 | The median castle's village gold value against the median town's: 0.77 for the map and 0.62 for Gondor with no bonus, 0.95 and 0.75 at +25 percent, 1.05 and 0.84 at +40 (`python tools/sim/siege_ai/settlement_values.py --all --out-dir <dir> --castle-bonus <x>`, column `gold_value`, 2026-12-02). At +40 percent the median castle earns more than the median town. |
| `castleMinGarrisonMen` | 50 | "Has a garrison" is a real garrison, not one man. |

### Kingdom production feats

By owner clan culture. Factors add with Erebor, Gundabad and the vanilla Khuzait feats.

| Culture | Feat id | Effect |
|---------|---------|--------|
| Gondor | `taom_gondor_food_production` | Food +15% |
| Rohan | `taom_rohan_horse_production` | Horses +15% |
| Isengard | `taom_isengard_war_production` | War goods (iron, wood) +40% |
| Mordor | `taom_mordor_food_war_production` | Food and war goods +15%, replaces Nurn Farmlands (grain +20%, `taom_mordor_grain_production`) |

Rhun gets no new trait: the vanilla Khuzait feat already gives +25 percent to horses, mules, cows and sheep (`DefaultCulturalFeats.cs:126`, in the CharacterDevelopment folder). Erebor and Gundabad are unchanged.

The Gondor, Isengard and Mordor feats are listed in `taom_spcultures.xml`. Rohan is the `vlandia` culture rewritten by `spcultures.xslt`, so its feat id is in the XSLT block that replaces the vanilla feats.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/CulturalFeats/Models/TaomVillageProductionModel.cs` | The model override: base, feats, castle bonus |
| `Main/Features/FortProduction/BoundFortFacts.cs` | Boundary read of a village's bound fort |
| `Main/Features/FortProduction/FortProductionService.cs` | Castle bonus rule |
| `Main/Features/FortProduction/FortProductionConfigProvider.cs` | Config load and range validation |
| `Main/Features/FortProduction/FortProductionIoC.cs` | Container registration |
| `Main/Features/CulturalFeats/VillageProductionClassifier.cs` | Category id to item class |
| `Main/Features/CulturalFeats/CulturalFeatsService.cs` | `ApplyVillageProductionFeats` |
| `Main/_Module/ModuleData/configs/fort_production.json` | Config |
| `Main/Features/FortProduction/Cheats/ClanIncomeCheats.cs`, `ClanIncomeReport.cs` | `taom.print_clan_income` (read-only): the engine reads and the report |
| `Main/Features/FortProduction/Cheats/VillageOutputCheats.cs`, `VillageOutputReport.cs` | `taom.print_village_output` (read-only): each village's output from the production model, and the report |

## Dependencies

- `ICulturalFeatsService` (CulturalFeats): feat dispatch by culture adapter.
- `IFortProductionConfigProvider`, `IPathService`, `IModLogger` (Core): config load and warnings.

## Tests

- `TAOM.Tests/Features/FortProduction/FortProductionServiceTests.cs`: the castle bonus gates (castle, siege, garrison boundary at the minimum, disabled) and that factors add.
- `TAOM.Tests/Features/FortProduction/FortProductionWiringTests.cs`: the fort facts and the item class read from real engine objects (castle, town, siege, garrison men, food property), the model's call order, the `SubModule.cs` argument, the `IoC.cs` call and the container resolve.
- `TAOM.Tests/Features/FortProduction/FortProductionConfigProviderTests.cs`: defaults, malformed JSON, NaN, infinity, below and above range for the bonus and the garrison minimum, range edges kept, and the shipped file passing its own validator without a warning.
- `TAOM.Tests/Features/FortProduction/ProductionFeatDataTests.cs`: the feat ids in `taom_spcultures.xml`, Nurn Farmlands gone, and an XSLT transform check that Rohan gets its feat while Khuzait keeps its vanilla animal feat.
- `TAOM.Tests/Features/CulturalFeats/VillageProductionClassifierTests.cs`: category id to class.
- `TAOM.Tests/Features/CulturalFeats/CulturalFeatsServiceTests.cs`: each kingdom feat applies to its classes only, Mordor grain gets the food factor once, factors add.
- `TAOM.Tests/Features/FortProduction/VillageOutputReportTests.cs`: the off counts and their sum, the value split and the bonus share, medians, cultures, the trade towns and their cap, the filter, non-finite values and the command's wiring. `FortProductionFactorTests.cs`: the castle factor without the engine.
- `TAOM.Tests/Features/FortProduction/ClanIncomeReportTests.cs`: the group of a clan, medians of odd, even and empty groups, the ratio and its guards, the `[ClanIncome]` line as a whole string in another culture, and the command's binding.

## How to verify in game

**Preconditions:** a campaign, and a restart after editing the JSON.

1. `taom.print_village_output` (unattended: `run_scenario.py --kind campaign-load --save <save> --days 1 --after-command taom.print_village_output`). Pass: the `output over base` line shows castle villages with the bonus about 0.25 above castle villages without it. Town villages carry other factors (x1.11), so they are no baseline. Passed on 2026-12-05 (run `20261204-231445`, day 100: x1.31 against x1.05, the bonus 10.5 percent of all village output). `taom.print_town_ledger` cannot show this: it has one `VillagerDelivery` total per town and names no village (run `20261204-215637`).
2. Besiege the castle: its villages' output returns to the base rate while the siege lasts. A person has to look.
3. Culture page: the four feat names show under their cultures (`Granaries of the South`, `Horse Herds of the Mark`, `Forges of Isengard`, `Forges and Farmlands`). UNVERIFIED that the page lists feats.
4. An unattended campaign of 200 to 250 days. Pass: no town at zero gold, at most 5 percent of castle villages with no trade bound, and castle-only AI clans' median daily income at most 110 percent of town-owning clans' (an overshoot). Below that the income ratio is information, not a pass line (decision `d-20261204212210-f910`, 2026-12-04). `taom.print_clan_income` prints all three, read-only. On a save of day 200: `python tools/run_scenario.py --kind campaign-load --save <file.sav> --days 1 --command "taom.print_clan_income"` (a `taom.*` command needs `cheat_mode = 1` in `engine_config.txt`), then read the `[ClanIncome]` line in the run's log. It counts the AI clans of a realm, not mercenaries in service or a player's clan. `ratio` uses the clan screen's income (`ClanFinanceModel.CalculateClanIncome` without withdrawals, so no expenses), which also holds the realm's support for a clan under 30,000 gold and the Realms tribute; both follow the clan's gold, not its fiefs. `fief_ratio` uses the fief income alone (tax, tariffs, projects and villages, `RealmsCampaign.FiefIncome`), which is what the castle bonus moves; read both. First run, 2026-12-04, day 200 of a 200-day campaign: `ratio` 0.21 and `fief_ratio` 0.19; no town at zero gold; 3 of 461 castle villages with no trade bound, so it passes. The bonus was sized on village goods, where the median castle reaches 0.95 of the median town, and a town's lord also takes the town's tax and tariffs, which a castle has no match for. No village bonus closes that gap, and the maintainer's order is town above castle, so the economy stays as it is and the testers are asked whether castles feel weak (`docs/reviews/garrison-siege-ai-2026-12-02.md`, "Day 200 of B5").

## Consequences measured

The second and third order effects of the bonus and the traits, two outside consequence ledgers and an A/B pair of runs are in
[fort-production-consequences-2026-12-05.md](../reviews/fort-production-consequences-2026-12-05.md). In short: the bonus is
10.5 percent of all village output (11.8 percent more than without it) and adds about 14 percent to what the measured towns pay villagers; no town reached zero gold with
it on or off; the drain that empties towns is trade (#393), not the bonus; castle-only clans stay at 0.19 of town clans' income.
No value changed.

## How to change a feat magnitude

1. Edit the `EffectBonus` and the `{=KEY}` description percentage in `TaomCulturalFeats.cs` together.
2. Update the mirrored value in `CulturalFeatsServiceTests.EnsureFeatsInitialised`.
3. Run `/localize` for the English row; an English edit stales the other languages.

Undo of a feat: remove its `<feat>` line from the culture in `taom_spcultures.xml` (Rohan: `spcultures.xslt`). Undo of the castle bonus: `castleVillageBonus: 0`, then restart.

## Performance

`VillagerCampaignBehavior` asks each village for its warehouse capacity every hour (`VillagerCampaignBehavior.cs:147`), and `Village.GetWarehouseCapacity` calls `CalculateDailyProductionAmount` once per item (`Village.cs:253`). A random roll ends 85 percent of those checks first (`:133`), so with 804 villages and 2 to 9 items each that is about 250 to 1,050 calls per campaign hour, at most about 25,000 a day (`docs/reviews/garrison-siege-ai-2026-12-02.md`, Runtime cost). Per call the feature adds one `BoundFortFacts` struct, which allocates nothing, a string switch in the classifier, and one config read through the provider's cached `Lazy`, so the load happens once. The `CultureFeatAdapter` that `FromOrNull` allocates on each call was there before this feature.

## Changelog

- 2026-12-02: castle village bonus and the four kingdom production feats added; Nurn Farmlands removed.
- 2026-12-04: `taom.print_clan_income`, which counts the signals of step 4 of "How to verify in game".
- 2026-12-04: the income ratio of castle-only clans became information, not a pass line: on day 200 it was 0.21, because a castle has no tax or tariffs to match a town's.
- 2026-12-05: `taom.print_village_output`, which reads each village's output from the production model and splits out the castle bonus; check 1 now uses it.
- 2026-12-05: check 1 passed (run `20261204-231445`), and an A/B pair with the bonus off (`20261204-231915`) measured its effect on towns and clans; see "Consequences measured".

## GitHub Issue

- **Issue:** #1689: castle and kingdom production
- **Status:** Open
