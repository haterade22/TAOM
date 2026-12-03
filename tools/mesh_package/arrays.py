"""What TAOM adds between the add-on's Blender converter and its mesh writer (#1676).

The converter (vendor/bannerlord_blender_mesh.py) turns a Blender mesh into submesh arrays, and
the writer (vendor/bannerlord_mesh_writer.py) turns the arrays into a package and its cache file.
A trial on a Gondor bracer against the Kit's own package of the same FBX (2026-12-01,
docs/features/kitless-mesh-export.md) showed positions, UVs and skin weights equal to the Kit's,
and four things our assets need on top. Each is one function here, pure numpy, tested without
Blender. `load_arrays` mends a fifth, the byte order of the vertex colours (`kit_colours`):

  engine_frame   the Kit's frame is Blender world space turned half about the vertical axis
                 (x and y change sign), with no shift: under that map the bracer's positions equal
                 the Kit's exactly. The converter's own armature-space rule gave our rigs a
                 quarter turn. `check_rig` then holds the file's bones against the engine
                 skeleton, so a file in another frame, at another scale or on another skeleton is
                 refused. The bones are a check and never move the mesh: fitted to the skeleton,
                 the bracer would have moved 2 cm against the Kit's package.
  weld           equal corners of a mesh with shape keys become one vertex record. The converter
                 gives such a mesh one record for each triangle corner, so the bracer's LOD0,
                 which carries hand morphs, had 4,864 records against the Kit's 1,500.
  kit_names      submeshes get the Kit's names: `<object>` for one material, `<object>.<k>` for
                 several, lower case.
  bind_materials a submesh takes the GUID of the Kit-made material of the same name in the
                 module. The add-on's own texture path writes uncompressed textures with no mips
                 and is not used.
"""
from __future__ import annotations

import json
import re
import struct
from dataclasses import dataclass
from pathlib import Path

import numpy as np

LOD_RX = re.compile(r"(?:[._]lod)(\d+)(?:[._]|$)", re.IGNORECASE)
NOT_IN_A_FILE_NAME = set('<>:"/\\|?*')
MATERIAL_TYPE_GUID = bytes.fromhex("9313b01d0269194f83bab37a39830717")
SKELETON_TYPE_GUID = bytes.fromhex("d5a335c6bbeadd45883eaa57e4196113")
SKELDEF_TYPE_GUID = bytes.fromhex("377dd01120e76b40ab67c846f96a8771")
FIELDS = ("P", "pi", "N", "T", "B", "uv0", "uv1", "c0", "F")


class MeshError(Exception):
    """A refusal: the input does not fit, so nothing is written."""


@dataclass(frozen=True)
class Frame:
    rotation: np.ndarray       # 3x3, det +1
    translation: np.ndarray    # 3


# Engine space from Blender world space, for an FBX read by Blender's importer: a half turn about Z.
# Measured against the Kit's package of the same FBX (kitless-mesh-export.md, "The frame").
ENGINE_FROM_BLENDER = Frame(np.diag([-1.0, -1.0, 1.0]), np.zeros(3))


@dataclass(frozen=True)
class RigCheck:
    bones: int                 # bones the file and the skeleton both name
    worst: float               # the largest distance between a bone head, in the engine frame, and its engine origin
    worst_bone: str
    median: float


def lod_of(object_name: str) -> int:
    m = LOD_RX.search(object_name)
    return int(m.group(1)) if m else 0


def base_of(object_name: str) -> str:
    """The object name without its LOD suffix: the metamesh the object belongs to."""
    return re.sub(r"[._]lod\d+$", "", object_name, flags=re.IGNORECASE)


def with_suffix(object_name: str, suffix: str) -> str:
    """The object name with `suffix` on its mesh name, before any LOD part: a build under another name,
    so a staged mesh can stand beside the Kit's package of the same source."""
    if not suffix:
        return object_name
    if not re.fullmatch(r"[A-Za-z0-9_]+", suffix):
        raise MeshError(f"name suffix {suffix!r}: letters, digits and underscores only")
    base = base_of(object_name)
    out = base + suffix + object_name[len(base):]
    if base_of(out) != base + suffix or lod_of(out) != lod_of(object_name):
        raise MeshError(f"name suffix {suffix!r}: {out!r} reads as another mesh or LOD")
    return out


def check_rig(blender_bones: dict, engine_bones: dict, limit: float, frame: Frame = ENGINE_FROM_BLENDER) -> RigCheck:
    """Hold the file's bone heads, moved into the engine frame, against the skeleton's bone origins.
    A refusal when fewer than 3 bones are shared, or when the median distance is over `limit`: the
    file is in another frame, at another scale, or on another skeleton. The median, because one
    bone of a good rig can sit far from the skeleton's (85.7 mm on a horse rig whose median is
    4.6 mm), while a rig on the wrong skeleton is off everywhere (median 218 mm)."""
    lower = {k.lower(): np.asarray(v, float) for k, v in engine_bones.items()}
    shared = sorted(k for k in blender_bones if k.lower() in lower)
    if len(shared) < 3:
        raise MeshError(f"only {len(shared)} bones of the file are in the skeleton; the check needs 3")
    a = np.array([blender_bones[k] for k in shared], float) @ frame.rotation.T + frame.translation
    b = np.array([lower[k.lower()] for k in shared], float)
    dist = np.linalg.norm(a - b, axis=1)
    worst = int(dist.argmax())
    check = RigCheck(len(shared), float(dist[worst]), shared[worst], float(np.median(dist)))
    if check.median > limit:
        size = float(np.linalg.norm(a - a.mean(0)) / max(np.linalg.norm(b - b.mean(0)), 1e-12))
        raise MeshError(f"the file's bones are not where the skeleton's are: the median distance is {check.median:.4f} m "
                        f"over {check.bones} bones (limit {limit} m; worst {check.worst_bone}, {check.worst:.4f} m); "
                        f"the rig is {size:.3f} times the skeleton's size")
    return check


def apply_frame(sub: dict, frame: Frame) -> dict:
    out = dict(sub)
    r = frame.rotation
    out["P"] = (np.asarray(sub["P"], float) @ r.T + frame.translation).astype(np.float32)
    for key in ("N", "T", "B"):
        if sub.get(key) is not None:
            out[key] = (np.asarray(sub[key], float) @ r.T).astype(np.float32)
    frames = []
    for f in sub.get("frames") or []:
        p = np.asarray(f["P"], float)
        n = np.asarray(f["N"], float)
        g = dict(f)
        g["P"] = np.c_[p[:, :3] @ r.T + frame.translation, p[:, 3:]].astype(np.float32)
        g["N"] = np.c_[n[:, :3] @ r.T, n[:, 3:]].astype(np.float32)
        frames.append(g)
    out["frames"] = frames
    return out


def weld(sub: dict, tangents, decimals: int = 4) -> dict:
    """Merge vertex records that are equal: the same position index, UVs, colour and normal (to
    `decimals`), in the basis and in every morph frame. Tangents are computed again by `tangents`,
    the vendored writer's own function.

    The converter gives a mesh with shape keys one record for each triangle corner, so that corners
    whose normals differ in some frame stay apart. This keeps those apart and joins the rest: the
    Gondor bracer's LOD0, which carries hand morphs, has 4,864 records from the converter and 1,500
    in the Kit's package."""
    frames = sub.get("frames") or []
    pi = np.asarray(sub["pi"])
    n = np.round(np.asarray(sub["N"], np.float64), decimals) + 0.0      # + 0.0 turns -0.0 into 0.0
    frame_n = [np.round(np.asarray(f["N"], np.float64)[:, :3], decimals) + 0.0 for f in frames]
    uv0 = np.asarray(sub["uv0"], np.float32)
    uv1 = np.asarray(sub["uv1"], np.float32)
    c0 = np.asarray(sub["c0"], np.uint32)
    seen: dict = {}
    remap = np.empty(len(pi), np.int64)
    keep = []
    for i in range(len(pi)):
        key = (int(pi[i]), n[i].tobytes(), uv0[i].tobytes(), uv1[i].tobytes(), int(c0[i]), *(x[i].tobytes() for x in frame_n))
        j = seen.get(key)
        if j is None:
            j = seen[key] = len(keep)
            keep.append(i)
        remap[i] = j
    if len(keep) == len(pi):
        return sub
    keep = np.asarray(keep)
    out = dict(sub)
    out["pi"] = pi[keep].astype(np.uint32)
    normals = np.asarray(sub["N"], np.float32)[keep]
    out["N"] = normals / np.linalg.norm(normals, axis=1, keepdims=True)
    out["uv0"], out["uv1"], out["c0"] = uv0[keep], uv1[keep], c0[keep]
    out["F"] = remap[np.asarray(sub["F"])].astype(np.uint32)
    t, b = tangents(np.asarray(sub["P"], np.float32), out["pi"], out["N"], out["uv0"], out["F"])
    out["T"], out["B"] = np.asarray(t, np.float32), np.asarray(b, np.float32)
    out["frames"] = [dict(f, N=np.asarray(f["N"])[keep]) for f in frames]
    return out


def kit_names(subs: list[dict]) -> list[dict]:
    """Name each submesh as the Kit does, from its Blender object and its place among that object's
    materials, and set its LOD number. Measured on Gondor packages 2026-12-01: `x` and `x.lod1` for
    one material, `x.0`, `x.1`, `x.lod1.0` for several, all lower case."""
    per_object: dict = {}
    for s in subs:
        per_object.setdefault(s["object"], []).append(s)
    out = []
    for obj, group in per_object.items():
        for k, s in enumerate(group):
            t = dict(s)
            t["name"] = obj.lower() if len(group) == 1 else "%s.%d" % (obj.lower(), k)
            t["lod"] = lod_of(obj)
            out.append(t)
    names = [s["name"] for s in out]
    if len(set(names)) != len(names):
        raise MeshError("two submeshes get the same name: " + ", ".join(sorted({n for n in names if names.count(n) > 1})))
    return out


def group_by_base(subs: list[dict]) -> dict:
    """{metamesh name: its submeshes, LOD0 first}. A group with no LOD0 is a refusal."""
    groups: dict = {}
    for s in subs:
        groups.setdefault(base_of(s["object"]).lower(), []).append(s)
    for base, group in groups.items():
        if not base or NOT_IN_A_FILE_NAME & set(base):
            raise MeshError(f"{base!r} cannot name a package file")
        if not any(s["lod"] == 0 for s in group):
            raise MeshError(f"{base}: no LOD0 object, only LODs")
        objects_at: dict = {}
        for s in group:
            objects_at.setdefault(s["lod"], set()).add(s["object"])
        for lod, objects in sorted(objects_at.items()):
            if len(objects) > 1:
                raise MeshError(f"{base}: LOD{lod} is given by more than one object: " + ", ".join(sorted(objects)))
        group.sort(key=lambda s: (s["lod"], s["name"]))
    return groups


def read_toc(path: Path, tcm):
    """A package's items from its header and table of contents alone (no segment data is read)."""
    size = Path(path).stat().st_size
    with open(path, "rb") as fh:
        head = fh.read(tcm.HEADER_SIZE)
        if len(head) < tcm.HEADER_SIZE or head[:4] != tcm.MAGIC:
            raise tcm.CloneError("not a tpac")
        toc = struct.unpack_from("<Q", head, 28)[0]
        if toc > size - tcm.HEADER_SIZE:
            raise tcm.CloneError(f"table of contents of {toc} bytes in a file of {size}")
        head += fh.read(toc)
    return tcm.parse(head)


def read_segment(path: Path, seg) -> bytes:
    """One segment's data, unpacked, read from the file by its table entry."""
    with open(path, "rb") as fh:
        fh.seek(seg.offset)
        blob = fh.read(seg.storage)
    if len(blob) != seg.storage:
        raise MeshError(f"{Path(path).name} ends inside a segment")
    if not seg.is_compressed:
        return blob
    import lz4.block
    try:
        return lz4.block.decompress(blob, uncompressed_size=seg.actual)
    except lz4.block.LZ4BlockError as exc:
        raise MeshError(f"a segment of {Path(path).name} does not unpack: {exc}") from exc


def material_index(modules: list[Path], tcm, unread: list | None = None) -> dict:
    """{lower-case material name: (item GUID, path)} over the modules' `Assets` trees. A name two
    packages define with different GUIDs maps to None, and binding it is a refusal. A package
    whose table does not read is skipped and its path is added to `unread`."""
    index: dict = {}
    for module in modules:
        for path in sorted((Path(module) / "Assets").rglob("*.tpac")):
            try:
                pkg = read_toc(path, tcm)
            except (tcm.CloneError, struct.error, OSError, ValueError, MemoryError, OverflowError):
                if unread is not None:
                    unread.append(path)
                continue
            for it in pkg.items:
                if it.type_guid != MATERIAL_TYPE_GUID:
                    continue
                key = it.name.lower()
                if key in index and index[key] is not None and index[key][0] != it.item_guid:
                    index[key] = None
                elif key not in index:
                    index[key] = (it.item_guid, path)
    return index


def bind_materials(subs: list[dict], index: dict, unread: list | None = None) -> list[dict]:
    missing, twice = set(), set()
    out = []
    for s in subs:
        key = s["material"].lower()
        hit = index.get(key, False)
        if hit is False:
            missing.add(s["material"])
        elif hit is None:
            twice.add(s["material"])
        else:
            t = dict(s)
            t["material"] = key
            t["material_guid"] = hit[0]
            out.append(t)
    if missing or twice:
        parts = []
        if missing:
            parts.append("no material named " + ", ".join(sorted(missing)) + " in the module's Assets")
            if unread:
                parts.append(f"{len(unread)} package(s) there could not be read, the first {Path(unread[0]).name}")
        if twice:
            parts.append("defined with two GUIDs: " + ", ".join(sorted(twice)))
        raise MeshError("; ".join(parts))
    return out


def engine_skeleton(path: Path, name: str, tcm, tsd) -> tuple[list[str], dict]:
    """(bone names in engine order, {bone: origin in engine space}) of a skeleton in a package."""
    pkg = read_toc(Path(path), tcm)             # the table only: Native's core_game.tpac is 3 GB
    item = next((i for i in pkg.items if i.type_guid == SKELETON_TYPE_GUID and i.name == name), None)
    if item is None:
        raise MeshError(f"no skeleton named {name!r} in {path}")
    seg = next((s for s in item.segments if bytes(item.toc[s.entry_pos + 40:s.entry_pos + 56]) == SKELDEF_TYPE_GUID), None)
    if seg is None:
        raise MeshError(f"skeleton {name!r} has no definition segment")
    try:
        bones = tsd.parse_skeleton_definition(read_segment(Path(path), seg))["bones"]
    except (struct.error, UnicodeDecodeError, MemoryError, OverflowError) as exc:
        raise MeshError(f"skeleton {name!r} in {Path(path).name} does not parse: {exc}") from exc
    rot, pos = [], []
    for b in bones:
        m = np.array(b["rest_frame"], float).reshape(4, 4)      # row vectors: rotation rows, then the shift row
        r, t = m[:3, :3], m[3, :3]
        if b["parent_idx"] < 0:
            rot.append(r)
            pos.append(t)
        else:
            rot.append(r @ rot[b["parent_idx"]])
            pos.append(t @ rot[b["parent_idx"]] + pos[b["parent_idx"]])
    return [b["name"] for b in bones], {b["name"]: p for b, p in zip(bones, pos)}


def save_arrays(path: Path, subs: list[dict], meta: dict) -> None:
    data = {"meta": np.array(json.dumps(meta))}
    rows = []
    for i, s in enumerate(subs):
        for key in FIELDS:
            data[f"s{i}_{key}"] = np.asarray(s[key])
        if s.get("W") is not None:
            data[f"s{i}_Ww"] = np.asarray(s["W"]["w"])
            data[f"s{i}_Wb"] = np.asarray(s["W"]["b"])
        for j, f in enumerate(s.get("frames") or []):
            data[f"s{i}_f{j}_P"] = np.asarray(f["P"])
            data[f"s{i}_f{j}_N"] = np.asarray(f["N"])
        rows.append({"object": s["object"], "material": s["material"], "nbones": int(s.get("nbones", 0)),
                     "skinned": s.get("W") is not None, "times": [float(f["time"]) for f in s.get("frames") or []]})
    data["subs"] = np.array(json.dumps(rows))
    np.savez_compressed(path, **data)


def kit_colours(c0: np.ndarray) -> np.ndarray:
    """The converter packs red in the low byte of a vertex colour and blue in the third; the Kit has them the
    other way round. Measured on the Kit's Dale package (kitless-mesh-export.md, "Vertex colours")."""
    c = np.asarray(c0, np.uint32)
    return (c & 0xFF00FF00) | ((c & 0xFF) << 16) | ((c >> 16) & 0xFF)


def load_arrays(path: Path, weight_dtype) -> tuple[list[dict], dict]:
    """The submeshes of an arrays file. The file holds the converter's own values, so the colours are put in the
    Kit's byte order here, for a file of an earlier run too."""
    with open(path, "rb") as fh, np.load(fh, allow_pickle=False) as z:      # our own handle: a file that fails to load is closed
        meta = json.loads(str(z["meta"]))
        rows = json.loads(str(z["subs"]))
        subs = []
        for i, row in enumerate(rows):
            s = {key: z[f"s{i}_{key}"] for key in FIELDS}
            s["c0"] = kit_colours(s["c0"])
            s.update(object=row["object"], material=row["material"], nbones=row["nbones"])
            s["W"] = None
            if row["skinned"]:
                w = np.zeros(len(z[f"s{i}_Ww"]), weight_dtype)
                w["w"], w["b"] = z[f"s{i}_Ww"], z[f"s{i}_Wb"]
                s["W"] = w
            s["frames"] = [dict(time=t, P=z[f"s{i}_f{j}_P"], N=z[f"s{i}_f{j}_N"]) for j, t in enumerate(row["times"])]
            subs.append(s)
    return subs, meta
