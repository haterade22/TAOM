# Siege Clock

## Overview

Seven levers make a siege last about as long as the food does. The engine's assault chance for an AI lord starts to decay 96 hours after the siege begins, so without this feature a town falls to an assault on about day 6, no matter how full its store is. With it the 96 hours and the decay count from the day the fort's food reaches 0. A besieged town also rations its food, holds a larger store, and the AI besiegers forage. Since 2026-12-03 an AI camp also needs a larger advantage before it storms standing walls, a demand that falls to the engine's own over three weeks at a castle and six at a town, and its engines break the walls in weeks, not in days. No AI camp storms a castle that still has food before siege day 10. The culture trait Last Stronghold makes the homeland forts of the smallest realms hold longer still (section 8). Targets of the simulator, for a siege that no relief breaks (issue #1688, `docs/reviews/garrison-siege-ai-2026-12-02.md`): a median town siege ends in about 42 days, a castle siege in 26 to 32 days, and in no realm does the median castle outlast the median town. In the campaigns, relief battles end most town sieges long before that, and the longest AI camp at a town stood 29.5 days in B4 and 38.9 in B5; the maintainer kept the values on 2026-12-04 ("Measured in campaigns").

The values are in `Main/_Module/ModuleData/configs/siege_clock.json`. The compiled defaults give the vanilla game (the two day keys have their shipped values there, which do nothing while the caution is 1), so a missing or broken file gives the vanilla game, except the trait, which is culture data. That is also the undo for the whole feature: `stormCaution` and `aiWallHitFactor` at 1 and `stormEarliestDayCastle` at 0 alone bring back the engine's fort advantage in the storm rule and its wall hits; the starve clock (`starveClock`) and the three food levers stay on.

## Why This Exists

- **Vanilla behavior:** `BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical` (`BesiegerCamp.cs:375`) scales the assault chance by `0.8f - ((hours since SiegeStartTime > grace) ? (hours - grace) * 0.02f : 0f)` (`:409`). The clock is the age of the siege, not the hunger of the fort.
- **TAOM requirement:** the maintainer wants sieges to be starve-outs, with armies able to come to the relief. In a step-by-step simulation of one siege, all four sample forts ended on day 6 before this feature.
- **Without this feature:** the Phase 1 relief logic of #1688 has no time to act, because a siege is over before a relief army can arrive.

## Architecture

### Design Challenge

Make one clock run on hunger without a new behavior, without save data and without copying about 55 engine lines. Keep the player's own siege menu as it is. Keep the starvation wound, the morale hit and the menu overlay in step with a rationed town.

### Solution Approach

One feature folder, `Main/Features/SiegeClock/`, one config, one service (`SiegeClockService`: plain values, TAOM structs and `ExplainedNumber`), two patch categories applied at `ApplyPhase.GameInit` (`Patch182_SiegeClock` on the engine, `Patch184_CoopSiegeClock` on BannerlordCoop), three existing GameModels that call the service, and a fourth, `TaomCombatSimulationModel`, for the trait.

| Lever | Key (default is vanilla) | Where it acts |
|---|---|---|
| Starve clock | `starveClock` (false) | Transpiler on `BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical` |
| Town ration | `townSiegeRation` (1.0, range 0 to 1) | `TaomSettlementFoodModel.CalculateTownFoodStocksChange` and a postfix on `SettlementHelper.IsGarrisonStarving` |
| Town store bonus | `townFoodStockBonus` (0, range 0 to 100000) | `TaomSettlementFoodModel.FoodStocksUpperLimit` and `CastleFoodStockUpperLimitBonus` |
| Besieger forage | `besiegerSiegeForage` (0, range 0 to 0.95) | `TaomFoodConsumptionModel.CalculateDailyFoodConsumptionf` |
| Storm caution | `stormCaution` (1.0, range 1 to 3) on the first day of a siege | The same transpiler, on its one `GetSettlementAdvantage` call |
| Days to the engine's rule | `stormCautionDaysCastle` (21), `stormCautionDaysTown` (42), without effect while `stormCaution` is 1 (whole, 0 to 365; 0: the caution does not fall) | The same call |
| Earliest castle storm | `stormEarliestDayCastle` (0, whole, 0 to 60), without effect while `starveClock` is false | The same call |
| AI wall hits | `aiWallHitFactor` (1.0, range 0 to 1) | `TaomSiegeEventModel.GetSiegeEngineHitChance` |
| Last Stronghold | no key: the culture feat `taom_garrison_last_stronghold` (0.5) | `TaomCombatSimulationModel.GetSettlementAdvantage` and the ration |

Shipped values: `starveClock` true, `townSiegeRation` 0.25, `townFoodStockBonus` 900, `besiegerSiegeForage` 0.7, `stormCaution` 3, `stormCautionDaysCastle` 21, `stormCautionDaysTown` 42, `stormEarliestDayCastle` 10, `aiWallHitFactor` 0.06. A bad value reverts that key with a warning and one summary warning; NaN and infinity are refused. None of the levers depends on `EnableSettlementFoodTuning`: with that switch off, the ration and the bonus act on the vanilla numbers (divisor 40, cap 300).

#### 1. The assault clock

The method has two reads of `SiegeEvent.SiegeStartTime`, in the grace test and in the decay term (IL_01c3 and IL_01e2 in the installed 724-byte method). The transpiler `AssaultClockTranspiler` swaps both for `AssaultClockHook.ClockStart(SiegeEvent)`, which returns a `CampaignTime` in the same stack slot. The hook returns the real start time when the switch is off or anything is unreadable. Otherwise the clock hours are:

- the fort is not starving: 0 (the siege stays in the grace);
- the fort is starving: `Min(siege hours, DaysStarving * HoursInDay)`, so the clock is never faster than vanilla.

`DaysStarving` (`PartyBase.cs:154-164`) is 0 when the fort is not starving, else the time since `_lastEatingTime`. The engine saves both fields (`[SaveableField(182)]` and `[SaveableField(15)]`), and `Town.DailyTick` (`Town.cs:596-612`) refreshes them. So the feature has no behavior and no save data.

Rejected: a prefix that returns false (copies about 55 engine lines, and an engine update can make the copy wrong with no error), a postfix (the random roll is inside the method, `:428`), and a patch on the `SiegeStartTime` getter (it also feeds the wall seeds, `SiegeEvent.cs:667, 669`).

The transpiler runs every check before its first change: the lookups resolve, exactly 2 `get_SiegeStartTime` sites, exactly 1 `GetSettlementAdvantage` call (section 6), an `ldc.r4 0.8` in the 4 instructions before site 1, an `ldc.r4 0.02` in the 8 after site 2, and a `get_ElapsedHoursUntilNow` in the 3 after each site. If one fails the list comes back unchanged, one warning is logged, `SelfDisables.Report("Patch182_SiegeClock", reason)` runs and `taom.siege-clock.patch` fails. It never searches on to another site.

The patched method has one caller, `IsReadyToBesiege` (`BesiegerCamp.cs:49-55`), and that is read only by `MobilePartyAi` for an AI camp leader (`MobilePartyAi.cs:719`). Scope searched: the v1.5.7 dump and the installed `TaleWorlds.CampaignSystem.dll` (`SiegeClockPatchTests.AssaultTarget_HasOneCaller_IsReadyToBesiege` scans its IL). Other mods were not searched. So the player's assault option does not change.

**Co-op.** BannerlordCoop replaces that method: its prefix `BesiegerCampAssaultPatches.StartingAssaultIsLogicalPrefix` returns false and asks `AiSiegeAssaultReadiness.Evaluate(BesiegerCamp)`, which reads `SiegeStartTime` and `GetSettlementAdvantage` once each and applies its own copy of the 96 hours and the decay. `CoopSiegeAssaultReadiness_Evaluate_Patch` swaps both reads for the same hooks. Without it the starve clock and the storm caution are off in a co-op campaign and the other levers still work. The target is found by name, so TAOM has no reference to Coop; when the module is loaded and the method is gone, one warning says so.

#### 2. The ration

In a siege the engine's population term is `Prosperity / NumberOfProsperityToEatOneFood`, times `1 + MasterOfWarcraft`, times `1 + TriageTent + FoodConsumption buildings` (`DefaultSettlementFoodModel.cs:46-66`). `TownRationFacts.From` reads both factors from the same engine calls on empty `ExplainedNumber`s (through `SumOfFactors`, so a flat bonus never enters a factor). `SiegeClockService.RationRefund` returns `(1 - ration) * Prosperity / divisor * population factor * consumption factor`, added after the #1283 garrison refund and before `ApplyFoodAdjustment`, labelled `{=taom_siege_rations}Siege rations`. It applies to a town under siege. A castle keeps the full term, except a homeland castle with the trait Last Stronghold (section 8).

#### 3. The starvation wound

The engine asks one question in one place, `SettlementHelper.IsGarrisonStarving` (`SettlementHelper.cs:550-558`): the fort is starving and `FoodChange < -Prosperity / divisor`. Its readers are `DefaultPartyHealingModel` (10 percent of the regulars wounded each day), `DefaultPartyMoraleModel` (-30) and `EncounterMenuOverlayVM`. With the ration, a median town's food change is about -41 and the engine limit about -94, so the test would never be true and the garrison would take no wounds. A postfix (`SettlementHelper_IsGarrisonStarving_Patch`) re-asks the question against the rationed term, only for a besieged fort with an empty store and a ration under 1 (every town, and a castle with the trait of section 8), and only turns false into true. The rationed term is the ration times the same meal the refund uses, with both factors, so the garrison counts as starving as soon as the stores cannot feed it. (The engine's own limit leaves the factors out.) The rationed test has a margin of 0.01 food per day (`StarvingMarginPerDay`), so a realm whose garrison eats free, where the food change equals the limit by algebra, never reads as starving on float rounding. The brief named `TaomPartyHealingModel`; a healing-only change leaves morale and the overlay on the old test, and ends the siege 0 to 2 days later (simulated). The #1283 free garrisons still take no wounds: `FreeGarrisonUpkeepLine.Healing` refunds any negative healing of a free garrison.

The target is 60 bytes of IL, which the JIT may inline into a caller compiled before the patch. The counter `taom.siege-clock.ration-starving` is the proof that the postfix runs. If it stays at 0 in a run in which a town had an empty store and lost less food a day than its people eat in peace (there the engine's own test says no), use the fallback: subtract `RoundRandomized(TotalRegulars * 0.1f)` in `TaomPartyHealingModel.GetDailyHealingForRegulars` after `base(...)` and before `FreeGarrisonUpkeepLine.Healing`, when the engine test is false and `IsStarvingOnRation` is true.

#### 4. The store bonus

`Town.FoodStocksUpperLimit()` (`Town.cs:460-469`) is the only reader of both model properties: it starts from `FoodStocksUpperLimit` and adds `CastleFoodStockUpperLimitBonus` for a castle. `TaomSettlementFoodModel` raises the first by `townFoodStockBonus` and lowers the second by the same number. A castle total stays 300 + 150; a town gets 300 + 900. Cost: another mod that reads `CastleFoodStockUpperLimitBonus` directly sees -750 (not searched outside the dump and TAOM).

#### 5. Besieger forage

`TaomFoodConsumptionModel` adds a factor `-forage * (1 + SumOfFactors)` after the AI food relief, labelled `{=taom_siege_forage}Siege foraging`. It applies to an AI besieger (`AiBesieger.Is`): a lord party with a leader in a siege camp (`BesiegerCamp != null`; an attached party inherits its leader's camp, `MobileParty.cs:750`) when both `IPlayerControlQuery.OfParty` and `OfClan(ActualClan)` are `NotPlayer`. The player, his clan and remote co-op players do not forage; `Unknown` gives none. The factor multiplies the frame that is already there. Do not call `AiPartySizeService.ApplyRelief` a second time: it clamps the frame to 0.65 to 1.50, so with the MCM food relief at 0.9 (frame 0.10) a second call would give about 0.2 instead of 0.03 at the shipped forage of 0.7. `SiegeClockServiceTests.ForageFactor_ScalesTheFrameThatIsThere` and `ApplyForage_AfterARelief_MultipliesTheReducedFrame` pin this.

`taom.print_ai_food_relief` leaves out besiegers (`AiPartySizeCheats.Collect`), or a foraging besieger would read as a failed relief.

#### 6. The storm caution

The AI storms when the strength of its camp, divided by the defenders' strength times `Pow(advantage, 0.8)`, is above 1 (`BesiegerCamp.cs:407-420`; the exponent is larger without a ram or a tower, and the decay of section 1 lowers it). The advantage is `CombatSimulationModel.GetSettlementAdvantage`: 5 for walls of level 1, 6 for level 2 and 7 for level 3, divided by 1.57 for a camp with a ram and one tower and by 1.89 for a full camp, which has four stone throwers too. So a camp with a ram and a tower storms standing walls at 2.5, 2.9 or 3.3 times the defenders' strength, and a full camp at 2.2, 2.5 or 2.9 times. In the 100 measured days of 2026-12-02 the AI stormed 126 forts, 121 of them before day 10, and took 95; the median siege ended on day 5 (castle) or 7 (town) with the food hardly touched.

`AssaultClockHook.StormAdvantage` raises the advantage to a power, the caution, before the rule uses it. The caution is `stormCaution` (3) on the first day of the siege and falls in a straight line to 1, the engine's rule, on day 21 of a castle siege and day 42 of a town siege. So a huge army can still storm, and the weaker it is, the longer it waits. The first day on which a full camp may storm standing walls of a fed fort, castle / town, before the earliest day below:

| Camp, times the defenders' strength | Walls 1 | Walls 2 | Walls 3 |
|---|---|---|---|
| 2.5 | 20 / 39 | not while the fort is fed | not while the fort is fed |
| 3 | 17 / 34 | 20 / 39 | 21 / 41 |
| 4 | 13 / 26 | 16 / 32 | 18 / 36 |
| 5 | 10 / 20 | 14 / 27 | 16 / 31 |
| 8 | 4 / 7 | 8 / 16 | 11 / 22 |

A breach leaves the fort an advantage of 1.1 to 1.3, so the caution does little there (with the trait of section 8 it is 1.65 to 1.95, and the caution of a town still makes about 3 of 1.95 on day 28), and when hunger makes the exponent negative a higher caution brings the storm forward by hours. Only the decision changes: the battle itself and the other readers of `GetSettlementAdvantage` keep the value without the caution. The rule is asked for AI camps only (section 1).

**The earliest day.** A castle that still has food is not stormed before day 10 (`stormEarliestDayCastle`). `SiegeClockService.StormAdvantage` then gives the rule an advantage of 1e12, and the engine's test fails for every camp. So the days under 10 in the table are 10 for a castle. The rule needs two conditions, because the engine raises the advantage to an exponent that hunger makes negative: the fort must not starve, and the starve clock must be on. A large number with a negative exponent would start the storm at once. A castle with nobody left inside is taken at once, because the engine divides by the strength inside; a few militia are enough to hold it until day 10, also after the garrison was lost in a relief battle. The day binds each camp whose leader the AI moves: also an AI lord who took the command of a siege that a player started, and a party of a player's clan. A town has no such day: in the model it brings nothing and perhaps costs towns, and a town storm in the first week comes when the garrison was lost in a relief battle. In the first 100-day run 16 of 38 storms came before day 10, mostly from two or three armies in one camp; [target-ladder](target-ladder.md) "A second army at a castle" is the other half of the cure ([numbers](../reviews/garrison-siege-ai-2026-12-02.md)).

Why it falls: a fixed caution is either low, and the storms stay in the first week, or high, and a camp of three times the defenders never storms a fed fort, so too few forts change hands. Four outside models attacked both plans and each gave its own; the plans were scored on the 202 measured sieges ([review page](../reviews/garrison-siege-ai-2026-12-02.md) "Storm debate").

#### 7. The walls

A camp with four trebuchets broke walls of level 3 in about a week, and the engine then counts a quarter of the walls, so a camp of 1.3 times the defenders could storm a fort full of food. `SiegeEvent.cs:1207` asks `GetSiegeEngineHitChance` for each shot. `TaomSiegeEventModel` multiplies the engine's answer by `aiWallHitFactor` when the target is a wall, the shooter is the attacker and the leader of the camp is an AI besieger (`AiBesieger.Is`). At 0.06 four trebuchets break level 1 in 20 days, level 2 in 31 and level 3 in 40, and four onagers in 27, 42 and 54: on average, if every shot goes at a wall. The chance to hit engines and men does not change. These days are for an engineer with no perks. The camp's engineer can raise the reload speed of onagers and trebuchets by 25 percent (Architectural Commissions, `DefaultSiegeEventModel.GetRangedSiegeEngineReloadTime`) and their accuracy by 10 percent (Foreman, `GetSiegeEngineHitChance`), and with Stonecutters or Siege Engineer the camp builds fire engines, which do 20 percent more damage a hit (Native `siegeengines.xml`: onager 640 and 768, trebuchet 1,360 and 1,560). Together that is 1.25 x 1.1 x 1.2 = 1.65 times the rate, more with Masterwork, whose description adds 1 percent damage for each Engineering point over 250. A camp with such an engineer can break walls of level 2 in about 16 to 20 days, as two camps did in the campaigns ("Measured in campaigns").

The chance, not the damage of a hit: the engine raises an event for each hit on a wall, which shows a message at the player's fort. A small damage would give weeks of hits that do nothing; a small chance gives few hits that count in full.

The player's camp, a camp led by a party of his clan and the camp of a co-op player hit as often as before, so the walls hold a siege that the player leads no longer than before; the rations of a town and the trait of a homeland fort do. A camp led by a party of his clan without him has the full hits and still follows the AI's storm rule. An AI camp that besieges the player's fort follows the lower number.

Rejected: more wall points (`WallHitPointCalculationModel`, which would also slow the player and change the repair and the mission walls), and a smaller chance to fire (it would also spare the fort's engines). A fort repairs 4 percent of its wall points on each day without a siege, also in war, and its wall bonus is gone only while every section is at 0, so a breach does not stay open after a siege.

#### 8. Last Stronghold

The realms with at most six forts on the first day lose the game's long war first: a realm of 27 castles survives a lost siege, and Rivendell, Lothlorien or Isengard does not. The engine's strength of a troop counts its tier and not its skills or gear, so the large and cheap armies of Mordor and the other Evil realms look strong to the storm rule and to a simulated assault. The culture feat `taom_garrison_last_stronghold` (one number, 0.5) corrects this for twelve realms: Rivendell, Lindon, Lothlorien, Isengard, Dol Guldur, Goblin-town, Blue Craig, Cardolan, Rhudaur, Anduin Vale, Angaladh and South Rhovanion ([cultural-feats.md](cultural-feats.md) "Garrison traits").

- **Walls:** `TaomCombatSimulationModel.GetSettlementAdvantage` multiplies the engine's advantage of a besieged fort by 1.5. All four readers of it follow: the storm rule, the defenders' rounds of a simulated assault (`DefaultCombatSimulationModel.cs:249`), the odds that an AI party sees (`DefaultMobilePartyAIModel.cs:370`, its square root) and the renown and influence of the battle (`MapEventSide.cs:365`). The fight itself does not change when the player takes part; the renown and influence for it do, because they read the same advantage.
- **Food:** the people of the fort eat half: a town 0.125 of its meal in place of 0.25, a castle 0.5 in place of all of it. The garrison eats as before.

It holds only in the homeland (`HomelandStronghold.BonusOf`): the fort's culture is the culture of the clan that owns it, and the fort is not a converted one ([culture-conversion.md](culture-conversion.md)). A captured fort takes its new owner's culture after a day by default (later while its loyalty is too low, never with culture conversion off), so the culture alone would give the bonus to conquests. A homeland fort that is retaken gets it back when its culture returns. A realm that takes a fort of its own culture from another realm has the trait there too.

The rule for who has it is a gate: `siege_clock.py --check` fails when a realm of at most six forts lacks the trait on a fort, or a larger realm has it. A realm grows or shrinks in play without a change to its trait.

### Numbers

From a simulation of one siege hour by hour, last run on 2026-12-03 (`python tools/sim/siege_ai/siege_clock.py` prints the cap, the food-out day, the last column and the map medians below from the shipped config files). `--check` exits 1 when a realm's castle siege outlasts its town siege, when the map's median town siege leaves 35 to 50 days (with the engines, and by hunger alone), when a camp of 3 times the defenders is in the median castle before day 14 or in the median town before day 28, when a camp of 5 times is in the castle outside day 10 to 20 or in the town outside day 20 to 34 (it must not storm in the first week, and it must not wait as long as a weak camp: that freezes the map), when four trebuchets of an AI camp do not break walls of level 3 in 28 to 56 days of fire, when the target of a War Chronicle siege event holds longer than the event waits for the camp ([war-chronicle.md](war-chronicle.md) "Window close"), or when the trait is not on exactly the small realms. `python tools/data_gates.py` runs `--check` when the food or siege numbers, the clans, the cultures or the live map change; options for what-if runs are in the tool's docstring and `tools/README.md`. An AI camp takes one of three building plans at random (`DefaultSiegeEventModel.cs:348`), so the simulator runs three sieges for each fort and takes the middle one; every shot of an onager or a trebuchet goes at a wall, with its mean damage. Conditions: besieger 1.2 times the defender's power, full store, full garrison (the size limit of the fort's rank and its owner's traits, [garrison-strength](garrison-strength.md)), no market food, unlimited besieger food and cohesion. The larger garrisons and the food divisor of 30 came together, so the sieges keep their length; a crown fort holds 1.85 times the men (twice with Gondor's trait) and starves earlier (Minas Tirith day 42, not 47), behind a stronger garrison.

| Fort | Cap | Food out | Ends now | Ends with the levers |
|---|---|---|---|---|
| East Osgiliath (median Gondor town) | 1,500 | day 37 | day 6 | day 42 |
| Minas Tirith | 1,700 | day 37 | day 6 | day 42 |
| Edhellond (median Gondor castle) | 650 | day 22 | day 6 | day 26 |
| Luglurag (small orc castle) | 550 | day 26 | day 6 | day 30 |

Whole map, median: 100 towns on day 42, 180 castles on day 28. With the engine's storm rule and wall hits (`--storm-caution 1 --wall-hits 1`) the medians are 7 and 9 days, close to the measured 7 and 5 days, although the fort's food lasts for weeks: without levers 6 and 7 the first four decided almost no siege.

| Camp, times the defenders | Towns, engine's rule | Castles, engine's rule | Towns | Castles | Towns of the twelve small realms | Their castles |
|---|---|---|---|---|---|---|
| 1.2 | day 7 | day 9 | day 42 | day 28 | day 50 | day 33 |
| 2 | day 6 | day 8 | day 41 | day 25 | day 41 | day 29 |
| 3 | day 3 | day 4 | day 38 | day 20 | day 41 | day 27 |
| 4 | day 2 | day 3 | day 31 | day 16 | day 40 | day 20 |
| 5 | day 2 | day 3 | day 27 | day 14 | day 36 | day 19 |

Without the trait the small realms' towns end on days 37, 36, 33, 31 and 27 and their castles on 24, 22, 18, 16 and 14, earlier than the map, because their walls are low. Rivendell holds 69 days against the weakest camp and 53 against 3 times its defenders, Lothlorien 57 and 53, Isengard 46 and 42. Blue Craig, whose garrisons eat nothing, holds 103 days against the weakest camp and 41 from 2 times on.

The plans were also scored on the 202 sieges of the measured campaign, with the strength of each camp as logged and the new garrisons: 4 percent of the castle storms and 1 percent of the town storms come before day 10 without the earliest day (98 percent of all storms with the engine's rule), and about 24 of 100 sieges end in a capture. In the 51 sieges of the small realms the trait takes the captures from 25 to 14 of 100 (59 with the engine's rule). These are estimates on one campaign in which the garrisons were smaller.

### Measured in campaigns

Five campaigns of 200 days with nobody playing (B1 to B5, 2026-12-03 and 12-04) ran the shipped rules; the review page has each run and its log, and `python tools/analyze_war_ledger.py <log>` reads one. The numbers below are B4's (build `52ebcba7e`). B5 (build `146599b5e`) agrees: 52 forts taken, no town siege lifted and started again within hours, the small realms lost 12 percent of their homeland forts against 14 percent elsewhere, and its longest town siege lasted 38.9 days (a camp that waited while the town's store fell from 1,300 to 420, then stormed).

- **Towns:** 49 town sieges ended: 27 in a relief battle, 12 with no battle, 4 after a sally and 6 with a capture. The median lasted 5.6 days and the longest 29.5. No town was taken after its food ran out; at the rate the stores fell, the median store would have lasted about 96 days.
- **Town storms:** the 5 storms that took a town came on siege days 14.7 to 23.8, with 4.05 to 8.74 times the strength inside and 1,057 to 1,435 food in store. Other armies of the realm had joined each camp first (median growth 2.42 times). The simulator puts a camp of 5 times in the median town between day 20 and 34, so the game storms earlier; the cause is UNVERIFIED.
- **Walls:** one AI camp broke the level 2 walls of Edoras, full on the first day, by siege day 19.7, where the simulator's mean for four trebuchets is 31 days. B5 had a second case: Vorgavuld, level 2, full on the first day and broken by siege day 16.8. Both camps were large (4,517 and 5,557). The likely cause is the engineer's perks of section 7; the log does not show which perks those camps had, so that part is UNVERIFIED. The engine allows at most four ranged engines to an attacker (`SiegeEvent.MaximumAttackerRangedSiegeEngineCount`), and only the base game's siege engine file loads, so neither more engines nor other damage values are the cause. The other 5 town storms of B4 met walls at 0.53 to 0.91. The check now expects no AI break of walls of level 2 or 3 before about day 14 (decision `d-20261204212209-a839`).
- **Castles:** a taken castle fell after a median of 15.4 days, and the 37 castles taken after their food ran out after a median of 15.5 (the longest 42). No AI camp stormed a castle with food and men inside before day 10.
- **The map:** 61 forts changed hands, 6 of them towns, 32 in the first 100 days. No army ended for lack of cohesion: of 374 armies, 222 lost their leader's party, 148 had no goal left, 3 had no war and 1 had no food.

**Kept on 2026-12-04** (decision `d-20261204160552-59b6`): a camp of about 4 times a town's strength or more can take it in 2 to 4 weeks; against a weaker camp the town holds until hunger (2 to 3 months) or a relief army ends the siege first. A rule against the storm of a fed town would ask a camp to stand about twice as long as any AI camp did, through the relief battles, so the AI would take almost no towns while the player's own sieges keep the old rules. If players find town sieges too short, simulate a join limit at towns first, the lever that `CastleJoinOdds` is at castles ([target-ladder](target-ladder.md)).

**Castles, kept the same day** (decision `d-20261204161700-c992`): the castles taken after their food ran out began the siege with a median of 348 food, against 518 for all castle sieges (none began empty), so they starve before the simulator's 26 to 32 days for a full store. The check now asks for a median of 14 days or more. A castle falls before a town, and no AI camp storms a fed castle before day 10.

## Configuration

### Config File: `Main/_Module/ModuleData/configs/siege_clock.json`

```json
{ "starveClock": true, "townSiegeRation": 0.25, "townFoodStockBonus": 900, "besiegerSiegeForage": 0.7,
  "stormCaution": 3, "stormCautionDaysCastle": 21, "stormCautionDaysTown": 42, "stormEarliestDayCastle": 10, "aiWallHitFactor": 0.06 }
```

The provider is a `Reuse.Singleton`: an edit needs a full application restart, not a new campaign. There is no MCM setting.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/SiegeClock/SiegeClockService.cs` | All rules, on plain values |
| `Main/Features/SiegeClock/SiegeClockConfigProvider.cs` | Load and range validation |
| `Main/Features/SiegeClock/TownRationFacts.cs`, `AiBesieger.cs` | Boundary reads of `Town` (the ration) and `MobileParty` (which besieger is the AI: it forages, and its engines hit walls less often) |
| `Main/Features/SiegeClock/SiegeClockModule.cs` | Module, patch categories `Patch182_SiegeClock` and `Patch184_CoopSiegeClock`, statics |
| `Main/Features/SiegeClock/Hooks/AssaultClockTranspiler.cs`, `AssaultClockHook.cs`, `BesiegerCamp_StartingAssaultOnBesiegedSettlementIsLogical_Patch.cs` | The assault clock and the storm caution |
| `Main/Features/SiegeClock/Hooks/CoopSiegeAssaultReadiness_Evaluate_Patch.cs` | The same two swaps in BannerlordCoop's copy of the assault test |
| `Main/Features/SiegeClock/Hooks/SettlementHelper_IsGarrisonStarving_Patch.cs` | The rationed starvation test |
| `Main/Features/SiegeClock/Cheats/SiegeClockCheats.cs`, `SiegeClockReport.cs` | Read-only `taom.print_siege_clock`: the engine reads, and the pure formatting |
| `Main/Features/SettlementFood/Models/TaomSettlementFoodModel.cs` | Ration refund and store limits |
| `Main/Features/CulturalFeats/Models/TaomFoodConsumptionModel.cs` | Forage factor |
| `Main/Features/Siege/Models/TaomSiegeEventModel.cs` | The AI wall hits |
| `Main/Features/CulturalFeats/HomelandStronghold.cs`, `Main/Features/BattleBalance/Models/TaomCombatSimulationModel.cs` | Last Stronghold: which fort has it, and its walls |
| `tools/ingame_checks/1688.toml` | In-game check manifest |
| `tools/sim/siege_ai/siege_clock.py` | The simulation of the numbers above and the gate `siege-clock` (`tools/data_gates.py`) |

## Dependencies

- `IPlayerControlQuery` (CoopInterop): who is a player.
- `HomelandStronghold` (CulturalFeats), which reads `ICulturalFeatsService` and `ICultureConversionStore`.
- `IPathService` and `IModLogger` (Core); the feature's own `ISiegeClockConfigProvider`.
- `SelfDisables` and `Outcomes` (Core.Diagnostics, Core.Logging).

## Tests

- `TAOM.Tests/Features/SiegeClock/SiegeClockConfigProviderTests.cs` and `SiegeClockShippedConfigTests.cs`: defaults, broken JSON, every range edge, NaN and infinity, one bad key keeps the others, the shipped file loads clean with the decided values.
- `SiegeClockServiceTests.cs`: clock hours (switch off, fed, starving, starved before the siege, non-finite input), the ration refund with both factors, the rationed starvation test, the store limits, the forage factor, the storm advantage, its fall with the siege's age and the earliest day at a castle, the wall hit chance, the ration of a castle and a town with the trait, and the `ExplainedNumber` application.
- `AiBesiegerTests.cs`: which besieger is the AI, on bare engine objects.
- `TAOM.Tests/Features/CulturalFeats/HomelandStrongholdTests.cs`: homeland, conquered and converted forts. The raised advantage is tested there too; `TaomCombatSimulationModelTests.cs` tests that the model asks for it.
- `tools/tests/test_siege_clock.py`: the simulator against cases worked by hand, its options, its `--check` rule, and the live map where it is installed.
- `SiegeClockReportTests.cs`: the line format, the median, the summary, the command binding. `TownRationFactsTests.cs`: a castle and a town in peace get no ration; a besieged town and a castle with the trait do. `SiegeClockBoundaryStatementTests.cs`: each line that reads the engine, held as a whole statement.
- `SiegeClockModelWiringTests.cs`: the three SubModule lines, the model calls and their order, the module, nothing persisted.
- `SiegeClockPatchTests.cs`: the assault target, its single caller, the postfix binding, the shape of both hooks, and the storm hook against a model.
- `TAOM.Tests/Migration/TranspilerSiteBindingTests.cs` (`AssaultClock_SwapsBothSites_InInstalledEngine`) and `TAOM.Tests/Core/Diagnostics/SelfDisableTranspilerSiteTests.cs` (`AssaultClock_*`): the installed IL and each bail path.
- `TAOM.Tests/Features/CoopInterop/Missions/CoopMissionBindingTests.cs`: the installed BannerlordCoop build still replaces the engine method and still has one clock read and one advantage read to swap.

## How to verify in game

**Preconditions:** a campaign, a restart after editing the JSON, and a siege between two AI realms.

1. Game start: `taom.siege-clock.patch` passes with `sites=2 advantage=1`. On a co-op server `taom.siege-clock.coop-patch` also passes with `sites=1 advantage=1`. The second number is the storm rule; a build without it writes the first only.
2. A fed fort under siege: `taom.siege-clock.held` rises above 0, and a besieger of about the same strength does not assault. A strong one waits too (section 6 has the days).
3. A fort whose food reached 0 during its siege: `taom.siege-clock.running` rises above 0.
4. A town starved: `taom.siege-clock.ration-starving` rises above 0. If it stays at 0, the postfix was inlined: use the fallback in section 3.
5. For each ended siege record the day and the cause (assault, besieger food, cohesion, relief, left). Run `taom.print_siege_clock` (cheat mode, read only) while each siege runs and again on its last day: its line for the fort gives the day, store and limit, food change, days starving and clock hours, and the strength ratio, besieger food days and cohesion that explain how it ends. The simulator's targets, a town median of 42 days among sieges that end by assault after food out and castles 26 to 32, assume no relief; in the campaigns few sieges last that long ("Measured in campaigns").
6. Market food: a besieged town with an empty store draws food from its market every second day (`ItemConsumptionBehavior.GetFoodFromMarket`, `:98-106`), and the starve clock waits while it lasts. One market item is worth about two store items, so 100 items add 4 to 5 days and 200 add 8 to 9 (simulated; the real amount is UNVERIFIED). Measure the median M left when the store empties: `taom.print_siege_clock` prints the market food of each besieged town and, in its last line, the median over the besieged towns whose store is empty (the sum `TownHelpers.GetTownFoodAndMarketStocks` makes, `Helpers.TownHelpers.cs:21-28`, which is the one the market step reads at `ItemConsumptionBehavior.cs:101`). Run it each day: a town counts from the day its store reaches 0. Then lower `townFoodStockBonus` by 2 x M, rounded to 50.
7. The storms: the war ledger writes a `t=siege ev=storm` line when an assault starts, with the siege day, the strength of the camp (`camp=`) and of the defenders (`dstr=`), the walls and the strength of the relief beside the camp (`rel=`) ([war-chronicle](war-chronicle.md)). `python tools/analyze_war_ledger.py` prints the won and lost storms with their median day and ratio, and the storms by `rel / camp`. A storm of an AI camp before day 10 is at a town, at a castle that starves or at one with nobody inside, and an AI camp does not reach `walls=0.00` at walls of level 2 or 3 before about day 14 (an engineer with the perks of section 7 breaks level 2 in about 16 to 20 days).
8. The homeland forts of the small realms: their storms come later than at other forts, and per fort they are lost no more often than other forts. Count per fort, not per siege: weak camps avoid these forts, so most sieges they get are strong ones. In B4 30 percent of their sieges ended with `out=taken` against 19 percent elsewhere, but 12 percent of their forts were lost at least once against 15 percent, and their storms came on a median siege day of 14.9 against 11.9.

Steps 1 (without co-op) to 4 passed in the B4 session (`python tools/ingame_verdict.py --issue 1688`); the co-op check was not reached. Cost: ten runs of 20 days from the day-80 save of B5, five with the ladder, garrison strength and the siege clock on and five with them off, show no difference past the run-to-run spread (all off: 1.5 percent faster per 5 s window, against a spread of 13.9 percent; review page, "Tick cost, ten runs"). The per-call budget is still unmeasured.

## Risks

- **A frozen map:** sieges of 4 to 6 weeks and stronger garrisons can end in too few captures. The measured 100 days before both had 97 captures of 61 forts. The first 100 days with both, without the earliest day and the limit for a second army, had 30 captures, 3 of them towns, and 108 sieges. With all values, campaign B4 took 32 forts in its first 100 days and 61 in 200, so the map did not freeze. The limits stay at 15 captures in 100 days and 25 sieges started in any 25 days. Under them, first lower `stormCautionDaysCastle` to 15 (`--check` refuses 14: a camp of 3 times would be in the median castle on day 13), then raise `CastleJoinOdds` ([target-ladder.md](target-ladder.md)) to 3, then `ArmyShareOfWarParties` ([army-targeting.md](army-targeting.md)) to 0.5. If the camps leave before they storm, raise `besiegerSiegeForage` to 0.8.
- **Attackers that storm a small realm's fort and lose**: the battle counts the trait as 1.5, and the decision counts 1.5 to the engine's exponent times the caution: about 2.65 on the first day (ram and tower built) and about 1.38 when the caution is gone. So the AI waits for better odds than the battle needs for most of the siege, and at its end for slightly lower ones. The war ledger shows the lost storms.
- **A small realm that grows** keeps the trait on forts of its own culture only, so its other conquests fall as easily as other forts.
- **Cohesion:** without boosts all four simulated 1.2 times armies end on day 21. In campaign B4 no army ended for lack of cohesion (374 army ends, none `CohesionDepleted`), but only 8 of 49 town sieges lasted over 21 days. The scale of the AI's boost chance (`Army.cs:286-327`) is still UNVERIFIED.
- **Saves:** no new data. A siege in progress changes at once (a fed fort's clock goes back to the grace). Old stores need about 19 to 26 days of peace to fill to the new cap, and a town misses about 90 prosperity once per refill (`DefaultSettlementProsperityModel.cs:137`).
- **The player:** his own camps hit walls as before, and an AI camp at his fort needs weeks to break its walls. A player whose clan has the culture of such a realm has the trait on its homeland forts too, and a player who besieges one has a longer siege and a harder simulated assault; a battle he fights is as before. A town he starves out lasts longer. His own party and the parties of his clan get no forage, so a long starve-out needs supply. The AI lords in a camp he leads do forage, because the rule asks who leads the party and which clan it belongs to, and not who leads the camp; that is kept on purpose. An AI lord whose army he joined waits longer before the assault, at a fed castle until day 10. An army of his realm that comes to his siege can take the camp over (the engine gives the command to a ruler, then to an army's leader), and from then on his engines hit walls as those of an AI camp do, and the AI decides about the storm, at a fed castle not before day 10. Name both in the release note.
- **Co-op:** Coop registers no game model, and it replaces the assault method (see section 1), so the starve clock and the storm caution need `Patch184_CoopSiegeClock`. The wall hits and the trait are game models, and the server bombards. The patched `AiSiegeAssaultReadiness.Evaluate` has a second caller, `AiSiegeTerminalPolicy.ResolveFoodProblem`: when an AI besieger runs out of food, Coop storms the walls if the assault is viable and else lifts the siege. With the clock held at a fed fort the assault is viable less often, and never at a castle before the earliest day, so that besieger leaves where Coop alone would have stormed. That is the same rule as the rest of the feature: a fed fort holds. A Coop update after which the patch does not find its two calls in `AiSiegeAssaultReadiness` turns both off with a warning, and sieges in that session end by the vanilla storm rule. The AI and the daily town tick run on the server; a client with another `siege_clock.json` shows wrong tooltips only. A client also does not learn of a fort that converted after he joined (`CultureConversionBehavior` writes the store on the server only), so his tooltip can show the ration of the trait there until he joins again. Not yet run in a co-op session.
- **Other siege features** (staged siege, long defeat, Red Arrow, Postern Gate, siege defense, siege forces, hold the walls, #1283 free garrisons): none reads these seams. Red Arrow and Postern Gate gain time.
- **Thread and cost:** `ClockStart` runs 1 or 2 times per assault decision (about 3 per hour for each AI camp leader with preparations complete) and `StormAdvantage` once (one `Pow`). The wall hit chance runs once for each shot at a wall, at most about 60 a day for one siege. The trait costs a culture compare, a dictionary lookup and a feat scan at each read of a besieged fort's advantage or food, and nothing for a fort in peace. The AI asks the storm rule on the engine's AI task, one party after the other; `MapScreen.OnPostFrameTick` starts that task and `Campaign.RealTick` waits for its end before the hourly events, the daily town tick and the bombardment run. The hook and the trait only read there: the siege's start time, the config, the fort's culture and the conversion store, which the hourly event writes after that wait (and the session's start before any of it). UNVERIFIED: a change of owner between the start of the task and that wait (a menu action, a console command, a co-op message); the worst result is one wrong answer for one check.

## Changelog

- 2026-12-02: the four levers added (#1688).
- 2026-12-02: `taom.print_siege_clock`, a margin of 0.01 food per day on the rationed starvation test, and tests for the boundary lines of the clock, the postfix and both fact factories.
- 2026-12-02: `Patch184_CoopSiegeClock`, so the starve clock also runs in a BannerlordCoop campaign; the rationed starvation test now uses the same meal as the refund.
- 2026-12-03: the storm caution that falls with the siege's age, the AI wall hits, forage 0.7 and the trait Last Stronghold, after a campaign of 100 days in which 202 sieges ended after a median of 5 to 7 days with the food hardly touched; the simulator got the walls, the ranged engines, the AI's three building plans and the trait.
- 2026-12-03: no AI storm at a castle that still has food before siege day 10 (`stormEarliestDayCastle`), after the first run with the storm caution had 16 of 38 storms before that day.
- 2026-12-04: no value change after four campaigns of 200 days; the targets are now the simulator's, beside what the campaigns measured ("Measured in campaigns"), the small realms are judged per fort, and a castle taken after its food ran out falls after a median of 14 days or more.
- 2026-12-04: the wall check expects no AI break of walls of level 2 or 3 before about day 14 (it was about day 30), because the camp engineer's perks make the bombardment about 1.65 times as fast as the simulator's.
- 2026-12-05: the campaign tick cost of the three parts, measured in ten runs: no difference past the run spread.

## GitHub Issue

- **Issue:** #1688: campaign AI, defend besieged forts, value fiefs by what they produce, longer sieges
- **Status:** Open
