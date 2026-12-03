#!/usr/bin/env python3
"""Read and write the cache blob of an animation clip: the data of a `.rdc` row of type 6f131e6c
("Optimized animation", data version 2). `cook` gives a clip package its cache file with no Modding
Kit save. Dry run by default; `--apply` writes; never over a file.

WHY THIS EXISTS. A clip package in a loose `Assets/` tree holds the clip record only. The keys the
game plays are in `<module>/RuntimeDataCache/<package GUID>.rdc`, an encoding of the master
animation's keys over the clip's range (#1683). Until this tool only the Kit wrote the file.

THE LAYOUT, the measurements and the open points: docs/reference/rdc-format.md "The clip cache blob".
WHERE THIS COMES FROM. The blob layout, the size rule and the encoder's steps were read from the
Bannerlord Editor-Free SDK (MIT License, Copyright (c) 2026 theartur2000, read at commit 21190772,
tpac.py and tw_formats.py), which targets game v1.4.8. A behavioural port, written again here; no
code is copied. Every rule was then measured on the live Armory (v1.5.7).

Usage:
  python tools/tpac_clip_cache.py cook <clip_anm.tpac> [--masters-module <module> ...]
                                  [--rdc-dir <folder>] [--apply]

The library part: `parse(blob)` and `pack(parsed)` are exact inverses on every row the Kit wrote.
"""
from __future__ import annotations

import argparse
import json
import math
import os
import struct
import sys
import uuid
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import tpac_anim  # noqa: E402
import tpac_clone_metamesh as tcm  # noqa: E402
import tpac_rdc  # noqa: E402

BLOB_VERSION = 2
FLAG_ROOT = 1               # a root position channel is present
FLAG_RAW_POSITIONS = 4      # some bone carries raw position keys
SIZE_BASE = 0x60
SIZE_PER_BONE = 0x4A
SIZE_TABLE_EXTRA = 0x2A
SIZE_PER_RAW_KEY = 20
MAX_BONES = 255             # the frame table counts bones in one byte
MAX_FRAMES = 1 << 20
FLT_EPSILON = 1.1920928955078125e-07   # the Kit widens every packed channel's range by this on both sides
ROOT_TOLERANCE = 1e-5       # metres: the root's key reduction and its quantisation (measured, rdc-format.md)
REDUCTION_SHARE = 0.8       # of a bone's tolerance angle: key reduction
QUANT_SHARE = 0.2           # of a bone's tolerance angle: quantisation
MAX_BITS = 20               # UNVERIFIED limit: the Kit's own channels use up to 18 (rotation) and 19 (root)


class ClipCacheError(Exception):
    """The bytes are not a clip cache blob in the layout the Kit writes, or a value does not fit one."""


@dataclass
class RawChannel:
    """Uncompressed keys: n key times (f32), then n values of four f32."""
    times: list[float] = field(default_factory=list)
    values: list[tuple[float, float, float, float]] = field(default_factory=list)


@dataclass
class Key:
    """One packed key. A rotation key has a `selector` (index of the dropped largest component << 1,
    plus 1 when the quaternion is negated after it is rebuilt) and three components; a root key has
    no selector."""
    time: int
    comps: tuple[int, int, int]
    selector: int | None = None


@dataclass
class QChannel:
    """A packed channel: `bits` per component, `time_bits` per key time, components scaled into [min, max]."""
    bits: int = 0
    time_bits: int = 0
    max: float = 0.0
    min: float = 0.0
    keys: list[Key] = field(default_factory=list)


@dataclass
class Bone:
    raw_positions: RawChannel          # raw channel 0: x, y, z, 0
    rotation: QChannel                 # packed rotation, stored between raw channels 0 and 1
    raw_positions_flt_max: RawChannel  # raw channel 1: x, y, z, FLT_MAX
    raw_rotations: RawChannel          # raw channel 2: w, x, y, z


@dataclass
class ClipCache:
    version: int
    flags: int
    last_key: int
    end_key: int
    bones: list[Bone]
    root: QChannel | None              # None when the blob holds a bare u16 0 there
    start_key: int
    frame_count: int
    index_bits: int
    table: list[list[int]]             # frame_count rows of one key index per bone
    trailer: int                       # the u32 at the end: the engine's size_in_bytes

    @property
    def raw_key_count(self) -> int:
        return sum(len(c.times) for b in self.bones for c in (b.raw_positions, b.raw_positions_flt_max, b.raw_rotations))


# ---------------------------------------------------------------- bits

def _bits_at(data: bytes, base: int, start: int, width: int) -> int:
    if width == 0:
        return 0
    return int.from_bytes(data[base + (start >> 3):base + ((start + width + 7) >> 3)], "little") >> (start & 7) & ((1 << width) - 1)


def _put_rows(rows: list[list[tuple[int, int]]], nbytes: int, what: str) -> bytes:
    """A little-endian bit stream of rows of (value, bits) fields, `nbytes` long. Refuses a value that does not fit."""
    out = bytearray(nbytes)
    at = 0
    for row in rows:
        v = p = 0
        for x, w in row:
            if not 0 <= x < (1 << w) and not (w == 0 and x == 0):
                raise ClipCacheError(f"{what}: value {x} does not fit in {w} bits")
            v |= x << p
            p += w
        if p:
            b0, b1 = at >> 3, (at + p + 7) >> 3
            out[b0:b1] = (int.from_bytes(out[b0:b1], "little") | v << (at & 7)).to_bytes(b1 - b0, "little")
        at += p
    return bytes(out)


def _words(nbits: int) -> int:
    """Bytes of a packed channel's key data: whole 64-bit words."""
    return 8 * ((nbits + 63) // 64)


def _table_bytes(frames: int, bones: int, width: int) -> int:
    return (frames * bones * width + 31) // 32 * 4


# ---------------------------------------------------------------- parse

class _Cursor:
    def __init__(self, data: bytes):
        self.data, self.at = data, 0

    def take(self, fmt: str):
        try:
            v = struct.unpack_from(fmt, self.data, self.at)
        except struct.error:
            raise ClipCacheError(f"the blob ends at {len(self.data)}, inside a field at {self.at}")
        self.at += struct.calcsize(fmt)
        return v

    def need(self, n: int, what: str) -> int:
        if n < 0 or self.at + n > len(self.data):
            raise ClipCacheError(f"{what} of {n} bytes at {self.at} does not fit in a blob of {len(self.data)}")
        self.at += n
        return self.at - n


def _read_raw(c: _Cursor) -> RawChannel:
    n, = c.take("<I")
    if n > MAX_FRAMES:
        raise ClipCacheError(f"raw key channel of {n} keys")
    at = c.need(20 * n, "raw key channel")
    times = list(struct.unpack_from("<%df" % n, c.data, at))
    flat = struct.unpack_from("<%df" % (4 * n), c.data, at + 4 * n)
    return RawChannel(times, [flat[4 * i:4 * i + 4] for i in range(n)])


def _read_q(c: _Cursor, rotation: bool) -> QChannel:
    n, = c.take("<H")
    if n == 0:
        return QChannel()
    bits, tb, mx, mn = c.take("<BBff")
    extra = 3 if rotation else 0
    nbits = n * (extra + 3 * bits + tb)
    nbytes = _words(nbits)
    at = c.need(nbytes + 4, "packed channel")
    if c.data[at + nbytes:at + nbytes + 4] != bytes(4):
        raise ClipCacheError(f"packed channel at {at}: the 4 byte tail is not zero")
    if nbits % 64 and _bits_at(c.data, at, nbits, nbytes * 8 - nbits):
        raise ClipCacheError(f"packed channel at {at}: padding bits are not zero")
    p = 0
    keys = []
    for _ in range(n):
        sel = None
        if rotation:
            sel = _bits_at(c.data, at, p, 3)
            p += 3
        comps = []
        for _ in range(3):
            comps.append(_bits_at(c.data, at, p, bits))
            p += bits
        keys.append(Key(_bits_at(c.data, at, p, tb), tuple(comps), sel))
        p += tb
    return QChannel(bits, tb, mx, mn, keys)


def parse(data: bytes) -> ClipCache:
    """The fields of a clip cache blob. Refuses every deviation from the layout the Kit writes, so a blob
    that parses packs back to the same bytes."""
    c = _Cursor(bytes(data))
    version, flags, last_key, end_key, nb = c.take("<5I")
    if version != BLOB_VERSION:
        raise ClipCacheError(f"blob version {version}, this reader knows {BLOB_VERSION}")
    if not 0 < nb <= MAX_BONES:
        raise ClipCacheError(f"{nb} bones")
    bones = []
    for _ in range(nb):
        raw0 = _read_raw(c)
        rot = _read_q(c, True)
        raw1 = _read_raw(c)
        raw2 = _read_raw(c)
        bones.append(Bone(raw0, rot, raw1, raw2))
    root = _read_q(c, False)
    start, frames, table_bones, width = c.take("<IIBB")
    if table_bones != nb:
        raise ClipCacheError(f"the frame table has {table_bones} bone columns for {nb} bones")
    if frames > MAX_FRAMES:
        raise ClipCacheError(f"frame table of {frames} frames")
    nbytes = _table_bytes(frames, nb, width)
    at = c.need(nbytes, "frame table")
    used = frames * nb * width
    if nbytes * 8 > used and _bits_at(c.data, at, used, nbytes * 8 - used):
        raise ClipCacheError("frame table: padding bits are not zero")
    table = [[_bits_at(c.data, at, (f * nb + b) * width, width) for b in range(nb)] for f in range(frames)]
    if c.take("<2s")[0] != bytes(2):
        raise ClipCacheError("the 2 bytes after the frame table are not zero")
    trailer, = c.take("<I")
    if c.at != len(c.data):
        raise ClipCacheError(f"{len(c.data) - c.at} bytes after the size trailer")
    return ClipCache(version, flags, last_key, end_key, bones, root if root.keys else None, start, frames, width, table, trailer)


# ---------------------------------------------------------------- pack

def _pack_raw(ch: RawChannel) -> bytes:
    n = len(ch.times)
    if len(ch.values) != n:
        raise ClipCacheError("a raw key channel has unequal times and values")
    if not n:
        return bytes(4)
    return struct.pack("<I%df" % n, n, *ch.times) + b"".join(struct.pack("<4f", *v) for v in ch.values)


def _pack_q(ch: QChannel | None, rotation: bool, what: str) -> bytes:
    if ch is None or not ch.keys:
        return struct.pack("<H", 0)
    if len(ch.keys) >= 1 << 16:
        raise ClipCacheError(f"{what}: {len(ch.keys)} keys do not fit a u16 count")
    rows = []
    for k in ch.keys:
        if rotation != (k.selector is not None):
            raise ClipCacheError(f"{what}: a {'rotation' if rotation else 'root'} key has the wrong selector field")
        rows.append(([(k.selector, 3)] if rotation else []) + [(x, ch.bits) for x in k.comps] + [(k.time, ch.time_bits)])
    nbits = len(ch.keys) * (3 * rotation + 3 * ch.bits + ch.time_bits)
    body = _put_rows(rows, _words(nbits), what)
    return struct.pack("<HBBff", len(ch.keys), ch.bits, ch.time_bits, ch.max, ch.min) + body + bytes(4)


def pack(p: ClipCache) -> bytes:
    """The blob bytes of a parsed (or built) clip cache. The trailer is `p.trailer` when it is set, else the
    rule's `size_in_bytes`."""
    nb = len(p.bones)
    if not 0 < nb <= MAX_BONES:
        raise ClipCacheError(f"{nb} bones")
    out = bytearray(struct.pack("<5I", p.version, p.flags, p.last_key, p.end_key, nb))
    for i, b in enumerate(p.bones):
        out += _pack_raw(b.raw_positions) + _pack_q(b.rotation, True, f"bone {i} rotation")
        out += _pack_raw(b.raw_positions_flt_max) + _pack_raw(b.raw_rotations)
    out += _pack_q(p.root, False, "root")
    if len(p.table) != p.frame_count or any(len(r) != nb for r in p.table):
        raise ClipCacheError("the frame table is not frame_count rows of one index per bone")
    out += struct.pack("<IIBB", p.start_key, p.frame_count, nb, p.index_bits)
    out += _put_rows([[(x, p.index_bits) for x in row] for row in p.table], _table_bytes(p.frame_count, nb, p.index_bits),
                     "frame table (bits of the index)")
    out += bytes(2) + struct.pack("<I", size_in_bytes(p) if p.trailer is None else p.trailer)
    return bytes(out)


def size_in_bytes(p: ClipCache) -> int:
    """The engine's size_in_bytes, which the Kit writes as the last u32: 0x60, plus each packed channel's
    words and 4, plus the frame table, plus 0x2a, plus 0x4a per bone, plus 20 per raw key."""
    nb = len(p.bones)

    def chan(ch: QChannel | None, extra: int) -> int:
        return _words(len(ch.keys) * (3 * extra + 3 * ch.bits + ch.time_bits)) + 4 if ch is not None and ch.keys else 0

    return (SIZE_BASE + sum(chan(b.rotation, 1) for b in p.bones) + chan(p.root, 0)
            + _table_bytes(p.frame_count, nb, p.index_bits) + SIZE_TABLE_EXTRA + SIZE_PER_BONE * nb
            + SIZE_PER_RAW_KEY * p.raw_key_count)


# ---------------------------------------------------------------- decode

def _dequant(ch: QChannel, x: int) -> float:
    m = (1 << ch.bits) - 1
    return ch.min + x / m * (ch.max - ch.min)


def key_quaternion(ch: QChannel, key: Key) -> tuple[float, float, float, float]:
    """(w, x, y, z) of a rotation key: three components dequantised, the dropped one rebuilt positive,
    the whole negated when the selector's low bit is set."""
    c = [_dequant(ch, x) for x in key.comps]
    q = list(c)
    q.insert(key.selector >> 1, math.sqrt(max(0.0, 1.0 - sum(x * x for x in c))))
    return tuple(-x for x in q) if key.selector & 1 else tuple(q)


def key_position(ch: QChannel, key: Key) -> tuple[float, float, float]:
    return tuple(_dequant(ch, x) for x in key.comps)


# ---------------------------------------------------------------- the master's keys

@dataclass
class MasterKeys:
    """What the encoder reads of a master animation: per bone the key times (frames) and (w, x, y, z)
    quaternions, and the root's key times and positions. A bone with no keys has empty arrays."""
    rot_times: list
    rot_quats: list
    root_times: np.ndarray
    root_pos: np.ndarray


def master_keys(animation) -> MasterKeys:
    """`MasterKeys` from a `tpac_anim.Animation`."""
    return MasterKeys(list(animation.rot_times), list(animation.rot_quats), np.asarray(animation.root_times, float),
                      np.asarray(animation.root_pos, float))


def _sample(times: np.ndarray, values: np.ndarray, frames: np.ndarray, rotation: bool) -> np.ndarray:
    """The track at `frames`: held before the first and after the last key, between two keys a straight
    mix (a rotation is mixed along the shorter way and normalised)."""
    if len(times) == 1:
        return np.repeat(values[:1], len(frames), 0)
    k = np.clip(np.searchsorted(times, frames, side="right") - 1, 0, len(times) - 2)
    u = np.clip((frames - times[k]) / (times[k + 1] - times[k]), 0.0, 1.0)[:, None]
    a, b = values[k], values[k + 1]
    if rotation:
        b = np.where(np.sum(a * b, 1, keepdims=True) < 0, -b, b)
    out = a * (1 - u) + b * u
    return out / np.linalg.norm(out, axis=1, keepdims=True) if rotation else out


def clip_frames(master: MasterKeys, first: float, last: float) -> tuple[int, int]:
    """The key range a clip's cache covers: the clip's range as whole frames, min and max (36 Armory clips
    play backwards), and not before the master's first key. Refuses a fraction and a range past the master."""
    for v in (first, last):
        if not math.isfinite(v) or v != int(v):
            raise ClipCacheError(f"the clip range {first} to {last} has a fraction; the Kit's rule for it is not decoded")
    tracks = [t for t in list(master.rot_times) + [master.root_times] if len(t)]
    if not tracks:
        raise ClipCacheError("the master has no keys")
    lo, hi = int(min(first, last)), int(max(first, last))
    start = max(lo, int(math.ceil(min(float(t[0]) for t in tracks))))
    last_key = max(float(t[-1]) for t in tracks)
    if hi > last_key:
        raise ClipCacheError(f"the clip range ends at {hi}, past the master's last key {last_key:g}")
    if hi < start:
        raise ClipCacheError(f"the clip range {lo} to {hi} ends before the master's first key")
    return start, hi


# ---------------------------------------------------------------- encode

def _angle(a: np.ndarray, b: np.ndarray) -> np.ndarray:
    """The rotation angle between unit quaternions (rows of a and b), by the chord of the sign-aligned pair:
    exact where an arccos of the dot product is blind below 3e-8 rad."""
    b = np.where(np.sum(a * b, -1, keepdims=True) < 0, -b, b)
    return 4 * np.arcsin(np.clip(np.linalg.norm(a - b, axis=-1) / 2, 0.0, 1.0))


def _reduce(values: np.ndarray, tol: float, rotation: bool) -> list[int]:
    """Indexes of the kept keys. A key is kept where a straight mix from the last kept key to the next frame
    would put a frame in between more than `tol` off (a rotation's angle, a position's distance). First and
    last are always kept. This reproduces the Kit's key sets (rdc-format.md "The clip cache blob")."""
    n = len(values)
    keep = [0]
    for i in range(1, n - 1):
        a, b = keep[-1], i + 1
        if b - a < 2:
            continue
        u = ((np.arange(a + 1, b) - a) / (b - a))[:, None]
        p = values[a] * (1 - u) + values[b] * u
        if rotation:
            p = p / np.linalg.norm(p, axis=1, keepdims=True)
            err = _angle(p, values[a + 1:b]).max()
        else:
            err = np.linalg.norm(p - values[a + 1:b], axis=1).max()
        if err > tol:
            keep.append(i)
    if n > 1:
        keep.append(n - 1)
    return keep


FLT_EPSILON32 = np.float32(FLT_EPSILON)


def _range(comps: np.ndarray) -> tuple[float, float]:
    """The data's min and max in float32, each moved out by FLT_EPSILON (the Kit's channel range)."""
    c = comps.astype(np.float32)
    return float(c.min() - FLT_EPSILON32), float(c.max() + FLT_EPSILON32)


def _quantise(comps: np.ndarray, mn: float, mx: float, bits: int) -> np.ndarray:
    """Components to integers in float32, rounding half up. On a sample this matched the Kit's integers on more
    channels than float64 did; `measure` counts the match over every clip."""
    m = (1 << bits) - 1
    lo, hi = np.float32(mn), np.float32(mx)
    x = np.floor((comps.astype(np.float32) - lo) / (hi - lo) * np.float32(m) + np.float32(0.5))
    return np.clip(x, 0, m).astype(np.int64)


def _dequantise(x: np.ndarray, mn: float, mx: float, bits: int) -> np.ndarray:
    return mn + x / ((1 << bits) - 1) * (mx - mn)


def rotation_at_bits(q: np.ndarray, bits: int):
    """Rotations `q` (K, 4) packed at `bits` per component: (components, selectors, min, max, worst angle error).
    The largest component is dropped (the quaternion made positive in it first), the other three are scaled
    into the data's range widened by FLT_EPSILON, and the dropped one is rebuilt for the error."""
    k = np.abs(q).argmax(1)
    rows = np.arange(len(q))
    neg = q[rows, k] < 0
    keep = np.array([[j for j in range(4) if j != kk] for kk in k])
    comps = np.take_along_axis(np.where(neg[:, None], -q, q), keep, 1)
    mn, mx = _range(comps)
    x = _quantise(comps, mn, mx, bits)
    deq = _dequantise(x, mn, mx, bits)
    full = np.zeros_like(q)
    np.put_along_axis(full, keep, deq, 1)
    full[rows, k] = np.sqrt(np.maximum(0.0, 1.0 - np.sum(deq * deq, 1)))
    return x, (k << 1) | neg.astype(int), mn, mx, float(_angle(full, q).max())


def root_at_bits(p: np.ndarray, bits: int):
    """Root positions `p` (K, 3) packed at `bits`: (components, min, max, worst distance)."""
    mn, mx = _range(p)
    x = _quantise(p, mn, mx, bits)
    return x, mn, mx, float(np.linalg.norm(_dequantise(x, mn, mx, bits) - p, axis=1).max())


def _rotation_channel(q: np.ndarray, times: list[int], time_bits: int, tol: float, what: str) -> QChannel:
    """Packed keys for rotations `q` (K, 4) at the fewest bits whose worst angle error is within `tol`."""
    for bits in range(1, MAX_BITS + 1):
        x, selectors, mn, mx, err = rotation_at_bits(q, bits)
        if err <= tol:
            return QChannel(bits, time_bits, mx, mn,
                            [Key(int(t), tuple(int(v) for v in row), int(s)) for t, row, s in zip(times, x, selectors)])
    raise ClipCacheError(f"{what}: no width up to {MAX_BITS} bits holds the keys within the quantisation tolerance {tol:g}")


def _root_channel(p: np.ndarray, times: list[int], time_bits: int, tol: float) -> QChannel:
    for bits in range(1, MAX_BITS + 1):
        x, mn, mx, err = root_at_bits(p, bits)
        if err <= tol:
            return QChannel(bits, time_bits, mx, mn, [Key(int(t), tuple(int(v) for v in row)) for t, row in zip(times, x)])
    raise ClipCacheError(f"root: no width up to {MAX_BITS} bits holds the keys within {tol:g} m")


def encode(master: MasterKeys, first: float, last: float, bone_tolerances, root_tolerance: float = ROOT_TOLERANCE) -> ClipCache:
    """The clip cache of a master animation over a clip's range, as the Kit writes it: every bone's rotation
    reduced and packed, the root's position reduced and packed, the frame table. `bone_tolerances` is each
    bone's tolerance angle in radians (`REDUCTION_SHARE` of it for key reduction, `QUANT_SHARE` for quantisation).
    Writes no raw channel, which the Kit adds to one Armory clip for a reason not decoded (rdc-format.md)."""
    nb = len(master.rot_times)
    tolerances = list(bone_tolerances)
    if len(tolerances) != nb:
        raise ClipCacheError(f"{len(tolerances)} bone tolerances for a master with {nb} bones")
    for b, t in enumerate(tolerances):
        if not (math.isfinite(t) and t >= 0):
            raise ClipCacheError(f"bone {b}: the tolerance {t} is not a number of 0 or more")
    if not 0 < nb <= MAX_BONES:
        raise ClipCacheError(f"{nb} bones")
    for b in range(nb):
        if len(master.rot_times[b]) == 0:
            raise ClipCacheError(f"bone {b} has no rotation keys in the master")
        if not np.isfinite(master.rot_quats[b]).all() or (np.linalg.norm(master.rot_quats[b], axis=1) == 0).any():
            raise ClipCacheError(f"bone {b} has a rotation key that is not a finite, non-zero quaternion")
    start, end = clip_frames(master, first, last)
    frames = np.arange(start, end + 1, dtype=float)
    time_bits = end.bit_length()
    bones = []
    for b in range(nb):
        q = _bone_track(master, b, frames)
        keep = _reduce(q, REDUCTION_SHARE * tolerances[b], True)
        ch = _rotation_channel(q[keep], [start + i for i in keep], time_bits, QUANT_SHARE * tolerances[b], f"bone {b}")
        bones.append(Bone(RawChannel(), ch, RawChannel(), RawChannel()))
    root = None
    if len(master.root_times):
        if not np.isfinite(np.asarray(master.root_pos)[:, :3]).all():
            raise ClipCacheError("the master's root has a position that is not finite")
        p = _sample(np.asarray(master.root_times, float), np.asarray(master.root_pos, float)[:, :3], frames, False)
        keep = _reduce(p, root_tolerance, False)
        root = _root_channel(p[keep], [start + i for i in keep], time_bits, root_tolerance)
    index_bits = max(1, (max(len(b.rotation.keys) for b in bones) - 1).bit_length())
    table = [[int(np.searchsorted([k.time for k in b.rotation.keys], start + f, side="right")) - 1 for b in bones]
             for f in range(len(frames))]
    out = ClipCache(BLOB_VERSION, FLAG_ROOT if root else 0, end, end, bones, root, start, len(frames), index_bits, table, 0)
    out.trailer = size_in_bytes(out)
    return out


def decode_frames(p: ClipCache) -> tuple[np.ndarray, np.ndarray | None]:
    """Every frame the cache covers: rotations (frames, bones, 4) and root positions (frames, 3), or None for
    the root of a blob with no root channel. Frames between two keys are mixed straight, as `encode` reduced them."""
    frames = np.arange(p.start_key, p.start_key + p.frame_count, dtype=float)
    rot = np.zeros((len(frames), len(p.bones), 4))
    for b, bone in enumerate(p.bones):
        ch = bone.rotation
        rot[:, b] = _sample(np.array([k.time for k in ch.keys], float),
                            np.array([key_quaternion(ch, k) for k in ch.keys]), frames, True)
    root = None
    if p.root is not None:
        root = _sample(np.array([k.time for k in p.root.keys], float),
                       np.array([key_position(p.root, k) for k in p.root.keys]), frames, False)
    return rot, root


# ---------------------------------------------------------------- what tolerance did the Kit use?

def _bone_track(master: MasterKeys, b: int, frames: np.ndarray) -> np.ndarray:
    """Bone `b` at `frames`, as `encode` reduces it: the first frame with w of 0 or more (the Kit's sign for it,
    `measure` counts the keys that bear it out), each later frame in the hemisphere of the one before."""
    q = _sample(np.asarray(master.rot_times[b], float), np.asarray(master.rot_quats[b], float), frames, True)
    if q[0, 0] < 0:
        q[0] = -q[0]
    for i in range(1, len(q)):
        if np.dot(q[i], q[i - 1]) < 0:
            q[i] = -q[i]
    return q


def reduction_interval(q: np.ndarray, keep: list[int], rotation: bool = True) -> tuple[float, float]:
    """The reduction tolerances `_reduce` turns into exactly the key indexes `keep` on the values `q`
    (rotations, or positions with `rotation=False`):
    from `lo` (the worst error a kept segment holds) up to but not including `hi` (the least error that
    would have forced one more key). `hi` is infinity when nothing could have forced one."""
    lo, hi = 0.0, math.inf
    for a, e in zip(keep, keep[1:]):
        for end, is_kept in ((e, True), (e + 1, False)):
            if end >= len(q) or end - a < 2:
                continue
            u = ((np.arange(a + 1, end) - a) / (end - a))[:, None]
            p = q[a] * (1 - u) + q[end] * u
            if rotation:
                err = float(_angle(p / np.linalg.norm(p, axis=1, keepdims=True), q[a + 1:end]).max())
            else:
                err = float(np.linalg.norm(p - q[a + 1:end], axis=1).max())
            if is_kept:
                lo = max(lo, err)
            else:
                hi = min(hi, err)
    return lo, hi


def clip_intervals(master: MasterKeys, first: float, last: float, kit: ClipCache) -> list[tuple[float, float]]:
    """Per bone, the reduction tolerances (`reduction_interval`) under which the Kit's own keys for this
    clip come out of `_reduce`. Refuses a clip whose key range is not the Kit's."""
    start, end = clip_frames(master, first, last)
    if (start, end) != (kit.start_key, kit.end_key):
        raise ClipCacheError(f"the key range {start} to {end} is not the Kit's {kit.start_key} to {kit.end_key}")
    frames = np.arange(start, end + 1, dtype=float)
    return [reduction_interval(_bone_track(master, b, frames), [k.time - start for k in bone.rotation.keys])
            for b, bone in enumerate(kit.bones)]


ROUNDING_GUARD = 1e-12     # relative: keeps 0.8 x (estimate / 0.8) from falling an ulp below the estimate


def _most_agreed(lo: np.ndarray, hi: np.ndarray) -> float:
    """The reduction tolerance the most intervals [lo, hi) contain; the least such one on a tie. An interval
    with lo >= hi (a clip whose keys `_reduce` cannot make for any tolerance) counts for nothing."""
    ok = lo < hi
    lo, hi = np.sort(lo[ok]), np.sort(hi[ok])
    if not len(lo):
        return 0.0
    candidates = np.unique(np.concatenate(([0.0], lo)))
    agree = np.searchsorted(lo, candidates, side="right") - np.searchsorted(hi, candidates, side="right")
    return float(candidates[int(np.argmax(agree))])


class ToleranceTable:
    """Per skeleton and bone, what the Kit's cooked clips say its tolerance angle is: each clip gives an
    interval [lo, hi) of reduction tolerances under which `_reduce` makes the Kit's keys (`clip_intervals`).
    A bone's tolerance is read as the value most clips' intervals contain, so the few clips whose keys the
    rule does not reproduce cannot move it."""

    def __init__(self):
        self.clips: dict[str, dict[str, list[tuple[float, float]]]] = {}
        self.fixed: dict[str, list[float | None]] = {}      # estimates read back from a file, without their clips

    def add(self, skeleton: str, clip: str, intervals: list[tuple[float, float]]) -> None:
        self.clips.setdefault(skeleton, {})[clip] = list(intervals)

    def _arrays(self, skeleton: str, exclude: str | None) -> tuple[np.ndarray, np.ndarray]:
        rows = [v for k, v in self.clips.get(skeleton, {}).items() if k != exclude]
        if not rows:
            return np.zeros((0, 0)), np.zeros((0, 0))
        return np.array([[iv[0] for iv in r] for r in rows]).reshape(len(rows), -1), np.array([[iv[1] for iv in r] for r in rows]).reshape(len(rows), -1)

    def bounds(self, skeleton: str, exclude: str | None = None) -> tuple[list[float], list[float], int]:
        """(largest lo, smallest hi, clips) per bone: what is known for certain, outliers included."""
        lo, hi = self._arrays(skeleton, exclude)
        if not len(lo):
            return [], [], 0
        return [float(v) for v in lo.max(0)], [float(v) for v in hi.min(0)], len(lo)

    def estimates(self, skeleton: str, exclude: str | None = None) -> tuple[list[float], int]:
        lo, hi = self._arrays(skeleton, exclude)
        if not len(lo):
            return [], 0
        return [_most_agreed(lo[:, b], hi[:, b]) for b in range(lo.shape[1])], len(lo)

    def tolerances(self, skeleton: str, exclude: str | None = None) -> list[float]:
        """The bone tolerance angles for a skeleton. Refuses a skeleton no other clip has fixed, and a bone
        whose clips fix no tolerance above 0 (nothing in them showed what the Kit accepts)."""
        if skeleton in self.fixed and skeleton not in self.clips:
            est, n = [v or 0.0 for v in self.fixed[skeleton]], len(self.fixed[skeleton])
        else:
            est, n = self.estimates(skeleton, exclude)
        if not n:
            raise ClipCacheError(f"no clip of skeleton {skeleton} has a Kit cache to read its tolerances from")
        unfixed = [b for b, v in enumerate(est) if not v > 0]
        if unfixed:
            raise ClipCacheError(f"skeleton {skeleton}: bones {unfixed[:8]} show no tolerance in the Kit's clips")
        return [v / REDUCTION_SHARE * (1 + ROUNDING_GUARD) for v in est]

    def to_json(self) -> dict:
        out = {}
        for skeleton in self.clips:
            est, n = self.estimates(skeleton)
            lo, hi, _ = self.bounds(skeleton)
            out[skeleton] = {"clips": n, "reduction_tolerance": est, "lo": lo, "hi": [None if math.isinf(h) else h for h in hi]}
        return out

    @classmethod
    def from_json(cls, data: dict) -> "ToleranceTable":
        t = cls()
        for skeleton, e in data.items():
            t.fixed[skeleton] = [float(v) for v in e["reduction_tolerance"]]
        return t


# ---------------------------------------------------------------- clips, masters and cache rows

DEFAULT_MODULE = tpac_rdc.DEFAULT_MODULE
MASTER_FOLDERS = ("Assets", "AssetPackages", "EmAssetPackages")


@dataclass
class ClipRecord:
    name: str
    package: Path
    package_guid: bytes
    item: tcm.Item
    first: float
    last: float
    master: bytes | None


def clip_range(item: tcm.Item) -> tuple[float, float]:
    """The clip's first and last frame in its master animation: the two floats after the duration, in the
    record behind its length field."""
    start, end = tcm._metadata_span(item)
    if end - start < 8 + 16:
        raise ClipCacheError(f"clip {item.name!r}: record of {end - start - 8} bytes holds no frame range")
    first, last = struct.unpack_from("<2f", item.toc, start + 8 + 8)
    return first, last


def package_clips(path: Path) -> list[ClipRecord]:
    pkg = tpac_rdc.read_toc(path)
    return [ClipRecord(it.name, path, pkg.package_guid, it, *clip_range(it), tpac_rdc.clip_master(it))
            for it in pkg.items if it.type_guid == tpac_rdc.ANIMATION_CLIP_ITEM]


class Masters:
    """The master animations of some module folders, by item GUID. Only tables of contents are read to
    index; an animation's key data is read when one is asked for."""

    def __init__(self, folders: list[Path]):
        self.items: dict[bytes, object] = {}
        self.hashes: dict[bytes, bytes] = {}
        for folder in folders:
            for path in sorted(folder.rglob("*.tpac")) if folder.is_dir() else []:
                try:
                    pkg = tpac_rdc.read_toc(path)
                    items = tpac_anim.read_toc(path) if any(i.type_guid == tpac_rdc.SKELETAL_ANIMATION_ITEM for i in pkg.items) else []
                except (tcm.CloneError, tpac_anim.AnimError, struct.error, OSError, ValueError, MemoryError, OverflowError):
                    continue
                by_guid = {str(uuid.UUID(bytes_le=i.item_guid)): i for i in pkg.items}
                hashes = tpac_rdc.animation_hashes(pkg)
                for it in items:
                    if it.type_guid == tpac_anim.TYPE_ANIMATION and it.guid in by_guid:
                        key = by_guid[it.guid].item_guid
                        if key not in self.items:
                            self.items[key] = it
                            self.hashes[key] = hashes.get(key, b"")

    @classmethod
    def for_modules(cls, modules: list[Path]) -> "Masters":
        return cls([m / sub for m in modules for sub in MASTER_FOLDERS])

    def animation(self, guid: bytes):
        """The `tpac_anim.Animation` of a master, or None when no scanned module holds it."""
        item = self.items.get(guid)
        return tpac_anim.read_animation(item) if item is not None else None


def clip_row(clip: ClipRecord, master_hash: bytes, blob: bytes) -> tpac_rdc.Entry:
    """The cache row of a clip: owner = data id = the clip, h1 = the stored hash of its master's key data,
    h2 = the clip record's checksum, data version 2, LZ4 unless that does not shrink the blob."""
    import lz4.block
    stored = lz4.block.compress(blob, store_size=False)
    packed = len(stored) < len(blob)
    return tpac_rdc.Entry(clip.item.item_guid, clip.item.item_guid, tpac_rdc.OPTIMIZED_ANIMATION_TYPE, len(blob),
                          stored if packed else blob, tpac_rdc.CLIP_CACHE_VERSION,
                          (master_hash + clip.item.checksum).ljust(64, b"\0"), packed)


def module_clips(module: Path) -> tuple[list[ClipRecord], dict[bytes, tuple[Path, "tpac_rdc.Row"]]]:
    """Every clip under a module's `Assets` and the Kit's row for it: {clip item GUID: (cache file, row)}."""
    rows: dict[bytes, tuple[Path, tpac_rdc.Row]] = {}
    tables = {}
    for path in sorted((module / "RuntimeDataCache").glob("*.rdc")):
        try:
            tables[path.stem.lower()] = (path, tpac_rdc.read_table_file(path))
        except (tpac_rdc.RdcError, OSError, struct.error):
            continue
    clips = []
    for path in sorted((module / "Assets").rglob("*.tpac")):
        try:
            found = package_clips(path)
        except (tcm.CloneError, struct.error, OSError, ValueError, MemoryError, OverflowError, ClipCacheError):
            continue
        for c in found:
            table = tables.get(str(uuid.UUID(bytes_le=c.package_guid)).lower())
            row = next((r for r in table[1] if r.key == c.item.item_guid * 2 + tpac_rdc.OPTIMIZED_ANIMATION_TYPE), None) if table else None
            if row is not None:
                clips.append(c)
                rows[c.item.item_guid] = (table[0], row)
    return clips, rows


def read_row_blob(path: Path, row: "tpac_rdc.Row") -> bytes:
    with open(path, "rb") as fh:
        fh.seek(row.offset)
        stored = fh.read(row.stored_size)
    return tpac_rdc.payload(tpac_rdc.Entry(row.owner, row.data_id, row.type_guid, row.raw_size, stored, row.version, row.hashes, row.packed))


# ---------------------------------------------------------------- the gate: encode every Kit clip again

def _truth(master: MasterKeys, kit: ClipCache) -> tuple[np.ndarray, np.ndarray | None]:
    """The master's own rotations and root at every frame the cache covers."""
    frames = np.arange(kit.start_key, kit.start_key + kit.frame_count, dtype=float)
    rot = np.stack([_sample(np.asarray(master.rot_times[b], float), np.asarray(master.rot_quats[b], float), frames, True)
                    for b in range(len(kit.bones))], 1)
    root = None
    if kit.root is not None:
        root = _sample(np.asarray(master.root_times, float), np.asarray(master.root_pos, float)[:, :3], frames, False)
    return rot, root


def _errors(p: ClipCache, truth: tuple[np.ndarray, np.ndarray | None]) -> tuple[np.ndarray, float]:
    """Per bone the worst rotation error (rad) over the frames, and the worst root error (m)."""
    rot, root = decode_frames(p)
    per_bone = _angle(rot, truth[0]).max(0)
    return per_bone, (float(np.linalg.norm(root - truth[1], axis=1).max()) if root is not None and truth[1] is not None else 0.0)


def _channel_shape(p: ClipCache) -> dict:
    return {"rotation keys": [len(b.rotation.keys) for b in p.bones], "rotation bits": [b.rotation.bits for b in p.bones],
            "root keys": len(p.root.keys) if p.root else 0, "root bits": p.root.bits if p.root else 0,
            "time bits": [b.rotation.time_bits for b in p.bones], "index bits": p.index_bits}


def run_gate(module: Path, masters_modules: list[Path], limit: int | None = None, log=print, fixed: ToleranceTable | None = None) -> dict:
    """Encode each Kit clip of `module` again, from its master, with tolerances read from the Kit's OTHER clips
    on the same skeleton (or from `fixed`), and count where the result is the Kit's row. Writes nothing."""
    masters = Masters.for_modules([module] + masters_modules)
    clips, rows = module_clips(module)
    clips = clips[:limit] if limit else clips
    count: dict[str, int] = {}
    examples: dict[str, list[str]] = {}
    worst: dict[str, float] = {}

    def tally(key: str, name: str | None = None, ok: bool = True) -> None:
        count[key] = count.get(key, 0) + 1
        if name is not None and not ok and len(examples.setdefault(key, [])) < 4:
            examples[key].append(name)

    keys: dict[bytes, MasterKeys | None] = {}
    skeletons: dict[bytes, str] = {}

    def master_of(guid):
        if guid not in keys:
            anim = masters.animation(guid) if guid else None
            keys[guid] = master_keys(anim) if anim is not None else None
            skeletons[guid] = anim.skeleton_guid if anim is not None else ""
        return keys[guid]

    table = fixed or ToleranceTable()
    kits: dict[bytes, ClipCache] = {}
    for n, c in enumerate(clips):
        mk = master_of(c.master)
        if mk is None:
            tally("master not found", c.name, False)
            continue
        try:
            kit = parse(read_row_blob(*rows[c.item.item_guid]))
            kits[c.item.item_guid] = kit
            if fixed is None:
                table.add(skeletons[c.master], c.item.item_guid.hex(), clip_intervals(mk, c.first, c.last, kit))
        except ClipCacheError as exc:
            tally("tolerance not read from this clip", f"{c.name}: {exc}", False)
        if n % 200 == 0:
            log(f"  pass 1: {n}/{len(clips)}")
    for n, c in enumerate(clips):
        mk, kit = master_of(c.master), kits.get(c.item.item_guid)
        if mk is None or kit is None:
            continue
        tally("clips")
        try:
            mine = encode(mk, c.first, c.last, table.tolerances(skeletons[c.master], exclude=c.item.item_guid.hex()))
        except ClipCacheError as exc:
            why = str(exc)
            kind = ("fraction in the clip range" if "fraction" in why else "no bit width up to the limit" if "no width up to" in why
                    else "a bone no clip fixes a tolerance for" if "show no tolerance" in why
                    else "no other clip on the skeleton" if "no clip of skeleton" in why else "other")
            tally(f"refused: {kind}", f"{c.name}: {why}", False)
            continue
        tally("encoded")
        blob = pack(mine)
        for field_name in ("version", "flags", "start_key", "end_key", "last_key", "frame_count"):
            ok = getattr(mine, field_name) == getattr(kit, field_name)
            tally(f"header {field_name} exact" if ok else f"header {field_name} DIFFERS", c.name, ok)
        ok = len(mine.bones) == len(kit.bones)
        tally("bone count exact" if ok else "bone count DIFFERS", c.name, ok)
        if not ok:
            continue
        entry = clip_row(c, masters.hashes[c.master], blob)
        row = rows[c.item.item_guid][1]
        for name, a, b in (("row key", entry.key, row.key), ("row version", entry.version, row.version),
                           ("row h1", entry.hashes[:8], row.hashes[:8]), ("row h2", entry.hashes[8:16], row.hashes[8:16]),
                           ("row hash block", entry.hashes, row.hashes)):
            tally(f"{name} exact" if a == b else f"{name} DIFFERS", c.name, a == b)
        shape_m, shape_k = _channel_shape(mine), _channel_shape(kit)
        for name in shape_m:
            ok = shape_m[name] == shape_k[name]
            tally(f"{name} exact" if ok else f"{name} DIFFER", c.name, ok)
        ok = mine.trailer == kit.trailer
        tally("size trailer exact" if ok else "size trailer DIFFERS", c.name, ok)
        ok = blob == read_row_blob(*rows[c.item.item_guid])
        tally("blob identical" if ok else "blob differs", c.name, ok)
        if (mine.start_key, mine.frame_count) != (kit.start_key, kit.frame_count):
            tally("error comparison skipped: another frame range", c.name, False)
            continue
        truth = _truth(mk, kit)
        e_mine, r_mine = _errors(mine, truth)
        e_kit, r_kit = _errors(kit, truth)
        ok = e_mine.max() <= e_kit.max() + FLT_EPSILON
        tally("rotation error not worse (clip max)" if ok else "rotation error WORSE (clip max)",
              f"{c.name}: {e_mine.max():.3e} vs {e_kit.max():.3e}", ok)
        ok = bool((e_mine <= e_kit + FLT_EPSILON).all())
        tally("rotation error not worse (every bone)" if ok else "rotation error WORSE (some bone)", c.name, ok)
        worst["clip max, mine / Kit"] = max(worst.get("clip max, mine / Kit", 0.0), float(e_mine.max() / max(e_kit.max(), 1e-30)))
        worst["any bone, mine / Kit"] = max(worst.get("any bone, mine / Kit", 0.0), float((e_mine / np.maximum(e_kit, 1e-30)).max()))
        worst["any bone, mine - Kit (rad)"] = max(worst.get("any bone, mine - Kit (rad)", 0.0), float((e_mine - e_kit).max()))
        ok = r_mine <= r_kit + FLT_EPSILON
        tally("root error not worse" if ok else "root error WORSE", f"{c.name}: {r_mine:.3e} vs {r_kit:.3e}", ok)
        if n % 100 == 0:
            log(f"  pass 2: {n}/{len(clips)}")
    return {"count": dict(sorted(count.items())), "examples": examples, "worst": worst}


# ---------------------------------------------------------------- measure: the facts of rdc-format.md

def _stats(x, unit: str) -> str:
    x = np.asarray(x, float)
    return f"n={len(x)} median {np.median(x):.3e} p99 {np.percentile(x, 99):.3e} max {x.max():.3e} {unit}"


def census(module: Path, log=print) -> None:
    """Every clip row of the module's caches: how many parse, re-pack to the same bytes and keep the size
    rule, and each layout class met (`parse` and `pack` are the checked pair)."""
    rows = parsed = same = size_ok = blob_rule = 0
    classes: dict[tuple, int] = {}
    hist = {"bones": {}, "rotation bits": {}, "time bits": {}, "root bits": {}}
    failures: dict[str, list[str]] = {}
    for path in sorted((module / "RuntimeDataCache").glob("*.rdc")):
        try:
            table = tpac_rdc.read_table_file(path)
        except (tpac_rdc.RdcError, OSError, struct.error):
            continue
        for r in table:
            if r.type_guid != tpac_rdc.OPTIMIZED_ANIMATION_TYPE:
                continue
            rows += 1
            blob = read_row_blob(path, r)
            try:
                p = parse(blob)
            except ClipCacheError as exc:
                failures.setdefault(str(exc)[:60], []).append(f"{path.name} {r.owner.hex()}")
                continue
            parsed += 1
            same += pack(p) == blob
            size_ok += size_in_bytes(p) == p.trailer
            blob_rule += p.trailer == len(blob) + 50 * len(p.bones) + 90
            cls = ("root channel" if p.root else "no root channel",
                   "raw position keys" if any(b.raw_positions.times for b in p.bones) else "no raw position keys",
                   "raw channels 1 and 2" if any(b.raw_positions_flt_max.times or b.raw_rotations.times for b in p.bones) else "no raw channels 1 and 2",
                   f"flags {p.flags}")
            classes[cls] = classes.get(cls, 0) + 1
            for name, v in (("bones", len(p.bones)),) + tuple(("rotation bits", b.rotation.bits) for b in p.bones if b.rotation.keys) \
                    + tuple(("time bits", b.rotation.time_bits) for b in p.bones if b.rotation.keys) + ((("root bits", p.root.bits),) if p.root else ()):
                hist[name][v] = hist[name].get(v, 0) + 1
    log(f"clip rows {rows}: parse {parsed}, re-pack identical {same}, size trailer rule holds {size_ok}")
    log(f"  the SDK's header comment (trailer = blob size + 50 per bone + 90) holds on {blob_rule}")
    for k, v in sorted(classes.items(), key=lambda kv: -kv[1]):
        log(f"  class {v:5d}  {', '.join(k)}")
    for name, h in hist.items():
        log(f"  {name}: " + ", ".join(f"{k}:{v}" for k, v in sorted(h.items())))
    for k, v in failures.items():
        log(f"  does not parse ({len(v)}): {k}  e.g. {v[0]}")


def measure(module: Path, masters_modules: list[Path], log=print) -> None:
    """Print the measurements rdc-format.md "The clip cache blob" states, over a module's Kit-cooked clips."""
    census(module, log)
    masters = Masters.for_modules([module] + masters_modules)
    clips, rows = module_clips(module)
    log(f"clips with a Kit row: {len(clips)}")
    keys: dict[bytes, tuple[MasterKeys, str] | None] = {}
    rot_err, root_err, per_clip = [], [], []
    range_count: dict[str, int] = {}
    shape: dict[str, int] = {}
    names: dict[str, list[str]] = {}
    table = ToleranceTable()
    channels = reproducible = 0
    bits_groups: dict[tuple, list[tuple[float, float]]] = {}
    root_ok = root_n = root_bits_ok = 0
    sign_keys = sign_ok = comp_keys = comp_ok = range_n = range_ok = range_close = 0

    def note(key: str, name: str | None = None) -> None:
        shape[key] = shape.get(key, 0) + 1
        if name is not None and len(names.setdefault(key, [])) < 3:
            names[key].append(name)

    for c in clips:
        if c.master not in keys:
            anim = masters.animation(c.master) if c.master else None
            keys[c.master] = (master_keys(anim), anim.skeleton_guid) if anim is not None else None
        got = keys[c.master]
        if got is None:
            note("master not found", c.name)
            continue
        mk, skeleton = got
        kit = parse(read_row_blob(*rows[c.item.item_guid]))
        note("clips joined to a master")
        if c.last < c.first:
            note("reversed range (the cache stores min and max)")
        try:
            frames = clip_frames(mk, c.first, c.last)
            same = frames == (kit.start_key, kit.end_key)
            note("key range = clip range (whole frames, min and max, not before the master)" if same else "key range DIFFERS from the clip range", c.name if not same else None)
            lo = int(min(c.first, c.last))
            if same and frames[0] != lo:
                note("start moved up to the master's first key", c.name)
        except ClipCacheError as exc:
            note("clip range refused: " + str(exc).split(";")[0].split(",")[0][:40], c.name)
            continue
        if kit.root is None:
            note("no root channel", c.name)
        if any(b.raw_positions.times for b in kit.bones):
            note("raw position keys", c.name)
        if any(b.raw_positions_flt_max.times or b.raw_rotations.times for b in kit.bones):
            note("raw channels 1 and 2 (not written by encode)", c.name)
        note("frame table is the last key at or before each frame" if all(
            kit.table[f][b] == int(np.searchsorted([k.time for k in bone.rotation.keys], kit.start_key + f, side="right")) - 1
            for f in range(kit.frame_count) for b, bone in enumerate(kit.bones)) else "frame table DIFFERS", c.name)
        note("time bits = bit length of the end key" if all(b.rotation.time_bits == kit.end_key.bit_length() for b in kit.bones) else "time bits DIFFER", c.name)
        note("index bits = bit length of (most keys - 1), at least 1" if kit.index_bits == max(1, (max(len(b.rotation.keys) for b in kit.bones) - 1).bit_length()) else "index bits DIFFER", c.name)
        worst = 0.0
        for b, bone in enumerate(kit.bones):
            ch = bone.rotation
            t = np.array([k.time for k in ch.keys], float)
            want = _sample(np.asarray(mk.rot_times[b], float), np.asarray(mk.rot_quats[b], float), t, True)
            e = _angle(np.array([key_quaternion(ch, k) for k in ch.keys]), want)
            rot_err.append(e)
            worst = max(worst, float(e.max()))
        per_clip.append(worst)
        if kit.root is not None and len(mk.root_times):
            t = np.array([k.time for k in kit.root.keys], float)
            want = _sample(np.asarray(mk.root_times, float), np.asarray(mk.root_pos, float)[:, :3], t, False)
            root_err.append(np.linalg.norm(np.array([key_position(kit.root, k) for k in kit.root.keys]) - want, axis=1))
        try:
            iv = clip_intervals(mk, c.first, c.last, kit)
        except ClipCacheError:
            continue
        table.add(skeleton, c.item.item_guid.hex(), iv)
        channels += len(iv)
        reproducible += sum(1 for lo_, hi_ in iv if lo_ < hi_)
        start = kit.start_key
        for b, bone in enumerate(kit.bones):
            ch = bone.rotation
            if ch.bits < 1 or (ch.max - ch.min) < 1e-6:
                continue
            q = _bone_track(mk, b, np.arange(start, kit.end_key + 1, dtype=float))[[k.time - start for k in ch.keys]]
            x_, sel_, mn_, mx_, e_at = rotation_at_bits(q, ch.bits)
            sign_keys += len(sel_)
            sign_ok += int((sel_ == np.array([k.selector for k in ch.keys])).sum())
            comp_keys += len(sel_)
            comp_ok += int((x_ == np.array([k.comps for k in ch.keys])).all(1).sum())
            range_n += 1
            range_ok += (mn_ == ch.min) and (mx_ == ch.max)
            range_close += abs(mn_ - ch.min) <= 4 * 2.0 ** -23 * abs(ch.min) + 1e-30 and abs(mx_ - ch.max) <= 4 * 2.0 ** -23 * abs(ch.max) + 1e-30
            e_less = rotation_at_bits(q, ch.bits - 1)[4] if ch.bits > 1 else math.inf
            bits_groups.setdefault((skeleton, b), []).append((e_at, e_less))
        if kit.root is not None and len(mk.root_times):
            frames_ = np.arange(start, kit.end_key + 1, dtype=float)
            p = _sample(np.asarray(mk.root_times, float), np.asarray(mk.root_pos, float)[:, :3], frames_, False)
            lo_, hi_ = reduction_interval(p, [k.time - start for k in kit.root.keys], rotation=False)
            root_n += 1
            root_ok += lo_ <= ROOT_TOLERANCE < hi_
            pk = p[[k.time - start for k in kit.root.keys]]
            if kit.root.bits > 1:
                root_bits_ok += root_at_bits(pk, kit.root.bits)[3] <= ROOT_TOLERANCE < root_at_bits(pk, kit.root.bits - 1)[3]
            else:
                root_bits_ok += root_at_bits(pk, 1)[3] <= ROOT_TOLERANCE
    for k, v in sorted(shape.items()):
        log(f"  {v:5d}  {k}" + (f"   e.g. {names[k]}" if k in names else ""))
    if rot_err:
        log("Kit's own error at its cached keys against the master (rotation angle, all bones of all clips): " + _stats(np.concatenate(rot_err), "rad"))
        log("  as degrees: " + _stats(np.degrees(np.concatenate(rot_err)), "deg"))
        log("  per clip, the worst bone: " + _stats(per_clip, "rad"))
    if root_err:
        log("Kit's own root error at its cached keys against the master: " + _stats(np.concatenate(root_err), "m"))
    log(f"key reduction: {reproducible} of {channels} bone channels come out of `_reduce` for some tolerance")
    groups = consistent = 0
    for sk_ in table.clips:
        lo_, hi_, n = table.bounds(sk_)
        for a, b in zip(lo_, hi_):
            groups += 1
            consistent += a < b
    log(f"  one tolerance per skeleton and bone fits all its clips: {consistent} of {groups} (skeleton, bone) groups")
    pinned = [(max(e for e, _ in v), min(e1 for _, e1 in v)) for v in bits_groups.values() if len(v) >= 20]
    log(f"bit width = fewest bits within a quantisation tolerance: one tolerance fits {sum(1 for a, b in pinned if a < b)} of {len(pinned)} "
        f"(skeleton, bone) groups of 20 clips or more")
    log(f"packing, rebuilt from the master at the Kit's own bit width: selector (dropped component and sign) equal on {sign_ok} of {sign_keys} keys, "
        f"components equal on {comp_ok} of {comp_keys} keys, range (min and max, float32) equal on {range_ok} of {range_n} channels "
        f"and within 4 ulp on {range_close}")
    log(f"root: the 1e-5 m tolerance reproduces the key set of {root_ok} of {root_n} clips and the bit width of {root_bits_ok} of {root_n}")


# ---------------------------------------------------------------- calibrate, cook

def calibrate(module: Path, masters_modules: list[Path], log=print) -> ToleranceTable:
    masters = Masters.for_modules([module] + masters_modules)
    clips, rows = module_clips(module)
    table = ToleranceTable()
    skipped = 0
    cache: dict[bytes, tuple[MasterKeys | None, str]] = {}
    for n, c in enumerate(clips):
        if c.master not in cache:
            anim = masters.animation(c.master) if c.master else None
            cache[c.master] = (master_keys(anim), anim.skeleton_guid) if anim is not None else (None, "")
        mk, skeleton = cache[c.master]
        if mk is None:
            skipped += 1
            continue
        try:
            kit = parse(read_row_blob(*rows[c.item.item_guid]))
            table.add(skeleton, c.item.item_guid.hex(), clip_intervals(mk, c.first, c.last, kit))
        except ClipCacheError:
            skipped += 1
        if n % 200 == 0:
            log(f"  {n}/{len(clips)}")
    log(f"  clips read {len(clips) - skipped}, skipped {skipped}")
    return table


def cook_clips(path: Path, masters: Masters, table: ToleranceTable) -> tuple[list[tpac_rdc.Entry], list[str], tcm.Package]:
    """The cache rows of a clip package, and the refusals. A package that holds anything but clips is refused."""
    pkg = tcm.parse(path.read_bytes())
    refusals = [f"{it.name!r} is not an animation clip (type {it.type_guid.hex()}); cook writes clip packages only"
                for it in pkg.items if it.type_guid != tpac_rdc.ANIMATION_CLIP_ITEM]
    entries = []
    for it in pkg.items:
        if it.type_guid != tpac_rdc.ANIMATION_CLIP_ITEM:
            continue
        try:
            first, last = clip_range(it)
            clip = ClipRecord(it.name, path, pkg.package_guid, it, first, last, tpac_rdc.clip_master(it))
            if clip.master is None or clip.master not in masters.items:
                raise ClipCacheError("its master animation is in no scanned module; name the module with --masters-module")
            if not masters.hashes.get(clip.master):
                raise ClipCacheError("its master animation has no key data hash")
            anim = masters.animation(clip.master)
            blob = pack(encode(master_keys(anim), first, last, table.tolerances(anim.skeleton_guid)))
        except (ClipCacheError, tpac_anim.AnimError) as exc:
            refusals.append(f"clip {it.name!r}: {exc}")
            continue
        entries.append(clip_row(clip, masters.hashes[clip.master], blob))
    if not entries and not refusals:
        refusals.append("the package holds no animation clip, so there is nothing to cook")
    return entries, refusals, pkg


def _cmd_cook(args, running) -> int:
    package_path = Path(args.package)
    try:
        table = ToleranceTable.from_json(json.loads(Path(args.tolerances).read_text(encoding="utf-8")))
    except (OSError, ValueError, KeyError, TypeError) as exc:
        print(f"refusing: cannot read the tolerance table {args.tolerances}: {exc}; make one with the calibrate command")
        return 1
    try:
        tcm.parse(package_path.read_bytes())
    except (tcm.CloneError, struct.error, OSError) as exc:
        print(f"refusing: {package_path}: {exc}")
        return 1
    module = tpac_rdc.module_of(package_path)
    if args.rdc_dir:
        out_dir = Path(args.rdc_dir)
    elif module is not None:
        out_dir = module / "RuntimeDataCache"
    else:
        print(f"refusing: {package_path} is not under a module's Assets folder; name the cache folder with --rdc-dir")
        return 1
    if not out_dir.is_dir():
        print(f"refusing: no such cache folder: {out_dir}")
        return 1
    folders = ([module] if module else []) + [Path(m) for m in args.masters_module]
    masters = Masters.for_modules(folders)
    entries, refusals, pkg = cook_clips(package_path, masters, table)
    if refusals:
        for line in refusals:
            print(f"refusing: {line}")
        print("  nothing written; a Kit save of the module cooks what this tool cannot")
        return 1
    data = tpac_rdc.pack(entries)
    problems, _, unknown = tpac_rdc.check_clips(pkg, tpac_rdc.read(data), masters.hashes)
    if problems or unknown:
        print(f"refusing: the built cache file does not pass check_clips ({[p.kind for p in problems]}, {unknown} masters unknown)")
        return 1
    out = out_dir / tpac_rdc.rdc_name(pkg.package_guid)
    print(f"  {package_path.name}: {len(entries)} clip row(s), {len(data)} bytes -> {out}")
    if out.exists():
        if out.is_file() and out.read_bytes() == data:
            print("  already cooked: the file on disk is this cache file")
            return 0
        print(f"refusing: {out} already exists and differs; this tool never overwrites a cache file")
        return 1
    if Path(str(out) + ".rtemp").exists():
        print(f"refusing: {out.name}.rtemp exists, an unfinished Kit write for this package")
        return 1
    if not args.apply:
        print("  (dry run; pass --apply to write)")
        return 0
    live = running()
    if live:
        print(f"cannot write while {', '.join(live)} runs: close the game and the Kit")
        return 2
    part = Path(str(out) + ".part")
    try:
        part.write_bytes(data)
        os.rename(part, out)          # fails when `out` appeared meanwhile: never over a file
    except OSError as exc:
        print(f"refusing: could not write {out.name} ({exc}); nothing of this run is left on disk")
        return 1
    finally:
        if part.exists():
            part.unlink()
    left, _, _ = tpac_rdc.check_clips(pkg, tpac_rdc.read(out.read_bytes()), masters.hashes)
    if left:
        print(f"written, but the file on disk fails the check: {[p.kind for p in left]}")
        return 1
    print("  written and read back")
    return 0


def _cmd_calibrate(args) -> int:
    module = Path(args.module)
    if not (module / "RuntimeDataCache").is_dir() or not (module / "Assets").is_dir():
        print(f"refusing: no RuntimeDataCache or Assets under {module}")
        return 1
    out = Path(args.out)
    if out.exists():
        print(f"refusing: {out} exists; this tool never overwrites a file")
        return 1
    data = calibrate(module, [Path(m) for m in args.masters_module]).to_json()
    if not data:
        print("refusing: no clip gave a tolerance; nothing written")
        return 1
    out.write_text(json.dumps(data, indent=1), encoding="utf-8")
    print(f"  {len(data)} skeleton(s) -> {out}")
    return 0


def _cmd_measure(args) -> int:
    measure(Path(args.module), [Path(m) for m in args.masters_module])
    return 0


def _cmd_gate(args) -> int:
    result = run_gate(Path(args.module), [Path(m) for m in args.masters_module], args.limit)
    for k, v in result["count"].items():
        print(f"  {k}: {v}")
    for k, v in result["worst"].items():
        print(f"  worst rotation error, {k}: {v:.4g}")
    for k, v in result["examples"].items():
        print(f"  e.g. {k}: {v}")
    return 0


def main(argv: list[str] | None = None, running=tpac_rdc.game_or_kit_running) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("cook", help="write the cache file of a clip package")
    p.add_argument("package")
    p.add_argument("--tolerances", required=True, help="the table `calibrate` wrote")
    p.add_argument("--masters-module", action="append", default=[], help="another module whose animations the clips play; repeatable")
    p.add_argument("--rdc-dir", default=None, help="folder to write into (default: the package's module RuntimeDataCache)")
    p.add_argument("--apply", action="store_true", help="write the file (default: dry run)")
    p = sub.add_parser("calibrate", help="read the bone tolerances out of a module's Kit-cooked clip caches")
    p.add_argument("--module", default=DEFAULT_MODULE)
    p.add_argument("--masters-module", action="append", default=[])
    p.add_argument("--out", required=True, help="the table to write (never over a file)")
    p = sub.add_parser("measure", help="print the measurements of rdc-format.md \"The clip cache blob\" for a module")
    p.add_argument("--module", default=DEFAULT_MODULE)
    p.add_argument("--masters-module", action="append", default=[])
    p = sub.add_parser("gate", help="encode every Kit clip of a module again, in memory, and compare with the Kit's rows")
    p.add_argument("--module", default=DEFAULT_MODULE)
    p.add_argument("--masters-module", action="append", default=[])
    p.add_argument("--limit", type=int, default=None, help="only the first N clips")
    args = ap.parse_args(argv)
    if args.cmd == "cook":
        return _cmd_cook(args, running)
    if args.cmd == "measure":
        return _cmd_measure(args)
    return _cmd_calibrate(args) if args.cmd == "calibrate" else _cmd_gate(args)


if __name__ == "__main__":
    sys.exit(main())
