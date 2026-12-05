# Lighten the Host

## Overview

An opt-in MCM switch that lowers six of the player's own graphics options for one big field battle
and puts the player's values back afterwards. When the battle has at least the chosen number of live
agents, Animation Sampling, Character Detail, Cloth Simulation, Number of Ragdolls, Particle Detail
and Shadow Type drop to the levels the player picked; the old values return when the battle ends, when the
mission closes without ending (a save loaded mid-battle), or at the next start after a crash.

## Why This Exists

- **Vanilla behavior:** graphics options are global. A player who wants a 4,000-agent battle to run
  must lower them by hand before it and raise them by hand after.
- **TAOM requirement:** big battles are TAOM's slowest case. Skeleton and animation work was 15 % of
  CPU in the frame study, and Character Detail at Very Low removed the clash peak in one run (research
  note `output/taom-mod/perf-research/BIG-BATTLE-PERF-2026-11-29.md`, table row 2 and section 5 item 2).
  For Shadow Type, issue #1103 measured a battle of 462 agents going from 4.26 to 4.01 ms a frame with
  Static Only (five pairs). In a battle of 1,947 agents, with the feature on and Host Size 500 in both
  arms, Static Only against Leave as is took the mean frame from 11.57 to 11.04 ms (-4.5 %, lower in 4
  of 5 pairs) and the p95 frame from 14.52 to 13.64 ms (-5.9 %, lower in 5 of 5); the render thread
  went from 7.92 to 7.36 ms. The gain of the other five options is not measured.
- **Without this feature:** the player either plays every battle at low settings or every big battle
  at a low frame rate.

## Architecture

### Design Challenge

The options are the player's own engine config, so a write that is never undone is a lasting change
to their game. Every path that ends a battle must restore, exactly once, and a change the player
makes in Options during the battle must survive the restore. The engine has no per-battle graphics
override: the global option is the only lever.

### Solution Approach

- **Signal:** `Mission.Agents.Count`, the live agents (people and mounts, each with a skeleton), read
  once a second from `OnMissionTick` while the gate admits the mission. Deployment counts, so a field
  battle whose first wave reaches the threshold is lightened before the fighting; reinforcements that
  bring a battle to the threshold later lighten it then. Once restored, a battle is never lightened
  again.
- **Gate** (`LightenTheHostMissionGate`): single player (`GameNetwork.IsSessionActive` false and
  `CoopSessionPolicy.IsSinglePlayerAuthority`, so co-op sessions and dedicated servers stand down),
  `Mission.IsFieldBattle`, mode Battle or Deployment, combat type Combat. Campaign
  field battles and Custom Battle field battles pass; sieges, sally-outs, hideouts, arenas and towns
  never do.
- **Lowering** (`LightenTheHostRules.Plan`): an option is lowered only when its dropdown names a level,
  its current value is readable and in range, and the current value is above that level. A value is
  never raised.
- **State machine** (`LightenTheHostSession`, one per mission): waiting, lightened, finished. Because
  `NativeOptions.Apply` always writes the live values into `engine_config.txt`, the crash file is
  written before the first option write and is what protects the player if the game ends mid-battle.
  Lowering passes `persist: false`, skipping the extra `NativeOptions.SaveConfig` call.
- **Restore** (`LightenTheHostRestorer`): for each lowered option, the old value is written only while
  the option still holds the value the battle set; a third value is the player's and is kept. Restore
  applies the old values and calls `NativeOptions.SaveConfig` (`persist: true`) so the lowered values
  written to `engine_config.txt` during the battle are replaced, and removes the crash file only when
  that save reports success. One `[BigBattleGraphics]` line names every value written and every option
  kept.
- **Restore paths:** `OnEndMission` (`Mission.EndMissionInternal`, Mission.cs:4653-4658, v1.5.7),
  `OnRemoveBehavior` (`Mission.OnMissionStateFinalize` removes every behavior, Mission.cs:2217-2219 and
  :4718, also when the mission never ended), turning the switch off during the battle, and an error in
  the tick. The session restores once whichever comes first.
- **Crash recovery:** the crash file `Logs/lighten-the-host-saved.txt` holds one line per lowered
  option (`Option before after`), written before the options are lowered. Because `NativeOptions.Apply`
  (and engine shutdown) writes the lowered values into `engine_config.txt`, the crash file is what
  protects the player after a crash or forced exit: on the first main menu of the next run the module
  reads it, restores every option still at the lowered value, saves the config, and removes the file.

### Live apply (what was checked)

The adapter repeats what the vanilla options screen does when the player changes these options from
the escape menu during a battle (`MissionGauntletSingleplayerEscapeMenu.cs:77-80` opens it): each
selector change commits through `NativeOptions.SetConfig` (`StringOptionDataVM.UpdateValue`,
`NativeOptionData.Commit`, NativeOptionData.cs:20-23), and Done calls `NativeOptions.Apply` with a
refresh flag per option kind (OptionsVM.cs:880-940). None of the six options here has a flag, so the
flags are all 0. Vanilla asks for a restart only for Selected Adapter and Sound Device
(OptionsVM.cs:621-624). `NativeOptions.ApplyConfigChanges` is called by vanilla only to revert a
display mode change (OptionsVM.cs:869, :876), so this feature does not call it. In v1.5.7 native code,
both `NativeOptions.Apply` and `NativeOptions.ApplyConfigChanges` (and engine shutdown) always write
`engine_config.txt` with the live values regardless of arguments; `SetConfig` updates memory only. No option is
skipped.

For Shadow Type, the engine reads the option again for each frame, so the change is live in a
running battle (read in native code). The 1,947-agent pairs above show it in the game: the feature
lowers the option after the mission has started, and the render thread of that same battle takes
6.9 % less time a frame than with Leave as is. A person has not yet looked at the shadows (step 2 below).

**UNVERIFIED:** whether the engine picks each of the other five new values up at once in a running
battle is native code. `native_decompile.py` could not run on this machine (no Ghidra install). The
in-game check below is the proof.

### Interaction with Battle Corpses

Battle Corpses never writes Number of Ragdolls during a battle: its advisor runs on the first main
menu, or from its MCM button. `FeatureModules` lists this module before `BattleCorpsesModule`, so the
crash restore finishes before the advisor reads the ragdoll option on the same main menu
(`LightenTheHostWiringTests`). Its `[BattleSettings]` line during a lightened battle shows the lowered
ragdoll value. Known limit: if the player presses Apply Recommended Battle Settings during a lightened
battle and it leaves ragdolls at the value this battle set, the restore puts the old value back.

### Component Diagram

```
MCM (TaomSettings, Performance/Lighten the Host)
        |
LightenTheHostSettingsProvider
        |
LightenTheHostMissionBehavior (one per mission, 1 s tick, OnEndMission, OnRemoveBehavior)
        |
LightenTheHostSession (rules: LightenTheHostRules)
       /            \
LightenTheHostRestorer   ILightenTheHostStore (Logs/lighten-the-host-saved.txt)
       \            /
IHostGraphicsOptionsAdapter (NativeOptions.GetConfig / SetConfig / Apply / SaveConfig)
```

## Configuration

MCM group **Performance / Lighten the Host**:

| Setting | Default | Range |
|---|---|---|
| Lighten the Host | Off | on or off |
| Host Size (agents) | 1500 | 500 to 20000; outside it 1500 is used, with one warning |
| Animation Sampling in Great Battles | Low | Leave as is, Low |
| Character Detail in Great Battles | Low | Leave as is, Very Low, Low, Medium, High |
| Cloth Simulation in Great Battles | Off | Leave as is, Off |
| Ragdolls in Great Battles | 3 | Leave as is, 0, 1, 3, 5, 10 |
| Particle Detail in Great Battles | Low | Leave as is, Low, Medium |
| Shadow Type in Great Battles | Leave as is | Leave as is, None, Static Only |

The levels follow the game's own option names (`str_options_type_*` in Native `global_strings.xml`)
and counts (`NativeSelectionOptionData.GetOptionsLimit`; Cloth Simulation is a boolean). Each list
stops below the option's top level, which would never lower anything. MCM saves a dropdown by
index, so never reorder a list. The default threshold is 1500 because the engine holds 2,040 agents,
mounts included ([mumakil.md](mumakil.md)), unless its limit is raised, so a default above that
would never fire on a standard install.

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/LightenTheHost/LightenTheHostRules.cs` | Threshold, plan, restore rule, crash file text, log lines |
| `Main/Features/LightenTheHost/LightenTheHostChoices.cs` | Dropdown lists and defaults |
| `Main/Features/LightenTheHost/LightenTheHostSession.cs` | Per-battle state machine |
| `Main/Features/LightenTheHost/LightenTheHostRestorer.cs` | Restore and start-up recovery |
| `Main/Features/LightenTheHost/LightenTheHostFileStore.cs` | Crash file |
| `Main/Features/LightenTheHost/LightenTheHostSettingsProvider.cs` | MCM reads |
| `Main/Features/LightenTheHost/Hooks/LightenTheHostMissionBehavior.cs` | Entry point |
| `Main/Features/LightenTheHost/Hooks/LightenTheHostMissionGate.cs` | Which missions qualify |
| `Main/Features/LightenTheHost/LightenTheHostModule.cs` | Feature module: DI, mission behavior, main-menu recovery |
| `Main/Adapters/IHostGraphicsOptionsAdapter.cs`, `HostGraphicsOptionsAdapter.cs` | Native options wrapper |

## Dependencies

- `IHostGraphicsOptionsAdapter` (Adapters): `NativeOptions` reads, writes, apply and save.
- `GraphicsOptionsAdapter.ToOptionIndex`: the shared NaN-safe float-to-index read.
- `ICoopSessionProvider`, `IDedicatedServerProvider` and `CoopSessionPolicy.IsSinglePlayerAuthority` (CoopInterop): the single-player gate.

## Tests

- `TAOM.Tests/Features/LightenTheHost/LightenTheHostRulesTests.cs`: threshold, plan (never raises, leave as is, unreadable values, bad targets), restore rule, dropdown mapping, crash file round trip and bad lines, log lines.
- `TAOM.Tests/Features/LightenTheHost/LightenTheHostSessionTests.cs`: switch off touches nothing, once per battle, crash file before the first write, exact restore, restore once on end then removal, the player's own change kept, switch off mid-battle, start-up recovery.
- `TAOM.Tests/Features/LightenTheHost/HostGraphicsOptionsAdapterTests.cs`: each option's native type, and the top levels against the engine's counts.
- `TAOM.Tests/Features/LightenTheHost/LightenTheHostFileStoreTests.cs`, `LightenTheHostSettingsProviderTests.cs`, `LightenTheHostWiringTests.cs`: the file, the MCM defaults and order, the module order before Battle Corpses and the main-menu recovery.

## How to verify in game

**Preconditions:** MCM, Lighten the Host on, Host Size at 500, a field battle (campaign or Custom
Battle) with more than 500 agents. Shadow Type at "Static and Dynamic" in Options, Graphics, and
"Shadow Type in Great Battles" at Static Only: with its default, Leave as is, the battle does not
touch it. Note your six options in Options, Graphics before the battle.

1. Start the battle. Pass: `taom_debug.log` has `[BigBattleGraphics] lowered for a battle of N agents`
   with each `Option old -> new`, `ShadowType 2 -> 1` among them, and Options, Graphics shows the
   lowered levels.
2. Watch a crowded melee with the six options lowered. A visible change (simpler characters, still
   cloth, no moving soldier shadows when Shadow Type is lowered) is the live-apply proof; only a
   person can see it.
3. Finish the battle. Pass: `[BigBattleGraphics] restored (battle ended)` and your own values in
   Options. A save loaded mid-battle gives `restored (mission closed)`.
4. Crash path: during a lightened battle, end the game from the Task Manager, start it again. Pass: on
   the main menu the log has `[BigBattleGraphics] restored (the previous run ended during a lightened
   battle)` and `Logs/lighten-the-host-saved.txt` is gone.

## Changelog

- 2026-11-29: first version, by Luiz.
- 2026-12-03: added Shadow Type as the sixth option (default Leave as is).
- 2026-12-05: Shadow Type measured in a battle of 1,947 agents (#1103, five pairs).

## GitHub Issue

- **Issue:** #1103 for Shadow Type (`tools/ingame_checks/1103.toml`). The first version has none; Luiz
  waived new GitHub issues for that work.
