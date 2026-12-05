# Teardown: the rock surface of a mountain that holds a carved gate (2026-11-29)

The record of one teardown: what the reference pictures and five sculpted rock models have that our rock did not,
measured. The techniques that came out of it are entries of the [knowledge store](../../features/knowledge-library.md);
each names this record as its source. The trigger was a second rejection of the same surface.

| | |
|---|---|
| **Part** | The rock of the mountain round the great gate of the dwarven kingdom kit: 16 static pieces, about 615,000 triangles at level 0, one tiling texture set `t_erebor_gate_rock_a` |
| **Reference** | Four pictures of the model that the gate copies: `ref_27` of the maintainer's own set and the fetched `web_22`, `web_34`, `web_37`. They were read where they lie and went to no service. Rock sculpts from an image and text to 3D tool (Tripo, text prompts of generic words only). The probe measured two: `cliff_text_01` (sculpt 1) and `rock_cliff_sample_01` (sculpt 2), the sample that our own chain already used; that one was then left out, because its sculpt carries marks. Four more (`cliff_text_02`, `_03`, `cliff_plates_text_01`, `_02`) became pieces of the pilot and were measured there |
| **How the reference is used** | The pictures as a measure only. The sculpts as a measure and, in the pilot, as data: decimated game pieces with new UVs and rebaked maps |
| **Measured against** | Ours before: round 3 of the rock chain, level 0. Ours now: round 6 (delivery 6d, the rock in the import package of 2026-11-29 03:49) at three stages of its chain: the remeshed mass, the dense rock with plates, level 0; and the package's FBX files with their normals and maps. Each report names its input files with an md5 of their first megabyte and their counts; the hashes are not repeated here |
| **Files** | `teardown/rock_2026-11-29/` in the gate's work folder under `E:\LOTRAOMAssets\_auto_workspace\kingdom_kits\erebor_gate`: the probe `rock_teardown_probe.py`, the reports `mesh_numbers_v4.json`, `sculpt_numbers_v5.json`, `pic_numbers_v2.json`, `pic_numbers_v2f.json`, `map_numbers.json`, `normals_pkg.json`, `probe_selftest.json`, the table `ROCK_TEARDOWN_NUMBERS.md` (41 rows, each with its script, subset, resolution and sensitivity) and the sheet `S_rock_teardown.png`. The pilot: `rock_pilot/r3/` with `ROCK_PILOT_NUMBERS_r3.md` |

## The maintainer's verdicts, in his words

- 2026-11-27, about 16:44, after he orbited the mountain's first mass in Blender: "The texturing will need work."
- 2026-11-29, about 08:45, after his first look in Blender, with a picture of the package from above-left: "The texture on this mountain looks
  like melted wax. It needs WAY better texturing. The overall piece looks amazing".

He has not yet looked at the pilot's five variants. The picks below are the session's until he does.

## How the numbers were taken

One script, `rock_teardown_probe.py`, measured the pictures, the meshes and the maps. It writes its arguments and its
input files into each report.

- **Scale of the pictures:** one unit is the front's height, 188 m, read in `ref_27` as 715 pixels. The close views
  have 3,102 to 5,013 pixels a unit, ours 3,902. `web_22` has a loose scale.
- **Rock masks:** hand polygons on the references, the package's rock mask render on ours.
- **Light:** ours is one sun and a sky of 0.3. The references are photographs of a lit model with an unknown camera.
  Every picture row is therefore loosely comparable between the references and ours, and comparable between two
  builds of ours.
- **Mesh rows:** a depth map as seen from the field, cells of 0.125 m with 8 samples a cell, without the front's own
  box. The sculpts were read at 55.65 m a unit, the scale that our chain gave the sample; a ratio does not depend on
  it.
- **Planted patterns** (`probe_selftest.json`): vertical ribs read far over 1 in the direction ratio, cross ribs
  under 0.1, crisp creases 0.333 in the crisp ratio against 0.167 for a rounded wave.

These numbers cannot be made again from the repository: the probe, the builds and the pictures are in the asset work
folder.

## What was measured

| Entry | The references and the sculpts have | Ours before, ours now |
|---|---|---|
| [relief-needs-vertices-at-half-its-smallest-form](../techniques/relief-needs-vertices-at-half-its-smallest-form.toml) | Sculpts: a mean edge of 0.08 and 0.19 m, 340 and 84 triangles a square metre. Close pictures of the references: 0.49 and 0.56 of the rock's pixels change by more than 0.05 in luminance over 0.001 of the front's height | Mean edge 0.61 m on the remeshed mass, 0.77 on the dense rock, 0.96 at level 0 (round 3: 0.76 and 0.95); 3.0 triangles a square metre at level 0. The dense rock and the remeshed mass have one face count (1,659,940): the plates only move the vertices of the remesh. Edge density close: 0.04 to 0.05. The decimation to level 0 loses no relief: every depth-map relief and crispness row of the dense rock and of level 0 agrees within 2 percent (`mesh_numbers_v4.json`). The share of edge length over 30 degrees differs (0.330 against 0.393); that row is not comparable across two tessellations |
| [cliff-face-clad-with-sculpted-rock-pieces](../techniques/cliff-face-clad-with-sculpted-rock-pieces.toml) | Relative fine contrast at 0.19 to 0.38 m, close: 0.092 and 0.111 | Ours 0.044 to 0.068 (clay and maps). The pilot at a man's eye 60 m out: the rock as packed 0.051, clad with sculpted plates 0.093 to 0.098, clad with sculpted flakes 0.085; from 10 m: 0.018 as packed against 0.102 to 0.131 clad |
| [crisp-edge-keeps-split-normals-to-the-game-file](../techniques/crisp-edge-keeps-split-normals-to-the-game-file.toml) | (not measurable on a picture) | The package's 16 level 0 pieces: 292,508 edges turn more than 30 degrees (mean 59 degrees); 50.4 percent of them carry split normals. Over all of those edges, split or not, the corner normal stands 17.8 degrees off its face's normal on average. The chain marks an edge sharp only over 50 degrees. A trial with every edge over 30 degrees sharp is crisper and then shows the blocky steps of the level 0 mesh (mean edge 0.96 m) |
| [natural-face-direction-ratio-against-references](../techniques/natural-face-direction-ratio-against-references.toml) | Gradient energy across over down at 0.4 to 1.5 m: 1.22 and 0.81 in the front views, 1.47 and 1.49 close | 2.69 to 3.06 in the front views (round 3: 2.99). On the mesh the slope ratio is about 5 in the bands 0.25 to 4 m; the remeshed mass alone already has 2.7 at 1 to 4 m. The chain's tile has 3.9 to 4.5, because `sample_prep.py` turns the sample so that its splits stand vertical; the sample itself has 9.5 to 12. Close, ours is 0.98 to 1.09 against the references' 1.47 and 1.49: the fault is in the front views |
| [rock-tile-has-no-courses](../techniques/rock-tile-has-no-courses.toml) | A sculpt's own maps: one unique map over 121 m, a normal map tilt of 1.8 degrees at the mean. Its tilt ratio (1.03) says nothing: the turn of its automatic UV islands is unknown | `t_erebor_gate_rock_a`: a repeat of 5.3 m at 193 pixels a metre, a normal map tilt of 33.8 degrees at the mean (72 at the 90th percentile), squared tilt across over squared tilt up and down 0.42 (V is up by our UV rule): horizontal courses. Diffuse contrast at 0.8 to 3.2 m: 0.002 against the sculpt's 0.045 |
| [stone-colour-two-hue-clusters-as-rendered](../techniques/stone-colour-two-hue-clusters-as-rendered.toml) | Hue clusters in the rock's pixels: 3, 4 and 2 in the three lit pictures (1 in the dark `ref_27`); chroma 5.3 to 7.6 at the mean | 1 cluster as rendered, front and close, chroma 2.1 to 2.4. The diffuse map itself holds 4 clusters at a chroma of 5.8: the render loses them. The count takes only pixels with a chroma over 4, and the 95th percentile of ours is 3.7 to 3.8, so the single cluster is partly an effect of that filter. The pilot's plates and flakes in the mid tone give 2 clusters at 60 m; the plates give 1 from the wall foot, and the variant with plates near men gives 1 without the old rock |

## The three lists

Each line of the first two lists has its number and its mechanism. A number of the pilot is from a man's eye 60 m
out unless the line says otherwise.

**The references have it and ours did not (the pilot has it now, not the package):**

- Forms of 0.2 to 1 m with crisp edges, on faces a man stands near. Edge density close: 0.49 and 0.56 against 0.04
  to 0.05. Relative fine contrast: 0.092 and 0.111 against 0.044 to 0.068; the pilot's cladding 0.085 to 0.098.
  Mechanism: light. A broken edge gives a thin bright line and a thin dark crack; without them a lit face is one soft
  gradient, which reads as a poured mass.
- No single direction at 0.4 to 1.5 m in the front views: 0.81 and 1.22 against 2.69 to 3.06; the pilot's plates 0.92
  to 0.96. Mechanism: rhythm. Ribs that all run down a face read as a flow.
- Two or more hues in the lit rock: 2 to 4 clusters against 1; the pilot's plates in the mid tone 2. Mechanism: light
  and material. One hue reads as one cast material.

**The references have it and ours still does not:**

- The same forms on the whole mountain: the package's rock is unchanged, with the numbers of the first list.
  Mechanism: as the first line above.
- Fine contrast above the reach of the cladding, where the plan keeps the old mass with hard creases: the rock as
  packed reads 0.051 against the references' 0.092 and 0.111. Mechanism: light, as the first line above.
- A silhouette of broken blocks against the sky. Outline length over its smoothed length: 1.03 and 1.06 on `ref_27`,
  1.09 and 1.19 on ours, not comparable as measured (the two masks differ in kind). A taste until it is measured
  again.

**Ours has it and the references and sculpts do not:**

- A closed solid in 16 pieces with detail levels and collision bodies; siege lanes cut under the terrain's level;
  joints with the carved front that a joint gate checks.
- A triangle count a siege scene can carry: about 615,000 at level 0 for the whole mountain. The five sculpts of the pilot have
  62,206 to 101,897 open edges before repair, and no levels.
- One tone for the whole kit. The sculpts' own bakes differ widely (one is a saturated violet); the pilot gives each
  piece a measured tone.

**Costs of taking the first two lists:**

- Cladding where men and the near field see the rock (the pilot's variant V5): 136 instances of pieces of about 9,500
  triangles, 1.29 million triangles at level 0 beside the old mass's 0.615 million. Cladding every steep face
  (141,667 square metres): 417 instances and 3.34 million by round 1's estimate, at 2.94 instances a 1,000 square
  metres and pieces of about 8,000 triangles. Round 3 has a higher density (3.38) and larger pieces and printed no
  such row, so the number would be higher.
- Each piece set is three maps (2048, 2048, 1024): about 8.7 MB a set with block compression. The compression is an
  assumption; the engine's real formats were not checked.
- Round 3 of the pieces fails its see-through gate at far levels of two pieces (e and f). All five pieces have UV
  folds, over 100 on b, e and f. Pieces e and f carry marks in their sculpts (comb-like grooves, engraved circles),
  which must go.
- Hard creases on the old mass alone cost no triangle, and they show the blocky steps of its level 0 mesh.

## What acts against each technique today

| Technique | Acts against it | A gate for it |
|---|---|---|
| Vertices at half the smallest form | `chain_r6.sh` calls `remesh_r2.py` with `--voxel 0.6 --smooth 2`, and `plates_r2.py` moves those vertices along smoothed normals and shrinks the move where a face folds (`unfold`) | None. The rock's gates check closure, clearances, lanes and joints. Not proven: no check was broken on purpose, because none reads relief |
| Cladding with sculpted pieces | Nothing; it did not exist | The pilot's piece gates (altitude, closed body, zero normal, green channel, see-through) caught a planted fault on every piece. They are the pilot's own scripts, outside the repository |
| Split normals to the game file | `build_r3.py` calls `smooth_by_angle(ob, 50.0)` on each level of the rock (`blender_build.py`: every face smooth, then sharp over the angle). Edges between 30 and 50 degrees stay smooth. That the measured split share of 50.4 percent comes from this threshold is a reading, not tested | None for the rock. The package's check reads zero normals in the FBX file, not split ones |
| Direction ratio | `sample_prep.py` turns the sample so that its splits stand vertical, on a mass whose own ratio is already 2.7 | None |
| A rock tile with no courses | Not traced: the record of the tile's choice was not read for this teardown. The tile is a smooth stone with horizontal courses in its normal map (the measured 0.42) | None |
| Two hue clusters as rendered | Not traced: the map holds four clusters and the render shows one. The low chroma of the render (2.1 to 2.4 against the map's 5.8) is the measured part | None |

## Not taken

- The package's rock stays as round 6d until the maintainer picks a variant (decision RK-6 of the lead, 2026-11-29
  09:39, in the asset job's build record).
- Round 7 of the rock chain, a look round with smoothing, was stopped: it would make the fault worse (RK-3, the
  lead, 2026-11-29 08:59).
- A cladding of every steep face is not the plan the lead leans to (RK-8, 2026-11-29 10:27: cladding where a man or
  the near field meets the rock). The triangle count as its reason is the writer's reading. The maintainer's pick
  is open.
- Hard creases alone were not taken as the repair. No decision row says so: it is the writer's reading of the trial
  of 09:39 ("shading is one part of the cause, not all of it"). RK-8 keeps hard creases for the far mass.
- `rock_cliff_sample_01` and its texture job were left out: marks in the sculpt, a poor texture (RK-11, the lead,
  2026-11-29 10:59).

## Tastes, as questions to the maintainer

Plates or flakes. A mid grey-brown with ochre or a dark slate. Cladding near men only, or more of the mountain.

## The properties this teardown measured

For a natural rock face. A carved or dressed face needs other rows.

| Property | Unit | How it was measured |
|---|---|---|
| Fine contrast by band | RMS of luminance; a ratio over the mean | Band-pass of the rock's pixels at 0.09 to 0.19, 0.19 to 0.38 and 0.38 to 0.75 m |
| Edge density | share of pixels | Luminance change over 0.05 within 0.001 of the front's height |
| Direction | ratio | Gradient energy across over down in a band; on a mesh the squared median slopes |
| Crispness | ratio | Share of depth-map cells that turn over 30 degrees within 0.25 m, over the share within 1 m |
| Relief by band | m | Median offset from the depth map smoothed at 0.25, 1 and 4 m |
| Sampling | m, 1/m2 | Mean edge length; triangles a square metre |
| Shading | share, degrees | Edges over 30 degrees with split normals; the corner normal's offset from its face |
| Map | px/m, m, degrees, ratio | Texel density, repeat, normal map tilt, tilt across over up and down, diffuse contrast by band |
| Colour | Lab units, count | Chroma; hue clusters by k-means in a and b over pixels with a chroma over 4 (a cluster needs a share over 5 percent and 6 units of distance) |
| Tone | 0 to 1, ratio | Luminance at the mean, the 5th and the 95th percentile; its spread; saturation |
| Fine over coarse | ratio | Contrast in the bands 0.001 to 0.004 over 0.008 to 0.032 of the front's height |
| Light by form | share, skew | Pixels over +2 and under -2 standard deviations of the fine residual; its skew |
| Overhang | share | Area that faces down (normal Z under -0.3) among the faces seen from the field |
| Silhouette | ratio | Outline length over its length smoothed at 0.005 and 0.02 of the front's height. Not comparable as measured here: the two masks differ in kind |
