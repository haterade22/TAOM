"""Tests for tools/audit_siege_reach.py: a row of faces from the field into a small castle."""
import io
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
sys.path.insert(0, str(Path(__file__).resolve().parent))

import audit_siege_reach as audit  # noqa: E402
from test_scene_bin import face, kit_file, navmesh_body  # noqa: E402


def script(name, values):
    return f'<scripts><script name="{name}"><variables>' + "".join(f'<variable name="{k}" value="{v}"/>' for k, v in values.items()) + "</variables></script></scripts>"


class ReachTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.modules = Path(temporary.name) / "Modules"
        (self.modules / "Native/Prefabs").mkdir(parents=True)
        (self.modules / "Native/Prefabs/a.xml").write_text(
            f'<prefabs><game_entity name="door">{script("CastleGate", {"NavigationMeshId": 462})}</game_entity>'
            f'<game_entity name="tower">{script("SiegeTowerSpawner", {"PathEntityName": "p"})}</game_entity></prefabs>', encoding="utf-8")

    def scene(self, ids, *entities, flags=None, name="castle", tower=True, level="siege"):
        """Faces of 1 x 2 m in a row along x, each joined to the next; the tower's path starts over the first."""
        folder = self.modules / "TAOM_Map/SceneObj" / name
        folder.mkdir(parents=True, exist_ok=True)
        verts = [(x, y, 0) for x in range(len(ids) + 1) for y in (0, 2)]
        # side 3 of each face is the left one and side 1 the right one: they share an edge id with the neighbour
        faces = [face((2 * k, 2 * k + 2, 2 * k + 3, 2 * k + 1), (100 + 2 * k, k + 1, 101 + 2 * k, k), group=g, flags=(flags or {}).get(k, 16)) for k, g in enumerate(ids)]
        (folder / "navmesh.bin").write_bytes(kit_file(navmesh_body(verts, 100 + 2 * len(ids) + 2, faces)))
        (folder / "scene.xscene").write_text(
            f'<scene><levels><level name="{level}" mask="16"/><level name="civilian" mask="32"/></levels><entities>'
            + ('<game_entity prefab="tower"/>' if tower else "") + "".join(entities)
            + '</entities><Paths><path name="p"><points><point position="0.5, 1, 0"/><point position="9, 1, 0"/></points></path></Paths></scene>', encoding="utf-8")
        return folder

    def run_audit(self, *args):
        out, err = io.StringIO(), io.StringIO()
        with redirect_stdout(out), redirect_stderr(err):
            code = audit.main(["--modules", str(self.modules), *map(str, args)])
        return code, out.getvalue(), err.getvalue()

    DOOR = '<game_entity prefab="door"/>'

    def test_a_gate_whose_face_has_its_id_closes_the_castle(self):
        self.scene([0, 0, 462, 1, 1, 1], self.DOOR)
        self.assertEqual(self.run_audit()[:2], (0, "castle: inside 6 m2, reachable 0 m2; closed part 6 m2, outside ids 0 m2; 0 of 0 archer places outside\n1 scene(s) computed, 0 problem(s).\n"))

    def test_a_gate_whose_id_no_face_has_is_an_open_way_and_a_named_scene_shows_it(self):
        folder = self.scene([0, 0, 1, 1, 1], self.DOOR)
        code, out, _ = self.run_audit(folder)
        self.assertEqual(code, 0)
        self.assertIn("inside 6 m2, reachable 6 m2", out)
        self.assertIn("    way in: face 1 to 2 at 2, 1, 0\n", out)
        self.assertNotIn("way in", self.run_audit()[1])

    def test_each_thing_that_is_off_in_a_whole_castle_closes_its_way(self):
        for entity in (f'<game_entity>{script("CastleGate", {"NavigationMeshId": 77})}</game_entity>', f'<game_entity>{script("CastleGate", {})}</game_entity>',
                       f'<game_entity>{script("SiegeLadderSpawner", {"OnWallNavMeshId": 77})}</game_entity>',
                       f'<game_entity>{script("WallSegment", {"_overDebrisGenericNavmeshID": 77})}</game_entity>'):
            with self.subTest(entity):
                self.scene([0, 1000 if "variable " not in entity else 77, 1], entity)
                self.assertIn("inside 2 m2, reachable 0 m2", self.run_audit()[1])

    def test_the_ground_under_the_rubble_and_the_top_of_a_wall_do_not_close_a_way(self):
        for name in ("_underDebrisGenericNavmeshID", "_properGroundInsideNavmeshID", "_onSolidWallGenericNavmeshID"):
            with self.subTest(name):
                self.scene([0, 77, 1], f'<game_entity>{script("WallSegment", {name: 77})}</game_entity>')
                self.assertIn("reachable 2 m2", self.run_audit()[1])

    def test_an_ordinary_id_in_a_script_closes_nothing(self):
        for value in (-1, 0, 1, 2):
            with self.subTest(value):
                self.scene([0, 0, 2, value, 1] if value != 1 else [0, 0, 2, 1], f'<game_entity>{script("SiegeLadderSpawner", {"OnWallNavMeshId": value})}</game_entity>')
                self.assertIn("inside 2 m2, reachable 2 m2", self.run_audit()[1])

    def test_ground_behind_the_gate_with_an_outside_id_is_counted(self):
        self.scene([0, 462, 0, 0, 1], self.DOOR)
        self.assertIn("inside 2 m2, reachable 0 m2; closed part 6 m2, outside ids 4 m2", self.run_audit()[1])

    def test_an_archer_place_of_the_defenders_on_an_outside_id_is_counted(self):
        place = lambda x, side, z=0.3: f'<game_entity><transform position="{x}, 1, {z}"/>{script("StrategicArea", {"_side": side})}</game_entity>'  # noqa: E731
        self.scene([0, 462, 1, 122, 1], self.DOOR, place(2.5, "Defender"), place(3.5, "Defender"), place(0.5, "Attacker"), place(3.5, "None"),
                   place(3.5, "Defender", 5), place(40, "Defender"), f'<game_entity>{script("StrategicArea", {"_side": "Defender"})}</game_entity>')
        self.assertIn("1 of 2 archer places outside", self.run_audit()[1])

    def test_the_peace_level_is_no_way(self):
        self.scene([0, 0, 1], flags={1: 32})
        self.assertIn("inside 2 m2, reachable 0 m2", self.run_audit()[1])

    def test_the_own_value_of_a_gate_wins_over_its_prefab(self):
        own = f'<game_entity prefab="DOOR">{script("CastleGate", {"NavigationMeshId": 77})}</game_entity>'
        self.scene([0, 77, 1], own)
        self.assertIn("reachable 0 m2", self.run_audit()[1])
        self.scene([0, 462, 1], own)
        self.assertIn("reachable 2 m2", self.run_audit()[1])

    def test_a_ram_is_a_start_too_and_another_folder_can_be_named(self):
        ram = f'<game_entity>{script("BatteringRamSpawner", {"PathEntityName": "p"})}</game_entity>'
        self.scene([0, 1], ram, tower=False)
        self.assertIn("reachable 2 m2", self.run_audit("--scenes", self.modules / "TAOM_Map/SceneObj")[1])
        self.assertEqual(self.run_audit("--scenes", self.modules / "absent")[0], 2)

    def test_no_prefab_file_is_exit_2(self):
        self.scene([0, 1])
        (self.modules / "Native/Prefabs/a.xml").unlink()
        self.assertIn("cannot read the prefabs: no prefab file", self.run_audit()[2])

    def test_a_scene_with_no_siege_level_or_no_engine_is_not_computed(self):
        for change in (dict(level="other"), dict(tower=False)):
            with self.subTest(change):
                folder = self.scene([0, 1], **change)
                self.assertEqual(self.run_audit()[0], 2)
                self.assertIn("no siege level, or no siege engine with a path", self.run_audit(folder)[1])

    def test_what_cannot_be_read_is_exit_2_and_the_others_are_computed(self):
        self.scene([0, 462, 1], self.DOOR)
        (self.scene([0, 1], name="bad") / "navmesh.bin").write_bytes(b"XXXX")
        code, out, err = self.run_audit()
        self.assertEqual(code, 2)
        self.assertIn("castle: inside 2 m2", out)
        self.assertIn("ERROR: bad:", err)
        self.assertEqual(self.run_audit(self.modules / "absent")[0], 2)


if __name__ == "__main__":
    unittest.main()
