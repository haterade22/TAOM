# Kitless mesh export

## Overview

`tools/tpac_write_mesh.py` writes a mesh package (`_geo.tpac`) and its `RuntimeDataCache` file from an FBX, with no
Modding Kit import. It changes nothing in the game: it is a tool for the asset pipeline. The conversion and the
writer are the Bannerlord Bridge add-on's own two files, vendored unchanged; TAOM adds the frame, a rig check, a
weld, the Kit's submesh names, the material binding and a gate that compares the result with a Kit-made package.

**State (2026-12-01):** a trial tool. It stages packages that TAOM's readers accept, and on four of the five assets
measured every position and UV equals the Kit's. No asset equals the Kit's package in everything the gate judges:
on all of them about 45 percent of the triangles are quads split along the other diagonal, and three differ in skin
weights (their FBX skin data is not clean, and the Kit repairs it by another rule) or in triangle counts (cause not
found). A staged mesh (the Harad bracers) draws in the game, textured, on an entity ("The mesh probe step"); none has been worn by
a soldier yet. `tools/audit_fbx_skin.py` lists the sources with unclean skin data.

## Why This Exists

- **Today:** new geometry reaches the game only through a Modding Kit FBX import, by hand, one asset at a time. An
  agent can build and check a mesh in Blender, and then the work waits for a person at the Kit.
- **The source:** GuglagEnabler and katdou's Blender add-on (`kvilcins/bannerlord-bridge`, MIT) already writes mesh
  packages for game 1.5.x and its authors use it for armour. The maintainer's word (2026-12-01): use what they
  converted, do not write the conversion again. Reviews:
  [adopt-bannerlord-bridge-2026-12-01.md](../reviews/adopt-bannerlord-bridge-2026-12-01.md),
  [adopt-editor-free-sdk-2026-12-01.md](../reviews/adopt-editor-free-sdk-2026-12-01.md).
- **Without it:** every new or changed mesh costs a Kit session, and #1674 only removed that cost for clones.

## Architecture

### Design Challenge

The add-on is built for a mesh authored in its own Blender scene, on its own reference rig. TAOM's sources are FBX
files on TAOM's rigs, bound to materials the Kit already made. Run as it is on a TAOM FBX, the add-on's converter
gave a mesh a quarter turn away from the Kit's, with its own submesh names and its own materials and textures
(uncompressed, no mips).

### Solution Approach

```
FBX ── Blender (headless) ── vendor/bannerlord_blender_mesh.py ── arrays.npz
                                                                      |
   skeleton package ── engine bone origins ── check_rig               |
   module Assets    ── material GUIDs by name                         |
                                                                      v
        arrays.py: engine frame, weld, Kit names, bind materials ── vendor/bannerlord_mesh_writer.py
                                                                      |
                                    <out>/Assets/<fbx>/<mesh>_geo.tpac, <out>/RuntimeDataCache/<GUID>.rdc
                                                                      |
                             read back: tpac_clone_metamesh parser, hashes, tpac_rdc check
```

- **Vendored, unchanged:** the two files in `tools/mesh_package/vendor/`. A test pins their git blob ids.
- **Support:** the nine helper names those files import come from `xxhash`, `lz4` and `tools/tpac_rdc.py`, not from
  the add-on's 1,400 lines of older SDK code. A test holds a package written through the support modules against
  the content the add-on's own modules wrote for the same input.
- **Staging only:** `build` writes into a new or empty folder outside any module. Moving files into a live module is
  a separate step on the maintainer's word.

### The frame

Measured on `SK_GD_Lam_Bracer_Nob_A` (2026-12-01): the Kit's positions are the Blender world positions of the
imported FBX turned half about the vertical axis (x and y change sign), with no shift. Under that map the largest
distance between a built position and its Kit position is 0.0 on the bracers and the greaves and at most 4.3e-7 m
on the other two assets below (apart from six Isengard submeshes, listed as open). The add-on's own rule (armature space) is a quarter turn off for TAOM's rigs.

A first design fitted the frame to the skeleton's bones. It was wrong: TAOM's human rigs sit a uniform 2 cm off the
engine skeleton, so the fit would have moved every mesh 2 cm against the Kit's package. The bones are now a check
only.

### The rig check

`check_rig` moves the file's bone heads into the engine frame and measures their distance to the engine skeleton's
bone origins. The build is refused when the **median** is over 0.05 m. The limit rests on these measurements:

| Rig | Skeleton | Median | Worst bone |
|---|---|---|---|
| Four human rigs (Gondor, Harad, Isengard files) | `human_skeleton` | 20.2 mm | 22.7 mm (`r_finger0`) |
| `horse_skeleton_notused` (Rohan horse armour) | `horse_skeleton` | 4.6 mm | 85.7 mm (`horserlegankle`) |
| `dwarf_skeleton_a` (a dwarf crown) | `human_skeleton`, the wrong one | 218 mm | 297 mm |

### The weld

The add-on's converter gives a mesh with shape keys one vertex record for each triangle corner. The Kit joins equal
corners. `weld` joins records whose position index, UVs, colour and normal are equal in the basis and in every morph
frame. On the Gondor bracer (hand morphs on LOD0 and LOD1) the converter gives 17,627 records, the weld 7,886 and the
Kit 7,451. On meshes without shape keys the converter already joins corners and the weld changes almost nothing.

### What the gate found

`compare` pairs the submeshes of a staged build with those of the Kit's package of the same FBX. It first checks
that both record the same FBX hash. It then judges counts, positions (paired both ways, one to one), UVs, the
positions each triangle joins, and skin weights, and since 2026-12-03 vertex colours ("Vertex colours" below).
Batch of 2026-12-01, Blender 5.3, game v1.5.7, before the colours were judged:

| FBX | Skeleton | Submeshes | Equal to the Kit's | Differ only in quad diagonals | Other differences |
|---|---|---|---|---|---|
| `SK_HD_ST_Bracers_A` (Harad, 6 meshes) | human | 72 | 0 | 66 | 6 with triangles a quad diagonal does not explain; weights within 0.007 |
| `SK_GD_Sere_Greaves_Noble_A` (Gondor, 4 meshes) | human | 52 | 0 | 40 | 12 with such triangles; weights within 0.008 |
| `SK_GD_Lam_Bracer_Nob_A` (Gondor) | human | 22 | 0 | 2 | skin weights on 18, up to 0.036; 8 with such triangles |
| `SK_Uruk_Hai_Chainmail_B` (Isengard, 4 meshes) | human | 70 | 0 | 0 | skin weights on 56, up to 0.23; triangle count on 14; positions on 6 |
| `LRD_horse_armour_10` (Rohan) | horse | 12 | 0 | 0 | skin weights on 5, up to 0.34; triangle count on 7 |
| `SK_Dwarf_Dain_Crown_A` | human (wrong on purpose) | | | | refused by the rig check |
| `SK_GD_Ano_Helmets_Inf_A` (Gondor) | human | | | | the converter refuses it: "vertex groups do not match" the skeleton; not examined |

No submesh is unpaired, and UVs agree on every pair compared.

**Explained:**
- **Quad diagonals.** Where triangle counts are equal, 43 to 47 percent of the triangles are a quad that Blender
  splits along one diagonal and the Kit along the other; the rest are identical. Blender's fixed and alternate split
  rules were tried on the Gondor greaves and reproduce the Kit no better (54.5 and 54.1 percent of triangles
  identical, against 54.5 with Blender's own choice), so the option was not kept. The surface is the same where a
  quad is flat. The gate still fails on it: whether a build that differs only in this may count as equal is the
  maintainer's decision.
- **Vertex records.** See "The weld".
- **Skin weights: the source files are not clean.** The skin clusters were read straight from each FBX, with no
  importer between (2026-12-01). The weights agree with the Kit's exactly where the file's own data is clean, and
  differ where it is not:

  | FBX | Weight sums of a point in the file | Most influences on one point | Bones named | Against the Kit |
  |---|---|---|---|---|
  | Gondor greaves | 0.992 to 1.000 | 3 | 28 | agree (within 0.008) |
  | Harad bracers | 0.992 to 1.000 | 4 | 28 | agree (within 0.007) |
  | Gondor bracer | 0.309 to 1.003 | 4 | 28 | differ, up to 0.036 |
  | Isengard chainmail | 0.760 to 1.241 | 14 | 28 | differ, up to 0.23 |
  | Rohan horse armour | 0.292 to 1.602 | 5 | 39, for a skeleton of 32 | differ, up to 0.34 |

  The engine skins four influences that sum to 1, so each reader must repair such a file, and the two repair it
  differently. The converter keeps the four largest raw weights and scales them to 1. On the horse armour that is
  the file's own data: the point that has 0.99 on `horse_head` here is 0.986, 0.0095 and 0.0004 in the file, and no
  point of that mesh has the Kit's 0.65 and 0.35 for those two bones. What rule the Kit applies is not known.
  So on these three assets the staged build follows the artist's file and the Kit's package does not, and today's
  game shows the Kit's version. Which one the game should show is the maintainer's decision; the cleaner fix is at
  the source, an FBX with at most four influences that sum to 1.

**Open, cause not found:**
- **Triangle counts and stray triangles.** Some submeshes have a few more or fewer triangles than the Kit's (a horse
  LOD5 submesh has 6 here and 12 in the Kit's; an Isengard one has 858 here and 856 there), and some have triangles
  no quad diagonal explains. Not examined.
- **Positions on six Isengard submeshes** fail the two-way pairing. Not examined.
- **Normals** are printed, not judged. On the Gondor greaves, the Isengard asset and the horse armour every normal
  is within 2.6 degrees of the Kit's. On the two bracer assets most are not (median 14 and 18 percent of a submesh's
  normals within 2.6 degrees). Not examined.

Until these are explained, a staged package will not deform or shade exactly as the Kit's does. Run `compare` on an
asset of the same kind before trusting a build.

### The source check: `tools/audit_fbx_skin.py`

The weight finding above made a tool of its own (#1679). It reads the skin clusters straight from a binary FBX and
names each skinned mesh whose data an importer must repair: weights that do not sum to 1 (`SUMS`), more than four
bones on a point (`INFLUENCES`), or a bone the named skeleton does not have (`BONES`). It reads only.

```
python tools/audit_fbx_skin.py <file.fbx or folder> [--skeleton-tpac <package> --skeleton <name>] [--min-weight 0.01] [--quiet]
```

Its verdict agrees with the gate on all five assets above: the two whose weights equal the Kit's are clean, and the
three that differ are not.

Run over the Armory's `AssetSources` (2026-12-01; 1,590 FBX files, all read, 24,350 skinned meshes with their LODs):

| | Meshes |
|---|---|
| Not clean | 16,855 (69 percent), in 432 files |
| Weight sums off 1 by more than 0.01 | 9,680 |
| More than four bones on a point | 14,438 |
| The same, not counting a weight of 0.01 or less as a bone (`--min-weight 0.01`) | 9,956 |
| Not clean, LOD0 or a mesh with no LOD suffix | 3,188 |

So for most of the Armory's skinned meshes the weights in game are the Kit's repair of the file, not the file's own
data. Nothing here says the repair looks wrong: these meshes ship and are played. It does mean that a build by
another route will deform them differently until either the sources are clean or the Kit's rule is known. A source
is clean when each point has at most four bones and its weights sum to 1; in Blender that is Limit Total (4) and
Normalize All before the export.

## Key Files

| File | Purpose |
|---|---|
| `tools/tpac_write_mesh.py` | `build` and `compare` |
| `tools/blender/mesh_to_arrays.py` | The headless Blender step: FBX to `arrays.npz` |
| `tools/mesh_package/arrays.py` | Engine frame, rig check, weld, Kit names, material binding, vertex colour byte order |
| `tools/mesh_package/vendor/` | The add-on's converter and mesh writer, unchanged, with their licences |
| `tools/mesh_package/support/` | The helper names the vendored files import |
| `tools/mesh_package/README.md` | Origin and notices |
| `tools/tpac_mesh_levels.py` | `relevel`, `install`, `undo` and `check` ("Fewer triangles by renumbering levels") |
| `tools/data/mesh_levels.json` | The models `check` holds to their levels and their weight |
| `tools/audit_fbx_skin.py` | The source check: reads FBX skin clusters and names meshes an importer must repair |

## Dependencies

- Blender 5.0 or later (the converter uses `mesh.corner_normals`); measured on 5.3 through `blender-launcher.exe`.
- Python `numpy`, `lz4`, `xxhash`.
- `tools/tpac_clone_metamesh.py` (parser), `tools/tpac_rdc.py` (cache file), `tools/tpac_skeleton_dump.py` (bones).
- A game install for the skeleton, and a module whose `Assets` hold the materials the mesh names.

## Tests

`python -m unittest tools.tests.test_tpac_write_mesh`: the vendored files are the add-on's; the frame, the rig check
with its refusals, the weld with and without morph frames, the names, the material binding, the arrays file, the
skeleton reader, a full `build` from synthetic arrays read back with TAOM's own parsers, its refusals (each leaves
no stage behind), each difference the gate must fail on, and the support modules against the add-on's own output.
None of them starts Blender. An independent review ran 36 single-line mutations; the tests missed 8, and a test
now covers each of those.

`python -m unittest tools.tests.test_tpac_mesh_levels`: each refusal and each value `check` owns, on a package made in the test.

## How to verify in game

Step 1 is done (run `20261202-112140`, through the mesh probe step). Steps 2 and 3 are owed.

1. Stage the asset closest to the Kit's (the Harad bracers) and, on the maintainer's word, copy its package and
   cache file into a test module under new mesh names.
2. Point one item at a staged mesh and run a Custom Battle (`/game-run`) with a troop that wears it.
3. Expect the piece drawn in place, textured by its Kit-made material, following the arm in motion, with LODs
   switching at distance. Then compare a picture with the Kit-made piece on the next soldier.

## How to stage and judge a mesh

```
python tools/tpac_write_mesh.py build --fbx <file.fbx> --module <module with the materials> --out <new folder> [--name-suffix _x]
python tools/tpac_write_mesh.py compare <new folder>/Assets/<fbx name> <the Kit's _geo.tpac of the same FBX>
```

For a creature, name its skeleton: `--skeleton-tpac <package> --skeleton <name>`.

`--name-suffix _x` puts `_x` on every mesh name, before the LOD part (`sk_a.lod1` becomes `sk_a_x.lod1`), so a staged mesh can
stand in a module beside the Kit's package of the same FBX. Letters, digits and underscores only; a suffix that would read as
another mesh or LOD (`_lod0`) is refused before Blender runs. `compare` pairs submeshes by name, so it needs a build
without the suffix.

## The mesh probe step

The step `mesh_probe` of the command trial ([unattended runs](../reference/unattended-game-runs.md), "A custom battle check
for your own work") asks the real game for named metameshes, stands each on an entity and takes a picture.

**Result (run `20261202-112140`, v1.5.7, #1676, #1674).** One battle, three packages in a row:

| Package | Cache file | Found | Meshes, faces | In the picture |
|---|---|---|---|---|
| Harad bracers, built by `tpac_write_mesh.py` from the FBX | written by the tool | yes | 12, 17,182 | drawn, textured |
| helmet clone (`tpac_clone_metamesh.py`) | cooked by `tpac_rdc.py` | yes | 6, 2,518 | drawn |
| the same helmet clone under another name | none | yes | 6, 2,518 | nothing |

So a package made with no Modding Kit draws, and the cache file is what makes it draw. The lookup and the two counts do not
depend on it. Run `20261202-111952` showed the third package alone and drew nothing too.

Run it from the checkout that holds the change, with no game running, after `pwsh ./build.ps1` and with the staged
package and its cache file in a module the game loads (step 1 of "How to verify in game"):

```
python tools/run_command_trial.py --steps enter,mesh_probe --mesh-probe name1,name2 [--mesh-probe-absent name3] [--mesh-probe-levels N] [--mesh-probe-min-levels M]
```

`--mesh-probe` names the metameshes that must exist. `--mesh-probe-absent` names a control, a name no package defines, so
the run shows that the lookup can miss. A package with no cache file is not such a control, as the table shows. The wrapper writes both lists into the arm file (keys `mesh_probe`
and `mesh_probe_absent`). It refuses the step with no name, a name in both lists, a name with a character outside ASCII
letters, digits, `_`, `.` and `-`, and either flag without the step. The step needs `enter` and is not in the list that a
run with no `--steps` arms.

In the mission tick the step asks the engine for each name with `MetaMesh.GetCopy(name, showErrors: false,
mayReturnNull: true)`, so a missing name gives no error popup. It puts each name of the first list that exists on an
entity of its own, in a row 2 m apart, 5 m in front of the camera, facing it. With a soldier kept, the row stands 5 m from
his chest toward the camera instead, or half the way when the camera is nearer than 10 m. It waits 4 s for streaming, saves `hud_mesh_probe.png`, waits 1 s for the engine to
write it, and removes the entities. A step that times out or aborts leaves them in the scene until the battle ends, so name
`mesh_probe` last in `--steps`. A name of the absent list is never drawn.

The line is `[SeatTrial] step=mesh_probe result=<PASS|FAIL> <facts>`:

| Word | Meaning |
|---|---|
| `asked`, `found` | Names of `--mesh-probe` asked and found |
| `missing` | The names not found, or `none` |
| `meshes` | `name:count` for each found name, the number of meshes in its metamesh |
| `faces` | `name:count`, the sum of `Mesh.GetFaceCount` over those meshes. A report only: no rule reads it, and whether the engine counts faces of a mesh with no edit data is not known |
| `placed` | Entities made |
| `picture` | The picture file (`.bmp`; the runner leaves it in the run folder as a PNG), or `none` |
| `absent_asked`, `absent_found` | Names of `--mesh-probe-absent` asked, and those found (`none` is right) |

The step passes only when every name was found, one entity stands for each, the picture call
returned, and no absent name was found. A failure starts with `reason=`, the first fact that failed, in this order:
`no-names`, `bad-name`, `name-in-both-lists`, `mesh-missing`, `absent-name-found`, `levels`, `material`, `entities`, `picture`.
`levels` and `material` read the level words and need a level flag; `bad-levels` stops the step before the lookups (see
"One battle for every distance version").
`mesh-missing` covers a metamesh with no mesh too: with `mayReturnNull` the native lookup
(`IMetaMesh.CreateCopyFromName`, v1.5.7) gives null for it.
A run that passes still needs a look at the picture: the step passes on a package that draws nothing (the third row of
the table).

### One battle for every distance version (levels)

`--mesh-probe-levels N` (1 to 8) shows each found metamesh once for each of its authored levels, the lowest N of them, so one
battle proves every level. `--mesh-probe-min-levels M` (1 to 8) fails the step when a name has fewer than M authored levels, and
works without copies. `--mesh-probe-allow-default name[,name]` (repeatable) names the models that really use the engine's default
material. All three need `--mesh-probe`, and each allowed name must be one of its names. With none of them the step, its line
and its picture are as they were.

```
python tools/run_command_trial.py --steps enter,mesh_probe --mesh-probe gundabad_town,gondor_village_2 --mesh-probe-levels 8
```

**Authored levels.** The package loader (RVA 0x2AB0C0) gives each mesh one mask bit, `1 << its level`, and then calls the fill
(RVA 0x2A0D60), which gives every level that has no mesh the meshes of the level before it, as extra higher bits. So the
lowest set bit of a mask is the authored level of its mesh, and the authored levels of a metamesh are those lowest bits.
`GetLodMaskForMeshAtIndex(i)` (RVA 0x4BAF60) reads the mask: the 4 bytes at +8 of the i-th 16-byte mesh entry, the field the draw
loop tests with `mask & (1 << level)`. A package with the levels 0, 1, 2 and 5 holds the masks `0b1`, `0b10`, `0b11100` (filled
to levels 3 and 4) and `0b100000`. One with the levels 0 and 5 holds `0b11111` and `0b100000`. One with the levels 1, 2 and 3
holds `0b10`, `0b100` and `0b1000`, and nothing at level 0.

**How copy k shows level k.** The copy is the metamesh with its lod bias set to k. `MetaMesh.SetLodBias(k)` writes the integer
at offset 0x5c of the native metamesh (`IMetaMesh.SetLodBias`, RVA 0x4BAC90: `*(param_1 + 0x5c) = param_2`). The draw function
(RVA 0x29DB40) adds that bias to the level of the entity, limits the sum to 0 to the number of levels minus 1, and draws the
meshes whose mask holds that bit. Each copy's entity has its enforced maximum level set to 0
(`GameEntity.SetEnforcedMaximumLodLevel(0)`, RVA 0x4B1ED0, writes the byte at +0x30e). The level of an entity is the smaller
of its distance level and that byte (RVA 0x328E50), so it is 0 at any distance and at any Environment Detail
([static-mesh-lod-selection.md](../reference/engine/static-mesh-lod-selection.md)), and the level a copy shows is its bias.
`IGameEntity.AddMultiMesh` links the metamesh object to the entity and does not clone it, so the bias set before it is the one
the draw reads.

**Where the copies stand.** One row for each name, the rows one above the other along the camera's own up axis (the viewer's
right crossed with the camera's look, so the rows stay in the picture although the Seat looks down), the first name on top, each
row centred. A kept soldier is ignored in this mode: the row stands along the camera's look. Each copy is scaled so that its
largest side is 2 m (a map icon model is 0.5 m to 60 m wide), and the centre of its box (the minimum plus half the side) stands on
its slot. Two copies of a row are a scaled width plus 0.5 m apart, and two rows a scaled height plus 0.5 m. The camera distance is
at least 5 m and grows until the widest row and the tallest stack fit the camera's field of view (read from the camera; a value
that is no angle gives a fallback of 65 degrees across and 40 up), with 10 percent to spare, plus half the largest scaled depth,
so the front of a copy stays inside the view. A name with fewer authored levels than N gets one copy for each of them. A model
whose box is not finite or has no size is shown at scale 1 and its scale reads `unmeasured`.

**The words** (added at the end of the line when any level flag is given):

| Word | Meaning |
|---|---|
| `levels` | `name:0/1/2/5`, the authored level numbers of each found name, or `none` |
| `level_meshes`, `level_faces` | `name:a/b/c`, for each authored level the meshes made for it, and the sum of their `Mesh.GetFaceCount()` (summed as long, clamped to 2147483647 for the text) |
| `default_materials` | `name:a/b/c`, for each authored level the meshes whose material is null or the engine's default one |
| `scale` | `name:value`, the scale of each name (`unmeasured` when the box is no measurement). Only with copies asked |
| `not_shown` | `name:a/b`, the authored levels left out because fewer were asked than the name has, or `none`. It fails nothing. Only with copies asked |

**Failures.** `levels` when a name has fewer authored levels than M, has no authored level at all, has no mesh at level 0 (the
engine then draws nothing near the camera), or has an authored level whose meshes have no face. `material` when any mesh has no
material or the default one, at any level, unless its name is allowed. `entities` wants one entity for each copy. `bad-levels`
when the arm file holds a level value out of range, and `bad-name` for an illegal name of the allow list; the step then looks up
nothing.

**The material read.** `Mesh.GetMaterial()` gives the pointer the mesh holds (`IMesh.GetMaterial`, RVA 0x4B81D0, reads the field
at +0x1b8: null for none), and `Material.GetDefaultMaterial()` the engine's default (`IMaterial.GetDefaultMaterial`, RVA 0x4B7CD0).
A mesh counts when its material is null or has the default's pointer. The package loader binds a mesh's material by its
reference when it loads the mesh (RVA 0x662C0, called from 0x2AB0C0). When the reference is not found the engine logs "Unable to find
material for mesh %s" and binds the default material of kind 0, `default_regular` (RVA 0xAC520, the call that `GetDefaultMaterial`
makes too), so the pointer is the same. The binding happens at the load, so the read at the lookup is not too early. The default
variants for skinning and normal maps (`default_skinning` and the like) are other materials: a mesh bound to one of them is not counted.

**What only a game run shows.** That each copy draws the level that its bias names (compare `level_faces` with the picture),
that the metamesh box is filled in (else `scale` reads `unmeasured`), and that the layout reads well in the picture.

**The first run** (2026-12-04, run `20261204-151017`, clean trunk `ef6559790`) showed five metameshes: four Gundabad map
models and the mumak tower, each from a copy of its package under a new name and GUID in a probe folder of the live
`TAOM_Map`, taken away after the run. The line reads `result=PASS`, `levels` warg pit 0/2, castle 0/4, town 0/6, map
fortress 0/5 and mumak 0/2/3/4/5, `default_materials` 0 at every level, and `not_shown=none`. `level_faces` equals the
triangle counts of the staged packages where they were judged: warg pit 5,874 and 1,729, castle 23,247 and 1,217, mumak
221,119, 110,559, 44,221, 17,687 and 6,959. The town (91,044 and 5,107) and the fortress (11,449 and 801) were reported,
not judged. The picture shows 13 copies in five rows: each far version beside its near version with the same outline
and textures, no hole, and the mumak tower complete at all five levels. The Gundabad copies hold the Kit's near version
and far versions that a study script appended (`append.py`, not in the repo), so Kit data and written data draw from
one package. At the picture's distance the
levels of one model look alike, so the picture does not show which level each copy draws: that rests on the bias read
above.

## Performance

No runtime cost: the tool runs offline. A staged mesh with shape keys can carry more vertex records than the Kit's
(7,886 against 7,451 on the Gondor bracer), which is render cost on that mesh.

## Vertex colours

The vendored converter packs a vertex colour with red in the low byte and blue in the third. The Kit's edit data has
them the other way round. On the FBX of the Kit's Dale icon package, 1,536 of 193,157 vertices differed from the Kit's
colour at the same position and UV; with the two bytes swapped, none does. On Gundabad it was 1,500 of 60,747, and none.
In the rest red equals blue, which hides the fault. `load_arrays` in `tools/mesh_package/arrays.py` swaps the bytes, so an
`arrays.npz` of an earlier run is put right too; the vendored file stays the add-on's own. A package staged before
2026-12-03 from a mesh with coloured vertices must be staged again.

`compare` fails a submesh when a vertex record has a colour that no record of the other package has at the same position
and UV, in either direction. The comparison is exact. It does not tell which side of a hard edge has which colour. The
second colour set is not compared: the writer makes it white, and it is white in both Kit packages.

## Fewer triangles by renumbering levels

`tools/tpac_mesh_levels.py` makes a mesh lighter near the camera with the Kit's own data and no new geometry. The level
number in a submesh's record decides at which level the client draws it. A level with no submesh is filled from the
level before it (native v1.5.7, `FUN_1802a0d60`). So a mesh whose level 0 is too heavy can use its level 1 from the
start:

```
python tools/tpac_mesh_levels.py relevel <module>/Assets/<...>_geo.tpac <metamesh> --levels 1:0,2,3,4,5 --out <new folder>
python tools/tpac_mesh_levels.py install <new folder>            (dry run; --apply copies the pair)
python tools/tpac_mesh_levels.py undo <new folder> --apply
python tools/tpac_mesh_levels.py check
```

`relevel` changes the level numbers, the `.lodN` part of the submesh names and the names segment. It drops the
submeshes of a level that is not named, with their cache rows. The other edit segments and cache rows stay byte for
byte. The new numbers start at 0 and keep the order of the old ones. A submesh record has no size field, so the tool
reads one layout only: the record must end where a plain record ends and must list the package's edit segments in
order. A metamesh with cloth submeshes is refused.

The package and the cache file belong together, and a package whose cache lacks a row for its near level draws nothing,
while an extra unused cache row is harmless. So `install` replaces the package first and the cache second, and `undo`
and rollback replace the cache first and the package second: a stop between the two leaves the new package with the old
cache, which still draws, and running `undo` again repairs the pair. The stage records the hash of each live file it
was built from. After a Kit save of the same package, run `relevel` again.

**The first case** is the war tower of the mumak, `sk_mumakil_platform_a1` in LOTRLOME_Armory: 442,238 triangles at level 0
and 221,119 at level 1. With `1:0,2,3,4,5` the package goes from 48,662,800 to 27,848,490 bytes and the cache file from
45,027,316 to 26,356,018 (2026-12-03, a dry proof). The pair is live since 2026-12-04. A new `relevel` of the old pair
gives the live files byte for byte (xxh64 `0f15bd80bcf892bc` and `eaa479ceaed1b460`). The old pair is in
`E:/TAOM_backups/kitfree-lods/mumak`; to undo, close the game and the Kit and copy it back, the cache file first and the
package second. `tpac_rdc.py check --module` on the live Armory found 0 problems before and after the copy. A copy of
this package under a new name drew all five levels in the first probe run above, and the crew battle on the live pair
passed ([mumakil.md](mumakil.md), "Distance levels"). Whether the platform looks the same inside 15 m is the
maintainer's look.

A Kit import of the old FBX, or a reinstall of the module, brings the heavy level back, and nothing in the log says so.
`check` finds it. `tools/data/mesh_levels.json` has one row for each model: module, package, metamesh, levels, and the
most triangles allowed at level 0. Its first row is the mumak platform above. `check` is the `mesh-levels` gate of
`tools/data_gates.py`, which any changed package selects; exit 2 (a module that is not installed) is NOT RUN. The game reads
`Assets/` while that folder exists, and players get the change only with the next packs that the Modding Kit makes.
Whether the Kit keeps a package written by a tool is UNVERIFIED.

## Changelog

- 2026-12-01: first version (#1676).
- 2026-12-01: the FBX skin audit (#1679).
- 2026-12-02: `--name-suffix`, the mesh probe step and its first result in the game (#1676).
- 2026-12-03: `--mesh-probe-levels`, `--mesh-probe-min-levels` and `--mesh-probe-allow-default`: one copy for each authored level at its own bias with the entity's enforced maximum level at 0, the level words, the `levels` and `material` reasons (#1676). Not yet run in the game.
- 2026-12-03: `tpac_mesh_levels.py`; vertex colours in the Kit's byte order, and judged by `compare` (#1676).
- 2026-12-04: the first probe run of every level passed; the mumak pair is live; `check` is the `mesh-levels` gate (#1676).

## GitHub Issue

#1676, #1679
