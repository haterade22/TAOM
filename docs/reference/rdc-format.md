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

The row's data is an encoding of the master's keys over the clip's range. `tools/tpac_clip_cache.py` reads, writes and
builds it: see "The clip cache blob" below. The SDK's own encoder reproduces the Kit's rotations only "within 0.006"; see
the SDK review.

## The clip cache blob

The data of a clip's row (type `6f131e6c`, data version 2). `tools/tpac_clip_cache.py` reads it (`parse`), writes it
(`pack`) and builds it from a master animation (`encode`, `cook`). Every number below is **TAOM**'s, measured on the
Armory with game v1.5.7 on 2026-12-01, and `python tools/tpac_clip_cache.py measure --masters-module <Native>
--masters-module <SandBox> --masters-module <SandBoxCore>` prints it (several minutes; it reads and writes nothing).
The layout is the SDK's (`tpac.py`, `tw_formats.py` at `21190772`, MIT); the SDK targets game v1.4.8.

### Layout

All integers are little-endian.

| Part | Content |
|---|---|
| header | u32 version (2), u32 flags, u32 last key, u32 end key, u32 bone count |
| per bone | raw channel A, the packed rotation channel, raw channel B, raw channel C |
| root | the packed root channel, or a bare u16 0 |
| frame table | u32 start key, u32 frame count, u8 bone count, u8 index width, the table, 2 zero bytes |
| trailer | u32 size rule below |

- A raw channel is `u32 n`, n f32 key times, then n values of four f32. A: x, y, z, 0. B: x, y, z, FLT_MAX. C: w, x, y, z.
- A packed channel is `u16 n`; when n is not 0 it continues with u8 bits, u8 time bits, f32 max, f32 min, the keys packed
  LSB first in whole 64-bit words, and 4 zero bytes. A rotation key is a 3-bit selector (index of the dropped component
  shifted left once, plus 1 when the whole quaternion is negated), three components, then its time. A root key is three
  components, then its time. A component is `min + x / (2^bits - 1) * (max - min)`.
- The table holds, frame by frame and bone by bone, the index of the bone's last key at or before that frame, each in the
  index width, padded to whole 32-bit words.
- Flags: bit 0 when the root channel is present, bit 2 for raw position keys on some bone.
- Size rule: `0x60`, plus for each packed channel its words and 4, plus the table bytes, plus `0x2a`, plus `0x4a` per bone,
  plus 20 per raw key. The SDK's header comment, trailer = blob size + 50 per bone + 90, holds on 1,570 of the 1,571 rows
  (not the one with raw channels).

### What the Armory holds (`measure`, first block)

- 1,571 clip rows: 1,571 parse, 1,571 re-pack to the same bytes, 1,571 keep the size rule. `parse` refuses nonzero
  padding, a nonzero channel tail, a nonzero pair after the table and a bone count that differs from the table's; none
  of the 1,571 is refused.
- Three layout classes: 1,569 with a root channel and no raw channel; 1 with no root channel (`warg_taunt2`, flags 0,
  its master has no root keys); 1 with raw channels B and C on two bones and a root (`rider_gallop_polearm`: bones 11 and
  19, six keys each at frames 3, 6, 9, 12, 15 and 17, world positions and quaternions). No row has raw channel A keys,
  so flag bit 2 is never set. TAOM did not find what makes the Kit write channels B and C, and `encode` never writes them.
- Bone counts: 28 (1,096 rows), 32 (154), 49 (49), 50 (1), 57 (131), 60 (88), 62 (52).
- Rotation channel widths seen: 1 to 18 bits; root channel widths: 1 to 19. The SDK's encoder stops at 16 and 20.
  Time widths: 1, 2 and 4 to 12.

### The rules the Kit follows (`measure`, second block)

Over the 1,481 clips whose record and master can be joined (all 1,481; 6 masters are in the vanilla modules):

- **Key range.** The cache covers the clip's first and last frame as whole frames, smaller first, and not before the
  master's first key. 1,480 clips follow this. 36 clips play backwards, so their range fields are reversed; the cache
  stores min and max. `an_spi_idle` starts at 0 and its master's first key is 1, and the cache starts at 1. One clip,
  `chariot_rider_forward_trot`, starts at 4.95: its start key is 4, and the rule for its first key's value is not decoded.
  `encode` refuses a fraction.
- **Frame count, time and index widths.** The frame count is the end key minus the start key plus 1, the time width is the
  bit length of the end key, and the index width is the bit length of (the most keys on one bone minus 1), at least 1. The
  table is the last key at or before each frame. 1,480 of 1,480.
- **Sign.** The first frame is made w >= 0, and each later frame is put in the hemisphere of the one before. The
  selector (dropped component and negate bit) then equals the Kit's on 1,516,385 of 1,516,385 keys. A one-off check on a
  150 clip sample (not kept) gave 93 percent when the first frame keeps the master's raw sign, and 91 percent with no
  hemisphere rule at all.
- **Range and rounding.** `min` and `max` are the data's smallest and largest component in float32, moved out by
  FLT_EPSILON (1.1920929e-7) on each side; an all-zero channel is therefore `-eps`, `+eps` at 1 bit. Components are
  `floor((x - min) / (max - min) * (2^bits - 1) + 0.5)` in float32. Rebuilt from the master at the Kit's own width,
  1,515,418 of 1,516,385 components are equal, the range is equal on 48,133 of 48,202 channels and within 4 float32 steps
  on all of them.
- **Key reduction.** A key is kept where a straight mix (normalised) from the last kept key to the next frame would put a
  frame in between more than the tolerance off, in rotation angle. 48,853 of 48,880 bone channels come out of this rule for
  some tolerance. The tolerance depends on the skeleton and the bone alone: one tolerance fits all clips of a
  (skeleton, bone) pair in 457 of 503 pairs.
- **Bit width.** The fewest bits whose worst angle error (the dropped component rebuilt) is within a quantisation
  tolerance of 0.25 times the reduction tolerance (a one-off scratch comparison, not kept, put the ratio between 0.247
  and 0.256 over 304 pairs). One tolerance fits 345 of the 367 (skeleton, bone) pairs with 20 clips or more. The SDK splits the bone's tolerance 0.8 to reduction and 0.2 to quantisation, which is the same ratio.
- **Root.** The reduction tolerance and the quantisation tolerance are both 1e-5 m, measured as distance. Both reproduce
  1,479 of 1,479 root channels (key set and bit width). The SDK's default is 1e-4.

Not decoded: how the Kit gets a bone's tolerance. The SDK says it is the angle whose chord at the bone's reach is
0.01 m divided by the family's bone count. TAOM read bone lengths and subtree sizes from the skeletons in a one-off
script (not kept) and none of the readings it tried matched the tolerances the clips imply, which differ by bone and
by skeleton. `calibrate` therefore reads each bone's tolerance out of the Kit's own clips of the same skeleton.

### How wrong the Kit is (`measure`, third block)

The angle between the Kit's cached rotation and the master's at the cached keys, all bones of the 1,480 clips with a
whole-frame range (1,517,720 keys): median 6.151e-05 rad (0.0035 degrees), 99th percentile 8.068e-04 rad (0.046 degrees),
maximum 1.360e-01 rad (7.8 degrees). The worst bone of each clip: median 8.675e-04 rad, 99th percentile 1.313e-01 rad,
maximum 1.360e-01 rad. The large values come from channels with very few bits, for example `dire_wolf_idle` bone 21 (1 bit, 2 keys, 0.131 rad). The root position difference at the
cached keys (87,061 keys): median 4.672e-06 m, 99th percentile 8.889e-06 m, maximum 9.998e-06 m. The SDK's "within 0.006"
for its own encoder is far above both.

### `encode`, `calibrate`, `cook` and the gate

`encode(master, first, last, bone_tolerances)` applies the rules above. `calibrate` reads each skeleton's bone
tolerances out of a module's Kit-cooked clips: each clip gives, per bone, the interval of reduction tolerances under which
the rule makes the Kit's keys, and the table keeps the value the most clips' intervals contain (the least on a tie), so
the clips the rule does not reproduce cannot move it. `cook` writes a clip package's cache file from that table; it
refuses a fractional range, a range past the master, a bone with no keys, a bone that no width up to 20 bits (UNVERIFIED
limit) can hold, a skeleton or a bone the table does not fix, a master in no scanned module and a package with anything but
clips. It cannot see the one class the Kit gives raw channels B and C.

`python tools/tpac_clip_cache.py gate --masters-module <Native> --masters-module <SandBox> --masters-module
<SandBoxCore>` encodes every Kit clip again in memory, with each bone's tolerance read from the other clips of the same
skeleton, and compares it with the Kit's row. Result of 2026-12-01 over the 1,481 clips of the Armory (several minutes,
nothing written):

| Check | Result |
|---|---|
| encoded | 1,380 of 1,481 |
| refused | 101: 95 no bit width up to 20 bits for a bone whose tolerance the other clips barely fix (`dire_wolf_*` bone 10); 4 a bone no other clip fixes; 1 fractional range; 1 no other clip on the skeleton |
| header version, flags, start key, end key, last key, frame count, bone count | exact on 1,380 |
| row key, data version, h1, h2, the whole hash block | exact on 1,380 |
| time width, index width, root key count, root width | exact on 1,380 |
| rotation key counts, all bones | exact on 1,266, differ on 114 |
| rotation widths, all bones | exact on 1,178, differ on 202 |
| size trailer | exact on 1,203, differs on 177 |
| blob identical to the Kit's | 657 |
| rotation error, worst bone of the clip, not above the Kit's | 1,375 of 1,380 (5 above; worst ratio 1.152) |
| rotation error, every bone not above the Kit's | 1,290 of 1,380 (90 clips have a bone above; worst ratio 2.462, worst excess 0.001814 rad) |
| root error not above the Kit's | 1,378 of 1,380 (2 above: 7.663e-06 against 7.467e-06 m, 8.285e-06 against 8.134e-06 m) |

The comparison for the error rows: decode both blobs frame by frame (straight mix between kept keys), take the angle to
the master's rotation at every frame of the range, and compare the worst per bone and per clip. The only slack is 1.19e-7
(FLT_EPSILON, the width the Kit itself widens a range by); no tolerance is taken from the SDK.

**The gate fails.** The 114, 202 and 177 differences and the 101 refusals trace to bones whose tolerance the other clips
fix loosely or not at all; no test is made of what they would be with each clip's own tolerance. The table above is the
fourth run, and the estimator and two rules changed between runs after the earlier results were read. Run 1 took the
largest lower bound over the other clips as the tolerance: 770 key counts, 211 widths and 253 trailers exact of 1,380, no
blob identical, because 27 channels the rule cannot reproduce moved some bones' tolerance. Run 2 used the value most
intervals contain (kept): 1,266, 1,174 and 1,199, with 2 blobs identical. Run 3 added the first-frame sign rule and the
float32 steps: 1,266, 1,178, 1,203 and 657. Run 4, and a last run on the finished gate code, added nothing to the rules and gave the same numbers as run 3. No pass limit
was changed in any run.

### In the game (2026-12-02, v1.5.7)

The same custom battle ran three times, with eleven warg riders held, charged and held again. Only the cache files of 70 of
the 74 warg clip packages (`Assets/creature/warg/animations`) changed between the runs; the tool refused the other four.

| Cache files | Run | Result |
|---|---|---|
| the Kit's | `20261202-113552` | no seconds of sliding legs in 155.7 judged; the paws moved 0.845 of the body's way |
| cooked by this tool | `20261202-113738` | none in 124.3 judged; 0.802; whole, natural poses in the four pictures |
| none | `20261202-113919` | the game crashed as the battle started: a null read at `TaleWorlds.Native.dll+0x47EB42` |

Of the 70 cooked blobs 59 differ from the Kit's, the warg's walk, canter, gallop, stand and idle among them, so the engine
accepts this encoder's keys. Each case ran once, so the gap between 0.845 and 0.802 is not explained. The measure came from a
diagnostic build that is not in the repo: the spider step (`spider_gaits`), pointed at `fow_mordor_warg_raider` and the
bones `Fingers1_L/R` and `Toes1_L/R`, plus the sum of its judged paw and body travel.

**A clip with no cache row crashes the game when it plays.** The function at RVA `0x47EAC0` samples one bone of a clip at
`base + bone * 0x4A`, and its caller (`0x47D3B0`) passes the clip's key data on with no null test. In the dump of the third run the
clip was the rider's `rider_warg_stand_for_movement`: registered by name, key data 0, first and last frame 0. There is no
log line before the crash. A mesh with no row only draws nothing. So never ship a clip package without its cache file:
`python tools/check_rdc_entries.py` lists them.

UNVERIFIED: any creature but the warg. The tool refuses every spider clip: bone 25's measured tolerance (1.4e-07) is
tighter than 20-bit keys hold.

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

Not handled by `tpac_rdc.py`. The SDK's rules, unmeasured here: a texture's pixel row has owner = data id = the texture
resource, `h1` = the source-file hash stored in the texture record and `h2` = the xxHash64 of its import-settings
blob, with mips largest first and no padding. A clip's row is measured above ("The clip rule") and written by
`tools/tpac_clip_cache.py`.
