# Work sheets for a new scene
Three printable checklists for building, testing, and handing over a settlement scene, following [the guide](recipe-build-a-settlement-scene.md).

## Village

**Before you start**
- [ ] Find the settlement row in `settlements.xml`; confirm `<Village>`, culture and scene names.
- [ ] Keep `empire_village_a` open beside your scene.
- [ ] Run `python tools/scene_census.py --kind village --min-share 1.0 --compare "<scene folder>"`.

**Ground and layout**
- [ ] Block out at human size, then walk with Start mission before dressing.
- [ ] Set Shaded, Terrain Angle and limit 50; fix every red unwalkable slope.
- [ ] Paint a non-flora layer on every terrain node.
- [ ] Check doors and steps with `adam0`. Give each stair a body along its steps, with the flag `has_steps`.

**Place these**
- [ ] Place one `sp_player` overlooking the village with an open road.
- [ ] Place one `Navigation_Mesh_Deactivator`; set `DisableFaceWithId` 1 and `DisableFaceWithIdForAnimals` 3.
- [ ] Place six `sp_notables_parent` sets; never rotate people or delete any five people sets.
- [ ] Place `common_area_1` to `common_area_3` outside houses, matching `<CommonAreas>`, with 15 `AnimationPoint` places each.
- [ ] Place four `sp_player_conversation` points with views; never scale them.
- [ ] Place 40 road `sp_npc_...` `AnimationPoint` places, reaching about 190 overall.
- [ ] Place one `sp_battle_set`; separate armies, block mutual sight, clear spawn ground, and give every yard two exits.
- [ ] Ring playable ground with eight `border_soft` posts, keeping every spawn inside.
- [ ] Pen `sp_sheep`, `sp_cow`, `sp_chicken`; set `DisableWandering` on large animals; give `sp_horse` its item id as second tag.
- [ ] Exclude town spawns such as `sp_blacksmith_with_smithing_machine`.
- [ ] Place three `TacticalRegion` entities and `TacticalPosition` entities for narrow or high ground.

**Navmesh**
- [ ] Paint after props and save before long sessions; Kit navmesh has no undo.
- [ ] Connect id 2 across roads, camps and every spawn; use id 1 for other battleground.
- [ ] Ring animal pens with id 3 and paint their interiors id 2.
- [ ] Run Auto Generate, Make Quads When Possible, Find Tight Faces, Remove Unused Vertices; repair edges before painting ids.
- [ ] Keep faces within 1.5m of ground, off solid props and jumps; inset stair navmesh 0.3 to 0.9m at each edge.

**Light and sound**
- [ ] Place one head-height `envmap_prop` outside; use `local_envmap_prop` indoors.
- [ ] Place `village_ambient_sound` with Is Master Sound on and Is Triggered off.
- [ ] Light every conversation and camp; set `alwaysBurn` on torches in dark rooms.
- [ ] Bake ambient light with PRT Bake All Levels.

**Check and play**
- [ ] Run `python tools/audit_scene_navmesh.py "<scene folder>"`; investigate reported islands and missing ids.
- [ ] Run `python tools/check_terrain_layers.py`; fix every reported node.
- [ ] Run `python tools/check_scene_prefabs.py "<scene folder>/scene.xscene"`.
- [ ] Walk by day, re-enter same visit, then night; talk to every notable and find three camps.
- [ ] Fight a raid as attacker and defender.

**Hand it over**
- [ ] Point `village_center` `scene_name_1` to your scene in `settlements.xml`, preserving UTF-8 BOM and CRLF.
- [ ] Copy `<game>/Modules/TAOM_Map/SceneObj/<scene>/` and `SceneEditData/<scene>/` outside game; include custom prefabs and assets.
- [ ] Record settlement ids, painted navmesh ids and untested work.

## Castle

**Before you start**
- [ ] Find the `<Town is_castle="true">` row; note culture and every center scene slot.
- [ ] Keep `empire_castle_b` open beside your scene.
- [ ] Run `python tools/scene_census.py --kind castle --min-share 1.0 --compare "<scene folder>"`.

**Ground and layout**
- [ ] Set `level_1` to `level_3`, `siege`, `civilian`; block out three lanes with middle gate, then use Start mission.
- [ ] Set Shaded, Terrain Angle and limit 50; fix every red unwalkable slope.
- [ ] Check doors, steps and wall walks with `adam0`: two men pass on a wall walk. Give each stair a body along its steps, with the flag `has_steps`.
- [ ] Flatten each tower's final ground; keep its entry within 2m below or 1m above soldiers' floor.

**Place these**
- [ ] Place `sp_player` in courtyard and `sp_player_outside` beyond gate on `civilian` ground.
- [ ] Place `Navigation_Mesh_Deactivator`; set `DisableFaceWithId` 1 and `DisableFaceWithIdForAnimals` 3.
- [ ] Place one `sp_player_conversation` and ten `border_soft` posts; tick `civilian` and wall levels on peace items.
- [ ] Place four `Passage` doors, including `_barrier_passage_castle` and `_barrier_passage_prison`.
- [ ] Per wall level, place exactly two `WallSegment` walls with attacker-view `SideTag` `left` and `right`.
- [ ] Put the navmesh ids on the top entity's `WallSegment`. Its direct children, tagged `solid_child` and `broken_child`, each hold a `WallSegment` with empty `SideTag` and `-1` ids.
- [ ] Per level, place four `siege_ladder_..._spawner` entities, two per side; set `SideTag`, `TargetWallSegmentTag`, `OnWallNavMeshId`, `BarrierTagToRemove`; never scale.
- [ ] Per level, place two `siege_tower_5m`, `_9m` or `_12m_spawner`; set `SideTag`, `TargetWallSegmentTag`, `PathEntityName`, ramp angle, `BarrierTagToRemove`.
- [ ] Place one `batteringram_a_spawner` per level; set `SideTag`, `GateTag` `outer_gate` and `PathEntityName`. Its path ends at the gate's `battering_ram_rest_point`.
- [ ] Put `_barrier_ai_04x04m` at every tower and ladder landing, with unique tags matching its `BarrierTagToRemove`.
- [ ] Tag `tower_merlon` at towers and `merlon_solid_left` or `merlon_solid_right` at ladders.
- [ ] Place 11 deployment points per level: four attacker, four defender, one per tower, one ram.
- [ ] Set `Side`, `SiegeWeaponTag` or radius; prevent overlapping circles and give every point a machine.
- [ ] Place at least two `defender_archer_position` (on ids ending in 1) and two `attacker_archer_position` (outside), with small `strategic_archer_point` places near each.
- [ ] Place four posts per side using `attacker_boundry` and `defender_boundry`; add `strategycameraattacker` and `strategycameradefender`.
- [ ] Place `sp_battle_set`, `sp_sally_out_ambush_battle_set`, `flee_line_attacker` and `flee_line_defender`; put flee lines on navmesh.
- [ ] Place `outer_gate` and `inner_gate` 7m apart; move both `middle_position` entities inward, outer past inner.
- [ ] Set outer hit points 12,000, 15,000, 18,000 by wall level, and inner hit points 1,000.
- [ ] Set outer `NavigationMeshId`/`NavigationMeshIdToDisableOnOpen` to 502/512, inner to 521/531, on real faces.

**Navmesh**
- [ ] Paint siege first, then copy; streets need `civilian` id 2 and `siege` id 1 faces, both carrying served wall levels.
- [ ] Use ids ending 1 inside walls and field 0; paint courtyard 1 and special inside faces 251 or 521.
- [ ] Ladder landings use 202/203 left and 302/303 right, never ending 1, never 0 or -1; make one-way toward wall.
- [ ] Use separate 2xx left and 3xx right breach ids across ground/debris fields, never -1; wall tops need distinct ids ending 1.
- [ ] Confirm that no path joins field and courtyard while gates are shut and walls whole (`audit_siege_reach.py` below).

**Light and sound**
- [ ] Place one head-height `envmap_prop` outside; use `local_envmap_prop` indoors.
- [ ] Place castle ambient sound with Is Master Sound on and Is Triggered off.
- [ ] Light conversation places, set `alwaysBurn` on dark-room torches, and bake ambient light using PRT Bake All Levels.

**Check and play**
- [ ] Run `python tools/check_siege_wall_scripts.py`.
- [ ] Run `python tools/check_siege_scene_contract.py`.
- [ ] Run `python tools/repaint_siege_navmesh.py --check "<scene folder>"`.
- [ ] Run `python tools/audit_scene_navmesh.py "<scene folder>"`; read findings even after exit 0.
- [ ] Run `python tools/audit_siege_tower_ramps.py "<scene folder>"`.
- [ ] Run `python tools/audit_siege_reach.py "<scene folder>"`.
- [ ] Run `python tools/check_terrain_layers.py`; paint a non-flora layer on every reported node.
- [ ] Run `python tools/check_scene_prefabs.py "<scene folder>/scene.xscene"`; send each missing prefab file with the scene.
- [ ] Walk from outside by day, re-enter same visit, then night; use hall and prison `Passage` doors.
- [ ] Fight sieges with two towers and ram, ladders only, then broken wall; defend once, repeating every changing wall level.

**Hand it over**
- [ ] Set all used `center` scene slots in `settlements.xml`, preserving UTF-8 BOM and CRLF.
- [ ] Copy `<game>/Modules/TAOM_Map/SceneObj/<scene>/` and `SceneEditData/<scene>/` outside game; include custom prefabs and assets.
- [ ] Record settlement ids, levels, painted ids, `siege_gate_link.json` entries and untested work.

## Town

**Before you start**
- [ ] Find the `<Town is_castle="false">` row; note culture, center slots and interior rooms.
- [ ] Keep `empire_town_a` open beside your scene.
- [ ] Run `python tools/scene_census.py --kind town --min-share 1.0 --compare "<scene folder>"`.

**Ground and layout**
- [ ] Set `level_1` to `level_3`, `siege`, `civilian`; block out three lanes with middle gate, then use Start mission.
- [ ] Check doors, steps and wall walks with `adam0`: two men pass on a wall walk. Give each stair a body along its steps, with the flag `has_steps`.
- [ ] Set Terrain Angle 50, fix red slopes; flatten tower endings with entries 2m below to 1m above soldiers' floor.

**Place these**
- [ ] Place `sp_player` inside and `sp_player_outside` beyond gate on `civilian` ground; night and repeat visits start inside.
- [ ] Place `Navigation_Mesh_Deactivator`; set `DisableFaceWithId` 1 and `DisableFaceWithIdForAnimals` 3.
- [ ] Place nine `sp_player_conversation` points and twelve `border_soft` posts; tick `civilian` and wall levels on peace items.
- [ ] Place nine `Passage` doors, including `_barrier_passage_tavern`, `_barrier_passage_arena`, `_barrier_passage_castle`, `_barrier_passage_prison` and `_barrier_house_1` to `_3`.
- [ ] Per wall level, place exactly two `WallSegment` walls with attacker-view `SideTag` `left` and `right`.
- [ ] Put the navmesh ids on the top entity's `WallSegment`. Its direct children, tagged `solid_child` and `broken_child`, each hold a `WallSegment` with empty `SideTag` and `-1` ids.
- [ ] Per level, place four `siege_ladder_..._spawner` entities, two per side; set `SideTag`, `TargetWallSegmentTag`, `OnWallNavMeshId`, `BarrierTagToRemove`; never scale.
- [ ] Per level, place two `siege_tower_5m`, `_9m` or `_12m_spawner`; set `SideTag`, `TargetWallSegmentTag`, `PathEntityName`, ramp angle, `BarrierTagToRemove`.
- [ ] Place one `batteringram_a_spawner` per level; set `SideTag`, `GateTag` `outer_gate` and `PathEntityName`. Its path ends at the gate's `battering_ram_rest_point`.
- [ ] Tag each landing `_barrier_ai_04x04m` to match its machine; add `tower_merlon`, `merlon_solid_left` and `merlon_solid_right` tags.
- [ ] Place 11 deployment points per level: four attacker, four defender, two tower, one ram; assign machines without overlapping circles.
- [ ] Place at least two `defender_archer_position` (on ids ending in 1) and two `attacker_archer_position` (outside), with small `strategic_archer_point` places near each.
- [ ] Place four posts per side using `attacker_boundry` and `defender_boundry`; add `strategycameraattacker` and `strategycameradefender`.
- [ ] Place siege and alley `sp_battle_set` entities, `sp_sally_out_ambush_battle_set`, `flee_line_attacker` and `flee_line_defender`.
- [ ] Place `outer_gate` and `inner_gate` 7m apart; move both `middle_position` entities inward, outer past inner.
- [ ] Set outer hit points 12,000/15,000/18,000, inner 1,000; set `NavigationMeshId` 502/521 and `NavigationMeshIdToDisableOnOpen` 512/531 on real faces.
- [ ] Place one goods merchant, armourer, weaponsmith, blacksmith, horse merchant and barber.
- [ ] Place `workshop_1`, `workshop_2`, `workshop_3` with valid town numbers and shop signs.
- [ ] Place `common_area_1` to `common_area_3` for gangs, matching the map row.
- [ ] Place ten `sp_notables_parent`: seven central, one per workshop; keep all five people sets in each.
- [ ] Place `sp_outside_near_town_main_gate` outside the main gate.
- [ ] Place about 460 `AnimationPoint` places, balancing work and talk.

**Navmesh**
- [ ] Paint `siege`, copy `civilian`; streets use civilian/siege 2/1, courtyard 1, field 0; inside ids end 1, faces carry wall levels.
- [ ] Ladder landings use 202/203 left and 302/303 right, never ending 1, never 0 or -1; make one-way toward wall.
- [ ] Use separate 2xx left and 3xx right breach ids across ground/debris fields, never -1; wall tops need distinct ids ending 1.
- [ ] Confirm that no path joins field and courtyard while gates are shut and walls whole (`audit_siege_reach.py` below).

**Light and sound**
- [ ] Place one head-height `envmap_prop` and ambient sound; set Is Master Sound on and Is Triggered off.
- [ ] Light conversations, set `alwaysBurn` on dark-room torches, and bake PRT with Bake All Levels, grid 1.5 m wide and 2.5 m high.

**Check and play**
- [ ] Run `python tools/check_siege_wall_scripts.py`.
- [ ] Run `python tools/check_siege_scene_contract.py`.
- [ ] Run `python tools/repaint_siege_navmesh.py --check "<scene folder>"`.
- [ ] Run `python tools/audit_scene_navmesh.py "<scene folder>"`; read findings even after exit 0.
- [ ] Run `python tools/audit_siege_tower_ramps.py "<scene folder>"`.
- [ ] Run `python tools/audit_siege_reach.py "<scene folder>"`.
- [ ] Run `python tools/check_terrain_layers.py`; paint a non-flora layer on every reported node.
- [ ] Run `python tools/check_scene_prefabs.py "<scene folder>/scene.xscene"`; send each missing prefab file with the scene.
- [ ] Walk from outside by day, re-enter same visit, then night; use every `Passage`, meet traders and notables, find three alleys.
- [ ] Fight sieges with two towers and ram, ladders only, then broken wall; defend once, repeating every changing wall level.

**Hand it over**
- [ ] Set all used `center` scene slots in `settlements.xml`, preserving UTF-8 BOM and CRLF.
- [ ] Copy `<game>/Modules/TAOM_Map/SceneObj/<scene>/` and `SceneEditData/<scene>/` outside game; include custom prefabs and assets.
- [ ] Record settlement ids, levels, painted ids, `siege_gate_link.json` entries and untested work.
