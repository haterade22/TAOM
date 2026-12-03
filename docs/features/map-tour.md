# Map Tour

**Status:** built and unit tested on 2026-12-03 (#1709). Never run in the game yet: "How to verify in game" lists what is owed.

## Overview

A developer tool that measures the campaign map's frame at fixed places. It stops the campaign's time, moves the map camera to a list of
places at one or more heights, and measures some seconds at each one: once with the settlements' models shown and once with them hidden.
The difference is what the settlements' models cost. Everything else is the same in both pictures: the ground, plants, sky, nameplates and
parties. The numbers go to the TAOM log as `[MapTour]` lines. It starts from the console (`taom.start_map_tour`) or from the unattended runner
(`run_scenario.py --map-tour`). Single player only.

## Why This Exists

- **The question:** do the base game's map icons (about 100 small pieces for a town) cost more or less than TAOM's (one to three large
  models)? Triangle counts do not answer it, and what limits the frame changes with the clock. In a campaign on fast forward the graphics card
  of the measured PC was 39 % busy, and the processor set the pace ([the engine study](../reviews/engine-modernization-2026-12-02.md)). With the
  time stopped, as in a tour, the same card was 78 % busy at 127 frames per second (2026-12-03). So read the frame time and the processor
  time together, and record the card beside the run when the card matters.
- **What a campaign run gives:** one number for the whole map, because the camera follows the party.
- **Without this tool:** a person flies over the map with a frame counter, which nobody can repeat, or two installs are compared, where the
  order of the runs and the heat of the PC disturb the numbers.

[map-perf-profiler.md](map-perf-profiler.md) is the other map instrument: it splits the frame into parts of the C# code, wherever the camera
is. The tour holds the camera still and compares two pictures. They can run together.

## Architecture

### Design Challenge

The engine has no call that puts the map camera at an exact place and distance, the frame rate has an upper limit on some PCs, and a tour
that stops half way must not leave an empty map behind.

### Solution Approach

- `MapTourMachine` holds the steps and knows no engine type. For each stop and height: jump to the place, zoom, wait until the camera stands, let
  the picture settle, measure the first half, change the models, settle, measure the second half. The half that comes first alternates from stop
  to stop and from height to height, so a slow drift does not always fall on the same half.
- The camera jumps and never flies. A flight at height 15 goes through the hills, the engine then raises the camera's tilt and never lowers it,
  and the tour would measure most places from straight above. The jump is the engine's own: with the camera's input off it stands on its
  target in the next frame. The zoom follows one frame later, on the spot.
- The models are always shown while the camera moves and in the first wait, so the pictures of a new place load before either half.
- Everything ends in `MapTourMachine.End`, whoever calls it: the last stop, `taom.start_map_tour stop`, an exception, a menu that opens, the map
  screen that closes or is covered. It shows the models, gives the camera back and takes the time lock away, each in its own guard.
- `MapTourMapView` is added to the map screen when a tour starts and removes itself when the tour ended. A session without a tour has no
  view, no tick and no patch, so the tool costs nothing there. `Client/ClientSubModule.cs` did not change.
- The frame time comes from a `Stopwatch` in the view's `OnMapScreenUpdate`, not from the engine's dt.
- The processor time comes from Windows for every thread of the game (`GetThreadTimes`), read at the start and the end of each window. Its
  steps are 15.6 ms, below 0.2 % of a window of 8 seconds. These numbers count when the frame rate is at a limit.

### Component Diagram

```
taom.start_map_tour           run_scenario.py --map-tour PLAN.json
      |                                   | map_tour= in the arm file
      |                       ScenarioAutorunDriver (phase MapTour) -> ICampaignAutorunHost
      |                                   |
      +-------------> MapTourControl <----+        (parses the plan, refuses, adds the view)
                           |
                     MapTourMapView  -- wall time of each frame -->  MapTourMachine (pure)
                                                                          |
                                                                     IMapTourHost
                                                                          |
                                                          MapTourHost (camera, models, time), ThreadClock
```

## Configuration

### Plan file: `tools/map_tours/<name>.json`

Every key is required. `MapTourPlanParser` refuses a bad value with its name, and a stop or height the loaded map cannot show is refused
before the tour starts.

| Field | Type | Description |
|-------|------|-------------|
| `measure_seconds` | number, 1 to 120 | The length of one window. Use 8 or more, because of the 15.6 ms steps of the processor clock |
| `settle_seconds` | number, 0.5 to 60 | The wait after each move of the camera and after each change of the models |
| `heights` | list of numbers, from 2.5 | Camera distances (`MapCameraView.CameraDistance`), the zoom of the mouse wheel. The map's own limit is the upper end |
| `stops` | list of `{name, x, y}` | Places in map coordinates (`posX` and `posY` of `settlements.xml`). A name has letters, digits, `_` and `-` only, and is used once |

`tools/map_tours/icons.json` is the plan for the question of #1709: nine places and one empty one. Each place is the town of its region with
the most settlements of the same region around it, counted with the camera's own angles on flat ground: `town_S4` (Dale), `town_DO2`,
`town_AN2`, `town_RU3`, `town_EN1` (Dunland, the base game's Battania icons), `town_EW4` (Gondor), `town_ES5` (Mordor), `town_LN2` and
`town_A1` (Harad). The empty place (900, 1400) is snow in the north, 182 units from the next settlement: its cost line is the zero line.
Height 15 is the engine's distance after "go to the main party"; 120 is a wide look at a region, below the 200 at which the engine takes the
villages' nameplates away. The map's highest camera is 646 (2026-12-03).

`tools/map_tours/lods.json` asks another question: is it worth to give the map's models more far versions (LODs)? It visits Western Moria,
Rivendell and an empty place five times each, at heights 15 and 38 (38 is the distance a new campaign starts with) with windows of 12 seconds.
The x of a place moves by 0.1 from visit to visit, because the five visits are five stops. Shown less hidden is the most that far versions
could win, and more than they can win, because it also holds the draw calls and the base game's models. So it is a rule to stop: if the cost at
Moria at height 15 lies inside the spread of the five empty visits, the far versions are not built.

### Log lines

```
[MapTour] start stops=10 heights=2 seconds=8
[MapTour] raised stop=dale height=15.0 tilt=31.2 expected=26.5
[MapTour] stop=dale x=1038.1 y=1142.8 height=15.0 tilt=31.2 models=hidden frames=900 mean_ms=8.900 p50_ms=.. p95_ms=.. p99_ms=.. max_ms=.. over_33=0
          main_cpu_ms=.. second_cpu_ms=.. third_cpu_ms=.. process_cpu_ms=.. settlements=4 second_thread=.. third_thread=.. hidden_models=.. shown_again=0
[MapTour] cost stop=dale height=15.0 mean_ms=+0.310 main_cpu_ms=+0.120 second_cpu_ms=+0.280
[MapTour] end reason=done
```

(The `stop=` line is one line in the log. The numbers here are examples.) How to read them:

- `tilt` is how steep the camera looks down, in degrees. Over free ground it follows from the height: 26.5 at 15, 36.4 at 38, 71.6 at 120. A
  `raised` line says that the ground at the stop itself raised the camera. Both halves have that view, so the cost is good, but it belongs to
  the steeper view.

- `main_cpu_ms`, `second_cpu_ms` and `third_cpu_ms` are milliseconds of processor time for each frame: the main thread and the two busiest
  others of that window. `second_thread` and `third_thread` are their Windows ids.
- `settlements` counts the settlements whose centre is on the screen, hills in the way or not.
- `cost` is shown less hidden, so a plus is what the models cost. The second thread is the busiest one of the shown half, and the same
  thread is read in the hidden half, also when the order of the threads changed.
- `hidden_models` is how many models the tour had hidden when the window ended: 0 in a shown half, and above 0 in a hidden one.
- The tour hides every settlement's model on the map, not only those on the screen. What the far ones cost is in every cost line, and the
  empty place shows it alone.
- What stays in both halves, so that no cost line holds it: the things of the map scene that belong to no settlement (bridges, ruins and other
  roots of the scene), the parties with their siege camps, the nameplates. Whether a decal of a settlement goes with its model is UNVERIFIED.
- `shown_again` above 0 means that the game showed some models again by itself inside the hidden window. That half is then not clean.
- The end reasons: `done`, `cancelled` (the console), `map_left`, `menu`, `escape_menu`, `game_paused` (a window that pauses the game),
  `time_released` (another window gave the time lock away or started the time), `camera_not_still` (120 seconds passed), `camera_moved` (the camera left its place inside or between the two windows), `error`.

### Unattended run

`python tools/run_scenario.py --map-tour tools/map_tours/icons.json` starts a new campaign, runs `--days` (1 by default, 0 is allowed), makes
the tour and quits. The plan goes into the arm file as `map_tour=`. The run passes only when the done file says `map_tour=done`, the log
has one end line with `reason=done`, and it holds exactly one shown and one hidden half for each stop and height of the plan. Each hidden half needs
`hidden_models` above 0 and `shown_again=0`. The lines are copied to `map_tour.txt` in the run folder
([scenario-autorun.md](scenario-autorun.md)).

## Engine facts

All from the v1.5.7 decompile (`pwsh tools/taom-src.ps1 path <Type>`); the numbers are lines of the printed file.

- **Place:** `MapCameraView.FastMoveCameraToPosition` (246 to 256) sets the target, the distance 15 and the mode `MoveToPosition`, which nothing pulls
  back to the main party. With input on, the camera then flies there (389 to 405). With input off, it stands on the target in the next
  `OnBeforeTick` (409). The tour waits until it sees the camera over the place, and turns input on again for the zoom. The exact distance needs the protected setter of `TargetCameraDistance` (139), which the engine then limits to
  2.5 and `MaximumCameraHeight` (665) and reaches by 8 times dt for each frame (666 to 668).
- **Limits:** there is no `Campaign.MapMinimumHeight`: 2.5 is a number in that line. `Campaign.MapMaximumHeight` is the z of the entity
  `border_max` of the map scene (`MapScene` 173 to 176), 646.01 in TAOM_Map.
- **Direction and tilt:** `ResetCamera(false, false)` (212 to 225) turns the camera to the north. The tilt follows from the distance
  (`CalculateCameraElevation`, 774 to 777: distance times 0.0075 plus 0.35 radians, at most 89.1 degrees, 709) plus `AdditionalElevation`. The
  engine raises that when the ground is in the way (514 to 518), can raise the target distance too (546), and takes neither back. Each zoom sets both.
- **Why no flight:** a simulation of lines 384 to 549 over the live terrain (2026-12-03, six runs at each of 45, 60, 90 and
  144 frames per second) ended all 24 flown tours of `icons.json` as `camera_not_still`, and none of the 24 jumped ones. In the jumped tours of both plans no stop raises the camera. The tilt
  in the log proves or corrects that.
- **Holding still:** `ProcessCameraInput` (145) has a protected setter, and `OnEscapeMenuToggled` (307 to 310) is its public door. With it
  off, `OnBeforeTick` reads no mouse and no key for the camera (383 to 386) and puts the camera on its target at once (407 to 412). The follow key and
  the keys that move the party still work (413 to 462): they set the follow mode, and a party key orders the party to a near point until it is released, then to stay where it is. The
  held camera does not move, the locked time keeps the party in place, and the next jump sets the mode again. Keep the hands off the keys anyway.
- **Models:** the game itself hides a settlement with `StrategicEntity.SetVisibilityExcludeParents(false)`
  (`SettlementVisual.ValidateIsDirty`, 250 to 265). It also sets the entity's alpha to 0 and the flag `DoNotTick`; the tour sets neither, so it has
  less to give back. The children go with the entity: the native call (`0x4B0D70`) changes the entity's flag and then calls `0x337EF0` for each child
  (`python tools/native_decompile.py --rva 0x4B0D70`). Nothing writes the visibility of that entity each frame: `SettlementVisual.Tick`
  (507 to 516) only puts a visual on the dirty list when its party is dirty, and `SettlementVisualManager.OnTick` (73 to 87) then calls
  `ValidateIsDirty`, which is the one way a hidden model comes back. `SetSettlementLevelVisibility` (948) writes the children only, from the same
  path. There is no fade by distance in the managed code.
- **Console:** the engine collects the commands of every loaded assembly that references `TaleWorlds.Library` (`CommandLineFunctionality` 63 to 69), and
  `Module.LoadSubModules` (1066) loads `TAOM.Client.dll` in the same loop as `TAOM.dll`. This is the first command in the client half. The
  startup audit asks the engine for it too.
- **Coming back:** the tour hides only models that were visible, and shows one again only when its settlement is still visible, which is
  the state `ValidateIsDirty` gives it. The children's own flags, such as the town's level, are never touched.
- **Nameplates** read the settlement and the camera, not the entity's visibility (`SettlementNameplateVM.IsVisible`, from 739), so they
  are the same in both halves.
- **Time lock:** there is one lock and no owner (`Campaign` 362 and 1755), so any window that closes can give away the tour's lock. The tour ends then, with
  `time_released`. The unattended run starts a tour only when nobody holds the lock.
- **Time:** `TimeControlMode.Stop` gives the campaign no time (`Campaign.TickMapTime`, 860 to 895). `SetTimeControlModeLock(true)` keeps every
  key and button from changing it (372, and `MapScreen` 1052), as the engine's own camera animation does (285 to 292).
- **Views:** `MapScreen.OnFrameTick` calls `OnMapScreenUpdate` for each view once for each frame (1234 to 1237), over a copy of the list
  (`MapViewsContainer.GetMapViewsCopy`), so a view may remove itself there. `OnDeactivate` (508 to 520) and `OnFinalize` (698 to 703) reach the
  views before the scene is cleared.

UNVERIFIED until the first run in the game: that no model is thrown out of memory while it is hidden, whether a settlement's decals go with
its model, that the camera stands at every stop with the tilt the simulation gives, and whether an open console pauses the game.

## Key Files

| File | Purpose |
|------|---------|
| `Client/Features/MapTour/MapTourMachine.cs` | The steps, the order of the halves, the one end |
| `Client/Features/MapTour/MapTourPlan.cs`, `MapTourPlanParser.cs` | The plan and its parser |
| `Client/Features/MapTour/MapTourFrames.cs`, `MapTourCpu.cs`, `MapTourLines.cs` | Frame numbers, processor numbers, log lines |
| `Client/Features/MapTour/IMapTourHost.cs`, `MapTourHost.cs`, `ThreadClock.cs` | What the steps need, and the engine and Windows calls |
| `Client/Features/MapTour/MapTourMapView.cs`, `MapTourControl.cs`, `MapTourCommands.cs` | The frame, start and stop, the console command |
| `Main/Features/Autorun/Scenario/ScenarioAutorunDriver.MapTour.cs` | The phase of the unattended run |
| `tools/run_scenario.py`, `tools/map_tours/icons.json`, `tools/map_tours/lods.json` | The runner's flag, its judge, the plans |
| `tools/ingame_checks/1709.toml` | The manifest: the tour's end line and the run's own `[Check]` line |

## Dependencies

- `TaomConsole` ([dev-console.md](dev-console.md)): the command's gate and catch-all
- `CoopSessionPolicy.IsSinglePlayerAuthority` ([coop-interop.md](coop-interop.md)): no tour in a co-op session
- `ICampaignAutorunHost` ([scenario-autorun.md](scenario-autorun.md)): the unattended run
- Reflection on two protected setters of `MapCameraView`, held by `ReflectionSiteBindingTests`

## Tests

- `TAOM.Tests/Features/MapTour/`: the plan and its refusals (every plan of `tools/map_tours/` goes through the game's parser), the frame and processor
  numbers, the steps against `FakeMapTourHost` (order, alternation, cancel, exception, interruption, jump, tilt), the view, the refusals and the thread clock
- `TAOM.Tests/Features/Autorun/Scenario/ScenarioMapTourTests.cs`: the arm key, the phase, the done file
- `tools/tests/test_run_scenario.py` (`MapTourTests`): the flag, the arm line, the wall limit, the judge, `map_tour.txt`

## How to verify in game

**Preconditions:** this build deployed. For the console, cheat mode on and a campaign on the open map with no menu.

1. `taom.start_map_tour` on the open map. Pass: the models around the main party go and come back two times (a person sees this), the nameplates
   stay, the camera goes back to the party, and the log ends with `[MapTour] end reason=done` and `shown_again=0` in both hidden lines.
2. `taom.start_map_tour`, then `taom.start_map_tour stop` while the models are hidden. Pass: they are back at once, time can start again, and the log
   has `end reason=cancelled`.
3. `python tools/run_scenario.py --map-tour tools/map_tours/icons.json`. Pass: the runner prints PASS, and `map_tour.txt` holds 40 lines with
   `models=`, 20 `cost` lines and `end reason=done`. `tilt` is 26.5 in the lines of height 15 and 71.6 in those of 120, or a `raised` line names the stop.
   `python tools/ingame_verdict.py --issue 1709` then reads PASS.
4. Read the `empty` cost lines first: they should be near 0. What they show is the noise of this tool on this PC, and the other lines count
   only above it.

## How to measure other places

1. Copy `tools/map_tours/icons.json`, change the stops and heights. No code changes.
2. `python tools/run_scenario.py --map-tour <your plan> --dry-run` prints the arm file and starts nothing.
3. The same plan also runs from the console: `taom.start_map_tour <full path of the plan>`.

## Performance

Nothing runs without a tour. During one, a frame costs a few field reads and one number in a list. The list of threads is read at the two ends
of a window; the frame that follows the first reading is left out of the frame times and stays in the processor times of both halves.

## Changelog

- 2026-12-03: first version (#1709).

## GitHub Issue

- **Issue:** #1709: Dev tool: a tour of the map camera that measures the frame at fixed places
- **Status:** Open
