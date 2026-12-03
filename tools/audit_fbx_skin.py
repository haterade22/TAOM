#!/usr/bin/env python3
"""Audit the skin data of binary FBX files: is it in the shape the engine skins, or must an importer repair it?

The engine skins a vertex with at most four bones whose weights sum to 1. An FBX can hold anything: weights that sum
to 0.3 or 1.6, fourteen influences on one point, bones the skeleton does not have. Every importer then repairs the
file, and the Modding Kit and Blender repair it differently, so the mesh in game does not move as the artist painted
it and a build by another route moves differently again (docs/features/kitless-mesh-export.md, "Skin weights").
This tool reads the skin clusters straight from the file, with no importer between, and names the meshes that need
a repair (#1679).

  python tools/audit_fbx_skin.py <file.fbx or folder> [...] [--skeleton-tpac <package> --skeleton <name>]
                                 [--sum-tolerance 0.01] [--max-influences 4] [--min-weight 0] [--quiet]

For each skinned mesh of each file it prints the range of the weight sums, the most influences on one point and the
bones the skeleton does not have (when a skeleton is named), and a verdict:
  CLEAN       every point has at most `--max-influences` bones and a weight sum within `--sum-tolerance` of 1
  SUMS        a point's weights do not sum to 1
  INFLUENCES  a point has more bones than the engine skins (a weight at or under `--min-weight` is not counted as
              a bone; it still counts in the sum)
  BONES       a cluster names a bone that is not in the skeleton
A mesh with no skin is not listed. An ASCII FBX, or a file that does not parse, is named NOT READ.

Exit 1 when a mesh is not clean, when a file was not read, and when no skinned mesh was read at all (a check that
read nothing has not passed). Read only: it writes nothing.

The default tolerance rests on a measurement (2026-12-01): the two Armory files whose weights the Kit keeps as they
are have sums from 0.992 to 1.000; the three it changes have sums from 0.29 to 1.60.

The binary FBX layout this reads: a 27-byte header (the magic, two bytes, a u32 version), then node records. A
record is: end offset, property count, property bytes, name length (three u32, or three u64 from version 7500, and
a u8), the name, the properties, then child records closed by an all-zero record. A property is a type letter and
its value; an array property (`f d l i b`) is a count, an encoding (1: zlib), a stored length and the data. Skin
data: `Objects` holds `Deformer` nodes of class `Cluster` with `Indexes` and `Weights` arrays, and `Connections`
ties a bone model to its cluster, a cluster to its skin, a skin to its geometry and a geometry to its mesh model.
"""
from __future__ import annotations

import argparse
import struct
import sys
import zlib
from dataclasses import dataclass, field
from pathlib import Path

MAGIC = b"Kaydara FBX Binary  \x00"
ARRAY_FORMATS = {"f": "f", "d": "d", "l": "q", "i": "i", "b": "?"}
SCALAR_FORMATS = {"Y": "<h", "C": "<?", "I": "<i", "F": "<f", "D": "<d", "L": "<q"}


class FbxError(Exception):
    """The bytes are not a binary FBX this reader understands."""


@dataclass
class MeshSkin:
    name: str
    points: dict[int, dict[str, float]] = field(default_factory=dict)     # control point -> {bone: weight}

    @property
    def sums(self) -> tuple[float, float]:
        totals = [sum(b.values()) for b in self.points.values()]
        return min(totals), max(totals)

    @property
    def most_influences(self) -> int:
        return max(len(b) for b in self.points.values())


class Reader:
    def __init__(self, data: bytes):
        if data[:len(MAGIC)] != MAGIC:
            raise FbxError("not a binary FBX (an ASCII FBX is not read)")
        if len(data) <= 27:
            raise FbxError("the file ends at its header")
        self.data = data
        self.version = struct.unpack_from("<I", data, 23)[0]
        self.head = "<QQQB" if self.version >= 7500 else "<IIIB"
        self.head_size = struct.calcsize(self.head)

    def nodes(self, start: int, end: int):
        """(name, properties offset, property count, children start, node end) for the records in [start, end)."""
        o = start
        while o + self.head_size <= end:
            node_end, count, plen, nlen = struct.unpack_from(self.head, self.data, o)
            if node_end == 0:
                return
            props = o + self.head_size + nlen
            if node_end <= o or node_end > len(self.data) or props + plen > node_end:
                raise FbxError(f"a node at {o} does not fit the file")
            yield self.data[o + self.head_size:props].decode("ascii", "replace"), props, count, props + plen, node_end
            o = node_end

    def properties(self, o: int, count: int) -> list:
        out = []
        data = self.data
        for _ in range(count):
            kind = chr(data[o])
            o += 1
            if kind in SCALAR_FORMATS:
                fmt = SCALAR_FORMATS[kind]
                out.append(struct.unpack_from(fmt, data, o)[0])
                o += struct.calcsize(fmt)
            elif kind in ARRAY_FORMATS:
                n, encoding, stored = struct.unpack_from("<III", data, o)
                o += 12
                raw = data[o:o + stored]
                o += stored
                if encoding == 1:
                    raw = zlib.decompress(raw)
                item = ARRAY_FORMATS[kind]
                if len(raw) != n * struct.calcsize("<" + item):
                    raise FbxError("an array's bytes do not fit its length")
                out.append(struct.unpack("<%d%s" % (n, item), raw))
            elif kind in "SR":
                n = struct.unpack_from("<I", data, o)[0]
                o += 4
                if o + n > len(data):
                    raise FbxError("a string runs past the end of the file")
                out.append(data[o:o + n])
                o += n
            else:
                raise FbxError(f"property type {kind!r}")
        return out


def _label(raw: bytes) -> str:
    return raw.split(b"\x00")[0].decode("latin-1")


def read_skins(data: bytes) -> list[MeshSkin]:
    """The skinned meshes of a binary FBX, each with the bones and raw weights of its control points."""
    r = Reader(data)
    try:
        top = {name: (kids, end) for name, _, _, kids, end in r.nodes(27, len(data))}
        if "Objects" not in top or "Connections" not in top:
            raise FbxError("no Objects or no Connections section")
        models, geometries, skins, clusters = {}, {}, set(), {}
        for name, p, count, kids, end in r.nodes(*top["Objects"]):
            if name not in ("Model", "Geometry", "Deformer"):
                continue
            props = r.properties(p, count)
            if len(props) < 3:
                continue
            if name == "Model":
                models[props[0]] = _label(props[1])
            elif name == "Geometry":
                geometries[props[0]] = _label(props[1])
            elif props[2] == b"Skin":
                skins.add(props[0])
            elif props[2] == b"Cluster":
                indexes, weights = (), ()
                for child, cp, cc, _, _ in r.nodes(kids, end):
                    if child == "Indexes":
                        indexes = r.properties(cp, cc)[0]
                    elif child == "Weights":
                        weights = r.properties(cp, cc)[0]
                if len(indexes) != len(weights):
                    raise FbxError("a cluster has %d indexes and %d weights" % (len(indexes), len(weights)))
                clusters[props[0]] = (indexes, weights)
        bone_of, skin_of, geometry_of, model_of = {}, {}, {}, {}
        for name, p, count, _, _ in r.nodes(*top["Connections"]):
            props = r.properties(p, count)
            if len(props) < 3 or props[0] != b"OO":
                continue
            child, parent = props[1], props[2]
            if parent in clusters and child in models:
                bone_of[parent] = models[child]
            elif child in clusters and parent in skins:
                skin_of[child] = parent
            elif child in skins and parent in geometries:
                geometry_of[child] = parent
            elif child in geometries and parent in models:
                model_of[child] = models[parent]
    except (struct.error, zlib.error, IndexError, UnicodeDecodeError) as exc:
        raise FbxError(f"the file does not parse: {type(exc).__name__}: {exc}") from exc
    meshes: dict = {}
    for cluster, (indexes, weights) in clusters.items():
        geometry = geometry_of.get(skin_of.get(cluster))
        if geometry is None:
            continue
        mesh = meshes.setdefault(geometry, MeshSkin(model_of.get(geometry) or geometries.get(geometry) or str(geometry)))
        bone = bone_of.get(cluster, "<cluster with no bone>")
        for point, weight in zip(indexes, weights):
            slot = mesh.points.setdefault(point, {})
            slot[bone] = slot.get(bone, 0.0) + weight
    return sorted((m for m in meshes.values() if m.points), key=lambda m: m.name.lower())


def judge(mesh: MeshSkin, sum_tolerance: float, max_influences: int, min_weight: float, skeleton: set[str] | None) -> tuple[list[str], dict]:
    """(verdict kinds, the numbers) for one mesh. An empty list is CLEAN. `skeleton` holds lower-case bone names."""
    low, high = mesh.sums
    off = sum(1 for b in mesh.points.values() if abs(sum(b.values()) - 1.0) > sum_tolerance)
    counts = [sum(1 for w in b.values() if w > min_weight) for b in mesh.points.values()]
    over = sum(1 for c in counts if c > max_influences)
    foreign = []
    if skeleton is not None:
        foreign = sorted({bone for b in mesh.points.values() for bone in b if bone.lower() not in skeleton}, key=str.lower)
    kinds = (["SUMS"] if off else []) + (["INFLUENCES"] if over else []) + (["BONES"] if foreign else [])
    return kinds, {"points": len(mesh.points), "low": low, "high": high, "off": off, "most": max(counts), "over": over, "foreign": foreign}


def skeleton_bones(package: Path, name: str) -> set[str]:
    tools = Path(__file__).resolve().parent
    for folder in (tools, tools / "mesh_package"):
        if str(folder) not in sys.path:
            sys.path.insert(0, str(folder))
    import arrays
    import tpac_clone_metamesh as tcm
    import tpac_skeleton_dump as tsd
    try:
        names, _ = arrays.engine_skeleton(package, name, tcm, tsd)
    except (arrays.MeshError, tcm.CloneError, struct.error, OSError) as exc:
        raise FbxError(str(exc)) from exc
    return {n.lower() for n in names}


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("paths", nargs="+", help="FBX files, or folders searched for *.fbx")
    ap.add_argument("--skeleton-tpac", default=None)
    ap.add_argument("--skeleton", default=None)
    ap.add_argument("--sum-tolerance", type=float, default=0.01)
    ap.add_argument("--max-influences", type=int, default=4)
    ap.add_argument("--min-weight", type=float, default=0.0, help="a weight at or under this is not counted as an influence")
    ap.add_argument("--quiet", action="store_true", help="print only the meshes that are not clean, and the summary")
    a = ap.parse_args(argv)
    if bool(a.skeleton_tpac) != bool(a.skeleton):
        print("refusing: --skeleton-tpac and --skeleton go together")
        return 1
    skeleton = None
    if a.skeleton:
        try:
            skeleton = skeleton_bones(Path(a.skeleton_tpac), a.skeleton)
        except FbxError as exc:
            print(f"refusing: {exc}")
            return 1
    files = []
    for raw in a.paths:
        path = Path(raw)
        if path.is_dir():
            files += sorted(p for p in path.rglob("*") if p.is_file() and p.suffix.lower() == ".fbx")
        elif path.is_file():
            files.append(path)
        else:
            print(f"refusing: no such file or folder: {path}")
            return 1
    meshes = unclean = unread = 0
    seen: dict[str, int] = {}
    for path in files:
        try:
            skins = read_skins(path.read_bytes())
        except (FbxError, OSError, MemoryError) as exc:
            unread += 1
            print(f"  NOT READ    {path}: {exc}")
            continue
        for mesh in skins:
            meshes += 1
            kinds, n = judge(mesh, a.sum_tolerance, a.max_influences, a.min_weight, skeleton)
            unclean += bool(kinds)
            for kind in kinds:
                seen[kind] = seen.get(kind, 0) + 1
            if kinds or not a.quiet:
                print("  %-10s %s :: %s  points %d  sums %.3f to %.3f (%d off)  most influences %d (%d points over %d)%s"
                      % ("+".join(kinds) or "CLEAN", path.name, mesh.name, n["points"], n["low"], n["high"], n["off"], n["most"],
                         n["over"], a.max_influences, ("  bones not in the skeleton: " + ", ".join(n["foreign"][:6])) if n["foreign"] else ""))
    print(f"files={len(files)} not-read={unread} skinned-meshes={meshes} not-clean={unclean}"
          + "".join(f" {k}={v}" for k, v in sorted(seen.items())))
    if meshes == 0:
        print("no skinned mesh was read: nothing checked")
        return 1
    return 1 if unclean or unread else 0


if __name__ == "__main__":
    sys.exit(main())
