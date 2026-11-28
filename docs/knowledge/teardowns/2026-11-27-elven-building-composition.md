# Teardown: how the finished buildings of a licensed elven building kit are composed (2026-11-27)

The record of one teardown: what four finished reference buildings have that four rejected Lothlorien builds did not,
measured with one script. The techniques that came out of it are entries of the
[knowledge store](../../features/knowledge-library.md); each names this record as its source. The kit job is in
[lothlorien-kit-handover-2.md](../../kitbash/lothlorien-kit-handover-2.md).

| | |
|---|---|
| **Part** | Whole buildings: composition, module, proportion, ornament, edges, surfaces, joints, cost |
| **Reference** | The four assembly levels of a licensed elven building kit (a house, a library, a palace, a dining hall), in its raw export `E:\LOTRAOMAssets\_export\rivendell\levels\`. The source is not named, on the maintainer's word. It is used as a measure and, since 2026-11-27, as a donor of parts for Lothlorien |
| **Measured against** | The four rejected Lothlorien rounds: the four-piece pilot (house, civic court, root stair, trunk), an arcade made of another kingdom's parts, a curved tree tower, and a copy of a Rivendell house massing. No build of ours came after the reference: "ours now" is none |
| **Files** | `E:\LOTRAOMAssets\_auto_workspace\kingdom_kits\lothlorien\kit_v2\teardown\`: `scripts\` (`td_measure.py`, md5 `3da01ff57eb444959568348d44c8c7d0`, with `td_common.py`, `td_compare.py`, `td_scale.py`, `td_calib_build.py`, `td_calib_check.py`), `reports\` (`measure_<subject>.json`, `compare_table.json`, `compare_table.md`, `scale_stretch.json`, `calib_check.json`), `sheets\`, and the worker's full draft `TEARDOWN_DRAFT.md` with the method of every row |

## Why

The maintainer rejected four Lothlorien rounds between 2026-11-27 00:03 and 09:31. The recorded words are paraphrases
of the earlier session: "extremely fantasy and unlike the Rivendell, Gondor or dwarf kitbashes", "looking like a child
made it in Blender", "another procedural form, not the requested kitbash". On 2026-11-27 at about 16:55 he wrote, in his
answers to a concept review:

> You of course can use the licensed kit parts. If we change one or two things on them they will be fine! We can always
> start from a finished product and understand how it works and why it works and then redo it for ourselves. The previous
> Lothlorien kitbash look way too much like a high fantasy game and not JK Tolkien. Like a kid did them.

## How the numbers were taken

- The measured files are the four assembly level FBX files of the export (74 to 493 MB, 832 to 3,281 mesh objects, 6.3
  to 22.5 million triangles with props) and seven files of ours. Ours are not in git, so each is named by its path under
  `lothlorien\kit_full\build` and its size in bytes: `pilot_r1\lothlorien_house_night_a.fbx` (4,765,340),
  `pilot_r1\lothlorien_open_shrine_a.fbx` (1,767,180; "the pilot court" below),
  `pilot_r1\lothlorien_stair_rootwalk_a.fbx` (536,220), `pilot_r1\lothlorien_trunk_medium_a.fbx` (133,500),
  `donor_r1\timber\lothlorien_open_arcade_6m_a.fbx` (1,145,452), `flet_r2\tree_flet_r2_VIEW.blend`
  (1,831,013) and `b2_donor_r1\b2_lothlorien_VIEW.blend` (7,447,592). The files under `assembled_reference\` were not used: every mesh placed more than once has collapsed
  vertices there.
- One script, `td_measure.py`, measured every subject in headless Blender. Each report holds its arguments and its input
  file. The subset is architecture only (wall, opening, column, frame, rail, roof, trim, ornament, floor, ceiling,
  cover); props, foliage, far levels and collision bodies are left out.
- The reference is classed by its source mesh name and ours by object name. Every class share is therefore a loose
  comparison. The window row is loose too: a reference window is a whole frame, ours is often a single pane.
- Two synthetic buildings with known values went through the same script: 17 of 17 rows pass
  (`reports\calib_check.json`), and the same check failed on every row before those buildings existed. It covers the
  opening share, the column and window ratios, the roof pitch, the eave, the storey step and the bevel share, with one
  known value for each row. It does not cover ornament density, surfaces, grain or joints.
- Sensitive parameters: the opening share depends on the depth threshold (0.5, 1.0 and 2.0 m are printed; 1.0 m is
  quoted); the bevel share counts an edge of 20 to 70 degrees as bevelled, so a faceted tube counts as bevelled; the eave
  is read in a 0.15 m band at each roof part's lowest point; a storey step is a floor level clustered at 0.3 m that
  holds 5 percent of the floor area or more, so raised floors and plinths (steps of 0.3 to 0.7 m) are left out.

## What was measured

R is the reference (house, library, palace, dining hall). Ours: the pilot house, the pilot court, the tree tower, the
copy of the house massing. Source: `reports\compare_table.md`.

| Measure | Unit | R house | R library | R palace | R dining | Pilot house | Pilot court | Tree tower | Massing copy |
|---|---|---|---|---|---|---|---|---|---|
| Opening share of the facades, 1.0 m | share | 0.38 | 0.34 | 0.33 | 0.54 | 0.76 | 0.45 | 0.10 | 0.33 |
| Wall share of the area (loose) | share | 0.09 | 0.39 | 0.23 | 0.14 | 0 | 0 | 0.51 | 0.42 |
| Column height over width, median | ratio | 6.56 | 9.35 | 8.47 | 6.94 | 29 | 12.3 | none | 4.3 |
| Window height x width, median (loose) | m | 2.38 x 0.76 | 1.78 x 0.74 | 1.78 x 0.73 | 2.61 x 0.92 | 3.08 x 1.98 | none | 0.50 x 0.80 | 1.90 x 1.20 |
| Roof pitch, 10th / 50th / 90th percentile | degrees | 38.5 / 42.5 / 42.5 | 38.5 / 42.5 / 62.5 | 38.5 / 42.5 / 42.7 | 38.5 / 42.5 / 62.5 | 53.3 / 66.7 / 71.1 | 4.9 / 17.7 / 72.8 | 37.8 / 45 / 45 | 45 / 45 / 65.5 |
| Eave overhang past the wall, median | m | 2.29 | 2.25 | 2.23 | 0.55 | 0.84 | 0.45 | 0.02 | 0.075 |
| Main storey steps | m | 5.07 | 5.4 | 6.6, 13.88, 6.12 | 6.07, 6.36 | 2.85, 11.15 | none | 2.59 | 3.45 |
| Height (the pilot trunk, 23.8 figures, is left out) | 1.8 m figures | 16.8 | 29.5 | 50.7 | 22 | 10.9 | 6.7 | 8.5 | 8.6 |
| Trim share of the area | share | 0.05 | 0.015 | 0.03 | 0.036 | 0 | 0.08 | 0 | 0.003 |
| Loose ornament share of the area | share | 0.001 | 0 | 0.0015 | 0 | 0.039 | 0.010 | 0 | 0.006 |
| Cover pieces (corners, fillers) share | share | 0.11 | 0.05 | 0.08 | 0.08 | 0 | 0 | 0 | 0 |
| Bevel share of feature edges | share | 0.62 | 0.64 | 0.69 | 0.67 | 0.47 | 0.18 | 0.81 | 0.24 |
| Placed parts / distinct parts (loose: by source mesh for R, by a triangle and area signature for ours) | count | 394 / 56 | 195 / 43 | 1,726 / 79 | 620 / 53 | 253 / 72 | 100 / 19 | 18 / 7 | 25 / 25 |
| Placements with an uneven scale | share | 0.52 | 0.59 | 0.62 | 0.56 | 0 | 0 | 0.11 | 0 |
| Architecture triangles | count | 1,240,121 | 412,922 | 6,992,345 | 2,312,135 | 57,452 | 18,764 | 84,024 | 20,892 |

The roof, taken apart: a reference roof is two layers. A plain plane of 28 triangles lies under a modelled tile layer
of 7,330 triangles for a piece of 9.3 x 8.5 m, placed 11 times on the house. The tiles carry three materials in shares
of 64, 28.5 and 7 percent of the tile area. Every gable crest carries a trim. Ours was one shell 0.12 m thick.

## The three lists

**The reference has it and ours did not.** Each mechanism is the worker's or the lead's reading (inferred). "Ours" in a
row means the builds that the row names, not all four rounds: the massing copy has an opening share of 0.325 and a column
ratio of 4.3, the tree tower and the massing copy have a calm pitch of 45 degrees, the pilot court has a trim share of
0.08, and the tree tower and the arcade read 0.81 and 0.72 on the bevel row because a faceted tube counts as bevelled.

| What | Number | Mechanism | Cost |
|---|---|---|---|
| A solid wall frames the openings | Opening share 0.33 to 0.54 against 0.76 with no wall at all | A solid surface gives each opening an edge and a shadow; with no wall, glass slabs are the wall | Low, but the design language must change: its trait 5 said "More opening than wall" |
| Columns of a stout order with a base and a capital | Height over width 6.6 to 9.4 against 29 and 12.3 | A post 29 times its width reads as wire, not as a member that carries a roof | Low |
| Deep eaves | 2.2 to 2.3 m on three of four (0.55 m on the dining hall) against 0.02 to 0.84 m | A deep eave casts a long shadow line on the wall and calms the roof edge | Low to medium: the eave needs a colonnade or brackets under it |
| One calm roof pitch | Median 42.5 degrees in all four against 66.7 with a spread of 53 to 71 | One pitch across a building reads as one construction | Low |
| Tall narrow windows | About 0.75 m wide and 1.8 to 2.4 m tall against panes 1.98 m wide | A narrow lancet against a wide wall, many times over, is the rhythm | Low |
| Storeys of 5 m and more | 5.07 to 6.6 m (and one step of 13.88 m in the palace) against 2.6 to 3.5 m | Scale against a figure | Low |
| Ornament on trim along the members | Trim 1.5 to 5 percent, loose ornament at most 0.15 percent, against trim 0 and loose ornament 3.9 percent | Crests and ribs read as construction; loose loops and leaves read as stuck on | Medium |
| Bevelled arrises | 62 to 69 percent of feature edges against 18 and 24 percent; the 5th percentile of feature edge length is 3 to 14 mm | A chamfer catches a highlight on every arris | Low in code, medium in triangles |
| Size | 17 to 51 figures tall against 4 to 11 | Scale (loose: ours were single pieces) | A design choice |

**The reference has it and no build of ours has it yet.**

| What | Number | Mechanism | Cost |
|---|---|---|---|
| A two-layer roof in three tile tones | 7,330 triangles for 9.3 m of roof; about 80,000 tile triangles on the house | Real tile edges at the eave and the verge, a varied tone across the slope | High: only the edge courses can be modelled inside a budget of 32,000 triangles for a house |
| Cover pieces at the joints | 5 to 11 percent of the area (loose: by class name). Parts overlap as often in ours (0.58 to 0.77 of near pairs) as in the reference (0.49 to 0.63) | A piece made for each junction hides where parts meet | Medium: a corner, merger and filler family for each wall family |
| Few meshes, reused and stretched | 43 to 79 source meshes a building; 52 to 62 percent of placements scaled unevenly | Few parts repeated read as one family | Unknown: uneven scale on a static piece was not checked in the engine |
| A unique map for each part plus a tiling detail | 92 to 98 percent of the area has a second UV set | Unique wear over a shared tiling material | High: needs a material that reads two UV sets |
| A raised floor on a ring of pointed arches | 10 support arches of 712 triangles carry the library's platform | The floor is visibly carried: the nearest reference to a platform on a tree | Low |
| Cheap large parts, costly small members | A tower of 46 m in 5,470 triangles; a rail of 1.7 m in 3,143 | Cost goes where the eye looks closely | None: a budget rule |
| Vaulted interiors, a swept roof with an arched gable, dormers, a tree stair of floating treads | Rows b5 to b8 of the draft, with their part sizes | Donor parts; see the draft's donor list | Low to medium |

**Ours has it and the reference does not:** far levels and collision bodies; triangle budgets (a reference building
has 0.4 to 7 million architecture triangles); closed meshes (the reference has 26,179 to 189,392 open edges after a
weld); one texel density; tree connections (the reference stands on platforms, never on a tree).

## How each technique acts today

No shared function and no gate of the repository builds or checks any row above for a building: every entry of this
record is at the level `sentence`. One-off kit scripts under `tools/oneoff` build their own forms of some rows (for
example a rib chamfer share in `rivendell_joint_profile.py`); they are instances for their own pieces. The Lothlorien
generators that built the rejected rounds are outside the repository (`lothlorien\kit_full\src`) and act against four
rows: `gable()` in `lothlorien_concept_geometry.py` builds posts, lancet frames and glass with no wall plate and posts
of 0.105 m radius (the wall and the column rows); `lace_railing()` in the same file puts a closed loop in every rail
cell (the ornament row); `leaf_roof_grid()` in `lothlorien_concept_profiles.py` makes one shell 0.12 m thick (the roof
row). The delivery gate of that tree (`validate_tier_records` in `lothlorien_piece_delivery.py`) checks tiers, manifold
edges and UVs and is blind to every row. Nothing was found that acts against the other rows; the draft's table gives
the line numbers. The Rivendell kit's profile
constants (an eave of 0.25 m, a pitch of 55 degrees, a column apothem of 0.14 m, a storey of 4.44 m) differ from the
reference; they belong to forms that the maintainer approved for Rivendell and stay as they are. A Lothlorien builder
must not import them.

## Not taken, and not measured

- Nothing is built yet. The rows are targets for the next Lothlorien forms until the maintainer confirms them on a
  build.
- The proportions of the reference are not taken where a picture that the maintainer chose shows another value. He
  chose the pale lace concept picture on 2026-11-27 ("This!"). By the lead's reading of that picture (by eye; no script
  measured it) it shows steep swept gables, a shallow eave and storeys of about two figures. So the roof pitch of 42.5 degrees, the eave of 2.2 m and the storey of 5 m are the reference's numbers,
  not Lothlorien's: the entries for pitch, eave and storey take the construction rule (one pitch a building, an eave
  that is carried, a tall storey for a hall on the ground) and leave the value to the picture. This is the lead's decision (2026-11-27).
- The design language's trait 5 ("More opening than wall") came from the maintainer's own reference pictures. The lead
  changed it on 2026-11-27 to "a solid frame round tall narrow openings" as a reading of this record; the maintainer has
  not confirmed it.
- Not opened: the forest city level (2 GB), the placement data, the textures and the material graphs. Colour is not
  measured. The texel density of the second UV set is a loose figure.
- Not checked: whether the engine and the Modding Kit take an uneven scale on a static piece, and a second UV set in a
  material.
- Our builds `flet_r1`, `donor_choice_r1` and `rivendell_mesh_r1` were not measured.

## The maintainer's verdicts

His words on the method and on the earlier builds are quoted under "Why" (2026-11-27, about 16:55). On the roof in the
same answers, as a note on a dark roofed picture that he dropped: "Should blend in with the trees and forest feel.
Maybe cream, brown, tan, etc." No verdict on a build
that follows this record exists yet.

## The properties this teardown measured

Composition (placed and distinct parts, class shares), module (repeat sizes, storeys), proportion (column and window
ratios, roof pitch, eave overhang), opening share by rays, ornament (trim share, loose ornament share), edges (bevel
share), surfaces (materials, UV sets), joints (cover share), reuse with stretch, cost (triangles for each building and
part).
