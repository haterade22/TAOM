# Warg Combat System

## Overview

Wargs are autonomous combat agents with their own AI behavior tree. When mounted by a rider, wargs independently attack nearby enemies and can enter a "rage mode" when damaged, temporarily taking over control from the player or AI rider. The system uses bone-based collision detection and a spatial grid for efficient enemy proximity queries.

## Why This Exists

- **Vanilla behavior:** Mounts are passive — they carry riders but never attack independently
- **TAOM requirement:** Wargs (Gundabad, Dol Guldur, Isengard) are predatory creatures that should actively fight, consistent with Middle-earth lore where wargs are intelligent, aggressive beasts
- **Without this feature:** Warg-mounted troops behave identically to horse cavalry, breaking immersion

## Architecture

### Design Challenge

The `Agent` class is sealed (cannot subclass). Warg AI must run alongside the existing mount behavior system without breaking rider controls. The tree's nodes are built with `new` in `WargBehaviorTree.BuildTree`, which resolves the services once per tree and passes them to the nodes' constructors (#659); no warg service node calls `IoC.Resolve<>()` itself.

### Solution Approach

- **BehaviorTreeAgentComponent** (TAOM-inlined at `Main/BehaviorTreeWrapper/`, was vendored `BehaviorTreeWrapper.dll` until 2026-05-24) — attached to each warg `Agent` via `AddComponent`, manually ticked by `WargMissionBehavior.OnMissionTick`
- **AutonomousMovementPlayerController**: `[DefaultView]` MissionView that takes over player movement during rage mode. A MissionView, so it lives in TAOM.Client (ADR-013) and implements the core `IAutonomousMovementController`; the Warg code finds it with `Mission.GetMissionBehavior<IAutonomousMovementController>()`, which returns the first match
- **One controller instance per mission.** The engine builds it from `[DefaultView]` when the mission opens, before `MissionScreen.OnMissionAfterStarting` registers the views, so it ticks and finalizes. SubModule adds none: a MissionView added in `Mission.AfterStart` is never registered with the screen (#970), and the second instance this note used to describe leaked its `EarlyStart` handlers
- **SpatialGrid** — O(1) cell-based spatial partitioning for enemy proximity queries
- **CustomAttacksUtils** — reflection-based `Mission.RegisterBlow` access for programmatic damage

### Component Diagram

```
LOTRLOME_Armory (XML: monster, items, animations, sounds)
        |
  WargMissionBehavior (MissionLogic)
     |         |
     |    BehaviorTreeMissionLogic (ticks all BTs)
     |         |
     |    WargBehaviorTree (BT structure)
     |      /     |        \
     |   Rage   Attack    Movement
     |  (decorators+tasks using IBTWargBlackboard)
     |         |
     |    WargAttackService (damage calc, bone collision)
     |      /        \
  SpatialGrid    CustomAttacksUtils
  (proximity)    (RegisterBlow reflection)
     |
  IMissionAdapterFactory -> IAgentAdapter
  (wraps sealed Agent)
```

## Configuration

### WargConfig Constants

| Constant | Value | Description |
|----------|-------|-------------|
| `WargAttackRange` | 1.0f | Attack hit range |
| `SleepAfterAttack` | 3 | Seconds idle after non-rage attack |
| `TargetDetectionRange` | 20f | Target scan radius (m) |
| `MaxSpeedDamage` | 20 | Maximum speed-based damage component |
| `MaxBaseDamage` | 40 | Maximum base damage component |
| `SpeedForMaxDamage` | 20f | Velocity (m/s) for max speed damage |
| `DamageToFlinch` | 10 | Damage threshold for flinch animation |
| `DamageToFall` | 40 | Damage threshold for fall animation |
| `rageChance` | 0.1 | 10% chance to enter rage on hit |
| `minDamageReceivedForRage` | 10 | Minimum damage to trigger rage roll |
| `rageAttacks` | 2 | Attacks in rage mode |
| `maxDistanceFromWargToRollForRage` | 20 | Max distance from attacker for rage |

### Rage Mode Flow

No warg rages in a Fords of War match (Mike, 2026-11-07: "it is not needed for this"). `WargTryToGoRage`, the only code that
starts a rage, reads `FordsOfWarMission.IsActive` once when its tree is built and starts none there (`WargRageFordsTests`). The
bite attacks and the riderless handling are unchanged.

1. Warg takes more than 10 damage from a blow that is neither a missile nor a fall, from an agent within 20 m (`Notify` checks no team)
2. 10% chance to enter rage, for 2 attacks
3. Player: loses control, sees "Your warg entered into a rage" message
4. AI: rider leaves formation, warg navigates to enemy
5. Warg attacks, decrementing rage counter
6. On completion, enemy death or the 6 s timeout: control returns (vanilla's controller is turned back on, unless the Seat of Seeing is up: its leave turns it on, see [seat-of-seeing.md](seat-of-seeing.md)). The timer starts once per rage and each attack restarts it,
   so the timeout means 6 s with no attack, and it ends a chase

**How a rage closes.** The rage start stores the rider and his formation on the blackboard. A rage belongs to that rider. Four
tasks close it, all through `CleanIfEnemyDied`: its own end inside the rage branch, `CloseOpenRage` when no enemy is within 60 m
(that branch wins every pass, so the rage branch would not run), `RestoreDismountedRider` when the warg has no rider, and
`CloseRageOnNewRider` when another rider has mounted. The stored rider gets his formation back even if he has left the warg. A new
rider keeps his own, and a panicked rider stays out, because `Agent.OnFleeing` cleared his on purpose. Closing clears both stored
values, so a later warg death touches nobody; `OnWargDied` gives a formation back only while a rage is open. On a dismount, a
player's rage with no stored formation stays open until a remount or the warg's death. Whether a mount's `IsPlayerControlled` is
ever true is unverified: `Agent.Build` gives a mount the AI controller, and no managed code read so far changes it. If it never is,
step 3 above never happens.

## Key Files

| File | Purpose |
|------|---------|
| **Adapters** | |
| `Main/Adapters/IAgentAdapter.cs` | Mission-scope agent interface (CustomAttack, ProjectAgent) |
| `Main/Adapters/AgentAdapter.cs` | Wraps sealed Agent for mission-time operations |
| `Main/Adapters/IMissionAdapterFactory.cs` | Factory creating IAgentAdapter instances |
| `Main/Adapters/MissionAdapterFactory.cs` | Adapter cache keyed by agent OBJECT, evicted on `OnAgentDeleted`, logs index reuse (#592) |
| `Main/Adapters/AgentAdapterCache.cs` | The pure store behind the factory: reference identity, eviction, reuse count |
| `Main/Adapters/IAgentVisualsAdapter.cs` | Skeleton/frame access interface |
| `Main/Adapters/AgentVisualsAdapter.cs` | Wraps MBAgentVisuals |
| `Main/Adapters/DamageAnimation.cs` | Enum: Nothing, Flinch, Fall |
| **AdvancedCombat** | |
| `Main/Features/AdvancedCombat/SpatialGrid.cs` | Cell-based spatial partitioning (CellSize=20) |
| `Main/Features/AdvancedCombat/CustomAttacksUtils.cs` | Reflection-based Mission.RegisterBlow |
| `Main/Features/AdvancedCombat/BoneCheck.cs` | Frame-by-frame bone collision |
| `Main/Features/AdvancedCombat/BoneCheckDuringAnimation.cs` | Collision during action progress range |
| `Main/Features/AdvancedCombat/AdvancedCombatBehavior.cs` | MissionLogic: SpatialGrid + BoneCollision ticking; owns the adapter cache lifecycle (build, delete, mission end, #592) |
| `Main/Features/AdvancedCombat/MissionThreadGuard.cs` | Marks the main mission thread; reports once per site when a blow or creature action runs off it (#592) |
| `Main/Features/AdvancedCombat/AgentSlotIdentity.cs` | Is this managed `Agent` still its slot's occupant (`Mission.FindAgentWithIndex`); the guard behind `AgentAdapter.IsActive()` and `TakeDamage` (#592) |
| `Client/Features/AdvancedCombat/AutonomousMovementPlayerController.cs` | [DefaultView] MissionView for rage mode (TAOM.Client); also holds the swap with vanilla's `MissionMainAgentController` (`SwitchMainAgentController`; the swap back skips vanilla's `Enable()` while the Seat of Seeing is up, and the Seat's own leave turns it on) |
| `Main/Features/AdvancedCombat/IAutonomousMovementController.cs` | The core seam: the interface the Warg code drives |
| `Main/Features/AdvancedCombat/AdvancedCombatIoC.cs` | Registers IBoneCollisionService, ISpatialGridDebugService |
| `Main/Features/AdvancedCombat/TaomBTLogger.cs` | ILogger forwarding to IModLogger |
| **Warg** | |
| `Main/Features/Warg/WargBehaviorTree.cs` | BT structure definition (root node) |
| `Main/Features/Warg/WargMissionBehavior.cs` | MissionLogic: registers BT, manages warg agents |
| `Main/Features/Warg/WargAttackService.cs` | Damage calculation, attack execution |
| `Main/Features/Warg/IWargAttackService.cs` | Attack service interface |
| `Main/Features/Warg/WargConfig.cs` | Constants |
| `Main/Features/Warg/WargRiderHandManager.cs` | Player hand positioning on warg mane |
| `Main/Features/Warg/WargIoC.cs` | Registers IWargAttackService |
| `Main/Features/Warg/WargRageLog.cs` | Counts and logs each rage episode for the Fords of War run report (start, restored formation, returned, stranded, superseded); holds no engine type. It is armed only in a Fords match, where no warg rages since 2026-11-07, so it records something only when that gate breaks in a signature (`WargRageLogTests` gates that). Fed from `PrepareOnFirstCall` (rage start), `CleanIfEnemyDied.ResetAiControlledAgent` (rage end and warg death) and the telemetry logic (the 1 Hz watch) |
| `Main/Features/Warg/BehaviorTreeElements/` | BT nodes (decorators, tasks, listeners) |

## Dependencies

- `Main/BehaviorTrees/` + `Main/BehaviorTreeWrapper/`: TAOM-inlined BT framework; since #592 `BehaviorTreeMissionLogic.OnMissionTick` ticks every scheduled `BehaviorTreeAgentComponent` on the main thread and the component's engine-driven `OnTick` is a no-op (decompiled from formerly-vendored `BehaviorTrees.dll` + `BehaviorTreeWrapper.dll` on 2026-05-24, full source ownership; compiles into `TAOM.dll`)
- `LOTRLOME_Armory` (external, untracked) - Monster id="warg", `as_warg` action sets, 80 `act_warg_*` types,
  the `warg` usage set, animations, sounds and the four warg items. Absorbed from the retired
  `Alliance.Wargs` module on 2026-08-28; ledger: [lotrlome-warg-changes.md](../reference/lotrlome-warg-changes.md)
- `IModLogger` (Core) — Logging
- `IMissionAdapterFactory` (Adapters) — Agent wrapping

## Tests

- **Adapter cache (#592):** `TAOM.Tests/Adapters/AgentAdapterCacheTests.cs` (15) and `MissionAdapterFactoryTests.cs` (6, on bare uninitialized `Agent` objects): reference identity, eviction, index-reuse count and the once-per-mission reuse log.
- **Current:** `TAOM.Tests/Features/Warg/WargAttackServiceTests.cs` has 26 tests (2026-11-08): the damage formula in `CalculateWargAttackDamage` (through a testable subclass that stubs the sealed armor lookup), the `HandleWargTargetHit` guards and branches, the `WargAttack` null and inactive guards, and the constructor. `IWargAttackService` takes `IAgentAdapter` throughout since #178.
- **The stride gate (#1565, #1591):** `tools/tests/test_gait_stride_creatures.py`: the gate on a module the test
  builds (a master found by GUID, the limits, the cook rule, `SideStepTests`, `BackwardDirectionTests`,
  `GroundRuleTests`) and on the install (`InstalledWargTests`, `InstalledDireWolfTests`).
- **The gait step and the gait plan (#1563):** `TAOM.Tests/Features/Warg/WargTrialRulesTests.cs` (the pass rule on both sides of 6 m/s, NaN, no rider, the facts line) and `CommandTrialWargStepsTests.cs` (the step against the stand-in: the orders, the mission-tick reads, the roster, the refusal beside another step); `tools/tests/test_warg_gait_plan.py` (the plan's relations, and the installed masters measured against its travel values).
- **The warg battle step (#1717):** `TAOM.Tests/Features/TroopRoles/WargFullRosterTests.cs` (the armies, the cultures, the slot total against `roles_full`, only the riders mounted by the troop files, every id in them, the refusal beside another step; the warg item's Monster on the live Armory), `WargFullTrialRulesTests.cs` (the pass rule, the window line and the facts line literally), `TAOM.Tests/Features/Warg/CommandTrialWargFullStepsTests.cs` (the step against the stand-in: the bites taken as differences, one window line every 5 s, the reasons of a failure, reads only in the mission tick), `WargBiteCountsTests.cs` and three counter tests in `WargAttackServiceTests.cs`; `CommandTrialRunTests.cs` pins that only this step arms the full tick profiler; `tools/tests/test_run_command_trial.py` pins the row, the refusal and the profiler rule of the judge, and `tools/tests/test_warg_scan_windows.py` the reader.
- **Coverage gap:** the two `WargAttack` dispatch tests (running or standing bite by speed) are `[Ignore]`d because `ActionIndexCache.Create` needs the engine's animation registry.
- **Tick-cost tests (plan 015, #659):** `TAOM.Tests/Features/Warg/WargTickCostTests.cs` pins, in the IL, that no per-tick node method reaches `IoC.Resolve` or `IoC.ResolveAll`, that the five warg nodes that scan or hold a service reach neither from any body (constructors and field initializers included) while `WargBehaviorTree.BuildTree` resolves each service exactly once, and that the scans ask the grid the yes-or-no question (`AnyAgentInRadius`) and neither fill a list nor construct one (#1717: until then the rule was a scan into a reused buffer, and a control fixture of each shape still fails it); it checks by reflection that no node keeps a service or buffer in a static field, and proves the IL checks against control fixtures; `TAOM.Tests/Features/AdvancedCombat/BoneCheckDuringAnimationTickTests.cs` (7) drives the bite's `Tick` with substitutes: a wind-up frame never touches the attacker's visuals, the window end and a missing skeleton or visuals in the window expire the bite, and a NaN progress keeps it without a hit test; one IL rule pins a single progress read per tick; `WargTreeNodeInjectionTests.cs` (3) drives `WargAttackTask` and `WargAiControlledIsNotFacingEnemy` with substitute services; `TAOM.Tests/Features/AdvancedCombat/SpatialGridQueryTests.cs` checks the grid query against a brute-force sphere scan through its generic helpers, plus column order and a point that moved since the rebuild, and `AnyInRadius` against `CollectInRadius` and a loop (1,000 random sets, cell borders, a NaN centre), its position reads and its allocation; `WargBiteScanTests.cs` pins the reach of the bite scan; `WargScanNodesTests.cs` drives `NoEnemyCloseDecorator` and `WargBiteScan` on bare agents whose position, state and flags are real blocks of memory (the real grid, a substitute adapter factory): the team rule (another team of the same side is an enemy, no team is none), the warg and its rider never their own enemy, the 60 m edge, the reach edges of the bite scan (1.0, 1.009 and 1.02 m; a speed of 3, below zero, NaN and 30 m/s), no adapter lookup for an enemy out of reach, a stop at the first likely bite, and an enemy bucketed in another cell who has since moved into reach; `BoneCheckRangeGateTests.cs` (10) pins that a target's skeleton is fetched only inside the range gate, that a NaN frame fails the gate, and every per-target skip.

## How to Add a New Creature with Custom Attacks

1. Add the Monster definition to `LOTRLOME_Armory` (the warg is the reference shape)
2. Create `BehaviorTreeElements/` folder with BT nodes implementing your creature's AI
3. Create a `{Creature}BehaviorTree.cs` using the fluent BT builder API
4. Create `{Creature}MissionBehavior.cs` to register the BT and attach components
5. Create `{Creature}AttackService.cs` for damage calculation. Resolve each service a node needs once in the tree's static `BuildTree` and pass it to the node's constructor (never `IoC.Resolve` in a node: its root runs every mission tick), and ask the grid a yes-or-no question with `SpatialGrid.AnyAgentInRadius` and a team mask from `SpatialGrid.TeamsOtherThan` instead of building a list (or scan into a reused instance buffer when the node genuinely needs every agent in range); `WargTickCostTests` is the pattern to copy (#659, #1717)
6. Register services in IoC, add MissionBehavior in SubModule.cs `OnMissionBehaviorInitialize`
7. Identify warg/creature via `agent.Monster.StringId == "your_monster_id"`

## Gaits

The warg's walk, trot, canter and gallop are clip records in the Armory, not code. Their masters, travel, pace
limits and cadence are in [lotrlome-warg-gait-changes.md](../reference/lotrlome-warg-gait-changes.md), with the
two changes of 2026-11-23: the canter got its own master and the canter's and the gallop's cadence follow the
speed (#1563), then the walk and the trot got the travel their paws cover and a cadence that follows the speed,
for which the walk needed an in-place twin record of its own (#1565). The same work tied the rider's two gallop
turn clips to the warg's stride and gave the dire wolf's gaits the same treatment
([dire wolf ledger](../reference/lotrlome-dire-wolf-changes.md)). The gates are the `warg-gaits`, `warg-stride`,
`warg-clips`, `dire-wolf-gaits` and `dire-wolf-stride` rows of `tools/data_gates.py`. A reinstall of the Armory reverts the records and the twins'
rows.

### The warg gait step of the command trial

The unattended custom battle (`tools/run_command_trial.py`, [unattended runs](../reference/unattended-game-runs.md))
has a step for warg riders, `warg_gaits` (#1563). It runs only when named, with `enter` and no other step, in a
battle of its own: twelve `fow_mordor_warg_raider` troops join the player's army, whose twenty
`fow_gondor_pg_cavalry` horsemen are the control, against the crew battle's 300 melee orcs. On the runs below the
line read `riders=11`, probably for the reason the spider step's doc gives: the battle size setting holds some
soldiers back as reinforcements.

Run it from a checkout built with `./build.ps1`, with no game running:
`python tools/run_command_trial.py --steps enter,warg_gaits`.

The step waits up to 20 s for a rider on a warg-family mount (`WargConfig.IsWargMonster`), holds the whole army
with the Stop order for 6 s, gives the Charge order and reads every mission tick for 14 s, then holds the army
again. It takes no picture.

The line is `[SeatTrial] step=warg_gaits result=<PASS|FAIL> riders=<n> mounted=<n> stand=<m/s> top=<m/s>
limit=<n> horse=<m/s> scale=<n>`, then `seated` and `faulted`:

| Fact | Meaning |
|---|---|
| `riders`, `mounted` | the most warg riders alive at once in the charge; those still on a living warg at its end |
| `stand` | the highest warg speed in the last 2 s of the hold |
| `top` | the highest warg speed in the charge, the length of `Agent.MovementVelocity` |
| `limit` | the highest `DrivenProperty.MountSpeed` of a warg |
| `horse` | the highest speed of another mount under a rider of the team |
| `scale` | a warg's `Agent.AgentScale`; the movement node's pace limits apply to speed divided by it |

It passes with at least one rider and a `top` of 6.0 m/s or more. **A PASS means the wargs ran. It does not
mean their gaits are right:** managed code cannot read which gait clip plays (a moving mount's channel 0 holds
`act_none`), and the step passed on the records that made the legs look like a walk. The records are held by
the `warg-gaits` and `warg-stride` gates, and the legs by a person's eye.

| Run | Armory records | Line |
|---|---|---|
| `20261123-143843` | before the change | `top=9.8 limit=13.0 horse=10.3` (an older form of the step) |
| `20261123-160513` | after the change and its cook | `result=PASS riders=11 mounted=11 stand=0.0 top=10.0 limit=13.0 horse=10.3 scale=1.10` |

## How to verify in game

For the gaits (#1563, #1565), after any change to the warg's clip records and one Modding Kit start:

1. `python tools/repoint_anim_clip.py --plan tools/warg_gait_plan.json --under creature/warg/animations --check`
   exits 0 (each record `DONE` and `cooked=True`), and `python tools/bind_warg_clips.py --check` exits 0.
2. Start a custom battle with warg riders in the player's army and order a charge across open ground.
3. At a medium run (the canter, about 5 to 7.7 m/s) and at full speed (the gallop), the paws keep pace with the
   ground: no slide, and no legs that turn over slowly under a fast body.
4. Turn the formation at speed, and watch the change from canter to gallop: no jump in the legs.
5. Repeat with a fell warg rider.
6. Order the riders to follow you, and walk your own mount: the wargs walk (up to about 2.6 m/s) with paws
   that keep pace with the ground. Ride a little faster, so that they trot (about 2.4 to 5.3 m/s): the same. In
   the first steps from a stand the legs still turn over faster than the ground passes; that is the known limit.

7. In a gallop turn, the rider leans and rises with the warg, not at a rhythm of its own.

Checked on 2026-11-23 by the maintainer: step 3. Steps 4, 5, 6 and 7 are owed.

## Bannerlord 1.3.12 Gotchas

- **`OnBehaviorInitialize` not called**: Behaviors added during `SubModule.OnMissionBehaviorInitialize` do NOT get `OnBehaviorInitialize` called in 1.3.12. Use first-tick initialization via `_initialized` flag instead.
- **`OnTickAsAI` for mount agents**: May not be called by the engine for mount agents. WargMissionBehavior manually ticks BT components as a safety net.
- **`WeakGameEntity` not `GameEntity`**: `Mission.RegisterBlow` parameter 3 is `WeakGameEntity` in 1.3.12, not `GameEntity`. Pass `WeakGameEntity.Invalid` (struct, not null).
- **`MBAgentVisuals` not `AgentVisuals`**: `Agent.AgentVisuals` returns `MBAgentVisuals` in 1.3.12.
- **`OnMainAgentChangedDelegate(Agent oldAgent)`**: Single parameter in 1.3.12, not `(object sender, PropertyChangedEventArgs e)`.
- **Trees tick on the main thread (v1.4.8, #592)**: single-player runs `Agent.Tick`, and with it every `AgentComponent.OnTick`, on the engine's asynchronous AI thread (`MissionState.cs:201`, `Mission.TickAgentsAndTeams`). A tree that registers a blow from there runs the engine's hit pipeline and TAOM's own collections against the engine's agent-removed callbacks, which native raises on the thread it chooses (a v1.4.8 player log caught one off the main thread, #634); two player freezes. `BehaviorTreeAgentComponent.OnAgentRemoved` hands its cleanup to `BehaviorTreeMissionLogic.RunOnMissionThread`, so the schedule list and tree map change only on the mission tick (#634). `BehaviorTreeAgentComponent.OnTick` is a no-op and `BehaviorTreeMissionLogic.OnMissionTick` ticks every scheduled tree. `MissionThreadGuard` logs once if a blow or creature action ever runs off the main thread. Behaviors run in reverse registration order, and `AdvancedCombatBehavior` is registered after the tree logic so its bone checks tick before the trees: a bite's first check lands next frame, as it did when the trees ran on the async thread (Codex review 109 recommended restoring that order because whether `GetCurrentAction(0)` reflects `SetActionChannel` in the same frame is unverified). The grid the tree scans, `SpatialGrid`, is main-thread-only too: rebuilt by replacing the map, evicted on deletion (a removal raised off the main thread waits for `ApplyPendingRemovals` on the mission tick, #634), tripwired. The third player freeze of 2026-09-13 had only warg trees running.
- **Agent indices are recycled within a mission (v1.4.8, #592)**: a deleted agent's index goes to the next agent built, and the dead managed `Agent` keeps its native pointers on the recycled slot, so `IsActive()`, velocity and `SetActionChannel` act on the new occupant while `Monster` and `Name` describe the old one. Decide "is this a warg" from `agent.Monster?.StringId`, never from a cached adapter, and evict any index-keyed store in `OnAgentDeleted`. A handle held across frames (a bone check's targets) re-validates with `AgentSlotIdentity.IsCurrentOccupant` (`Mission.FindAgentWithIndex(index) == agent`) inside `AgentAdapter.IsActive()` and again in `CustomAttacksUtils.TakeDamage`. Every `SetActionChannel` in `AgentAdapter` refuses a clip the agent's action set lacks and logs it once.

## Performance

- **SpatialGrid**: cells are keyed on (x, y) only (the distance test stays 3D), so the 60 m "no enemy close" scan looks up 49 cells instead of 343; the three warg scans ask the grid a yes-or-no question and build no list (#1717, below).
- **The three scans of a ridden warg (#1717)**: each ridden warg runs its tree in every frame, and the selector asks every child, so each scan runs once for each warg in every
  frame. They collected every agent of 49 cells (60 m) or 4 cells (10 m) into a list and then looped over it. `NoEnemyCloseDecorator` now calls `SpatialGrid.AnyAgentInRadius`: it
  walks the cells in rings from the warg's cell outward, skips any cell whose team mask holds no wanted team, runs the cheap test (not the warg or its rider, a team other than the warg's, active) before it reads a position, stops at the
  first enemy, builds no list and allocates nothing (a static lambda and a struct of three fields). `CheckOnceIfCanAttackEnemy` and `PeriodicallyCheckIfCanAttackAnyone` share
  `WargBiteScan.AnyLikelyBite`. It keeps the 10 m box of cells, because the cells are up to 2 s old: a box of the bite's reach would lose an enemy who crossed a cell border since the
  last rebuild (a simulation with target speeds up to 1.5, 4 and 6 m/s: 1, 7 and 12 percent of the targets within 1 m). Inside the box it asks first for the one test that
  `AgentAdapter.IsAttackLikelyToHit` makes before its cone, the distance against the attack range plus the warg's forward speed (`WargBiteScan.ReachSquared`, with a margin of 0.01 m; a
  speed that is no number keeps the 10 m), so an enemy out of reach costs no adapter lookup, and it stops at the first likely bite. The answers are the old ones: `SpatialGridQueryTests`
  compares `AnyInRadius` with `CollectInRadius` and a loop on 1,000 random point sets (radius 60 and 10, points on cell borders, half of the sets moved after the build as the live grid
  is between rebuilds), answers nobody for a NaN or out-of-range centre on any axis without touching a cell, and counts the positions read; `WargBiteScanTests` pins `AgentAdapter.AttackReach` (shared by `AgentAdapter.IsAttackLikelyToHit` and `WargBiteScan.ReachSquared`) and that both call it.
- **Cost of the three scans, before and after (#1717)**: a benchmark outside the repository copies the old and the new bodies onto synthetic crowds, with 184 wargs among 2,000
  agents and no game code. The JIT's optimizations are off, as in the Debug `TAOM.dll` that players run (compiled with `/debug /optimize-`; with the optimizer on, the numbers are about 2.5
  times smaller). Median of 100 frames, two runs, milliseconds for each frame on the main thread, the two scans together:

  | Crowd, 184 wargs | 60 m scan | 10 m scan | together |
  |---|---|---|---|
  | both sides in contact, 2,000 agents | 6.9 to 7.7, then 0.18 | 1.8 to 1.9, then 0.92 to 0.98 | 8.7 to 9.7, then 1.1 to 1.2 |
  | both sides in contact, 1,116 agents, 45 wargs | 1.1, then 0.03 | 0.3, then 0.18 | 1.4, then 0.21 |
  | armies 70 m apart, no enemy within 60 m | 6.5 to 7.5, then 2.5 to 2.8 | 1.8 to 2.0, then 0.75 to 0.80 | 8.3 to 9.5, then 3.3 to 3.6 |
  | no enemy at all, all 2,000 within 60 m | 13.9 to 15.9, then 4.8 to 5.4 | 3.7 to 4.3, then 1.4 to 1.6 | 17.6 to 20.2, then 6.2 to 7.0 |

  The new bodies allocate nothing (0 bytes for 184 calls), and none of 82,800 answers differed from the old ones on a fresh grid (every warg, 100 frames, the six crowds). Before the
  per-cell team mask, the case with no enemy near still cost about 5 ms (60 m scan; 4.8 to 5.4 ms above) and 1.5 ms (10 m scan; 1.4 to 1.6 ms above) for each frame with 184 wargs
  among 2,000 soldiers of their own side, because nothing stopped the walk early. Each cell now carries a 32-bit mask of the teams built into it (bits 0 to 29 for `Team.TeamIndex`
  0 to 29, bit 30 shared above 29, bit 31 for no team; a searching team above 29 wants every cell), and `AnyAgentInRadius` skips cells holding none of the wanted bits before reading
  any item or position (`NoEnemyCloseDecorator` wants every team except its own and not no-team; `WargBiteScan` wants every team except its own and no-team too). Removal leaves the
  bit until the next rebuild. An agent that leaves the searcher's own team between two rebuilds (up to 2 s apart) can be missed. The engine moves live agents in two kinds of mission
  with ridden wargs: in a sally-out the allied defenders join the defender team (`SallyOutMissionController`), and in a village fight the opponents come from no valid team
  (`MissionFightHandler`). Neither hides an enemy (read in v1.5.7). TAOM calls `Agent.SetTeam` only in `CreatureBanditSpawner.cs`, at spawn. One answer is not the old one: after a
  village fight the engine gives each fighter a new team object with the old index, so the player's warg no longer starts a bite at a companion who stands in front of it. Cost with the mask, after: measured by the maintainer's run. Game numbers: owed. Two runs of `warg_full`, one
  before and one after, give `BehaviorTreeMissionLogic` and the mission tick for each frame, the frame time and the bites each minute (the step above).
- **BoneCheck**: the attacker's bone positions reuse one list and its skeleton is fetched once per tick; a target's skeleton is fetched only inside the 20 square-metre gate (about 4.5 m), because `MBAgentVisuals.GetSkeleton()` builds a new finalizable native wrapper on every call. `BoneCheckDuringAnimation.Tick` reads the action progress once per tick and fetches the attacker's skeleton only once the progress reaches the hit window, so a standing bite's wind-up frame builds no wrapper (the running bite's window opens at 0). The one behaviour difference: a missing attacker skeleton no longer ends the bite during the wind-up; it ends it only if still missing at the first in-window tick, and a skeleton back by then lets the bite go on (whether that happens in the engine is unverified). Tests drive `Tick` with substitutes; the owed in-game warg Custom Battle is the proof for a live skeleton in the hit window (bites must still land and end as before).
- **Services in BT nodes**: `WargBehaviorTree.BuildTree` resolves `IMissionAdapterFactory` and `IWargAttackService` once per tree and passes them to the constructors of the four nodes that need them (`PeriodicallyCheckIfCanAttackAnyone`, `CheckOnceIfCanAttackEnemy`, `WargAiControlledIsNotFacingEnemy`, `WargAttackTask`), which keep them in private readonly instance fields and never call `IoC.Resolve` (#659). The tree's attack tasks share one `WargAttackService`, which keeps no per-call state. `LogTask` still resolves its logger per Execute; it runs only when the tree changes branch. `WargRiderHandManager.Tick` decides warg-ness from the mount's `Monster` with `WargConfig.IsWargMonster`, with no container or adapter-cache lookup.
- **Grid updates**: `AdvancedCombatBehavior` asks for a rebuild every 2 seconds, not every frame; a build nobody queried makes the next scheduled rebuild a skip, and the next query rebuilds first (plan 033, `advanced-combat.md`).
- **Tree framework (plan 033)**: the sleep, wait, cooldown and rage timers read `TreeClock.Now`, which is mission time (they stop in a pause and follow slow motion and fast forward; `CreatureTreeClockTests` pins in the IL that no tree code reads a wall clock; the rage stamp is `float?` mission seconds); `Selector.Prepare` clears its two child lists instead of allocating them on every re-entry (`SelectorListReuseTests`); and each of the 14 callbacks `BehaviorTreeMissionLogic` routes returns before it builds argument arrays or parks an off-thread replay when none of the subscription values it dispatches has a listener, counted per value in `_listenerCounts` (`BehaviorTreeMissionLogicDispatchTests`, 18, including delivery to the `OnSelfRemoved` and `OnSelfIsHit` listeners the warg and spider trees use, and a table that raises each of the 14 callbacks off-thread with a listener on each of the 20 values). Off-thread, such an event is dropped as the main-thread path drops it; the two differ only if a first listener for that value subscribes between the asynchronous agent tick and the next drain.

## Log lines

`BehaviorTreeMissionLogic` writes two INFO lines to `taom_debug.log` (plan 033), formatted and counted by `CallbackSkipLedger`; `CallbackSkipLedgerTests` (4, no game needed) and `BehaviorTreeMissionLogicDispatchTests` pin both formats literally.

| When | Line | Fields |
|---|---|---|
| The mission's first callback that returns early (once per mission, on the thread that raised it) | `[BehaviorTree] OnAgentRemoved had no tree listener, so it returned before building arguments or parking a replay; every such skip this mission is counted in the mission-end summary.` | the callback's name |
| Mission end (`OnEndMissionInternal`) | `[BehaviorTree] Mission end: 3 callbacks skipped with no tree listener (OnAgentRemoved 2, OnAgentHit 1); 1 parked off-thread for the mission tick.` | total skips; per callback with a nonzero count, in the class's callback order; replays parked off the main thread for the next mission tick. With no skip the parenthesis is left out. |

`WargRageLog` writes INFO lines prefixed `[Warg][Rage]` to the same log, one per episode event (in a Fords match only, so since 2026-11-07 only when a rage starts despite the gate) (`WargRageLog.Write`; `WargRageLogTests` pins the logic, not each literal):

| When | Line body |
|---|---|
| A rage starts | `start episode=N formationKnown=<known>`, where `<known>` is `True` or `False` |
| The rage's end is seen | `end episode=N outcome=<outcome>`, where `<outcome>` is `restored`, `null-formation` or `rider-inactive` |
| The rider is back in its formation | `returned episode=N s=<seconds> distance=<m> nearest=<m>` |
| Given up after 60 mission seconds | `not-returned episode=N s=<seconds> distance=<m> nearest=<m> allowed=<m>`: how far the rider was from the formation's front middle, how far from its nearest formation mate (`none` when it has none; within 15 m counts as back), and how near the front middle it had to be. A mate is a unit in the formation's arrangement that is not another rider with an open rage episode |
| Rider on foot with no formation for 20 mission seconds with no reset | `stranded episode=N` |
| A second rage began before the first returned | `superseded episode=N` |

### The warg battle of the command trial (#1717)

`warg_full` measures the tick of a large battle that holds beasts among many soldiers. The older large battles (`roles_thousand`, `roles_full`) field none, and
a player's log of 2026-12-01 showed what they missed: with 184 wargs among 1,000 to 2,032 soldiers the managed mission tick took 7.3 ms of a 19.7 ms frame,
and about 1 ms with no warg. The step runs only when named, alone or with `enter`, in a battle of its own, as `roles_full` does:
`python tools/run_command_trial.py --steps warg_full`, from a checkout built with `./build.ps1` (Debug, as players have it), with no game running.

The player's army is 180 `mordor_warg_raider` (each on `Item.warg_brown`, Monster `warg`) and 700 Mordor orcs on foot (300 `mordor_orc_fighter`, 150
`mordor_orc_warrior`, 100 `mordor_orc_infantry`, 100 `mordor_orc_hunter`, 50 `mordor_orc_archer`), culture mordor. The enemy is 880 Rohirrim on foot (300 spearmen, 240
axemen, 200 swordsmen, 140 bowmen), culture vlandia. The field is 1,761 soldiers with the hero, and 1,942 engine slots with the 180 wargs and the hero's mount, against 1,947
for `roles_full`. Large Battles and the Troop Roles switches are on in memory for the run, as in `roles_full`, so the roles run as they do with a player's defaults.

The step waits for the battle, lets the armies stand for 6 s, takes `hud_warg_full.png`, orders the charge 2 s later and counts the length of every frame, by a stopwatch
of its own, for about 120 real seconds or until a side has lost 70 percent. Once a second it reads the live wargs, the live soldiers and the bites. Every 5 s it writes one window line:

```
[SeatTrial] warg_window n=3 at=15.0 frames=290 frame_mean_ms=17.2 frame_p95_ms=24.0 wargs_live=171 soldiers=1651 bites_started=214 bites_landed=190
```

`bites_started` counts the attacks the warg tree began (`WargAttackService.WargAttack`) and `bites_landed` the bites that passed the guards of `HandleWargTargetHit`. Both are
process-wide counters in `WargBiteCounts`, two interlocked increments for each bite and nothing for each frame; the step reads differences. The step's own line ends the
watch with the frame times as the thousand-soldier steps give them, then `wargs_start`, `wargs_peak`, `wargs_end`, `bites_started`, `bites_landed`, `contact_at` (seconds
after the charge of the first bite) and `windows`. It passes when the watch had frames, the field held 1,620 soldiers, 150 wargs stood on it and they bit. No frame time fails it.

The tick profiler runs in its full mode for the run, so the `[TickProfile]` lines name each behaviour. `CommandTrialRun.Arm` sets
`BattleLoadDiagnosticsSettingsProvider.TrialProfile`, which makes the profiler toggle, the hitch probe toggle and the list length (20 behaviours) read on. The arm runs on the first
application tick and the installer reads the toggles at game start: in the run log of 2026-12-03 `[SeatTrial] armed` stands 32 s before `[TickProfiler] off:` (the install line), so
the install sees the arm. The runner fails a `warg_full` run when no `[TickProfile]` line names `BehaviorTreeMissionLogic`, and when the log has an `[ERROR] [Warg]` line.

`python tools/warg_scan_windows.py <log> [<second log>]` sets the windows from the first bite on beside the `[TickProfile]` and `[MissionPerf]` lines written nearest to them (by the
log's own clock, within 3 s): the step's frame time, `avgMs`, `mainMs`, `renderMs`, the mission tick and `BehaviorTreeMissionLogic` in ms for each frame, the live wargs and the
bites, then the median of each column. With two logs it prints the change from the first to the second and the rule of the job: `BehaviorTreeMissionLogic` falls by 3 ms a frame or
more, and the bites each minute stay at three quarters or more. It gives a verdict only when both logs have a finished `warg_full` step with `result=PASS`, every window that this line counts,
in order and with rising times, and no error of the wargs; otherwise it prints the numbers it has and `UNVERIFIED` with the reason, and exits non-zero. A log with no window line,
or in which no warg bit, has nothing to compare: the tool says so and exits 2. Run the step on a build before the scan change and on one after, each in a game of its own; the windows differ in phase between runs, so read only windows after the first bite.

Game numbers: owed. No run of the step has been made.

## Changelog

- 2026-12-03 (#1717): the three scans of a ridden warg ask the grid a yes-or-no question (`SpatialGrid.AnyAgentInRadius`) instead of listing the agents of 49 or 4 cells, and stop at the first enemy or
  likely bite. The answers are the old ones, also for a grid up to 2 s old, because the bite scan keeps the 10 m box of cells. With 184 wargs among 2,000 agents the two scans fall from about 9 to 1.1 ms for each
  frame in a Debug build of the benchmark; the game numbers are owed.
- 2026-12-03 (#1717): the command trial has a step for beasts among many soldiers, `warg_full`: 180 warg riders and 700 orcs on foot against 880 Rohirrim on foot, the watch of `roles_full`, the
  tick profiler in its full mode, and one window line every 5 s with the frame time, the live wargs and the bites (`WargBiteCounts`). `tools/warg_scan_windows.py` reads the windows after the first bite.
- 2026-12-03: the creature trees' timers moved from `DateTime.UtcNow` to mission time (`TreeClock.Now`): the sleep and wait nodes, the warg's rage timer, and the attack cooldowns of the spiders and the elephant family (elephants, mumakil, rams, elk, moose). A wait now stops in a pause and follows slow motion and fast forward. `WargCanNotFindEnemyDecorator` keeps the short look of its
  base class (0.67 s): the engine cuts each tick of the mission clock to 0.00001 s, so one look in the length of the whole wait comes a
  hair before the clock gets there and waits a second round. `TreeTimerTests` and `CreatureTreeClockTests` pin both.
- 2026-11-24 (#1565, item 2): the warg is a creature of `tools/check_gait_stride.py`, the `warg-stride` data
  gate. It measures the paws of the installed masters against each gait's travel, which until now only a test
  of the plan did. The gate finds a master by the GUID in its record and takes a creature's own slip limit,
  stance limit and cook rule. The four forward gaits and the backward walk pass. The two side-step records do
  not (a travel of 1.60 m, paws that move 0.73 m and 1.00 m) and are listed with those numbers. The stride is not
  the node's measure for a standing side step, and their travel is open in #1591. No record and no C# changed.
- 2026-11-24 (#1591): the stride gate prints the two side steps and gives no stride verdict on them (it still
  judges their stance and slip); the list of known failures is gone. The node's sideways input is the warg's
  speed across its own frame at model size (native 0x5F75B0), so at the standing pace, while the loop time is
  inside its clamp, the body moves travel / `Duration` = 2.13 m in a loop where the paws move 0.73 m and
  1.00 m. The two records are not changed: the right one also sets the rate of the turn in place, and a
  travel that fits the paws would make it 1.6 to 2.1 times as fast
  ([ledger](../reference/lotrlome-warg-gait-changes.md), "Known limitations"). No record and no C# changed.
- 2026-11-23 (#1565): the walk and the trot. Both records claimed a travel their paws do not cover (1.6 m
  against 1.80 m, 2.9 m against 2.71 m) and kept one cadence at every speed; the walk could not do otherwise,
  because one record sat on both of its rows. Three records were rewritten, the walk got an in-place twin
  (`warg_walk_stand`) and `as_warg` binds it ([ledger](../reference/lotrlome-warg-gait-changes.md)). New: the
  `template` field of `tools/repoint_anim_clip.py`, `tools/bind_warg_clips.py` and the `warg-clips` gate. The
  rider's two gallop turn clips got `synch_with_horse`: since #1563 they ran at a loop time the gallop no longer
  has. No C# changed.
- 2026-11-23 (#1563): players reported AI warg riders that "walk". The wargs ran at full speed; the canter
  record played the trot's keys, the gallop record claimed twice the ground its paws cover, and each pace kept
  one cadence. Seven clip records in the Armory were rewritten
  ([ledger](../reference/lotrlome-warg-gait-changes.md)); no C# of the feature changed. New: the `warg_gaits`
  step of the command trial (above), the `warg-gaits` data gate, and travel, pace limits and step points in
  `tools/repoint_anim_clip.py`.
- 2026-11-19: a bite spares a riderless mount on the warg's side (#594), through `CreatureBiteSides.Spares`, shared with the spider: a mount carries its last rider's team (`MountRiderSides`), and a riderless mount whose side is unknown is spared, by a riderless warg too. A riderless warg still compares no team with soldiers.
- 2026-11-04: `SwitchMainAgentController(false)` no longer calls vanilla's `Enable()` while `SeatPresence.IsSeated` (the Seat's leave
  does), so a calm warg's death, a rage that ends between two screen ticks or a lost warg cannot turn vanilla's controller on under the
  Seat. Outside the Seat it does what it did. The two events with no reader (`OnLockedAgentChanged`, `OnPotentialLockedAgentChanged`)
  were deleted.
- 2026-10-02 (plan 033): the creature trees read `DateTime.UtcNow` (mission time since 2026-12-03), `Selector.Prepare` reuses its
  child lists, and `BehaviorTreeMissionLogic` returns before allocating or parking when nothing
  listens; it logs the first such skip per mission and a mission-end summary of skips and parked
  replays. Review follow-ups: the skip and park counts moved into `CallbackSkipLedger`, so the
  entry point keeps only the dispatch.
- 2026-09-24 - #659, maintainer decisions on the plan 015 review: `WargBehaviorTree.BuildTree`
  resolves the node services once per tree and injects them, so the four service nodes hold no
  `IoC.Resolve` (`LogTask` still does);
  `BoneCheckDuringAnimation.Tick` reads the action progress once and fetches the attacker skeleton
  only inside the hit window (a skeleton missing during the wind-up ends the bite only if still
  missing at the first in-window tick; the owed in-game warg Custom Battle is the proof that bites
  still land and end as before). Second review:
  `../reviews/deep-review-015-warg-tick-costs-decisions-2026-09-24.md`. The wider scan results between grid rebuilds are kept.
- 2026-09-24 - plan 015 (#659): per-tick costs cut. The tree nodes resolve their services once, the three
  scans reuse buffers, the grid keys cells on (x, y) (49 lookups for a 60 m scan instead of 343),
  and a live bite fetches a target's skeleton only inside the 20 square-metre gate. Between grid
  rebuilds a scan can now return an agent that moved up or down into range since the rebuild, and
  agents in one column come back in rebuild order. Review:
  `../reviews/deep-review-015-warg-tick-costs-2026-09-24.md`.
- 2026-09-13 - #592: a reinforcement horse that inherited a dead warg's engine index was served the
  warg's cached adapter, got a warg tree, and asked the engine to play `act_warg_attack_running` on
  `as_horse` in the second a player's game froze. The adapter cache now keys by agent object, with
  its lifecycle in `AdvancedCombatBehavior`; `IsActive()` and `TakeDamage` re-validate slot identity;
  attach decisions read `Monster` directly; every `SetActionChannel` checks the clip exists first.
  RCA: `../reviews/rca-warg-clip-on-horse-2026-09-13.md`.
- 2026-08-28 - Absorbed the standalone `Alliance.Wargs` module into `LOTRLOME_Armory` so players no
  longer install it: Monster, `as_warg` action sets, 80 `act_warg_*` types, the `warg` usage set and its
  22 rider XSLT rows, physics/collision classes, 17 sound events, four items and the cooked asset pack.
  Ids unchanged, so no C# or troop-roster edit was needed. The spider's rider overlay borrows 12
  `rider_warg_*` clips, so this was a prerequisite for ever removing that module. Ledger:
  [lotrlome-warg-changes.md](../reference/lotrlome-warg-changes.md).
- 2026-05-14 — Phase 9b: refactored `IWargAttackService.HandleWargTargetHit`/`WargAttack` to take `IAgentAdapter` instead of sealed `Agent`, making all three attack methods directly unit-testable (closes #178).
- 2026-05-13 — Updated the Tests section to reflect `WargAttackServiceTests.cs` (7 tests); cross-referenced #178 ADR-007 blocker (#199).
- 2026-03-27 — Fixed BT runtime failures: moved tree init to first `OnMissionTick`, made the no-rider tree construction null-safe, so wargs actually attack in combat.
- 2026-03-26 — Initial port of the autonomous warg combat system from LOTRAOM (behavior-tree AI, rage mode, SpatialGrid, bone collision) for Bannerlord 1.3.12 (#44).

## GitHub Issue

- **Issue:** #1563, [AI warg riders reported walking instead of running (v2.0.41)](https://github.com/haterade22/TAOM/issues/1563)
- **Status:** Open (a turn at speed, the pace change and a fell warg owed in game; the Armory package for each channel owed). Follow-ups: #1565 (walk, trot, the stride gate), #1566, #1567, #1591 (side steps, the dire wolf in the stride gate)
- **Issue:** #44 — [feat: Port warg combat system from LOTRAOM](https://github.com/haterade22/TAOM/issues/44)
- **Status:** Closed (2026-08-08 issue triage)
- **Issue:** #659, [Warg battles: cut per-tick service lookups, scan allocations and skeleton wrappers](https://github.com/haterade22/TAOM/issues/659) (plan 015)
- **Status:** Open (in-game warg Custom Battle owed)
- **Issue:** #1717, [Wargs search the whole crowd in every frame: up to a third of the frame in large battles](https://github.com/haterade22/TAOM/issues/1717)
- **Status:** Open (the step `warg_full` and the scan change are built; the two battles that measure them are owed)
- **Open question (found while building the Seat of Seeing):** `PrepareOnFirstCall.cs:34` tests the warg's own `IsPlayerControlled`, and `Agent.Build` gives a non-humanoid an AI controller, so the swap into a rage may never run in single player (not proved in game). The in-game warg Custom Battle owed above should settle it. Until it does, `IAutonomousMovementController.HoldsHero` may stay false, and then the Seat's rage rules are inert and harmless ([seat-of-seeing.md](seat-of-seeing.md)).

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/INDEX.md](../INDEX.md)

<!-- backlinks-end -->
