# Helm's Deep siege AI: player report, causes and consequences (2026-12-02)

Scene: `TAOM_Map/SceneObj/taom_rohan_castle_helms_deep_forceatmo` (live install, unversioned;
`scene.xscene` SHA-256 `a646d4cf...`, `navmesh.bin` SHA-256 `cf3e9217...`, both dated 2026-11-19).
Engine: v1.5.7 dump. Method: the `/outside-team` procedure. Gemini wrote the diagnosis and the
consequence ledger, Codex the scene census against four vanilla castles and one town, Kimi a blind
cross-check of the engine files. Claude checked every claim used below against the scene, the
navmesh or the engine line. The first game run is under "First game run" below; it settled C2 and C3 and found C9.

## The report

1. Attackers never use the second tower (nearer the mountain); they gather by it and stand.
2. On the first tower they climb badly and slowly.
3. After the gate breaks, no attacker goes through it.
4. About half of the stair flight from the east wall to the west is not walkable.

Orientation: `tower_left` ends at the far wall segment (241.7, 134.6), nearer the cliffs; it is
the second tower. `tower_right` ends at (211.8, 160.7), near the gate.

## Causes, with verdicts

| # | Cause | Symptom | Verdict | Evidence |
|---|---|---|---|---|
| C1 | `tower_left` removes barrier tag `bl`; no entity has it. The 4 x 4 m barrier on its landing carries `tl`, so it stays up when the ramp drops | 1 | CONFIRMED in data, and not enough: see C9 | `scene.xscene:18039` `BarrierTagToRemove="bl"`; `:15585` `<tag name="tl"/>` on `_barrier_04x04m` at (242.7, 135.6, 9.9); `tower_right` `tr` matches `:11899`; `SiegeTower.cs:599`, `:1007-1010` hide only the tagged barriers |
| C2 | A wave whose live room is 100 or fewer runs vanilla's shock assault: one lane only, every machine stopped | 1, 3 | Not seen in three waves of 110 to 120 attackers; a smaller battle size is untested | `TacticBreachWalls.cs:558-572`; first batch is `min(liveCap 150, siegeBattleSize - defendersStanding)` (`SurvivalRun.cs:356`, `:385-392`); the new tactic comes after that batch (`SurvivalRun.cs:416-418`). The screenshot shows 152 defenders, so a siege battle size under about 253 gives a first batch of 100 or fewer. `LongDefeatBattlefieldAdapter.cs:399-400` accepts the stop only for "a wave of 100 or fewer" |
| C3 | The inner gate is 1.72 m behind the outer gate; vanilla puts it 6.8 m or more behind (median 9.2 m, 73 castles and towns, gates of one wall level). Attackers must break it in a narrow pocket behind the outer gate's wreck before the Middle lane opens | 3 | CONFIRMED geometry; effect in game owed | Gate positions `scene.xscene:14568`, `:19361`; vanilla distances measured again on 2026-12-02, because the first numbers (5.9 to 12.3 m) mixed gates of different wall levels; in the run the squad opened the lane in all three waves; lane rule `SiegeLane.cs:355-362`, `BehaviorAssaultWalls.cs:122-126`, `:213` |
| C4 | A full `barrier` (blocks every agent, the player included) runs down the stair at 5 to 34 % of the width | 4 | CONFIRMED in data | `scene.xscene:10457-10459` `_barrier_16x04m`; `Native/Prefabs/editor_barriers.xml` body flag `barrier`, not `ai_limiter`; its line computed against barrier paths `1` and `1_5` |
| C5 | The stair navmesh misses a wedge on the north edge, up to 35 to 40 % of the width mid-flight | 4 | CONFIRMED | Sample grid on the siege navmesh in `navmesh.bin`: 77 % of the points covered |
| C6 | WITHDRAWN. Both breach walls put all eight ground and debris ids on one value (100 left, 200 right) | none | REFUTED by a path test | Those faces are the breach passage through the wall, not the ground at a tower foot. An intact wall must switch them off (`WallSegment.cs:255-266`). See "Correction" |
| C7 | The wall-top landing ids are 122 and 222; vanilla uses 251 and 351. An id that does not end in 1 counts as outside the castle | 2 (minor) | CONFIRMED in data; 17 faces only | `scene.xscene:14700`, `:18861`; `SiegeQuerySystem.cs:184`, `TeamAISiegeComponent.cs:218-226` |
| C8 | `siege_tower_9m` throttles its ladder queue | 2 | UNVERIFIED (Gemini quoted `LadderQueueManager.cs:367`, `:390-391`; not read by Claude) | Vanilla towers of the same prefab behave the same; this is the engine's pace, not a scene fault |

Rejected: tower standing points refuse attackers on inside faces (`SiegeTower.cs:585`): no face
near either tower foot ends in 1. Gate id `601` shared by both towers: vanilla scenes also run two
`siege_tower_9m` at once. Ram `DisabledNavMeshID` 40: no face carries 40. Inner-gate attack point
on an outside face (`CastleGate.cs:696`): the point at (168.6, 220.8) is on a face with id 1.
Navmesh islands: one island, 7,606 faces, every script id names faces (`audit_scene_navmesh.py`,
exit 0).

## What a siege scene needs (engine contract)

From Gemini's table D1, with the lines Claude checked marked. Castle and town scenes run the same
mission code; Gemini found no castle or town branch in `TaleWorlds.MountAndBlade` (not checked).

- Three lanes from `SideTag` left, middle, right on gates, wall segments and engine spawners
  (`TeamAISiegeComponent.cs:83-91`).
- One visible `outer_gate` and one `inner_gate`, both `CastleGate`; `NavigationMeshId` on faces
  that exist; an inside id ends in 1 (checked: `TeamAISiegeComponent.cs:56-57`,
  `CastleGate.cs:696`).
- Tower spawners with `PathEntityName`, `TargetWallSegmentTag`, a `BarrierTagToRemove` that
  matches a barrier (checked: `SiegeTower.cs:599`).
- Ladder spawners with `OnWallNavMeshId` faces that do not end in 1, and `initial_wait_pos`.
- The scene holds one navmesh for each state: `Face.flags` in `navmesh.bin` is the level mask. Helm's Deep holds a civilian
  navmesh (ids 0, 1, 2) and a siege navmesh, `empire_castle_b` six. Judge siege routes on the siege faces only.
- Two sided breach walls with `solid_child` and `broken_child`, each with `WallSegment`.
  One id for ground and debris works (see "Correction").
- Face digit rule: castle side ends in 1, field side does not (checked: `SiegeQuerySystem.cs:184`).
- `OnCheckForProblems` only writes editor warnings; `SceneProblemChecker.OnCheckForSceneProblems`
  returns false. Nothing stops a broken scene from loading (Gemini; not checked).

## Fix options and their consequences

| Fix | 1st order | 2nd order | 3rd order | Undo |
|---|---|---|---|---|
| F1 Scene: `tower_left` `BarrierTagToRemove` to `tl` (one value) | Far tower landing opens when the ramp drops | Campaign sieges and Custom Battle on this scene get the fix too; the left lane becomes a real lane, so defenders spread over three lanes | Long Defeat waves break in faster; wave balance may need a look after runs | Restore the backup of `scene.xscene` |
| F2 Long Defeat code: count the whole wave, not the first batch, before the tactic latches (or refresh the tactic once live attackers pass 100) | Large waves keep all lanes and both towers | Minas Tirith runs the same code; a real wave of 100 or fewer keeps vanilla's stop; frame cost unchanged | More pressure per wave across a run; the garrison size stops shrinking the assault | Revert the commit |
| F3 Scene: move the inner gate to vanilla spacing (6 to 8 m), with its navmesh id 521 faces | Room to break the inner gate; Middle lane opens | `LongDefeatHelmsDeepGateTests` and the 2026-11-18 navmesh face ids must move with it; campaign sieges change too | Fewer stalled gate fights in every mode | Restore both files |
| F4 Scene: delete or move `_barrier_16x04m` off the treads; fill the north wedge of the stair navmesh in the Kit | Full stair width for player and AI | Defenders reach the west wall faster in every mode | None found | Restore both files |
| F5 Scene: wall-top ids to 251 and 351 (the debris-id half is withdrawn) | Landings count as inside | Needs a Kit navmesh repaint | None found | Restore both files |
| F6 Harmony on the ladder queue | Faster climbs | Every siege scene in every mode changes; thread-safe code needed | Siege balance shifts toward attackers everywhere | Remove the patch |

Shared second-order risks for F1, F3, F4, F5:

- `TAOM_Map` is unversioned. A reinstall or a Kit save of an older copy reverts the fix. Each
  scene fix needs an in-repo gate, as `tools/check_siege_wall_scripts.py` did for the 2026-11-10 fault.
- Co-op host and clients must hold the same scene files.
- A Kit navmesh rebake drops the hand-set ids 500, 501 and 521 unless they are painted again.

## Recommendation

1. One unattended Long Defeat run at Helm's Deep with a log line for the shock-assault latch and
   each tower's state, to settle C2 before any code change.
2. F1 now: one value, no navmesh change, all modes.
3. F4 and F3 in the Kit (navmesh work), then F5.
4. F2 only if the run confirms C2.
5. A scene gate in the repo for the contract above: every `BarrierTagToRemove` names a tag that
   exists, outer to inner gate distance is at least 5 m, and no `barrier`
   body lies on a stair. It would have caught C1, C3 and C4.
6. F6 not now: it changes every siege for a pace problem the vanilla engine has too.

## Applied (2026-12-02, issue #1687)

The maintainer's decisions: fix the second tower, keep the inner gate where it is and make the AI
attackers break it with their own blows when the outer gate falls (never the code), mark the stair faults for a Kit fix on the siege level.

Live `scene.xscene` (unversioned `TAOM_Map`), by a local script that is withdrawn
since, because it also held the debris edit (see "Correction"). Do not run `fix_scene_2026-12-02.WITHDRAWN.txt`. Backup
SHA-256 `a646d4cf...` (the original); the file now is `66052406...`: one line changed and 24 added, CRLF kept.

- C1: `tower_left` `BarrierTagToRemove` `bl` to `tl`.
- C6: applied and then undone the same day (see "Correction").
- Two editor-only markers (mesh `icon_interest_blue`, scale 3, `siege` level only, no physics):
  `FIXME_HD_stairs_full_barrier_blocks_south_third` at (184.0, 185.7, 17.4) and
  `FIXME_HD_stairs_navmesh_gap_north_edge` at (182.8, 188.5, 17.2). Delete both after the Kit fix.

Checks on the edited scene: `tools/check_siege_wall_scripts.py` PASS (67 scenes, 0 faults);
`LongDefeatHelmsDeepGateTests` 1 of 1 passed.

C4, C5 and C7 were owed in the Kit. On 2026-12-03 they got another answer (#1705):

- **C4:** measured on the stair's mesh, the steps are 4.3 m wide and the barrier cut off up to 3.1 m of them, at the top. `E:/TAOM_Backups/siege-navmesh-2026-12-03/stair_barrier.py` stands it parallel to the
  stair, 0.2 m outside the south edge, which is a drop of 7 to 16 m, and takes both markers out.
- **C5:** no fault. The navmesh ends 0.3 to 0.9 m before the edges of the steps, as a navmesh does. The sample of 77 % counted the cut of the barrier.
- **C7:** not minor. The same fault is in 17 scenes, and 21 archer places of Helm's Deep lie on these faces. `tools/repaint_siege_navmesh.py` repairs it.

**The maintainer's siege of 2026-12-03** (The Long Defeat, one wave of 110, whole walls, the repaired scene): both towers let their men onto the wall, the archers on both
breachable walls shot, the full width of the stair was walkable, and the gate squad broke the inner gate in 29 s of mission time. Two things came out of it:

- **C10, the body of the stair:** men sank into the steps. The stair's body is a smooth ramp 0.05 to 0.52 m under the visible steps (median 0.27 m, measured on mesh and body). The
  vanilla stair that was measured (`aserai_castle_stairs_a_l1`) has a second body along the edges of its steps, with the flag `has_steps`. `E:/TAOM_Backups/siege-navmesh-2026-12-03/stair_body.py`
  put the same in: the stair's body once more without a mesh, 0.5 m toward the foot and 0.14 m up, and one flat block on the top landing. By the same measurement a foot now sinks in by 0.09 m at
  most. A walk on it is owed.
- **The ramp:** when about 10 of the 110 attackers were left and all three lanes were open, about three of them left the broken gate, went down the ramp and round to a tower. None was
  counted as fleeing. Which order sent them is UNVERIFIED. A wave with more men left must show if a group turns round in the gate.

What a run settled is under "First game run".

## First game run (2026-12-02, `E:/Temp/long-defeat-runs/20261202-153129`)

`python tools/run_long_defeat.py --waves 3 --seed 1687` at Helm's Deep on build `a1c2aa547`: three waves cleared in 1,321 s,
clean unload, one failed check line (below). What it settles:

- **The gate squad works.** In each wave the squad formed within seconds of the outer gate's fall (6, 12 and 12 men) and the
  inner gate broke 38, 33 and 61 s later, at 1,000, 1,499 and 1,999 hit points. In wave 2 the attackers then went
  through the gateway, crossed the courtyard and climbed the stair (`[Keep] positions` from 15:42:31 to 15:43:06).
- **C2 did not happen.** Each wave's log line reads 110 or 120 attackers, "one-lane shock assault expected: no". A run with a
  smaller battle size is not tested.
- **The second tower stayed unused, so C1 was not its only cause.** `tower_left` reached the wall in wave 1, and the left lane
  never opened. The logged attackers stood 1 to 4 m in front of it at ground level, and none on its ladder. See C9.

| # | Cause | Verdict | Evidence |
|---|---|---|---|
| C9 | The second tower's entry ramp is not joined to the soldiers' navmesh | CONFIRMED by the native rule and the run | The engine joins the outer edge of a tower's ramp to the scene where a corner stands less than 2 m below and less than 1 m above a face (`TaleWorlds.Native.dll` v1.5.7, RVA `0x4111A0`). At the left tower's final place the ground dips behind it, the tower leans back 4.4 degrees with its wheels, and the corners end 2.10 and 2.13 m below the floor. At the right tower they are 1.45 and 1.58 m below. 398 of 420 towers in vanilla castles and towns join by the same computation |

Fix, live scene, fourth round (backup `*.round4.bak`): the last point of path `l1_left` now uses the path's own height and angle
in place of the ground under the wheels (colour x = 0, as 16 vanilla towers do), at z 0.95. A level tower stands about 1 m
closer to the wall than a leaning one, so the point also moved 0.9 m back along the tower's axis (fifth round, `*.round5.bak`).
The corners are then 1.47 and 1.58 m below the floor, as at the right tower. The rear wheels stand about 0.35 m above the dip. In the Kit, raise the terrain
there, or lower the navmesh, for a better look.

**Second run** (`E:/Temp/long-defeat-runs/20261202-181425`, same command and seed, on the fixes below): 47 check lines passed and none
failed, with a clean unload. The left lane opened at 18:19:33 in wave 1, for the first time, and stayed open. The logged
attackers stood on the second tower's ladders 43 times and on its deck or the wall behind it 39 times (none in the first run).
The squad broke the inner gate again after 44 s in wave 1 and 48 s in wave 2. In wave 3 the outer gate held.
All three upgrade orders were read back in full.

`python tools/audit_siege_tower_ramps.py` computes the same for every scene. It also reads NO JOIN for Dol Amroth left
(-2.48 and -2.35 m), Osgiliath east right (-2.38 and -2.50 m), Osgiliath west right (-2.69 and -2.86 m), and both towers of `Lotraom_comprehend_generic_gondor_town_001` and
`wip_taom_gondor_castle_001`. The two Osgiliath towers are
correct: they stand on a paved street, a mesh at 2.7 m, as their path, ladders and navmesh say. Dol Amroth's is a real fault of another kind: the platform under the
tower and both ladders names the prefab `Lotraom_comprehend_Decoration_28`, which no module defines, so nothing stands there. 39 such
names are missing in the map scenes, in 128 places; their repair is #1699. Since then the audit has a verdict `MESH?` for a tower whose path
ends more than 1 m above the terrain and that joins from there: both Osgiliath towers and both of `Lotraom_comprehend_generic_gondor_town_001`
read so. `NO JOIN` stays for Dol Amroth left and both of `wip_taom_gondor_castle_001`.

The failed check is #1402 again: one soldier on the wall walk at (190.7, 181.5) was replaced by one on the ground 5 m below. He stood at the edge of
the stair's foot, where the siege navmesh also has a hole. A spawn puts a man on the floor that a ray down his centre hits (native
RVA `0x1B6EB0`), and the replacement fell past the edge. An upgrade now asks the same ray first, and a man with no floor
within 2.5 m of his height is not replaced and not counted by the shop.

## What the campaign calls it

Helm's Deep is a town in the campaign (`town_V2` in the live `settlements.xml`), although its scene name says castle. It
holds every tag whose absence can crash a town visit. It lacks `sp_merchant` and the shop signs, which costs life in the
street and nothing else, and the `sally_out_ambush_*` set, for which the engine falls back to the siege spawns
(`DefaultMissionDeploymentPlan.cs:352-362`).

## Other scenes (2026-12-02)

Gondor castle 003: the barrier 4.1 m from the `l4` ladder carried `l1`, a copy of the left ladder's tag, so the left
ladder removed both barriers and the right one none. Retagged `l4` in the live scene; a backup is kept.

Second round, same day, after a reviewer proved that a spawner with an empty value removes nothing
(`SiegeTowerSpawner.cs:75`). A geometry check of every tower and ladder landing in `TAOM_Map` gave these faults, all
repaired in the live scenes:

| Scene | Fault | Edit |
|---|---|---|
| Dale castle 001 | Both towers named no tag and landed against three barriers each | Barriers tagged `tower_landing_right` and `tower_landing_left`, both towers name them; the dead `ladder3` cleared |
| Gondor castle 001 | The right tower named no tag and landed against the `t2` barrier | `BarrierTagToRemove` = `t2` |
| WIP Calembel | The same | `t2` |
| Lossarnach | The barrier at the `l2` ladder had no tag | Tagged `l2` |
| Minas Morgul | The tower named `w`, which no entity carries; no barrier stands there | Cleared |
| Western Moria, `taom_mordor_town_01_forceatmo` (Barad-dûr, Durthang, Seregost, Thaurband, Naerband) | No `sp_player`: a walk at night or a second walk started at 0,0,0 | `sp_player` added at the main gate |
| Helm's Deep | The two markers did not show with the Kit's "Require all levels" | Markers on `level_1`, `level_2`, `level_3` and `siege` |

Third round, same day: a hidden inner gate (`visible="false"`) stood in four scenes. A hidden gate never opens, the AI binds
the first gate with the tag whether it shows or not, and the lane waits for every gate in it
([castle-gates.md](../reference/engine/castle-gates.md) steps 3 and 4). No vanilla scene has one. Lossarnach's stood first in
the file, 92 m from the real gate.

| Scene | Edit |
|---|---|
| Gondor castles 002 and 003, Lossarnach | The hidden gate deleted; the visible one stays. The route test gives no path from the field to the courtyard with the gates shut, before and after |
| Gondor castle 001 | The hidden gate was the only inner gate, and the game crashes without one. It is now a visible `empire_castle_gate_inner_l3`, 6.04 m behind the outer gate, as in castles 002 and 003 with the same gatehouse. Its navmesh ids are -1: painting 462 and 467 there is owed in the Kit, and so is a look at its height |

Backups of every file before each round: `E:/TAOM_Backups/helms-siege-2026-12-02/`. Two more landings looked wrong and are
not: the untagged barrier at the Dwarf town's left tower is turned 90 degrees (a side rail), and at Gondor castle 002 the
ladder barriers stand beside the tower's own, as in vanilla.

Six scenes whose inner gate stands 1.4 to 4.3 m behind the outer gate (Lossarnach, Osgiliath east and west, Pelargir,
`temp_mission_scene`, WIP Calembel) are on the `siege_gate_link.json` list. No player reported a fault there; they are
listed because of the distance alone.

## Correction: the debris-id edit (2026-12-02)

Claude read the faces with id 100 and 200 as ground at each tower foot and set the debris ids to `-1` on the walls of
17 live scenes, 182 values in 16 scenes and 12 at Helm's Deep. That was wrong. The faces form a strip through the
centre of the wall at rubble height: the breach passage. With both gates and all ladders shut, the Helm's Deep navmesh
has no path from the field to the courtyard while those ids are off, and a 74 m path through the solid wall once they
stay on. Dale, Dwarf town, Moria east and Gondor castle 004 show the same short cut
(`.tmp/outside-team/helms-deep/breach_path_check.py`).

All of it was undone the same day, before any game or Kit run: each file was written only when its bytes still equalled
what the edit had produced. Rule R2 of the scene gate, which called this a fault in 16 scenes, was removed, and a test
now holds that one shared id is not a fault.

The cause: a difference from vanilla was taken as a defect, and the effect was inferred from the variable names. The
path test that settled it needs only the navmesh and was possible before the first edit.

## Build and review (2026-12-02)

Codex built the SiegeGateLink module, the Long Defeat tactic
log line and `tools/check_siege_scene_contract.py`. Claude reworked the tool: the first version
gave no verdict on any scene, because a decorative prefab problem (a camera, an arch) blocked it,
and it failed an empty `BarrierTagToRemove`, which removes nothing. Now a resolver problem blocks a
scene only when its XML holds rule data or a tag a barrier value names; three vanilla castles and
one town pass.

Gemini review (one blind run, `docs/reviews/raw/gemini-review-siege-gate-link-2026-12-02.md`),
cross-examined by a `deep-reviewer`, each surviving line re-read by Claude:

| # | Finding | Gemini | Cross-exam | Verdict and action |
|---|---|---|---|---|
| F1 | Tool matched scene names case-insensitively; runtime is ordinal | MEDIUM | CONFIRM LOW | Fixed: exact match, test |
| F2 | README said every missing prefab gives no verdict | MEDIUM | CONFIRM LOW (doc only) | Fixed: README |
| F3 | A repeated child slot ignored the prefab child it targets | MEDIUM | CONFIRM LOW | Fixed: weighs the slot, test |
| F4 | A child that names a prefab replaces the inherited child | MEDIUM | UNVERIFIED (engine merge rule) | Open: needs the native prefab loader |
| F5 | Ram path cast `HitPoint` to int unchecked | MEDIUM | CONFIRM LOW | The helper is gone: the squad needs no ram hit, so The Long Defeat keeps its own code unchanged |
| F6 | No `IOutcomeLog` lines and no manifest | MEDIUM | CONFIRM MEDIUM | Fixed: Pass, Fail, Skip, 3 tests, `1687.toml` |
| F7 | Module registration untested | MEDIUM | CONFIRM LOW | Fixed: container wiring test |
| F8 | Outer-missing test cannot fail | MEDIUM | REFUTE | Dropped: with this adapter the guard is redundant |
| F9 | Tool not in `data_gates.py`, not in Key files | LOW | CONFIRM LOW | Fixed: Key files, and two rows in `data_gates.py` |
| F10 | Unknown transform keys on a gate ignored | LOW | REFUTE | Dropped: a gate's own transform keys do not move its origin |
| F11 | Doc omits siege Story Missions | LOW | CONFIRM LOW (that part only) | Fixed: doc |

Proof after the fixes: `dotnet test TAOM.Tests -p:DisableModuleCopy=true -p:ModuleId=` 51,519
passed, 9 skipped, 1 failed (`EveryLanguage_DeclaresARowForEveryEnglishKey`: the key
`taom_troop_trait_marksman_range` from `99eb35bbb`, not this change); `tools/tests` 14,186 OK.

## Outside models: what each did

- Gemini (992 s): D1 to D4. C1, C3 and C4 came from it and hold. C6 came from it too, and Claude confirmed it wrongly. Its stair barrier "centreline"
  was wrong: the barrier runs along the south third. Its gate rank 2 (ram id 40) and tower rank 3
  (shared 601) do not hold (see Rejected).
- Codex: T2 to T5 hold where checked (vanilla wall and gate ids, counts of towers and spawners).
  T1 came back as a generator script, not a table. T5 missed the broken stair, because the packet
  asked for prefab or mesh names and this stair carries "Stairs" only in its entity name.
- Kimi: 53 engine claims with quotes; every quote checked matched. Its gate and tower rules let
  Claude test and reject two causes. C2 came from Gemini's symptom 1 rank 4 and Claude's read of
  the Long Defeat batch code.
