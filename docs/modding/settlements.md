# Settlements

## What this file is

`settlements.xml` is the map: every town, castle, village and bandit hideout in TAOM, each with its position on the campaign map, its owner, its culture, its starting wealth, its buildings and the scene files the game loads when you walk in. One `<Settlement>` element is one place, and the live file holds 1,266 of them. <!-- measured: a python count of '<Settlement ' in the live TAOM_Map settlements.xml 2026-10-29 --> The file the engine actually reads lives in the `TAOM_Map` module inside the game install, and TAOM's repo has no settlement file (its two unloaded copies were removed on 2026-11-14).

## Where it lives and how it is registered

| Path | What it is |
|---|---|
| `TAOM_Map/ModuleData/settlements.xml` | **The live file.** 1,453,047 bytes (measured 2026-11-14; it holds the Anduin Vale and Angáladh rows, the Dorwinion and South Rhovanion rows and the 23 Feral Orcs hideouts; see [anduin-vale-angaladh.md](../features/anduin-vale-angaladh.md#merging-this-branch) and [dorwinion-south-rhovanion.md](../features/dorwinion-south-rhovanion.md)). Every edit that reaches a player is made here. |
| `TAOM_Map/ModuleData/settlements.xslt` | 15 lines. An identity transform plus `<xsl:template match="Settlement"/>`, which deletes every vanilla settlement so Calradia does not appear underneath TAOM's map. |
| `TAOM_Map/ModuleData/Languages/<LANG>/loc_settlements.xml` | 12 files, 1,513 `<string>` rows each (2026-10-29). The translated display names and Encyclopedia text. |
| (none in the repo) | TAOM's repo has no settlement file. `Main/_Module/ModuleData/settlements.xml` (863 settlements) and `custom_settlements.xml` (32 early hand-made settlements) were never loaded and were removed on 2026-11-14. The live `TAOM_Map` file is the only one. |

This file lives in the game install, not the repo; a module reinstall reverts hand edits, so land a repo-side validator gate with any fix. <!-- measured: ls -l on the settlements.xml files, wc -l on settlements.xslt, and rg -oF '<string id=' on each of the 12 loc_settlements.xml 2026-09-05 -->

**Registration.** `TAOM_Map/SubModule.xml` line 73 carries `<XmlName id="Settlements" path="settlements"/>`. The engine maps that `id` to the object type through `Campaign.cs:1550`, `objectManager.RegisterType<Settlement>("Settlement", "Settlements", 25u)`, with the three component types sharing one list name: `Village` at `Campaign.cs:1552`, `Hideout` at `:1553`, `Town` at `:1554`. Root element `<Settlements>`, per-entry element `<Settlement>`, engine class `TaleWorlds.CampaignSystem.Settlements.Settlement`.

**Why the old repo copy did nothing, in full.** The build copied `Main/_Module/` into the game install, so `TAOM/ModuleData/settlements.xml` existed there too. It was never loaded, because `Main/_Module/SubModule.xml` registers 143 `<XmlName>` rows and none of them is `Settlements`. A file the engine has no registration for is inert no matter which module it sits in. Deploys never delete, so an install built before 2026-11-14 may still hold `TAOM/ModuleData/settlements.xml` and `custom_settlements.xml`; the game ignores them, and `tools/package_release.py` (`stale_module_files`) names them until they are removed from `<game>/Modules/TAOM/ModuleData/`. <!-- measured: ls -l on TAOM/ModuleData/settlements.xml in the install, rg -c '<XmlName' and rg -n 'Settlements' on Main/_Module/SubModule.xml 2026-11-03 -->

[`tools/Settlement-Breakdown.ps1`](../../tools/Settlement-Breakdown.ps1) reads the live file (it defaults to `$env:BANNERLORD_GAME_DIR\Modules\TAOM_Map\ModuleData\settlements.xml`; `-SettlementsXml` overrides). The older scripts that targeted the repo copy (`Apply-SettlementNames.ps1`, `Generate-Settlements.ps1`, `merge_settlements.py`) were removed on 2026-11-14 ([taom-map-settlement-naming.md](../reference/taom-map-settlement-naming.md)).

**What is in the live file.** 1,266 settlements: 280 fortifications (100 towns and 180 castles), 804 villages, 181 hideouts and 1 `CustomSettlementComponent` (the retirement retreat). Under them sit 3,180 `<Building>` rows, 2,426 `<Location>` rows and 2,712 `<Area>` rows. Every settlement carries a `culture=`, 242 carry `text=`, and exactly the 280 fortifications carry `gate_posX`. No settlement carries `port_posX`. <!-- measured: a python count of each element and attribute name against the live settlements.xml, and a regex pass over the 1,266 <Settlement> open tags 2026-10-29, after Arthedain, Luinkrag, Carn Dûm, Lithur, Cardolan, Rhudaur, the Lindon expansion, Ered Luin, Anduin Vale and Angáladh, Dorwinion and South Rhovanion, and the Feral Orcs hideouts -->

## Attributes

The identity attribute comes from the base class every one of these objects derives from.

<!-- engine-table type="TaleWorlds.ObjectSystem.MBObjectBase" file="Core/TaleWorlds.ObjectSystem/TaleWorlds.ObjectSystem/MBObjectBase.cs" method="Deserialize" -->

| Attribute | Type | Required | Default when absent | What it does | Read at (file:line) |
|---|---|---|---|---|---|
| `id` | string | yes | none, the read is unguarded and a missing `id` throws | The code name of the settlement, or of the `<Town>` / `<Village>` / `<Hideout>` component. Never shown to the player. Everything else that points here writes it as `Settlement.<id>`. | `MBObjectBase.cs:61` |

### `<Settlement>`

<!-- engine-table type="TaleWorlds.CampaignSystem.Settlements.Settlement" file="Campaign/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.Settlements/Settlement.cs" method="Deserialize" inert="" -->

| Attribute | Type | Required | Default when absent | What it does | Read at (file:line) |
|---|---|---|---|---|---|
| `name` | string, localised | yes | none, unguarded read | The name on the map and in menus. Written as `{=KEY}Fallback`; the fallback is the English text, because there is no English `Languages/` folder. | `Settlement.cs:947` |
| `posX` | float | yes | none, unguarded read | Map position, X axis. Must match where the settlement's entity actually sits in the map scene. | `Settlement.cs:948` |
| `posY` | float | yes | none, unguarded read | Map position, Y axis. Together the pair also seeds the gate and port points when those are absent. | `Settlement.cs:948` |
| `gate_posX` | float | no | the gate point falls back to `posX`, `posY` | The spot a party actually stands to enter, and the anchor for sieges and raids. All 280 fortifications set it; nothing else does. | `Settlement.cs:951` |
| `gate_posY` | float | only if `gate_posX` is present | none inside that branch, so `gate_posX` alone throws | Y half of the gate point. Always author the pair. | `Settlement.cs:953` |
| `port_posX` | float | no | the port point is seeded from `posX`, `posY` but `HasPort` stays false | Naval only. Supplying it is what makes a settlement reachable by ship. No TAOM settlement uses it. | `Settlement.cs:956` |
| `port_posY` | float | only if `port_posX` is present | none inside that branch | Y half of the dock point. Author as a pair. | `Settlement.cs:958` |
| `culture` | ref, `Culture.<id>` | no in the parser, yes in practice | `Settlement.Culture` stays null and militia spawning throws | Which culture the place belongs to: scene dressing, townsfolk, vanilla militia troop types. The dotted prefix is mandatory; a bare `gondor` throws `MBInvalidReferenceException`. | `Settlement.cs:961` |
| `text` | string, localised | no | empty | The Encyclopedia flavour paragraph. No gameplay effect. 242 settlements carry one. | `Settlement.cs:962` |
| `ferry_target` | ref, `Settlement.<id>` | no | null, no ferry | New in v1.5.x: an optional naval ferry link. SandBox's settlement panel binds `HasFerry` from it and NavalDLC's ferry-travel screens resolve position, culture and encounter distance through it. TAOM declares `IncompatibleModules NavalDLC` (`Main/_Module/SubModule.xml`), so the travel mechanic never runs; the panel bind evaluates harmlessly. No TAOM settlement sets it. | `Settlement.cs:976` |
| `owner` | ref, `Faction.<clanId>` | no | no starting owner | The clan that holds this fief when a **new campaign** begins. Applied only when the settlement has a `<Town>` component, and skipped entirely on a save load. All 280 rows sit on fortifications; a village never has one. | `Settlement.cs:1038` |

### `<Town>` (towns and castles both)

<!-- engine-table type="TaleWorlds.CampaignSystem.Settlements.Town" file="Campaign/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.Settlements/Town.cs" method="Deserialize" inert="" -->

| Attribute | Type | Required | Default when absent | What it does | Read at (file:line) |
|---|---|---|---|---|---|
| `is_castle` | bool | no | `false`, meaning a town | The one switch between town and castle. A castle has no market, tavern, arena or workshops and uses the castle building ids. | `Town.cs:684` |
| `background_crop_position` | float | yes | none, unguarded `float.Parse` | Vertical framing offset for the settlement's painted panel. Every shipped value is `0.0`. | `Town.cs:685` |
| `background_mesh` | string | yes | none, unguarded read | The large Encyclopedia picture. The UI also appends `_t` to this name for the small thumbnail, so you must ship both `X` and `X_t`. | `Town.cs:686` |
| `wait_mesh` | string | yes | none, unguarded read | The backdrop behind the text menu while the player waits here. | `Town.cs:687` |
| `prosperity` | float | yes on a new campaign, ignored on a save | none, unguarded `float.Parse` | Starting wealth. Sets the fief's value to the AI, and picks the crowd band that decides how many people spawn in the town scene. | `Town.cs:690` |

### `<Village>`

<!-- engine-table type="TaleWorlds.CampaignSystem.Settlements.Village" file="Campaign/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.Settlements/Village.cs" method="Deserialize" inert="castle_background_mesh" -->

| Attribute | Type | Required | Default when absent | What it does | Read at (file:line) |
|---|---|---|---|---|---|
| `background_crop_position` | float | yes | none, unguarded `float.Parse` | Same framing offset. Every shipped value is `0.0`. | `Village.cs:285` |
| `background_mesh` | string | yes | none, unguarded read | The village painting, plus `X_t` for the thumbnails in the town-management and kingdom screens. | `Village.cs:286` |
| `castle_background_mesh` | string | yes to be **present**, but read but has no effect | none, unguarded read, so omitting it throws | Parsed into `SettlementComponent.CastleBackgroundMeshName` and then read by nothing in the v1.4.8 decompile. Write the attribute, do not expect the value to do anything. | `Village.cs:287` |
| `wait_mesh` | string | yes | none, unguarded read | Backdrop behind the village menu. | `Village.cs:288` |
| `hearth` | int | yes on a new campaign, ignored on a save | none, unguarded `int.Parse` | The village's wealth number. Sets its value to the AI and picks the villager crowd band. | `Village.cs:291` |
| `village_type` | ref, `VillageType.<id>` | no in the parser, yes in practice | null, and the daily production tick then throws | What the village produces, which also picks its scene prop and animation set: `cattle_farm`, `iron_mine`, `clay_mine`, `lumberjack` and the rest. | `Village.cs:293` |
| `bound` | ref, `Settlement.<id>` | yes on a new campaign, ignored on a save | none, the next line dereferences it | The castle or town this village belongs to. This is what gives the village an owner and puts it in that fief's village list. | `Village.cs:300` |

### `<Hideout>`

<!-- engine-table type="TaleWorlds.CampaignSystem.Settlements.Hideout" file="Campaign/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.Settlements/Hideout.cs" method="Deserialize" inert="" -->

| Attribute | Type | Required | Default when absent | What it does | Read at (file:line) |
|---|---|---|---|---|---|
| `background_crop_position` | float | yes | none, unguarded `float.Parse` | Framing offset for the hideout picture. | `Hideout.cs:164` |
| `background_mesh` | string | yes | none, unguarded read | Hideout picture, plus `X_t`. | `Hideout.cs:165` |
| `wait_mesh` | string | yes | none, unguarded read | Backdrop for the hideout menu. | `Hideout.cs:166` |

A hideout starts invisible and becomes visible only when the player scouts it, and its faction is taken at runtime from whichever bandit party is inside, so `owner=` on the parent `<Settlement>` does nothing for one.

### The four scene slots, which no attribute table can name

The scene-file attributes are read through a name the engine builds in a loop, `"scene_name" + ("_" + i)` for `i` in 0 to 3, so they are documented here rather than in a table the attribute checker can read.

<!-- engine-ref type="TaleWorlds.CampaignSystem.Settlements.Settlement" file="Campaign/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.Settlements/Settlement.cs" lines="1003-1009" -->

| Attribute on `<Location>` | What it does |
|---|---|
| `scene_name` | Slot 0. The scene used at fortification level 0, and the fallback every other slot falls back to when it is empty (`Location.cs:277-285`). |
| `scene_name_1` | Slot 1. Fortification level 1. Villages always ask for this slot (`VillageEncounter.cs:19`). |
| `scene_name_2` | Slot 2. Fortification level 2. |
| `scene_name_3` | Slot 3. Fortification level 3, the fully walled version. |

**The trap.** The loop runs all four slots unconditionally and writes an empty string into every slot whose attribute is missing (`Settlement.cs:1003-1009`). Writing a `<Location>` element therefore blanks all four scene names the template supplied and refills only the ones you list. In the live file, 280 `<Location>` rows set slots 1 to 3 and leave slot 0 empty, and 100 set no scene name at all. Those work because fortification levels floor at 1 and because those rooms are never asked for at level 0, not because the template's names survived. <!-- measured: python regex pass over the 2,426 <Location> nodes in the live settlements.xml, counting slot presence 2026-11-03 -->

### Attributes the engine never reads

Present in shipped data, read by nothing in the v1.4.8 managed code. They are safe to copy and safe to drop.

<!-- engine-ref type="TaleWorlds.CampaignSystem.Settlements.Settlement" file="Campaign/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.Settlements/Settlement.cs" lines="944-1045" -->

| Attribute | Where it appears | Occurrences in the live file |
|---|---|---|
| `gate_rotation` | `<Settlement>`, `<Town>`, `<Village>`, `<Hideout>` | 592 |
| `map_icon` | `<Hideout>` and the `CustomSettlementComponent` | 182 |
| `type="Hideout"` | `<Settlement>` | 181. What makes a settlement a hideout is the `<Hideout>` component, not this. |
| `type` | `<Area>` | 2,712, in six values: `Pasture`, `Thicket` and `Bog` 804 each, `Backstreet`, `Clearing` and `Waterfront` 100 each. What identifies an area is its position in the list, not this attribute. |
| `trade_bound` | nowhere | 0. There is no such attribute in the engine. A village bound to a town trades with that town; a village bound to a castle has its market chosen at runtime. |

<!-- measured: rg -oF for each attribute name against the live settlements.xml, and rg -o '<Area type="[A-Za-z]+"' piped through sort and uniq -c 2026-09-05 -->

## Child elements

### Under `<Settlement>`

<!-- engine-table type="TaleWorlds.CampaignSystem.Settlements.Settlement" file="Campaign/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.Settlements/Settlement.cs" method="Deserialize" inert="" -->

| Element or attribute | Type | Required | Default when absent | What it does | Read at (file:line) |
|---|---|---|---|---|---|
| `<Components>` | container | yes in practice | the session-start call has no null check and throws | Holds exactly one component: `<Town>`, `<Village>`, `<Hideout>` or `<CustomSettlementComponent>`. The element name is what routes it. Two components do not merge; the last one wins. | `Settlement.cs:965` |
| `<CustomSettlementComponent>` | element | no | not used | The escape hatch for a component with no element name of its own. One instance ships, the retirement retreat. | `Settlement.cs:970` |
| `component_name` | string | yes on that element | an unknown or missing name makes the component null, and the next line throws | Names the registered component type, in practice `RetirementSettlementComponent`. A mod's own type must be registered before the settlement XML loads; `RegisterSubModuleTypes` is the hook yotthani's TAOM_POI uses (the call chain is TAOM-verified on v1.5.7, the order against the XML load is not) ([object-system-mbobjectmanager.md](../reference/engine/object-system-mbobjectmanager.md)). | `Settlement.cs:972` |
| `<Locations>` | container | no, but any settlement the player can enter needs it | the settlement has no interiors | Does not define rooms. It points at a reusable template and then overrides scene files for rooms that template already has. | `Settlement.cs:982` |
| `complex_template` | ref, `LocationComplexTemplate.<id>` | yes on that element | null, and building the location complex then throws | One of `town_complex` (9 rooms), `castle_complex` (3), `village_complex` (1), `hideout_complex` (1), `retreat_complex` (1), `ambush_complex` (1). | `Settlement.cs:984` |
| `<Location>` | element | no | the template's own scene names stand | One room being re-skinned. Only children literally named `Location` are read. | `Settlement.cs:995` |
| `id` | string | yes on that element | unguarded read | Which room: `center`, `lordshall`, `prison`, `tavern`, `arena`, `alley`, `house_1` to `house_3`, `village_center`, `hideout_center`. An id the template does not define crashes the load. | `Settlement.cs:997` |
| `max_prosperity` | int | no | the template's own cap stands | The most NPC agents allowed in that room at once. Lower it when a room is visually overcrowded. | `Settlement.cs:998` |
| `<CommonAreas>` | container | no | the settlement has no gang alleys or outdoor areas | On a new campaign each child appends an alley tagged `alley_1`, `alley_2`, `alley_3` in document order. On a save load it re-initialises the existing entries in place instead. | `Settlement.cs:1013` |
| `<Area>` | element | no | not used | One area. Its list position becomes its tag, which is what the scene artist places in the town scene. Towns and villages ship three each; castles ship none. | `Settlement.cs:1020` |
| `name` | string, localised | yes on that element | unguarded read | The player-facing label of the alley or outdoor area. | `Settlement.cs:1022` |

### Under `<Town>`

<!-- engine-table type="TaleWorlds.CampaignSystem.Settlements.Town" file="Campaign/TaleWorlds.CampaignSystem/TaleWorlds.CampaignSystem.Settlements/Town.cs" method="Deserialize" inert="" -->

| Element or attribute | Type | Required | Default when absent | What it does | Read at (file:line) |
|---|---|---|---|---|---|
| `<Buildings>` | container | no | the fief starts with no buildings | **Replaces, never appends**: the list is cleared before the loop. Read only on a new campaign. The container name must be exactly `Buildings`. | `Town.cs:701` |
| `<Building>` | element | no | not used | One building that exists at campaign start. The child name must be exactly `Building`. | `Town.cs:707` |
| `id` | string, **bare id, no prefix** | yes | unguarded read, and an id no `BuildingType` matches throws on the next line | Which building, for example `building_settlement_fortifications` or `building_castle_granary`. Unlike almost everything else in this file it takes a bare id with no `BuildingType.` prefix. | `Town.cs:709` |
| `level` | int | no | that building type's own start level | How far it is already built, 0 to 3. On the fortifications building this number also picks which walled scene loads, because `Town.GetWallLevel()` reads it and hands it to `Location.GetSceneName(n)` (`Town.cs:657-673`). | `Town.cs:710` |

## Worked example

Four entries copied out of the live file, one of each shape. A castle first, because it is the smallest complete fief.

<!-- example file="TAOM_Map/ModuleData/settlements.xml" id="castle_EN3" -->

```xml
<Settlement id="castle_EN3" name="{=Settlements.Settlement.name.castle_EN3}Tûr Morva" owner="Faction.clan_empire_north_6" posX="543.07" posY="804.873" culture="Culture.empire" gate_posX="545.1684" gate_posY="807.2845">
    <Components>
      <Town id="castle_comp_EN3" is_castle="true" background_crop_position="0.0" background_mesh="menu_empire_1" wait_mesh="wait_empire_town" gate_rotation="0.908" prosperity="890">
        <Buildings>
          <Building id="building_castle_fortifications" level="2" />
          <Building id="building_castle_barracks" level="1" />
          <Building id="building_castle_training_fields" level="1" />
          <Building id="building_castle_guard_house" level="0" />
          <Building id="building_castle_siege_workshop" level="1" />
          <Building id="building_castle_castallans_office" level="1" />
          <Building id="building_castle_granary" level="1" />
          <Building id="building_castle_craftmans_quarters" level="0" />
          <Building id="building_castle_farmlands" level="1" />
          <Building id="building_castle_mason" level="0" />
          <Building id="building_castle_roads_and_paths" level="1" />
        </Buildings>
      </Town>
    </Components>
    <Locations complex_template="LocationComplexTemplate.castle_complex">
      <Location id="center" scene_name="empire_castle_004" scene_name_1="empire_castle_004" scene_name_2="empire_castle_004" scene_name_3="empire_castle_004" />
      <Location id="lordshall" scene_name_1="empire_castle_keep_a_l1_interior" scene_name_2="empire_castle_keep_a_l2_interior" scene_name_3="empire_castle_keep_a_l3_interior" />
      <Location id="prison" scene_name="empire_dungeon_stealth" />
    </Locations>
  </Settlement>
```

1. **`owner="Faction.clan_empire_north_6"`.** The clan that holds it on day one of a new campaign. Change this and nothing changes in a save already in progress.
2. **`prosperity="890"`.** Castle wealth. The live castles run 420 to 1,100 with a median of 810, so 890 is an ordinary one.
3. **`<Building id="building_castle_fortifications" level="2" />`.** Two things at once: the AI's wall strength, and the scene slot the game loads. Level 2 makes the game ask for `scene_name_2`.

A town differs in `is_castle="false"`, in the town building ids, and in having rooms a castle does not.

<!-- example file="TAOM_Map/ModuleData/settlements.xml" id="town_comp_EW1" -->

```xml
<Town id="town_comp_EW1" is_castle="false" background_crop_position="0.0" background_mesh="menu_empire_3" wait_mesh="wait_empire_town" gate_rotation="0.808" prosperity="5100">
        <Buildings>
          <Building id="building_settlement_fortifications" level="3" />
          <Building id="building_settlement_barracks" level="3" />
          <Building id="building_settlement_training_fields" level="3" />
          <Building id="building_settlement_guard_house" level="2" />
          <Building id="building_settlement_siege_workshop" level="3" />
          <Building id="building_settlement_tax_office" level="2" />
          <Building id="building_settlement_marketplace" level="2" />
          <Building id="building_settlement_warehouse" level="3" />
          <Building id="building_settlement_mason" level="3" />
          <Building id="building_settlement_waterworks" level="3" />
          <Building id="building_settlement_courthouse" level="3" />
          <Building id="building_settlement_roads_and_paths" level="2" />
        </Buildings>
      </Town>
```

That is the `<Town>` component of `town_EW1`, Minas Tirith, whose full entry also carries nine `<Location>` rows and three `<Area>` rows. Its 5,100 prosperity puts it in the top crowd band, which is what fills the streets with people.

A village has no `owner` of its own. It has `bound`.

<!-- example file="TAOM_Map/ModuleData/settlements.xml" id="castle_village_EN3_1" -->

```xml
<Settlement id="castle_village_EN3_1" name="{=Settlements.Settlement.name.castle_village_EN3_1}Brynbuarth" posX="545.806" posY="793.34" culture="Culture.empire" text="{=Settlements.Settlement.text.castle_village_EN3_1}Brynbuarth sits on a hill below Tûr Morva. The Dunlendings dig red clay from the stream banks and fire it into pots and roof tiles.">
    <Components>
      <Village id="castle_village_comp_EN3_1" village_type="VillageType.clay_mine" hearth="610" bound="Settlement.castle_EN3" background_crop_position="0.0" background_mesh="gui_bg_village_empire" wait_mesh="wait_empire_village" castle_background_mesh="gui_bg_castle_empire" />
    </Components>
    <Locations complex_template="LocationComplexTemplate.village_complex">
      <Location id="village_center" scene_name="empire_village_j" />
    </Locations>
    <CommonAreas>
      <Area type="Pasture" name="{=fOUsLdZR}Pasture" />
      <Area type="Thicket" name="{=66Mzk0NZ}Thicket" />
      <Area type="Bog" name="{=iXA5SttU}Bog" />
    </CommonAreas>
  </Settlement>
```

1. **`bound="Settlement.castle_EN3"`.** Ownership, raid target and fief membership all come from this one reference. Point it at the castle above and the village follows that castle through every conquest for the rest of the campaign.
2. **`village_type="VillageType.clay_mine"`.** Production and scene dressing together.
3. **`hearth="610"`.** Above the 600 threshold, so this village sits in the busiest villager band.

A hideout is the smallest shape in the file.

<!-- example file="TAOM_Map/ModuleData/settlements.xml" id="hideout_forest_1" -->

```xml
<Settlement id="hideout_forest_1" name="{=Settlements.Settlement.name.hideout_forest_1}Dunlending Raider's Camp" type="Hideout" posX="773.894" posY="888.486" culture="Culture.dunland_raiders">
    <Components>
      <Hideout id="hideout_forest_1" map_icon="bandit_hideout_b" background_crop_position="0.0" background_mesh="empire_twn_scene_bg" wait_mesh="wait_hideout_forest" gate_rotation="6.283" />
    </Components>
    <Locations complex_template="LocationComplexTemplate.hideout_complex">
      <Location id="hideout_center" scene_name="bandit_forest_sv" />
    </Locations>
  </Settlement>
```

1. **`culture="Culture.dunland_raiders"`.** One of the 11 cultures carrying `is_bandit="true"` in `Main/_Module/ModuleData/taom_spcultures.xml`. Nine of them appear on hideouts in the live file; `mirkwood_spiders` and `wild_trolls` own no hideout row.
2. **`scene_name="bandit_forest_sv"`.** A folder that has to exist under some module's `SceneObj/`. This one is vanilla's, in `SandBox/SceneObj/bandit_forest_sv`.

### The stylesheet that clears Calradia

<!-- excerpt file="TAOM_Map/ModuleData/settlements.xslt" -->

```xml
<?xml version="1.0" encoding="utf-8"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
	<!-- Identity transformation - copies everything by default -->
	<xsl:output omit-xml-declaration="yes"/>

	<xsl:template match="@*|node()">
		<xsl:copy>
			<xsl:apply-templates select="@*|node()"/>
		</xsl:copy>
	</xsl:template>

	<!-- Remove all vanilla Settlement elements -->
	<xsl:template match="Settlement"/>

</xsl:stylesheet>
```

The identity template copies everything, and the one-line template below it matches every `Settlement` element and emits nothing. That is how vanilla's towns stay off TAOM's map. It is also the pattern for deleting anything from an upstream file you do not own: match it, emit nothing, keep the identity template above it intact ([`.claude/rules/xslt.md`](../../.claude/rules/xslt.md)).

### One localisation row

<!-- excerpt file="TAOM_Map/ModuleData/Languages/DE/loc_settlements.xml" -->

```xml
<string id="Settlements.Settlement.name.town_EW1" text="Minas Tirith" />
```

The `id` is the key from the `{=KEY}` in `name=`, without the braces. There is no English `Languages/` folder, so the fallback text inside the master file is the English name; the 12 loc files are the other 12 languages.

## Recipes: Add / Modify / Delete

### Add

Adding a settlement is the one operation in this file with a prerequisite outside the file: the map scene must already contain an entity with the same id.

1. **Find or place the scene entity.** Open `TAOM_Map/SceneObj/Main_map/scene.xscene` and search for the id. A settlement entity looks like `<game_entity name="castle_GBC1" old_prefab_name="map_icon_castle_empire" mobility="1">` with a `<tag name="castle"/>` and a `<transform position="250.684, 1200.344, 79.999" .../>`. The naming convention per region is in [`docs/scene-entities.md`](../scene-entities.md); regenerated from the live scene on 2026-10-28 (`pwsh tools/Generate-SceneEntitiesDoc.ps1 -SceneFile <live scene.xscene>`): 95 towns, 172 castles, 323 villages, 435 castle-villages. That is every settlement row, plus those 41 (the 38 Cardolan and Rhudaur entities got theirs on 2026-10-23, #978, the 23 Lindon entities on 2026-10-27, #1039, the 31 Ered Luin entities on 2026-10-27, and the 41 Anduin Vale and Angáladh entities on 2026-10-28, #1053, which have no live row until the merge sitting) and two village entities that never got one (`castle_village_MM2_4` and `village_GT1_4`, placed icons with no `<Settlement>` row, inert rather than a crash). Regenerate it after any scene edit; hand edits are overwritten.
2. **Take `posX` and `posY` from that transform**, first two numbers, dropping the third. This is not a convention, it is how the shipped tool did it: `tools/add_bluecraig_castles.py` lists `castle_GBC1` at `250.684, 1200.344`, which is the scene transform above, character for character. Adding settlement data for an id with no scene entity crashes the map load in `SettlementVisual.OnStartup` ([`tools/add_bluecraig_castles.py`](../../tools/add_bluecraig_castles.py) lines 5 to 9).
3. **Copy a whole sibling entry** of the shape you want from the live file. For a village, [`tools/add_map_villages.py`](../../tools/add_map_villages.py) does steps 2 to 6 from one table row (dry run by default, `--apply` writes, `--check` proves the row, the 12 loc rows and the scene entity all exist and agree on position); it is how the nine Isengard villages landed on 2026-09-11. Copy the `<Locations>` block from that sibling too, unchanged, unless you have a scene of your own. **Paste the new row at the END of the file, never beside its sibling**, and put a town ahead of its castles and villages; the reason is under "Takes effect" below. Both map tools do this (`tools/add_map_fortifications.py` for towns and castles, with gates computed from the scene). Each tool's `--check` covers only the ids in its own table, so after a scene edit also prove the whole file against the scene: every row has an entity, every entity tagged `town`, `castle` or `village` has a row, positions agree, and no two entities share a name. Two entities with one name bind the row to the first one in the scene, and `--check` notices only when their positions differ (2026-10-17: two `castle_village_G6_2`; 2026-10-23: two `village_CA1_1` at one spot).
4. **Change the ids** (`<Settlement id>`, the component `id`), the name key, `posX`, `posY`, `culture`, and for a fortification `owner`, `prosperity` and the `<Building>` levels. For a village change `bound`, `village_type` and `hearth`.
5. **Set `gate_posX` and `gate_posY`** on a fortification from the scene, never by hand (see the entrance gotcha below). The gate is the world position of the entity's child tagged `main_map_city_gate`: that is the only tag `SettlementPositionScript.LoadSettlementData` reads, and the editor writes it back to `gate_posX`/`gate_posY` on every scene save. `tools/add_map_fortifications.py` computes it the same way and refuses to write unless it reproduces every recorded gate. Castles carry the tag too, on a child named `gate_position`; the `main_map_castle_gate` tag on a castle's `emp_siege` or `ase_siege` child marks the siege camp, not the gate. A fortification with no `main_map_city_gate` child keeps whatever gate its row holds and the editor never refreshes it (`castle_A8` until 2026-10-17, when Mike added the child).
6. **Add a row per language.** 12 rows, one in each `TAOM_Map/ModuleData/Languages/<LANG>/loc_settlements.xml`, using the key from step 4. Write the English name in every language; the translation backlog (#763) later translates it, or transliterates it in JP, KO, CN and RU.
7. **Audit the entrances, then rebuild the settlement distance cache.** First, in a new campaign with cheat mode on, run `taom.audit_settlement_entrances` ([dev-console.md](../features/dev-console.md)). An entrance land parties cannot reach wedges the AI with no log line (the entrance gotcha below). The audit checks the island, the terrain and a path from the main map; no tool under `tools/` reads the navmesh, so this is the only check. To run it unattended: `python tools/run_scenario.py --days 1 --command taom.audit_settlement_entrances`, then read `commands.txt` in the run folder. For each new id it lists, fix the position in the map editor: move a village's entity, or a town's or castle's `main_map_city_gate` child, onto the printed coordinate and save the scene, which writes `posX`/`posY` and `gate_posX`/`gate_posY`. Never paste the coordinate into `settlements.xml` alone: both map tools' `--check` compare the file with the scene and fail, `tools/add_map_fortifications.py` refuses its next `--apply` once a recorded gate is more than `GATE_TOLERANCE` off the scene, and the next editor save reverts it. Re-run `python tools/add_map_fortifications.py --check`, `python tools/add_map_villages.py --check` and `python tools/check_settlement_entrances.py --check`, and only then rebuild: in game, Options, Mod Options, TAOM, Map Tools, Rebuild Now, then reload ([editor-cache-rebuild.md](../features/editor-cache-rebuild.md)). The cache is `TAOM_Map/ModuleData/DistanceCaches/settlements_distance_cache_Default.bin`, 16,674,733 bytes, and it is keyed by settlement id.

Check: `python tools/validate_moduledata.py` then `python tools/audit_scene_names.py`
Takes effect: new campaign only. A save made before the settlement existed still loads this file (`SandBoxManager.InitializeSandboxXMLs` skips Heroes, Kingdoms and Factions on a saved game, not Settlements). For a new town or village, `Settlement.Deserialize` runs `Alleys[num].Initialize` against the new object's still-empty `Alleys` list on a `SavedCampaign` load and throws (`Settlement.cs:1030-1051`, v1.5.5); `MBObjectManager.LoadXML` wraps the whole file in an empty `catch` (`MBObjectManager.cs:786-797`), so the load does not fail, it stops. No row AFTER the new one is then marked ready (only `AfterInitialized`, run after `Deserialize`, sets `IsReady`, which is not saved), and the load unregisters every non-ready object (`Campaign.cs:1457`): those existing settlements drop out of `Settlement.All` in that save while its parties and heroes still point at them. Rows at the END of the file are dropped cleanly instead: `IsReady` is set only after `Deserialize` returns, and the load unregisters non-ready objects (`Campaign.cs:1457`). A castle has no `<CommonAreas>`, so it does not throw and loads ownerless; that is why a town heads the appended rows. `python tools/add_map_fortifications.py --check` enforces the order for its batch. Read in the v1.5.5 decompile, not yet reproduced on a live save. **That protection ends when step 7 rebuilds the distance cache.** The rebuilt cache names the new ids; on a save that dropped them, `NavigationCache.Deserialize` gets null from `Settlement.Find` and throws, `SettlementPositionScript.OnInit` catches it and registers no cache, and the load then throws at the first settlement distance (`Campaign.CalculateCachedValues`). So once the cache is rebuilt, a save made before the batch stops loading: treat every settlement batch as new campaign only (v1.5.6 decompile, not reproduced; #1041).
Code: No code changes needed

### Add a hideout

Shorter, because a hideout has no owner, no buildings and one room.

1. Copy an existing `<Settlement ... type="Hideout">` block in `TAOM_Map/ModuleData/settlements.xml`.
2. Change `id`, the component `id`, `posX`, `posY`, and set `culture=` to one of the 11 cultures with `is_bandit="true"`.
3. Give it a unique `name="{=Settlements.Settlement.name.<id>}Camp Name"` and add the 12 loc rows. The shipped hideouts register their keys this way, not in `taom_module_strings.xml`; step 5 of the "add a new hideout" list in [bandit-management.md](../features/bandit-management.md) does not match what the live file actually does.
4. Point `<Location id="hideout_center" scene_name="X">` at a folder that exists under some module's `SceneObj/`. Raiding a hideout whose scene is missing crashes.
5. If the culture is new, it also needs a `bandit_boss` troop with `occupation="Bandit"`, or the guard dialogue hijacks the boss conversation and the bandits never turn hostile ([bandit-management.md](../features/bandit-management.md)).
6. Rebuild the distance cache as above.

Check: `python tools/audit_scene_names.py`
Takes effect: new campaign only
Code: No code changes needed

### Modify

**1. Change who owns a fief.** Edit `owner="Faction.<clanId>"` on the fortification's `<Settlement>` tag in the live file. Never touch villages; they follow their `bound` fortification. For a planned redistribution use [`tools/Assign-SettlementOwners.py`](../../tools/Assign-SettlementOwners.py) (dry-run by default, `--apply` writes with a `.bak`) or [`tools/apply_starting_fief_spread.py`](../../tools/apply_starting_fief_spread.py), whose default run is a drift check that exits 1, which is how you notice a module reinstall reverted it. For a one-off decision, pin the fief's owner and culture in [`tools/settlement_assignments.json`](../../tools/settlement_assignments.json) and write it with [`tools/apply_settlement_assignments.py`](../../tools/apply_settlement_assignments.py) `--apply`, which also sets the culture of its bound villages; `SETTLEMENT_ASSIGNMENT_DRIFT` then catches a revert.

Check: `python tools/apply_starting_fief_spread.py`
Takes effect: new campaign only
Code: No code changes needed

**2. Change a settlement's culture.** Edit `culture="Culture.<id>"`. Unlike ownership this one reaches campaigns already in progress, because `Settlement.Culture` is not an engine-saved field and is re-read from XML on every load ([culture-conversion.md](../features/culture-conversion.md)). That is why the 2026-08-04 Khand retag of 26 K-series settlements landed on existing saves. Check the culture actually has troops behind it: a retag wakes bindings that were dormant while nothing carried the culture ([lord-spawn-guard.md](../features/lord-spawn-guard.md)).

Check: `python tools/validate_moduledata.py --code LANDLESS_CULTURE`
Takes effect: next save load
Code: No code changes needed

**3. Rename a settlement.** Change the fallback text after `{=KEY}` in `name=` and the matching `text=` row in all 12 `loc_settlements.xml`. **Never change the `id`.** [`tools/Apply-MapVillageNames.py`](../../tools/Apply-MapVillageNames.py) does all 13 files in one pass, preserves the file's UTF-8 and CRLF bytes, writes only the ids whose English changed, and removes them from `tools/translation_cache/<lang>.json` so the next translator run cannot write the old wording back (#1042); for one or two renames a targeted write of those ids is simpler ([taom-map-settlement-naming.md](../reference/taom-map-settlement-naming.md) TL;DR). The idiom table per region prefix is in [taom-map-settlement-naming.md](../reference/taom-map-settlement-naming.md).

Check: `python tools/check_external_loc_coverage.py`
Takes effect: next save load for English; the 12 translated languages at the next game start or after a language switch
Code: No code changes needed

**4. Retune prosperity or hearth.** `prosperity` on `<Town>`, `hearth` on `<Village>`. Read the current spread first with [`tools/analyze_settlement_prosperity.py`](../../tools/analyze_settlement_prosperity.py) `--stdout`, then write with [`tools/rebalance_settlement_prosperity.py`](../../tools/rebalance_settlement_prosperity.py) (`--apply` writes, default is a dry run). The thresholds worth knowing: a town crosses into the busiest crowd band at 5,000 and the middle one at 2,000 (`Town.cs:738-749`); a village at 600 and 200 (`Village.cs:320-331`). Eight cultures are held to a committed floor of 4,800 town, 950 castle, 500 hearth by `tools/settlement_economy_floor.json`.

Check: `python tools/validate_moduledata.py --code SETTLEMENT_ECONOMY_FLOOR`
Takes effect: new campaign only
Code: No code changes needed

**5. Retune buildings.** Do not hand-edit 3,180 `<Building level>` values. Edit the fief's entry in `DECISIONS` in [`tools/author_settlement_buildings.py`](../../tools/author_settlement_buildings.py), regenerate, then apply per culture with [`tools/apply_settlement_buildings.py`](../../tools/apply_settlement_buildings.py) (`--culture <c>` dry run, then `--apply`). Levels are 0 to 3 and fortifications floor at 1, below which the engine asserts ([settlement-building-levels.md](../features/settlement-building-levels.md)). Raising fortifications changes which scene loads, so confirm the matching `scene_name_<n>` is set.

Check: `python tools/dump_settlement_buildings.py --culture <culture>`
Takes effect: new campaign only
Code: No code changes needed

**6. Repoint a scene.** Change `scene_name` on the `<Location>` row. The folder has to exist under some module's `SceneObj/`, case-insensitively. [`tools/remap_stale_scene_names.py`](../../tools/remap_stale_scene_names.py) does verified bulk repoints (`--dry-run` first) and every replacement is confirmed on disk before it writes.

Check: `python tools/audit_scene_names.py`
Takes effect: next save load
Code: No code changes needed

**7. Follow a scene-side rename or removal.** The one time an id changes is when the map author has already renamed or deleted the entity in the editor: the data row is then the orphan, and a campaign load NREs in `SettlementVisual.OnStartup`. [`tools/rename_map_settlements.py`](../../tools/rename_map_settlements.py) makes the data follow the scene from one table: `RENAMES` rewrites a village's id, name/text keys, component id, `bound` and position (from the new entity) in place, `REMOVALS` drops a settlement's block and its loc rows, and both refuse on a fortification that still has bound villages or on an old id still named anywhere under `Main/` or `Client/` that the tool does not rewrite (today only `recruitment_pools/gondor.json`). First use: #597, `castle_village_EW7_2/3` became `village_EW10_2/1` under Serelond and `hideout_desert_34` was retired. Run it before `add_map_villages.py` when one batch does both, and never while the editor is mid-save, because `SettlementPositionScript.OnSceneSave` rewrites the same file (it re-reads the file from disk first, so an edit made between saves survives).

Check: `python tools/rename_map_settlements.py --check`
Takes effect: new campaign only
Code: No code changes needed

### Delete

**Do not delete a settlement. Retag it or move it.** Nothing in the engine or in TAOM is built to lose one:

1. **Save files reference settlements by id.** Ownership, garrisons, prisoners, quests and party targets all resolve through it ([taom-map-settlement-naming.md](../reference/taom-map-settlement-naming.md)).
2. **81 settlement ids are hard-coded in C#**, in the per-settlement volunteer pools under `Main/Features/TroopProgression/`. A deleted or renamed id silently drops that settlement's recruitment pool.
3. **Villages die with their parent.** Every `bound="Settlement.<id>"` pointing at a deleted fortification dereferences null on a new campaign.
4. **The last settlement of a culture makes that culture landless**, which is the crash the `LANDLESS_CULTURE` gate exists to stop: vanilla's lord-spawn code calls `Settlement.All.First(culture)` unguarded on the daily clan tick ([lord-spawn-guard.md](../features/lord-spawn-guard.md)).
5. **The scene entity stays behind.** Removing the data leaves the map icon's entity in `scene.xscene` with nothing bound to it.

What to do instead: retag the culture, reassign the owner, or move `posX` and `posY`. If a settlement genuinely must go, the supported shape is the one TAOM uses against vanilla's file, an XSLT template that matches the element and emits nothing, applied to a file you do not own. For TAOM's own file the shape is recipe 7 above: once the map author has deleted the entity, `tools/rename_map_settlements.py` `REMOVALS` takes the block and its 12 loc rows, refuses a fortification that still has bound villages, and sweeps `Main/` and `Client/` for the id first. `hideout_desert_34` went that way under #597 (one of 34 Haradrim camps, no clan home, no code reference); a fortification has never been removed, so treat that as unexplored ground and start a new campaign.

Check: `python tools/validate_moduledata.py`
Takes effect: new campaign only
Code: Code changes required in `Main/Features/TroopProgression/` if the id has a volunteer pool

## Gotchas: what fails silently and what crashes

- **A stale copy in an old install is a decoy.** TAOM's repo has no settlement file since 2026-11-14, but an install built earlier may still hold `TAOM/ModuleData/settlements.xml`, which is not registered. Editing it looks exactly like working and does nothing (`orientation.md` trap index, [taom-map-settlement-naming.md](../reference/taom-map-settlement-naming.md)).
- **A wrong entrance coordinate wedges the AI with no crash and no log line.** An entrance can sit on a navmesh island the rest of the map cannot path to, on a face of terrain land parties may not use, or on the main island but cut off by such terrain (#1434: 14 in TAOM_Map 2.0.34). `PathFaceRecord.IsValid()` returns true for all of these, so an off-mesh check finds nothing. Never hand-pick a replacement, run `taom.audit_settlement_entrances` in a loaded campaign and take the coordinate the engine computes ([dev-console.md](../features/dev-console.md) and `Main/Features/DevConsole/Cheats/SettlementEntranceCheats.cs`).
- **A `<Location>` element blanks the template's scene names.** Every slot you do not write becomes an empty string, not the inherited value (`Settlement.cs:1003-1009`).
- **A missing scene folder crashes on entry, far from the XML.** It reads as "battles near this place crash", not as bad data ([scene-reference-audit.md](../reference/scene-reference-audit.md)).
- **Adding a `<CommonAreas>` entry to a settlement an existing save already knows reads past the end of the saved alley list.** On a save load the loop re-initialises `Alleys[num]` in place instead of adding (`Settlement.cs:1024-1031`).
- **A reference typo does not error, it creates a ghost.** The object manager auto-creates a placeholder for an unknown `Settlement.`, `Culture.` or `VillageType.` reference and fills it in later if the real node turns up (`MBObjectManager.cs:713-731`). You find out as a crash or an ownerless fief much later.
- **A reference missing its dotted prefix throws.** `culture="gondor"` raises `MBInvalidReferenceException`; `culture="Culture.gondor"` works. The two exceptions that take a bare id are `<Building id>` and workshop `<Input>` (`MBObjectManager.cs:1503-1508`, `Town.cs:709-711`, `WorkshopType.cs:139`).
- **A `<Building id>` naming a building type that does not exist crashes the load**, because the next line reads `StartLevel` off the null lookup (`Town.cs:709-712`).
- **Nine name keys in the live file are written `{==Settlements...}` with a doubled equals**, and the loc files faithfully mirror the malformed key. They still resolve, because the whole string between the braces is the key, but do not copy the pattern into a new entry. <!-- measured: rg -oF '{==' on the live settlements.xml piped to wc -l 2026-09-05 -->
- **The commit hook never fires on this file.** `.claude/hooks/check-moduledata-validation.sh` runs the validator only when the commit stages a path under `Main/_Module/ModuleData/*.xml` (lines 68 to 74), and this file is not in the repo at all. Run `python tools/validate_moduledata.py` by hand.
- **What the validator covers here is narrow.** It reads `settlements.xslt` (one boolean, does it strip vanilla) and `settlements.xml`: the cross-reference sweep (every `Culture.`, `Faction.` and other prefixed reference, since #462), the town and village economy floor, `LANDLESS_CULTURE` and `FORTIFICATION_WITHOUT_VILLAGE`. It does not compare the file with the scene; the map tools' `--check` runs do that for their own ids. The file's `culture=` values are also the validator's settled-culture set, so a wrong culture on a settlement can hide a `LANDLESS_CULTURE` error ([moduledata-validation.md](../features/moduledata-validation.md)).
- **The icon on the campaign map is a scene entity's metamesh, not settlement data.** A settlement entity in `TAOM_Map/SceneObj/Main_map/scene.xscene` has a child entity whose `meta_mesh_component` draws the icon; `town_G3` (Carn Dûm) has the child `Gundabad` with `gundabad_town` at scale 0.1, and that metamesh draws two other settlements too. To give one settlement its own icon, point only its child entity at a new metamesh; the asset path from a Tripo model is the [`/prep-tripo-prop`](../../.claude/skills/prep-tripo-prop/SKILL.md) skill, and the icon conventions and the registry of custom icons are in [map-icons.md](../kitbash/map-icons.md).
- **Siege camps are a scene contract, not a data one.** A settlement whose scene has no `siege_camp_1` entity logs a warning and runs on a safety net; the fix is in the map editor ([siege.md](../features/siege.md)).
- **`tools/check_prefab_budget.py` counts only `TAOM_Map/Prefabs`** against a cap the engine applies across every loaded module, so it reports healthy at 99 percent of the real budget (`orientation.md` trap index).
- **A settlement added to `Settlement.All` after the map view exists throws.** `SettlementVisualManager.GetSettlementVisual` is `return _settlementVisuals[settlement.Party];`, a throwing indexer. The only `Add` is `AddNewPartyVisualForParty` (`SettlementVisualManager.cs:256-261`), reached only from `OnInitialize`'s loop over `Settlement.All` (`:156-163`). The nameplate view calls the indexer for every `Settlement.All` entry in `BuildSettlementEntityList` (`GauntletMapSettlementNameplateView.cs:118-126`), at view start (`:37`) and at character-creation stage 9 (`:114`). So a settlement created at run time (`CreateObject<Settlement>`) throws at the next nameplate rebuild; settlements read from XML are safe because that load runs before the map scene [the throwing indexer and the single `Add` are TAOM-verified, v1.5.7 cache; the load order is yotthani's, from the TAOM_POI how-to on a 1.4 decompile, not re-checked by TAOM; `docs/2026-07-06-m0-spike-howto.md@c45d8374:292-301`, and calls the reflection route "documented, NOT recommended" (`:327-333`)]. TAOM adds no settlement at run time.
- **A prefab named like the settlement id is the fallback, not the requirement.** `SettlementVisual.OnStartup` first looks up a map-scene entity by name (`GetCampaignEntityWithName(base.MapEntity.Id)`, `SettlementVisual.cs:371-376`). Only when that is null does it call `AddNewEntityToMapScene(Settlement.StringId, Position)`, which is `GameEntity.Instantiate(_scene, entityId, ...)` (`SandBox.MapScene.cs:129-136`), a prefab load by the settlement id. If both fail, `StrategicEntity` stays null and `SettlementVisual.cs:488` throws on `StrategicEntity.SetVisibilityExcludeParents(...)` (a fortification fails earlier, at `:381`) [TAOM-verified, v1.5.7 cache]. A settlement with a scene entity of its own name, as all of TAOM_Map's, needs no such prefab; the scene-entity half of the rule is in [data-content-cultures](../reviews/lessons/data-content-cultures.md) (RCA #269). yotthani's TAOM_POI guide says the crash happens with a position "on water or a void patch of a custom map" (`TAOM_POI/RELEASE-NOTES.md@c45d8374:112-118`, v1.3.6, game 1.4.x and 1.5.3, crash report not in the repo). The managed code ties the null to names: the entity is instantiated with no position argument and placed afterwards. Whether native `GetCampaignEntityWithName` also filters by position was not read, so "water" stays yotthani's explanation.
- **A comment that is a direct child of `<Components>` drops the settlement and every later one.** `Settlement.Deserialize` iterates `childNode.ChildNodes` of `<Components>` with no node-type filter (`Settlement.cs:984-996`). A comment is not `CustomSettlementComponent`, so it goes to `CreateObjectFromXmlNode` with the type name `#comment`, which returns null (`MBObjectManager.cs:1400-1413`), and `SetSettlementComponent(null)` throws (`Settlement.cs:1414`). The top-level loop skips comments (`MBObjectManager.cs:1385`) but has no per-object `try`, and `LoadXML` swallows the exception (`:786-797`, `catch (Exception) { }`). The bad settlement and every settlement after it in the merged document stay unready, which fits a POI module whose settlements merge last [TAOM-verified, v1.5.7 cache]. The merger does not mangle anything: `MergeTwoXmls` round-trips through `XDocument` and keeps comments (`:993-1031`). The attribute is read by name (`childNode2.Attributes["component_name"]`, `Settlement.cs:989`), so yotthani's advice that `component_name` be the first attribute is not an engine rule, and neither the size of the comment nor "XML-like text" plays a part in this path. The clue in `rgl_log` is a `Null object reference found with ID: <id>` line. TAOM exposure: the live `TAOM_Map/ModuleData/settlements.xml` holds 59 comments, all direct children of the root `<Settlements>`; none sits inside a `<Settlement>` or `<Components>` (the since-removed repo copy and the installed `Modules/TAOM` copy held 54 each, also all top-level), counted 2026-11-13. Gate: `SettlementCommentLiveDataTests` reads the live TAOM_Map file.
- **Other TAOM_POI guide traps** (yotthani, `TAOM_POI/docs/CONFIG-GUIDE.md@c45d8374:122-133, 319-346`, author-observed on 1.4.x and 1.5.3, "fails silently or as a crash with no useful message"; not re-checked by TAOM): child elements on a `<CustomSettlementComponent>` break the merge while attributes are safe; a name with a raw apostrophe needs `{=!}`; a launcher module `<Version>` must be three-part `vX.Y.Z` (`TAOM_POI/SubModule.xml`@c45d8374:5). yotthani's `posX/posY` warning (the scene entity overrides the XML) is already in the recipes above.

### Ownerless components (yotthani, TAOM_POI code comments)

TAOM's one ownerless settlement is `retirement_retreat` (`<CustomSettlementComponent ... component_name="RetirementSettlementComponent">`, `settlements.xml:13878`
in `Main/_Module/ModuleData`). yotthani built several for TAOM_POI and left these observations in code comments
(`TAOM_POI/src/Runtime/POIComponent.cs@c45d8374:93-102, 144-160, 164-231, 264-277`; `docs/2026-07-06-m0-spike-howto.md:173-183`). They come from a 1.4 decompile and runs on
1.5.3, are "grep-confirmed" or written after a crash, quote no log, and are not re-checked on v1.5.7.
- **A null `MapFaction` is safe.** A plain `SettlementComponent` with `MapFaction => null` leaves `IsHideout`, `IsTown`, `IsVillage` and `IsCastle` false, so no fief, village or
  hideout code touches it; the nameplate view model still sorts it as `Type.Village`, but that enum only picks the plate size bucket and offset
  (`SettlementNameplateVM.cs:436-438`). `PartyBase.Culture` is never asked of this category.
- **The colour is a fixed grey.** `PartyBase.PrimaryColorPair` falls back to a hard-coded grey (`4291609515u`) for such a settlement, which is the bare Training Field look.
- **The banner comes from a virtual.** `Party.CustomBanner ?? GetDefaultComponentBanner() ?? OwnerClan.Banner`; overriding `GetDefaultComponentBanner` is the supported seam.
  `Banner.CreateOneColoredBannerWithOneIcon` and `CreateOneColoredEmptyBanner` both use a new `MBFastRandom`, so the banner would change at every load: build it from a literal
  code with `new Banner(code)`. Do not paste a `banner_key` from vanilla data (each belongs to a clan); background 1 is `banner_background_test_1`, a placeholder.
  That override runs on the nameplate worker threads (`SettlementNameplatesVM.Update()` fans out over `TWParallel.For`); a campaign-behaviour lookup there "intermittently failed
  on worker threads", and the banner visibly flickered, so use a plain field pushed from the main thread.
- **Leaving a walk-around scene needs a real `LocationComplex`.** Mission teardown reads `LocationComplex.Current`, which resolves through
  `PlayerEncounter.LocationEncounter.Settlement.LocationComplex`; a settlement without a template-built complex throws when the player leaves the scene. yotthani builds one from
  vanilla `village_complex` through the private auto-property setter (reflection) and opens the configured scene directly; the location array on a template copy is null and must not be
  touched; `GetSceneName(1)` falls back to scene 0 (`Location.cs:277-285`). TAOM's retreat declares `<Locations complex_template="LocationComplexTemplate.retreat_complex">`
  (`settlements.xml:13880`), so it does not hit this; a scene-only settlement without `<Locations>` would.
- **Writing `Settlement.IsVisible` has order rules,** kept with the 1.5.x visibility notes in [campaign-tick-time-and-party-ai.md](../reference/engine/campaign-tick-time-and-party-ai.md).

### What TAOM has not answered

- **Which module wins when two ship the same `SceneObj/<name>`.** The last-active-module rule is documented only for the main map, through `MapScene.GetMainMapModule`. Ordinary settlement scenes are unstated. Start at [`docs/reference/worldmap-battle-scene-grid.md`](../reference/worldmap-battle-scene-grid.md) lines 69 to 71 and [`tools/audit_scene_names.py`](../../tools/audit_scene_names.py), which cross-references every module's `SceneObj/`.
- **Why `Main_map` has two `settlements_scripts` entities carrying `SettlementPositionScript`** where vanilla has one, and whether the duplicate double-registers anything. Compare `TAOM_Map/SceneObj/Main_map/scene.xscene` against `SandBox/SceneObj/Main_map/scene.xscene`, with behaviour notes at [editor-cache-rebuild.md](../features/editor-cache-rebuild.md) lines 203 to 204.
- **How to paint campaign-map navmesh for new land.** The only tile values TAOM records are framed around shores, ocean and bridges, in [`docs/warsails-custom-map-guide.md`](../warsails-custom-map-guide.md) lines 25 to 34, and the face-group to terrain mapping in [`docs/reference/worldmap-battle-scene-grid.md`](../reference/worldmap-battle-scene-grid.md) lines 60 to 63. Neither documents land painting, and the baked result is `TAOM_Map/SceneObj/Main_map/navmesh.bin`.
- **What `background_crop_position` is measured in.** It is handed straight to the UI widget. Every shipped value is `0.0`.
- **What `gate_rotation` and `map_icon` were for.** No managed reader exists in either the shipping or the editor build of v1.4.8. Do not claim they rotate or draw anything.

### Appendix: workshops

`spworkshops.xml` is the catalogue of workshop kinds, registered at `Campaign.cs:1551` and pointed at by `SandBox/SubModule.xml` line 143 and `TAOM_Map/SubModule.xml` line 66. TAOM has authored none: `TAOM_Map/ModuleData/spworkshops.xml` is four lines holding an empty `<WorkshopTypes/>`, so towns get vanilla's 12 kinds (`artisans`, `brewery`, `linen_weavery`, `olive_press`, `pottery_shop`, `silversmithy`, `smithy`, `stable`, `tannery`, `velvet_weavery`, `wine_press`, `wool_weavery`). How many shops a town has is not authored here either; the engine gives every town the same count and `spworkshops.xml` only biases which kinds get picked. Two shapes to know before authoring one: `<Input>` takes a **bare** item-category id and is read positionally, so it must be the first attribute on the node, while `<Output>` takes the prefixed `ItemCategory.<id>` form (`WorkshopType.cs:139` and `:168`). <!-- measured: wc -l and rg -o 'id="[a-z_]+"' on both spworkshops.xml copies, and rg -n on the two SubModule.xml files 2026-09-05 -->

## Numbers in this chapter

Every count was produced on 2026-09-05 by the command beside it, except the rows marked 2026-10-23, 2026-10-27, 2026-10-28 or 2026-10-29, re-measured after the #1042 descriptions and after Arthedain, Luinkrag, Carn Dûm, Lithur, Cardolan, Rhudaur, the Lindon expansion (#1039), Ered Luin ([ered-luin.md](../features/ered-luin.md)), Anduin Vale and Angáladh ([anduin-vale-angaladh.md](../features/anduin-vale-angaladh.md)), Dorwinion and South Rhovanion ([dorwinion-south-rhovanion.md](../features/dorwinion-south-rhovanion.md)) and the Feral Orcs hideouts, all now in the live file. The live file is `TAOM_Map/ModuleData/settlements.xml` in the game install.

| Number | Command |
|---|---|
| 1,266 `<Settlement>` live (2026-10-29; 863 in the since-removed repo copy) | `rg -oF '<Settlement ' <file>` piped to `wc -l` |
| 280 `<Town>`, of which 180 `is_castle="true"` and 100 towns; 804 `<Village>`; 181 `<Hideout>`; 1 `<CustomSettlementComponent>` (2026-10-29) | `rg -oF` for each element name, and `rg -oF 'is_castle="true"'`, piped to `wc -l` |
| 3,180 `<Building>`, 2,426 `<Location>`, 2,712 `<Area>` (2026-10-29) | the same count per element name |
| 1,266 with `culture=`, 242 with `text=`, 280 with `gate_posX`, 280 with `owner=`, 0 with `port_posX` (2026-10-29) | a python regex pass over the 1,266 `<Settlement>` open tags |
| Live file 1,453,047 bytes (2026-11-14). The removed repo copy was 1,023,041 bytes dated 2026-05-26 (2026-11-03) | `ls -l` |
| 143 `<XmlName>` rows in `Main/_Module/SubModule.xml`, none of them `Settlements` (2026-11-03) | `rg -c '<XmlName' Main/_Module/SubModule.xml` and `rg -n 'Settlements'` on it |
| 15 lines in `settlements.xslt`; 1,513 `<string>` rows in each of the 12 `loc_settlements.xml` (all 12 counted 2026-10-29) | `wc -l`, and `rg -oF '<string id='` piped to `wc -l` per language |
| Town prosperity 1,700 to 5,600, median 3,870 (n=100); castle 420 to 1,100, median 800 (n=180); village hearth 100 to 722, median 350 (n=804) (2026-10-29) | a python regex and `statistics.median` pass over the live file |
| 6 towns at or above the 5,000 crowd band, 89 between 2,000 and 5,000, 5 below; 18 villages at or above hearth 600 (2026-10-29) | the same pass, bucketed at the thresholds in `Town.cs:738-749` and `Village.cs:320-331` |
| 39 distinct cultures on settlements; 30 own fortifications (2026-10-29); 9 appear on hideouts, of the 11 `is_bandit="true"` cultures in `taom_spcultures.xml` (`mirkwood_spiders` and `wild_trolls` own no hideout row) | a python `collections.Counter` over `culture="Culture.X"` per settlement block, and `rg -c 'is_bandit="true"'` on `taom_spcultures.xml` |
| 592 `gate_rotation`, 182 `map_icon`, 181 `type="Hideout"`, 2,712 `<Area type=` in six values (2026-10-29) | `rg -oF` per attribute, and `rg -o '<Area type="[A-Za-z]+"'` piped through `sort` and `uniq -c` |
| 280 `<Location>` rows set slots 1 to 3 with no slot 0; 100 set no scene name at all | a python regex pass over the 2,426 `<Location>` nodes, re-measured 2026-10-29 |
| 9 name keys written `{==` | `rg -oF '{==' <live file>` piped to `wc -l` |
| 81 settlement ids hard-coded in `Main/Features/TroopProgression/` | `rg -o '"(town\|castle\|village\|castle_village\|hideout)_[A-Za-z0-9_]+"' Main/Features/TroopProgression/ -g'*.cs'` piped through `sort -u` and `wc -l` |
| 6 location complex templates with 9, 1, 3, 1, 1 and 1 rooms | a python ElementTree pass over `SandBox/ModuleData/location_complex_templates.xml` |
| 12 vanilla workshop types; TAOM's own `spworkshops.xml` is 4 lines and empty | `rg -o 'id="[a-z_]+"'` piped through `sort -u`, and `wc -l`, on both copies |
| The distance cache is 16,674,733 bytes (2026-11-03) | `ls -l` on `TAOM_Map/ModuleData/DistanceCaches/` |
| `castle_GBC1`'s scene transform is `250.684, 1200.344, 79.999`, and the tool that added it used `250.684` and `1200.344` | `rg -m2 -n 'name="castle_GBC1"'` on `scene.xscene` with `sed -n` around the hit, against `tools/add_bluecraig_castles.py` line 36 |

## Read next

- [`docs/reference/taom-map-settlement-naming.md`](../reference/taom-map-settlement-naming.md), the region prefix to culture to naming-idiom table, the rename workflow and the entrance-coordinate correction list.
- [`docs/features/settlement-building-levels.md`](../features/settlement-building-levels.md), the three-script building pipeline and the tier vocabulary.
- [`docs/features/fief-granting.md`](../features/fief-granting.md), who holds what at campaign start and which kingdoms have more clans than fiefs.
- [`docs/features/lord-spawn-guard.md`](../features/lord-spawn-guard.md), what a landless culture does to the daily clan tick, and the Khand retag in full.
- [`docs/features/culture-conversion.md`](../features/culture-conversion.md), why a day-one culture and owner mismatch never converts itself.
- [`docs/features/bandit-management.md`](../features/bandit-management.md), hideout cultures, boss troops and the hideout migration.
- [`docs/reference/scene-reference-audit.md`](../reference/scene-reference-audit.md), the scene-name audit tools and the case-insensitivity rule.
- [`docs/scene-entities.md`](../scene-entities.md), the settlement entity ids per region prefix in the map scene.
- [`docs/features/editor-cache-rebuild.md`](../features/editor-cache-rebuild.md), the distance-cache rebuild, its recovery path and its backup trap.
- [`docs/features/siege.md`](../features/siege.md), the siege-camp scene entity contract.
- [`docs/features/dev-console.md`](../features/dev-console.md), `taom.audit_settlement_entrances` and what it prints.
- [`docs/reference/engine/settlement-economy-food-prosperity.md`](../reference/engine/settlement-economy-food-prosperity.md), the engine formulas behind prosperity and food.
- [`docs/warsails-custom-map-guide.md`](../warsails-custom-map-guide.md), the aspirational custom-map notes, naval-shaped and incomplete.
- [Cultures](cultures.md), [Clans](clans.md), [Kingdoms](kingdoms.md) and [Party templates](party-templates.md), the four things a settlement points at or is pointed at by.
- [Module: the map](module-map.md), what else `TAOM_Map` ships.
- [Validation and testing](validation-and-testing.md) and [Balance levers](balance-levers.md).

---

<!-- backlinks-start auto-generated; edit lint_docs.py / build_backlinks.py to change -->

## Referenced by

- [docs/features/anduin-vale-angaladh.md](../features/anduin-vale-angaladh.md)
- [docs/features/ered-luin.md](../features/ered-luin.md)
- [docs/INDEX.md](../INDEX.md)
- [docs/kitbash/map-icons.md](../kitbash/map-icons.md)
- [docs/modding/balance-levers.md](./balance-levers.md)
- [docs/modding/file-catalogue.md](./file-catalogue.md)
- [docs/modding/load-order-and-dependencies.md](./load-order-and-dependencies.md)
- [docs/modding/module-map.md](./module-map.md)
- [docs/modding/module-taom.md](./module-taom.md)
- [docs/modding/modules-overview.md](./modules-overview.md)
- [docs/modding/README.md](./README.md)
- [docs/modding/recipe-add-a-culture.md](./recipe-add-a-culture.md)
- [docs/modding/recipe-add-a-kingdom.md](./recipe-add-a-kingdom.md)
- [docs/modding/recipe-new-mod-from-zero.md](./recipe-new-mod-from-zero.md)
- [docs/modding/recipe-retire-content.md](./recipe-retire-content.md)
- [docs/modding/strings-and-localization.md](./strings-and-localization.md)
- [docs/modding/troubleshooting.md](./troubleshooting.md)
- [docs/reference/taom-map-settlement-naming.md](../reference/taom-map-settlement-naming.md)

<!-- backlinks-end -->
