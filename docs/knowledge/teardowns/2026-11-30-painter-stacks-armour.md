# Teardown: the Painter layer stacks of the artists' armour projects (2026-11-30)

The Substance Painter projects that artists made by hand for this mod, measured in two passes. The first pass read
three projects layer by layer against two projects that our own build scripts made. The second pass ran the same
measures over all 103 projects, tested each measure against the three makers whose work the maintainer called very
good, and took the methods from those three only. The techniques are entries of the
[knowledge store](../../features/knowledge-library.md), and every entry of this record rests on the second pass. The
first record of this kind, for meshes, is
[2026-11-26-horse-armour-neck-and-head.md](2026-11-26-horse-armour-neck-and-head.md).

| | |
|---|---|
| **Part** | The texture work of armour: metal, gold, leather and cloth in one layer stack, and the UV layout under it |
| **Trigger** | A reference from an outside source: the maintainer's library of artists' Painter projects (104 projects without autosave copies in `E:\LOTRAOMAssets`, counted 2026-11-30). His word at about 10:48: "You should do a deep analysis on the layers and material and UV to see how and why they did what they did. A lot to learn there" |
| **References** | A dwarven chest, `dwarf_dain2_chest_a_01.spp` (396 MB, sha256 `45cd1d1c`). A set of eight swan helmets, `swan helmets.spp` (515 MB, `16a07de7`). A king's horse armour, `Theoden_hrs.spp` (279 MB, `5018ae36`), with two texture sets: body and head. All under `E:\LOTRAOMAssets`, opened read-only in Painter 12.2.0, never saved. They are used as a measure: nothing of them is copied into the repository or an asset |
| **Ours** | Before: the gold wheel pilot, `ppilot_wheelgold_redo.spp` (36 MB, `7b97fb48`, 2026-11-24). Now: the base of chariot F, `rhun2_f_painter_base.spp` (80 MB, `3e902a4a`, 2026-11-25). Both were made by build scripts of the chariot job, outside the repository |
| **Second pass** | All 103 projects (104 less one duplicate), 155 texture sets, read on 2026-11-30 with no failure. The three makers the maintainer named are called A (32 projects, the dwarven sets), B (5 projects, the woodland elven armour; three are near copies of one infantry set) and C (1 project) in this record. Five small stone kit projects in a woodland folder are a fourth maker's, by the maintainer's word of the same day, and stand with the other groups. One of maker B's armour projects is his by its source path only. Of the first pass's three references only the dwarven chest is by one of them (maker A) |
| **Files** | `E:\TAOM_Library_Vault\teardowns\painter_stack\`: the scripts, one stack dump per project (`ref_*.json`, `ours_*.json`), the exports (`export\<project>\`), and the reports `stack_report.txt`, `stack_measures.json`, `map_measures.json`, `uv_measures.json`. Second pass, in `full\`: one folder per project (`stack.json`, `mesh.fbx`, the maps), `full_table.json`, `makers.json`, `by_maker.json`, `top_group_report.txt`, `top_group_methods.json`, `top_group_checks.json`, and the page `full_report.html` |

The maintainer owns the reference projects (his word of 2026-11-30: "All of these I paid for and are mine"). The folder
names of their makers are left out of this record.

## How the numbers were taken

Every number comes from one of five scripts, run the same way on all five projects. Each script writes its arguments
into its output.

| Script | Runs in | Gives | Limits |
|---|---|---|---|
| `dump_painter_stack.py` | Painter, on the open project | Every layer, its channels with blend mode and opacity, its sources, its projection, and each effect of its mask and content stack with the effect's parameters | Paint strokes are not read: a mask that is only painted shows as a mask with no effect. A fill in material mode gives its material and no source per channel |
| `analyse_stack.py` | Python | The counts of the stack table, and an outline with one line per layer (`stack_report.txt`) | Hidden layers are counted unless the row says "visible". A filter in a mask at its default blend (Replace) is not counted as a blend |
| `export_for_analysis.py` | Painter | The mesh as FBX and six maps per texture set at 2048 px, 8 bit: base colour, roughness, metallic, height, normal (DirectX), mixed AO | The export writes no alpha, so the used area comes from the mesh. Height in 8 bit: a relief under 1 of 255 is lost |
| `analyse_uv.py` | Blender, headless | Per material of the mesh (one material is one texture set): triangles, UV islands, the share of the 0 to 1 square that is covered, the share covered twice, texels per metre per face, and a mask per material | The scale of an exported mesh is not checked against a known length, so texels per metre compare within one mesh only. An island is a set of faces joined in UV, so each separate 3D part is at least one island. The mask covers the 0 to 1 square only; 10% of the chest's UV area lies outside it |
| `analyse_maps.py` | Python | Per texture set, inside its mask, split at metallic 0.5: luminance and saturation of the base colour (sRGB values), roughness, height, the tilt of the normal, AO | See below |

A band of roughness or luminance is its standard deviation in one size range at 2048 px: micro is finer than 2 px,
meso lies between 2 and 16 px, macro is coarser than 32 px. The blur behind a band reads only the pixels of the
selection (the metal, or the parts that are not metal), so a border to another material adds nothing. The bands depend
on the export size.

The fine tilt of the normal includes the baked normal of the mesh, so it is not a measure of the painted relief alone.

Three corrections were made after the second reader's check, and the numbers below are from the corrected run:

1. The first run of `analyse_maps.py` took the used area from the alpha of the export and counted the whole square.
2. The second run blurred over all materials at once, so material borders raised the references' bands, and it used
   one mask for both texture sets of the horse armour.
3. `analyse_uv.py` rasterised both texture sets of the horse armour into one square and reported 46% of it as covered
   twice. Per texture set the share is 0.

The horse armour's mesh names its materials `02 - Default` and `03 - Default`. They are the body set and the head set:
each set's stack uses the baked map of that name (`export\ref_theoden_horse\MASK_MAPPING.txt`).

The second pass has its own scripts in `full\`. `painter_job.py` and `run_full.py` open each project in Painter, dump
its stack and export its mesh and maps. `analyse_full.py` makes one row per texture set (`full_table.json`). Where a
project has several texture sets, the UV mask of a set is the only mask (80 sets), the mask whose material name
matches (37), or the mask with the most map detail inside it (38, of which 3 are weak choices). `find_makers.py`
reads the source path of each project's mesh, and `makers.json` sorts the projects into nine maker groups; the
maintainer gave the makers of two folders. `by_maker.py` prints the median of each measure per maker group.
`top_group_methods.py` reads the stacks of makers A, B and C: the chain of each mask from bottom to top, the
generators, the blends, and the channels, blend and opacity of each layer by role. `top_group_checks.py` counts the
projects that use each method. A layer's role (edge, dirt, relief, gloss and so on) and its material class come from
the names of the layer and its parent groups, so a layer with no clear name has no role: 182 of maker A's 865 metal
fills.

Our chariot base is wood and has no metal, so it stands beside the references' leather and cloth, not their steel.

## The second pass: which measures mark the best work

Median per texture set. The table has rows for 102 of the 103 projects. "Others" is the range of the medians of the
seven other maker groups (64 projects, 108 sets). The stack measures are per project and stand on each of its sets, so
a project with many sets weighs more. A roughness or luminance row is of the metal where a set is half metal or
more, and of the rest of the set where it is not: maker A's median set is 63% metal, maker B's 10%, maker C's 12%.

| Measure | Maker A | Maker B | Maker C | Others | Marks the three? |
|---|---|---|---|---|---|
| Texture sets, projects | 32, 32 | 13, 5 | 2, 1 | 108, 64 | |
| Masks that join a generator with a texture | 14.5 | 10 | 8 | 0 to 3 | Yes |
| Mask generators | 41 | 33 | 13 | 0 to 20 | Partly |
| Visible fill layers | 44.5 | 62 | 48 | 3 to 47 | Partly |
| Of the generators, the mask editor | 16 | 16 | 6 | 0 to 11 | Partly |
| Fills with a projection other than UV | 2 | 5 | 21 | 0 to 29 | No |
| Roughness, standard deviation | 0.091 | 0.099 | 0.131 | 0.000 to 0.107 | No |
| Roughness bands: micro, meso, macro | 0.039, 0.041, 0.047 | 0.058, 0.036, 0.053 | 0.034, 0.026, 0.115 | 0.000 to 0.098 | No |
| Base colour luminance, standard deviation | 0.082 | 0.094 | 0.098 | 0.024 to 0.117 | No |
| Height: share of the area that is not flat | 0.333 | 0.111 | 0.411 | 0.000 to 0.676 | No |
| Metallic between 0.1 and 0.9, share of the area | 0.451 | 0.654 | 0.000 | 0.000 to 0.504 | No |
| UV islands per 1,000 triangles | 26.9 | 2.5 | 15.4 | 1.15 to 35.7 | No |

The measures of the result (roughness bands, colour spread, height, island count) do not tell the three makers from
the rest. What tells them apart is how the masks are built. So the entries give methods and no number of the result
is a target. Our gold wheel's roughness bands (0.009 to 0.014) are a third or less of maker A's (0.039 to 0.047),
which is a fact with no limit drawn from it. The first version of this record took targets from the weakest of three
references, of which two are not by the three makers. Those targets are withdrawn.

## The second pass: the methods of makers A, B and C

Counts are over visible fill layers: 1,525 for maker A, 503 for maker B, 101 for maker C.

**Used by maker A and by maker B's armour projects; maker C is one project**

- **One group per material type, masked from an id map.** A top-level group masked by a colour selection is on 27 of
  maker A's 32 projects and 5 of maker B's 5. Maker A's group masks: 66 are a colour selection, then a blur, then
  levels; 26 are a colour selection alone. Maker A's mask chains repeat from project to project (one chain of eight
  effects occurs 42 times), which fits a material that he uses again; no script compared the groups. Maker C has no
  group masked by a colour selection: 17 of his 20 group masks have no effect that the dump can read.
- **The mask editor is the main generator**: 508 of maker A's generators, 136 of maker B's, 6 of maker C's 13. The
  median weight of its curvature input is 0.76, 0.76 and 0.75, over the instances that carry the parameter (414, 104
  and 6). The other generators: metal edge wear (157, 54, 3), dripping rust (118, 1, 0), mask builder (94, 18, 0),
  dirt (92, 35, 2) and curvature (84, 50, 1).
- **A texture over the generator.** Blend of a texture over a generator: Multiply 226 and Linear Dodge 203 for maker
  A, Linear Dodge 63 and Multiply 56 for maker B, Subtract 9 of 11 for maker C. Multiply and Subtract cut the mask;
  Linear Dodge adds to it.
- **Levels after a texture or a filter** (maker A 189 and 149 times, maker B 76 and 60, maker C 21 and 1).
- **Blur and warp as mask filters** (maker A 209 and 178, maker B 108 and 83; maker C warp 6, blur 2).
- **Anchor points.** Set in masks 143, 82 and 4 times; read as a mask source 118, 127 and 16 times; on 30 of 32, 5 of
  5 and 1 of 1 projects.
- **Filter layers inside a material group**: a visible paint layer with a filter of any kind is on 22 of 32, 5 of 5
  and 1 of 1 projects; the filters are most often HSL Perceptive, Contrast Luminosity and Sharpen. Most are in the
  middle of a group (60 of 91, 87 of 110, 11 of 13), not on top.

A mask of one effect stays the most common form: one generator for maker A (21% of his masks), one texture for maker
B (18%). On maker A's metal the long masks are on the grunge and gloss layers.

Three of maker B's five projects are near copies of one set (133, 133 and 132 visible fills), so his counts come
from about three designs.

**Layer roles on maker A's metal** (865 fills; role from the layer name)

| Role | Layers | Most used channels | Colour blend | Colour opacity, median | Mask effects, median |
|---|---|---|---|---|---|
| Edge | 167 | Colour 46; colour and roughness 30; colour, height, metal, roughness 30 | Normal 74, Overlay 29, Soft Light 17 | 0.2 | 1 |
| Dirt | 110 | Colour, metal, roughness 45 | Normal 73, Multiply 22 | 0.5 | 1 |
| Relief | 101 | Height and roughness 73; height 17 | (few layers have colour) | 0.7 | 1 |
| Grunge | 83 | Colour, height, metal, roughness 31; colour and roughness 29 | Normal 83 | 1.0 | 8 |
| Gloss | 17 | Roughness alone 14 | (3 layers have colour) | 0.1 | 6 |
| Variation | 22 | Roughness alone 14 | (8 layers have colour) | 0.4 | 1 |

The opacity is that of the colour channel, so it says nothing for a layer that writes no colour. Maker B's metal (89
fills): edge layers at 0.32 with Linear Dodge 9 and Normal 6, dirt at 0.74, relief as height and roughness 5 and
height alone 4 of 10, grunge with a mask median of 2. Maker C's one project differs: 6 edge layers at 1.0 with a mask
median of 3.5, and 3 dirt layers at 0.2. Relief with no colour holds on metal only: maker A's metal scratch layers
write all channels on 30 of 39, and his cloth relief writes colour and height on 15 of 19.

**Leather.** Maker A (390 fills): variation by Colour Burn 41, Normal 19, Overlay 17 at 0.6; edges by Soft Light 25,
Divide 17, Overlay 14 at 0.51; relief as height alone on 38 of 70. Maker B (203 fills): edges by Overlay 15, Screen
13, Soft Light 6 at 0.5; variation at 0.55.

**One maker's habit**

- Maker A: a steel base with roughness 0.1 and metalness 0.85 (17 base layers). Makers B and C use metalness 1.0 with
  roughness 0.3 and 0.45. Maker A tiles in UV (0 to 7 triplanar fills per project) on meshes with many islands.
- Maker B: masks that are paint alone (11), the UV border distance generator (14 masks on 4 projects: 12 on cloth
  layers named for the hem, 2 on a leather pattern),
  named pattern anchors (a sleek pattern 42 uses, a crease mask 12, a veins pattern 12), the highpass filter (43).
- Maker C: wood grain and peeled paint textures as masks, decals, and the AO and opacity channels.

**Limits.** Paint strokes are not read. No lit render was judged, so nothing here says how a method looks. Maker A's
counts repeat one design many times, and maker B's come from about three designs. Maker C is one project. The 64
projects of the other makers were not read for methods, so a method above can be common to all makers and still be
listed. One project of another group may be maker B's and is not counted as his; it holds the top of the "others"
range for visible fills (47).

## The first pass: what was measured on five projects

### The layer stack

| Property | Dwarven chest | Swan helmets | Horse armour | Ours, chariot F base | Ours, gold wheel |
|---|---|---|---|---|---|
| Fill layers, and the visible ones | 57, 53 | 34, 28 | 56, 56 | 8, 8 | 5, 5 |
| Groups at the top level, and all folders | 3, 13 | 2, 9 | 12, 15 | 0, 0 | 0, 0 |
| Mask generators, distinct | 42, 9 | 13, 7 | 30, 8 | 3, 3 | 2, 2 |
| Of them the mask editor | 20 | 5 | 15 | 0 | 0 |
| Texture fills inside masks, distinct | 120, 53 | 18, 11 | 17, 11 | 4, 3 | 1, 1 |
| Fill layers with a mask, and those whose mask is one effect | 50, 11 | 25, 14 | 36, 19 | 7, 7 | 3, 3 |
| Masks with a generator and a texture, and with levels too | 16, 9 | 2, 0 | 5, 0 | 0, 0 | 0, 0 |
| Mask effects with a blend other than Normal | 103 | 8 | 12 | 0 | 0 |
| Masks by colour selection on an id map | 7 | 6 | 0 | 0 | 0 |
| Anchor points, and uses of them | 9, 13 | 0 | 0 | 0 | 0 |
| Fills that write height or normal | 53% | 53% | 66% | 50% | 0% |
| Fills that write roughness alone | 2 | 4 | 3 | 0 | 1 |
| Fills with a triplanar projection | 2 | 9 | 11 | 0 | 0 |
| Channel blend modes in use | 10 | 8 | 13 | 2 | 2 |
| Fills with every channel at opacity 0 | 0 | 0 | 0 | 1 | 1 |

Two things inflate the chest's counts: two of its mask textures repeat 27 times, and 4 of its fills are hidden. The
helmets hold a hidden copy of the steel group with 6 fills; its visible twin is the triplanar one.

What the outlines in `stack_report.txt` show:

- **Materials are separated by groups.** The chest has three top groups (metal, cloth, leather) and the helmets two;
  each is masked by a colour selection on an id map, softened on the chest by a blur and a levels step. The horse
  armour has twelve top groups, one per material patch. Eight of them have a mask with no effect that the dump can read, and four
  have no mask. On the horse armour's head set, four dirt, shadow and stain fills lie outside the groups.
- **The order inside a group differs between the three.** The chest goes from base values through tone variants, a
  large grunge at an opacity near 0.1, relief, edges, colour variation and dirt, to marks that change roughness alone.
  The helmets put colour variation below relief and edges. The horse armour's bronze groups end with the edge layer on
  top. What all three share: a base at the bottom, and above it layers that each change one or two channels.
- **Mask forms differ.** On the chest, 16 of 50 masks join a generator with a texture and 9 of them add levels; its
  masks hold 4.39 effects on average. On the helmets and the horse armour most masks are one effect (14 of 25 and 19 of
  36), and that effect is most often the mask editor. The mask editor is one generator that mixes curvature, AO,
  position and two grunge textures by its parameters; the four instances whose parameters were read have curvature,
  AO and texture parameters set. Ours use `mg_metal_edge_wear`, `mg_dirt`, `mg_ambient_occlusion` and `mg_world_space_normals`, one
  each, near their defaults.
- **Fine relief.** Fills that write height use the LinearDodge blend (an addition) on 30 of 30 on the chest, 17 of 18
  on the helmets and 32 of 37 on the horse armour (the second reader's count from the dumps). The horse armour writes most of its relief through the normal
  channel of materials (the NormalMapDetail blend, 23 uses) and little through height.
- **Triplanar.** The helmets' nine triplanar fills are the visible steel group; the horse armour's eleven are its
  material and grunge fills. Their scales run from 2 to 7, with one at 0.14 and one at 32. Several are plain colour
  fills, where the projection changes nothing.
- **Baked maps as layers.** The horse armour multiplies the baked AO map over its leather at 0.32 and uses the baked
  curvature map in two masks. The other two do not.
- **Colour variation.** The chest has three faint colour layers over its steel (0.05, 0.1 and 0.2). The helmets have
  one (Multiply at 0.23) and the horse armour uses blends such as Value and HardLight at 0.21 to 0.54, and one HardLight at 1.0.

### The values of the result

Metal only (metallic above 0.5), inside the mask of the texture set, at 2048 px. The gold wheel is all metal; chariot F
has none.

| Property | Dwarven chest | Swan helmets | Horse armour, body | Horse armour, head | Ours, gold wheel |
|---|---|---|---|---|---|
| Roughness, mean | 0.339 | 0.238 | 0.326 | 0.433 | 0.257 |
| Roughness, standard deviation | 0.089 | 0.092 | 0.067 | 0.072 | 0.022 |
| Roughness bands: micro, meso, macro | 0.053, 0.036, 0.046 | 0.052, 0.030, 0.059 | 0.027, 0.034, 0.033 | 0.026, 0.030, 0.052 | 0.009, 0.010, 0.014 |
| Base colour luminance, standard deviation | 0.064 | 0.089 | 0.143 | 0.172 | 0.035 |
| Base colour luminance, 5th to 95th percentile | 0.252 to 0.439 | 0.431 to 0.616 | 0.095 to 0.540 | 0.033 to 0.612 | 0.515 to 0.515 |

The whole texture set, inside its mask:

| Property | Dwarven chest | Swan helmets | Horse armour, body | Horse armour, head | Ours, chariot F base | Ours, gold wheel |
|---|---|---|---|---|---|---|
| Height: share of the area that is not flat | 0.489 | 0.470 | 0.012 | 0.224 | 0.000 | 0.000 |
| Normal: fine tilt, standard deviation in degrees | 10.8 | 5.2 | 7.4 | 7.0 | 3.7 | 4.3 |
| Metallic between 0.1 and 0.9, share of the area | 0.523 | 0.016 | 0.443 | 0.441 | 0.000 | 0.000 |
| Roughness of the parts that are not metal, standard deviation | 0.188 | 0.150 | 0.174 | 0.209 | 0.058 | none |

Our gold has some colour spread (a deviation of 0.035), but more than nine tenths of its area is one value, which is
why its 5th and 95th percentiles are equal. Its mean roughness, 0.257, lies inside the references' range, and its base
colour (0.62, 0.5, 0.33) is close to the helmets' gold base (0.6, 0.494, 0.376). The horse armour's gold base is much
brighter, (1.0, 0.886, 0.608).

### The UV layout

Per texture set. The gold wheel mesh is a part of a larger atlas, so its covered share is not comparable.

| Property | Dwarven chest | Swan helmets | Horse armour, body | Horse armour, head | Ours, chariot F base | Ours, gold wheel |
|---|---|---|---|---|---|---|
| Triangles | 6,052 | 13,300 | 1,214 | 10,724 | 11,943 | 4,312 |
| UV islands | 86 | 35 | 2 | 103 | 527 | 452 |
| Islands per 1,000 triangles | 14.2 | 2.6 | 1.6 | 9.6 | 44.1 | 104.8 |
| Islands smaller than 0.1% of the UV area | 45 | 2 | 0 | 62 | 305 | 348 |
| The five largest islands, share of the UV area | 0.607 | 0.378 | 1.000 | 0.800 | 0.211 | 0.169 |
| Share of the square that is covered | 0.773 | 0.693 | 0.736 | 0.483 | 0.627 | 0.162 |
| Covered area that is covered twice | 0.000 | 0.039 | 0.000 | 0.000 | 0.000 | 0.024 |
| Texels per metre, 90th over 10th percentile | 8.34 | 5.15 | 1.15 | 1.97 | 1.10 | 1.09 |

How our two meshes were unwrapped is not recorded in the files that were measured.

## The trial: maker A's steel built again from the stock shelf

The maintainer's word (2026-11-30): build one material by maker A's recipe and show it beside his. Test piece: a copy
of the chest project. A script built a new group inside his steel group, so his id mask applied, and his own layers
were hidden beside it. Files: `E:\TAOM_Library_Vault\trials\keyforce_recipe\` (`STATE.md`, the scripts, the
pictures `pair_r1.png` to `pair_r6.png`, the per-layer exports).

| Round | How it was built | Result |
|---|---|---|
| 1 | Written by the session from the role table of the second pass: a base at roughness 0.28 and 12 faint layers | Chrome white with speckles |
| 2 | His layer data from the stack dump, stock resources, masks only | His grey value and hammered relief; strong blotches |
| 3 | With the content effects of his layers (levels, warp, gradient) | A sandy, blotchy coat |
| 5 | With the image inputs of his generators, his anchors, and one calibration | His value, relief and dark cavities; a little warmer |
| 6 | The same from a recipe file alone, with `tools/painter/painter_recipe.py` | The picture of round 5 (mean difference 0.0 of 255) |

18 of the 27 fill layers of his steel group were built. Not built: 3 base colours with a colour selection mask (the copper, dark and
bright plates), 2 layers with his own pattern textures, 1 painted mask, 1 layer that reads an anchor of another
layer, 1 with a generator the stock shelf lacks, and 1 hidden layer. The HSL paint layer of the group is not a
fill and is not built. One built layer (rust dirt) lacks a fill effect on its content. So the rebuilt steel is one
steel on every metal part.

The effect of each layer alone, his against the build, over the metal area (`layer_diff_report.py`): 8 of the 17
layers over the base have a correlation of 0.87 to 1.00. The grunge layer has 0.024 mean roughness change against his
0.031 and +0.021 colour change against his +0.003. "Grim & Dust" has +0.042 roughness against +0.024. The roughness
variation layer has his strength (+0.005) with another pattern (correlation 0.03).

What the trial found, each now an entry:

1. His steel is a glossy base (roughness 0.1 and 0.01) under matte coats (roughness 0.65 to 1.0) with narrow masks.
   The role table of the second pass did not show this, because it gave channels and opacity and no values.
2. The colour of a coat is a noise mapped by a gradient filter on the layer content; a warp bends it, and a levels
   effect (gamma 10) acts on the coat's height. The second pass counted mask effects only.
3. A generator's curvature input can read an anchor point on a texture. The dark spot layer changed 78% of the
   metal area with the mesh curvature and 13% with the anchor (his 18%).
4. His generators take a texture on an image input. The stack dump did not hold these inputs.
5. A fill colour is sRGB.
6. The stock shelf of Painter 12.2.0 holds newer versions of his resources: other names, other parameter names, and
   for `grunge_dust_spread` another result (on the grunge layer, half his Balance gave his roughness change; on a
   second layer the same factor was too much).

The recipe then built on a project of ours (a copy of the gold wheel pilot): 18 layers, no failure
(`wheel_pair.png`). The maintainer has not judged either result yet.

Limits: one project, one material. The recipe file is a copy of maker A's layer data and stays outside the
repository. Why the grunge colour is seven times his is open.

## The three lists

A mechanism below is my reading of why the difference changes the look. No test compared one part with and without
it. "The references" are makers A, B and C.

### The references have it and ours did not (the gold wheel, 2026-11-24)

| What | Number | Mechanism (inferred) | Cost |
|---|---|---|---|
| Masks that join a generator with a texture | Median 14.5, 10 and 8 per set against 0 | An edge generator alone draws an even line; a texture breaks it and levels set its border | Two or three more effects per mask |
| Layers that write roughness alone | 14 of 17 gloss layers and 14 of 22 variation layers on maker A's metal; our wheel has 1, and bands of 0.009 to 0.014 | A highlight that moves over the metal breaks into brighter and duller patches | More layers. No geometry |
| Faint edge and tone layers over the metal base | Colour opacity median 0.2 (A) and 0.32 (B); more than nine tenths of our wheel is one value | A faint layer over a wide area shifts the tone with no visible border | More layers |
| Relief layers that write height | At least 90 of 101 relief layers on maker A's metal write height; ours 0% of the area | Fine relief catches light at a low angle | None in triangles. On gold the limit stays the entry `gold-is-a-clean-worked-metal` |

### The references have it and ours still does not (chariot F base, 2026-11-25)

| What | Number | Mechanism (inferred) | Cost |
|---|---|---|---|
| One reusable group per material type, masked from an id map | 27 of 32 and 5 of 5 projects against 0 groups | Wear tuned for one material stays on it, and a set keeps one look | A new order of the stack. An id map of the materials must exist |
| Anchor points | On 30 of 32, 5 of 5 and 1 of 1 projects against 0 | Layers that read one anchor follow one shape | Not yet tried over remote scripting |
| Filter layers inside a group | On 22 of 32, 5 of 5 and 1 of 1 projects against 0 | One layer shifts every layer under it | One layer per material |
| Stronger tone and edge layers on leather | Opacity 0.5 to 0.6 with Colour Burn, Soft Light, Overlay or Screen | Leather shows wear as a change of tone | More layers |

### Ours has it and the references do not

| What | Number | Why we keep it |
|---|---|---|
| Even texel density | Ratio 1.10 against 8.34 on the one project of maker A that was measured for it | Which faces get fewer texels there was not looked at |

## Not taken

- **A target for UV islands.** The first version asked for 15 islands or fewer per 1,000 triangles. Maker A has a
  median of 26.9, so the best work does not support it. The entry is withdrawn. Our 44.1 and 104.8 are still above
  every maker group's median, which is a fact with no target.
- **A rule for metalness.** Maker A's steel base is 0.85 and makers B and C use 1.0. The first version called values
  between 0 and 1 a look choice of one maker; two of the three have them on 45% and 65% of the area. No entry either
  way.
- **Targets for roughness spread, colour spread and height area.** They do not mark the three makers. This includes a
  floor: a first draft of the second pass set one at the lowest median of any maker group, which is the weakest group.
- **The count of layers as a target.** A count is a result of the method, and a stack can be long and bad.
- **One fixed order of layers.** Not measured in the second pass; the first pass found none.
- **Uneven texel density, and baked AO as a colour layer.** Not looked at in the second pass.

## What acts in our code today

- `tools/painter/painter_stacks.py` is the shared stack builder in the repository, first used on a fortress map icon.
  It sets a triplanar projection on its patterns. Each of its masks is one effect: one of four generators
  (`mg_ambient_occlusion`, `mg_dirt`, `mg_metal_edge_wear`, `mg_world_space_normals`) or one triplanar texture. The
  maintainer approved the fortress look as stone colour alone at 1K, so its short stack is right for that use.
- The armour and chariot stacks are built by scripts of the chariot job, outside the repository. They are instances.
- `tools/painter/painter_recipe.py` exports a group of an open project to a recipe file and builds a recipe from the
  stock shelf: masks of any length, content effects, anchors and generator inputs ([painter-recipe.md](../../features/painter-recipe.md)).
  No recipe of our own exists yet.
- No gate or report reads the mask forms, the roughness bands or the colour spread of a painted asset.
- One entry limits these techniques: `gold-is-a-clean-worked-metal`. See the next section.

## The maintainer's verdicts

- 2026-11-24, of our gold: "the gold texturing is very rough and looks bad" (from the entry
  `gold-is-a-clean-worked-metal`, which reads it as a coarse, lumpy normal map).
- 2026-11-30, about 10:48, of the reference projects: "You should do a deep analysis on the layers and material and UV
  to see how and why they did what they did. A lot to learn there".
- 2026-11-30, after the first ranking: "We want to rank them and learn from the best of them. Not all will make the
  cut, we want the best workflow/processes/concepts/idea/etc. Not load ourselves up with sub standard stuff." In the
  same message he named three makers as "very good"; they are makers A, B and C here. He then said that both maker
  A's metal and maker B's cloth and elven work are to be studied.

The verdict of 2026-11-24 stands against a careless use of this teardown: more variation on gold can read as rough
again. He has not judged the three makers against each other, and he has not seen a part built with these techniques.
The first ranking by the session put a project of another maker first; he did not accept it.

## The properties this teardown measured

| Property | Unit | Script |
|---|---|---|
| Fill layers, groups, mask effects, generators, blends, projections | count | `analyse_stack.py` |
| Roughness and luminance: mean, deviation, percentiles, three bands | 0 to 1 at 2048 px | `analyse_maps.py` |
| Height not flat | share of the masked area more than 2 of 255 from the median | `analyse_maps.py` |
| Fine tilt of the normal | degrees, deviation of tilt minus its 2 px blur | `analyse_maps.py` |
| Islands, island sizes, covered share, share covered twice, texel density ratio | count, share, ratio | `analyse_uv.py` |
| Median of each measure per maker group | as the measure | `full/by_maker.py` |
| Mask chains, generators, blends, and layer channels, blend, opacity and mask length by role | count, 0 to 1 | `full/top_group_methods.py` |
| Projects that use a method, position of filter layers, uses of the UV border generator | count | `full/top_group_checks.py` |
