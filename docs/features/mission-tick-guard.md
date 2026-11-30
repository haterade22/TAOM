# Mission Tick Guard

## Overview

One exception in a mission tick no longer freezes the game. The frame's agent tick is skipped and the exception still reaches the crash report. The guard is Patch91b, ported from the 1.4.x line (commit `49384eee08`) and re-verified against the installed v1.5.7 engine.

## Why This Exists

- **Vanilla behavior (v1.5.7, `TaleWorlds.MountAndBlade.Mission.cs`):** `OnTick` (`:3644`) clears the private `tickCompleted` (declared `:1042`, initial value true) at `:3748`, runs every `MissionBehavior.OnMissionTick` at `:3749-3752`, and starts the agent tick last at `:3776-3783` (`TickAgentsAndTeamsAsync`, `:1827`, a native call, when `doAsyncAITick`; otherwise `TickAgentsAndTeamsImp`, `:3609`). Only the agent tick sets the flag again (`:3621`, inside `TickAgentsAndTeamsImp`, which native reaches through the `TickAgentsAndTeams` callback at `:1821-1825`). The next frame's `OnPreTick` (`:3538`) calls `WaitTickCompletion` first, which spins with no timeout (`:3593-3598`).
- **The swallowers on trunk:** every catcher above that window swallows or lets the tick thread die, so nothing ends the wait ([mission-perf-heartbeat.md](mission-perf-heartbeat.md), "PatchShield", has the full list):

| Frame (inner to outer) | Catcher | Swallows |
|---|---|---|
| `Mission.OnTick` | PatchShield (decision D13 took the method off the exclusion list) | `MissingMethod`, `MissingField`, `TypeLoad` only |
| `MissionState.OnTick` | PatchShield (Patch43) | missing-API only |
| `Module.OnApplicationTick` | Patch37, `[HarmonyPriority(800)]` | everything; writes the `[CrashReport]` capture |
| `Managed.ApplicationTick` | Patch37 again, two frames up | everything |

- **Without this feature:** a throw from any `OnMissionTick` (vanilla, TAOM or another mod), or the QA toggle "Throw On Next Mission Tick", freezes the game for good with audio still playing. `PatchShieldPolicy` recorded the hazard and left the remedy to a follow-up; this is that remedy.

Neither this hazard nor the off-thread writes of #634 is shown to be the cause of the player freezes that prompted this work. This closes the hazard; it does not claim those reports.

## Architecture

### Design Challenge

`Mission` is sealed and the flag is private, and the only safe moment to restore it is narrow: once the agent tick has launched, a false flag means the job still runs, and a restore would let the next frame's behaviours overlap it.

### Solution Approach

- **Prefix** on `Mission.OnTick`, `Priority.First`: `__state = armed && tickCompleted` (the flag read at entry). The state machine clears its launch mark. A false flag at entry means a previous agent tick may still run, so that call is never recovered.
- **Launch mark**: a void finalizer (not a prefix) on `Mission.TickAgentsAndTeamsAsync`, `Priority.First`. PatchShield strips prefixes, postfixes and transpilers but never finalizers (`PatchShield.cs:546-548`), and a finalizer runs whether or not the launch call threw.
- **Patch order (load-bearing)**: the launch class must be patched BEFORE the `Mission.OnTick` class. `TickAgentsAndTeamsAsync` is one native call (`:1827-1830`), small enough to inline into an `OnTick` rebuilt before the target was patched, which would lose the mark. A measurement on the 1.4.x line used a stand-in (net472 x64, Lib.Harmony 2.4.2, 5000 calls): target patched first or `OnTick` rebuilt after it, 5000 marks; `OnTick` last rebuilt before the target was patched, 0 marks. `PatchCategoryIndex.Apply` patches classes in assembly order, which is source order inside one file, so the launch class stays first in the file. A binding test pins it.
- **Finalizer** on `Mission.OnTick`, void, `Priority.First` (it must see the exception before PatchShield's default-priority finalizer swallows a missing-API one). Void keeps Harmony's `rethrow`, so Patch37 still reports the exception with its stack.
- **Arming**: `MissionTickRecoveryWiring.VerifyAndArm` runs right after the category applies and arms only when both patches appear in `Harmony.GetPatchInfo` and the private field resolves. It never throws: a throw there would skip later categories of the game-init batch.

The decision cells, of which exactly one restores:

| Entered armed (flag set at entry) | Threw | Launched an agent tick | Flag now | Result |
|---|---|---|---|---|
| yes | yes | no | false | **restore** (throttled log) |
| yes | yes | no | true | nothing (the throw came before the clear, or an inline agent tick finished) |
| yes | yes | yes | any | nothing (the job owns the flag) |
| yes | no | any | any | nothing |
| no | any | any | any | nothing |

### Component Diagram

```
SubModule.OnGameInitializationFinished
        |
  TryPatchCategory("Patch91b_MissionTickRecovery")
        |
  MissionTickRecoveryWiring.VerifyAndArm
        |
  Mission_TickAgentsAndTeamsAsync_LaunchMark_Patch   Mission_OnTick_TickRecovery_Patch
                         \                               /
                          TickHandshakeRecovery (pure, no engine types)
```

## Configuration

None, by design: the guard acts only in a state that otherwise never ends, so there is no MCM toggle. Three log lines, all in the TAOM log:

| Line | Level | When |
|---|---|---|
| `[TickRecovery] armed: ...` | INFO | once per process, at game start |
| `[TickRecovery] off (...)` | WARNING | at game start, when a piece is missing; the guard is inert |
| `[TickRecovery] Mission.OnTick threw ...` | ERROR | on a restore: occurrences 1, 2, 10, 100 and so on |

## Performance

One flag read in the prefix, one in the finalizer, and one bool write at the launch mark on each `Mission.OnTick`. No allocation.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/MissionTickGuard/TickHandshakeRecovery.cs` | The pure state machine (no engine types, ADR-007) |
| `Main/Features/MissionTickGuard/Hooks/Patch91b_MissionTickRecovery.cs` | The two patch classes and `MissionTickRecoveryWiring` |
| `Main/SubModule.cs` | Applies the category and arms it in the game-init batch, after Patch91 and before the Patch97/98 installer |

## Dependencies

- Patch37 (`Module.OnApplicationTick`) still reports the exception: the recovery's finalizer is void, so the exception keeps travelling.
- Patch97 (transpiler, profiler on) and Patch98 (`Priority.First` prefix, `Priority.Last` finalizer) also patch `Mission.OnTick`; the category applies before their installer, so the transpiler rebuilds `OnTick` around the recovery's patches.
- PatchShield wraps `Mission.OnTick` and runs after the recovery; `TickAgentsAndTeamsAsync` is not on its exclusion list, and the launch mark is a finalizer, which it never strips.
- Patch91 ([battle-load-diagnostics.md](battle-load-diagnostics.md), the battle-freeze sampler) photographs what this guard cannot recover.

## Tests

- `TAOM.Tests/Features/MissionTickGuard/TickHandshakeRecoveryTests.cs`: 11 tests on the decision cells, the launch mark's one-call life and the log throttle.
- `TAOM.Tests/Features/MissionTickGuard/TickHandshakeRecoveryHarmonyTests.cs`: 4 tests with real Harmony on a stand-in shaped like `Mission.OnTick`: a throw before the launch restores and still reaches the caller, a postfix throw after the launch leaves the flag down, a lower-priority swallow still lets the recovery run first, and without its prefix the finalizer never restores.
- `TAOM.Tests/Features/MissionTickGuard/Patch91bMissionTickRecoveryBindingTests.cs`: 6 tests: five read the installed engine (the method shapes, the private field, the clear-behaviours-launch order in the IL, exactly two writes of the flag in all of `Mission`) and one pins the registration, including that the launch class patches first.

## How to verify in game

In a custom battle, open Mod Options, the TAOM Crash Report page, QA Dev Triggers group, and turn on "Throw On Next Mission Tick". The crash-report inquiry appears, the battle keeps running after you close it, and the log holds `[TickRecovery] armed` (from game start) and one `[TickRecovery] Mission.OnTick threw TaomDevTriggerException ...` ERROR. Repeat once more in the same battle: a second ERROR line (occurrence 2 is logged).

## Limitations

- A stuck agent tick is not recovered; Patch91's `[MissionStall]` line names it.
- An exception on the agent-tick thread is not recovered: it never reaches `Mission.OnTick`, and `TickAgentsAndTeamsImp` is excluded from PatchShield so that its body keeps setting the flag.
- A throw before the clear or after the launch needs no restore.
- A throw every frame skips every agent tick: degraded play, though menus still work.
- After PatchShield swallows a missing-API exception on `Mission.OnTick` it strips TAOM's prefix there (owner `com.taom.mod` is not on its protected list), so later calls are not recovered (FOLLOW-UP L1 in the plan 028 review record).
  The log still shows `[TickRecovery] armed` after such a strip. Moving the two classes under the protected `TAOM.CrashGuards` id would keep the prefix, but `CrashGuardHarmonyTests.CrashGuardPatchClasses_NameNoTaleWorldsMember` refuses them while the patch bodies read `Mission.tickCompleted` directly (tried 29 Nov 2026); the read would first have to move into an adapter method called inside a try.
- The restore count is per process, not per battle: a later battle's first restore logs only once the process-wide count reaches the next of 1, 2, 10, 100. Patch37 still writes the exception itself.
- UNVERIFIED: on the inline agent tick (loading and fast-forward frames pass `asyncAITick: false`, MissionState.cs:178, :189), a throw inside `TickAgentsAndTeamsImp` before it sets the flag takes the restore cell. That is safe only if the native parallel driver behind `TWParallel.For` has joined every worker before the exception reaches the main thread; the native side was not decompiled. Before this fix the same throw froze the battle.
- A foreign `Priority.First` finalizer registered earlier that swallows hides the exception from the guard.

## Changelog

- 2026-11-04: First written on the 1.4.8 line (commit `49384eee08`).
- 2026-11-29: Ported to trunk (v1.5.7). Re-read on the installed engine: the field, both writes, the clear-behaviours-launch order and the one `TickAgentsAndTeamsAsync` caller all hold; only the line numbers moved.

## GitHub Issue

None: the maintainer waived a new issue for this work.
