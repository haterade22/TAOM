# Recipe: build a village, a castle or a town scene

*[Picture 00: How to build a settlement scene]*

This is the whole road, from an empty terrain to a player who walks through the gate. It is for the person in the
Modding Kit, and it needs no code. [One work sheet for each kind of scene](scene-work-sheets.md) is there to print.
The guide is long on purpose. Read the short version and the road once, then keep the part for your kind of scene open
while you build.

**The short version**

- **The map decides the kind, the scene does not.** A row in `settlements.xml` says village, castle or town. Helm's Deep
  has "castle" in its scene name and is a town in our campaign, so it needs the shops, notables and alleys of a town.
- **A village** is street life and a field battle. **A castle** is a siege machine with a small courtyard. **A town** is
  both at once, plus shops, workshops, alleys and notables.
- **Build on your own terrain, and keep a complete scene of the same kind open beside it.** At least 95 of 100 vanilla
  scenes of a kind hold the core set, and the lists below give it with numbers.
- **The navmesh is half of the work.** The ids on its faces tell the game where villagers walk, who is inside the walls
  and which path a ladder opens. Most broken sieges are a wrong id.
- **Test every mode:** walk by day, enter a second time in the same visit, walk at night, then fight.
- **Run the checks** in the last part before you hand the scene over. They take minutes and find what eyes miss.

> **Words used here**
>
> - **Navmesh:** the hidden floor the AI walks on.
> - **Face and id:** one tile of the navmesh, and the number on it that tells the game what it is for.
> - **Level:** a switch on objects and faces: wall levels `level_1` to `level_3`, peace (`civilian`) and war (`siege`).
> - **Notable:** an important local person, placed in an `sp_notables_parent` set.
> - **`Passage`:** a door to another scene, placed as a `_barrier_passage_...` prefab.
> - **`AnimationPoint`:** a place where a person stands, sits or works.
> - **Reflection probe:** an `envmap_prop` light probe that gives metal and water their shine.
> - **Baked ambient light:** stored scene light built with the Kit's PRT tool.

How sure is this? The rules marked *(TaleWorlds)* are from their
[Modding Kit documentation](https://moddocs.bannerlord.com/authoring-mission-scenes/). The counts are from our own
census of 86 vanilla villages, 22 castles and 53 towns (`python tools/scene_census.py` with `--kind village`, `castle`
or `town`, 2026-12-02, game v1.5.7). What breaks when a part is missing was read in the game's code, file and line in
the last table. Nobody has built a new scene from this text alone yet. When you do, correct it.

## The road, in ten steps

*[Picture 01: The road from an empty terrain to the game]*

1. **Read the map row.** Find your settlement in `settlements.xml`. Note the kind, the culture and the scene names.
2. **Open a complete scene of the same kind** and walk through it in the Kit. Keep it open beside yours.
3. **Make the terrain**, and test the slopes before you place one house.
4. **Set the levels** (castle and town), before you place walls.
5. **Block out** with plain pieces at human size. Walk it with "Start mission". Change the layout now, while it is cheap.
6. **Place the logic**: spawn points, `Passage` doors, gates, siege engines, borders.
7. **Dress the scene**: houses, props, flora.
8. **Paint the navmesh** and give its faces their ids.
9. **Light and sound**: the reflection probe, the ambient sound, the baked ambient light.
10. **Check, test in the game, hand over.**

The order matters in two places. Logic comes before dressing, because a spawn point needs free ground. The navmesh comes
after the props, because it must go round them, and the Kit has **no undo for the navmesh** *(TaleWorlds)*: save before
each long painting session.

## Part I: which kind of scene is it?

*[Picture 02: Three kinds of scene]*

The kind comes from the settlement's row in `<game>/Modules/TAOM_Map/ModuleData/settlements.xml` (in the game install,
not the repo; ignore any old copy under `Modules/TAOM/ModuleData/`, [settlements.md](settlements.md)):

| Kind | The row holds | Scene names it gives |
|---|---|---|
| Village | `<Village ...>` | `<Location id="village_center" scene_name="...">`, one scene for every state |
| Castle | `<Town is_castle="true" ...>` | `center` with `scene_name` and `scene_name_1` to `_3`, one slot for each wall level; `lordshall`; `prison` |
| Town | `<Town is_castle="false" ...>` | the same as a castle, plus `tavern`, `arena`, houses |

One scene may serve all three wall levels: name it in all four slots (`scene_name` and `scene_name_1` to `_3`), as our
castles do. Villages ask for `scene_name_1` and fall back to `scene_name` only when it is empty; castles and towns ask
for the slot of their wall level, so update every slot the row sets. The interiors can stay vanilla
scenes. That is the normal case in our mod: build the outside, point the hall, the tavern and the arena at vanilla rooms
that fit the people.

**Save the scene** under `<game>/Modules/TAOM_Map/SceneObj/<name>/`, named
`taom_<people>_<village|castle|town>_<name>_forceatmo`. The word `forceatmo` matters: a scene with it
keeps the light and the weather you built, and a scene without it gets the campaign's season and hour
([atmosphere-persistence.md](../features/atmosphere-persistence.md)). Use it for Mordor, Moria or the Dead Marshes.
Leave it out when you want real sunrise and snow, and then test the scene in every season and at every hour.

### What each kind holds

The number is the count in a typical vanilla scene (the median), and every row is in at least 95 of 100 vanilla scenes
of that kind unless it says otherwise. Castle and town counts cover all three wall levels. One wall level needs a third of
the gates, walls, towers, ladders and rams, and 11 deployment points.

| Part | Village | Castle | Town |
|---|---:|---:|---:|
| Player spawn, `sp_player` | 1 | 1 | 1 |
| Player spawn outside the gate, `sp_player_outside` | none | 1 | 1 |
| Conversation points, `sp_player_conversation` | 4 | 1 (20 of 22 castles) | 9 |
| Notable sets, `sp_notables_parent` | 6 | none | 10 |
| Alleys or bandit camps, `common_area_1` to `_3` | 3 | none | 3 |
| Workshop areas | none | none | 3 |
| Places for people (`AnimationPoint` scripts) | 190 | 35 | 460 |
| Doors to other scenes (`Passage`) | none | 4 | 9 |
| Battle set, `sp_battle_set` (where the two armies spawn) | 1 | 1 | 2 (siege and alley fights) |
| Soft border posts, `border_soft` (fence round the playable ground) | 13 | 10 | 12 |
| Outer gates and inner gates | none | 3 and 3 | 3 and 3 |
| Breachable walls | none | 6 | 6 |
| Siege towers, ladders, rams | none | 6, 12, 3 | 6, 12, 3 |
| Deployment points (median of all levels together; Part V counts 11 for one wall level) | none | 19 | 19 |
| Navmesh deactivator | 1 | 1 | 1 |

> Try this: run `python tools/scene_census.py --kind town --min-share 1.0 --compare "<your scene folder>"`. It prints
> what every vanilla town has and yours lacks. Run it on the first day, not on the last. The report says PARTIAL because
> a few vanilla scenes cannot be read and are left out; that is normal. If your walls never change, the gates, ladders,
> towers and deployment points show as too few, because vanilla builds them three times. Look first at the rows where
> yours has 0.

### A good scene to learn from

- **Village:** `empire_village_a` (SandBox). Of our own, `taom_gondor_village_001_forceatmo` and
  `taom_gondor_village_004_forceatmo` hold every part that all vanilla villages hold.
- **Castle:** `empire_castle_b` (SandBoxCore).
- **Town:** `empire_town_a` (SandBoxCore).
- **Not yet a model:** our own castles and towns. Each lacks at least five parts that every vanilla one has, most often
  the set for a sally out (all 22 of ours) and the workshop signs (14 of 17 towns).

## Part II: the ground

- **Size the terrain for the fight, not for the view.** More nodes cost memory and load time. Give the far nodes a low
  resolution *(TaleWorlds)*. Distant mountains can be meshes.
- **Check the slope.** In the Kit, "Shaded", then "Terrain Angle", with the angle limit at 50. Red ground cannot be
  walked *(TaleWorlds)*. Fix the road to the gate now.
- **Bring in a heightmap** from an outside program as a 16-bit PNG if you use one, and layer masks as 8-bit grey
  *(TaleWorlds)*.
- **Paint real ground everywhere.** A terrain node with no layer painted, or only layers flagged flora in any season,
  opens a shader error box at every load. Paint a non-flora layer on every node. `python tools/check_terrain_layers.py` finds bad ones
  ([why](../reference/terrain-layer-gate.md)).
- **Use Adam**, the human model in the Kit (search for `adam0`), for every door, step and wall walk. A wall walk needs room for two men to
  pass. A stair needs its navmesh on the full width, less 0.3 to 0.9 m at each edge (ours).
- **Give a stair a body along the edges of its steps.** A smooth ramp under the steps lets men sink in to the shin. Vanilla puts a
  second body on the steps, with the body flag `has_steps` (ours: at Helm's Deep the ramp lay 0.27 m too deep).

## Part III: the village

*[Picture 03: A village from above]*

A village has two lives. By day people walk its roads. In a raid, soldiers fight over all of it.

**Place these:**

1. **`sp_player`**, where the player sees the village and has an open road to it. Not far off.
2. **`Navigation_Mesh_Deactivator`**, anywhere. Set `DisableFaceWithId` to 1 and `DisableFaceWithIdForAnimals` to 3. The
   navmesh part says why.
3. **Six notable sets (`sp_notables_parent`)**, in places where an elder would stand. Each holds five sets of people,
   and the game shows one. Do not turn the people inside it, and **never delete one of the five sets**: the game then
   hides the wrong people, and it crashes if no other place has that set.
4. **Three `common_area` prefabs** (1, 2 and 3), outside the houses. They become the bandit camps. About 15
   `AnimationPoint` places in each, some sign for the player to find them, and light at night.
5. **At least four `sp_player_conversation`**, with a good view. Never scale them.
6. **About 40 `AnimationPoint` places** (`sp_npc_...`) on the roads *(TaleWorlds)*. Chairs, benches and the three camps
   bring the rest up to the table's 190. More places do not make more villagers. Far places make villagers who only walk.
7. **`sp_battle_set`**. Keep the two armies apart and out of each other's sight, with free ground round every spawn.
8. **`border_soft` posts** round the playable ground, eight or more. They join into a fence. Everything that spawns must
   be inside.
9. **Animals** (`sp_sheep`, `sp_cow`, `sp_chicken`) in pens. Set `DisableWandering` on the big ones. If you place
   `sp_horse`, give it the horse's item id as its second tag or the scene crashes.
10. **No town people.** A spawn point that belongs to a town, such as `sp_blacksmith_with_smithing_machine`, will most
    likely crash a village *(TaleWorlds)*.
11. **`TacticalRegion`** (about three) for woods and hills, and **`TacticalPosition`** for narrow ways and high ground, so
    the AI uses your land.

**Make it a good battlefield.** Give every yard two ways out. Throw a fence down. Keep places the player can climb but
soldiers cannot reach out of the scene, because the player will stand there and shoot.

**The map row must match.** The three camps take their names from `<CommonAreas>` in the settlement's row. A camp
whose number is higher than the number of areas in the row stops the scene with an error. Our village rows have three.

## Part IV: the navmesh, and what its numbers mean

*[Picture 04: The numbers on the navmesh]*

The navmesh is the floor of the AI. Where it stops, nobody goes. Each face carries an id, and the game reads it.

**In peace (a village, and the `civilian` level of a castle or a town):**

| Id | Meaning | Where |
|---:|---|---|
| **2** | People walk here | Roads, squares, every spawn point, the camps. All of it connected |
| **1** | Closed in peace, open in a battle | Everything else a soldier may cross |
| **3** | The fence round animals | A ring round each pen. Inside the pen use 2, so the animals spawn and stay |

The deactivator switches id 1 off when the player walks, and that is why villagers keep to the road.

**In a siege (the `siege` level of a castle or a town), look at the last digit:**

- An id that **ends in 1** means **inside the walls**: the courtyard, the wall walks, the inner gate.
- Any other id means **outside**. The field is 0.
- **Ladders are the exception.** A ladder's landing and climb faces (`OnWallNavMeshId`) never end in 1, and are never 0 or -1. Vanilla uses 202 and
  203 on the left, 302 and 303 on the right. Make that face one-way, towards the wall *(TaleWorlds)*.

The whole siege AI counts with that digit: who has broken in, who may man a wall, who may climb a tower. So paint
the courtyard 1 and the field 0, and give every special face inside the walls an id such as 251 or 521.

**A castle or a town needs both, one on top of the other.** Each navmesh face has levels, as each object has. So a street
gets two faces in the same place: one with id 2 for `civilian`, one with id 1 for `siege`, each also carrying its wall
levels (`level_1` to `level_3`). `empire_castle_b` has
**six navmeshes in one file**, one for each wall level in peace and in siege, with about 29,000 faces each. Helm's Deep
has two, because its walls never change. Paint the siege navmesh first. Then copy it, give the copy the other levels,
and change its ids. When soldiers walk where no floor is, look at the levels of the face before you look at its id.

**Rules for every navmesh** *(TaleWorlds, unless noted)*:

- No face more than 1.5 m above or below the real ground.
- Each spawn point stands on a face. Off the navmesh, it does not work.
- No faces under solid props, and none where one must jump.
- Trees are fine. The AI walks round them.
- One piece per level, without gaps. `python tools/audit_scene_navmesh.py "<scene folder>"` counts islands across all
  levels and lists only small ones under 50 faces (peace plus siege meshes show at least two big islands, ours).
- Faces of even size where armies move.
- A long stair needs faces on its full width, less 0.3 to 0.9 m at each edge (ours).

**Work faster:** "Auto Generate", then "Make Quads When Possible", then "Find Tight Faces" and delete them, then "Remove
Unused Vertices". Repair the edges by hand and paint the ids last. "Mark Elevation Problem Faces" and "Select
Unconnected Faces" find the common faults. Key 1, 2 or 3 picks points, edges or faces. `Space` changes between select
and add. `Shift` and click fills the next face.

> Try this: put the `SpawnPointDebugView` prefab in the scene and open it from its script. It counts the spawn points for
> your kind of scene and flies the camera to each one that is off the navmesh. Vanilla uses it in almost every scene.

## Part V: the castle, a siege machine

*[Picture 05: A siege from above]*

A siege has **three lanes**: left, middle and right. Put the gate in the **middle** lane
*(TaleWorlds)*. The left and the right lane then each have one wall that can break, two ladders and one tower. Everything
below joins a lane by its `SideTag`. 14 of 73 vanilla scenes do it another way: the gates and the ram carry left or right,
and one wall is the middle lane.

**For each wall level, place:**

| Part | Count | What to set |
|---|---:|---|
| Breachable wall, `WallSegment` | 2, never more or fewer | Three scripts. The **top** entity holds `WallSegment` with `SideTag` `left`, `middle` or `right`, as the **attacker** sees it, all the navmesh ids, and a tag such as `wall_segment_left`. Two **direct** children tagged `solid_child` and `broken_child` **each hold their own `WallSegment`** with an empty `SideTag` and default `-1` ids |
| Places at each wall | 2 sets | On the solid wall `wait_pos` (defenders wait) and `middle_pos` (defenders fight). On the broken wall these two and `attacker_wait_pos` (attackers wait, behind cover) |
| Ladder, `siege_ladder_..._spawner` | 4, two for each side | `SideTag`, `TargetWallSegmentTag` (that lane's wall tag), its own `OnWallNavMeshId` (202 or 203 left, 302 or 303 right: it must not end in 1), its own `BarrierTagToRemove`. Pick the right size and never scale it |
| Siege tower, `siege_tower_5m`, `_9m` or `_12m_spawner` | 2 | `SideTag`, `TargetWallSegmentTag` (that lane's wall tag), `PathEntityName` (from field to wall), its own `BarrierTagToRemove`, the ramp angle |
| Battering ram, `batteringram_a_spawner` | 1 | The gate's `SideTag`, `GateTag` `outer_gate`, `PathEntityName` (from field to the outer gate's `battering_ram_rest_point`) |
| Merlons (the teeth of the wall) in the way | all of them | Tag `tower_merlon` where a tower lands, `merlon_solid_left` or `merlon_solid_right` at a ladder *(TaleWorlds)*. The game hides them when the machine is there. All vanilla scenes have the tower tag, 11 of our 22 do not |
| Outer gate and inner gate | 1 and 1 | See Part VII |
| Deployment points | 4 for the attacker, 4 for the defender, 1 for each tower, 1 for the ram | `Side`, and `SiegeWeaponTag` or the radius. Circles must not overlap. Each point needs at least one machine |
| Ballista, mangonel, trebuchet | one of each at every point that may use it | `Side` |
| Archer positions | 2 or more for each side | `defender_archer_position` (on inside faces ending in 1), `attacker_archer_position` (on outside faces), with small `strategic_archer_point` places near each |
| Deployment area | 4 or more posts for each side | `attacker_boundry`, `defender_boundry` (the Kit spells it so) |
| Cameras | 1 and 1 | An empty entity with the tag `strategycameraattacker`, and one with `strategycameradefender`, inside the deployment areas |
| `sp_battle_set` | 1 | Visible in `siege` and every wall level it serves |
| Sally-out set, `sp_sally_out_ambush_battle_set` | 1 | For sallies and ambushes. Without it the defenders start at their normal siege places. All vanilla castles and towns have it, none of ours |
| Flee lines | 1 and 1 | `flee_line_attacker`, `flee_line_defender` to the keep, on the navmesh |

**One ram, always.** With two breachable walls and no ram in the scene, the siege crashes when it starts.

**The barrier trick that we got wrong.** Put a `_barrier_ai_04x04m` on the wall where each tower and ladder lands, so
that nobody falls. Give each barrier **its own tag**, and write that tag in `BarrierTagToRemove` of **its** tower or
ladder. When the ramp drops, the game removes the barriers with that tag. At Helm's Deep one tower asked for `bl` and the
barrier was called `tl`. The barrier could not open. That was one of two faults at that tower. The next paragraph
has the other. `python tools/check_siege_scene_contract.py` finds a wrong tag, and a tower that lands
against a barrier with no tag at all.

**A tower needs flat ground at its last place.** It leans with the ground under its four wheels. If the ground dips behind it, the
foot of its entry ramp sinks; more than 2 m below or 1 m above the soldiers' floor nobody can step in. The men then stand in front of the
tower and do nothing. That was the second tower at Helm's Deep. Make the ground level there and keep the navmesh close to it. If
you cannot, set the colour of the **last** path point to 0 in its first number: the tower then takes the height and the angle of the
path, not of the ground. `python tools/audit_siege_tower_ramps.py "<scene folder>"` lists the towers that nobody can enter. It does not see
meshes as ground. `MESH?` means that the tower works only if a mesh with a body, such as a paved street, carries it.

**Send your prefab files together with the scene.** If a prefab has no file in a module that the player loads, the place
stays empty and the player sees no error. At Dol Amroth the platform under two siege ladders was such a part. The navmesh still lay
2.5 m up in the air, and by the tower tool nobody could step into the tower beside them (#1699).

**A moat** needs ditch fillers for the towers and the ram, with the tag `ditch_filler` and the side. The TaleWorlds siege
page has the steps.

**A barrier on every edge.** Draw a path along each wall edge, tick "Enable Barrier Build", and on the barrier tick "AI
Limiter" and "Agent Only". A vanilla castle has about a hundred. Keep plain `_barrier_...` prefabs off the paths of the
player: they stop the player too. One of them closed up to two thirds of a stair at Helm's Deep.

**The courtyard in peace.** `Passage` doors to the hall and the prison (`_barrier_passage_castle`,
`_barrier_passage_prison`), guards, a few servants, `sp_player` in the courtyard, `sp_player_outside` outside the gate
on `civilian` ground, `sp_player_conversation`, `border_soft` posts and `Navigation_Mesh_Deactivator` (1 and 3,
Part III). Tick `civilian` and the wall levels on peace-only items.

> Try this: give the defenders stones. A pile works only with `StonePile`, `ammopickup` and a valid `GivenItemID` (skip
> `stone_pile_l_usable`, whose `boulder_carry` does not exist). `python tools/audit_siege_props.py --scene <name>` checks them.

## Part VI: the wall that breaks

*[Picture 06: One wall, two floors]*

A breachable wall has two floors in the same place. While the wall stands, soldiers walk the ground and the wall top.
When it breaks, they climb the rubble. The navmesh holds **both**, and the wall's ids say which one is open.

| State | Closed | Open |
|---|---|---|
| Wall stands | `_overDebris...` (the path over the rubble) | the ground and the wall top |
| Wall broken | `_underDebris...` (the buried ground) and `_onSolidWall...` (the wall top) | `_overDebris...` |

**The simple way:** one id for the strip of ground under and beside the rubble only, written in every ground and debris
field. It is off while the wall stands and on when it breaks. The wall top (`_onSolidWallGenericNavmeshID`) keeps an id
of its own that ends in 1 and is separate from the breach ids. Give left and right walls different ids (2xx left, 3xx
right). 12 of our 22 castles and towns do this.

**The full way,** as vanilla does it, with ids for the right wall of `empire_castle_b`: ground outside 328, ground inside
391, under the rubble 342, 331 and 341, over the rubble 371, 381 and 361, wall top 351. Fewer soldiers get stuck at the
edge of the rubble. All of these rubble and wall-top ids but 342 end in 1, because a man on them is inside.

**Never set the debris ids to -1 on a strip that goes through the wall.** We did that for a few hours on 2026-12-02, and
then undid it. The strip stayed on, and the navmesh had a 74 m path from the field into Helm's Deep, through solid
stone. After any change here, test that there is **no** path from the field to the courtyard with the gates shut and the
ladders down. The Kit's "Find Path" tool and the X and Z keys of the navmesh inspector show a path between two
points. `python tools/audit_siege_reach.py "<scene folder>"` tests the whole castle at once, with the gates shut, the walls whole and the ladders down.

## Part VII: the two gates

*[Picture 07: The gatehouse]*

The ram breaks the outer gate. **Soldiers break the inner gate with their own weapons** *(TaleWorlds)*. The middle lane
opens when both are down.

| | Outer gate | Inner gate |
|---|---|---|
| Tag | `outer_gate` | `inner_gate` |
| Hit points *(TaleWorlds)* | 12,000, 15,000 and 18,000 at wall level 1, 2 and 3 | 1,000 |
| `NavigationMeshId` (under closed doors) | 502 | 521, it ends in 1 because it is inside |
| `NavigationMeshIdToDisableOnOpen` (under open leaves) | 512 | 531 |

- **Leave at least 7 m between them.** In 73 vanilla castles and towns the distance is 6.8 m or more, and typically 9 m.
  Soldiers need room to swing. Helm's Deep has 1.7 m and needs code help: list scenes at 5 m or less (exact case) in
  `Main/_Module/ModuleData/siege/siege_gate_link.json` with field id 0 at the outer gate, then build and restart ([siege-gate-link.md](../features/siege-gate-link.md)).
- **Set the ids on the gate and on real faces.** Vanilla prefabs carry other defaults (461, 462 or 1000); an unpainted id blocks nobody.
- **Move and widen `middle_position`** inward on both gates; the outer gate's must lie past the inner gate, never between them.
- **Never hide a gate** that you do not use. Delete it. The AI takes the first gate with the tag, hidden or not, and a
  hidden gate never opens, so its lane stays shut. Four of our scenes had a hidden inner gate until 2026-12-02.
- **Scale a gate evenly** in all three directions.
- **Face the gate outward** (`+y` to the field, `-y` to the courtyard where the leaves swing inward) as its own scene
  entity, never inside a gatehouse prefab. Use an inner prefab for the inner gate, and never put both tags on one gate.

The full list is in [castle-gates.md](../reference/engine/castle-gates.md#what-a-scene-must-set).

## Part VIII: the town

*[Picture 08: What a town adds]*

Build the castle first: walls, gates and siege, exactly as above. Then fill it with a town.

1. **`Passage` doors.** `_barrier_passage_tavern`, `_barrier_passage_arena`, `_barrier_passage_castle` (the hall) and
   `_barrier_passage_prison`. Add `_barrier_house_1` to `_3` for the houses in the map row. Each door leads to a room that
   the row names. Without the door the player can still enter from the town menu, but when he walks out he starts at the
   corner of the map, at 0, 0, 0.
2. **The traders.** Goods merchant, armourer, weaponsmith, blacksmith, horse merchant and barber. One of each at least.
3. **Three workshops** (the prefabs `workshop_1`, `workshop_2` and `workshop_3`), each with a notable set and a shop sign. The
   number must exist in the town. Vanilla towns have three. A wrong number crashes the scene.
4. **Three alleys** (`common_area_1` to `_3`), where the gangs stand.
5. **Ten notable sets** (`sp_notables_parent`): seven in the middle of the town, and one at each workshop.
6. **`sp_outside_near_town_main_gate`**, outside the main gate. Some fights start there, and without it they crash.
7. **A second `sp_battle_set`** for the alley fights, visible in `civilian` and its wall levels, with both sides close together.
8. **People.** A vanilla town has about 460 `AnimationPoint` places. Balance work and talk.
9. **Give the disguise mission a `Passage`.** It needs at least one tavern `Passage`, arena `Passage` or workshop, and
   crashes without any.
10. **Peace basics.** Place `Navigation_Mesh_Deactivator` (1 and 3), `border_soft` posts and `sp_player_conversation` points (Part III).

**Both spawn points, always.** On the first walk by day the player starts at `sp_player_outside`. At night, and on every
later walk of the same visit, he starts at `sp_player`. Without that one he starts at the corner of the map, at 0, 0, 0.
Two of our town scenes, Western Moria and the Mordor town, had that fault until 2026-12-02.

## Part IX: one scene, six faces

*[Picture 09: Levels]*

Castles and towns are one scene with a switch. The game knows five level names: `level_1`, `level_2`, `level_3` for
the walls, `siege` and `civilian` for the mission. A siege at wall level 2 loads `level_2 siege`. A walk in the same town
loads `civilian level_2`.

- **An object shows when every level of the mission is ticked on it.** A stall in `level_1`, `level_2`, `level_3` and
  `civilian` shows in every walk and in no siege. An object with no level always shows.
- **Tick every level you mean.** A piece with `siege` only, and no wall level, never shows in a siege by
  TaleWorlds' rule, and the Kit's "Require all levels" view hides it. Always tick the wall levels too.
- **Navmesh faces have levels too** (Part IV): two navmeshes (peace and siege) when all wall levels share one fortress,
  or six (peace and siege for each wall level) when each wall level has its own walls. When the wall moves, the faces on
  it must move.
- **You may skip the upgrades.** Helm's Deep is one fortress at every wall level. Then give each siege part all three
  wall levels and build it once.
- **A village needs none of this.**

> Try this: "Start mission as" in the Kit (`Alt` and `5`) asks for the levels. Start your castle as `level_1` with `siege`,
> then as `level_3` with `civilian`.

## Part X: light and sound

- **One reflection probe (`envmap_prop`)** at least, at head height in the open. Without it, metal looks dead. Use
  `local_envmap_prop` in caves and halls.
- **One ambient sound** for the kind of place (`village_ambient_sound` and its like), with "Is Master Sound" on and "Is
  Triggered" off.
- **A river that sounds like one:** draw a path on the water, and put `path_converger` with the path's name on the sound.
  The sound then follows the camera.
- **Light every place where people talk.** Torches in dark rooms need `alwaysBurn`.
- **Bake the ambient light** in the Kit's PRT tool. For a town, a grid 1.5 m wide and 2.5 m high *(TaleWorlds)*. Use "Bake
  All Levels". Only 5 of the 67 scenes in our map module had this bake on 2026-12-02, and it is the cheapest way to
  make a scene look better.

## What crashes the game

*[Picture 10: What crashes the game]*

Each row was read in the game's code (v1.5.7). "Crash" means that the code uses the missing thing without a check.

**With our mod loaded, many of these do not close the game.** [Mission start guard](../features/mission-start-guard.md)
catches the error, and you see one line: "... failed in ... The mission goes on, with that step cut short". The people or
the armies then do strange things. Treat it as a crash, and check `[MissionStartGuard]` in `Logs/taom_debug_*.log`.

| Missing or wrong | Kind | What happens | Code |
|---|---|---|---|
| One of the five sets in every `sp_notables_parent`, or in one at a workshop | village, town | Crash when the scene opens. With the set in other places, the wrong people are hidden | `NotableSpawnPointHandler.cs:67-117`, `:197-219` |
| Alley or camp number higher than the areas in the map row | village, town | Crash when people spawn | `CommonAreaMarker.cs:21-30`, `MissionAgentHandler.cs:297` |
| Workshop number that the town does not have | town | Crash when people spawn | `WorkshopAreaMarker.cs:30-36` |
| `sp_horse` without the horse's item id as its second tag | all | Crash when animals spawn | `SandBoxHelpers.cs:208-212` |
| `sp_outside_near_town_main_gate` | town | Crash in fights at the gate | `WhileEnteringSettlementBattleMissionController.cs:93` |
| No tavern `Passage`, arena `Passage` or workshop | town | Crash in the disguise mission | `DisguiseMissionLogic.cs:721-724` |
| No battering ram, with two breachable walls | castle, town | Crash when the siege starts | `SiegeMissionPreparationHandler.cs:190` |
| Any number of breachable walls but two at one wall level. A wall with an empty `SideTag` does not count | castle, town | Crash when the siege starts | `SiegeMissionPreparationHandler.cs:141-199` |
| A deployment point with no machine in its circle or tag | castle, town | Crash when the siege starts | `DeploymentPoint.cs:80-102` |
| A tower whose `TargetWallSegmentTag` names no wall, or a ram whose `GateTag` names no gate | castle, town | Crash when the siege starts | `DeploymentPoint.cs:156-165` |
| `solid_child` or `broken_child` without a `WallSegment` script | castle, town | Crash when the siege starts | `WallSegment.cs:253-254` |
| No outer gate | castle, town | Crash when the attackers spawn | `TeamAISiegeComponent.cs:56-57`, `BehaviorAssaultWalls.cs:58`, `:77` |
| No inner gate | castle, town | Crash when the outer gate opens or breaks | `BehaviorAssaultWalls.cs:122` |
| No `FightAreaMarker` in the lord's hall | castle, town | Crash in the fight for the keep | `LordsHallFightMissionController.cs:47` |
| No `sp_player_near_arena_master`, or no `sp_arena` | arena | Crash in practice fights | `ArenaPracticeFightMissionController.cs:94, 130, 580-612` |

**And what fails without a word:** a spawn point off the navmesh, an empty `BarrierTagToRemove`, a gate id on no face, a
wall top whose id does not end in 1, a ladder face whose id does, a missing `sp_player`.

**Keep `scene.xscene` lean.** The native loader uses a fixed 32 MB scratch arena; past roughly 11 MB or 164,000 XML
elements under `<entities>` (especially expanded houses with per-LOD material overrides), a siege can crash at load with RAM to spare ([battle-load-diagnostics.md](../features/battle-load-diagnostics.md)).

## Before you hand it over

*[Picture 11: The last hour]*

**First set the scene names** in `<game>/Modules/TAOM_Map/ModuleData/settlements.xml` (keep UTF-8 with BOM and CRLF;
repointing takes effect on the next save load).

**Then run these** from the repo folder. All except `scene_map.py` only read; point its `--out` outside the repo. Set
`BANNERLORD_GAME_DIR` if the game is not on `E:\Steam\...` (needs `lz4`, plus `numpy` and `pillow` for `scene_map.py`).
Exit 2 or 3 is never a pass; audit tools exit 0 even with findings, so read their output. `<scene folder>` is the full path in quotes.

| Command | What it finds |
|---|---|
| `python tools/scene_census.py --kind <kind> --min-share 1.0 --compare "<scene folder>"` | What every vanilla scene of the kind has and yours lacks |
| `python tools/check_siege_wall_scripts.py` | Breachable walls written out in the scene file (missing `solid_child` or `WallSegment` script, or an odd count of sided walls); two walls for each wall level are still yours to count |
| `python tools/check_siege_scene_contract.py` | Towers and ladders with a wrong barrier tag, towers that land against a barrier, gates that stand too close, hidden gates, gates whose navmesh id is on no face |
| `python tools/repaint_siege_navmesh.py --check "<scene folder>"` | Wall tops not ending in 1 and walls sharing ids (prints the plan; `--apply --backup <dir>` writes with game and Kit closed) |
| `python tools/audit_scene_navmesh.py "<scene folder>"` | Navmesh islands, and ids that no face has |
| `python tools/audit_siege_tower_ramps.py "<scene folder>"` | Siege towers that nobody can enter |
| `python tools/audit_siege_reach.py "<scene folder>"` | Ways into the castle while everything is shut, and archer places on ground that counts as outside |
| `python tools/scene_map.py "<scene folder>" --out <page.html>` | A map page of the scene with the navmesh and the entities |
| `python tools/check_terrain_layers.py` | Terrain that opens the shader error box |
| `python tools/audit_siege_props.py --scene <scene name>` | Stones and arrows that nobody can pick up (add `--game "<game>"` if not on `E:\Steam\...`) |
| `python tools/check_scene_prefabs.py "<scene folder>/scene.xscene"` | Parts of the scene that no player has |
| `python tools/check_prefab_budget.py` | `TAOM_Map/Prefabs` only (add `--dir` if not on `E:\Steam\...`); the 131,072 cap also counts vanilla and other loaded modules ([module-map.md](module-map.md#the-prefab-entity-cap)) |
| `python tools/audit_scene_names.py` | Map rows that name a scene that is not there |

**Play these.** A check on paper does not replace them. To test raids and siege setups without waiting on a campaign,
add the scene to `Main/_Module/ModuleData/custom_battle_scenes.xml` and use Custom Battle ([custom-battles.md](../features/custom-battles.md)).

1. **Village** (no gate, no `Passage` and no traders): start at `sp_player` by day, enter a second time in the same
   visit, then walk at night. Talk to each notable and find the three camps.
2. **Castle** (no notables, camps or traders): walk by day from outside the gate, leave and walk in again in the same
   visit, then walk at night. Use the `Passage` doors to the hall and the prison.
3. **Town:** walk by day from outside the gate, leave and walk in again in the same visit, then walk at night. Use every
   `Passage` door, talk to each trader and each notable, and find the three alleys.
4. Village: fight a raid as attacker and as defender.
5. Castle and town: a siege as attacker with **two towers and a ram**, one with **ladders only**, and one with a
   **broken wall**. Watch each lane until men stand on the wall. Then defend once.
6. Do it at wall level 1, 2 and 3 if your walls change.

**Hand over:**

- **Copy `<game>/Modules/TAOM_Map/SceneObj/<scene>/` and `SceneEditData/<scene>/` outside the game.** Our map module is
  not in git, a reinstall removes your work, and Kit Save deletes extra files in `SceneObj` and crashes without `SceneEditData`.
- Send any custom prefabs (`TAOM_Map/Prefabs/`) and assets (`Assets/`, `AssetSources/`) you added.
- Write down the settlement id(s), levels used, painted ids, any `siege_gate_link.json` entry and what you did not test.

## Tips from scenes that went wrong

- **A difference from vanilla is a question, not a fault.** Ask what the part does before you "repair" it.
- **Copy, then rename.** A copied ladder brings its old tags, its old navmesh id and its old lane. Change all of them. At
  Gondor castle 003 a copied barrier kept the tag of the other wall, so one ladder opened two places and the other none.
- **Give siege parts speaking tags:** `barrier_tower_left`, not `bl`.
- **Build the left lane, test it, then build the right one.** Two unfinished lanes hide each other's faults.
- **Watch one soldier, not the army.** Follow him from the field to the courtyard. He stops at the fault.
- **When soldiers stand still, look for three things:** a barrier that is still up, a face with the wrong id, a path that
  ends too early.
- **Leave editor notes.** An icon with a clear name on the spot is better than a sentence in a chat.
- **Save under a new name before a big change.** Do not count on the Kit's backup: we have seen it only
  for the campaign map.

## Sources

- TaleWorlds: [What makes a village scene](https://moddocs.bannerlord.com/authoring-mission-scenes/villages/),
  [What makes a siege scene](https://moddocs.bannerlord.com/authoring-mission-scenes/sieges/),
  [What makes an arena scene](https://moddocs.bannerlord.com/authoring-mission-scenes/arenas/),
  [Spawn point guide](https://moddocs.bannerlord.com/authoring-mission-scenes/script-components/scene_spawn_points_guide/),
  [Navmesh](https://moddocs.bannerlord.com/editor/scene-editor/nav_mesh/),
  [Scene level system](https://moddocs.bannerlord.com/editor/scene-editor/level_system/),
  [Ambient light bake](https://moddocs.bannerlord.com/editor/scene-editor/prt/),
  [Tactical positions](https://moddocs.bannerlord.com/authoring-mission-scenes/tactical_positions/), read 2026-12-02.
- Ours: [settlements.md](settlements.md), [module-map.md](module-map.md),
  [castle-gates.md](../reference/engine/castle-gates.md), [scene-binary-formats.md](../reference/scene-binary-formats.md),
  [recipe-add-a-field-battle-scene.md](recipe-add-a-field-battle-scene.md) for open-field battles.
- The illustrated edition is built from this file: [tools/newsletter/scene-guide](../../tools/newsletter/scene-guide/README.md).
