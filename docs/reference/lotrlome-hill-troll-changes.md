# LOTRLOME_Armory changes for the hill troll on `troll_skeleton_a` (2026-09-24)

The hill troll's data plane lives in the external `LOTRLOME_Armory` module
(`E:\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\LOTRLOME_Armory\`), which this repo does not track.
A module reinstall silently reverts every change below, and nothing in CI sees them. This ledger records each edit,
why it exists, and how to redo it. Feature doc: [troll-race.md](../features/troll-race.md) (the 2026-09-24 entries).
The model to copy was the dwarf: a humanoid race on its own skeleton, `Usage` `human`, the human's ragdoll and IK,
every skin and a standalone action set naming that skeleton.

## Assets (imported by Mike in the Modding Kit)

| Path | Note |
|---|---|
| `AssetSources/Race Test/Mordor/Trolls/hill_troll_a/hill_troll_a.fbx` | Exported by `tools/blender/export_rig_for_kit.py` from KEYForce's `troll_rig_base_01.blend` (second delivery, `E:\LOTRAOMAssets\drive-download-20260924T190230Z-1-001\`). Earlier versions beside it: `.bak-kitmaterials-20260924` (first export), `.bak-mouthsplit-20260924` (Kit material names), `.bak-gripbones-20260924` (split head) |
| `AssetSources/.../hill_troll_a/hill_troll_a.fbx`, hand morphs (2026-09-26) | `hill_troll_a_hands` LOD0 had no hand-pose channels, so the fingers never closed. The first transfer, from the Isengard uruk's `SK_Uruk_Hai_BM_A_Arms`, tore the wrist seam and wrote all 26 channels at weight 1.0 (Blender 5.2's `shape_key_add` default, exported as `DeformPercent`), so it re-imported with every pose applied; it is kept as `hill_troll_a.fbx.bak-handmorphs-torn`. **Redo, live 11:45:28:** `tools/blender/transfer_hand_morphs.py --source <AssetSources/Race Test/Gundabad/SK_GB_Pale_Uruk_Basemesh_A.fbx> --source-mesh SK_Pale_Uruk_BM_A_Hand --fbx <hill_troll_a.fbx> --target-mesh hill_troll_a_hands --smooth 6 --apply` (per-axis fit and Surface Deform, the wrist seam pinned over 3 rings and gated at 2% of the channel peak, exactly 26 channels, a palm mirror check, every channel at weight 0), named `shape_01` to `shape_26` in the reference's order: 40 seam vertices, palm mirror dot 0.993, and a reported seam max of 0.0 against the limit 0.01035 that is not evidence (the gate reads the written keys after the pin has set every seam vertex to weight 0, so it cannot fail; the `--preview` renders and Mike's look were the real check, [troll-race.md](../features/troll-race.md) "Hand pose morphs"); `audit_fbx_lods.py --diff` against the backup shows only `hill_troll_a_hands: channels 0 -> 26`, bind drift 5.2e-6 on the axes and 2.7e-5 on the offsets. Clean backup (before any hand morph) `hill_troll_a.fbx.bak-handmorphs`. Kit re-import by Mike 12:01:24: physics kept (`Usage` `human`, 28 bones, 28 bodies, 34 constraints), every mesh on `t_tr_hill_troll_{body,cloth,head,eye}_a`. Gate: `python tools/check_race_morph_channels.py` (hands 26, head, eye and mouth 101; it counts channels and never reads their weights, and the head, eye and mouth channels from the 2026-09-25 face run still carry `DeformPercent` 100, harmless while they hold no offsets); an `export_rig_for_kit.py` re-export drops the channels, so re-run this tool after one |
| `AssetSources/.../hill_troll_a/hill_troll_a.fbx`, face morphs (2026-09-25) | The head, `.eye` and `.mouth` LOD0 carried no shape keys, so the engine's static face morph read a null morph buffer and the first Custom Battle with a hill troll crashed to desktop (`TaleWorlds.Native.dll` +0x57070C, read of 0x168C). `tools/blender/add_face_morph_channels.py --head hill_troll_a_head --apply` added 101 zero-offset channels (`shape_01` to `shape_101`, the uruks' layout) to those three objects, LODs untouched, bind pose drift 6.7e-5; backup `hill_troll_a.fbx.bak-facemorphs`. Needs a Kit re-import. **An `export_rig_for_kit.py` re-export from the `.blend` drops them (and the LODs)**: re-run this tool, then `lod_fill_batch.py`, after every re-export |
| `AssetSources/.../hill_troll_a/textures/` | KEYForce's 15 textures, six resized from 2048 to 1024 (originals under `E:\taom-texture-backup-2026-09-13\`) |
| `Assets/Race Test/Mordor/Trolls/hill_troll_a/hill_troll_a_geo.tpac` | Package GUID `4F2B61AC-E823-426A-9A6D-4833FAF76957`. Items: skeleton `troll_skeleton_a` (28 bones, the human's names and order), metameshes `hill_troll_a_body` (`.0` body, `.1` cloth), `hill_troll_a_shoulder`, `hill_troll_a_head` (sub-meshes `hill_troll_a_head`, `.eye`, `.mouth`, tagged `face_base_mesh`, `face_eye_mesh`, `face_mouth_mesh`), `hill_troll_a_hands`, `hill_troll_a_legs` |
| `Assets/.../hill_troll_a/textures/t_tr_hill_troll_{body,cloth,head,eye,hammer}_a_mtl.tpac` | The materials the FBX names. The old hill troll's March materials `m_hilltroll_*_a` (in `Trolls/Hill Troll/textures/`) must never match an FBX name again: the first import bound to them silently |
| `RuntimeDataCache/4F2B61AC-E823-426A-9A6D-4833FAF76957.rdc` | Present; cooked by the Kit before the last physics write, so a Kit load and save is owed |
| `AssetSources/Race Test/Mordor/Trolls/animations/anim_hill_troll_*.fbx` (52) | The Fab cave troll clips retargeted onto `troll_skeleton_a` by `tools/blender/retarget_mannequin_to_human.py` (armature `troll_skeleton_a_notused`, frame 0 rest). The set Mike imported first (16:10) is backed up at `E:\LOTRAOMAssets\_hill_troll_a_export\anim_fbx_backup_20260924_1610\`; the installed set is the v5 re-retarget (twist bones, flat feet, leg IK on the Fab stance, root height kept; staged copy `E:\LOTRAOMAssets\troll_clips_to_import\fab_hill_troll_v5\`). Redo: the command in `tools/gen_troll_anim_clips.ps1`'s header and the feature doc's "Fab clips re-retargeted" entry |
| `AssetSources/Race Test/Mordor/Trolls/animations/anim_hill_troll_*.fbx`, the 255 human-sourced ones beside the 52 Fab (a first `animations_human` folder was folded in before import, 2026-09-25) | Human clips retargeted onto `troll_skeleton_a` (`retarget_mannequin_to_human.py --source-json --source-rig human --ref-json <the 2h stance master> --posture-clip <the v5 Fab idle> --no-align spine spine1 spine2 neck head`), masters named `anim_hill_troll_<vanilla master minus anim_>`; sources are `read_anim_keyframes_tpac.ps1 -ByClip` JSON (`E:\LOTRAOMAssets\_hill_troll_a_export\human_json_proto\`, `human_json_batch1\`). All 255 of batch 1 staged 2026-09-24 late (429 two-handed and reaction clips, `review_20260924b/batch1_clips.txt`; the 15 prototypes are among them) for one Kit import. Clips: `gen_troll_anim_clips.ps1 -CloneByName -ClipsIndex <clips_index.json> -Renames tools/blender/hill_troll_clip_renames.json -TravelScale 1.8504` |
| `Assets/Race Test/Mordor/Trolls/animations/anim_hill_troll_*_{geo,anm}.tpac` | 307 masters, all Kit-imported by Mike and wired to `troll_skeleton_a` by `wire_anim_master_skeletons.ps1 -SkeletonGuid 7516b03c-... -BoneNum 28` (`.bak-preskel` beside each): the 52 Fab ones and, since 2026-09-25, the 255 human-sourced ones. 480 clips: the Fab 52 (`gen_troll_anim_clips.ps1 -TravelScale 1.5578`, regenerated after the v5 re-import; the first cut used 1.377) and 428 clone-by-name clips (`-CloneByName -ClipsIndex <human_json_batch1>/clips_index.json -Renames tools/blender/hill_troll_clip_renames.json -TravelScale 1.8504`; `aserai_mp_guard_idle_2hperk` refused, its vanilla range one frame past the master). Both `-Verify` modes exit 0 (the clone-by-name one lists the refused clip as `refused-by-design`, since the 2026-09-25 review). The `.rdc` entries for the 255 masters and 428 clips wait on a Kit save |
| `Assets/Race Test/Mordor/Trolls/animations/anim_hill_troll_{release,quick_release,blocked,quick_blocked}_<direction>_2h[_left_stance]_anm.tpac` and their `RuntimeDataCache/<guid>.rdc` entries, self-keyed (2026-09-26) | The 30 two-handed release and blocked troll clips (not the 30 `_balanced` ones beside them, which stay blank and unbound) carry their own name in the Kit's "Blends with animation" box (TpacTool v0.5.1: `BlendWithAnimation`; 0.4.0: `UnknownClipName`), which gives each a row in the engine's melee attack table, and an empty "Blends with action". (A box naming a balanced twin instead makes the Kit generate ten blend children between the two on save; no clip flag sets the box.) `anim_hill_troll_release_overswing_2h` and `anim_hill_troll_blocked_overswing_2h`: Mike in the Kit at 13:21 (a Kit save, no backup). The other 28: `tools/set_clip_balance_name.py --apply` at 13:28, which also rewrites the item checksum and the RDC stamp; backups `.bak-balancename-20260926-132826` beside each of the 28 packages and the 28 RDC entries. Check: `python tools/set_clip_balance_name.py --clips-file <names> --check`. A re-cut with `gen_troll_anim_clips.ps1` keeps the key since 2026-09-26 (a clone of a keyed vanilla template is written self-keyed), but the re-cut packages have no RuntimeDataCache entry until a Kit save, and rule 0 binds a troll clip only when it is self-keyed and its RDC stamp matches. A reinstall still drops the key: re-run the tool (dry run first), then the binder. Since #1566 the tool refuses a clip whose cache entry is not current ("is not current"): start the Kit once with the Armory loaded first, then run it. Why: [troll-race.md](../features/troll-race.md) "The swing CTD"; the field: [bannerlord-animation-system-map.md](bannerlord-animation-system-map.md) section 3 |
| `Assets/Race Test/Mordor/Trolls/animations/anim_hill_troll_2h_bash_anm.tpac`, rebuilt (2026-09-26 14:23:46) | A checker's probe script wrote its JSON-lines metadata dump over this package (405,507 bytes; they survive only in that session's scratchpad, `checker/overwritten_bash_jsonl.bak`). The package was rebuilt, 454 bytes, from the clip's cooked record in the Armory's `AssetPackages/pack0.tpac`. Its item checksum equals its RDC stamp, so its metadata is what the Kit last cooked (`python tools/set_clip_balance_name.py --clip anim_hill_troll_2h_bash --check`: checksum and stamp true, "Blends with animation" blank, so it reports STALE and exits 1, as an unkeyed clip should). It stays unkeyed: its one binding is `act_2h_bash` in `as_hill_troll_warrior`, not a melee-table code. No backup of the package from before the probe exists beside it |
| `AssetSources/weapons/Mordor/troll/wm_hill_troll_ws_1.fbx`, the war hammer (2026-09-26) | KEYForce's hammer in `troll_rig_base_01.blend` (`SM_TR_Hammer_Blade_A`, `SM_TR_Hammer_Handle_A`, `bo_SM_TR_Hammer_Blade_A`), exported renamed by `tools/oneoff/export_hill_troll_hammer.py` as `wm_hill_troll_2h_hammer_head.lod0`, `wm_hill_troll_2h_hammer_handle.lod0` and `bo_wm_hill_troll_2h_hammer_head` (material `t_tr_hill_troll_hammer_a`, the body on `metal_iron`); LOD1 to LOD5 by `tools/blender/add_mesh_lods.py --levels 1,2,3,4,5 --ratios 0.7,0.3,0.15,0.07,0.03` (head 1,010 triangles down to 29, handle 672 to 20; the file before the LODs is `.bak-lods` beside it). Kit import and save by Mike at 11:39: `Assets/weapons/Mordor/troll/wm_hill_troll_ws_1_geo.tpac` (head and handle metameshes, physics shape `bo_wm_hill_troll_2h_hammer_head`, every LOD on `t_tr_hill_troll_hammer_a`, runtime-data entry present) |

**Two bones the artist's rig does not have.** `l_finger0` and `r_finger0` are added on export
(`tpac_skeleton_copy_physics.py --missing-bones`, then `export_rig_for_kit.py --bone-frames`): the grip bones the
Monster's `main_hand_item_bone` / `off_hand_item_bone` hang held items on, each carried from the human's hand
into the troll's with its axes, then moved 0.22 m down by KEYForce (`--offset r_finger0=0,0,-0.22 --offset
l_finger0=0,0,-0.22`): the troll's fist hangs far below its wrist, and the human-scaled grip sat 17 to 19 cm above
the centre of the hand's own skin. A re-export without `--bone-frames` drops them and every held weapon loses its bone.
**Re-framed (Mike, after the human `guard_up_2h` twisted the rig):** the installed FBX (15:51, previous one
`.bak-reframe-20260924`) also turns every bone to the human's anatomical axes, heads kept
(`tpac_skeleton_copy_physics.py --reframe`, record `E:\LOTRAOMAssets\_hill_troll_a_export\reframe_frames.json`;
`export_rig_for_kit.py --bone-frames`). Kit import 16:03: the package matches the record (0.000 deg, 0.16 mm),
bone axis +X like the human's. The engine skeleton, re-dumped for clip work: `tools/blender/troll_skeleton_a_engine.json`
(item GUID `7516b03c-1c28-4b4a-87ab-8df6f047bf9c`).

**Skeleton physics** (`SkeletonUserData` inside the package): written by `tools/tpac_skeleton_copy_physics.py
--reframed <record> --fit` over a `skeleton_hit_capsules.py fit --axis bone` of the skin (made against a scratch copy
whose capsules were reset first, so every body was refit): `Usage` `human`, 28 bodies, 34 joints (15 d6, 19 ik), all
within 0.03 deg of the human's, 99.4% of the skin inside a hit capsule (backup `.bak-physics-20260924-160744`). Backups `hill_troll_a_geo.tpac.bak-physics-*` beside the package. A
Kit re-import that keeps the skeleton kept the physics byte for byte; one that changes the skeleton (the grip bones)
kept the old bodies and added empty ones, so re-run the procedure after any skeleton change. **Defect (#1682), cured 2026-12-02:** the fit gave `l_toe0` and `r_toe0` a hit capsule (radius 0.28); they have no joint and their feet have one, so a blow there can hang the game ([hit-ik-hang.md](hit-ik-hang.md)). On the maintainer's word, `tools/skeleton_hit_capsules.py patch` removed both toe capsules (radius -1, points at 0, as on `human_skeleton`) in this package and in `AssetPackages/pack9.tpac`. The backups (`*.bak-hitcapsules-20261202-*`) are in `E:\Temp\toe-fix-backups-20261202`, outside the module so the game does not see them. `tools/audit_hit_ik.py` then reported no HANG; it names the toes again if a reinstall brings the capsules back.

## ModuleData edits

Written by `tools/wire_hill_troll_race.py --apply` (backups `*.bak-hilltroll-race-20260924-151607`) and
`tools/patch_dwarf_action_parity.py --set-id as_hill_troll_warrior --apply` (backup
`action_sets.xml.bak-parity-20260924-151620`).

| File | Change |
|---|---|
| `skins.xml`, `<race id="hill_troll">` | All ten skins (adult, teen, child, toddler, both genders): `skeleton="troll_skeleton_a"`, `body_meta_mesh="hill_troll_a_body"`, `body_meta_mesh_shoulders="hill_troll_a_shoulder"`, `legs_mesh`, `hands_mesh`, `face_meta_mesh` on the `hill_troll_a_*` meshes, underwear meshes empty. Hair, eyebrow and beard lists copied from the adult male (bald, no brow, clean-shaven; an empty `<beard_meshes />` stays), because a human hair mesh would hang at a human head's height. The children's `default_hair_meshes` / `default_beard_meshes` (human hair under a helmet) removed. Every face texture outside a comment names `t_tr_hill_troll_head_a`, and since 2026-09-25 every mouth texture too (the old `t_hilltroll_mouth` never existed in the Kit, "Unable to find material" every session; the engine puts the skin's mouth material on the head's `face_mouth_mesh`, which carries the head material in KEYForce's model; 39 `mouth_texture` tags, 78 attributes, backup `.bak-hilltroll-race-20260925-091436`). Before: the adult male on the old `troll_skeleton`, the adult female and the teen male on `human_skeleton` with the old troll meshes, the rest fully human |
| `monsters.xml`, `hill_troll` | Sizes measured from the 3.6 m model: `standing_eye_height` 3.58 (the eye mesh's centre), `crouch_eye_height` 2.32, `eye_offset_wrt_head` "-0.069, 0.421, 0.0" (the eyes in the head bone's frame), `first_person_camera_offset_wrt_head` "-0.069, 0.434, 0.0", `arm_length` 2.79 (0.9 times the shoulder-to-wrist ratio 3.10); body capsule radius 1.2 (half the LOD0 mesh's 2.43 m shoulder width; raised 2026-09-26 from the scaled human's 0.82, which let neighbours press into each other's shoulders), centres at z 2.15 and 3.05 so it still spans 0.95 to 4.25 m, crouched from z 1.71 (0.51 to 4.25 m); backup `monsters.xml.bak-hilltroll-race-20260926-085539`. `CanRide="false"` (Mike: no riding) |
| `monsters.xml`, variants | `troll_child`, `troll_settlement`, `troll_settlement_slow`, `troll_settlement_fast` renamed `hill_troll_child` and so on: `FaceGen.GetMonsterWithSuffix` builds the id from the race name (`TaleWorlds.MountAndBlade/FaceGen.cs:44`), so a settlement or conversation spawn got null. The child's eye heights and arm length scaled like the adult's (2.53, 1.47, 1.86); the settlement variant's `CanRide` off too |
| `action_sets.xml`, `as_hill_troll_warrior` | Standalone: `skeleton="troll_skeleton_a" movement_system="bipedal"`, no `base_set`, filled with Native `as_human_warrior`'s 4,700 actions. An agent's skeleton comes from its action set, and the dwarf's `as_dwarf_warrior` is the working precedent. The 84 other `as_hill_troll_*` sets inherit from it; 49 of them carry their own overrides, which the binder does not rewrite except `as_hill_troll_poses`' `act_stand_1` (since 2026-09-25 on the troll's idle); the other 48 hold 2,375 human-clip nodes. `audit_action_set_parity.py` now counts `as_hill_troll_warrior` as a humanoid root (1,304 humanoid sets, 0 gaps). **Body rebound 2026-09-25** by `tools/bind_hill_troll_action_set.py --clips-index <human_json_batch1>/clips_index.json --clips-dir <Assets/.../Trolls/animations> --apply` (backups `action_sets.xml.bak-hilltroll-bind-20260925-083636` and `-083736`): the same 4,700 nodes, each `animation=` now the Fab clip where the cave troll rules bind one (213), the retargeted human clip where its `_anm.tpac` is on disk (438, the 15 over-long names through `--renames tools/blender/hill_troll_clip_renames.json`), the human clip otherwise (4,049), plus TAOM's own `act_troll_brute_force` to `anim_hill_troll_attack1` for the Brute Force tree (#649): 4,701. **Idles reused 2026-09-25 13:04** (Mike: "reuse animations that we already have. the idle animation is fine"; backup `-130423`): 172 of those 4,049 now play the troll's own Fab idles, the party-screen and encyclopedia idle (`act_inventory_idle`, `_start`) and the 148 map-conversation codes (`act_conversation_*`) on `anim_hill_troll_idle1`, and the 22 victory cheers (`act_cheer_*`, `act_cheering_*`) alternating `anim_hill_troll_combat_idle1` and `_2` by number; the binder's REUSE rule, tried after the Fab and retargeted-human rules. 3,877 codes stay on the human clip (swimming, ladders, cutscenes, crafting, sitting). Redo: `python tools/bind_hill_troll_action_set.py --clips-index <human_json_batch1>/clips_index.json --apply` (`--clips-dir` defaults to the install's `Trolls/animations`), then the parity audit |
| `action_sets.xml`, `as_hill_troll_warrior`, swings (2026-09-25) | The 32 `act_release_*` and `act_quick_release_*` codes bound to retargeted `anim_hill_troll_*` clips went back to the vanilla clips after the first swing crashed (`TaleWorlds.Native.dll` +0x6590B9). The reason first written here (melee is engine pose-blend, keyed by the vanilla clip's index) is refuted; the cause is the melee attack table, below. `bind_hill_troll_action_set.py` rule 0 keeps every swing vanilla; backup `action_sets.xml.bak-hilltroll-bind-20260925-180817`. 2026-09-26: widened to the whole melee exchange after a blocked attack crashed again (backup `-20260926-083155`), then narrowed, once the cause was found, to the four families the engine's melee attack table covers (release, quick release, blocked, quick blocked: a clip has a row only when its "Blends with animation" box holds its own name or its balanced twin's, and every troll clip's was blank; see `troll-race.md`), backup `-20260926-091511`. |
| `action_sets.xml`, `as_hill_troll_warrior`, the troll's own swings (2026-09-26 14:13) | Rule 0 now binds a troll clip to a release or blocked code only when `set_clip_balance_name.keyed_clips` reads it as self-keyed (the Assets row above), and the vanilla clip otherwise. Applied live by the binder's `--apply` at 14:13 (the redo command in the row above), backup `action_sets.xml.bak-hilltroll-bind-20260926-141305`: `melee-keyed` 32 codes on the 30 self-keyed clips (`act_quick_blocked_thrust_2h` and its left-stance twin share the blocked clip), `melee-table` 586 codes on vanilla clips; the `_balanced` codes stay vanilla, as vanilla's own `_balanced` clips have no row either. The binder's header comment in the set says so. `python tools/wire_hill_troll_race.py --check` exits 0 (30 self-keyed) and fails on an unkeyed troll clip on those codes. The snapshot's `action_sets.xml` was re-copied from live after this apply. The 15:40 battle logged the 12 quick release and quick blocked codes on their troll clips with no crash (the Open section); OWED: the 12 full release and blocked codes outside thrust |
| `action_sets.xml`, `as_hill_troll_poses` | Its one override, `act_stand_1` (the map-conversation bodyguard pose), rebound from the human `stand_1` to `anim_hill_troll_idle1` in the same run (the binder's `POSE_BINDINGS`) |
| Six files, the war hammer (2026-09-26) | Written by `tools/oneoff/add_hill_troll_hammer_items.py --apply` at 11:40:55 (it refuses until the package above ships all three names; backups `*.bak-hillhammer-20260926-114055` beside each file), every block cloned from the cave troll's two-handed mace: `LOTRLOME_crafting_pieces.xml` two `CraftingPiece` (`wm_hill_troll_2h_hammer_head`: `length` and `blade_length` 69.63, `body_name` `bo_wm_hill_troll_2h_hammer_head`, and a cloned `distance_to_previous_piece` 0 that the engine never reads, since a piece with a `length` gets both distances set to half of it (`TaleWorlds.Core.CraftingPiece`), so the head's base sits flush on the handle's end rather than its centre on the handle top; `wm_hill_troll_2h_hammer_handle`: `length` 350.96, `piece_offset` 95); `weapon_descriptions.xslt` and `crafting_templates.xslt` two `TwoHandedMace` registrations each, after the cave handle; `LOTRLOME_items/LOTRAOM_weapons.xml` the `CraftedItem` `wm_hill_troll_2h_hammer_a`, "[Mordor] Hill Troll War Hammer I"; `Languages/loc_LOTRAOM_weapons.xml` and `Languages/loc_LOTRLOME_crafting_pieces.xml` the English names only (no other language yet). The repo's `hill_troll` troop wears it in its battle and civilian `Item0`. Gates after the apply: `validate_moduledata.py` exit 0, `validate_mesh_refs.py --scan-bodies` 0 missing meshes and bodies, `validate_xml_schemas.py` PASS, `check_external_xslt.py` 17 clean. Redo: re-run the tool (dry run first; it leaves a file that already carries the hammer alone). The snapshot's `weapon_descriptions.xslt` carries the two registrations |
| `LOTRLOME_crafting_pieces.xml`, the hammer head's `weight` (2026-09-26 14:07) | 1.23 to 0.875, backup `LOTRLOME_crafting_pieces.xml.bak-hammerweight-20260926-140745`. The engine stores no damage for a crafted weapon; it simulates swing speed and damage from each piece's geometry and weight (`TaleWorlds.Core.Crafting`), so the clone at 1.23 priced at swing speed 12 and 23 Blunt. At 0.875 the engine port (`tools/melee_catalogue.price`) prices it at 86 Blunt, swing speed 28, reach 3.40 m (the cave mace: 86, 28, 3.08 m). Check the weight after any redo: `add_hill_troll_hammer_items.py`, as it stood at 14:07, clones the cave head's 1.23. OWED: the tooltip's numbers in game |
| `crafting_templates.xslt`, `weapon_descriptions.xslt`, `Languages/loc_LOTRAOM_weapons.xml`, line endings (2026-09-26 14:13) | The hammer tool, before its fix, spliced each new line in before the `\n` of a CRLF line, leaving one `\r\r\n` and one bare `\n` in each of these three files. Repaired at 14:13: all three are CRLF throughout (backups `*.bak-hillhammer-eol-20260926-141316` beside each, holding the old bytes). `loc_LOTRLOME_crafting_pieces.xml` is LF throughout and was never affected. The snapshot's `weapon_descriptions.xslt` was re-copied; git now reads it `w/crlf`, and its diff is the 2 hammer lines |

The plain `action_sets.xml.bak` in the folder was overwritten by this run's parity backup (the tool then wrote a
fixed name); whatever older state it held is gone. The tool writes timestamped, write-once backups since.

**Backups moved (2026-09-26 09:53):** every `.bak-hilltroll-*`, `.bak-parity-*`, `hill_troll_a.fbx.bak-*`,
`.bak-physics-*` and `.bak-preskel` backup this ledger names from before that time now lives under
`E:\Bannerlord_Backups\module_bak_sweep_2026-09-26\LOTRLOME_Armory\` at the same relative path (hashes in its
`MANIFEST.csv`; [module-backup-sweep](module-backup-sweep.md)); of those, only `.bak-handmorphs` is also beside the
live FBX (byte-identical). `.bak-handmorphs-torn`, `.bak-lods` and the `.bak-hillhammer-*` set were not swept and sit
beside their files. Checked 2026-09-26 afternoon: every pre-09:53 backup named here, `action_sets.xml`
`-20260925-180817`, `-20260926-083155` and `-20260926-091511` and `monsters.xml` `-20260926-085539` among them, is a
row in that `MANIFEST.csv` and a file in the sweep folder. The later backups (`.bak-balancename-20260926-132826`,
`.bak-hammerweight-20260926-140745`, `action_sets.xml.bak-hilltroll-bind-20260926-141305`,
`.bak-hillhammer-eol-20260926-141316`) sit beside their files.

## Redo after a reinstall

**Detect:** `python tools/wire_hill_troll_race.py --check` exits 1 when the race, the Monster or the standalone set
is no longer wired, or when the set is empty, binds no `anim_hill_troll_*` clip or lacks the one
`act_troll_brute_force` binding; `dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId= --filter
"FullyQualifiedName~TrollBruteForceWiringTests|FullyQualifiedName~TrollHitPointsLiveDataTests"` covers the Brute
Force action and both trolls' health.

**Restore**, game and Kit closed, either way:

1. Copy `skins.xml`, `monsters.xml`, `action_sets.xml` and `action_types.xml` from
   `docs/reference/lotrlome-armory-snapshot/` (all four equal live on 2026-09-25; `action_types.xml` declares
   `act_troll_brute_force`, which both trolls' sets bind for #649). Check `git log` on the snapshot first: another
   session's later edits to those files ride along. On 2026-11-03 the snapshot's `action_sets.xml`, `monsters.xml` and
   `action_types.xml` equal live, but `skins.xml` is behind live (the snapshot README's "Snapshot date" has the
   byte counts), so diff it before copying it back. The
   clip packages' self-keying is not in any XML: re-run `set_clip_balance_name.py` (the Assets row above).
2. Or re-run, in order: `python tools/wire_hill_troll_race.py --apply`; `python tools/patch_dwarf_action_parity.py
   --target <Armory>/ModuleData/action_sets.xml --set-id as_hill_troll_warrior --apply`; if the clip packages were
   lost too, re-import the FBX in the Kit, wire the masters the import leaves EMPTY (`wire_anim_master_skeletons.ps1
   -SkeletonGuid 7516b03c-1c28-4b4a-87ab-8df6f047bf9c -BoneNum 28` on the animations folder; the generator refuses
   unwired masters) and re-cut the clips (`gen_troll_anim_clips.ps1` with `-Renames
   tools\blender\hill_troll_clip_renames.json -RetargetReport <report>` for the clone-by-name clips; without
   `-Renames` the 15 long names are refused and fall back to human clips); then `python
   tools/bind_hill_troll_action_set.py --clips-index <human_json_batch1>/clips_index.json --apply`. The Brute Force
   action's declaration in `action_types.xml` has no generator: copy its line from the snapshot.
3. Then `python tools/audit_action_set_parity.py`, `--check` above and the test filter above, all clean.

The assets need the FBX re-imported in the Kit and the physics procedure in
[bannerlord-skeleton-authoring.md](bannerlord-skeleton-authoring.md) "Ragdoll, IK and hit capsules for a humanoid on
its own skeleton". The cave troll's Monster `hit_points` (200 since 2026-09-25) is in the snapshot's `monsters.xml`.

## Open

- A Kit load and save for the package's `.rdc`, then the first in-game look.
- Animation: the v5 Fab set (52) and the 255 human-sourced masters are imported, wired, cut into 480 clips and bound
  (rows above). Human clips did NOT play right on the rig, re-frame or not: Mike's Kit look at the cave troll's
  `anim_troll_*` (human-skeleton clips) showed the head 45 to 65 deg up and the wrists twisted 20 deg, because a
  clip stores parent-relative rotations and the troll's rest relations differ from the human's (spine2 54 deg,
  neck 45); the actions the troll plays were therefore retargeted from the human masters and bound, the rest
  reuse the Fab clips. The codes the engine plays often while the troop stands still (the party-screen and
  encyclopedia idle, the map-conversation idles and bodyguard pose, the victory cheers) reuse the Fab idles since
  2026-09-25 13:04; 3,877 codes still name the human clip, and 48 derived sets carry human-clip overrides of their
  own. OWED: a Kit save for the `.rdc`
  entries (then `check_rdc_entries.py --under "Race Test/Mordor/Trolls/animations"`), Mike's Kit look, the
  in-game fight.
- The hammer is an item since 2026-09-26 (rows above), seen in the troll's hands in game, reweighted at 14:07.
  Its names are translated in all 12 language folders of the live Armory (read 2026-11-03; #679). OWED: its swing speed and damage read in game.
- The final data (body capsule 1.2, the narrowed rule 0, the hammer, the hand morphs) passed a Custom Battle on
  2026-09-26, 12:18 to 12:25: no crash, spacing right, no troll banners (Mike). The earlier 08:41 smoke ran before
  the capsule change (08:55) and the narrowing (09:15), so it tested neither. Neither tested the 30 self-keyed
  swing clips bound at 14:13 or the 0.875 head weight.
- The Custom Battle of 2026-09-26 15:40 (`taom_debug_2026-09-26_15-40-34.log`) ran on the 14:13 bindings: its
  `[TrollClips]` trace logged 12 of the 32 self-keyed codes, `act_quick_release_*` and `act_quick_blocked_*` for
  overswing, slash left and slash right in both stances, each on its troll clip, with no crash and no error line.
  The trace names the bound clip, not the keyframes played (all 12 clips are at Loading Type 2;
  [troll-race.md](../features/troll-race.md) "The swing CTD"). OWED: the full `act_release_*` and `act_blocked_*`
  codes in a battle with no crash (the trace is deleted since #1694; the steps are in troll-race.md "The swing CTD"), and
  a look at a quick overswing to confirm it animates. The eight thrust codes are out
  of reach while the troll carries the hammer, which has no thrust.
- Tattoo materials in the skins are still the human ones.

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/troll-race.md](../features/troll-race.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/recipe-add-a-race-or-creature.md](../modding/recipe-add-a-race-or-creature.md)
- [docs/reference/feature-map.md](./feature-map.md)
- [docs/reference/lotrlome-armory-snapshot/README.md](lotrlome-armory-snapshot/README.md)

<!-- backlinks-end -->
