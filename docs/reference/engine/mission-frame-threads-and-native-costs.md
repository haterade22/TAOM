# Mission frame, threads and native costs

Sibling reference, not a numbered phase. What one battle frame does on which thread, what the managed
runtime is, and what a few engine calls TAOM uses cost inside `TaleWorlds.Native.dll`. Written for the
2026-10-02 engine-performance programme (`plans/_audit/2026-10-02-perf/`), at the depth of yotthani's
Ghidra work in MithrilForge `docs/engine/` ([provenance](../provenance-register.md), comparison only).

Every claim carries a tag:

- **[TAOM-verified]**: checked on 2026-10-02 against the installed v1.5.3 client (`TaleWorlds.Native.dll`,
  14,209,376 bytes, Ghidra project key `Win64_Shipping_Client-45be32c57c451f78`) with TAOM's own tools,
  or against the v1.5.3 managed decompile. The method is named so it can be re-run.
- **[TAOM-verified, v1.5.5]**: checked on 2026-10-15 against the installed v1.5.5 client (`TaleWorlds.Native.dll`,
  14,212,960 bytes, Ghidra project key `Win64_Shipping_Client-4c2054c56dfee496`). Each v1.5.5 item names its
  build next to every native address; an unnamed offset on this page is v1.5.3.
- **[yotthani]**: a finding from yotthani's MithrilForge or `bannerlord` repositories that TAOM has not
  re-derived. Native addresses yotthani gives for 1.5.3 are RVAs on the same binary hash.

Native offsets hold for this one binary only; re-verify after any engine bump (`/engine-bump`).

Most claims were last checked on v1.5.3 or v1.5.5. Treat an offset as unverified on v1.5.6 until its command in "How to re-verify" has run.

## 1. The battle frame

[TAOM-verified, v1.5.3 `Mission.cs`] One frame of a mission, in order:

| Step | Where | Thread | What runs |
|---|---|---|---|
| 1 | `Mission.OnPreTick` (`[MBCallback]`, ~3546) | main | `WaitTickCompletion()`: spins `Thread.Sleep(1)` until the previous frame's agent tick set `tickCompleted`; then every behaviour's `OnPreMissionTick`, reverse order |
| 2 | `Mission.OnTick` (~3652) | main | every behaviour's `OnPreDisplayMissionTick`; the camera (`IMissionSystemHandler.UpdateCamera`: `CameraTick`, then `MBWindowManager.PreDisplay()`; culling, posing and render-item preparation, 1.1 to 3 ms per frame `[yotthani, MithrilForge docs/engine/perf.md, measured in game, v1.5.3 and v1.5.4]`; TAOM's own decompile shows only that `pre_display` (`0x6FCDB0` on v1.5.5, a thunk to `0x7D800`; `0x6FC5F0` on v1.5.3 in TAOM's engine-method map) builds the frame's render context and calls each active view; v1.5.5 `MissionScreen` calls `PreDisplay()` only while the mission is Continuing and `!MissionEnded`, so from the battle's result until the mission closes `cameraMs` times `CameraTick` alone; TAOM's `cameraMs`); `tickCompleted = false`; every behaviour's `OnMissionTick`, reverse order; dynamic entities; spawned items |
| 3 | end of `Mission.OnTick` (~3784-3791) | main | `TickAgentsAndTeamsAsync(dt)`: posts a native job (`IMBMission.TickAgentsAndTeamsAsync`, RVA `0x6F6290`, stores the job object in a global and returns), or runs `TickAgentsAndTeamsImp` inline when the AI tick is synchronous |
| 4 | `Mission.TickAgentsAndTeamsImp` (~3617), reached from the native job through the `[MBCallback]` `TickAgentsAndTeams` | async AI thread | `TWParallel.For` over `AllAgents` running `Agent.TickParallel` on the worker pool; then a serial `Agent.Tick` loop; a serial `Team.Tick` loop; `tickCompleted = true`; then every submodule's `AfterAsyncTickTick` |

[TAOM-verified, v1.5.7, taom-src decompile of the installed DLLs] Rows 3 and 4 hold on v1.5.7. `Mission.TickAgentsAndTeamsImp`
is at `Mission.cs:3611-3622`: `TWParallel.For(0, AllAgents.Count, num, AgentTickMT)` (`AgentTickMT`, `:3605-3608`, calls
`AllAgents[i].TickParallel(dt)`), then `foreach (Agent allAgent in AllAgents) allAgent.Tick(num);`, then `team.Tick(dt)`,
`tickCompleted = true`, then each submodule's `AfterAsyncTickTick`. `Mission.OnTick` at `:3778-3785` calls
`TickAgentsAndTeamsAsync(dt)` when `doAsyncAITick` is set, else `TickAgentsAndTeamsImp(dt, tickPaused: false)`; the async form is
`MBAPI.IMBMission.TickAgentsAndTeamsAsync` (`:1827-1829`) and the callback `TickAgentsAndTeams` (`:1822-1824`) calls the Imp. So the
managed agent tick is not single-threaded: `Agent.TickParallel` runs on the `TWParallel` pool, while `Agent.Tick` and `Team.Tick`
are serial and run off the main thread when the AI tick is async. The native thread that runs the async callback is not in
managed code and was not re-checked on v1.5.7. yotthani's notes agree: a code review of 02.10.2026 puts `TickAgentsAndTeamsImp`,
`Team.Tick` and `Formation.Tick` on a task thread, a deep-probe run with 700 to 899 agents timed them there, and a profile put
the agent render items on about 13 workers (MithrilForge `docs/engine/perf.md`@ea7a7bfb lines 526-529, 540-552 and 645-650;
game version not stated in these lines, v1.5.3 by date).

What it means for TAOM:

- **`OnMissionTick` is on the critical path twice.** Every millisecond TAOM spends there is main-thread
  frame time, and it also delays the moment step 3 starts the parallel agent tick for that frame.
- **A slow agent tick shows up as main-thread waiting.** When step 4 of frame N outlasts the native work
  between the two frames, frame N+1's `WaitTickCompletion` sleeps in 1 ms steps until it finishes.
- **Timer resolution is 1 ms for the whole process.** [TAOM-verified, Ghidra] The engine's start-up
  function (`0x27A80`, called from `WotsMain`, `WotsMainNative` and `WotsMainNativeCoreCLR`) calls
  `timeBeginPeriod(1)` once (`0x27DAC`) and never in a mission. So `Sleep(1)` in `WaitTickCompletion`
  overshoots by about 1 to 2 ms at most, not by the 15.6 ms a default Windows timer would give.
- **The engine's threads.** [TAOM-verified, Ghidra] The job manager's constructor (`0x43680`) sets its
  thread cap (`+0xA4C`) to 4,096; the start-up function parses a `/maxThreadCount N` launch argument over
  it. Its start routine (`0x43D30`) then creates max(3, min(logical cores - 1, cap)) threads: `Main`, a
  dedicated `Render` thread, and `Worker 1` onward, which run `TWParallel.For` (a 32-thread CPU gets Main,
  Render and 29 workers). Separately it creates `BackWorker` threads for background jobs: logical cores
  divided by 4, clamped to between 2 and 4. On-demand loads (section 6) share those at most four
  background threads with other streaming work. `/maxThreadCount` can only lower the count; useful as an
  A/B variable, not a lever to ship.
- **The native `Mission.Tick` runs before the managed `Mission.OnTick`**: `MissionState.TickMissionAux` calls
  it first. Inside it, in order: the managed `OnPreTick` callback, the agent jobs (combat tick, AI, movement,
  the melee sweep), then the scene tick, which starts the particle simulation task, runs
  `ManagedScriptHolder.TickComponents` and the native scene objects on the main thread, and then **waits for
  the particle task**. In the profiled 500 against 500 battle that wait was 5.9 s of 45 s (about 2.7 ms a
  frame). (yotthani, MithrilForge `docs/perf-audit/particle-sim-wait.md` and
  `docs/perf-audit/profile_s3d_functions.md` section 3, decompile and profile v1.5.3; v1.5.4: not re-checked.)
- **The mission tick sets the physics rate itself, so that option is no lever in a battle.** [TAOM-verified, v1.5.7, Ghidra and
  capstone, 2026-12-03] `IMBMission.Tick` calls `0x5B0440`. At `0x5B04C5` to `0x5B0542` that function compares the physics step
  (1 / `physics_tick_rate`, the config field at `+0x2680`) with a step stored at `+0x80` of the object at `mission+0x18`. When the
  step is more than 2 % above or 1 % below it, the step moves by 1 % of the gap, and the new rate, held between 20 and 90, goes to the setter
  `0x4A8480`. The option Dynamic Physics Simulation Frame Rate (`PhysicsTickRate`, `IConfig.SetRGLConfig` case 0x4A) calls the
  same setter, so a player's value does not last in a battle. UNVERIFIED: what the stored step holds and who writes it.
- **Particle simulation has no visibility or distance gate.** Every active emitter is stepped every step;
  visibility, camera distance (emitter LOD) and the particle quality option gate only emission. Emitters are
  split across workers in chunks of 16, so one emitter holding most particles runs on one thread. The step is a
  fixed 1/60 s and the step count per frame is uncapped, so a hitch is followed by a particle-heavy frame (a
  0.5 s hitch means 30 steps at once; no cap in native code, and whether C# caps the frame time first is not
checked). (yotthani, MithrilForge `docs/perf-audit/particle-sim-wait.md`,
  decompile v1.5.3; v1.5.4: not re-checked.)
- **Later in the frame the main thread waits on particle render data**, which grows with the particle count
  (roughly 0.06 ms per 1,000 particles in one Black Gate run, an estimate from one battle). On the Black Gate
  ash that was about 2.7 ms of simulation plus about 7 ms of render data per frame. TAOM's case is #738.
  (yotthani, MithrilForge `docs/perf-audit/agent-render-items.md` sections 0 and 1.5, profile v1.5.3; v1.5.4:
  not re-checked.)
- **One emitter is TAOM_Map's `lotr_falling_ashes` prefab.** In yotthani's Black Gate census the emitter labelled
  `falling_leaves_b::leaves` held 64,800 particles after 30 s and about 100,000 from second 65, which is 96 to 97 %
  of all particles; the other 280 to 380 emitters together held about 3,000. The source is the TAOM_Map prefab
  `lotr_falling_ashes`, which overrides vanilla's `falling_leaves_b` effect: `emission_rate` 1000 per second,
  `particle_life` 100 s and `emit_box_size` 500 x 500 x 6 m, so 1000 x 100 = 100,000 particles at steady state over
  250,000 m2 (yotthani, MithrilForge `docs/engine/perf.md`@0a2f4761 lines 566-570 and 671-683, emitter census in
  game and prefab read, v1.5.3; v1.5.5: not re-checked).
- **About 88 % of that emitter's particles lie below the terrain.** The section heading says 88 % under the terrain.
  Its sampled rows show a near-constant 10,600 to 12,650 particles above the terrain whether the emitter held 17,500
  or 100,000, and at second 135 of the run 53,900 of 100,000 lay deeper than 20 m below it. yotthani reads that as
  particles that spawn at the ground, drift for some seconds and sink through it, about 12 s visible and 88 s
  invisible per particle, all of them still simulated and sorted (`perf.md` lines 725-741, sampled particle
  positions in game, v1.5.3; v1.5.5: not re-checked).
- **At 2 % emission the main fight went from 21.0 to 11.6 ms per frame (48 to 87 FPS).** Black Gate, the 700 to 899
  agent phase, `Mission.Tick` 3.7 ms lower and the time outside the managed points 4.8 ms lower. One run per state,
  and yotthani lists the caveats: a foreign load on one core at the start, and the reference run carried the limb-ray
  shadow test (`perf.md` lines 693-716, in game, v1.5.3; v1.5.5: not re-checked).
- **The engine lever is absent, so the fix is content.** One emitter's step runs on one thread, so chunking the
  particle step cannot help; yotthani names stepping inside one emitter as a native rebuild and not planned, and puts
  the lever in the TAOM_Map content (`perf.md` lines 571-576). TAOM's case is #738.
- **`mordor_ashes` is built the same way and is not used by name.** [TAOM-verified in the live TAOM_Map, 2026-11-13, text
  search] `Prefabs/mordor_environment.xml` line 226 defines `mordor_ashes` with `emission_rate` base 6000, `particle_life`
  base 5 bias 12 and `emit_box_size` 500 x 1000 x 60; a second copy sits in `Prefabs_Unused/`. No scene or prefab file under the live
  `Modules/TAOM_Map` other than those two places it (`Prefabs_Unused/_INVENTORY.md:385` is an inventory row), so no scene places it by name (scenes could embed it another way; binary scene data was not
  searched). yotthani's report on `lotr_falling_ashes` ends with this prefab as "not checked" (MithrilForge
  `docs/perf-audit/taom-reports.md`@ea7a7bfb lines 55-57: "We did not test whether a scene uses it or what it costs"). TAOM's
  arithmetic, unmeasured: 6000 per second times a life of 5 s is 30,000 particles alive, and up to about 102,000 if the bias
  adds 12 s to the life (reading base and bias that way is an assumption), the same order as the 100,000 of the Black Gate case.
  The particle rules above apply to any emitter that exists, seen or not, so check this prefab before a scene places it.
- **The three fps getters and the limiter and vsync reads.** [TAOM-verified, v1.5.5 client, 2026-10-16,
  Ghidra, `python tools/native_decompile.py --engine-method`] `IUtil.GetMainFps` (`0x513C50`) returns
  `DAT_180b2e020 / *(double *)(DAT_180d9a138 + 0xf8)`, one frame's main-thread busy seconds turned into a
  rate; `IUtil.GetFps` (`0x513BB0`) does the same over the field at `+0x270`; `IUtil.GetRendererFps`
  (`0x513BD0`) returns the double at `*(DAT_180d9e160 + 0x1560)` as is, an already windowed figure (frames
  over the summed render-thread busy spans, closed once a window reaches a second or more). The `+0xf8`
  writer is `FUN_18007dd60` (`0x7DD60`) and it stores the value only on the frame loop's rendering branch,
  so a frame that does not render leaves the last value in place. The render-thread span covers the
  per-view loop and `IDXGISwapChain::Present` (`FUN_1800909a0`, `0x909A0`), which is why vsync, a full GPU
  queue and a driver cap all read as render-thread busy time. The frame limiter's spin sits outside both
  spans, so neither figure includes it. `IConfig.GetRGLConfig` (`0x4A6840`) serves the options page's reads:
  case `0x19` is `NativeOptionsType.FrameLimiter` and `0x1a` is `VSync`, both ints in the config object
  (`DAT_180d9e1f0 + 0x1b90` and `+0x1ff0`); the limiter period is also written directly by other native code
  (1/30 s and 0.1 s constants among other sites), UNVERIFIED which of those can run in a mission.
  `IUtil.GetFrameLimiterWithSleep` is a three-byte stub at `0x28F10` in the client; the real code is in the
  dedicated server build, where `GetRendererFps` returns 0. The consumer is TAOM's `mainMs` and `renderMs`
  in [the heartbeat](../../features/mission-perf-heartbeat.md).

### Which thread runs your target

Decompile the caller chain up to the thread that invokes the target. `[MBCallback]` methods are entered
from native, and native decides the thread. Verified on v1.4.8, identical on v1.5.3 (#592, #595, #634):

| Runs on | Engine entry points reached from it |
|---|---|
| Main thread | `Mission.OnTick` -> every `MissionBehavior.OnMissionTick`, then LAST `TickAgentsAndTeamsAsync`; `OrderController` (player orders); `Mission.SpawnAgent` -> `OnAgentBuild`; `MissionAgentPanicHandler.OnPreMissionTick` -> `Mission.OnAgentFleeing`; views, UI and input after `Mission.OnTick` returns |
| Async AI thread (`Mission.TickAgentsAndTeams`, an `[MBCallback]`) | `Agent.Tick` -> `AgentComponent.OnTick` (vanilla's `CommonAIComponent.OnTick` -> `Panic` -> `Mission.OnAgentPanicked` -> every `MissionBehavior.OnAgentPanicked`, and `SetAlarmState`), `HumanAIComponent.OnTick` -> `Agent.UseGameObject` -> `Mission.OnObjectUsed`, and its `ItemPickupTick` -> `Agent.StopUsingGameObject` -> `Mission.OnObjectStoppedBeingUsed`, `TickAsAI`; `Team.Tick` -> `TeamAI` -> `Formation.SetMovementOrder` / `SetTargetFormation` (also the retreat branch for the PLAYER's team); `Formation.Tick`; `MBSubModuleBase.AfterAsyncTickTick` |
| TWParallel worker pool (`Mission.AgentTickMT`) | `Agent.TickParallel` -> `AgentComponent.OnTickParallel` (`CommonAIComponent.OnTickParallel` -> `Agent.StartFadingOut` for routers), `HumanAIComponent.ParallelUpdateFormationMovement` -> `Agent.GetBaseFormationFrame` -> `Formation.GetOrderPositionOfUnit` |
| **Either: native decides, and off-main is observed** | `Mission.OnAgentRemoved` (then `Agent.OnRemove` -> every `AgentComponent.OnAgentRemoved`), `OnAgentDeleted`, `OnAgentHit`, `OnAgentShootMissile`, `OnAgentDismount`, `Agent.OnAgentAlarmedStateChanged`. A v1.4.8 player log caught `OnAgentRemoved`, `OnAgentShootMissile`, `OnAgentDismount`, `OnAgentAlarmedStateChanged`, `OnObjectUsed` and `OnObjectStoppedBeingUsed` off the main thread (#634; the thread ids cannot say whether on the async tick thread or a pool worker). Vanilla's own handlers take no lock, so if they are safe native must serialise these with the agent tick rather than the main thread; nothing managed proves which |
| **Engine-declared multi-thread** (`[MBCallback(null, true)]`, v1.5.4) | `Mission.GetDefendCollisionResults` -> `MissionCombatMechanicsHelper.GetDefendCollisionResults` -> `DecideCrushedThrough` (TAOM: `TaomCombatMechanicsModel`, `TaomCustomBattleDamageModel`, so `RaceAbilityHooks.CrushVerdict`, `TroopRoleHooks.HoldBlock`, `TroopRoleHooks.FrenzyCrush` and `CombatMechanicsHooks.CrushThrough`, and in the campaign model only `CareerTroopHooks.ApplyCrushHold`, #769 E10: it reads `Origin.BattleCombatant`, reads the published passive snapshot (no lock since #1694) and, when the defender's leader holds a `TroopCrushHold` pip for its class, draws its own locked `System.Random`, never `MBRandom`; detail in career-system.md "Troop counters"); `Agent.GetWeaponInaccuracy`; `Agent.UpdateMountAgentCache`; `Mission.OnFixedTick`, `CanPhysicsCollideBetweenTwoEntities`, `MissileCalculatePassbySoundParametersCallbackMT`. Native calls the defend callback inside the parallel melee sweep (yotthani, decompile v1.5.3); no TAOM log has caught it off the main thread yet. The crush path's TAOM writes are the Troop Roles crush counters (`TroopRoleTelemetry.CountBlockHeld` and `CountFrenzyBreak`, `Interlocked`) and, from the career hold, the troop counter tally and the hook fault set under a lock; it is not read-only either: `CombatMechanicsHooks` draws `MBRandom.RandomFloat` (`Game.Current.RandomGenerator`, unsynchronized) on this multi-threaded callback. That is the campaign model's long-standing behaviour and, since #788, Custom Battle's too; two concurrent draws corrupt its XorShift state (reproduced on v1.5.5, 2026-10-15), so a new draw on this path uses its own locked generator |
| **Engine-declared single-thread** (`[MBCallback(null, false)]`, v1.5.7) | `Mission.MeleeHitCallback` -> `CalculateRemainingMomentum` and `DecideWeaponCollisionReaction` (TAOM: both damage models; creature cleave and Cleaving Blows). One TAOM run (20261101-112404, `FordsTowerHitPatch.cs:24-25`) traced 76 melee blows through `OnRegisterBlow`, all on the main thread, and yotthani's v1.5.3 decompile has the main thread call it serially after the sweep (`scripted-melee-strikes.md:92`); native promises nothing, so the Cleaving Blows chain counter takes a lock anyway. Pinned by `CleavingBlowWiringTests.MeleeHitCallback_IsDeclaredSingleThreaded` |

The frame order matters: `OnMissionTick` never overlaps the same frame's agent tick (the next frame's
`OnPreTick` waits in `WaitTickCompletion`), but everything on the main thread after `Mission.OnTick`
returns does, and `AfterAsyncTickTick` runs after `tickCompleted` is set, so it can overlap the next
frame's `OnMissionTick`. A stuck agent tick freezes the game with no exception; Patch91's
`[MissionStall]` line names the frame.

A patch on a target in the last four rows may run concurrently with the first row. Its shared state
takes a lock (`CavalryChargeService`, `TroopStanceManager` are the shape), or writes a concurrent collection
under that lock so a hot reader needs none (`FormationLayoutService.FindLaidOutFormation`), it
never registers a blow or spawns an agent, and a team filter is not a thread filter (Patch35 gated on
`PlayerTeam` and still ran on the async tick whenever that team's formations were AI-controlled). The
`??=` lazy-static pattern is tolerable there only for an idempotent resolve. A `MissionBehavior` or
`AgentComponent` callback is not main-thread by virtue of being a callback: every callback in the last
row can arrive off the main thread. A behavior or component that owns main-thread collections routes the write
through `DeferredCallbackQueue.RunOrDefer` (inline on the main thread, parked for the next
`OnMissionTick` anywhere else; `BehaviorTreeMissionLogic`, `BehaviorTreeAgentComponent` and
`MountDespawnMissionBehavior`, `CareerPerkMissionBehavior`, `WargMissionBehavior`, `SpatialGrid.Remove` are the
shape; #595, #634), or keeps the state behind a lock or in a concurrent collection when replay order does
not matter (`FieldCommissionMeritService.RegisterKill` locks because its map's insertion order breaks kill
ties; `SignatureAgentRoster` is a `ConcurrentDictionary`). Such a queue's owner marks the main thread itself (`MissionThreadGuard.MarkMainThread`
at the top of its `OnMissionTick`), and reports a parked callback at WARNING to the file log, never to an
on-screen logger: the report runs on the thread that raised the callback. A row in this table is a claim until a log line proves it:
the #595 audit trusted a "main thread" row for `OnAgentRemoved` that one player log falsified.

## 2. The managed runtime is the .NET Framework CLR

[TAOM-verified] The Steam game runs TaleWorlds' and TAOM's managed code on the **.NET Framework 4.x
desktop CLR**, not on Mono:

- `Bannerlord.exe` is a managed executable (it has a CLR header and imports nothing native). TAOM's
  Visual Studio launch profile starts it with the `managed-framework` debug engine
  (`Main/Properties/launchSettings.json`), which debugs the desktop CLR only.
- The launcher (`TaleWorlds.MountAndBlade.Launcher.exe`, also managed) runs the game in its own process:
  `TaleWorlds.MountAndBlade.Launcher.Library.Program.Main` calls
  `TaleWorlds.Starter.Library.Program.Main` once the player presses Play (v1.5.3 launcher `Program.cs`).
- Every `[MissionDiag] OS:` line logs `CLR: 4.0.30319.42000`, and `[MissionPerf]` lines show
  `gc1` above zero while `gc2` stays zero for a whole battle: the three-generation pattern of the
  desktop GC.
- `mono-2.0-sgen.dll` is imported by `TaleWorlds.Native.dll` for the native-hosted entry
  (`Bannerlord.Native.exe` calls `WotsMainNative`), and a .NET 6 CoreCLR runtime ships in
  `bin/Win64_Shipping_Client/Microsoft.NETCore.App/` for `WotsMainNativeCoreCLR`. The rgl log's
  "Mono Loading Step" lines appear in client sessions too and are not evidence of the runtime.

Consequences for TAOM code:

- **Allocation on the main thread costs gen0 collections, which pause every managed thread.** No
  `Bannerlord.exe.config` ships, so the GC runs with its defaults (workstation, concurrent). A 1,184-agent
  battle on 2026-09-29 logged `gc0=99 gc1=9` in its first five seconds (the spawn wave) and `gc0=5 gc1=0`
  per five seconds once steady.
- **Per-thread allocation can be measured.** [TAOM-verified] The machine's .NET Framework 4.8.1
  `mscorlib` has `GC.GetAllocatedBytesForCurrentThread()`. TAOM compiles against the net472 reference
  assemblies, which do not expose it, so bind it once by reflection and treat it as absent on older
  runtimes.
- Correction: `bannerlord-engine-and-toolchain.md` said "Mono (sgen GC)" until 2026-10-02.

## 3. Agent capacity

- **2,040 agents, unless Host Size Limit raises it.** [TAOM-verified, Ghidra] `IMBAgent.GetMaximumNumberOfAgents` (RVA `0x6E4FA0` on v1.5.3,
  `0x6E5EE0` on v1.5.6, re-resolved 2026-10-29; the 2026-10-02 audit did not name the build, and by this page's
  convention an unnamed offset is v1.5.3) is a six-byte function returning `0x7F8` on all three builds. [TAOM-verified, v1.5.7, `python tools/native_decompile.py` on the 14,219,104-byte
  client, Ghidra project key `Win64_Shipping_Client-27df81f6a94555be`] `IMBAgent.GetMaximumNumberOfAgents` is at RVA `0x6E7060`,
  size `0x6`, body `return 0x7f8;` (2,040). [yotthani] The limit is baked into `Mission`'s native layout: two
  embedded agent pools with element stride `0xC60` and 16-bit free lists; about 40 constants in 16
  functions and about 1,000 field offsets in 150 functions depend on it. The Host Size Limit setting (default Off)
  rewrites all of them in memory at the first main menu, 1,673 fields on v1.5.7, for up to 20,400 agents
  ([native-agent-capacity.md](../../features/native-agent-capacity.md); no battle above 2,040 has run yet). A table keyed
  by agent index therefore covers the raised count, not 2,040 or 2,048. [TAOM-verified] The `0xC60` stride and a 16-bit next-index list both appear in the native
  nearby-agent walk (section 4).
- **A full pool corrupts the mission.** [TAOM-verified, Ghidra, v1.5.6 project key
  `Win64_Shipping_Client-fa3eb85fcabc2e9e`; `python tools/native_decompile.py --rva 0x5C4E70`, then `--rva 0x5B9E10`]
  The slot search `FUN_1805c4e70` scans slots 0 to `0x7F7` and returns -1 when none is free. `FUN_1805b9e10`, which
  `IMBMission.CreateAgent` (`0x6F6120`) calls, does not test that result and writes through `index * 0xC60 + pool`. The
  pool starts at `mission + 0x2D50`, so slot -1 is `+0x20F0` to `+0x2D50`. That range covers three tree anchors and a mutex of the object embedded at `mission + 0x20` (its `+0x2B58`, `+0x2B88`, `+0x2BB8` and `+0x2BE8`).
  `Mission.SpawnAgent` has no managed check. Vanilla's reinforcements compare `AllAgents.Count` with `MaxNumberOfAgentsForMission` first (`MissionBattleSideSpawnContext.TryReinforcementSpawn`); the initial spawn reads no live count and relies on `_battleSize`, capped at `MaxNumberOfAgentsForMission / 2`.
  The two crew spawners call `CrewAgentBudget.HasRoom`, which answers for one slot. `CrewAgentBudgetTests` proves that every direct `Mission.SpawnAgent` caller also calls `HasRoom` in the same method, not that the call guards the spawn.
  The `SpawnTroop*` and `SpawnMonster` callers are not gated. CreatureBandits and BannerBearers replace a vanilla spawn; Fords of War and Long Defeat stay under the limit by their own caps (`fords_of_war/match.json`, `long_defeat/waves.json`, read 2026-11-09); the dev console has no total.
  A player's log (#1107) fits this: 800 spawns in one frame, 55 mumakil crews of 8, then a managed `AccessViolationException` on the next crew spawn. No log line prints the agent count, so 1,600 agents from 800 mounted troops is an inference.
  The process later died at `+0x5A63A0`, a tree walk in `FUN_1805a6340`, with fault address `0xFFFFFFFFFFFFFFFF`. Which tree it walked is UNVERIFIED: that bundle has no dump.
- **A third-party mod, "Limitless", claims to pass the cap with a native patch** [yotthani, MithrilForge `docs/engine/native.md`
  @ea7a7bfb lines 68-79 and `docs/engine/combat.md` lines 131-135; not verified: yotthani writes "Not verified by us, reported
  only as the mod's own claim"]. The claim is 7,272 simultaneous agents against a native ceiling of 32,760 (`32768 - 8`, a
  16-bit index, which is not a supported count). yotthani judges writing such a patch not worth it. By the maintainer's
  statement (Mike, 2026-11-13) its author is Bloc; TAOM has not examined the mod. yotthani's size estimate of the job, notes not
  in the repo (`docs/engine/crowd-rendering.md`@ea7a7bfb lines 282-285, estimate, nothing done): the `Mission` object is
  `0x1184B40` bytes with `Agent[2040]` at `+0x2D50` and an unused second pool behind it, about 400 same-length patch sites for
  4,080 agents and about 1,600 for more. Separately, `perf.md` line 2125 records a question that a colleague shows 8,000 against
  8,000 with a native patch; no text ties that colleague to this mod.
- **Every mount is an agent.** [yotthani, re-checked by the 2026-10-02 audit in the v1.5.3 decompile]
  `BannerlordConfig._battleSizes` is the fixed array {200, 300, 400, 500, 600, 800, 1000} and the menu
  value is an index; `DefaultBattleMissionAgentSpawnLogic` caps soldiers at
  `MaxNumberOfAgentsForMission / 2` because a mounted soldier takes two slots, riderless horses included.
  For TAOM, wargs, elk, mumakil and horses each hold a slot, and corpses hold theirs until deleted, so a
  creature-heavy battle reaches the cap with fewer combatants than the slider suggests.
- **Soldiers held in reserve near the limit hung the battle start** [yotthani, MithrilForge
  `docs/engine/for-taleworlds/bannerlord-engine-findings.html`@d09f44a4, section "Other native observations", game
  1.5.5 per the file header, "most timings were taken on 1.5.3 and 1.5.4", in-game observation, no native
  analysis]. The source says "battles hung in native code when soldiers were held in reserve near the limit: 1999 at
  once with 1 in reserve froze at the start, 1750 with 249 in reserve at the first losses. Without reserves 1500 and
  1750 ran through." UNVERIFIED by TAOM: the cause is not given and no native path was read. (TAOM's reading: these
  counts exceed the vanilla spawn cap of `MaxNumberOfAgentsForMission / 2` troops, so they come from a modded spawn
  path; TAOM has no grep hit for the case.)
- **Log volume at a mass spawn** [yotthani, same file and section, observation in one scene, build not stated for
  this item]: "At the start of one battle scene the engine wrote 242,272 lines (45.8 MB) of 'Possible spawn or
  teleport problem ... Too many physics contacts between agents' in one moment." The source gives no cause and no
  second scene. [yotthani]

## 4. Nearby-agent queries

[TAOM-verified, Ghidra: `IMBMission.GetNearbyAgentsAux`, RVA `0x6F70E0`; managed wrapper
`Mission.GetNearbyAgentsAux`, v1.5.3 `Mission.cs:2330-2352`]

- **It returns active humanoids only.** The native filter keeps an agent when
  `(flags & 0x800) != 0` and its state is `1` and it lies inside the radius. `0x800` is
  `AgentFlag.IsHumanoid` and `1` is `AgentState.Active` (`TaleWorlds.Core`). No mount (horse, warg, elk,
  mumak, any creature on a horse skeleton), no routed, unconscious or killed agent is ever returned,
  whatever `GetNearbyAgentsAuxType` the caller passes. yotthani measured the same from the other side
  (113,601 and 143,038 limb rays): every agent the engine's limb ray met that a 4 m list lacked was a
  fallen body or a mount.
- **40 per native call, under one global lock.** The native function returns at most 40 ids and keeps
  its scan cursor in a global, so the managed wrapper calls it in a loop of 40-blocks inside
  `lock (GetNearbyAgentsAuxLock)`, a static lock. Every caller on every thread serialises on it.
- **A grid up to 15 m, everything beyond.** A radius up to `15.0` (the float at RVA `0xB2E010`) queries
  the engine's spatial grid; a larger radius walks every agent slot in the mission. A per-agent query
  with a large radius is O(N) natively each time.

TAOM consequences: code that expects mounts or creatures from these queries (trample, engage gates)
never sees them; add `agent.MountAgent` yourself when a rider's mount matters, as DualWield does
[yotthani]. Keep radii at 15 m or below on per-agent paths, and do not call the query from worker
threads expecting parallelism.

## 5. Limb rays [yotthani]

`Mission.RayCastForClosestAgentsLimbs` (RVA `0x6F2D60` on v1.5.3, `0x6F2FF0` on v1.5.4 in TAOM's engine-method
map) costs about 65 to 78
microseconds per call with 1,600 agents, tests the limbs of only the agent whose origin is nearest among
those whose box the ray touches, and reports nothing if that agent's capsules are missed even when a body
further along is cut. Its agent loop has no early exit: every agent with visuals pays a root-bone
spinlock, a matrix inverse and a box test (about 50 ns each), whatever the ray's length, thickness or
excluded index, and no dead, mount or team filter applies. Of the chosen agent's capsules (at most 64)
the first hit in list order wins, not the nearest. Vanilla's only caller is
`MissionMainAgentInteractionComponent.FocusTick`, once per frame, to focus fallen bodies. (yotthani,
MithrilForge `docs/perf-audit/limb-ray-given-agent.md`, decompile v1.5.3; v1.5.4: the filter, the
first-hit rule and the 64-capsule buffer confirmed via native_decompile, the 50 ns and the caller not
re-checked.)

`RayCastForGivenAgentsLimbs` (`0x6F2BA0`; `0x6F2E30` on v1.5.4) is broken in the engine: its native
wrapper never calls the capsule builder (`0x681240`) that the closest variant calls, and reads the
capsule count from uninitialised stack, so its hit, distance and bone index are stack garbage. It never
null-checks the agent's visuals (`agent+0x880`) either, and vanilla never calls it. A garbage bone then
reaches `MBAgentVisuals.GetBoneTypeData`, which indexes `bone * 0x1B0` with no range check and reads
address 0 when the byte it finds is no known bone type: the likely site of the access violation in the damage
call (upstream did not isolate it, since DualWield catches every site in one handler).
(yotthani, MithrilForge `docs/perf-audit/limb-ray-given-agent.md`, decompile v1.5.3; v1.5.4: confirmed
via native_decompile, except "vanilla never calls it", not re-checked.) Budget the cost per call before
giving creature contact limb rays ([scripted-melee-strikes.md](../scripted-melee-strikes.md) section 9).

**On v1.5.5** [TAOM-verified, 2026-10-15, decompile and whole-body byte scan of the 14,212,960-byte client]:
`IMBMission.RayCastForClosestAgentsLimbs` is at `0x6F3520` (v1.5.5) and `IMBMission.RayCastForGivenAgentsLimbs` at
`0x6F3360` (v1.5.5). The given-agents wrapper still never calls the capsule builder: its calls go to `0x5D0620` and
`0x5C94A0` (v1.5.5), not to `0x681A00` (v1.5.5), the builder. The single-agent capsule test is `0x5C68A0` (v1.5.5).
The builder body is 265 bytes and the test 225, the two sizes yotthani's commit message gives. Each of the four bodies
is unique in the module, which is what lets a whole-body search find them on any build that keeps them.

**The one-agent route, shadow-tested** (yotthani, MithrilForge `docs/engine/perf.md`@0a2f4761 lines 493-507, 601-618
and 717-723; in game, Black Gate, v1.5.3): DualWield's shadow mode ran the single-agent route beside the engine's ray
and compared bone and distance without applying anything. Of 2,725 engine hits, 2,725 matched in both (tolerance
0.1 mm, largest deviation 0), at 5.8 us a call against about 78 us for the engine's search over all agents; the 5.8 us
includes building the capsules on every call. A later run, without rebuilding the marshalling buffer on each call,
measured about 1.1 us a cast, and 2,637 further hits on the same agent matched in bone and distance. yotthani's own
list of what was not checked stands: the negative case (a ray against an agent it does not hit) and the choice among
several candidates, because only the agent the engine had itself returned was compared.

**DualWield finds both functions by whole body** since `yotthani/bannerlord` commit `5dcf9b24` (2026-10-09), whose
message says they are the same in 1.5.5 as in 1.5.3 (265 and 225 bytes, one RIP-relative displacement differs) and
sit elsewhere. `HoN/DualWield/Core/OneAgentLimbRay.cs`@784fef93 lines 33-34 (header comment), 105-106 (`FindUnique`)
and 110 (log text "known from 1.5.3 to 1.5.5"); code read, v1.5.5. Its left-blade strike takes the route when the
DualWield setting `LimbRayMode` is 2 and the functions were found (`HoN/DualWield/Core/LeftBladeStrike.cs`@784fef93
lines 102 and 551); mode 1 only compares (line 564). The setting's default was not read.

**The focus ray's measured cost is unexplained** [inference from two figures]. yotthani measured vanilla's focus ray
at 218 to 296 us a call over three runs (`perf.md` line 67, v1.5.3) and about 390 us for the single focus ray (line
408, v1.5.3). The no-early-exit finding above gives 65 to 78 us a call whatever the ray's length. yotthani's own line
explains the larger figure by the focus ray reaching further (lines 408-409), which does not fit a loop with no early
exit. No TAOM measurement settles it.

## 6. Animation clip residency: on-demand clips lock, block and get evicted

[TAOM-verified, Ghidra, 2026-10-02] The whole chain, on the client binary:

| Piece | Where | What it does |
|---|---|---|
| Clip data record | initialiser `0x473090` | Stores the clip's Loading Type at `+0x194`. Type 0: the data pointer (`+0x88`) and size (`+0x80`) are set at once, no loader. Type 1: a short resident piece goes to `+0x90` and a loader callback (`+0x98`) is installed for the full data. Type 2: a loader callback is installed. Reader count `+0xD8`, state `+0xE0` (0 unloaded, 1 loading, 2 loaded; the initialiser stores 0 in both, so an on-demand clip starts unloaded), a mutex at `+0x130` and a condition variable at `+0xE8` |
| Acquire | `0x474140` | Type 0: returns the data pointer, nothing else. Type 1 or 2: marks the clip used (`0x473250` writes a `QueryPerformanceCounter` timestamp to `+0x84`); spins while the reader count is `-1` (being evicted), then raises it with a compare-and-swap loop; if the state is 0 it swaps it to 1 and starts the loader (`0x474660`); a type 1 clip sampled inside its resident short piece returns that piece; otherwise the calling thread locks the clip's mutex and **waits on its condition variable until the data is loaded**. The one-bone sampler (`0x473630`) always calls it with header-only off, so the pair is paid per bone sample, per clip, per agent (yotthani, MithrilForge `docs/perf-audit/clip-reader-lock.md`, decompile v1.5.3; v1.5.4: not re-checked) |
| Release | the accessors, for example `0x473320` and `0x4733A0` | Every read of a type 1 or 2 clip's data ends with an atomic decrement of the reader count; type 0 skips it. Atomic operations on `+0xD8` appear at 28 sites, among them one sampler function with eight (`0x49D960`). **Conflict, unresolved:** yotthani lists `0x473320` and `0x4733A0` as header-only reads (the bone count) that take no lock, which contradicts this row; yotthani's own address table adds "except mode 2" for them (MithrilForge `docs/perf-audit/clip-reader-lock.md`, decompile v1.5.3; v1.5.4: not re-checked) |
| Eviction | `0x21DEA0` | Drains a queue of loaded on-demand clips and sorts them. It measures the excess of the global loaded-bytes counter over **12,582,912 bytes (12 MiB, the float at `0xB2E2DC`, read by this function only)** once, at its start, then walks the sorted list from its end and frees clips in state 2 (loaded) whose reader count it can swap from 0 to `-1` (data freed, state back to 0, the counter lowered), until the bytes freed reach that excess or the list runs out. It never re-reads the counter, so clips in use and loads that land during the pass can leave the total above 12 MiB. Every return clears the pass flag `0xDABE44` |
| Probe | `IMBAnimation.IsAnyAnimationLoadingFromDisk` (`0x6EAAE0`, managed `MBAnimation.IsAnyAnimationLoadingFromDisk()`) | Walks the record pointer list at `0xDB00C8` from its start and returns true at the first record in state 1 (loading); when none is loading it reads every entry. It takes no lock and checks no thread: it takes the count once at entry from the list's end and begin pointers (`0xDB00D0`, `0xDB00C8`) and re-reads the begin pointer for every entry. Whether the engine can grow that list or free a record while a mission thread calls this was not traced (**UNVERIFIED**) |
| Load-time loaders | bulk `0x591390`, single `0x592400` | Read clip data at asset load ("Unable to read animation clip data for %s"); the bulk loader fans out jobs on the engine job manager and helps run them |

What it means:

- A clip at Loading Type 1 or 2 costs an atomic increment and decrement of one shared counter on every
  data access, which means per bone sample, per clip, per agent, so every sampling worker in the parallel
  agent tick contends on the same cache line for a popular clip. Each acquire also writes the timestamp at
  `+0x84`, in the same 64-byte line (`+0x80` to `+0xBF`) as the data pointer at `+0x88`, so every
  sampling worker invalidates the line the others read that pointer from. That the line is shared is read from
  the decompile (yotthani, MithrilForge `docs/perf-audit/clip-reader-lock.md`, decompile v1.5.3; v1.5.4: not
  re-checked). The drop in sampler time with type 0 clips is measured (the type 0 bullet below); the cache line as the
  cause of any excess over the lock itself is yotthani's reading, not a separate measurement.
- The first sample after a clip is unloaded **blocks that worker** until the clip has loaded. The
  parallel agent tick then finishes late, and the next frame's `WaitTickCompletion` (section 1) holds the
  main thread: a load shows up as a frame spike, not as a worker-only cost.
- On-demand clip data can grow to 15 MiB before a load sets the pass flag (below), and a pass frees
  only the excess over 12 MiB that it measured at its start. A battle whose working set of type 1 and 2
  clips is larger evicts clips nobody is reading at that moment and loads them again on their next use.
- Type 0 clips do none of this. [yotthani] In one profile of a 500 against 500 DualWield battle the
  acquire function took 8.3 s of exclusive CPU (2.6 %). That is the whole function over every clip in
  that profile; that most of it comes from DualWield's 292 mirror-pack clips, all at type 2, is very
  likely, not measured per clip (MithrilForge `docs/perf-audit/profile_s3d_functions.md` and
  `docs/perf-audit/clip-reader-lock.md`, decompile v1.5.3; v1.5.4: not re-checked). A second 45 s
  profile with a type 0 test pack, on another battle with the same troops, measured 0.14 s; its own
  author reads the two battles' totals as a direction only (MithrilForge `docs/engine/perf.md`).
  **The drop itself is measured; its cause is yotthani's reading.** Between the two Very Sleepy profiles of 45 s in
  the main fight (Black Gate, same troops, two battles, v1.5.3) the acquire function (`0x474140`) fell from 8.31 s
  to 0.14 s exclusive, and the one-bone sampler (`0x473630`) from 11.94 s to 3.67 s inclusive, a fall of 8.3 s.
  yotthani calls that more than the lock alone and attributes the excess to the shared timestamp and counter sitting
  in the data pointer's cache line; the lock's own fall is 8.2 s, so the margin is thin and rests on the cache-line
  reading. The FPS effect was not measured (profile runs without PerfProbe), and the busy-core and pose-evaluation
  totals come from the two different battles and read as direction only (`perf.md`@0a2f4761 lines 579-597, Very
  Sleepy, v1.5.3, direction only; v1.5.5: not re-checked).
- **[yotthani, decompile-verified and seen in game]** Resident clip data is shared through a cache
  (`0x5927B0`, table `0xDABE50`) keyed on `AnimationGUID ^ min(Source1, end) ^ (mode == 1)`, so a
  resident clone that keeps its template's guid and window plays the template's motion. The mode bit
  keeps type 0 and type 1 clips from ever sharing data; type 2 bypasses the cache (MithrilForge
  `docs/perf-audit/clip-reader-lock.md`, decompile v1.5.3; v1.5.4: not re-checked). Give each resident
  clone its own key before setting type 0.
- TAOM consequence: 24 of the 30 bound hill-troll release and blocked clips and the elephant's 8 attack
  clips sit at Loading Type 2 ([bannerlord-animation-system-map.md](../bannerlord-animation-system-map.md)),
  and vanilla ships hundreds of type 1 and 2 clips that TAOM battles also play: by name group, type 2
  holds 63 `release`, 102 `quick`, 44 `blocked` and 97 `conversation` clips, while every `run`, `crouch`,
  `defend`, `ready` and `strike` clip is type 0 (`walk` has one at type 2) (yotthani, MithrilForge
  `docs/perf-audit/clip-reader-lock.md`, package census v1.5.3; v1.5.4: not re-checked). Measure first: plan 028's
  profiler records the wait and agent-tick times of every hitch, and plan 041 adds an
  `IsAnyAnimationLoadingFromDisk` sample per frame, flagged on each hitch's `[HitchDetail]` line and taken
  in a prefix on `Mission.OnPreTick` before its `WaitTickCompletion`, so it can see a load still blocking
  the previous agent tick. Three levers follow from the result, all the maintainer's decision: set type 0
  on TAOM's hot battle clips (Armory data, with unique keys), raise the 12 MiB budget for the whole
  process (a guarded four-byte native patch), or patch the native sampler to count readers once per clip
  (in `0x472660`) instead of once per bone, the only lever that reaches vanilla's own type 1 and 2 clips
  (yotthani, MithrilForge `docs/perf-audit/clip-reader-lock.md`, decompile v1.5.3; v1.5.4: not
  re-checked).
- **[TAOM-verified, Ghidra and a disp32 scan, 2026-10-02]** Among rip-relative references, the counter
  at `0xDABE40` is written only by `lock xadd` at `0x591319` (in `0x5911A0`, adding a clip's size field
  `+0x80` after a load) and at `0x21E0EF` (the eviction pass, adding the negated freed bytes), and read
  at `0x21E00F` (the eviction pass) and `0x830A3` (in `0x82BE0`, as a float). After its add, `0x5911A0`
  compares the total with `0xF00000` (15 MiB, at `0x591327`) and above it sets a once-flag
  (`0xDABE44`) with `lock cmpxchg` and hands an object to `0x44400`; that this schedules the eviction
  pass is an inference, not traced, though the pass clears the same flag at every return. The
  `[AnimMem]` probe logs that counter against the budget once a second, locating both by signature,
  never by offset ([mission-perf-heartbeat.md](../../features/mission-perf-heartbeat.md)). That is an
  occupancy snapshot, not a timer of loads. It shows pressure on the budget. It does not show a clip's
  first load, which blocks the worker that samples it whatever the total (the Acquire row: a clip in
  state 0 is loaded on its first use), and its loading flag is read in `OnMissionTick`, after the
  previous parallel agent tick has finished (section 1), so a load that delayed that tick has already
  ended. A low total therefore does not rule out setting type 0 on hot clips.

## 7. Asset facts from the Modding Kit [yotthani]

Read by yotthani from the 1.5.3 Kit in Ghidra and checked against shipped data. Bullets marked
TAOM-verified were re-derived by TAOM; the rest are not yet.

- **Texture format follows the name suffix.** [TAOM-verified, Ghidra on the Kit's editor
  `TaleWorlds.Native.dll`, project `Win64_Shipping_wEditor-85c4d16945700701`] The image compiler
  (`rglResource_compiler::Image_compiler`, RVA `0x465570`) classifies a texture by the end of its name:
  `_atlas` (string at `0x13BC7B0`), `_d`, `_s`, `_n` (`0x13B9E9C`), `_h`, or none; an `_n` texture is
  normalised first. The compressor (`0x46A4B0`, NVIDIA Texture Tools) then picks DXT1 (DXT5 when the
  texture has alpha) for `_d`, `_s` and unsuffixed names, BC5 for `_n`, BC4 for `_h`, BC7 for `_atlas`,
  and BC6 for HDR. So an `_atlas` texture costs twice an opaque `_d` one (BC7 against DXT1), and a
  normal map not named `_n` loses BC5. Mips are generated to 1x1 (`0x468ED0`) [yotthani: Kaiser filter].
- **Texture flags** include `dont_degrade` (0x2), `dont_compress` (0x20) and `dont_delay_loading` (0x80);
  what the last two change at runtime is not reversed.
- **Module textures are not virtual-textured** (an assumption: the publish step's Granite tiler needs a
  file the Kit does not ship), so every module texture keeps its full mip chain in its package, where
  vanilla keeps only a 512 px mip tail and streams the rest.
- **Metamesh visible distance** defaults to `FLT_MAX` on a Kit import; shipped small props use 20 to 50 m,
  baskets 100 to 200, map icons 200.
- **Map icon visible distance: open conflict.** Kysaro's map-icon research reads the native `map_castle_a`,
  `map_castle_d` and `map_town_a` metameshes as one LOD with visible distance `FLT_MAX` (Meta Mesh Editor, 2026-10-24,
  his note `map-icons/project_map_icons_research.md`; see [map-icons.md](../../kitbash/map-icons.md)). That disagrees
  with "map icons 200" above. Neither figure was measured on v1.5.7 by TAOM.
- **Particle emitters** carry a min and max config that bound the Particle Detail option; an emitter is
  created only inside its bounds. That and the other gates act on creation and emission only: a created
  emitter is simulated every step, seen or not (section 1; yotthani, MithrilForge
  `docs/perf-audit/particle-sim-wait.md` section 5, decompile v1.5.3; v1.5.4: not re-checked).
- **Mesh edit data ships, and the client reads it only on demand.** [TAOM-verified, Ghidra on the
  v1.5.3 shipping `TaleWorlds.Native.dll`] Every metamesh in a package carries two segments: render
  buffers (segment type `97f81dbb...`, the GUID at RVA `0xAE3D78`) and edit data (`5f98413d...`, at
  `0xAE3D50`). Vanilla packs both too: Native's 151 packages hold 8,567 MB of edit data against 8,107 MB
  of render buffers (decompressed sizes). The mesh loader (`0x66700`) reads only the render buffers ("Cannot read render
  buffers of mesh %s"). Edit data is read by exactly two functions: "ensure edit data" (`0x68D30`, a
  synchronous read, or a copy from a mesh sharing the geometry, or "Generating edit data from buffers,
  this may cause a performance hit" for a mesh with no package) and an asynchronous request manager
  (`0x181CD0`). Their callers are face and body generation (`produce_vertex_map_from_mesh`,
  `face_base_mesh`, `deform_keys`, skin loading), a tableau path, the managed mesh-edit operations
  (`IManagedMeshEditOperations`, the static mesh edit lock) and mesh batching (`IMetaMesh.BatchMultiMeshes`
  and `BatchMultiMeshesMultiple`). The base game calls the second one for crafted weapons: `CraftedDataView` joins the pieces
  of a weapon and of its holster with it (v1.5.7, `CraftedDataView.cs:160` and `:260`). No TAOM code calls either. So a static
  scenery mesh's edit data stays on disk in play. TAOM's own `LockEditDataWrite` users (`BorderRenderAdapter`,
  `RoadMeshAttacher`) build new meshes and read no package data.
- **UI sprite categories marked `AlwaysLoad` stay resident; undeclared sheets never load.**
  [TAOM-verified, v1.5.3 managed decompile] `SpriteData.Load` loads every `AlwaysLoad` category at once
  (`SpriteData.cs:205-208`), a category requests sheets 1 to `SpriteSheetCount` and no others
  (`SpriteCategory.cs:56-58`), and each sheet is pinned with `SetTextureAsAlwaysValid` and
  `PreloadTexture` (`TwoDimensionEngineResourceContext.cs:8-19`). A sheet's format is whatever its Kit
  texture asset says, so an uncompressed 4096 px sheet costs 64 MB pinned (85 MB with mips).
- **The client never cooks package physics shapes**; it reads their stored cook data.
- **A refused convex point set leaves no dynamic form.** The Kit cooks each convex mesh in all eight mirror variants;
  a point set PhysX refuses (a single triangle, or a slanted flat quad: "points appear to be coplanar") in any one of
  them leaves the shape without a dynamic cook (`hasDynamic = 0`), which yotthani counts at 23 shapes of Native; an
  axis-aligned flat quad is blown up to a thin box and cooks (yotthani, MithrilForge `docs/engine/modding-kit.md`
  @0a2f4761 lines 1585-1594, Kit decompile 1.5.3 and shipped data).
- **A dynamic cook holds 8 mirror variants of every convex mesh.** The layout has no variant count: 8 variant
  offsets, then 8 variants of every convex mesh, one per sign combination of the entity's scale, and the client picks
  index `4*(scale.x >= 0) + 2*(scale.y >= 0) + (scale.z >= 0)` (the client's loader `0x180362f30`, in the 1.5.3 client
  `TaleWorlds.Native.dll` that yotthani analysed beside the Kit; not re-checked on v1.5.5, where that address falls
  inside another function) because PhysX cannot take a negative scale. A shape may also have no dynamic form at all
  (`hasDynamic = 0`), so a tool that builds shapes outside the Kit writes either nothing or all 8 (TAOM's reading of
  the layout). They are re-cooked from mirrored points, not bit-flipped copies: 365 variant pairs
  differ in size (`modding-kit.md`@0a2f4761 lines 1557-1573, Kit decompile 1.5.3, byte-exact on 3,240 shapes; Kit
  1.5.5: not re-checked).

## 8. Campaign map [yotthani]

Vanilla updates every settlement nameplate each frame on worker threads (`UpdateNameplateMT` ->
`RefreshDynamicProperties(forceUpdate: false)`); only the rare forced refresh runs on the main thread. A
patch there runs per settlement per frame off the main thread. In 1.5.x a settlement's visibility is a
flag set on events, no longer recomputed every tick.

## 9. What an agent read costs [yotthani]

(MithrilForge `docs/perf-audit/dw-left-strike-cost.md` and `docs/perf-audit/profile_s3d_functions.md`, v1.5.3
managed decompile and profile; v1.5.4: not re-checked.)

- **Plain pointer reads, no engine call:** `Agent.Position`, `IsActive()`, `State`, `IsHuman`, `Controller`,
  `GetPrimaryWieldedItemIndex` and `GetOffhandWieldedItemIndex`, `WieldedWeapon`, `GetCurrentAction(channel)`,
  `MountAgent`, `Health` and `Index` read through pointers cached at agent creation (`AgentHelper`).
- **Engine calls:** `GetCurrentActionType`, `GetCurrentActionProgress`, `LookDirection`, `Frame`, `Velocity`
  (two calls), `IsEnemyOf`, `GetEyeGlobalPosition`, `MBAgentVisuals.GetSkeleton`, `Skeleton.GetBoneEntitialFrame`,
  `Mission.GetNearbyAgents` (section 4) and the raycasts (section 5).
- **Costs, derived from one measurement line, not timed per call:** a simple engine call about 0.1 to 0.4 µs;
  `GetSkeleton` about 1.5 to 2 µs, because each call builds a new `Skeleton` wrapper with a finalizer, a lock and
  a `GCHandle`. One melee hit through vanilla's `MeleeHitCallback` chain costs about 128 µs, most of it vanilla's
  own hit handling and every mod's `OnAgentHit` (that split is estimated).
- **Engine calls inside loops in TAOM's own mission code** [yotthani's IL scan of TAOM.dll for game 1.5.3 (the TAOM build is not stated in the scan files) found four
  `interop_in_loop` sites in three methods, three reached from `OnMissionTick` and one from `BoneCheck.Tick`: MithrilForge `docs/perf-audit/scan/1.5.3-il.md`@ea7a7bfb lines 11-12 and
  `docs/engine/perf.md` lines 187-211; a static scan, no cost measured; the scan's own check on a sample was 20 of 20 true
  positives, with blind spots for lambdas one level deep, missing PDB lines and reflection]. [TAOM-verified, current trunk,
  code read] Hot while active: `BoneCheck.Tick` runs every frame per live check until its `_maxDuration`, with
  `GetBoneEntitialFrameWithIndex` per tracked attacker bone and per bone of every target skeleton
  (`AdvancedCombat/BoneCheck.cs:37-50, 91-98, 164-171`; made at `AgentAdapter.cs:214`), and SmartCavalryAI's
  `ApplyCollisionAvoidance` runs every frame for each mounted agent of a player-commanded cavalry formation in field battles
  when the feature and `AvoidFriendlies` are on (`SmartCavalryAIMissionBehavior.cs:60-97, 103-130`; `SetMovementDirection` only
  when friendly infantry is near). Cold: `MissionDiagnosticBehavior.CaptureActionSetsFromAgents` runs only in a 5 s window at
  mission start and reads names only for an unseen action-set, race and sex key (`:44-50, 85-91`). None was timed.
- **`Mission.FindAgentWithIndex` is O(1)** natively (an index check and a handle read) and drew 0 samples in the
  profile.
- **Where busy CPU goes** in that 500 against 500 battle (82 % of it native): about 60 % presentation (agent render items 18.6 %,
  render commands 15.2 %, skeleton and animation 15.1 %, particles 8.0 %, culling 2.8 %), against agent AI 4.2 %,
  movement and physics 6.4 % and the melee sweep 1.2 %. These are CPU shares, not frame-time shares.
- **Pausing the AI of soldiers with no enemy nearby gave no frame gain.** yotthani's crowd-lab "sleep" mode pauses
  (`SetIsAIPaused`) every AI soldier with no enemy in its own or a neighbouring cell, redone four times a second
  (`yotthani/bannerlord` `HoN/PerfProbe/Integration/CrowdProxy.cs`@784fef93 lines 1163-1198); its commit `44afb243`
  (2026-10-09) is titled "(measured: no gain)" and records no figures. Engine version 1.5.4 or 1.5.5 (the commit
  date is the day TAOM moved to v1.5.5; the source does not say which); the mod list is not stated.
- **The figures behind "no gain", 2,000 standing soldiers in view** [yotthani, MithrilForge `docs/engine/crowd-rendering.md`
  @ea7a7bfb lines 28-37 and 11-13, measured in game 1.5.5 with TAOM 2.0.34, 2560x1080, one PC (Core Ultra 7 265KF, RTX 5070 Ti);
  the run logs `run10_cost_breakdown.log` and `run11_melee_sleep.log` are not in that repo]: all real 15.5 ms a frame, all AI
  paused 15.3 ms, all hidden (`SetRenderCheckEnabled(false)` plus `AgentVisuals.SetVisible(false)`) 6.6 ms. Drawing plus
  animation is about 9 ms per 2,000 and the simulation base about 1.25 ms per 1,000; in a melee the AI is about 1 ms of 18.
  Pausing the AI and "sleeping" soldiers buy nothing measurable, and hiding is the lever. Per-figure draw costs are in
  [agent-spawn-and-render-pipeline.md](agent-spawn-and-render-pipeline.md) ("Cost per 1000 figures"). Not re-measured by TAOM.

The reverse case, a perf change costed by call names instead of bodies, is the lesson "A perf commit's win names
the cost it removes" in [adapters-taleworlds-api.md](../../reviews/lessons/adapters-taleworlds-api.md).

## 10. The per-frame skeleton buffer (v1.5.4)

[TAOM-verified, 2026-10-08, on the v1.5.4 binary: 14,209,888 bytes, Ghidra project key
`Win64_Shipping_Client-1e6f5ef562cd2010`; `python tools/native_decompile.py --rva 0x69D1C`, function
`FUN_180069aa0`, entry `0x69AA0`]

- **Layout.** Two buffers of `0x128` bytes start at `[0xD9D160] + 0x9D0`; the int at `[0xD9D160] + 0xC20`
  picks the current one. Each holds a fill counter at `+0x0`, 32 block pointers at `+0x8` and 32 "block ready"
  bytes at `+0x108` (0 means ready). A block is `0x2000` bytes, 2,048 four-byte entries, allocated on first
  use, so a buffer holds 65,536 entries.
- **No bounds check.** Each skeleton drawn reserves its entries with one locked add on the fill counter (RVA
  `0x69D1C`). The count is read per skeleton from a byte (`movsx rbx, byte [rdi+0x44]` at `0x69B21`). The block
  index is `fill >> 11`, and nothing compares it with 32.
- **What happens past the end.** Block 32's pointer slot is the first eight ready bytes. When they are all 0,
  the thread allocates a block and writes its pointer over them, and every thread that waits for one of those
  bytes spins for ever in `movzx eax, byte [rbx]; test al, al; jnz`: at RVA `0x69DA4` to `0x69DAA`, or at
  `0x69D90` to `0x69D96` for a thread that lost the race to allocate the block. The battle stands still and the
  function logs nothing: a hang, not a crash (`/native-crash-triage` Phase 2b). yotthani saw several cores stay
  busy.
- **One site.** Of the 210 RIP-relative references to the global `0xD9D160` in `.text`, one has `+0x9D0` within
  40 bytes: the load at `0x69CE1` in the same function (count re-taken by the 2026-10-08 review with a capstone
  sweep and a raw displacement scan; `tools/native_sig_author.py xref` sees only the first 2.8 % of `.text`).
- **A second pool, the same flaw.** Earlier in the same function (RVA `0x69AD5`) the engine loads the same global,
  adds `0xC28` and picks one of two more `0x128`-byte buffers by the int at `+0x250`, then reserves through
  `FUN_18006af30`: `lock xadd` at `0x6AF58`, block index `fill >> 13`, blocks of `0x80000` bytes, 32 block pointers
  at `+0x8` and ready bytes at `+0x108`, so 262,144 entries. It compares only the first and the last block it
  needs, never against 32, and its waiting threads spin at `0x6AFD7` to `0x6AFDD` and `0x6AFF0` to `0x6AFF6`. A
  skeleton without a remap table (`cmp qword [rdi+0x10], 0` at `0x69B16`) reserves only from this pool and skips
  the first. Three other functions reserve in the same pool through `FUN_18006af30` (calls at `0x341878`,
  `0x341907` and `0x49EDC8`, each with a count from a byte at `+0x20` of its object), so a guard inside it bounds
  all four callers. Which pool fills first in a battle is unmeasured.
- [yotthani, MithrilForge `docs/engine/native.md` at `4fab7e19`, measured on v1.5.4] A vanilla human
  skeleton takes 28 entries of the first pool, so about 2,340 such skeletons in view fill it. Skeletons per unit: a foot soldier 1, an archer about
  1.5, a spider mount 1 more, horses, wargs and the mumak 0 (a mumak brings eight crew), a siege about 200
  more, close melee near the camera 300 to 450 more. Reproduced: 1,501 agents ran; 1,751 hung in 1 of 3 runs
  at the first clash; 2,001 hung in 3 of 3 at the start.
- **The same design in at least nine more pools.** The global is the engine's per-frame allocator, and every pool
  found in it so far has this layout: a fill counter, a table of block pointers, one ready byte per block, and two
  such buffers picked by an int after them. A raw scan of the 208 `mov r64, [rip+disp]` loads of `0xD9D160` for an
  `add reg, imm32` and a locked add within 160 bytes finds the eleven below (the ready-byte offset gives the table
  size, the shift the block size). In each, the 70 instructions after the locked add hold no compare of the block
  index with the table size (capstone, 2026-10-08). A pool reserved only through a shared function, as pools 2 and 3
  are, shows in this scan only by its load, so the list may be incomplete.

  | Offset | Blocks x entries | Entries | Locked add | Where |
  |---|---|---|---|---|
  | `+0xB8` | 128 x 2,048 | 262,144 | `0x6B058`, in `FUN_18006b030` | the same draw path: `FUN_1800619c0` calls `FUN_180069020`, which reserves here twice, for an object with flag `0x800` at `+0x100`; the count is the length of a list at the object's `+0x2c8`; spins at `0x6B0E0` to `0x6B0E6` and `0x6B131` to `0x6B137` |
  | `+0x9D0` | 32 x 2,048 | 65,536 | `0x69D1C` | pool 1, guarded |
  | `+0xC28` | 32 x 8,192 | 262,144 | `0x6AF58`, in `FUN_18006af30` | pool 2, guarded |
  | `+0x1A68` | 128 x 16,384 | 2,097,152 | `0x30E3EA` | not traced |
  | `+0x3D88` | 128 x 16 | 2,048 | `0xC96F6` | not traced |
  | `+0x46A0` | 2,048 x 512 | 1,048,576 | `0xC9AC6` | not traced |
  | `+0xD6B8` | 256 x 512 | 131,072 | `0x61AF6`, inline in `FUN_1800619c0` | the same draw path: one entry per object per frame, after the call to `FUN_180063390`, whose tail jump at `0x63757` enters the function of pools 1 and 2; spins at `0x61B60` to `0x61B66` and `0x61B82` to `0x61B88` |
  | `+0xE8D0` | 8 x 512 | 4,096 | `0xC9C07` | not traced |
  | `+0xE978` | 128 x 512 | 65,536 | `0x26FA8E` | not traced |
  | `+0xF290` | 8 x 512 | 4,096 | `0x3F2F1F` | not traced |
  | `+0xF338` | 16 x 512 | 8,192 | `0xC9D41` | not traced |

  TAOM guards only the two that skeletons fill. yotthani's 2,001-agent battle ran through with only the first pool
  guarded, so in that battle none of the others reached its end; how close they came is unmeasured. A guard for
  another pool waits for a measurement (issue draft 9 of
  [adopt-yotthani-2026-10-08.md](../../reviews/adopt-yotthani-2026-10-08.md)).
- [yotthani, MithrilForge `docs/engine/for-taleworlds/bannerlord-engine-findings.html`@d09f44a4, section "Skeleton
  frame buffer overflows without a check", suggestion paragraph, code reading plus measurement, game 1.5.5 per the
  header] "The same chunked-allocator template is inlined at ~20 other places with other buffers; we did not check
  those for the same missing check." So the table above is the pools TAOM traced, not a count of every site, and
  about 20 further sites are unexamined by yotthani and by TAOM. UNVERIFIED.

- **On v1.5.5** [TAOM-verified, 2026-10-15: the 14,212,960-byte client's row in
  `SkeletonBufferInstalledBinaryTests.KnownBuilds` and TAOM's own first-start log]: watch load `0x6A1A1`, global
  `0xD9E160`, pool-1 guard site `0x6A1D4`, pool-2 load `0x69F95` and pool-2 guard site `0x6B410`, all v1.5.5. The log
  of that start (`taom_debug_2026-10-15_12-45-22.log` lines 40-41) reads `[SkeletonBuffer] guard ON pool 1:
  site=0x6A1D4 resume=0x6A1E1 ... scanMs=174.3` and `guard ON pool 2: site=0x6B410 resume=0x6B41D ...`, so both
  patterns matched exactly once on v1.5.5. The offsets in the table above are v1.5.4 and were not re-derived on v1.5.5. `KnownBuilds` also holds a v1.5.6 row (14,215,008 bytes): the same watch and guard sites as v1.5.5, the global at `0xD9F160`.
- [yotthani, MithrilForge `docs/engine/perf.md`@0a2f4761 lines 2090-2101, 2560 x 1080, V-Sync off, v1.5.4, measured
  with TAOM's mod list ("TAOM-Liste"; the TAOM version is not stated there)] The first seconds after deployment, about
  7 s, are the slowest phase (51 to 57 FPS against 80 at 1,751 agents, about 1.6 times slower overall), which
  coincides with the buffer's highest fill; yotthani lists the native cause of the slow first seconds as open (line
  2114). Character Detail "very low" showed no peak at the clash in one run. Ragdolls and corpses, two separate
  settings, did not move the skeleton buffer's peak fill in the field battle.
- [yotthani, MithrilForge `docs/engine/perf.md`@ea7a7bfb lines 2128-2137, measured on 08.10.2026 (game version not stated in these lines; the game ran 1.5.4 from 05.10., line 1778) at 2560x1080, V-Sync
  off, with TAOM's mod list, one to three runs per size] The largest battles measured: 1,501 agents 84 to 89 FPS (11.5 ms),
  1,751 agents 79 to 86 FPS, 2,001 agents 57 to 73 FPS at the start and 76 FPS median. The first seconds after deployment
  were the slowest at every size (51 to 57 FPS at 1,751); the native cause is listed open (lines 2156-2157), and a Very Sleepy
  capture of that phase cannot be read without a comparison capture. Nothing above 2,001 agents was measured. Before `frame-buffer-guard`, 1,751 agents hung in one of three runs at the clash and 2,001 hung three times at the start (lines 2138-2143). TAOM has not
  looked for the drop in its own heartbeat; the first 7 s of a 1,000-soldier fight is the free check.
- [yotthani, `yotthani/bannerlord` `HoN/PerfProbe/Integration/CrowdProxy.cs`@784fef93 lines 418-421, commit `44d89f49`,
  seen in game 2026-10-12 with 2,000 soldiers, game 1.5.5 by the date, mod list not stated] Above 2,340 skeletons in
  view, with VanillaTuning's guard in place (the source says "the guard of VanillaTuning"; that guard patches the first pool only, `HoN/VanillaTuning/Integration/FrameBufferGuardPatch.cs`@784fef93 line 34; whether TAOM's second-pool guard also ran is not stated), armour flickers and pieces of it hang in the air; the
  guard only keeps the battle from freezing.

TAOM consequence: battles above the menu's 1,000 soldiers (another mod's battle size) and large sieges with
melee near the camera can reach the limit. TAOM guards and watches the two skeleton pools: see
[skeleton-buffer-guard.md](../../features/skeleton-buffer-guard.md) (the decision is item 2 of
[adopt-yotthani-2026-10-08.md](../../reviews/adopt-yotthani-2026-10-08.md)).

## 11. Execution scene and battle gore crashes (Kysaro, KysaroMod, 2026-11-09)

Kysaro measured these (his note `gameplay/project_kysaro_gore.md`, 2026-11-09), unverified in TAOM.

- **The `scn_execution_notification` scene needs a physics world for blood emitters.** Native blood particle emitters
  with `enable_collision` crashed `TaleWorlds.Native` there until a postfix on `SceneNotificationData.SceneProperties`
  called `InitializePhysics` for that scene. That was the real cause of what he first logged as a "particles crash".
  His earlier suspects were runtime particle creation and `GameEntity.CreateEmpty` inside the scene; a later entry
  records that prefabs spawned with `GameEntity.Instantiate` render there, because the scene file already holds a
  `particle_system_instanced_component`. Treat "particles or `CreateEmpty` crash" as superseded by the physics-world cause.
- **Severed-head `AgentVisuals` must be reset in a `Mission.EndMissionInternal` prefix.** Reset only in
  `OnRemoveBehavior`, every battle with a beheading crashed on exit (an MSVCP140 access violation right after
  "MissionScreen-OnDeactivate"). His Harmony prefix on `Mission.EndMissionInternal` cleans heads, stumps and blood first.
  Custom Battle tests missed it because they end with `QuitGame` and never close a mission normally.

## 12. The GPU side (v1.5.7)

[TAOM-verified, 2026-12-02, Ghidra and a capstone trace on the 14,219,104-byte client, project key
`Win64_Shipping_Client-27df81f6a94555be`; the study is [engine-modernization-2026-12-02.md](../../reviews/engine-modernization-2026-12-02.md)]

- **Device.** `D3D11CreateDevice` at `0x8F533` with flags 0 and feature levels 11_1 and 11_0. The engine then calls
  `IDXGIDevice1::SetMaximumFrameLatency(1)`: one queued frame, low input delay, and no slack between the CPU and the GPU.
- **Submission.** The context pointer sits at `+0x8420` of one wrapper object. The trace found draw, instanced, indirect and compute
  calls on it and no `FinishCommandList` or `ExecuteCommandList`. A linear trace can miss a site.
- **Equal pieces of different soldiers can share one draw.** [read in code, 2026-12-03] The sort key of a render item (`0xD0D90`) holds
  the id of its base mesh (`+0x2F4`, written in `0x321440` from the mesh it was copied from), so equal pieces stand side by side after
  the sort. `0xD7350` then walks the list: neighbours with the same key, the same 16 entries at `+0xB8` of the material and the same
  material flags become one item with their count at `+0x2D8` and flag 0x80, and the others leave the list. The draw function around
  `0xD4B0A` passes that count as the number of instances. Only items with flag 0x800 take part; `0x321440` sets it mainly for shaders
  with bit 30 (a second condition was not traced). That bit 30 is the engine's `use_dynamic_instancing` is an inference from the order
  of its flag names. UNVERIFIED: that the armour shaders carry the bit in a running game. The join comes after each soldier's
  items are made, so it does not lower the number of items that the workers prepare.
- **GPU particles.** A prefab component `<gpu_particle asset="{guid}"/>` runs the simulation in compute shaders
  (`Shaders/Sources/gpuparticle_*.rs`). Vanilla's `rain_prefab_entity` uses it. The pool holds `0x80000` (524,288) particles of `0x50` bytes
  (`0xED430`). Particles off the screen still simulate. Emission is a box, sphere or disc, never the terrain.
- **Streamed textures.** The Granite GPU cache is 312, 156 or 78 MB for each tile set at `texture_budget` 3, 2 and below, times a
  layer weight (`0x17EA10`).
- **Empty native method.** `IMBAgentVisuals.BatchLastLodMeshes`, which `Mission.BuildAgent` calls for each agent, resolves to a 3-byte stub
  (`0x28B70`): this build merges no far-LOD meshes there.

## How to re-verify

| Claim | Command |
|---|---|
| A native method's body | `python tools/native_decompile.py --engine-method IMBMission.GetNearbyAgentsAux` |
| A native function by address | `python tools/native_decompile.py --rva 0x27DAC --callers 1` |
| The skeleton buffer's reservation (section 10) | `python tools/native_decompile.py --rva 0x69D1C`; the second pool's `--rva 0x6AF58`; any other pool's, `--rva` of its locked add in the table |
| The limb-ray entries on v1.5.5 (section 5) | `python tools/native_decompile.py --engine-method IMBMission.RayCastForClosestAgentsLimbs`, and `...RayCastForGivenAgentsLimbs` (it calls `0x5D0620` and `0x5C94A0`, never `0x681A00`) |
| The single-agent route's two functions on v1.5.5 (section 5) | `python tools/native_decompile.py --rva 0x681A00` (capsule builder, size `0x109`) and `--rva 0x5C68A0` (capsule test, size `0xE1`) |
| The skeleton buffer's guard sites on v1.5.5 (section 10) | `python tools/native_decompile.py --rva 0x6A1D4` (pool 1) and `--rva 0x6B410` (pool 2), both v1.5.5 addresses |
| An import's callers | the IAT slot from `pefile`, then `python tools/native_sig_author.py xref <slot rva>` (it sweeps `.text` once with capstone and stops at the first byte it cannot decode, 2.8 % in on v1.5.4: treat a short list as incomplete) |
| The physics rate in the mission tick (section 1), v1.5.7 | `python tools/native_decompile.py --rva 0x5B0440` (the first block) and `--rva 0x4A8480` |
| The joined draws (section 12), v1.5.7 | `python tools/native_decompile.py --rva 0xD7350`, `--rva 0xD0D90` and `--rva 0xD4B0A` |
| A class's vtable | `python tools/native_sig_author.py vtable rglAnimation_memory_manager_task` |
| A managed body | `pwsh tools/taom-src.ps1 path TaleWorlds.MountAndBlade.Mission` |

---

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/mission-perf-heartbeat.md](../../features/mission-perf-heartbeat.md)
- [docs/features/skeleton-buffer-guard.md](../../features/skeleton-buffer-guard.md)
- [docs/INDEX.md](../../INDEX.md)
- [docs/reference/bannerlord-engine-and-toolchain.md](../bannerlord-engine-and-toolchain.md)
- [docs/reference/provenance-register.md](../provenance-register.md)
- [docs/reference/scripted-melee-strikes.md](../scripted-melee-strikes.md)
- [docs/reviews/adopt-mithrilforge-engine-perf-2026-10-02.md](../../reviews/adopt-mithrilforge-engine-perf-2026-10-02.md)

<!-- backlinks-end -->
