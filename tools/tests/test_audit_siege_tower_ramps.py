"""Tests for tools/audit_siege_tower_ramps.py: a small tower, a flat scene and a ground made of a function."""
import io
import math
import struct
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
sys.path.insert(0, str(Path(__file__).resolve().parent))

import audit_siege_tower_ramps as audit  # noqa: E402
import scene_bin  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_modules  # noqa: E402
from test_scene_bin import face, navmesh_body, navmesh_file  # noqa: E402

# Entry ramp: the outer edge (y 6) lies 1 m under the tower's base and is 4 m wide; the deck joins it at y 4.
TOWER_VERTS = [(-2, 6, -1), (-2, 4, 0), (2, 4, 0), (2, 6, -1), (-2, 0, 0), (2, 0, 0)]
TOWER_FACES = [face((0, 1, 2, 3), (0, 1, 2, 3), group=2), face((1, 4, 5, 2), (4, 5, 6, 1), group=1)]
LEVELS = ("base", "level_1", "level_2", "siege", "civilian")
SIEGE, CIVILIAN, LEVEL_1, LEVEL_2 = 8, 16, 2, 4


def prefab_file(tag=b"NMG9"):
    body = navmesh_body(TOWER_VERTS, 7, TOWER_FACES, tag=tag)
    if tag == b"NMG8":   # edges of 20 bytes
        start = 4 + 4 + 12 * len(TOWER_VERTS) + 4
        edges = b"".join(body[start + 24 * i:start + 24 * i + 20] for i in range(7))
        body = body[:start] + edges + body[start + 24 * 7:]
    return struct.pack("<I", len(body)) + body


class RampAuditTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.modules = Path(temporary.name) / "Modules"
        (self.modules / "Native/Prefabs").mkdir(parents=True)
        (self.modules / "Native/NavMeshPrefabs").mkdir(parents=True)
        wheels = "".join(f'<game_entity name="w"><tags><tag name="wheel"/></tags><transform position="0, {y}, 0.4"/></game_entity>' for y in (2, -2))
        (self.modules / audit.PREFABS).write_text(
            '<prefabs><game_entity name="siege_tower_9m"><scripts><script name="SiegeTower"><variables>'
            '<variable name="NavMeshPrefabName" value="tower_dnm"/></variables></script></scripts><children>'
            f'<game_entity name="clean"><children>{wheels}</children></game_entity></children></game_entity></prefabs>', encoding="utf-8")
        (self.modules / "Native/NavMeshPrefabs/tower_dnm.bin").write_bytes(prefab_file())
        self.ground = lambda x, y: 0.0
        self.enterContext(patch.multiple(scene_bin, read_terrain=lambda data: None, terrain_info=lambda folder: None,
                                         HeightField=lambda terrain, info: SimpleNamespace(at=lambda x, y: self.ground(x, y))))

    def scene(self, floor=0.2, color="1, 1, 1, 1", flags=SIEGE | LEVEL_1 | LEVEL_2, prefab="siege_tower_9m_spawner",
              path="p", end="0, 0, 0", walls=("level_1",), name="castle", rotation="0, 0, 1, 0", scene_levels=LEVELS, also="", siege=True):
        """A tower that faces +y at the origin (the path point is turned half round), over one 40 m floor face."""
        folder = self.modules / "TAOM_Map/SceneObj" / name
        folder.mkdir(parents=True, exist_ok=True)
        levels = "".join(f'<level name="{n}"/>' if isinstance(n, str) else f'<level name="{n[0]}" mask="{n[1]}"/>' for n in scene_levels)
        own = "".join(f'<level name="{n}"/>' for n in (*walls, "siege" if siege else "civilian"))
        point = "".join(f' {k}="{v}"' for k, v in (("color", color), ("rotation", rotation)) if v is not None)
        (folder / "scene.xscene").write_text(
            f'<scene><levels>{levels}</levels><entities><game_entity prefab="{prefab}"><levels>{own}</levels>'
            '<scripts><script name="SiegeTowerSpawner"><variables><variable name="PathEntityName" value="p"/><variable name="SideTag" value="left"/>'
            f'</variables></script>{also}</scripts></game_entity></entities><Paths><path name="{path}"><points><point position="0, 50, 0"/>'
            f'<point position="{end}"{point}/></points></path></Paths></scene>', encoding="utf-8")
        verts = [(-20, -20, floor), (20, -20, floor), (20, 20, floor), (-20, 20, floor)]
        (folder / "navmesh.bin").write_bytes(navmesh_file(navmesh_body(verts, 4, [face((0, 1, 2, 3), (0, 1, 2, 3), flags=flags)])))
        (folder / "terrain.bin").write_bytes(b"")
        return folder

    def run_audit(self, *args):
        out, err = io.StringIO(), io.StringIO()
        with redirect_stdout(out), redirect_stderr(err):
            code = audit.main(["--modules", str(self.modules), *map(str, args)])
        return code, out.getvalue(), err.getvalue()

    def test_tower_on_level_ground_joins(self):
        self.scene()
        code, out, _ = self.run_audit("--all")
        self.assertEqual(code, 0)
        self.assertIn("joins   castle: siege_tower_9m_spawner left: ramp corners -1.20 m, -1.20 m", out)
        self.assertIn("1 tower(s) computed, 0 without a join, 0 that need a mesh under them, 0 problem(s)", out)
        self.assertNotIn("joins ", self.run_audit()[1])

    def test_floor_more_than_two_metres_above_the_ramp_is_no_join(self):
        self.scene(floor=1.1)
        self.assertIn("NO JOIN castle: siege_tower_9m_spawner left: ramp corners -2.10 m, -2.10 m", self.run_audit()[1])

    def test_dip_behind_the_tower_tilts_the_ramp_out_of_reach_and_the_path_height_cures_it(self):
        self.ground = lambda x, y: 0.0 if y < 0 else -0.8    # the rear wheels stand 0.8 m lower
        self.scene(floor=0.4)
        self.assertIn("NO JOIN", self.run_audit()[1])
        self.scene(floor=0.4, color="0, 1, 1, 1")
        self.assertIn("ramp corners -1.40 m, -1.40 m", self.run_audit("--all")[1])

    def test_a_path_that_ends_well_above_the_terrain_is_judged_on_the_mesh_that_must_carry_it(self):
        self.scene(end="0, 0, 2.5", floor=2.7)    # a paved street 2.5 m over the terrain
        code, out, _ = self.run_audit()
        self.assertEqual(code, 0)
        self.assertIn("MESH?   castle: siege_tower_9m_spawner left: ramp corners -1.20 m, -1.20 m", out)
        self.assertIn("the path ends 2.50 m above the terrain", out)
        self.assertIn("1 tower(s) computed, 0 without a join, 1 that need a mesh under them", out)

    def test_a_tower_that_joins_from_neither_height_stays_no_join(self):
        self.scene(end="0, 0, 2.5", floor=9.0)
        code, out, _ = self.run_audit()
        self.assertIn("NO JOIN castle", out)
        self.assertIn("1 without a join, 0 that need a mesh", out)

    def test_a_path_one_metre_or_less_above_the_terrain_is_judged_on_the_terrain(self):
        for end, floor, text in [("0, 0, 1.0", 1.2, "NO JOIN"), ("0, 0, 1.05", 1.2, "MESH?"), ("0, 0, -3", -4.5, "NO JOIN")]:
            with self.subTest(end):
                self.scene(end=end, floor=floor)
                self.assertIn(text, self.run_audit()[1])

    def test_a_tower_that_joins_from_both_heights_joins(self):
        self.scene(end="0, 0, 1.5", floor=0.5)
        self.assertIn("joins   castle: siege_tower_9m_spawner left: ramp corners -1.50 m, -1.50 m", self.run_audit("--all")[1])

    def test_peace_floor_and_the_floor_of_another_wall_level_do_not_count(self):
        for flags, text in [(CIVILIAN | LEVEL_1, "no face, no face"), (SIEGE | LEVEL_2, "no face, no face"), (SIEGE | LEVEL_1, "-1.20 m")]:
            with self.subTest(flags=flags):
                self.scene(flags=flags)
                self.assertIn(text, self.run_audit("--all")[1])

    def test_what_cannot_be_computed_is_exit_2(self):
        for change, text in [(dict(path="other"), "no path"), (dict(prefab="siege_tower_99m_spawner"), "no known tower prefab"),
                             (dict(end="0, x, 0"), "could not convert"), (dict(end="0, 0"), "expected 3 finite numbers"),
                             (dict(end="0, nan, 0"), "expected 3 finite numbers"), (dict(color="nan, 1, 1, 1"), "expected 1 finite numbers"),
                             (dict(rotation="0, 0, 0, 0"), "a direction of no length")]:
            with self.subTest(text):
                self.scene(**change)
                code, _, err = self.run_audit()
                self.assertEqual(code, 2)
                self.assertIn(text, err)

    def test_no_terrain_under_the_wheels_matters_only_while_the_ground_decides(self):
        self.ground = lambda x, y: None
        self.scene()
        code, _, err = self.run_audit()
        self.assertEqual((code, "no terrain under the wheels" in err), (2, True))
        self.scene(color="0, 1, 1, 1")
        self.assertEqual(self.run_audit()[0], 0)

    def test_unreadable_input_is_exit_2(self):
        folder = self.scene()
        (folder / "navmesh.bin").write_bytes(b"XXXX")
        self.assertEqual(self.run_audit()[0], 2)
        (self.modules / audit.PREFABS).write_text("<prefabs>", encoding="utf-8")
        self.assertIn("cannot read the vanilla towers", self.run_audit()[2])

    def test_colour_between_0_and_1_blends_path_and_ground(self):
        self.ground = lambda x, y: -0.8
        self.scene(color="0.5, 1, 1, 1")
        self.assertIn("ramp corners -1.60 m, -1.60 m", self.run_audit("--all")[1])

    def test_colour_outside_0_to_1_is_held_at_the_limit(self):
        self.ground = lambda x, y: -0.5
        self.scene(color="3, 1, 1, 1")
        self.assertIn("ramp corners -1.70 m, -1.70 m", self.run_audit("--all")[1])

    def test_point_without_colour_stands_on_the_ground(self):
        self.ground = lambda x, y: -0.5
        self.scene(color=None)
        self.assertIn("ramp corners -1.70 m, -1.70 m", self.run_audit("--all")[1])

    def test_point_without_rotation_faces_back(self):
        self.ground = lambda x, y: 0.1 * y   # the ramp of a tower that faces -y hangs lower
        self.scene(rotation=None, floor=-0.4)
        self.assertIn("ramp corners -1.19 m, -1.19 m", self.run_audit("--all")[1])

    def test_the_probes_stand_one_axle_out(self):
        self.ground = lambda x, y: -1.0 if 2.4 < abs(x) < 2.5 else 0.0
        self.scene()
        self.assertIn("ramp corners -2.20 m, -2.20 m", self.run_audit()[1])

    def test_a_tower_on_two_wall_levels_must_join_on_both(self):
        self.scene(walls=("level_1", "level_2"), flags=SIEGE | LEVEL_1)
        self.assertIn("NO JOIN castle: siege_tower_9m_spawner left: ramp corners no face, no face", self.run_audit()[1])

    def test_a_spawner_outside_the_siege_is_not_judged(self):
        self.scene(siege=False)
        self.assertIn("0 tower(s) computed", self.run_audit()[1])

    def test_scene_without_a_siege_level_is_skipped_by_name_and_alone_gives_exit_2(self):
        folder = self.scene(name="peace", scene_levels=("base", "level_1", "level_2", "other", "civilian"))
        code, out, _ = self.run_audit(folder)
        self.assertEqual(code, 2)
        self.assertIn("SKIPPED peace: it has siege towers and no siege level", out)
        self.scene(name="castle")
        code, out, _ = self.run_audit()
        self.assertEqual(code, 0)
        self.assertIn("1 tower(s) computed, 0 without a join, 0 that need a mesh under them, 0 problem(s), 1 scene(s) skipped", out)

    def test_a_level_has_the_bit_that_the_scene_gives_it(self):
        levels = (("base", 1), ("level_1", 2), ("level_2", 4), ("siege", 64), ("civilian", 128))
        self.scene(scene_levels=levels, flags=64 | LEVEL_1)
        self.assertIn("ramp corners -1.20 m, -1.20 m", self.run_audit("--all")[1])
        self.scene(scene_levels=levels, flags=SIEGE | LEVEL_1)
        self.assertIn("no face, no face", self.run_audit()[1])

    def test_another_script_cannot_name_the_path(self):
        self.scene(also='<script name="Other"><variables><variable name="PathEntityName" value="x"/>'
                        '<variable name="SideTag" value="right"/></variables></script>')
        self.assertIn("siege_tower_9m_spawner left", self.run_audit("--all")[1])

    def test_another_scene_folder(self):
        self.scene()
        self.assertIn("1 tower(s) computed", self.run_audit("--scenes", self.modules / "TAOM_Map/SceneObj")[1])
        self.assertEqual(self.run_audit("--scenes", self.modules / "absent")[0], 2)

    def test_a_wheel_with_no_place_is_exit_2(self):
        path = self.modules / audit.PREFABS
        path.write_text(path.read_text(encoding="utf-8").replace('<transform position="0, 2, 0.4"/>', ""), encoding="utf-8")
        self.scene()
        self.assertIn("cannot read the vanilla towers", self.run_audit()[2])

    def test_no_scene_is_exit_2(self):
        code, _, err = self.run_audit()
        self.assertEqual((code, "no scene found" in err), (2, True))

    def test_named_folder_is_the_only_one_read(self):
        self.scene(floor=5, name="bad")
        self.assertNotIn("bad", self.run_audit(self.scene(name="good"))[1])

    def test_join_limits_are_open(self):
        for gap, expected in [(-2.0, False), (-1.99, True), (0.0, True), (0.99, True), (1.0, False), (None, False)]:
            with self.subTest(gap):
                self.assertEqual(audit.joins([None, gap]), expected)

    def test_both_prefab_forms_give_the_outer_edge(self):
        for tag in (b"NMG9", b"NMG8"):
            with self.subTest(tag):
                corners = audit.entry_corners(scene_bin.read_navmesh_prefab(prefab_file(tag)))
                self.assertEqual(sorted(corners), [(-2.0, 6.0, -1.0), (2.0, 6.0, -1.0)])

    def test_a_ramp_longer_than_wide_is_joined_by_its_foot(self):
        mesh = scene_bin.Navmesh([(-1, 6, -1), (-1, 3, 0), (1, 3, 0), (1, 6, -1), (-1, 0, 0), (1, 0, 0)], 7,
                                 [scene_bin.Face((0, 1, 2, 3), (0, 1, 2, 3), 2, -1), scene_bin.Face((1, 4, 5, 2), (4, 5, 6, 1), 1, -1)])
        self.assertEqual(sorted(audit.entry_corners(mesh)), [(-1, 6, -1), (1, 6, -1)])

    def test_a_ramp_with_no_shared_side_is_joined_by_its_longest(self):
        mesh = scene_bin.Navmesh([(-1, 6, 0), (-1, 3, 0), (1, 3, 0), (1.5, 6, 0)], 4, [scene_bin.Face((0, 1, 2, 3), (0, 1, 2, 3), 2, -1)])
        self.assertEqual(sorted(audit.entry_corners(mesh)), [(1, 3, 0), (1.5, 6, 0)])

    def test_height_on_each_half_of_a_warped_quad(self):
        quad = [(0, 0, 0), (10, 0, 0), (10, 10, 10), (0, 10, 0)]
        for point, expected in [((7, 3), 3.0), ((3, 7), 3.0), ((8, 6), 6.0), ((2, 9), 2.0)]:
            with self.subTest(point):
                self.assertAlmostEqual(audit._height(point, quad), expected, 6)

    def test_a_face_in_the_join_range_wins_over_a_nearer_one_out_of_it(self):
        def floor(z, x=20):
            return [(-20, -20, z), (x, -20, z), (x, 20, z), (-20, 20, z)]
        frame = ((0, 0, 0), (1, 0, 0), (0, 1, 0), (0, 0, 1))
        self.assertEqual(audit.corner_gaps(frame, ((5, 5, 0),), [floor(-1.2), floor(1.9)]), [-1.9])
        self.assertEqual(audit.corner_gaps(frame, ((5, 5, 0),), [floor(0.5), floor(1.9)]), [-0.5])
        self.assertEqual(audit.corner_gaps(frame, ((5, 5, 0),), [floor(0.5, x=4)]), [None])

    def test_ground_frame_of_a_pitched_point_on_a_slope_in_both_directions(self):
        frame = ((0, 0, 5), (1, 0, 0), (0, 0.8, 0.6), (0, -0.6, 0.8))
        centre, _, _, up = audit.ground_frame(frame, ((2, 1.0), (-2, 1.0)), lambda x, y: 0.1 * x + 0.2 * y)
        for got, want in zip(centre, (0.0, -0.6, -0.12)):
            self.assertAlmostEqual(got, want, 6)
        self.assertAlmostEqual(up[0] / up[2], -0.1, 6)
        self.assertAlmostEqual(up[1] / up[2], -0.2, 6)

    def test_wheels_in_one_line_have_no_plane(self):
        with self.assertRaisesRegex(ValueError, "one line"):
            audit.ground_frame(((0, 0, 0), (1, 0, 0), (0, 1, 0), (0, 0, 1)), ((0, 1.0),), lambda x, y: 0.0)

    def test_blend_turns_half_way(self):
        def pitched(degrees, z):
            a = math.radians(degrees)
            return (0, 0, z), (1, 0, 0), (0, math.cos(a), math.sin(a)), (0, -math.sin(a), math.cos(a))
        origin, side, forward, up = audit.blend(pitched(0, 0), pitched(40, -1), 0.5)
        self.assertAlmostEqual(origin[2], -0.5, 6)
        self.assertAlmostEqual(math.degrees(math.asin(forward[2])), 20, 4)
        self.assertAlmostEqual(math.degrees(math.asin(-up[1])), 20, 4)
        self.assertAlmostEqual(side[0], 1.0, 6)

    def test_path_frame_takes_a_pitched_rotation(self):
        half = math.radians(30) / 2
        _, side, forward, up = audit.path_frame((0, 0, 0), (math.sin(half), 0, 0, math.cos(half)))
        self.assertAlmostEqual(side[0], -1.0, 6)
        self.assertAlmostEqual(math.degrees(math.asin(forward[2])), -30, 4)
        self.assertAlmostEqual(math.degrees(math.asin(up[1])), -30, 4)

    def test_tower_probes_hold_the_wheel_size(self):
        wheels = audit.read_towers(self.modules)["siege_tower_9m"].wheels
        for got, want in zip(wheels, ((2.0, 1.55), (-2.0, 1.55))):
            self.assertAlmostEqual(got[0], want[0], 6)
            self.assertAlmostEqual(got[1], want[1], 6)

    def test_path_frame_turns_half_round(self):
        half = math.radians(90) / 2
        _, side, forward, up = audit.path_frame((1, 2, 3), (0, 0, math.sin(half), math.cos(half)))
        for got, want in [(side, (0, -1, 0)), (forward, (1, 0, 0)), (up, (0, 0, 1))]:
            for a, b in zip(got, want):
                self.assertAlmostEqual(a, b, 6)

    def test_ground_frame_follows_a_slope(self):
        frame = audit.path_frame((0, 0, 9), (0, 0, 1, 0))
        centre, side, forward, up = audit.ground_frame(frame, ((2, 0.4), (-2, 0.4)), lambda x, y: 0.1 * y)
        self.assertAlmostEqual(centre[2], 0.0, 6)
        self.assertAlmostEqual(forward[2] / forward[1], 0.1, 6)
        self.assertAlmostEqual(sum(a * b for a, b in zip(forward, up)), 0.0, 6)


class InstalledTowerTests(unittest.TestCase):
    def test_vanilla_castle_towers_join(self):
        modules = game_modules(DEFAULT_GAME_ROOT)
        folder = modules / "SandBoxCore/SceneObj/empire_castle_b"
        if not folder.is_dir():
            self.skipTest("vanilla scenes not installed")
        rows = list(audit.scene_towers(folder, audit.read_towers(modules)))
        self.assertEqual(len(rows), 6)
        self.assertTrue(all(problem is None and lift is None and audit.joins(gaps) for _, _, gaps, problem, lift in rows), rows)


if __name__ == "__main__":
    unittest.main()
