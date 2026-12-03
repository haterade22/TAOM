# AI Strategic Intelligence — Army Targeting

## Overview

Decides which settlement an AI army marches at. Four mechanisms, in the order they matter:

1. **A bounded border rescue.** The factors on this page hold **no term for the distance to a target**; the [target ladder](target-ladder.md) has one for sieges, its travel term. Vanilla already ramps 10.0 to 0.9 across five town gaps and hard-vetoes non-adjacent targets. This page's own decision on that distance is whether `Patch22` may overturn that veto for an authored priority target, bounded by `BorderRescueRadiusInTownGaps` (3.2).
2. **War theaters** (`north`, `central`, `south`, `east`) softly bias each kingdom toward its own front. Weighting only: no war is ever forbidden.
3. **Commitment stickiness** stops Besieger armies re-optimising every 3 hours and abandoning a march.
4. **Priority lists** give scripted factions a coherent axis of advance (Mordor toward Osgiliath then Minas Tirith; Isengard toward Helm's Deep then Edoras).

**The [target ladder](target-ladder.md) sits under all of this** (#1688, on by default): it weighs attack, retake and defence by fort value, exposure and rank before the factors on this page apply. Where this page says what a relief scores, the ladder's own rungs apply while it is on.

Two more levers act when a war reaches home. Defence of your own settlements scores higher, and most of all a castle or town under siege: a kingdom raises a relief army for it and stops favouring its plans abroad. And an army that besieges counts the enemy armies that stand near its target.

## Why This Exists

- **Vanilla thrashing:** `AiMilitaryBehavior` re-scores all candidate settlements every 3 hours. A settlement that scores marginally higher makes the army divert mid-march, wasting food and influence.
- **Vanilla already discriminates on distance, and the first version of this feature had that backwards.** The distance term is `MBMath.Map((5G - d)/G, 0f, 5f, 0.9f, 10f)`. `0.9f` is the **minimum of a range whose maximum is 10.0**, so vanilla spans an 11.1x gradient from zero distance to five town gaps and already applies a 2.2x penalty by three. `CalculateDistanceScoreForBesieging` then ends with `if (bestDistanceScore < 0.1f) bestDistanceScore = 0f;`, a hard topological veto that removes non-adjacent targets before scoring at all. Stock 1.4.8 does not march armies across the map.

  The original claim here was that the 0.9 was a floor and distance was therefore nearly free. It was withdrawn on 2026-08-22 after a Codex pass and an independent simulation over the engine's own distance cache both derived the real curve. **The correction matters because it sets the tuning**: sized against a flat vanilla, the falloff produced a 44x combined spread and suppressed genuine fronts.
- **TAOM made it worse before it made it better.** The priority lists shipped entries hundreds of map units away, and `Patch22` substituted a border floor *precisely when vanilla had scored the target unreachable*, which turned the priority list into an ignore-geography list. The `Patch49` registry entry already blamed that steering for the army-gathering NRE it guards.
- **Without this feature:** armies never reach their targets, sieges rarely complete, and a kingdom under attack at home marches to the opposite corner of the map.

## Architecture

### Design Challenge

The AI target-selection system runs deep inside `AiMilitaryBehavior.AiHourlyTick` — patching the private orchestrator is fragile. The cleaner intercept is the public virtual `DefaultTargetScoreCalculatingModel.GetTargetScoreForFaction`, which is called for every (army, settlement) candidate pair.

### Solution Approach

`TaomTargetScoreModel` overrides `GetTargetScoreForFaction`. For `Besieger` armies only, it multiplies the vanilla base score by a factor from `IArmyTargetingService`:

1. **Commitment stickiness:** If the candidate settlement is the army's current `AiBehaviorObject`, apply `CommitmentMultiplier` (MCM, default 4×). The alternative must score 4× better before the AI diverts.
2. **Priority list boost:** If the army's faction has a priority list in `army_targeting.json`, earlier entries receive up to `MaxPriorityBoost` (MCM, default 3×) decaying linearly to 1× at the last entry.
3. **Strength gate bypass:** Inflates `ourStrength` **before** calling base, bypassing the vanilla `2× defender strength` hard gate that causes evil factions to sit idle. A per-faction `FactionAggressionMultipliers` value of 2.0 lets a faction siege at 1:1 parity.
4. **No term for the distance to the target.** A score-side falloff was built on 2026-08-21 and **removed on 2026-08-22**. Measured end to end it moved the crossover between a max-boost far target and a near neutral one from 4.029 to 3.746 town gaps: 0.283 gaps, in exchange for an adapter on the hot path, a three-way cache, and a path where suppressing a committed target pushed `Army.ThinkAboutCohesionBoost` under its `0.01f` gate and disbanded the army. `IMapReachAdapter` survives for `Patch22`'s rescue gate and for the [target ladder](target-ladder.md), which reads the distance to the nearest enemy fort and adds a travel term to a siege, outside the score.
5. **Theater weighting:** each kingdom holds an ordered theater list whose first entry is its primary front. A target owned by a primary-theater member scores `PrimaryTheaterWeight` (1.25), a shared non-primary theater `SecondaryTheaterWeight` (1.0), no shared theater `ForeignTheaterWeight` (0.35). Never zero.
6. **Home defence:** `Defender` missions take `ArmyDefenderPriority` (MCM, default 1.6). A castle or town under hostile siege takes the larger of that and `BesiegedFortDefenderMultiplier` (JSON, 3.0), so the slider still raises it above 3.0 and never lowers it below. With the [target ladder](target-ladder.md) on, a besieged fort takes the ladder's defend rung times slider / 1.6 in place of both.
7. **Army focus (#765):** during a War Chronicle siege window, Besieger armies of the window's attackers and Defender armies of its defender score its target times the focus multiplier. See "Army focus" below.
8. **A home siege outranks plans abroad.** While a fort of the lord's kingdom is under hostile siege and he can reach it inside the engine's defender cutoff (8.02 days), his Besieger scores lose commitment and the priority list (both 1.0), and the theater weight keeps only its penalty (at most 1.0, so a foreign front stays at 0.35). The strength inflation of mechanism 3, the `Patch22` border floor and the War Chronicle focus stay. A party that already assaults the walls of the target keeps everything.
9. **Relief armies.** Vanilla lets a lord gather an army only to attack. `AiMilitaryBehavior_AiHourlyTick_Patch` runs the same scoring once more for `Defender` with the strength of the whole army, for a lord the engine already lets create an army, while a fort of his kingdom is under siege and no Defender army still gathers. The leader of a Defender army can also chase enemy parties on his way: the engine rules that out only for the leaders of the other army types (`AiEngagePartyBehavior.cs:31`). The in-game check is in `tools/ingame_checks/1688.toml`.
10. **Relief awareness.** A Besieger score falls when an army of the target's kingdom that is at least 0.85 times as strong stands within 2 town gaps of the target: 0.35 beside it, rising in a line to 0.85 at 2 gaps.
11. **The last attacker of a besieged fort.** `AiMilitaryBehavior` rejects every defence of a fort whose `LastAttackerParty` is not an active party at war with the defender (`:435`), and `MapEvent.Initialize` writes that field with the attacker of any battle there, so a sally from the fort leaves the defender's own party in it and the kingdom forgets the siege. When a battle ends at a fort still under hostile siege, `SiegeSituation.RestoreLastAttacker` writes the camp leader back (authority only).

**One place reads the sieges.** `SiegeSituation` reads `Campaign.Current.SiegeEventManager.SiegeEvents` live, filtered by the fort's present owner and the present wars, so a clan that changes kingdom in a siege, a peace and a fallen fort need no events.

**Why nearest fortification and not `FactionMidSettlement`.** The medoid distorts wide empires by up to 3.4x (Rhûn to Gondor is 167 path units from its nearest fort but 567 from its mid), and `Kingdom.CalculateMidSettlement` re-runs on `AddClanInternal`, its removal twin, `OnFortificationAdded` and `OnFortificationRemoved`, so the anchor drifts toward whatever a kingdom is currently conquering, widening its reach in the direction it is already winning.

**Why weighting and not a gate.** A hard theater gate was designed and rejected on measurement. Minimum fortification-to-fortification gaps put Rohan to Mordor at 148 map units, Gondor to Rhûn at 167 and Rohan to Rhûn at 183: those kingdoms border each other, and a partition drawn on kingdom centroids severs four genuine fronts. Corrected so it stops severing them, a gate vetoes six pairs. A reach falloff once killed those same pairs, but it was removed on 2026-08-22. Weighting also avoids stranding a kingdom whose enemies are all foreign, which `Army.CheckInactivity` punishes by disbanding its army roughly two days later.

**Fail open, always.** A kingdom absent from `KingdomTheaters` weights at 1.0, not as foreign. Player-founded kingdoms get the runtime StringId `new_kingdom`, rebels get `<settlementId>_rebel_clan`, and neither can appear in a shipped config; failing closed would silently make the player's own realm un-besiegeable. An unmeasurable distance at the rescue gate also leaves vanilla's verdict standing: `IsWithinBorderRescueRange(NaN)` returns false.

**Why the rescue radius is its own value.** It was briefly shared with the score-side falloff radius, and widening that falloff from 3 to 6 gaps silently widened this gate too, at which point all 80 authored priority entries fit inside it and the gate bounded nothing. 3.2 gaps clears the widest genuine hostile front on the live map (Lothlorien to Gundabad, 3.08 gaps by the engine's own path cache) without admitting the whole map.

**Why no score-side distance term.** Vanilla's besieger factor is `MBMath.Map((5G - d)/G, 0f, 5f, 0.9f, 10f)`, a 10.0-to-0.9 ramp, and `CalculateDistanceScoreForBesieging` ends with `if (bestDistanceScore < 0.1f) bestDistanceScore = 0f;`. Near distance is already vanilla's job and it does it hard (the march time is not in it: the target ladder adds that, outside the score). Adding a second falloff on top bought 0.283 town gaps of crossover movement and cost a hot-path adapter, a cache with three invalidation rules, and a cohesion-disband hazard. `simplicity-criterion.md` rejects exactly that trade.

Priority list advancement is stateless — captured settlements disappear from the enemy settlement pool, so the next unconquered entry naturally becomes the highest-boosted target with no tracking required.

Only `Besieger` receives the priority and theater terms; only `Defender` receives the defence multiplier. Both receive the army focus. `Raider` gets no reach term because vanilla already hard-zeroes raiders past 5 town gaps in `GetDistanceScoreForRaiding`; it gets only the [Horde Plunder](horde-plunder.md) kingdom factor (#1645), which its own MCM switches gate and which applies with this feature's master switch off. A non-finite or non-positive `BaseScore` returns unchanged.

### Component Diagram

```
army_targeting.json
        |
ArmyTargetingConfigProvider (loads + caches)
        |
ArmyTargetingService
  - _priorityIndex:   Dict<factionId, Dict<settlementId, index>>  (built once at startup)
  - _aggressionIndex: Dict<factionId, float>                      (built once at startup)
  - _theaterIndex:    Dict<kingdomId, string[]>                   (built once at startup, [0] = primary)
  - GetTargetMultiplier(candidateId, committedTargetId?, factionId?) -> float
  - GetStrengthMultiplier(factionId?) -> float          (inflates ourStrength pre-gate)
  - IsWithinBorderRescueRange(normalizedDistance) -> bool (gates the Patch22 border floor)
  - GetTheaterWeight(attackerId?, targetOwnerId?) -> float
  - ApplyTargetScoreModifiers(TargetScoreContext) -> float
  - IsWithinDefenderSiegeReach(travelDays), IsQualifyingReliefThreat(enemy, ours)
        |
TaomTargetScoreModel : DefaultTargetScoreCalculatingModel
  - GetTargetScoreForFaction(Settlement, ArmyTypes, MobileParty, float) -> TargetScorer.Score with the engine's own method
        |
TargetScorer (Ladder/, target-ladder.md; the lines below are its way with the ladder off, and for raids and patrols)
  - ITargetScoreContextFactory.StrengthForVanilla: inflates ourStrength for a Besieger
  - asks the engine with it
  - ITargetScoreContextFactory.Create: maps ArmyTypes -> ArmyTargetingMission via ArmyMissionMapper, extracts factionId /
    target owner / settlement StringIds, and adds the siege reads after a positive base score only -> hands it to the service
        |
SiegeSituation : ISiegeSituation   (live siege reads: home siege in reach, relief armies, the last attacker)
  - also asked by AiMilitaryBehavior_AiHourlyTick_Patch (relief army) and ArmyTargetingLifecycleBehavior (battle end)
        |
IMapReachAdapter / MapReachAdapter   (Main/Adapters/)
  - GetNormalizedDistanceToNearestFortification(Settlement, IFaction) -> float (town gaps, NaN if unmeasurable)
  - day-scoped memo: settlementId -> factionId -> distance, plus a per-faction fief list
  - six-argument MapDistanceModel.GetDistance overload (the five-arg form discards navigationCapability)

MCM (TaomSettings)
  - EnableArmyStrategicIntelligence
  - ArmyCommitmentMultiplier
  - ArmyPriorityBoost
  - EvilFactionAggressionScale
  - ArmyBorderProximityFloor
  - EnableWarTheaters
  - ArmyBorderRescueRadius
  - ArmyDefenderPriority
  - HoldCapturedForts   (Hold the Walls' switch, read by the service through this provider)
        |
ArmyTargetingSettingsProvider (reads TaomSettings.Instance with defaults)
```

## Configuration

### MCM Settings (in-game, "AI Strategic Intelligence" group)

| Setting | Default | Range | Description |
|---------|---------|-------|-------------|
| Enable AI Strategic Intelligence | true | bool | Master toggle. When off, all service methods return 1.0 immediately (no-op), except the [Horde Plunder](horde-plunder.md) raider factor, which its own switches gate. |
| Commitment Multiplier | 4.0 | 1.0–10.0 | How strongly an army commits to its current target. Vanilla implicit = 1.3. |
| Priority List Boost | 3.0 | 1.0–5.0 | Score multiplier for the first entry in a faction's priority list. Decays to 1.0 at last entry. |
| Evil Faction Aggression Scale | 1.0 | 0.5–3.0 | Global multiplier on top of per-faction `FactionAggressionMultipliers`. Raise to make evil factions siege when outnumbered. |
| Border Proximity Floor | 0.15 | 0.0-1.0 | Minimum border-proximity score substituted for priority-list targets that vanilla rejects as out-of-range, **and only for targets inside the march radius**. 0.0 = vanilla behaviour. |
| Enable War Theaters | true | bool | Softly bias each kingdom toward its own front. Weighting only; no war is ever forbidden. Off = every enemy weights at 1.0. |
| Border Rescue Radius | 3.2 | 1.0-20.0 | How far, in town gaps, a priority-list target may sit and still have its unreachable verdict overturned by the Border Proximity Floor. **Not a general distance penalty**: the game already applies one. 3.2 clears the widest real front on the map. |
| Home Defence Priority | 1.6 | 1.0-5.0 | Score multiplier on defending one of your own settlements. With the target ladder on, a castle or town under siege takes the defend rung times this / 1.6; with it off, the larger of this and `BesiegedFortDefenderMultiplier` (3.0). |
| Good armies hold captured forts | true | bool | Hold the Walls (#871, see below): a good army that takes a fortress stays inside longer than the engine's 10 hours. Needs the master toggle above. |

### Config File: `Main/_Module/ModuleData/configs/army_targeting.json`

All sections optional, missing entries default to vanilla behaviour. **Every value is validated on load**; a rejected field reverts to the compiled default with a warning, and one summary warning fires so the earlier lines get read. A missing `CapturedFortHold` section loads the compiled defaults, so Free armies hold, and a missing `RulerCallCostFactor` loads 0.5, so AI rulers get the discount.

> **This file is read once per Bannerlord process.** `ArmyTargetingConfigProvider` is a
> `Reuse.Singleton` in a container built at module load, so an edit needs a **full application
> restart**, not a new campaign and not a save-load. The MCM knobs above ARE live and re-read on
> every call, which is exactly what makes the JSON side surprising.

```json
{
  "Theaters": ["north", "central", "south", "east"],
  "KingdomTheaters": { "<kingdom_id>": ["<primary_theater>", "<secondary>", ...] },
  "BorderRescueRadiusInTownGaps": 3.2,
  "PrimaryTheaterWeight": 1.25,
  "SecondaryTheaterWeight": 1.0,
  "ForeignTheaterWeight": 0.35,
  "RulerCallCostFactor": 0.5,
  "ArmyShareOfWarParties": 0.4,
  "BesiegedFortDefenderMultiplier": 3.0,
  "ReliefThreatRadiusInTownGaps": 2.0,
  "ReliefThreatStrengthRatio": 0.85,
  "ReliefThreatNearMultiplier": 0.35,
  "ReliefThreatEdgeMultiplier": 0.85,
  "FactionPriorityTargets": { "<kingdom_id>": ["<settlement_id>", ...] },
  "FactionAggressionMultipliers": { "<kingdom_id>": 2.0 },
  "CapturedFortHold": { "Sides": ["Free"], "Factions": ["empire_s"], "MinCohesionToHold": 45, "ReleaseCohesion": 40, "ReleaseFoodDays": 1,
                        "BaseHours": 22, "PerTraitPointHours": 5, "MinHours": 12, "MaxHours": 30 },
  "Ladder": { "Enabled": true, ... }
}
```

- **`Ladder`:** the weights of the [target ladder](target-ladder.md), described there. A missing object leaves it off.

- **`Theaters`:** the closed set of legal theater names. A membership entry naming anything else is skipped with a warning, so a typo cannot become a private theater of one.
- **`KingdomTheaters`:** kingdom StringId to its ordered theater list. **The first entry is that kingdom's primary front.** An empty list marks a deliberately passive kingdom. A kingdom *absent* from the map weights neutral, which is what keeps player-founded and rebel kingdoms working.
- **`BorderRescueRadiusInTownGaps`:** bounds `Patch22`'s rescue only. It must clear the widest genuine front (3.08 gaps) and must not be wide enough to admit the whole priority list, or the gate stops bounding anything. `WarTheaterConfigInvariantsTests` pins both ends.
- **`PrimaryTheaterWeight` / `SecondaryTheaterWeight` / `ForeignTheaterWeight`:** must be ordered foreign ≤ secondary ≤ primary, enforced on load. Foreign must be above zero: a veto strands a kingdom and costs it its army to `Army.CheckInactivity`.
- **`FactionPriorityTargets`:** ordered target lists. Earlier entries score higher, decaying from `MaxPriorityBoost` to 1.0 across the list. Because the decay spans the list, pruning an entry re-steepens it for the survivors.
- **`FactionAggressionMultipliers`:** how much to inflate `ourStrength` before the vanilla `2x defender` strength gate. At 2.0 the faction can siege at 1:1 parity instead of requiring 2:1.
- **`CapturedFortHold`:** Hold the Walls' numbers, with the valid range of each field in [hold-the-walls.md](hold-the-walls.md). A rejected field reverts to its default alone, a violated pair (`ReleaseCohesion` above `MinCohesionToHold`, `MinHours` above `MaxHours`) reverts both, and an unknown `Sides` entry is dropped with a warning.
- **`RulerCallCostFactor`:** the King's Muster (#874): the fraction of the influence cost (after the culture feats) an AI kingdom ruler pays for each party called into an army. Finite, from 0.25 to 1 inclusive; a rejected value reverts to 0.5 alone. Read once; see [kings-muster.md](kings-muster.md).
- **`ArmyShareOfWarParties`:** the most parties one AI army may hold, leader included, as a share of the war parties of its realm (#1688). Finite, from 0.1 to 1 inclusive, default 0.4; 1 leaves the engine's list as it is, and a rejected value reverts to 0.4 alone. The rule, in `ArmySizeCap` (numbers) and `ArmyCapLine` (the engine lists; a singleton that the model takes from the container once): an army holds at most `ceil(share x war parties)` and at least 2, and `TaomArmyManagementModel.CanLordCreateArmy` calls the base, then removes parties from the front of the list the base returned (the lowest strength per influence cost) while the list is too long and the leader plus the rest keep at least 1000 siege strength (`GetCustomStrength(Attacker, Siege)`). A false answer from the base is returned unchanged, and so is any list that is already short enough. The engine's own cut (`DefaultArmyManagementCalculationModel.cs:163-171`: sorted ascending, then `list.RemoveRange(num4, list.Count - num4)` with `num4 = Ceiling(count * 0.7 - parties already in armies)`) removes from the other end, so the parties kept are not the ones the engine would have kept. The one engine caller is `AiMilitaryBehavior.AiHourlyTick` (`AiMilitaryBehavior.cs:518`), reached from `AiPartyThinkBehavior.PartyHourlyAiTick`, which skips `MobileParty.MainParty` (`AiPartyThinkBehavior.cs:65`); the player's own army screen does not call it. BannerlordCoop's bool prefix on the base method has the same logic and sets the list the override then trims. Read once. See [garrison-strength.md](garrison-strength.md).
- **`BesiegedFortDefenderMultiplier`:** Defender score multiplier for a castle or town under hostile siege (default 3.0, finite in `[1, 10]`). The larger of it and `ArmyDefenderPriority` (1.6) applies, only with the target ladder off. Villages and unbesieged settlements take `ArmyDefenderPriority`; with the ladder on, times its `VillageDefence` or `OverallScale` too.
- **`ReliefThreatRadiusInTownGaps`:** radius from a Besieger target, in town gaps, within which a stronger non-besieging enemy army penalizes the Besieger score (default 2.0, finite in `[0.1, 10]`). Beyond this radius the multiplier is 1.0.
- **`ReliefThreatStrengthRatio`:** minimum ratio of enemy army strength to the attacker's real (not aggression-inflated) strength needed for an enemy army to trigger the relief penalty (default 0.85, finite in `[0.1, 5]`).
- **`ReliefThreatNearMultiplier`:** relief awareness score multiplier at 0 town gaps (default 0.35, finite in `[0.05, 1]`).
- **`ReliefThreatEdgeMultiplier`:** relief awareness score multiplier at `ReliefThreatRadiusInTownGaps` (default 0.85, finite in `[0.05, 1]`, must satisfy `ReliefThreatNearMultiplier <= ReliefThreatEdgeMultiplier` or both revert to defaults).

### Army focus

The War Chronicle ([war-chronicle.md](war-chronicle.md), #765 M4) pushes each open siege window into `ArmyTargetFocusRegistry` (`ArmyTargetFocusRegistry.cs`, a container singleton registered here): the target settlement, the attacking kingdoms, the defending kingdom and a multiplier, the MCM "War of the Ring/War Chronicle" Army Focus Multiplier (1.0 to 2.5, default 1.4). `ApplyTargetScoreModifiers` multiplies last:

- a `Besieger` army whose faction is an attacker scores the target times the focus, on top of the priority, theater and commitment terms;
- a `Defender` army of the defender scores it times the focus, on top of the home-defence multiplier, once the target is attacked (vanilla scores a Defender candidate only with an active, at-war `LastAttackerParty`);
- every other army, mission or settlement gets 1.

The registry is read for every scored candidate, so it is an immutable array swapped in whole (copy-on-write): the read is a length check, the empty fast path outside a window, then a scan of a few entries, with no lock and no allocation. Entries are validated on write: a blank settlement id, no attacker and no defender, or a multiplier that is not finite or not above 1 is dropped, and a multiplier above 2.5 is clamped. The base score is positive by the time the focus applies, so a vanilla zero (the strength gate in `DefaultTargetScoreCalculatingModel`; the distance veto returns before the model is called) stays zero and a NaN base is returned unchanged. The focused score also reaches `CurrentObjectiveValue`, which `Army.ThinkAboutCohesionBoost` reads, so during a window armies at the target boost cohesion with influence up to 2.5 times as often. With two windows on one target the larger focus applies.

The registry is not saved: the chronicle pushes its Active windows again at session launch and on every daily step, drops a window when it resolves, and clears the set when the war ends, when the chronicle is switched off, and when each campaign's chronicle behavior is built. The focus needs AI Strategic Intelligence on, like every other term here. Tests: `ArmyTargetFocusRegistryTests` (19) and `ArmyTargetFocusScoringTests` (7).

### Hold the Walls (captured forts)

The scoring above decides where an army goes next. It cannot make one stay: a captured settlement leaves the enemy pool, and pushing the other targets down risks `Army.CheckInactivity` disbanding the army. So the capture itself is handled apart, by [hold-the-walls.md](hold-the-walls.md) (#871), which does not touch the target score:

- After a siege win the engine pauses each capturing army leader's AI for 10 hours (`KingdomManager.SiegeCompleted`, `KingdomManager.cs:241-274`). An AI army of a Free realm (config `CapturedFortHold.Sides`), or of a realm in `CapturedFortHold.Factions` (shipped: Mordor), that stands inside the fortress, with cohesion of at least 45 and the fortress not under siege, has that same pause lengthened to 12 to 30 hours from the capture, by the leader's Valor and Calculating (22 + 5 x (Calculating - Valor), clamped; the code never goes above 32). The hold counts toward the engine's 48 hour inactivity disband of an army whose leader waits on Hold, and releasing it does not reset that counter, so the 30 hour ceiling leaves the army about 14 or more hours to march out.
- It ends early on a siege, cohesion below 40 or less than a day of food, restoring what is left of the engine's 10 hours. Mordor's armies hold too (config `CapturedFortHold.Factions`, #1283); other Evil and (by default) Neutral armies keep rolling on. Nothing is minted.
- MCM "Good armies hold captured forts" in this group (default on), effective only while Enable AI Strategic Intelligence is on. The `CapturedFortHold` section of `army_targeting.json` carries the numbers and is validated on load like the rest of the file.
- Single-player only.

### War theaters

Kingdom to theaters, first entry being its primary front. Produced with
`python tools/analyze_war_theaters.py`, which measures every `Hostile` pair's minimum
fortification-to-fortification gap on the live map; the rule for adding a membership is that the
pair's gap is inside the march radius, because anything past it is governed by geometry regardless.

| Theater | Kingdoms (primary in **bold**) |
|---|---|
| `north` | **gundabad**, **mirkwood**, **rivendell**, **goblin**, **mistymountainorcs**, **dolguldur**, **lothlorien**, **erebor**, **sturgia** (Dale), **arthedain**, **cardolan**, **rhudaur**, **eredluin** (Ered Luin), **anduinvale** (Anduin Vale), **angaladh** (Angáladh), **dorwinion**, empire (Dunland), isengard |
| `central` | **vlandia** (Rohan), **southrhovanion** (South Rhovanion), **isengard**, **empire** (Dunland), empire_w (Gondor), empire_s (Mordor), khuzait (Rhûn), goblin, mistymountainorcs, dolguldur, lothlorien |
| `south` | **empire_w** (Gondor), **empire_s** (Mordor), **aserai** (Harad), **umbar**, **shaghana**, **abanissa**, battania (Khand) |
| `east` | **khuzait** (Rhûn), **battania** (Khand), erebor, sturgia (Dale), empire_s (Mordor), anduinvale, angaladh, dorwinion |
| *(passive)* | `bluecraig`, `lindon` |

`bluecraig` and `lindon` carry no theater deliberately: the 20 Bluecraig settlements measured then
(Luinkrag and its three villages, added 2026-10-07, are not yet measured) and 4 of Lindon's 5 sit in
a closed land-navigation component, so Bluecraig's nearest hostile kingdom is
5.13 town gaps away and it can reach nothing. That is a pre-existing map defect, not something this
feature caused, and it has its own issue.

`cardolan`, `rhudaur` (#978) and `eredluin` (2026-10-27) carry `north` as their only theater. Ered Luin's
settlements were placed on 2026-10-27 and no Map Tools rebuild has included them yet
([ered-luin.md](ered-luin.md), "How to verify in game"), so the analyzer has no positions for them and its
membership is unmeasured.

`anduinvale`, `angaladh` and `dorwinion` carry `north` first and `east` second; `southrhovanion` carries `central` only.
### Current priority lists

All 86 entries: the 80 as originally authored, plus Arthedain's three towns on Gundabad's and
Dunland's lists (added at the head 2026-10-07, moved 2026-10-18 to follow Dale on Gundabad's list and close Dunland's). A 2026-08-21 pass pruned 26 of them as "inert"; that was
**reverted on 2026-08-22** after review showed the prune was wrong three ways. The straight-line
tool disagreed with the engine's own path cache on `khuzait -> town_S2` and `empire_w -> town_A6`,
both actually in range. It classified against STARTING ownership when reach is anchored on CURRENT
fortifications, so a far entry becomes near the moment the fief before it falls, which is exactly
when the axis of advance matters. And because the priority boost decays across the LENGTH of a list,
deleting entries re-steepened the curve for every survivor, costing Gundabad up to 18.9 percent and
Gondor up to 20.9 percent on targets nobody meant to touch.

At the corrected 6.0 G radius, **zero** of the 80 measured entries sit beyond reach. The six
Arthedain entries are unmeasured: the analyzer reads the position snapshot of the last in-game Map
Tools rebuild (2026-08-26), which predates them.

| Faction | Kingdom ID (JSON key) | Priority Sequence |
|---------|------------|------------------|
| Mordor | `empire_s` | EW3 (E.Osgiliath) → EW2 (W.Osgiliath) → EW1 (Minas Tirith) → EW4 (Pelargir) |
| Isengard | `isengard` | V2 (Helm's Deep) → V1 (Edoras) |
| Gundabad | `gundabad` | M1/M2 (Mirkwood) → E1/E2/E3/E4 (Erebor) → S1/S5/S4/S3/S2 (Dale) → AN2/AN1/AN3 (Arthedain) → R1 (Rivendell) |
| Dol Guldur | `dolguldur` | L1 (Lothlórien) → M1/M2 (Mirkwood) → S1/S5/S4/S3/S2 (Dale) → E1-E4 (Erebor) → R1 (Rivendell) |
| Rhûn / Easterlings | `khuzait` | E4/E3/E2/E1 (Erebor) → S5/S4/S3/S1/S2 (Dale) |
| Gondor | `empire_w` | Interleaved ES (Mordor) + A (Harad): ES2→A1→ES3→A2→ES1→A3→ES4→A4→ES5→A5→ES6→A6 |
| Dunland | `empire` | V7/V2/V5/V4/V1/V3/V6 (Rohan) → EW3/EW2/EW1/EW4 (Gondor) → AN3/AN1/AN2 (Arthedain) |
| Dale / Barding | `sturgia` | RU7/RU2/RU1/RU4/RU3/RU5/RU6/RU8 (Rhûn) → DG1 (Dol Guldur) |
| Erebor | `erebor` | RU7/RU2/RU1/RU4/RU3/RU5/RU6/RU8 (Rhûn) |

**A list is an axis of advance, not a claim about reach.** The two are separate on purpose: the list
says where a faction wants to go in order, and vanilla's distance term decides how much it wants each step
today. Do not delete an entry because it is currently far.

**No priority list (vanilla logic):** Rohan (`vlandia`), Harad (`aserai`), Shaghâna, Âbanissa, Khand
(`battania`), Umbar, Mirkwood, Lothlórien, Rivendell, Lindon, Blue Craig, Arthedain, Cardolan, Rhudaur, Ered Luin, Anduin Vale, Angáladh, Dorwinion, South Rhovanion.
These either defend, or have no scripted axis of advance. No other kingdom's list names an Ered Luin town.

**Kingdom ID notes (keys are kingdom StringIds, not culture StringIds).** `WarTheaterConfigInvariantsTests`
fails the build if any key here stops resolving, and rejects the six lore names by name, because this
exact dead-key class has shipped five or more times:

- `empire_s` = Mordor, `empire_w` = **Gondor**, `empire` = Dunland (all three share `Culture.empire`)
- `vlandia` = Rohan, `khuzait` = Rhûn, `sturgia` = Dale, `battania` = Khand, `aserai` = Harad

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/ArmyTargeting/Models/TaomTargetScoreModel.cs` | GameModel override: hands the engine's own method to the target ladder's `TargetScorer`, which asks it and calls the service |
| `Main/Features/ArmyTargeting/ArmyTargetingService.cs` | Core logic: commitment, priority, theater weighting, border rescue gate, defence multiplier |
| `Main/Features/ArmyTargeting/ArmyTargetingMission.cs` | TAOM's mission enum, mapped from `Army.ArmyTypes` at the boundary |
| `Main/Features/ArmyTargeting/ArmyMissionMapper.cs` | The `Army.ArmyTypes` to `ArmyTargetingMission` converter, kept out of the model so its body stays branch-free |
| `Main/Features/ArmyTargeting/TargetScoreContext.cs` | Primitives extracted at the model boundary (base score, mission, both faction ids, settlement ids, the siege signals) |
| `Main/Features/ArmyTargeting/TargetScoreContextFactory.cs` | Builds that context from the sealed engine types, so the model body stays branch-free per gamemodels.md rule 4 |
| `Main/Features/ArmyTargeting/SiegeSituation.cs` | `ISiegeSituation`: the live siege reads (home siege in reach, need for a relief army, relief threats near a target) and the repair of a besieged fort's last attacker |
| `Main/Features/ArmyTargeting/ArmyTargetingLifecycleBehavior.cs` | Built once per campaign: clears both caches then, invalidates the reach cache on fief transfer (a fief-COUNT check cannot see a same-count exchange), and asks for the last attacker repair when a battle ends |
| `Main/Adapters/IMapReachAdapter.cs` | Reach measurement interface |
| `Main/Adapters/MapReachAdapter.cs` | Nearest-owned-fortification distance in town gaps, day-scoped memo |
| `tools/analyze_war_theaters.py` | Read-only hostile-pair, border-gap and reach report; `--apply` prunes out-of-range priority entries |
| `Main/Features/ArmyTargeting/IArmyTargetingService.cs` | Service interface |
| `Main/Features/ArmyTargeting/ArmyTargetingConfig.cs` | JSON POCO |
| `Main/Features/ArmyTargeting/ArmyTargetingConfigProvider.cs` | Loads + caches `army_targeting.json` |
| `Main/Features/ArmyTargeting/ArmySizeCap.cs`, `ArmyCapLine.cs` | The army size rule on numbers (cap, excess, how many to remove from the front), and the boundary that trims the list `CanLordCreateArmy` returned (#1688) |
| `Main/Features/ArmyTargeting/IArmyTargetingSettingsProvider.cs` | Settings interface |
| `Main/Features/ArmyTargeting/ArmyTargetingSettingsProvider.cs` | Reads MCM `TaomSettings.Instance` with fallback defaults |
| `Main/Features/ArmyTargeting/ArmyTargetingIoC.cs` | DryIoc Singleton registration |
| `Main/Features/ArmyTargeting/ArmyTargetFocusRegistry.cs`, `ArmyTargetFocus.cs` | The War Chronicle's army focus windows (#765), read in `ApplyTargetScoreModifiers` |
| `Main/Features/ArmyTargeting/Hooks/AiMilitaryBehavior_CalculateDistanceScoreForBesieging_Patch.cs` | Harmony Postfix: substitutes the border proximity floor for priority-list targets and applies the target ladder's travel term |
| `Main/Features/ArmyTargeting/Hooks/AiMilitaryBehavior_AiHourlyTick_Patch.cs` | Harmony Postfix: the gathering Defender pass that raises relief armies |
| `Main/Features/ArmyTargeting/Hooks/Army_FindBestGatheringSettlementAndMoveTheLeader_Patch.cs` | Patch49 Harmony Finalizer — swallows the vanilla siege-start NRE + records diagnostics |
| `Main/Features/ArmyTargeting/Diagnostics/SiegeGatheringFailureInfo.cs` | Boundary DTO + `FromArmy` factory (sole sealed-type reader; fortification census) |
| `Main/Features/ArmyTargeting/Diagnostics/SiegeGatheringFailureReason.cs` | Failure classification enum |
| `Main/Features/ArmyTargeting/Diagnostics/ISiegeGatheringDiagnosticsService.cs` | Diagnostics service interface |
| `Main/Features/ArmyTargeting/Diagnostics/SiegeGatheringDiagnosticsService.cs` | Classify + dedup + format + WARNING/DEBUG log |
| `Main/Features/TaomSettings.cs` | MCM property declarations |
| `Main/_Module/ModuleData/configs/army_targeting.json` | Faction priority lists |

## Dependencies

- `IPathService` (Core) — resolves `ModuleData/configs/` path for config loading
- `IModLogger` (Core) — logs config load success/failure
- `IArmyTargetingSettingsProvider` (Feature) — reads MCM settings with safe defaults
- `IArmyTargetingConfigProvider` (Feature) — provides cached faction priority data

`ArmyTargetingService` works exclusively with string IDs and floats. `SiegeSituation`, `TargetScoreContextFactory` and the ladder's `TargetScorer` and `FortStanding` are the boundary code: they read the engine and hand the services (`ArmyTargetingService`, `TargetLadderService`) floats, ids and bools. `TargetScorer` also owns the order of the questions to the engine, because each answer decides the next read. `SiegeSituation` is called by the factory, the scorer, the relief army patch and the lifecycle behavior only, and its engine reads are protected virtual members (ADR-007) that the tests override.

**Important:** The config keys are **faction StringIds** (e.g. `empire_s`, `empire_w`), NOT culture StringIds. Three factions share `Culture.empire` (Mordor=empire_s, Gondor=empire_w, Dunland=empire), so using culture IDs would cause Mordor armies to receive Dunland's priority list.

## Tests

- `TAOM.Tests/Features/ArmyTargeting/ArmyTargetingServiceTests.cs` (20 tests):
  - `GetTargetMultiplier` (12): feature disabled, commitment stickiness, non-committed, null committed, first/middle/last priority entry, combined commitment+priority, null faction, unknown faction, empty list, single-entry list
  - `GetStrengthMultiplier` (5): feature disabled, null faction, configured value, unknown faction, scale applied
  - `IsInPriorityList` (3)
- `TAOM.Tests/Features/ArmyTargeting/WarTheaterAndReachTests.cs` (37 tests):
  - `IsWithinBorderRescueRange` (7): near, at the widest real front, beyond the radius, NaN and infinity both false, feature disabled, NaN radius setting falling back to the config radius
  - priority list and aggression robustness (7): duplicate, null and blank priority ids, a long list inside the declared boost range, infinite, NaN and absurd aggression dropped to neutral, an infinite aggression keeping the effective strength finite
  - theater weighting (11): primary, shared-but-not-primary, foreign, foreign-is-damped-not-vetoed, `new_kingdom`, `player_faction` and `<settlement>_rebel_clan` all neutral, passive kingdom, null ids, duplicate entries, both toggles
  - `ApplyTargetScoreModifiers` (12): NaN and infinite base score, vanilla rejection, null context, Defender multiplier and its out-of-range fallback, Raider and Patrolling pass-through, master switch, boosted near primary target, damped foreign target, and the ranking spread staying below vanilla's own distance ramp
- `TAOM.Tests/Features/ArmyTargeting/ArmyTargetingConfigProviderValidationTests.cs`: a valid config changing nothing, a bad value and a reversed pair for the home defence and relief fields, one bad value for each theater weight (NaN primary, negative secondary, zero foreign), both ordering invariants, null, blank and duplicate priority target ids, a null priority list, an undeclared theater name, a null theater list, and null dictionaries
- `TAOM.Tests/Features/ArmyTargeting/HomeSiegeAndReliefAwarenessTests.cs`: the home siege rules of the service, the larger-of rule for a besieged fort, the relief penalty line and the config limits
- `TAOM.Tests/Features/ArmyTargeting/SiegeSituationTests.cs`: which sieges count, the gathering relief army, reach, which armies can relieve, and the last attacker repair, on bare engine objects (`TAOM.Tests/Infrastructure/BareMap.cs`), and the engine members behind each read
- `TAOM.Tests/Features/ArmyTargeting/TargetScoreContextFactoryTests.cs` and `ReliefArmyPatchTests.cs`: when the siege reads run and how often, the order of the model's calls and the container, and the relief army pass with the engine's scoring replaced by recorders
- `TAOM.Tests/Features/ArmyTargeting/ArmyTargetingLifecycleBehaviorTests.cs`: the battle end handler and its co-op gate
- `TAOM.Tests/Features/ArmyTargeting/ArmySizeCapTests.cs`, `ArmyShareConfigTests.cs`, `ArmyCapWiringTests.cs`: the cap, the excess, the strength floor and the order of removal; the `ArmyShareOfWarParties` range and its shipped value; the model override and the caller
- `TAOM.Tests/Features/ArmyTargeting/HoldTheWalls/CapturedFortHoldConfigTests.cs`: the `CapturedFortHold` validation branches and their two ordering pairs
- `TAOM.Tests/Features/ArmyTargeting/WarTheaterConfigInvariantsTests.cs` (11 tests against the SHIPPED JSON):
  - every `KingdomTheaters` and `FactionPriorityTargets` key resolves against `taom_spkingdoms.xml` + `spkingdoms.xslt`; the six lore names are rejected by name; every shipped kingdom has a theater decision recorded; every theater name used is declared; declared names are unique; passive kingdoms are exactly the acknowledged pair; no duplicate entry within a kingdom's list; both ordering invariants; and the shipped file survives its own validator with no warning
- `TAOM.Tests/Features/ArmyTargeting/SiegeGatheringDiagnosticsServiceTests.cs` — 14 tests:
  - `Classify` (6): kingdom-null, no-fortifications, all-under-siege, fortifications-available (NoReachable), counts-unavailable, null-info
  - `Record` (4): first occurrence → WARNING once, same siege twice → WARNING+DEBUG, distinct sieges → WARNING each, null info → no log
  - `Format` (4): key fields present, counts-unavailable → `n/a`, NaN positions → `?`, null/blank fields render safely
  - (`FromArmy` boundary + the finalizer are in-game-validated per ADR-008 — no unit tests)

## How to verify in game

**Preconditions:** a campaign with several AI sieges. The manifest is `tools/ingame_checks/1688.toml`; the two counters show in the `[Session]` summary of the log.

1. `taom.army-targeting.relief-pass` rises above 0: a lord scored a relief army for a besieged fort of his kingdom.
2. `taom.army-targeting.last-attacker` rises above 0 after a sally or a lost relief battle at a fort that stays under siege.
3. A person watches a siege of an AI fort. At equal strength an army that marches on a winnable town, or already besieges one, leaves it for its crown fort up to about 4 town gaps away and for a key fort up to about 2 or 3; it does not leave a winnable town for a standard fort (medians over every realm in the simulator of the [target ladder](target-ladder.md), 2026-12-02). An army that storms a wall stays there.
4. A person watches an AI army choose a target with an enemy army of its own size beside it: it goes elsewhere when it has another target of about the same worth.
5. Army size (#1688): at its creation an AI army holds at most 40 percent of its realm's war parties (`ArmyShareOfWarParties`), leader included, rounded up and never under 2, unless the rest would have under 1,000 siege strength (`ArmySizeCap`). A person counts the parties of the largest armies on the kingdom screen; the check is in `tools/ingame_checks/1688.toml`.

All of this is UNVERIFIED in game.

## How to Add a New Faction Priority List

1. Determine the faction's **faction StringId** — for custom TAOM kingdoms check `taom_spkingdoms.xml` for `id=`; for vanilla kingdoms (empire_s, empire_w, empire, khuzait, sturgia, vlandia, battania, aserai) use the vanilla kingdom id. **Do NOT use culture StringId** — Mordor, Gondor, and Dunland all share `Culture.empire` so culture IDs are ambiguous.
2. Find the target settlement IDs — grep `settlements.xml` for `id="town_` filtered by the target region.
3. Add an entry to `army_targeting.json`, keyed on the **kingdom** id:
   ```json
   "empire_s": ["town_X1", "town_X2", "town_X3"]
   ```
4. Give the kingdom a `KingdomTheaters` entry too, primary front first. `WarTheaterConfigInvariantsTests` fails if you skip it.
5. Run `python tools/analyze_war_theaters.py` to see where your entries sit. Treat anything past the radius as worth a look, **not** as dead: reach is anchored on the faction's CURRENT fortifications, so a far entry becomes near once the fief before it falls, and deleting an entry re-steepens the boost curve for every entry that remains.
6. No code changes needed. **Restart Bannerlord** to pick the file up; a save-load will not do it.

## Performance

`GetTargetScoreForFaction` is called once per (thinking lord, candidate settlement) pair: roughly 130 calls per lord think and on the order of 1e5 per campaign day at TAOM scale. The service methods below are allocation-free; the per-call `TargetScoreContext` is the one allocation on the path, built by `ITargetScoreContextFactory`.

| Method | Cost | Notes |
|--------|------|-------|
| `GetStrengthMultiplier` | O(1) — 1 dict lookup | Called before base — must be minimal |
| `GetTargetMultiplier` | O(1) — 2 dict lookups | Commitment + priority index |
| `GetTheaterWeight` | O(1): 2 dict lookups + a scan of ≤4 strings | Linear scan beats a HashSet alloc at this list length |
| `SiegeSituation.HasReachableHomeSiege` | O(sieges on the map), plus one distance read for each siege of the lord's own kingdom | Runs once per thinking party and campaign hour (cached in `TargetScoreContextFactory`), and only after a positive Besieger base score |
| `SiegeSituation.NearestReliefThreatInTownGaps` | O(armies of the target's kingdom), one distance read per army strong enough | Only after a positive Besieger base score |
| `AiMilitaryBehavior_AiHourlyTick_Patch` | One extra `FindBestTargetAndItsValueForFaction` pass | Only for a lord who may create an army, while a fort of his kingdom is under siege and no Defender army gathers |
| `IMapReachAdapter` | O(1) on a hit; O(fiefs) on a miss, at most **27** on this map (Gondor) | Reached from `Patch22`'s rescue, when vanilla already scored the target unreachable, and from the target ladder, after a positive engine answer. Invalidated on campaign identity, on fief transfer (via `ArmyTargetingLifecycleBehavior`), on a fief-count change, and on the campaign day as a backstop |

- Feature disabled: `GetTargetMultiplier`, `GetStrengthMultiplier` and `GetTheaterWeight` return `1.0f`, `IsWithinBorderRescueRange` returns true, `ApplyTargetScoreModifiers` returns the base score (a `Raider` score still takes the Horde Plunder factor), and `Patch22` multiplies `bestDistanceScore` by a travel term of 1 and returns, so no fief walk and no distance-cache access happens
- All three indexes (`_priorityIndex`, `_aggressionIndex`, `_theaterIndex`) built once at service construction, zero rebuilding at runtime
- The theater verdict is two dictionary lookups and needs no distance, so an out-of-theater target is cheap to weight
- All lookups use `TryGetValue` — no `ContainsKey` + indexer double-lookup
- No LINQ, no string allocation, no collection creation per call

### Phase 2 — Border Proximity Harmony Patch

`AiMilitaryBehavior.CalculateDistanceScoreForBesieging` runs **before** our `GetTargetScoreForFaction` override. It checks how many of a target settlement's topological fortification neighbors belong to the attacker. If the answer is 0 (typical for distant priority targets on the large TAOM map), it returns `bestDistanceScore = 0` — causing `finalScore = 0 × base = 0` regardless of what our model returns.

**Implemented:** `Patch22_ArmyTargeting`, a Harmony Postfix on `CalculateDistanceScoreForBesieging`. It multiplies a positive `bestDistanceScore` by the target ladder's travel term. When `bestDistanceScore == 0`, the target is in the faction's priority list, **and the target is inside the march radius**, substitutes `BorderProximityFloor` (MCM, default 0.15).

The reach condition was added 2026-08-21 and is the important half. Without it the floor rescued any priority-list entry at any distance, which is what turned the list into an ignore-geography list and is named in the `Patch49` registry entry as the cause of cross-map siege steering. Note the polarity: an unmeasurable distance makes `IsWithinBorderRescueRange` return **false**, so the floor is not applied. Vanilla had already rejected the target, and garbage is no grounds to overrule it. A refusal logs once at DEBUG.

## Patch49 — Siege-gathering dead-end guard + diagnostics

### The vanilla crash

`Army.FindBestGatheringSettlementAndMoveTheLeader` (called from `Army.OnSiegeStarted` on the map tick that starts a siege) dereferences `settlement.GatePosition` **with no null guard** when a besieger army can't resolve a gathering fortification (every `Kingdom.Settlements` fortification is under siege / out of range **and** `SettlementHelper.FindNearestFortificationToMobileParty` returns null). The line is `Army.cs:728` in v1.5.6 (726 in the v1.4.6 crash report below). A null `Kingdom` (kingdomless leader clan) throws in the same method at `Army.cs:661` (659 then). This is a vanilla missing-null-guard; TAOM's aggressive cross-map siege targeting (Patch22, above) only makes it more reachable. Crash report 2026-06-17 (issue #285), Bannerlord v1.4.6.

### The guard

`Patch49_ArmyGatheringNreGuard`: a Harmony **Finalizer** on `FindBestGatheringSettlementAndMoveTheLeader` that swallows only a `NullReferenceException` thrown from vanilla's own body while the army is in one of those two dead ends, and returns null. A `Priority.Last` prefix sets the finalizer's state just before vanilla's body, so an exception from a foreign prefix is not swallowed (`0002cb561`). Every other exception goes back with its throw site kept. The broken army skips relocating its gathering leader this tick and re-plans next tick, strictly better than a CTD. Vanilla guards `AiBehaviorObject` at some later reads and not others; whether a contained throw reaches an unguarded one is unverified (the patch's own comment lists the lines). Finalizer (not Prefix) is the right pattern for a *managed* NRE; contrast Patch47/48/57's prevent-the-call Prefixes for *native* AVs a finalizer can't catch. Registered unconditionally in `SubModule.OnSubModuleLoad` right after `Patch22_ArmyTargeting`.

> **Debugger note:** a Finalizer runs *after* the throw, so under an attached debugger with break-on-`NullReferenceException` enabled this still surfaces as a **first-chance exception** at `Army.cs:728` (`Source = "0Harmony"`, a `[Lightweight Function]` frame). That is expected: pressing Continue lets the finalizer suppress it; there is no CTD in shipped play. Don't chase the first-chance break; read the diagnostics log instead.

### The diagnostics (what makes dead-end sieges reviewable)

The finalizer records the failure context to `ISiegeGatheringDiagnosticsService` before swallowing, turning a silent breadcrumb into a to-fix list. The whole diagnostic path is inside the finalizer's try/catch, so if it ever throws the NRE is still suppressed — the crash guard is never weakened.

- **Boundary DTO** `SiegeGatheringFailureInfo.FromArmy(Army, Settlement)` — the sole reader of sealed types (ADR-007 boundary, mirrors `TownFoodSnapshot.FromTown`). Every access is null-guarded; it walks `Kingdom.Settlements` **once** to census `total` / `under-siege` fortifications (no MapDistanceModel re-run).
- **Classification** (`SiegeGatheringFailureReason`, inferred from the census): `KingdomNull` → `NoFortifications` → `AllFortificationsUnderSiege` → `NoReachableFortification` (the interesting map/navmesh case — fortifications exist but none is navigable from the leader party) → `Unknown`.
- **Service** `SiegeGatheringDiagnosticsService` dedups by `(kingdomId, focusSettlementId)`: the **first** occurrence logs full detail at **WARNING**; repeats increment a counter and drop to DEBUG so WARNINGs never spam. Routed through the existing `IModLogger` → `Logs/taom_debug_{timestamp}.log`; grep the `[SiegeDiag]` tag.

Example line (one per distinct problem siege):

```
[WARNING] [SiegeDiag] Army 'Yazdâr Army' (leader Yazdâr, clan clan_sh_8, kingdom Shaghâna [Shaghana])
could not resolve a gathering fortification for focus 'Kôth Rau' [town_SH_koth_rau, culture shaghana,
faction Shaghana]. Reason=NoReachableFortification. Fortifications: 6 total, 2 under siege.
Leader@(412.3,180.7) focus@(455.1,205.9). Time=Winter 3, 1118.
```

To fix a flagged siege: look at the kingdom's fortification census + the leader/focus positions. `AllFortificationsUnderSiege` is usually transient; `NoFortifications` / `NoReachableFortification` point at map data (give the kingdom a reachable fortress, or a navmesh/region gap between the leader party and its nearest fort — e.g. the TAOM_Map naval navmesh gaps, #120).

## Changelog

- 2026-12-02: **Army size cap (#1688).** `ArmyShareOfWarParties` (0.4) in `army_targeting.json`, applied by `TaomArmyManagementModel.CanLordCreateArmy` through `ArmyCapLine`.
- 2026-12-02: **Target ladder (#1688).** `TaomTargetScoreModel` delegates to `TargetScorer`; the `Patch22` distance postfix also applies the ladder's travel term. `MapReachAdapter` no longer measures a fort to itself. See [target-ladder.md](target-ladder.md).
- 2026-12-02: **Home-siege defence, relief army creation, and relief awareness (phase 1).** Added `SiegeSituation` (live siege reads). While a kingdom has a besieged fortification within the engine's 8.02-day defender cutoff, TAOM's commitment and priority factors drop to 1 for non-assaulting Besieger candidates and the theater factor drops to at most 1, and besieged fortifications score at least `BesiegedFortDefenderMultiplier` (3.0) on Defender missions. A battle that ends at a besieged fort no longer makes the kingdom forget the siege (`RestoreLastAttacker`). Added `AiMilitaryBehavior_AiHourlyTick_Patch` under `Patch22_ArmyTargeting` so lords who pass `CanLordCreateArmy` also evaluate `Defender` with `WillGatherAnArmy = true` while a home fort is under siege and no Defender army gathers. Added post-gate relief awareness (`ReliefThreatRadiusInTownGaps` 2.0, `ReliefThreatStrengthRatio` 0.85, `0.35` to `0.85` linear penalty) for Besieger candidates with a positive base score.
- 2026-10-08: **Army focus (#765, M4).** `ArmyTargetingService` takes an `ArmyTargetFocusRegistry`; during a War Chronicle siege window the attackers' Besieger armies and the defender's Defender armies score the target times the MCM Army Focus Multiplier (default 1.4). A zero or NaN base score is never lifted. +25 tests.
- 2026-08-22 (second pass): **Deleted the distance falloff.** A second Codex review measured it at 0.283 town gaps of crossover movement against an adapter on the hot path, a three-way cache, two singletons rooting a finalized campaign, and a cohesion-disband route. Vanilla already ramps 10.0 to 0.9 over five gaps and hard-vetoes non-adjacent targets, so TAOM now applies no distance term at all. Split `Patch22`'s rescue radius into its own `BorderRescueRadiusInTownGaps` (3.2), after the re-size below accidentally widened that gate from 3 to 6 gaps and it stopped bounding anything. Also: validated `FactionAggressionMultipliers` (an infinity there defeated vanilla's siege veto map-wide), added `ArmyTargetingLifecycleBehavior` for fief-transfer invalidation, cleared both singletons from `SubModule.OnGameEnd`, made MCM rejections warn once per property, and stopped `Patch22` converting a NaN rejection into a finite score.
- 2026-08-22: **Corrections from a Codex adversarial pass and a second deep review.** The stated root cause was wrong and is withdrawn above: vanilla's distance term is an 11.1x ramp, not a 0.9 floor, and `CalculateDistanceScoreForBesieging` hard-vetoes non-adjacent targets, so `Patch22`'s border floor was the only thing that could produce a cross-map siege. Re-sized the falloff against the real curve (inner 1.5 to 3.0 gaps, outer 3.0 to 6.0, floor 0.05 to 0.35), which took the combined spread from 44x back to about 3x on top of vanilla's own. Reverted the 26-entry priority prune. Made `analyze_war_theaters.py` report-only. Fixed a negative priority boost from duplicate ids, an unvalidated MCM float surface that let `+Infinity` into `bestDistanceScore`, a reach cache that ignored fief transfers and rooted a finalized campaign, per-process diagnostics that went silent after the first campaign, a Defender fallback that disabled the lever instead of restoring it, and the rule-4 violation in the model body.
- 2026-08-21: **Reach falloff + war theaters + home defence.** Replaced vanilla's never-below-0.9 distance factor with a real falloff measured from the attacking faction's nearest owned fortification (`IMapReachAdapter`), flat to 1.5 town gaps then linear to a 0.05 floor at 3.0. Added soft theater weighting over four fronts, failing open for kingdoms absent from the table so player-founded and rebel realms are unaffected. Added a `Defender` multiplier, after establishing that overriding `DefendingFactor` cannot work: it has exactly one engine read, inside `CurrentObjectiveValue`, whose only consumer is `Army.ThinkAboutCohesionBoost`, while the defender weighting that reaches target selection is a hardcoded literal. Gated `Patch22`'s border floor on being in reach. Fixed a NaN gate in `ApplyTargetScoreModifiers` that read `baseScore <= 0f` and so let NaN into the multiply chain. Deleted `FactionDistanceRangeMultipliers`, `GetDistanceCompensation` and the Long-Range Priority Boost Scale setting, being the mechanism that pushed armies far. Pruned 26 of 80 inert priority entries. Added `tools/analyze_war_theaters.py`. +49 tests.
- 2026-07-05 — Enriched `Patch49_ArmyGatheringNreGuard` with `ISiegeGatheringDiagnosticsService`: the finalizer now records army/kingdom/focus-settlement context + a fortification census, deduplicated into one `[SiegeDiag]` WARNING per problem siege, so dead-end sieges are reviewable instead of a silent breadcrumb. +14 tests. Guard behavior unchanged.
- 2026-06-17 — Added `Patch49_ArmyGatheringNreGuard` (issue #285): Harmony Finalizer swallowing the vanilla siege-start NRE in `Army.FindBestGatheringSettlementAndMoveTheLeader` (`Army.cs:726` null `GatePosition` / `:659` null `Kingdom`).
- 2026-04-04 — Phase 2: added `Patch22_ArmyTargeting` Harmony Postfix on `CalculateDistanceScoreForBesieging` substituting a "Border Proximity Floor" (default 0.15) for priority targets vanilla scores at 0.
- 2026-04-04 — Added evil-faction aggression (`FactionAggressionMultipliers` strength-gate bypass) + large-map distance compensation (`FactionDistanceRangeMultipliers`) to `TaomTargetScoreModel`, with MCM aggression/long-range sliders.
- 2026-04-03 — Initial feature: `TaomTargetScoreModel` adds Besieger army commitment stickiness + JSON faction priority lists, with MCM toggle, Commitment Multiplier, and Priority List Boost.

## GitHub Issue

- **Issue:** [#64 — feat: AI Strategic Intelligence — army commitment stickiness + faction priority target lists](https://github.com/haterade22/TAOM/issues/64)
- **Status:** Closed

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/hold-the-walls.md](./hold-the-walls.md)
- [docs/features/war-chronicle.md](./war-chronicle.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/configs-factions-and-world.md](../modding/configs-factions-and-world.md)
- [docs/modding/kingdoms.md](../modding/kingdoms.md)
- [docs/modding/recipe-add-a-kingdom.md](../modding/recipe-add-a-kingdom.md)

<!-- backlinks-end -->
