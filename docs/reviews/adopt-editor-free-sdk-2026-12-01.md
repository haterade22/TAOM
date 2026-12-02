# Adoption review: Bannerlord Editor-Free SDK (theartur2000), 2026-12-01

Procedure: [external-repo-adoption.md](../ai-includes/external-repo-adoption.md). This is the origin of the format
code in the add-on reviewed the same day ([adopt-bannerlord-bridge-2026-12-01.md](adopt-bannerlord-bridge-2026-12-01.md),
#1674). Nothing was installed and none of its code ran. Nothing is ported by this review; it ends in a ranked list.

## What it is

`theartur2000/bannerlord-editor-free-sdk`, MIT, read at commit `21190772` (2026-10-15, 86 commits, 85 files). Its
README calls it a modding SDK for AI agents: one command line (`bl`, also an MCP server) that writes the game's files
with no Modding Kit, starts the game unattended and talks to the running game. It grew out of a total conversion with
about 34,000 assets. It targets **game v1.4.8**; TAOM runs v1.5.7, so every layout below is unproven here until
measured.

It covers far more than the add-on carried: textures in twelve formats, materials, static and skinned meshes,
skeletons with ragdoll, animations, clips and clip caches, collision bodies cooked with the game's own PhysX library,
cloth, morphs, particles, whole scenes (terrain, navmesh, flora, light probes), the campaign map, sprite sheets, FMOD
banks, validators for data faults that crash the game, a package merger, a test harness, minidump helpers and a
Ghidra batch script.

## How this review was done

- Security pass and README: the main session, by hand.
- The four areas of the code (asset formats; physics, cloth and validators; scenes and world; harness and agent
  workflow): one reader agent each, text only, with file and line for each claim.
- Claims this record leans on were then checked by the main session, on the SDK text or with a probe on the live
  install. A line marked **TAOM** is such a measurement. A line marked **reader** was read by a reader and not
  re-checked. Everything else is the SDK author's statement.

## Security pass

| Check | Result |
|---|---|
| Network | None in any `.py`, `.ps1`, `.tpl`, `.java` or workflow file. The MCP server speaks over stdin and stdout only. |
| Code execution tricks | None. `__import__` loads its own modules and reads library versions. |
| Native code | `sdk/physx_cook.py` loads the game's three PhysX DLLs with `ctypes` and calls the cooker through a hard-coded vtable order. A different PhysX build would crash the Python process, not the game. |
| Processes | PowerShell scripts with `-ExecutionPolicy Bypass` that are its own files; `dotnet build`; FMOD Studio's command line; the game's sprite generator; `mklink /J`; `tasklist`. The harness stops only the game process it started. |
| Writes | The game's `Modules` folder (install, with backup, manifest and revert), a per-user SDK home, the terrain shader cache under `ProgramData` (deleted after a layer change), the game's config files during a test run (restored after). |
| In-game bridge | A C# template that polls a folder in the module twice a second and runs one of 22 fixed commands. Off unless a file or an environment variable switches it on. No authentication: any local process can write a request. Four commands change campaign or mission state (reader). |
| Credentials | None read; the sweep found nothing. |
| `audit_claude_config.py --external` | 85 files, 5 HIGH, 16 MED. All five HIGH read by hand: one is the letters "nc" in a docstring, four are the local process calls above. No finding stands. |

**Verdict.** Safe to learn from. Not installed, by the procedure's rule; an install would also bring a dry-run-off
default for its `install` command, which TAOM's rule for tools that write outside the repo forbids.

## What TAOM measured

All on the live install, game v1.5.7, 2026-12-01, with TAOM's own readers.

1. **The clip cache rule holds.** The Armory's caches hold 1,571 clip rows (type `6f131e6c`, data version 2 on all).
   On every row the owner and the data id are the same GUID. For the 1,481 rows whose clip is in the loose `Assets`
   tree, the second hash equals the clip item's stored checksum on 1,481, and the first hash is the stored hash of an
   animation's data segment in the Armory on 1,475 (the other 6 name masters outside the Armory). So a clip row names
   the clip record and the animation it was cooked from, as a mesh row names its edit data.
2. **The hit-IK freeze rule flags the hill troll.** The SDK and its author's note on native hangs describe a hard
   freeze "on the first hit on a jaw, toe, heel, cape, claw": a blow that plays no hit reaction starts an IK chain on
   the struck bone, and if that bone has a hit capsule but no IK joint while a near ancestor has a joint, a worker
   thread loops forever (their function name `ik_solve_type5_hit_chain`, at a v1.4.8 address). On the vanilla
   `human_skeleton` the toes have no hit capsule (radius -1). On the live `troll_skeleton_a`
   (`hill_troll_a_geo.tpac`) `l_toe0` and `r_toe0` carry a hit capsule of radius 0.28, have no IK joint, and their
   parent `l_foot` / `r_foot` has one. That is the exact shape the rule names.
   - **Not shown:** that the rule holds on v1.5.7, or for an agent that plays hit reactions. No troll freeze is
     recorded in `troll-race.md` or the animation lessons. Applied to every skeleton, the same test also flags the
     vanilla horse's four hooves, and vanilla horses are struck all day without a freeze, so the rule as written is
     wider than the fault. Treat the troll's toes as a risk to settle, not a proven defect.
   - **Settled later the same day (#1682):** the v1.5.7 solver is at RVA `0x756B00` and its loop has no exit
     for the troll's toes. Two corrections to the note: a blow that plays a light, medium or heavy reaction starts
     the IK too, and only a humanoid agent reaches it, which is why horses never freeze. Any joint counts, not only
     an IK joint. [hit-ik-hang.md](../reference/hit-ik-hang.md), `tools/audit_hit_ik.py`.
3. **The mount freeze rule does not apply to today's data.** The note's second rule (a monster's
   `body_rotation_reference_bone` that is a skeleton root freezes a mounted battle) was joined over 71 monsters, 56
   action sets and 170 skeletons of Native, SandBox, SandBoxCore, the Armory, TAOM and TAOM_Map: one monster carries
   the attribute, and its bone is not a root. XSLT-patched monsters were not expanded.
4. **The terrain shader cache is where the SDK says.** `ProgramData/Mount and Blade II Bannerlord/Shaders/` holds
   `CoreShaders` and `TerrainShaders`, and `TerrainShaders` has a `TAOM_Map` folder. TAOM's shader cache work covers
   `CoreShaders` (reader).

## Ranked recommendation

### Tier 1: worth a TAOM tool, with a gate on live files

| # | What | TAOM pain it removes | Gate with no game run | Risk |
|---|---|---|---|---|
| 1 | **Settle the hit-IK rule on v1.5.7, then gate it.** Find the solver in the v1.5.7 client with `tools/native_decompile.py`, read its loop, and state the real condition. Then a skeleton audit built on `tpac_skeleton_dump.py`. | A possible hard freeze in battle on the hill troll, and on any creature whose hit capsules TAOM fitted by tool | The audit reports 0 on every vanilla humanoid skeleton and names the troll's toes | The cure (no hit capsule on the toes) changes what a blow can strike: the maintainer's decision |
| 2 | **Clip rows in `tpac_rdc.py check`.** Report a clip row whose hashes no longer match its clip record or its animation. **Done 2026-12-01** (#1674): 1,481 clips, 0 problems. | A clip package patched after the Kit cooked it plays from a stale cache, with nothing in the log | Measured: 1,481 of 1,481 and 1,475 of 1,481 match today, so the Armory is clean and the gate starts green | Small. The 6 masters outside the Armory need a second module in the index |
| 3 | **Clip cache encoder.** Write the cache row of a new clip from its master and its key range. | Every clip tool ends with "needs a Kit save for its RuntimeDataCache entry" | Encode all 1,481 rows: header fields, key, version, hashes and trailer exact; rotation error against the source no worse than the Kit's own on the same row (measure the Kit's error first) | The SDK re-encodes "within 0.006", never byte for byte; its encoder caps rotation at 16 bits and the root at 20 while live rows use up to 18 and 19; it cannot write a clip without a root channel or with raw position keys (reader) |
| 4 | **Vertex stream builder** (from the first review). | A new mesh needs a Kit FBX import | All 57,796 Armory edit segments against the Kit's streams; 11 of 14 streams already match | The record fixes 28 bones for a skinned mesh; TAOM rigs have up to 62 (reader) |
| 5 | **A read-only query bridge into the running game**, written to TAOM's architecture: state, ground height, ray cast, settlement data, and a picture into the run folder. | Closed issues that wait for a look in game. `run_fords_autorun.py` already saves pictures at set times; it cannot ask the game a question or choose the view | A custom battle run whose answers match its own log lines | A C# feature with an entry point change; armed by environment only; no command that writes campaign state; co-op must refuse it. Wants a design round first |

### Tier 2: useful, smaller or less certain

| What | Note |
|---|---|
| Clip partner check | A clip whose action type has a partner in Native needs one in its own action set, or a blend request reads a clip index of -1 (a native crash, per the SDK). TAOM holds the fact, not a gate. Vanilla must report 0 first. |
| Monster and skeleton cross-checks | `ragdoll_*` monster bones need a ragdoll body; `fall_blow_damage_bone` index under 28; look and IK chain bones need joints and length. None is in TAOM's docs (reader). Run as a report on the Armory before any becomes a gate. |
| Settlement gate on the navmesh, offline | The SDK says a gate position off the party navmesh crashes the distance cache. TAOM's check needs a loaded campaign; its own `scene_bin.py` could do it from files. |
| Terrain shader cache tool | List `TerrainShaders/<module>/<scene>` against the scenes and flag a scene whose layers changed after its cache. The SDK says a stale one draws the terrain black. |
| Saves folder guard and Event Log lines in the unattended runs | The SDK's harness moves new save files aside and collects crash events; TAOM's runners do neither (reader). |
| Minidump helpers | A real x64 unwind, threads by CPU time, memory reads. TAOM's triage tool decodes a dump but stops at a return-address scan (reader). |
| Collision body reader and PhysX cook check | Would let a `bo_` body be checked, and later written, from files. Its author cooked all 16,655 shipped hulls byte for byte on v1.4.8; a written body has drawn ray casts in game there. |
| Cloth cook reader | Would answer the open point in [rdc-format.md](../reference/rdc-format.md): 125 Armory cloth rows carry version 0. The SDK's "the engine rejects another version" has no evidence behind it (reader). |
| Texture writer, animation master from FBX | Both new for TAOM. A tool-built texture once crashed the Kit, cause unknown. |

### Skip

| What | Why |
|---|---|
| The `bl` command line, the MCP server, `install.py`, the project scaffold | TAOM has its own tools, claims and write rules; `install` writes by default |
| Package merging | Releases already ship the Kit's merged `AssetPackages`; the gain is the dev install's load time only, on an unversioned module |
| Sprite sheets, scene readers, scene pictures, flora read, material by template, checksum and dedup tools | TAOM has each (reader) |
| Campaign map height textures | The live `TAOM_Map` main map has no `terrain_render_version`, the switch that route needs (reader) |
| Scene generation, light probe bake, FMOD banks, PSK import, scene slots | No TAOM pain names them today. Scene generation is the SDK's strongest part; raise it again if battle maps by rule are ever wanted |

## Engine statements worth a check

The SDK's, for v1.4.8, unmeasured here. A reader found none of them in TAOM's docs.

| Statement | Source |
|---|---|
| A module's `Assets` folder is read only if the module also has an `AssetSources` folder | README "Engine behavior" |
| A scene folder that did not exist at game start cannot load; zero-byte files are enough at start | README |
| After a scene's first load its `terrain.bin` stays open until the game exits | README |
| A terrain layer without an area map must name it `none`; an empty name draws black | README |
| A terrain node with fewer than 16 weight slots crashes on load now and then | README, `terrain.py` |
| A module item that reuses a Native GUID is dropped by the engine | `tw_formats.py` |
| An orphaned clip cache with the same clip name crashes the first agent spawn, so a rewritten clip keeps its ids | `tpac.py`; this disagrees with TAOM's note that an entry whose package is gone is never read |
| A movement clip needs the `bip_mov_ik` data of a Native run clip or the first spawn crashes | `tpac.py` |
| A clip name of 64 or more characters fails fast at start-up | `validate.py`; TAOM holds 63 as the limit, with no gate |
| Ray casts miss triangle-mesh bodies of entities loaded with a scene | `Bridge.cs.tpl` |
| Opening a mission during character creation hangs the game | `docs/AGENTS.md` |

## Related source

The SDK's README points to `rehan-remade/universal-modder` (MIT), a knowledge base that holds the notes behind the
code: editor-free assets, custom races and creatures, and native crashes and hangs. Only the last was opened here,
for the hit-IK rule. Its catalogue of native crash sites with the data fault behind each is the natural next read,
as its own review.

## Not done

- No game run, and nothing from the SDK executed, so no SDK claim is confirmed beyond the four measurements above.
- The readers' tables were spot-checked, not re-read line by line. One spot check that looked like an error in the
  harness table was a false match in the check itself.
- `tests/run_offline.py`, `selftest.py` and `scaffold.py` were read for structure only.
