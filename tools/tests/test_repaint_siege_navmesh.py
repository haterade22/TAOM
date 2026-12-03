"""Tests for tools/repaint_siege_navmesh.py: a small castle with two walls, written here, and the recipes against the installed scenes."""
import io
import struct
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
sys.path.insert(0, str(Path(__file__).resolve().parent))

import repaint_siege_navmesh as rep  # noqa: E402
import scene_bin  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_modules  # noqa: E402
from test_scene_bin import face, kit_file, navmesh_body  # noqa: E402

LEFT, RIGHT = (0.0, 0.0), (40.0, 0.0)
TOP = "_onSolidWallGenericNavmeshID"


def navmesh(*faces, joined=True, flags=16):
    """One 2 m square per (x, y, id), in this order. Each joins an own face with the id 1, as a wall top joins the wall walk, unless joined is False."""
    verts, out, n = [], [], len(faces)
    for k, (x, y, group) in enumerate(faces):
        verts += [(x - 1, y - 1, 0), (x + 1, y - 1, 0), (x + 1, y + 1, 0), (x - 1, y + 1, 0)]
        out.append(face(tuple(range(4 * k, 4 * k + 4)), tuple(range(4 * k, 4 * k + 4)), group=group, flags=flags))
    for k in range(n if joined else 0):
        out.append(face(tuple(range(4 * k, 4 * k + 4)), (4 * k, 4 * n + 3 * k, 4 * n + 3 * k + 1, 4 * n + 3 * k + 2), group=1, flags=flags))
    return kit_file(navmesh_body(verts, 7 * n, out))


def script(name, values):
    return f'<script name="{name}"><variables>' + "".join(f'<variable name="{k}" value="{v}" />' for k, v in values.items()) + "</variables></script>"


def wall(side, at, ids, child=True):
    own = {"SideTag": side, **ids}
    inner = f'<children><game_entity name="solid"><scripts>{script("WallSegment", {**own, "SideTag": ""})}</scripts></game_entity></children>' if child else ""
    return (f'<game_entity name="wall_{side}"><transform position="{at[0]:.3f}, {at[1]:.3f}, 0.000"/>'
            f'<scripts>{script("WallSegment", own)}</scripts>{inner}</game_entity>')


class RepaintTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.base = Path(temporary.name)
        self.folder = self.base / "SceneObj/castle"
        self.folder.mkdir(parents=True)

    def scene(self, faces, *entities, name="castle", **mesh):
        folder = self.base / "SceneObj" / name
        folder.mkdir(parents=True, exist_ok=True)
        self.count = len(faces)
        (folder / "navmesh.bin").write_bytes(navmesh(*faces, **mesh))
        # a comment with an entity, a closed entity and one with a child stand before the walls, to count
        text = ('<scene name="s"><levels><level name="siege" mask="16"/><level name="civilian" mask="32"/></levels><entities><!-- <game_entity name="old"><children> --><game_entity prefab="rock"/>'
                '<game_entity name="group"><children><game_entity prefab="rock"/></children></game_entity>' + "".join(entities) + "</entities></scene>")
        (folder / "scene.xscene").write_bytes(text.encode("utf-8"))
        return folder

    def groups(self, folder=None, nav=None):
        return [f.group for f in scene_bin.read_navmesh(nav or ((folder or self.folder) / "navmesh.bin").read_bytes()).faces][:self.count]

    def run_tool(self, *args, running=False):
        out, err = io.StringIO(), io.StringIO()
        with redirect_stdout(out), redirect_stderr(err), patch.object(rep, "game_or_kit_running", return_value=running):
            code = rep.main([*map(str, args)] if args and Path(str(args[0])).is_dir() else ["--scenes", str(self.base / "SceneObj"), *map(str, args)])
        return code, out.getvalue(), err.getvalue()

    def plain(self, **other):
        return self.scene([(0, 0, 122), (3, 0, 1), (40, 0, 222), (0, 5, 100)], wall("left", LEFT, {TOP: 122, "_overDebrisGenericNavmeshID": 100}),
                          wall("right", RIGHT, {TOP: 222, "_overDebrisGenericNavmeshID": -1}), **other)

    def test_wall_tops_get_the_ids_of_vanilla_on_faces_and_in_the_scripts_of_the_wall_and_its_children(self):
        folder = self.plain()
        before = (folder / "scene.xscene").read_bytes()
        plan, nav, scene = rep.repair(folder)
        self.assertEqual(self.groups(nav=nav), [251, 1, 351, 100])
        self.assertEqual(scene, before.replace(b'value="122"', b'value="251"').replace(b'value="222"', b'value="351"'))
        self.assertEqual(scene.count(b'value="251"'), 2)
        self.assertEqual(plan.notes, ["TOP   left wall: 122 -> 251 on 1 face(s)", "TOP   right wall: 222 -> 351 on 1 face(s)"])

    def test_a_middle_wall_takes_the_left_id(self):
        folder = self.scene([(0, 0, 122)], wall("middle", LEFT, {TOP: 122}))
        self.assertEqual(self.groups(nav=rep.repair(folder)[1]), [251])

    def test_a_top_that_ends_in_1_and_a_wall_with_no_painted_face_stay(self):
        for faces, ids in [([(0, 0, 391)], {TOP: 391}), ([(0, 0, 1)], {TOP: 122}), ([(21, 0, 122)], {TOP: 122})]:
            with self.subTest(ids):
                plan, nav, scene = rep.repair(self.scene(faces, wall("left", LEFT, ids)))
                self.assertEqual((plan.notes, nav, scene), ([], (self.folder / "navmesh.bin").read_bytes(), (self.folder / "scene.xscene").read_bytes()))

    def test_what_is_not_certain_is_refused(self):
        ladder = lambda v: f'<game_entity name="l"><scripts>{script("SiegeLadderSpawner", {"OnWallNavMeshId": v})}</scripts></game_entity>'  # noqa: E731
        one = wall("left", LEFT, {TOP: 122})
        for text, faces, entities in [
                ("SiegeLadderSpawner.OnWallNavMeshId also names 122 or 251", [(0, 0, 122)], [one, ladder(122)]),
                ("SiegeLadderSpawner.OnWallNavMeshId also names 122 or 251", [(0, 0, 122)], [one, ladder(251)]),
                ("faces already have 251", [(0, 0, 122), (9, 0, 251)], [one]),
                ("a face with 122 lies 21 m from the left", [(0, 0, 122), (21, 0, 122)], [one]),
                ("uses 122 for its top and for its breach", [(0, 0, 122)], [wall("left", LEFT, {TOP: 122, "_overDebrisGenericNavmeshID": 122})]),
                ("names 0, the id of ordinary ground", [(0, 0, 100)], [wall("left", LEFT, {TOP: 0, "_overDebrisGenericNavmeshID": 100})]),
                ("faces near the left wall have 777, and no script names it", [(5, 0, 777)], [one]),
                ("a face with 100 lies 60 m from the left wall", [(0, 0, 100), (60, 0, 100)], [wall("left", LEFT, {"_overDebrisGenericNavmeshID": 100})]),
                ("names 122 for its top, and no face of the siege level has it", [(0, 0, 100)], [wall("left", LEFT, {TOP: 122, "_overDebrisGenericNavmeshID": 100})]),
                ("the right wall also names 122 or 251", [(0, 0, 122)], [one, wall("right", RIGHT, {TOP: 251})]),
                ("share some of their ids", [(0, 0, 351), (40, 0, 351)], [wall("left", LEFT, {TOP: 351}), wall("right", RIGHT, {TOP: 351, "_overDebrisGenericNavmeshID": 361})]),
                ("does not know how to split", [(0, 0, 500), (40, 0, 500)], [wall("left", LEFT, {TOP: 500}), wall("right", RIGHT, {TOP: 500})]),
                ("only one of the two walls has a face with 351", [(0, 0, 351)], [wall("left", LEFT, {TOP: 351}), wall("right", RIGHT, {TOP: 351})]),
                ("a face with 351 lies 30 m from the right wall", [(0, 0, 351), (70, 0, 351)], [wall("left", LEFT, {TOP: 351}), wall("right", RIGHT, {TOP: 351})])]:
            with self.subTest(text):
                with self.assertRaisesRegex(rep.Refused, text):
                    rep.repair(self.scene(faces, *entities))

    def test_a_top_beside_which_nothing_is_inside_is_refused(self):
        folder = self.scene([(0, 0, 122)], wall("left", LEFT, {TOP: 122}), joined=False)
        with self.assertRaisesRegex(rep.Refused, "no face beside the top of the left wall counts as inside"):
            rep.repair(folder)

    def test_a_top_that_is_painted_in_the_peace_level_only_is_refused(self):
        folder = self.scene([(0, 0, 122)], wall("left", LEFT, {TOP: 122}), flags=32)
        with self.assertRaisesRegex(rep.Refused, "no face of the siege level has it"):
            rep.repair(folder)

    def test_a_wall_without_a_place_is_refused(self):
        for place in ('<transform position="0, 0"/>', '<transform position="nan, 0, 0"/>', "<transform/>", ""):
            with self.subTest(place):
                folder = self.scene([(0, 0, 122)], wall("left", LEFT, {TOP: 122}).replace('<transform position="0.000, 0.000, 0.000"/>', place))
                with self.assertRaisesRegex(rep.Refused, "the left wall has no place"):
                    rep.repair(folder)

    def test_one_new_file_of_the_two_is_refused_in_both_orders(self):
        folder = self.plain()
        _, nav, scene = rep.repair(folder)
        for name, data in (("navmesh.bin", nav), ("scene.xscene", scene)):
            with self.subTest(name):
                old = (folder / name).read_bytes()
                (folder / name).write_bytes(data)
                self.assertEqual(self.run_tool("--check")[0], 1)
                (folder / name).write_bytes(old)

    def test_one_new_file_of_the_two_is_refused_where_walls_shared_ids_and_where_only_the_top_is_painted(self):
        both, hundred = {TOP: 351, "_overDebrisGenericNavmeshID": 361}, {"_overDebrisGenericNavmeshID": 100}
        for name, faces, walls in [("3xx", [(0, 0, 351), (40, 0, 351), (2, 5, 361), (41, 5, 361)], [wall("left", LEFT, both), wall("right", RIGHT, both)]),
                                   ("100", [(0, 0, 100), (40, 0, 100)], [wall("left", LEFT, hundred), wall("right", RIGHT, hundred)]),
                                   ("top", [(0, 0, 122)], [wall("left", LEFT, {TOP: 122})])]:
            folder = self.scene(faces, *walls)
            _, nav, scene = rep.repair(folder)
            old = {n: (folder / n).read_bytes() for n in ("navmesh.bin", "scene.xscene")}
            for file, data in (("navmesh.bin", nav), ("scene.xscene", scene)):
                with self.subTest(case=name, new=file):
                    (folder / file).write_bytes(data)
                    code, out, _ = self.run_tool("--check")
                    self.assertEqual(code, 1, out)
                    (folder / file).write_bytes(old[file])
            (folder / "navmesh.bin").write_bytes(nav)
            (folder / "scene.xscene").write_bytes(scene)
            with self.subTest(case=name, new="both"):
                self.assertEqual(self.run_tool("--check")[0], 0)

    def test_a_writer_that_changes_something_else_is_caught_by_the_read_back(self):
        folder = self.plain()
        real_nav, real_scene = scene_bin.regroup, rep.rewrite_scene
        for text, target, name, broken in [
                ("navmesh.bin does not read back", scene_bin, "regroup", lambda data, new, flags: real_nav(data, {**new, 1: 5}, flags)),
                ("navmesh.bin does not read back", scene_bin, "regroup", lambda data, new, flags: real_nav(data, new, {1: 48})),
                ("value.s. of scene.xscene changed and", rep, "rewrite_scene", lambda data, plan: real_scene(data, plan).replace(b'prefab="rock"', b'prefab="sock"', 1)),
                ("reads back as '122', not '251'", rep, "rewrite_scene", lambda data, plan: data),
                ("has other nodes", rep, "rewrite_scene", lambda data, plan: real_scene(data, plan).replace(b"<entities>", b"<entities><game_entity/>", 1))]:
            with self.subTest(text), patch.object(target, name, broken), self.assertRaisesRegex(rep.Refused, text):
                rep.repair(folder)

    def test_a_disk_that_is_full_before_anything_is_in_place_leaves_the_old_files_untouched(self):
        folder = self.plain()
        old = {p.name: (p.read_bytes(), p.stat().st_mtime_ns) for p in folder.iterdir()}
        real = Path.write_bytes

        def full(path, data):
            if path.name == "scene.xscene.new":
                raise OSError("no space")
            return real(path, data)
        with patch.object(Path, "write_bytes", full):
            self.assertEqual(self.run_tool("--apply", "--backup", self.base / "backup")[0], 1)
        self.assertEqual({p.name: (p.read_bytes(), p.stat().st_mtime_ns) for p in folder.iterdir()}, old)

    def test_a_write_that_fails_half_way_brings_the_old_files_back(self):
        folder = self.plain()
        old = {n: (folder / n).read_bytes() for n in ("navmesh.bin", "scene.xscene")}
        real, calls = rep.os.replace, []

        def second_fails(a, b):
            calls.append(b)
            if len(calls) == 2:
                raise PermissionError("locked")
            real(a, b)
        with patch.object(rep.os, "replace", second_fails):
            code, out, _ = self.run_tool("--apply", "--backup", self.base / "backup")
        self.assertEqual((code, {p.name: p.read_bytes() for p in folder.iterdir()}), (1, old))
        self.assertIn("REFUSED castle: locked", out)

    def test_walls_that_share_ids_get_their_own_by_distance(self):
        ids = {TOP: 351, "_overDebrisGenericNavmeshID": 361}
        folder = self.scene([(0, 0, 351), (40, 0, 351), (2, 5, 361), (41, 5, 361)], wall("left", LEFT, ids), wall("right", RIGHT, ids))
        plan, nav, scene = rep.repair(folder)
        self.assertEqual(self.groups(nav=nav), [251, 351, 261, 361])
        left, right = [e for e in ET.fromstring(scene).findall("./entities/game_entity") if (e.get("name") or "").startswith("wall")]
        values = lambda e: [v.get("value") for v in e.iter("variable") if v.get("name") != "SideTag"]  # noqa: E731
        self.assertEqual((values(left), values(right)), (["251", "261"] * 2, ["351", "361"] * 2))
        self.assertIn("SPLIT left wall: 351 -> 251 on 1 of 2 face(s)", plan.notes)

    def test_two_walls_with_100_for_everything_the_right_one_gets_200(self):
        ids = {"_overDebrisGenericNavmeshID": 100, "_underDebrisGenericNavmeshID": 100}
        folder = self.scene([(0, 0, 100), (40, 0, 100)], wall("left", LEFT, ids), wall("right", RIGHT, ids))
        _, nav, scene = rep.repair(folder)
        self.assertEqual((self.groups(nav=nav), scene.count(b'value="200"'), scene.count(b'value="100"')), ([100, 200], 4, 4))

    def test_dry_run_writes_nothing_and_apply_writes_both_files_with_a_backup(self):
        folder = self.plain()
        old = {n: (folder / n).read_bytes() for n in ("navmesh.bin", "scene.xscene")}
        code, out, _ = self.run_tool()
        self.assertEqual((code, {n: (folder / n).read_bytes() for n in old}), (0, old))
        self.assertIn("1 scene(s) judged, 1 to repair (dry run), 0 refused.", out)
        code, out, _ = self.run_tool("--apply", "--backup", self.base / "backup")
        self.assertEqual((code, self.groups()), (0, [251, 1, 351, 100]))
        self.assertIn("1 scene(s) judged, 1 repaired, 0 refused.", out)
        self.assertEqual({n: (self.base / "backup/castle" / f"{n}.bak").read_bytes() for n in old}, old)
        self.assertIn("1 scene(s) judged, 0 to repair", self.run_tool()[1])

    def test_apply_is_refused_without_a_backup_folder_or_while_the_game_runs(self):
        folder = self.plain()
        old = (folder / "navmesh.bin").read_bytes()
        for args, running in [(["--apply"], False), (["--apply", "--backup", self.base / "b"], True), (["--apply", "--check", "--backup", self.base / "b"], False)]:
            with self.subTest(args=args, running=running):
                self.assertEqual(self.run_tool(*args, running=running)[0], 2)
                self.assertEqual((folder / "navmesh.bin").read_bytes(), old)

    def test_a_refused_scene_is_exit_1_and_the_others_are_repaired(self):
        self.plain(name="good")
        bad = self.scene([(0, 0, 122), (9, 0, 251)], wall("left", LEFT, {TOP: 122}), name="bad")
        old = (bad / "navmesh.bin").read_bytes()
        code, out, _ = self.run_tool("--apply", "--backup", self.base / "backup")
        self.assertEqual(code, 1)
        self.assertIn("REFUSED bad: faces already have 251", out)
        self.assertEqual(((bad / "navmesh.bin").read_bytes(), self.groups(self.base / "SceneObj/good")[0]), (old, 251))

    def test_check_fails_while_a_scene_is_to_be_repaired_and_takes_a_file_of_the_scene(self):
        folder = self.plain()
        for name in ("scene.xscene", "navmesh.bin"):
            with self.subTest(name):
                out = io.StringIO()
                with redirect_stdout(out):
                    self.assertEqual(rep.main(["--check", str(folder / name)]), 1)
                self.assertIn("1 scene(s) judged, 1 to repair", out.getvalue())
        self.run_tool("--apply", "--backup", self.base / "backup")
        self.assertEqual(self.run_tool("--check")[0], 0)

    def test_no_scene_is_exit_2(self):
        self.assertEqual(self.run_tool("--scenes", self.base / "absent")[0], 2)
        folder = self.plain()
        (folder / "scene.xscene").write_text("<scene><entities/></scene>", encoding="utf-8")
        self.assertEqual(self.run_tool()[0], 2)

    def test_a_named_scene_that_is_not_there_is_exit_2_and_one_without_a_navmesh_is_named(self):
        folder = self.plain()
        self.plain(name="town")
        err = io.StringIO()
        with redirect_stderr(err):
            self.assertEqual([rep.main(["--check", str(self.base / p)]) for p in ("no", "no/navmesh.bin")], [2, 2])
            (folder / "navmesh.bin").unlink()
            self.assertEqual(rep.main(["--check", str(folder)]), 2)
        code, out, _ = self.run_tool()
        self.assertIn("NOTE castle: it has walls or gates and no navmesh.bin, so it is not judged", out)
        self.assertIn("1 scene(s) judged", out)

    def test_a_named_scene_without_walls_is_no_fault_and_a_folder_name_may_have_a_dot(self):
        folder = self.scene([(0, 0, 1)], '<game_entity prefab="x"/>', name="village.1")
        for path in (folder, folder / "scene.xscene"):
            with self.subTest(path.name), redirect_stdout(io.StringIO()):
                self.assertEqual(rep.main(["--check", str(path)]), 0)

    def test_a_scene_without_a_siege_level_is_left_alone(self):
        folder = self.plain()
        path = folder / "scene.xscene"
        path.write_bytes(path.read_bytes().replace(b'<level name="siege" mask="16"/>', b""))
        self.assertEqual(rep.repair(folder)[0].notes, [])

    def recipe_scene(self):
        gate = '<game_entity prefab="gate"><transform position="5.000, 9.000, 0.000"/><scripts><script name="Other"/></scripts></game_entity>'
        named = f'<game_entity prefab="gate"><transform position="6.000, 9.000, 0.000"/><scripts>{script("CastleGate", {"NavigationMeshId": 315})}</scripts></game_entity>'
        return self.scene([(0, 0, 1), (0, 5, 351), (40, 0, 351), (100, 0, 351)], gate, named)

    RECIPE = {"castle": {"faces": [(1, 521, (0,))], "tops": (351, [(0, 0, 15.0, 251), (40, 0, 15.0, 351)]),
                         "scripts": {"6.000, 9.000, 0.000": {("CastleGate", "NavigationMeshId"): ("315", "301")}},
                         "gates": {"5.000, 9.000, 0.000": rep._gate("521", "-1")}}}

    def test_a_recipe_paints_faces_tops_and_scripts_and_puts_a_gate_script_in(self):
        _, nav, scene = rep.repair(self.recipe_scene(), self.RECIPE)
        self.assertEqual(self.groups(nav=nav), [521, 251, 351, 1])
        gate, named = [e for e in ET.fromstring(scene).findall("./entities/game_entity") if e.get("prefab") == "gate"]
        self.assertEqual([s.get("name") for s in gate.findall("./scripts/script")], ["CastleGate", "Other"])
        self.assertEqual({v.get("name"): v.get("value") for v in gate.iter("variable")}, {"NavigationMeshId": "521", "NavigationMeshIdToDisableOnOpen": "-1"})
        self.assertEqual([v.get("value") for v in named.iter("variable")], ["301"])

    def test_a_recipe_fills_a_yard_paints_a_level_and_drops_a_face(self):
        """Faces in a row that share edges: start 0, 0, a stop, 0 behind it; then one with the id 2 in the siege level and one in both levels."""
        verts = [(x, y, 0) for x in range(8) for y in (0, 1)]
        row = lambda k, group, flags=16: face((2 * k, 2 * k + 2, 2 * k + 3, 2 * k + 1), (3 * k, 3 * k + 1, 3 * k + 3, 3 * k + 2), group=group, flags=flags)  # noqa: E731
        folder = self.scene([], '<game_entity prefab="x"/>')
        (folder / "navmesh.bin").write_bytes(kit_file(navmesh_body(verts, 30, [row(0, 0), row(1, 0), row(2, 333), row(3, 0), row(4, 2), row(5, 2, 48), row(6, 5)])))
        recipe = {"castle": {"faces": [(5, 462, (6,))], "fill": (0, 0, 1, (333,)), "siege": (2, 1), "drop": (3,)}}
        _, nav, _ = rep.repair(folder, recipe)
        self.assertEqual([(f.group, f.flags) for f in scene_bin.read_navmesh(nav).faces], [(1, 16), (1, 16), (333, 16), (0, 0), (1, 16), (2, 48), (462, 16)])
        for text, change in [("face 2 does not have the id 0", {"fill": (2, 0, 1, ())}), ("face 9 is not in the siege level", {"drop": (9,)})]:
            with self.subTest(text), self.assertRaisesRegex(rep.Refused, text):
                rep.repair(folder, {"castle": {**recipe["castle"], **change}})

    def test_a_recipe_that_is_done_does_nothing(self):
        folder = self.recipe_scene()
        _, nav, scene = rep.repair(folder, self.RECIPE)
        (folder / "navmesh.bin").write_bytes(nav)
        (folder / "scene.xscene").write_bytes(scene)
        plan, nav2, scene2 = rep.repair(folder, self.RECIPE)
        self.assertEqual((plan.notes, nav2, scene2), ([], nav, scene))

    def test_a_recipe_of_plain_ground_only_is_done_by_its_faces(self):
        folder, recipe = self.scene([(0, 0, 0), (5, 0, 0)], '<game_entity prefab="x"/>'), {"castle": {"faces": [(0, 1, (0, 1))]}}
        _, nav, _ = rep.repair(folder, recipe)
        self.assertEqual(self.groups(nav=nav), [1, 1])
        (folder / "navmesh.bin").write_bytes(nav)
        self.assertEqual(rep.repair(folder, recipe)[0].notes, [])

    def test_a_recipe_that_is_done_stays_done_when_the_kit_numbers_the_faces_anew(self):
        folder = self.recipe_scene()
        _, _, scene = rep.repair(folder, self.RECIPE)
        (folder / "scene.xscene").write_bytes(scene)
        (folder / "navmesh.bin").write_bytes(navmesh((100, 0, 1), (0, 5, 251), (0, 0, 521), (40, 0, 351)))
        self.assertEqual(rep.repair(folder, self.RECIPE)[0].notes, [])

    def test_a_recipe_refuses_a_scene_that_has_changed(self):
        good = self.RECIPE["castle"]
        for text, change in [("face 0 does not have the id 2", {"faces": [(2, 521, (0,))]}), ("face 9 does not have", {"faces": [(1, 521, (9,))]}),
                             ("faces already have 351", {"faces": [(1, 351, (0,))], "tops": None}),
                             ("0 top-level entities match '7", {"gates": {"7.000, 9.000, 0.000": b""}}),
                             ("is '315', not '316'", {"scripts": {"6.000, 9.000, 0.000": {("CastleGate", "NavigationMeshId"): ("316", "301")}}}),
                             ("has another form now", {"gates": {"6.000, 9.000, 0.000": rep._gate("521", "-1")}})]:
            with self.subTest(text):
                recipe = {k: v for k, v in {**good, **change}.items() if v is not None}
                with self.assertRaisesRegex(rep.Refused, text):
                    rep.repair(self.recipe_scene(), {"castle": recipe})

    def test_a_file_that_the_kit_did_not_pack_is_refused(self):
        folder = self.plain()
        data = (folder / "navmesh.bin").read_bytes()
        (folder / "navmesh.bin").write_bytes(data[:4] + struct.pack("<I", len(data) - 7) + data[4 + 4:] + b"\0")
        self.assertEqual(self.run_tool()[0], 1)


class InstalledSceneTests(unittest.TestCase):
    def test_every_recipe_fits_its_scene_or_is_done(self):
        scenes = game_modules(DEFAULT_GAME_ROOT) / "TAOM_Map/SceneObj"
        if not scenes.is_dir():
            self.skipTest("TAOM_Map is not installed")
        for name in rep.RECIPES:
            with self.subTest(name):
                if not (scenes / name / "navmesh.bin").is_file():
                    self.skipTest(f"{name} is not installed")
                rep.repair(scenes / name)


if __name__ == "__main__":
    unittest.main()
