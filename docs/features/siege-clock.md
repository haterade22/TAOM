# Siege Clock

## Overview

Four levers make a siege last about as long as the food does. The engine's assault chance for an AI lord starts to decay 96 hours after the siege begins, so a town falls to an assault on day 6 no matter how full its store is. With this feature the 96 hours and the decay count from the day the fort's food reaches 0. A besieged town also rations its food, holds a larger store, and the AI besiegers forage. Targets (issue #1688, `docs/reviews/garrison-siege-ai-2026-12-02.md`): a median town siege ends in about 42 days, a castle siege in 27 to 32 days, and a castle never outlasts a town.

The values are in `Main/_Module/ModuleData/configs/siege_clock.json`. Every compiled default is the vanilla value, so a missing or broken file gives the vanilla game. That is also the undo for the whole feature.

## Why This Exists

- **Vanilla behavior:** `BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical` (`BesiegerCamp.cs:375`) scales the assault chance by `0.8f - ((hours since SiegeStartTime > grace) ? (hours - grace) * 0.02f : 0f)` (`:409`). The clock is the age of the siege, not the hunger of the fort.
- **TAOM requirement:** the maintainer wants sieges to be starve-outs, with armies able to come to the relief. In a step-by-step simulation of one siege, all four sample forts end on day 6 today.
- **Without this feature:** the Phase 1 relief logic of #1688 has no time to act, because a siege is over before a relief army can arrive.

## Architecture

### Design Challenge

Make one clock run on hunger without a new behavior, without save data and without copying about 55 engine lines. Keep the player's own siege menu as it is. Keep the starvation wound, the morale hit and the menu overlay in step with a rationed town.

### Solution Approach

One feature folder, `Main/Features/SiegeClock/`, one config, one service (`SiegeClockService`, plain values and TAOM structs only), two patch categories applied at `ApplyPhase.GameInit` (`Patch182_SiegeClock` on the engine, `Patch184_CoopSiegeClock` on BannerlordCoop), two existing GameModels that call the service.

| Lever | Key (default is vanilla) | Where it acts |
|---|---|---|
| Starve clock | `starveClock` (false) | Transpiler on `BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical` |
| Town ration | `townSiegeRation` (1.0, range 0 to 1) | `TaomSettlementFoodModel.CalculateTownFoodStocksChange` and a postfix on `SettlementHelper.IsGarrisonStarving` |
| Town store bonus | `townFoodStockBonus` (0, range 0 to 100000) | `TaomSettlementFoodModel.FoodStocksUpperLimit` and `CastleFoodStockUpperLimitBonus` |
| Besieger forage | `besiegerSiegeForage` (0, range 0 to 0.95) | `TaomFoodConsumptionModel.CalculateDailyFoodConsumptionf` |

Shipped values: `starveClock` true, `townSiegeRation` 0.25, `townFoodStockBonus` 900, `besiegerSiegeForage` 0.55. A bad value reverts that key with a warning and one summary warning; NaN and infinity are refused. None of the levers depends on `EnableSettlementFoodTuning`: with that switch off, the ration and the bonus act on the vanilla numbers (divisor 40, cap 300).

#### 1. The assault clock

The method has two reads of `SiegeEvent.SiegeStartTime`, in the grace test and in the decay term (IL_01c3 and IL_01e2 in the installed 724-byte method). The transpiler `AssaultClockTranspiler` swaps both for `AssaultClockHook.ClockStart(SiegeEvent)`, which returns a `CampaignTime` in the same stack slot. The hook returns the real start time when the switch is off or anything is unreadable. Otherwise the clock hours are:

- the fort is not starving: 0 (the siege stays in the grace);
- the fort is starving: `Min(siege hours, DaysStarving * HoursInDay)`, so the clock is never faster than vanilla.

`DaysStarving` (`PartyBase.cs:154-164`) is 0 when the fort is not starving, else the time since `_lastEatingTime`. The engine saves both fields (`[SaveableField(182)]` and `[SaveableField(15)]`), and `Town.DailyTick` (`Town.cs:596-612`) refreshes them. So the feature has no behavior and no save data.

Rejected: a prefix that returns false (copies about 55 engine lines, and an engine update can make the copy wrong with no error), a postfix (the random roll is inside the method, `:428`), and a patch on the `SiegeStartTime` getter (it also feeds the wall seeds, `SiegeEvent.cs:667, 669`).

The transpiler runs every check before its first change: both lookups resolve, exactly 2 `get_SiegeStartTime` sites, an `ldc.r4 0.8` in the 4 instructions before site 1, an `ldc.r4 0.02` in the 8 after site 2, and a `get_ElapsedHoursUntilNow` in the 3 after each site. If one fails the list comes back unchanged, one warning is logged, `SelfDisables.Report("Patch182_SiegeClock", reason)` runs and `taom.siege-clock.patch` fails. It never searches on to another site.

The patched method has one caller, `IsReadyToBesiege` (`BesiegerCamp.cs:49-55`), and that is read only by `MobilePartyAi` for an AI camp leader (`MobilePartyAi.cs:719`). Scope searched: the v1.5.7 dump and the installed `TaleWorlds.CampaignSystem.dll` (`SiegeClockPatchTests.AssaultTarget_HasOneCaller_IsReadyToBesiege` scans its IL). Other mods were not searched. So the player's assault option does not change.

**Co-op.** BannerlordCoop replaces that method: its prefix `BesiegerCampAssaultPatches.StartingAssaultIsLogicalPrefix` returns false and asks `AiSiegeAssaultReadiness.Evaluate(BesiegerCamp)`, which reads `SiegeStartTime` once and applies its own copy of the 96 hours and the decay. `CoopSiegeAssaultReadiness_Evaluate_Patch` swaps that read for the same hook. Without it the starve clock is off in a co-op campaign and the other three levers still work. The target is found by name, so TAOM has no reference to Coop; when the module is loaded and the method is gone, one warning says so.

#### 2. The ration

In a siege the engine's population term is `Prosperity / NumberOfProsperityToEatOneFood`, times `1 + MasterOfWarcraft`, times `1 + TriageTent + FoodConsumption buildings` (`DefaultSettlementFoodModel.cs:46-66`). `TownRationFacts.From` reads both factors from the same engine calls on empty `ExplainedNumber`s (through `SumOfFactors`, so a flat bonus never enters a factor). `SiegeClockService.RationRefund` returns `(1 - ration) * Prosperity / divisor * population factor * consumption factor`, added after the #1283 garrison refund and before `ApplyFoodAdjustment`, labelled `{=taom_siege_rations}Siege rations`. It applies only to a town under siege. A castle keeps the full term.

#### 3. The starvation wound

The engine asks one question in one place, `SettlementHelper.IsGarrisonStarving` (`SettlementHelper.cs:550-558`): the fort is starving and `FoodChange < -Prosperity / divisor`. Its readers are `DefaultPartyHealingModel` (10 percent of the regulars wounded each day), `DefaultPartyMoraleModel` (-30) and `EncounterMenuOverlayVM`. With the ration, a median town's food change is about -41 and the engine limit about -94, so the test would never be true and the garrison would take no wounds. A postfix (`SettlementHelper_IsGarrisonStarving_Patch`) re-asks the question against the rationed term, only for a besieged town with an empty store, and only turns false into true. The rationed term is the ration times the same meal the refund uses, with both factors, so the garrison counts as starving as soon as the stores cannot feed it. (The engine's own limit leaves the factors out.) The rationed test has a margin of 0.01 food per day (`StarvingMarginPerDay`), so a realm whose garrison eats free, where the food change equals the limit by algebra, never reads as starving on float rounding. The brief named `TaomPartyHealingModel`; a healing-only change leaves morale and the overlay on the old test, and ends the siege 0 to 2 days later (simulated). The #1283 free garrisons still take no wounds: `FreeGarrisonUpkeepLine.Healing` refunds any negative healing of a free garrison.

The target is 60 bytes of IL, which the JIT may inline into a caller compiled before the patch. The counter `taom.siege-clock.ration-starving` is the proof that the postfix runs. If it stays at 0 in a run with a starved town, use the fallback: subtract `RoundRandomized(TotalRegulars * 0.1f)` in `TaomPartyHealingModel.GetDailyHealingForRegulars` after `base(...)` and before `FreeGarrisonUpkeepLine.Healing`, when the engine test is false and `IsStarvingOnRation` is true.

#### 4. The store bonus

`Town.FoodStocksUpperLimit()` (`Town.cs:460-469`) is the only reader of both model properties: it starts from `FoodStocksUpperLimit` and adds `CastleFoodStockUpperLimitBonus` for a castle. `TaomSettlementFoodModel` raises the first by `townFoodStockBonus` and lowers the second by the same number. A castle total stays 300 + 150; a town gets 300 + 900. Cost: another mod that reads `CastleFoodStockUpperLimitBonus` directly sees -750 (not searched outside the dump and TAOM).

#### 5. Besieger forage

`TaomFoodConsumptionModel` adds a factor `-forage * (1 + SumOfFactors)` after the AI food relief, labelled `{=taom_siege_forage}Siege foraging`. It applies to a lord party with a leader in a siege camp (`BesiegerCamp != null`; an attached party inherits its leader's camp, `MobileParty.cs:750`) when both `IPlayerControlQuery.OfParty` and `OfClan(ActualClan)` are `NotPlayer`. The player, his clan and remote co-op players do not forage; `Unknown` gives none. The factor multiplies the frame that is already there. Do not call `AiPartySizeService.ApplyRelief` a second time: it clamps the frame to 0.65 to 1.50, so with the MCM food relief at 0.9 (frame 0.10) a second call would give 0.29 instead of 0.045. `SiegeClockServiceTests.ForageFactor_ScalesTheFrameThatIsThere` and `ApplyForage_AfterARelief_MultipliesTheReducedFrame` pin this.

`taom.print_ai_food_relief` leaves out besiegers (`AiPartySizeCheats.Collect`), or a foraging besieger would read as a failed relief.

### Numbers

From a simulation of one siege hour by hour, run before the build on 2026-12-02 (`python tools/sim/siege_ai/siege_clock.py` reproduces the cap, the food-out day, the last column and the map medians below from the shipped config files; `--check` exits 1 when a realm's castle siege outlasts its town siege or the map's median town siege leaves 35 to 50 days; `python tools/data_gates.py` runs `--check` when the food or siege numbers, the clans or the live map change; options for what-if runs are in the tool's docstring and `tools/README.md`). Conditions: besieger 1.2 times the defender's power, full store, full garrison (the size limit of the fort's rank and its owner's traits, [garrison-strength](garrison-strength.md)), no market food, unlimited besieger food and cohesion. The larger garrisons and the food divisor of 30 came together, so the sieges keep their length; a crown fort holds twice the men and starves earlier (Minas Tirith day 42, not 47), behind a stronger garrison.

| Fort | Cap | Food out | Ends now | Ends with the levers |
|---|---|---|---|---|
| East Osgiliath (median Gondor town) | 1,500 | day 37 | day 6 | day 42 |
| Minas Tirith | 1,700 | day 37 | day 6 | day 42 |
| Edhellond (median Gondor castle) | 650 | day 22 | day 6 | day 27 |
| Luglurag (small orc castle) | 550 | day 26 | day 6 | day 31 |

Strong besiegers still end sooner: 3.5 times the defender's power ends all four on day 2 or 3. Whole map: 100 towns end between day 30 and 63 (median 46); 180 castles between day 21 and 39 (median 27). The garrisons of Blue Craig eat nothing (`UpkeepFreeGarrisons`), so its two towns end on day 55 (median) and its castles on day 33.

## Configuration

### Config File: `Main/_Module/ModuleData/configs/siege_clock.json`

```json
{ "starveClock": true, "townSiegeRation": 0.25, "townFoodStockBonus": 900, "besiegerSiegeForage": 0.55 }
```

The provider is a `Reuse.Singleton`: an edit needs a full application restart, not a new campaign. There is no MCM setting.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/SiegeClock/SiegeClockService.cs` | All rules, on plain values |
| `Main/Features/SiegeClock/SiegeClockConfigProvider.cs` | Load and range validation |
| `Main/Features/SiegeClock/TownRationFacts.cs`, `BesiegerForage.cs` | Boundary reads of `Town` (the ration) and `MobileParty` (who forages) |
| `Main/Features/SiegeClock/SiegeClockModule.cs` | Module, patch categories `Patch182_SiegeClock` and `Patch184_CoopSiegeClock`, statics |
| `Main/Features/SiegeClock/Hooks/AssaultClockTranspiler.cs`, `AssaultClockHook.cs`, `BesiegerCamp_StartingAssaultOnBesiegedSettlementIsLogical_Patch.cs` | The assault clock |
| `Main/Features/SiegeClock/Hooks/CoopSiegeAssaultReadiness_Evaluate_Patch.cs` | The same clock in BannerlordCoop's copy of the assault test |
| `Main/Features/SiegeClock/Hooks/SettlementHelper_IsGarrisonStarving_Patch.cs` | The rationed starvation test |
| `Main/Features/SiegeClock/Cheats/SiegeClockCheats.cs`, `SiegeClockReport.cs` | Read-only `taom.print_siege_clock`: the engine reads, and the pure formatting |
| `Main/Features/SettlementFood/Models/TaomSettlementFoodModel.cs` | Ration refund and store limits |
| `Main/Features/CulturalFeats/Models/TaomFoodConsumptionModel.cs` | Forage factor |
| `tools/ingame_checks/1688.toml` | In-game check manifest |
| `tools/sim/siege_ai/siege_clock.py` | The simulation of the numbers above and the gate `siege-clock` (`tools/data_gates.py`) |

## Dependencies

- `IPlayerControlQuery` (CoopInterop): who is a player.
- `ISiegeClockConfigProvider`, `IPathService`, `IModLogger` (Core).
- `SelfDisables` and `Outcomes` (Core.Diagnostics, Core.Logging).

## Tests

- `TAOM.Tests/Features/SiegeClock/SiegeClockConfigProviderTests.cs` and `SiegeClockShippedConfigTests.cs`: defaults, broken JSON, every range edge, NaN and infinity, one bad key keeps the others, the shipped file loads clean with the decided values.
- `SiegeClockServiceTests.cs`: clock hours (switch off, fed, starving, starved before the siege, non-finite input), the ration refund with both factors, the rationed starvation test, the store limits, the forage factor, and the `ExplainedNumber` application.
- `BesiegerForageTests.cs`: who forages, on bare engine objects.
- `tools/tests/test_siege_clock.py`: the simulator against cases worked by hand, its options, its `--check` rule, and the live map where it is installed.
- `SiegeClockReportTests.cs`: the line format, the median, the summary, the command binding. `TownRationFactsTests.cs`: a castle and a town in peace get no ration. `SiegeClockBoundaryStatementTests.cs`: each line that reads the engine, held as a whole statement.
- `SiegeClockModelWiringTests.cs`: both SubModule lines, the model calls and their order, the module, nothing persisted.
- `SiegeClockPatchTests.cs`: the assault target, its single caller, the postfix binding, the hook shape.
- `TAOM.Tests/Migration/TranspilerSiteBindingTests.cs` (`AssaultClock_SwapsBothSites_InInstalledEngine`) and `TAOM.Tests/Core/Diagnostics/SelfDisableTranspilerSiteTests.cs` (`AssaultClock_*`): the installed IL and each bail path.
- `TAOM.Tests/Features/CoopInterop/Missions/CoopMissionBindingTests.cs`: the installed BannerlordCoop build still replaces the engine method and still has one clock read to swap.

## How to verify in game

**Preconditions:** a campaign, a restart after editing the JSON, and a siege between two AI realms.

1. Game start: `taom.siege-clock.patch` passes with `sites=2`. On a co-op server `taom.siege-clock.coop-patch` also passes with `sites=1`.
2. A fed fort under siege: `taom.siege-clock.held` rises above 0, and a besieger of about the same strength does not assault. A strong one still can (see "Numbers": 3.5 times the defender ends a siege on day 2 or 3).
3. A fort whose food reached 0: `taom.siege-clock.running` rises above 0.
4. A town starved: `taom.siege-clock.ration-starving` rises above 0. If it stays at 0, the postfix was inlined: use the fallback in section 3.
5. For each ended siege record the day and the cause (assault, besieger food, cohesion, relief, left). Run `taom.print_siege_clock` (cheat mode, read only) while each siege runs and again on its last day: its line for the fort gives the day, store and limit, food change, days starving and clock hours, and the strength ratio, besieger food days and cohesion that explain how it ends. Targets: town median 42 days among sieges that end by assault after food out; castles 27 to 32.
6. Market food: a besieged town with an empty store draws food from its market every second day (`ItemConsumptionBehavior.GetFoodFromMarket`, `:98-106`), and the starve clock waits while it lasts. One market item is worth about two store items, so 100 items add 4 to 5 days and 200 add 8 to 9 (simulated; the real amount is UNVERIFIED). Measure the median M left when the store empties: `taom.print_siege_clock` prints the market food of each besieged town and, in its last line, the median over the besieged towns whose store is empty (the sum `TownHelpers.GetTownFoodAndMarketStocks` makes, `Helpers.TownHelpers.cs:21-28`, which is the one the market step reads at `ItemConsumptionBehavior.cs:101`). Run it each day: a town counts from the day its store reaches 0. Then lower `townFoodStockBonus` by 2 x M, rounded to 50.

All of this is UNVERIFIED in game, and the cost of the new calls is not measured: a before and after `[MapProfile]` with several sieges open is owed.

## Risks

- **Cohesion** is the largest open risk for the 42-day target: without boosts all four simulated 1.2 times armies end on day 21. The scale of the AI's boost chance (`Army.cs:286-327`) is UNVERIFIED.
- **Saves:** no new data. A siege in progress changes at once (a fed fort's clock goes back to the grace). Old stores need about 19 to 26 days of peace to fill to the new cap, and a town misses about 90 prosperity once per refill (`DefaultSettlementProsperityModel.cs:137`).
- **The player:** a town he starves out lasts longer. His own party and the parties of his clan get no forage, so a long starve-out needs supply. The AI lords in a camp he leads do forage, because the rule asks who leads the party and which clan it belongs to, and not who leads the camp; that is kept on purpose. An AI lord whose army he joined waits longer before the assault. Name this in the release note.
- **Co-op:** Coop registers no game model, and it replaces the assault method (see section 1), so the starve clock needs `Patch184_CoopSiegeClock`. The patched `AiSiegeAssaultReadiness.Evaluate` has a second caller, `AiSiegeTerminalPolicy.ResolveFoodProblem`: when an AI besieger runs out of food, Coop storms the walls if the assault is viable and else lifts the siege. With the clock held at a fed fort the assault is viable less often, so that besieger leaves where Coop alone would have stormed. That is the same rule as the rest of the feature: a fed fort holds. A Coop update that changes `AiSiegeAssaultReadiness` turns the starve clock off with a warning, and sieges in that session end by the vanilla clock. The AI and the daily town tick run on the server; a client with another `siege_clock.json` shows wrong tooltips only. Not yet run in a co-op session.
- **Other siege features** (staged siege, long defeat, Red Arrow, Postern Gate, siege defense, siege forces, hold the walls, #1283 free garrisons): none reads these seams. Red Arrow and Postern Gate gain time.
- **Thread:** main thread only. `ClockStart` runs 1 or 2 times per assault decision (about 3 per hour for each AI camp leader with preparations complete).

## Changelog

- 2026-12-02: the four levers added (#1688).
- 2026-12-02: `taom.print_siege_clock`, a margin of 0.01 food per day on the rationed starvation test, and tests for the boundary lines of the clock, the postfix and both fact factories.
- 2026-12-02: `Patch184_CoopSiegeClock`, so the starve clock also runs in a BannerlordCoop campaign; the rationed starvation test now uses the same meal as the refund.

## GitHub Issue

- **Issue:** #1688: campaign AI, defend besieged forts, value fiefs by what they produce, longer sieges
- **Status:** Open
