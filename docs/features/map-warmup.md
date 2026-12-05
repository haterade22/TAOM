# Map Warm-up

## Overview

The .NET runtime compiles a method the first time it runs. On the campaign map that cost 1,023 ms of the main thread
between the first map frame and 0.6 s after the first daily tick of a recorded run, in frames of up to 172 ms, and the
first tooltip over a settlement stopped the game for 157 ms. The map warm-up compiles the methods the map always uses
while the loading window is still up. `Main/_Module/ModuleData/map_warmup.txt` lists them, and a client-only service
calls `RuntimeHelpers.PrepareMethod` for each one on the main thread, in a time budget for each frame.

## Why This Exists

- **Vanilla behavior:** nothing is compiled ahead of time in a mod. Every method of the engine and of TAOM is compiled
  at its first call, so the first seconds of a campaign stutter.
- **TAOM requirement:** the stutter happens behind the loading window, where the player does not see it, and not on the map.
- **Without this feature:** in the 20-day recording 1.5 s of main-thread time went to compiling, 1.0 s of it before the end
  of the first day (issue #1714; the debate's verdict with its quoted outputs is
  `E:/TAOM_Simulations/map-2026-12-03/verdict.json`, desktop only; its scripts were deleted on 2026-12-05).
- **Alternatives tried:** the runtime's own profile (`ProfileOptimization`) removes about half and needs a first run
  after each update, tested in a small program. Ahead-of-time compilation is not possible for a mod.

## Architecture

### Design Challenge

A prepared method can run a static initialiser early. On .NET Framework (x64):

- `PrepareMethod(m)` runs the static constructor of `m`'s own declaring type, and also its `beforefieldinit`
  initialiser when the assembly is not optimised (`TAOM.dll` and `TAOM.Client.dll` are not). If that initialiser throws,
  `PrepareMethod` throws `TypeInitializationException`.
- `PrepareMethod(m)` also runs a `beforefieldinit` initialiser of a type whose static field the body reads, directly, in
  an untaken branch, or through a small getter that gets inlined (up to two levels deep). If that initialiser throws,
  the runtime swallows the exception, `PrepareMethod` returns normally, and that type stays broken for the rest of the
  process.
- A type used only as a local, as `new X()`, or as a generic argument does not run its initialiser.
- A method compiled before a Harmony patch on a small callee keeps the unpatched, inlined body. In co-op, the co-op mod
  applies its patches only when a session starts (hosting or joining from the main menu), so warming up on an earlier
  solo map would fix 373 methods with unpatched, inlined getters.

### Solution Approach

- **The list** (`tools/map_warmup_list.py`). Names that the main thread compiled on the map in both of two recordings
  (a 20-day merged run and a 100-day run), largest first, one line `assembly TAB type TAB method TAB ms`. It drops
  Harmony's `dynamicClass` methods, generic methods, static constructors and lambdas inside them, and mission types
  (`TaleWorlds.MountAndBlade.*`, except the `View` and `GauntletUI` types). `tools/map_warmup_il_scan.cs` (run by
  `tools/map_warmup_il_scan.ps1`) then reads the method bodies from the assembly files without loading them (failing the
  scan on any unreadable non-native DLL so no list is written) and drops each method that is generic, missing, has an
  own-type static initialiser (an explicit static constructor everywhere, and any initialiser in `TAOM.dll` or
  `TAOM.Client.dll`), or accesses a static field of an initialised type directly or through a callee of at most 32 bytes
  of IL (one level deep). A static field access on a constructed generic type is checked by its generic definition, or
  dropped when it cannot be resolved. Compiler closure classes (`<>c`, `<>O`) and `<PrivateImplementationDetails>` are
  exempt. Types whose static initialiser has been read and found to need nothing of a running mission or campaign may be
  allowlisted in `Main/_Module/ModuleData/map_warmup_allow.txt` (shipped empty).
- **The service** (`Client/Features/MapWarmup/`, namespace `TAOM.Client.Features.MapWarmup`).
  `ClientSubModule.OnApplicationTick` resolves `MapWarmupService` once via `MapWarmupService.ResolveOnce` (a resolve
  failure logs one error and is not retried on later frames) and ticks it each frame. The service starts at the first
  eligible map frame of the process: a frame where a campaign exists, `MapState` is active, a `MapScreen` is the top screen
  (`MapWarmupHost.IsMapFrame`), and either no co-op module is active (`!ICoopPresenceProvider.IsCoopActive`) or a co-op
  session is live (`ICoopSessionProvider.IsSessionActive`). Waiting for a co-op session does not end the warm-up: the
  next campaign map asks again. On the first eligible map frame it reads `map_warmup.txt` once, so an edit of the list
  file takes effect only before the first map frame of a process. Reading the list does not use up the first frame's
  budget: each map frame prepares at least one entry when one is left and fits the rules, and a single entry can run
  longer than the frame's budget (the longest in the list is 157 ms).
  - **Behind the loading window** (`LoadingWindow.IsLoadingWindowActive`): every entry in file order (including entries
    of 3 ms or more), up to 25 ms a frame and 350 ms total behind the window, whether or not time runs. Once 350 ms are
    spent behind the window, no more work runs while the window stays up (keeping the window delay under about 0.5 s);
    the rest of the list waits for the 3 ms phase after the window closes.
  - **After the loading window**: entries of 3 ms and more are skipped once the loading window is gone; the remaining
    entries below 3 ms run up to 3 ms a frame, only while the campaign time stands still
    (`Campaign.GetSimplifiedTimeControlMode() == Stop`). The first post-window frame where time runs ends the warm-up for good.
- **The end.** The warm-up ends when the list is done, when time runs after the window, on a `TypeInitializationException`
  from the prepared method's own declaring type (logged with `LogError` and its type, then the warm-up stops), or on a
  fault in the service or the host (marking `_finished` before logging so a throwing logger cannot re-enter or retry).
  Because the runtime swallows exceptions thrown by initialisers that a prepared
  method's body reads, the `TypeInitializationException` stop covers the method's own type only; the IL filter and C#
  gate are the only guard for the rest. It writes one line with `IOutcomeLog`:
  `[Check] id=taom.mapwarmup.run result=pass prepared=N skipped=M left=L ms=T frames=F end=done`.
  A missing name or any other exception while preparing counts as `skipped`, silently. `left` counts entries not tried.
  An empty or missing list writes `result=skip ... end=no-list`, which `tools/ingame_verdict.py` reads as skipped with its reason, and does nothing else.
- **Once a process.** After the end the service ignores every later frame, so a second campaign in the same process
  starts nothing; the methods are compiled already.
- **Pure logic and the engine half.** The budget, the order, the stop rules and the parser (`MapWarmupService`,
  `WarmupListParser`) hold no TaleWorlds type and have behaviour tests. `IMapWarmupHost` is the seam: `MapWarmupHost`
  reads the frame, the loading window and the campaign time, finds the type by name in the assemblies the process already
  loaded (an assembly that is not loaded is skipped, never loaded, because a second copy of an engine assembly would be
  worse than a miss) and calls `RuntimeHelpers.PrepareMethod` for each overload (`DeclaredOnly`; abstract and generic
  overloads are passed over, and an overload that throws a non-`TypeInitializationException` does not stop the other overloads of the same name).

### Engine facts the design rests on

Source: `pwsh tools/taom-src.ps1 path <Type>` for v1.5.7, line numbers of the decompiled files.

| Fact | Where |
|---|---|
| The per-game hooks that apply patches have run before the first map frame: `OnGameInitializationFinished`, then `OnSessionStart` (saved and new campaign alike), then `OnAfterGameInitializationFinished`, all inside the loading state | `Campaign.cs:1471`, `:1686`, `:1710`, `:1713` |
| The map screen is built with the map state (`[GameStateScreen(typeof(MapState))]`), so a map frame has a `MapScreen` on top | `MapScreen.cs:41`, constructor `:350` |
| One application frame ticks the game states (`GameManagerBase.Current.OnTick`, which reaches `MapState.OnTick` through `Game.OnTick` and `GameStateManager.OnTick`), then every submodule's `OnApplicationTick` | `Module.cs:559`, `:563`; `Game.cs:332-336` |
| The loading window goes down when the map scene is ready and a counter has reached 3, and comes up again when the scene is not ready | `MapScreen.cs:804-826` (`DisableGlobalLoadingWindow` at `:815`, `EnableGlobalLoadingWindow` at `:826`) |
| Time stands still in `Stop`, `FastForwardStop` and a stoppable speed while the party waits: `TickMapTime` adds nothing there | `Campaign.cs:821-846` (`GetSimplifiedTimeControlMode`), `:860-890` (`TickMapTime`) |
| Harmony prepares too: MonoMod's `PlatformTriple.Compile` calls `RuntimeHelpers.PrepareMethod` on an original whose entry point is still the prestub, before it writes its detour onto the compiled body. A method prepared earlier is found compiled, and a later patch writes onto that body | decompiled `0Harmony.dll` of `TAOM.Dependencies`: `MonoMod.Core.Platforms/PlatformTriple.cs:161-189` (`Compile`), call sites `:470`, `:491` |

A small .NET Framework program with the same `0Harmony.dll` checked the order (a scratch program, deleted on 2026-12-05,
runtime 4.0.30319.42000). A method prepared and then patched runs the patch. A method patched and then prepared, even
twice, still runs the patch: `PrepareMethod` does not undo a detour. The one miss is the inlined callee: a caller compiled
before the patch of its small callee kept the callee's old code (`CallerPrepared() = 1`), while a caller compiled after the
patch ran the patch (`CallerNotPrepared() = 99`). So the warm-up can only miss a patch that is applied after it, on a
small method that the compiler inlined into a method of the list. TAOM's own late patches are the `FirstMission` categories
(Fords of War, Marshal's Word, Stamina and others, `ApplyPhase.FirstMission`); they target mission code, and mission types
are not in the list. Another mod that patches at the start of a mission is the case that remains.

In co-op, the co-op mod applies its patches when a session starts, so with a co-op module active the warm-up waits until
`ICoopSessionProvider.IsSessionActive` is true before reading the list or preparing anything. Waiting does not end the
warm-up, so hosting or joining on a later map runs it normally. The service touches no campaign state, so it needs no
host-authority gate and no row in `coop-interop.md`. The dedicated server never loads it (`DedicatedServerType none`, ADR-013).

### Component Diagram

```
map_warmup.txt  (tools/map_warmup_list.py: two recordings + IL filter)
        |
  WarmupListParser            ClientSubModule.OnApplicationTick
        |                              |
        +------> MapWarmupService.Tick (budget, order, stop rules, one [Check] line)
                          |
                  IMapWarmupHost
                          |
                  MapWarmupHost (MapState, MapScreen, LoadingWindow, Campaign time, PrepareMethod)
```

## Configuration

### File: `Main/_Module/ModuleData/map_warmup.txt`

One line per method, tab separated, largest first. A line that starts with `#` and a blank line are skipped, and so is a
line that does not hold four usable fields. The file is generated and pinned to LF in `.gitattributes`.

| Field | Meaning |
|---|---|
| assembly | the simple name, as `Assembly.GetName().Name` gives it; the assembly must be loaded by the first map frame |
| type | the full type name, a nested type joined with `+` |
| method | the method name, `.ctor` for a constructor; every overload is prepared |
| ms | the compile time of the first recording; entries at 3 ms or more run only behind the loading window |

There is no setting and no MCM page. **To turn the warm-up off, empty the file** (or delete it): no build is needed. An
edit takes effect before the first eligible map frame of a process (once that frame reads the file, changes apply on the
next launch).

### File: `Main/_Module/ModuleData/map_warmup_allow.txt`

Sits beside `map_warmup.txt`. One `type<TAB>reason` per line (blank lines and `#` lines are ignored) for types whose
static initialiser has been read and found to need nothing of a running mission or campaign. Shipped empty.

### Constants (`MapWarmupService`)

| Constant | Value | Reason |
|---|---|---|
| `LoadingBudgetMs` | 25 | the window hides the frames; 25 ms keeps its animation alive |
| `LoadingTotalCapMs` | 350 | caps total work behind the window so it stays up at most about 0.5 s longer; the rest goes to the 3 ms phase |
| `MapBudgetMs` | 3 | below what a 60 fps player feels on a paused map |
| `HeavyEntryMs` | 3 | one entry of this cost is a frame the player would feel |

## Key Files

| File | Purpose |
|---|---|
| `Client/Features/MapWarmup/MapWarmupService.cs` | budget, order, stop rules, the end line |
| `Client/Features/MapWarmup/WarmupListParser.cs`, `WarmupEntry.cs` | the list format |
| `Client/Features/MapWarmup/IMapWarmupHost.cs`, `MapWarmupHost.cs` | the engine seam and its implementation |
| `Client/TaomClientComposition.cs` | registers the host and the service |
| `Client/ClientSubModule.cs` | the per-frame call in `OnApplicationTick` |
| `Main/_Module/ModuleData/map_warmup.txt`, `map_warmup_allow.txt` | the list and its audited type allow list |
| `tools/map_warmup_list.py`, `map_warmup_il_scan.cs`, `map_warmup_il_scan.ps1` | makes the list |
| `tools/ingame_checks/1714.toml` | the in-game verdict manifest |

## Dependencies

- `IModLogger`, `IOutcomeLog` (Core): the error line and the one result line.
- `IPathService` (Core): the ModuleData folder of the TAOM module.
- `ICoopPresenceProvider`, `ICoopSessionProvider` (Core): waits for a live co-op session when a co-op module is active.
- The `Main/IoC.cs` and `Main/SubModule.cs` of core need no change: the client composition registers both types.

## Tests

- `TAOM.Tests/Features/MapWarmup/MapWarmupServiceTests.cs`: tests of the start, co-op wait rule, per-frame and 350 ms
  total loading budgets, slow list read outside the frame budget, order, 3 ms rule, stop rules, counts, rounding and
  `de-DE` parsing, resolve-once failure logging, `_finished` set before fault logging, overload throw isolation, every end,
  and a live `MapWarmupHost.Prepare` test proving a declaring type's static constructor runs.
- `TAOM.Tests/Features/MapWarmup/WarmupListParserTests.cs`: tests of the format and of every skipped line.
- `TAOM.Tests/Features/MapWarmup/MapWarmupListGateTests.cs`: the list gate (3 gates) and unit tests of the gate helpers.
  Loads listed module assemblies (`BirthAndDeath`, `TAOM.Dependencies`, and their `Bannerlord.*` files) before resolving.
  At least 95 % of the names resolve against the installed engine, modules and built TAOM, no name is generic, and no
  method has an unallowed own-type initialiser or static field read (direct, constructed generic, or through a <= 32-byte
  callee one level deep). Needs the game install (`BindingVerification`, `RequiresGameIL`). An empty list (the documented
  off switch) is a clean pass so `binding-gate.runsettings` accepts it.
- `tools/tests/test_map_warmup_list.py`: tests of selection rules, recording windows (including midnight crossings and
  millisecond bounds), `extract` (DXGI-only Present, `OpenTrace`/`ProcessTrace` exit 2), missing/broken input exit 2,
  recording file closure, allow list, `refilter` dropped-types report, and the real IL filter over small assemblies built
  in the test (needs Windows PowerShell and PowerShell 7).
- `tools/tests/test_ingame_verdict.py`: pins that `1714.toml` reads an empty-list skip line as `NOT REACHED` with `"skipped:"` and `end=no-list`.
- `TAOM.Tests/Composition/ClientSubModuleTests.cs`: the two client registrations and the narrow `OnApplicationTick` wiring pin.
- `TAOM.Tests/Features/CoopInterop/CoopPresenceReadGateTests.cs`: allowlists `MapWarmupService.cs`.

## Making the list

When a gate above fails, the engine or TAOM changed under the list.

1. **No new recording needed** for a name that went away: `python tools/map_warmup_list.py refilter --out Main/_Module/ModuleData/map_warmup.txt`
   reads the list again, runs the IL filter against the installed engine and the built TAOM (`TAOM.Tests/bin/Debug/net472`,
   build it first), prints every type dropped for a static initialiser with its method count and ms, and writes only the
   names that still qualify.
2. **Filling `Main/_Module/ModuleData/map_warmup_allow.txt`** (shipped empty): run `refilter` above and read the dropped
   types it prints (largest ms first). For each TAOM type worth recovering, read its static initialiser in source and
   confirm it needs nothing of a running mission or campaign. Add one `type<TAB>reason` line to
   `Main/_Module/ModuleData/map_warmup_allow.txt` and run `refilter` again.
2. **From two new recordings** (after a big engine or TAOM change, or to add names): record two runs of
   `python tools/run_scenario.py` on the map with an ETW trace of the CLR (MethodJittingStarted and MethodLoadVerbose) and
   the DXGI Present events, each ending after at least one daily tick. Then
   `python tools/map_warmup_list.py extract <run folder> <out.pickle> <game pid>` for each (Windows, minutes for a 4 GB
   trace) and
   `python tools/map_warmup_list.py make --recording A.pickle <run A> --recording B.pickle <run B> --out Main/_Module/ModuleData/map_warmup.txt`.
   The ms of the list are the first recording's.
3. Run the MapWarmup tests, and commit the list with the code change that made it stale.

The gates carry the `BindingVerification` category, so the engine update procedure runs them with the binding gate
(`.claude/skills/engine-bump/SKILL.md`, Phase 4 item 1); the failure table of
`docs/reference/taleworlds-api-snapshot/README.md` has their row and the fix.

## How to verify in game

**Preconditions:** a new process (the warm-up runs once per process), `map_warmup.txt` not empty, a new campaign or a loaded
save, the game left on the map until the loading window is gone. Time may run at any speed.

1. Start a campaign, wait for the map, then run `python tools/ingame_verdict.py --issue 1714`. The line to find in
   `taom_debug_*.log` is `[Check] id=taom.mapwarmup.run result=pass prepared=N skipped=M left=L ms=T frames=F end=done`
   (`end=time` when the player unpaused first). Pass needs `prepared` of 1 or more and no `[MapWarmup]` error line.
   `skipped` should stay a small share of `prepared`: a large `skipped` means assemblies that were not loaded at the first
   map frame (the first line to read is whether `TaleWorlds.CampaignSystem.ViewModelCollection` was loaded, which holds
   the 156 ms tooltip closure).
2. Measure it the way the list was made, against recording 6b with the same scripts: the compile time of the main thread from
   the first map frame to 0.6 s after the first daily tick falls from 1,023 ms to at most 300 ms; at most 3 frames of 100 ms
   or more in that span (8 before); the time from the first frame to the loading window going down grows by at most
   0.5 s (3.7 s before); no `TypeInitializationException` and no new error line. A miss of the first or the last takes the
   feature out (empty the list). A person looks at the first settlement tooltip: no stop of about 157 ms.

The checks are owed until a game run; the verdict manifest lists them (`tools/ingame_checks/1714.toml`).

## Performance

The cost is the point: up to 25 ms a frame behind the loading window with a 350 ms total cap behind the window (a single
entry can exceed the frame's budget; the longest in the list is 157 ms), at most 3 ms a frame afterwards while time
stands still (entries of 3 ms and more are skipped once the loading window is gone), and no work on the main thread once
time runs. The list read (about 470 KB, one `File.ReadAllLines` and a split per line) happens once, in the first
eligible map frame, outside that frame's compile budget. The service holds the list and one dictionary of the loaded
assemblies for the length of the run.

## Changelog

- 2026-12-03: first version (#1714).

## GitHub Issue

- **Issue:** #1714: [Compile the campaign map's code behind the loading window](https://github.com/haterade22/TAOM/issues/1714)
- **Status:** Open
