#!/usr/bin/env python3
"""Lighten a mesh that is too heavy near the camera by renumbering its levels, with no Modding Kit (#1676).

A metamesh holds one set of submeshes for each level of detail. The level number in a submesh's record
alone decides when the client draws it, and a number with no submesh is filled from the level before
it. So a mesh whose level 0 is too heavy takes its level 1 as the new level 0: the records and the
submesh names change, the Kit's geometry and its cooked streams stay byte for byte.
docs/features/kitless-mesh-export.md, "Fewer triangles by renumbering levels".

  python tools/tpac_mesh_levels.py relevel <module>/Assets/<...>_geo.tpac <metamesh> --levels 1:0,2,3 --out <new folder>
  python tools/tpac_mesh_levels.py install <that folder> [--apply]
  python tools/tpac_mesh_levels.py undo <that folder, or its backup> [--apply]
  python tools/tpac_mesh_levels.py check [--module <folder>]

`relevel` keeps the levels that `--levels` names, `old:new` or one number for a level that keeps its
number, and drops the rest. It writes the package and its cache file (.rdc) into a new folder, at their
places in the module, with `stage.json`: the module, and the hash of each file before and after.

`install` copies that pair into the module. It refuses when a live file is not the one the pair was
built from. The old pair goes to E:/TAOM_backups/mesh-levels first. `undo` puts it back. Both are a dry
run without `--apply`.

`check` is the gate. A Kit import of the old FBX or a reinstall brings the heavy level back in silence,
so each model of `tools/data/mesh_levels.json` must have exactly the levels listed, no more triangles
at level 0 than listed, and a current cache row for each edit segment of its package. `--module` judges
a folder in place of the installed modules, for example a new pair; a folder holding `stage.json` is
judged only on the rows of its package.

Exit 0 done or clean, 1 a refusal or a fault, 2 not run: `check` could not judge a row (no module, no
package, or a file it cannot read), or `--apply` met a running game or Kit.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import os
import re
import shutil
import struct
import sys
import uuid
from dataclasses import dataclass
from pathlib import Path, PurePosixPath, PureWindowsPath

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import tpac_clone_metamesh as tcm  # noqa: E402
import tpac_rdc  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_modules  # noqa: E402

LIST = Path(__file__).resolve().parent / "data" / "mesh_levels.json"
BACKUPS = Path(r"E:/TAOM_backups/mesh-levels")
MANIFEST = "stage.json"
NAMES_TYPE = bytes.fromhex("f6304064428a864cb9359b9daa9391c2")
# The metamesh record, as the vendored writer's meta_record lays it out (tools/mesh_package/vendor).
HEAD = 60               # i64 length, u32 version, 16 source GUID, f32 visible distance, 28 bytes
NAME_AT = 45            # a submesh: 1 byte, u32 level, u32, 16 group, u32, 16 GUID, then its sized name
AFTER_FLAGS = 16 + 32 + 36          # material GUID, two vec4, nine u32; then five u32 counts, the second the triangles
PARAMS = 63             # the material parameters and one flag; a cloth submesh has more, and is refused
TAIL = bytes(20) + b"\x01\x01"
LEVEL = re.compile(rb"\.lod(\d+)(?=\.|$)")
HEX64 = re.compile(r"^[0-9a-f]{64}$")


class LevelsError(Exception):
    """A refusal: the request or the file does not fit, so nothing is written."""


@dataclass(frozen=True)
class Sub:
    level: int
    guid: bytes
    name: bytes
    triangles: int
    raw: bytes
    flags: tuple[bytes, ...] = ()


def submeshes(item: tcm.Item) -> list[Sub]:
    """The submeshes of a metamesh. A submesh has no size field, so one unknown field moves every
    later one: the record must end where a known record ends, and name the item's edit segments in order."""
    start, end = tcm._metadata_span(item)
    rec = bytes(item.toc[start:end])
    subs = []
    try:
        at = HEAD + 4
        for _ in range(struct.unpack_from("<I", rec, HEAD)[0]):
            first = at
            level = struct.unpack_from("<I", rec, at + 1)[0]
            guid = rec[at + NAME_AT - 16:at + NAME_AT]
            name, at = _sized(rec, at + NAME_AT)
            flags = struct.unpack_from("<II", rec, at)[1]
            at += 8
            sub_flags = []
            for _ in range(flags):
                flag, at = _sized(rec, at)
                sub_flags.append(flag)
            if any(f.lower() == b"uses_cloth_simulation" for f in sub_flags):
                raise LevelsError(f"{item.name}: cloth submesh {name.decode('utf-8', 'replace')!r} (uses_cloth_simulation) is refused")
            at += AFTER_FLAGS
            triangles = struct.unpack_from("<5I", rec, at)[1]
            at += 20 + 3 * 16 + 4 + 4 + PARAMS      # counts, box, centre, radius, bone count, parameters
            subs.append(Sub(level, guid, name, triangles, rec[first:at], tuple(sub_flags)))
    except struct.error as exc:
        raise LevelsError(f"{item.name}: a record layout this tool does not know ({exc})") from exc
    edits = [s.guid for s in item.segments if tpac_rdc.segment_type(item, s) == tpac_rdc.EDIT_DATA_TYPE]
    if rec[at:] != TAIL or [s.guid for s in subs] != edits:
        raise LevelsError(f"{item.name}: a record layout this tool does not know (cloth, for example)")
    return subs


def _sized(data: bytes, at: int) -> tuple[bytes, int]:
    n = struct.unpack_from("<i", data, at)[0]
    if not 0 <= n < 512 or at + 4 + n > len(data):
        raise struct.error(f"string of {n} bytes at {at}")
    return data[at + 4:at + 4 + n], at + 4 + n


def _names(item: tcm.Item) -> tuple[tcm.Segment, list[tuple[bytes, bytes]]]:
    """The segment that binds each submesh name to a material name, and its pairs."""
    bindings = [s for s in item.segments if s.is_binding]
    known = {tpac_rdc.EDIT_DATA_TYPE, NAMES_TYPE}
    if len(bindings) != 1 or any(tpac_rdc.segment_type(item, s) not in known for s in item.segments):
        raise LevelsError(f"{item.name}: segments this tool does not know")
    if bindings[0].is_compressed:
        import lz4.block
        try:
            raw = tcm.segment_payload(item, bindings[0])
        except (lz4.block.LZ4BlockError, ValueError) as exc:
            raise LevelsError(f"{item.name}: the names segment does not unpack ({exc})") from exc
    else:
        raw = tcm.segment_payload(item, bindings[0])
    pairs, at = [], 4
    try:
        for _ in range(struct.unpack_from("<I", raw, 0)[0]):
            name, at = _sized(raw, at)
            material, at = _sized(raw, at)
            pairs.append((name, material))
    except struct.error as exc:
        raise LevelsError(f"{item.name}: the names segment does not read ({exc})") from exc
    if at != len(raw):
        raise LevelsError(f"{item.name}: the names segment does not read (bytes are left over)")
    return bindings[0], pairs


def parse_plan(text: str) -> dict[int, int]:
    """`1:0,2,3` -> {1: 0, 2: 2, 3: 3}. An argparse type."""
    plan: dict[int, int] = {}
    for part in text.split(","):
        m = re.fullmatch(r"(\d+)(?::(\d+))?", part.strip())
        if not m or int(m[1]) in plan:
            raise argparse.ArgumentTypeError(f"{part!r}: each level once, as old:new or one number")
        plan[int(m[1])] = int(m[2] or m[1])
    numbers = [plan[old] for old in sorted(plan)]
    if numbers[0] != 0 or any(a >= b for a, b in zip(numbers, numbers[1:])):
        raise argparse.ArgumentTypeError(f"{text!r}: the new numbers must start at 0 and grow with the old ones")
    return plan


def relevel_item(item: tcm.Item, plan: dict[int, int]) -> tuple[tcm.Item, set[bytes]]:
    """The metamesh with the planned levels only, and the GUIDs of the segments it lost."""
    import lz4.block
    import xxhash
    subs = submeshes(item)
    binding, pairs = _names(item)
    names = [s.name for s in subs]
    if len(set(names)) != len(names):
        raise LevelsError(f"{item.name}: two submeshes have one name")
    if sorted(n for n, _ in pairs) != sorted(names):        # the Kit writes the two lists in different orders
        raise LevelsError(f"{item.name}: the names segment does not list the record's submeshes")
    absent = sorted(set(plan) - {s.level for s in subs})
    if absent:
        raise LevelsError(f"{item.name}: no level {absent}; it has {sorted({s.level for s in subs})}")

    material_of = dict(pairs)
    records, bound, dropped = [], [], set()
    for s in subs:
        if s.level not in plan:
            dropped.add(s.guid)
            continue
        new, name = plan[s.level], s.name
        if new != s.level:
            if [int(n) for n in LEVEL.findall(name)] != [s.level]:
                raise LevelsError(f"{item.name}: the name {name!r} does not say level {s.level}")
            name = LEVEL.sub(b"" if new == 0 else b".lod%d" % new, name)
        records.append(s.raw[:1] + struct.pack("<I", new) + s.raw[5:NAME_AT] + tcm._sized(name) + s.raw[NAME_AT + 4 + len(s.name):])
        bound.append((name, material_of[s.name]))
    if len({n for n, _ in bound}) != len(bound):
        raise LevelsError(f"{item.name}: two submeshes have one name under the new numbers")

    start, end = tcm._metadata_span(item)
    after = item.segments[-1].entry_pos + tcm.SEG_ENTRY_SIZE
    if bytes(item.toc[after:]) != bytes(4):
        raise LevelsError(f"{item.name}: it lists dependencies, which this tool does not know")
    body = bytes(item.toc[start + 8:start + HEAD]) + struct.pack("<I", len(records)) + b"".join(records) + TAIL
    record = struct.pack("<q", len(body)) + body
    raw = struct.pack("<I", len(bound)) + b"".join(tcm._sized(n) + tcm._sized(m) for n, m in bound)
    packed = lz4.block.compress(raw, store_size=False)
    compressed = len(packed) < len(raw)
    if not compressed:
        packed = raw

    entries, blobs = [], []
    for seg, blob in zip(item.segments, item.blobs):
        if seg.guid in dropped:
            continue
        entry = bytearray(item.toc[seg.entry_pos:seg.entry_pos + tcm.SEG_ENTRY_SIZE])
        if seg is binding:
            blob = packed
            struct.pack_into("<QQ", entry, 8, len(raw), len(packed))
            struct.pack_into("<Q", entry, 56, xxhash.xxh64(raw, seed=0).intdigest())
            entry[68] = 1 if compressed else 0
        entries.append(bytes(entry))
        blobs.append(blob)
    toc = (bytes(item.toc[:start]) + record + struct.pack("<Q", xxhash.xxh64(record, seed=0).intdigest())
           + struct.pack("<i", len(entries)) + b"".join(entries) + bytes(4))
    return tcm._reparse(toc, blobs), dropped


def _sha(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def _file_sha(path: Path) -> str | None:
    return _sha(path.read_bytes()) if path.is_file() else None


def _check_no_rtemp(cache: Path) -> None:
    """Refuse when an unfinished Kit write stands beside the cache file."""
    if Path(str(cache) + ".rtemp").exists():
        raise LevelsError(f"{cache.name}.rtemp exists, an unfinished Kit write for this package")


def _cmd_relevel(a) -> int:
    import lz4.block
    import tpac_write_mesh
    source, out = Path(a.package).resolve(), Path(a.out).resolve()
    module = tpac_rdc.module_of(source)
    if module is None:
        raise LevelsError(f"{source} is not under a module's Assets folder")
    if out.exists():
        raise LevelsError(f"{out} exists; name a new folder")
    if module in out.parents or tpac_write_mesh.inside_a_module(out):
        raise LevelsError(f"{out} is inside a module")
    old_data = source.read_bytes()
    pkg = tcm.parse(old_data)
    if tcm.serialize(pkg.package_guid, pkg.items, pkg.version) != old_data:
        raise LevelsError(f"{source.name} does not re-serialise to itself")
    cache = module / "RuntimeDataCache" / tpac_rdc.rdc_name(pkg.package_guid)
    _check_no_rtemp(cache)
    old_rdc = cache.read_bytes()
    rows = tpac_rdc.read(old_rdc)               # refuses every file that would not pack to itself
    found = [it for it in pkg.items if it.is_metamesh and it.name == a.metamesh]
    if len(found) != 1:
        raise LevelsError(f"{source.name} has {len(found)} metameshes named {a.metamesh!r}")

    new_item, dropped = relevel_item(found[0], a.levels)
    data = tcm.serialize(pkg.package_guid, [new_item if it is found[0] else it for it in pkg.items], pkg.version)
    rdc = tpac_rdc.pack([r for r in rows if not (r.owner == new_item.item_guid and r.data_id in dropped)])
    files = [(source.relative_to(module), old_data, data), (cache.relative_to(module), old_rdc, rdc)]
    try:
        for rel, _, new in files:
            (out / rel).parent.mkdir(parents=True, exist_ok=True)
            (out / rel).write_bytes(new)
        try:
            problems = tpac_write_mesh.verify_outputs(out / files[0][0], out / files[1][0])
        except lz4.block.LZ4BlockError as exc:
            raise LevelsError(f"a packed block does not unpack ({exc})") from exc
        if problems:
            raise LevelsError("the new pair does not read back clean: " + "; ".join(problems))
        (out / MANIFEST).write_text(json.dumps({
            "module": module.as_posix(), "metamesh": a.metamesh,
            "files": [{"path": rel.as_posix(), "old": _sha(old), "new": _sha(new)} for rel, old, new in files]}, indent=1), encoding="utf-8")
    except BaseException:
        shutil.rmtree(out, ignore_errors=True)
        raise
    old_subs, new_subs = submeshes(found[0]), submeshes(new_item)
    was = {s.guid: s.level for s in old_subs}
    for s in new_subs:
        print(f"  level {s.level} (was {was[s.guid]}) {s.name.decode('utf-8', 'replace'):40s} {s.triangles:8d} triangles")
    old_l0 = [s for s in old_subs if s.level == 0]
    new_l0 = [s for s in new_subs if s.level == 0]
    old_mat, new_mat = dict(_names(found[0])[1]), dict(_names(new_item)[1])
    lost = [
        ("submesh", sorted({s.name for s in old_l0} - {s.name for s in new_l0})),
        ("material", sorted({old_mat[s.name] for s in old_l0} - {new_mat[s.name] for s in new_l0})),
        ("flag", sorted({f for s in old_l0 for f in s.flags} - {f for s in new_l0 for f in s.flags})),
    ]
    if any(vals for _, vals in lost):
        print("  warning: level 0 lost (a scene or prefab that names them changes nothing any more):")
        for kind, vals in lost:
            for val in vals:
                print(f"    {kind}: {val.decode('utf-8', 'replace')}")
    else:
        print("  level 0 lost no submesh name, material or flag")
    for rel, old, new in files:
        print(f"  {rel.as_posix()}: {len(old)} -> {len(new)} bytes")
    print(f"written to {out}; the module is unchanged (install puts the pair in)")
    return 0


@dataclass(frozen=True)
class Staged:
    path: str
    live: Path
    old: str
    new: str


def _safe_rel(path: str) -> PurePosixPath:
    """A relative path with no drive, no root and no `..`."""
    if not isinstance(path, str) or not path:
        raise ValueError(f"bad relative path: {path!r}")
    wp, pp = PureWindowsPath(path), PurePosixPath(path)
    if not wp.parts or wp.is_absolute() or wp.drive or wp.root or pp.is_absolute() or ".." in wp.parts or ".." in pp.parts:
        raise ValueError(f"bad relative path: {path!r}")
    return PurePosixPath(*wp.parts)


def _read_manifest(folder: Path) -> tuple[list[Staged], Path, dict]:
    """The staged files, the folder of their backup and the parsed manifest."""
    try:
        m = json.loads((folder / MANIFEST).read_text(encoding="utf-8"))
        if not isinstance(m, dict) or not isinstance(m.get("module"), str) or not m["module"].strip():
            raise ValueError("missing module")
        raw_files = m.get("files")
        if not isinstance(raw_files, list) or len(raw_files) != 2:
            raise ValueError("manifest must list one package and its cache file")
        mod_root = Path(m["module"]).resolve()
        files = []
        for entry in raw_files:
            if not isinstance(entry, dict) or set(entry) != {"path", "old", "new"}:
                raise ValueError("bad file entry")
            rel = _safe_rel(entry["path"])
            for k in ("old", "new"):
                if not isinstance(entry[k], str) or not HEX64.fullmatch(entry[k]):
                    raise ValueError(f"bad {k} hash")
            live = (mod_root / Path(*rel.parts)).resolve()
            if mod_root not in live.parents:
                raise ValueError(f"path escapes module: {entry['path']!r}")
            files.append(Staged(rel.as_posix(), live, entry["old"], entry["new"]))
        pkg_rel, rdc_rel = PurePosixPath(files[0].path), PurePosixPath(files[1].path)
        if len(pkg_rel.parts) < 2 or pkg_rel.parts[0].lower() != "assets" or pkg_rel.suffix.lower() != ".tpac":
            raise ValueError(f"first entry is not a package under Assets: {files[0].path!r}")
        if len(rdc_rel.parts) != 2 or rdc_rel.parts[0].lower() != "runtimedatacache" or rdc_rel.suffix.lower() != ".rdc":
            raise ValueError(f"second entry is not a cache file under RuntimeDataCache: {files[1].path!r}")
        uuid.UUID(rdc_rel.stem)
        key = _sha("\0".join((mod_root.as_posix(), files[0].path, files[0].old, files[1].old)).encode("utf-8"))[:16]
        return files, BACKUPS / f"{pkg_rel.stem}-{key}", m
    except (OSError, ValueError, KeyError, TypeError, IndexError) as exc:
        raise LevelsError(f"{folder} is not a folder that relevel wrote ({type(exc).__name__}: {exc})") from exc


def _check_pair_guid(pkg_path: Path, rdc_path: str) -> None:
    """Refuse a manifest whose cache file is not named after the package's own GUID."""
    with open(pkg_path, "rb") as fh:
        head = fh.read(tcm.HEADER_SIZE)
    if len(head) < tcm.HEADER_SIZE or head[:4] != tcm.MAGIC:
        raise LevelsError(f"{pkg_path} is not a tpac package")
    want = tpac_rdc.rdc_name(head[8:24])
    if PurePosixPath(rdc_path).name.lower() != want.lower():
        raise LevelsError(f"{rdc_path} is not the cache file of {pkg_path.name} (expected {want})")


def _same_backup(backup: Path, manifest: dict, files: list[Staged]) -> bool:
    """True when an existing backup folder holds the exact same operation and intact old files."""
    if not backup.is_dir():
        return False
    try:
        bm = json.loads((backup / MANIFEST).read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return False
    return bm == manifest and all(_file_sha(backup / f.path) == f.old for f in files)


def _copy_pair(files: list[Staged], source: Path, which: str) -> None:
    """Copy files from `source` to their live places in the caller's order, skipping any already at the
    wanted hash. Every `.tmp` copy is complete and verified before any live file changes."""
    todo = [f for f in files if _file_sha(f.live) != getattr(f, which)]
    temps = [f.live.with_name(f.live.name + ".tmp") for f in todo]
    try:
        for f, tmp in zip(todo, temps):
            shutil.copy2(source / f.path, tmp)
            if _file_sha(tmp) != getattr(f, which):
                raise LevelsError(f"{source / f.path} is not the file that {MANIFEST} names")
        for f, tmp in zip(todo, temps):
            os.replace(tmp, f.live)
    finally:
        for tmp in temps:
            tmp.unlink(missing_ok=True)
    for f in todo:
        if _file_sha(f.live) != getattr(f, which):
            raise LevelsError(f"{f.live} does not read back as written")


def _cmd_install(a, running) -> int:
    stage = Path(a.stage).resolve()
    files, backup, manifest = _read_manifest(stage)
    _check_no_rtemp(files[1].live)
    live = [_file_sha(f.live) for f in files]
    if live == [f.new for f in files]:
        _check_pair_guid(files[0].live, files[1].path)
        print("the new pair is in already")
        return 0
    for f, now in zip(files, live):
        if now != f.old:
            raise LevelsError(f"{f.live} is not the file the pair was built from ({now}); run relevel again, "
                              "or undo when an earlier copy stopped half way")
        if _file_sha(stage / f.path) != f.new:
            raise LevelsError(f"{stage / f.path} is not the file that {MANIFEST} names")
    _check_pair_guid(stage / files[0].path, files[1].path)
    _check_pair_guid(files[0].live, files[1].path)
    reuse_backup = False
    if backup.exists():
        if not _same_backup(backup, manifest, files):
            raise LevelsError(f"backup {backup} already exists for another operation or is damaged")
        reuse_backup = True
    for f in files:
        print(f"  {f.live}\n    backup {backup / f.path}")
    if not a.apply:
        print("dry run, nothing written; --apply copies the pair")
        return 0
    if _blocked(running):
        return 2
    if not reuse_backup:
        try:
            for f in files:
                (backup / f.path).parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(f.live, backup / f.path)
                if _file_sha(backup / f.path) != f.old:
                    raise LevelsError(f"the backup {backup / f.path} is not a copy of the live file")
            shutil.copy2(stage / MANIFEST, backup / MANIFEST)
        except BaseException:
            shutil.rmtree(backup, ignore_errors=True)
            raise
    try:
        _copy_pair(files, stage, "new")                     # package first, then cache: a stop leaves a drawing pair
    except (OSError, LevelsError) as exc:
        try:
            _copy_pair(list(reversed(files)), backup, "old")  # cache first, then package
        except (OSError, LevelsError) as back_exc:
            print(f"error: install failed ({exc}) and rollback from {backup} failed ({back_exc}); "
                  f"the pair is half done (the live files still draw). "
                  f'Undo: python tools/tpac_mesh_levels.py undo "{backup}" --apply')
            return 1
        raise
    print(f'the new pair is in. Undo: python tools/tpac_mesh_levels.py undo "{backup}" --apply')
    return 0


def _cmd_undo(a, running) -> int:
    folder = Path(a.stage).resolve()
    files, backup, _ = _read_manifest(folder)
    source = folder if all(_file_sha(folder / f.path) == f.old for f in files) else backup
    _check_no_rtemp(files[1].live)
    live = [_file_sha(f.live) for f in files]
    if live == [f.old for f in files]:
        _check_pair_guid(files[0].live, files[1].path)
        print("the old pair is in already")
        return 0
    for f, now in zip(files, live):
        if now not in (f.old, f.new):
            raise LevelsError(f"{f.live} is neither the old nor the new file ({now}); a later change is not undone")
        if _file_sha(source / f.path) != f.old:
            raise LevelsError(f"the backup {source / f.path} is missing or changed")
    _check_pair_guid(source / files[0].path, files[1].path)
    for f in files:
        print(f"  {source / f.path}\n    to {f.live}")
    if not a.apply:
        print("dry run, nothing written; --apply puts the old pair back")
        return 0
    if _blocked(running):
        return 2
    try:
        _copy_pair(list(reversed(files)), source, "old")    # cache first, then package: a stop leaves a drawing pair
    except (OSError, LevelsError) as exc:
        print(f"error: undo from {source} failed ({exc}); the pair is half done (the live files still draw). "
              f'Undo: python tools/tpac_mesh_levels.py undo "{source}" --apply')
        return 1
    print("the old pair is back")
    return 0


def _blocked(running) -> bool:
    live = running()
    if live:
        print(f"cannot write while {', '.join(live)} runs: close the game and the Kit")
    return bool(live)


def check_row(row: dict, module: Path) -> list[str]:
    """What is wrong with one listed model. Raises when it cannot be judged."""
    path = module / row["package"]
    if not path.is_file():
        raise LevelsError(f"no such package: {path}")
    size = path.stat().st_size
    pkg = tpac_rdc.read_toc(path)
    faults = []
    need = max((s.offset + s.storage for it in pkg.items for s in it.segments), default=0)
    if size < need:
        faults.append(f"package ends at {size} bytes, before the end of its segments at {need}")
    found = [it for it in pkg.items if it.is_metamesh and it.name == row["metamesh"]]
    if len(found) != 1:
        faults.append(f"{len(found)} metameshes of this name in the package")
    else:
        subs = submeshes(found[0])
        levels = sorted({s.level for s in subs})
        if levels != row["levels"]:
            faults.append(f"levels {levels}, the list says {row['levels']}")
        near = sum(s.triangles for s in subs if s.level == 0)
        if near > row["max_triangles"]:
            faults.append(f"{near} triangles at level 0, the list allows {row['max_triangles']}")
    cache = module / "RuntimeDataCache" / tpac_rdc.rdc_name(pkg.package_guid)
    if not cache.is_file():
        faults.append(f"no cache file {cache.name}, so the client draws nothing of the package")
    else:
        faults += [f"{p.kind} {p.item} {p.segment.hex()[:8]}: {p.detail}" for p in tpac_rdc.check_package(pkg, tpac_rdc.read_table_file(cache))]
    return faults


def _read_list(path: Path) -> list[dict]:
    rows = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(rows, list) or not rows:
        raise ValueError("no rows")
    for row in rows:
        if not isinstance(row, dict) or set(row) != {"module", "package", "metamesh", "levels", "max_triangles"}:
            raise ValueError(f"a bad row: {row}")
        for key in ("module", "package", "metamesh"):
            if not isinstance(row[key], str) or not row[key].strip():
                raise ValueError(f"a bad {key}: {row[key]!r}")
        _safe_rel(row["package"])
        levels = row["levels"]
        if (not isinstance(levels, list) or not levels or not all(type(n) is int for n in levels)
                or levels[0] != 0 or any(a >= b for a, b in zip(levels, levels[1:]))):
            raise ValueError(f"bad levels: {levels!r}")
        if type(row["max_triangles"]) is not int or row["max_triangles"] <= 0:
            raise ValueError(f"bad max_triangles: {row['max_triangles']!r}")
    return rows


def _cmd_check(a, list_path: Path) -> int:
    try:
        rows = _read_list(list_path)
    except (OSError, ValueError, TypeError) as exc:
        print(f"NOT RUN: {list_path} does not read: {exc}")
        return 2
    if a.module and (Path(a.module) / MANIFEST).is_file():
        try:
            staged_files, _, _ = _read_manifest(Path(a.module))
        except LevelsError as exc:
            print(f"NOT RUN: {exc}")
            return 2
        want_pkg = staged_files[0].path.lower()
        rows = [r for r in rows if _safe_rel(r["package"]).as_posix().lower() == want_pkg]
        if not rows:
            print(f"NOT RUN: {list_path} has no row for {staged_files[0].path}")
            return 2
    modules = game_modules(DEFAULT_GAME_ROOT)
    faulty = not_run = 0
    for row in rows:
        module = Path(a.module) if a.module else modules / row["module"]
        where = f"{row['metamesh']} ({row['module']}/{row['package']})"
        try:
            if not module.is_dir():
                raise LevelsError(f"the module is not installed: {module}")
            faults = check_row(row, module)
        except (LevelsError, tcm.CloneError, tpac_rdc.RdcError, OSError, struct.error, ValueError, MemoryError, OverflowError) as exc:
            not_run += 1
            print(f"  NOT RUN  {where}: {exc or type(exc).__name__}")
            continue
        faulty += bool(faults)
        print(f"  {'FAULT' if faults else 'ok'}  {where}" + "".join(f"\n      {f}" for f in faults))
    print(f"models={len(rows)} with-faults={faulty} not-judged={not_run}")
    return 1 if faulty else 2 if not_run else 0


def main(argv: list[str] | None = None, running=tpac_rdc.game_or_kit_running, list_path: Path = LIST) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("relevel", help="write a package and its cache file with some levels of one metamesh, renumbered")
    p.add_argument("package", help="the package, in its module's Assets folder")
    p.add_argument("metamesh")
    p.add_argument("--levels", required=True, type=parse_plan, help="the levels to keep, old:new or one number: 1:0,2,3")
    p.add_argument("--out", required=True, help="a new folder outside every module")
    for name, text in (("install", "copy a pair that relevel wrote into its module"), ("undo", "put the old pair back")):
        p = sub.add_parser(name, help=text)
        p.add_argument("stage", help="the folder that relevel wrote" + (", or the backup" if name == "undo" else ""))
        p.add_argument("--apply", action="store_true", help="write (default: dry run)")
    p = sub.add_parser("check", help="gate: the listed models keep their levels, their weight and their cache rows")
    p.add_argument("--module", help="judge this folder in place of the installed modules (a folder with stage.json is judged only on the rows of its package)")
    a = ap.parse_args(argv)
    if a.cmd == "check":
        return _cmd_check(a, list_path)
    try:
        if a.cmd == "relevel":
            return _cmd_relevel(a)
        return (_cmd_install if a.cmd == "install" else _cmd_undo)(a, running)
    except (LevelsError, tcm.CloneError, tpac_rdc.RdcError, OSError, struct.error, ValueError, MemoryError, OverflowError) as exc:
        print(f"refusing: {exc or type(exc).__name__}")
        return 1


if __name__ == "__main__":
    sys.exit(main())
