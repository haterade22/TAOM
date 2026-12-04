# Large Battles

## Overview

An optional MCM setting (default off). When on, a campaign field battle or a Custom Battle starts with more soldiers than the
Battle Size option allows, up to a slot budget of 1,100 to 20,000 (default 2,000). A foot soldier costs one engine slot and a
rider two, so a battle of foot soldiers can double vanilla's 1,000 and a battle of riders gains nothing. Past 2,000 the
budget needs a raised engine capacity, the Host Size Limit setting ([native-agent-capacity.md](native-agent-capacity.md)):
the service holds every battle under the engine's live slot count, so with that setting off a value above 2,000 does nothing. Sieges and sally-outs
stay vanilla. No GitHub issue (the maintainer waived new issues for this work).

## Why This Exists

- **Vanilla behavior:** the engine holds 2,040 agent slots in one native block and a horse is an agent. Vanilla therefore
  clamps the battle size to `MaxNumberOfAgentsForMission / 2` = 1,020 troops, as if every troop were mounted, and the options
  menu stops at 1,000 (`BannerlordConfig._battleSizes`, `DefaultBattleMissionAgentSpawnLogic` constructor).
- **TAOM requirement:** players with infantry-heavy armies want the full field on screen at the start.
- **Without this feature:** half the slots stay empty in a foot battle and the rest of the army waits as reinforcements.

## Architecture

### Design Challenge

Past 2,040 agents needs native code changes, which live in their own feature (Host Size Limit, a per-build site list, a
thread barrier, a rebuild at each engine update); this feature only reads the slot count the engine reports. Managed code can still count slots honestly: reinforcements already check free slots
(`MissionBattleSideSpawnContext.TryReinforcementSpawn` compares `MaxNumberOfAgentsForMission - NumberOfAgents` with a quota of 1
foot or 2 rider), so only the private `_battleSize` and the initial split need to change.

### Solution Approach

- `LargeBattleBudget` (`Domain/`, pure ints): repeats the BattleSizeAllocating split of
  `DefaultBattleMissionAgentSpawnLogic.Init` (v1.5.7) and finds the largest battle size whose initial spawn costs at most the
  slot budget. The cost is worst case: vanilla spawns heroes first and then the highest levels (campaign `MapEventSide` ready list, Custom Battle `ArrangePriorities`), riders are mostly the high tiers, and `SpawnTroops` for the initial spawn has no live slot check, so each side's initial n troops cost n plus Min(n, the side's riders) slots. A battle whose riders are not first uses fewer slots than budgeted, and a battle rich in riders gains little.
- `LargeBattleService`: the gate and the orchestration. Budget = `Min(setting, engine slots - 40)` less the agents already in the
  mission. The 40 slot reserve (`LargeBattleBudget.ReserveSlots`) is a guess for the player, hero mounts and TAOM crews, to be
  measured. The engine slot count is read live (`DefaultBattleMissionAgentSpawnLogic.MaxNumberOfAgentsForMission`, a managed cache of
  `MBAPI.IMBAgent.GetMaximumNumberOfAgents()` that the Host Size Limit apply sets), so an engine raise is used without a
  change here. The MCM upper bound (`LargeBattlesSettingsProvider.MaxSlots`, 20,000) is the top Host Size Limit (20,400)
  less the reserve, rounded down to the step.
- `ILargeBattleAdapter` (`LargeBattleAdapter`): reads the facts of a battle (agents now, the battle size, each side's troops and
  mounted count from `GetAllTroopsForSide`, the two ratio settings) and writes the private `_battleSize` through a Harmony field
  reference. It refuses (the battle stays vanilla) outside a field battle (`Mission.IsFieldBattle`, which covers Custom Battle),
  for a subclassed spawn logic, and when the spawn settings do not allocate by battle size.
- `Patch180_LargeBattles`: a void prefix on `InitWithSinglePhase` at `Priority.Last`, so it reads the four counts after
  Patch102 (Siege Forces) and Patch126 (Staged Siege) have run. It writes only `_battleSize`; `Init` then clamps the initial spawn
  from it. `Patch180_LargeBattlesCustomSetup` (client only): a postfix on the `ArmyCompositionGroupVM` constructor raising
  `MaxArmySize` to the whole slot cap for each side (the two sides together may pass it: the spawn logic puts the battle size on the field and the rest arrives as reinforcements, see "Two full sides"), never lowering it. The category
  applies at the first main menu because the setup screen is built before any game exists.

### Component Diagram

```
MCM (Enable, Battle Size in Slots)
        |
LargeBattlesSettingsProvider        Patch180 prefix (InitWithSinglePhase, Priority.Last)
        |                                  |
        +------ LargeBattleService --------+
                 /        \
   LargeBattleBudget    ILargeBattleAdapter -> DefaultBattleMissionAgentSpawnLogic._battleSize
   (pure ints)
```

## Configuration

MCM group "Large Battles" (`TaomSettings.EnableLargeBattles`, `LargeBattleSlots`), both read live, no restart.

| Setting | Range | Default |
|---|---|---|
| Enable Large Battles | on / off | off |
| Battle Size in Slots | 1,100 to 20,000, steps of 100 (above 2,000 only with Host Size Limit raised) | 2,000 |

The thousand-soldier steps of the command trial (`roles_thousand`, `roles_thousand_off`, and the large battle `roles_full`, [troop-roles.md](troop-roles.md)) read the feature as on at 2,000 slots for their own run, in memory (`LargeBattlesSettingsProvider.TrialOn`), and the 3,000-dwarf steps (`helmets_full_off`, `helmets_full`, [skeleton-buffer-guard.md](skeleton-buffer-guard.md#the-helmets_full-steps)) raise that in-memory override to 3,400 slots (`LargeBattlesSettingsProvider.TrialSlots`).

Off is vanilla exactly: the prefix returns before any engine read, and the setup postfix leaves the limit alone. The five English
rows are held in `large-battles-rows.patch` until the pre-commit hook on the maintainer's machine allows ModuleData staging.

## Co-op, server and multiplayer

`LargeBattleService.Applies` needs the switch and `CoopSessionPolicy.IsSinglePlayerAuthority`, read live on each call. In a co-op
session, on a client deferring to a host and on a dedicated server both hooks do nothing: each peer runs its own battle and peers
with different sizes could not hold the same one. The setup patch is `[ClientOnly]`. Both settings are `PlayerLocal` in the co-op
fingerprint decision (see `CoopSettingsRelevance`).

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/LargeBattles/Domain/LargeBattleBudget.cs` | Slot arithmetic and the split |
| `Main/Features/LargeBattles/LargeBattleService.cs` | Gate, budget, logging |
| `Main/Features/LargeBattles/LargeBattlesSettingsProvider.cs` | MCM reader, clamp and step |
| `Main/Features/LargeBattles/LargeBattlesModule.cs` | DI and the patch category |
| `Main/Features/LargeBattles/Hooks/Patch180_LargeBattles.cs` | The spawn prefix |
| `Main/Features/LargeBattles/Hooks/Patch180_LargeBattlesCustomSetup.cs` | The Custom Battle army size limit |
| `Main/Features/CustomBattles/Muster/ArmySpec.cs` | `MaxTroops`, the muster screen's cap, read from `CapProvider` (set in `Patch180_LargeBattles.Initialize`) |
| `Main/Adapters/ILargeBattleAdapter.cs`, `LargeBattleAdapter.cs` | Engine reads and the `_battleSize` write |

## Tests

- `LargeBattleBudgetTests`: the slot cost, the split against the vanilla formula, the largest size, and the next size breaking the budget.
- `LargeBattleServiceTests`: off, co-op, dedicated server, deferring client, setting and engine caps, riders, the mounted share.
- `LargeBattlesSettingsProviderTests`: defaults, clamp and rounding to 100, the 20,000 top against the largest engine limit.
- `LargeBattleServiceTests.ATwentyThousandSetting_IsHeldToTheEngineCapacity`: a 20,000 setting at engine 2,040, 8,160 and 20,400.
- `LargeBattleReinforcementSplitTests`: two full sides (2,000 against 2,000 at cap 2,000; 20,000 against 20,000 at cap 20,000) start at the battle size and keep the rest as reinforcements.
- `ArmySpecTroopCapTests` (CustomBattles): the muster limit together (1000) or per side (Large Battles).
- `LargeBattlesCustomSetupPrefabTests`: the Custom Battle army size box takes enough digits for the largest side.
- `Patch180LargeBattlesBindingTests`: pins `_battleSize` (with `SetBattleSize_WritesTheReadonlyField_AndTheEngineReadsItBack`, a write and read-back on an uninitialised spawn logic), the `InitWithSinglePhase` parameter names, the members the adapter reads, the `ArmyCompositionGroupVM` constructor and `MaxArmySize` setter, and the module wiring.

## How to verify in game

**Preconditions:** a save with a large foot army (or a Custom Battle), MCM "Large Battles" on at 2,000, no co-op module session.

1. Fight a field battle with at least 2,000 foot soldiers on the two sides. The log line `[LargeBattles] battle size 1000 -> 2000`
   appears at the start; count the soldiers on the field. A mixed cavalry battle must not stall at deployment.
2. Open the TAOM muster screen: the footer reads `0 / 2000 TROOPS ON THE LARGER SIDE` (the larger side, not the sum; Large Battles off keeps `0 / 1000 TROOPS`, both sides together), and 2,000 against 2,000 mustered is accepted (2,001 on one side is refused). Then open Custom Battle: the army size slider of a side reaches 2,000. Start a 2,000 against 2,000 battle: about 1,000 a side stand at the start and the rest walk in as reinforcements.
3. With Host Size Limit at 20,400 (restart) and the slider at 20,000, fight a field battle of more than 20,000 foot soldiers:
   the log reads `battle size 1000 -> 20000`, and a Custom Battle side reaches 20,000 on the slider and in the typed box.
   With Host Size Limit off and the slider at 20,000 the log reads `-> 2000`.
4. End the battle and read the `Skeleton Buffer Watch` line for pool fill. The frame rate at 2,000 agents is an owed measurement.

An in-game check is owed; none has run.

## Downstream limits at 20,000

Checked in the v1.5.7 sources (`taom-src`), 2026-11-29:

- `DefaultBattleMissionAgentSpawnLogic` constructor clamps `_battleSize` to `MaxNumberOfTroopsForMission` (half the slots);
  the prefix writes `_battleSize` after the constructor, so that clamp does not apply. Reinforcements check free slots
  (`MaxNumberOfAgentsForMission - NumberOfAgents`).
- Custom Battle: `ArmyCompositionGroupVM.ArmySize` clamps to `MaxArmySize` (raised to 20,000 at 20,000 slots), and
  `CustomBattleHelper.GetTroopCounts` splits it in `int`. TAOM's own `ArmyComposition.xml` typed box held 4 digits; it now
  takes 5.
- The muster cap (`ArmySpec.MaxTroops`) is the whole slot cap, 20,000, for each side.
- No `short`, `ushort` or `byte` counter in `DefaultBattleMissionAgentSpawnLogic`, `MissionBattleSideSpawnContext`,
  `DefaultMissionDeploymentPlan`, `MissionDeploymentPlanningLogic`, `Formation`, `LineFormation`, `Team`,
  `CustomBattleHelper`, `CustomBattleTroopSupplier`, `CustomBattleCombatant` or `MissionSpawnSettings`.
- Unverified in game: deployment of formations of many thousands (spawn area, frame time), native per-agent pools outside
  the Mission object (see the Unverified list of native-agent-capacity.md), and whether the army size box draws five digits
  inside its 70 pixel width.

## Not covered

- Readers that plan by the menu value still see the menu size: Battle Corpses reads `GraphicsOptionsAdapter.BattleSizeOption`, and
  Host Review shows the menu-size line-up in its text. Fords of War and the Mumakil and Howdah crew spawners read
  `MaxNumberOfAgentsForMission` and follow the engine as before.
- War beast crews are not in the budget (crew seating is guarded by `CrewAgentBudget.HasRoom`, closed issue [#1107](https://github.com/haterade22/TAOM/issues/1107)). A mumakil carries eight archers and a howdah elephant its crew; both spawn after
  deployment, gated by `CrewAgentBudget.HasRoom`. The spawners find their beasts from live agents, not from the troop list, so the
  budget cannot tell a crewed mount without new engine reads. At 2,000 slots the crews of a battle full of beasts may find no seat
  (the 40 slot reserve is the only margin). Measure in game before relying on it.
- Each side may take the whole slot cap on the setup screen (`CustomBattleMaxArmySize`) and on the muster screen (`ArmySpec.MaxTroops`, per side while Large Battles applies; Large Battles off keeps vanilla's 1,000 per side on the setup screen and the muster's 1,000 for both sides together). The battle size fit then decides how many spawn at once.
- The raised Custom Battle army limit also applies to Custom Siege setups. There the extra men only wait as reinforcements,
  because sieges stay vanilla.
- Unverified report: a start hang with soldiers held in reserve when the battle sits near the limit. If it happens, lower the
  setting and report the log line `[LargeBattles] battle size`.

## Two full sides

Each Custom Battle side may muster up to the whole slot cap, so two full sides together pass it. Checked in the v1.5.7
sources (`taom-src`, ilspy of `TaleWorlds.MountAndBlade.dll`), 2026-11-29:

- `BannerlordMissions.OpenCustomBattleMission` (the muster uses it too: `CustomBattleMuster.AddMissionBehaviors` is a postfix on
  it) builds `DefaultBattleMissionAgentSpawnLogic`, `CustomBattleMissionSpawnHandler`, `BattleReinforcementsSpawnController`
  and `BattleDeploymentMissionController`.
- `CustomBattleMissionSpawnHandler.AfterStart` hands `InitWithSinglePhase` the whole of each side as both total and initial
  spawn, with `CreateCustomBattleWaveSpawnSettings`: battle-size allocation, wave reinforcements every 3 s, wave percentage
  0.5, `maximumReinforcementWaveCount` left at 0 (`MissionSpawnSettings.cs` line 172: the default is 0, and `Init` cuts the
  waves only when it is above 0, `DefaultBattleMissionAgentSpawnLogic.cs` lines 454 to 462), side ratio 0.75.
- Patch180 raises `_battleSize` first. `Init` (lines 424 to 440) then caps each side's initial spawn at its share of the battle
  size and moves the excess into `RemainingSpawnNumber`: `item.InitialSpawnNumber = num7; item.RemainingSpawnNumber += num8`.
  Nothing is dropped: `TotalSpawnNumber` stays the whole side.
- `BattleDeploymentMissionController.AfterDeploymentFinished` calls `SetReinforcementsSpawnEnabled(true)`; the spawn logic's
  constructor leaves it off until then. `MissionBattleSideSpawnContext.TryReinforcementSpawn` spawns only while
  `MaxNumberOfAgentsForMission - NumberOfAgents` covers the reservation, so the reinforcements fill slots as the fight frees them
  and never pass the engine capacity.
- `LargeBattleReinforcementSplitTests`: at cap 2,000 with 2,000 against 2,000 the battle size is 2,000, 1,000 a side start and
  1,000 a side wait; at cap 20,000 with 20,000 against 20,000 it is 10,000 and 10,000. A full side against 100 men keeps all
  of both (1,900 and 100 at the start, 100 waiting).

Unverified in game: the pace of the reinforcement waves at these numbers, and the frame rate while they walk in.

## Changelog

- 2026-11-29: each Custom Battle side may take the whole slot cap (setup screen and muster), not three quarters; the muster
  limit is per side while Large Battles applies, the footer shows the larger side and the refusal names a side.

- 2026-11-29: the slot slider reaches 20,000 (top Host Size Limit less the reserve); the Custom Battle army size box takes 5 digits.
- 2026-11-28: first version, managed only.
- 2026-11-28: the slot cost is worst case (riders spawn first), after review.
