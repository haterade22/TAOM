# Lessons — Animation & Skeleton

> Category file of the master lessons record; index and house shape: [LESSONS-LEARNED.md](../LESSONS-LEARNED.md). **Append new Animation & Skeleton lessons HERE** (`### rule` → `**Why missed:**` → `**Prevent:**` → `**Acts:**` → `**Source:**`).

### There is NO ~40 per-mesh/per-draw bone limit — never split a creature body for bone count
The "~40 per-draw / per-mesh bone palette" cited across `spider-skeleton-animation-pipeline.md`, the engine-reference docs, the creature-mount authoring guide, and CLAUDE.md is **FALSE** (disproven during the chariot port, issue #279, 2026-06-13). The only bone cap is the engine's `Skeleton.MaxBoneCount = 64` — a cap on TOTAL bones per *skeleton*, NOT per mesh. **Author skeletons ≤63** for a safety margin. Two in-game proofs: the war elephant renders as ONE mesh skinned to **59 active bones** (of a 60-bone skeleton; measured in Blender), and the chariot renders as ONE mesh skinned to **54 active bones** (both horses). A single mesh skins the whole skeleton; keep a creature's whole body in one mesh. Split a mesh ONLY for a genuinely separate sub-mesh — e.g. the warg's `warg_low_fur` is split so the FUR can cloth-simulate independently (cloth-driven, **not** bone-driven; the old "split is bone-driven, not just cloth" claim was exactly backwards). A fully-disjoint full-body `<AdditionalMeshes>` mesh may not render at all (the chariot's 2nd horse as an additional mesh did not — fixed by merging to one mesh).
- **Why missed:** the spider's 2026-06-05 single-mesh `PreloadForRendering` AV was *attributed* to a ~40 cap and that number propagated into 9 docs and became the justification for splitting the chariot's two horses (which then broke). The spider RCA's own evidence already refuted it — "Refuted — AV persisted with the split mesh" — i.e. the split never fixed the spider AV. The spider render-AV's true cause remains unestablished (and is distinct from the spider's separate `TickAnimations` AV, which was the missing `quad_movement` tag).
- **Prevent:** default to ONE body mesh; never split for bone count. The diagnostic that nailed it: an Option-E base/additional swap in the item XML (no Blender) showed the missing mesh follows the *additional slot*, then the elephant's active-bone measurement killed the ~40 theory.
- **Source:** memory/feedback_no_40_bone_per_mesh_limit.md + `docs/features/chariot.md` + `docs/features/spider-skeleton-animation-pipeline.md` (corrected "Mesh-split" section)

### Fix custom-race CC parent visuals in LOTRLOME_Armory's `action_sets.xml`, not TAOM's repo
When custom-race CC parents (Erebor dwarves, Mordor uruks, Mirkwood elves, Gundabad orcs) render sideways / T-posed / invisible on Bannerlord 1.3.x, the fix is in `E:\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\LOTRLOME_Armory\ModuleData\action_sets.xml` — NOT TAOM's repo. LOTRLOME was authored against 1.2.x CC parent action types (`act_character_creation_male_default_0..6` / `_female_default_0..6`); 1.3 renamed them (`_default_standing`, `_side_to_side_1`, `_mother_front`, `_father_sitting`, `_side_to_side_2`, `_side_to_side_3`, `_hugging`), so 1.3's CC lookup finds no animation for a custom race and the agent spawns but cannot pose. Add the seven 1.3-style alias actions beside the existing `_default_0..6` block (same animation file, new action-type name; female mirror uses `anim_mother_0..6`). The race-sync prefix on `CharacterCreationNarrativeStageView.RefreshAgentVisuals` (in `Patch20_NarrativeHorseGuard`) is ALSO required — it updates `NarrativeMenuCharacter.Race` from 0=human to the current `CharacterObject.PlayerCharacter.Race` so the lookup resolves to `as_<race>_facegen` instead of `as_human_facegen`; without it the aliases are never reached.
- **Why missed:** TAOM's `Main/_Module/ModuleData/action_sets.xml`/`monsters.xml`/`Races/*` are dead duplicates (LOTRLOME provides the loaded versions; removed 2026-05-04) — easy to edit the wrong (inert) copy. ~3 hours were wasted chasing JSON `_urban` mismatches, Spider IoC interference, equipment rosters, missing spawn points, and dwarf-skeleton incompatibility before the action_set was identified.
- **Prevent:** For invisible / broken CC visuals on 1.3 with LOTRLOME-derived custom races, ALWAYS check that `act_character_creation_*_default_standing` exists in the relevant `as_<race>_facegen` action_set in LOTRLOME_Armory FIRST. Keep the per-race facegen checklist in sync with `docs/reference/lotrlome-armory-snapshot/README.md`.
- **Source:** memory/feedback_lotrlome_action_set_aliases.md + `docs/features/character-creation.md`, `docs/reference/lotrlome-armory-snapshot/README.md`

### Adding a new race-bearing culture requires CREATING missing `as_<race>_facegen` sets, not just patching existing ones
Patching existing facegen action_sets with 1.3 aliases only fixes races LOTRLOME already had a set for. The 2026-05-04 fix patched 12 sets (berserker, cave_troll, dg_uruk, dwarf, goblin, hill_troll, nazghul, orc, pale_uruk, saruman, uruk, uruk_hai) but authored NO `as_elf_facegen` — LOTRLOME (a 1.2-era armor mod) never had playable elves. The bug surfaced 18 days later: Mirkwood/Rivendell parents rendered as a horizontally-stretched / contorted mesh because the race-sync prefix told the engine to look up `as_elf_facegen`, the lookup returned nothing, and the silent fallback didn't bind to the human skeleton elves use. The two-step recipe: (1) patch existing `as_<race>_facegen` with 1.3 aliases; (2) CREATE missing `as_<race>_facegen` + `_female_facegen` for any race a TAOM culture/troop uses that LOTRLOME never anticipated. For `monster_usage="human"` races (elf), `base_set="as_human_warrior"` works because they share the human skeleton + `anim_father_0..6`/`anim_mother_0..6`.
- **Why missed:** The 2026-05-04 README said "12 facegen sets (dwarf, dwarf_female, orc, orc_female, … etc.)" — the trailing `etc.` named neither a present nor an absent race, hiding the elf hole for 18 days.
- **Prevent:** Never trust `etc.` when documenting completeness of a fix — list every required `as_<race>_facegen` ID explicitly. When adding a race (`hobbit`, `man_of_the_west`, etc.) without a matching `_facegen` set, repeat step 2 AND update both the snapshot README and the memory.
- **Source:** memory/feedback_lotrlome_action_set_aliases.md (Addendum 2026-05-22) + `docs/reference/lotrlome-armory-snapshot/README.md`

### A new `as_<race>_facegen` must declare the full ~100-action surface verbatim from `as_dwarf_facegen` — slim entries break post-parent CC stages
A slim `as_elf_facegen` declaring only the 14 CC parent action types (`base_set="as_human_warrior"`) fixes the parent menu but the Early Childhood stage and every later CC stage still shows the child lying down / T-posed. Bannerlord 1.3's facegen lookup does NOT fall through `base_set` inheritance for post-parent action types (`act_childhood_*`, `act_character_creation_toddler_*`, `act_inventory_idle*`, `act_stand_*`, `act_sit_*`, `act_rider_story_background_*`, `act_horse_story_background_*`) — it returns null and falls to engine default (lying-down / T-pose). `as_human_warrior` is a combat set, not a facegen set, so it declares none of these. LOTRLOME's `as_dwarf_facegen` works because it declares all ~100 action types DIRECTLY (action_sets.xml lines 16812-17134, ~322 lines), not by inheritance. Recipe: copy `as_dwarf_facegen` (~322 lines) + `as_dwarf_female_facegen` (~97 lines) verbatim; rename `id` and set `base_set` to whatever the race's monster references in monsters.xml; insert before `</action_sets>`; mirror into `docs/reference/lotrlome-armory-snapshot/action_sets.xml`. Full required surface = 14 CC parent actions (1.2 + 1.3 names) + 7 toddler + ~60 `act_childhood_*` + 8 `act_childhood_toddler_*` + inventory/banner/stand/sit poses + 12 rider/horse story-background actions. All dwarf-block anim refs are skeleton-flexible — no re-targeting needed even for non-human-skeleton races.
- **Why missed:** The 14 CC parent action types ARE the only ones consulted at the parent menu, so slim entries genuinely fix that stage — the mistake was assuming `base_set` inheritance covered the next stages.
- **Prevent:** Read the existing working code (`as_dwarf_facegen`) before deciding "minimum viable" — the dwarf block IS the minimum viable form. Test in-game at EVERY CC stage, not just the parent menu; parent-menu success and Early-Childhood failure are separate symptoms of the same root cause.
- **Source:** memory/feedback_lotrlome_action_set_aliases.md (Addendum v2, 2026-05-22) + `docs/reference/lotrlome-armory-snapshot/README.md`

### Diagnose a broken CC pose via "all races vs one race" — all-races breakage is a vanilla engine bug, not an action_set issue
A third CC pose bug surfaced at the Starting Age menu: age 30 ("at your prime") rendered the player horizontally-stretched / lying-down across orc/dwarf/uruk/elf/human (ages 20/40/50 worked). Root cause was vanilla — `CharacterCreationCampaignBehavior.AgeSelectionAdultOptionOnSelect` hard-codes `SetAnimationId("act_childhood_athlete")` at age 30; the other age handlers use `_focus`/`_sharp`/`_tough`. The `as_<race>_facegen` blocks are bit-for-bit identical across races for this action type and it is registered in `Native/ModuleData/action_types.xml` — the fault is a v1.3.15 runtime `anim_childhood_athlete ↔ human_skeleton` binding regression, not LOTRLOME data. Fix shape: a TAOM Harmony Postfix on the vanilla method that re-applies a working anim_id to the `player_*` character (keeping vanilla's ChangeAge/SetEquipment/SetBirthDay/bonuses), appended to an existing patch file in the same feature folder under the sibling `[HarmonyPatchCategory(...)]`. The "all races vs one race" key: one-race-breaks = LOTRLOME data (author/expand the facegen); all-races-break-at-the-same-stage = vanilla engine/code (Harmony Postfix override; data edits would mask it at one site and break it elsewhere); some-races-work = data, but the bug is in WHICH races have the entry.
- **Why missed:** The user proposed "controlled by action set ids youth/adult" as the mechanism — plausible but false (no such IDs exist in LOTRLOME or Native). Two cheap grep cycles refuted it in under a minute and redirected the investigation to the decompiled vanilla method.
- **Prevent:** Before assuming a fix shape, ask the user to test the broken stage on two unrelated races (e.g. dwarf + uruk) — saves a wasted investigation round on the wrong layer.
- **Source:** memory/feedback_lotrlome_action_set_aliases.md (Addendum v3, 2026-05-22)

### Kit-compiled creature MOVEMENT clips MUST carry the `quad_movement` tag + step points or a quadrupedal action set AVs at `+0x10`
Every gait clip (walk/run/strafe/turn) needs the `quad_movement` tag plus `make_walk_sound` + step points in its `_anm.tpac`. An untagged movement clip compiles fine and even plays on a detached agent — then a `movement_system="quadrupedal"` action set measuring it builds a NULL native gait structure, and the first `Skeleton.TickAnimations` / `GetWalkSpeedLimitOfMountable` dereferences it → AccessViolation at `+0x10` in EVERY mount context (thumbnail, inventory tableau, mission deployment). Attack/hit/death clips correctly do NOT carry the tag (ADOD's don't either). In the Modding Kit, `quad_movement` is a CLIP USAGE (collapsed "Clip usages" section under Flags), NOT a checkbox Flag; `make_walk_sound` IS a Flag. A related degenerate-record crash: a binding whose animation TARGET doesn't exist (`act_spider_strike_back -> an_spi_attack_back`, where the clip name was invented by plausibility) compiles into the same degenerate record and AVs on blow/death dereference.
- **Why missed:** Invisible to compile-time checks and to detached-spawn testing — it detonates only on first quadruped engagement. Secondary fingerprint: resolving an UNBOUND action through the poisoned set returns a runtime-synthesized garbage name (`1002467048434979358_0`-style) from `GetAnimationName`.
- **Prevent:** Set `quad_movement` + step points on every gait clip BEFORE saving in the Kit; interim fix without the Kit is a byte-patch onto a working ADOD `_anm` template (recipe in `docs/features/spider.md` "How-to", originals at `*.bak-untagged`) or the parse-based grafter `_chariot_refine\patch_quad_movement.py`. Validate every `animation=` target against the actual `_anm` resource inventory (internal names parsed from tpacs — filename ≠ resource name), NEVER by name pattern. Debug via the instrumented `SpawnMountLogged` replica + one-shot probe battery (action set × usage set cross-pairings on fresh entities; a caught AV doesn't poison later spawns) + byte-diff a working ADOD `_anm`.
- **Source:** memory/feedback_quad_movement_tag_required_for_gait_clips.md + `docs/features/spider-skeleton-animation-pipeline.md` §3c, `docs/features/spider.md`

### A creature's CustomAttack bone-collision must use ITS OWN strike bones + a size-scaled radius — warg placeholders make the bite play but never land
The CustomAttack bite (warg/spider/elephant bone-collision path) only lands when an indexed bone passes within `boneCollisionRadius` of a target bone during the attack window. Two silent failures both make the creature "not kill anything" at high damage: (1) Placeholder bone indices — copying the warg's set (`{23, 37, 43}`) onto a different skeleton hits different (usually rear/internal) bones nowhere near where the new creature strikes; (2) Radius too small — the warg uses ~1.0m on a 10-bone front cone because "a few bones + a small radius can't form a detection volume" (its own code comment), so a 0.3-0.4m sphere on 1-3 bones almost never catches a moving target. For a giant spider the strike bones are the front legs (`joint40-44_r/l` = indices 14-18 / 19-23, outer leg thigh→tip); a biter would use jaw/fang bones (`joint5_r/l`, mouth `joint12_m`). Use outer/striking segments + several bones + a size-scaled radius (warg 1.0m, ~2× giant spider 1.8m), and bump `TargetDetectionRange` so reachable targets aren't pre-filtered.
- **Why missed:** Misattributed as a damage problem. The tell is in the `[Creature][diag]` log: ATTACK-fire count ≫ HIT count (spider 2026-06-15: 75 attacks, 2 hits ≈ 3% connect) — a huge gap is a bone/radius problem, damage only matters once hits land.
- **Prevent:** Get the real bone index↔name map from the tpac (the engine's ground truth, no Blender) via `python tools/tpac_skeleton_dump.py <…_geo.tpac> <skeleton_name>` (index = bone array order; root=0). Pick the creature's actual strike bones from the Monster XML bone map, not a copied set.
- **Source:** memory/feedback_creature_bite_collision_real_bones_not_placeholders.md + `docs/features/spider.md` → "Damage + bite-collision tuning (2026-06-15)"

### For a humanoid RACE, retarget the Bannerlord human animation library onto an Auto-Rig Pro rig — don't hand-author
A humanoid race needing a full animation set gets it by retargeting the Bannerlord human library onto an Auto-Rig Pro (ARP) rig with ARP Remap (proven `human_skeleton` → troll, Blender 5.1.2, ARP 3.78.10, `bl_ext.user_default.auto_rig_pro`, 167 ops: a real human walk retargets with 72 moving fcurves, clean). This is the RACE counterpart to the creature-MOUNT workflow (warg/spider/elephant = hand-authored quadruped gaits with `quad_movement`); a humanoid race is bipedal, `monster_usage="human"`, standalone `as_*_warrior`, NO `quad_movement`, no mount machinery. A *working* troll can ship immediately with zero authoring by reusing `human_skeleton` + `base_set="as_human_warrior"` (the `cave_troll` model); the bespoke-skeleton retarget is the quality refinement. Driver: `tools/blender/arp_retarget.py` (`import_source_fbx` → `retarget`/`retarget_clip`); saved map `tools/blender/bannerlord_human_to_troll.bmap`. ARP's `build_bones_list` MIS-MAPS (spine→empty, spine2→`c_spine_02.x`, `l_foretwist`→`c_foot_ik.l`, fingers→`c_spine_01.x`, pelvis→`c_root_master.x`); `HUMAN_TO_TROLL_FK` corrects them (FK controllers; pelvis→`c_root.x` `set_as_root`; twists/fingers excluded).
- **Why missed:** RCA 2026-06-14 — a flat or crashing retarget is almost always one of four fixes: (1) DROP unmapped `bones_map_v2` entries, don't blank them (`it.name=''` → ARP makes a tweak bone for an empty target → `AttributeError 'NoneType' has no attribute 'name'`); (2) assign the source action's `action_slot` (Blender ≥4.4 slotted actions; without it the source evaluates to REST → a 198-fcurve `_remap` entirely FLAT); (3) `temp_override` with window/area/region ONLY, never pin `active_object` (ARP switches active object internally; pinning edits the WRONG armature → `eb=None` crash + a "Toggle Pose Mode" error that aborts the unbind); (4) clear a stuck `target_rig["arp_retarget_bound"]` flag before binding (an aborted unbind leaves it `True` → "Already bound" → re-bakes a static pose).
- **Prevent:** Verify motion with `action_motion_count()` against a known-good `_remap` control. "72 fcurves" is a COUNT, not a visual check — ALWAYS screenshot the rebuilt pose to confirm a standing/grounded figure (pre-fix the rebuilt clips were collapsed). ARP is GPL-2.0 + a paid Blender Market addon → NEVER commit ARP source (install zip at `E:\LOTRAOMAssets\Auto-Rig Pro v3.78.10\auto_rig_pro.zip`).
- **Source:** memory/feedback_arp_retargeting_humanoid_race.md (RCA 2026-06-14) + project-troll-race-arp-inflight

### Source human clips at the TPAC DATA layer (no assimp) — the assimp FBX-export path AVs headless; ARP GE export works headless
The assimp FBX-export path (concrete `FbxExporter`, used by `tools/extract_human_anims_tpac.ps1`) AVs (`0xC0000005`) headless on BOTH pwsh-7/.NET-10 and WinPS-5.1/.NET-Framework — a few single exports work, then it crashes deterministically. The human `Skeleton` (`human_skeleton`, GUID dd7f3586) lives in `Native/EmAssetPackages/human/human.tpac` (NOT skeletons.tpac); clips in `AssetPackages/animations.tpac` (569MB; all Native tpacs share one package GUID → load human.tpac eager + add animations.tpac as resolver). Bypass assimp at the TPAC data layer (PROVEN 2026-06-14): `tools/read_anim_keyframes_tpac.ps1` reads a SkeletalAnimation's keyframes + skeleton bone order/rest → JSON (TpacTool.Lib, never crashes); `tools/blender/rebuild_anim_from_json.py` rebuilds the clip on the human armature by walking the hierarchy with the JSON local transforms. CALIBRATION: the animated rotation quaternions need NO axis swap/conjugate, BUT the bone REST matrix MUST be `.transposed()` — Bannerlord `RestFrame` is DirectX ROW-major (offset in M41-M43); without the transpose every bone offset reads 0 and the skeleton COLLAPSES onto the root (RCA 2026-06-14). ARP GE FBX export WORKS HEADLESS (corrects the earlier "UI-only" claim, which was the same `active_object`-pin bug): `ge_export()` → `bpy.ops.arp.arp_export_fbx_panel(quick_export=True, check_existing=False)` under `_ovv()` (window/area/region only). Settings: rig-type UNIVERSAL, engine OTHERS, axes Y/X, `arp_ge_force_rest_pose_export` + detach action. Emits deform-only skeleton (30 bones, NO `c_*`/`_ik` — game skeletons have no IK; IK is authoring-only, baked away on export).
- **Prevent:** A MESH (`body_male_a`, `Mesh.Material`/`SecondMaterial` cleared to a dummy `AssetDependence<Material>`) is MANDATORY in the FBX export or Blender imports static empties; skip `Duration==0` clips. TpacTool is FBX-export-only (no importer) so FBX→tpac compile stays Kit-only. The only true hand-offs left are FBX→`.tpac` Kit-compile + in-game test.
- **Source:** memory/feedback_arp_retargeting_humanoid_race.md (RCA 2026-06-14)

### On Blender 5.1.2 `Action.fcurves` is GONE — author via `pose_bone.keyframe_insert`, and wrap FBX import/export in a VIEW_3D `temp_override`
The Blender 5.1.2 slotted-action API removed the legacy fcurve path: `Action.fcurves` no longer exists — fcurves now live at `action.layers[].strips[].channelbags[].fcurves`. The easiest authoring path is `pose_bone.keyframe_insert(...)`, which auto-creates the slot/layer/channelbag. FBX import AND export fail on an internal `mode_set` call unless wrapped in a VIEW_3D context override (`bpy.context.temp_override(window, area=<VIEW_3D area>, region)`). Verified Kit-ready export recipe that round-trips cleanly: armature-only, `primary_bone_axis='Y'`, `axis_forward='-Y'`, `axis_up='Z'`, `add_leaf_bones=False`, `bake_anim=True`, the NLA strip/take = the bare scene/clip name, and the armature root renamed `<skel>_notused`.
- **Prevent:** Do NOT reach for `Action.fcurves` (gone); if you must read fcurves, walk `action.layers[].strips[].channelbags[].fcurves`.
- **Source:** memory/feedback_blender_512_slotted_action_api.md

### Verify the connected Blender's open file + scene BEFORE any save_as/import/mutation over Blender MCP
Before any `save_as_mainfile` / `import_scene.*` / scene mutation over Blender MCP, verify the connected Blender's open file and scene contents (`bpy.data.filepath` + `get_objects_summary` — assert the expected armatures/meshes) match your intent. The MCP connection drops and reconnects across a long session and can return attached to a DIFFERENT Blender instance or open file. On 2026-06-13 the connected Blender silently switched from the troll to the elephant scene between turns; a `save_as` then captured the elephant scene under a `troll_anim_WORK` filename and imported the human source into the wrong scene (the user had two Blender instances open; the MCP was on the elephant one). No source files were harmed because save-as used a new name, but it wasted steps.
- **Prevent:** At the start of any Blender-mutation sequence, read `bpy.data.filepath` + list the scene's armatures/meshes and confirm the intended target (e.g. troll `rig` + `troll_hill_body_a`, NOT `elephant_skeleton`/`elephant_mesh`) BEFORE save/import. If the user mentions multiple Blender windows, confirm which instance the MCP is on. Always work in a saved WORK copy (`save_as <thing>_anim_WORK_<date>.blend`) so the source `.blend` stays pristine. Pairs with the fork-discipline "don't fabricate state — verify it" rule.
- **Source:** memory/feedback_blender_mcp_verify_scene_before_mutate.md

### When a Blender/Kit rework breaks a previously-WORKING creature mount, RESTORE the whole-creature backup folder FIRST — don't surgically rebuild
When a creature mount that WORKED breaks after a Blender/Kit asset rework, the FIRST move is to restore the user's whole-creature backup `E:\LOTRAOMAssets\_tpac_backup_<YYYYMMDD>\<creature>\` (the GOLD copy mirroring live `Modules/LOTRLOME_Armory/Assets/creature/<creature>/`), NOT to rebuild the skeleton/clips/physics. The user takes a full-folder tpac backup whenever a creature works, exactly so a bad rework can be reverted. The 2026-06-14 spider session spent ~a full day rebuilding what already existed working — transplanting physics (`tpac_skeleton_inject`/`transplant`), regenerating `_anm` clips, and chasing a 4-deep native-AV ladder: launch (raw-skeleton parse AV, RVA 0x91397) → thumbnail (TickAnimations gait AV, handled by the existing `[HandleProcessCorruptedStateExceptions]` guard — a first-chance break, not fatal) → battle-spawn (`Agent.BuildAux` → native `sound_and_collision_info` build AV, RVA 0x490E02, fatal). The fix was ONE file copy: restore `spider_correct_geo.tpac` from `_tpac_backup_20260613\spider\` (the proven 6/11 bundle) over the broken 6/13-Kit-rebuild bundle — the broken battle crash was the 6/13 Kit-rebuild MESH, not the skeleton. `_tpac_backup_20260613` holds both `spider\` and `elephant\`; the elephant will need the same restore-not-rebuild treatment.
- **Why missed:** Session-made backups (`_spider_rebuild_backup_<date>\`, `*.bak-kitbroken`/`*.bak-meshonly`/`*.transplanted`) capture BROKEN/intermediate states — never restore from those for a working creature.
- **Prevent:** Identify the WORKING bundle before restoring via `tpac_skeleton_transplant.py <tpac> <skel> --dry-run` + `seg_guids`: working skeleton = `Usage='horse'` + per-bone bodies + N-1 D6 constraints + a DISTINCT `owner_guid` (6/10 working spider = `a9ec7d87…` vs raw 5/1 source `5857baa9…`; raw `Usage='other'`/0 constraints launch-crashes; mesh-only re-export → riderless). `Get-FileHash` backup vs live to confirm they DIFFER before copying. Native-crash-triage gotcha: `native_crash_triage.py --ip <IP> --base <BASE>` needs IP + base from the SAME run — ASLR re-bases every launch (the IP can fall below a relaunched base); get both from the one paused process (Debug→Modules for the base, the exception's `_ip`).
- **Source:** memory/feedback_creature_rework_restore_from_backup_first.md + project-spider-skeleton-animation-pipeline

### A creature mesh re-export can silently SHIP MESH-ONLY, dropping the Skeleton resource → riderless mount (graceful, no crash, easy to miss)
After re-exporting a creature's mesh/skeleton geo tpac (a Kit recompile following a Blender rework), the Skeleton resource can be silently dropped — the new geo tpac ships MESH-ONLY. The action_set still declares `skeleton="<name>"`, which now resolves to nothing → `CreateAgentSkeleton` returns null → the rider spawns with NO mount (graceful degrade, NO crash), so it's easy to miss. Spider 2026-06-13: the rework's `spider_correct_geo.tpac` had `sk_spider_forest_c`/`_c_2` meshes but no `spider_skeleton` (it survived only in the `.backup`). Fix WITHOUT losing the rework: re-BUNDLE, do NOT make a standalone — `tools/tpac_skeleton_inject.py <new_mesh.tpac> <backup_with_skel.tpac> <skel_name> <out.tpac>` injects the skeleton INTO the new mesh tpac (the proven structure every working creature uses; matches the elephant's bundled `adod_elephant_geo.tpac`). Do NOT rename the action_set's `skeleton=` to a mesh name (manufactures the null); do NOT fully revert the geo (the backup's un-split mesh reintroduces the bone-palette `PreloadForRendering` AV). The DEPRECATED standalone approach (`tpac_skeleton_extract.py`) CRASHED the engine (spider 2026-06-14: recursive worker-thread native AV reading null, `…AE001397` in `TaleWorlds.Native.dll`) — WORSE than riderless: it reused the skeleton's `item_guid` as its `package_guid` (every working tpac has a DISTINCT package guid) AND no shipping creature uses a standalone skeleton tpac.
- **Why missed:** Degrades gracefully (riderless goblin, not a CTD); quad_movement/parity/phantom-binding audits all pass (those surfaces were fine); and a stale baked `AssetPackages/pack*.tpac` may STILL contain the old skeleton, misleading a static byte-scan into "it's present" (the engine loads LOOSE Assets in the dev setup — the baked pack is NOT the runtime source).
- **Prevent:** After ANY creature mesh re-export, scan the LIVE loose Assets tree with `python tools/tpac_skeleton_scan.py <tpac>` for the creature's Skeleton resource (TYPE_GUID `d5a335c6...`) — it MUST be in a live (non-`.backup`) loose tpac, exactly like a known-working control (elephant's `elephant_skeleton` in live loose `mesh/adod_elephant_geo.tpac`). Symmetry with a known-working creature is the decisive test. When restoring a dropped resource, match the PROVEN packaging of a working sibling (skeleton bundled with mesh), don't invent a novel container shape just because it's "cleaner."
- **Source:** memory/feedback_mesh_reexport_drops_skeleton_resource.md + project-spider-skeleton-animation-pipeline

### A mounted rider is the 28-bone `human_skeleton`, not the creature skeleton — verify fit composite in Blender via mesh + sit-bone world-matrix screenshot
A mounted rider is NOT the creature skeleton — it is the standard 28-bone `human_skeleton`. Mounted poses are authored as human clips and bound in action set `as_human_warrior` under `act_<mount>_*` names mapping to `rider_<mount>_*` clips; at runtime the rider is parented to the mount's `rider_sit_bone`. The spider REUSES the warg `rider_warg_*` clips (from `Alliance.Wargs`) rather than authoring its own. Rider sit-bones per mount: warg `Spine1_M`, spider `chest_m`, elephant ` Spine1_05`, horse `horsespine2`. Composite-verification technique (proven): in Blender set `rider.matrix_world = Matrix.Translation(mount.matrix_world @ pose_bone[sit_bone].matrix.translation)` then take a VIEWPORT screenshot (armatures do NOT render in Workbench — use the screenshot path, not a render). Mesh the human skeleton via `orc_rider.fbx` to see an actual orc on the 28 bones and judge fit (e.g. the goblin straddling a narrow warg back on the broad spider).
- **Prevent:** A POC spider-rider idle was made; per-clip rider authoring still needs art-direction + in-game verification (NOT done as of 2026-06-13).
- **Source:** memory/feedback_rider_animation_on_mount_composite_verify.md + project-spider-skeleton-animation-pipeline

### v1.4.6+ native usage/AI lookups CRASH on a missed key — make creature data tables TOTAL; parity-audit BEFORE battle-testing
Bannerlord 1.4.6 rewrote native usage/AI lookups so a MISSED KEY is an AV (shipping builds compile out the asserts; the `unordered_map`-style miss path dereferences the end-sentinel or returns garbage that flows into pointer/index slots). 1.4.5 tolerated the same misses, which is why latent data quirks become CTDs only after an engine bump. Three spider sites in one day (2026-06-12): `Agent_ai::set_attack_entity` (CanAttack flag), `monster_usage.cpp` jump map (directional jump query), native `Die` path (corrupted record → float bits as index). The engine's tables are hash maps keyed on runtime state tuples (direction, pace, jump_state, is_hard…); vanilla data only covers the keys vanilla AI produces, but TAOM's BT-driven creatures produce combinations vanilla riders never do (turning mid-jump, strafe-heavy gaits) and the parser accepts MORE key values (9 directions) than any vanilla file uses. Rules: (1) a missing key crashes, an extra row is inert → make every table TOTAL over the parser's key vocabulary (jump tables: all 9 directions × all states = 45 rows, not vanilla's 10); (2) NEVER declare `CanAttack` on a Mountable monster (engine attack-AI path no mount takes); (3) `jump_start_action` is typed `actt_dash`, NEVER `actt_jump` (warg + elephant precedent).
- **Why missed:** Per-crash fixing is the slow path — 5 crash-driven iterations were finding deltas one at a time that a single parity-audit pass found all at once.
- **Prevent:** Run `tools/audit_mount_parity.py` BEFORE battle-testing any creature change (the scripted spider-vs-warg/elephant/horse diff found 5 deltas in one pass; parity-audit-first was the user's call and was right; warg = known-good baseline). After ANY engine bump: Event-Log fault offsets discriminate crash sites across runs without a debugger; keep the previous decompile as `_shipping_build_vX.Y.Z` for managed diffing; re-run `/verify-bindings` + the parity audit + control battles.
- **Source:** memory/feedback_engine_lookup_total_key_coverage.md + `docs/ai-includes/creature-mount-authoring.md` (16-gotcha index), project-spider-skeleton-animation-pipeline

### A standalone race `action_set` (no `base_set`) silently accrues missing action types across an engine bump → CTD on first use
A standalone race action set — one with its own `skeleton=` and NO `base_set`, e.g. LOTRLOME's `as_dwarf_warrior` (`skeleton="dwarf_skeleton_a"`) — inherits nothing, so every action type the engine gains after the set was authored is simply absent. `as_dwarf_warrior` was seeded from **Native 1.3** `as_human_warrior` types (`tools/Generate-ActionSets.ps1` iterates Native's action nodes); by Native **1.4.6** it was missing **423 active types** — water (`act_dive_*`/`act_swim_*`/`act_death_swim_*`), the 32 `act_stagger_*` hit-reactions, flail/dagger/sling/backstab stances, War-Sails naval. A player falling into water requested `act_dive_idle_unarmed`, the set didn't contain it, and the engine CTD'd. The other LOTR races are immune: orc/uruk/goblin are empty stubs with `base_set="as_human_warrior"`, and LOTRLOME's own `as_human_warrior` is a 48-line PARTIAL that field-merges into Native's full set (which carries `act_dive_*`), so they inherit it — only the standalone dwarf set has no merge partner. Fix = explicit full parity via `tools/patch_dwarf_action_parity.py` (adds every missing active Native type; text-splice that leaves the rest of the file byte-identical; comment-safe; idempotent), NOT a `base_set` — the engine has lookup paths that don't traverse it (the facegen lessons above).
- **Why missed:** A standalone set compiles and plays fine for years; the gap detonates only when the engine first requests a never-before-used action (water entry), and an engine bump silently widens it. No compile-time or load-time check covers it. Also: a raw `grep`/awk type diff over-counts (it includes Native's commented-out `<!-- ... -->` actions, ~126 of them) — parse with an XML reader, which ignores comments, to get the true *active* gap (425 raw → 423 real).
- **Prevent:** After every engine bump, run **`python tools/audit_action_set_parity.py`** (wired into `/engine-bump` Phase 4) — it resolves EVERY set's effective surface (own + full `base_set` chain + cross-module merge) and exits non-zero listing any HUMANOID set short of Native's `as_human_warrior`; fix each with `patch_dwarf_action_parity.py --set-id <id> --apply`. **Bound the blast radius by ENUMERATING, not from memory** — the audit found all 1110 humanoid sets complete after the dwarf fix (dwarf was the only gap). The LIVE file has only 5 standalone sets (the `as_human_warrior` merge-partial, `as_dwarf_warrior`, creature mounts spider/elephant/chariot); trolls (`as_cave_troll_warrior`/`as_hill_troll_warrior`) use `base_set="as_human_warrior"` and inherit dive, so are NOT at risk — a "trolls are next" claim written from memory was corrected by the deep-review's enumeration (RCA `docs/reviews/rca-dwarf-action-parity-2026-06-25.md`).
- **Source:** `tools/patch_dwarf_action_parity.py`, `tools/audit_action_set_parity.py`, `docs/reference/lotrlome-armory-snapshot/README.md`, CHANGELOG 2026-06-25

### The all-races/one-race discriminator has a third branch: all races + INTERMITTENT + only-on-other-machines = build/dependency, not data or engine code

- **Symptom:** every race rendered prone in every UI tableau, on users' machines only, varying
  per launch. The existing discriminator in this file ("one-race-breaks = LOTRLOME data;
  all-races-break = vanilla engine/code") correctly pointed away from race data — but its
  all-races branch says *engine/code*, and the real cause was neither: users were running a current
  `TAOM.dll` against a stale `TAOM.Dependencies.dll`, which carries HarmonyLib itself, so the
  preview patches never applied.
- **Why missed:** the symptom is identical to the documented data failure (bind pose = engine
  default when no animation resolves), so the whole first phase of the investigation went into
  `as_<race>_facegen` coverage, action-set parity and the Armory snapshot. All of it came back
  clean — both audits pass, and the release ships the same race data as the dev machine.
- **Prevent:** before auditing race data for a prone/T-pose report, establish two facts that cost
  minutes: **does it reproduce on the dev machine** (if not, suspect the shipped artifacts, not the
  content), and **is it deterministic per launch** (intermittent rules out static data outright —
  missing XML entries break identically every boot). Only then open `action_sets.xml`.
- **Source:** `docs/reviews/rca-prone-character-tableau-2026-07-31.md`

### An engine type with an EXPLICIT static cctor bakes its whole table on first touch — touch it too early and every value is a sentinel for the rest of the process

`TaleWorlds.MountAndBlade.ActionIndexCache` holds 215 `static readonly` action indices (v1.4.7) filled by an **explicit** static constructor calling `MBAnimation.GetActionCodeWithName`. An explicit cctor means the type is **not** `beforefieldinit`, so ANY static member access — a field read *or* the `Create()` method — forces the entire table to initialise at that instant. Touch it before the engine has loaded action types and all 215 bake to `-1` permanently: the fields are `readonly`, so the cctor never re-runs. Vanilla `CharacterTableau.GetIdleAction()` returns `ActionIndexCache.act_inventory_idle_start`, `SetAction(-1)` is a no-op, and every character in every UI tableau renders in bind pose. Presents as **all races, intermittent per launch, never on the dev machine** — because it is a load-order race, not a data defect.
- **Why missed:** the symptom is identical to the documented missing-facegen data bug, so the investigation spent a day on action-set coverage (both audits pass, release data matches dev). Nothing in a decompiled type's *appearance* distinguishes an explicit cctor from `beforefieldinit`; you have to look for the `static Type()` block and reason about what its dependencies are.
- **Prevent:** before reading any engine static in early lifecycle code, check whether its declaring type has an explicit cctor and what that cctor depends on. Gate the first touch behind a probe on a **different** type (here `MBAnimation`, a struct with no cctor) — never on the type you are protecting. Repair is possible but must never guess: resolve the value live and **round-trip verify** it (`Create(name).GetName() == name`) before writing, because a wrong index written into a vanilla static is a silent corruption strictly worse than the `-1` it replaces. Do not assume field name == lookup key: v1.4.7 has exactly one divergence (`act_raid_jump = Create("act_raid_jump_1")`), found only by diffing all 214 `Create()` call sites against their target fields.
- **Source:** `docs/reviews/rca-prone-character-tableau-2026-07-31.md` (addendum), `Main/Features/HeroRace/ActionIndexCacheRepair.cs`
- **Corrected 2026-10-01 (#700):** `ActionIndexCache` is `beforefieldinit` (reflection on the installed v1.5.3
  DLL), so the "explicit cctor" premise above is wrong: ILSpy's C# view prints a `static Type()` block for a
  `beforefieldinit` type too. Read the flag from IL (`ilspycmd -il`) or `Type.Attributes`, never from the C#
  view. A `beforefieldinit` initialiser may run at or before the first static field access, so a gate on
  another type only reports readiness; it cannot keep the type uninitialised.

### A repair must be wired to the code that READS the corrupted value, not to the code you happen to own

The first cut of the `ActionIndexCache` repair retried from `CharacterSpawnerService.InitWithCharacter` — a TAOM-owned path that resolves its actions with live `Create()` calls and therefore **never reads the poisoned statics at all**, and which `CharacterSpawner_InitWithCharacter_Patch` skips entirely for race 0. The consumers that do read them (`CharacterTableau.GetIdleAction`, `BasicCharacterTableau`) had no backstop, so on a machine where the early attempt deferred, the fault would persist for the whole session — including for human characters, the case players actually reported.
- **Why missed:** "call it from our own service" is the reflex, and that service was already instrumented so it felt like the natural host. The reviewer question that catches it is not *"does the repair run?"* but *"which code reads the broken value, and is the repair upstream of that read on every path?"*
- **Prevent:** for any repair/patch of shared engine state, enumerate the READERS first (decompile them), then place the fix upstream of each. Prefer a **prefix on the reading method** — it runs before the body, so the same invocation consumes the corrected value and already-constructed state self-corrects on its next refresh. Check explicitly whether your own patch gates out any case (here `race <= 0`) that the readers do not.
- **Source:** `docs/reviews/rca-prone-character-tableau-2026-07-31.md` addendum F2
- **Recurred:** 2026-10-01 (#700). `BasicCharacterTableau`, named above as a reader with no
  backstop, was never wired: F2 covered only the `CharacterTableau` patches, and no issue tracked
  the rest. The Load Game preview renders on the cold main menu, before the game-init repair, so
  once v1.5.3 poisoned the statics on most launches every save preview showed the rider in bind
  pose beside a standing mount. A reader that a review or lesson names but the fix leaves
  uncovered gets wired, or gets an issue, in the same change. Fixed by the repair call in the
  Patch55 prefix, pinned by `HeroRaceWiringTests`.

### A clip reused on an action vanilla loops must loop too, or the screen falls to bind pose (2026-10-02)

The hill troll's action set reused its Fab idles (5.4 s and 4.57 s one-shots) for the inventory, conversation and
cheer codes. Vanilla's clips behind those codes are `cyclic` or continue into one that is, and the party screen,
encyclopedia, map conversation and victory logic set the action once. When the troll clip ended nothing followed,
and about five seconds in the troll lay flat in bind pose. Battles hid it, because the mission re-issues stand idles
and vanilla's own `troop_stand_*` clips are one-shots.
- **Why missed:** the bind checked that each code resolves to a clip that exists, not that the clip keeps playing
  the way the replaced clip did. A clip's loop and continue-to live in its `AnimationClip` definition (the `_anm.tpac`
  or `animation_clips.tpac`), which no action-set audit reads. The gap was even written down as an OPEN item and
  waited a week for a player report.
- **Prevent:** when a clip replaces a vanilla clip for an action code, copy the vanilla clip's `cyclic` flag and
  `ContinueWithAction` too (read both with `TpacTool`'s `AnimationClip`), and look at every screen, conversation or
  cheer code for at least one clip length in game before calling the bind done.
- **Source:** `docs/features/troll-race.md` Track 1, "The party-screen bind pose, the reused idles made cyclic".

### A VALID action set is not a posed character — check the clip, not the handle

- **Symptom:** every diagnostic written for the prone-tableau bug stopped at `MBActionSet.IsValid`,
  and every one passed. But `CharacterTableau.GetIdleAction()` poses the doll with
  `act_inventory_idle_start`, and TAOM's Patch2 injects `as_<race>_warrior` — which for uruk is a
  **zero-action stub** inheriting via `base_set="as_human_warrior"`. This file already records that
  the engine does NOT fall through `base_set` for `act_inventory_*`. A set can therefore resolve
  valid and still bind no clip, `SetAction` becomes a no-op, and the skeleton stays in bind pose.
- **Why missed:** `IsValid` only means the set index is ≥ 0. It says nothing about whether the
  requested action has an animation in that set, which is the thing that actually moves the
  skeleton.
- **Prevent:** when diagnosing a pose failure, resolve the animation with
  `MBActionSet.GetAnimationName(in ActionIndexCache)` and treat an empty result as the failure — an
  action *index* existing globally (e.g. `idleStartIdx=4008`) is unrelated to that set binding a
  clip to it. Note also that `CharacterTableau` / `CharacterSpawner` / `BodyGeneratorView` live in
  `Modules/Native/bin/Win64_Shipping_Client/TaleWorlds.MountAndBlade.View.dll`, which is **absent
  from the `E:\Decompiled_Bannerlord` dump** — decompile that DLL directly with `ilspycmd`.
- **Guard the index first (a second way `GetAnimationName` returns garbage, 2026-10-13).** `IMBActionSet.GetAnimationName` with `ActionIndex` -1 reads outside its table, so the Prevent step above must never pass an unbound `ActionIndexCache`. This is a second cause beside the poisoned-static case in "An engine type with an EXPLICIT static cctor ..." above, which returns a garbage name for a valid index. yotthani's DualWield probe asked for an idle horse's channel-0 action (-1: an idle horse has none) once a second; the engine's lookup is unchecked (`TaleWorlds.Native` 1.5.5: `+0x58fde0` returns the dword before the table, `+0x6DF93F` indexes with it), giving a garbage name on most battle starts and an access violation on the others (5 crashes in 12 starts of one test preset). (yotthani, `yotthani/bannerlord` commit `fc45bc48`, 2026-10-13, v1.5.5, native disassembly plus a first-chance fault record in an unattended run; TAOM has not re-checked the two offsets.) TAOM's `TableauDiagnostics.cs` already guards it (`action.Index < 0` at lines 270 and 287); keep that guard when touching those helpers.
- **Source:** `docs/reviews/rca-prone-character-tableau-2026-07-31.md`

### A character's meshes live on the SKELETON, not on the entity's MetaMesh components

`AgentVisuals` attaches skin and armour through `_data.AgentVisuals.GetSkeleton()`, so
`GameEntity.MultiMeshComponentCount` / `GetMetaMesh(i)` return **0 / nothing** for a character
tableau or agent. To enumerate what a character actually draws, use
`entity.Skeleton.GetAllMeshes()` (`IEnumerable<Mesh>`), then `Mesh.GetMaterial()` →
`Material.Name` / `GetShader().Name` / `GetShaderFlags()` / `GetTextureWithSlot(0).Name`, plus
`Mesh.Color` / `Color2` (which is where `AddTeamColorToMesh` writes).

- **Why missed:** the entity-component API is the obvious one and compiles fine; it simply returns
  an empty set here. A render census built on it reported `metaMeshCount=0` for **every** character —
  including `main_hero` and a troop known to render correctly — and that only surfaced in-game.
- **Prevent:** always include a **known-good control** in any census or dump, and treat "the control
  returned nothing" as an instrument fault rather than a finding. Zero for everything is never data.
- **Note:** `MBTextureType` is not visible from `Main`'s reference set; use
  `Material.GetTextureWithSlot(0)` (slot 0 == `DiffuseMap`) instead of `GetTexture(MBTextureType.DiffuseMap)`.
- **Source:** #389 / `docs/reviews/rca-isengard-black-tableau-2026-08-06.md`

### Verify an engine action's TYPE and its other drivers, not just that it resolves

`ActionIndexCache` + `AnyUnresolved()` answer "is this name real". They cannot answer "what does the
engine DO when this action is active" or "who else fires it". Before binding any action to a behaviour
tree, establish three things: its `action_types.xml` **type**; whether the creature's `monster_usage`
set names it in a **verb slot or table** (which means the engine fires it too); and whether the engine
**branches on that type** anywhere (`ActionCodeType`, `AgentActionFlag`, `IsInBeingStruckAction`).

- **Why missed:** the war ram's attack clip was chosen for how it reads and verified only for
  existence. It was got wrong TWICE, the second time while fixing the first, which is the reason this
  is a rule and not a note.
  1. `act_horse_rear` is typed `actt_rear` (`ActionCodeType.Rear = 47`). The inherited `horse` usage set
     declares `rear_action="act_horse_rear"`, so the engine fires it on every damaged mount, and
     `Agent.Mount` refuses a mount whose channel-0 type is `Rear`. The mount would go unmountable
     mid-fight.
  2. The replacement `act_horse_strike_front` plays the horse's hit reactions (`horse_hit_from_front`/
     `_back`): the creature flinches as though hit while you emit damage. **Corrected 2026-09-18:** its
     type `actt_mount_strike` (`ActionCodeType.MountStrike = 52`) is NOT read as being struck;
     `Agent.IsInBeingStruckAction` tests `MBMath.IsBetween(type, 48, 52)`, which is half-open, so it reads 48 to 51 (`StrikeLight` .. `StrikeKnockBack`) as being struck and NOT `MountStrike` (52).
- **The fact underneath both:** **the vanilla horse rig's only attack clip is the kick.** They deal damage by
  charge collision, so `monster_usage_strikes` is the mount's hit-REACTION table, not an attack table.
  The horse rig's only genuinely offensive action is `act_horse_kick` (`actt_kick`,
  `ActionCodeType.Kick = 28`). If you need a creature on the horse rig to attack with anything other
  than a kick, the clip does not exist and must be authored.
- **Prevent:** this risk is specific to a mount that **inherits a vanilla `monster_usage`**. A creature
  with a bespoke usage set owns its whole `act_<creature>_*` vocabulary, so nothing else fires it; a
  reskin SHARES the vocabulary with the engine, and "our code never fires this" stops implying "nothing
  fires this". When reviewing a reskin, grep the inherited usage set for every action the feature binds
  and treat any hit as engine-driven. Check the candidate's `ActionCodeType` against the engine's
  classification bands before binding it. Collapse spare profile slots onto the creature's own attack
  rather than parking them on unrelated real actions, or you silently widen an "am I busy" check.
- **Generalises:** a reskin inherits the donor's BEHAVIOUR, not just its animations. The property that
  makes it cheap is the same one that couples it.
- **Source:** #515 / `docs/reviews/rca-war-ram-2026-08-28.md`

### A loose `Assets/` definition and a cooked `AssetPackages/` entry must not both claim one asset name with a reachable source

Absorbing the warg from `Alliance.Wargs` on 2026-08-28 produced a startup crash that took three
attempts to shape correctly. The mechanism generalises to every creature absorbed from another module.

The warg tpacs were imported and cooked in an editor module called `Alliance.Editor`, which exists in
no install, and that name is baked into each tpac as the asset's **source** path. In game this shows
as a modal `RGL WARNING: Unable to locate source file .../Warg_skin_n.png of texture Warg_skin_n to
compile`.

The tempting fix is to make the pointer resolve: `Alliance.Editor` and `LOTRLOME_Armory` are both
exactly 15 characters, so an in-place byte substitution preserves every offset in the container, and
the 111 real source files can simply be copied in. Doing that **crashes the game on startup**:

```
rglAsset_package_item_texture validate_rdc : Warg_skin_d
Compiled image Warg_skin_d(B8G8R8->DXT1)(2048x2048->2048x2048)
rglAsset_manager::signal_package_item_change - Warg_skin_d
Assertion Failed!  rglIntrusive_ptr.h:151  Expression: px != nullptr
```

A loose asset definition whose source is **missing** is harmless: the engine warns and moves on. Make
that source **reachable** and the warning becomes a real compile, of a texture the cooked pack has
already registered under the same name. The package-item swap mid-startup then dereferences null.

Dangling is safe. Cooked-only is safe. Both, resolvable, crashes. The elephant never hit this because
its loose stubs carry a bare texture name (`t_creature_elephant_a1_d`) with no `$BASE/Modules/...`
source path, so nothing can trigger the recompile; the warg stubs are the same 466 to 553 bytes but
carry a full path, which is the whole difference.

**What to do instead.** Keep the cooked pack, keep `AssetSources/` for re-baking in the Kit, and do
not ship a loose `Assets/` tree for that creature. Note the two-sided cost of removing it: `Assets/`
is what the Modding Kit asset browser reads, so the creature disappears from the editor. That is
acceptable when the sources are present to re-bake from, and it is not acceptable to leave the loose
tpacs in place just to keep the browser populated.

When re-baking, do not leave newly cooked loose tpacs beside the old pack: that reproduces the same
duplicate-registration crash. Cook into the pack, or move the old pack aside for the bake.

Full record: [lotrlome-warg-changes.md](../../reference/lotrlome-warg-changes.md) section 10.


### A tpac item's checksum goes stale the moment you add a value, so guid substitution is safe and setting an empty field is not

> **CORRECTED 2026-08-31, and the correction matters more than the original.** The claim below that
> the item checksum is what defeated the Owner Skeleton patch was never demonstrated, and two things
> found since explain those failures without it. First, the Owner Skeleton guid sits at metadata
> offset **21**, not 20; the patch script was writing one byte early, into the wrong field. Second,
> two later attempts that rebuilt a whole rig tpac were blamed on the checksum and were actually
> caused by the writer zeroing the file header's TOC-size field (see the next lesson). Guid-for-guid
> substitution remains proven safe: 170 references, then another 33, both surviving reload. Whether
> the checksum is validated at all is now **unknown**, not established. Treat the rule below as
> "prefer the Kit for content changes", not as a measured fact about checksums.


Absorbing the warg on 2026-08-28 needed two binary repairs to its copied animation assets. One
worked, one silently did nothing, and the difference is a field it is easy to walk straight past.

A tpac item is laid out as `type_guid | item_guid | version | name | meta_size | metadata |
**checksum(8)** | segments | dependencies`. A skeleton animation's metadata is
`int32(1) | GUID_A(16) | GUID_B(16) | trailer(13)`, where GUID_B is the Owner Skeleton.

**Substituting one guid for another is safe.** Repointing 170 references from a donor module's asset
ids to the re-imported ones worked, held across a Kit reload, and fixed 65 clip bindings. The item is
otherwise unchanged, so its existing checksum stays consistent with its content.

**Writing a value into a field that was zero is not.** Setting the Owner Skeleton is a real content
change, so the checksum must be recomputed. Skipping it does not error: the Kit reads the item,
finds the checksum inconsistent, and shows the field as still unset. The maintainer had to set all 48
by hand. Proof, from diffing a hand-set file against the patched one:

```
rider_warg_dash_geo.tpac   11565 -> 11565 bytes   checksum 1347615467139852255 -> -3110447808552502235
```

Same size, different checksum. The algorithm is not known here, so this class of edit belongs in the
Kit, full stop.

**The verification failure is the reusable part.** The patch was checked by re-reading the bytes that
had just been written, which only proves the write happened. It says nothing about whether the
consumer will accept them. For a binary format with any integrity field, verification means a
round trip through the real consumer, or a diff against an artefact that consumer produced.

**What automation can still do** is decide *which* value belongs where, which is the part a human gets
wrong. The 56 source FBX split 34 to `skeleton_warg` and 22 to `human_skeleton`, derived from the
bones present in each file and confirmed independently by the action sets. That caught
`Warg_AnimRider_Idle.fbx`, which is rigged to the human skeleton despite its `Warg_` prefix and would
have been mis-assigned by anyone going off filenames.

Related trap from the same absorption: a `_geo`'s two items (the `.fbx` and the skeleton animation
`<rig>_notused|<clip>`) **are not in a stable order**. The Kit writes the `.fbx` first on import and
the skeleton animation first after a save. Keying a guid map on item 0 therefore mapped the wrong one
and broke 17 correctly-wired clips. Match items by name. And once a pass has written a wrong value,
restore from backup and redo rather than patching the patch: the second pass has nothing to match
because the value it needed is already gone.

Full record: [lotrlome-warg-changes.md](../../reference/lotrlome-warg-changes.md) section 11.
Tool: `tools/remap_creature_asset_guids.py`.


### An FBX re-import restores only the materials the FBX carries, and the editor-assigned ones vanish silently

Absorbing the warg into `LOTRLOME_Armory` on 2026-08-28 ended with a creature that had every XML row,
every material asset, every animation clip and all its Owner Skeletons correct, and that still did
not appear in battle or on the campaign map. It also had a second symptom which read as unrelated:
the three colour variants (`warg_brown`, `warg_dark`, `warg_albino`) all rendered brown.

One defect caused both. **The re-imported rig bound 3 materials where the donor bound 7.**
`Warg_Rig_V5.fbx` carries exactly three material slots (`warg_skin`, `warg_fur`,
`orc_rider_saddle`) for five meshes. The other four (`warg_fur_lod`, `warg_fur_2`, `warg_fur_3`,
`warg_fur_3_lod`) had been assigned by hand in the donor's editor and existed only inside its
compiled tpac. The Kit imported what the FBX held, which is all it can do, and reported nothing
wrong because from its point of view nothing was.

```
                              AFTER RE-IMPORT      DONOR
warg_low_fur               -> warg_fur x4          warg_fur x4 + warg_fur_lod x4
warg_low_fur_with_saddle   -> warg_fur x4          warg_fur x4 + warg_fur_lod x4
warg_low_fur_with_saddle_2 -> warg_fur x4          warg_fur x4 + warg_fur_2 x4
warg_low_fur_with_saddle_3 -> warg_fur x4          warg_fur x4 + warg_fur_3 + warg_fur_3_lod x3
orc_rider_saddle           -> byte-identical to the donor
```

`orc_rider_saddle` coming back byte-identical is the control: the import is faithful, so what
diverged is exactly the part the FBX never carried.

**Why the two symptoms look unrelated and are not.** The colour of a warg variant lives in its fur
mesh's own material, not in the item XML, so every variant bound to plain `warg_fur` is brown. And
the missing bindings appear four times each, one per LOD level, which fits a creature that renders
in a close-up UI preview and is absent in the world where it is drawn at a lower LOD. **A missing
material binding does not present as a missing material. It presents as the wrong colour, or as
nothing at all.**

**It cannot be repaired outside the Kit**, for the reason already recorded above for the Owner
Skeleton. Adding a binding changes the item's metadata length (1,317 bytes against 1,349 on the dark
variant), so there is no slot to overwrite: it is an insert, not a guid substitution, the 8-byte
checksum goes stale, and the edit is discarded without complaint.

**The detection method, since no tool in this repo checks it.** Index every item guid in both trees,
then for each mesh item scan its byte range for 16-byte sequences that resolve to a material item,
and compare the sets per mesh. `validate_mesh_refs.py` does not do this, and neither does
`verify_mount_assets.py`.

**The debugging lesson is separate and worth more.** Before this was found, the cause was confidently
attributed to the warg never having been cooked into `EmAssetPackages`, resting on a correlation
across six creatures: four cooked ones rendered, two uncooked ones did not. The failing side had a
sample of two, and one of them, the war ram, had never actually been checked. It renders. **Do not
build a cause on the half of a correlation you have not verified**, especially when that half is
what makes the pattern look clean.

Full record: [lotrlome-warg-changes.md](../../reference/lotrlome-warg-changes.md) section 12.
Checklist row: [creature-mount-authoring.md](../../ai-includes/creature-mount-authoring.md) #7.


### A tpac's header carries the TOC size, and a rebuild that zeroes it makes the engine read the table of contents as vertex data

Restoring a creature's skeleton physics data needed the rig tpac re-serialised. Two attempts did
that and both ended with the engine asserting during asset load:

```
Loading packages $BASE/Modules/LOTRLOME_Armory/Assets...
Assertion Failed!
C:\BuildAgent\work\mb3\TaleWorlds.Shared\Source\Base\FairyTale.Library\rglBuffer.cpp:899
Expression: (rglMath::nearly_equals(vector->w, 1.0f)) && "Potential read/write miss match for rglVec3"
```

The first attempt was blamed on a rewritten item guid, the second on the item checksum. Both were
wrong. The defect was in `tools/tpac_skeleton_inject.py`, in one expression:

```python
header = struct.pack('<II', MAGIC, 2) + pkg + struct.pack('<III', len(out_items), 0, 0)
```

`parse_items` reads magic, version, package guid and item count, then **skips the 8 bytes at offset
28..35**, and the writer hardcoded them to zero. Those bytes are the **TOC size**, and the engine
derives `data_start = 36 + toc_size` from them. Measured on 250 shipped tpacs across Native,
SandBox, LOTRLOME_Armory and Alliance.Wargs: `header_tail == sum(len(item.toc))` in 250 of 250, and
the first segment's data offset is always exactly `36 + tail`. Of 6,107 tpacs on disk, every one is
version 2 and exactly one has a zero there, a legitimate 0-item file.

With the field zeroed the engine believes the data section starts at offset 36, which is where the
TOC begins. It then reads guids and length-prefixed name strings as `rglVec3`, and the `w` component
is not 1.0. The assert is the engine noticing precisely that.

**The test that would have caught it in seconds, and is now the gate before any tpac surgery:**

```
parse the file, re-serialise it with NO modifications, compare byte for byte with the original
```

Run against the warg rig it differed in exactly two bytes, at offsets 28 and 29, because
`12102 = 0x2F46` fits in two. Everything else round-tripped perfectly: item TOCs, the 69-byte
segment descriptors, the `UnknownDependences` block, blob order, blob bytes, total length. After the
fix the identity rebuild is byte-identical on the warg rig, the donor rig, the war ram and the
chariot.

**The reusable rule.** Before trusting a binary rewriter, make it reproduce its input exactly. A
dry run that prints plausible numbers proves the script ran, not that the format survived. Any field
the parser skips is a field the writer will invent, and the fields a parser skips are exactly the
ones nobody has understood yet.

**A second lesson, about attribution.** Both crashes were reported as caused by the change, and the
first was not: the editor asserted at 20:05 on pristine files and the first patch landed at 20:14.
The signal split by launcher mode rather than by file contents, three editor-mode runs asserting and
three full-game runs of the same assets loading cleanly, one of them running through to MapScreen.
**Establish that a failure signal is absent before the change before treating its presence after the
change as proof.** Check the log timestamp against the edit timestamp.

**Confirmed in game 2026-08-31, against the analysis.** Restoring the skeleton's bodies and
constraints made the creature render on the campaign map. A twelve-agent audit had refuted that
hypothesis using three controls: a vanilla `usage='other'` mount that renders, vanilla map-icon
skeletons with zero bodies and zero joints that render, and the fact that `BoneBodyPartType` has no
managed rendering consumer. All three were sound-looking and none generalised. **A refutation by
analogy to a different asset is weaker than one cheap empirical test.** When the test is a game
launch and the analysis is a dozen agents, run the test first.

Tools: `tools/tpac_skeleton_swap.py` (transplant a Skeleton item from a known-good compile),
`tools/tpac_skeleton_dump.py` (bones, bodies, constraints).
Record: [lotrlome-warg-changes.md](../../reference/lotrlome-warg-changes.md) section 13.


---

### The Kit stores an FBX's bone locals verbatim and yaws the root 180 degrees; author on the engine's frames

**2026-09-17/18, cave troll clips.** A Fab creature's 52 clips retargeted onto `human_skeleton` looked right in
Blender and folded the troll at every joint in the Kit. Instead of trying export settings, the compiled
master was read back with TpacTool and compared bone by bone with the FBX and with the engine rest frames.
Import 1: every child bone's stored rotation equalled the FBX's local rotation to 0.0 degrees, and the
FBX rig (TpacTool's `FixBoneForBlender` export) had frames 90 to 180 degrees off the engine's. Import 2,
on a rig built from the engine's own rest frames: children engine-exact, pelvis 176 degrees off. Import 3,
with the armature node turned 180 degrees to cancel that: pelvis right, character facing away, because
the node transform rides in as well (the package carries a `Geometry <file>.fbx` item). Import 4, node at
identity and the character turned 180 degrees in the keyed pose: correct.

**Addendum (same day, Artem).** The Kit stores the root position track relative to frame 0, and every vanilla
master opens on a rest frame (run: 0.6 deg from rest, root (0,0,0)) with its clip starting at `Source1 = 1`.
A clip opening on a posed frame loses its pelvis offset: the hunched troll stood 9 cm too high, legs posed for
a lower hip, feet skating. The exporter now keys frame 0 as rest (root turned like the clip) and poses from
frame 1, and the export check asserts frame 0 reads 0 deg. Vanilla walk/run carry one root track (pelvis bob,
no travel) and no pelvis position track; the UE pack had two (root travel + pelvis), and dropping the root's
travel reproduces vanilla's layout. The reimport that followed measured two Kit facts: a reimport keeps the
master's GUID (51 of 52), so GUID-linked clips survive and only `Source2` follows the new Duration; and a package
the Kit had also given a junk Skeleton item came back with no animation ("assigned skeleton animation not
found" on the clip). `gen_troll_anim_clips.ps1 -Verify` is the gate after every reimport.


**Rule.** The rig you author on must have the engine's bone frames (`matrix_local` == accumulated
`RestFrame`, transposed), the armature node stays at identity, and a 180 degree world-Z turn goes into
the pose. `tools/blender/retarget_mannequin_to_human.py --engine-skeleton` does all three and asserts the
frames. The two facts are the answer to the war ram's open question in
`docs/reference/bannerlord-skeleton-authoring.md`: reconstruction + `primary_bone_axis='X'` mangled because
X re-expresses the frames the reconstruction had made exact.

**Why the Blender preview cannot catch it.** Skinning is roll-independent, rotations are not: a mesh bound
to wrong frames deforms perfectly. The check that does catch it without the Kit is to re-import the
exported FBX and measure each bone's local rotation against the engine rest local (the tool reports it):
vanilla masters sit at 0 to 12 degrees at their bind frame, the folded export averaged 75 with 13 bones
over 60, the correct one 28 with three (bent thighs, forward head on a horizontal neck, the wrist).

### The Kit stores bone tracks in FBX node order and the engine reads the skeleton's list order

**Context (2026-09-18, the war ram).** The troll procedure, run on `horse_skeleton`, stood the ram on its head
with its hind legs in the air while the pelvis and spine were right. Read-back of the compiled master against
two vanilla horse masters (`anim_horse_stand_4`, `horse_dash_forward`) showed the cause: the Kit writes a
master's bone tracks in FBX node order (Blender exports depth-first) and never remaps them by name; the engine
reads slot i as bone i of the skeleton's own list; `horse_skeleton` lists the rear legs and tail before the
neck. Slots 16 to 31 were scrambled: the neck played the tail, the hind legs the neck. `human_skeleton`'s
list IS depth-first, which is why the troll measurement said "verbatim" and saw nothing.

**Why it was invisible for a month.** TaleWorlds' own horse FBX hangs `horseneck1` off `horsetail3`; the
August work read that as a rig error and "fixed" it, which moved the neck's tracks into other bones' slots.
The one hierarchy that looked wrong was the one that kept the order right.

**Rule.** A measurement made on one skeleton proves the rule for that skeleton's coincidences too. On EVERY
new skeleton, read the compiled master back and check slot i against file-order bone i at frame 0 before
trusting the viewer. When the list order is not a depth-first walk of the hierarchy, export from a hierarchy
that makes it one, node locals kept engine-parent-relative (`transfer_clip_to_engine_rig.py`,
`order_parents`). And keep the FBX take name stable: it is the master's name, and a reimport keeps the
master's GUID only while the name matches (a Blender `.001` collision created `act_war_ram_butt.001`, a new
GUID, an empty skeleton and an orphaned clip).

### Re-skinning a mesh: the Kit keeps 4 influences, and three QA setups that measured nothing

**2026-09-18, LOME cave troll set.** The shipping skins had 115 un-normalised and 9 over-4-influence vertices
on the body and 1,836 un-normalised on the head. The Kit keeps the 4 strongest influences and renormalises,
so Blender's preview of such a mesh was never what the engine played. `tools/blender/reskin_to_human_skeleton.py`
transfers TaleWorlds' weights from the vanilla body parts (nearest surface), limits to 4, normalises, smooths
once, and applies role rules found by measurement: helmet rigid head, body-armour gorget on spine2 (not the
neck), the head's eye and mouth parts rigid head, bracers kept (already clean). Result at TaleWorlds' bar:
body shoulder p99 stretch 1.73 (donor 1.52, old 2.40), head neck 1.12 (donor 1.24, old 2.92).

**Three QA setups produced numbers that meant nothing, in order:** (1) a re-imported clip FBX as the QA rig:
Blender rebuilds that armature's REST from a posed frame, so every bind to it is garbage (the Kit never
reads FBX rests, which is why the same file plays fine there); build the QA rig from the engine JSON instead.
(2) The retargeted walk frame as the test pose: too harsh even for TaleWorlds' body (p99 1.70, max 4.2), so it
cannot separate weights from pose; use single-joint bends with the donor measured alongside. (3) A donor
left posed while transferring: nearest-surface mapping then swaps left and right calves. Also: FBX-imported
meshes carry a compensating parent-inverse, so their world matrix is identity and their coordinates are the
FixBone WORLD space (facing -Y); unparenting keeps that, and only a 180 degree turn puts them on the engine rig.

**Rule.** Judge skinning by edge stretch under standard bends with the donor as the bar, on a rig whose rest
you built yourself, with everything at rest during the transfer. A metric that reads 1.000 on every mesh is
a bind that did not evaluate, not a perfect skin.

### A race's hand mesh needs the 26 hand-pose channels, and a re-framed rig's hand bone cannot align them (2026-09-26)
The human skeleton has no finger bones below finger0, so every grip and fist is 26 shape keys on the LOD0 arm or
hand mesh (uruk, pale uruk, dwarf). KEYForce's hill troll hands had none, so the fingers never closed on the mace.
They were transferred from the pale uruk's hand (the first cut, from the Isengard uruk's arms, tore the wrist seam;
see the seam lesson below): the troll's hand bone points about 50 degrees off its fingers (its re-framing),
so each hand is framed by geometry, and the palm side comes from the thumb, because a flat rest hand (the uruk's)
reads a fingertip-curl test backwards. Copying displacements sheared thick troll fingers flat; Surface Deform turns
them.
- **Why missed:** the head's morph crash made the head the checklist; a missing hand channel does not crash (the
  cave troll has none either), it only looks wrong.
- **Prevent:** a new race's LOD0 hands carry the 26 channels before the art ships (`transfer_hand_morphs.py` from a
  reference race when the art has none); frame by geometry, never by a re-framed bone.
- **Source:** `docs/features/troll-race.md` "Hand pose morphs".

### Take hand channels from a hand mesh, and pin and gate the wrist seam: an arms mesh's channels tear it (2026-09-26)
The first hill troll transfer took the Isengard uruk's `SK_Uruk_Hai_BM_A_Arms`. Its `<side>_hand` weight region ends
mid-forearm, where its channels still move, so the transfer moved the troll's wrist seam (40 open-boundary vertices
that sit on `hill_troll_a_body`) by up to 16% of the channel peak: a torn wrist. Artist hands move their seam under 2%
(the pale uruk's hand 0.9%). The redo took the Gundabad pale uruk's `SK_Pale_Uruk_BM_A_Hand`
(`AssetSources/Race Test/Gundabad/SK_GB_Pale_Uruk_Basemesh_A.fbx`) with `--smooth 6` and pins the seam: every
open-boundary vertex plus every moved vertex beside an unmoved one stays put, and each channel fades in over
`--seam-rings 3` edge rings. A seam gate reads the largest seam offset back from the written keys and refuses
`--apply` above 2% of the largest channel peak; the tool also requires exactly 26 reference channels and a palm
mirror dot of at least 0.5. The live apply at 11:45:28 reported 40 seam vertices, seam max 0.0 against a limit of
0.01035 (peak 0.5175) and a palm mirror dot of 0.993; `audit_fbx_lods.py --diff` showed only
`hill_troll_a_hands: channels 0 -> 26`, and Mike's Kit re-import at 12:01:24 kept the physics and every material
binding. **Correction (tools review, same day):** that seam gate can never fail. It reads the seam after the pin
has given every moving seam vertex weight 0, and only moving vertices are written, so it reads 0.0 for any
reference, the torn one included; "seam max 0.0" is not evidence. The wrist was cleared by the `--preview` renders
and Mike's look in game (lesson below, "A gate that runs after the fix it checks can never fail").
- **Why missed:** nothing measured the vertices the hand mesh shares with the body. A reference's `<side>_hand` weight
  region is not a hand mesh's boundary: on an arms mesh it runs up the forearm, where the channels still move.
- **Prevent:** take hand channels from a HAND mesh; gate the raw seam movement of the smoothed field BEFORE the pin
  (that is what a wrong reference changes), and separately check that the pin held in the written keys; check both
  hands' `--preview` renders with the meshes stitched to the hand visible. The raw gate is a follow-up; today only
  the previews guard against a wrong reference. `python tools/check_race_morph_channels.py` gates the channel counts
  (hill troll and dwarf f1: head, eye and mouth 101 each, hands or arms 26), not their weights.
- **Source:** `tools/blender/transfer_hand_morphs.py` docstring, "THE REFERENCE" and "THE SEAM GATE"; backups
  `hill_troll_a.fbx.bak-handmorphs` (before any hand morph) and `hill_troll_a.fbx.bak-handmorphs-torn`.

### Blender 5.2's `shape_key_add` makes a key at weight 1.0, and the FBX export ships that weight as DeformPercent (2026-09-26)
The torn hand file had a second fault: all 26 channels were written at weight 1.0. `Object.shape_key_add` creates a
key at value 1.0 in Blender 5.2, and the FBX exporter writes a key's weight as its DeformPercent, so the file
re-imported with every pose applied at once (hands up to 9.27 units off rest). The artist files carry every channel
at 0.
- **Why missed:** a key's weight is not part of its shape. The tool wrote each key's positions and name and left
  the value at Blender's default, which is not the artist files' convention.
- **Prevent:** set `.value = 0.0` on every shape key a tool adds, as `transfer_hand_morphs.py` and
  `add_face_morph_channels.py` both do now, and look at a re-import at rest before it ships: a mesh whose keys all
  sit at 0 matches its basis. No gate reads `DeformPercent` yet, and the hill troll's head, eye and mouth channels,
  written before the fix, still sit at 100 (no offsets, so no visible change; a follow-up owes the gate and a
  re-run).
- **Source:** `tools/blender/transfer_hand_morphs.py` `add_channels` docstring; `tools/blender/add_face_morph_channels.py`.

### Size a broad creature from its mesh, not from a scaled human (2026-09-26)
The hill troll's movement capsule (radius 0.82) and its first formation width (1.78 m) were the human's scaled by
height. KEYForce's troll is about twice as broad for its height: 2.43 m across the shoulders at scale 1, 2.7 m in
game, so neighbours stood inside each other. The capsule is now 1.2 (half the measured shoulders, same vertical
extent) and the formation width the measured shoulders times `AgentScale`.
- **Why missed:** the height ratio was the only number measured; width was assumed to follow it.
- **Prevent:** for any creature whose silhouette is not human, measure the LOD0 mesh's width in height bands
  (shoulders, hips) and size the capsule, formation width and reach from those.
- **Source:** `docs/reference/lotrlome-hill-troll-changes.md` `monsters.xml` row; `TrollBruteForceConfig.ShoulderWidthByMonster`.

### A cloned clip record carries its template's sounds and blends, and the editor judges them against the new length (#1541, 2026-11-22)
The spider's four in-place gait twins cloned `elephant_stand_2`, because that record plays in the elephant's own
`none` rows. It is an idle record: sound points at 0.2 and 0.5, a `horse_eating` sound, blends of 0.8 s. On loops
of 0.27 to 0.9 s the Modding Kit refused each twin at load with a "Sound Point Error" dialog. The rule it applies,
read back from the dialog's number: a sound point must be below (Duration - BlendOutPeriod) / Duration.
- **Why missed:** the template was chosen by where its clone would be bound, not by what the record holds. The
  generator set name, master, range, Duration, travel and limits, and nothing printed the fields it left alone.
  The four records passed every offline check, since no tool here knew the editor's rule.
- **Prevent:** take a twin's record from the vanilla pattern, read not assumed: `gait_walkfast` is `horse_walkfast`
  with the same Duration, step points, flags and blends and no clip usage (`Native/AssetPackages/animation_clips.tpac`).
  `tools/gen_elephant_anim_clips.ps1` fails an explicit row whose sound point breaks the rule, and a row states
  `usage`, `step_points` and `sound_code` itself. Before a record is cloned for a clip of another length, print the
  template's StepPoints, SoundCode and both blend periods. A record written again leaves an orphan cache entry
  under its old GUID: move it out with the record.
- **Source:** #1541; `docs/features/spider.md` ("Locomotion generated on its own rig"); `tools/spider_gait.py` (`_twin`).

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/reference/bannerlord-animation-system-map.md](../../reference/bannerlord-animation-system-map.md)
- [docs/reference/doc-lookup.md](../../reference/doc-lookup.md)
- [docs/reference/race-face-and-hand-morphs.md](../../reference/race-face-and-hand-morphs.md)
- [docs/reviews/adopt-yotthani-bannerlord-2026-09-30.md](../adopt-yotthani-bannerlord-2026-09-30.md)
- [docs/reviews/LESSONS-LEARNED.md](../LESSONS-LEARNED.md)
- [docs/reviews/lessons/xslt-moduledata.md](./xslt-moduledata.md)

<!-- backlinks-end -->
### An animation must be authored against the ENGINE skeleton, not a mesh FBX

Skinning uses bind matrices and is roll-independent, so a mesh FBX can carry arbitrary bone
orientations and still deform perfectly in game. Rotations are NOT roll-independent. So "vanilla
animations play correctly on this mesh, therefore its rig is right" is a false inference: it proves
the bone POSITIONS and weights, and says nothing about orientations. An animation authored on that
rig can look flawless in Blender and come out twisted in the engine, and nothing in Blender will ever
show it.

Get the real skeleton with `pwsh tools/dump_engine_skeleton.ps1 -Skeleton horse_skeleton`. For the
war ram it revealed two things no mesh FBX could: the engine parents `horseneck1` to `horsespine3`
(the mesh rig says `horsetail3`), and it has 32 bones with no `_nub_notused` entries.
- **Why missed:** the whole session compared the ram against other FBX files, which are all proxies.
  The engine's own `skeletons.tpac` was never opened until the end. Earlier attempts to read a horse
  skeleton failed on `pack_horse_customrig` and four other packages, and that was taken as "the
  skeleton is unobtainable" rather than "try another package". `skeletons.tpac` parses fine and holds
  every vanilla skeleton.
- **Prevent:** dump the engine skeleton FIRST, before authoring a single keyframe. Full write-up,
  including the rest-frame maths and the ranked dead ends:
  `docs/reference/bannerlord-skeleton-authoring.md`.
- **Source:** war ram #515, 2026-08-29.

### A verification that cannot fail is not a verification

Three separate hypotheses were "refuted" this session by tests that were structurally incapable of
detecting the fault, and two of them were later shown to be real problems.
- Deleting the `_nub_notused` bones in Blender and seeing no pose change proves nothing: the nubs sit
  at the same position as their child with identity rotation, so removing them is a no-op **by
  construction**. It says nothing about a Kit that drops them from a track list.
- Re-parenting `horseneck1` in Blender and seeing no pose change proves nothing either, for the same
  reason, and the engine really does parent it differently.
- Checking a bone's HEAD position cannot detect a rotation about its own origin. Head positions were
  used to "confirm no yaw", and they are blind to exactly that. A whole sweep of head angles rendered
  identically and was nearly accepted as "this bone does nothing"; the real cause was that the
  assigned action was being re-applied at render time and silently overwriting the manual pose.
- Every render for several hours was a SIDE view, which is close to blind to a yaw.
- **Prevent:** before trusting a negative result, ask what the test would show if the hypothesis were
  true. If the answer is "the same thing", the test is worthless. For pose work specifically: render a
  FRONT view, and assert on bone DIRECTION vectors rather than head positions.
- **Source:** war ram #515, 2026-08-29.

### Pick a reference creature that matches the shape of the thing you are building

Two rounds of work went into a 90-degree bone-convention gap measured against the chariot. `as_chariot`
uses `chariot_skeleton`: two horses plus a cart, on its own skeleton asset, whose horse-NAMED bones
are not the horse skeleton. Measured against the warg and the elephant, single-creature mounts with
BT-driven attacks, a creature's animation FBX uses the SAME bone convention as its own mesh FBX
(median 6.79 and 16.83 degrees, i.e. rest-pose differences), not a 90-degree flip.
- **Prevent:** for a creature mount, compare against warg / spider / elephant. Never the chariot.
- **Source:** war ram #515, 2026-08-29.

### A mesh tpac holds bone indices, not bone names, so scanning for bone names is not a skinning test

Restoring the fell warg meant proving whether the Kit had kept the skin weights on import. The test
used was a byte scan of the compiled tpac for the warg's bone names, decompressing every segment
first. It returned zero every time, against a control where the warg's own rig returned `Root_M` 12,
`Head_M` 17, `Hip_R` 8. That was read as "still unskinned" and reported three times across three
separate attempts, each followed by a different theory about why the Kit had dropped the binding.

All three were wrong. The maintainer opened the model viewer, played `as_warg` clips against the fell
warg, and it animated correctly.

**A skinned mesh stores bone INDICES into its skeleton's bone array. The names live in the Skeleton
item.** The warg's rig tpac contains bone names because it *bundles* `skeleton_warg` alongside its
meshes. A mesh that binds to a skeleton living in a different tpac has no reason to carry a single
bone name, and correctly does not.

So the scan was measuring "does this tpac contain a Skeleton item", dressed up as a skinning test,
and every creature that shares an existing skeleton would fail it.

**What to test instead.** The FBX, before it reaches the Kit, where the answer is unambiguous:

```
                 LimbNode  Deformer  Cluster  Skin  BindPose
skinned export     98        1001      490     10      20
unrigged source     0           0        0      0       0
```

Then confirm in the model viewer with an actual animation. The cheap empirical check beat three
rounds of binary analysis, and it beat them in one click.

**The generalisable failure.** A test that returns the same answer for "broken" and for "correct but
structured differently" is not a test. Before trusting a negative result, establish that the check
can distinguish the two, ideally by running it against a known-good example of the *same shape*, not
merely a known-good example. The warg was a bad control precisely because it bundles its skeleton and
the fell warg does not.

### The Modding Kit refusing a duplicate asset name is the protection working, not an obstacle

Sharing an existing skeleton raises an obvious worry: will importing a second FBX that contains the
same armature mint a second `skeleton_warg` and shadow the live one that `as_warg` resolves? The
spider's 2026-06-14 guid collision and recursive native access violation is what that fear is built
on.

Two workarounds were tried. Renaming the exported armature to `skeleton_warg_notused`, following the
convention animation clips use, produced a tpac with no Skeleton item, which looked like success.
Exporting with the real name `Skeleton_Warg` produced this in the editor console:

```
Unable to import skeleton_warg(Skeleton). Item with same name already exists in
Warg_Rig_V5_geo. Asset names are required to be unique within the same module.
```

**That message is the correct outcome.** The Kit enforces per-module name uniqueness itself, skips
the duplicate, imports the meshes, and lets them bind to the skeleton already present. No workaround
is needed and the `_notused` rename is unnecessary for a mesh that shares an existing skeleton. Both
exports produced a working creature; only one of them said so out loud.

Related, and measured on the same job: `primary_bone_axis='Y'` with `secondary_bone_axis='X'` is not
optional on FBX export. At `X`/`Y` the bone *heads* and the bounding box stay correct to 1e-06 while
the *tails* drift 0.575 m, putting `Hip_R` 88% of its reference motion out of place. A gate that
checks head positions or bounding boxes passes the broken file. Check tails.
`tools/blender/harness.py` and `arp_retarget.py` use the correct pair;
**`tools/blender/creature_anim_ops.py` lines 288, 338 and 427 carry `X`/`Y` and are wrong.**

### Texture rules the Modding Kit does not enforce loudly

Three constraints found the hard way while importing 28 inherited textures, none of which produces a
clear error message.

**Dimensions must be divisible by 4, and should be a power of two.** BC block compression works on
4x4 blocks. Eight of the fell warg's maps were 5689x5689, which is odd, so the Kit silently fell back
to uncompressed `R8G8B8A8_UNORM` at **164 MiB each**. Six of them accounted for essentially the whole
940 MB RuntimeDataCache payload for one creature. Nothing warned; the assets simply were not
compressible. At 2048 with DXT5 and mips the same map is 5.33 MiB.

The formula worth remembering: `bytes = width x height x bpp x 4/3`, where the `4/3` is the mip chain
and bpp is 4.0 uncompressed, 1.0 for BC3/DXT5 and BC5, 0.5 for BC1 and BC4. **Halving the dimension
quarters the memory.**

**Palette-mode PNGs compile to single-channel BC4.** Four maps were 8-bit palette, including two
normal maps, and a single-channel normal map is worthless. Re-saving them as RGB fixed it. Note that
a resize pass will silently skip files that are already the target size, so they keep their palette;
the de-palette has to be a separate forced re-encode.

**Uppercase in a texture filename crashed the editor** when the texture was assigned to a material.
Observed by the maintainer across repeated attempts; every one of the 28 inherited files carried
uppercase, and renaming them all to lowercase resolved it. The rule may be narrower than "any
uppercase", because the warg's own shipped `Warg_skin_d` carries a capital W and works, so the
trigger could be the mixed `T_GD_` pattern or a case-only mismatch somewhere in the chain. Lowercase
is safe either way. Worth knowing that mesh names are lowercased automatically on import
(`SK_GD_Fellwarg` becomes `sk_gd_fellwarg`) while texture names keep their case, and that asymmetry
is exactly the shape that produces a lookup miss.

**And when resizing data maps, force the colour management off.** Normal, AO and metallic are data,
not colour. Set `colorspace_settings.name = 'Non-Color'` and the scene view transform to `Standard`
with gamma 1.0 before saving, or Blender applies a filmic transform to the buffer and produces a
creature with subtly wrong lighting that nobody can explain later.

### A mount's clip needs a priority and `enforce_lowerbody`: the Kit's default clip plays in the viewer and not in battle

**Context (2026-09-18, the war ram).** The head-butt played correctly in the Kit viewer and the TAOM log recorded it
firing 1,300 times in a Custom Battle, yet Mike never saw the head drop. The clip carried the Kit's defaults, priority
0 and no flags. At priority 34 it was still not visible (1,005 butts, next battle). Every vanilla horse clip read
(`horse_kick` 34, `horse_rear` 74, even the hit reaction `horse_hit_from_front` at priority 2) carries
`enforce_lowerbody`, and `horse_kick` and the warg's `warg_attack_stand` share priority 34 + `enforce_lowerbody` +
`enforce_all` + blends 0.2 / 0.4; the ram now carries that recipe, in-game result pending.

**Why missed.** The viewer plays a clip alone, with nothing competing for channel 0; a battle is the first place
locomotion does. And the damage count proved nothing: the attack task plays the action and applies damage in the
same tick, so damage lands whether or not the animation survives.

**Rule.** Give a mount's action clip the recipe of the nearest vanilla clip of its kind, read from the tpac (table in
`docs/reference/bannerlord-animation-clip-flags.md`), and judge it in battle, never in the viewer.

### A hand-built tpac package is invisible to the game until the Modding Kit has cooked its RuntimeDataCache entry

**2026-09-17, spider skin variants (#616).** A tool cloned the proven split spider meshes under new
names with a different material: geometry verbatim, names and material GUID rewritten, fresh item,
segment and package GUIDs. Every validator passed, the catalogue parsed the clones, the engine logged
no `Unable to find` and no dependency error, and the inventory tableau drew nothing. Two rounds of
file-level suspicion followed (the item checksum and the per-segment hash, both cracked as xxHash64
seed 0, both recomputed, both irrelevant to the symptom) before a probe package that redefined the
live `sk_spider_forest_c` produced no `Overriding item` line. The client had never registered a
single item from either hand-built package. The August native-commit audit had already settled why:
the shipping client renders from `<module>/RuntimeDataCache/<package GUID>.rdc` and carries no code
to write one; every write string lives in the editor binary. A census made it concrete: of 526
mesh-bearing Armoury packages, the only two without an entry were the hand-built ones. Opening the
Armoury in the Modding Kit and saving cooked the entry and the meshes appeared.

**Rule.** A tpac written or patched outside the Kit is not done until the Kit has saved the module
and `RuntimeDataCache/<package GUID>.rdc` exists for it; check the entry by name before any in-game
test, because the failure mode has no log line and looks exactly like broken bytes. The package
GUID is the key, so a rebuild under a fresh GUID needs a fresh cook. Ship the entry with the module
(the mirror tracks `RuntimeDataCache/`). And when a hand-built package fails, probe the loader before
the bytes: redefine an existing item name in a throwaway package and look for `Overriding item` in
`rgl_log`; its absence means the package was skipped whole, and no amount of byte work will change
that.

**Format facts that came out of it, still true.** Each segment entry carries xxHash64 (seed 0) of its
decompressed payload at offset 56, and the item checksum is xxHash64 over the int64 metadata length
plus the metadata; `tools/tpac_clone_metamesh.py` and its tests carry the reference implementation,
and the Kit's own resave of the clones rewrote the checksums to the same values. The 2026-06-11
byte-patched clips with copied hashes loaded because their packages already had cache entries from
the Kit; that precedent says nothing about hash validation either way.

**Addendum, same evening, the cave troll clips.** TpacTool.Lib's `Package.Save` writes a ZERO item
checksum, and every generated `_anm.tpac` in the Armory carries one (73 warg, 24 spider, 24 chariot,
31 of 33 elephant) while the ram's 6 Kit-authored clips carry real hashes; all of them have `.rdc`
entries and all load, so the entry is the load-bearing half and the hash is hygiene.
`tools/tpac_fix_item_checksums.py` recomputes the field (proven on Kit output first) and
`tools/check_rdc_entries.py` is the entry gate; 925 `_mtl` packages have no entry and render, so the gate
checks `_geo` and `_anm` by default. **Corrected the same day:** the 52 troll masters without an entry were
NOT invisible. The Kit never writes an entry for a skeletal-animation master, and masters play without one:
warg 56 of 56, elephant 31 of 31, chariot 3 of 3 and spider 24 of 26 animation masters have no entry, every one of their clips has one, and all of those creatures animate in game. The gate now recognises a master by its item type (SkeletalAnimation, no Metamesh) and
counts it separately; reading "masters lack entries" as a failure had put a Kit save that could never
satisfy it on the owed list for a day. The same census habit that proved zero checksums harmless (count
the shipping packages that work before calling a difference a defect) would have caught it at once.

### A creature's hit capsules are the Kit's defaults until someone fits them to the mesh
Players reported the war elephant's collision as too small (2026-09-18). A creature has three collision layers: the
Monster's `body_capsule` (what agents bump into), a hit capsule per bone (what blows and missiles strike) and a ragdoll
capsule per bone (the corpse). 41 of the elephant's 60 hit capsules were still the Kit's defaults, thin rods along each
bone with a radius about a ninth of the capsule's length: the neck was 0.03 to 0.05 m wide inside 0.6 m of neck and
only 48% of the skin sat inside any hit capsule. The chariot (57 of 60, 8.8% of its skin hittable) and the spider (40
of 62, 49.9%) carried the same defaults. Fitted to the skinned mesh the three reach 98.2%, 98.0% and 97.2%.
- **Why missed:** the creature renders, animates and takes damage, so nothing looks broken; the Kit shows the capsules
  only in its skeleton editor and no gate reads them. The first answer to "too small" went to the body capsule, a
  different layer, and a doubled radius would have enclosed the howdah's physics floor, the known slide cause.
- **Prevent:** once a creature's skeleton and mesh are final, run `python tools/skeleton_hit_capsules.py show --tpac
  <geo.tpac>` and fit what is still default (`fit`, then `patch --apply`, then a Kit load). Before changing any
  collision, name the layer the complaint is about: bumping is the body capsule, blows passing through are the hit
  capsules, a corpse is the ragdoll.
- **Source:** `docs/reference/bannerlord-skeleton-authoring.md` "Hit capsules", `docs/features/elephant.md` "Collision".

### Fitting a foreign rig onto an engine skeleton: measure the joints first, fit segments only, and never aim a pivot
The Animalia elk and moose (Fab, #646) ship their own quadruped rig. Measured before building: after one uniform scale their legs and spine sit 2 to 11 cm from `horse_skeleton`'s joints, so the mesh can be BENT onto the horse rest by its own weights instead of re-weighted from a donor. The first fit still treated every mapped joint pair as a segment. `horsepelvis` is a pivot 8 cm straight above `horsespine1`, so aiming the pack's pelvis at it swung the hips 90 deg and tore the rump; the elk's short tail was stretched 5 to 6 times into a horse's; the pack's "collarbone" is a midline chest bone, so fitting it to the moose's `horselleg1` swung it 73 deg; and the moose's neck, half a horse's, came out as a horse neck with no hump.
- **Why missed:** every one showed in the fit report (`swing_deg` 90.0 on the pelvis, `stretch` 5.06 and 6.36 on the tail, 2.19 and 73 deg on the moose collarbone, 2.72 on its neck), but the report read as numbers until the side render showed the tear and the tail.
- **Prevent:** read every segment with a swing over about 30 deg or a stretch outside 0.5 to 2 before trusting a fit, and render it. A root or pivot joint goes to the global fit only; a part that must keep its own proportions gets an anchor-only chain (`"stretch": false, "swing": false, "anchor_first_only": true`, and a per-animal profile when only one animal needs it). Its clips must use the same profile as its mesh.
- **Source:** `docs/features/animalia-elk-moose.md` "What the first runs got wrong", `tools/blender/animalia_to_horse_map.json`.

### A mesh bent onto the target's rest needs its clips carried through the fit, not re-aligned to the source's stance
The troll retarget (`retarget_mannequin_to_human.py`) swings each target bone's rest onto the source's rest direction (`S_align`), so the target stands in the source's stance at the source's rest. That suits a human body kept at human proportions. A mesh that was already bent onto the TARGET's rest (the Animalia reskin) would be posed a second time and deform off its rest. `retarget_animalia_to_horse.py` instead carries each pack bone's world-space motion through the rotation the mesh was bent by: `R_t = C . D_s . C^-1 . R_t_rest`, `C` = the engine turn times the fit rotation, so a clip's rest frame is exactly the horse rest.
- **Why missed:** not shipped; caught at design time. The troll tool is the proven path and its docstring presents `S_align` as the method, so reusing it unchanged is the natural mistake.
- **Prevent:** before reusing a retarget, ask what the target mesh's rest is. If the mesh was fitted to the target skeleton, retarget through the same fit (the reskin exports its rotations: `bone_transforms` returns them). Check with a side-by-side render of the retarget and the source clip at the same frames.
- **Source:** `docs/features/animalia-elk-moose.md` "Solution Approach", `tools/blender/retarget_animalia_to_horse.py` docstring.

### A rigid-skull rule keyed on the neck joint's height misses a jaw that hangs below it (2026-09-24)
The cave troll's re-skin (2026-09-18) made a head mesh's vertices rigid on `head` only above the neck joint's height.
A troll's jaw hangs forward at or below that height, so its underside kept the nearest-human-surface weights, the
chest (`spine2`), and the mouth tore open whenever the head moved (Mike's screenshots). The QA passed it: its one
neck bend nodded forward, the chin compressed rather than stretched, and nothing judged compression.
- **Why missed:** the rule was written for a human head, where everything in front of the neck is above it; the
  QA was a set of numbers nobody failed on, and the worst of them (2.05 against the donor's 1.77) read as close.
- **Prevent:** on a creature on a human rig, a head mesh carries only `head` and `neck` weight; the tool asserts it
  and fails its completion flag otherwise. Nod the head both ways in QA, and look at the jaw in the Kit before
  calling a re-skin done.
- **Source:** `docs/features/troll-race.md` "Cave troll jaw fix (2026-09-24)".

### Every animation the Modding Kit imports may name no skeleton: census the masters after each import
The Kit imported all 97 Animalia masters (2026-09-23) with their Skeleton reference EMPTY: the 16 zero bytes before BoneNum and Duration in the SkeletalAnimation metadata. The troll's 52 masters (2026-09-17) and the war ram's re-import (2026-09-18, a `.001` take) came in the same way. Nothing in the Kit or its log says so, every clip still plays in the Kit's viewer, and a master that names no skeleton is not tied to the rig its action set plays it on.
- **Why missed:** each time it was found by reading a master back with TpacTool while chasing something else, and fixed by a one-off patch inside a pack-specific generator (`gen_troll_anim_clips.ps1`, `wire_anim_master_clip.ps1`), so there was no step in the workflow that looked for it.
- **Prevent:** after every animation import, run `powershell.exe -File tools\wire_anim_master_skeletons.ps1 -Masters <Assets folder>` (census: ok / EMPTY / WRONG RIG / OTHER, plus packages with no animation and stray Skeleton copies), then `-Apply` with the Kit closed, which patches EMPTY in place and re-reads each file. It is stage 7 of `docs/ai-includes/quadruped-pack-to-horse-skeleton-workflow.md`.
- **Source:** #646, `docs/features/animalia-elk-moose.md` "Owed" item 1; the troll and ram notes in the headers of `tools/gen_troll_anim_clips.ps1` and `tools/wire_anim_master_clip.ps1`.

### Copy a human's physics onto a Blender-authored rig through the bone frames, never verbatim (2026-09-24)
The dwarf's physics is `human_skeleton`'s byte for byte (28 bodies, 34 joints), and that works because its bones keep
the human's axes. KEYForce's `troll_skeleton_a` runs every bone along +Y instead of +X, rolled 180 to 280 deg off the
human's: a verbatim copy would lay each capsule across its limb and hinge each joint about the wrong axis, and nothing
would say so before a corpse fell wrong in game.
- **Why missed:** not shipped; caught before the copy by measuring both skeletons' bone axes from the rest frames.
  The dwarf precedent reads as "copy the human's", which holds only for a rig with the human's frames.
- **Prevent:** before copying physics between skeletons, compare the local axis the child offsets lie along and the
  rolls; when they differ, use `tools/tpac_skeleton_copy_physics.py`, then check in world space that each joint keeps
  the donor's angle to its bone and each capsule sits at the same fraction along its bone.
- **Source:** `docs/reference/bannerlord-skeleton-authoring.md` "Ragdoll, IK and hit capsules for a humanoid on its
  own skeleton".

### TaleWorlds' own packages store 0 under a rest frame's translation: never multiply rest frames as a raw 4x4 (2026-09-24)
`human.tpac` stores (x, y, z, 0) in each rest frame's translation row, with stray denormals above it; Kit output (the
troll, the dwarf, the elephant) stores 1. `skeleton_hit_capsules.world_matrices` multiplied the raw 4x4, so on
`human.tpac` every parent's position dropped out and the head landed at 0.107 m. It had only ever read Kit output, so
nothing it wrote was wrong.
- **Why missed:** its tests built rest frames with 1 there, and every package it had read came from the Kit.
- **Prevent:** compose rest frames as a rotation plus an offset, or force the fourth column to (0, 0, 0, 1), as
  `world_matrices` does since (a test pins the 0 case). The copy tool's geometry gate (head above pelvis, toes
  ahead of feet) caught it on first contact: give any tool that reads a new source of skeletons such a gate.
- **Source:** `tools/skeleton_hit_capsules.py` `world_matrices`; `check_facing` in `tools/tpac_skeleton_copy_physics.py`.

### A "Kit default" axis is a rig convention: a fixed local x lies across every limb of a +Y rig (2026-09-24)
The hit-capsule fitter fell back to the bone's local x, "the Kit default", wherever a bone's skin was not elongated.
On `troll_skeleton_a`, whose bones run along +Y, that laid the capsules of the left thigh, the calves, the upper arms,
the forearms and the hands exactly 90.0 deg across their limbs; the left thigh covered 83% of its skin, 95% once the
fallback followed the bone.
- **Why missed:** the skeletons it had fitted (elephant, chariot, spider) have mostly elongated skins, so the
  fallback rarely fired, and no check compared a fitted capsule's axis with its bone's direction.
- **Prevent:** take a bone's direction from its child's position along the skeleton's detected bone axis
  (`bone_axis`, `bone_directions`), never from a fixed local axis; after a fit, compare each capsule's axis with its
  bone's. For a humanoid, `--axis bone` pins every capsule to its bone.
- **Source:** `tools/skeleton_hit_capsules.py`; `docs/reference/bannerlord-skeleton-authoring.md`.

### An FBX material name that matches an older Kit material anywhere in the module binds to it silently (2026-09-24)
The Kit binds each imported mesh to the material its FBX names, lowercased, looked up across the whole module. The
new hill troll's FBX named `M_HillTroll_Body_A`, `_Cloth_A`, `_Eye_A` and `_Head_A`; the old hill troll's March
materials `m_hilltroll_*_a` still sit in `Trolls\Hill Troll\textures\`, so the new meshes bound to them and wore
the old textures (the head's showed at the mouth), while the `t_tr_hill_troll_*_a` materials made for the model went
unused. A name with no match warns "Unable to find material"; a name with a stale match warns nothing.
- **Why missed:** the import raised no warning, and the check after it looked at the skeleton, never at which
  material each metamesh names.
- **Prevent:** export with the Kit material's exact name (`export_rig_for_kit.py --material OLD=NEW`,
  `fbx_remap_materials.py` for an existing FBX), and after any import read the material names the metamesh items
  carry against the materials meant for them.
- **Source:** `docs/features/troll-race.md` "Materials (2026-09-24 pm)".

### The Kit makes a named sub-mesh per FBX object `<mesh>.<part>`: never join a head's eyes and mouth into one object (2026-09-24)
A race head needs its parts as separate sub-meshes, each tagged in the Kit: the dwarf's FBX carries
`SM_Dwarf_Basemesh_A1_head`, `_head.eye` and `_head.mouth`, and its package tags them `face_base_mesh`,
`face_eye_mesh` and `face_mouth_mesh`. The hill troll's export joined KEYForce's `head.base`, `head.eyes` and
`head.mouth` into one object, so the Kit split it by material into `head.0` and `head.1`: the mouth, sharing the
head's material, vanished into `head.0` and could not be tagged.
- **Why missed:** the export gate checked bones, weights and slot names, and the one-mesh-per-skin-slot rule was
  read as one OBJECT per slot, when a slot is one metamesh that may hold several named objects.
- **Prevent:** export a head as `<mesh>`, `<mesh>.eye`, `<mesh>.mouth` (`export_rig_for_kit.py --slot` per part),
  and after the import compare the metamesh's sub-mesh names with the dwarf's.
- **Source:** `docs/features/troll-race.md` "Materials (2026-09-24 pm)".

### A fit over a package fitted before keeps most bodies: take the kept capsules too, or the copy undoes the fit (2026-09-24)
`skeleton_hit_capsules.py fit` keeps a body whose existing capsule already covers more of its skin. Run over the hill
troll's package after its first fit, it refit 2 bodies and kept 26, and `tpac_skeleton_copy_physics.py --fit` took
capsules only from refit bodies, so applying it would have written the thin height-scaled copy over 26 fitted hit
capsules. Caught in the dry run's counts ("2 refit, 26 kept") before any write.
- **Why missed:** both tools were first run on a Kit-fresh package, where every body with skin gets refit, so
  "refit" and "sized by the fit" were the same set.
- **Prevent:** the copy takes every body the fit sized (refit, or kept with a real capsule) and falls back to the
  copy only for a kept body without one; re-measure coverage on a scratch copy before applying (99.5% held).
- **Source:** `tools/tpac_skeleton_copy_physics.py` docstring, `test_a_fit_writes_hit_capsules_and_sizes_the_ragdoll_radius`.

### A helper bone carried by the donor's proportions can miss the target's anatomy: check it against the skin (2026-09-24)
The hill troll's grip bones (`r_finger0`, `l_finger0`) were carried from the human hand scaled by the height ratio,
0.19 m from the wrist. A troll's fist hangs far below its wrist: the hand's own skin centres 0.17 to 0.19 m below
that point, and KEYForce put the grips 0.22 m lower (`--offset`).
- **Why missed:** the carry checks only that the bone keeps the donor's frame relative to its parent; nothing
  compared the result with the mesh the bone serves.
- **Prevent:** after carrying a bone that must sit inside the mesh (a grip, a mount point), compare it with the
  centroid of the skin its parent drives, and let the artist place it where proportions differ.
- **Source:** `docs/reference/lotrlome-hill-troll-changes.md`, `tools/tpac_skeleton_copy_physics.py` `--offset`.

### A custom skeleton's bone rolls twist every human clip: the engine plays joint rotations as they are (2026-09-24)
Human clips store each bone's rotation relative to its parent. On `troll_skeleton_a`, whose bones were rolled 180 to
280 deg off the human's, `guard_up_2h` twisted the arms, shoulders and head in the Kit; the dwarf gets away with the
human set because its bones are within about 35 deg. Proportions do not matter, frames do.
- **Why missed:** "keep the artist's frames" was decided on the plan to author troll clips, before anyone checked
  what the inherited human clips (every action the Fab set does not cover) would do on those frames.
- **Prevent:** before binding human clips to a custom skeleton, preview one in the Kit. For a humanoid, re-frame the
  rig to the human's axes on export (`tpac_skeleton_copy_physics.py --reframe`, `export_rig_for_kit.py
  --bone-frames`); positions stay, so the mesh and weights need nothing.
- **Source:** `docs/features/troll-race.md` "Re-framed to the human's axes".

### A rule that re-derives a mapping from the rig can disagree with how the rig was built (2026-09-24)
After the re-frame every troll bone maps from the human by the identity by construction, but re-running the
physics copy re-derived the maps with its axis-child rule: the hands, leaves when re-framed, now had grip children
KEYForce had moved 0.22 m off their axis, so the rule aimed them 24 to 30 deg away and would have turned the wrist
joints. Caught by checking the maps before the write.
- **Why missed:** the rule was right on every rig it had seen; nothing recorded that this rig was built by a
  re-frame, so the tool could not know its own earlier answer.
- **Prevent:** a tool that builds a rig writes a record of it, and the tool that reads the rig later checks against
  that record and uses the construction's answer (`--reframed <record>`) instead of re-deriving it.
- **Source:** `tools/tpac_skeleton_copy_physics.py` `bone_maps(identity=...)`, `--reframed`.

### Map the source's twist helpers: an unmapped forearm twist leaves the whole roll at the wrist (2026-09-24)
The Fab danger run turns the right hand 136 to 178 deg about the forearm, 89 of them on `lowerarm_twist_01_r`. With
the twist bones unmapped, the human `*_foretwist1` stayed at rest and the hand took the whole roll against it: the
hill troll's wrist twisted into a ribbon in the Kit (Mike). Mapped, the wrist carries 82 deg and the forearm 90, the
source's own split.
- **Why missed:** the map was written from the anatomical chain (upper arm, forearm, hand); helpers sit in no
  chain, and the previews render a mid frame where the roll is small.
- **Prevent:** map every helper the source animates to the target's equivalent, and measure the twist per joint
  (swing-twist decomposition) against the source before calling a retarget done.
- **Source:** `tools/blender/retarget_mannequin_to_human.py` `MANNEQUIN_TO_HUMAN`; `docs/features/troll-race.md`
  "Fab clips re-retargeted".

### A UE FBX export can park pelvis height above bind on the root node: an in-place retarget must keep the root's height (2026-09-24)
The Fab export clamps the pelvis at its bind height (1.181 m) and moves any height above it onto the root:
`danger_run_0` holds the pelvis at 1.181 for six frames while the root rises 6.5 cm, `danger_attack_1` 12.9 cm, 21 of
52 clips. Dropping the root with the travel cut the top of every bob and sank the body by the cut on those frames;
the leg IK then put the feet 8 cm under, exactly as asked.
- **Why missed:** "root motion" was read as travel and turn; the height component was never scanned, and the feet
  probe measured the source in world space, where the clamp is invisible, against the target in armature space.
- **Prevent:** scan the source object's Z per frame before retargeting; keep the root's height in the source pose
  (`_root_height_matrix`) and drop only its horizontal travel and yaw.
- **Source:** `tools/blender/retarget_mannequin_to_human.py` `_root_height_matrix`;
  `docs/reference/ue-to-bannerlord-asset-pipeline.md` "The retarget stage".

### Anchor a retarget's foot goals on the source's stance from the target's hip, never on the target's own rest foot (2026-09-24)
The hill troll's bind pose stands its feet 35 cm in front of its hips; the Fab troll's stand 19 cm behind (at
hill-troll scale). Goals built as "the troll's rest ankle plus the Fab ankle's scaled move" kept the troll's stance
and added the Fab's stride, so a forward step asked the leg for 19% more than its length and the IK missed by up to
37 cm. Anchored on the Fab stance from the troll's hip (`_stance_ankle`), the misses fell to 0 to 5 cm and the IK's
corrections from 48 to 89 deg to 5 to 23.
- **Why missed:** the rest-relative anchor is exact for planted feet (no slide) and right when both rests share a
  stance; nobody compared the two bind stances.
- **Prevent:** print both rigs' hip-to-ankle rest vectors (scaled) before wiring an IK; a difference is a stance,
  and the source's stance is the one the animation was made for.
- **Source:** `tools/blender/retarget_mannequin_to_human.py` `_stance_ankle`.

### Take a two-bone IK's bend plane from a rest pole carried by the thigh, never from the retargeted knee (2026-09-24)
The knee's offset from the hip-to-goal line shrinks to nothing as the leg straightens and its direction then flips
frame to frame: `run_to_heavy_attack`'s left thigh and calf jumped 58 and 63 deg in one frame where the source moved
13 and 15, `hit_right1` 28 against 14. The rest knee's forward offset, kept in the thigh's frame and turned with the
retargeted thigh, is a plane that holds; carrying the calf with the thigh's correction before aiming it keeps the
knee a hinge.
- **Why missed:** the IK was judged on the feet, which it fixed, and on mid-frame previews; per-frame rotation
  steps were not compared with the source's until the seam probe ran.
- **Prevent:** after any IK, compare each bone's largest per-frame world rotation step with the source's; a step
  well above the source's is a solver artefact, whatever the still frames show.
- **Source:** `tools/blender/retarget_mannequin_to_human.py` `_knee_pole`, `_leg_ik`.

### A foot's rest pitch is its stance: no swing alignment for feet (2026-09-24)
Both rigs stand flat-footed in bind, but the Fab foot bone points 41 deg down from ankle to ball and the hill troll's
21 (a low ankle and a long foot). Aligned to the Fab's line the troll's toes pitched down and sank 9 to 17 cm while
its ankles held. Delta-only (`NO_ALIGN`), the toes stay where the troll's own rest puts them.
- **Why missed:** alignment was applied to every chain bone alike; a foot was treated as a limb segment rather than
  a stance.
- **Prevent:** measure feet per bone (ankle and toe) against the clip's first frame; a toe that sinks under a held
  ankle is a pitch problem, not a height problem.
- **Source:** `tools/blender/retarget_mannequin_to_human.py` `NO_ALIGN`.

### A clip generator's travel scale is the retarget's stride scale, read from its report, never a ratio picked by hand (2026-09-24)
`gen_troll_anim_clips.ps1 -TravelScale` sizes each loop's displacement; the planted foot slides back by exactly the
factor the retarget scaled the stride (`pelvis_scale` in its report, 1.5578 for the hill troll, the thigh + calf
ratio). The first run used the pelvis height ratio 1.377, 12% short, which would have skated the feet by that much:
the planted foot travels 2.71 m per `combat_walk1` loop against the source's 1.74, ratio 1.558.
- **Why missed:** the two numbers were the same while the retarget scaled by pelvis height; the retarget changed its
  scale and the generator's documented value did not follow.
- **Prevent:** the generator's header names the report field; measure the planted foot's travel per loop in the
  exported clip and divide by the source's before writing clips.
- **Source:** `tools/gen_troll_anim_clips.ps1` header; `docs/features/troll-race.md` "Fab clips re-retargeted".

### Measure an exported clip against its own rest frame: an armature-only FBX re-import has no bind pose (2026-09-24)
Blender re-imports an armature-only FBX with the pose at the export-time current frame as `matrix_local`, so
heights measured against `head_local` were offsets from a mid-clip preview frame: "rest calf 58.8 deg from
vertical" and the first foot numbers were artefacts. The exports open on the engine rest at frame 0 (pelvis
1.6266 m), which is the reference.
- **Why missed:** with a meshed FBX the bind pose survives, and the source clips are measured that way; the exports
  differ only in having no mesh.
- **Prevent:** for an armature-only export, set the frame to the clip's first frame and take rest positions from
  `pose.bones[].head` there, never from `data.bones[].head_local`.
- **Source:** `docs/features/troll-race.md` "Fab clips re-retargeted" (the probes in
  `E:\LOTRAOMAssets\_hill_troll_a_export\review_20260924b\`).

### A re-framed rig matches a clip's bone AXES, not its rest RELATIONS: another rest pose's clips still land each bone at the donor's orientation turned by its parent's rest difference (2026-09-24)
The hill troll's rig was re-framed to the human's bone axes, so human clips bent its joints the right way and the
Fab clips retargeted onto it looked right. But every `human_skeleton` clip (the cave troll's `anim_troll_*`, and
every vanilla action the Fab set does not cover, the engine's melee attacks and blocks among them) put the head 45
to 65 deg up and twisted the wrists 20 deg. A clip stores parent-relative rotations, and the troll's hunched rest
keeps its own relations (spine2 54 deg and neck 45 off the human's, the hand 20), so each bone lands at (parent's
rest difference) x (the human's world orientation).
- **Why missed:** the re-frame was judged on the Fab retarget, which compensates for rest differences, while the
  human `guard_up_2h` preview stayed owed; "clip = relations" was never written against "re-frame = axes".
- **Prevent:** before binding another skeleton's clips to a re-framed rig, print both rigs' rest bone directions and
  orientations per bone; pairs beyond a few degrees mean those clips need a retarget (or the rig needs the donor's
  rest relations, which gives it the donor's posture on those clips). The hill troll takes the retarget route:
  `retarget_mannequin_to_human.py --source-json --source-rig human`.
- **Source:** `docs/features/troll-race.md` "Human clips for the hill troll".

### An action set names AnimationClip definitions, and a master named like a clip can be an empty shell: resolve clip names through animation_clips.tpac (2026-09-24)
`stand_2h`, `ready_slashright_2h` and the rest of `as_human_warrior`'s `animation=` values are AnimationClip names in
`animation_clips.tpac`; their SkeletalAnimation masters carry other names (`stand_right_twohanded`,
`anim_twohanded_slashright_ready`), several clips share one master by sub-range (`blocked_slashright_2h` plays
`anim_twohanded_slashright_unbalanced` backward, 110 to 1), and a master that happens to carry a clip's name can be a
0-frame shell (`jump_loop`). Looking masters up by clip name found one of six.
- **Why missed:** the 2026-06-14 extraction used master names that happened to match, and the cave troll's clips were
  named by us.
- **Prevent:** `read_anim_keyframes_tpac.ps1 -ByClip` resolves clip names through the clips package to the master GUID
  and writes `clips_index.json` (master, Source1, Source2) for `gen_troll_anim_clips.ps1 -CloneByName`.
- **Source:** `tools/read_anim_keyframes_tpac.ps1` header.

### Vanilla masters key sparsely and their Duration is the root track's key count: sample by interpolation and take the length from the last key (2026-09-24)
`anim_kick_stanceswitch_right` keys frames 0 to 182 and then 195 (a hold), `anim_jump_loop` about 100 keys over 600
frames, and its `Duration` reads 5, the number of root position keys. Stepping to the nearest key and trusting
`Duration` would have frozen holds into steps and cut the jump to five frames.
- **Why missed:** the Fab masters are dense (one key per frame) and Kit-written masters store the frame count in
  `Duration`, so both assumptions held on every master seen before.
- **Prevent:** length = last key + 1 over every track; slerp and lerp between the bracketing keys
  (`key_source_from_json`); on a new source, compare keys per bone and the last key time with `Duration` first.
- **Source:** `tools/blender/retarget_mannequin_to_human.py` `key_source_from_json`.

### Blender's FBX importer lands an export's frame 0 on the action's first frame: address frames from `action.frame_range[0]` (2026-09-24)
Our exports carry the rest at frame 0; re-imported, that key sits on Blender frame 1. A probe comparing "frame 0"
with "frame 1" compared the rest with itself and reported every trunk unchanged, and the tool's posture reader made
the same mistake and returned the rest as the posture, so a run meant to change the hunch changed nothing (a pixel
diff of the previews showed a few hundred pixels).
- **Why missed:** `measure_feet_f0.py` already used `frame_range[0]` for the rest; two later probes and the posture
  reader hard-coded 0 and 1.
- **Prevent:** every read of an exported clip takes `f0 = action.frame_range[0]` and addresses frames as `f0 + n`;
  when two runs are expected to differ, pixel-diff the previews before drawing a conclusion.
- **Source:** `posture_from_clip` in `tools/blender/retarget_mannequin_to_human.py`.

### Before calling an action set's inherited clips "rarely played", list the engine's other consumers (2026-09-25)
The hill troll's set left 4,049 codes on human clips, called "rarely played" because the names looked like swimming,
ladders and cutscenes. The engine also plays that set off the battlefield: `CharacterTableau` idles party-screen,
encyclopedia and inventory previews on `act_inventory_idle*`, `ConversationMissionLogic` spawns the two highest-level
troops as map-conversation bodyguards on the `_poses` set, and `AgentVictoryLogic` plays `act_cheer_*` after a won
battle. On a hunched rig each shows the human rest relations (head up, wrists twisted). 49 derived `as_hill_troll_*`
sets also carried 2,376 overrides of their own, all human clips.
- **Why missed:** frequency was judged from code names, not from the engine's callers of the set or the derived sets.
- **Prevent:** before binding a race's set, grep the installed engine for `GetActionSetWithSuffix` and the idle and
  victory actions, list the derived `<race>_*` sets that override, and retarget what those paths play.
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` finding 4.

### A clip reused for another code must carry the flags that code's consumers rely on (2026-09-25)
The hill troll's Fab idles were bound to 172 inventory, conversation, pose and cheer codes. The idles are
priority 1 with no `cyclic` flag; the vanilla clips behind those codes are `cyclic`, some continue into a loop
code, the cheers are priority 64, and the party screen, the map conversation and the victory logic set the
action once, so the reused clip plays five seconds and stops.
- **Why missed:** the reuse was judged by motion (an idle for an idle), not by the clip definition the engine
  reads.
- **Prevent:** before binding one clip to another code, read the code's vanilla clip (flags, priority,
  `ContinueWithAction`) and the consumer that plays it; where they differ, clone the code's own vanilla clip onto
  the reused master, as `gen_troll_anim_clips.ps1 -CloneByName` does.
- **Source:** `docs/reviews/rca-hill-troll-and-loc-sweep-2026-09-25.md` finding 45.

### Compare a tpac skeleton after a Kit re-import by its decompressed segments, not its stored bytes (2026-09-25)
After the Armoury LOD re-import, four of the five skeleton-carrying packages (chariot, hill troll, warg,
`keyforce_dwarf`) looked changed, and the chariot's fitted hit capsules looked lost, because the stored segment
bytes differed. Decompressed, the capsule, body and ragdoll segment was byte-identical in all five, and the bone
segment kept order and parents with rest frames moved by at most 8.6e-5 (FBX round-off). The LZ4 output differs on
every compile, so a stored-byte hash reports a change that is not there, and a restore on that evidence would have
put the old bones under meshes just compiled against the new ones.
- **Why missed:** the first check hashed the segments as stored in the file.
- **Prevent:** compare `read_segment_data` output (`tools/tpac_skeleton_dump.py`); where the bone segment differs,
  parse the rest frames and restore with `tpac_skeleton_swap.py` only past the bind-pose tolerance (axes 1e-3,
  offsets 1e-4 of the rig extent) or on a changed bone order.
- **Source:** `docs/reference/armory-guide.md` "LODs in the FBX sources".

### A race head with no face morph channels crashes the first agent built from it (2026-09-25)
KEYForce's hill troll head, eye and mouth carried no shape keys. The Kit imported them, every Kit look
passed, and the first Custom Battle with a hill troll crashed to desktop at `TaleWorlds.Native.dll`
+0x57070C: the engine's static face morph read a null morph buffer (address 0x168C, row 962, the head's
vertex count), because the Kit gives such a mesh an empty morph record that slips past its null check.
- **Why missed:** the wiring copied the dwarf's skin layout and the face tags, not the dwarf's shape keys;
  the Kit preview never runs a face morph, and no hill troll had spawned in a mission before.
- **Prevent:** a new race head gets the 101 LOD0 channels every working head carries before its first
  battle (`tools/blender/add_face_morph_channels.py` when the art has none); read a native crash's dump
  for the faulting address, which named the mesh by its vertex count here.
- **Source:** `docs/features/troll-race.md` "Face morph channels, the first Custom Battle CTD".

### A melee release bound to a custom clip crashes the first swing (2026-09-25)
The hill troll's generated set bound 32 `act_release_*` and `act_quick_release_*` codes to human clips
retargeted onto its skeleton. Every Kit look passed; the first swing in battle crashed to desktop at
`TaleWorlds.Native.dll` +0x6590B9. The engine's melee attack table has a row per clip only when the clip's
"Blends with animation" box holds its own name (or it fills another clip's row as a generated balance variant);
every retargeted clip had the box empty, so the lookup returned a null row.
- **Why missed:** the pose-blend fact was written down (`troll-race.md`, the clip-flags reference) as "custom
  attack clips cannot drive melee", a visual limit, not as a crash; the retarget batch then took the
  two-handed group by name, releases included, and no gate knew which codes the engine drives itself.
- **Prevent:** release, quick release, blocked and quick blocked codes keep the vanilla clip
  (`bind_hill_troll_action_set.py` rule 0, tested) unless the troll clip is self-keyed (next lesson); guessing
  the scope from crashes took three rounds (swings, then the whole exchange, then the four families once the
  table's builder was read in the disassembly); for a
  native crash that is a hash-map miss, read the key register from the dump and resolve it in game (the
  trace's clip-index scan named the clip in one run).
- **Source:** `docs/features/troll-race.md` "The swing CTD, retargeted melee releases".

### The melee attack table key is the Kit's "Blends with animation" box: self-key a race swing clip, no flag does it (2026-09-26)
The field TpacTool calls `UnknownClipName` is the Modding Kit clip inspector's "Blends with animation" box (editor
name `blends_with_animation_`, +0xD8 in memory). It names a clip, and the engine reads it once, at load, to build
the melee attack table. The clip's own name there self-keys it: a row whose ten slots all point at the clip (vanilla
has 175 such swings, every one with "Blends with action" empty). The name of its balanced twin there
(`release_overswing_2h` names `release_overswing_2h_balanced`) makes the Kit generate, on save, ten FNV-hashed blend
children between the two (`parent_animation_1_`, `parent_animation_2_`, `child_index_`, none of them in the UI),
which fill the row by weapon balance (vanilla: 107 twin-keyed clips, 1,070 children). No clip flag sets it.
`gen_troll_anim_clips.ps1` blanked the box on every clip it cut, so none of the 480 hill troll clips had a row.
Mike self-keyed two swing clips in the Kit at 13:21; `tools/set_clip_balance_name.py` made the same edit to the
other 28 two-handed release and blocked clips at 13:28, and the binder's rule 0 now puts a troll clip on those
codes only when it reads as self-keyed (32 codes, applied 14:13).
- **Why missed:** the field reached us only under TpacTool's placeholder name, which says nothing about its job, and
  the generator blanked it with the two parent names when it cloned vanilla metadata (`gen_troll_anim_clips.ps1`
  lines 270 and 436); the Kit preview never builds the table, so nothing looked wrong until a battle.
- **Prevent:** before a race clip goes on an `act_(quick_)(release|blocked)_*` code, give it its own name in
  "Blends with animation" and an empty "Blends with action" (in the Kit, or `set_clip_balance_name.py --apply`
  then `--check`), and re-run that after every re-cut; never type a vanilla clip's name there or give a race clip a
  vanilla parent name, since a generated child fills a slot of its parent's row and would change every human's
  attack. Read a TpacTool `Unknown*` field's Kit label before deciding what it does.
- **Source:** `docs/features/troll-race.md` "The swing CTD"; `docs/reference/bannerlord-animation-system-map.md`
  section 3; `tools/set_clip_balance_name.py` docstring.
- **Note (2026-09-26, later):** the generator no longer blanks the key. A clone of a keyed vanilla template is
  written self-keyed (`Set-ClipKey`), `-Verify` fails a clip that breaks the rule as `KEY`, and
  `tools/tests/test_gen_troll_anim_clips.py` pins it, so "re-run that after every re-cut" now applies only after an
  Armory reinstall. A re-cut still needs a Kit save for each package's RuntimeDataCache entry, and the binder's rule
  0 and `wire_hill_troll_race.py --check` accept a self-keyed clip only once its RDC stamp matches.

### A gate that runs after the fix it checks can never fail (2026-09-26)
`transfer_hand_morphs.py` pins the wrist seam (every seam vertex that moves gets weight 0, and only moving vertices
are written), then its seam gate reads the seam back from the written keys. Every seam vertex is either unwritten
or written at weight 0, so the gate reads 0.0 for any reference: fed the torn Isengard run's numbers (seam 0.089,
peak 0.552), it passed. The live report's "seam max 0.0 against the limit 0.01035" was quoted in three docs as
proof of a clean wrist; the real guard was the `--preview` render and Mike's look.
- **Why missed:** the hand-channel lesson's own rule, "gate it from the keys actually written", is what emptied the
  gate once the pin ran before it; the gate's unit test fed the gate function numbers the pipeline can no longer
  produce, so it stayed green.
- **Prevent:** gate the quantity the fault changes, before the step that masks it (here the raw seam movement of the
  smoothed field, before the pin), and check the masking step separately (the pin held: written seam offsets 0).
  Test a gate by running the real pipeline on a known-bad input and watching it fail, not by feeding the gate
  function a number.
- **Source:** tools review 2026-09-26 (Blender tooling lens, M1); `tools/blender/transfer_hand_morphs.py`
  `seam_weights`, `seam_offsets`, `seam_gate`; `docs/features/troll-race.md` "Hand pose morphs".

### Zero-filled face channels stop the crash and leave the eyes behind (2026-09-27)
The female dwarf's `.eye` had no morph channels (#385, a crash), and `add_face_morph_channels.py` gave it 101
zero-offset ones. She stopped crashing, and in game her eye openings showed skin and a dark gap. Her head's channels
move the eye sockets (up to 8.5 mm on channel 14); the eye's moved nothing, so the face sliders opened the sockets
around still eyeballs. The Kit applies no morph, so she looked right there. `tools/blender/fit_eye_morphs.py` set each
eye channel to its socket ring's least-squares translation and scale (validated first on the male dwarf's authored
eyes: mean error 0.97 mm); after a Kit re-import her eyeball moves 7.9 mm on channel 14 and the eyes sit right in game.
- **Why missed:** the crash fix was judged by the crash stopping and by a channel count; zero offsets are the right
  fill for a head whose channels also move nothing (the hill troll), and nobody asked whether this head's moved.
- **Prevent:** after any face-channel work, `python tools/check_eye_follow.py --package <_geo.tpac> --metamesh <head>`
  on the compiled package (fails when a socket moves and its eyeball never does), and look at a character with
  non-neutral face sliders in game, never only in the Kit.
- **Source:** `docs/reference/race-face-and-hand-morphs.md`; `tools/check_eye_follow.py`; #385.

### A structural difference from a working asset is a lead, not a cause (2026-09-27)
The broken female dwarf head differed from the working male head in three ways: its sub-meshes were stored eye
first, its eye's second material slot was empty, and its eye's channels were zero. The first two looked like causes
and were not. The decompiled face builder (0x56D5C0) picks the eye, mouth and base by tag, so order cannot matter, and
Saruman's head is also eye-first with eyes that follow; the elf, uruk and pale uruk eyes have the same empty second
slot and draw correctly. Only the third survived a case that separates it, and fixing it fixed the eyes.
- **Why missed:** nothing was missed here; the first hypothesis (order) was stated before the engine code was read,
  and it would have sent a Kit re-export of the head for nothing.
- **Prevent:** for every difference between a broken and a working asset, find the code that consumes it or a third
  asset that has the difference without the fault before treating it as the cause.
- **Source:** `docs/reference/race-face-and-hand-morphs.md` "What the 2026-09-26 investigation ruled out".

### Measure the vanilla asset before building a fix by analogy (2026-09-28)
Saruman's hair floated off his scalp in game. The eye bug of the day before (a part whose morph channels stayed
still while the head's moved) looked like the same class, so `fit_hair_morphs.py` was written, tested and applied
to his FBX. The review then showed vanilla's beards and hair carry no morph channels at all (every one in
`Native/EmAssetPackages/pack3/pack3.tpac`): the engine moves them with the head's channels through its own
per-vertex table (0x56EBA0). The tool was removed the same day, and Mike ruled that vanilla is the reference.
- **Why missed:** the fix was modelled on the last bug rather than on how the engine's own assets do it; vanilla's
  packages were not opened until after the tool had shipped in a commit.
- **Prevent:** before writing a fix for a custom asset part, export the vanilla part of the same kind and compare
  its structure (channels, tags, vertex counts, rest fit); a custom asset that differs from vanilla is the
  suspect, and a working custom asset (the dwarf beards) is not the reference when vanilla disagrees.
- **Source:** `docs/reviews/rca-saruman-lord-and-faces-2026-09-28.md`; `docs/reference/race-face-and-hand-morphs.md` "Hair, beards and eyebrows".

### Trace the load path before calling an asset shipped: the camp props rendered nowhere for five weeks (2026-09-29)
The four field camp and refuge props in `Main/_Module/AssetPackages/` are fetched by name with
`MetaMesh.GetCopy(..., mayReturnNull: true)`, and a miss draws the vanilla siege-camp layout with only an entity count
in the debug log. From their commit on 2026-08-22 until this review the docs called them shipped, cooked packs read by
players. Neither held: TAOM has a loose `Assets/` tree, so the dev install never reads `AssetPackages/`
(`rgl_log_73032.txt:203`), and the editor-built releases carry only `pack0.tpac`, which holds none of them. The first
draft of this adoption repeated the mistake: it gated the mesh names and wrote that the #506 smoke would settle the
RDC question, when the folder is not read at all.
- **Why missed:** the fallback hid every failure, the feature doc recorded where the files sit rather than what loads
  them, and nobody read a client log or a release folder; the smoke that would have shown it stayed owed after #506
  closed without `triage-needs-ingame`.
- **Prevent:** before writing that an asset ships or loads, read the evidence at both ends: the client log's
  `Loading packages` line for its module (which tree loads) and the release folder or launcher manifest (what
  players get). A name gate (`tools/tests/test_prefab_asset_packages.py`) keeps code and packages in step but cannot
  see delivery; for a silent fallback, give the smoke an objective signal (`[FieldCamp] placed N`).
- **Source:** `docs/reviews/rca-mithrilforge-adoption-2026-09-29.md`; `docs/reference/tpac-static-prop-authoring.md`.

### Measure a clip only over the frames it plays, and decode what was written, not what was asked (2026-09-29)
From MithrilForge's DualWield work (Bannerlord 1.4.6, `docs/anim-findings.md` sections 3.4, 3.5 and 3.1), three
measurement faults that each cost its author days: a per-clip error taken over frames 50 to 120 read 0.95 m on a
21-frame flail clip whose real error was 0.04 m, because outside the clip's key window the pose holds its end key
while the target keeps moving; an encoder handed a correct target wrote a key up to 147 degrees off on a block with
one real key, which only decoding the written bytes showed; and a blade "correction" that made every offline number
perfect turned the weapon twice in game, because the engine attaches an off-hand weapon to another bone and the
constant offset was its own compensation.
- **Why missed:** each metric was right about what it measured and wrong about what plays.
- **Prevent:** bound every animation measurement by the clip's play window (first to last key of any bone), audit
  the written package by decoding it, and when a correction makes numbers perfect against a mirrored or derived
  reference, look in game before shipping it.
- **Source:** `docs/reviews/adopt-mithrilforge-2026-09-29.md`; MithrilForge `docs/anim-findings.md` (private repo,
  read at `91149e11`).

### A crash tied to one mesh is not a rule for the next: KEYforce's whole spider meshes rendered first time (2026-09-29)
In June one un-split 58-bone spider mesh AV'd in `PreloadForRendering`, so the spider shipped on L/R split halves.
The per-mesh bone cap offered as the cause was refuted on 2026-06-13 and the real cause was never found, yet the #616
issue, `spider.md` and the Armory ledger went on saying the un-split mesh "must not ship", as though that were a
rule. KEYforce's whole re-export on the same `spider_skeleton` loaded, rendered and fought in battle on the first try:
one item swapped first, then all five.
- **Why missed:** an unexplained crash hardened into a standing prohibition by repetition, each doc citing the last.
- **Prevent:** record an unexplained crash against the exact asset that produced it (package, mesh name, date), and
  test a new asset with a one-item swap and a battle before rebuilding the old workaround for it.
- **Source:** `docs/features/spider.md` (2026-09-29); `docs/reference/lotrlome-spider-mount-changes.md` "2026-09-29".

### A managed validity check is only as good as the native value behind it: `GetActionSet` never returns an invalid set (2026-09-30)
Since 2026-08-01 TAOM's docs have said that `MBGlobals.GetActionSet` throws on a missing id and that
`MBActionSet.GetActionSet` returns an invalid set, and four mission behaviours (Animalia, elk, war ram, troll brute
force) report a missing set through `!set.IsValid`. Both readings came from the managed code alone: `MBGlobals`
throws when `!IsValid`. The native lookup behind both (`get_index_with_id`, 0x6DF010, then the `base_set` search
0x58FAC0) returns set 0 on a miss after logging `could not be found, using default action set!`, and index 0 is
valid. yotthani's DualWield saw it in game: a missing `as_elf_warrior_dw` answered with `as_human_warrior`.
- **Why missed:** the managed guard read like the contract, and no one decompiled what the native side returns.
- **Prevent:** before relying on a managed validity check around an engine lookup, read the native miss path
  (`python tools/native_decompile.py --engine-method <Interface.Method>`), and check a looked-up object by its name.
- **Second instance (2026-10-18):** `GaitVariantCatalog` probed each variant id with `MBActionSet.GetActionSet`, so every
  missing variant made the engine log `could not be found, using default action set!` (v1.5.5 `GetIndexWithID` 0x6DF7D0
  to 0x590060), the line the map's triage row read as a broken `base_set`. List the sets instead
  (`GetNumberOfActionSets`, `GetActionSetWithIndex(i).GetName()`, both silent); `IMBAnimation.GetActionCodeWithName`
  (0x6EAF80) returns -1 without logging. Read this lesson before designing a lookup around the API.
- **Source:** `docs/reference/bannerlord-animation-system-map.md` section 7;
  `docs/reviews/adopt-yotthani-bannerlord-2026-09-30.md`; [rca-animation-variety-2026-10-17.md](../rca-animation-variety-2026-10-17.md) finding 35.

### Measure the value the engine consumes, in the state the game shows (FaceLearner, 2026-07 to 2026-08)
Three of yotthani's FaceLearner hunts measured the wrong quantity accurately: groom offsets derived from the head
package's rest pose, while vanilla's sliders move the brow zone up to 48 mm in game; neck normals computed from the
geometry, while the engine shades from the stored normals; and weeks of diffuse-texture checks (vanilla on all 12
mip levels) while the even darkening came from an unfilled `Uv2` sampled through the material's `AreamapAmount`.
A fourth metric never moved at all (its maximum sat at 4.06 mm on every eyebrow) because most of each mesh was carrier
skin, not hair.
- **Why missed:** each number was right about what it measured, and nothing it measured was what renders.
- **Prevent:** name the value the engine consumes (the stored normal, the live pose, every input of the sampler)
  before measuring, measure the working asset and the broken one the same way, and distrust a metric that does not
  change when the thing you changed does.
- **Source:** `docs/reference/head-mesh-and-groom-authoring.md` sections 3 and 6; FaceLearner.HeadExtract and
  `GroomRuntimeBuild.cs` notes (private repo `yotthani/bannerlord`, read at `8e040ab`).

### A listing cut short, or an empty lookup, is not evidence of absence (2026-09-30)
yotthani concluded that the engine offered no vertex setter after reading `ManagedMeshEditOperations`' method list
through `head -30`; the file runs to 299 lines and `SetPositionOfVertex` was in it, so a rigid-offset workaround was
built for nothing (FaceLearner, 2026-07-31). The same day's TAOM check hit the mirror case: `taom-src` returns
nothing for `ManagedMeshEditOperations`, whose names are in `TaleWorlds.Engine.dll`.
- **Why missed:** a partial view was read as a complete one.
- **Prevent:** say "does not exist" only after a full listing or a search of the DLL itself; when `taom-src` finds
  nothing, search the assembly's strings before concluding.
- **Second instance (2026-10-18):** the system map and the AnimationVariety research said nothing re-syncs the walk
  phase. They described the walking case of the native locomotion update (0x7496D0); the same function holds a fully idle
  agent's phase at the forward clip's snapping start (decompile lines 352-367 and 715-720), so soldiers on one clip
  re-align at every halt. Read the whole function, its idle branch included, before writing an absence claim.
- **Source:** `docs/reference/head-mesh-and-groom-authoring.md` section 6; [rca-animation-variety-2026-10-17.md](../rca-animation-variety-2026-10-17.md) finding 34.

### An upper mesh with no skin weights ships silently; dump the weights before blaming morphs (2026-10-02)
`SK_Dwarf_Beard_A_12` reached four dwarf skins with all 15,344 vertices unweighted in every LOD, while beards 01 to
11 in the same FBX are weighted to `head` and `neck`. Nothing failed: the Kit compiled it, the engine loaded it, and
it only showed in game as a beard that did not move with the head. A first pass copied the head mesh's weights; it
was replaced with the sibling beards' weights, because nothing of the head lies near a braid, so the braid's
head-to-chest fade would have followed distance from the neck skin rather than the artist's painting.
- **Why missed:** every check on the dwarf upper meshes measured morph channels (`check_race_morph_channels.py`, the
  09-29 brow investigation); none read weights.
- **Prevent:** when a hair or beard misbehaves, dump its weights next to a working sibling's first (the Blender
  inspect in `tools/blender/transfer_upper_mesh_weights.py`'s report, or TpacTool on the package). Fill missing weights
  from finished siblings in the same FBX when they exist, and from the head only when they do not.
- **Source:** `docs/reference/race-face-and-hand-morphs.md` "Hair, beards and eyebrows";
  `docs/reference/lotrlome-armory-snapshot/README.md` "skin weights on the dwarf beard".

### `alternative_group` randomizes swings and idles but never locomotion (2026-10-17)
A plan for random walk, run and swing clips per agent assumed one `alternative_group` mechanism for every action. The
v1.5.5 native decompile shows three paths. The pick (0x655AD0) has exactly two callers, the set-channel call (0x655C40)
and the death path (0x5F9F90), so it only affects actions requested through `SetActionChannel`, release and blocked
swings and idles among them. The human walk table select (0x6413F0) resolves the 18 walk and run codes straight from the
action-set slot table through 0x61A300 and 0x58FDE0 and caches the result per action set (list at `+0xD8`), so a group
on a locomotion code does nothing. 0x63D720 is the rider-on-mount table, not this one. For a swing the pick runs first, the melee table (0x6597F0) is then read for the PICKED code, and the combat
timing still comes from the original code's clip, so each alternative needs its own melee-table row, the base clip's
duration and blend-out, and an action type that copies `actt_release_melee`, its usage direction and
`as_attack_release`. A group with one member is disabled by the per set finalizer (0x591210). Repeat requests for the
playing action, or one in its group, return early, so only a cyclic clip re-rolls (the tick sets request byte `+0x2A`).
- **Why missed:** the v1.5.3 map described the pick but not who calls it, and an XML attribute looks the same on every
  action code.
- **Also missed:** a function that calls the slot lookup (0x63D720) was taken for the human table without reading
  its callers (mount, dismount reset and the visuals tick); the human table is chosen in 0x6413F0.
- **Prevent:** before adding an `alternative_group`, name the code path that requests the action. Locomotion variety
  is a different action set per agent. For swings, bind a melee-table row for every alternative, or the first swing
  crashes at `+0x659879`. The in-game swing test is still owed.
- **Source:** `docs/reference/bannerlord-animation-system-map.md` section 8 "Alternative groups" and 10.4; v1.5.5
  address map in section 13.


### A piecewise-linear time warp kinks every bone's velocity (2026-10-17)
The limp restyle first moved the weak foot's contact with a piecewise-linear time map. The map's slope jumps at each
knot, so every bone's velocity jumps there too, and the validator's loop check failed on orc B's run arm. The tool now
uses a smooth phase modulation with a continuous derivative across both contacts and the loop seam.
- **Why missed:** the warp was judged by the planted-foot speed it was built for; the knot kinks in the other bones
  surfaced only when the validator's loop check ran on the finished clip.
- **Prevent:** warp time with a C1 map, never a piecewise-linear one. Run the validator's loop and velocity checks on
  the arms, not only on the feet.
- **Source:** `docs/features/orc-goblin-locomotion.md` "Limp Variants"; `tools/blender/restyle_human_clip.py`.

### "Turn the bone toward FWD" is undefined when the bone already points along FWD (2026-10-17)
The neck and head turn was written as a rotation that takes the bone toward the body's forward axis. With the neck
nearly horizontal (the orc spec) it already points along FWD, so the rotation axis is degenerate and the head flipped 63
degrees in one frame.
- **Why missed:** the earlier orc spec's neck flex was -6 degrees, so the neck stayed far from FWD and the turn was well defined.
- **Prevent:** pitch the neck and head about the body's side axis, a fixed axis that does not depend on where the bone
  points. Treat any "rotate A toward B" built from a cross product as a bug when A can be parallel to B.
- **Source:** `docs/features/orc-goblin-locomotion.md` "Tools changed".

### Skinning a body onto a Kit-exported rig deforms it when the rests differ (2026-10-17)
Binding a body mesh to a rig exported by the Kit, whose rest pose differs from the body's bind pose, pulled the arms
out like a T-pose in the preview although every bone was in the right place.
- **Why missed:** the bones and the clip were correct, so checking the animation data showed nothing wrong; only the
  skinned mesh was.
- **Prevent:** bind the body to the engine rig (`tools/blender/human_skeleton_engine.json` rest frames) and copy the
  world transforms from the Kit-exported rig onto it.
- **Source:** `tools/blender/show_gait_variants.py`; `docs/features/orc-goblin-locomotion.md`.

### A viewer that never looks at its own render shows the user a broken scene (2026-10-17)
The gait viewer opened its window on a broken scene twice, so Mike saw a broken scene before the author did.
- **Why missed:** the viewer never inspected its own output; only the user's eyes did.
- **Prevent:** render a snapshot first and read it, then open the window. Treat "ran without error" as no evidence for
  anything visual.
- **Source:** `tools/blender/show_gait_variants.py`.

### A clamp measured from the quantity it protects moves with it (2026-10-18)
The limp restyle's `min_track_half_m` keeps each planted ankle a minimum distance from the pelvis centreline. It measured
from the current frame's pelvis x, and `weight_over_foot` and the sway move the pelvis toward the stance foot, so the
clamp moved with it and pushed planted ankles sideways: the main orc walk's right foot moved sideways at 1.42 cm per frame
against 0.31 in the source. The fix measures from the clip's mean pelvis line (`track_centre_x_m` in the report), and the
achieved metric and the validator gate read the same value.
- **Why missed:** the clamp, the achieved metric and the validator gate did not share one reference, and the validator's
  slide gate was too loose to see the result (next entry).
- **Prevent:** measure a bound from a reference the pass does not move, and give the clamp, the metric and the gate that
  one reference. After any change to a planted-foot rule, compare the planted ankle's lateral and vertical speed with the
  source's.
- **Source:** [rca-animation-variety-2026-10-17.md](../rca-animation-variety-2026-10-17.md) finding 1; `tools/blender/restyle_human_clip.py`.

### A gate that reads the producer's own intervals cannot fail the producer (2026-10-18)
The validator's limp slide check compared the clip's contact plateau frames with the source's whole contact (heel strike
and toe-off included), about twice too loose, on intervals the restyle itself reported. All 36 clips passed with the
sideways slide above in them, and the validator had no tests. Codex noted the shared intervals but left skating
UNVERIFIED; the Claude tooling lens found the slide by porting the sampler to numpy.
- **Why missed:** the gate and the producer shared their definitions and their frames, and no test or second
  implementation compared them. The first fix compared like with like (plateau with plateau) but still read the frames
  from the report; a second Codex pass beat it with a clip that reported two quiet frames, had six grounded and slid 1.5 cm
  per frame in the omitted ones. The validator now finds each foot's grounded plateau itself, on the exported poses and
  on the source poses, and requires the report's frames to cover it.
- **Prevent:** a validator derives its intervals itself, from the artifact and not from the producer's report, and
  compares like with like (the same frames in the clip and the source); the producer's report is only checked against
  what the validator found. It has its own tests, and a review re-measures one produced clip with independent code and
  compares the number with the validator's. Landing and take-off frames, where the foot is still arriving, get their own
  gates against the source rather than being dropped: sideways speed against the source where the time map plays that
  frame, and backward speed no faster than the planted speed times (1 + the stride tolerance) plus 0.5 cm.
- **Third pass (2026-10-18):** the second fix narrowed the gate to the plateau the validator found, which by definition
  leaves out the frames a foot stalls, skids or lifts on. A claim of frames 6 and 7 skating 10 cm per frame passed
  there and failed in round 1. A fix that narrows what a gate judges must keep judging everything the producer claims:
  coverage is checked both ways (every found frame is claimed, and every claimed frame lies on the found plateau or its
  end frames, `claimed_outside`).
- **Source:** [rca-animation-variety-2026-10-17.md](../rca-animation-variety-2026-10-17.md) findings 2, 3, 42 and 57; `tools/blender/validate_locomotion_clips.py`.

### A cache entry without its package is inert; a restored package needs its own entry back (2026-10-18)
Moving 16 old clip packages out of the Armory left their 16 `RuntimeDataCache` entries behind, under the same clip
names as the new clips. The v1.5.5 client builds an `.rdc` path only from a registered package's GUID (0x484CC0) and
never lists the folder, so the leftovers are never read (742 such entries sat in the Armory that day). But the Kit
re-cooked one of them at 08:28, while Mike re-imported its master, so a rollback that puts the old package back must
also restore its entry from the backup.
- **Why missed:** no tool reports which entries a Kit save rewrites, and the rollback was written before the import.
- **Prevent:** back up the cache entries with any package you move; after a Kit session, compare entry dates with the
  session window (`check_rdc_entries.package_guid` reads a package's GUID); a rollback restores packages and their entries
  together. Orphan entries can be cleaned, but only after a GUID search finds no package anywhere under `Modules`.
- **Source:** [rca-orc-gait-install-2026-10-18.md](../rca-orc-gait-install-2026-10-18.md) finding 2; `docs/reference/bannerlord-animation-system-map.md` section 6.

### Count the whole clip family before writing a flag rule (repeat, 2026-10-18)
The corrected `anf_cyclic` row said the flag is required on creature `quad_movement` gaits, generalised from the
elephant table and four human clips. 94 of the 142 vanilla `quad_movement` clips carry no cyclic, the horse gaits
among them, and they loop in every cavalry battle.
- **Why missed:** the claim was written from the clips at hand, not from a count over the family. Repeat of the
  2026-10-17 RCA pattern (d), "engine claims from a partial read", one day later.
- **Prevent:** before writing "required" or "never" about a clip flag, count it over every vanilla clip of the same
  usage type (TpacTool over `Native/AssetPackages/animation_clips.tpac`) and quote the count; name the code path that
  reads the flag, or write "convention" instead of "required".
- **Source:** [rca-orc-gait-install-2026-10-18.md](../rca-orc-gait-install-2026-10-18.md) finding 11.

### A missing action set's visible effect is read from the set that holds the action (#956, 2026-10-20)
Sauron had no `as_sauron_facegen`, and the plan expected the fix to change his coronation pose. The scene's pose action
`act_main_story_become_king` lives only in `as_human_warrior`, which is both the engine's fallback set 0 for a missing
set and the new set's `base_set`, so the only effect was the missing-set log line.
- **Why missed:** the plan inferred the effect from the missing set's name.
- **Prevent:** before promising what an action-set fix changes, find which set declares the action the scene plays
  (the spawn point's `InitialAction`, the clip in use) and what the engine falls back to; state the log line as the
  check when nothing visible changes.
- **Source:** `docs/reviews/rca-coronation-fixes-2026-10-20.md` C2.

### Compare two bone rotations by the quaternion dot, not `rotation_difference` (#1087, 2026-11-06)
Checking the exported dwarf attack clips against the authored keys, `Quaternion.rotation_difference(...).angle` read about 360 deg on
bones that matched, because q and -q are the same rotation and the import flipped the sign of some keys. The angle
`2 * acos(|q1 . q2|)` read at most 0.056 deg on every bone and frame.
- **Why missed:** a large angle looked like a real mismatch, not a sign.
- **Prevent:** compare rotations with `2 * acos(min(1, |dot|))`; never read a raw quaternion difference as an error.
- **Source:** #1087 Steps 2 and 3, the re-import checks of `tools/blender/author_dwarf_attack_clips.py` output.

### A recursive dump of a TpacTool object graph overflows the stack (#1087, 2026-11-06)
A PowerShell dump that walked every property of a loaded `AnimationClip` down to depth 7, then piped it to
`ConvertTo-Json`, ended the process with a StackOverflow: the package, its items and their back references form
a cycle. An older scratch inspector failed the same way.
- **Why missed:** a depth limit looks like a bound, but on a cyclic graph every level fans out again.
- **Prevent:** read the fields you need into a flat hashtable (the clip's `Metadata` properties, the usages) and
  serialize that; load through `TolerantTpacLoader` as `tools/gen_dwarf_attack_clips.ps1` does.
- **Source:** #1087 Step 3, the clip generator's field dump.

### Name each Blender animation export's take; the exporter uses the scene name (#1081, 2026-11-06)
Six dire wolf animation FBX exported from factory settings all carried one take, `Scene`, because Blender's FBX
exporter names its single global take after the scene when it bakes neither NLA strips nor all actions. The Kit names
a master after the take and holds a name once per module, so it imported one file and refused five with "Item with
same name already exists".
- **Why missed:** the export gate compared poses, frame ranges and bone order, not the take name the Kit reads.
- **Prevent:** set `scene.name` to the take the master must carry before the export, and check the written take
  names (`tools/blender/fbx_takes.py` reads them from a binary FBX without Blender), as
  `tools/blender/scale_dire_wolf_anims.py` does.
- **Source:** #1081 resize, the Kit's Editor Console on the first animation import.

### Write a quad clip's LoopDisplacement at model size; the engine applies agent scale (#1081, 2026-11-06)
The dire wolf clip generator multiplied each gait clip's travel by the rig's scale and also by the Monster's size
(1.73 * 1.10), on the stated belief that whether the engine scales `LoopDisplacement` was "not established". The
#1081 review's engine lens read the native v1.5.6 path: the horse movement node compares the clip's travel with the
agent's velocity divided by its agent scale, so the size was counted twice and the stride was 10% too long. The
Animalia generator already wrote travel at model size.
- **Why missed:** an open engine question was answered with a tune value instead of a decompile, and two generators
  kept opposite conventions.
- **Prevent:** write travel in the rig's own model units, never times `taom_body_length` or `body_length`; a size
  change then needs no new clips.
- **Source:** `docs/reviews/raw/codex-prereview-dire-wolf-resize-2026-11-06.md` (Codex left it UNVERIFIED) and the
  #1081 deep-review engine lens (`FUN_1805f7580`, `rglAnim_node_horse_movement`).

### Seat a mount's rider by moving the mesh; `rider_sit_bone` and the rider adders do not place the drawn rider (#1081, 2026-11-06)
The resized dire wolf carried its rider over the hips. The fix was planned as a new `rider_sit_bone`, from the docs'
"the rider is seated at this bone". The #1081 engine lens read the native v1.5.6 seat code instead: at mount time the
engine stores the rider's offset from the sit bone out of the rider's reference clip (the first rider row of the
mount's `monster_usage`), so in the reference pose the bone cancels out and the rider sits where the usage's clip puts
it in model space. The wolf shares the warg's usage, and its saddle was 0.46 model units ahead of and 0.25 below the
warg's. The rig was rebuilt at 2.08 and moved 0.52 toward the tail; a Blender gate now measures both seats.
- **Why missed:** the mount runtime doc stated the seat as a fact without a native read, and the saddle was placed by
  its fraction along the spine, which matches only when two rigs share an origin.
- **Prevent:** a creature that borrows another's `monster_usage` puts its saddle where that creature's saddle is in
  model space, and its prep tool measures both seats. Never tune a seat with `rider_sit_bone` or the rider adders.
- **Source:** the #1081 deep-review engine lens (`FUN_1806402f0`, `FUN_18063e700`); `docs/reference/engine/mount-and-rider-runtime.md` "Where the rider sits".

### Move an animation file's rig at the armature object, not inside armature space (#1081, 2026-11-06)
The first run of the dire wolf animation scaler moved the rest bones 0.52 toward the tail inside armature space, as
the mesh tool does. Its re-import gate failed on 5 of 6 files by up to 0.81 m: those files turn the armature object
(the turn clips, and a 60 degree yaw at the first frame of two files), so a move inside armature space turned with it,
and the direction read from the first frame's pose was turned as well. Moving the object and its location keys by one
world vector passed on all 6 (worst 0.43 mm).
- **Why missed:** the mesh files have a still object, where both moves are the same.
- **Prevent:** a constant model-space move of an animated rig goes on the object and its location keys
  (`rig_scale.move_object`), and its direction is a constant checked against the mesh tool, never read from a pose.
- **Source:** `E:\LOTRAOMAssets\_reskin_out\dire_wolf_x208\animations\scale_anims_report.json` (both runs).

### A hand-kept name map for an engine table needs a test that re-derives it from the engine, not a comment

`ActionIndexCacheRepair.KnownNameOverrides` holds the fields whose engine literal differs from their name. It had one row. The v1.5.3 cctor already had two more (`act_wreckage_death_01` and `_02`), and the comment "re-diff after an engine bump" did not run for four versions. Every kept launch logged `2 unknown to this engine build`.
- **Why missed:** the log reports unknowns as an ordinary count, so two permanent ones read as normal. The round-trip guard compares the engine's answer with the map's own output, so it passes a missing row and a stale row alike. No bump checklist names the type.
- **Prevent:** a table that mirrors an engine table gets a `RequiresGame` test that reads the engine's own IL (`TypeInitializer.GetMethodBody().GetILAsByteArray()` runs no initializer) and asserts the table agrees, with a count check so an unreadable shape fails instead of passing on an empty result. Date an engine fact from the oldest cached version that has it, not from the log being read.
- **Source:** `docs/reviews/rca-action-index-cache-overrides-2026-11-12.md`, `TAOM.Tests/Features/HeroRace/ActionIndexCacheRepairEngineTests.cs`

### A hand-written clip segment crashes on a short block, and a wrong word cut shows as one frame of flip (yotthani, DualWield, 2026-09)

yotthani built mirrored clips by writing the compressed motion segment `6c1e136f` by hand. Two faults cost a day each. A segment
whose bone blocks carried the minimum padding crashed the game with `rglBuffer::read_void overrun`; the padding that fit bone
blocks 0 to 26 was `pad = 12 + ((-nrec) mod 8)` (exact on all 459 measured; block 27 aligns to 8 only). And the old reading of a key (channels 0 and 1 look ahead,
channel 2 does not) was wrong exactly where a top bit crosses bit 32 of the V word: it flipped the pelvis 60 to 111 degrees for
one frame ("the breakdance"). The right cut (the low 32 bits sit in the previous record) matched the asset library's own reader
to 0.19 degrees over 92 clips.
- **Why missed:** yotthani's rule from this fix is "check spikes per clip, never medians", which implies the earlier check
  averaged the error; a one-frame spike does not move a median.
- **Prevent:** judge a decoded or written clip by its per-frame maximum, never its median. A crash that names
  `rglBuffer::read_void overrun` points at a segment whose blocks are padded too short; check the block padding first. TAOM
  authors clips in the Kit and writes no segments by hand, so this is for the day a tool does.
- **Source:** [yotthani, game 1.4.6 to 1.5.3, one PC, not re-checked by TAOM on v1.5.7] `yotthani/bannerlord`
  `HoN/DualWield/tools/README.md@c45d8374` ("Things that are true and cost a day each", "Segment layout, settled"); the layout
  is in [bannerlord-animation-clip-flags.md](../../reference/bannerlord-animation-clip-flags.md).

### A gait clip's travel per loop is a measurement of its master, never a number to type (#1474, 2026-11-18)
The elephant and the mumak skated above a walk. Their four gait clips carried round travel values (walk 2.0 m, trot
3.0, canter 3.6, gallop 3.0), and all four masters were one walk cycle at three lengths whose feet covered 1.56 to
1.69 m. At full weight the engine moves the body `LoopDisplacement` metres in one loop of the clip, so at a canter
the body moved 3.6 m while the feet stepped 1.56 m (the cadence comes from the records' `Duration`, not from this
value: the 2026-11-20 lesson below). The June refinement had measured stance slip, lift and footfall order in Blender and never compared
the stride with the clip record, which lives in another file that only the Kit showed.
- **Why missed:** the motion and its metadata were judged apart. A time-compressed walk looks like a faster gait in
  Blender, where nothing moves the ground; the canter and the gallop also shared one master while claiming 3.6 m
  and 3.0 m, which no single master can satisfy.
- **Prevent:** `python tools/check_gait_stride.py` reads both files and fails a clip whose feet cover more or less
  than 5% off its claim. Run it after a master rewrite, a Kit reimport or a `LoopDisplacement` edit. Judge a gait
  over a ground that moves at the claimed speed (`tools/blender/elephant_apply_clip.py --sequences`).
- **Source:** issue #1474; `docs/features/elephant.md` "Locomotion rebuilt from a real elephant walk" (the table
  of claims against measured strides, before and after).

### A rewritten master changes nothing in the game until the Kit cooks its clips again (#1474, 2026-11-19)
`tools/elephant_write_masters.py` replaced the keyframe segment of seven Kit-compiled elephant masters in place
on 2026-11-18. The stride gate passed on the files, both beasts ran two Fords matches with no fault, and the
work was reported as live. It was not: the client plays a clip from its RuntimeDataCache entry, and that entry
holds the keys the Kit cooked from the master (15 KB for a 61-frame clip, 11 KB for 38 frames, 41 KB for 270).
The seven entries still carried their June dates.
- **Why missed:** "masters never get a cache entry and play anyway" was read as "the client reads the master".
  The entry that matters is the CLIP's. The matches proved only that nothing crashed, and the camera never showed
  a beast. `tools/repoint_anim_clip.py` already said the entry holds cooked keys; it was not read first.
- **Prevent:** `python tools/check_gait_stride.py` fails a bound clip whose cache entry is older than its master
  or missing. A new or changed master needs one Kit start with the module loaded before any claim about the
  game. Proof that a motion change is live is a cache entry dated after the master, then a look at the creature.
- **Still true:** a master's data segment is plain float keys (a sized name, the bone count, per bone a rotation
  track then a position track, then the root position and root scale tracks; a track is two uint32 (0, 16), a
  key count, the key times and 16 bytes a key), and a tool can write it. The Kit's own items in these packages
  do not satisfy the metadata checksum formula, so verify only what a tool wrote.
- **Source:** issue #1474; `docs/features/elephant.md` "What the first attempt got wrong";
  `tools/tests/test_elephant_gait_tools.py` (`CacheStateTests`).

### The mount movement node takes cadence and pace from the clip records, so a cloned record carries its template's defects (#1474, 2026-11-20)
The 18 new elephant and mumak records were clones of ADOD's records with only the master, the range, the travel and
the step points changed. Three defects came from values nobody had looked at. The backward walk's positive pace
limits kept a beast in the backward pace up to 2.5 m/s forward. The strafe rows bound a record whose `Duration`
said 1.0 s for 76 keys, so the standing pace played the walk cycle up to 3.6 times too fast. The trot records
carried the walk's limits, so a beast that once passed 2.5 m/s never stepped down to the walk; a review found that
one, not a player. The rule in the lesson above, as first written ("the engine plays a gait at speed over
`LoopDisplacement`"), was the belief behind all three: under it `Duration` and the limits looked harmless.
- **Why missed:** the node was never read in full; #1081 had settled only that its speed is at model size. The
  stride gate checked travel against feet and nothing else in the record. "It has always been bound this way" was
  taken as proof that a value was safe, when in ADOD's set the trot pace played the walk clip and so hid its limits.
- **Prevent:** `python tools/check_gait_stride.py` reads `Duration`, the key range and both limits of every pace
  row of the named sets. It fails a backward clip with an upper limit of 0 or more, a strafe `Duration` outside
  0.75 to 1.33 times its keys' length, and a faster pace whose lower limit is not above the walk's. Read the node
  before authoring a quadruped's records: `docs/features/elephant.md`, "What the engine does with a clip record".
  In a generator that clones a record, each field is either set from a measurement or named as deliberately kept.
- **Source:** issue #1474; [RCA](../rca-elephant-gait-gate-2026-11-20.md);
  `tools/tests/test_elephant_gait_tools.py` (`PaceTableTests`).

### A gate fails on what it could not read, and reads the cooked entry of every clip it judges (#1474, 2026-11-20)
The standing-pose check added on 2026-11-19 measured the master file and never looked at the clip's cache entry,
although the same tool's header says the game plays the cooked entry. Between the root-height write at 17:26 and
the Kit start at 18:37 the gate was green while the game still held the floating stand. The pace checks skipped a
row whose record was missing and a set that had lost its stand action, and printed nothing about either.
`cache_state` compared an entry only with its master, while the Kit had cooked two entries again after a change to
their records alone.
- **Why missed:** each check was written for the defect in front of it, with a `continue` for every case that
  defect did not need. A test (`test_a_row_with_no_record_is_left_to_the_other_checks`) pinned the silent pass as
  correct, and no other check owned those cases.
- **Prevent:** a gate names what it expects (the sets, the actions), reports a missing one as a finding, and prints
  how many rows it read; its tests include the missing-input cases. `stand_findings` compares the cache entry of
  every bound clip on the skeleton's package with that package, and `cache_state` compares with the newer of the
  record and the master. The review's proof is the method to reuse: put each defect back on a copy of the install
  and expect exit 1.
- **Source:** [RCA](../rca-elephant-gait-gate-2026-11-20.md); `tools/tests/test_elephant_gait_tools.py`
  (`StandFindingsTests`, `PaceTableTests`, `CacheStateTests`).

### An action's type is read by native code and by other mods, so it is chosen from their readers (#1499, 2026-11-22)
The two dwarf attacks were typed `actt_kick` for one managed reader (`StandingPoint` lets a kicking agent go of a
machine), with the note "what native code does with the type beyond that is unverified". The native kick code reads
the combat parameter of a kick-typed action's clip with no test for "none", the clips had none on purpose, and a
battle hung on the lock that read led to. The fix took the type away. The review then found a third reader:
BannerlordCoop publishes an action change to other peers only for a typed action.
- **Why missed:** the type was picked by searching the managed source, where it has one reader. The doc recorded the
  native side as unverified and the work went on; the war ram's "kick type, no combat parameter" recipe was copied
  from a mount, which has no `CanKick` flag and so never starts the engine's kick state.
- **Prevent:** an action that TAOM plays itself gets no type unless a reader that needs the type is named, and then
  its clip carries what that type's native code reads (`python tools/native_decompile.py --rva 0x670270` for the
  kick family). `tools/tests/test_armory_kick_typed_actions.py` holds the list of kick-family actions fixed. A
  recipe proved on a mount is not proved for a humanoid. Before a type changes, grep BannerlordCoop's
  `AgentActionHandler` for what it publishes.
- **Source:** #1499; `docs/features/dwarf-attacks.md`; `docs/reference/lotrlome-dwarf-attack-changes.md`.

### A clip record's sources lie inside its master's key times, and a loop ends on a key that repeats its first (#1558, 2026-11-23)
The master writer keyed a new master 1 to N and the record writer wrote sources 0 to N, "as the Kit-made elephant
clips have them". The Kit printed "ipo does not fit" once per bone per clip at each cook (154 lines on 2026-11-22,
412 on 2026-11-23), and in the game each loop of 49 bound clips stood on its first key for one key time.
- **Why missed:** the form was copied from ADOD's clips, which are wrong in the same way, and nobody read the Kit's
  error log after a cook. No gate compared a record's sources with its master's keys.
- **Prevent:** the rule is the editor's (`FUN_180b8b810`, wEditor `TaleWorlds.Native.dll`): first key time at or
  under the lower source, last at or over the upper. A master keys from 0; a loop of N frames has N + 1 keys, the
  last a copy of the first, under sources 0 to N; a one-shot of n keys has sources 0 to n-1.
  `tools/check_gait_stride.py` fails a bound clip out of range (`range_finding`). After a cook, grep the newest
  `rgl_log_errors_*.txt` for "does not fit". A migration's "already done" test compares stored values exactly: a
  test by the dot product of two stored rotations took a closed loop for an open one.
- **Source:** [RCA](../rca-spider-key-times-slide-capsule-2026-11-23.md); `tools/elephant_write_masters.py` (KEY TIMES); `KeyTimeTests`, `KeyRangeGateTests`.

### An overlay row's clip plays over the whole body, so it is the pace's own gait (#1559, 2026-11-23)
The spider's `monster_usage_upper_body_movement` rows played the turn-in-place actions at every moving pace and its
`gallop_acceleration_head_action` played the idle, with a comment that said the spider had no head-turn clips. In
a charge the idle replaced the gallop at a weight of up to 1 and the spiders slid. The command trial's step passed,
because it read speeds.
- **Why missed:** "upper body" and "head" read as a part of the body. The engine blends the row's clip over every
  bone: the back legs slowed as much as the front ones, though only the front ones hang under `neck_root_bone`.
  A check that reads a speed cannot see a slide, and stills from above cannot either.
- **Prevent:** each moving pace's overlay rows play a clip of that pace's rhythm (the warg: `warg_trot_r` beside
  `warg_trot`, both 0.73 s), and a set with no gallop clip of its own names no gallop acceleration action. A
  motion check measures the motion: the step's `slide` fact compares the leg tips' travel with the mount's
  (`SpiderSlideMeter`). To find which action plays during a fault, log `GetCurrentAction` and
  `GetActionChannelWeight` on both channels with the speed; channel 0 stays `act_none` while the movement node runs.
- **Source:** [RCA](../rca-spider-key-times-slide-capsule-2026-11-23.md); `tools/bind_spider_clips.py` (`OVERLAYS`); `SpiderSlideMeterTests`.

### In a mount's movement table a `none` row fills every key no earlier row holds, so it goes last (#1550, 2026-11-23)
`bind_spider_clips.py` wrote the stand pace as `none/none` stand, turn right, turn left, strafe right, strafe left,
and called it "the warg's layout". The usage loader files a `none` direction under all eight directions and a
`none` turn under both turns, and keeps the first row of a key, so the four rows after the stand row were never
stored. A spider turned in place on the stand clip from #1541 until a review read the loader.
- **Why missed:** the loader had been read for one question (is a repeated action safe) and the answer was written
  down without the expansion two lines above it. The warg's rows were copied by content, not by order.
- **Prevent:** `hidden_rows` in `tools/bind_spider_clips.py` simulates the loader's filing and fails a table with a
  row that files no key of its own. A native read is written down whole: every branch that touches the value in
  question, not the line that answered the question asked.
- **Source:** [RCA](../rca-spider-key-times-slide-capsule-2026-11-23.md); the decompile of 0x621E40, lines 651 to 706.

### A body capsule is checked against the skeleton it must hold (#1560, 2026-11-23)
The spider's `body_capsule` was a pill around the chest, 1.9 m of a 3.6 m body, typed in June. The spiders ran
into each other's abdomens.
- **Why missed:** the numbers were typed and nothing read them again. The hit capsules were fitted to the mesh on
  2026-09-18; the body capsule, which is a different thing in a different file, was not.
- **Prevent:** `python tools/verify_mount_assets.py <creature>` holds a creature that names a `body` entry to its
  skeleton: the capsule reaches the foremost and the rearmost bone on the centre line within 0.10 m and its radius
  reaches the widest hip. A new mount gets that entry. The width is a gameplay choice (a gate, a formation), so the
  maintainer picks it. The capsule has managed readers too: the rider's camera height adds its pos1 z and its
  radius (`MissionScreen.cs:1263`), so `rider_camera_height_adder` changes with it.
- **Source:** [RCA](../rca-spider-key-times-slide-capsule-2026-11-23.md); `tools/verify_mount_assets.py` (`capsule_findings`); `BodyCapsuleTests`.

### "The wargs walk" was a cadence defect: full speed, legs on another gait's keys (#1563, 2026-11-23)
Players said AI warg riders walk everywhere. Two custom battles showed the wargs at 9.4 m/s beside horses at
11.1, and at 9.8 beside 10.3. The cause was three values in clip records that had shipped since August. The canter record
played the trot's master, though the pack's own canter (`Warg_Slow_run`) sat unbound in the same folder. The
gallop record claimed 8.5 m of travel where its paws cover 3.92 m. Each pace had one `Duration`, so the legs kept
one cadence at every speed. A warg's scale is 1.10, so the gallop began at 8.8 m/s and a charge spent most of its
time in the canter, on trot legs that covered 2.71 m while the body moved about 3.9 m a loop.
- **Why missed:** the warg was the reference mount ("when in doubt, do what the warg does"), so nobody measured
  it. The stride gate covers only the creatures listed in it. The first hour of this investigation searched code
  and XML for a speed change, because the report said "walk" and a speed is what code can lower.
- **Dead end:** a moving mount's channel 0 holds `act_none`; the native movement node plays the gaits. Managed
  code cannot read which gait clip plays (run `20261123-143843`: 23042 of 23254 reads).
- **Prevent:** when a report describes how a mount looks, measure the feet before reading code: the planted feet
  of each bound master against the record's travel (`check_gait_stride.measure`), then each pace's two
  `Duration` values against travel divided by its limits. A record's master is the GUID in the record, never the
  file that shares the clip's name: `warg_canter` named `Warg_Trot`. List a folder's masters against the masters
  its records name; an unbound master with a gait's name is a finding. Gate: the `warg-gaits` row of
  `tools/data_gates.py`.
- **Source:** issue #1563; [ledger](../../reference/lotrlome-warg-gait-changes.md);
  `tools/tests/test_warg_gait_plan.py`, `tools/tests/test_repoint_anim_clip.py`.

### A skeleton scale is applied by bone index, so it belongs to one skeleton

- **Why missed:** the ram team item of the dwarven war chariot copied `skeleton_scale="empire_horse"` from the Wainrider chariot item, which had it from the upstream pack. The scale names `horse_skeleton` and five of its bones. The engine resolves those names to indices against the scale's own skeleton (`MBGameManager`, `Skeleton.GetBoneIndexFromName(objectType.SkeletonModel, ...)`) and native `ApplySkeletonScale` writes each scale by index with a bounds check only. On `horse_skeleton_chariot` (60 bones, root first) the indices 0, 3, 29, 30 and 31 are `chariot_bone`, `horsespine2_chariot_left`, `horsepelvis_chariot_right`, `horsespine1_chariot_right` and `horsespine2_chariot_right`: the root and one animal, by up to 1.15.
- **Prevent:** an item on a skeleton other than the scale's own carries no `skeleton_scale` unless the bone at each of the scale's indices was read from that skeleton and is the bone meant. Read both bone lists (a skeleton dump from the package) and print the bone at each index before the attribute goes on a row; an attribute copied from a neighbour row is engine behaviour and gets the same proof as a new one. Pin: `test_the_ram_team_row_carries_no_skeleton_scale`.
- **Source:** [RCA](../rca-dwarf-chariot-2026-11-24.md) F9; the Wainrider item still carries the attribute (open there).
### A corrected record is a change for every record cloned from it and every tool that reads it (#1565, 2026-11-24)
#1563 corrected the warg's canter and gallop records. Three things that depend on those records were not in its
scope and went wrong unseen. `tools/gen_dire_wolf_anim_clips.ps1` read the warg's travel to plan the dire wolf's
strafe travel, so its `-Verify` named two wolf records nobody had changed. The rider's two gallop turn clips
carried no `synch_with_horse` and had kept step with the warg only because both loops took 0.58 s; the gallop's
loop time now follows its speed. And the dire wolf's own gaits, clones of the warg's records with the pack's
numbers, claimed 26% to 57% less ground than its paws cover. The maintainer's question ("anything else that uses
the wargs animations") found all three.
- **Why missed:** the #1563 review asked who PLAYS the seven records (action sets, usage rows) and never who was
  MADE from them or who is timed BESIDE them. `-Verify` was in no gate, so its failure had no reader.
- **Prevent:** before a creature's gait record changes, list three kinds of dependant and name each in the plan:
  the action sets that bind it, the records cloned from it (`gen_*_anim_clips.ps1` `$MAP` tables, another
  creature's set derived from this one) and the clips that play beside it without a sync flag (a rider clip with
  no `synch_with_horse`, a turn row with no `synch_with_movement`). A generator's `-Verify` belongs in a test or
  a gate, and a value it derives from another creature's live record is a literal with its date.
- **Source:** issue #1565; `docs/reference/lotrlome-dire-wolf-changes.md` "Gaits";
  `docs/reference/lotrlome-warg-gait-changes.md` "The walk and the trot (#1565)";
  `tools/tests/test_gen_dire_wolf_anim_clips.py` (`test_the_installed_wolf_records_are_the_plan`).

### A standing side step's travel sets a loop time; the stride is not its measure (#1565, 2026-11-24)
The stride gate measures a gait's feet against its record's `LoopDisplacement`. Pointed at the warg, it found
the two side-step records at 1.60 m on paws that move 0.73 m and 1.00 m sideways, and the author wrote them
up as a typed travel to correct to the measured stride. The node does not use that value as metres a loop. At
the standing pace it plays one loop in travel / (`Duration` x its sideways input) seconds, held between 0.7
and 1.3 times the `Duration` (0x749C20). If that input is the sideways speed, which is not read, the body
moves travel / `Duration` in a loop inside that band: 2.13 m for these records, whose `Duration` is 0.75 s.
A turn in place takes its rate from the turn-right
row's travel and `Duration` (0x74E9C0), and `as_warg` binds that row to the right side step's record. A
moving pace's strafe record gives its travel as the divisor of the sideways blend's weight.
- **Why missed:** the formula was in the tool's own docstring since 2026-11-19, and the author called the
  node's use of the value "not read". No reviewer could read native code until the second wave.
- **Prevent:** before a measure is pointed at a new kind of row, quote the line of the node that reads the
  value for THAT row kind (front, "none", strafe, turn), and write the relation the line gives beside the
  measure. A record bound to two rows is read twice: list both readers before a value is proposed.
- **Source:** issue #1565 item 2, follow-up #1591; the Engine lens of the second wave;
  [RCA](../rca-warg-stride-gate-2026-11-24.md) F10; `TaleWorlds.Native.dll` v1.5.7, 0x749C20 and 0x74E9C0.
- **Since #1591:** the sideways input is read (0x5F75B0: the agent's speed across its own frame, divided by
  agent scale), and so is the strafe clip's weight (0x74E9C0: min(1, sideways speed x loop time / travel)).
  No one travel fits the feet at every sideways speed: inside the clamp with a `Duration` of 1 s or less it
  is the sideways stride x `Duration`; under the clamp's speed band it is the stride. The stride gate prints
  a standing strafe clip with both numbers, gives no verdict on them, and still judges its stance and slip.

### A backward row's feet must step backward: a stride measure that takes its sign from the data passes any direction (#1591, 2026-11-24)
The dire wolf's two backward records played the forward walk's keys 0 to 32, because the pack has no backward
walk and the record generator mapped the role to the walk's master. The wolf's paws stepped forward while it
backed up. #1565 corrected the travel of its four forward gaits and wrote the backward walk up as "a typed
travel" (1.17 m against 2.08 m): the stride measure reads the travel's sign from the feet, so it called the
forward-stepping loop a backward walk of 2.08 m. The warg, the elephant and the spider each have a backward
clip whose planted feet move the other way.
- **Why missed:** `measure` was made sign-blind on purpose, so that a backward walk measures like a forward
  one, and nothing else compared the two rows. The measure of 2026-11-24 printed a stride and no direction.
- **Prevent:** `tools/check_gait_stride.py` fails a backward row whose planted feet move the way the walk's
  do. A creature with no backward master gets one from its walk: a record whose second source is under its
  first plays its master backward (vanilla `camel_walk_backwards` plays 45 to 1 on the camel's backward rows;
  `blocked_slashright_2h` is a one-shot case), so the wolf's two records play the walk
  32 to 0 and no new master is needed.
- **Source:** issue #1591; `tools/tests/test_gait_stride_creatures.py` (`BackwardDirectionTests`,
  `ReversedRangeTests`), `tools/tests/test_dire_wolf_gait_plan.py`;
  [animation system map](../../reference/bannerlord-animation-system-map.md), "Source 1, Source 2".

### A loop is its master's whole cycle: hold the first key to the last (#1565, 2026-11-24)
The pack's dire wolf canter played keys 1 to 16 of a gallop master keyed 0 to 16. Keys 0 and 16 are one pose, so
the cut loop skipped one interval and the paws jumped up to 0.39 m at each seam. The stride measure passed it:
the median speed of the planted keys does not see a seam.
- **Why missed:** the author kept the range "as the pack made it" and measured only the stride. The Codex
  pre-review decoded the keys and compared the range's two ends.
- **Prevent:** a test that measures a gait's stride on its master also holds the loop closed (the paws at the
  first key and at the key after the last agree within 0.02 m) and each paw planted at least twice. A range that
  a pack cut is evidence of nothing.
- **Source:** issue #1565; `tools/tests/test_dire_wolf_gait_plan.py`
  (`test_each_gaits_loop_closes_and_each_paw_is_planted_in_it`).

### A flag read per package is blind when one package holds many clips

- **Why missed:** `tools/verify_mount_assets.py` tested a movement clip for `quad_movement` by searching the whole file of the package that holds it. That was right while every creature kept one clip per `_anm.tpac`. The war chariot's rig is one package with 75 clips, so any tagged clip made all 29 movement clips pass, and three untagged ones went unseen. `tools/audit_mount_parity.py` read the same clips one by one and said the opposite, and its rule was too strict the other way: it called every untagged movement clip a crash, while the vanilla horse binds untagged clips on six of its seven in-place rows. The first fix still searched the clip's metadata for the text `quad_movement`, so the same text in a source name would have passed, and the second searched everything after the usage count, so the text inside another record's numbers would have passed (Codex, twice, 2026-11-24).
- **Prevent:** read the tag as a record of the usage list in the clip's own metadata (`verify_mount_assets.quad_tagged` over `clip_metas`, which the audit calls too), never as a text in the file or in the metadata: walk the fields to the list, then each record by its own size (`USAGE_PAYLOAD`), and require the walk to end at the last byte. On 2026-11-24 that walk ended exactly at the end of the metadata for all 534 creature clips of the Armory and all 6,177 vanilla clips, and agreed with the text search on every one, so the stricter read changed no result. A search narrowed twice is still a search: when a format has records, read the records. A rule about what the engine needs is measured on vanilla first: of the horse's 29 base locomotion clips, six of the seven bound on in-place rows (direction and turn `none`) carry no tag (`audit_mount_parity.VANILLA_UNTAGGED_MOVEMENT_ACTIONS`; the seventh, `horse_stand_for_movement_data`, is tagged), so a mount's clip on those rows may go without, and a clip on a row that moves may not. What the engine reads of an untagged in-place clip is not traced. Pins: `test_a_lost_tag_is_not_hidden_by_a_tagged_clip_in_the_same_package`, `test_the_tag_is_a_record_of_the_usage_list_and_not_a_text_inside_one`, `test_metadata_that_does_not_parse_counts_as_untagged`, `GaitTagTests`.
- **Source:** the rig replacement of 2026-11-23, [chariot.md](../../features/chariot.md) "The rig since 2026-11-23".

### Judge a skinned part against the part it lies on, at frames of the real clips; a pose render starts from the rest normals (2026-11-27)
Four of the five Rhûn horse armours passed every pose gate and came apart in the game's clips. Each plate was rigid
on one bone while its backing followed the skin, so neighbouring plates parted by up to 766 mm in the gallop. The
pose gates tested a hind leg 30 degrees back; the gallop clip swings it 41.9 degrees.
- **Why missed:** the gates counted armour inside the skin, contacts with the cart and strap crossings, each against
  the body or at rest. None measured how far a part moves against the part under it, and none posed the rig with a
  frame of a real clip. The first render script that did pose it read the loop normals it had set at the previous
  pose and turned them again, so its pictures showed a black patch that was not in the mesh (3,269 dark pixels for
  one frame inside a pose series, 550 for the same frame rendered alone), and a check failed a build on it.
- **Prevent:** measure the slip of each plate against its backing and against the nearest plate, in the gate poses
  and at the worst frames of the gallop, trot, walk and idle clips. A skinned plate takes the weights of the surface
  it is fastened to. A pose render sets its normals from the rest pose at every pose, or renders each pose in a job
  of its own.
- **Source:** [chariot.md](../../features/chariot.md), "The armours in motion"; the work folder's records
  `pose_scatter_study_2026-11-27.md` and `lane9_armour4_2026-11-27.md` (not in the repo). No issue: the maintainer
  waived the public issue for the chariot work.

### A gate that reads LOD0 only passes a build whose far levels fail; a checker's clause names its levels and poses (2026-11-27)
The maintainer looked at three imported chariot sets in the Modding Kit from straight above and found cloth through
the neck lames of two. Every gate had passed. The fault was different at each level: one armour showed 48 cm2 of
lining at LOD0, 124 at LOD1, none at LOD2 and LOD3, 99 at LOD4 and 224 at LOD5. The first repairs then failed for
the same reason one level on: lames lifted by 2 mm at LOD0 were lifted by 35 mm at LOD5 and crossed the yoke; a new
strap had its ring at LOD0 to LOD2 and none at LOD3, so its end stood 14 mm in the air; a map repair changed pixels
that only faces 3 m away read.
- **Why missed:** the cover, clearance, link and slip gates measured LOD0, and the far levels were judged by
  triangle counts and back faces. No check looked from above, the view of a commander and of the Kit. The map tool
  chose its pixels by where they were baked and not by the faces that read them. Two lanes edited shared build
  scripts behind switches while a third built with them, before the proof that the default path was unchanged.
- **Prevent:** measure what shows through an armour field from straight above at every level, at rest, in the neck
  poses and in the idle clip. Count crossings with the cart at every level and pose against the installed build.
  A strap's joint exists at every level that has the strap. A map change is accepted by the pixels that the faces
  near the changed part read. An opt-in edit of a shared build file gets its default-path proof before another
  lane builds with it. A checker's pass clause names its levels and poses: a clause on the distance to the yoke,
  written for the far levels, refused a good build on a 5 mm change at LOD0 with no contact.
- **Source:** [chariot.md](../../features/chariot.md), "His look at the sets in the Kit from above"; the work
  folder's records of 2026-11-27 for the lacquer and horned sets and the top view study (not in the repo). No issue:
  the maintainer waived the public issue for the chariot work.

### A check that classes what shows by geometry misses colour that an older bake left in the texture (2026-11-27)
The sun armour's neck showed red through its lames. A build that lowered the lining measured 0 cm2 of lining
through the lames from above, and thin red streaks still showed in every render. With the lining drawn green
the streaks stayed red: they were red pixels in the lames' own texture, about 6 percent of the lame surface,
mostly a red frame round each lame's tile that the lame edges reached. The maintainer would have read them as
the cloth he had ordered gone.
- **Why missed:** every measure asked which part's face a ray meets first. None asked what colour that face
  shows. The maps had been baked when the lining still stood through the lames, and later builds kept them byte
  equal on purpose.
- **Prevent:** beside the geometry measure, count the pixels of a neighbour's colour on a part's faces, textured
  with the staged maps, and test a doubt by drawing the neighbour in a flat colour. When a part moves out of
  another, look at the part's texture tiles and their padding too. Keep "maps byte equal" as a proof of no side
  effect, never as a proof that the maps are right.
- **Source:** [chariot.md](../../features/chariot.md), "His look at the sets in the Kit from above", the sun set;
  the work folder's checks of set C of 2026-11-27 and its texture colour study (not in the repo). No issue: the
  maintainer waived the public issue for the chariot work.

### A check must render the view the maintainer looks from (2026-11-27)
After the repairs of the morning the maintainer looked at the sun and lacquer chariot sets again in the Kit, close and
from above and behind the withers, and rejected both. The sun set's neck read as many thin strips with ragged ends
(six lame islands a side, five painted flutes each); the lacquer set's back plate had red teeth through its gold rear
rim where it lay over the rump shell (24 to 317 teeth samples at the levels of the installed build, 90 to 140 crossings
at LOD0 to LOD3). The sun set's checks had looked from 7 m straight above and from the side; no check had looked at the lacquer set's
junction of back plate and rump shell. The session's first
reading of his lacquer picture was also wrong: it sent the builder to the neck end, where the measure found 134.1 to
164.6 mm of clearance and no crossing, and the junction showed only when the builder rendered the whole back from the
yoke to the tail.
- **Why missed:** the sun set's checks measured red cloth and clearances from 7 m above and from the side. None
  rendered the view he sees, and none looked at the junction of the back plate and the rump shell at all. A picture
  of his that was not saved (the lacquer set's) was read by the session alone.
- **Prevent:** every check of a neck, or of a junction of two armour parts, renders the maintainer's view (close, above
  and behind the withers, lit, LOD0 and LOD1), at rest and in the idle clip's head-low frames, and the session looks
  at that picture before an install. When a measure finds no fault where an order points, render the whole area in
  that view, mark the suspect place on the picture and ask him, before building.
- **Source:** [chariot.md](../../features/chariot.md), "His second look at the lacquer and sun sets"; the work
  folder's check records of set C and set D of 2026-11-27 (not in the repo). No issue: the maintainer waived the
  public issue for the chariot work.

### A stack of bands that is clean at rest is looked at in the idle clip's head-low frames, and its liner is matt and dark (2026-11-27)
The sun armour's neck was rebuilt as eight wide bands, and the maintainer called them "way better". The first check
said NOT READY. At rest, in the turns and with the head down there was 0.00 cm2 of red cloth at LOD0 and LOD2 to LOD4 (at LOD1 from his
view 0.34, 0.18 and 0.36 cm2, two specks); in the idle clip, frames
207 to 219 (the head low), the lining showed through and between the bands: 21.29 and 12.77 cm2 at LOD0, 30.62 and
19.73 cm2 at LOD1. The session had named the cause as bands rigid on one bone mix, and put it in two orders, to the neck
builder and to a barding lane, without reading the design file. The builder read it: every band vertex already carries
the smooth skin weights (528 vertices in 273 weight sets at LOD0), and a test that moved the rest shape onto the posed
neck as one rigid block showed more lining, not less (52.4 to 56.8 cm2 against 31.3 to 35.1 cm2 posed). Each band laps
the next toward the withers by 22 to 29 mm at the crest, so every slot opens toward the driver, and with the head low
he looks into the slots. The cure was the lining: a matt dark liner (colour 34, 34, 33) in place of the red one. Red by
colour fell to 0.00 cm2 in all 175 idle frames, and the second look said READY.
- **Why missed:** the lane's checks measured rest, the turns and the head-down pose, and the head-low frames of the idle
  clip are the one place where a lap that opens toward the viewer shows its slots. A bright liner turns each slot
  into a red line, the red cloth he had ordered gone that morning. The cause went into the orders without a read of
  the file that builds the neck.
- **Prevent:** look at a neck of overlapping bands in the idle clip's head-low frames from his view before it goes to
  a check. The liner under a stack of bands or plates is matt and dark. A cause that goes into an order is read from
  the file that holds it first, and a test that separates view from motion (the rest shape carried rigidly onto the
  pose) comes before a weights change.
- **Source:** [chariot.md](../../features/chariot.md), "His second look at the lacquer and sun sets"; the teardown
  record [2026-11-27-sun-armour-neck.md](../../knowledge/teardowns/2026-11-27-sun-armour-neck.md); the work folder's
  lane and check records of set C of 2026-11-27 (not in the repo). No issue: the maintainer waived the public issue
  for the chariot work.

### A fitted hit capsule on a bone the donor left bare can hang the game (2026-12-01)
On 2026-09-24 the hill troll's physics were copied from Native's `human_skeleton` and its hit capsules were fitted to
the skin, after a reset that gave every body a fresh fit. The human's toes have no hit capsule and no joint; the
fit gave the troll's toes one each (radius 0.28). On v1.5.7 a blow on a bone with a capsule and no joint, under a
jointed bone, starts a hit-IK chain whose solver (RVA `0x756B00`) loops for ever, so a struck troll toe can freeze the
game. Nobody saw a freeze: the rule came from an outside SDK's notes, read during an adoption review.
- **Why missed:** the copy kept the donor's joints and replaced its capsules, and no check compared the two. A capsule
  where the donor had none read as better coverage (99.4% of the skin inside a capsule), never as a new risk.
- **Prevent:** `tools/tpac_skeleton_copy_physics.py` refuses such a result, dry run included, and
  `python tools/audit_hit_ik.py` reports any such bone on a skeleton a humanoid monster uses. When a tool adds data
  the donor or vanilla source lacks, name each added item and ask what the engine does with it.
- **Source:** #1682; [hit-ik-hang.md](../../reference/hit-ik-hang.md).

### "Only the Kit writes it" was a limit of what we had read, not of the file (2026-12-01)
Since #616 (2026-09-17) the rule was that only the Modding Kit can write a `RuntimeDataCache` entry, so every package
`tpac_clone_metamesh.py` wrote waited for a Kit save, and `check_rdc_entries.py` could only say the file was absent.
A community Blender add-on (Bannerlord Bridge) writes the file itself. Its layout, measured on the Armory, is a
20-byte header and 145-byte rows, and a mesh row carries the xxHash64 of the edit data it was cooked from. A clone
keeps its source's edit data, so its cache file can be assembled from rows the Kit already wrote: for the #616 clone
package the result is byte identical to the Kit's file.
- **Why missed:** the September work proved that a package without the file is invisible and stopped there. Nobody
  opened a cache file to see what it held, and "the editor writes it" hardened into "only the editor can".
- **Prevent:** a rule of the form "only tool X can produce file Y" names what was read to reach it. Before it goes
  into a tool's docstring, parse one instance of Y and record its layout or the point where the read stopped. After
  any tool rewrites a mesh package, run `python tools/tpac_rdc.py check`: a `STALE` row means the cache no longer
  belongs to the package.
- **Source:** #1674; [adopt-bannerlord-bridge-2026-12-01.md](../adopt-bannerlord-bridge-2026-12-01.md);
  [rdc-format.md](../../reference/rdc-format.md).

### Dump a Kit-imported skeleton before the game run that tests it (2026-11-29)
On 2026-11-28 a twin of the chariot skeleton at a warg's bone lengths went into the Modding Kit as a new FBX, to test
whether the chariot's clips play on it. The first unattended battle on that package passed its step (six riders
mounted, 9.9 m/s in the charge, the twin skeleton's name and 60 bones on the result line) and showed no warg in any
picture. The package held what a Kit import of a skeleton always writes: usage `other`, every body `none`, no joint.
After `tools/tpac_skeleton_transplant.py` wrote bodies and joints, the next run drew the team. The repo already held
this fault twice: row 8 of the failure table in `creature-mount-authoring.md`, and section 13 of
`lotrlome-warg-changes.md`, where the same empty data made the warg invisible on 2026-08-31. One command on the
package before the run would have shown it.
- **Why missed:** the session planned the test from the chariot's own notes and its test steps, and read neither the
  authoring guide's failure table nor the trap sheet for creatures before the run. The post-deploy gate
  (`tools/verify_mount_assets.py`) did not judge the physics data, so the guide's row was a thing to remember. The
  step's pass rule reads speeds and names, and a mount with no drawn mesh has both.
- **Prevent:** `tools/verify_mount_assets.py` fails a mount skeleton with no typed body or no joint (check 4 of its
  header), and the trap sheet for creatures has the row "Kit skeleton import". Before a game run that tests a new or
  re-imported skeleton, run that gate, or `tools/tpac_skeleton_dump.py` when the creature has no entry yet. A session
  reads every picture of a run: a result line cannot say that a mesh was drawn.
- **Source:** [chariot.md](../../features/chariot.md), "The warg team test (2026-11-28)"; the run folders
  `20261128-222019` and `20261128-222606`. No issue: the maintainer waived the public issue for the chariot work.

### Measure where a rig's root stands before you write a geometry rule on it (#1719, 2026-12-03)
The wheel strip first reached from the agent's position to 3 m behind it, because the horses were thought to carry the position as on a common mount. On `horse_skeleton_chariot` the agent's position is the middle of the axle and the animals reach from 1.4 to 3.9 m before it, so most of the strip lay on the empty road behind the wheels.
- **Why missed:** the rule came from the mount's body capsule and the design text, and nobody posed the rig.
- **Prevent:** before a rule uses a distance from `Agent.Position` on a creature or vehicle rig, pose the shipped clip and read the bone and mesh bounds along the heading, and write the measured numbers beside the rule.
- **Source:** [role-effects.md](../../features/role-effects.md), "Knockdown by the wheels".
