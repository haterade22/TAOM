#!/usr/bin/env python3
"""Read skeletons, skeletal animations and animation clips from Bannerlord tpac packages, and pose a
skeleton at any time of a clip. For any skeleton in any module, not only the base game's human.

    python tools/tpac_anim.py skeletons [--modules Native LOTRLOME_Armory]
    python tools/tpac_anim.py clips <skeleton name> [--modules ...] [--filter walk]

    lib = Library.for_modules(game_dir, ["Native", "LOTRLOME_Armory"])
    skeleton = lib.skeleton("human_skeleton")
    clip = lib.clip("walk_forward")
    animation = lib.animation(clip.master_guid)
    rotations, root = sample(skeleton, animation, clip_times(clip, 30))
    world_rot, world_pos = fk(skeleton.parents, rotations, skeleton.rest_pos, root)

Only the item table of a package is read to find things (every Native package, 3.7 GB, in about a
second); a data segment is read when one item is asked for.

LAYOUTS, each measured by TAOM on the v1.5.7 install on 2026-11-28 (the first map of them is
Urien586/BannerlordBlenderLink `tpac.py`, MIT, read at ddd9447, itself after TpacTool; #1643):

  Skeleton item c635a3d5..., definition segment 11d07d37...: name, i32 bone count, per bone a name,
    an i32 parent index (-1 for the root) and 16 f32. The matrix is stored row by row for row
    vectors: rows 1 to 3 are the rotation, row 4 the translation, and its fourth column is junk.
    `human_skeleton` (in core_game.tpac) parses to the last byte of its segment: 28 bones, pelvis
    0.915 m up, toes toward +Y. Game space is Z up, metres.
  Animation item bafab007..., metadata: u32, 17 bytes, the skeleton's item GUID, i32 bone count,
    i32 frame count. Definition segment d07d816d...: name, i32 bone count, per bone a rotation
    track and a position track, then a root position track and a root scale track. A track is 8
    bytes (0 and 16 in every track read), u32 n, n f32 key times in frames, then n x 4 f32.
    91 of 91 sampled human animations parse to the last byte.
  A rotation key is (w, x, y, z), relative to the parent, and REPLACES the bone's rest rotation.
    Measured: with that order a walk keeps the feet 0.09 to 0.31 m up and the head near 1.5 m; with
    (x, y, z, w) the head is at 0.2 m. A bone with no keys stays at its rest rotation. No bone's
    position track holds a key (0 in 13,552 tracks over the human, horse, camel, warg, troll,
    elephant, spider and chariot rig skeletons), so bone offsets are the rest's; an animation that
    has one is refused by name. All 924 rotation keys and 33 root keys of one human animation equal
    what tools/read_anim_keyframes_tpac.ps1 reads through TpacTool, an independent route.
  The root position track is an offset added to the root bone's rest translation; its w is unused
    and can be NaN.
  Clip item 506509c8..., metadata (version 6 on all 6,177 Native clips): u32 version, f32 duration
    in seconds, f32 first and last frame in the master animation, 16 bytes, then at offset 32 the
    master animation's item GUID. Every Native clip's master resolves.

Needs `numpy`; uses `lz4` when it is installed and a slower built-in reader when it is not (Blender). Read-only.
"""
from __future__ import annotations

import argparse
import struct
import sys
import uuid
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))

from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402

TYPE_SKELETON = "c635a3d5-eabb-45dd-883e-aa57e4196113"
TYPE_ANIMATION = "bafab007-7e3f-453f-bac6-e7640043112b"
TYPE_CLIP = "506509c8-e563-4ca4-b166-a53b92e913a7"
DATA_SKELETON = "11d07d37-e720-406b-ab67-c846f96a8771"
DATA_ANIMATION = "d07d816d-3ced-421c-a6af-b793e75dc2be"
SEGMENT_ENTRY = 69
DEFAULT_MODULES = ("Native",)


class AnimError(Exception):
    pass


def _guid(raw: bytes) -> str:
    return str(uuid.UUID(bytes_le=bytes(raw)))


# ---------------------------------------------------------------- package tables

@dataclass(frozen=True)
class Segment:
    offset: int
    actual: int
    storage: int
    type_guid: str


@dataclass(frozen=True)
class Item:
    type_guid: str
    guid: str
    name: str
    metadata: bytes
    segments: tuple[Segment, ...]
    path: Path


def read_toc(path: Path) -> list[Item]:
    """The items of one package, from its table alone (no segment data is read)."""
    path = Path(path)
    with open(path, "rb") as f:
        head = f.read(36)
        if len(head) < 36 or head[:4] != b"TPAC":
            raise AnimError(f"{path.name}: not a tpac")
        version, = struct.unpack_from("<I", head, 4)
        if version != 2:
            raise AnimError(f"{path.name}: tpac version {version}, this reader knows 2")
        count, = struct.unpack_from("<I", head, 24)
        size, = struct.unpack_from("<Q", head, 28)
        table = f.read(size)
    if len(table) != size:
        raise AnimError(f"{path.name}: item table cut short")
    items, at = [], 0
    try:
        for _ in range(count):
            type_guid, guid = _guid(table[at:at + 16]), _guid(table[at + 16:at + 32])
            at += 36
            n, = struct.unpack_from("<i", table, at)
            name = table[at + 4:at + 4 + n].decode("utf-8", "replace")
            at += 4 + n
            n, = struct.unpack_from("<q", table, at)
            metadata = table[at + 8:at + 8 + n]
            at += 8 + n + 8
            n, = struct.unpack_from("<i", table, at)
            at += 4
            segments = []
            for _ in range(n):
                offset, actual, storage = struct.unpack_from("<QQQ", table, at)
                segments.append(Segment(offset, actual, storage, _guid(table[at + 40:at + 56])))
                at += SEGMENT_ENTRY
            n, = struct.unpack_from("<i", table, at)
            at += 4 + 48 * n
            items.append(Item(type_guid, guid, name, metadata, tuple(segments), path))
    except struct.error:
        raise AnimError(f"{path.name}: item table does not parse")
    return items


def segment_bytes(item: Item, type_guid: str) -> bytes:
    seg = next((s for s in item.segments if s.type_guid == type_guid), None)
    if seg is None:
        raise AnimError(f"{item.name}: no segment of type {type_guid}")
    with open(item.path, "rb") as f:
        f.seek(seg.offset)
        raw = f.read(seg.storage)
    if len(raw) != seg.storage:
        raise AnimError(f"{item.name}: segment cut short in {item.path.name}")
    if seg.actual == seg.storage:
        return raw
    try:
        return unpack_lz4(raw, seg.actual)
    except AnimError as exc:
        raise AnimError(f"{item.name}: segment does not unpack ({exc})")


def unpack_lz4(raw: bytes, size: int) -> bytes:
    """One LZ4 block. Uses the `lz4` module when it is there; Blender's Python has none, so the same block
    format is also read here in plain Python (slower: about 1 s per 10 MB)."""
    try:
        import lz4.block
    except ImportError:
        return _unpack_lz4_plain(raw, size)
    try:
        return lz4.block.decompress(raw, uncompressed_size=size)
    except lz4.block.LZ4BlockError as exc:
        raise AnimError(str(exc))


def _unpack_lz4_plain(raw: bytes, size: int) -> bytes:
    out = bytearray()
    at, end = 0, len(raw)
    try:
        while at < end:
            token = raw[at]
            at += 1
            run = token >> 4
            if run == 15:
                while True:
                    more = raw[at]
                    at += 1
                    run += more
                    if more != 255:
                        break
            if at + run > end:
                raise AnimError("LZ4 literals run past the end of the block")
            out += raw[at:at + run]
            at += run
            if at >= end:
                break
            back = raw[at] | (raw[at + 1] << 8)
            at += 2
            length = token & 15
            if length == 15:
                while True:
                    more = raw[at]
                    at += 1
                    length += more
                    if more != 255:
                        break
            length += 4
            start = len(out) - back
            if back == 0 or start < 0:
                raise AnimError("LZ4 match points before the start of the data")
            if back >= length:
                out += out[start:start + length]
            else:                                   # an overlapping match repeats what it has just written
                for k in range(length):
                    out.append(out[start + k])
    except IndexError:
        raise AnimError("LZ4 block ends inside a sequence")
    if len(out) != size:
        raise AnimError(f"LZ4 block unpacks to {len(out)} bytes, the table says {size}")
    return bytes(out)


class _Reader:
    def __init__(self, data: bytes, what: str):
        self.data, self.at, self.what = data, 0, what

    def take(self, fmt: str):
        try:
            values = struct.unpack_from(fmt, self.data, self.at)
        except struct.error:
            raise AnimError(f"{self.what}: data ends at byte {len(self.data)}, inside a record at {self.at}")
        self.at += struct.calcsize(fmt)
        return values

    def string(self) -> str:
        n, = self.take("<i")
        if n < 0 or self.at + n > len(self.data):
            raise AnimError(f"{self.what}: text of {n} bytes at {self.at}")
        self.at += n
        return self.data[self.at - n:self.at].decode("utf-8", "replace")

    def end(self) -> None:
        if self.at != len(self.data):
            raise AnimError(f"{self.what}: {len(self.data) - self.at} bytes left after the last record")


# ---------------------------------------------------------------- skeleton, animation, clip

@dataclass
class Skeleton:
    name: str
    guid: str
    names: list[str]
    parents: list[int]
    rest_rot: np.ndarray        # (n, 3, 3), parent-relative, for column vectors
    rest_pos: np.ndarray        # (n, 3), parent-relative

    def index(self, bone: str) -> int:
        return self.names.index(bone)


@dataclass
class Animation:
    name: str
    guid: str
    skeleton_guid: str
    frames: int
    rot_times: list[np.ndarray]     # per bone, key times in frames; empty when the bone has no keys
    rot_quats: list[np.ndarray]     # per bone, (k, 4) as w, x, y, z
    root_times: np.ndarray
    root_pos: np.ndarray            # (k, 3)


@dataclass(frozen=True)
class Clip:
    name: str
    guid: str
    master_guid: str
    duration: float                 # seconds
    first_frame: float
    last_frame: float


def read_skeleton(item: Item) -> Skeleton:
    r = _Reader(segment_bytes(item, DATA_SKELETON), f"skeleton {item.name}")
    name = r.string()
    count, = r.take("<i")
    names, parents, rot, pos = [], [], [], []
    for index in range(count):
        names.append(r.string())
        parent, = r.take("<i")
        if parent >= index:
            raise AnimError(f"skeleton {item.name}: bone {names[-1]} comes before its parent")
        parents.append(parent)
        m = r.take("<16f")
        rot.append(((m[0], m[4], m[8]), (m[1], m[5], m[9]), (m[2], m[6], m[10])))   # stored rows are columns here
        pos.append(m[12:15])
    r.end()
    return Skeleton(name, item.guid, names, parents, np.array(rot, float).reshape(count, 3, 3), np.array(pos, float).reshape(count, 3))


def animation_skeleton(item: Item) -> tuple[str, int, int]:
    """(skeleton item GUID, bone count, frame count) from an animation item's metadata."""
    if len(item.metadata) < 45:
        raise AnimError(f"animation {item.name}: metadata of {len(item.metadata)} bytes")
    bones, frames = struct.unpack_from("<ii", item.metadata, 37)
    return _guid(item.metadata[21:37]), bones, frames


def _track(r: _Reader) -> tuple[np.ndarray, np.ndarray]:
    r.take("<8x")
    n, = r.take("<I")
    times = np.array(r.take(f"<{n}f"), float)
    values = np.array(r.take(f"<{4 * n}f"), float).reshape(n, 4)
    return times, values


def read_animation(item: Item) -> Animation:
    skeleton_guid, _, frames = animation_skeleton(item)
    r = _Reader(segment_bytes(item, DATA_ANIMATION), f"animation {item.name}")
    name = r.string()
    count, = r.take("<i")
    rot_times, rot_quats = [], []
    for bone in range(count):
        times, quats = _track(r)
        moved, _ = _track(r)
        if len(moved):                  # no package read so far has one; what the engine does with it is not known
            raise AnimError(f"animation {item.name}: bone {bone} has {len(moved)} position keys, which this reader does not apply")
        rot_times.append(times)
        rot_quats.append(quats)
    root_times, root = _track(r)
    _track(r)                           # root scale
    r.end()
    return Animation(name, item.guid, skeleton_guid, frames, rot_times, rot_quats, root_times, root[:, :3].copy())


def read_clip(item: Item) -> Clip:
    if len(item.metadata) < 48:
        raise AnimError(f"clip {item.name}: metadata of {len(item.metadata)} bytes")
    duration, first, last = struct.unpack_from("<3f", item.metadata, 4)
    return Clip(item.name, item.guid, _guid(item.metadata[32:48]), duration, first, last)


# ---------------------------------------------------------------- a library over many packages

@dataclass
class Library:
    """Skeletons by name, animations by GUID and clips by name over a set of package folders. The first
    item found under a name wins, in the order of the folders given; `shadowed` lists the rest."""
    skeletons: dict[str, Item] = field(default_factory=dict)
    animations: dict[str, Item] = field(default_factory=dict)
    clips: dict[str, Item] = field(default_factory=dict)
    shadowed: list[tuple[str, Path]] = field(default_factory=list)
    unreadable: list[tuple[Path, str]] = field(default_factory=list)

    @classmethod
    def scan(cls, folders: list[Path]) -> "Library":
        lib = cls()
        for folder in folders:
            for path in sorted(Path(folder).rglob("*.tpac")):
                try:
                    items = read_toc(path)
                except (AnimError, OSError) as exc:
                    lib.unreadable.append((path, str(exc)))
                    continue
                for item in items:
                    if item.type_guid == TYPE_ANIMATION:
                        lib.animations.setdefault(item.guid, item)
                    elif item.type_guid in (TYPE_SKELETON, TYPE_CLIP):
                        table = lib.skeletons if item.type_guid == TYPE_SKELETON else lib.clips
                        if item.name in table:
                            lib.shadowed.append((item.name, path))
                        else:
                            table[item.name] = item
        return lib

    @classmethod
    def for_modules(cls, game: Path, modules=DEFAULT_MODULES) -> "Library":
        """The packages a module ships (`AssetPackages`) and its loose tree (`Assets`), module by module."""
        folders = [Path(game, "Modules", m, sub) for m in modules for sub in ("AssetPackages", "Assets")]
        return cls.scan([f for f in folders if f.is_dir()])

    def skeleton(self, name: str) -> Skeleton:
        if name not in self.skeletons:
            raise AnimError(f"no skeleton named {name!r} in the scanned packages")
        return read_skeleton(self.skeletons[name])

    def clip(self, name: str) -> Clip:
        if name not in self.clips:
            raise AnimError(f"no clip named {name!r} in the scanned packages")
        return read_clip(self.clips[name])

    def animation(self, guid: str) -> Animation:
        if guid not in self.animations:
            raise AnimError(f"no animation with GUID {guid} in the scanned packages")
        return read_animation(self.animations[guid])

    def clips_for(self, skeleton_name: str) -> list[Clip]:
        """Every clip whose master animation drives this skeleton, by name."""
        if skeleton_name not in self.skeletons:
            raise AnimError(f"no skeleton named {skeleton_name!r} in the scanned packages")
        guid = self.skeletons[skeleton_name].guid
        mine = {g for g, item in self.animations.items() if animation_skeleton(item)[0] == guid}
        clips = (read_clip(item) for item in self.clips.values())
        return sorted((c for c in clips if c.master_guid in mine), key=lambda c: c.name)


# ---------------------------------------------------------------- posing

def quat_to_matrix(q: np.ndarray) -> np.ndarray:
    """(..., 4) quaternions as w, x, y, z -> (..., 3, 3) rotation matrices for column vectors."""
    q = q / np.linalg.norm(q, axis=-1, keepdims=True)
    w, x, y, z = q[..., 0], q[..., 1], q[..., 2], q[..., 3]
    m = np.empty(q.shape[:-1] + (3, 3))
    m[..., 0, 0] = 1 - 2 * (y * y + z * z)
    m[..., 0, 1] = 2 * (x * y - z * w)
    m[..., 0, 2] = 2 * (x * z + y * w)
    m[..., 1, 0] = 2 * (x * y + z * w)
    m[..., 1, 1] = 1 - 2 * (x * x + z * z)
    m[..., 1, 2] = 2 * (y * z - x * w)
    m[..., 2, 0] = 2 * (x * z - y * w)
    m[..., 2, 1] = 2 * (y * z + x * w)
    m[..., 2, 2] = 1 - 2 * (x * x + y * y)
    return m


def _between(times: np.ndarray, values: np.ndarray, at: np.ndarray, rotation: bool) -> np.ndarray:
    """Key values at the times `at`: held before the first and after the last key, otherwise a slerp (rotation)
    or a straight mix between the two neighbours."""
    if len(times) == 1:
        return np.repeat(values[:1], len(at), 0)
    k = np.clip(np.searchsorted(times, at, side="right") - 1, 0, len(times) - 2)
    u = np.clip((at - times[k]) / (times[k + 1] - times[k]), 0.0, 1.0)[:, None]
    a, b = values[k], values[k + 1]
    if not rotation:
        return a + u * (b - a)
    dot = np.sum(a * b, 1, keepdims=True)
    b = np.where(dot < 0, -b, b)                       # the short way round
    angle = np.arccos(np.clip(np.abs(dot), 0.0, 1.0))
    sin = np.sin(angle)
    near = sin < 1e-6
    sin = np.where(near, 1.0, sin)
    q = np.where(near, 1 - u, np.sin((1 - u) * angle) / sin) * a + np.where(near, u, np.sin(u * angle) / sin) * b
    return q / np.linalg.norm(q, axis=1, keepdims=True)


def clip_times(clip: Clip, fps: float = 30.0) -> np.ndarray:
    """Master frame times for the clip played at `fps`, first to last frame inclusive. A clip whose last frame
    is before its first plays backwards."""
    steps = max(1, int(round(clip.duration * fps)))
    return np.linspace(clip.first_frame, clip.last_frame, steps + 1)


def sample(skeleton: Skeleton, animation: Animation, times: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Parent-relative bone rotations (F, n, 3, 3) and root offsets (F, 3) at master frame times."""
    if len(animation.rot_times) != len(skeleton.names):
        raise AnimError(f"{animation.name} drives {len(animation.rot_times)} bones, {skeleton.name} has {len(skeleton.names)}")
    times = np.asarray(times, float)
    rot = np.repeat(skeleton.rest_rot[None], len(times), 0)
    for bone, (key_times, quats) in enumerate(zip(animation.rot_times, animation.rot_quats)):
        if len(key_times):
            rot[:, bone] = quat_to_matrix(_between(key_times, quats, times, True))
    root = (_between(animation.root_times, animation.root_pos, times, False)
            if len(animation.root_times) else np.zeros((len(times), 3)))
    return rot, np.nan_to_num(root)


def fk(parents: list[int], rot: np.ndarray, pos: np.ndarray, root: np.ndarray | None = None) -> tuple[np.ndarray, np.ndarray]:
    """Parent-relative rotations (..., n, 3, 3) and offsets (n, 3) -> world rotations and positions. `root`
    (..., 3) is added to bone 0's offset. Parents come before their children."""
    world_rot = rot.copy()
    world_pos = np.broadcast_to(pos, rot.shape[:-2] + (3,)).copy()
    if root is not None:
        world_pos[..., 0, :] += root
    for bone, parent in enumerate(parents):
        if parent >= 0:
            world_rot[..., bone, :, :] = world_rot[..., parent, :, :] @ rot[..., bone, :, :]
            world_pos[..., bone, :] = world_pos[..., parent, :] + np.einsum(
                "...ij,...j->...i", world_rot[..., parent, :, :], np.broadcast_to(pos[bone], rot.shape[:-3] + (3,)))
    return world_rot, world_pos


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    sub = ap.add_subparsers(dest="cmd", required=True)
    for name in ("skeletons", "clips"):
        p = sub.add_parser(name)
        if name == "clips":
            p.add_argument("skeleton")
            p.add_argument("--filter", default="", help="only clips whose name contains this text")
        p.add_argument("--modules", nargs="+", default=list(DEFAULT_MODULES))
        p.add_argument("--game-dir", default=None)
    args = ap.parse_args(argv)
    game = Path(args.game_dir) if args.game_dir else Path(game_dir(DEFAULT_GAME_ROOT))
    if not (game / "Modules").is_dir():
        print(f"ERROR: no Modules folder under {game}", file=sys.stderr)
        return 2
    lib = Library.for_modules(game, args.modules)
    for path, why in lib.unreadable:
        print(f"ERROR: {path}: {why}", file=sys.stderr)
    try:
        if args.cmd == "skeletons":
            counts: dict[str, int] = {}
            for item in lib.animations.values():
                guid = animation_skeleton(item)[0]
                counts[guid] = counts.get(guid, 0) + 1
            for name, item in sorted(lib.skeletons.items()):
                print(f"{name}  ({counts.get(item.guid, 0)} animations, {item.path.name})")
        else:
            for clip in lib.clips_for(args.skeleton):
                if args.filter.lower() in clip.name.lower():
                    print(f"{clip.name}  {clip.duration:.2f} s  frames {clip.first_frame:g} to {clip.last_frame:g}")
    except AnimError as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2
    return 2 if lib.unreadable else 0


if __name__ == "__main__":
    sys.exit(main())
