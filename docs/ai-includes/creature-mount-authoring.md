# Creature Mount Authoring — the complete workflow

How to take a non-humanoid creature from raw assets to a **rideable, battle-stable mount** in
TAOM (the workflow was proven on 1.4.5 → 1.4.6; see "The engine-bump
protocol" near the end). Distilled from the two campaigns that proved every step the hard way:
the **war elephant** (2026-06-03 → 06-10, upstream-pack port) and the **giant spider**
(2026-06-04 → 06-12, custom skeleton + custom clips — the maximal case). The warg
(in the Armory) is the always-on reference implementation: when in doubt, do what the warg does.

**Architecture in one line:** a creature mount is a vanilla cavalry spawn — a rider TROOP with a
Horse-slot ITEM whose `HorseComponent` names a `Monster`; the engine does all mount work
(movement, blows, deaths, rider seating) off that Monster's data surfaces, and TAOM layers
attacks on top with a per-agent behavior tree. **No spawn patches, no detached combatants** —
that architecture was built twice and deleted twice (see spider.md "the three architectures").

Companion docs: [spider.md](../features/spider.md) (architecture + every RCA),
[elephant.md](../features/elephant.md), [spider-skeleton-animation-pipeline.md](../features/spider-skeleton-animation-pipeline.md)
(asset pipeline), [lotrlome-spider-mount-changes.md](../reference/lotrlome-spider-mount-changes.md)
(external-module change ledger), [mount-and-rider-runtime.md](../reference/engine/mount-and-rider-runtime.md)
(engine internals).

---

## 🐏 FIRST: is this a RESKIN? Then most of this document does not apply

Everything below was distilled from the war elephant and the giant spider, both of which ship **their
own skeleton and their own authored clips**. That is the maximal case. If your creature's mesh is
skinned to a skeleton the engine has **already registered**, you are on a far shorter path and
following the phases literally will cost you weeks of unnecessary work.

Worked example: the **Dwarven war ram** (issue #515, [war-ram.md](../features/war-ram.md)). Its meshes
are skinned to the stock vanilla **`horse_skeleton`**, bone for bone, so its Monster is the vanilla
`horse_2` shape (`as_war_ram` is a three-line child of `as_horse` holding the one bespoke clip, the
head-butt, since 2026-09-18; before that it named `as_horse` directly, which is all a pure reskin needs):

```xml
<Monster id="taom_war_ram" base_monster="horse" action_set="as_war_ram"
         weight="320" hit_points="160"
         jump_acceleration="7.5" relative_speed_limit_for_charge="4.0" />
```

`Monster.Deserialize` copies `Flags`, `ActionSetCode`, `FemaleActionSetCode`, `MonsterUsage` and every
capsule field from the base, and any attribute the derived Monster does not name keeps the inherited
value. So that seven-attribute element inherits `Mountable`, `family_type="1"`,
`monster_usage="horse"`, `num_paces="6"`, every bone name, the slope block and **all twelve rein
attributes**.

**Phases 1 to 5 below are then skipped outright.** No clips, no `quad_movement` tagging, no
`action_types`, no `action_sets`, no `monster_usage_sets`, no rider partial. The war ram authored
**zero** animation data. As a direct consequence every reskin of this kind inherits vanilla's complete
rein surface, so it sidesteps gotcha 18 rather than adding to it.

**A second reskin on the same rig can borrow the first one's clip by naming its action set.** The great
elk (#636, [elk.md](../features/elk.md)) names the ram's `as_war_ram` instead of a set of its own, so the
ram's head-butt, authored on the engine `horse_skeleton`, plays on the elk as an antler charge, and the
elk authored no animation data at all. The cost is coupling: a change to that set or clip reaches both
creatures. Give the second creature its own set the day it gets a clip of its own. Mounting a culture's
LORDS on a new creature has a second stop: the generated `equipmentsets/taom_lord_template_equipment.xml`
copies the culture's first `bat_template` roster into the lord and ruler templates the engine hands to new
heroes, and its generator is not safe to rerun (elk.md, "Who rides it").

**A creature bought on its OWN rig can still become a reskin, and keep its own animation.** The Animalia
elk and moose (Fab, #646, [animalia-elk-moose.md](../features/animalia-elk-moose.md)) ship a quadruped rig
the engine does not know. Instead of Phases 1 to 5, `tools/blender/reskin_animalia_to_horse.py` bends each
mesh onto `horse_skeleton` keeping the pack's own weights, and `tools/blender/retarget_animalia_to_horse.py`
moves the pack's clips onto the same skeleton through the same fit, so the Monster stays the `horse_2`
shape and the action set is a child of `as_horse` overriding the actions the clips fill. Measure first:
after one uniform scale the legs and spine must sit within about 10 cm of the horse's joints. A body that
cannot take horse proportions (the moose's neck is half a horse's) keeps its own through a per-animal
profile, at the price of joints that no longer sit on the horse's (the moose's head pivots 0.54 m off). The full
procedure, every stage with its tool and gate: [quadruped-pack-to-horse-skeleton-workflow.md](quadruped-pack-to-horse-skeleton-workflow.md).

### The price of a reskin: you inherit the donor's BEHAVIOUR, not just its animations

This is the one thing a reskin must understand, and it is the opposite of the custom-skeleton case.

A creature with a bespoke usage set owns its whole `act_<creature>_*` vocabulary. Nothing else in the
game fires those actions, so picking one for a behaviour-tree attack is safe by construction. **A
reskin shares its vocabulary with the engine**, and the moment it does, "our code never fires this"
stops implying "nothing fires this".

The war ram got this wrong **twice**, the second time while fixing the first:

| Action | Type | Why it was wrong |
|---|---|---|
| `act_horse_rear` | `actt_rear` (`ActionCodeType.Rear = 47`) | The inherited `horse` usage set declares `rear_action="act_horse_rear"`, so the engine fires it on every damaged mount. Worse, `Agent.Mount` reads `mountAgent.GetCurrentActionType(0) == ActionCodeType.Rear` and **refuses the mount while true**, so forcing it each cooldown made the ram briefly unmountable in combat |
| `act_horse_strike_front` / `_back` | `actt_mount_strike` (`ActionCodeType.MountStrike = 52`) | The clips are the horse's hit reactions, `horse_hit_from_front` / `_back`: the creature flinches as though hit while you emit damage. The TYPE is harmless: `Agent.IsInBeingStruckAction` tests `MBMath.IsBetween(type, 48, 52)`, which is half-open, so it reads 48 to 51 (`StrikeLight` .. `StrikeKnockBack`) as being struck and NOT `MountStrike` (52) (corrected 2026-09-18; the warg's `actt_mount_strike` attacks play) |

**The fact underneath both: the vanilla horse rig's only attack clip is the kick.** Horses deal damage
through charge collision, so `monster_usage_strikes` is the mount's hit-REACTION table, not an attack
table. The rig's only genuinely offensive action is **`act_horse_kick`** (`actt_kick`,
`ActionCodeType.Kick = 28`), which the ram attacked with until 2026-09-18. If a horse-rig creature needs
to attack with anything other than a kick, that clip does not exist and must be authored: the ram's
head-butt was, on the engine `horse_skeleton` (`docs/reference/bannerlord-skeleton-authoring.md`), and is
bound as its own action `act_war_ram_butt` (same `actt_kick` type) rather than by re-pointing
`act_horse_kick`, which the inherited usage set fires itself as `kick_action`.

**So before binding ANY action on a reskin, establish three things:** its type in `action_types.xml`;
whether the inherited `monster_usage` set names it in a **verb slot or table** (which means the engine
fires it too); and whether the engine **branches on that type** anywhere (`ActionCodeType`,
`AgentActionFlag`, `IsInBeingStruckAction`). `ActionIndexCache` + `AnyUnresolved()` answer only "is
this name real", which both wrong choices passed.

Two more reskin-specific notes (and where the size lives: a creature can carry it on its Monster as TAOM's
`taom_body_length`, which TAOM copies into every Horse item naming the Monster at game init, so the Monster file
is the one place to resize it and a profile with `reachScalesWithBody` keeps its attack reach in step:
[monster-size.md](../features/monster-size.md); the great elk and the Animalia elk and moose do):

- **`body_length` scales the mount only; derive your own distances from it.** The managed trace
  predicts a scaled rider (`EquipmentIndex.ArmorItemEndSlot` and `EquipmentIndex.Horse` are the same
  value, 10, the scale block in `Mission.BuildAgent` has no `IsMount` guard, and the rider is built
  with the Horse item in slot 10), but in game the rider is not resized: the 3x mumakil's rider stands
  at 1x beside its 1x crew ([mumakil.md](../features/mumakil.md), "RESOLVED"). This doc said the
  opposite until 2026-09-23, and the elk shipped at 100 for a night because of it. What does NOT
  scale is anything your own code positions against the mount (a platform, a seat offset, an attack
  reach measured from the centre): read the live `Agent.AgentScale` (the elk and the Animalia animals, through
  `reachScalesWithBody` and `ElephantLikeReach`), or, where a prefab is baked for one size and the Monster must
  carry none, a scale constant pinned to the item (`ElephantConfig.AuthoredScale`).
- **You inherit the donor's SKELETON, not the donor's SADDLE.** Where the seat is modelled is a
  property of the mesh you authored, not of the mount system, and the two vary independently. The
  vanilla horse carries a saddle on the mount body, and so does the warg
  (`warg_low_fur_with_saddle`, with a separate `warg_saddle` harness on top). The war ram does not:
  `sk_eb_goat_a` and `sk_eb_goat_b` are bare pelts and every seat lives on one of the eight
  `sk_eb_goat_bard_*` harness meshes. The spider has no seat either way, because no spider harness
  item was ever authored and its rider still sits on bare carapace.
  **So do not reason about this from the donor rig: ship a harness and fill the slot in every
  roster.** `MOUNT_WITHOUT_HARNESS` requires it. Getting it wrong is silent, and it has shipped
  twice: `ironpass_ram_herder` bareback with the omission written up as deliberate, and the spider
  rider, still open (2026-09-06, gotcha 19).
- **The campaign-map variant comes free.** The map mount visual resolves
  `monster.ActionSetCode + "_map"` (`SandBox.View`, three call sites), so a creature reusing `as_horse`
  gets `as_horse_map` without authoring it. A custom skeleton must author its own `_map` child.
  The sibling `_town_and_village` child is a different matter: see the correction under Phase 4.

## ⚠️ REPLACING FBX / TPAC FILES — read before EVERY refine cycle

**Animation refinement is constant; the asset-swap is where a working mount silently breaks.** A
Blender rework → Kit recompile → deploy of new `_anm`/`_geo` tpacs can drop something the
deployed XML still depends on, and most failures are SILENT (riderless spawn, no crash) or only
crash in-mission. **Back up first** (rename the old file to `*.backup` — already standard here),
then know these requirements BEFORE replacing, and run the gate AFTER.

> ## 🛑 IF A REWORK BROKE A WORKING CREATURE: RESTORE THE BACKUP FOLDER FIRST — DO NOT REBUILD
>
> **The single most expensive lesson of the 2026-06-14 spider session.** When a Blender/Kit rework
> breaks a previously-working creature, the FIRST move is to **restore the whole-creature backup
> folder** the user takes whenever a creature works — NOT to surgically rebuild the skeleton / clips
> / physics. That session spent ~a full day reconstructing a skeleton (physics transplant), clips
> (`_anm` regen), and chasing native AVs (launch → thumbnail → battle-spawn `sound_and_collision`),
> when the **proven working bundle already existed** in a dated backup folder. Restoring one
> `spider_correct_geo.tpac` from it fixed in one copy what hours of surgery could not.
>
> **Where the backups live** (ask the user; these are the known TAOM locations as of 2026-06-14):
> - **`E:\LOTRAOMAssets\_tpac_backup_<YYYYMMDD>\<creature>\`** — the user's "whole folder when it
>   worked" backup (has `spider\` + `elephant\` subfolders: the live `Assets/creature/<c>/` mirror —
>   `animations/`, `meshes/`, `textures/`, the `_geo`/`_anm` tpacs). **This is the gold copy.**
> - `E:\LOTRAOMAssets\Elephant\_backups\`, `E:\LOTRAOMAssets\_auto_workspace\_backups\`,
>   `E:\spider_anim_backup_<date>\` — older / workspace backups.
> - My session-made backups (`_spider_rebuild_backup_<date>\`, `*.bak-*` siblings) capture the
>   BROKEN/intermediate states — NOT the working one. The user's `_tpac_backup_<date>` is the working one.
>
> **How to tell the working bundle from a broken one** (before restoring): the working skeleton has
> `Usage='horse'` + per-bone bodies + N-1 D6 constraints (`tools/tpac_skeleton_transplant.py <tpac>
> <skel> --dry-run`), and a **distinct skeleton `owner_guid`** from the raw 5/1 source. A raw skeleton
> (`Usage='other'`, 0 constraints) launch-crashes; a mesh-only re-export goes riderless. Hash-diff
> (`Get-FileHash`) the backup vs the live bundle to confirm they actually differ before copying.
>
> Only rebuild from FBX if NO working backup exists. Even then, clone the **warg's** working
> skeleton+collision setup (a 49-bone single-mesh creature mount that builds cleanly) rather than
> authoring from scratch, and test incrementally: launch → thumbnail → spawn → battle.

### The ways a re-export breaks a working mount (all observed)

| # | What the swap drops | Symptom | Detect | Fix |
|---|---|---|---|---|
| 1 | **The Skeleton resource** — a mesh/geo re-export ships **mesh-only**, dropping `<creature>_skeleton` | `CreateAgentSkeleton("<creature>_skeleton")` → null → **RIDERLESS mount** (graceful, NO crash — easy to miss) | the skeleton must exist as a `type=Skeleton` resource in a **live (non-`.backup`) loose tpac**, exactly like the working elephant (`elephant_skeleton` **bundled with the mesh** in live loose `mesh/adod_elephant_geo.tpac`) | **Re-BUNDLE it into the new mesh tpac**: `tools/tpac_skeleton_inject.py <new_mesh.tpac> <backup_with_skeleton.tpac> <skel_name> <out.tpac>` → skeleton + meshes in ONE tpac (the proven structure). Do NOT use `tpac_skeleton_extract.py` (a STANDALONE skeleton-only tpac CRASHED the engine — recursive worker-thread native AV; spider 2026-06-14). Do NOT rename the action_set's `skeleton=` to a mesh name; do NOT fully revert (the backup's un-split mesh re-hits #4). RCA: spider 2026-06-13/14 |
| 2 | **The `quad_movement` tag** on a measured-gait clip (Kit recompile loses it) | `Skeleton.TickAnimations` AV (`+0x10`) on the FIRST mission tick, every mount context | byte-scan each `monster_usage_movements`-bound clip's deployed `_anm.tpac` for `quad_movement` | byte-graft the tag from a tagged sibling (spider.md "How-to"), or re-tag in the Kit |
| 3 | **A binding target** (a rename orphans an `animation="X"`) | degenerate record → AV / null when resolved | every `animation=` in `as_<c>` + children + the rider partial must resolve to a real resource in a deployed tpac | re-point the binding to the correct existing clip; never bind a name no tpac carries |
| 4 | ~~**The mesh split**~~ **retired (corrected 2026-06-13)** | none | there is no per-mesh bone limit; the only cap is `Skeleton.MaxBoneCount = 64`, a skeleton-total cap | never split a body for bone count; split a mesh only for a separate sub-mesh such as the warg's `warg_low_fur` (cloth-driven). See [lessons/animation-skeleton.md](../reviews/lessons/animation-skeleton.md) |
| 5 | **HorseHarness on the mount** suppresses the Horse item's `<AdditionalMeshes>` | always-render parts (a chariot's cart) vanish the moment a harness is equipped | native mount-compositing drops Horse-item AdditionalMeshes when the HorseHarness slot is filled (chariot 2026-06-13: barding dropped the cart) | put anything that must ALWAYS render (vehicle/cart/reins) in the **base mesh**, not `<AdditionalMeshes>`; leave only optional geometry (mane) as an AdditionalMesh. See [lessons/animation-skeleton.md](../reviews/lessons/animation-skeleton.md) |
| 6 | **Custom-skeleton harness** shipped as a standalone FBX | **Kit CRASHES on import** (native, no rgl_log) when the harness skin uses bones outside the stock horse skeleton (`B`-set, cart bones) and Type=horse is picked | the editor binds a standalone `_notused` harness to the built-in horse skeleton, which lacks the custom bones | build the harness mesh INSIDE the creature FBX that defines the skeleton (where `chariot_horse_harness_imperial_b` lives); the HorseHarness item references it by metamesh name. `family_type` on the Horse item + harness must match. See [lessons/animation-skeleton.md](../reviews/lessons/animation-skeleton.md) |

| 7 | **Editor-assigned materials.** An FBX carries only the material slots the DCC tool assigned; anything bound in the editor lives in the compiled tpac alone and does not survive a re-import | two symptoms that look unrelated: every colour variant renders as the base material, and the creature is absent in the world while a close-up UI preview looks correct, because the lost bindings sit one per LOD | diff the mesh-to-material bindings against the donor tpac before trusting the import. Resolve every 16-byte guid inside each mesh item against the material items in the tree, then compare the two sets per mesh | re-assign in the Modding Kit, per mesh per LOD. **Patching it from files needs the checksum recomputed:** adding a binding grows the item's metadata, and the item checksum is xxHash64 (seed 0) over the int64 metadata length plus the metadata (known since 2026-09-17, `tools/tpac_clone_metamesh.py`); the 2026-08-29 warg fix predates that and was made in the Kit. Warg 2026-08-29, [lotrlome-warg-changes.md](../reference/lotrlome-warg-changes.md) section 12 |
| 7b | **Colour variants through `<Materials>` on the Horse item need a `horse_body` sub-mesh tag.** `MountVisualCreator.SetMaterialProperties` (TaleWorlds.MountAndBlade.View) applies the chosen material with `SetMaterialToSubMeshesWithTag(mat, "horse_body")` on the BASE mesh and hands `AdditionalMeshes` only a colour factor | a `<Materials>` block on a creature authored without the tag does nothing, silently, and an `<AdditionalMeshes>` half never recolours either way (the spider, 2026-09-17: 0 `horse_body` hits in its tpac; Byak0's `warg_low` carries 3, which is why `warg_dark` works) | count `horse_body` in the mesh tpac before writing the block | tag the sub-meshes in the Kit, or clone the proven mesh per skin from files with `tools/tpac_clone_metamesh.py` (same-length name + material swap, fresh GUIDs, geometry verbatim, own tpac, and BOTH tpac hashes recomputed: the per-segment field is xxHash64 (seed 0) of the decompressed payload and the item checksum is xxHash64 of the sized metadata; then open the module in the Modding Kit and save so it cooks `RuntimeDataCache/<package GUID>.rdc`, because the client renders only cached packages and skips the rest with nothing in the log (a 1.5.7 report of a packages-only module drawing a prop with no entry: [tpac-static-prop-authoring.md](../reference/tpac-static-prop-authoring.md) "Second source"); the spider's `spider_variants_geo.tpac`), or have the artist ship one whole mesh per skin (the spider since 2026-09-29: KEYforce's `sk_spiders_a_geo.tpac`, four skins on one skeleton, which retired the clones). See [lotrlome-spider-mount-changes.md](../reference/lotrlome-spider-mount-changes.md) |
| 8 | **The skeleton's SkeletonUserData**, i.e. every bone's Body Type, mass and collision capsule plus all ragdoll joint constraints. A re-import rebuilds the bone definition and leaves the physics half empty | `Body Type: none`, `Mass 0.000`, `Collision Body Radius -1.000` and an empty Joints node in the Skeleton Inspector. Bones and `Usage` look correct, which is what makes it easy to miss | `python tools/tpac_skeleton_dump.py <tpac> <skeleton>` and compare Bodies and Constraints against a known-good compile. A healthy creature here has 48 to 61 constraints and typed bodies; a broken one has 0 and all `none` | if an older compile of the same skeleton survives, transplant it with `python tools/tpac_skeleton_swap.py <target> <source> <skeleton> <out>`, which keeps the donor item verbatim and re-points references. If none survives, `tools/tpac_skeleton_transplant.py` synthesises defaults. A humanoid on its own skeleton (the dwarf model) takes the human's instead, through `tools/tpac_skeleton_copy_physics.py` (`bannerlord-skeleton-authoring.md` "Ragdoll, IK and hit capsules for a humanoid on its own skeleton"). Warg 2026-08-31, [lotrlome-warg-changes.md](../reference/lotrlome-warg-changes.md) section 13 |
| 9 | **The FBX dialog's remembered settings.** The Kit keeps the last import's choices (unit, `convert_to_z_up`, the import flags) in `HKCU\Software\TaleWorlds\RGL\fbx_import_settings`, so a re-export imported later can carry different values from the first | the same FBX imports at a different scale or orientation, or without its skeleton, physics shapes or animations, with no error | `reg query "HKCU\Software\TaleWorlds\RGL\fbx_import_settings"`, and read every flag in the dialog before pressing Import | set them back to the values the working import used, then import again. First-run defaults are unit `mm` and `convert_to_z_up` on. yotthani, MithrilForge `docs/engine/modding-kit.md`@0a2f4761 lines 109-118 (Kit 1.5.3); key confirmed on TAOM's desktop 2026-10-15; the symptom column is inference from those defaults, not an observed incident |

Two more invariants the swap must preserve: the **skeleton resource NAME must equal the
action_set's `skeleton="…"`** (the Blender armature name becomes the skeleton name; the FBX-export
recipe renames the armature to `<skel>_notused` for *animation* clips so they don't register a 2nd
skeleton — but the *mesh* export must keep the real skeleton name), and **movement clips stay
in-place** (zero net root travel).

### MANDATORY post-deploy gate (run after every tpac/FBX replace, BEFORE battle-testing)

```
python tools/verify_mount_assets.py <creature>   # a key of the tool's CREATURES map
```

It statically checks all of #1–#3 (skeleton present in a live loose tpac, every measured-gait
clip tagged, no phantom bindings) and the raw state of #8 (the skeleton of the creature's first
action set with no typed body, or with no joint: the mount is built and no mesh is drawn), and exits non-zero on any FAIL. **PASS is necessary but not
sufficient**, it cannot see in-game behavior, so a PASS still requires
an **in-game spawn-with-rider check** (the mount must appear *with* its rider, not a lone rider).
A custom battle step under `/game-run` can make this check; when no run is possible, report it as owed
(`Not-tested:` trailer, `triage-needs-ingame`), never as passed.
Of #8 it sees only that raw state, not a partial loss: dump the skeleton and compare Bodies and Constraints to a known-good compile. And before ANY tool rewrites a tpac, make it re-serialise the file unmodified and prove the output is byte-identical to the input; a writer that invents a field the parser skipped corrupts every file it touches (see the 2026-08-31 TOC-size defect). It also cannot see #7: **diff the mesh-to-material bindings against the donor yourself after every re-import**, because a missing binding is not an error to any tool in this repo. Add a new creature to the tool's `CREATURES` config. Skeleton/tag/binding internals:
`tools/tpac_skeleton_scan.py` + `docs/tools/spider-skeleton-tpac-tools.md`. Lessons: `docs/reviews/lessons/animation-skeleton.md`.

---

### Rigging inherited art onto an existing creature skeleton (headless)

Art delivered as unrigged geometry can be bound to an existing creature's skeleton without opening
Blender interactively, provided the art was modelled on that creature. Proven on the fell warg,
2026-08-31.

Run Blender as `blender-launcher.exe -b --factory-startup -P script.py`. The raw `blender.exe` under
`WindowsApps` is ACL-locked and exits 126, and the launcher detaches, so the script must write its
results to a file rather than stdout.

1. Import the **rigged donor first**, then the unrigged meshes. Inherited art often names its
   geometry after the donor's (`warg_low.016`), and whichever loads first claims the name.
2. Pair each destination with the right donor part: body to body, fur to fur.
3. `data_transfer(data_type='VGROUP_WEIGHTS', vert_mapping='POLYINTERP_NEAREST',
   layers_select_src='ALL', layers_select_dst='NAME', use_create=True)`. The `NAME` selector makes
   the bone-name match structural. `use_create=False` on a target with no groups is a silent no-op.
4. `vertex_group_clean`, then `vertex_group_normalize_all`. Do **not** use
   `vertex_group_limit_total`: it breaks normalisation, and the shipped warg does not obey a
   4-influence cap either.
5. Purge empty groups by hand; no stock operator does it.
6. `parent_set(type='ARMATURE')`, not `ARMATURE_AUTO`, which would discard the transferred weights.
7. Export with `primary_bone_axis='Y'`, `secondary_bone_axis='X'`, `add_leaf_bones=False`
   (`True` turns 49 bones into 60 against a 64 cap), `axis_forward='-Y'`, `axis_up='Z'`,
   `bake_anim=False`.

Gate it before the Kit ever sees it: zero unweighted vertices, weight sums 1.0, no vertex group
outside the donor's bones, bounding box unchanged, armature modifier present. Then re-import the
exported file and check bone **tails** in world space, because the axis mistake above leaves heads
and bounding boxes correct while tails drift half a metre.

Do not rename the armature to `<skel>_notused` for a mesh export. The Kit enforces per-module name
uniqueness itself and will refuse the duplicate skeleton while still importing and binding the
meshes.

**What weight transfer cannot do** is invent geometry. Where the destination has no surface at a
donor bone, that bone gets no weight. On the fell warg the jaw transferred at 0.0043 of the warg's
mass and `JawEnd_M` got nothing, so it bites with its mouth shut. Check the bones your action set
actually drives before declaring a transfer complete.

## Phase 0 — Assets (skeleton, meshes, physics)

| Requirement | Rule | Failure mode if violated |
|---|---|---|
| Skeleton bone count | **≤ 63 bones** (engine cap is `Skeleton.MaxBoneCount = 64`; author ≤63 for a 1-bone safety margin) | import failure / corrupt rig |
| ~~Per-mesh bone palette~~ | **NO per-mesh bone limit (corrected 2026-06-13).** A single mesh skins the whole skeleton, elephant 59 active bones / chariot 54, one mesh each, both render. Do NOT split a body for bone count. Split a mesh ONLY for a genuinely separate sub-mesh (the warg splits `warg_low_fur` so the FUR cloth-simulates independently, cloth-driven, not bone-driven). |, (the old ~40 cap was a misdiagnosis; see `docs/reviews/lessons/animation-skeleton.md`) |
| Physics | bodies + joints transplanted onto the final skeleton in the same tpac | ragdoll-less corpses, collision holes |
| Hit capsules | fitted to the skinned mesh once skeleton and mesh are final: `tools/blender/export_skin_for_capsules.py`, then `tools/skeleton_hit_capsules.py fit` and `patch --apply`, then a Kit load (`docs/reference/bannerlord-skeleton-authoring.md` "Hit capsules") | blows and arrows pass through the creature: the Kit's default capsule is a rod a ninth as wide as it is long (elephant 2026-09-18: 48% of the skin hittable, the neck not at all) |
| Movement clips | authored **IN-PLACE** (zero net root travel) — the engine translates the agent | double-speed slide if root motion baked (verified vs warg 2026-06-03) |

## Phase 1 — Animation clips (the Kit, or the byte-patch emergency path)

**THE rule that cost a 6-hour RCA:** every **movement/gait clip** (walks, runs, turns-in-motion,
jump) compiled for a `movement_system="quadrupedal"` action set MUST carry the
**`quad_movement` Clip *usage*** (bottom of the Kit clip panel, below Flags — it is NOT a Flag)
plus **step points**, and gait sound needs the `make_walk_sound` Flag. An untagged gait clip
builds a null native gait structure → AV (`+0x10`) on the FIRST `Skeleton.TickAnimations` in
EVERY mount context: thumbnail, inventory tableau, mission. Detached (non-mount) spawns never
trip it — which is why the bug hides until the creature becomes a mount.
The one exception vanilla shows is a pace's in-place row (direction and turn `none`): the horse binds
untagged clips on six of its seven such rows (`audit_mount_parity.VANILLA_UNTAGGED_MOVEMENT_ACTIONS`).
A mount's clip there passes `tools/verify_mount_assets.py` only as a listed (action, clip) pair.

- Run clips serving the gallop pace also need the **`cyclic`** flag (the spider's run regraft).
- Non-gait clips (attacks, deaths, hits) must NOT carry `quad_movement`; their polish flags are
  per-category (attack: `client_prediction, lock_movement, enforce_all`; death:
  `make_bodyfall_sound, client_prediction, do_not_keep_track_of_sound, enforce_all,
  update_bounding_volume`; rear: `lock_movement, enforce_lowerbody`) — full Kit field map in
  spider-skeleton-animation-pipeline.md §3c.
- **A clip on a vanilla MOUNT rig (horse skeleton reskins) needs the vanilla horse recipe, or it never shows in
  battle.** A Kit-made clip starts at priority 0 with no flags; the viewer plays it, locomotion overrides it in
  battle. Every vanilla horse clip carries `enforce_lowerbody`; an attack is priority 34 + `enforce_lowerbody` +
  `enforce_all`, blends 0.2 / 0.4 (`horse_kick` = the warg attack's recipe). Table in
  [bannerlord-animation-clip-flags.md](../reference/bannerlord-animation-clip-flags.md) (the war ram, 2026-09-18).
- **Durable path:** set these in the Modding Kit and recompile. **Emergency path:** the
  byte-patch template graft (spider.md "How-to") — structurally validated clean by
  `tools/_scratch`-class verifiers on 2026-06-12, but treat it as a stopgap; recompile when the
  Kit is open anyway.
- tpac filename ≠ resource name. Validate every binding target against the **parsed resource
  inventory** (byte-scan the tpacs), never by name plausibility — a binding to a nonexistent
  animation compiles into a **degenerate record** that AVs when dereferenced (the
  `an_spi_attack_back` phantom, 2026-06-11). Sweep script pattern: scan candidate names against
  the module's tpacs + vanilla `Native/.../animation_clips.tpac`.

## Phase 2 — Monster XML (`Monsters/<file>.xml`, engine-registered via SubModule `<Xmls>`)

Copy the warg's shape (`LOTRLOME_Armory/ModuleData/Monsters/LOTR/lotr_monster_warg.xml`), then:

| Field | Value | Why (campaign evidence) |
|---|---|---|
| `num_paces` | **6** | every mountable monster is 6; the mount machinery indexes the gallop pace (5) |
| `family_type` | **1** (horse family) | family 1 carries vanilla's complete rider-death / dismount / rider-fall surface. The spider tried 11; no such surface exists for it. Harness isolation is done in C# (mount-lock), not via family. Keep 1 in the XML: since #1306 TAOM's Patch154 sets the warg, fell warg, dire wolf and spider to 11, 12 and 13 in memory after the load ([creature-saddles.md](../features/creature-saddles.md)). On v1.5.7 no installed DLL reads `FamilyType` in a single-player mission except the inventory and the mounted conversation gestures (#1306 engine review), so the rider-death surface claim is not re-checked there; the in-game check is owed |
| `<Flags>` | **EXACTLY** `Mountable CanRear RunsAwayWhenHit CanCharge CanWander` | **`CanAttack` is forbidden on a mountable monster** — it activates the engine's own attack-AI (`Agent_ai::set_attack_entity`), a code path NO working mount takes, and the site of the 1.4.6 charge-CTD (null `agent+0xAD8`, Event-Log-proven 2026-06-12). The BT bite/trample does NOT need it — the warg proves it. No other extras: no baseline mount declares any |
| Rein surface | the warg's five — `rein_handle_bone` + `rein_handle_left/right_local_pos` + `rein_collision_1/2_bone` — but **vanilla declares all twelve** | "warg-minimal is fine" has never been tested against a native change in the rein path, and v1.4.8 made one. The elephant and mûmakil declare **zero** while still being `Mountable`. See "The rein-attribute invariant" below |
| Rider adders | `rider_eye_height_adder`, `rider_body_capsule_height_adder`, `rider_body_capsule_forward_adder` | warg + vanilla horse parity (camera + rider capsule) |
| `rider_sit_bone` | a spine/chest bone | seats the rider; `rider_camera_height_adder` tunes camera |
| Slope block | `front/back_bone_to_detect_ground_slope_index` + `bones_to_modify_on_sloping_ground_*` | quadruped slope pitch (indices verified vs decompiled `MonsterExtensions`) |
| `sound_and_collision_info_class` | an existing class (`horse`) or author your own collision_infos (warg does) | footstep sounds/particles only — cosmetic |

### The rein-attribute invariant (measured 2026-08-10 on v1.4.8) — **UNVERIFIED risk, in-game test owed**

`Monster.Deserialize` reads **twelve** rein attributes (`TaleWorlds.Core.Monster`, v1.4.8): the five
in the table above plus `rein_collision_body`, `rein_head_bone`, `rein_head_left_attachment_bone`,
`rein_head_right_attachment_bone`, `rein_left_hand_bone`, `rein_right_hand_bone`, `rein_skeleton`.
An absent bone attribute resolves to bone index **−1** — unless the Monster sets `base_monster`, in
which case the base's value is inherited.

**In vanilla, "is `Mountable`" and "carries all twelve rein attributes" are the same set, with no
exceptions.** Measured across all 94 `<Monster>` definitions in the install:

| Monster | Module | `family_type` | `Mountable` | rein attrs declared | effective (after `base_monster`) |
|---|---|---|---|---|---|
| `horse`, `mule` | Native | 1 | yes | 12 | 12 |
| `camel` | Native | 2 | yes | 12 | 12 |
| `horse_2` | Native (`base_monster="horse"`) | 1 — inherited | yes — inherited | 0 | **12 — inherited** |
| `camel_unmountable`, `mule_unmountable` | Native (inherit `camel`/`mule`) | 2 / 1 — inherited | no | 0 | 12 — inherited |
| `chariot` | LOTRLOME_Armory | 4 | yes | 12 | 12 |
| `spider` | LOTRLOME_Armory | 1 | yes | **5** | 5 |
| `warg` | LOTRLOME_Armory | 1 | yes | **5** | 5 |
| `dire_wolf` (#1081) | LOTRLOME_Armory | 1 | yes | **5** | 5 |
| `taom_war_elephant`, `taom_mumakil` | LOTRLOME_Armory | 10 | yes | **0** | 0 |

TAOM breaks the pairing on four mounts. Rideability here is **declared, not inferred**: the
`<Horse monster="Monster.X">` items in
`LOTRLOME_Armory/ModuleData/LOTRLOME_items/LOTRAOM_horses.xml` (`spider_mount_a`,
`taom_war_elephant`, `taom_mumakil`, `taom_chariot_a`) and
the same file's three warg items (now in the Armory). The zero-rein shape is
upstream, not a TAOM authoring slip — ADOD_Beasts's own `elephant` Monster
(`ADOD_Beasts/ModuleData/adod_beasts.xml`) is likewise `Mountable` with zero rein attributes.

**Why this is newly worth testing.** v1.4.8 fixed a "horse rein visual bug when a mounted agent
died" — a native change with no managed diff, in a path that runs on **mounted-agent death**
(row N7, [v1.4.8-impact.md](../migration/v1.4.8-impact.md)). TAOM feeds that path a shape vanilla
never produces. **No crash is predicted and none is claimed here**; nothing offline settles it. The
test that does: kill a **ridden** elephant, mûmakil, spider and warg, and kill their riders while
mounted, and watch the deaths. The spider's 1.4.6 river battle covered rider deaths and spider
deaths with no rein defect reported ([spider.md](../features/spider.md) "The v1.4.6 engine-bump
campaign") — but that predates this native change.

**The cloth reins (2026-11-15).** A separate path reads `rein_skeleton` at spawn, not at death:
`MountVisualCreator.AddMountMesh` builds cloth reins for any harness with a `reins_mesh` at character detail above 2,
and all 45 installed harnesses with reins are family 1, so they fit the spider, warg, fell warg and dire wolf. A
player's hero on a dire wolf crashed at every mounted battle spawn (player case 2026-11-15). Patch153
([mount-reins-guard.md](../features/mount-reins-guard.md)) makes that call only when the Monster has a rein skeleton.
A new `Mountable` Monster without one is covered by it; one that gains a rein skeleton gets vanilla's cloth reins.

**Nothing gates it.** `tools/audit_mount_parity.py` contains zero occurrences of "rein"
(case-insensitive) and has no `sys.exit` at all — it always exits 0. Its Section A *does* print the
elephant's five missing rein attributes, but as five unlabelled rows among 57 attribute-presence
divergences, with no severity; `mumakil` is not in that presence comparison at all (Section A
compares spider vs warg vs elephant). If you add a rein rule, add it **repo-side**: the live Monster
files are in the unversioned `LOTRLOME_Armory` module, so a fix made
only there is silently reverted by a module reinstall (orientation.md, "Unversioned modules").

**Authoring rule going forward:** a new `Mountable` monster declares all twelve, or inherits them
via `base_monster`. Shipping fewer is a deliberate deviation — record it here and battle-test the
mounted death before calling the mount done.

## Phase 3 — action_types (typed verb surface)

The native dispatch is **TYPE-driven**. Declare, exactly:

| Action | Type | Notes |
|---|---|---|
| 12 falls: `act_<c>_fall_{right,left,roll,backwards,slow_right,slow_left}` + `_continue` siblings | `actt_fall` | the blow handler chains `<fall>_continue` on downed mounts; missing/untyped = `HandleBlowAux` AV |
| `act_<c>_rear`, `act_<c>_rear_damaged` | `actt_rear` | fires when the mount takes damage |
| `act_<c>_dash` | `actt_dash` | |
| `act_<c>_kick` | `actt_kick` | |
| `act_<c>_quick_stop`, `act_<c>_quick_stop_when_fast` | `actt_mount_quick_stop` | wire BOTH usage-set slots to these (the spider had an untyped idle in `quick_stop_action` — same lookup-miss class as the jump bug) |
| `act_<c>_hit_object`, `act_<c>_hit_object_while_falling` | `actt_hit_object` | |
| `act_<c>_strike_front`, `act_<c>_strike_back` | `actt_mount_strike` | the HEAVY trample rows |
| `act_<c>_strike_front_while_moving`, `act_<c>_strike_back_while_moving` | **UNTYPED** | the LIGHT (`is_heavy=False`) strike rows — warg-exact shape |
| `act_<c>_idle_1` | `actt_idle` | the upper-body pace-1/front row's dedicated typed idle (warg's `act_warg_idle_1`) |
| **`act_<c>_jump`** (the usage-set `jump_start_action`) | **`actt_dash` — NEVER `actt_jump`** | warg AND elephant both type it dash. A jump-TYPED action absent from the jump ROWS misses `jump_actions_map_` — tolerated on 1.4.5, **AV on 1.4.6** |
| movement/idle/attack/hit/death/taunt actions | untyped | bindings + BT use them |

## Phase 4 — action_sets

1. **The creature's set** (`as_<c>`, `skeleton=`, `movement_system="quadrupedal"`): bind EVERY
   action the usage set references (verbs, falls, strikes incl. while-moving, jumps via the
   global `act_horse_jump_*` family, movements, idles incl. `_1`, turns) to a **real, validated**
   clip. Also bind `act_horse_forward_canter` explicitly — the thumbnail/tableau pose resolves it
   (`as_warg` does the same).
2. **Children**: `as_<c>_map` (`base_set="as_<c>"`) is resolved by name for the campaign-map icon:
   `SandBox.View` builds the map mount visual with `MBGlobals.GetActionSet(monster.ActionSetCode + "_map")`
   at three call sites. Author it.

   **CORRECTED 2026-08-28: `as_<c>_town_and_village` is NOT the same kind of requirement, and the
   "missing child = native AV (elephant Crash #4)" claim previously stated here is unsupported.**
   Measured against the installed v1.4.8: **no managed code anywhere appends `_town_and_village`**
   (zero hits across the shipping and modules builds), and two shipping, rideable vanilla mounts ship
   without it. `as_camel` has `_map` but no `_town_and_village`; so does `as_horse_2`, which carries a
   real `<Horse>` item and is ridden by vanilla troops. Only `as_horse` has one. A native-side consumer
   cannot be ruled out from managed decompilation, but the vanilla counter-examples make the crash
   attribution very unlikely, and it should not be repeated as fact. Author one if you want parity with
   `as_horse`; do not author one believing it prevents a crash.
3. **The rider partial**: a partial `<action_set id="as_human_warrior">` block mapping every
   creature usage-set action to a RIDER overlay clip (`rider_warg_*` + vanilla `rider_fall_*`).
   **Keep it at the top of the file** (the habit since the goblin thrust-loop, 2026-06-11, cause UNVERIFIED):
   `Module.CreateProcessedActionSetsXMLForNative` folds every same-id `as_human_warrior` block into Native's element,
   which comes first, before native parses the document, so the position likely does not matter
   (bannerlord-animation-system-map.md). The engine merges same-id sets across modules
   (the Armory's warg file leads with exactly such a partial). Also copy the rows into the Armory's `as_dwarf_warrior`
   element, in the live file and in the snapshot `docs/reference/lotrlome-armory-snapshot/action_sets.xml`
   (`as_dwarf_warrior` has no `base_set`; `DwarfMountRiderRowsTests`).
4. **Registration truth:** native animation XML loads ONLY via `project.mbproj` `<file>` entries
   with the standard ids (`soln_action_sets` / `soln_action_types` / `soln_monster_usage_sets`)
   → the module-root `action_sets.xml` / `action_types.xml` / `monster_usage_sets.xml` are live;
   subfolder copies are superseded decoys. SubModule.xml `<Xmls>` is managed types only.

## Phase 5 — monster_usage_sets (the lookup tables the engine CRASHES on)

> **The 1.4.6 hardening principle, learned three times in one day: the engine's usage-record
> lookups are hash maps whose miss path dereferences the end-sentinel (asserts compiled out of
> shipping builds). A MISSING key crashes; an EXTRA row is inert. Make every table TOTAL over
> the key combinations the engine can produce.** 1.4.5 tolerated misses; 1.4.6 does not.

The set element: **9 verb attributes** wired to the Phase-3 typed actions
(`rear`, `rear_damaged`, `dash`, `kick`, `fast_quick_stop` → `_when_fast`, `quick_stop`, `hit_object`,
`hit_object_falling`, `jump_start` → the `actt_dash`-typed jump). Leave `gallop_acceleration_head_action` out
unless the creature has a real acceleration clip in the gallop's rhythm, and never bind it to an idle: its clip
plays over the whole body while the mount gallops (#1559, the spider slid; the camel and the warg name none).
In the movement table, each pace's `none/none` row goes last: a `none` row fills every key no earlier row holds. A verb-less set on a Mountable
monster leaves null native entries → spawn AV.

| Table | Coverage rule | Evidence |
|---|---|---|
| `monster_usage_movements` | every pace 0..5 × directions front/right/left/none, `turn_direction` rows at pace 1, **both `is_left_foot` variants at pace 5**; EVERY pace needs its `direction="none" turn_direction="none"` reference row | missing per-pace reference = native ÷0 at CreateAgent (2026-06-04) |
| `monster_usage_upper_body_movements` | warg shape + pace-1 front/back/none rows; pace-1/front uses the typed `_idle_1` | horse/elephant parity |
| `monster_usage_movement_adders` | the global `act_horse_rider_*_adder` rows (they animate the RIDER) — full pace × direction matrix incl. left-foot pace 5 | rider bob/sway |
| `monster_usage_jumps` | **ALL NINE directions** (`front`, `front_left`, `front_right`, `none`, `left`, `right`, `back`, `back_left`, `back_right`) × (start + loop×is_hard + end×is_hard) = **45 rows**. Vanilla/warg ship only front+none — and vanilla riders never produce directional jump queries, but BT-driven creatures turning mid-jump DO | the 1.4.6 riverbank crash: `monster_usage.cpp` sentinel deref (offset `0x634396`), spider caught mid `act_horse_jump_high_loop` with corrupted record memory |
| `monster_usage_falls` | warg-exact 9 rows: heavy front roll; light × (right/left/front/back) × death_type roll/other — on the TYPED fall codes | knockdown machinery |
| `monster_usage_strikes` | warg-exact 4 rows: heavy front/back on TYPED `actt_mount_strike` codes; light front/back on the UNTYPED `_while_moving` codes | trample dispatch |

## Phase 6 — Item + troop + recruitment

- Horse-slot ITEM (`ItemType.Horse`) with `HorseComponent monster="<monster_id>"`; keep the body in
  ONE mesh (no bone-count split — see Phase-4 row 4); `<AdditionalMeshes>` only for genuinely separate
  sub-meshes (accessories, or a cloth-sim mesh like the warg's fur); **`horse_harness` is REQUIRED,
  not optional** (family-1 fits horse harnesses, and the player-side mount-lock prevents abuse,
  Phase 7). It is not always armour: on some mounts it carries the rider's SEAT, and nothing in the
  XML records which, so `MOUNT_WITHOUT_HARNESS` requires one beside every Horse slot and exceptions
  are argued in `_HARNESSLESS_BY_DESIGN`. See the third reskin note under "Is this a RESKIN".
- Rider TROOP equips the item in the Horse slot → vanilla cavalry spawn does everything else.
- Recruitment via the standard pools (`VolunteerRecruitmentService`) or clan-restricted
  (`harad_elephant_rider` precedent).

## Phase 7 — C# (the TAOM layer)

| Piece | Pattern | Notes |
|---|---|---|
| `<C>MissionBehavior : MissionLogic` | elephant wiring verbatim: `BTRegister.RegisterClass` in lazy `Initialize()`, first-tick scan + `OnAgentBuild` late-attach keyed on **`Monster.StringId`** (NEVER character id: the mount agent has no Character, the engine builds it with null, and the only character on hand is the RIDER's), dedup shadow list, dead pruning, error-dedup logging | custom-battle deployment spawns AFTER the first tick — late-attach is the main path |
| `<C>BehaviorTree` | elephant shell (has-rider → attack gate → task + SleepTask pacing, under ANY rider, the player included, #643; the riderless branch sleeps) + `On<C>Died` listener (warg parity); `base(10)` ctor (NOT a throttle — int division truncates <1000 to 0) | the BT layers attacks ON TOP of engine mount AI; it needs no Monster flags |
| Attack service | pure, TaleWorlds-free (`ShouldEngage` / cooldowns / damage), boundary nodes hold the raw `Agent` | warg-pattern rider damage attribution: the blow is the rider's, the creature's only once the rider has gone (the elephant-like nodes since #643) |
| **Damage bypasses armor** | `CustomAttacksUtils.TakeDamage` writes `InflictedDamage` directly with `DamageCalculated = true`, so the engine skips armor for every creature attack routed through it (trample, head-butt, bite, signature strikes). The blow is Pierce unless the profile's `damageType` says otherwise; a Blunt blow carries `CanKillEvenIfBlunt` (`ComposeWeaponFlags`), because a Blunt killing blow otherwise only wounds (the elk, #636) | Tune the band as a post-armor number: 976 ram head-butts on Armored Trolls averaged 23.1, exactly the raw 18-28 roll (2026-09-18) |
| Single target vs radial | `ElephantLikeCombatProfile(..., singleTarget: true)` makes the shared attack task hit only the enemy faced most squarely inside the radius (`SingleVictimPick`, nearer on a tie; a ridden mount is never picked, its rider is); default is the radial sweep | The war ram sets it; elephant and mumakil do not (#618) |
| Eager `ActionIndexCache` + `AnyUnresolved()` drift guard | resolve attack clips at mission start; log if any → `act_none` | Armory rename = silent `act_none` = the "slide" |
| Mount-lock | `TaomAgentStatCalculateModel`: `CanAgentRideMount=false` + `MountDifficulty=999` for the monster id | players can't steal the mount; the assigned rider's cavalry spawn ignores it |
| **Patch47 `Agent_Die_SpiderDismount_Patch`** | Prefix on `Agent.Die`: a rider dying on the creature is hard-dismounted via cached private `SetMountAgent(null)` → dies the proven on-foot death; a dying creature frees its rider first. Covers every mount Monster outside `CreatureMounts.VanillaMounts` with no edit: add the new id as a DataRow to `CreatureMountsTests.IsCreatureMount_TaomCreature_ReturnsTrue`, and never add it to that list. Patch48 (non-lethal dismount hit) uses the same predicate, so a hit cannot knock the creature's rider off | the 1.4.6 native mounted-death path still AVs on (at least melee) deaths — Die-path read of float-bits-as-index from a corrupted action record (debugger-proven 2026-06-12). Patch47 routes around it and was wrongly indicted once (the charge crash fired without it too); it is REQUIRED |
| `SpawnMountLogged` (HeroRace) | instrumented replica of the engine's private `SpawnMount` with graceful mount-skip | keep; demote to LogDebug at ship |

## Phase 8 — Validation instruments (run them ALL before battle-testing)

An in-game probe or control battle that no session can run is reported as owed, in the form the post-deploy gate gives (`Not-tested:` trailer, `triage-needs-ingame`), never skipped in silence.

| Instrument | What it catches |
|---|---|
| `python tools/audit_mount_parity.py` | ANY divergence from warg/elephant/horse across Monster XML, usage sets, action types, action-set binding coverage, rider partial: the tool that found 5 of the spider's 7 deltas in one pass. **Extend its `FILES`/`MOUNTS` maps for each new creature**. `--strict` exits 1 when a behaviour-tree-driven mount in `STRICT_MOUNTS` (spider, elephant, mumakil; add yours) misses a verb, a jump row of the 45 or a per-pace reference row |
| Animation-target sweep | every `animation=` in your sets byte-scanned against the real tpac inventories (module + vanilla `animation_clips.tpac`), phantoms compile into degenerate records |
| The probe battery (`RunSpiderMountDiagnostics` pattern) | one-shot in-game probes: skeleton × set × usage spawn tests, engine-binding name resolution (compiled truth vs XML-on-disk), rider-partial inheritance per race set |
| Control battles | warg-only (the known-good baseline), then the new creature; on a crash, bisect single-variable — and expect ≥2 independent causes (the spider had FIVE) |
| Native crash triage | Event Log fault offsets (no debugger needed) discriminate crash sites across runs; VS mixed-mode (Managed .NET Framework + Native) gives faulting registers; pdata function bounds + rip-relative string scan + E8 caller-chain naming — the technique that named `set_attack_entity` and `monster_usage.cpp` |

### Methods seen upstream for armour and body fits (yotthani's race-fit work; TAOM has not used them)

For when TAOM fits armour to a race with another build. All from `yotthani/MithrilForge` at `ea7a7bfb`.

- **Judge a fit by numbers on posed exports, with a human control in the same pose.** The item and the race body are skinned
  into walk, run and stand clips (`stand_1h@0.5`, `walk_forward_1h@0.3`) and written as OBJ. The metric counts body vertices
  outside or inside the item by ray parity (inside when at least 3 of 4 axis rays cross the triangles an odd number of times).
  The human item on the human body in the same pose is the control, and a native control (the dwarf boot on the dwarf foot) is
  logged beside every fitted result, so a number is read against what vanilla does
  (`tests/MithrilForge.Crowd.Tests/RuntimeFitSimTests.cs:229, 297-301`; commits `516a0a9`, `39e9750`, `c4b75e1`).
- **Label a regression guard with what it is.** yotthani lowered a boot-coverage limit from 30 to 15 percent as fixes landed
  and wrote that the 15 % "is the measured state ... not a quality target", that ray parity is unreliable at coarse sole rims, and
  that the final judgement is made in game (`RuntimeFitSimTests.cs:297-301`, commits `556b1dd`, `d39d0ef`). The guard holds the
  line; it claims no quality. The test was committed RED first (`5be275c`: "3.68x stretch, 53 % of the human foot outside the boot").
- **A NaN is a gate failure, and a failed gate deletes the written package.** After a cook is rebuilt, a 1 mm rest gate treats NaN
  as failure because every comparison with NaN is false, and a failed gate or read-back deletes the written `.tpac` before the
  error code returns (`CrowdCommand.ClothRefit.cs:516-518`, commit `1478d8d`). That stops a half-valid package from being
  deployed by a later step that only checks that the file exists.

Not taken, and why: the offline "twin" of a run-time fit in one shared netstandard2.0 library, checked to 0.0000 mm against the
mod (commit `87ae120`), would add a second code path for a run-time fit TAOM does not have; revisit if TAOM ever fits armour at
run time. The variant sweeps with tagged output folders (`run2.sh`, `num2.py`) are the same loop as TAOM's CSV tuning scripts.

## The engine-bump protocol (what 1.4.5 → 1.4.6 taught)

Steam force-bumped the engine mid-campaign (2026-06-11 17:39) and three latent data quirks became
CTDs because the rewritten native lookups stopped tolerating misses. After ANY engine bump:
run the binding gate ([Running the gate](../reference/taleworlds-api-snapshot/README.md)), re-run the parity audit + control battles, and check the Event Log fault
offsets against the previous version's known sites before assuming your last change caused a
crash. **Include a mounted-death pass in the control battle** — kill the ridden creature, and kill
its rider while mounted (under `/game-run` when a driver can do it; else the pass stays owed: `Not-tested:` trailer, `triage-needs-ingame`). That is the one path a data-only creature can regress on with zero managed
diff (1.4.6 melee-death Die-path AV → Patch47; v1.4.8 native rein fix → the rein-attribute
invariant under Phase 2, still unverified). Since 2026-11-08 Patch47 dismounts first, so on the `Agent.Die` route this pass tests the sever, not the native mounted branches. Keep the previous decompile as
`_shipping_build_vX.Y.Z` (the 1.4.5 baseline lives at
`E:\Decompiled_Bannerlord\_shipping_build_v1.4.5`) — managed diffs scope the blast radius fast
(1.4.6: combat assembly byte-identical; all changes native-internal).

## The complete gotcha index (chronological, both campaigns)

1. Non-humanoid mounts ARE viable — the "never make creatures mounts" verdict was reversed
   2026-06-11 (`quad_movement` was the real killer, not the mount architecture).
2. ~~Per-mesh bone palette → split meshes~~, **RETIRED: no per-mesh bone limit (corrected 06-13). Keep the body in one mesh; the only cap is the 64-bone skeleton. See `docs/reviews/lessons/animation-skeleton.md`.**
3. Per-pace `direction="none"` reference row or ÷0 (spider 06-04).
4. `quad_movement` + step points on gait clips or universal mount-context AV (THE root cause,
   06-10/11).
5. Run clips on the gallop pace need `cyclic` (mid-charge CTD).
6. Typed falls WITH `_continue` siblings + typed verbs or blow-path AVs (06-11).
7. Binding targets must exist — phantom = degenerate record = delayed AV (06-11).
8. Rider partial at the TOP of the file or race sets inherit nothing (06-11).
9. `family_type=1` in the XML for the vanilla rider surface (06-11); Patch154 changes it in memory (#1306).
10. NO `CanAttack` on mountable monsters — engine attack-AI path, 1.4.6 CTD (06-12).
11. `jump_start_action` typed `actt_dash`, never `actt_jump` (06-12).
12. Jump tables TOTAL over all 9 directions — BT creatures jump sideways (06-12).
13. Quick-stop slots wired to the typed codes, not an idle (06-12).
14. Light strikes on dedicated UNTYPED `_while_moving` codes (06-12).
15. Patch47 dismount-before-death stays — the 1.4.6 native mounted-death path still corrupts
    (06-12, melee-thrust repro).
16. A missing lookup key CRASHES on 1.4.6; an extra row is inert. When in doubt, add rows.
17. **A mesh/geo re-export can ship MESH-ONLY, silently dropping the `<creature>_skeleton`
    resource → `CreateAgentSkeleton` null → RIDERLESS mount (no crash, easy to miss).** After any
    asset swap, the skeleton must live in a live (non-`.backup`) loose tpac like the working
    elephant; run `tools/verify_mount_assets.py <creature>`. **Fix by re-BUNDLING the skeleton into
    the new mesh tpac with `tools/tpac_skeleton_inject.py` — NOT a standalone skeleton tpac.** The
    standalone approach (`tpac_skeleton_extract.py`, since deprecated) CRASHED the engine with a
    recursive worker-thread native AV (spider 2026-06-14): a standalone skeleton tpac built by that tool is
    an unproven structure on the client, and every shipping creature bundles its skeleton WITH the mesh.
    The one proven standalone skeleton package is the dedicated server's
    `DsAssetPackages/taom_creature_skeletons.tpac`; it is server-only. (spider rework
    2026-06-13/14). See the "Replacing FBX/TPAC files" section at the top.
18. **A `Mountable` monster with an incomplete rein surface is a TAOM-only shape** — vanilla pairs
    `Mountable` with all twelve rein attributes without exception, whereas the elephant and mûmakil
    declare zero and the spider and warg five. v1.4.8 changed the native rein path that runs on
    mounted-agent death. **UNVERIFIED — a ridden-death in-game test is owed, and no tool gates it**
    (2026-08-10). See "The rein-attribute invariant" under Phase 2.
19. **A `HorseHarness` is REQUIRED beside every Horse slot, because it may be the rider's seat.**
    On some mounts the harness is load-bearing geometry rather than armour, and "unbarded looks
    fine" is a property of the horse and warg meshes rather than of the mount system. Nothing in
    the XML records which mounts carry their own saddle, so the rule is universal and exceptions
    are argued in `_HARNESSLESS_BY_DESIGN` (`tools/taom_schema.py`) with a reason each. Gated by
    `MOUNT_WITHOUT_HARNESS`, judged per equipment set since the engine draws each slot from an
    independently chosen set. Shipped twice: the war ram and the still-open spider rider
    (2026-09-06).

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/ai-includes/creature-animation-blender-mcp-workflow.md](./creature-animation-blender-mcp-workflow.md)
- [docs/ai-includes/quadruped-pack-to-horse-skeleton-workflow.md](./quadruped-pack-to-horse-skeleton-workflow.md)
- [docs/features/animalia-elk-moose.md](../features/animalia-elk-moose.md)
- [docs/features/elephant.md](../features/elephant.md)
- [docs/features/elk.md](../features/elk.md)
- [docs/features/mumakil.md](../features/mumakil.md)
- [docs/features/spider.md](../features/spider.md)
- [docs/features/war-ram.md](../features/war-ram.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/modding/items-mounts-and-harness.md](../modding/items-mounts-and-harness.md)
- [docs/modding/recipe-add-a-race-or-creature.md](../modding/recipe-add-a-race-or-creature.md)
- [docs/reference/bannerlord-animation-system-map.md](../reference/bannerlord-animation-system-map.md)
- [docs/reference/doc-lookup.md](../reference/doc-lookup.md)
- [docs/reference/lotrlome-elk-changes.md](../reference/lotrlome-elk-changes.md)
- [docs/reference/lotrlome-war-ram-changes.md](../reference/lotrlome-war-ram-changes.md)
- [docs/reviews/lessons/animation-skeleton.md](../reviews/lessons/animation-skeleton.md)

<!-- backlinks-end -->
