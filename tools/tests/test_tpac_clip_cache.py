#!/usr/bin/env python3
"""Contract tests for tools/tpac_clip_cache.py (the clip cache blob, "Optimized animation" 6f131e6c).

Run:  python -m unittest tools.tests.test_tpac_clip_cache

Synthetic data only, no install needed. The blobs are written byte by byte here (`blob`), from the layout
docs/reference/rdc-format.md "The clip cache blob" records, so a fault in the tool's own packer cannot hide
behind its reader.
"""
import io
import json
import math
import os
import struct
import sys
import tempfile
import unittest
import uuid
from contextlib import redirect_stdout
from pathlib import Path

import numpy as np
import xxhash

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import tpac_clip_cache as cc  # noqa: E402
import tpac_clone_metamesh as tcm  # noqa: E402
import tpac_rdc as rdc  # noqa: E402
from tools.tests.test_tpac_rdc import Module  # noqa: E402
from tools.tests.test_tpac_slim_package import build_item  # noqa: E402


def bit_stream(fields, nbytes):
    """Little-endian bit stream of (value, width) fields, LSB first, in `nbytes` bytes."""
    v = at = 0
    for x, w in fields:
        assert 0 <= x < (1 << w) or w == 0
        v |= x << at
        at += w
    return v.to_bytes(nbytes, "little")


def words(nbits):
    return 8 * ((nbits + 63) // 64)


def rot_channel(bits, tb, mx, mn, keys):
    """keys: (time, selector, (a, b, c)). A rotation key is 3 + 3 x bits + tb bits."""
    if not keys:
        return struct.pack("<H", 0)
    fields = []
    for t, sel, comps in keys:
        fields += [(sel, 3)] + [(c, bits) for c in comps] + [(t, tb)]
    nbits = len(keys) * (3 + 3 * bits + tb)
    return struct.pack("<HBBff", len(keys), bits, tb, mx, mn) + bit_stream(fields, words(nbits)) + bytes(4)


def root_channel(bits, tb, mx, mn, keys):
    if not keys:
        return struct.pack("<H", 0)
    fields = []
    for t, comps in keys:
        fields += [(c, bits) for c in comps] + [(t, tb)]
    nbits = len(keys) * (3 * bits + tb)
    return struct.pack("<HBBff", len(keys), bits, tb, mx, mn) + bit_stream(fields, words(nbits)) + bytes(4)


def raw_channel(times, values):
    return struct.pack("<I", len(times)) + struct.pack("<%df" % len(times), *times) + b"".join(
        struct.pack("<4f", *v) for v in values)


def trailer_size(bones_rot_bytes, root_bytes, frames, bone_count, index_bits, raw_keys):
    """0x60 + channel data + frame table + 0x2a + 0x4a x bones + 20 x raw keys, written out by hand."""
    table = (frames * bone_count * index_bits + 31) // 32 * 4
    return 0x60 + bones_rot_bytes + root_bytes + table + 0x2a + 0x4a * bone_count + 20 * raw_keys


def blob(flags=1, end=10, start=0, frames=3, index_bits=1, table=None, trailer=None, tail=bytes(2),
         root_keys=((0, (0, 0, 0)), (10, (3, 3, 3))), raw_pos=None, version=2, rot_tail_nonzero=False):
    """Two bones. Bone 0: two rotation keys at 0 and 10 (4 bits, 4 time bits). Bone 1: no keys. Root: 2 keys."""
    rot0 = rot_channel(4, 4, 0.5, -0.5, [(0, 0b011, (1, 2, 3)), (10, 0b100, (15, 0, 7))])
    if rot_tail_nonzero:
        rot0 = rot0[:-1] + b"\x01"
    raw0 = raw_channel(*raw_pos) if raw_pos else raw_channel([], [])
    out = struct.pack("<5I", version, flags, end, end, 2)
    out += raw0 + rot0 + raw_channel([], []) + raw_channel([], [])          # bone 0
    out += raw_channel([], []) + struct.pack("<H", 0) + raw_channel([], []) + raw_channel([], [])   # bone 1
    root = root_channel(2, 4, 1.0, 0.0, list(root_keys))
    out += root
    out += struct.pack("<IIBB", start, frames, 2, index_bits)
    table = table if table is not None else [[0, 0], [0, 0], [1, 0]]
    nbytes = (frames * 2 * index_bits + 31) // 32 * 4
    out += bit_stream([(x, index_bits) for row in table for x in row], nbytes) + tail
    raw_keys = len(raw_pos[0]) if raw_pos else 0
    rot_bytes = words(2 * (3 + 12 + 4)) + 4
    root_bytes = words(len(root_keys) * (6 + 4)) + 4 if root_keys else 0
    size = trailer if trailer is not None else trailer_size(rot_bytes, root_bytes, frames, 2, index_bits, raw_keys)
    return out + struct.pack("<I", size)


class ParseTests(unittest.TestCase):
    def test_every_field_is_named(self):
        p = cc.parse(blob())
        self.assertEqual((p.version, p.flags, p.last_key, p.end_key), (2, 1, 10, 10))
        self.assertEqual(len(p.bones), 2)
        rot = p.bones[0].rotation
        self.assertEqual((rot.bits, rot.time_bits, rot.max, rot.min), (4, 4, 0.5, -0.5))
        self.assertEqual([(k.time, k.selector, k.comps) for k in rot.keys], [(0, 3, (1, 2, 3)), (10, 4, (15, 0, 7))])
        self.assertEqual(p.bones[1].rotation.keys, [])
        self.assertEqual((p.root.bits, p.root.time_bits, p.root.max, p.root.min), (2, 4, 1.0, 0.0))
        self.assertEqual([(k.time, k.comps) for k in p.root.keys], [(0, (0, 0, 0)), (10, (3, 3, 3))])
        self.assertEqual((p.start_key, p.frame_count, p.index_bits), (0, 3, 1))
        self.assertEqual(p.table, [[0, 0], [0, 0], [1, 0]])

    def test_raw_position_keys_are_read(self):
        p = cc.parse(blob(flags=5, raw_pos=([0.0, 5.0], [(1, 2, 3, 0), (4, 5, 6, 0)])))
        self.assertEqual(p.bones[0].raw_positions.times, [0.0, 5.0])
        self.assertEqual(p.bones[0].raw_positions.values[1], (4.0, 5.0, 6.0, 0.0))
        self.assertEqual(p.raw_key_count, 2)

    def test_a_clip_without_a_root_channel_has_root_none(self):
        p = cc.parse(blob(flags=0, root_keys=()))
        self.assertIsNone(p.root)

    def test_pack_of_parse_is_the_blob(self):
        for data in (blob(), blob(flags=0, root_keys=()), blob(flags=5, raw_pos=([0.0], [(1, 2, 3, 0)]))):
            self.assertEqual(cc.pack(cc.parse(data)), data)

    def test_the_size_trailer_rule_holds_on_a_good_blob(self):
        for data in (blob(), blob(flags=0, root_keys=()), blob(flags=5, raw_pos=([0.0], [(1, 2, 3, 0)]))):
            p = cc.parse(data)
            self.assertEqual(cc.size_in_bytes(p), p.trailer)

    def test_a_wrong_trailer_still_round_trips_but_fails_the_rule(self):
        p = cc.parse(blob(trailer=1234))
        self.assertEqual(p.trailer, 1234)
        self.assertNotEqual(cc.size_in_bytes(p), p.trailer)
        self.assertEqual(cc.pack(p), blob(trailer=1234))

    def test_the_trailer_counts_raw_keys_at_20_bytes(self):
        a = cc.size_in_bytes(cc.parse(blob(flags=5, raw_pos=([0.0], [(1, 2, 3, 0)]))))
        b = cc.size_in_bytes(cc.parse(blob()))
        self.assertEqual(a - b, 20)

    def test_the_trailer_counts_74_bytes_a_bone(self):
        p = cc.parse(blob())
        want = 0x60 + (words(2 * 19) + 4) + (words(2 * 10) + 4) + 4 + 0x2a + 0x4a * 2
        self.assertEqual(cc.size_in_bytes(p), want)

    def test_refuses_another_format_version(self):
        with self.assertRaisesRegex(cc.ClipCacheError, "version"):
            cc.parse(blob(version=3))

    def test_refuses_a_truncated_blob(self):
        with self.assertRaises(cc.ClipCacheError):
            cc.parse(blob()[:-9])

    def test_refuses_bytes_after_the_trailer(self):
        with self.assertRaises(cc.ClipCacheError):
            cc.parse(blob() + b"\0")

    def test_refuses_a_channel_tail_that_is_not_zero(self):
        with self.assertRaisesRegex(cc.ClipCacheError, "tail"):
            cc.parse(blob(rot_tail_nonzero=True))

    def test_refuses_nonzero_bytes_after_the_frame_table(self):
        with self.assertRaisesRegex(cc.ClipCacheError, "zero"):
            cc.parse(blob(tail=b"\x00\x01"))

    def test_refuses_a_frame_table_for_another_bone_count(self):
        data = bytearray(blob())
        # the byte for the table's bone count sits 8 bytes after the root channel's end
        at = len(data) - 4 - 2 - 4 - 2   # trailer, tail, table word, then the u8 pair
        self.assertEqual(data[at], 2)
        data[at] = 3
        with self.assertRaisesRegex(cc.ClipCacheError, "bone"):
            cc.parse(bytes(data))

    def test_refuses_a_blob_with_no_bones(self):
        with self.assertRaisesRegex(cc.ClipCacheError, "bone"):
            cc.parse(struct.pack("<5I", 2, 0, 1, 1, 0))


class PackTests(unittest.TestCase):
    def test_refuses_a_component_wider_than_its_bits(self):
        p = cc.parse(blob())
        p.bones[0].rotation.keys[0].comps = (16, 0, 0)       # 4 bits hold 0..15
        with self.assertRaisesRegex(cc.ClipCacheError, "bits"):
            cc.pack(p)

    def test_refuses_a_time_wider_than_its_bits(self):
        p = cc.parse(blob())
        p.root.keys[1].time = 16                              # 4 time bits hold 0..15
        with self.assertRaisesRegex(cc.ClipCacheError, "bits"):
            cc.pack(p)

    def test_refuses_a_table_entry_wider_than_the_index_bits(self):
        p = cc.parse(blob())
        p.table[0][0] = 2                                     # 1 bit holds 0..1
        with self.assertRaisesRegex(cc.ClipCacheError, "bits"):
            cc.pack(p)

    def test_a_changed_field_changes_the_bytes(self):
        p = cc.parse(blob())
        p.bones[0].rotation.keys[0].comps = (2, 2, 3)
        self.assertNotEqual(cc.pack(p), blob())


EPS = 1.1920928955078125e-07      # FLT_EPSILON: the Kit widens every channel's range by this on both sides
LOOSE = 1e-2


def z_track(angles):
    """Quaternions (w, x, y, z) for rotations of `angles` radians about Z."""
    return np.array([[math.cos(a / 2), 0.0, 0.0, math.sin(a / 2)] for a in angles])


def make_master(tracks, root=None, first_time=0):
    n = len(tracks[0])
    times = np.arange(first_time, first_time + n, dtype=float)
    return cc.MasterKeys([times.copy() for _ in tracks], [np.asarray(t, float) for t in tracks],
                         times.copy() if root is not None else np.zeros(0),
                         np.asarray(root, float) if root is not None else np.zeros((0, 3)))


def angle_between(a, b):
    return 2 * math.acos(min(1.0, abs(sum(x * y for x, y in zip(a, b)))))


class EncodeTests(unittest.TestCase):
    def encode(self, master, first=0, last=10, tol=LOOSE, **kw):
        return cc.encode(master, first, last, [tol] * len(master.rot_times), **kw)

    def test_a_straight_motion_keeps_its_first_and_last_frame_only(self):
        p = self.encode(make_master([z_track([0.01 * t for t in range(11)])]))
        self.assertEqual([k.time for k in p.bones[0].rotation.keys], [0, 10])

    def test_a_key_is_kept_where_the_motion_bends(self):
        angles = [0.01 * t for t in range(6)] + [0.05 - 0.01 * t for t in range(1, 6)]
        p = self.encode(make_master([z_track(angles)]), tol=1e-3)
        self.assertEqual([k.time for k in p.bones[0].rotation.keys], [0, 5, 10])

    def test_a_zero_tolerance_keeps_every_frame_of_a_curve(self):
        p = self.encode(make_master([z_track([math.sin(t) for t in range(11)])]), tol=1e-4)
        self.assertEqual([k.time for k in p.bones[0].rotation.keys], list(range(11)))

    def test_the_reduction_tolerance_is_eight_tenths_of_the_bone_tolerance(self):
        # the middle frame is 0.02 rad off the line between its neighbours: kept while 0.8 x tolerance < 0.02
        m = make_master([z_track([0.0, 0.02, 0.0])])
        self.assertEqual(len(cc.encode(m, 0, 2, [0.024]).bones[0].rotation.keys), 3)
        self.assertEqual(len(cc.encode(m, 0, 2, [0.026]).bones[0].rotation.keys), 2)

    def test_the_header_fields_the_gate_owns(self):
        m = make_master([z_track([0.0] * 12), z_track([0.1 * t for t in range(12)])], root=[[0, 0, 0]] * 12)
        p = self.encode(m, first=2, last=7)
        self.assertEqual((p.version, p.flags, p.start_key, p.end_key, p.last_key, p.frame_count), (2, 1, 2, 7, 7, 6))
        self.assertEqual(len(p.bones), 2)
        self.assertEqual(p.bones[0].rotation.time_bits, 3)             # bit length of 7
        self.assertEqual(p.root.time_bits, 3)
        self.assertEqual(p.bones[1].rotation.keys[0].time, 2)
        self.assertEqual(p.bones[1].rotation.keys[-1].time, 7)

    def test_the_frame_table_is_the_last_key_at_or_before_each_frame(self):
        angles = [0.01 * t for t in range(6)] + [0.05 - 0.01 * t for t in range(1, 6)]
        p = self.encode(make_master([z_track(angles), z_track([0.0] * 11)]), tol=1e-3)
        self.assertEqual([row[0] for row in p.table], [0, 0, 0, 0, 0, 1, 1, 1, 1, 1, 2])
        self.assertEqual([row[1] for row in p.table], [0] * 10 + [1])
        self.assertEqual(p.index_bits, 2)                              # 3 keys at most: indexes 0..2 need 2 bits

    def test_the_index_width_is_at_least_one_bit(self):
        p = self.encode(make_master([z_track([0.0] * 11)]), first=5, last=5)     # one frame: one key, index 0
        self.assertEqual((p.frame_count, p.index_bits), (1, 1))

    def test_the_size_trailer_is_the_rule(self):
        p = self.encode(make_master([z_track([0.05 * t for t in range(11)])], root=[[0.1 * t, 0, 0] for t in range(11)]))
        self.assertEqual(p.trailer, cc.size_in_bytes(p))
        self.assertEqual(cc.pack(cc.parse(cc.pack(p))), cc.pack(p))

    def test_the_range_is_the_data_range_widened_by_flt_epsilon(self):
        ch = self.encode(make_master([z_track([0.0] * 11)])).bones[0].rotation
        self.assertEqual((ch.bits, ch.min, ch.max), (1, -EPS, EPS))     # the Kit's own channel for all-zero components
        self.assertEqual([k.comps for k in ch.keys], [(1, 1, 1)] * 2)

    def test_a_larger_tolerance_never_needs_more_bits(self):
        m = make_master([z_track([0.3 * math.sin(t) for t in range(11)])])
        tight = self.encode(m, tol=1e-4).bones[0].rotation.bits
        loose = self.encode(m, tol=1e-1).bones[0].rotation.bits
        self.assertLess(loose, tight)

    def test_the_chosen_bits_meet_the_quantisation_tolerance_and_one_less_does_not(self):
        m = make_master([z_track([0.3 * math.sin(t) for t in range(11)])])
        tol = 1e-3
        ch = self.encode(m, tol=tol).bones[0].rotation
        q_tol = 0.2 * tol

        def worst(bits):
            M = (1 << bits) - 1
            top = 0.0
            for k in ch.keys:
                want = m.rot_quats[0][k.time]
                drop = k.selector >> 1
                comps = [x for j, x in enumerate(want if want[drop] >= 0 else -want) if j != drop]
                deq = [ch.min + round((x - ch.min) / (ch.max - ch.min) * M) / M * (ch.max - ch.min) for x in comps]
                q = list(deq)
                q.insert(drop, math.sqrt(max(0.0, 1 - sum(x * x for x in deq))))
                top = max(top, angle_between(q, want))
            return top

        self.assertLessEqual(worst(ch.bits), q_tol)
        self.assertGreater(worst(ch.bits - 1), q_tol)

    def test_a_sign_flip_of_the_same_rotation_adds_no_key(self):
        track = z_track([0.01 * t for t in range(11)])
        track[3:7] *= -1                                               # the same rotations, the other hemisphere
        p = self.encode(make_master([track]))
        self.assertEqual([k.time for k in p.bones[0].rotation.keys], [0, 10])

    def test_the_first_frame_is_made_w_positive_and_the_negate_bit_follows(self):
        def bits(track):
            return [k.selector & 1 for k in cc.encode(make_master([track]), 0, 2, [1e-6]).bones[0].rotation.keys]

        self.assertEqual(bits(z_track([0.0, 0.01, 0.02])), [0, 0])
        self.assertEqual(bits(-z_track([0.0, 0.01, 0.02])), [0, 0])       # w < 0 on the first frame: the track is flipped
        # 3.3 rad about Z: w = cos 1.65 < 0, so the track is flipped to w > 0, which makes the largest component (z) negative
        self.assertEqual(bits(z_track([3.3, 3.31, 3.32])), [1, 1])
        flipped = z_track([0.0, 0.01, 0.02])
        flipped[1:] *= -1                                              # a jump to the other hemisphere is undone
        self.assertEqual(bits(flipped), [0, 0])

    def test_decoded_keys_are_the_masters_rotations(self):
        m = make_master([z_track([0.5 * math.sin(t) for t in range(11)])])
        p = self.encode(m, tol=1e-4)
        for k in p.bones[0].rotation.keys:
            self.assertLess(angle_between(cc.key_quaternion(p.bones[0].rotation, k), m.rot_quats[0][k.time]), 2.1e-5)

    def test_a_root_motion_in_a_line_keeps_two_keys_within_ten_micrometres(self):
        m = make_master([z_track([0.0] * 11)], root=[[0.1 * t, 0.0, 0.5] for t in range(11)])
        p = self.encode(m)
        self.assertEqual([k.time for k in p.root.keys], [0, 10])
        for k in p.root.keys:
            self.assertLessEqual(math.dist(cc.key_position(p.root, k), m.root_pos[k.time]), 1e-5)
        self.assertEqual(p.flags & cc.FLAG_ROOT, cc.FLAG_ROOT)

    def test_the_root_bits_meet_the_distance_tolerance_and_one_less_does_not(self):
        root = [[0.3 * math.sin(t), 0.2 * math.cos(1.3 * t), 0.1 * t] for t in range(11)]
        m = make_master([z_track([0.0] * 11)], root=root)
        p = self.encode(m, root_tolerance=1e-4)
        ch = p.root

        def worst(bits):
            M = (1 << bits) - 1
            return max(math.dist([ch.min + round((x - ch.min) / (ch.max - ch.min) * M) / M * (ch.max - ch.min) for x in root[k.time]], root[k.time])
                       for k in ch.keys)

        self.assertLessEqual(worst(ch.bits), 1e-4)
        self.assertGreater(worst(ch.bits - 1), 1e-4)

    def test_the_root_range_covers_all_three_axes(self):
        m = make_master([z_track([0.0] * 11)], root=[[0.0, 0.0, 2.0 + 0.1 * t] for t in range(11)])
        p = self.encode(m)
        self.assertAlmostEqual(p.root.min, -EPS, places=9)
        self.assertAlmostEqual(p.root.max, 3.0 + EPS, places=6)

    def test_a_root_curve_keeps_a_key_where_it_leaves_the_line_by_over_ten_micrometres(self):
        root = [[0.1 * t, 0.0, 0.0] for t in range(11)]
        root[5][1] = 2e-5
        p = self.encode(make_master([z_track([0.0] * 11)], root=root))
        self.assertIn(5, [k.time for k in p.root.keys])
        self.assertLessEqual(max(math.dist(a, b) for a, b in zip(cc.decode_frames(p)[1], root)), 1e-5)

    def test_a_master_without_root_keys_gives_no_root_channel(self):
        p = self.encode(make_master([z_track([0.0] * 11)]))
        self.assertIsNone(p.root)
        self.assertEqual(p.flags, 0)

    def test_a_root_without_motion_still_has_a_channel(self):
        p = self.encode(make_master([z_track([0.0] * 11)], root=[[0, 0, 0]] * 11))
        self.assertEqual([k.time for k in p.root.keys], [0, 10])
        self.assertEqual((p.root.bits, p.root.min, p.root.max), (1, -EPS, EPS))

    def test_a_reversed_range_is_stored_as_min_and_max(self):
        p = self.encode(make_master([z_track([0.01 * t for t in range(11)])]), first=9, last=2)
        self.assertEqual((p.start_key, p.end_key, p.frame_count), (2, 9, 8))

    def test_the_start_is_not_before_the_masters_first_key(self):
        p = self.encode(make_master([z_track([0.01 * t for t in range(11)])], first_time=1), first=0, last=10)
        self.assertEqual(p.start_key, 1)

    def test_refuses_a_fractional_range(self):
        with self.assertRaisesRegex(cc.ClipCacheError, "fraction"):
            self.encode(make_master([z_track([0.0] * 11)]), first=4.95, last=10)
        with self.assertRaisesRegex(cc.ClipCacheError, "fraction"):
            self.encode(make_master([z_track([0.0] * 11)]), first=0, last=9.5)

    def test_refuses_a_range_past_the_masters_last_key(self):
        with self.assertRaisesRegex(cc.ClipCacheError, "last key"):
            self.encode(make_master([z_track([0.0] * 11)]), first=0, last=11)

    def test_refuses_a_bone_with_no_keys(self):
        m = make_master([z_track([0.0] * 11), z_track([0.0] * 11)])
        m.rot_times[1] = np.zeros(0)
        m.rot_quats[1] = np.zeros((0, 4))
        with self.assertRaisesRegex(cc.ClipCacheError, "bone 1"):
            self.encode(m)

    def test_refuses_a_tolerance_list_of_the_wrong_length(self):
        with self.assertRaisesRegex(cc.ClipCacheError, "tolerance"):
            cc.encode(make_master([z_track([0.0] * 11)]), 0, 10, [LOOSE, LOOSE])

    def test_refuses_a_negative_tolerance(self):
        with self.assertRaisesRegex(cc.ClipCacheError, "tolerance"):
            cc.encode(make_master([z_track([0.0] * 11)]), 0, 10, [-1.0])

    def test_refuses_a_bone_that_no_bit_width_can_hold(self):
        m = make_master([z_track([0.5 * math.sin(t) for t in range(11)])])
        with self.assertRaisesRegex(cc.ClipCacheError, "bits"):
            self.encode(m, tol=1e-12)

    def test_refuses_a_master_with_a_nan_rotation(self):
        track = z_track([0.0] * 11)
        track[4, 0] = float("nan")
        with self.assertRaisesRegex(cc.ClipCacheError, "bone 0"):
            self.encode(make_master([track]))


class DecodeTests(unittest.TestCase):
    def test_decode_frames_interpolates_between_kept_keys(self):
        m = make_master([z_track([0.01 * t for t in range(11)])], root=[[0.1 * t, 0, 0] for t in range(11)])
        p = cc.encode(m, 0, 10, [LOOSE])
        rot, root = cc.decode_frames(p)
        self.assertEqual(rot.shape, (11, 1, 4))
        self.assertEqual(root.shape, (11, 3))
        for f in range(11):
            self.assertLess(angle_between(rot[f, 0], m.rot_quats[0][f]), 1e-3)
            self.assertLessEqual(math.dist(root[f], m.root_pos[f]), 1e-5)

    def test_decode_frames_has_no_root_when_the_blob_has_none(self):
        p = cc.encode(make_master([z_track([0.0] * 11)]), 0, 10, [LOOSE])
        self.assertIsNone(cc.decode_frames(p)[1])


class ToleranceTests(unittest.TestCase):
    def test_a_kept_middle_frame_bounds_the_tolerance_from_above(self):
        q = z_track([0.0, 0.02, 0.0])
        lo, hi = cc.reduction_interval(q, [0, 1, 2])
        self.assertEqual(lo, 0.0)
        self.assertAlmostEqual(hi, 0.02, places=9)

    def test_a_dropped_middle_frame_bounds_the_tolerance_from_below(self):
        lo, hi = cc.reduction_interval(z_track([0.0, 0.02, 0.0]), [0, 2])
        self.assertAlmostEqual(lo, 0.02, places=9)
        self.assertEqual(hi, math.inf)

    def test_the_interval_encloses_the_tolerance_the_encoder_used(self):
        m = make_master([z_track([0.01 * t if t < 6 else 0.12 - 0.01 * t for t in range(12)])])
        tol = 0.004
        kit = cc.encode(m, 0, 11, [tol])
        lo, hi = cc.clip_intervals(m, 0, 11, kit)[0]
        self.assertLessEqual(lo, cc.REDUCTION_SHARE * tol)
        self.assertGreater(hi, cc.REDUCTION_SHARE * tol)

    def test_the_interval_of_a_clip_with_another_key_range_is_refused(self):
        m = make_master([z_track([0.0] * 12)])
        kit = cc.encode(m, 0, 11, [LOOSE])
        with self.assertRaisesRegex(cc.ClipCacheError, "key range"):
            cc.clip_intervals(m, 0, 10, kit)

    def test_a_table_reads_a_bone_tolerance_as_the_value_most_clips_contain(self):
        t = cc.ToleranceTable()
        t.add("sk", "a", [(0.002, 0.01), (0.001, 0.5)])
        t.add("sk", "b", [(0.003, 0.02), (0.0005, 0.4)])
        got = t.tolerances("sk")
        self.assertAlmostEqual(got[0], 0.003 / 0.8, places=9)
        self.assertAlmostEqual(got[1], 0.001 / 0.8, places=9)
        self.assertGreaterEqual(cc.REDUCTION_SHARE * got[0], 0.003)      # never a hair below what the Kit accepted

    def test_a_clip_the_rule_cannot_reproduce_does_not_move_the_tolerance(self):
        t = cc.ToleranceTable()
        t.add("sk", "a", [(0.002, 0.003)])
        t.add("sk", "b", [(0.0021, 0.0031)])
        t.add("sk", "outlier", [(0.005, 0.01)])                           # its lo is above what the others' hi allows
        self.assertAlmostEqual(t.tolerances("sk")[0], 0.0021 / 0.8, places=9)
        self.assertEqual(t.bounds("sk")[0], [0.005])                      # the plain bounds still show it

    def test_an_interval_with_no_tolerance_in_it_counts_for_nothing(self):
        t = cc.ToleranceTable()
        t.add("sk", "a", [(0.002, 0.003)])
        t.add("sk", "bad", [(0.0025, 0.0015)])                           # hi below lo: no tolerance makes these keys
        self.assertAlmostEqual(t.tolerances("sk")[0], 0.002 / 0.8, places=9)

    def test_on_a_tie_the_least_tolerance_wins(self):
        t = cc.ToleranceTable()
        t.add("sk", "a", [(0.002, 0.003)])
        t.add("sk", "b", [(0.005, 0.006)])
        self.assertAlmostEqual(t.tolerances("sk")[0], 0.002 / 0.8, places=9)

    def test_a_table_can_leave_one_clip_out(self):
        t = cc.ToleranceTable()
        t.add("sk", "a", [(0.002, 0.004)])
        t.add("sk", "b", [(0.003, 0.005)])
        t.add("sk", "c", [(0.0031, 0.0049)])
        self.assertAlmostEqual(t.tolerances("sk", exclude="c")[0], 0.003 / 0.8, places=9)
        self.assertAlmostEqual(t.tolerances("sk", exclude="b")[0], 0.0031 / 0.8, places=9)

    def test_a_table_refuses_a_skeleton_it_has_not_seen_and_one_with_only_the_left_out_clip(self):
        t = cc.ToleranceTable()
        t.add("sk", "a", [(0.002, 1.0)])
        with self.assertRaisesRegex(cc.ClipCacheError, "no clip"):
            t.tolerances("other")
        with self.assertRaisesRegex(cc.ClipCacheError, "no clip"):
            t.tolerances("sk", exclude="a")

    def test_a_table_refuses_a_bone_no_clip_has_fixed(self):
        t = cc.ToleranceTable()
        t.add("sk", "a", [(0.002, 1.0), (0.0, 0.3)])
        with self.assertRaisesRegex(cc.ClipCacheError, r"bones \[1\]"):
            t.tolerances("sk")

    def test_a_table_survives_json(self):
        t = cc.ToleranceTable()
        t.add("sk", "a", [(0.002, math.inf), (0.001, 0.5)])
        again = cc.ToleranceTable.from_json(json.loads(json.dumps(t.to_json())))
        self.assertEqual(again.tolerances("sk"), t.tolerances("sk"))

    def test_a_table_read_from_json_refuses_a_bone_it_has_no_tolerance_for(self):
        again = cc.ToleranceTable.from_json({"sk": {"clips": 5, "reduction_tolerance": [0.002, 0.0]}})
        with self.assertRaisesRegex(cc.ClipCacheError, r"bones \[1\]"):
            again.tolerances("sk")


G_SKELETON, G_MASTER, G_CLIP, G_MASTER_PKG, G_CLIP_PKG = (uuid.UUID(int=n).bytes_le for n in (11, 12, 13, 14, 15))
SKELETAL = bytes.fromhex("07b0faba3f7e3f45bac6e7640043112b")
ANIM_DEF = bytes.fromhex("6d817dd0ed3c1c42a6afb793e75dc2be")
CLIP_TYPE = bytes.fromhex("c809655063e5a44cb166a53b92e913a7")


def track(times, values):
    return bytes(8) + struct.pack("<I", len(times)) + struct.pack("<%df" % len(times), *times) + b"".join(
        struct.pack("<4f", *v) for v in values)


def root_xyz(t):
    return (0.1 * t, 0.003 * math.sin(t), 0.0)


def anim_data(angles, root=None):
    """One bone turning about Z, and a root that moves along X (with a wobble in Y) when `root` is given."""
    n = len(angles)
    times = list(range(n))
    out = struct.pack("<i", 4) + b"walk" + struct.pack("<i", 1)
    out += track(times, [(math.cos(a / 2), 0, 0, math.sin(a / 2)) for a in angles]) + track([], [])
    out += (track(times, [(*root_xyz(t), 0) for t in times]) if root else track([], [])) + track([], [])
    return out


def animation_item(guid, data, bones=1, frames=12):
    meta = bytes(21) + G_SKELETON + struct.pack("<ii", bones, frames)
    item = build_item(SKELETAL, "walk", guid, meta, [data])
    toc = bytearray(item.toc)
    toc[item.segments[0].entry_pos + 40:item.segments[0].entry_pos + 56] = ANIM_DEF
    out, end = tcm._read_item(bytes(toc), 0, 2)
    assert end == len(toc)
    out.blobs = list(item.blobs)
    return out


def clip_item(name, guid, master, first=0.0, last=11.0):
    meta = struct.pack("<I3f", 6, 1.0, first, last) + bytes(16) + master + b"flags"
    return build_item(CLIP_TYPE, name, guid, meta)


class CookTests(unittest.TestCase):
    ANGLES = [0.01 * t for t in range(6)] + [0.05 - 0.01 * t for t in range(1, 7)]

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.mod = Module(Path(self.tmp.name))
        self.data = anim_data(self.ANGLES, root=True)
        self.mod.package("walk_geo.tpac", G_MASTER_PKG, [animation_item(G_MASTER, self.data)])
        self.clip = clip_item("anim_walk", G_CLIP, G_MASTER)
        self.path = self.mod.package("anim_walk_anm.tpac", G_CLIP_PKG, [self.clip])
        self.table = Path(self.tmp.name) / "tolerances.json"
        self.write_table({str(uuid.UUID(bytes_le=G_SKELETON)): {"clips": 3, "reduction_tolerance": [0.0008]}})

    def write_table(self, data):
        self.table.write_text(json.dumps(data), encoding="utf-8")

    def cook(self, *extra, path=None, running=lambda: []):
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = cc.main(["cook", str(path or self.path), "--tolerances", str(self.table), *extra], running=running)
        return code, buf.getvalue()

    def target(self):
        return self.mod.rdc_path(G_CLIP_PKG)

    def test_a_dry_run_writes_nothing(self):
        code, out = self.cook()
        self.assertEqual(code, 0, out)
        self.assertIn("dry run", out)
        self.assertFalse(self.target().exists())

    def test_apply_writes_the_clips_row_and_reads_it_back(self):
        code, out = self.cook("--apply")
        self.assertEqual(code, 0, out)
        self.assertIn("written and read back", out)
        entries = rdc.read(self.target().read_bytes())
        self.assertEqual(len(entries), 1)
        e = entries[0]
        self.assertEqual((e.owner, e.data_id, e.type_guid, e.version), (G_CLIP, G_CLIP, rdc.OPTIMIZED_ANIMATION_TYPE, 2))
        blob = rdc.payload(e)
        p = cc.parse(blob)
        self.assertEqual((p.start_key, p.end_key, p.frame_count, len(p.bones)), (0, 11, 12, 1))
        self.assertEqual(p.trailer, cc.size_in_bytes(p))

    def test_the_rows_hashes_are_the_masters_key_data_and_the_clip_record(self):
        self.cook("--apply")
        e = rdc.read(self.target().read_bytes())[0]
        self.assertEqual(e.hashes[:8], struct.pack("<Q", xxhash.xxh64(self.data, seed=0).intdigest()))
        self.assertEqual(e.hashes[8:16], self.clip.checksum)
        self.assertEqual(e.hashes[16:], bytes(48))

    def test_the_cooked_blob_is_the_encoder_s_for_the_masters_keys(self):
        self.cook("--apply")
        blob = rdc.payload(rdc.read(self.target().read_bytes())[0])
        n = len(self.ANGLES)
        master = cc.MasterKeys([np.arange(n, dtype=float)], [z_track(self.ANGLES)], np.arange(n, dtype=float),
                               np.array([root_xyz(t) for t in range(n)]))
        want = cc.pack(cc.encode(master, 0, 11, [0.0008 / 0.8 * (1 + cc.ROUNDING_GUARD)]))
        self.assertEqual(blob, want)

    def test_a_second_run_reports_already_cooked(self):
        self.cook("--apply")
        code, out = self.cook("--apply")
        self.assertEqual(code, 0, out)
        self.assertIn("already cooked", out)

    def test_apply_exits_2_while_the_game_or_kit_runs_and_writes_nothing(self):
        code, out = self.cook("--apply", running=lambda: ["bannerlord.exe"])
        self.assertEqual(code, 2, out)
        self.assertFalse(self.target().exists())

    def test_a_dry_run_does_not_ask_about_running_processes(self):
        code, _ = self.cook(running=lambda: ["bannerlord.exe"])
        self.assertEqual(code, 0)

    def test_never_overwrites_a_file_that_differs(self):
        self.target().write_bytes(b"not a cache file")
        code, out = self.cook("--apply")
        self.assertEqual(code, 1, out)
        self.assertEqual(self.target().read_bytes(), b"not a cache file")

    def test_refuses_while_a_kit_write_is_pending(self):
        Path(str(self.target()) + ".rtemp").write_bytes(b"x")
        code, out = self.cook("--apply")
        self.assertEqual(code, 1, out)
        self.assertFalse(self.target().exists())

    def test_refuses_a_package_with_an_item_that_is_not_a_clip(self):
        other = self.mod.package("mixed_anm.tpac", uuid.UUID(int=77).bytes_le,
                                 [self.clip, build_item(tcm.METAMESH_TYPE_GUID, "mesh", uuid.UUID(int=78).bytes_le, b"m", [b"edit"])])
        code, out = self.cook("--apply", path=other)
        self.assertEqual(code, 1, out)
        self.assertIn("not an animation clip", out)

    def test_refuses_a_clip_whose_master_is_in_no_scanned_module(self):
        lone = self.mod.package("lone_anm.tpac", uuid.UUID(int=79).bytes_le, [clip_item("anim_lone", uuid.UUID(int=80).bytes_le, uuid.UUID(int=99).bytes_le)])
        code, out = self.cook("--apply", path=lone)
        self.assertEqual(code, 1, out)
        self.assertIn("master animation is in no scanned module", out)

    def test_a_master_in_another_module_is_found_with_masters_module(self):
        far = Module(Path(self.tmp.name), "Far")
        master = uuid.UUID(int=90).bytes_le
        far.package("far_geo.tpac", uuid.UUID(int=91).bytes_le, [animation_item(master, self.data)])
        clip = self.mod.package("far_anm.tpac", uuid.UUID(int=92).bytes_le, [clip_item("anim_far", uuid.UUID(int=93).bytes_le, master)])
        self.assertEqual(self.cook(path=clip)[0], 1)
        code, out = self.cook("--masters-module", str(far.root), "--apply", path=clip)
        self.assertEqual(code, 0, out)

    def test_refuses_a_skeleton_the_table_does_not_know(self):
        self.write_table({str(uuid.UUID(int=1)): {"clips": 1, "reduction_tolerance": [0.001]}})
        code, out = self.cook("--apply")
        self.assertEqual(code, 1, out)
        self.assertIn("no clip of skeleton", out)
        self.assertFalse(self.target().exists())

    def test_refuses_a_clip_with_a_fractional_range(self):
        bad = self.mod.package("frac_anm.tpac", uuid.UUID(int=81).bytes_le, [clip_item("anim_frac", uuid.UUID(int=82).bytes_le, G_MASTER, first=4.95)])
        code, out = self.cook("--apply", path=bad)
        self.assertEqual(code, 1, out)
        self.assertIn("fraction", out)

    def test_refuses_an_unreadable_table(self):
        self.table.write_text("{", encoding="utf-8")
        self.assertEqual(self.cook()[0], 1)
        self.table.unlink()
        self.assertEqual(self.cook()[0], 1)

    def test_refuses_a_package_outside_a_module_without_rdc_dir(self):
        loose = Path(self.tmp.name) / "loose_anm.tpac"
        loose.write_bytes(self.path.read_bytes())
        code, out = self.cook(path=loose)
        self.assertEqual(code, 1, out)
        self.assertIn("--rdc-dir", out)

    def test_writes_into_the_rdc_dir_it_is_given(self):
        scratch = Path(self.tmp.name) / "scratch"
        scratch.mkdir()
        code, out = self.cook("--rdc-dir", str(scratch), "--apply")
        self.assertEqual(code, 0, out)
        self.assertTrue((scratch / rdc.rdc_name(G_CLIP_PKG)).is_file())
        self.assertFalse(self.target().exists())

    def test_refuses_a_cache_folder_that_does_not_exist(self):
        code, _ = self.cook("--rdc-dir", str(Path(self.tmp.name) / "nowhere"))
        self.assertEqual(code, 1)

    def test_the_cooked_file_passes_the_checker(self):
        self.cook("--apply")
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = rdc.main(["check", "--module", str(self.mod.root)])
        self.assertEqual(code, 0, buf.getvalue())
        self.assertIn("clips=1", buf.getvalue())


class GateTests(unittest.TestCase):
    """`run_gate` over a synthetic module whose rows the encoder itself wrote, with one clip broken at a time."""
    ANGLES = [0.2 * math.sin(0.6 * t) for t in range(14)]
    TOL = 0.0008

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.mod = Module(Path(self.tmp.name))
        n = len(self.ANGLES)
        self.data = anim_data(self.ANGLES, root=True)
        self.mod.package("walk_geo.tpac", G_MASTER_PKG, [animation_item(G_MASTER, self.data, frames=n)])
        self.master = cc.MasterKeys([np.arange(n, dtype=float)], [z_track(self.ANGLES)], np.arange(n, dtype=float),
                                    np.array([root_xyz(t) for t in range(n)]))
        self.master_hash = struct.pack("<Q", xxhash.xxh64(self.data, seed=0).intdigest())
        self.count = 0

    def add(self, first=0.0, last=13.0, tol=TOL, root_tol=cc.ROOT_TOLERANCE, change=None, entry_change=None, master_hash=None, record=None):
        self.count += 1
        n = self.count
        item = clip_item(f"clip{n}", uuid.UUID(int=500 + n).bytes_le, G_MASTER, *(record or (first, last)))
        path = self.mod.package(f"clip{n}_anm.tpac", uuid.UUID(int=600 + n).bytes_le, [item])
        record = cc.package_clips(path)[0]
        kit = cc.encode(self.master, first, last, [tol / 0.8], root_tol)
        if change:
            change(kit)
        entry = cc.clip_row(record, master_hash or self.master_hash, cc.pack(kit))
        if entry_change:
            entry = entry_change(entry)
        self.mod.cache(record.package_guid, rdc.pack([entry]))

    def gate(self, fixed=True):
        table = cc.ToleranceTable.from_json({str(uuid.UUID(bytes_le=G_SKELETON)): {"clips": 9, "reduction_tolerance": [self.TOL]}}) if fixed else None
        return cc.run_gate(self.mod.root, [], log=lambda *_: None, fixed=table)["count"]

    def good(self, n=3):
        for first, last in [(0, 13), (0, 9), (2, 13), (1, 12)][:n]:
            self.add(float(first), float(last))

    def test_a_clip_alone_is_refused_for_want_of_a_sibling(self):
        self.add()
        self.assertEqual(self.gate(fixed=False).get("refused: no other clip on the skeleton"), 1)

    def test_clips_cooked_the_way_the_encoder_does_match_in_every_field(self):
        self.good(3)
        c = self.gate()
        self.assertEqual(c["clips"], 3)
        self.assertEqual(c["encoded"], 3)
        for name in ("header version", "header flags", "header start_key", "header end_key", "header last_key", "header frame_count",
                     "row key", "row version", "row h1", "row h2", "row hash block", "rotation keys", "root keys", "time bits",
                     "index bits", "size trailer", "bone count"):
            self.assertEqual(c[f"{name} exact"], 3, name)
        self.assertEqual(c["root error not worse"], 3)
        self.assertEqual(c["rotation error not worse (clip max)"], 3)
        self.assertFalse([k for k in c if "DIFFER" in k or "WORSE" in k], c)

    def broken(self, **kw):
        self.good(3)
        self.add(**kw)
        return self.gate()

    def test_a_wrong_data_version_is_caught(self):
        import dataclasses
        c = self.broken(entry_change=lambda e: dataclasses.replace(e, version=1))
        self.assertEqual(c["row version DIFFERS"], 1)
        self.assertEqual(c["row version exact"], 3)

    def test_a_wrong_master_hash_is_caught(self):
        c = self.broken(master_hash=b"\x01" * 8)
        self.assertEqual(c["row h1 DIFFERS"], 1)
        self.assertNotIn("row h2 DIFFERS", c)

    def test_a_wrong_record_checksum_is_caught(self):
        import dataclasses
        c = self.broken(entry_change=lambda e: dataclasses.replace(e, hashes=e.hashes[:8] + b"\x02" * 8 + e.hashes[16:]))
        self.assertEqual(c["row h2 DIFFERS"], 1)
        self.assertNotIn("row h1 DIFFERS", c)

    def test_a_dirty_hash_block_is_caught(self):
        import dataclasses
        c = self.broken(entry_change=lambda e: dataclasses.replace(e, hashes=e.hashes[:16] + b"\x03" + e.hashes[17:]))
        self.assertEqual(c["row hash block DIFFERS"], 1)
        self.assertNotIn("row h1 DIFFERS", c)

    def test_a_wrong_flag_is_caught(self):
        c = self.broken(change=lambda p: setattr(p, "flags", 0))
        self.assertEqual(c["header flags DIFFERS"], 1)

    def test_a_wrong_key_range_is_caught(self):
        c = self.broken(change=lambda p: setattr(p, "start_key", 1))
        self.assertEqual(c["header start_key DIFFERS"], 1)

    def test_a_wrong_frame_count_is_caught(self):
        c = self.broken(change=lambda p: setattr(p, "frame_count", 3) or setattr(p, "table", p.table[:3]))
        self.assertEqual(c["header frame_count DIFFERS"], 1)

    def test_a_wrong_size_trailer_is_caught(self):
        c = self.broken(change=lambda p: setattr(p, "trailer", p.trailer + 1))
        self.assertEqual(c["size trailer DIFFERS"], 1)
        self.assertEqual(c["size trailer exact"], 3)

    def test_another_key_count_is_caught(self):
        c = self.broken(tol=0.5)
        self.assertEqual(c["rotation keys DIFFER"], 1)

    def test_another_root_key_count_is_caught(self):
        c = self.broken(root_tol=0.5)
        self.assertEqual(c["root keys DIFFER"], 1)

    def test_a_kit_row_with_less_error_than_the_encoder_makes_is_reported_worse(self):
        c = self.broken(tol=1e-5)
        self.assertEqual(c["rotation error WORSE (clip max)"], 1)
        self.assertEqual(c["rotation error WORSE (some bone)"], 1)

    def test_a_clip_with_a_fractional_range_is_refused_and_counted(self):
        self.good(3)
        self.add(record=(0.5, 13.0))                       # the Kit's row is for 0 to 13; the record names a fraction
        self.assertEqual(self.gate().get("refused: fraction in the clip range"), 1)

    def test_a_clip_whose_master_is_missing_is_counted(self):
        self.good(3)
        item = clip_item("orphan", uuid.UUID(int=700).bytes_le, uuid.UUID(int=701).bytes_le, 0.0, 13.0)
        path = self.mod.package("orphan_anm.tpac", uuid.UUID(int=702).bytes_le, [item])
        record = cc.package_clips(path)[0]
        self.mod.cache(record.package_guid, rdc.pack([cc.clip_row(record, b"h" * 8, cc.pack(cc.encode(self.master, 0, 13, [0.001])))]))
        self.assertEqual(self.gate()["master not found"], 1)


class CensusTests(unittest.TestCase):
    def census(self, payloads):
        from tools.tests.test_tpac_rdc import rdc_bytes, rdc_entry
        with tempfile.TemporaryDirectory() as tmp:
            mod = Module(Path(tmp))
            rows = [rdc_entry(uuid.UUID(int=100 + n).bytes_le, uuid.UUID(int=100 + n).bytes_le, rdc.OPTIMIZED_ANIMATION_TYPE, data, version=2)
                    for n, data in enumerate(payloads)]
            mod.cache(uuid.UUID(int=1).bytes_le, rdc_bytes(rows))
            lines = []
            cc.census(mod.root, lines.append)
        return lines

    def test_it_counts_rows_that_parse_repack_and_keep_the_size_rule(self):
        lines = self.census([blob(), blob(flags=0, root_keys=())])
        self.assertEqual(lines[0], "clip rows 2: parse 2, re-pack identical 2, size trailer rule holds 2")
        self.assertTrue(any("no root channel" in line for line in lines))
        self.assertTrue(any(line.startswith("  bones: 2:2") for line in lines))

    def test_a_row_with_a_wrong_trailer_parses_but_breaks_the_size_rule(self):
        self.assertEqual(self.census([blob(trailer=5)])[0], "clip rows 1: parse 1, re-pack identical 1, size trailer rule holds 0")

    def test_a_row_that_does_not_parse_is_named_with_its_owner(self):
        lines = self.census([blob(version=3)])
        self.assertEqual(lines[0], "clip rows 1: parse 0, re-pack identical 0, size trailer rule holds 0")
        self.assertTrue(any("does not parse (1)" in line and "version" in line for line in lines))


class RowTests(unittest.TestCase):
    def clip(self):
        return cc.ClipRecord("c", Path("c"), G_CLIP_PKG, clip_item("c", G_CLIP, G_MASTER), 0.0, 11.0, G_MASTER)

    def test_a_row_names_the_clip_the_master_and_the_record(self):
        c = self.clip()
        e = cc.clip_row(c, b"M" * 8, b"blob" * 100)
        self.assertEqual((e.owner, e.data_id, e.type_guid, e.version), (G_CLIP, G_CLIP, rdc.OPTIMIZED_ANIMATION_TYPE, 2))
        self.assertEqual(e.hashes, b"M" * 8 + c.item.checksum + bytes(48))
        self.assertEqual(e.raw_size, 400)

    def test_a_blob_that_lz4_shrinks_is_stored_packed_and_one_it_does_not_raw(self):
        small = cc.clip_row(self.clip(), b"M" * 8, bytes(400))
        self.assertTrue(small.packed)
        self.assertEqual(rdc.payload(small), bytes(400))
        noise = bytes(range(256))
        raw = cc.clip_row(self.clip(), b"M" * 8, noise)
        self.assertFalse(raw.packed)
        self.assertEqual(raw.stored, noise)

    def test_the_clip_range_is_read_from_the_record(self):
        self.assertEqual(cc.clip_range(clip_item("c", G_CLIP, G_MASTER, first=3.0, last=9.0)), (3.0, 9.0))


if __name__ == "__main__":
    unittest.main()
