#!/usr/bin/env python3
"""Read a Bannerlord scene's `navmesh.bin` and `terrain.bin`, and change the group ids and levels of faces (`regroup`). Nothing here writes a file.

The layouts, what was measured where, and which fields are still unknown are in
docs/reference/scene-binary-formats.md. Sources: the engine's own navmesh reader (v1.5.7
`TaleWorlds.Native.dll`, loader at RVA 0x1B7760, body parser at 0x3FF1C0, read with
tools/native_decompile.py) for the navmesh face record, TAOM_Map's scenes for everything measured,
and Urien586/bannerlord-scene-viewer `FORMATS.md` (MIT, read at 36faa6a, 2026-11-26; #1643) for the
first map of both files. MIT License, Copyright (c) 2026 Urien586, for what follows that map.

    nav = read_navmesh(Path(scene, "navmesh.bin").read_bytes())
    for island in navmesh_islands(nav): ...
    terrain = read_terrain(Path(scene, "terrain.bin").read_bytes())
    heights = terrain.node_heights(0, min_height, max_height)

Needs `lz4` (as the tpac tools do). No other third-party module.
"""
from __future__ import annotations

import re
import struct
import zlib
from dataclasses import dataclass, field
from pathlib import Path

BLOCK_HEADER = 40
TERRAIN_HEADER_END = 0x70
WEIGHT_SLOTS = 16


class SceneBinError(Exception):
    pass


def _unpack(fmt: str, data: bytes, at: int) -> tuple:
    try:
        return struct.unpack_from(fmt, data, at)
    except struct.error:
        raise SceneBinError(f"file ends inside a record (need {struct.calcsize(fmt)} bytes at offset {at}, have {len(data)})")


def _read_block(data: bytes, at: int, what: str) -> bytes:
    """One packed block: u64 compressor type (3), u64 unpacked size, u64 block size (this header included), 16 bytes that
    the packing program leaves there, then a single LZ4 block. `navmesh.bin` and every part of `terrain.bin` use it."""
    version, raw_size, block_size = _unpack("<3Q", data, at)
    if version != 3:
        raise SceneBinError(f"{what}: block version {version}, this reader knows 3")
    if at + block_size > len(data) or block_size < BLOCK_HEADER:
        raise SceneBinError(f"{what}: block of {block_size} bytes at {at} does not fit a file of {len(data)}")
    if raw_size == 0:
        return b""
    import lz4.block
    try:
        raw = lz4.block.decompress(data[at + BLOCK_HEADER:at + block_size], uncompressed_size=raw_size)
    except lz4.block.LZ4BlockError as exc:
        raise SceneBinError(f"{what}: LZ4 block does not unpack ({exc})")
    if len(raw) != raw_size:
        raise SceneBinError(f"{what}: unpacked {len(raw)} bytes, header says {raw_size}")
    return raw


# ---------------------------------------------------------------- navmesh.bin

EDGE_SIZES = {b"NMG8": 20, b"NMG9": 24}

@dataclass(frozen=True)
class Face:
    vertices: tuple[int, ...]
    edges: tuple[int, ...]      # edges[k] joins vertices[k] and vertices[k + 1]
    group: int                  # the face group id: the id a scene script switches on and off
    flags: int
    b: int = 0                  # a byte the engine keeps per face; meaning not established
    f120: int = 0               # 0 in every TAOM_Map face read so far
    d: int = 0                  # the client reads this byte and discards it


@dataclass
class Navmesh:
    vertices: list[tuple[float, float, float]]
    edge_count: int
    faces: list[Face]


@dataclass
class Island:
    faces: list[int]
    area: float = 0.0
    centre: tuple[float, float, float] = (0.0, 0.0, 0.0)
    bounds: tuple[float, float, float, float] = (0.0, 0.0, 0.0, 0.0)   # min x, min y, max x, max y
    groups: dict[int, int] = field(default_factory=dict)               # face group id -> face count


def read_navmesh(data: bytes) -> Navmesh:
    """The NMG8 or NMG9 mesh of a `navmesh.bin`. The face record follows the engine's parser: a record version
    decides whether the byte field (version 2) and the group id (version 1 or 2) are present."""
    if data[:4] != b"RNM1":
        if len(data) >= 4 and _unpack("<I", data, 0)[0] == 100:
            raise SceneBinError("navmesh.bin is the older unpacked form (first word 100); this reader knows RNM1 only")
        raise SceneBinError(f"navmesh.bin: container is {data[:4]!r}, not RNM1")
    return _read_mesh(_read_block(data, 8, "navmesh.bin"))


def read_navmesh_prefab(data: bytes) -> Navmesh:
    """The mesh of a `NavMeshPrefabs/*.bin`: a u32 size, then the same body as a `navmesh.bin`, not packed."""
    (size,) = _unpack("<I", data, 0)
    if size != len(data) - 4:
        raise SceneBinError(f"navmesh prefab: the header says {size} bytes, the file holds {len(data) - 4}")
    return _read_mesh(data[4:], "navmesh prefab")


def _pack(raw: bytes) -> bytes:
    """The LZ4 block of the Modding Kit: high compression, level 12 (the same bytes as in every scene file tried, 2026-12-02)."""
    import lz4.block
    return lz4.block.compress(raw, mode="high_compression", compression=12, store_size=False)


def regroup(data: bytes, new: dict, flags: dict | None = None) -> bytes:
    """A `navmesh.bin` with the faces `new` {index: group id} repainted, those in `flags` {index: level mask} moved to other
    levels, and everything else as it was.

    The values are put into the unpacked body in place, so unknown fields stay. The header's last 16 bytes stay too: they are no checksum
    (docs/reference/scene-binary-formats.md). A file that does not pack back to its own bytes is refused."""
    read_navmesh(data)
    raw = _read_block(data, 8, "navmesh.bin")
    if _unpack("<I", data, 4)[0] != len(data) - 8 or _unpack("<Q", data, 24)[0] != len(data) - 8 or _pack(raw) != data[8 + BLOCK_HEADER:]:
        raise SceneBinError("navmesh.bin is not packed as the Modding Kit packs it, so it is not rewritten")
    places: list = []
    _read_mesh(raw, group_at=places)
    body = bytearray(raw)
    for values, behind in ((new, 0), (flags or {}, 8)):   # the group id, an unknown field, the level mask
        for index, value in values.items():
            if not 0 <= index < len(places) or places[index] is None:
                raise SceneBinError(f"navmesh.bin: face {index} of {len(places)} has no group id to change")
            struct.pack_into("<i", body, places[index] + behind, value)
    packed = _pack(bytes(body))
    size = BLOCK_HEADER + len(packed)
    return data[:4] + struct.pack("<I", size) + data[8:24] + struct.pack("<Q", size) + data[32:8 + BLOCK_HEADER] + packed


def level_masks(root) -> dict:
    """Level name -> its bit in a face's flags. The scene's own list gives it; only a list without masks counts by place."""
    return {level.get("name"): int(level.get("mask") or 1 << place) for place, level in enumerate(root.findall("./levels/level"))}


def _read_mesh(raw: bytes, what: str = "navmesh.bin", group_at: list | None = None) -> Navmesh:
    """The mesh of an unpacked body; `group_at` takes the offset of each face's group id, or None for a record without one."""
    edge_size = EDGE_SIZES.get(raw[:4])
    if edge_size is None:
        raise SceneBinError(f"{what}: body is {raw[:4]!r}, this reader knows {', '.join(k.decode() for k in EDGE_SIZES)}")
    at = 4
    (vertex_count,) = _unpack("<I", raw, at)
    flat = _unpack(f"<{vertex_count * 3}f", raw, at + 4)
    vertices = [flat[i:i + 3] for i in range(0, len(flat), 3)]
    at += 4 + vertex_count * 12
    (edge_count,) = _unpack("<I", raw, at)
    at += 4 + edge_count * edge_size
    (face_count,) = _unpack("<I", raw, at)
    at += 4
    faces = []
    for index in range(face_count):
        (n,) = _unpack("<I", raw, at)
        if not 3 <= n <= 4:
            raise SceneBinError(f"{what}: face {index} has {n} vertices")
        ids = _unpack(f"<{2 * n}I", raw, at + 4)
        at += 4 + 8 * n
        if max(ids[:n]) >= vertex_count:
            raise SceneBinError(f"{what}: face {index} names vertex {max(ids[:n])} of {vertex_count}")
        if max(ids[n:]) >= edge_count:
            raise SceneBinError(f"{what}: face {index} names edge {max(ids[n:])} of {edge_count}")
        (version,) = _unpack("<i", raw, at)
        at += 4
        b = group = 0
        if version >= 2:
            (b,) = _unpack("<i", raw, at)
            at += 4
        if group_at is not None:
            group_at.append(at if version >= 1 else None)
        if version >= 1:
            (group,) = _unpack("<i", raw, at)
            at += 4
        f120, flags, d = _unpack("<iiB", raw, at)
        at += 9
        faces.append(Face(ids[:n], ids[n:], group, flags, b & 0xFF, f120, d))
    return Navmesh(vertices, edge_count, faces)


def _face_area_centre(nav: Navmesh, face: Face) -> tuple[float, tuple[float, float, float]]:
    pts = [nav.vertices[v] for v in face.vertices]
    area = 0.0
    ax, ay, az = pts[0]
    for (bx, by, bz), (cx, cy, cz) in zip(pts[1:], pts[2:]):
        ux, uy, uz = bx - ax, by - ay, bz - az
        vx, vy, vz = cx - ax, cy - ay, cz - az
        nx, ny, nz = uy * vz - uz * vy, uz * vx - ux * vz, ux * vy - uy * vx
        area += 0.5 * (nx * nx + ny * ny + nz * nz) ** 0.5
    n = len(pts)
    return area, (sum(p[0] for p in pts) / n, sum(p[1] for p in pts) / n, sum(p[2] for p in pts) / n)


def navmesh_islands(nav: Navmesh) -> list[Island]:
    """Groups of faces joined through shared edges, largest first (by face count, then by first face).
    Two faces that name the same edge index are neighbours; a shared vertex alone joins nothing. Every face
    group counts as walkable here, so a group a script disables at run time (a gate, a ladder) still joins."""
    parent = list(range(len(nav.faces)))

    def root(x: int) -> int:
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    owner = [-1] * nav.edge_count
    for index, face in enumerate(nav.faces):
        for edge in face.edges:
            if owner[edge] < 0:
                owner[edge] = index
            else:
                parent[root(index)] = root(owner[edge])
    by_root: dict[int, list[int]] = {}
    for index in range(len(nav.faces)):
        by_root.setdefault(root(index), []).append(index)
    islands = []
    for members in sorted(by_root.values(), key=lambda m: (-len(m), m[0])):
        island = Island(members)
        sx = sy = sz = 0.0
        xs, ys = [], []
        for index in members:
            face = nav.faces[index]
            area, (cx, cy, cz) = _face_area_centre(nav, face)
            island.area += area
            sx, sy, sz = sx + cx * area, sy + cy * area, sz + cz * area
            island.groups[face.group] = island.groups.get(face.group, 0) + 1
            for v in face.vertices:
                xs.append(nav.vertices[v][0])
                ys.append(nav.vertices[v][1])
        if island.area > 0:
            island.centre = (sx / island.area, sy / island.area, sz / island.area)
        island.bounds = (min(xs), min(ys), max(xs), max(ys))
        islands.append(island)
    return islands


# ---------------------------------------------------------------- terrain.bin

@dataclass
class Grid:
    width: int
    height: int
    values: list            # row-major; the row is world y, the column is world x
    max_value: int = 0


@dataclass
class Part:
    tag: str
    offset: int             # where the node offset table starts
    block: int              # where the 40-byte block header starts
    raw_size: int
    node_offsets: tuple[int, ...]

    @property
    def nodes(self) -> int:
        return len(self.node_offsets)


def decode_gray_png(png: bytes) -> Grid:
    """An 8 or 16 bit greyscale, non-interlaced PNG, which is all terrain.bin stores for heights and weights."""
    if png[:8] != b"\x89PNG\r\n\x1a\n":
        raise SceneBinError("node image is not a PNG")
    width, height, depth, colour, _, _, interlace = _unpack(">IIBBBBB", png, 16)
    if colour != 0 or depth not in (8, 16) or interlace:
        raise SceneBinError(f"PNG colour type {colour}, depth {depth}, interlace {interlace}: only plain greyscale is read")
    packed, at = [], 8
    while at < len(png):
        (length,) = _unpack(">I", png, at)
        if png[at + 4:at + 8] == b"IDAT":
            packed.append(png[at + 8:at + 8 + length])
        at += 12 + length
    try:
        data = zlib.decompress(b"".join(packed))
    except zlib.error as exc:
        raise SceneBinError(f"PNG data does not inflate ({exc})")
    bpp = depth // 8
    stride = width * bpp
    if len(data) != height * (stride + 1):
        raise SceneBinError(f"PNG holds {len(data)} bytes for {width}x{height} at {depth} bits")
    out = bytearray(height * stride)
    prev = bytes(stride)
    for y in range(height):
        start = y * (stride + 1)
        kind, row = data[start], bytearray(data[start + 1:start + 1 + stride])
        if kind == 1:
            for x in range(bpp, stride):
                row[x] = (row[x] + row[x - bpp]) & 0xFF
        elif kind == 2:
            for x in range(stride):
                row[x] = (row[x] + prev[x]) & 0xFF
        elif kind == 3:
            for x in range(stride):
                row[x] = (row[x] + (((row[x - bpp] if x >= bpp else 0) + prev[x]) >> 1)) & 0xFF
        elif kind == 4:
            for x in range(stride):
                a = row[x - bpp] if x >= bpp else 0
                b = prev[x]
                c = prev[x - bpp] if x >= bpp else 0
                p = a + b - c
                pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
                row[x] = (row[x] + (a if pa <= pb and pa <= pc else b if pb <= pc else c)) & 0xFF
        elif kind != 0:
            raise SceneBinError(f"PNG row filter {kind}")
        out[y * stride:(y + 1) * stride] = row
        prev = row
    values = list(struct.unpack(f">{width * height}H", out)) if depth == 16 else list(out)
    return Grid(width, height, values, 65535 if depth == 16 else 255)


class Terrain:
    def __init__(self, data: bytes, parts: dict[str, Part]):
        self._data = data
        self.parts = parts
        self._raw: dict[str, bytes] = {}

    def part_data(self, tag: str) -> bytes:
        if tag not in self._raw:
            self._raw[tag] = _read_block(self._data, self.parts[tag].block, f"terrain.bin {tag}")
        return self._raw[tag]

    def _node(self, tag: str, index: int) -> tuple[bytes, int]:
        part = self.parts[tag]
        if not 0 <= index < part.nodes:
            raise SceneBinError(f"terrain.bin {tag}: node {index} of {part.nodes}")
        return self.part_data(tag), part.node_offsets[index]

    def node_heights(self, index: int, min_height: float, max_height: float) -> Grid:
        """Heights in metres. `min_height` and `max_height` are attributes of `<terrain>` in scene.xscene."""
        grid = decode_gray_png(self.height_png(index))
        span = max_height - min_height
        grid.values = [min_height + v / 65535 * span for v in grid.values]
        return grid

    def node_weights(self, index: int) -> dict[int, Grid]:
        """Layer slot -> weight image (0 to 255), for the slots the node uses. Slot i is layer i of `<layers>`."""
        return {slot: decode_gray_png(png) for slot, png in self.weight_pngs(index).items()}

    def height_png(self, index: int) -> bytes:
        """The node's 16-bit greyscale PNG as stored, for a caller that decodes images itself."""
        raw, at = self._node("HGHT", index)
        (length,) = _unpack("<I", raw, at)
        return raw[at + 4:at + 4 + length]

    def weight_pngs(self, index: int) -> dict[int, bytes]:
        """Layer slot -> the 8-bit greyscale PNG as stored, for the slots the node uses."""
        raw, at = self._node("WGHT", index)
        out = {}
        for slot in range(WEIGHT_SLOTS):
            (present,) = _unpack("<I", raw, at)
            at += 4
            if present:
                (length,) = _unpack("<I", raw, at)
                out[slot] = raw[at + 4:at + 4 + length]
                at += 4 + length
        return out


def read_terrain(data: bytes) -> Terrain:
    if data[:8] != b"ZGR6RTRN":
        raise SceneBinError(f"terrain.bin: header is {data[:8]!r}, not ZGR6RTRN")
    parts = {}
    for at in range(12, TERRAIN_HEADER_END, 20):
        tag = data[at:at + 4].decode("ascii", "replace")
        _one, offset, block_size, raw_size = _unpack("<4I", data, at + 4)
        # The node offset table has no stored length: it ends where the block header (3, raw size) starts.
        block = offset
        while _unpack("<QQ", data, block) != (3, raw_size):
            block += 4
        if _unpack("<Q", data, block + 16)[0] != block_size:
            raise SceneBinError(f"terrain.bin {tag}: block size {block_size} in the table, header disagrees")
        parts[tag] = Part(tag, offset, block, raw_size, _unpack(f"<{(block - offset) // 4}I", data, offset))
    return Terrain(data, parts)


# ---------------------------------------------------------------- the two files against each other

@dataclass
class TerrainInfo:
    nodes_x: int
    nodes_y: int
    node_size: float
    min_height: float
    max_height: float


def terrain_info(scene_dir: Path) -> TerrainInfo:
    """The `<terrain>` attributes of scene.xscene that terrain.bin does not repeat."""
    text = Path(scene_dir, "scene.xscene").read_bytes()
    tag = re.search(rb"<terrain\s[^>]*>", text)
    if not tag:
        raise SceneBinError(f"{scene_dir}: scene.xscene has no <terrain> element")

    def attr(name: str) -> str:
        m = re.search(rb'\b' + name.encode() + rb'="([^"]*)"', tag.group(0))
        if not m:
            raise SceneBinError(f"{scene_dir}: <terrain> has no {name}")
        return m.group(1).decode()
    return TerrainInfo(int(attr("node_dimension_x")), int(attr("node_dimension_y")), float(attr("node_size")),
                       float(attr("min_height")), float(attr("max_height")))


class HeightField:
    """Terrain height at a world position. Nodes are stored y outer, x inner, and decoded on first use."""

    def __init__(self, terrain: Terrain, info: TerrainInfo):
        self.terrain, self.info = terrain, info
        self._nodes: dict[int, Grid] = {}
        if terrain.parts["HGHT"].nodes != info.nodes_x * info.nodes_y:
            raise SceneBinError(f"terrain.bin has {terrain.parts['HGHT'].nodes} height nodes, "
                                f"scene.xscene says {info.nodes_x}x{info.nodes_y}")

    def at(self, x: float, y: float) -> float | None:
        i = self.info
        ix, iy = int(x // i.node_size), int(y // i.node_size)
        if not (0 <= ix < i.nodes_x and 0 <= iy < i.nodes_y):
            return None
        index = iy * i.nodes_x + ix
        if index not in self._nodes:
            self._nodes[index] = self.terrain.node_heights(index, i.min_height, i.max_height)
        g = self._nodes[index]
        u = (x - ix * i.node_size) / i.node_size * (g.width - 1)
        v = (y - iy * i.node_size) / i.node_size * (g.height - 1)
        c, r = min(int(u), g.width - 2), min(int(v), g.height - 2)
        fu, fv = u - c, v - r
        h = g.values
        top = h[r * g.width + c] * (1 - fu) + h[r * g.width + c + 1] * fu
        low = h[(r + 1) * g.width + c] * (1 - fu) + h[(r + 1) * g.width + c + 1] * fu
        return top * (1 - fv) + low * fv


@dataclass
class Gap:
    median: float
    p90: float
    samples: int


def navmesh_terrain_gap(scene_dir: Path) -> Gap:
    """|navmesh vertex height - terrain height| over every navmesh vertex above the terrain grid. A
    vertex on a wall, bridge or floor is far from the ground, so read the median, not the tail."""
    scene_dir = Path(scene_dir)
    nav = read_navmesh((scene_dir / "navmesh.bin").read_bytes())
    field_ = HeightField(read_terrain((scene_dir / "terrain.bin").read_bytes()), terrain_info(scene_dir))
    gaps = sorted(abs(z - h) for x, y, z in nav.vertices if (h := field_.at(x, y)) is not None)
    if not gaps:
        raise SceneBinError(f"{scene_dir}: no navmesh vertex lies over the terrain")
    return Gap(gaps[len(gaps) // 2], gaps[len(gaps) * 9 // 10], len(gaps))
