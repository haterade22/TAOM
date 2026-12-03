"""check_map_places.py: the parts of every town, castle and village on the campaign map."""
import contextlib
import io
import os
import re
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import check_map_places as cmp  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402
from test_scene_bin import face, navmesh_body, navmesh_file  # noqa: E402

ALL = ("level_1", "level_2", "level_3")
SIEGE = ALL + ("siege",)


def entity(name="e", tag="", model="", levels=(), pos="0,0,0", kids="", mask=""):
    return (f'<game_entity name="{name}">'
            + (f'<visibility_masks><visibility_mask name="{mask}"/></visibility_masks>' if mask else "")
            + (f'<tags><tag name="{tag}"/></tags>' if tag else "")
            + f'<transform position="{pos}"/>'
            + (f'<components><meta_mesh_component name="{model}"/></components>' if model else "")
            + (f"<children>{kids}</children>" if kids else "")
            + ("<levels>" + "".join(f'<level name="{x}"/>' for x in levels) + "</levels>" if levels else "")
            + "</game_entity>")


def wall(levels=(), solid="map_solid_wall", broken="map_broken_wall"):
    return entity("wall", "map_breachable_wall", levels=levels,
                  kids=entity("s", solid, "icon_wall_t3") + entity("b", broken, "icon_wall_destroyed_t3"))


def fort(defenders=4, attackers=4, walls=None, rams=1, towers=2, camp1="1,1,0", camp2=None, gates=("2,2,0",), extra="", marker_levels=SIEGE):
    body = "".join(entity(f"d{i}", f"map_defensive_engine_{i}", "marker", marker_levels) for i in range(defenders))
    body += "".join(entity(f"a{i}", f"map_siege_engine_{i}", "marker", marker_levels) for i in range(attackers))
    body += walls if walls is not None else wall() + wall()
    body += "".join(entity("ram", "map_siege_ram", "marker", marker_levels) for _ in range(rams))
    body += "".join(entity("tower", "map_siege_tower", "marker", marker_levels) for _ in range(towers))
    for tag, at in (("map_camp_area_1", camp1), ("map_camp_area_2", camp2)):
        if at:
            body += entity("camp", tag, pos=at)
    body += "".join(entity("gate", "main_map_city_gate", pos=p) for p in gates)
    return entity("castle_X1", kids=body + extra)


def village(normal=ALL + ("civilian",), burnt=ALL + ("looted",)):
    return entity("village_X1", kids=entity("v", model="village_x_3", levels=normal)
                  + entity("v_looted", model="village_x_3_looted", levels=burnt))


BORDERS = entity("border_min") + entity("border_max")
SCRIPTS = entity("settlements_scripts").replace("</game_entity>", '<scripts><script name="SettlementPositionScript"/></scripts></game_entity>')
LEVELS = {"base": 1, "level_1": 2, "level_2": 4, "level_3": 8, "siege": 16, "civilian": 32, "looted": 64}


def level_list(levels):
    return "<levels>" + "".join(f'<level name="{k}" mask="{v}"/>' for k, v in levels.items()) + "</levels>"


def scene(*parts, borders=BORDERS, scripts=SCRIPTS, levels=LEVELS):
    return ET.fromstring("<scene>" + level_list(levels) + "<entities>" + borders + scripts + "".join(parts) + "</entities></scene>")


def land(group=1):
    """A navmesh with one face from 0 to 10 in both directions and nothing outside it."""
    verts = [(0, 0, 0), (10, 0, 0), (10, 10, 0), (0, 10, 0)]
    return navmesh_file(navmesh_body(verts, 4, [face((0, 1, 2, 3), (0, 1, 2, 3), group)]))


class Judge(unittest.TestCase):
    WANT = {"castle_X1": "fort", "village_X1": "village"}

    def judge(self, root, group=1):
        return cmp.judge(root, self.WANT, cmp.Ground(cmp.scene_bin.read_navmesh(land(group))))

    def faults(self, root, group=1):
        return self.judge(root, group)[0]

    def fort_fault(self, text, **change):
        faults = self.faults(scene(fort(**change), village()))
        self.assertEqual(["castle_X1"], list(faults), faults)
        self.assertEqual(1, len(faults["castle_X1"]), faults)
        self.assertIn(text, faults["castle_X1"][0])

    def fort_passes(self, **change):
        self.assertEqual({}, self.faults(scene(fort(**change), village())))

    def test_a_complete_map_has_no_fault(self):
        self.assertEqual(({}, []), self.judge(scene(fort(), village())))

    def test_three_or_five_defender_places_fail_on_each_wall_level(self):
        for n in (3, 5):
            faults = self.faults(scene(fort(defenders=n), village()))
            self.assertEqual([f"{lv}: {n} of 4 defender places" for lv in ALL], faults["castle_X1"])

    def test_the_attackers_have_exactly_four_ranged_places(self):
        for n in (0, 3, 5):
            self.fort_fault(f"{n} of 4 places for the attackers' ranged engines", attackers=n)

    def test_a_defender_place_of_one_level_does_not_count_for_the_others(self):
        one = entity("d", "map_defensive_engine_9", "m", ("level_2", "siege"))
        faults = self.faults(scene(fort(defenders=3, extra=one), village()))
        self.assertEqual(["level_1: 3 of 4 defender places", "level_3: 3 of 4 defender places"], faults["castle_X1"])

    def test_one_breach_wall_on_a_level_fails_that_level(self):
        self.fort_fault("level_3: 1 of 2 breach walls", walls=wall() + wall(("level_1", "level_2", "civilian", "siege")))

    def test_a_third_breach_wall_fails_the_levels_it_counts_for(self):
        faults = self.faults(scene(fort(walls=wall() + wall() + wall(("level_2", "siege"))), village()))
        self.assertEqual(["level_2: 3 of 2 breach walls"], faults["castle_X1"])

    def test_walls_for_each_level_stand_in_the_order_of_the_wall_sections(self):
        one, two, three = (wall((lv, "civilian", "siege")) for lv in ALL)
        self.fort_passes(walls=one * 2 + two * 2 + three * 2)
        faults = self.faults(scene(fort(walls=one + two + one + two + three * 2), village()))
        self.assertEqual([f"{lv}: its two breach walls stand in the wrong order of the list" for lv in ("level_1", "level_2")], faults["castle_X1"])

    def test_a_solid_piece_tagged_as_broken_fails(self):
        self.fort_fault("icon_wall_t3 has no tag map_solid_wall", walls=wall() + wall(solid="map_broken_wall"))

    def test_a_broken_piece_tagged_as_solid_fails(self):
        self.fort_fault("icon_wall_destroyed_t3 has no tag map_broken_wall", walls=wall() + wall(broken="map_solid_wall"))

    def test_a_piece_with_no_tag_fails(self):
        self.fort_fault("icon_wall_t3 has no tag map_solid_wall", walls=wall() + wall(solid=""))

    def test_a_wall_with_only_its_whole_piece_fails(self):
        half = entity("wall", "map_breachable_wall", kids=entity("s", "map_solid_wall", "icon_wall_t3"))
        self.fort_fault("a breach wall has no map_broken_wall", walls=wall() + half)

    def test_a_wall_that_draws_nothing_needs_no_pieces(self):
        self.fort_passes(walls=wall() + entity("wall", "map_breachable_wall"))

    def test_a_banner_needs_a_wall_level_above_it(self):
        banner = entity("b", "map_banner_placeholder")
        self.fort_passes(extra=banner + entity("g", levels=("level_2", "civilian"), kids=banner) + entity("g", levels=("base",), kids=banner))
        self.fort_fault("a banner hangs under a group with no wall level (siege)", extra=entity("g", levels=("siege",), kids=banner))

    def test_the_ram_and_the_towers(self):
        self.fort_fault("0 ram and 2 tower", rams=0)
        self.fort_fault("2 ram and 2 tower", rams=2)
        self.fort_fault("1 ram and 1 tower", towers=1)
        self.fort_fault("1 ram and 3 tower", towers=3)

    def test_no_camp_area_1(self):
        self.fort_fault("no map_camp_area_1", camp1=None, camp2="1,1,0")

    def test_a_camp_in_the_sea_fails_and_a_second_one_on_land_saves_it(self):
        self.fort_fault("no camp area on ground", camp1="50,50,0")
        self.fort_passes(camp1="50,50,0", camp2="1,1,0")

    def test_a_camp_with_less_than_a_quarter_on_land_fails(self):
        self.fort_fault("no camp area on ground", camp1="9.85,1,0")   # one sample column of eight
        self.fort_passes(camp1="9.8,1,0")                                   # two of eight, a quarter

    def test_the_gate(self):
        self.fort_fault("0 gates", gates=())
        self.fort_fault("2 gates", gates=("2,2,0", "3,3,0"))
        self.fort_fault("the gate is not on ground", gates=("50,2,0",))

    def test_water_is_not_land(self):
        faults = self.faults(scene(fort(), village()), group=8)
        self.assertEqual(["no camp area on ground that a party can stand on",
                          "the gate is not on ground that a party can stand on"], faults["castle_X1"])

    def test_siege_markers_without_the_siege_level_show_in_peace(self):
        self.fort_fault("11 siege markers show in peace", marker_levels=())

    def test_a_marker_in_a_group_of_the_siege_level_is_hidden_in_peace(self):
        self.fort_passes(attackers=3, extra=entity("g", levels=SIEGE, kids=entity("m", "map_siege_engine_4", "marker")))

    def test_a_marker_that_only_the_editor_shows_is_no_fault(self):
        self.fort_passes(attackers=3, extra=entity("m", "map_siege_engine_4", "marker", mask="visible_only_when_editing"))
        self.fort_fault("1 siege markers show in peace", attackers=3, extra=entity("m", "map_siege_engine_4", "marker"))

    def test_the_old_map_shows_the_burnt_copy_in_peace(self):
        faults = self.faults(scene(fort(), village(normal=(), burnt=())))
        self.assertEqual(6, len(faults["village_X1"]))
        self.assertIn("level_1 in peace: 2 village models (village_x_3, village_x_3_looted)", faults["village_X1"])

    def test_a_village_with_no_burnt_copy_is_empty_after_a_raid(self):
        faults = self.faults(scene(fort(), village(burnt=("level_1", "siege"))))
        self.assertEqual([f"{lv} burnt: 0 village models" for lv in ALL], faults["village_X1"])

    def test_a_village_with_a_gap_between_its_sizes(self):
        faults = self.faults(scene(fort(), village(normal=("level_2", "level_3", "civilian"))))
        self.assertEqual(["level_1 in peace: 0 village models"], faults["village_X1"])

    def test_a_place_that_is_not_in_the_scene(self):
        self.assertEqual({"village_X1": ["no entity with this id in the scene"]}, self.faults(scene(fort())))

    def test_a_place_inside_an_xml_comment_is_not_there(self):
        text = "<scene>" + level_list(LEVELS) + "<entities>" + BORDERS + SCRIPTS + fort() + "<!--" + village() + "--></entities></scene>"
        self.assertEqual(["village_X1"], list(self.faults(ET.fromstring(text))))

    def test_the_engine_finds_a_place_at_the_top_or_in_a_capsule_only(self):
        self.assertEqual({}, self.faults(scene(entity("campaign_icon_capsule_7", kids=fort()), village())))
        self.assertEqual({"castle_X1": ["no entity with this id in the scene"]}, self.faults(scene(entity("my_group", kids=fort()), village())))
        deep = entity("campaign_icon_capsule_7", kids=entity("my_group", kids=fort()))
        self.assertEqual({"castle_X1": ["no entity with this id in the scene"]}, self.faults(scene(deep, village())))

    def test_the_scenes_own_level_list(self):
        for name in ("siege", "civilian", "looted"):
            faults = self.faults(scene(fort(), village(), levels={k: v for k, v in LEVELS.items() if k != name}))
            self.assertEqual({"scene": [f"the scene's level list has no {name}"]}, faults)
        for name, mask in (("level_1", 2), ("level_2", 4), ("level_3", 8)):
            for levels in ({**LEVELS, name: 128}, {k: v for k, v in LEVELS.items() if k != name}):
                got = levels.get(name)
                faults = self.faults(scene(fort(), village(), levels=levels))
                self.assertEqual({"scene": [f"{name} has the mask {got} in the scene's level list, the engine asks for {mask}"]}, faults)

    def test_the_borders_and_the_scripts_entity(self):
        for borders, text in ((entity("border_min"), "0 top-level border_max"), (BORDERS + entity("border_min"), "2 top-level border_min")):
            faults = self.faults(scene(fort(), village(), borders=borders))
            self.assertEqual(1, len(faults["scene"]))
            self.assertIn(text, faults["scene"][0])
        for scripts in ("", entity("settlements_scripts")):
            self.assertEqual({"scene": ["no SettlementPositionScript: nothing reads the distance cache"]}, self.faults(scene(fort(), village(), scripts=scripts)))
        self.assertEqual(({}, ["2 SettlementPositionScript entities, one is enough"]), self.judge(scene(fort(), village(), scripts=SCRIPTS * 2)))

    def test_positions_follow_the_place_and_its_turn(self):
        root = scene(fort(), village())
        place = next(e for e in root.iter("game_entity") if e.get("name") == "castle_X1").find("transform")
        place.set("position", "10,10,0")
        self.assertIn("castle_X1", self.faults(root))
        place.set("rotation_euler", "0,0,3.14159265")
        self.assertEqual({}, self.faults(root))


class Files(unittest.TestCase):
    TABLE = ('<Settlements><Settlement id="castle_X1"><Components><Town is_castle="true"/></Components></Settlement>'
             '<Settlement id="village_X1"><Components><Village/></Components></Settlement>'
             '<Settlement id="hideout_1"><Components><Hideout/></Components></Settlement></Settlements>')

    def run_main(self, root, table=TABLE, nav=None):
        with tempfile.TemporaryDirectory() as d:
            d = Path(d)
            (d / "scene.xscene").write_bytes(ET.tostring(root) if root is not None else b"<scene>")
            (d / "settlements.xml").write_text(table, encoding="utf-8")
            if nav is not False:
                (d / "navmesh.bin").write_bytes(nav or land())
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                code = cmp.main([str(d / "scene.xscene"), "--settlements", str(d / "settlements.xml")])
            return code, out.getvalue()

    def test_exit_codes(self):
        self.assertEqual(0, self.run_main(scene(fort(), village()))[0])
        code, text = self.run_main(scene(fort(rams=0), village()))
        self.assertEqual(1, code)
        self.assertIn("FAULT castle_X1: 0 ram and 2 tower places", text)
        self.assertIn("1 towns and castles, 1 villages read; 1 with a fault", text)

    def test_what_cannot_be_read_is_not_a_pass(self):
        self.assertEqual(2, self.run_main(None)[0])
        self.assertEqual(2, self.run_main(scene(fort(), village()), table="<Settlements/>")[0])
        self.assertEqual(2, self.run_main(scene(fort(), village()), nav=False)[0])
        self.assertEqual(2, self.run_main(scene(fort(), village()), nav=b"RNM2 no navmesh")[0])
        broken = scene(fort(), village())
        next(e for e in broken.iter("game_entity") if e.get("name") == "castle_X1").find("transform").set("position", "a,b,c")
        self.assertEqual(2, self.run_main(broken)[0])


class BaseGame(unittest.TestCase):
    """The known case. The base game's places have every part, with two faults of its own (v1.5.7): Aserai and Vlandia wall pieces
    with no tag, so the game never hides them, and one town with a wall that has no broken piece."""

    def test_the_base_game_has_only_its_own_wall_faults(self):
        module = Path(game_dir(DEFAULT_GAME_ROOT)) / "Modules" / "SandBox"
        files = [module / "SceneObj/Main_map/scene.xscene", module / "SceneObj/Main_map/navmesh.bin", module / "ModuleData/settlements.xml"]
        if not all(f.is_file() for f in files):
            self.skipTest("the base game is not installed here")
        table = cmp.read_settlements(files[2])
        self.assertGreater(len(table), 350)
        ground = cmp.Ground(cmp.scene_bin.read_navmesh(files[1].read_bytes()))
        faults, notes = cmp.judge(ET.parse(files[0]).getroot(), table, ground)
        self.assertEqual([], notes)
        self.assertEqual({"a breach wall has no map_broken_wall"}, set(faults.pop("town_B1")))
        untagged = re.compile(r"the wall piece mi_(aserai|vla)_wall_\ds(_collapsed)? has no tag")
        self.assertEqual(set(), {x for bad in faults.values() for x in bad if not untagged.match(x)})


if __name__ == "__main__":
    unittest.main()
