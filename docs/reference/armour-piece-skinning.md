# Skinning an armour piece to the human skeleton

The recipe a community armour modeller's Blender add-on applies to take a modelled armour set to a working item:
Bannerlord Bridge (kvilcins/bannerlord-bridge, MIT, credited to GuglagEnabler and katdou), read in full at commit
`a0be1bf2` on 2026-12-01. Review: [adopt-bannerlord-bridge-2026-12-01.md](../reviews/adopt-bannerlord-bridge-2026-12-01.md).

Everything below is that add-on's practice, read from its code. TAOM has run none of it in Blender and has checked
none of it in game, so use it as the starting values for a trial on one piece
([blender-asset skill](../../.claude/skills/blender-asset/SKILL.md), "A new method gets a trial first"). Lines marked
**TAOM** say what this repo already has or has measured. The add-on is not installed and none of its code is here.

## Weights by slot

The base step is the one `tools/blender/reskin_to_human_skeleton.py` already does: Blender's Transfer Mesh Data from
the vanilla body on `human_skeleton` (vertex group weights, nearest face interpolated, replace), then limit, clean and
normalise. The add-on's addition is a rule set per armour slot, applied after the transfer:

| Piece | Bones removed after the transfer | Other steps |
|---|---|---|
| Helmet | every bone but `head` | bound 100 percent to `head`; no smoothing |
| Pauldron, or long shoulder plates | `head`, `spine*`, `pelvis`, the leg bones, `l/r_upperarm_twist1` | transfer limited to 0.05 m from the body; smooth twice |
| Shoulder piece with a bicep layer and a cloak | `head`, `neck`, `l/r_upperarm_twist1`; spine, clavicles, pelvis and legs stay | twist fill (below); smooth twice, legs twice more |
| Cloak | `head`, the upper-arm twist and forearm twist bones, the hands | spine, pelvis and legs stay; legs smoothed twice |
| Boots | none | legs smoothed twice |
| Body, gloves | none | one smoothing pass |

- **Twist fill.** A sleeve that wraps the upper arm gets a small procedural weight on `l/r_upperarm_twist`: each
  vertex within 0.2 m of the bone's segment gets `0.6 x (1 - distance / 0.2)`, and existing twist weights on that
  piece are capped at 0.5.
- **Which rule a piece gets.** By name first (`helm`, `glove`, `boot`, `shoulder`, `spaulder`, `pauldron`), then a
  cloak is a material named like `cloak`, `cape`, `fur`, `mantle` or `tassel`, or a `Col` colour attribute. A
  shoulder piece counts as wrapping the bicep when more than 2 percent of its vertices lie along the lower three
  quarters of the upper-arm twist bone, within 35 percent of the bone's length.
- **The symptom that says the rule is wrong:** vertices left with no weight after the removal (a plain pauldron rule
  on a mesh that includes a cloak). The fix is the cloak rule, or splitting the cloak faces into their own `_clo`
  mesh by material.
- **TAOM:** a package's edit data stores four weights and four bone indices per position: the edit data of 301
  Armory meshes parsed in that layout on 2026-12-01 (the stream trial in [rdc-format.md](rdc-format.md)). The
  add-on's cloak shoulder rule allows 14 influences as an intermediate limit. Do not copy that number; keep the four
  of `reskin_to_human_skeleton.py`.

## The `_slim` twin of body armour

The game swaps in `<mesh>_slim` by name, so the twin has no item XML (**TAOM:** the same reading as
[mesh-ref-validation.md](../features/mesh-ref-validation.md); 637 `_slim` meshes ship in the Armory per
[armoury-mesh-cleanup.md](../features/armoury-mesh-cleanup.md)). The add-on builds it from the finished body piece:

1. Duplicate the weighted body mesh as `<mesh>_slim`.
2. Bind the copy to a slim reference skeleton whose **pose** carries the slim shape, and convert to mesh so the pose
   is baked in. Rest or edit-mode scaling of that skeleton does not bake.
3. Bind the result back to `human_skeleton`.
4. Move the weights of `r_hand`, `l_hand` and the two `finger0` bones onto `r_foretwist1` and `l_foretwist1`, and
   delete the emptied groups. The add-on's reason: the hand under a slim body piece is hidden and shrunk, so the
   sleeve must not follow it.
5. Build the LODs from the finished slim mesh, never from the base mesh's LODs.
6. Check that the slim mesh is narrower than the base on at least one axis. If not, the skeleton carried no pose.

**TAOM** has no tool for this and no slim reference skeleton in the repo. The add-on ships one inside a `.blend`
that this review did not open.

## Gloves, and bracers in the glove slot

- A glove gets 25 shape keys, `Morph_01` to `Morph_25`, all at value 0: frames 2 to 26 of the hand rig's animation,
  baked while the glove is bound to the hand rig, with the weights then put back on `human_skeleton`. The Kit import
  mode for that mesh is `as_morph_anim`; every other armour mesh is `as_vertex_anim`.
- **TAOM:** [race-face-and-hand-morphs.md](race-face-and-hand-morphs.md) records 26 hand-pose channels on a race's
  hand, taken by order. Twenty-five keys plus the basis are 26 key blocks. Whether those are the same 26 is
  UNVERIFIED; count the shape keys of a shipped glove's FBX source before a first glove.
- A glove-slot mesh with under 25 percent of its total weight on hand, palm, finger and thumb bones is a bracer. It
  gets no morphs, and its item keeps `covers_hands="false"` so the bare hands still draw.
- Glove LODs are made before the morphs are baked, so no LOD carries shape keys (**TAOM:** the same rule as
  `tools/blender/add_mesh_lods.py`, measured on the Armory's race meshes).

## Alpha cutout materials

For a material with transparency (fur, feathers, a veil), the add-on writes the settings its authors use in the
Kit's material panel: alpha blend mode `factor`, alpha test reference 0.2 (shown as 20 in the Kit), two-sided, and
the shader flags `alpha_test`, `use_specular` and `disable_vertex_color_alpha` on with every other shader flag off.

## LODs

A LOD is a copy with a collapse Decimate modifier placed **before** the Armature modifier, so the copy keeps the
base weights and is decimated in rest shape. The add-on halves the ratio at each level from a base ratio (its manual
gives 0.8, 0.4, 0.2, 0.1, 0.05). **TAOM** keeps the chain measured on the Armory, 70, 30, 15, 7 and 3 percent
(`tools/blender/add_mesh_lods.py`).

## FBX export for the Kit, by mesh kind

| Setting | Mesh with morphs (gloves) | Armour without morphs |
|---|---|---|
| Apply modifiers | off | on |
| Smoothing | face | off |
| Tangent space, triangulate | on | off |
| Bake animation | off | on |
| Kit blend-shape mode offered | `as_morph_anim` | `as_vertex_anim` |

Both: bone axes primary Y and secondary X, forward -Z, up Y, no leaf bones, apply unit scale with no FBX scale
option, all transforms applied to the meshes first. **TAOM** has not compared these with
`tools/blender/export_rig_for_kit.py`.

The Kit reads its default FBX import unit from the registry value `convert_to_unit` under
`HKCU\Software\TaleWorlds\RGL\fbx_import_settings`; the add-on sets it to `4`, metres in the Kit's unit list. That
is a machine setting, so it is the maintainer's to change, never a tool's
([environment-failures.md](../../.claude/rules/environment-failures.md)).
