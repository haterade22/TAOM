#!/usr/bin/env python3
"""Contract tests for tools/audit_fbx_skin.py (#1679).

Run:  python -m unittest tools.tests.test_audit_fbx_skin

The FBX files are written here, record by record, from the binary layout the tool's docstring
names, so the reader is not tested against itself. No Blender and no game install.
"""
import io
import os
import struct
import sys
import tempfile
import unittest
import zlib
from contextlib import redirect_stdout
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import audit_fbx_skin as afs  # noqa: E402
from tools.tests.test_tpac_write_mesh import IDENTITY, rest, skeleton_package  # noqa: E402


def prop(value, packed=False) -> bytes:
    if isinstance(value, bytes):
        return b"S" + struct.pack("<I", len(value)) + value
    if isinstance(value, int):
        return b"L" + struct.pack("<q", value)
    kind, fmt = ("i", "i") if all(isinstance(v, int) for v in value) else ("d", "d")
    raw = struct.pack("<%d%s" % (len(value), fmt), *value)
    stored = zlib.compress(raw) if packed else raw
    return kind.encode() + struct.pack("<III", len(value), 1 if packed else 0, len(stored)) + stored


def records(nodes, base: int, wide: bool, packed: bool) -> bytes:
    """Node records laid out from file offset `base`; each node is (name, [properties], [child nodes])."""
    head = "<QQQB" if wide else "<IIIB"
    size = struct.calcsize(head)
    out = b""
    for name, props, kids in nodes:
        encoded = b"".join(prop(p, packed) for p in props)
        start = base + len(out)
        children = b""
        if kids:
            children = records(kids, start + size + len(name) + len(encoded), wide, packed) + bytes(size)
        end = start + size + len(name) + len(encoded) + len(children)
        out += struct.pack(head, end, len(props), len(encoded), len(name)) + name.encode() + encoded + children
    return out


def fbx(meshes, *, wide=False, packed=False, geometry_names=None) -> bytes:
    """A binary FBX with one skinned geometry for each (mesh name, {point: {bone: weight}}). A weight may be a
    list: the point is then listed that many times in the bone's cluster."""
    objects, links = [], []
    next_id = [1000]

    def new():
        next_id[0] += 1
        return next_id[0]

    bone_ids: dict = {}
    for g, (mesh, points) in enumerate(meshes):
        model, geometry, skin = new(), new(), new()
        objects.append(("Model", [model, mesh.encode() + b"\x00\x01Model", b"Mesh"], []))
        objects.append(("Geometry", [geometry, ((geometry_names or {}).get(mesh, "Geo%d" % g)).encode() + b"\x00\x01Geometry", b"Mesh"], []))
        links.append(("C", [b"OO", geometry, model], []))
        if not points:
            continue
        objects.append(("Deformer", [skin, b"Skin\x00\x01Deformer", b"Skin"], []))
        links.append(("C", [b"OO", skin, geometry], []))
        for bone in sorted({b for weights in points.values() for b in weights}):
            if bone not in bone_ids:
                bone_ids[bone] = new()
                objects.append(("Model", [bone_ids[bone], bone.encode() + b"\x00\x01Model", b"LimbNode"], []))
            cluster = new()
            indexes, weights = [], []
            for point, by_bone in sorted(points.items()):
                for w in (by_bone[bone] if isinstance(by_bone.get(bone), list) else [by_bone[bone]] if bone in by_bone else []):
                    indexes.append(point)
                    weights.append(float(w))
            objects.append(("Deformer", [cluster, bone.encode() + b"\x00\x01SubDeformer", b"Cluster"],
                            [("Indexes", [tuple(indexes)], []), ("Weights", [tuple(weights)], [])]))
            links.append(("C", [b"OO", cluster, skin], []))
            links.append(("C", [b"OO", bone_ids[bone], cluster], []))
    version = 7500 if wide else 7400
    head = afs.MAGIC + b"\x1a\x00" + struct.pack("<I", version)
    body = records([("FBXHeaderExtension", [], []), ("Objects", [], objects), ("Connections", [], links)], len(head), wide, packed)
    return head + body + bytes(struct.calcsize("<QQQB" if wide else "<IIIB"))


CLEAN = {0: {"arm": 0.75, "hand": 0.25}, 1: {"arm": 1.0}, 2: {"hand": 0.6, "arm": 0.4}}


class ReaderTests(unittest.TestCase):
    def test_bones_and_weights_come_back_per_point_under_the_meshs_own_name(self):
        skins = afs.read_skins(fbx([("SK_Bracer", CLEAN)], geometry_names={"SK_Bracer": "Mesh.001"}))
        self.assertEqual([m.name for m in skins], ["SK_Bracer"])
        self.assertEqual(skins[0].points, {0: {"arm": 0.75, "hand": 0.25}, 1: {"arm": 1.0}, 2: {"hand": 0.6, "arm": 0.4}})
        self.assertEqual(skins[0].most_influences, 2)
        self.assertEqual(skins[0].sums, (1.0, 1.0))

    def test_wide_headers_and_packed_arrays_read_the_same(self):
        want = afs.read_skins(fbx([("SK_Bracer", CLEAN)]))[0].points
        for wide, packed in ((True, False), (False, True), (True, True)):
            with self.subTest(wide=wide, packed=packed):
                self.assertEqual(afs.read_skins(fbx([("SK_Bracer", CLEAN)], wide=wide, packed=packed))[0].points, want)

    def test_a_point_listed_twice_in_one_cluster_adds_up(self):
        skins = afs.read_skins(fbx([("SK_A", {0: {"arm": [0.5, 0.25], "hand": 0.25}})]))
        self.assertEqual(skins[0].points[0], {"arm": 0.75, "hand": 0.25})

    def test_two_meshes_keep_their_own_points_and_a_mesh_without_skin_is_not_listed(self):
        skins = afs.read_skins(fbx([("SK_B", {0: {"arm": 1.0}}), ("SK_A", {0: {"hand": 1.0}, 1: {"hand": 1.0}}), ("SK_Static", {})]))
        self.assertEqual([(m.name, len(m.points)) for m in skins], [("SK_A", 2), ("SK_B", 1)])

    def test_files_that_are_not_binary_fbx_are_refused(self):
        good = fbx([("SK_A", CLEAN)])
        for what, data in (("ascii", b"; FBX 7.4.0 project file\n"), ("empty", b""), ("header only", good[:27]),
                           ("cut in a node", good[:120]), ("cut in an array", good[:-40])):
            with self.subTest(what), self.assertRaises(afs.FbxError):
                afs.read_skins(data)


class JudgeTests(unittest.TestCase):
    def judge(self, points, **kw):
        mesh = afs.read_skins(fbx([("SK_A", points)]))[0]
        kinds, numbers = afs.judge(mesh, kw.get("tolerance", 0.01), kw.get("most", 4), kw.get("min_weight", 0.0), kw.get("skeleton"))
        return kinds, numbers

    def test_a_clean_mesh_has_no_verdict(self):
        self.assertEqual(self.judge(CLEAN)[0], [])

    def test_sums_are_judged_against_the_tolerance_on_both_sides(self):
        self.assertEqual(self.judge({0: {"arm": 0.5, "hand": 0.492}})[0], [])                 # 0.992: the Kit keeps such a file
        self.assertEqual(self.judge({0: {"arm": 0.5, "hand": 0.48}})[0], ["SUMS"])
        self.assertEqual(self.judge({0: {"arm": 0.9, "hand": 0.7}})[0], ["SUMS"])
        kinds, n = self.judge({0: {"arm": 0.3}, 1: {"arm": 1.0}, 2: {"arm": 1.6}})
        self.assertEqual((kinds, n["off"], round(n["low"], 3), round(n["high"], 3)), (["SUMS"], 2, 0.3, 1.6))

    def test_more_bones_than_the_engine_skins_is_a_verdict(self):
        five = {0: {"a": 0.2, "b": 0.2, "c": 0.2, "d": 0.2, "e": 0.2}}
        kinds, n = self.judge(five)
        self.assertEqual((kinds, n["most"], n["over"]), (["INFLUENCES"], 5, 1))
        self.assertEqual(self.judge({0: {"a": 0.25, "b": 0.25, "c": 0.25, "d": 0.25}})[0], [])
        self.assertEqual(self.judge(five, most=5)[0], [])

    def test_min_weight_leaves_a_trace_influence_out_of_the_count_and_in_the_sum(self):
        trace = {0: {"a": 0.25, "b": 0.25, "c": 0.25, "d": 0.2495, "e": 0.0005}}
        self.assertEqual(self.judge(trace)[0], ["INFLUENCES"])
        kinds, n = self.judge(trace, min_weight=0.001)
        self.assertEqual((kinds, n["most"], n["off"]), ([], 4, 0))
        self.assertEqual(self.judge({0: {"a": 0.25, "b": 0.25, "c": 0.25, "d": 0.24, "e": 0.01}}, min_weight=0.001)[0], ["INFLUENCES"])

    def test_a_bone_the_skeleton_lacks_is_a_verdict_and_names_pair_without_regard_to_case(self):
        kinds, n = self.judge({0: {"Arm": 0.5, "extra_bone": 0.5}}, skeleton={"arm", "hand"})
        self.assertEqual((kinds, n["foreign"]), (["BONES"], ["extra_bone"]))
        self.assertEqual(self.judge({0: {"ARM": 0.5, "Hand": 0.5}}, skeleton={"arm", "hand"})[0], [])
        self.assertEqual(self.judge({0: {"arm": 0.5, "extra_bone": 0.5}})[0], [])              # no skeleton named: not judged

    def test_the_verdicts_combine(self):
        self.assertEqual(self.judge({0: {"a": 0.5, "b": 0.5, "c": 0.5, "d": 0.5, "e": 0.5}}, skeleton={"a"})[0],
                         ["SUMS", "INFLUENCES", "BONES"])


class CommandTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)

    def write(self, name, data) -> Path:
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)
        return path

    def run_audit(self, *args):
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = afs.main([str(a) for a in args])
        return code, buf.getvalue()

    def test_a_clean_file_passes_and_an_unclean_one_fails_with_its_numbers(self):
        clean = self.write("clean.fbx", fbx([("SK_A", CLEAN)]))
        code, out = self.run_audit(clean)
        self.assertEqual(code, 0, out)
        self.assertIn("CLEAN", out)
        bad = self.write("bad.fbx", fbx([("SK_B", {0: {"arm": 0.3}, 1: {"a": 0.2, "b": 0.2, "c": 0.2, "d": 0.2, "e": 0.2}})]))
        code, out = self.run_audit(bad)
        self.assertEqual(code, 1)
        self.assertIn("SUMS+INFLUENCES", out)
        self.assertIn("sums 0.300 to 1.000 (1 off)", out)
        self.assertIn("not-clean=1", out)

    def test_a_folder_is_searched_and_quiet_prints_only_what_is_not_clean(self):
        self.write("set/a.fbx", fbx([("SK_Clean", CLEAN)]))
        self.write("set/deep/b.FBX", fbx([("SK_Bad", {0: {"arm": 0.5}})]))
        code, out = self.run_audit(self.root, "--quiet")
        self.assertEqual(code, 1)
        self.assertIn("SK_Bad", out)
        self.assertNotIn("SK_Clean", out)
        self.assertIn("files=2 not-read=0 skinned-meshes=2 not-clean=1", out)

    def test_a_file_that_is_not_read_fails_the_run_and_is_named(self):
        self.write("clean.fbx", fbx([("SK_A", CLEAN)]))
        self.write("ascii.fbx", b"; FBX 7.4.0 project file\n")
        code, out = self.run_audit(self.root)
        self.assertEqual(code, 1)
        self.assertIn("NOT READ", out)
        self.assertIn("ascii.fbx", out)

    def test_a_run_that_read_no_skinned_mesh_fails(self):
        self.write("static.fbx", fbx([("SK_Static", {})]))
        code, out = self.run_audit(self.root)
        self.assertEqual(code, 1)
        self.assertIn("nothing checked", out)
        empty = self.root / "empty"
        empty.mkdir()
        self.assertEqual(self.run_audit(empty)[0], 1)
        self.assertEqual(self.run_audit(self.root / "absent.fbx")[0], 1)

    def test_a_named_skeleton_judges_the_bones(self):
        skeleton = self.root / "skel.tpac"
        skeleton_package(skeleton, "test_skeleton", [("arm", -1, rest(IDENTITY, (0, 0, 1))), ("hand", 0, rest(IDENTITY, (1, 0, 0)))])
        good = self.write("good.fbx", fbx([("SK_A", CLEAN)]))
        bad = self.write("bad.fbx", fbx([("SK_B", {0: {"arm": 0.5, "tail": 0.5}})]))
        self.assertEqual(self.run_audit(good, "--skeleton-tpac", skeleton, "--skeleton", "test_skeleton")[0], 0)
        code, out = self.run_audit(bad, "--skeleton-tpac", skeleton, "--skeleton", "test_skeleton")
        self.assertEqual(code, 1)
        self.assertIn("BONES", out)
        self.assertIn("tail", out)
        self.assertEqual(self.run_audit(good, "--skeleton", "test_skeleton")[0], 1)           # one without the other
        self.assertEqual(self.run_audit(good, "--skeleton-tpac", skeleton, "--skeleton", "no_such")[0], 1)

    def test_the_options_reach_the_judge(self):
        five = self.write("five.fbx", fbx([("SK_A", {0: {"a": 0.25, "b": 0.25, "c": 0.25, "d": 0.2495, "e": 0.0005}})]))
        self.assertEqual(self.run_audit(five)[0], 1)
        self.assertEqual(self.run_audit(five, "--min-weight", "0.001")[0], 0)
        self.assertEqual(self.run_audit(five, "--max-influences", "5")[0], 0)
        loose = self.write("loose.fbx", fbx([("SK_A", {0: {"a": 0.9}})]))
        self.assertEqual(self.run_audit(loose)[0], 1)
        self.assertEqual(self.run_audit(loose, "--sum-tolerance", "0.2")[0], 0)


if __name__ == "__main__":
    unittest.main()
