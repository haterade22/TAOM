# Adoption review: Bannerlord Bridge (kvilcins/bannerlord-bridge), 2026-12-01

Procedure: [external-repo-adoption.md](../ai-includes/external-repo-adoption.md). Issue: #1674.

## What it is

A Blender 5 add-on, MIT, by a known community armour modeller (credited in its README as GuglagEnabler and katdou).
It takes an armour set modelled in Blender to a working Bannerlord item with no Modding Kit step: weights from the
vanilla body with a rule per armour slot, glove morphs, a `_slim` body twin, LODs, materials and textures, item XML,
and the binary package and cache files written directly into a module.

- Read at commit `a0be1bf2` (2026-11-29, two commits, one star): 8 Python files (9,742 lines), two manuals,
  a release zip and one `.blend` of reference rigs.
- Six of the eight Python files are adapted from **theartur2000/bannerlord-editor-free-sdk** (MIT, 2026-10): the
  package, cache, material, texture and mesh-stream writers. The add-on's own part is `__init__.py` (6,544 lines:
  the Blender work and the UI) and `platform_support.py`.
- No earlier review of either repo is in [adoption-history.md](adoption-history.md).

## Security pass

Read, not run. Nothing was installed and Blender never opened the `.blend`.

| Check | Result |
|---|---|
| Network | None. No `urllib`, `requests` or `socket`; the only URLs are `steam://rungameid/...` handed to the OS, and source links in comments. |
| Code execution tricks | No `eval`, `exec`, `compile`, base64, `marshal`, `pickle` or `ctypes`. `importlib.reload` reloads its own two modules. |
| Processes | `tasklist` or `pgrep` to see if the game runs; `os.startfile` or `xdg-open` for a folder or the Steam URL; the game launcher by path. |
| Credentials | None read. The credential sweep of the procedure found nothing. |
| Writes outside its folder | The chosen module (packages, cache files, `items.xml` with a `.bak`), a new module skeleton, three process environment variables, and one registry value: `HKCU\Software\TaleWorlds\RGL\fbx_import_settings\convert_to_unit`, backed up once to a JSON file in Blender's config folder. |
| Deletes | Its own export-state file, and a module folder it failed to create (`shutil.rmtree` on the folder it had just made). |
| Release zip | Every code file in `BannerlordBridge-5.5.8.zip` hashes the same as the repo file (SHA-256, first 12 hex digits compared). |
| `.blend` | Decompressed and scanned as bytes: two embedded text blocks, a split-normals helper and a vertex-group delete loop, neither with a network or process call. Whether either is set to run on load was not read. |
| `audit_claude_config.py --external` | Not run: the repo holds no skill, hook or agent config, which is what that tool reads. |

**Verdict.** Safe to learn from. Safe to install for an artist who accepts that it writes into the chosen module and
sets the one registry value; TAOM does not install it, by the procedure's rule.

## Novel against duplicate

| Add-on part | TAOM today | Verdict |
|---|---|---|
| Cache (`.rdc`) file layout, reader and writer | None. `check_rdc_entries.py` tests that the file exists; every tool-written package waited for a Kit save (#616) | **Tier 1, built**: `tools/tpac_rdc.py` |
| Mesh entry rule (keyed by the hash of the edit data) | Unknown here until this review | **Tier 1, built**: the `check` gate and the `cook` path rest on it |
| Vertex-stream builder (edit data to the 14 streams, Forsyth triangle order, QTangent) | None | **Tier 2, measured, not ported**: 11 of 14 streams exact on 300 meshes |
| Edit-data and metamesh record layouts | `tpac_clone_metamesh.py` treats both as opaque bytes | Tier 2, with the stream builder |
| Texture cook (BC1, BC4, BC7 encoders, mips, pixel hash), material record writer | `generate_rivendell_materials.py` clones a template; a tool-built texture package once crashed the Kit | Tier 2: read, not measured |
| Clip cache writer, FBX take to animation package | PowerShell clip tools on TpacTool | Skip here: review it with the full SDK |
| Weight rules per armour slot, twist fill | `reskin_to_human_skeleton.py` does the transfer, with no slot rules | **Tier 1, recorded** as trial values in [armour-piece-skinning.md](../reference/armour-piece-skinning.md) |
| `_slim` twin recipe | No tool; 637 slim meshes ship | **Tier 1, recorded** |
| Glove morph bake, bracer detection | `transfer_hand_morphs.py` for race hands; nothing for gloves | **Tier 1, recorded** |
| Alpha cutout material settings, FBX presets by mesh kind, the Kit's unit registry value | Scattered or absent | **Tier 1, recorded** |
| LOD chain | `add_mesh_lods.py`, with ratios measured on the Armory | Duplicate: TAOM's is better grounded |
| Item XML from built-in templates | The armour generators and validators | Duplicate |
| Incremental export by fingerprint | No direct exporter to speed up | Skip |
| Steam detection, launchers, module scaffold, the panel UI | Not needed | Skip |

## What TAOM measured

All on the live `LOTRLOME_Armory`, game v1.5.7, 2026-12-01. Details in [rdc-format.md](../reference/rdc-format.md).

1. **The cache layout holds.** 4,627 cache files, 64,791 rows: every file parses by the reviewed layout and re-packs
   byte for byte.
2. **The mesh rule holds.** All 57,796 edit segments of 587 mesh packages have a vertex-stream row keyed by the
   metamesh GUID and the segment GUID, with the segment's own hash as `h1`.
3. **A clone's cache file can be written from files.** The #616 clone package's cache file, rebuilt from other
   packages' rows, equals the Kit's file byte for byte. For 68 of the 69 packages that share all their edit data
   with another package the rebuilt rows equal the Kit's; the 69th has left-over rows in the Kit's file.
4. **The stream builder is close, not exact.** On 300 meshes it reproduces 11 of the 14 attribute streams exactly;
   the half-float position differs on 92 meshes, the QTangent on 185, one weight stream on 1.

## What was built, and how it differs from the source

- **`tools/tpac_rdc.py`** (`list`, `check`, `cook`), written for TAOM on top of `tpac_clone_metamesh.py`'s parser.
  It shares no code with the add-on.
  - The add-on always builds a stream from geometry. `cook` copies the stream the Kit already cooked for the same
    edit data, so for a clone the result is the Kit's bytes, with no rounding question.
  - The add-on has no check of an existing module. `check` is a gate over all of one: it found 0 problems in the
    Armory and would name a package whose edit data changed after its cook.
  - Dry run by default, never overwrites, refuses rather than writing a partial file, exits 2 while the game or the
    Kit runs.
- **Docs:** [rdc-format.md](../reference/rdc-format.md) and
  [armour-piece-skinning.md](../reference/armour-piece-skinning.md); pointers from `tpac_clone_metamesh.py`,
  `check_rdc_entries.py`, `tools/README.md`, [tpac-static-prop-authoring.md](../reference/tpac-static-prop-authoring.md),
  the Blender asset skill and the doc lookup.

## Review of the port

One independent reviewer read `tools/tpac_rdc.py`, ran 15 single-line mutations against the tests and fed the tool
hostile files. It found no path that overwrites or damages a cache file. Its confirmed findings, all fixed with a
test each:

- A corrupt table-size field made `list`, `check` and `cook` crash (the tool read that many bytes before it
  checked them). The read is now bounded by the file size, and such a file is `UNREADABLE`.
- A packed edit segment that does not unpack crashed `cook`; it is now a refusal. A donor row is unpacked and its
  size compared before its bytes are used.
- A failed write could leave a `.part` file, and a cache file that appeared during the write raised a traceback.
  Both are now refusals that leave nothing behind and keep the other file.
- The offset check in the reader had no test (the one mutation of 15 the tests missed).
- `check` could exit 0 with no segment compared (a module whose mesh packages have no cache file). It now fails
  with "nothing checked". A tpac that does not parse is named `UNPARSED`; it still does not fail the run, because
  a module may hold packages of an older version.
- The process check passed when `tasklist` failed. An unreadable process list now blocks the write.

Not changed: the reviewer noted that `tools/run_fords_autorun.py` also treats `Watchdog.exe` as a sign of an open
Kit. `cook` keeps the three process names `tools/elephant_write_masters.py` uses.

## Second pass: the exporter (2026-12-01, #1676)

The maintainer's word after the SDK review: use what the add-on's authors converted, do not write the conversion
again. A diff against the SDK at `21190772` showed what is theirs:

- `bannerlord_mesh_writer.py` (454 lines) and `bannerlord_blender_mesh.py` (267 lines) are their own work: a mesh
  writer with LODs, morph frames and input checks, and the Blender mesh converter.
- `bannerlord_tpac_sdk.py`, `bannerlord_tw_formats.py` and `bannerlord_pngio.py` are an older copy of the SDK's
  modules with the import names changed. The current SDK is ahead of them (more texture formats, more clip cache
  layouts).
- Its export writes textures as uncompressed RGBA with no mips, and a material from one Native template. TAOM does
  not take that path: a staged mesh binds to the Kit-made material of the same name.

A measured trial ran the two files, unchanged, in headless Blender 5.3 on TAOM assets and compared the result with
the Kit's package of the same FBX. The outcome, the three things TAOM's wrapper adds (frame, weld of meshes with
shape keys, Kit names and materials) and the open differences are in
[kitless-mesh-export.md](../features/kitless-mesh-export.md). In short: positions and UVs equal the Kit's on four of
five assets; none passes the whole gate, because about 45 percent of the triangles are quads split along the other
diagonal; three assets also differ in skin weights or triangle counts, cause not found.

The two files are vendored byte for byte in `tools/mesh_package/vendor/` with both licences. This was a measured
trial of outside code on the maintainer's word: run from a scratch clone and then from the vendored copies, output
only into scratch folders, nothing installed into Blender and nothing registered.

## Recommended next

1. **Review theartur2000/bannerlord-editor-free-sdk as its own source.** It is the origin of the format code and is
   far wider than the add-on's subset: cloth, PhysX cooking, navmesh, terrain, scenes, particles, sound, world map,
   skeletons, an install and test harness, an MCP server. Its description says it is built for AI agents to make
   mods without the Kit, which is the work TAOM hands to the maintainer today.
2. **A TAOM stream builder with the Armory as its gate** (Tier 2 above), the step that would let a new mesh go from
   Blender to the game with no Kit import.
3. **A slim-twin tool and the slot weight rules in `reskin_to_human_skeleton.py`**, each after a trial on one piece.

## Not done

- No game run loaded a cache file this tool wrote. For a clone the file equals the Kit's, which the game loads.
- Nothing from the add-on ran, in Blender or outside it. The armour recipe is its authors' practice, unmeasured.
- The stream-builder trial used the add-on's functions copied into a scratch file; that copy is not in the repo.
