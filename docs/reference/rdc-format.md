# RuntimeDataCache (`.rdc`) file format

What the files in a module's `RuntimeDataCache/` folder hold, how a mesh entry is tied to its package, and how
`tools/tpac_rdc.py` reads, checks and writes them. The layout was read from the Bannerlord Bridge Blender add-on
(kvilcins/bannerlord-bridge, MIT) and the Bannerlord Editor-Free SDK code it carries (theartur2000, MIT); review:
[adopt-bannerlord-bridge-2026-12-01.md](../reviews/adopt-bannerlord-bridge-2026-12-01.md). Every rule marked
**TAOM** was then measured on the live `LOTRLOME_Armory` (game v1.5.7) on 2026-12-01. Rules without the mark are the
SDK author's and have not been measured here.

## Why the file matters

A mesh package in a loose `Assets/` tree holds edit data (segment type `5f98413d`), and the render data, the vertex
stream (`97f81dbb`), is in `RuntimeDataCache/<package GUID>.rdc`. A loose mesh package with no cache file draws
nothing and logs nothing (#616), though the engine finds it by name and counts its faces (run `20261202-112140`,
[the mesh probe](../features/kitless-mesh-export.md#the-mesh-probe-step)). **TAOM:** of the 57,796 edit segments in the Armory's mesh packages, 33 sit in a
package that also carries a stream segment of its own; the rest have their stream only in the cache.

This is the likely reason the hand-written prop packages in
[tpac-static-prop-authoring.md](tpac-static-prop-authoring.md) draw with no cache file while the spider clones of
#616 did not: those props carry both segments in the package, and the clones came from a loose tree that carries
edit data only. No run has tested that reading, so it stays [Likely].

## Layout

All integers are little-endian. **TAOM:** all 4,627 `.rdc` files of the Armory parse by these rules, and each file
re-packs byte for byte from its parsed fields (`python tools/tpac_rdc.py check`, `unreadable=0`).

| Offset | Size | Field |
|---|---|---|
| 0 | 4 | `RDC0` |
| 4 | 4 | 0 in every file |
| 8 | 4 | entry count |
| 12 | 8 | table size, always 145 x count |
| 20 | 145 x count | the table |
| after the table | | the stored data of every entry, in table order, with no gap and no padding |

One table row:

| Offset | Size | Field |
|---|---|---|
| 0 | 16 | owner: the item GUID of the resource the data belongs to |
| 16 | 16 | data id (a mesh: the GUID of the edit-data segment; a texture: the resource GUID again, per the SDK) |
| 32 | 16 | data type GUID |
| 48 | 8 | offset of the stored data in the file |
| 56 | 8 | raw size |
| 64 | 8 | stored size |
| 72 | 4 | data version of the type |
| 76 | 64 | hash block: `h1` at 76, `h2` at 84, the other 48 bytes 0 in every Armory row |
| 140 | 4 | `FA FA FA FA` |
| 144 | 1 | 1 when the stored data is an LZ4 block, 0 when it is the raw data |

- Rows are sorted by the 48 bytes owner + data id + type, strictly ascending, so no two rows share a key.
  **TAOM:** true of every Armory file.
- The storage byte is 1 exactly when the stored size is below the raw size, and the stored size is never above it.
  **TAOM:** true of all 64,791 rows.
- The file name is the package GUID as text plus `.rdc`. **TAOM:** 4,584 of the 4,627 names are upper-case and 43
  use lower-case letters. Windows does not care; the tool writes upper-case.
- A `<GUID>.rdc.rtemp` file is an unfinished Kit write (40 in the Armory). The tool ignores it as a donor and
  refuses to cook a package that has one.

## Data types in the Armory's caches

**TAOM** measured the counts and versions; the names are the SDK's labels for the type GUIDs.

| Type GUID (first 4 bytes) | Name | Rows | Version | Stored |
|---|---|---|---|---|
| `97f81dbb` | Mesh vertex stream | 58,630 | 1 | LZ4 |
| `2c4eee70` | Texture pixel data | 2,544 | 0 | raw |
| `6f131e6c` | Optimized animation (a clip's cache) | 1,571 | 2 | LZ4 |
| `3e6141af` | Cloth map | 971 | 0 | LZ4 |
| `bbcb8382` | Physics sphere static cook | 430 | 3 | LZ4 |
| `2fd127df` | Physics sphere dynamic cook | 408 | 3 | LZ4 |
| `100f7eb9` | Cloth cook | 237 | 0 on 125, 1 on 112 | LZ4 |

The SDK says the engine rejects an entry whose version is not the current one for its type, and gives 1 as the
current cloth cook version. If both hold, 125 cloth cook rows in the Armory are dead and their cloth is cooked again
at load or not simulated. UNVERIFIED: nothing here has tested it.

## The mesh rule

**TAOM**, on all 57,796 edit segments of the Armory's 587 mesh packages:

- Each edit-data segment has one vertex-stream row with owner = the metamesh's item GUID and data id = the segment's
  GUID.
- `h1` of that row equals the xxHash64 the package stores for the segment (seed 0, over the unpacked edit data).
  `h2` is 0.
- The data version is 1.

So a stream row names the exact edit data it was cooked from. Two consequences:

1. **A stale cache is detectable.** If a tool changes a package's edit data, the row's `h1` no longer matches.
   `tpac_rdc.py check` reports it as `STALE`. `check_rdc_entries.py` cannot see it: it only tests that the file
   exists.
2. **A clone needs no cook of its own.** A package that reuses edit data byte for byte
   (`tools/tpac_clone_metamesh.py` copies geometry segments verbatim) can take the stream the Kit already cooked
   for that edit data, filed under its own item and segment GUIDs.

The Kit leaves old rows behind. `spider_correct_geo.tpac` has 12 edit segments and its cache file has 23 stream
rows; the 11 extra rows name owners that are no longer items of the package. `check` does not report them.

## The clip rule

**TAOM**, on the Armory's 1,481 animation clips in the loose `Assets` tree (2026-12-01):

- Every clip has one row of type `6f131e6c` with owner = data id = the clip's item GUID, data version 2.
- The row's second hash equals the clip item's stored checksum (the xxHash64 of its record) on 1,481 of 1,481.
- The clip's record names its master animation: the master's item GUID sits 40 bytes after the start of the
  record's length field (1,475 clips name a master in the Armory; the other 6 name one in a vanilla module).
- The row's first hash equals the stored hash of that master's key data segment (type `6d817dd0`) on 1,475 of 1,475,
  and on all 1,481 when the vanilla modules are indexed too.

So a clip row names the exact record and the exact animation data it was cooked from. A clip whose record a tool
patched after the cook, or whose master was imported again, is detectable (`STALE-RECORD`, `STALE-ANIM`). What the
game does with such a row is not measured: the SDK's author says the game finds a row by its key alone and only the
Kit compares the hashes.

The 1,571 clip rows in the caches are 90 more than the clips: those rows belong to no clip in the loose tree
(left-over rows, as with meshes).

Writing a clip row is not done here. The row's data is an encoding of the master's keys over the clip's range, and
the SDK's encoder reproduces the Kit's rotations only "within 0.006"; see the SDK review.

## `tools/tpac_rdc.py`

```
python tools/tpac_rdc.py list <file.rdc>
python tools/tpac_rdc.py check [--module <module folder>] [--under <Assets subfolder>] [--masters-module <module> ...]
python tools/tpac_rdc.py cook <package.tpac> [--donor-module <module folder> ...] [--rdc-dir <folder>] [--apply]
```

- `check` reads every cache table and every package's table of contents under `Assets/`, never the data. It fails
  on a cache file that does not parse; for a mesh, on a missing stream row (`NO-STREAM`), a row cooked from other
  edit data (`STALE`) and a row of another data version (`VERSION`); for a clip, on a missing row (`NO-CLIP-CACHE`),
  a row cooked from another clip record (`STALE-RECORD`) or from other animation data (`STALE-ANIM`) and another
  data version; and on a run that compared no edit segment and no clip. A package with no cache file is counted,
  and a tpac that does not parse is named `UNPARSED`; neither is checked, and neither fails the run. A clip whose
  master is in another module is checked against its record only, unless that module is named with
  `--masters-module`. On the Armory with Native, SandBox and SandBoxCore as master modules: 57,796 edit segments and
  1,481 clips, 0 problems (2026-12-01).
- `cook` builds the cache file of a package whose items are all metameshes. For each edit segment it takes the first
  current-version stream row with the same `h1` from the donor modules' caches (default: the package's own module).
  It refuses a segment with no donor row, a segment whose stored hash is not the hash of its data, a donor row that
  does not unpack to its raw size, an item that is not a metamesh, an existing cache file that differs, and a
  pending `.rtemp`. With `--apply` it exits 2 while the game or the Kit runs, or when it cannot read the process
  list. A second run on a cooked package reports `already cooked`.

**Proof on real data (TAOM, 2026-12-01).** `Assets/creature/spider/animations/spider_variants_geo.tpac` is the clone
package of #616, which the Kit cooked on a save. `cook --rdc-dir <scratch> --apply` on it wrote a file byte identical
to the Kit's `E83E3AF3-3E6A-674F-BDA4-4FC973EA5FD4.rdc` (5,452,126 bytes, 24 rows). In that run the donor index
included the Kit's own file for the package. A second test left each package's own file out of the donors: for the 69
Armory packages whose edit data is also cooked under another package, the rows built from the other packages equal
the Kit's rows (keys, hashes, stored bytes) in 68; the 69th is `spider_correct_geo.tpac`, whose 12 rows match and
whose Kit file holds the 11 left-over rows above.

**In the game:** a helmet clone whose cache file this tool cooked draws, and the same clone with no cache file does not
(run `20261202-112140`, one clone, on an entity). For a clone, the tool writes the bytes the Kit writes.

## New geometry: the stream builder is not ported

For geometry no cache has cooked, the add-on builds the vertex stream from the edit data: an index buffer, then 14
attribute streams behind a table of offset and size pairs (two colours, two UV sets, position twice, normal,
tangent with handedness, weights, bone indices, a packed normal, a half-float position, a packed tangent and a
QTangent). **TAOM** ran that algorithm against the Kit's streams for 300 Armory meshes (all skinned, up to 6,000
triangles, 26 with morph frames):

| Result | Meshes |
|---|---|
| 11 of the 14 streams identical | 300 of 300 |
| half-float position differs (at most 2.7 percent of its bytes) | 92 |
| QTangent differs (at most 0.2 percent of its bytes) | 185 |
| weights differ | 1 |
| whole stream identical, given the Kit's triangle order | 99 |
| the Kit's triangles are the edit data's triangles, reordered | 300 of 300 |
| the add-on's Forsyth ordering gives the Kit's order (meshes up to 1,500 triangles) | 226 of 237 |

The differences look like rounding, and the add-on's author reports such meshes drawing in game. TAOM has not ported
the builder: a TAOM version should first close the three differences or show they do not matter, and its gate is
this same comparison over every Armory mesh. That work is its own issue.

## Texture, clip, cloth and physics rows

Not handled by the tool. The SDK's rules, unmeasured here: a texture's pixel row has owner = data id = the texture
resource, `h1` = the source-file hash stored in the texture record and `h2` = the xxHash64 of its import-settings
blob, with mips largest first and no padding; a clip's row has owner = data id = the clip and `h1` = the hash of the
source animation's data blob.
