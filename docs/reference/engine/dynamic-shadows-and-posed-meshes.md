# Dynamic shadows and posed meshes

Sibling reference, not a numbered phase. What the option "dynamic shadows" does, how the engine poses and draws the mesh of a soldier for
several views, and which data those views share. Written for [#1707](https://github.com/haterade22/TAOM/issues/1707), armour that warps
while dynamic shadows are on.

Read on 2026-12-03 in the installed client v1.5.7 (`TaleWorlds.Native.dll`, 14,219,104 bytes) with `python tools/native_decompile.py`, and in
`Shaders/Sources` of the same install. Addresses are RVAs. Nothing here was measured in a running game. Two readers worked one after the
other, and the second one had the task to break the first one's result. What only one of them read is marked **[one reader]**.

## What the option does

`Shadow Type` (`NativeOptionsType.ShadowmapType`) is 0 None, 1 Static Only, 2 Static and Dynamic. The presets 0 and 1 of the game use 1, the
higher ones 2 (`0x109620`).

- Readers of the option that test "above 0" give the static shadows (`0x1A42A0`, `0x1C4840`).
- The branch for 2 is in `0x324B80`: it makes a `dynamic_shadow_rc` view for each shadow cascade.
- Cascades 0 and 1 draw the real meshes of a soldier. Cascades 2 and 3 draw the stand-in `human_shadow_mesh` or `horse_shadow_mesh`, 1.3 times
  wider in both horizontal axes (`0x59F340`, `0x64A3C0`, constant `0xB2FE00`). **[one reader]**
- A soldier outside the picture is kept in a shadow view when he is near the picture or his shadow can reach it (`0x59A7B0`).

So at 2 the engine poses more soldiers, and each of them takes bone entries, a skinning job and a range of posed vertices. #1103 holds what is
known about the cost.

**A change of the option is live, read in code.** `IConfig.SetRGLConfig` case 0x21 (`ShadowmapType`) writes the config field `shadowmap_type` at
`+0xCB0` (`0x113260`). `rglScene::start_early_render_jobs` (`0x1A42A0`) tests that field and calls `0x327530` only when it is above 0. The first
statement there calls `0x327490`, which compares the stored type with `+0xCB0` and takes the new value, limited to 0 to 2. `0x324B80`, called next,
makes the `dynamic_shadow_rc` views (`0x326840`) only behind `1 < type`. So no restart is needed by code. Nobody has watched the change in a running
battle yet.

## How one mesh is drawn

1. `gpuskinning.rs` poses each skinned mesh once per frame into `global_skinned_position_buffer`. Cloth garments near the camera come from
   `gpucloth_solver.rs`.
2. Every view reads that one posed copy (`shared_vertex_functions.rsh`, `default.rsh`, `pointlight_shadow.rsh`). No shadow shader can change it.
3. One set of bones per skeleton per frame (the guard `+0x4C == frame`, `0x34251F`) and one LOD per soldier serve all views.

**Each mesh has a visibility mask, tested before all of this.** `IMesh.SetVisibilityMask` (`0x4BA180`) writes it at `mesh+0x270`. `0x61840`, which
takes one mesh into one view, returns when `view flags & mask` is 0, before it registers the mesh for skinning (`0x61E60`) and before it makes the
render item (`0x26F430`). The bits are `VisibilityMaskFlags`: `Final` 1, `ShadowDynamic` 0x20; a `dynamic_shadow_rc` view has the flags 0x20
(`0x326840`). A mesh without bit 0x20 therefore costs a dynamic shadow view nothing after the test. A copy of a mesh keeps the mask (`0x603C0`).
UNVERIFIED: the effect in the game, and whether a mask survives the clearing of resources when a mission loads.

The order in a frame is fixed on one immediate Direct3D 11 context (`0xB4CD0`): for all views the cloth solver (`0xE1D30`) and the skinning
(`0xD7820`), then the upload of the mesh records (`0xB39B0`), then the geometry pass of all views, then a last loop over the views (`0xBBE00`).
The cascades come before the main view.

## Shared data and its limits

| Data | Size | Past its end |
|---|---|---|
| `skinned_pos_buffer`, posed vertices | made new with the count of the frame (`0x1C37A0`, `0x1C3C99`); the previous frame's buffer stays valid | grows |
| `global_cloth_positions` (`0xE4DC0`) | grows and copies the old content | grows |
| pool 2, bones | 262,144 | no check; TAOM's [skeleton buffer guard](../../features/skeleton-buffer-guard.md) |
| pool 1, bone map of head armour | 65,536, 28 for each helmet that is fitted to the head (`IMetaMesh.UseHeadBoneFaceGenScaling`, `0x4BC680`) | no check; the same guard. It can damage helmets only **[one reader]** |
| skinning jobs `+0xD6B8` | 131,072 | no check |
| mesh records `meshf0`, `meshf1` | 262,144 each, one for each render item and view (`0xDA1B3`, `0xDA0C0`) | no check: it ends in threads that wait, a freeze and not a warp **[one reader]** |
| render items `+0x46A0` | 1,048,576 | no check |

An estimate for 2,000 soldiers at Shadow Type 2: mesh records 29 to 38 %, bones 23 to 26 % (from logs), pool 1 about 79 % at 1,852 helmets (from logs).

**A mesh is registered once per frame** by a plain compare and store (`0x61F26`, `0x61F32`), and its new offset is written after the stamp
(`0x6389F`). A second thread in that gap would read the offset of the last frame. No path of a soldier reaches it: all views of one soldier are
one task (`0x64A680`), and the local-light path runs after the wait. Scene entities (`0x29DB40`) were not traced. **[one reader]**

## An engine fault: old motion vectors at Shadow Type 2

Both readers confirm it in the code.

- Every view stamps `mesh+0x1D0` with the frame (`0x61DE4`). Only a view with flag 0x20 (the scene view and the environment reflections;
  flag test at `0x61DEA`) writes the previous-frame matrix at `mesh+0x160` (stores from `0x61DEF`).
- The test at `0x61D69` takes "stamped in this frame or the last one" as "the previous matrix is valid".
- At Shadow Type 2 a soldier outside the picture keeps a fresh stamp and an old matrix. When he comes back, `motion_vector.rsh` uses that matrix
  for **one** frame. At Shadow Type 1 the stamp is old, and the matrix is reset correctly, unless a shadow-casting local light draws him
  (not traced).
- A mesh that a shadow view draws first (a new LOD) starts with an identity matrix, which gives a larger error.

Motion vectors are written when motion blur, TSAO, screen-space reflections, a temporal anti-aliasing or DLSS is on, which is the default of the
higher presets. The game's readers limit a wrong vector: Temporal SMAA gives the history no weight above 0.56 % of the screen, motion blur stops
at 20 pixels, the shadow filter clamps to the neighbours. How DLSS reacts is unknown. So the visible effect is one bad frame at the edge of the
picture, and it can hardly be a lasting warp.

Two ways to remove it. The second is built as an option, default off, restart needed: [motion-matrix-fix](../../features/motion-matrix-fix.md) (#1707).

- `GameEntity.SetPreviousFrameInvalid()` (managed), which the engine itself calls for an agent at `0x60D7BE`. It may not work at Shadow Type 2:
  `0x61DDD` clears the bit in every view (for agents the main view is registered first).
- Rewrite two blocks in one 139-byte write starting at `0x61D64` (39 changed bytes, 100 unchanged bytes between them): the 28-byte "new" test at
  `0x61D64` (`8B C6 2B 83 D0 01 00 00 83 F8 01 0F 97 C0 0A C1 41 F6 C6 20 75 06 33 C0 0F 1F 40 00`) and the 11-byte stamp block at `0x61DE4`
  (`45 84 F6 74 24 89 B3 D0 01 00 00`). Only a view with flag 0x20 then stamps and uses the engine's "new" test; every other view neither stamps
  nor marks the mesh as new, adding no extra buffer bindings or instancing splits. The mark selects the previous
  offset (`0x31FC45`), the buffer bound to t72 (`0xD4546`) and whether two items merge (`0xD7516`). The processor never reads through the
  offset, and only shaders with `SYSTEM_WRITE_MOTION_VECTORS` use it: shadow views mask that flag out (`0x3268FB`, `0x324B1C`), the G-buffer
  pass needs flag 0x20 (`0xD4C12`), and the forward pass removes it (`0x26B935`). A mesh marked "not new" without a previous-frame slot
  already occurs on the second view of a mesh's first frame.

## What this means for a fault report

- "Only with dynamic shadows" rules out saves, data, meshes and shader caches.
- A paused battle separates the rest. A bent outline is geometry, so the driver or a shared buffer. A right outline with wrong dark shapes is the
  shadow that falls on the garment. A garment that is normal again was a motion vector.
- Frame generation in the graphics driver or in an outside program (AMD Fluid Motion Frames, NVIDIA Smooth Motion, Lossless Scaling) guesses the
  frames between two pictures from the pictures alone. A sharp shadow edge that moves over armour can look to it like a moving surface, so it
  bends the armour with no engine fault at all. A screenshot of the game does not show it, a photograph of the screen does.
- First test, with dynamic shadows on: driver frame generation off, anti-aliasing to a method that is not temporal (no DLSS, FSR or temporal
  SMAA), motion blur off. Fault gone: one of the picture filters. Fault still there: the geometry.
- `Shadow Type` "Static Only" is the workaround. By code it works at once, without a restart ("What the option does").
