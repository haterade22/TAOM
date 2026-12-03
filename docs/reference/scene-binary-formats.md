# Scene binary files: `navmesh.bin` and `terrain.bin`

The layout of the two packed files in a scene folder (`<module>/SceneObj/<scene>/`), for reading. TAOM reads them
with `tools/scene_bin.py`. One thing is written: `regroup` changes the group ids and the level masks of faces in a `navmesh.bin` (#1705, below).

**Where each fact comes from.** Three sources, named on every claim that matters:

- **Engine:** the game's own reader in `TaleWorlds.Native.dll`, v1.5.7 `Win64_Shipping_Client`, read as C with
  `python tools/native_decompile.py --rva 0x1B7760` (the scene's navmesh loader, found through the string
  `/navmesh.bin`) and `--rva 0x3FF1C0` (the mesh parser it calls), 2026-11-28.
- **TAOM:** measured on `TAOM_Map`'s installed scenes on 2026-11-28 (58 with a `navmesh.bin`, 66 with a `terrain.bin`).
- **Viewer:** Urien586's `bannerlord-scene-viewer` `FORMATS.md` (MIT, read at `36faa6a`, 2026-11-26), worked out from
  two multiplayer scenes. It gave the first map of both files; where TAOM's files or the engine disagree, this page
  says so. Review: [adoption-history.md](../reviews/adoption-history.md), #1643.

All numbers are little-endian.

## The packed block

Both files wrap their data in the same 40-byte header followed by one LZ4 block (no frame) [TAOM: the navmesh and
all five terrain parts of Helm's Deep unpack with it]:

| Offset | Type | Meaning |
|---|---|---|
| 0 | u64 | compressor type: 2 and 3 are LZ4 high compression, 3 at its highest level [Engine, `0x43FA20`, `0x242840`]. 3 in every file read |
| 8 | u64 | unpacked size |
| 16 | u64 | block size: this header plus the packed bytes |
| 24 | u8 | error flag of the compressor, then 7 bytes that it does not set |
| 32 | 8 bytes | a memory address of the program that packed the file: the compressor's result holds a text object here, and the whole result is written [Engine, `0x242840`]. In all 487 installed scene navmeshes it is below 2^48, and scenes with different content share values [TAOM, 2026-12-02] |

## `navmesh.bin`

`RNM1`, a u32 (file size minus 8), then one packed block at offset 8, so the LZ4 data starts at offset 48.

**What the loader accepts** [Engine, `0x1B7760`]: a first word of `RNM1` is unpacked and parsed. A first word of
100 is treated as an older form and is not unpacked [Likely: the branch is read, the old form was not seen]. Any
other first word logs `Warning: Navigation mesh file is not compatible!` and the file is not parsed.
`tools/scene_bin.py` reads `RNM1` only and names the 100 case in its error.

**Writing it.** `scene_bin.regroup(data, {face index: id}, {face index: level mask})` puts both into the unpacked body in place, packs it with LZ4 high compression at level 12 and
corrects the two sizes. With no change it gives back the same file: 471 of 471 installed `NMG8` and `NMG9` files, byte for byte (2026-12-03). It refuses a file that
does not. `tools/repaint_siege_navmesh.py` uses it.

**A navmesh prefab** (`Native/NavMeshPrefabs/*.bin`, the navmesh that a siege tower carries) is a u32 size and then the same body,
not packed. `read_navmesh_prefab` reads it.

**Body** (`NMG9` in every TAOM_Map file; `NMG8` in 119 vanilla scene files and 11 tower prefabs; `NMG7` in 16 vanilla files, which the
reader refuses; the parser also accepts `NMG1` to `NMG6` with fewer fields):

- `NMG9` or `NMG8`
- u32 vertex count, then `f32 x, y, z` per vertex. z is height.
- u32 edge count, then 24 bytes per edge: `i32 -1, v0, v1, -1, -1, 0` [TAOM: those four constants hold on all 37,600
  edges of `Main_map`]. In `NMG8` an edge has 20 bytes: the last field is missing. With that size the files end in the known
  260-byte tail. In memory the engine keeps up to two faces per edge [Engine].
- u32 face count, then per face:

| Field | Type | Meaning |
|---|---|---|
| n | u32 | 3 or 4 |
| vertices | n x u32 | vertex indices |
| edges | n x u32 | edge indices; `edges[k]` joins `vertices[k]` and `vertices[k + 1]` |
| record version | i32 | 2 in every face read. It decides the next two fields [Engine] |
| byte field | i32 | only when the version is 2 or more. The engine keeps its low byte per face. 0 on almost every face; 1 or 2 on a handful (Helm's Deep 4 faces, Minas Tirith 8). Meaning not established |
| **face group id** | i32 | only when the version is 1 or more. The id scripts and `TerrainType` use (below). When the engine merges a navmesh prefab it adds a base offset to this value [Engine: the parser's fifth argument is added to it] |
| unknown | i32 | 0 on every TAOM_Map face read |
| flags | i32 | a bit mask. From `NMG6` it is 4 bytes, in `NMG4` and `NMG5` one signed byte, before that the engine assumes 0xFF [Engine]. Measured values include -18, -34, -29, -17 and -2 |
| last byte | u8 | `NMG8` and `NMG9`. **The game client reads it and throws it away** [Engine]. 0 or 1 in the files |

- a tail: u32 32, then 256 zero bytes.

**Faces the engine drops at load** [Engine, Likely]: a face whose flags lack a bit of a per-scene mask, and whose own
flag bit 0 is clear, is unlinked from its edges and not kept. The mask's origin was not traced. The same parser also
reports `Navigation mesh face with inverted normal found` and `Corrupted face found in navigation mesh` with the face
centre, so those two log lines name a real file fault.

**Where the viewer's notes were wrong or short.** Its "i32 (always 2)" is the record version. Its "face id" is the
face group id, which TAOM had measured before ([campaign-mechanics lessons](../reviews/lessons/campaign-mechanics.md),
"face group, which matches `TerrainType`", `Main_map`, 2026-10-23). Its `d` byte is the one the client ignores.

### Face groups, scripts and islands

On the campaign map the face group id is the terrain type (`Main_map`: 18 ids on 20,004 faces, one island). In a
mission scene most faces carry 0, 1 or 2, and a few carry the ids that scene scripts hold in their variables and
switch on and off during the mission [TAOM, Helm's Deep `scene.xscene`]: `OnWallNavMeshId` (333, 444, 555, 666 on
the ladders), `NavigationMeshId` and `NavigationMeshIdToDisableOnOpen` (500, 501, 521 on the gate), and a wall
segment's `_properGround..`, `_underDebris..`, `_overDebris..` and `_onSolidWall..NavmeshID` set (100, 200, 122, 222).

**A face's `flags` field is its scene-level mask**, in the bits of the scene's own `<levels>` list (bit set = the face is in
that level; the bit is the level's `mask`, not its place in the list: Serelond has siege 64 and civilian 128 at places 4 and 5, `scene_bin.level_masks`; an untouched face has the high bits set, so it reads as a negative number). Evidence: `empire_castle_b` holds
29,823 faces with exactly `level_1` and `civilian`, 29,198 with `level_1` and `siege`, and the same for levels 2 and 3;
Helm's Deep holds one navmesh without `siege` (ids 0, 1, 2) and one without `civilian` (ids 0, 1 and the siege ids) on
the same ground. The native face lookup filters on the mask (v1.5.7 native decompile, 2026-12-02). So a route or a
coverage test must read one mode at a time. The `b` byte is not a level: it is set only on the ladder faces, which
TaleWorlds asks to be one-directional; that reading is not verified.

Two faces that name the same edge index are neighbours, and a group of faces that shares no edge with the rest is an
**island**. Agents cannot path from one island to another. An island count from the file takes every face group as
walkable; what a mission's start state disables is not in the file.

`python tools/audit_scene_navmesh.py` lists every island under 50 faces with its centre and face groups, marks the
groups a script names, and lists script ids that no face carries. On the 2026-11-28 install it read 58 scenes:
423 small islands, 385 of them with no scripted group (Orthanc 77, the Mordor Minas town 60, Moria West 28), and
26 script ids no face carries in 6 scenes (both Osgiliath halves, the Mordor Minas town, Orthanc,
`Lotraom_comprehend_generic_gondor_castle_001` and `temp_mission_scene`). They were judged on 2026-12-03 from the data and the engine's code (#1705): the gates of Orthanc and the ladders of
the generic castle were faults, and both Osgiliath halves, the Minas town and `temp_mission_scene` hold stand-ins for walls and gates. A
`NavMeshPrefabName` on the same entity can supply faces at run time. Of the 455 islands that are not a scene's largest, 392 have under 10 faces and 29 have
200 or more, which is why the limit is 50.

## `terrain.bin`

`ZGR6RTRN`, a u32 (2), then a table of five 20-byte entries that ends at offset 0x70:

| Field | Type | Meaning |
|---|---|---|
| tag | char[4] | `MIDX`, `HGHT`, `NRML`, `WGHT`, `PHYM`, in that order |
| unknown | u32 | 1 on every part of every file read [TAOM]. The viewer calls it a count; it is not the node count |
| offset | u32 | where the part starts |
| block size | u32 | the part's packed block: its 40-byte header plus the packed bytes. **The node offset table in front of the block is not counted** [TAOM; the viewer's note counts it] |
| unpacked size | u32 | |

A part is a table of u32 offsets, one per terrain node (into the unpacked data), then one packed block. The table has
no stored length: it ends where the block header (`3`, then the unpacked size) starts. `MIDX` has no table. The parts
follow each other with no gap, and the last ends at the end of the file [TAOM, Helm's Deep].

The node grid (`node_dimension_x`, `node_dimension_y`), `node_size`, `min_height` and `max_height` are attributes of
`<terrain>` in `scene.xscene`. Nodes are stored y outer, x inner (node index = `y * node_dimension_x + x`). In a node
image the row is world y and the column is world x, and node (x, y) starts at world (`x * node_size`, `y * node_size`).

| Part | Per node |
|---|---|
| `HGHT` | u32 length, then a 16-bit greyscale PNG. Height = `min_height + value / 65535 * (max_height - min_height)` |
| `WGHT` | 16 slots, one per layer of `<layers>` in file order. Each is a u32 "present"; when 1, a u32 length and an 8-bit greyscale PNG with that layer's weight |
| `NRML` | u32 length, then a PNG (normals) |
| `MIDX` | no nodes: four length-prefixed 8-bit greyscale PNGs for the whole terrain. The viewer guesses season masks; not checked |
| `PHYM` | not decoded. Every node is the same size, 32 + 4 x (samples per node), so one 4-byte value per height sample after a 32-byte head [TAOM: 264,228 bytes at 257 x 257] |

**Sizes differ by scene.** TAOM_Map's nodes hold 257 x 257 samples (the viewer saw 129 x 129), and Helm's Deep's
`MIDX` images are 1280 x 1280 for a 5 x 5 node grid (256 per node; the viewer saw 4096 x 4096). Adjacent nodes share
their border samples [Likely: 257 is 256 + 1, and the height test below passes with that reading].

**Proof of the axes, node order and height scale** [TAOM]: on an open battle scene the navmesh lies on the ground, so
the two files check each other. On `taom_rohan_battle_001_forceatmo` the gap between each navmesh vertex and the
terrain height under it has a median of 0.065 m, and 90 percent of 25,253 vertices are within 0.21 m. Castle and town
scenes give a larger median (Helm's Deep 0.25 m, Minas Tirith 2.3 m) because their navmesh lies on built floors.
`tools/tests/test_scene_bin.py` holds this as a test against the install.

## Entities in `scene.xscene`

An entity's `<transform>` holds `position`, `rotation_euler` and sometimes `scale`, relative to its parent
(`<children>` nests entities). World position = parent position + parent rotation x parent scale x local position.
The rotation order is the engine's `Mat3.ApplyEulerAngles` [TaleWorlds.Library, v1.5.7]: about up (z), then about the
entity's own side (x), then about its own forward (y), so the matrix is `Rz(z) * Rx(x) * Ry(y)` with side +x,
forward +y and up +z. That a scene file's `rotation_euler` uses this order is taken from the engine using the same
type for it; TAOM_Map's nested entities with navmesh ids turn only about up, so the files could not confirm the tilt
order. **Entity positions and the navmesh share one frame** [TAOM]: a top-level entity whose script holds navmesh id
N lies a median 0.9 m from the nearest face of group N, and at most 4.0 m (Helm's Deep, 25 cases, 2026-11-28).

## Tools

- `tools/scene_bin.py`: `read_navmesh`, `read_navmesh_prefab`, `navmesh_islands`, `level_masks`, `regroup` (the one writer), `read_terrain` (`node_heights`,
  `node_weights`), `HeightField` and `navmesh_terrain_gap`.
- `tools/repaint_siege_navmesh.py`: repairs the ids of walls and gates, and is a gate with `--check`.
- `tools/audit_siege_reach.py`: what attackers can reach in a castle that is whole and shut, and how many archer places of the defenders count as outside.
- `tools/audit_scene_navmesh.py`: the island and script id report above.
- `tools/scene_map.py`: a top-down map page per scene (terrain, navmesh islands and face groups, entities by kind,
  the small island list and the script ids no face carries), and with `--all --out-dir <folder>` a page for every
  scene plus an index sorted by findings. Use it to look at what the audit lists.
- The flora-only terrain node gate reads the layer masks in `scene.xscene`, not this file:
  [terrain-layer-gate.md](terrain-layer-gate.md).
