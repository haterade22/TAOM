#!/usr/bin/env python3
"""Contract tests for tools/tpac_anim.py.

Run:  python -m unittest tools.tests.test_tpac_anim

The synthetic packages are built here byte by byte from the layout in the module's docstring. One
class reads the base game's human skeleton and a walk from the install and skips without it.
"""
import io
import math
import os
import struct
import sys
import tempfile
import unittest
import uuid
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path

import lz4.block
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import tpac_anim as ta  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402

S2 = math.sqrt(0.5)


def raw(guid: str) -> bytes:
    return uuid.UUID(guid).bytes_le


def new_guid(n: int) -> str:
    return str(uuid.UUID(int=n))


def text(s: str) -> bytes:
    b = s.encode()
    return struct.pack("<i", len(b)) + b


def package(items) -> bytes:
    """items: (type guid, item guid, name, metadata, [(segment type guid, payload, packed?)])."""
    entries, blobs = [], []
    for type_guid, guid, name, meta, segments in items:
        entry = raw(type_guid) + raw(guid) + struct.pack("<I", 1) + text(name) + struct.pack("<q", len(meta)) + meta + bytes(8)
        entry += struct.pack("<i", len(segments))
        marks = []
        for seg_type, payload, packed in segments:
            stored = lz4.block.compress(payload, store_size=False) if packed else payload
            marks.append(len(entry))
            entry += struct.pack("<QQQ", 0, len(payload), len(stored)) + bytes(16) + raw(seg_type) + bytes(12) + bytes([1 if packed else 0])
            blobs.append(stored)
        entry += struct.pack("<i", 0)
        entries.append((bytearray(entry), marks))
    toc_size = sum(len(e) for e, _ in entries)
    at, k = 36 + toc_size, 0
    for entry, marks in entries:
        for mark in marks:
            struct.pack_into("<Q", entry, mark, at)
            at += len(blobs[k])
            k += 1
    head = b"TPAC" + struct.pack("<I", 2) + bytes(16) + struct.pack("<I", len(entries)) + struct.pack("<Q", toc_size)
    return head + b"".join(bytes(e) for e, _ in entries) + b"".join(blobs)


def skeleton_data(name, bones) -> bytes:
    """bones: (name, parent, translation). Rest rotation is identity; the junk fourth column is filled with 7."""
    out = text(name) + struct.pack("<i", len(bones))
    for bone, parent, (x, y, z) in bones:
        out += text(bone) + struct.pack("<i", parent) + struct.pack("<16f", 1, 0, 0, 7, 0, 1, 0, 7, 0, 0, 1, 7, x, y, z, 0)
    return out


def track(keys) -> bytes:
    """keys: (time, four floats)."""
    out = struct.pack("<II", 0, 16) + struct.pack("<I", len(keys))
    out += b"".join(struct.pack("<f", t) for t, _ in keys)
    return out + b"".join(struct.pack("<4f", *v) for _, v in keys)


def animation_data(name, rotations, root=()) -> bytes:
    """rotations: per bone a list of (time, (w, x, y, z))."""
    out = text(name) + struct.pack("<i", len(rotations))
    for keys in rotations:
        out += track(keys) + track([])
    return out + track(root) + track([])


def animation_meta(skeleton_guid, bones, frames) -> bytes:
    return struct.pack("<I", 1) + bytes(17) + raw(skeleton_guid) + struct.pack("<ii", bones, frames) + bytes(4)


def clip_meta(master_guid, duration, first, last) -> bytes:
    return struct.pack("<I", 6) + struct.pack("<3f", duration, first, last) + bytes(16) + raw(master_guid) + bytes(40)


SKEL, OTHER_SKEL, ANIM, OTHER_ANIM = new_guid(1), new_guid(2), new_guid(3), new_guid(4)
BONES = [("root", -1, (0, 0, 1)), ("arm", 0, (1, 0, 0)), ("hand", 1, (1, 0, 0))]
IDENT, Z90 = (1, 0, 0, 0), (S2, 0, 0, S2)


def write_library(folder: Path) -> None:
    arm_keys = [(0.0, IDENT), (10.0, Z90)]
    rig = package([
        (ta.TYPE_SKELETON, SKEL, "test_skeleton", b"", [(ta.DATA_SKELETON, skeleton_data("test_skeleton", BONES), True)]),
        (ta.TYPE_SKELETON, OTHER_SKEL, "other_skeleton", b"", [(ta.DATA_SKELETON, skeleton_data("other_skeleton", BONES[:1]), False)]),
    ])
    anims = package([
        (ta.TYPE_ANIMATION, ANIM, "swing_master", animation_meta(SKEL, 3, 11),
         [(ta.DATA_ANIMATION, animation_data("swing_master", [[], arm_keys, []], [(0.0, (0, 0, 0, float("nan"))), (10.0, (0, 2, 0, 0))]), True)]),
        (ta.TYPE_ANIMATION, OTHER_ANIM, "other_master", animation_meta(OTHER_SKEL, 1, 5),
         [(ta.DATA_ANIMATION, animation_data("other_master", [[]]), False)]),
        (ta.TYPE_CLIP, new_guid(10), "swing", clip_meta(ANIM, 1.0, 0.0, 10.0), []),
        (ta.TYPE_CLIP, new_guid(11), "swing_back", clip_meta(ANIM, 0.5, 10.0, 5.0), []),
        (ta.TYPE_CLIP, new_guid(12), "other_idle", clip_meta(OTHER_ANIM, 2.0, 0.0, 4.0), []),
    ])
    (folder / "rig").mkdir(parents=True)
    (folder / "rig" / "skeletons.tpac").write_bytes(rig)
    (folder / "anims.tpac").write_bytes(anims)


class ReaderTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.root = Path(self.tmp.name)
        write_library(self.root)
        self.lib = ta.Library.scan([self.root])

    def tearDown(self):
        self.tmp.cleanup()

    def test_library_finds_items_in_nested_folders(self):
        self.assertEqual(sorted(self.lib.skeletons), ["other_skeleton", "test_skeleton"])
        self.assertEqual(sorted(self.lib.clips), ["other_idle", "swing", "swing_back"])
        self.assertEqual(sorted(self.lib.animations), sorted([ANIM, OTHER_ANIM]))

    def test_skeleton_names_parents_and_rest(self):
        sk = self.lib.skeleton("test_skeleton")
        self.assertEqual((sk.name, sk.guid), ("test_skeleton", SKEL))
        self.assertEqual(sk.names, ["root", "arm", "hand"])
        self.assertEqual(sk.parents, [-1, 0, 1])
        np.testing.assert_allclose(sk.rest_pos, [[0, 0, 1], [1, 0, 0], [1, 0, 0]])
        np.testing.assert_allclose(sk.rest_rot, np.repeat(np.eye(3)[None], 3, 0))      # the 7s in column four are ignored

    def test_stored_rows_become_columns(self):
        """A bone turned 90 degrees about up is stored, for row vectors, as rows (0,1,0), (-1,0,0), (0,0,1)."""
        data = text("s") + struct.pack("<i", 1) + text("b") + struct.pack("<i", -1) + struct.pack(
            "<16f", 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0)
        (self.root / "one.tpac").write_bytes(package([(ta.TYPE_SKELETON, new_guid(50), "turned", b"", [(ta.DATA_SKELETON, data, False)])]))
        sk = ta.read_skeleton(next(i for i in ta.read_toc(self.root / "one.tpac")))
        np.testing.assert_allclose(sk.rest_rot[0] @ [1, 0, 0], [0, 1, 0], atol=1e-6)

    def test_bone_before_its_parent_is_refused(self):
        data = skeleton_data("bad", [("child", 1, (0, 0, 0)), ("parent", -1, (0, 0, 0))])
        (self.root / "bad.tpac").write_bytes(package([(ta.TYPE_SKELETON, new_guid(51), "bad", b"", [(ta.DATA_SKELETON, data, False)])]))
        with self.assertRaisesRegex(ta.AnimError, "before its parent"):
            ta.read_skeleton(ta.read_toc(self.root / "bad.tpac")[0])

    def test_trailing_bytes_are_an_error(self):
        data = skeleton_data("s", BONES[:1]) + b"\x00"
        (self.root / "long.tpac").write_bytes(package([(ta.TYPE_SKELETON, new_guid(52), "s", b"", [(ta.DATA_SKELETON, data, False)])]))
        with self.assertRaisesRegex(ta.AnimError, "bytes left"):
            ta.read_skeleton(ta.read_toc(self.root / "long.tpac")[0])

    def test_animation_tracks_and_root(self):
        an = self.lib.animation(ANIM)
        self.assertEqual((an.name, an.skeleton_guid, an.frames), ("swing_master", SKEL, 11))
        self.assertEqual([len(t) for t in an.rot_times], [0, 2, 0])
        np.testing.assert_allclose(an.rot_quats[1][1], Z90)
        np.testing.assert_allclose(an.root_pos, [[0, 0, 0], [0, 2, 0]])

    def test_bone_position_keys_are_refused_by_name(self):
        data = text("m") + struct.pack("<i", 1) + track([]) + track([(0.0, (1, 2, 3, 0))]) + track([]) + track([])
        (self.root / "moved.tpac").write_bytes(package([
            (ta.TYPE_ANIMATION, new_guid(60), "moved", animation_meta(OTHER_SKEL, 1, 1), [(ta.DATA_ANIMATION, data, False)])]))
        with self.assertRaisesRegex(ta.AnimError, "position keys"):
            ta.read_animation(ta.read_toc(self.root / "moved.tpac")[0])

    def test_clip_fields(self):
        c = self.lib.clip("swing_back")
        self.assertEqual((c.master_guid, c.duration, c.first_frame, c.last_frame), (ANIM, 0.5, 10.0, 5.0))

    def test_clips_for_a_skeleton_go_through_the_master(self):
        self.assertEqual([c.name for c in self.lib.clips_for("test_skeleton")], ["swing", "swing_back"])
        self.assertEqual([c.name for c in self.lib.clips_for("other_skeleton")], ["other_idle"])

    def test_first_folder_wins_and_the_rest_is_listed(self):
        second = Path(self.tmp.name, "second")
        write_library(second)
        lib = ta.Library.scan([self.root, second])
        self.assertEqual(lib.skeletons["test_skeleton"].path.parent.parent, self.root)
        self.assertIn("test_skeleton", [n for n, _ in lib.shadowed])

    def test_unreadable_package_is_listed_and_the_rest_is_read(self):
        (self.root / "junk.tpac").write_bytes(b"NOPE" + bytes(40))
        lib = ta.Library.scan([self.root])
        self.assertEqual([p.name for p, _ in lib.unreadable], ["junk.tpac"])
        self.assertIn("test_skeleton", lib.skeletons)

    def test_unknown_names_are_named(self):
        with self.assertRaisesRegex(ta.AnimError, "nope"):
            self.lib.skeleton("nope")
        with self.assertRaisesRegex(ta.AnimError, "nope"):
            self.lib.clip("nope")


class PoseTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        write_library(Path(self.tmp.name))
        lib = ta.Library.scan([Path(self.tmp.name)])
        self.sk, self.an = lib.skeleton("test_skeleton"), lib.animation(ANIM)
        self.lib = lib

    def tearDown(self):
        self.tmp.cleanup()

    def world(self, times):
        rot, root = ta.sample(self.sk, self.an, np.array(times, float))
        return ta.fk(self.sk.parents, rot, self.sk.rest_pos, root)[1]

    def test_rest_pose_at_the_first_key(self):
        np.testing.assert_allclose(self.world([0.0])[0], [[0, 0, 1], [1, 0, 1], [2, 0, 1]], atol=1e-6)

    def test_key_rotation_turns_the_children_and_the_root_track_moves_all(self):
        """At frame 10 the arm is turned 90 degrees about up, so the hand, 1 m along the arm's x, is 1 m along
        world y from the arm; the root track has moved everything 2 m along y."""
        np.testing.assert_allclose(self.world([10.0])[0], [[0, 2, 1], [1, 2, 1], [1, 3, 1]], atol=1e-6)

    def test_halfway_is_a_slerp_not_a_straight_mix(self):
        arm, hand = self.world([5.0])[0][1:]
        np.testing.assert_allclose(hand - arm, [S2, S2, 0], atol=1e-6)        # 45 degrees, length 1

    def test_times_outside_the_keys_hold_the_end_keys(self):
        np.testing.assert_allclose(self.world([-3.0, 99.0]), self.world([0.0, 10.0]), atol=1e-9)

    def test_nan_in_the_root_track_does_not_reach_the_pose(self):
        self.assertTrue(np.isfinite(self.world([0.0, 5.0, 10.0])).all())

    def test_bone_count_mismatch_is_refused(self):
        with self.assertRaisesRegex(ta.AnimError, "drives 1 bones"):
            ta.sample(self.sk, self.lib.animation(OTHER_ANIM), np.array([0.0]))

    def test_clip_times_cover_the_range_at_the_frame_rate(self):
        np.testing.assert_allclose(ta.clip_times(self.lib.clip("swing"), 10.0), np.linspace(0, 10, 11))
        back = ta.clip_times(self.lib.clip("swing_back"), 10.0)
        self.assertEqual((back[0], back[-1], len(back)), (10.0, 5.0, 6))

    def test_quaternion_order_is_w_first(self):
        np.testing.assert_allclose(ta.quat_to_matrix(np.array(Z90)) @ [1, 0, 0], [0, 1, 0], atol=1e-6)


class PlainLz4Tests(unittest.TestCase):
    """The built-in block reader, used where the lz4 module is missing, against the module itself."""

    def test_matches_the_lz4_module(self):
        rng = np.random.default_rng(6)
        cases = [b"", b"a", b"abcabcabcabcabcabcabcabcabcabc" * 40, bytes(5000), rng.integers(0, 256, 3000, dtype=np.uint8).tobytes(),
                 (b"x" * 300 + rng.integers(0, 4, 2000, dtype=np.uint8).tobytes()) * 3]
        for data in cases:
            packed = lz4.block.compress(data, store_size=False, mode="high_compression")
            with self.subTest(size=len(data)):
                self.assertEqual(ta._unpack_lz4_plain(packed, len(data)), data)

    def test_wrong_size_and_cut_blocks_are_errors(self):
        data = b"hello hello hello hello hello hello"
        packed = lz4.block.compress(data, store_size=False)
        with self.assertRaises(ta.AnimError):
            ta._unpack_lz4_plain(packed, len(data) + 1)
        with self.assertRaises(ta.AnimError):
            ta._unpack_lz4_plain(packed[:-3], len(data))
        with self.assertRaises(ta.AnimError):
            ta._unpack_lz4_plain(b"\x0f\x00\x00", 19)                # a match before any data

    def test_packed_segments_read_the_same_without_the_module(self):
        with tempfile.TemporaryDirectory() as tmp:
            write_library(Path(tmp))
            lib = ta.Library.scan([Path(tmp)])
            with_module = lib.skeleton("test_skeleton")
            real = sys.modules.get("lz4.block")
            sys.modules["lz4.block"] = None                          # makes `import lz4.block` raise ImportError
            try:
                plain = lib.skeleton("test_skeleton")
            finally:
                sys.modules["lz4.block"] = real
            np.testing.assert_allclose(plain.rest_pos, with_module.rest_pos)
            self.assertEqual(plain.names, with_module.names)


class CliTests(unittest.TestCase):
    def test_lists_skeletons_and_clips(self):
        with tempfile.TemporaryDirectory() as tmp:
            write_library(Path(tmp, "Modules", "Mod", "Assets"))

            def run(*argv):
                out, err = io.StringIO(), io.StringIO()
                with redirect_stdout(out), redirect_stderr(err):
                    code = ta.main([*argv, "--game-dir", tmp, "--modules", "Mod"])
                return code, out.getvalue(), err.getvalue()

            code, out, _ = run("skeletons")
            self.assertEqual(code, 0)
            self.assertIn("test_skeleton  (1 animations, skeletons.tpac)", out)
            code, out, _ = run("clips", "test_skeleton", "--filter", "back")
            self.assertEqual((code, out.strip()), (0, "swing_back  0.50 s  frames 10 to 5"))
            code, _, err = run("clips", "nope")
            self.assertEqual(code, 2)
            self.assertIn("ERROR", err)


GAME = Path(game_dir(DEFAULT_GAME_ROOT))
NATIVE = GAME / "Modules" / "Native" / "AssetPackages"


@unittest.skipUnless((NATIVE / "animations.tpac").is_file() and (NATIVE / "core_game.tpac").is_file(), "the game is not installed")
class InstallTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.lib = ta.Library.for_modules(GAME, ["Native"])
        cls.sk = cls.lib.skeleton("human_skeleton")

    def test_human_rest_pose(self):
        _, pos = ta.fk(self.sk.parents, self.sk.rest_rot, self.sk.rest_pos)
        self.assertEqual(len(self.sk.names), 28)
        self.assertAlmostEqual(pos[self.sk.index("pelvis")][2], 0.915, places=2)
        self.assertGreater(pos[self.sk.index("head")][2], 1.5)
        self.assertGreater(pos[self.sk.index("l_toe0")][1], pos[self.sk.index("l_foot")][1])     # toes point to +y

    def test_a_walk_keeps_the_feet_near_the_ground_and_the_head_up(self):
        """Wrong quaternion order, a wrong track size or a wrong rest matrix all throw the feet far off the
        ground. Measured 2026-11-28 on anim_walk_left_onehanded: feet 0.09 to 0.31 m, head 1.46 to 1.57 m."""
        clips = [c for c in self.lib.clips_for("human_skeleton") if c.name.startswith("walk_forward")]
        self.assertTrue(clips)
        for clip in clips[:5]:
            rot, root = ta.sample(self.sk, self.lib.animation(clip.master_guid), ta.clip_times(clip))
            _, pos = ta.fk(self.sk.parents, rot, self.sk.rest_pos, root)
            feet = pos[:, [self.sk.index("l_foot"), self.sk.index("r_foot")], 2]
            with self.subTest(clip=clip.name):
                self.assertGreater(feet.min(), 0.0)
                self.assertLess(feet.max(), 0.6)
                self.assertGreater(pos[:, self.sk.index("head"), 2].min(), 1.2)


if __name__ == "__main__":
    unittest.main()
