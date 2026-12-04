# Target Ladder

## Overview

Decides how much an AI army wants to attack, retake or defend a castle or town. Each choice gets a rung (a fixed weight for the kind of move), multiplied by what the fort is worth: its village production, how near the enemy's nearest fort is, and its rank in the realm (crown, key or standard). It is the second layer of [army-targeting](army-targeting.md), and one JSON switch turns it off.

## Why This Exists

- **Vanilla behavior:** the value term of the engine's target score is the cube root of a value that starts at 750,000 for a town, so every town is nearly equal to every other. A defence is scored by the army's own strength, so a large army is drawn to any weak siege, more armies join the same one until the friends on their way pass about 1.9 times the besiegers, and an attack on a weak garrison far away can outscore the defence of the capital.
- **TAOM requirement:** the maintainer's order of moves (2026-12-02): attack a winnable town, defend a town, retake a town, defend a castle in reach, retake a castle. Distance weighs a lot, army strength less, fort value more. Each realm has a crown fort, and the nearest foreign fort is a heavy factor. Most of the game is permanent war between Good, Evil and Neutral realms.
- **Without this feature:** home defence (`BesiegedFortDefenderMultiplier`) makes every besieged fort equally urgent, so Minas Tirith and an inland castle compete on distance alone.

The rules were turned into 20 scenarios and simulated before the build (there are 27 now) ([review page](../reviews/garrison-siege-ai-2026-12-02.md)). The formula before this job passes 4 of the 20, home defence alone passes 8, the ladder passes 20 (`python tools/sim/siege_ai/ladder_sim.py`).

## Architecture

### Design Challenge

The engine multiplies strength, value and distance inside one method, `DefaultTargetScoreCalculatingModel.GetTargetScoreForFaction`, and the caller `AiMilitaryBehavior` multiplies the result by a distance score, cohesion and party size. Three facts shaped the design:

- The siege gate compares the strength passed in with twice the defence estimate. Passing a scaled strength moves the gate without touching the engine (`2 / AttackOdds`). The same strength also enters the engine's strength ratio: the ratio reaches its cap of 2 at the lower odds, and defenders near the fort weigh less.
- The same method also feeds `CurrentObjectiveValue`, which decides whether an army buys cohesion. A travel penalty, a weak-camp hold penalty, or a home-siege weak-camp damper on the camp itself there would disband armies on the march or in a weak camp, so all three sit in the `Patch22` postfix, which only the hourly target choice reads.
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
| covered | 0.04 when the other armies of the realm that already go there have together at least 1.25 times the camp. The tier no longer counts then |
| 0.25 | `OverallScale`: keeps siege and relief scores at the level they had against raids and patrols |

**Strength.** An attack is legal at 1.5 times the engine's defence estimate (the engine asks 2), a retake at 1.2. A town may be besieged from 1.0 times the estimate (`StarveTownOdds`), at the rung `StarveTown` (2.25): below every defence and every retake of a town, above an attack on a castle. Such a camp is too weak to storm early and waits for hunger. A town with the trait Last Stronghold has no such siege. A realm with an aggression multiplier (Mordor and its kin) may still attack below 1.5, at rung 1; at a town that is no Last Stronghold its attempt takes the rung of the weak siege. Once a camp stands, the engine asks no odds, so the ladder compares the camp (and an army that would join it) with the normal odds against the strength inside times `1 + 0.33 * wall level`, reduced as the town's food falls below 100 (`w - 0.5 * (w - 1) * (100 - food) / 100`, mirroring the engine). That estimate still leaves out the engine's realm term (about 7 percent of it for the camp's own siege) and the lords' roll and aggressiveness (up to 0.3 times the defenders), so near the normal odds the class can differ from the entry probe. At a town below the normal odds, the camp keeps the weak rung, or rung 1 at a Last Stronghold; in the hourly choice it holds its siege by `WeakCampFactor` (2.0) or the parity floor needed to hold at least its start score at high aggression, applied through `SiegeTravelTerm` in the `Patch22` postfix so `CurrentObjectiveValue` keeps the normal running score for cohesion (a lower hold made 74 of 131 town sieges flip in the campaign of 2026-12-04). While an own fort of the party's kingdom is under a hostile siege, a weak town siege is damped by `HomeSiegeWeakScale` (0.35) up to `HomeSiegeWeakFullDays` (2.5) travel days from the nearest besieged own fort, ramping linearly to 1.0 at `HomeSiegeWeakFadeDays` (5.0). Fresh starts and armies joining an AI-led camp take the damper on the ladder score, while a party already in its own AI-led weak town camp takes it in `SiegeTravelTerm` (`Patch22`) so `CurrentObjectiveValue` stays intact for cohesion and the hourly product matches; castles, normal-odds sieges, parties in an assault at that town, and player-led sieges (both members and joiners) are not damped. Castles, and towns with the rule off, keep the old way; a retake takes the larger of the multiplier and the lower odds, and keeps its rung. A defender's strength counts up to 1.1 times the camp, so a big army is not drawn to a small siege. A relief marches only when the army plus the armies on their way have enough: the strength of the camp for a normal castle, half of it for a town, a key or crown castle and the last fort. A castle the realm took from its home realm counts as normal. A lone lord on his way does not count as a friend, and a relief army counts from the moment it marches: while it gathers, its leader has the order to go to a gathering point and not the order to defend (`Army.cs:663, 683, 727`).

**Why 1.25 covers a fort.** An AI party with the defend order starts the battle only when its own army and the parties with the same order beside the besieger are together above 1.2 times the camp (`MobilePartyAi.cs:1190-1247`; the garrison is not in that sum). Below that it waits beside the camp, and the fort can fall while it looks on. It joins the battle of a stronger ally without this limit (`:1248`), and the garrison comes out when it and the parties beside the camp have more than 2 times the enemy (`SallyOutsCampaignBehavior.cs:94`). So an army of 1.0 to 1.2 still calls for help, and two armies of equal strength go to one siege together. An army that is strong enough alone keeps the others away. An army of 1.0 without help can still wait; more than 0.85 times the camp also lowers the score of the besiegers ([relief awareness](army-targeting.md)).

**Known limits of the relief rule.**

- The ladder compares `EstimatedStrength`. The engine's own test counts the camp's cavalry 10 percent and its horse archers 15 percent higher (`DefaultMilitaryPowerModel.cs`), so against a camp of riders an army of 1.25 may wait for a little more help.
- The cover has no distance: two armies that are still days away can send away a third one beside the fort. In the moving model this happens about twice in 200 days on the whole map, and a rule for it changes no other number.
- The engine asks this score for the cohesion too, with the attached members only (`DefaultTargetScoreCalculatingModel.cs:63`). A relief of a normal castle whose members are still on their way can be under the limit there, and its leader buys no cohesion until they arrive.

**A running siege.** The engine multiplies the score of a siege in progress by 4. The ladder replaces the rung there by `max(1, rung * 1.3 / 4)`, so the two never stack and an army does not turn around when its camp stands.

**A second army at a castle.** The engine asks for odds only at the start of a siege. After that an army of the same realm may choose the fort until the camp has 5 to 6 times the men inside. In a run of 100 days two or three armies met like that in 26 of 38 storms, all at castles. So a castle that the own realm besieges already scores 0 for an army outside that siege as soon as the camp has `CastleJoinOdds` (2.0) times the strength inside. The question comes before the engine is asked. An army that started with the full odds has about 2 to 3 times the men inside, so it is alone there unless it loses men. Below 2.0 a second army may come, also after a lost relief battle. The rule leaves out: a town, which often needs two armies; the army's own siege; and a siege that a player or a player's clan leads, so the armies of the player's realm still come to help. An army on its way gets 0 at its next decision (every 3 hours) and picks another target. Without another siege or relief in reach it goes to a settlement, and the engine disbands it after 48 idle hours. An army with less than 3 hours to go can still join. The storm rule has the other half: no storm at a fed castle before day 10 ([siege-clock](siege-clock.md) section 6).

**Travel.** A siege takes the engine's own travel curve of a defence (1.25 at the gate, 0.1 at 8 days). The engine gives it only to defenders, and without it the order of the rungs changes with distance. At 8 days and more the engine drops a defender; a siege keeps 0.1.

**What stays.** Commitment, priority lists, war theaters, the home siege rule, relief awareness and the War Chronicle focus of [army-targeting](army-targeting.md) multiply after the ladder for a siege. For a relief, only the War Chronicle focus and the MCM slider Home Defence Priority do: the slider over its default (`slider / 1.6`) takes the place of `BesiegedFortDefenderMultiplier`. Raids and patrols do not change. The defence of a fort not yet besieged keeps its old score times 0.25, and the defence of a village its old score times `VillageDefence` (0.5). At the same distance and equal strength a lone lord then defends his village before he raids one, and relieves a castle before both.

**Decisions.**

- Edoras is Rohan's crown and Helm's Deep is second (the maintainer, 2026-12-02). Grimslade lost its key rank, because as a key fort it scored above Helm's Deep.
- No gateway term (a bonus for a castle in front of a crown). The simulator showed that exposure does the same work.
- Allied relief ships off. The engine never offers an ally's fort as a defence target, so it needs its own candidate pass; the simulator holds the weight for a later build.
- A normal castle asks for equal strength (2026-12-03). The maintainer's order says "defend a town in any condition" and "defend a castle when it is possible". Half of the camp for every fort sent armies that could only stand and wait. Four outside models and three more plans were compared in a simulated campaign ([review page](../reviews/garrison-siege-ai-2026-12-02.md), "When does a relief march?"). A time limit for a wait was left out: it needs saved state and gave little more.
- A castle siege with 2.0 times the men inside takes no second army (2026-12-03). 1.5 is too low to finish a siege, and the limit alone lets the second hundred days run away. Four outside models attacked two plans and gave four more; each was simulated over 100 and 200 days ([review page](../reviews/garrison-siege-ai-2026-12-02.md), "Who may join a siege").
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
| `CoveredReliefMultiplier` | 0.04 | One more relief of a siege that has enough |
| `AttackOdds`, `RetakeOdds` | 1.5, 1.2 | Lowest odds against the engine's defence estimate |
| `ReliefMinOdds`, `CastleReliefMinOdds` | 0.5, 1.0 | Lowest odds of a relief march; the second is for a normal castle |
| `CoverOdds` | 1.25 | The odds from which the armies on their way are enough. Below 1.2 they do not start the battle |
| `StarveTown`, `StarveTownOdds` | 2.25, 1.0 | The rung and the lowest odds of a weak siege of a town. `StarveTownOdds` at 1.5 or above turns it off for attacks, at 1.2 or above for retakes |
| `WeakCampFactor` | 2.0 | The lowest hold of a standing weak camp at a town, in place of the engine's 4. The code raises it where a realm's aggression (with the MCM scale) needs more, so the stay is never below the score that started the siege (a lower hold made 74 of 131 town sieges flip in the campaign of 2026-12-04) |
| `HomeSiegeWeakScale` | 0.35 | Damper on a weak town siege while an own fort is besieged within `HomeSiegeWeakFullDays`. 1.0 turns the rule off |
| `HomeSiegeWeakFullDays` | 2.5 | Travel days to the nearest besieged own fort up to which the full `HomeSiegeWeakScale` damper applies |
| `HomeSiegeWeakFadeDays` | 5.0 | Travel days at which the damper returns linearly to 1.0; must exceed `HomeSiegeWeakFullDays` |
| `CastleJoinOdds` | 2.0 | The odds from which a castle siege takes no second army of the realm. 6 is the engine's own limit; the rule then acts only on an army that already besieges another fort |
| `DefenderOddsCap` | 1.1 | How far above the besiegers a defender's strength counts |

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
| `Main/Features/ArmyTargeting/SiegeSituation.cs` | Besieger strength, garrison strength, which siege is the own realm's, relief on the way, travel days |
| `Main/Features/ArmyTargeting/Models/TaomTargetScoreModel.cs` | The engine hook |
| `tools/generate_fort_values.py` | Writes `fort_values.json` |
| `tools/sim/siege_ai/ladder_sim.py` | The simulator with the 27 scenarios |
| `tools/sim/siege_ai/ladder_parity.py` | Writes the cases that hold the C# to the simulator |

## Dependencies

- `IMapReachAdapter`: path distance to the nearest fort of a realm, cached per campaign day and dropped when a fort changes hands.
- `IArmyTargetingService`: aggression, home defence slider, and every factor after the ladder.
- `DefaultSettlementValueModel.GeographicalAdvantageForFaction` is private; `FortStanding` binds it once. If an engine bump renames it or changes its parameters, `ReflectionSiteBindingTests` and `FortStandingTests` fail and the game divides by 1.

## Tests

- `TAOM.Tests/Features/ArmyTargeting/Ladder/LadderParityTests.cs`: the cases of `ladder_parity.json` (30 per move), each scored by the C# with the shipped weights and compared with the simulator. `tools/tests/test_ladder_parity.py` fails when the fixture is older than the simulator or the weights.
- `TargetLadderServiceTests.cs`, `TargetScorerTests.cs`, `FortStandingTests.cs`: the arithmetic with non-finite input, the questions to the engine, the engine reads on bare objects.
- `LadderConfigValidationTests.cs`, `FortValueProviderTests.cs`, `FortValueShippedTableTests.cs`: validation, and the shipped table (one crown per realm, Edoras before Helm's Deep).
- `SiegeSituationTests.cs`, `Hooks/BesiegingDistanceScorePatchTests.cs`, `TAOM.Tests/Adapters/MapReachAdapterTests.cs`: besiegers and friends, whose siege it is and who leads it, the travel term after the border rescue, the distance of a fort the realm itself holds.
- `TAOM.CoopCompat.Tests/TargetScoreBaseDelegateTests.cs`: a patch on the engine's method, such as Coop's, runs through the model's delegate.
- `tools/tests/test_ladder_sim.py`, `tools/tests/test_generate_fort_values.py`.

## How to verify in game

**Preconditions:** a campaign with AI wars; any save. MCM "Enable AI Strategic Intelligence" on. The manifest is `tools/ingame_checks/1688.toml`.

1. Play or observe until AI armies besiege forts. The `[Session]` summary of the log counts `taom.army-targeting.ladder-siege` above 0.
2. Wait until a fort of an AI realm is besieged. `taom.army-targeting.ladder-relief` is above 0. After some castle sieges `taom.army-targeting.camp-full` is above 0: an army did not join one that has enough.
3. A person watches a war: the realm defends its crown before a castle, no army that is clearly weaker than the camp waits beside a normal castle, and armies do not cross the map for a weak garrison. At a town, a key castle, a crown or the last fort an army of 0.5 to 1.2 times the camp may still wait for help.

All of this is UNVERIFIED in game.

## How to change a fort's rank

1. Edit the realm in `tools/sim/siege_ai/fort_tiers.json` (`crown`, `key`, and the reason).
2. Run `python tools/sim/siege_ai/ladder_sim.py`. All 27 scenarios must pass.
3. Run `python tools/generate_fort_values.py --apply`. No code changes are needed.

## How to change a weight

1. Edit it in the `Ladder` object of `army_targeting.json`, and the same default in `LadderConfig.cs` (a test holds the two equal).
2. Run `python tools/sim/siege_ai/ladder_sim.py --sweep`. All 27 scenarios must pass, and the sweep prints how far each weight can move, except `OverallScale` and `VillageDefence`, which `tools/tests/test_ladder_sim.py` holds.
3. Run `python tools/sim/siege_ai/ladder_parity.py --write`.
4. Update the number in `LadderConfigValidationTests.Defaults_CompiledValues_MatchSpecification` and the worked rows of `TargetLadderServiceTests` that use the weight, then run the `ArmyTargeting` tests.

## Performance

The model method runs for each candidate of each thinking lord, on the order of 1e5 times per campaign day. The ladder adds:

| Work | When |
|---|---|
| Two dictionary reads and one comparison | Every siege candidate |
| A second engine question | An attack or retake of a town that is no Last Stronghold, or an attack by a realm with an aggression multiplier above 1.33, and only after the first answer was positive |
| Whether a town is a Last Stronghold | An attack or retake of a town with the rule on: two property reads, one dictionary read and the trait lookup of the owner's culture, whose adapter is cached per culture |
| One sum over the camp, one over the parties inside, one wall and food read | A town with a standing siege of the own realm, with the rule on |
| Last fort, and the tier of a castle | Before the engine question for a besieged fort of the own realm, after it for an attack. Two property reads and one dictionary read |
| Geography and exposure | Only after a positive engine answer. Exposure is one cached read (two dictionary reads and one clock read) for each enemy realm with forts |
| One sum over the camp and one over the realm's armies | A besieged fort of the own realm |
| One sum over the camp and one over the parties inside | A castle that the own realm besieges, for an army outside that siege. The engine makes the same two sums for an army that is in no siege, so a full camp saves the whole engine question |
| One distance read | The travel term, for each fort that passed the border check |

Per candidate nothing allocates except the one `TargetScoreContext`, now only for a positive score. The reach cache behind the exposure rebuilds its small tables once per campaign day and after a fort changes hands. The campaign speed with the ladder on is not measured yet; the check is owed in the manifest.

## Changelog

- 2026-12-04: standing weak town camps hold at `WeakCampFactor` 2.0 to stop flip loops, and weak town sieges ramp down near a besieged own fort (`HomeSiegeWeakScale` 0.35 up to 2.5 days, fading to 1.0 by 5.0 days) (#1688).
- 2026-12-04: a town may be besieged from 1.0 times the engine's estimate, at a rung under every defence, except a Last Stronghold (#1688).
- 2026-12-03: a castle siege that has 2.0 times the men inside takes no second army of the realm (#1688).
- 2026-12-03: a normal castle gets a relief only from equal strength on, and a siege is covered from 1.25 times the camp, by all armies on their way together (#1688).
- 2026-12-02: first version (#1688).

## GitHub Issue

- **Issue:** #1688
- **Status:** Open until the rest of the siege AI job has shipped; in-game checks owed
