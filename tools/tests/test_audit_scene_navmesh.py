#!/usr/bin/env python3
"""Contract tests for tools/audit_scene_navmesh.py.

Run:  python -m unittest tools.tests.test_audit_scene_navmesh
"""
import io
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import audit_scene_navmesh as asn  # noqa: E402
from tools.tests.test_scene_bin import face, navmesh_body, navmesh_file  # noqa: E402


def navmesh(groups=(1, 100, 2)):
    """A two-quad island (groups[0], groups[1]) and a lone triangle (groups[2])."""
    verts = [(0, 0, 1), (1, 0, 1), (1, 1, 1), (0, 1, 1), (2, 0, 1), (2, 1, 1), (10, 10, 5), (11, 10, 5), (10, 11, 5)]
    faces = [face((0, 1, 2, 3), (0, 1, 2, 3), group=groups[0]),
             face((1, 4, 5, 2), (4, 5, 6, 0), group=groups[1]),
             face((6, 7, 8), (7, 8, 9), group=groups[2])]
    return navmesh_file(navmesh_body(verts, 10, faces))


def xscene(*variables):
    rows = "".join(f'<variable name="{n}" value="{v}"/>' for n, v in variables)
    return f'<scene><entities><game_entity name="e"><scripts><script name="s"><variables>{rows}</variables></script></scripts></game_entity></entities></scene>'.encode()


def make_scene(root, name, nav=None, scene=None):
    d = Path(root, name)
    d.mkdir(parents=True)
    if nav is not None:
        (d / "navmesh.bin").write_bytes(nav)
    if scene is not None:
        (d / "scene.xscene").write_bytes(scene)
    return d


class ScriptedIdTests(unittest.TestCase):
    def test_reads_positive_navmesh_ids_by_variable_name(self):
        ids = asn.scripted_ids(xscene(("OnWallNavMeshId", 333), ("NavigationMeshIdToDisableOnOpen", 501),
                                      ("_underDebrisOutsideNavmeshID", 100), ("_overDebrisGenericNavmeshID", -1),
                                      ("NavMeshPrefabName", "ladder_nav"), ("DynamicNavmeshIdStart", 0),
                                      ("WaveCount", 333)))
        self.assertEqual(ids, {333: {"OnWallNavMeshId"}, 501: {"NavigationMeshIdToDisableOnOpen"},
                               100: {"_underDebrisOutsideNavmeshID"}})

    def test_same_id_under_two_names(self):
        ids = asn.scripted_ids(xscene(("NavigationMeshId", 7), ("OnWallNavMeshId", 7)))
        self.assertEqual(ids, {7: {"NavigationMeshId", "OnWallNavMeshId"}})


class AuditTests(unittest.TestCase):
    def test_small_islands_and_their_groups(self):
        with tempfile.TemporaryDirectory() as tmp:
            d = make_scene(tmp, "s", navmesh(), xscene(("OnWallNavMeshId", 100)))
            r = asn.audit_scene(d, small=2)
            self.assertEqual((r.faces, len(r.islands)), (3, 2))
            self.assertEqual([len(i.faces) for i in r.small], [1])
            self.assertEqual(r.small[0].groups, {2: 1})
            self.assertEqual([len(i.faces) for i in r.small_unscripted], [1])
            self.assertEqual(r.ids_without_faces, {})

    def test_island_with_a_scripted_group_is_not_unscripted(self):
        with tempfile.TemporaryDirectory() as tmp:
            d = make_scene(tmp, "s", navmesh(), xscene(("NavigationMeshId", 2)))
            r = asn.audit_scene(d, small=2)
            self.assertEqual(len(r.small), 1)
            self.assertEqual(r.small_unscripted, [])

    def test_the_largest_island_is_never_small(self):
        with tempfile.TemporaryDirectory() as tmp:
            d = make_scene(tmp, "s", navmesh(), xscene())
            r = asn.audit_scene(d, small=1000)
            self.assertEqual([len(i.faces) for i in r.small], [1])

    def test_script_id_with_no_face(self):
        with tempfile.TemporaryDirectory() as tmp:
            d = make_scene(tmp, "s", navmesh(), xscene(("OnWallNavMeshId", 333), ("NavigationMeshId", 100)))
            r = asn.audit_scene(d, small=2)
            self.assertEqual(r.ids_without_faces, {333: {"OnWallNavMeshId"}})

    def test_scene_without_xscene_still_gets_its_islands(self):
        with tempfile.TemporaryDirectory() as tmp:
            d = make_scene(tmp, "s", navmesh())
            r = asn.audit_scene(d, small=2)
            self.assertEqual(len(r.islands), 2)
            self.assertFalse(r.scripts_read)


class CliTests(unittest.TestCase):
    def run_main(self, *argv):
        out, err = io.StringIO(), io.StringIO()
        with redirect_stdout(out), redirect_stderr(err):
            code = asn.main(list(argv))
        return code, out.getvalue(), err.getvalue()

    def test_report_lines(self):
        with tempfile.TemporaryDirectory() as tmp:
            d = make_scene(tmp, "castle", navmesh(), xscene(("OnWallNavMeshId", 333)))
            code, out, _ = self.run_main(str(d), "--small", "2")
            self.assertEqual(code, 0)
            self.assertIn("castle: 3 faces, 2 islands, 1 under 2 faces (1 with no scripted group)", out)
            self.assertIn("1 face", out)
            self.assertIn("(10.3, 10.3, 5.0)", out)
            self.assertIn("group 2", out)
            self.assertIn("333 (OnWallNavMeshId)", out)

    def test_summary_drops_the_island_lines(self):
        with tempfile.TemporaryDirectory() as tmp:
            d = make_scene(tmp, "castle", navmesh(), xscene())
            code, out, _ = self.run_main(str(d), "--small", "2", "--summary")
            self.assertEqual(code, 0)
            self.assertIn("castle: 3 faces", out)
            self.assertNotIn("(10.3, 10.3, 5.0)", out)

    def test_a_navmesh_file_path_is_accepted(self):
        with tempfile.TemporaryDirectory() as tmp:
            d = make_scene(tmp, "castle", navmesh(), xscene())
            code, out, _ = self.run_main(str(d / "navmesh.bin"))
            self.assertEqual(code, 0)
            self.assertIn("castle: 3 faces", out)

    def test_scenes_root_walks_every_scene_with_a_navmesh(self):
        with tempfile.TemporaryDirectory() as tmp:
            make_scene(tmp, "a", navmesh(), xscene())
            make_scene(tmp, "b", navmesh(), xscene())
            make_scene(tmp, "interior_without_navmesh", None, xscene())
            code, out, _ = self.run_main("--scenes", tmp)
            self.assertEqual(code, 0)
            self.assertIn("a: 3 faces", out)
            self.assertIn("b: 3 faces", out)
            self.assertNotIn("interior_without_navmesh", out)

    def test_unreadable_navmesh_is_not_run_and_the_rest_is_still_read(self):
        with tempfile.TemporaryDirectory() as tmp:
            make_scene(tmp, "bad", b"RNM1" + bytes(30), xscene())
            make_scene(tmp, "good", navmesh(), xscene())
            code, out, err = self.run_main("--scenes", tmp)
            self.assertEqual(code, 2)
            self.assertIn("ERROR", err)
            self.assertIn("bad", err)
            self.assertIn("good: 3 faces", out)

    def test_no_scene_found_is_not_run(self):
        with tempfile.TemporaryDirectory() as tmp:
            code, _, err = self.run_main("--scenes", tmp)
            self.assertEqual(code, 2)
            self.assertIn("ERROR", err)

    def test_missing_path_is_not_run(self):
        code, _, err = self.run_main(os.path.join(tempfile.gettempdir(), "no_such_scene_folder_1643"))
        self.assertEqual(code, 2)
        self.assertIn("ERROR", err)


if __name__ == "__main__":
    unittest.main()
