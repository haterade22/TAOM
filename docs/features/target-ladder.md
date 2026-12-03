# Target Ladder

## Overview

Decides how much an AI army wants to attack, retake or defend a castle or town. Each choice gets a rung (a fixed weight for the kind of move), multiplied by what the fort is worth: its village production, how near the enemy's nearest fort is, and its rank in the realm (crown, key or standard). It is the second layer of [army-targeting](army-targeting.md), and one JSON switch turns it off.

## Why This Exists

- **Vanilla behavior:** the value term of the engine's target score is the cube root of a value that starts at 750,000 for a town, so every town is nearly equal to every other. A defence is scored by the army's own strength, so a large army is drawn to any weak siege, more armies join the same one until the friends on their way pass about 1.9 times the besiegers, and an attack on a weak garrison far away can outscore the defence of the capital.
- **TAOM requirement:** the maintainer's order of moves (2026-12-02): attack a winnable town, defend a town, retake a town, defend a castle in reach, retake a castle. Distance weighs a lot, army strength less, fort value more. Each realm has a crown fort, and the nearest foreign fort is a heavy factor. Most of the game is permanent war between Good, Evil and Neutral realms.
- **Without this feature:** home defence (`BesiegedFortDefenderMultiplier`) makes every besieged fort equally urgent, so Minas Tirith and an inland castle compete on distance alone.

The rules were turned into 20 scenarios and simulated before the build ([review page](../reviews/garrison-siege-ai-2026-12-02.md)). The formula before this job passes 4 of the 20, home defence alone passes 8, the ladder passes 20 (`python tools/sim/siege_ai/ladder_sim.py`).

## Architecture

### Design Challenge

The engine multiplies strength, value and distance inside one method, `DefaultTargetScoreCalculatingModel.GetTargetScoreForFaction`, and the caller `AiMilitaryBehavior` multiplies the result by a distance score, cohesion and party size. Three facts shaped the design:

- The siege gate compares the strength passed in with twice the defence estimate. Passing a scaled strength moves the gate without touching the engine (`2 / AttackOdds`). The same strength also enters the engine's strength ratio: the ratio reaches its cap of 2 at the lower odds, and defenders near the fort weigh less.
- The same method also feeds `CurrentObjectiveValue`, which decides whether an army buys cohesion. A travel penalty there would disband armies on the march, so the travel term sits in the `Patch22` postfix, which only the hourly target choice reads.
- The engine rewrites `Army.ArmyType` with each order, and it writes `Defender` for a patrol and a visit too (`SetPartyAiAction.cs:37, 52, 116`). So "on its way to defend" is read from the army's target and its leader's behavior.

### Solution Approach

`TaomTargetScoreModel` hands the engine's own method to `TargetScorer`. The scorer picks the strength to ask with, asks, and multiplies a positive answer:

```
score = engine score / geography^0.33 * production^0.3 * strategic * tier * rung * covered * 0.25
```

| Factor | Meaning |
|---|---|
| geography | The engine's own factor (distance to the middle of the realm) is divided out: the maintainer's rule is the nearest foreign fort, not the middle |
| production | The fort's village goods against the median fort of its realm, from `fort_values.json` |
| strategic | `1 + 2 * (1 - gaps / 3)`: 3 beside an enemy fort, 1 from 3 town gaps on. Seen from the realm that holds or lost the fort, against every realm and independent clan it is at war with |
| tier | Crown 8, key 2.5, standard 1. It counts for a defence and a retake by the fort's home realm. The last fort of a realm is always its crown |
| rung | Attack town 4.5, attack castle 1.5, retake town 2.5, retake castle 2.25, defend town 3.5, defend castle 2.5 |
| covered | 0.04 when another army of the realm, at least as strong as the besiegers, already goes there. The tier no longer counts then |
| 0.25 | `OverallScale`: keeps siege and relief scores at the level they had against raids and patrols |

**Strength.** An attack is legal at 1.5 times the engine's defence estimate (the engine asks 2), a retake at 1.2. A realm with an aggression multiplier (Mordor and its kin) may still attack below that, at rung 1; a retake takes the larger of the multiplier and the lower odds, and keeps its rung. A defender's strength counts up to 1.1 times the camp, so a big army is not drawn to a small siege. When the army plus the armies on their way have less than half of the camp, there is no relief. A lone lord on his way does not count as a friend, and a relief army counts from the moment it marches: while it gathers, the engine gives it a gathering fort as target and never the besieged one (`Army.cs:663, 683, 727`).

**A running siege.** The engine multiplies the score of a siege in progress by 4. The ladder replaces the rung there by `max(1, rung * 1.3 / 4)`, so the two never stack and an army does not turn around when its camp stands.

**Travel.** A siege takes the engine's own travel curve of a defence (1.25 at the gate, 0.1 at 8 days). The engine gives it only to defenders, and without it the order of the rungs changes with distance. At 8 days and more the engine drops a defender; a siege keeps 0.1.

**What stays.** Commitment, priority lists, war theaters, the home siege rule, relief awareness and the War Chronicle focus of [army-targeting](army-targeting.md) multiply after the ladder for a siege. For a relief, only the War Chronicle focus and the MCM slider Home Defence Priority do: the slider over its default (`slider / 1.6`) takes the place of `BesiegedFortDefenderMultiplier`. Raids and patrols do not change. The defence of a fort not yet besieged keeps its old score times 0.25, and the defence of a village its old score times `VillageDefence` (0.5). At the same distance and equal strength a lone lord then defends his village before he raids one, and relieves a castle before both.

**Decisions.**

- Edoras is Rohan's crown and Helm's Deep is second (the maintainer, 2026-12-02). Grimslade lost its key rank, because as a key fort it scored above Helm's Deep.
- No gateway term (a bonus for a castle in front of a crown). The simulator showed that exposure does the same work.
- Allied relief ships off. The engine never offers an ally's fort as a defence target, so it needs its own candidate pass; the simulator holds the weight for a later build.
- Faction identity is `MapFaction.StringId`, never the culture: Gondor, Mordor and Dunland share the culture `empire`.

### Component Diagram

```
army_targeting.json "Ladder"      fort_values.json <- tools/generate_fort_values.py
          |                              |
ArmyTargetingConfigProvider       FortValueProvider
                 \                /
               TargetLadderService (pure arithmetic)
                        |
TaomTargetScoreModel -> TargetScorer <- FortStanding (geography, exposure, last fort)
                        |     ^
                        |     SiegeSituation (besiegers, relief on the way, travel days)
                        v
               ArmyTargetingService (commitment, theaters, focus)

AiMilitaryBehavior_CalculateDistanceScoreForBesieging_Patch -> TargetScorer.SiegeTravelTerm
```

## Configuration

### Config File: `Main/_Module/ModuleData/configs/army_targeting.json`, object `Ladder`

Read once per process: restart the game after an edit. An invalid value reverts to its default with a warning. A missing `Ladder` object leaves the ladder off.

| Field | Shipped | Description |
|-------|---------|-------------|
| `Enabled` | true | The switch. `false` restores home defence alone |
| `OverallScale` | 0.25 | Factor on every siege and relief score |
| `ProductionExponent` | 0.3 | Power on the production index. 0 ignores production |
| `ExposureWeight`, `ExposureRangeInTownGaps` | 2.0, 3.0 | Height and reach of the strategic term |
| `CrownMultiplier`, `KeyMultiplier` | 8.0, 2.5 | Tier weights |
| `AttackTown`, `AttackCastle` | 4.5, 1.5 | Attack rungs |
| `RetakeTown`, `RetakeCastle` | 2.5, 2.25 | Retake rungs: the fort's home realm wants it back |
| `DefendTown`, `DefendCastle` | 3.5, 2.5 | Relief rungs |
| `VillageDefence` | 0.5 | Factor on the defence of a village (lone lords only: the engine offers no village to an army) |
| `CoveredReliefMultiplier` | 0.04 | A second relief of one siege |
| `AttackOdds`, `RetakeOdds` | 1.5, 1.2 | Lowest odds against the engine's defence estimate |
| `ReliefMinOdds`, `DefenderOddsCap` | 0.5, 1.1 | Lowest odds of a relief march, and how far above the besiegers strength counts |

The weights are the simulator's. Do not tune one by hand: run `ladder_sim.py --sweep`, which prints the range of each weight in which all scenarios pass.

### Config File: `Main/_Module/ModuleData/configs/fort_values.json`

Generated. One row per castle and town: home realm, tier, production index. The tiers are authored in `tools/sim/siege_ai/fort_tiers.json` with a reason per fort. The gate `fort-values` (`python tools/data_gates.py`) fails when the file is older than the map, the tiers or the production rules. A fort without a row counts as standard, with production 1 and no home.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/ArmyTargeting/Ladder/TargetLadderService.cs` | The arithmetic: move, strength, tier, strategic term, score. `TierOf` returns a fort's `FortTier` for a viewer; `TierMultiplier` turns it into the weight, and [garrison-strength](garrison-strength.md) reads the same rank |
| `Main/Features/ArmyTargeting/Ladder/TargetScorer.cs` | Asks the engine and applies the ladder; holds the two counters |
| `Main/Features/ArmyTargeting/Ladder/FortStanding.cs` | Engine reads: geography factor, nearest fort at war, last fort |
| `Main/Features/ArmyTargeting/Ladder/FortValueProvider.cs` | Reads `fort_values.json` |
| `Main/Features/ArmyTargeting/Ladder/LadderConfig.cs` | The config object; validated in `ArmyTargetingConfigProvider` |
| `Main/Features/ArmyTargeting/SiegeSituation.cs` | Besieger strength, relief on the way, travel days |
| `Main/Features/ArmyTargeting/Models/TaomTargetScoreModel.cs` | The engine hook |
| `tools/generate_fort_values.py` | Writes `fort_values.json` |
| `tools/sim/siege_ai/ladder_sim.py` | The simulator with the 20 scenarios |
| `tools/sim/siege_ai/ladder_parity.py` | Writes the cases that hold the C# to the simulator |

## Dependencies

- `IMapReachAdapter`: path distance to the nearest fort of a realm, cached per campaign day and dropped when a fort changes hands.
- `IArmyTargetingService`: aggression, home defence slider, and every factor after the ladder.
- `DefaultSettlementValueModel.GeographicalAdvantageForFaction` is private; `FortStanding` binds it once. If an engine bump renames it or changes its parameters, `ReflectionSiteBindingTests` and `FortStandingTests` fail and the game divides by 1.

## Tests

- `TAOM.Tests/Features/ArmyTargeting/Ladder/LadderParityTests.cs`: the cases of `ladder_parity.json` (20 per move), each scored by the C# with the shipped weights and compared with the simulator. `tools/tests/test_ladder_parity.py` fails when the fixture is older than the simulator or the weights.
- `TargetLadderServiceTests.cs`, `TargetScorerTests.cs`, `FortStandingTests.cs`: the arithmetic with non-finite input, the questions to the engine, the engine reads on bare objects.
- `LadderConfigValidationTests.cs`, `FortValueProviderTests.cs`, `FortValueShippedTableTests.cs`: validation, and the shipped table (one crown per realm, Edoras before Helm's Deep).
- `SiegeSituationTests.cs`, `Hooks/BesiegingDistanceScorePatchTests.cs`, `TAOM.Tests/Adapters/MapReachAdapterTests.cs`: besiegers and friends, the travel term after the border rescue, the distance of a fort the realm itself holds.
- `TAOM.CoopCompat.Tests/TargetScoreBaseDelegateTests.cs`: a patch on the engine's method, such as Coop's, runs through the model's delegate.
- `tools/tests/test_ladder_sim.py`, `tools/tests/test_generate_fort_values.py`.

## How to verify in game

**Preconditions:** a campaign with AI wars; any save. MCM "Enable AI Strategic Intelligence" on. The manifest is `tools/ingame_checks/1688.toml`.

1. Play or observe until AI armies besiege forts. The `[Session]` summary of the log counts `taom.army-targeting.ladder-siege` above 0.
2. Wait until a fort of an AI realm is besieged. `taom.army-targeting.ladder-relief` is above 0.
3. A person watches a war: the realm defends its crown before a castle, one army goes to each siege, and armies do not cross the map for a weak garrison.

All of this is UNVERIFIED in game.

## How to change a fort's rank

1. Edit the realm in `tools/sim/siege_ai/fort_tiers.json` (`crown`, `key`, and the reason).
2. Run `python tools/sim/siege_ai/ladder_sim.py`. All 20 scenarios must pass.
3. Run `python tools/generate_fort_values.py --apply`. No code changes are needed.

## How to change a weight

1. Edit it in the `Ladder` object of `army_targeting.json`, and the same default in `LadderConfig.cs` (a test holds the two equal).
2. Run `python tools/sim/siege_ai/ladder_sim.py --sweep`. All 20 scenarios must pass, and the sweep prints how far each weight can move, except `OverallScale` and `VillageDefence`, which `tools/tests/test_ladder_sim.py` holds.
3. Run `python tools/sim/siege_ai/ladder_parity.py --write`.
4. Update the number in `LadderConfigValidationTests.Defaults_CompiledValues_MatchSpecification` and the worked rows of `TargetLadderServiceTests` that use the weight, then run the `ArmyTargeting` tests.

## Performance

The model method runs for each candidate of each thinking lord, on the order of 1e5 times per campaign day. The ladder adds:

| Work | When |
|---|---|
| Two dictionary reads and one comparison | Every siege candidate |
| A second engine question | Only an attack by a realm with an aggression multiplier above 1.33, and only after the first answer was positive |
| Geography, exposure and last fort | Only after a positive engine answer. Exposure is one cached read (two dictionary reads and one clock read) for each enemy realm with forts |
| One sum over the camp and one over the realm's armies | A besieged fort of the own realm |
| One distance read | The travel term, for each fort that passed the border check |

Per candidate nothing allocates except the one `TargetScoreContext`, now only for a positive score. The reach cache behind the exposure rebuilds its small tables once per campaign day and after a fort changes hands. The campaign speed with the ladder on is not measured yet; the check is owed in the manifest.

## Changelog

- 2026-12-02: first version (#1688).

## GitHub Issue

- **Issue:** #1688
- **Status:** Open until the rest of the siege AI job has shipped; in-game checks owed
