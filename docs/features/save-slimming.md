# Save Slimming (Patch190)

## Overview

A save can leave out the links between factions that hold no information. A fresh campaign has about 44,000 of them, 22 % of the saved bytes and 25 % of the saved objects. The map stands still while a save is serialized, so fewer objects mean a shorter stop.

**The filter is off in the build.** `SaveSlimmingService.FilterEverySaveInThisBuild` is `false`. Only `taom.save_probe` filters, and only its own files. The compare passed on day 3 of a new campaign (21.6 % shorter) and failed on a day-200 save (13.4 %, the gate is 15 %), so the filter does not ship (2026-12-04, "Known Limitations").

## Why This Exists

- **Vanilla behavior (v1.5.7):** `FactionManager` keeps one `StanceLink` for each pair of factions, and its table is written into every save. `CampaignFactionManagerBehaviour.RefreshFactionsAtWarWith` asks about war for every pair at each new game and each load, and each question makes the link when it is missing. So a new campaign has a link for nearly every pair at once.
- **TAOM requirement (#1713):** TAOM has about 300 clans and kingdoms. The number of links grows with the square of that. In a fresh campaign all 44,025 links are neutral and every counter in them is 0.
- **Without this feature:** nothing breaks. Each save and each load carries 24.17 MB of `StanceLink` objects and a 4.75 MB table for nothing.

## Architecture

### Design Challenge

The filter must not remove links from the live table. The party AI reads it on a worker thread, and the engine makes a missing link while it answers, so a table with missing links is written from the thread that asks. The save must also survive every failure of the filter.

### Solution Approach

`Patch190_SaveSlimming` brackets `SaveManager.Save`. The prefix runs last and puts a filtered copy of the table into the private field. The finalizer runs first, also when the save throws, and puts the original table object back. Nothing is removed from the live table; when `WarStateForSave` runs (for a probe or when the build switch is on), it waits for async tasks (`Campaign.Current.WaitAsyncTasks()`) and asks `FactionManager.IsAtWarAgainstFaction` for every living pair, which adds any missing links to the live table before `Filter` copies it.

```
SaveHandler.SaveTick -> MBSaveLoad -> Game.Save -> SaveManager.Save   (game thread)
        |  Patch190 prefix: WarStateForSave (waits for async tasks; adds any missing links), then SaveSlimmingService.Begin, then metadata (TAOM_SaveProbe, TAOM_WarState, TAOM_SaveFiltered)
        |      IStanceStoreAdapter.Filter(EmptyStanceRule.IsEmpty), then Install (one field write)
        |  the engine serializes
        |  Patch190 finalizer: SaveSlimmingService.End -> Restore (one field write)
OnSessionLaunched (after a load) -> the same question for all pairs, compared with the stored text and filtered flag
```

### The rule

`EmptyStanceRule.IsEmpty`: the link has two different factions, at least one of them is not a kingdom, it is neutral, its behavior priority, its ten casualty, siege, raid and town siege counters, both tribute amounts and the installments are 0, both dates are the engine's default, and the diplomacy model's default for the pair is not war. Anything else is saved as before.

`StanceStoreAdapter.KnownMembers` lists every member of `StanceLink` that the engine saves. A game update that adds one turns the filter off at run time and fails `StanceStoreAdapterTests`.

### What a load does with a missing link

`FactionManager.GetStanceLinkInternal` (`FactionManager.cs:78-87`) makes it: war when `DiplomacyModel.GetDefaultDiplomaticStance` says war, else neutral, with every other field at its default. The engine asks about every pair by itself on `OnGameLoaded`, on the game thread and before the first tick (`CampaignFactionManagerBehaviour.OnGameLoaded`). So a filtered save loads the same in a build without this feature. `SaveSlimmingService.CheckLoaded` asks once more at session launch, so that no link is missing if another mod removed that vanilla behavior, and logs how many it had to make (0 is normal).

### When it is off

| Condition | Result |
|---|---|
| `FilterEverySaveInThisBuild` is false and no probe asks | ordinary save, no line |
| A co-op module is loaded (`ICoopPresenceProvider.IsCoopActive`) | one line, ordinary saves until the game restarts |
| A private member is missing, or a link saves a member the rule does not know | one line that names it, ordinary saves until the game restarts |
| The copy or the swap throws | one line, this save and the next ones are ordinary |
| The engine reports a filtered save as failed | the table is back, the next saves are ordinary |

## Engine facts (v1.5.7)

| Claim | Source |
|---|---|
| The only holder of a link is `FactionManagerStancesData._stances`. No clan, kingdom, log entry or behavior has a field of that type | a field scan over the game's, StoryMode's, NavalDLC's and TAOM's assemblies; the one other field is a view model's (`KingdomWarItemVM._war`) |
| Clans and kingdoms keep a list of enemies (`_factionsAtWarWith`), not links, and fill it again at each load | `Clan.cs:713-730`, `Kingdom.cs:501-518` |
| `SaveManager.Save` runs on the game thread, and `MapState.OnTick` runs nothing else while a save is pending | `MapState.cs:144-150`, `SaveHandler.cs:87-129`, `Game.cs:199-214` |
| The party AI task is waited for in `OnSaveStarted`, two ticks before the save, and not started again, because the campaign's tick count stands still | `SaveHandler.cs:146-151`, `MapScreen.cs:1241-1249` |
| The serializer's own workers read members only. None of the 421 saved properties has a getter that calls anything | a scan of the getters' code over the same assemblies |
| The bytes are final when `SaveContext.Save` returns; the file writer gets byte arrays | `SaveContext.cs:348-388` |
| A link is stored only when both factions live and the model gives no shallow stance, so a bandit clan has no link to a faction that is not one | `FactionManager.cs:89-100` |
| A pair in a constant war is answered without a link | `FactionManager.cs:150-153` |
| Among stance methods, TAOM's diplomacy model leaves `GetDefaultDiplomaticStance` at vanilla and overrides `IsAtConstantWar` (for the War of the Ring, when active and not deferring to a co-op host, by the string ids of the two factions); its other overrides are for join scores, war-declaration scores and hero relations | `TaomDiplomacyModel.cs` |

## The save probe

`taom.save_probe <day> [name] [full|slim|compare] [keep]` writes a save on the first daily tick on or after that campaign day; 0 saves at once. The file is `taom_probe` or `taom_probe_<name>`.

| Word | Files |
|---|---|
| none | one save, as the build saves |
| `full` | one save without the filter |
| `slim` | one save with the filter |
| `compare` | `<file>_full`, then `<file>_slim` (queued from `OnSaveOver` of the first save only when it succeeded), of the same moment: no campaign time runs between them |
| `keep` | the files stay. Without it they are deleted as soon as they are measured |

Every save written by a probe carries `TAOM_SaveProbe=yes` in its metadata. `taom.save_probe delete` removes only `taom_probe*` files that carry that marker; any `taom_probe*` file without the marker is never overwritten and never deleted, and the command reports it. Deletions are verified against the save list without regard to case, because the engine returns true even when a file is locked. After every probe the active save slot returns to what it was before, so a later Save or quick save does not write into a probe file. After a deletion the Continue button points at the player's own save again (including a player save that finished while a probe was waiting). Refused in co-op, in an Ironman campaign (which writes every save into its one file), when the campaign map is not the active state, or while a map conversation is running. Several probes can wait at once.

`compare` writes one `[Check]` line per comparison (keyed by file, day and a running number). It passes when the filtered serialization, with the time of the filter and `WarStateForSave` in it, is at least 15 % shorter and the object count fell by exactly the number of links left out.

## Log lines

| Line | Meaning |
|---|---|
| `[SaveLoad] ... phase=SaveSerialized` | every save: time, sizes, counts, memory ([save-load-diagnostics.md](save-load-diagnostics.md)) |
| `[SaveSlimming] save name='..' left_out=N kept=N filter_ms=N ok=true` | one for each filtered save |
| `[SaveSlimming] save war_state name='..' ms=N pairs=N wars=N sum=H` | the checksum and time that go into the save's metadata; `tools/inspect_sav.py` prints the checksum |
| `[SaveSlimming] load links=N made_now=N ms=N filtered=yes\|no name='..' war_state .. same_as_save=yes` | after the load of a save that holds a checksum |
| `[SaveSlimming] off until the game restarts, saves are ordinary: <reason>` | once |
| `[SaveProbe] armed`, `compare`, `done` | the probe |

## Key Files

| File | Purpose |
|------|---------|
| `Main/Features/SaveSlimming/EmptyStanceRule.cs` | The rule |
| `Main/Features/SaveSlimming/SaveSlimmingService.cs` | The switch, begin and end of a filtered save, the war state check |
| `Main/Features/SaveSlimming/Hooks/Patch190_SaveSlimming.cs` | Prefix and finalizer on `SaveManager.Save` |
| `Main/Features/SaveSlimming/SaveSlimmingBehavior.cs` | Session launch, the probe's day and end |
| `Main/Features/SaveSlimming/SaveProbePlan.cs`, `SaveProbeService.cs` | The probe's arguments, files and comparison |
| `Main/Features/DevConsole/Cheats/SaveProbeCheats.cs` | `taom.save_probe` |
| `Main/Adapters/StanceStoreAdapter.cs`, `WarStateSum.cs`, `SaveProbeAdapter.cs` | The engine side |
| `tools/inspect_sav.py --types` | What a save file holds, by type |

## Tests

- `EmptyStanceRuleTests`: one case for each thing that is not empty, and a check that every property of a link has a case.
- `SaveSlimmingServiceTests`: each way to an ordinary save, the order of install and restore, the checksum.
- `StanceStoreAdapterTests` (needs the game): real factions, the real `FactionManager` and the vanilla diplomacy model. Each saved field keeps its link; a filtered table, loaded as the engine loads it, has the same links and wars; through Harmony, the original table object is back after a save that throws and after one the engine reports as failed.
- `SaveProbeTests`, `SaveSlimmingWiringTests`, and `tools/tests/test_inspect_sav_types.py`.

## How to verify in game

**Preconditions:** this tree deployed, `cheat_mode = 1` in `engine_config.txt`, no co-op module, a closed game.

1. `python tools/run_scenario.py --days 4 --command "taom.save_probe 3 warm" --command "taom.save_probe 3 compare keep"`. Three saves run in a row on day 3. The first one pays for the compiling and is thrown away, so the two that are compared both follow a save. Pass: `[Check] id=taom.save-slimming.compare result=pass`, and the two `[SaveSlimming] save war_state` lines of the compared files are equal. For each save the numbers in `engine='h=.. obj=.. ctr=.. str=..'` equal the engine's `[SaveDataSizeRecord]` line in the rgl log, and the engine's `SaveContext::Save completed in` line gives about the same time as `serializeMs`.
2. `python tools/inspect_sav.py <saves>/taom_probe_full.sav --types` and the same for `taom_probe_slim.sav`: both end with `Check: OK`, and the second has only some hundred `StanceLink` objects.
3. Load `taom_probe_slim` from the main menu's load list (or start the game with `/continuegame`: it is the latest save). Pass: `[Check] id=taom.save-slimming.load result=pass filtered=yes` and `same_as_save=yes`.
4. Load `taom_probe_full` in the same way. If step 3 failed and this fails with the same numbers, the wars changed during the load and not through the filter.
5. `taom.save_probe delete` in a campaign.

One different checksum, or less than 15 %, and the filter does not ship. When it passes, set `FilterEverySaveInThisBuild` to `true` and change its test in the same commit. `tools/ingame_checks/1713.toml` reads the `[Check]` lines.

## Known Limitations

- **The gain falls in a long campaign.** When a clan joins a kingdom, the engine stamps the peace date on every neutral link of that clan (`ChangeKingdomAction.cs:39-42`, `FactionHelper.cs:386-409`, `StanceLink.cs:486-490`), about 300 links for each join. A stamped link is not empty and stays in the save. Measured on 2026-12-04 with `taom.save_probe 1 d200 compare keep` on a day-200 save (run `20261204-190200`, build 3b904e038): `left_out=38983 kept=4460`, so 90 % of the links were still empty. The rest of the save grew more: 215,066 objects against 192,862 on day 3, so the left-out links were 18 % of the objects, not 22 %. The save took 2,610 ms full and 2,261 ms slim (the engine's `SaveContext::Save completed in` lines: 2.61 s and 2.238 s), 13.4 % shorter, and the file shrank from 161.6 MB to 134.9 MB. The war-state checksums of the two saves were equal. The check failed the 15 % gate, so the filter stays off.
- **Diplomacy-model toggle changes across save and load.** The engine makes a missing stance link from what its diplomacy model answers at load (`FactionManager.GetStanceLinkInternal`). A save made with the War of the Ring switch off and loaded with it on can turn a left-out neutral pair of a pledged realm into a war. This matters only when the filter is on.
- A filtered single player save that is later hosted in Coop is not tested. Coop replaces `GetStanceLinkInternal` and sends a message for each link it makes.
- In a scenario run the engine writes the config file after each save, while the run holds the "stop game on focus lost" setting at off. The run puts the setting back at its end; a game that dies between the two leaves it off.
- The filter's own time (about 44,000 questions to the diplomacy model) and the checksum's: 11 ms and 12 ms on the day-200 save.

## Performance

The filter runs once for each save, on the game thread, and allocates one table for the links that are kept. The checksum asks about every pair once at each save that runs the filter or a probe request (adding any missing links after waiting for async tasks) and once after the load of one. Nothing runs on other frames. With the switch off, an ordinary save costs three lookups (two in the request dictionary and one in the probe-name set).

## Changelog

- 2026-12-03: built, off in the build (#1713).
- 2026-12-04: the day-200 compare failed the 15 % gate (13.4 %); the filter stays off (#1713).

## GitHub Issue

- **Issue:** #1713: Saves stop the campaign for 2 to 10 seconds: see what fills them, leave the empty stance links out
- **Status:** Open
