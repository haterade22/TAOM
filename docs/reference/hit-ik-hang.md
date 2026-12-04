# The hit-IK hang: a bone where a blow freezes the game

A skeleton bone with a hit capsule and no joint, whose parent chain has a joint, can freeze the game the first time a
blow lands on it. The freeze is a loop with no exit inside the engine's hit-IK solver: no crash report, no log line.
`tools/audit_hit_ik.py` finds such bones in the installed modules, and `tools/tpac_skeleton_copy_physics.py` refuses
to write one (#1682).

The rule came from the Bannerlord Editor-Free SDK (theartur2000, MIT) and its author's notes on game v1.4.8
([review](../reviews/adopt-editor-free-sdk-2026-12-01.md)). This page is the v1.5.7 reading, made from the client's
`TaleWorlds.Native.dll` with `tools/native_decompile.py` on 2026-12-01.

## The condition

1. A blow lands on a **struck bone**: one with a hit capsule (`CollisionRadius` above 0 in the skeleton's
   `SkeletonUserData`).
2. The engine walks up from it past every bone whose body part is none, a shoulder or an arm
   (`BoneBodyPartType` -1 and 4 to 7). The bone it stops on is the **start bone** of the IK chain.
3. The chain holds the start bone and up to 7 ancestors.
4. **The hang:** the start bone has no joint, and an ancestor in the chain has one. A joint here is a constraint of
   any type (`d6` or `ik`) whose `bone1` is that bone.

Only an agent whose Monster has `IsHumanoid="true"` reaches the IK from a blow. That is why Native's horse, whose
four hooves meet the condition, never freezes.

## Where it is in the code (v1.5.7, RVAs in `TaleWorlds.Native.dll`)

| Step | RVA | What it does |
|---|---|---|
| `IMBAgent.HandleBlowAux` | `0x6E61D0` | Thunk to the blow handler |
| Blow handler | `0x5EC320` | Returns before the IK code unless the agent flags (+0x564) hold `IsHumanoid` (0x800) |
| No reaction: command type 3 | `0x678400` | Calls the IK start with the blow's bone |
| A played reaction: command case 0x12 | `0x678890` | Calls the IK start at `0x67A6F2` for StrikeLight, StrikeMedium and StrikeHeavy; not for StrikeKnockBack (0x33) |
| IK start | `0x5E2C80` | Walks past body parts -1 and 4 to 7, then writes the node through `0x63E5A0` with no joint check |
| Node constructor | `0x7518D0` | Type 5, chain length 8 |
| Per frame | `0x63E730`, `0x640F90`, `0x752BF0` | `case 5` calls the solver |
| Solver | `0x756B00` | The loop at `0x757650` to `0x7576A0` |

The loop walks parents from the last jointed bone below depth `i` until it meets the bone at depth `i`, with no
counter. When no bone below depth `i` has a joint, the walk starts at -1. The parent of -1 is the byte at skeleton
model +0xFF, which the model constructor (`0x47BA70`) sets to 0xFF, so the walk stays at -1.

Skeleton model fields the solver reads: the parent byte array at +0x100, bone records of 0x1B0 bytes at +0x140,
the body part at record +0x104, the joint index at record +0x110.

## What the data holds (2026-12-01)

`python tools/audit_hit_ik.py --all` over Native, SandBoxCore, SandBox, LOTRLOME_Armory, TAOM_Map and TAOM read 170
skeletons:

| Skeleton | Bones | Humanoid monsters |
|---|---|---|
| `troll_skeleton_a` (loose `hill_troll_a_geo.tpac` and packed `AssetPackages/pack9.tpac`) | `l_toe0`, `r_toe0`: no joint, the foot at depth 1 has an `ik` joint | 5 (`hill_troll` and its child and settlement rows) |
| `horse_skeleton` (Native) | the four hooves | 0 |

The troll's toes got their capsules in the physics copy of 2026-09-24: the fit sized a capsule for every body,
and Native's `human_skeleton`, the donor, has none on its toes
([ledger](lotrlome-hill-troll-changes.md)).

**Cure, applied 2026-12-02 on the maintainer's word:** `tools/skeleton_hit_capsules.py patch` removed the capsule
from `l_toe0` and `r_toe0` (radius -1, both points at 0, as on `human_skeleton`) in both packages. After it,
`python tools/audit_hit_ik.py` read 170 skeletons and reported no HANG (exit 0). The live Armory is unversioned:
a reinstall brings the capsules back, and the audit then names the toes again. The dedicated server has its own
copy of the skeleton in `Main/_Module/DsAssetPackages/taom_creature_skeletons.tpac`, rebuilt from the cured Armory on
2026-12-03. A skeleton change in the Armory needs `python tools/build_ds_skeleton_pack.py --apply` as well.

## UNVERIFIED

- That record +0x110 is filled from the constraints where the bone is `bone1`. The troll's toes are `bone1` of
  nothing, so the verdict on them holds for any constraint type.
- The writer of the IK slot weight (+0x1D0). A weight of 0 skips the solve.
- The other callers of `0x678400` (6) and `0x678890` (10). "A horse cannot freeze" holds for the blow path only.
- How the loader maps the body part names `quadrupedal_legs` and `quadrupedal_arm_left/right`, which the enum does
  not have. The audit reports a humanoid skeleton that uses one as UNREAD.
- No game run has reproduced the hang. A custom battle cannot aim a blow at a bone.

The audit counts every ancestor, so it is wider than the engine on one point: the solver's chain also stops before
the bone its caller names (0 or -1).
