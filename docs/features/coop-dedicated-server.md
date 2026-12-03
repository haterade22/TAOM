# Co-op dedicated server (operator page)

## Overview

How to stage, boot, stop and diagnose TAOM on the BannerlordCoop dedicated server. This is the operator page: the load work is [ADR-013](../adrs/013-server-safe-core-client-ui-submodule.md) and [taom-headless-server](../research/taom-headless-server.md), and the gating rules are [coop-interop](coop-interop.md). It restates none of them.

## Why This Exists

- **Vanilla behavior:** the v1.5.5 dedicated server loads the vanilla modules and a vanilla world.
- **TAOM requirement:** the server has to load TAOM's simulation, its map and the Armory's creature data.
- **Without this page:** the boot steps, the stop trap and the known log noise lived in a research plan, one stale bullet in coop-interop and a lookup row.

## Status

| Claim | State |
|---|---|
| Bannerlord v1.5.7 (current target since 2026-11-10) | **A vanilla server works on v1.5.7; TAOM stages, its boot waits for a save.** Steam's Dedicated Server moved to v1.5.7 on 2026-11-10 (buildid 26569029; its starter still targets .NET 8). Coop's v1.5.7 port is on its `bannerlord-1.5.x` at `83c46b153`, and the server repo's pins are on its `bannerlord-1.5.x` at `f285cce`. A vanilla stage with that Coop build loaded a v1.5.6 save, passed the load repairs, reached SERVING and autosaved twice, with no exception in its log. A TAOM stage of the installed build passes `ServerLoadGateTests` (7 of 7); its boot waits for a TAOM save, because `taom156` was gone from the save folder that night. A v1.5.7 client cannot join a v1.5.6 server: Coop compares the game version (`ModuleValidator.ValidateGameVersion`). See [v1.5.7-impact](../migration/v1.5.7-impact.md) |
| Bannerlord v1.5.6 (the target until 2026-11-10) | **The server works on v1.5.6; a client join is owed.** Steam's Dedicated Server moved to v1.5.6 on 2026-10-30 (build 26320246; its starter needs .NET 8). With server PR #115 (the staging bundles the runtime the engine asks for), a vanilla stage booted to SERVING, autosaved and reloaded, with 0 exceptions. A TAOM stage of the installed v2.0.36 build (with #105's map cache) passes `ServerLoadGateTests`; its boot waits for a save made on a v1.5.6 client (the v1.5.5 `taomcoop2` predates Ered Luin and the Tharbad swap, so it would loop). The client, TAOM and Coop's `bannerlord-1.5.x` are on v1.5.6; see [v1.5.6-impact](../migration/v1.5.6-impact.md) |
| Vanilla v1.5.5 server | Booted to SERVING, clients joined, battles fought, a client rejoined (2026-10-21 and 2026-10-22) |
| TAOM, spike build | Reached SERVING on 2026-10-22 and again on 2026-10-23 (probe boots, including the skeleton package). The spike was a throwaway worktree (`taom-headless-spike`, branch `spike/headless-local`, never pushed) staged as `stage-spike`; it was removed on 2026-10-30, and its uncommitted probes are archived on the desktop at `E:\CoopDS\spike-archive-20261022` |
| TAOM, committed build | Reached SERVING on 2026-10-23 (`0fb0e6c13`, deployed with the `bdef312b4` fix) on save `taomcoop2`: the 107-class `[ClientOnly]` line, exactly two `SKIPPED` screens, `failed=0` in OnSubModuleLoad (31 categories) and GameInit (79), autosaves every 5 minutes, 0 TAOM crash reports |
| Clients joining a TAOM server | One client on the same desktop, 2026-10-23: TAOM character creation, 11 in-game days with time running, Minas Tirith entered, a field battle fought and closed, the server autosaved during the battle. No `set_MapEventSide` exception. Two clients on two machines: owed |

## Parts and owners

| Part | Owner | What it does |
|---|---|---|
| `bin/Win64_Shipping_Server/` mirror, `DsAssetPackages/` | TAOM (this repo) | The assembled client folder mirrored for the server, and the creature skeleton package |
| `windows/run-windows.ps1` | `BannerlordCoop.DedicatedServer` repo (Garrett's) | Stages the engine and the extra modules, data only |
| `MapEventLoadCleaner`, the deserter fix | BannerlordCoop repo | Server-side repairs; nothing in this repo |

## Stage and boot

Stage with the server repo's script (its `-KeepSubModules` option and the rules for extra modules are in [taom-headless-server](../research/taom-headless-server.md), "Staging"). The script's exclude list does not name `DsAssetPackages`, so a module's package folder reaches the server. The script reads TAOM from the game install, not from this repo, so stage after a deploying build.

1. **Server map.** The server loads a stripped copy of TAOM_Map's `Main_map` from `-ModuleAssets`. Build it again after every TAOM_Map scene save: `navmesh.bin` must be byte-identical to the client's, because the server paths on it and the distance cache indexes its faces. The 2026-10-17 copy was stale by 2026-10-23 (navmesh 879,614 against 880,433 bytes).
   ```
   python -I <server repo>\scripts\strip_main_map.py "<game>\Modules\TAOM_Map\SceneObj\Main_map" <assets>\SceneObj\Main_map
   ```
   It prints `verify OK` and writes `extents.json`. `<assets>\DsAssetPackages` takes three packages copied from the client's `Modules\Native\AssetPackages` (`core.tpac`, `pack_3.tpac`, `pack_19.tpac`). Copy them from the client the server runs against: all three changed in v1.5.6, so the v1.5.5 set does not carry over.
2. **Stage** (PowerShell 7; `-KeepSubModules` is a hashtable, so it cannot pass through `pwsh -File` arguments: put the call in a script file):
   ```
   & .\windows\run-windows.ps1 -PrepareOnly -GameRoot <game> -DedicatedServerRoot <ds app> -ModuleAssets <assets> `
       -Modules 'TAOM.Dependencies','Native','SandBoxCore','Sandbox','LOTRLOME_Armory','TAOM_Map','TAOM','Coop','DedicatedServer.Windows' `
       -ExtraModules 'TAOM.Dependencies','LOTRLOME_Armory','TAOM_Map','TAOM' `
       -KeepSubModules @{ 'TAOM.Dependencies' = @('TAOM.Dependencies'); 'TAOM' = @('TAOM') }
   ```
   Check the staged `Modules\TAOM`: only the `TAOM` submodule, no `TAOM.Client.dll`, and `DsAssetPackages\taom_creature_skeletons.tpac` present.
Server PR #105 is merged (2026-10-30): the staging now builds the map from the installed TAOM_Map itself, and `<assets>` needs only the three packages (the log line is `map module 'TAOM_Map': stripped Main_map cache rebuilt`). Once #104 is merged, the `-KeepSubModules` argument falls away too: the staging picks TAOM's submodules from its manifest (see "Distribution").

3. **Data directory:** `server-config.json` (`saveName`, `port` 4200, `steam`, and the same `modules` list as above), `Game Saves\<saveName>.sav`, and `eula.txt`. The save must come from a campaign started with the installed TAOM release (see "Saves" below).

The data directory holds `eula.txt`. The operator accepts the EULA there. Never pass `--accept-eula` for someone else.

Boot, from the staged folder:

```
.\BannerlordCoopServer.exe --data-dir <dir>
```

Add `--no-tui` for a log-only run. With TAOM, also pass `--no-watchdog --region "EU 0 /DisableErrorReporting /suppress_message_boxes"`, as the co-op Server Tool does: without them the engine writes a report for each missing animation, and on 2026-12-03 a boot that lacked only `--no-watchdog` waited two and a half minutes for one of them. A healthy boot reaches LOADED, then SERVING, then an autosave. With no client connected the pulse line reads `timeMode=Stop players=0`.

## Stopping

**Trap:** if the launcher is ended hard (Task Manager, `taskkill /f`, `Stop-Process -Force`), its engine child `dotnet.exe TaleWorlds.Starter.DotNetCore.dll ... /dedicatedcustomserver` keeps running and holds UDP 4200. The next boot cannot bind and exits 3. The launcher kills the child only from managed hooks (Ctrl+C, process exit, the TUI stop path), which a hard kill skips.

- Stop with the TUI stop or Ctrl+C, or
- end the engine process too, then boot.

## Creature skeleton package

`Main/_Module/DsAssetPackages/taom_creature_skeletons.tpac` (48,030 bytes and 8 skeletons on 2026-11-24: `adod_wolf_armature_unused`, `dwarf_skeleton_a`, `elephant_skeleton`, `horse_chariot_rein`, `horse_skeleton_chariot`, `skeleton_warg`, `spider_skeleton`, `troll_skeleton_a`; `python tools/build_ds_skeleton_pack.py` prints the current list). The server engine loads `<module>/DsAssetPackages/*.tpac` for every loaded module; the game client never reads that folder. The server stages the Armory's ModuleData but not its art, so without the package every Monsters bone lookup asserts. With it, Monsters objects loaded in 11.32 ms instead of 479,705 ms and the boot logged 0 bone warnings; a control boot without it reproduced the warnings.

| Task | Command |
|---|---|
| Plan only | `python tools/build_ds_skeleton_pack.py` |
| Rebuild | `python tools/build_ds_skeleton_pack.py --apply` |
| Drift gate | `python tools/build_ds_skeleton_pack.py --check` |

`--check` exits 0 when the committed file matches, 1 when it differs or is absent (an Armory art drop changed a skeleton), and 2 when an input is unreadable or a skeleton is ambiguous or missing. Inside `audit_armory_refs.py` a difference is a warning and never exit 1; `/armory-audit` runs it after an Armory sync. `/release` does not run it: run it before packaging ([release-process](../reference/release-process.md)).

It is not the deprecated `tpac_skeleton_extract.py`. That tool reused an item GUID as the package GUID and wrote TOC size 0, and the copy loaded beside the bundled one crashed the client (2026-06-14). The package here carries the cooked-package GUID every cooked tpac shares and the real TOC size, and sits where only the server looks. Never put a skeleton-only package in a path the client loads.

## Saves

**Trap:** a save made before the installed TAOM_Map added settlements (Cardolan and Rhudaur, 2026-10-23) makes the server load loop forever. `SandBoxNavigationCache` looks each cached settlement up with `Settlement.Find`, which returns null for a settlement the save lacks, and the cache read throws a NullReferenceException. TAOM's crash handler on `Module.OnApplicationTick` catches it, the loading state calls `CreateMapScene` again on every tick, and each retry fails with an `IOException` because the first read left the cache file open. The console repeats `CreateMapScene -> DedicatedServerMapScene` and `reading Main_map...` and the engine's memory grows (7 GB after about 580 retries). Fix: start a new campaign with the installed release and boot on that save. A healthy boot logs `settlement distance cache registered` once. Evidence: `E:\CoopDS\boot-play-oldsave.out`. Ered Luin's 31 settlements (2026-10-27) are expected to repeat it for a save made before them once the distance cache is rebuilt with their rows; not reproduced ([ered-luin.md](ered-luin.md) "Save Compatibility", #1041).

**Trap:** a TAOM save that one boot loads on the base game's map is damaged, and no line says so. `MobileParty.ComputePathAfterLoad` finds no navmesh face under a party's target, so it sets `MoveTargetPoint.IsOnLand` to false, and the next save keeps that. On every later boot with the right map the target has a face, but not a naval one: `ComputePath` fails the assert `Path finding target is not valid` for each such party on each tick, also while the campaign is paused. Measured on 2026-12-03: 1,006 of 2,421 parties, about 5 MB per second into `rgl_log_errors_<pid>.txt` in the engine's `ProgramData` log folder (5.4 GB in 17 minutes). On 2026-11-21 the same campaign filled the disk, and the server then logged `Failed to tick moving party` with an `IOException` for each party. Check the boot line `Main_map read OK, navmesh CRC=`: 567834611 is the base game's map (v1.5.6 and v1.5.7), and TAOM_Map's was 1890496593 on 2026-12-03. The co-op Server Tool puts TAOM's map on the server at each start, so this needs a boot without the tool. Fix: go back to a save from before that boot. Control run: the same campaign's client save, which no server had loaded, has 0 such parties on the same server, and its log does not grow.

## Known log noise

All are pre-existing and unfixed (2026-10-23).

- 75 to 90 "Voice def can not be found" message boxes per TAOM boot (dwarf and uruk voices): a staging gap found by the spike.
- A message box per missing hill troll animation (`anim_hill_troll_combat_walk1`, `anim_hill_troll_walk_*_staff` and more), about one every 0.3 s while trolls load: the server stages no Armory animation clips, only the skeletons.
- Hundreds of `Failed to get id for object of type "TaleWorlds.CampaignSystem.Clan"` per co-op boot.
- Three `[SaveLoad] ... UnknownSaveId` container warnings when the server loads a save made on a client: the server build has no definition for three saved types. Not yet traced; data in those containers may not survive a server save.

## Damaged saves and the co-op load repair

From the BannerlordCoop repo, not this one. `b18e9a7a2` adds `MapEventLoadCleaner`: at CampaignReady, before ServerRunningState, it finalizes or repairs half-finished player map events. Each stage's throw is logged as an Error, and parties that left the campaign are unregistered from the co-op object manager. Before it, one throw exited the server (exit 3).

- **Checked** (`5994a8322`): on a copy of a damaged save, 7 half-finished events were released and 7 parties unregistered; the server reached LOADED, SERVING and an autosave.
- **Checked once time runs** (2026-10-23, TAOM server, one client, 11 in-game days): no `set_MapEventSide` NullReferenceException in the server console. That save was a new campaign, not a damaged one; a damaged save with a client joined is still unchecked.
- **Deserters** (`66b2f7bbb`): v1.5 deserter parties, created with a null `PartyTemplate`, no longer log a server error per spawn.

## Open co-op follow-ups

Recorded in `doc/porting/bannerlord-1.5.x.md` in the BannerlordCoop repo.

- An unlisted live event is finalized without restoring unsaved state.
- The player pass `FinalizeEvent` publishes no `MapEventFinalized`.
- The E2E harness client looter sits at (0,0).
- A bandit component with null init args throws in the send handler.

## Distribution

BannerlordCoop is source-available since 2026-06-17: its `LICENSE` forbids copying, distributing, or using it in another project without written permission from its maintainers. The maintainer reports that permission for TAOM's compat module (2026-11-11). Coop builds are public: players get Coop from BannerlordCoop's own release, never from a TAOM package. The dedicated server is proprietary software of Bannerlord Coop LLC and is private: TAOM ships no part of it, and a guide must not tell players to take a build from our checkouts. The Workshop Coop item stays on Bannerlord 1.4.8.

The TAOM download ships `TAOM.CoopCompat` ([coop-compat.md](coop-compat.md), [ADR-014](../adrs/014-separate-coop-compat-module.md)), as in Garrett's plan of 2026-10-23: it depends on both Coop and TAOM, and the server runs the same modules. Points to settle with him: the 1.5 item's module id, advance notice of Coop updates (co-op's join check compares exact versions), and `TAOM.CoopCompat` in the server's module list after TAOM (its place against Coop does not matter). He asked for the staging work as PRs:

| Change | Where | State |
|---|---|---|
| An extra module without a `-KeepSubModules` entry keeps the submodules the engine loads (a `DedicatedServerType` of `none`, `matchmaker` or `community` drops one; `IsNoRenderModeElement` never does) | [server PR #104](https://github.com/Bannerlord-Coop-Team/BannerlordCoop.DedicatedServer/pull/104) | Merged 2026-11-05 (inside #133) |
| The server map is built from the last map module's own `SceneObj\Main_map` with `strip_main_map.py`, cached and rebuilt when `navmesh.bin` or `scene.xscene` changes | [server PR #105](https://github.com/Bannerlord-Coop-Team/BannerlordCoop.DedicatedServer/pull/105) | Merged 2026-10-30 (`f8d71d7`) |
| The core `TAOM` submodule carries no client-only tag (B9) | TAOM `316072f40` | On trunk |
| The staging bundles the .NET runtime the engine's starter names (6.0 for v1.5.5, 8.0 for v1.5.6) | [server PR #115](https://github.com/Bannerlord-Coop-Team/BannerlordCoop.DedicatedServer/pull/115) | Closed 2026-11-06 without a merge: the v1.5.6 base images (#127) and #133 carry .NET 8 |
| Mod pack images: `packs/<id>/pack.json` names the load order, module versions, the source archive's SHA-256 and the starting save; `prepare-pack-layer.ps1` and `linux/Pack.Dockerfile` add one layer on the server image. `packs/taom/` runs TAOM v2.0.36 on the v1.5.6 Linux server | [server PR #133](https://github.com/Bannerlord-Coop-Team/BannerlordCoop.DedicatedServer/pull/133) (Garrett) | Merged 2026-11-05; v1.5.7 base images, a TAOM archive built for v1.5.7 and its hash are owed |
| The server descriptors, the `GameVersionGuard` fallback and the TAOM pack's game version move to v1.5.7 | server `bannerlord-1.5.x` `f285cce`, boot record `2d52652` | Pushed 2026-11-10 |

With all three, TAOM stages with only `-Modules` and `-ExtraModules`, and TAOM_Map needs no shipped server map. Two questions are open on #104: whether the release launcher should stage mod modules (today only `run-windows.ps1` does), and whether the README's Host-button sentence is stale (the Host button starts `Bannerlord.exe` on both Coop branches). The community install page draft waits for the distribution answer.

## Key Files

| File | Purpose |
|------|---------|
| `Main/_Module/DsAssetPackages/taom_creature_skeletons.tpac` | The skeleton package |
| `tools/build_ds_skeleton_pack.py` | Builds and checks it |
| `tools/audit_armory_refs.py` | Warns on skeleton-package drift after an Armory sync; its companion checks (section 7 of its docstring) fail the verdict |
| `Main/TAOM.csproj` | `MirrorWin64ShippingClientToServer` |

## Tests and gates

- `TAOM.Tests/Infrastructure/ServerLoadGateTests.cs` reads a staged server root from `TAOM_DS_STAGE` (default `E:\repos\BannerlordCoop.DedicatedServer\.stage-win\engine`); inconclusive when absent.
- `python tools/build_ds_skeleton_pack.py --check`
- `python tools/audit_armory_refs.py`

## Changelog

- 2026-12-03: the base game's map trap and the two engine switches recorded, from runs with Coop v0.1.8 and TAOM v2.0.43.
- 2026-11-11: Coop PR #4630 merges `development` into `bannerlord-1.5.x` again and passes the unit, harness and E2E suites on v1.5.7; PRs #4631 to #4634 follow it. The server side is unchanged: the v1.5.7 base images, a TAOM v1.5.7 archive and a TAOM save are still owed.
- 2026-11-10: v1.5.7. Coop's port (`83c46b153`) and the server repo's version pins (`f285cce`) are pushed to their `bannerlord-1.5.x` branches. A vanilla v1.5.7 server served and autosaved; the TAOM stage passes the server load gates. #104 and #133 are merged and #115 is closed.
- 2026-10-30: the server runs on v1.5.6. Steam's Dedicated Server moved to v1.5.6 (.NET 8); server PR #115 makes the staging bundle the runtime the engine asks for, and a vanilla stage booted, autosaved and reloaded. The DS asset packages must come from the v1.5.6 client. #105 is merged; the TAOM stage passes the server load gates and waits for a v1.5.6 save.
- 2026-10-23: page created. Skeleton package (`61276c182`, #972) and the audit check (`12afef4d2`) landed; the TAOM boot to SERVING is recorded for the spike build only.
- 2026-10-23: the committed build reached SERVING and one client played (map, town, battle). Staging steps, the old-save loop, the troll animation and `UnknownSaveId` noise, and the distribution plan recorded.

## GitHub Issue

- **Issue:** #964 epic, #968 ADR-013, #972 skeleton package (closed)
- **Status:** Open (two clients on two machines, a boot staged with server PRs #104 and #105, and the distribution agreement owed)

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/orientation.md](../ai-includes/orientation.md)
- [docs/features/coop-interop.md](./coop-interop.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/module-taom.md](../modding/module-taom.md)
- [docs/reference/bannerlord-animation-system-map.md](../reference/bannerlord-animation-system-map.md)
- [docs/reference/bannerlord-engine-and-toolchain.md](../reference/bannerlord-engine-and-toolchain.md)
- [docs/reference/doc-lookup.md](../reference/doc-lookup.md)
- [docs/reference/feature-map.md](../reference/feature-map.md)
- [docs/research/taom-headless-server.md](../research/taom-headless-server.md)

<!-- backlinks-end -->
