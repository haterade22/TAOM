# What a town, castle or village needs on the campaign map

The campaign map is one scene, `TAOM_Map/SceneObj/Main_map/scene.xscene`. Each settlement is one entity there, named
with the settlement's id, and the engine finds everything else by tags and upgrade levels below that entity. A part that
is missing or has the wrong level gives no log line: the map shows two states together, or a siege reads an empty slot and throws.
The entity must stand at the top level of the scene, or directly below an entity whose name starts with `campaign_icon_capsule`
(the base game's way): `GetCampaignEntityWithName` looks nowhere else (native `0x1C1BC0`), and the load throws when it finds none.
`python tools/check_map_places.py` checks every place (#1704). How a settlement row is added: [settlements.md](../modding/settlements.md).

## Levels: which part shows when

`SettlementVisual.RefreshLevelMask` (v1.5.7) builds the state of a place, and `SetSettlementLevelVisibility` hides every
entity below it whose `<levels>` do not hold the WHOLE state. An entity with no `<levels>` shows in every state. What
stands below a hidden entity is hidden too.

| Place | State |
|---|---|
| Town, castle | `level_1`, `level_2` or `level_3` (the wall level), with `civilian`, or `siege` while it is besieged |
| Village | `level_1` below 200 hearths, `level_2` below 600, else `level_3`, with `civilian`, or `looted` after a raid |
| Hideout | `level_1` |

So a part that stands in peace at every size needs `level_1`, `level_2`, `level_3` and `civilian`. A burnt village model needs the
three sizes and `looted`.

**The scene's own level list** (`<levels>` at the top of the file) must hold each name. The engine asks for the mask of a name and gets 0 for one
that is not there, so the state then asks for nothing. Our map had no `looted` until #1704, and 803 of 804 villages showed the burnt copy on top
of the normal one. `level_1`, `level_2` and `level_3` must have the masks 2, 4 and 8: some of the code uses the constants of
`GameEntity.UpgradeLevelMask`.

## Parts of a town or castle

| Tag | How many | What reads it |
|---|---|---|
| `main_map_city_gate` | 1, on land | the gate a party enters; the Kit writes it to `gate_posX` and `gate_posY` at each save |
| `map_settlement_circle` | 1 | the circle under the cursor |
| `map_banner_placeholder` | 1 or more for each wall level. The lowest level of its PARENT counts, no level or `base` counts for all. A parent with only other levels stops the campaign load | `SettlementVisual.OnStartup` |
| `map_defensive_engine_<n>` | exactly 4 for each wall level | the defenders' engines |
| `map_siege_engine_<n>` | exactly 4 | the attackers' ranged engines |
| `map_siege_ram`, `map_siege_tower` | exactly 1 and 2 | the attackers' melee engines |
| `map_breachable_wall` | exactly 2 for each wall level, with a `map_solid_wall` and a `map_broken_wall` child | `RefreshWallState` shows one child of the two |
| `map_camp_area_1`, `map_camp_area_2` | 1 or more, on land | `MapScene.GetSiegeCampFrames`, where besiegers stand |
| `siege_preparation` | any number | tents and palisades that show when the siege camp is ready |

- **The numbers are exact.** `SettlementVisual.CalculateDataAndDurationsForSiegeMachine` and `SettlementVisualManager.TickSiegeMachineCircles` index arrays of 4
  ranged and 3 melee engines with these places, with no guard: one too few throws when that engine fires, one too many throws in a siege of the player.
- A wall piece with no tag never hides. At the base game's `castle_A1` to `castle_A9` the whole piece then stands in front of the broken one, and at
  `castle_V2` to `castle_V8` both pieces always show. Look at the tags before you copy their walls.
- The wall entity's and the defender place's OWN levels decide for which wall level they count; a group above them does not.
- Wall `i` of the list belongs to wall section `i modulo 2`. When each wall level has its own two walls, keep them in the order level 1, level 1, level 2, level 2, level 3, level 3.
- Every marker of a siege needs the level `siege` and not `civilian`, on itself or on its group, or the mask `visible_only_when_editing`. Without one of them the marker's
  model shows in peace.
- A camp area is the unit square of its entity. The engine tries 20 random points in it for each party, and a party with no place goes to the gate. The gate below
  wants a quarter of it on land, which is our own limit, and takes a good `map_camp_area_2` when area 1 is bad. Land is what
  `DefaultPartyNavigationModel.IsTerrainTypeValidForDefault` takes: the navmesh face groups 1 to 6, 15, 16, 17 and 20.

## The scene itself

- One top-level `border_min` and one `border_max`: `MapScene.Load` reads them with no guard, and the dedicated server of the co-op mod reads them too, with
  the terrain's `node_dimension_x`, `node_dimension_y` and `node_size`.
- One entity with the script `SettlementPositionScript` (ours is named `settlements_scripts`), anywhere. `SettlementPositionScript.OnInit` registers the distance cache of the whole map and never asks where its
  entity stands, so a second one only reads the 16.7 MB cache a second time at each campaign load, and makes the Kit write every position twice.

## The gate

`python tools/check_map_places.py` reads the live scene, its `navmesh.bin` and `settlements.xml`, and exits 1 with one `FAULT <settlement id>` line for each
place that is not set up as above. It does not judge circles, the number of banners or camp props, because a place works without them.
`python tools/data_gates.py` runs it for a change of the map scene. It reads the live install, which has no version control: after a reinstall of an older
package the gate fails, and the scene must come back from the maintainer's copy (issue #1704 names it).
