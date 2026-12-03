#!/usr/bin/env python3
"""Contract tests for tools/tpac_write_mesh.py and tools/mesh_package (#1676).

Run:  python -m unittest tools.tests.test_tpac_write_mesh

No Blender and no game install: the submesh arrays are made here, in the shape the add-on's
Blender converter returns them, and the skeleton and the material packages are synthetic. What
Blender does is covered by the tool's own `compare` gate on real assets
(docs/features/kitless-mesh-export.md), not by this file.
"""
import hashlib
import io
import os
import struct
import sys
import tempfile
import unittest
import uuid
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

import lz4.block
import numpy as np

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, TOOLS)

import tpac_clone_metamesh as tcm  # noqa: E402
import tpac_rdc as rdc  # noqa: E402
import tpac_skeleton_dump as tsd  # noqa: E402
import tpac_write_mesh as twm  # noqa: E402
from tools.tests.test_tpac_slim_package import build_item  # noqa: E402

arrays, writer = twm._modules()

VENDOR = Path(TOOLS) / "mesh_package" / "vendor"
# The git blob ids of the add-on's two files at a0be1bf2 (kvilcins/bannerlord-bridge), read with
# `git ls-tree` in its clone on 2026-12-01. The vendored copies must stay those files.
VENDORED_BLOBS = {"bannerlord_mesh_writer.py": "22027793be103459d791e26aed2a1b27f696f750",
                  "bannerlord_blender_mesh.py": "c320e7ef679dadeaf08bb15de253715615092867"}
BONES = ["root", "arm", "hand", "leg"]
ENGINE = {"root": (0.0, 0.0, 1.0), "arm": (0.5, 0.0, 1.4), "hand": (0.8, 0.1, 1.1), "leg": (0.2, -0.1, 0.4)}


def _guid(n: int) -> bytes:
    return uuid.UUID(int=n).bytes_le


def git_blob_id(data: bytes) -> str:
    data = data.replace(b"\r\n", b"\n")
    return hashlib.sha1(b"blob %d\0" % len(data) + data).hexdigest()


def quad(object_name="SK_Test_Bracer", material="M_Test_Plate", offset=(0.0, 0.0, 0.0), duplicate_corners=False):
    """A unit quad facing +Z, two triangles, skinned to bones 1 and 2, as the converter returns it."""
    p = np.array([[0, 0, 0], [1, 0, 0], [1, 1, 0], [0, 1, 0]], np.float32) + np.asarray(offset, np.float32)
    uv = np.array([[0, 0], [1, 0], [1, 1], [0, 1]], np.float32)
    if duplicate_corners:        # one vertex record per triangle corner, normals equal up to float noise
        pi = np.array([0, 1, 2, 0, 2, 3], np.uint32)
        f = np.array([[0, 1, 2], [3, 4, 5]], np.uint32)
        n = np.tile(np.array([[0, 0, 1]], np.float32), (6, 1))
        n[3] = [1e-7, 0, 1]
        n[4] = [0, 1e-7, 1]
    else:
        pi = np.arange(4, dtype=np.uint32)
        f = np.array([[0, 1, 2], [0, 2, 3]], np.uint32)
        n = np.tile(np.array([[0, 0, 1]], np.float32), (4, 1))
    w = np.zeros(4, writer.WEIGHT)
    w["w"][:, 0], w["w"][:, 1] = 0.75, 0.25
    w["b"][:, 0], w["b"][:, 1] = 1, 2
    t, b = writer.tangents(p, pi, n, uv[pi], f)
    return dict(name=object_name, object=object_name, material=material, P=p, pi=pi, N=n, T=np.asarray(t, np.float32),
                B=np.asarray(b, np.float32), uv0=uv[pi], uv1=np.zeros((len(pi), 2), np.float32),
                c0=np.full(len(pi), 0xFFFFFFFF, np.uint32), F=f, W=w, nbones=len(BONES), frames=[])


def material_package(folder: Path, name: str, guid: bytes) -> None:
    item = build_item(arrays.MATERIAL_TYPE_GUID, name, guid, b"material-meta")
    (folder / f"{name}_mtl.tpac").write_bytes(tcm.serialize(uuid.uuid4().bytes, [item]))


def turned(points: dict, quarter_turns: int, shift=(0.0, 0.0, 0.0)) -> dict:
    """The points turned about Z by quarter turns and shifted: a rig as an FBX import may leave it."""
    c, s = [(1, 0), (0, 1), (-1, 0), (0, -1)][quarter_turns % 4]
    r = np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]], float)
    return {k: (r @ np.asarray(v, float) + np.asarray(shift, float)).tolist() for k, v in points.items()}


class VendoredFilesTests(unittest.TestCase):
    def test_the_two_vendored_files_are_the_add_ons_own(self):
        for name, blob in VENDORED_BLOBS.items():
            with self.subTest(name):
                self.assertEqual(git_blob_id((VENDOR / name).read_bytes()), blob)

    def test_both_licence_notices_ship_beside_them(self):
        self.assertIn("GuglagEnabler, katdou", (VENDOR / "LICENSE-bannerlord-bridge.txt").read_text(encoding="utf-8"))
        self.assertIn("theartur2000", (VENDOR / "LICENSE-editor-free-sdk.txt").read_text(encoding="utf-8"))


class FrameTests(unittest.TestCase):
    def test_the_engine_frame_is_blender_world_turned_half_about_z_with_no_shift(self):
        frame = arrays.ENGINE_FROM_BLENDER
        self.assertEqual(frame.rotation.tolist(), [[-1.0, 0.0, 0.0], [0.0, -1.0, 0.0], [0.0, 0.0, 1.0]])
        self.assertEqual(frame.translation.tolist(), [0.0, 0.0, 0.0])
        sub = arrays.apply_frame(quad(), frame)
        np.testing.assert_allclose(sub["P"][1], [-1, 0, 0], atol=1e-6)
        np.testing.assert_allclose(sub["P"][2], [-1, -1, 0], atol=1e-6)
        np.testing.assert_allclose(sub["N"][0], [0, 0, 1], atol=1e-6)
        np.testing.assert_allclose(sub["T"][0], -quad()["T"][0], atol=1e-6)

    def test_apply_frame_moves_morph_frames_too(self):
        sub = quad()
        sub["frames"] = [dict(time=1.0, P=np.c_[sub["P"], np.ones(4)].astype(np.float32),
                              N=np.c_[sub["N"], np.ones(4)].astype(np.float32))]
        out = arrays.apply_frame(sub, arrays.ENGINE_FROM_BLENDER)
        np.testing.assert_allclose(out["frames"][0]["P"][2], [-1, -1, 0, 1], atol=1e-6)
        np.testing.assert_allclose(out["frames"][0]["N"][0], [0, 0, 1, 1], atol=1e-6)

    def test_a_rig_in_the_blender_frame_passes_and_reports_its_misfit(self):
        blender = turned(ENGINE, 2)
        blender["hand"] = (np.asarray(blender["hand"]) + [0.0, 0.02, 0.0]).tolist()     # one bone 2 cm off
        check = arrays.check_rig(blender, ENGINE, limit=0.05)
        self.assertEqual((check.bones, check.worst_bone), (4, "hand"))
        self.assertAlmostEqual(check.worst, 0.02, places=6)
        self.assertAlmostEqual(check.median, 0.0, places=6)

    def test_bone_names_pair_without_regard_to_case(self):
        blender = {k.upper(): v for k, v in turned(ENGINE, 2).items()}
        self.assertEqual(arrays.check_rig(blender, ENGINE, limit=0.05).bones, 4)

    def test_a_rig_in_another_frame_is_refused(self):
        for turns in (0, 1, 3):
            with self.subTest(turns=turns), self.assertRaises(arrays.MeshError):
                arrays.check_rig(turned(ENGINE, turns), ENGINE, limit=0.05)

    def test_a_rig_of_another_size_is_refused_with_its_size(self):
        blender = {k: (np.asarray(v) * 100.0).tolist() for k, v in turned(ENGINE, 2).items()}
        with self.assertRaises(arrays.MeshError) as ctx:
            arrays.check_rig(blender, ENGINE, limit=0.05)
        self.assertIn("100.000 times", str(ctx.exception))

    def test_one_bone_far_off_is_reported_and_does_not_refuse_a_good_rig(self):
        blender = turned(ENGINE, 2)
        blender["arm"] = (np.asarray(blender["arm"]) + [0.0, 0.0, 0.3]).tolist()
        check = arrays.check_rig(blender, ENGINE, limit=0.05)
        self.assertEqual(check.worst_bone, "arm")
        self.assertAlmostEqual(check.worst, 0.3, places=6)

    def test_a_rig_that_is_off_on_most_bones_is_refused_at_the_limit(self):
        blender = {k: (np.asarray(v) + [0.0, 0.0, 0.051]).tolist() for k, v in turned(ENGINE, 2).items()}
        with self.assertRaises(arrays.MeshError) as ctx:
            arrays.check_rig(blender, ENGINE, limit=0.05)
        self.assertIn("median", str(ctx.exception))
        self.assertAlmostEqual(arrays.check_rig(blender, ENGINE, limit=0.052).median, 0.051, places=6)

    def test_too_few_shared_bones_are_refused(self):
        good = turned(ENGINE, 2)
        with self.assertRaises(arrays.MeshError) as ctx:
            arrays.check_rig({"root": good["root"], "arm": good["arm"], "other": (1, 2, 3)}, ENGINE, limit=0.05)
        self.assertIn("only 2 bones", str(ctx.exception))

    def test_normals_with_a_sideways_part_turn_with_the_frame_in_the_basis_and_in_a_morph_frame(self):
        sub = quad()
        tilted = np.tile(np.array([[0.6, 0.0, 0.8]], np.float32), (4, 1))
        sub["N"] = tilted
        sub["frames"] = [dict(time=1.0, P=np.c_[sub["P"], np.ones(4)].astype(np.float32), N=np.c_[tilted, np.ones(4)].astype(np.float32))]
        out = arrays.apply_frame(sub, arrays.ENGINE_FROM_BLENDER)
        np.testing.assert_allclose(out["N"][0], [-0.6, 0.0, 0.8], atol=1e-6)
        np.testing.assert_allclose(out["frames"][0]["N"][0], [-0.6, 0.0, 0.8, 1.0], atol=1e-6)


class WeldTests(unittest.TestCase):
    def test_equal_corners_become_one_record(self):
        sub = quad(duplicate_corners=True)
        out = arrays.weld(sub, writer.tangents)
        self.assertEqual((len(sub["pi"]), len(out["pi"])), (6, 4))
        self.assertEqual(out["F"].tolist(), [[0, 1, 2], [0, 2, 3]])
        self.assertEqual(out["pi"].tolist(), [0, 1, 2, 3])
        np.testing.assert_allclose(np.linalg.norm(out["N"], axis=1), 1.0, atol=1e-6)
        self.assertEqual(out["T"].shape, (4, 3))

    def test_kept_normals_come_out_at_unit_length(self):
        sub = quad(duplicate_corners=True)
        sub["N"] = np.tile(np.array([[0.0, 0.0, 2.0]], np.float32), (6, 1))
        out = arrays.weld(sub, writer.tangents)
        self.assertEqual(len(out["pi"]), 4)
        np.testing.assert_allclose(out["N"], [[0, 0, 1]] * 4, atol=1e-6)

    def test_a_real_seam_is_kept(self):
        sub = quad(duplicate_corners=True)
        for field, value in (("uv0", [0.5, 0.5]), ("N", [0.0, 1.0, 0.0]), ("uv1", [0.25, 0.0])):
            with self.subTest(field):
                changed = dict(sub)
                changed[field] = sub[field].copy()
                changed[field][3] = value
                self.assertEqual(len(arrays.weld(changed, writer.tangents)["pi"]), 5)
        coloured = dict(sub, c0=sub["c0"].copy())
        coloured["c0"][3] = 0xFF0000FF
        self.assertEqual(len(arrays.weld(coloured, writer.tangents)["pi"]), 5)

    def test_a_welded_mesh_is_returned_as_it_is(self):
        sub = quad()
        self.assertIs(arrays.weld(sub, writer.tangents), sub)

    def test_a_mesh_with_morph_frames_welds_where_every_frame_agrees(self):
        sub = quad(duplicate_corners=True)
        frame_n = np.c_[sub["N"], np.ones(6)].astype(np.float32)
        sub["frames"] = [dict(time=0.0, P=np.c_[sub["P"], np.ones(4)].astype(np.float32), N=frame_n.copy()),
                         dict(time=1.0, P=np.c_[sub["P"] + [0, 0, 0.1], np.ones(4)].astype(np.float32), N=frame_n.copy())]
        out = arrays.weld(sub, writer.tangents)
        self.assertEqual(len(out["pi"]), 4)
        self.assertEqual([f["N"].shape for f in out["frames"]], [(4, 4), (4, 4)])
        self.assertEqual([f["P"].shape for f in out["frames"]], [(4, 4), (4, 4)])     # positions are per point, untouched
        np.testing.assert_array_equal(out["frames"][1]["P"], sub["frames"][1]["P"])

    def test_corners_whose_normal_differs_in_one_frame_stay_apart(self):
        sub = quad(duplicate_corners=True)
        frame_n = np.c_[sub["N"], np.ones(6)].astype(np.float32)
        moved = frame_n.copy()
        moved[3, :3] = [0.0, 1.0, 0.0]          # corner 3 shares a position with corner 0; its normal turns in frame 1 only
        sub["frames"] = [dict(time=0.0, P=np.c_[sub["P"], np.ones(4)].astype(np.float32), N=frame_n),
                         dict(time=1.0, P=np.c_[sub["P"], np.ones(4)].astype(np.float32), N=moved)]
        out = arrays.weld(sub, writer.tangents)
        self.assertEqual(len(out["pi"]), 5)
        self.assertEqual(sorted(map(tuple, np.round(out["frames"][1]["N"][:, :3], 3).tolist())).count((0.0, 1.0, 0.0)), 1)


class NameAndMaterialTests(unittest.TestCase):
    def test_names_follow_the_kit(self):
        subs = [quad("SK_A"), quad("SK_A.lod1", "M_One"), quad("SK_A.lod1", "M_Two"), quad("SK_B_lod2")]
        out = arrays.kit_names(subs)
        self.assertEqual([s["name"] for s in out], ["sk_a", "sk_a.lod1.0", "sk_a.lod1.1", "sk_b_lod2"])
        self.assertEqual([s["lod"] for s in out], [0, 1, 1, 2])

    def test_a_name_suffix_goes_on_the_mesh_name_before_the_lod_part(self):
        self.assertEqual([arrays.with_suffix(n, "_kl") for n in ("SK_A", "SK_A.lod1", "SK_B_lod2", "SK_C.LOD10")],
                         ["SK_A_kl", "SK_A_kl.lod1", "SK_B_kl_lod2", "SK_C_kl.LOD10"])
        self.assertEqual(arrays.with_suffix("SK_A.lod1", ""), "SK_A.lod1")
        for bad in ("-kl", "_k l", "_kl.", "é"):
            with self.subTest(bad), self.assertRaises(arrays.MeshError):
                arrays.with_suffix("SK_A", bad)
        for name, lod_shaped in (("SK_A", "_lod0"), ("SK_A", "_LOD1"), ("SK_A.lod1", "_lod0"), ("SK_A_", "lod2"), ("SK_A_lod", "0")):
            with self.subTest(name=name, suffix=lod_shaped), self.assertRaises(arrays.MeshError):
                arrays.with_suffix(name, lod_shaped)      # it would read back as another mesh or another LOD
        named = arrays.kit_names([dict(quad("SK_A"), object=arrays.with_suffix("SK_A", "_kl")),
                                  dict(quad("SK_A.lod1"), object=arrays.with_suffix("SK_A.lod1", "_kl"))])
        self.assertEqual(sorted(arrays.group_by_base(named)), ["sk_a_kl"])
        self.assertEqual([s["name"] for s in named], ["sk_a_kl", "sk_a_kl.lod1"])

    def test_groups_are_per_mesh_with_lod0_first_and_a_group_needs_lod0(self):
        named = arrays.kit_names([quad("SK_A.lod1"), quad("SK_A"), quad("SK_B")])
        groups = arrays.group_by_base(named)
        self.assertEqual(sorted(groups), ["sk_a", "sk_b"])
        self.assertEqual([s["name"] for s in groups["sk_a"]], ["sk_a", "sk_a.lod1"])
        with self.assertRaises(arrays.MeshError):
            arrays.group_by_base(arrays.kit_names([quad("SK_C.lod1")]))

    def test_two_objects_at_one_lod_of_a_mesh_are_refused_and_two_materials_of_one_object_are_not(self):
        with self.assertRaises(arrays.MeshError) as ctx:
            arrays.group_by_base(arrays.kit_names([quad("SK_A"), quad("SK_A_lod0")]))
        self.assertIn("LOD0", str(ctx.exception))
        groups = arrays.group_by_base(arrays.kit_names([quad("SK_A", "M_One"), quad("SK_A", "M_Two")]))
        self.assertEqual([s["name"] for s in groups["sk_a"]], ["sk_a.0", "sk_a.1"])

    def test_a_mesh_name_that_cannot_be_a_file_name_is_refused(self):
        for name in ("a|b", "a*b", "a:b", "a?b"):
            with self.subTest(name), self.assertRaises(arrays.MeshError):
                arrays.group_by_base(arrays.kit_names([quad(name)]))

    def test_a_package_whose_table_does_not_read_is_skipped_and_named_in_the_refusal(self):
        with tempfile.TemporaryDirectory() as tmp:
            assets = Path(tmp) / "Mod" / "Assets"
            assets.mkdir(parents=True)
            material_package(assets, "m_other", _guid(8))
            good = (assets / "m_other_mtl.tpac").read_bytes()
            (assets / "cut_mtl.tpac").write_bytes(good[:50])
            (assets / "huge_mtl.tpac").write_bytes(good[:28] + struct.pack("<Q", 2 ** 62) + good[36:])
            unread = []
            index = arrays.material_index([Path(tmp) / "Mod"], tcm, unread)
            self.assertEqual(sorted(p.name for p in unread), ["cut_mtl.tpac", "huge_mtl.tpac"])
            self.assertEqual(sorted(index), ["m_other"])
            with self.assertRaises(arrays.MeshError) as ctx:
                arrays.bind_materials(arrays.kit_names([quad()]), index, unread)
            self.assertIn("2 package(s) there could not be read", str(ctx.exception))

    def test_materials_bind_by_name_without_regard_to_case(self):
        with tempfile.TemporaryDirectory() as tmp:
            assets = Path(tmp) / "Mod" / "Assets" / "set"
            assets.mkdir(parents=True)
            material_package(assets, "m_test_plate", _guid(7))
            index = arrays.material_index([Path(tmp) / "Mod"], tcm)
            out = arrays.bind_materials(arrays.kit_names([quad()]), index)
            self.assertEqual((out[0]["material"], out[0]["material_guid"]), ("m_test_plate", _guid(7)))
            with self.assertRaises(arrays.MeshError) as ctx:
                arrays.bind_materials(arrays.kit_names([quad(material="M_Absent")]), index)
            self.assertIn("M_Absent", str(ctx.exception))

    def test_a_material_name_with_two_guids_is_refused_and_one_guid_twice_is_not(self):
        with tempfile.TemporaryDirectory() as tmp:
            assets = Path(tmp) / "Mod" / "Assets"
            (assets / "a").mkdir(parents=True)
            (assets / "b").mkdir()
            material_package(assets / "a", "m_test_plate", _guid(7))
            material_package(assets / "b", "m_test_plate", _guid(7))
            index = arrays.material_index([Path(tmp) / "Mod"], tcm)
            self.assertEqual(arrays.bind_materials(arrays.kit_names([quad()]), index)[0]["material_guid"], _guid(7))
            (assets / "b" / "m_test_plate_mtl.tpac").unlink()
            material_package(assets / "b", "m_test_plate", _guid(8))
            with self.assertRaises(arrays.MeshError) as ctx:
                arrays.bind_materials(arrays.kit_names([quad()]), arrays.material_index([Path(tmp) / "Mod"], tcm))
            self.assertIn("two GUIDs", str(ctx.exception))

    def test_an_item_of_another_type_with_the_material_name_does_not_bind(self):
        with tempfile.TemporaryDirectory() as tmp:
            assets = Path(tmp) / "Mod" / "Assets"
            assets.mkdir(parents=True)
            item = build_item(bytes.fromhex("11" * 16), "m_test_plate", _guid(7), b"texture-meta")
            (assets / "x.tpac").write_bytes(tcm.serialize(uuid.uuid4().bytes, [item]))
            with self.assertRaises(arrays.MeshError):
                arrays.bind_materials(arrays.kit_names([quad()]), arrays.material_index([Path(tmp) / "Mod"], tcm))


class ArraysFileTests(unittest.TestCase):
    def test_arrays_round_trip_through_the_file(self):
        sub = quad(duplicate_corners=True)
        sub["frames"] = [dict(time=1.0, P=np.c_[sub["P"], np.ones(4)].astype(np.float32),
                              N=np.c_[sub["N"], np.ones(6)].astype(np.float32))]
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "arrays.npz"
            arrays.save_arrays(path, [sub], {"armatures": {"Armature": ENGINE}, "objects": []})
            got, meta = arrays.load_arrays(path, writer.WEIGHT)
        self.assertEqual(meta["armatures"]["Armature"]["hand"], list(ENGINE["hand"]))
        for key in arrays.FIELDS:
            np.testing.assert_array_equal(got[0][key], sub[key])
        np.testing.assert_array_equal(got[0]["W"], sub["W"])
        self.assertEqual((got[0]["object"], got[0]["material"], got[0]["nbones"]), ("SK_Test_Bracer", "M_Test_Plate", 4))
        self.assertEqual(got[0]["frames"][0]["time"], 1.0)
        np.testing.assert_array_equal(got[0]["frames"][0]["N"], sub["frames"][0]["N"])

    def test_a_red_vertex_is_loaded_in_the_kits_byte_order(self):
        sub = quad()
        sub["c0"] = np.array([0xFF0000FF, 0x80332211, 0xFFFFFFFF, 0xFF00FF00], np.uint32)   # the converter: red in the low byte
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "arrays.npz"
            arrays.save_arrays(path, [sub], {"armatures": {}, "objects": []})
            got, _ = arrays.load_arrays(path, writer.WEIGHT)
        self.assertEqual([hex(c) for c in got[0]["c0"]], ["0xffff0000", "0x80112233", "0xffffffff", "0xff00ff00"])
        self.assertEqual(got[0]["c0"].dtype, np.uint32)


class BuildTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        root = Path(self.tmp.name)
        self.module = root / "Mod"
        assets = self.module / "Assets" / "set"
        assets.mkdir(parents=True)
        material_package(assets, "m_test_plate", _guid(7))
        self.fbx = root / "SK_Test_Bracer.fbx"
        self.fbx.write_bytes(b"not a real fbx, only hashed")
        self.out = root / "stage"
        self.subs = [quad(duplicate_corners=True), quad("SK_Test_Bracer.lod1")]
        # the rig sits half a turn about Z from the engine frame, as TAOM's FBX rigs do in Blender
        self.meta = {"armatures": {"Armature": turned(ENGINE, 2)},
                     "objects": [{"object": "SK_Test_Bracer", "armature": "Armature"},
                                 {"object": "SK_Test_Bracer.lod1", "armature": "Armature"}]}
        self.index = arrays.material_index([self.module], tcm)

    def build(self, **kw):
        lines = []
        rows = twm.build_packages(self.subs, self.meta, ENGINE, self.index, self.out, self.fbx,
                                  weld=kw.pop("weld", True), rig_limit=0.05, module_name="Mod", log=lines.append, **kw)
        return rows, "\n".join(lines)

    def test_a_staged_package_reads_back_clean_with_taoms_own_readers(self):
        rows, log = self.build()
        self.assertEqual([(r["mesh"], r["submeshes"], r["lods"], r["problems"]) for r in rows], [("sk_test_bracer", 2, [0, 1], [])])
        tp, rp = Path(rows[0]["tpac"]), Path(rows[0]["rdc"])
        self.assertEqual(tp, self.out / "Assets" / "SK_Test_Bracer" / "sk_test_bracer_geo.tpac")
        pkg = tcm.parse(tp.read_bytes())
        self.assertEqual(sorted(i.name for i in pkg.items), ["SK_Test_Bracer.fbx", "sk_test_bracer"])
        mesh = next(i for i in pkg.items if i.is_metamesh)
        self.assertIn(_guid(7), bytes(mesh.toc))                       # bound to the module's material by GUID
        self.assertEqual(len(rdc.edit_segments(pkg)), 2)
        self.assertEqual(rdc.check_package(pkg, rdc.read(rp.read_bytes())), [])
        self.assertEqual(twm.verify_outputs(tp, rp), [])

    def test_the_mesh_is_written_in_the_engine_frame_and_welded(self):
        rows, log = self.build()
        edits = twm._load_edits(Path(rows[0]["tpac"]), writer)
        self.assertEqual(sorted(edits), ["sk_test_bracer", "sk_test_bracer.lod1"])
        e, material = edits["sk_test_bracer"]
        self.assertEqual(material, "m_test_plate")
        got = sorted(map(tuple, np.round(np.asarray(e["P"])[:, :3], 5).tolist()))
        self.assertEqual(got, [(-1.0, -1.0, 0.0), (-1.0, 0.0, 0.0), (0.0, -1.0, 0.0), (0.0, 0.0, 0.0)])   # half a turn about Z
        self.assertEqual(len(e["V"]), 4)                                # six corners welded to four
        self.assertEqual(sorted(set(e["W"]["b"][:, 0].tolist())), [1])
        np.testing.assert_allclose(e["W"]["w"][:, :2], [[0.75, 0.25]] * 4, atol=1e-6)
        self.assertIn("vertex records 10 -> 8", log)

    def test_weld_off_keeps_the_converters_records(self):
        rows, log = self.build(weld=False)
        e, _ = twm._load_edits(Path(rows[0]["tpac"]), writer)["sk_test_bracer"]
        self.assertEqual(len(e["V"]), 6)

    def test_a_mesh_without_armature_or_without_weights_is_refused_before_any_write(self):
        self.meta["objects"][1]["armature"] = None
        with self.assertRaises(arrays.MeshError):
            self.build()
        self.assertFalse(self.out.exists())
        self.meta["objects"][1]["armature"] = "Armature"
        self.subs[1]["W"] = None
        with self.assertRaises(arrays.MeshError):
            self.build()
        self.assertFalse(self.out.exists())

    def test_a_rig_that_is_not_where_the_skeleton_is_is_refused_before_any_write(self):
        self.meta["armatures"]["Armature"] = turned(ENGINE, 1)          # a quarter turn off: another frame
        with self.assertRaises(arrays.MeshError):
            self.build()
        self.assertFalse(self.out.exists())

    def test_verify_outputs_names_a_damaged_cache_and_a_stale_package(self):
        rows, _ = self.build()
        tp, rp = Path(rows[0]["tpac"]), Path(rows[0]["rdc"])
        entries = rdc.read(rp.read_bytes())
        rp.write_bytes(rdc.pack(entries[:1]))
        self.assertIn("NO-STREAM sk_test_bracer", twm.verify_outputs(tp, rp))
        rp.write_bytes(rdc.pack(entries))
        wrong = rp.with_name(rdc.rdc_name(_guid(99)))
        wrong.write_bytes(rp.read_bytes())
        self.assertIn("the cache file is not named after the package GUID", twm.verify_outputs(tp, wrong))


class BuildCommandTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.module = self.root / "Mod"
        (self.module / "Assets").mkdir(parents=True)
        self.fbx = self.root / "x.fbx"
        self.fbx.write_bytes(b"fbx")

    def run_build(self, out, *extra):
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = twm.main(["build", "--fbx", str(self.fbx), "--module", str(self.module), "--out", str(out), *extra])
        return code, buf.getvalue()

    def test_refuses_a_staging_folder_inside_a_module(self):
        (self.module / "SubModule.xml").write_text("<Module/>", encoding="utf-8")
        code, out = self.run_build(self.module / "Assets" / "stage")
        self.assertEqual(code, 1)
        self.assertIn("inside the module", out)

    def test_refuses_a_staging_folder_that_holds_a_file(self):
        stage = self.root / "stage"
        stage.mkdir()
        (stage / "old.txt").write_text("x", encoding="utf-8")
        code, out = self.run_build(stage)
        self.assertEqual(code, 1)
        self.assertIn("not an empty folder", out)

    def test_refuses_a_missing_fbx_and_a_module_without_assets(self):
        self.fbx.unlink()
        self.assertEqual(self.run_build(self.root / "stage")[0], 1)
        self.fbx.write_bytes(b"fbx")
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = twm.main(["build", "--fbx", str(self.fbx), "--module", str(self.root / "Nope"), "--out", str(self.root / "s2")])
        self.assertEqual(code, 1)


class CompareTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        root = Path(self.tmp.name)
        self.module = root / "Mod"
        assets = self.module / "Assets" / "set"
        assets.mkdir(parents=True)
        material_package(assets, "m_test_plate", _guid(7))
        self.fbx = root / "SK_Test_Bracer.fbx"
        self.fbx.write_bytes(b"fbx")
        self.index = arrays.material_index([self.module], tcm)
        self.meta = {"armatures": {"Armature": turned(ENGINE, 2)}, "objects": [{"object": "SK_Test_Bracer", "armature": "Armature"}]}
        self.n = 0

    def package(self, sub) -> Path:
        self.n += 1
        rows = twm.build_packages([sub], self.meta, ENGINE, self.index, Path(self.tmp.name) / f"stage{self.n}", self.fbx,
                                  weld=True, rig_limit=0.05, module_name="Mod", log=lambda *_: None)
        return Path(rows[0]["tpac"])

    def compare(self, a, b):
        lines = []
        return twm.compare_packages(a, b, log=lines.append), "\n".join(lines)

    def test_two_builds_of_one_mesh_agree_even_when_one_is_not_welded(self):
        ok, log = self.compare(self.package(quad()), self.package(quad(duplicate_corners=True)))
        self.assertTrue(ok, log)
        self.assertIn("PASS", log)

    def test_each_difference_fails_alone(self):
        base = self.package(quad())
        moved = quad()
        moved["P"] = moved["P"].copy()
        moved["P"][2] += [0.001, 0, 0]
        other_uv = quad()
        other_uv["uv0"] = other_uv["uv0"].copy()
        other_uv["uv0"][2] = [0.9, 1.0]
        other_bone = quad()
        other_bone["W"] = other_bone["W"].copy()
        other_bone["W"]["b"][2, 1] = 3
        other_weight = quad()
        other_weight["W"] = other_weight["W"].copy()
        other_weight["W"]["w"][2] = [0.5, 0.5, 0, 0]
        other_colour = quad()
        other_colour["c0"] = np.array([0xFFFFFFFF, 0xFFFFFFFF, 0xFFFFFFFE, 0xFFFFFFFF], np.uint32)     # one step of one channel
        for what, sub in (("positions", moved), ("UVs", other_uv), ("weights", other_bone), ("weights", other_weight),
                          ("colours (1 of 4 built records, 1 of 4 of the Kit's)", other_colour)):
            with self.subTest(what):
                ok, log = self.compare(self.package(sub), base)
                self.assertFalse(ok)
                self.assertIn(what, log)

    def test_a_colour_only_one_package_has_fails_from_both_sides(self):
        seam = quad(duplicate_corners=True)
        seam["c0"] = seam["c0"].copy()
        seam["c0"][3] = 0xFFFF0000                  # a second record at the first corner, red
        plain, red = self.package(quad()), self.package(seam)
        for ours, kit, counts in ((plain, red, "colours (0 of 4 built records, 1 of 5 of"), (red, plain, "colours (1 of 5 built records, 0 of 4 of")):
            with self.subTest(counts):
                ok, log = self.compare(ours, kit)
                self.assertFalse(ok)
                self.assertIn(counts, log)
        self.assertTrue(self.compare(red, red)[0])

    def test_another_name_or_another_count_fails(self):
        base = self.package(quad())
        self.meta["objects"] = [{"object": "SK_Other", "armature": "Armature"}]
        ok, log = self.compare(self.package(quad("SK_Other")), base)
        self.assertFalse(ok)
        self.assertIn("NOTHING COMPARED", log)

    def test_packages_made_from_different_fbx_bytes_are_not_comparable(self):
        base = self.package(quad())
        self.fbx.write_bytes(b"a later version of the fbx")
        ok, log = self.compare(self.package(quad()), base)
        self.assertFalse(ok)
        self.assertIn("NOT COMPARABLE", log)

    def test_the_source_hash_is_the_xxhash64_of_the_fbx(self):
        import xxhash
        self.assertEqual(twm.source_hashes(self.package(quad())), {struct.pack("<Q", xxhash.xxh64(b"fbx", seed=0).intdigest())})

    def test_the_command_exits_1_on_a_failed_gate_and_0_on_a_pass(self):
        base = self.package(quad())
        moved = quad()
        moved["P"] = moved["P"].copy()
        moved["P"][0] += [0, 0, 0.01]
        bad = self.package(moved)
        buf = io.StringIO()
        with redirect_stdout(buf):
            codes = (twm.main(["compare", str(base), str(base)]), twm.main(["compare", str(bad), str(base)]),
                     twm.main(["compare", str(base), str(Path(self.tmp.name) / "absent.tpac")]))
        self.assertEqual(codes, (0, 1, 1))


class SupportModuleTests(unittest.TestCase):
    """The stand-ins for the add-on's package module, held against what that module produced.

    The digests were made on 2026-12-01 by running the add-on's own `bannerlord_tpac_sdk` and
    `bannerlord_tw_formats` (a0be1bf2, from its clone, never in this repo) on the same inputs.
    """

    def test_hash_string_and_settings_helpers_match_the_add_ons(self):
        import bannerlord_tpac_sdk as support
        self.assertEqual(support.xxh64(b"TAOM mesh package"), ADD_ON["xxh64"])
        self.assertEqual(support.xxh64(b"TAOM mesh package", 0x41C64E6D), ADD_ON["xxh64_seeded"])
        self.assertEqual(support._S("sk_test"), struct.pack("<i", 7) + b"sk_test")
        self.assertEqual(support._str(support._S("sk_test") + b"tail", 0), (b"sk_test", 11))
        settings = writer.import_settings("sk_test_bracer", "as_morph_anim")
        self.assertEqual(hashlib.sha256(settings).hexdigest(), ADD_ON["import_settings_sha256"])

    def test_lz4_round_trips_and_the_add_ons_own_block_unpacks(self):
        import bannerlord_tpac_sdk as support
        raw = b"edit data " * 400
        self.assertEqual(support.lz4_decompress(support.lz4_compress(raw), len(raw)), raw)
        self.assertEqual(support.lz4_decompress(bytes.fromhex(ADD_ON["lz4_block_hex"]), 64), b"abcdefgh" * 8)

    def test_a_package_has_the_content_the_add_on_writes(self):
        with tempfile.TemporaryDirectory() as tmp:
            sub = dict(quad(), name="sk_test_bracer", lod=0, material="m_test_plate", material_guid=_guid(7))
            tp, rp, _ = writer.write_package("sk_test_bracer", [sub], "$BASE/x/sk_test_bracer.fbx", tmp, tmp,
                                             namespace="taom-test", source_bytes=b"source")
            self.assertEqual(content_digest(Path(tp), Path(rp)), ADD_ON["package_content_sha256"])

    def test_pack_rdc_refuses_a_data_type_with_no_measured_version(self):
        import bannerlord_tpac_sdk as support
        with self.assertRaises(ValueError):
            support.pack_rdc([(_guid(1), _guid(2), bytes.fromhex("2c4eee70e4792d4b8d54d53ecd2a559c"), b"pixels", bytes(8), bytes(8))])
        with self.assertRaises(ValueError):
            support.rdc_path(_guid(1))


def skeleton_package(path: Path, name: str, bones) -> None:
    """A package with one skeleton whose definition segment holds `bones`: (name, parent index, 4x4 rows)."""
    payload = _sized(name.encode()) + struct.pack("<i", len(bones))
    for bone, parent, frame in bones:
        payload += _sized(bone.encode()) + struct.pack("<i", parent) + struct.pack("<16f", *np.asarray(frame, np.float32).reshape(16))
    item = build_item(arrays.SKELETON_TYPE_GUID, name, _guid(50), b"skeleton-meta",
                      [(lz4.block.compress(payload, store_size=False), payload)])
    toc = bytearray(item.toc)
    toc[item.segments[0].entry_pos + 40:item.segments[0].entry_pos + 56] = arrays.SKELDEF_TYPE_GUID
    fixed, _ = tcm._read_item(bytes(toc), 0, 2)
    fixed.blobs = list(item.blobs)
    path.write_bytes(tcm.serialize(uuid.uuid4().bytes, [fixed]))


def _sized(b: bytes) -> bytes:
    return struct.pack("<i", len(b)) + b


def rest(rows, shift):
    """A rest frame as the engine stores it: three rotation rows, then the shift row."""
    return [[*rows[0], 0.0], [*rows[1], 0.0], [*rows[2], 0.0], [*shift, 0.0]]


IDENTITY = [[1, 0, 0], [0, 1, 0], [0, 0, 1]]
QUARTER = [[0, 1, 0], [-1, 0, 0], [0, 0, 1]]        # the bone's own x axis points along +y of its parent


class SkeletonTests(unittest.TestCase):
    def test_bone_origins_are_accumulated_through_the_parents_frames(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "skel.tpac"
            skeleton_package(path, "test_skeleton", [("root", -1, rest(QUARTER, (1, 0, 0))),
                                                       ("arm", 0, rest(IDENTITY, (1, 0, 0))),
                                                       ("hand", 1, rest(IDENTITY, (0, 0, 2)))])
            names, origins = arrays.engine_skeleton(path, "test_skeleton", tcm, tsd)
            self.assertEqual(names, ["root", "arm", "hand"])
            np.testing.assert_allclose(origins["root"], [1, 0, 0], atol=1e-6)
            np.testing.assert_allclose(origins["arm"], [1, 1, 0], atol=1e-6)      # one unit along the root's x axis, which is +y
            np.testing.assert_allclose(origins["hand"], [1, 1, 2], atol=1e-6)
            with self.assertRaises(arrays.MeshError):
                arrays.engine_skeleton(path, "another_skeleton", tcm, tsd)

    def test_a_package_cut_inside_the_skeleton_segment_is_a_refusal(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "skel.tpac"
            skeleton_package(path, "test_skeleton", [("root", -1, rest(IDENTITY, (0, 0, 1)))] * 6)
            path.write_bytes(path.read_bytes()[:-9])
            with self.assertRaises(arrays.MeshError):
                arrays.engine_skeleton(path, "test_skeleton", tcm, tsd)


class BuildFromArraysCommandTests(unittest.TestCase):
    """The whole `build` command without Blender: `--arrays`, a synthetic skeleton and module."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        root = Path(self.tmp.name)
        self.module = root / "Mod"
        assets = self.module / "Assets" / "set"
        assets.mkdir(parents=True)
        material_package(assets, "m_test_plate", _guid(7))
        self.fbx = root / "SK_Test_Bracer.fbx"
        self.fbx.write_bytes(b"fbx")
        self.skeleton = root / "skel.tpac"
        skeleton_package(self.skeleton, "test_skeleton", [(n, -1, rest(IDENTITY, ENGINE[n])) for n in BONES])
        self.arrays = root / "arrays.npz"
        self.save([quad(duplicate_corners=True)])
        self.out = root / "stage"

    def save(self, subs, armature=None):
        meta = {"armatures": {"Armature": armature or turned(ENGINE, 2)},
                "objects": [{"object": s["object"], "armature": "Armature"} for s in subs]}
        arrays.save_arrays(self.arrays, subs, meta)

    def run_build(self, *extra, out=None, module=None):
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = twm.main(["build", "--fbx", str(self.fbx), "--module", str(module or self.module), "--out", str(out or self.out),
                             "--skeleton-tpac", str(self.skeleton), "--skeleton", "test_skeleton", "--arrays", str(self.arrays), *extra])
        return code, buf.getvalue()

    def report(self):
        import json
        return json.loads((self.out / "report.json").read_text(encoding="utf-8"))

    def test_a_build_stages_a_package_a_cache_file_and_a_report(self):
        code, out = self.run_build()
        self.assertEqual(code, 0, out)
        row = self.report()["packages"][0]
        self.assertEqual((row["mesh"], row["vertices"], row["problems"]), ("sk_test_bracer", 4, []))
        self.assertTrue(Path(row["tpac"]).is_file() and Path(row["rdc"]).is_file())
        self.assertIn("$BASE/Modules/Mod/AssetSources/", Path(row["tpac"]).read_bytes().decode("latin-1"))
        self.assertFalse((self.out / "_work").exists())                # no Blender step ran, so no work folder

    def test_name_suffix_renames_the_mesh_and_its_package_and_nothing_else(self):
        code, out = self.run_build("--name-suffix", "_kl")
        self.assertEqual(code, 0, out)
        row = self.report()["packages"][0]
        self.assertEqual(row["mesh"], "sk_test_bracer_kl")
        self.assertEqual(Path(row["tpac"]).name, "sk_test_bracer_kl_geo.tpac")
        edits = twm._load_edits(Path(row["tpac"]), writer)
        self.assertEqual(sorted(edits), ["sk_test_bracer_kl"])
        self.assertEqual(edits["sk_test_bracer_kl"][1], "m_test_plate")

    def test_a_bad_name_suffix_is_refused_before_any_work(self):
        for bad in ("-kl", "_lod0"):
            with self.subTest(bad), mock.patch.object(twm, "run_blender") as blender, self.assertRaises(SystemExit) as stop:
                self.run_build("--name-suffix=" + bad)
            self.assertEqual(stop.exception.code, 2)
            blender.assert_not_called()
            self.assertFalse(self.out.exists())

    def test_no_weld_keeps_the_converters_records(self):
        code, out = self.run_build("--no-weld")
        self.assertEqual(code, 0, out)
        self.assertEqual(self.report()["packages"][0]["vertices"], 6)

    def test_a_package_that_does_not_read_back_fails_the_build(self):
        with mock.patch.object(twm, "verify_outputs", return_value=["the package does not re-serialise to itself"]):
            code, out = self.run_build()
        self.assertEqual(code, 1)
        self.assertIn("with problems", out)

    def test_each_refusal_leaves_no_stage_behind(self):
        cases = {"missing material": [quad(material="M_Absent")],
                 "two objects at one LOD": [quad("SK_A"), quad("SK_A_lod0")],
                 "a name that is no file name": [quad("a|b")],
                 "a second mesh the writer refuses": [quad("SK_Good"), dict(quad("SK_Bad"), F=np.zeros((0, 3), np.uint32))]}
        for what, subs in cases.items():
            with self.subTest(what):
                self.save(subs)
                code, out = self.run_build()
                self.assertEqual(code, 1, out)
                self.assertIn("refusing", out)
                self.assertFalse(self.out.exists(), what)
        self.save([quad()], armature=turned(ENGINE, 1))
        self.assertEqual(self.run_build()[0], 1)
        self.assertFalse(self.out.exists())

    def test_an_empty_stage_folder_given_by_the_caller_is_left_empty_on_a_refusal(self):
        self.out.mkdir()
        self.save([quad(material="M_Absent")])
        self.assertEqual(self.run_build()[0], 1)
        self.assertEqual(list(self.out.iterdir()), [])

    def test_a_bad_arrays_file_is_a_refusal(self):
        good = self.arrays.read_bytes()
        for what, data in (("cut", good[:100]), ("absent", None)):
            with self.subTest(what):
                if data is None:
                    self.arrays.unlink()
                else:
                    self.arrays.write_bytes(data)
                code, out = self.run_build()
                self.assertEqual(code, 1, out)
                self.assertFalse(self.out.exists())

    def test_refuses_a_stage_that_is_a_file_or_lies_in_the_materials_module(self):
        self.out.write_text("x", encoding="utf-8")
        code, out = self.run_build()
        self.assertEqual(code, 1)
        self.assertIn("not an empty folder", out)
        self.assertEqual(self.out.read_text(encoding="utf-8"), "x")
        inside = self.module / "Assets" / "stage"                      # the module has no SubModule.xml here
        code, out = self.run_build(out=inside)
        self.assertEqual(code, 1)
        self.assertIn("inside the module", out)
        self.assertFalse(inside.exists())

    def test_the_module_name_comes_from_the_resolved_folder(self):
        cwd = os.getcwd()
        os.chdir(self.module)
        try:
            code, out = self.run_build(module=".")
        finally:
            os.chdir(cwd)
        self.assertEqual(code, 0, out)
        self.assertIn(b"$BASE/Modules/Mod/AssetSources/", Path(self.report()["packages"][0]["tpac"]).read_bytes())

    def test_build_from_arrays_writes_a_red_vertex_as_0xffff0000(self):
        sub = quad()
        sub["c0"] = np.array([0xFF0000FF, 0xFFFFFFFF, 0xFFFFFFFF, 0xFFFFFFFF], np.uint32)
        self.save([sub])
        code, out = self.run_build()
        self.assertEqual(code, 0, out)
        row = self.report()["packages"][0]
        edit, _ = twm._load_edits(Path(row["tpac"]), writer)["sk_test_bracer"]
        self.assertIn(0xFFFF0000, edit["V"]["c0"].tolist())
        self.assertNotIn(0xFF0000FF, edit["V"]["c0"].tolist())
        entries = rdc.read(Path(row["rdc"]).read_bytes())
        _, streams = writer.parse_stream(rdc.payload(entries[0]))
        self.assertIn(0xFFFF0000, np.frombuffer(streams[0], "<u4").tolist())


class CompareBothWaysTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        root = Path(self.tmp.name)
        self.module = root / "Mod"
        assets = self.module / "Assets" / "set"
        assets.mkdir(parents=True)
        material_package(assets, "m_test_plate", _guid(7))
        material_package(assets, "m_other", _guid(8))
        self.fbx = root / "SK_Test_Bracer.fbx"
        self.fbx.write_bytes(b"fbx")
        self.index = arrays.material_index([self.module], tcm)
        self.meta = {"armatures": {"Armature": turned(ENGINE, 2)}, "objects": [{"object": "SK_Test_Bracer", "armature": "Armature"}]}
        self.n = 0

    def package(self, sub) -> Path:
        self.n += 1
        rows = twm.build_packages([sub], self.meta, ENGINE, self.index, Path(self.tmp.name) / f"stage{self.n}", self.fbx,
                                  weld=True, rig_limit=0.05, module_name="Mod", log=lambda *_: None)
        return Path(rows[0]["tpac"])

    def compare(self, a, b):
        lines = []
        return twm.compare_packages(a, b, log=lines.append), "\n".join(lines)

    def test_a_position_the_built_mesh_lacks_fails_though_every_built_position_has_a_partner(self):
        doubled = quad()
        doubled["P"] = doubled["P"].copy()
        doubled["P"][1] = doubled["P"][0]                 # the point at (1, 0, 0) is gone; two points share (0, 0, 0)
        ok, log = self.compare(self.package(doubled), self.package(quad()))
        self.assertFalse(ok)
        self.assertIn("positions", log)

    def test_a_quad_split_along_its_other_diagonal_fails_and_is_named_as_that(self):
        other = quad()
        other["F"] = np.array([[0, 1, 3], [1, 2, 3]], np.uint32)
        ok, log = self.compare(self.package(other), self.package(quad()))
        self.assertFalse(ok)
        self.assertIn("quad diagonals (2 of 2 triangles", log)

    def test_triangles_that_join_other_points_fail_as_unexplained(self):
        def fan(third):
            s = quad()
            s["P"] = np.vstack([s["P"], [[2, 0.5, 0]]]).astype(np.float32)
            s["pi"] = np.arange(5, dtype=np.uint32)
            s["N"] = np.tile(np.array([[0, 0, 1]], np.float32), (5, 1))
            s["uv0"] = np.vstack([s["uv0"], [[2, 0.5]]]).astype(np.float32)
            s["uv1"] = np.zeros((5, 2), np.float32)
            s["c0"] = np.full(5, 0xFFFFFFFF, np.uint32)
            s["F"] = np.array([[0, 1, 2], [0, 2, 3], third], np.uint32)
            w = np.zeros(5, writer.WEIGHT)
            w["w"][:, 0], w["b"][:, 0] = 1.0, 1
            s["W"] = w
            s["T"], s["B"] = (np.asarray(x, np.float32) for x in writer.tangents(s["P"], s["pi"], s["N"], s["uv0"], s["F"]))
            return s
        ok, log = self.compare(self.package(fan([1, 4, 2])), self.package(fan([0, 4, 1])))
        self.assertFalse(ok)
        self.assertIn("not explained by a quad diagonal", log)

    def test_another_material_fails(self):
        ok, log = self.compare(self.package(quad(material="M_Other")), self.package(quad()))
        self.assertFalse(ok)
        self.assertIn("material", log)

    def test_two_packages_with_no_metamesh_compare_nothing_and_fail(self):
        base = self.package(quad())
        pkg = tcm.parse(base.read_bytes())
        bare = Path(self.tmp.name) / "bare_geo.tpac"
        bare.write_bytes(tcm.serialize(pkg.package_guid, [i for i in pkg.items if not i.is_metamesh]))
        ok, log = self.compare(bare, bare)
        self.assertFalse(ok)
        self.assertIn("NOTHING COMPARED", log)

    def test_nearest_gives_the_same_pairs_in_slices_as_in_one_table(self):
        rng = np.random.default_rng(7)
        a, b = rng.random((300, 3)), rng.random((500, 3))
        index, dist = twm.nearest(a, b)
        full = np.sqrt(((a[:, None, :] - b[None, :, :]) ** 2).sum(-1))
        np.testing.assert_array_equal(index, full.argmin(1))
        np.testing.assert_allclose(dist, full.min(1))
        with mock.patch.object(twm, "nearest", wraps=twm.nearest):
            small_index, _ = twm.nearest(a[:5], b[:1])
        self.assertEqual(small_index.tolist(), [0] * 5)

    def test_a_hard_edge_does_not_lower_the_normal_agreement(self):
        sharp = quad(duplicate_corners=True)
        sharp["N"] = sharp["N"].copy()
        sharp["N"][3:] = [0.0, 1.0, 0.0]                  # the second triangle faces another way: two normals at two corners
        sharp["T"], sharp["B"] = (np.asarray(x, np.float32) for x in writer.tangents(sharp["P"], sharp["pi"], sharp["N"], sharp["uv0"], sharp["F"]))
        a, b = self.package(sharp), self.package(sharp)
        edits_a, edits_b = twm._load_edits(a, writer), twm._load_edits(b, writer)
        verdict, numbers = twm.compare_submesh(edits_a["sk_test_bracer"][0], edits_b["sk_test_bracer"][0])
        self.assertEqual(verdict, [])
        self.assertEqual(numbers["normals"], 100.0)

    def test_load_edits_pairs_segments_by_guid_when_the_names_list_is_reversed(self):
        import xxhash
        subs = [quad("SK_Test_Bracer", "M_Test_Plate", offset=(0, 0, 0)),
                quad("SK_Test_Bracer.lod1", "M_Other", offset=(5, 0, 0))]
        meta = {"armatures": {"Armature": turned(ENGINE, 2)},
                "objects": [{"object": s["object"], "armature": "Armature"} for s in subs]}
        rows = twm.build_packages(subs, meta, ENGINE, self.index, Path(self.tmp.name) / "stage_rev", self.fbx,
                                  weld=True, rig_limit=0.05, module_name="Mod", log=lambda *_: None)
        orig = Path(rows[0]["tpac"])
        pkg = tcm.parse(orig.read_bytes())
        item = next(i for i in pkg.items if i.is_metamesh)
        binding = next(s for s in item.segments if s.is_binding)
        raw = tcm.segment_payload(item, binding)
        o, pairs = 4, []
        for _ in range(struct.unpack_from("<I", raw, 0)[0]):
            n1 = struct.unpack_from("<i", raw, o)[0]
            a = raw[o:o + 4 + n1]
            o += 4 + n1
            n2 = struct.unpack_from("<i", raw, o)[0]
            b = raw[o:o + 4 + n2]
            o += 4 + n2
            pairs.append(a + b)
        rev_raw = struct.pack("<I", len(pairs)) + b"".join(reversed(pairs))
        idx = item.segments.index(binding)
        toc = bytearray(item.toc)
        struct.pack_into("<QQ", toc, binding.entry_pos + 8, len(rev_raw), len(rev_raw))
        struct.pack_into("<Q", toc, binding.entry_pos + 56, xxhash.xxh64(rev_raw, seed=0).intdigest())
        toc[binding.entry_pos + 68] = 0
        blobs = list(item.blobs)
        blobs[idx] = rev_raw
        fixed = tcm._reparse(toc, blobs)
        reversed_tpac = Path(self.tmp.name) / "reversed_geo.tpac"
        reversed_tpac.write_bytes(tcm.serialize(pkg.package_guid, [fixed if i is item else i for i in pkg.items]))
        edits = twm._load_edits(reversed_tpac, writer)
        self.assertEqual((edits["sk_test_bracer"][1], edits["sk_test_bracer.lod1"][1]), ("m_test_plate", "m_other"))
        self.assertTrue(self.compare(reversed_tpac, orig)[0])

    def test_two_near_vertices_in_one_rounding_bucket_do_not_share_colours(self):
        def near_quad(c0, c1):
            s = quad()
            s["P"] = np.array([[0.0, 0.0, 0.0], [4e-5, 0.0, 0.0], [1.0, 1.0, 0.0], [0.0, 1.0, 0.0]], np.float32)
            s["uv0"] = np.array([[0.0, 0.0], [0.0, 0.0], [1.0, 1.0], [0.0, 1.0]], np.float32)
            s["T"], s["B"] = (np.asarray(x, np.float32) for x in writer.tangents(s["P"], s["pi"], s["N"], s["uv0"], s["F"]))
            s["c0"] = np.array([c0, c1, 0xFFFFFFFF, 0xFFFFFFFF], np.uint32)
            return s
        a = self.package(near_quad(0xFFFF0000, 0xFF0000FF))
        b = self.package(near_quad(0xFF0000FF, 0xFFFF0000))
        ok, log = self.compare(a, b)
        self.assertFalse(ok, log)
        self.assertIn("colours (2 of 4 built records, 2 of 4 of the Kit's)", log)

        split = quad(duplicate_corners=True)
        split["N"] = split["N"].copy()
        split["N"][3:] = [0.0, 1.0, 0.0]
        split["T"], split["B"] = (np.asarray(x, np.float32) for x in writer.tangents(split["P"], split["pi"], split["N"], split["uv0"], split["F"]))
        split["c0"] = split["c0"].copy()
        split["c0"][3] = 0xFFFF0000
        swapped = dict(split, c0=split["c0"].copy())
        swapped["c0"][0], swapped["c0"][3] = swapped["c0"][3], swapped["c0"][0]
        self.assertTrue(self.compare(self.package(split), self.package(swapped))[0])


def content_digest(tpac_path: Path, rdc_path: Path) -> str:
    """A digest of everything in a package and its cache file except the LZ4 choice: item types,
    GUIDs, names, table entries with their fields, and every payload unpacked."""
    h = hashlib.sha256()
    data = tpac_path.read_bytes()
    pkg = tcm.parse(data)
    h.update(pkg.package_guid)
    for it in pkg.items:
        start, end = tcm._metadata_span(it)
        h.update(it.type_guid + it.item_guid + it.name.encode() + bytes(it.toc[start:end]) + it.checksum)
        for seg in it.segments:
            h.update(seg.guid + bytes(it.toc[seg.entry_pos + 40:seg.entry_pos + 69 - 1]) + struct.pack("<Q", seg.actual))
            h.update(tcm.segment_payload(it, seg))
    for e in rdc.read(rdc_path.read_bytes()):
        h.update(e.key + struct.pack("<QI", e.raw_size, e.version) + e.hashes + rdc.payload(e))
    return h.hexdigest()


# Filled in from the add-on's own modules; see SupportModuleTests.
ADD_ON = {
    "xxh64": 6987767141393439685,
    "xxh64_seeded": 3084045733731778594,
    "import_settings_sha256": "a96f2c97783537292d725f87679d75903dedf827a21e5aadae3da6dbdbcf16ae",
    "lz4_block_hex": "8f6162636465666768080020506465666768",
    "package_content_sha256": "1aa7be822e9073b384d6f5f83bcb3837be8b9a553b9b61d5e05830dc3c798428",
}


if __name__ == "__main__":
    unittest.main()
