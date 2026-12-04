# Garrison Strength

## Overview

A fort's garrison now follows the fort's rank in the realm that holds it. A crown fort holds more men than a key fort, and a key fort more than a standard one, the men cost less to keep, a castle that holds fewer than 60 percent of its limit raises a man a day from its own land (a town two), AI lords take a garrison down only to the number of men that the cheaper pay keeps, and the engine's "ideal garrison" of a realm is spread by rank and nearness to the enemy as well as by prosperity. The same issue caps the size of an AI army at a share of its realm's war parties. One JSON switch turns the garrison half off and one number turns the army half off; the food divisor and the culture traits have switches of their own ("How to switch it off").

The values are in `Main/_Module/ModuleData/configs/garrison_strength.json` (garrisons) and `army_targeting.json` (`ArmyShareOfWarParties`).

## Why This Exists

- **Vanilla behavior:** every fort of a realm gets its garrison from its prosperity and its villages alone (`FactionHelper.SettlementProsperityEffectOnGarrisonSizeConstant`, `SettlementFoodPotentialEffectOnGarrisonSizeConstant`), so a crown fort at the front holds no more men than an inland castle. The engine cuts the list of parties an AI lord may call so that the armies of a realm together hold at most 70 percent of its war parties (`DefaultArmyManagementCalculationModel.cs:163-171`), so one army can be most of a realm.
- **TAOM requirement (#1688, the player report "huge AI armies blitz weak garrisons"):** the realm's crown and key forts, and the forts nearest the enemy, hold more; no AI army is a large part of its realm.
- **Without this feature:** the target ladder ([target-ladder.md](target-ladder.md)) and the siege clock ([siege-clock.md](siege-clock.md)) make an AI realm defend its crown first and make sieges last, and the crown still falls to the first army because its garrison is the same size as every other.

## Architecture

### Design Challenge

Four engine readers compute a fort's ideal garrison, and each multiplies the same helper into its own formula, so the helper is the one place where a fort's weight can enter all of them. The three numbers the player sees (size limit, wage, daily growth) are each a GameModel call. `TaomPartyWageModel` is at its entry point line baseline (190), so its new line cannot add a line. The rank of a fort is the ladder's: a captured crown is a standard fort for the new holder. One rule of the ladder stays out: a realm's only fort is its crown as a target, and keeps its own rank as a garrison. Otherwise a second fort would take the crown bonus back, and up to 110 men of a castle or 220 of a town would desert at the moment of a conquest.

### Solution Approach

One feature folder, `Main/Features/GarrisonStrength/`, one config, one pure service (`GarrisonStrengthService`, plain values), one pure table (`GarrisonWeightTable`), three small engine boundary classes (`GarrisonRankReader`, `GarrisonModelBoundary`, `GarrisonWeights`), one static line class the models call (`GarrisonLines`), one patch category with a postfix and a transpiler (`Patch188_GarrisonStrength` at `ApplyPhase.GameInit`) and one campaign behavior that holds no saved state.

| Rule | Where it acts |
|---|---|
| Size limit by rank | `TaomPartySizeModel.CalculateGarrisonPartySizeLimit`, last line: `GarrisonLines.Limit(settlement, ref result)` |
| Wage relief | `TaomPartyWageModel.GetTotalWage`, wrapped around the argument of its last line: `FreeGarrisonUpkeepLine.Wage(mobileParty, GarrisonLines.Wage(mobileParty, result), CultureText)` |
| Local levy | `TaomSettlementGarrisonModel.CalculateBaseGarrisonChange`, after the Blue Craig growth: `GarrisonLines.Levy(settlement, ref result)` |
| The lords' level | A transpiler on `GarrisonTroopsCampaignBehavior.CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage`, and `TaomSettlementGarrisonModel.FindNumberOfTroopsToTakeFromGarrison` through `GarrisonLines.TakeWish` |
| Strategic weights | A postfix on `FactionHelper.SettlementFoodPotentialEffectOnGarrisonSizeConstant(Settlement)` |
| Army size cap | `TaomArmyManagementModel.CanLordCreateArmy` through `ArmyCapLine` ([army-targeting.md](army-targeting.md)) |

`enabled` is read once, in `GarrisonStrengthModule.InitializeStatics`. When it is false, `GarrisonLines` and the postfix get no boundary, so every line returns at once, and the transpiler writes the engine's own 1.5 back. The service and the boundary do not test the switch.

#### 1. Rank

`TargetLadderService.TierMultiplier` used to decide crown, key or standard inside itself. It now asks `TargetLadderService.TierOf(fortId, viewerId)`, which returns the `FortTier`, and turns it into the weight. The last-fort rule (a realm's only fort is its crown as a target) stays in `TierMultiplier`. The ladder's behavior is the same (`LadderParityTests` and the `TierMultiplier` rows of `TargetLadderServiceTests` are unchanged and pass through `TierOf`). `GarrisonRankReader.Of(fort)` asks it with the fort's current realm (`Settlement.MapFaction`) as the viewer, so Edoras held by Isengard is a standard fort. "Design Challenge" says why the last-fort rule does not reach a garrison.

#### 2. Size limit

`DefaultPartySizeLimitModel.CalculateGarrisonPartySizeLimit` starts at 200 and adds 200 for a town (`DefaultPartySizeLimitModel.cs:172-183`), then the perks and projects. The new line adds a factor, so it multiplies the whole base at the end (`ExplainedNumber.cs`: `_unclampedResultNumber => BaseNumber + BaseNumber * SumOfFactors`). On a town of base 400 the limit is 520 (standard), 600 (key) and 740 (crown); on a castle of base 200 it is 260, 300 and 370. The tooltip names the rank: "Fortress garrison", "Key fortress" or "Crown of the realm".

#### 3. Wage relief

A garrison's total wage gets a factor of -0.45 labelled "Garrison quarters". Factors add (`SumOfFactors`), so the wage is `Base x (1 + sum)`. Erebor's garrison already carries -0.25 (`WageModifierService.ApplyWageModifiers`, an `AddFactor` of `EreborGarrisonBonus`), so its sum becomes -0.70 and it pays 30 percent of the base.

No culture can reach zero or below. `GarrisonStrengthService.WageFactor` reads the sum of factors the number already holds and gives back at most the room above a multiplier of 0.2 (`MinWageMultiplier`, a constant of the service, not a config key):

```
room   = 1 + sum - 0.2
factor = room > 0 ? -min(wageRelief, room) : 0
```

So for every sum the multiplier after the line is at least 0.2 when it was above 0.2 before, and the line adds nothing when it was not. It never raises a wage, and a non-finite sum gives 0. Erebor: room = 1 - 0.25 - 0.2 = 0.55, the relief is the full 0.45 and the multiplier is 0.30. The floor binds only where the other lines already take the multiplier below 0.65. `GarrisonStrengthServiceTests.WageFactor_AnySumOfFactors_LeavesAPositiveMultiplier_UnlessItWasAlreadyThere` sweeps the sum from -3 to 3.

`GetTotalWage` runs often. The line returns at once for a party that is not a garrison (`party.IsGarrison`, one property read) and allocates nothing: the texts are static, the boundary is set once at start and an `ExplainedNumber` is a struct. Where it runs: after the career, AI relief and faction power lines and before `FreeGarrisonUpkeepLine.Wage`, which still zeroes the wage of a realm in `UpkeepFreeGarrisons`.

#### 4. Local levy

`GarrisonRecruitmentCampaignBehavior.OnDailySettlementTick` skips a fort in a map event or a siege (`:60`), then adds `(int)` of the base garrison change as the realm's basic troop (`:97-104`), after `GetBaseGarrisonChangeExplainedNumber` has clamped it by the size room and the wage budget (`:193-208`). The model line adds 1 (castle) or 2 (town) to that number, labelled "Local levy", while all of these hold:

- the garrison has fewer men than 0.6 times its size limit (`NumberOfAllMembers` against `PartySizeLimit`, or the model's limit for a fort with no garrison, which counts as 0 men);
- the fort's food change is above 0, the engine's own rule for auto recruitment (`CanSettlementAutoRecruit`, `:223-228`);
- `Town.GarrisonAutoRecruitmentIsEnabled`, so a player who turned recruitment off pays for no man he did not ask for.

The levy reads the recruitment switch first, then the size limit (`PartySizeLimit`, which the engine caches until the roster changes; a fort with no garrison asks the model), and `Town.FoodChange` only when the first two hold, because each read of it runs the whole food model. The Ready Muster trait of a culture ([cultural-feats.md](cultural-feats.md)) adds its recruit under the same three conditions (`GarrisonModelBoundary.LevyIsOpen`), also when `garrison_strength.json` has `enabled` false: it reads the owner's culture and the share, not the switch. At exactly 0.6 times the limit there is no levy (`ShareEdgeTolerance`, because 0.6f times 350 is a hair above 210).

#### 5. The lords' level

Recruitment fills a garrison up to the engine's pay budget in gold, so men at 55 percent of the wage are 1 / 0.55 = 1.82 times as many. Another engine rule reads the same budget in men. `GarrisonTroopsCampaignBehavior.CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage` (`:492-517`) takes `Round(budget x 1.5)` as a number of men, whatever they cost, and its callers clamp it to 75 to 500 men in a castle and 125 to 750 in a town (`:300-303`, `:374-377`). Two things happen at that number when a lord's party enters a fort of its realm:

- **A lord takes men** down to it, only at a fort of his own clan (`GetNumberOfTroopsToTakeForParty`, `:155`).
- **A lord leaves men** up to it, at every fort of his realm (`GetNumberOfTroopsToLeaveForParty`, `:136`, has no clan test).

Without a correction the lords carry off the men that the wage relief pays for, and the garrisons of the realm stay near their old size. With the correction both directions move: lords take fewer men, and lords of every clan bring more. The second one costs the field parties men (see "Risks").

`KeepFactorTranspiler` writes another constant over the one `ldc.r4 1.5` of that method: `1.5 x MenPerWage`, where `MenPerWage` is `1 / (1 - wageRelief)`. With the shipped 0.45 that is 2.727. The config is read once for each process, so a constant in the IL is enough and no call is added. The engine still takes the smallest of this number, the size limit and the men the fort feeds. A missing or second 1.5, or no `MathF.Round` after it, leaves the method alone, logs one warning and reports the category (`SelfDisables`).

The second reader is `DefaultSettlementGarrisonModel.FindNumberOfTroopsToTakeFromGarrison` (`:38-77`): an AI lord who thinks about a visit wants `(garrison strength / ideal) ^ 1.5` men, so a garrison 1.82 times as large draws him 2.45 times as strongly to empty it. The model divides the engine's answer by `MenPerWage ^ 1.5`.

Two places keep the engine's own number. The wish to bring men to a garrison (`AiVisitSettlementBehavior.cs:614`) compares its strength with `PaymentLimit / AverageWage`, so a lord stops making the trip when the garrison has the old number of men; recruitment and the levy fill the rest. The player's own forts are in none of these rules, except at a fort he has just conquered.

#### 6. Strategic weights

Every engine reader of the ideal garrison multiplies `FactionHelper.SettlementFoodPotentialEffectOnGarrisonSizeConstant` into its own formula (scope: the v1.5.7 dump, all categories):

| Reader | Line | Use of the constant |
|---|---|---|
| `FactionHelper.FindIdealGarrisonStrengthPerWalledCenter` | `FactionHelper.cs:279` | `num6 *= num7`, then into `num4`, `num5` and `num`; the realm's strength is divided by `num4` (`num9`), so the strength half of the formula hands out the same total whatever the weights |
| `ClanVariablesCampaignBehavior.UpdateClanSettlementsPaymentLimit` | `:470` | multiplied into the fief's wage payment limit |
| `GarrisonTroopsCampaignBehavior.CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage` | `:511` | multiplied into the lords' level of the fort (section 5) |
| `AiVisitSettlementBehavior.CalculateBeingSettlementOwnerScores` | `:606` | multiplied into the ideal strength an AI lord compares the garrison with |

`FindIdealGarrisonStrengthPerWalledCenter` has its own callers (`ClanVariablesCampaignBehavior.cs:465`, `GarrisonTroopsCampaignBehavior.cs:495`, `AiVisitSettlementBehavior.cs:576, 609`, `DefaultSettlementGarrisonModel.cs:54`), so the weight reaches them through the realm's per-center number.

The postfix multiplies the result by the fort's weight:

```
raw    = StrategicTerm(exposure in town gaps) ^ weightExponent x (1, weightKey or weightCrown by rank)
weight = raw / mean raw of the realm's forts
```

`TargetLadderService.StrategicTerm` is 3 beside an enemy fort and 1 from 3 town gaps on; `IFortStanding.ExposureInTownGaps(fort, realm)` measures it against every realm at war with the holder. With the shipped numbers an inland standard fort has raw 1, a front standard fort 1.73, an inland crown 1.6 and a front crown 2.77, so at equal exposure crown is above key above standard and a front fort is above an inland one. The mean over the realm is 1 by construction, so the weights move the distribution and leave the level.

`GarrisonWeightTable` holds one table per realm: ids and floats only. `GarrisonStrengthLifecycleBehavior` clears all of them at each daily tick, at each change of owner of a fort (the front moves for third realms too) and when the behavior is built at the start of a campaign. A realm's table is built again at the next read. A clan that changes its realm, a war and a peace clear nothing: the weights follow at the next campaign day. A fort missing from its realm's table, a fort with no realm and an error all give 1.

### Component Diagram

```
garrison_strength.json                  army_targeting.json ArmyShareOfWarParties
        |                                        |
GarrisonStrengthConfigProvider          ArmyTargetingConfigProvider
        |                                        |
GarrisonStrengthService (pure)          ArmySizeCap (pure) <- ArmyCapLine (reads strengths)
   |         |              \                    ^
   |   GarrisonWeightTable   GarrisonRankReader -> TargetLadderService.TierOf
   |         |                  |                 TaomArmyManagementModel.CanLordCreateArmy
GarrisonModelBoundary     GarrisonWeights
        |                       |
GarrisonLines (static)    Patch188 postfix on FactionHelper...SizeConstant
   |      |      |      |
 Limit   Wage   Levy  TakeWish
 (TaomPartySizeModel, TaomPartyWageModel, TaomSettlementGarrisonModel)

GarrisonStrengthService.MenPerWage -> Patch188 transpiler: a constant in GarrisonTroopsCampaignBehavior
```

## Configuration

### Config File: `Main/_Module/ModuleData/configs/garrison_strength.json`

```json
{ "enabled": true,
  "limitBonusStandard": 0.3, "limitBonusKey": 0.5, "limitBonusCrown": 0.85,
  "wageRelief": 0.45,
  "dailyRecruitsCastle": 1, "dailyRecruitsTown": 2, "recruitUpToShareOfLimit": 0.6,
  "weightExponent": 0.5, "weightKey": 1.25, "weightCrown": 1.6 }
```

The compiled defaults are the same numbers with `Enabled` false, so a missing or broken file switches the garrison half off (the provider logs a warning or an error). A test holds the shipped file equal to the compiled defaults, except `enabled`. Every value is validated at load: a bad value reverts that key alone with a warning and one summary warning; NaN and infinity are refused; a value of the wrong type fails the whole parse, which also gives the compiled defaults.

| Key | Range | Meaning |
|---|---|---|
| `enabled` | true or false | The switch for the garrison half |
| `limitBonusStandard`, `limitBonusKey`, `limitBonusCrown` | 0 to 3 | Factor on the garrison size limit by rank; a bonus that falls with the rank reverts the three |
| `wageRelief` | 0 to 0.8 | Factor off a garrison's wage; the multiplier never goes below 0.2. It also sets the lords' level (section 5) |
| `dailyRecruitsCastle`, `dailyRecruitsTown` | whole 0 to 20 | Men the levy adds a day |
| `recruitUpToShareOfLimit` | 0 to 1 | The levy stops at this share of the size limit |
| `weightExponent` | 0 to 2 | Power on the strategic term; 0 ignores exposure |
| `weightKey`, `weightCrown` | 1 to 5 | Rank weight in the raw weight; key above crown reverts both |

The provider is a `Reuse.Singleton`: an edit needs a full application restart, not a new campaign. There is no MCM setting. Everything applies to every garrison, the player's included.

### How to switch it off

| Part | Switch (each needs a restart) |
|---|---|
| Rank bonus, wage relief, levy, lords' level, weights | `"enabled": false` in `garrison_strength.json` |
| Garrison food (30 men eat one food; 20 in the game and up to v2.0.43) | `"garrisonFoodDivisor": 20` in `settlement_food_config.json` |
| Army cap | `"ArmyShareOfWarParties": 1` in `army_targeting.json` |
| Culture traits | Take the `taom_garrison_*` rows out of `taom_spcultures.xml` and `spcultures.xslt` |

`enabled` does not reach the food divisor and the traits. After a switch-off a garrison above its old limit loses a quarter of the surplus each day, at least one man (`DefaultPartyDesertionModel.cs:50-76`).

## What a player sees

- The garrison size tooltip of a fort shows one more line: "Fortress garrison", "Key fortress" or "Crown of the realm".
- The garrison wage tooltip shows "Garrison quarters" with the gold it saves, 45 percent of the base pay.
- The daily garrison change of a castle or town below 60 percent of its limit, with a food surplus and recruitment on, shows "Local levy" +1 (castle) or +2 (town).
- AI realms keep a larger garrison in a crown or front fort than in an inland one, and their lords leave more men in every fort of the realm.
- At its creation an AI army holds at most 40 percent of its realm's war parties, rounded up and never under 2, unless the rest would have less than 1,000 siege strength.

## Kingdoms

The rank numbers above are the same for every realm. On top of them each culture carries garrison traits ([cultural-feats.md](cultural-feats.md) "Garrison traits"), so some kingdoms are harder to manage than others. A trait adds a factor to the same base as the rank bonus: a crown town of a Strong Walls realm has `400 x (1 + 0.85 + 0.15)` men, one of a Few Defenders realm `400 x (1 + 0.85 - 0.15)`, before perks and projects. The tooltips show the trait on its own line (the food of Last Stronghold is part of the line "Siege rations", and its walls have no line), and each faction card that has a bonus list shows it (Shaghana and Abanissa have none).

- **Easy to hold: Gondor, Erebor, Ered Luin (Strong Walls).** A larger garrison for the same wage. Umbar has the same walls and Paid Guards (+15 percent wages), so it is about even.
- **Hard to take: the twelve realms with at most six forts (Last Stronghold).** Rivendell, Lindon, Lothlorien, Isengard, Dol Guldur, Goblin-town, Blue Craig, Cardolan, Rhudaur, Anduin Vale, Angaladh and South Rhovanion. In their homeland the walls count for half as much again and the people eat half in a siege. The garrison keeps the full size of its rank ([siege-clock.md](siege-clock.md) section 8). Rivendell and Lindon have Lean Rations too.
- **Easy to refill, hard to feed: Mordor, Isengard, Gundabad, Dol Guldur, Goblin-town, Moria (Ready Muster, Hungry Garrisons).** One more recruit a day, and 25 percent more food for the men. A food deficit also stops the local levy and the muster, because the levy needs a food change above 0.
- **Cheap to keep, small to start: Mirkwood, Dunland (Few Defenders, Lean Rations).** The garrison limit loses 15 percent of its base, and the garrison eats 20 percent less.
- **Hardest: Arthedain (Few Defenders).** 15 percent of the base fewer men and no other garrison trait in return. Rohan has the same penalty and a recruit a day back.
- **In between: Dale (Ready Muster), Rhun and Dorwinion (Paid Guards), Harad (Paid Guards, Lean Rations), Khand and the Haradrim realms Shaghana and Abanissa (Lean Rations).** Blue Craig has free garrisons already.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/GarrisonStrength/GarrisonStrengthService.cs` | Limit factor, wage factor and floor, levy share, men per wage, raw weight, on plain values |
| `Main/Features/GarrisonStrength/GarrisonWeightTable.cs` | The per-realm table: mean 1, cleared as a whole |
| `Main/Features/GarrisonStrength/GarrisonStrengthConfig.cs`, `GarrisonStrengthConfigProvider.cs`, `IGarrisonStrengthConfigProvider.cs` | Load and range validation |
| `Main/Features/GarrisonStrength/GarrisonRankReader.cs`, `GarrisonModelBoundary.cs`, `GarrisonWeights.cs` | The engine reads: rank, garrison state, realm |
| `Main/Features/GarrisonStrength/Hooks/GarrisonLines.cs` | The calls the models make |
| `Main/Features/GarrisonStrength/Hooks/KeepFactorTranspiler.cs`, `GarrisonTroopsCampaignBehavior_CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage_Patch.cs` | The lords' level |
| `Main/Features/GarrisonStrength/Hooks/FactionHelper_SettlementFoodPotentialEffectOnGarrisonSizeConstant_Patch.cs` | The postfix |
| `Main/Features/GarrisonStrength/GarrisonStrengthLifecycleBehavior.cs` | Clears the tables: each day, at a change of owner, at a campaign start |
| `Main/Features/GarrisonStrength/GarrisonStrengthModule.cs`, `GarrisonStrengthIoC.cs` | Module, `Patch188_GarrisonStrength`, statics |
| `Main/Features/ArmyTargeting/Ladder/TargetLadderService.cs` | `TierOf` |
| `Main/Features/ArmyTargeting/ArmySizeCap.cs`, `ArmyCapLine.cs` | The army cap |
| `Main/Features/CulturalFeats/Models/TaomPartySizeModel.cs`, `TroopProgression/Models/TaomPartyWageModel.cs`, `BattleBalance/Models/TaomSettlementGarrisonModel.cs`, `CulturalFeats/Models/TaomArmyManagementModel.cs` | The model lines |
| `Main/Features/CulturalFeats/GarrisonMusterLine.cs` | The Ready Muster trait's recruit, with the levy's own conditions; works with `enabled` false |
| `Main/Features/CulturalFeats/CulturalFeatsService.cs`, `Main/Features/SettlementFood/Models/TaomSettlementFoodModel.cs` | The size, food and muster traits ([cultural-feats.md](cultural-feats.md)) |
| `tools/ingame_checks/1688.toml` | In-game check manifest |

## Dependencies

- `TargetLadderService` (the rank and the strategic term) and `IFortStanding` (the exposure, from `MapReachAdapter`'s day cache), both in ArmyTargeting.Ladder.
- `IGarrisonStrengthConfigProvider`, `IPathService`, `IModLogger` (Core).
- `Outcomes` (Core.Logging): the two counters and `Swallowed`.

## Tests

- `GarrisonStrengthConfigProviderTests.cs`, `GarrisonStrengthShippedConfigTests.cs`: defaults, broken JSON, wrong types, every range edge, NaN and infinity, the two order rules, one bad key keeping the others, the shipped file equal to the compiled defaults.
- `GarrisonStrengthServiceTests.cs`: limit bonus by rank, the wage factor (Erebor, the floor, a sweep of sums, non-finite), the levy share with the edge at exactly 0.6 and no dependence on `enabled`, the food condition, the raw weight, and the lords' level: `MenPerWage` times the reduced wage is 1.
- `GarrisonStrengthTooltipTests.cs` (needs the game's text manager): the three kinds of tooltip lines.
- `GarrisonWeightTableTests.cs`: mean 1 per realm, rank and front order, two realms read in turn, the clear, a missing fort gives 1.
- `GarrisonWeightsTests.cs`, `GarrisonModelBoundaryTests.cs` (bare engine objects, with the standing and the fort table faked): the factor multiplies the engine's value, a front fort above an inland one, a captured crown standard, one rebuild a day, a rebuild after a change of owner, an error gives 1; the wage line leaves every party but a garrison alone, the limit line reads the rank, and a staged fort gets the levy and the muster recruit only while recruitment is on, men are short and food grows.
- `GarrisonStrengthPatchTests.cs`: the postfix target binds, the parameter names, the four engine readers, the IL size, the call to `GarrisonWeights.Scale`, and the callers of the two lords' methods.
- `TranspilerSiteBindingTests.GarrisonKeepFactor_SwapsItsOneSite_InInstalledEngine` and the `KeepFactor_*` rows of `SelfDisableTranspilerSiteTests`: the one site in the installed engine, and every other shape left alone and reported.
- `GarrisonStrengthWiringTests.cs`, `GarrisonStrengthBoundaryStatementTests.cs`: the module, the registrations, the one call in each model and its place, each engine-reading line held as a whole statement, the switch on and off through `InitializeStatics`, nothing in `SubModule.cs` or `IoC.cs`.
- `GarrisonTraitWiringTests.cs`, `TAOM.Tests/Features/CulturalFeats/GarrisonTraitDataTests.cs`: the trait lines in place, the wage stack under the floor, and the shipped culture table and cards ([cultural-feats.md](cultural-feats.md)).
- `TAOM.Tests/Features/ArmyTargeting/ArmySizeCapTests.cs`, `ArmyShareConfigTests.cs`, `ArmyCapWiringTests.cs`: the army cap.
- `TargetLadderServiceTests.TierOf_*`: the rank the ladder's multiplier is built on.

## How to verify in game

**Preconditions:** a campaign with AI wars, a restart after editing the JSON. The manifest is `tools/ingame_checks/1688.toml`.

1. After the first campaign day, `taom.garrison-strength.table-built` is above 0 in the `[Session]` summary.
2. `taom.garrison-strength.weight-applied` is above 0. A 0 in a campaign with forts means that the feature is off in the JSON, or that the patch category was not applied.
   `taom.garrison-strength.keep-patch` passes at the game start with `site=` and a number.
3. A person opens the garrison tooltips of a crown fort, a key fort and a standard fort of one realm: the size limit shows the rank line, the wage shows "Garrison quarters", and the sizes are ordered crown above key above standard. `taom.print_garrison` prints the lines of the same tooltips for named forts (or a ten-fort sample) in one unattended run (`python tools/run_scenario.py --kind campaign-load --save <file.sav> --days 1 --command "taom.print_garrison"`, with `cheat_mode = 1`), and the enforced limit beside them. The tooltip merges every feat of one culture into one "Culture" line: Gondor's size line is Strong Walls 15 and Standing Armies 2.5, so 17.5 percent, and Umbar's wage line is Paid Guards 15 and Corsair Greed 8, so 23 percent (both read on day 200 of campaign B5).
4. A person watches a castle below 60 percent of its limit with a food surplus: its garrison grows by one man a day more than before and stops at 60 percent. `taom.print_garrison` prints the lines of the daily garrison change tooltip, with "Local levy" and the culture lines, after the engine's caps for room and wage; whether the garrison grows by one more man still needs two days compared.
5. A person counts the parties of the largest AI armies of a realm at their creation: none holds more than 40 percent of the realm's war parties (rounded up, at least 2), leader included, unless its other parties have under 1,000 siege strength.
6. The campaign tick time (`[MapProfile]`) with the feature on and off in the same save.

All of this is UNVERIFIED in game.

## Performance

| Read | When |
|---|---|
| `IsGarrison`, a null check | each `GetTotalWage`; the whole cost for a party that is not a garrison |
| one culture adapter and one feat scan (Paid Guards) | each `GetTotalWage` of a garrison |
| the fort's realm, an id lookup in the fort table, one `AddFactor`, one culture adapter and two feat scans (the size traits) | each `CalculateGarrisonPartySizeLimit`, which the engine caches until the roster changes |
| one culture adapter and the food trait scans | each `CalculateTownFoodStocksChange` |
| the garrison's roster count and size limit, then `Town.FoodChange` only if they pass; a Ready Muster fort reads the three once more | each `CalculateBaseGarrisonChange` (a fort's daily tick, and the tooltip) |
| nothing: the transpiler writes a constant | each visit of an AI lord to a fort of his realm |
| one `Math.Pow` (`TakeWish`) | each think of an AI lord about taking men |
| the fort's realm, one reference compare, one dictionary lookup, one multiplication, with no allocation | each call of the engine's constant |
| a rebuild of the realm's table: one exposure read for each fort and each realm at war, from `MapReachAdapter`'s day cache | at most once a campaign day for each realm, and after each change of owner of a fort |
| the strength of each member of one army list, and the count of the realm's war parties | each time an AI lord makes an army of more than the cap ([army-targeting.md](army-targeting.md)) |

**The constant is the hot one.** Each lord think calls it (forts in reach) x (forts of the realm + 1) times. A count over the 2026-12-02 map gives about 10,000 to 16,000 calls for each campaign hour. At about 95 ns a call, measured outside the game on the first version of the table (two dictionary lookups and a clock read), that is 1.0 to 1.5 ms an hour, near 0.5 percent of the campaign tick. The shipped version does less for each call. A rebuild of every realm is 1,470 pairs of fort and enemy realm and at most 15,146 distance reads, about 4 ms a day, and again after each conquest. These are estimates: the cost in a campaign is UNVERIFIED until a run has `[MapProfile]` on.

Main thread only: every managed caller of the constant runs from a ticker with `doParallel` false (`CampaignPeriodicEventManager.cs:250`).

## Risks

- **Balance:** the numbers come from `tools/sim/siege_ai/garrison_sim.py`, which reads the live map, the traits and this config. A garrison ends at the lower of two levels, where recruitment stops and what the lords leave, and the wage relief decides most of both. With 0.45 the model gives all garrisons together 1.64 times the men of the game before, at about 91 percent of the old garrison bill (2026-12-03), and the median castle of each realm gains at least 1.15 times. Without the lords' level (section 5) the same numbers give 1.06 times the men (57,123 to 60,515). `--check`, which `tools/data_gates.py` runs as `garrison-sim`, fails when a change of the traits, the configs, the wars or the map breaks those limits. The sizes in a real campaign are UNVERIFIED: the war ledger's garrison lines (`war-chronicle.md`) are the check.
- **The field parties of AI lords** share their men with the forts. Each lord leaves men at every fort of his realm up to the raised level, also at a fort of another clan, so a larger garrison costs the parties men until recruitment has filled it. The check is the war ledger of two campaigns, before and after: `str` of the kingdom lines against the men of the garrison lines.
- **The player's own forts** get the size, the wage relief and the levy too. The lords' level does not reach them, except at a fort he has just conquered (section 5).
- **Saves:** no new data. A fort's size limit changes when the roster of its garrison next changes; the garrison grows into it through the levy and the engine's own growth. A save made with the feature on and loaded with it off loses the surplus by desertion, a quarter of it each day.
- **Tooltip text:** five new keys in `taom_module_strings.xml`; the translations are the project lead's.
- **Other mods:** a mod that reads the weight helper, the garrison size limit or the wage through a patch of its own sees the new numbers. Not searched outside the dump and TAOM; BannerlordCoop's source `GameInterface` was searched (see the registry entry).

## Changelog

- 2026-12-02: first version (#1688, part 3).
- 2026-12-03: eight small realms lost Few Defenders for the trait Last Stronghold, so their garrisons have the full size of their rank.
- 2026-12-04: `taom.print_garrison`, which prints the garrison size limit, wage, daily change and food tooltip lines read-only.

## GitHub Issue

- **Issue:** #1688: campaign AI, defend besieged forts, value fiefs by what they produce, longer sieges
- **Status:** Open
