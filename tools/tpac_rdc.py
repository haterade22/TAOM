#!/usr/bin/env python3
"""Read, check and write RuntimeDataCache (`.rdc`) files: the cooked data the game client loads
beside a loose `Assets/` package. `cook` gives a tool-written mesh package its cache file with no
Modding Kit save. Dry run by default; `--apply` writes; never over a file.

WHY THIS EXISTS. A mesh package in a loose `Assets/` tree holds edit data only. The render data
(the vertex stream) is in `<module>/RuntimeDataCache/<package GUID>.rdc`, and a package without
that file draws nothing and logs nothing (#616). Until this tool only the Kit wrote the file, so
every `tpac_clone_metamesh.py` output waited for a Kit save.

HOW COOK WORKS. A vertex-stream entry carries the xxHash64 of the edit data it was cooked from.
A clone keeps its source's edit data byte for byte, so the stream the Kit cooked for the source is
the stream of the clone. `cook` finds that entry by hash in the donor modules' caches and files
its stored bytes under the clone's own item and segment GUIDs. It builds no geometry. A segment
whose edit data no cache has cooked is a refusal: open the module in the Kit and save.

The layout, the measurements behind each rule and the open points: docs/reference/rdc-format.md.
WHERE THIS COMES FROM. The cache layout and the mesh entry rule were read from kvilcins/
bannerlord-bridge (MIT License, Copyright (c) 2026 GuglagEnabler, katdou) and the Bannerlord
Editor-Free SDK modules it carries (MIT License, Copyright (c) 2026 theartur2000), at a0be1bf2,
2026-12-01 (#1674, docs/reviews/adopt-bannerlord-bridge-2026-12-01.md). A behavioural port of the
reader and the packer; no code is copied, and every rule here was then measured on the live Armory.

Usage:
  python tools/tpac_rdc.py list <file.rdc>
  python tools/tpac_rdc.py check [--module <module folder>] [--under <Assets subfolder>] [--masters-module <module> ...]
  python tools/tpac_rdc.py cook <package.tpac> [--donor-module <module folder> ...]
                                [--rdc-dir <folder>] [--apply]

`check` exits 1 when a cache file does not parse, when a mesh edit segment of a package that has a
cache file lacks its stream entry (NO-STREAM), when the entry was cooked from other edit data
(STALE) or carries another data version (VERSION), and when it compared no edit segment and no clip
at all. For an animation clip of such a package it fails on a clip with no row (NO-CLIP-CACHE), a
row cooked from another clip record (STALE-RECORD) or from other animation data (STALE-ANIM), and
another data version. A package with no cache file is `check_rdc_entries.py`'s finding; here it is
only counted. A tpac that does not parse is named (UNPARSED) and not checked. `check` reads tables
of contents only, never segment data.
`cook` exits 1 on a refusal and 2 when `--apply` meets a running game or Kit, or cannot read the
process list.
"""
from __future__ import annotations

import argparse
import os
import struct
import subprocess
import sys
import uuid
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import tpac_clone_metamesh as tcm  # noqa: E402

MAGIC = b"RDC0"
HEADER_SIZE = 20
ENTRY_SIZE = 145
MARK = b"\xfa\xfa\xfa\xfa"
VERTEX_STREAM_TYPE = bytes.fromhex("97f81dbb4f587047abf2663fe449f247")
EDIT_DATA_TYPE = bytes.fromhex("5f98413dd224c14f82e46a6e0da3f4e2")
VERTEX_STREAM_VERSION = 1
# Clips. Measured on the Armory's 1,481 loose clips, 2026-12-01 (rdc-format.md "The clip rule").
OPTIMIZED_ANIMATION_TYPE = bytes.fromhex("6f131e6cb7d0ff41bb7a275f3630db25")
ANIMATION_DEFINITION_TYPE = bytes.fromhex("6d817dd0ed3c1c42a6afb793e75dc2be")
SKELETAL_ANIMATION_ITEM = bytes.fromhex("07b0faba3f7e3f45bac6e7640043112b")
ANIMATION_CLIP_ITEM = bytes.fromhex("c809655063e5a44cb166a53b92e913a7")
CLIP_CACHE_VERSION = 2
CLIP_MASTER_OFFSET = 40         # the master animation's item GUID, counted from the clip's metadata length field
# Names for `list`. The six beside the two mesh types are the add-on's labels for the type GUIDs
# seen in the live Armory caches; TAOM has measured only their counts (rdc-format.md).
TYPE_NAMES = {
    VERTEX_STREAM_TYPE: "Mesh vertex stream",
    EDIT_DATA_TYPE: "Mesh edit data",
    bytes.fromhex("2c4eee70e4792d4b8d54d53ecd2a559c"): "Texture pixel data",
    bytes.fromhex("6f131e6cb7d0ff41bb7a275f3630db25"): "Optimized animation",
    bytes.fromhex("3e6141af4dbdec468284debb56c042dc"): "Cloth map",
    bytes.fromhex("100f7eb949df66468f1dada6630d4b4e"): "Cloth cook",
    bytes.fromhex("bbcb8382793aea40aead7f5a2ceb747f"): "Physics sphere static cook",
    bytes.fromhex("2fd127df74d0b845a4ed8068c0f4988d"): "Physics sphere dynamic cook",
}
DEFAULT_MODULE = r"E:\Steam\steamapps\common\Mount & Blade II Bannerlord\Modules\LOTRLOME_Armory"
RUNNING_NAMES = ("bannerlord.exe", "bannerlord.native.exe", "taleworlds.mountandblade.launcher.exe")


class RdcError(Exception):
    """The bytes are not a cache file in the layout the Kit writes, or a request does not fit one."""


@dataclass(frozen=True)
class Row:
    """One 145-byte table row, without its data."""
    owner: bytes
    data_id: bytes
    type_guid: bytes
    offset: int
    raw_size: int
    stored_size: int
    version: int
    hashes: bytes
    packed: bool

    @property
    def key(self) -> bytes:
        return self.owner + self.data_id + self.type_guid

    @property
    def h1(self) -> bytes:
        return self.hashes[:8]


@dataclass(frozen=True)
class Entry:
    owner: bytes
    data_id: bytes
    type_guid: bytes
    raw_size: int
    stored: bytes
    version: int
    hashes: bytes
    packed: bool

    @property
    def key(self) -> bytes:
        return self.owner + self.data_id + self.type_guid

    @property
    def h1(self) -> bytes:
        return self.hashes[:8]


@dataclass(frozen=True)
class Problem:
    kind: str
    item: str
    segment: bytes
    detail: str


def read_table(head: bytes, file_size: int) -> list[Row]:
    """The rows of a cache file from its first `HEADER_SIZE + table` bytes and its size on disk.
    Refuses every deviation from the Kit's layout, so a file that passes re-packs byte for byte:
    rows in key order, the data packed in row order from the end of the table to the end of the file."""
    if len(head) < HEADER_SIZE or head[:4] != MAGIC:
        raise RdcError(f"not an rdc file (starts {head[:4]!r})")
    zero, count, table = struct.unpack_from("<IIQ", head, 4)
    if zero != 0:
        raise RdcError(f"header field at 4 is {zero}, every Kit file has 0")
    if table != ENTRY_SIZE * count:
        raise RdcError(f"table size {table} for {count} entries of {ENTRY_SIZE} bytes")
    if len(head) < HEADER_SIZE + table:
        raise RdcError("the file ends inside its table")
    rows = []
    at = HEADER_SIZE + table
    last = None
    for k in range(count):
        o = HEADER_SIZE + ENTRY_SIZE * k
        offset, raw, stored, version = struct.unpack_from("<QQQI", head, o + 48)
        flag = head[o + 144]
        row = Row(head[o:o + 16], head[o + 16:o + 32], head[o + 32:o + 48], offset, raw, stored, version,
                  head[o + 76:o + 140], flag == 1)
        if head[o + 140:o + 144] != MARK:
            raise RdcError(f"entry {k}: marker is {head[o + 140:o + 144].hex()}")
        if flag not in (0, 1):
            raise RdcError(f"entry {k}: storage flag {flag}")
        if stored > raw or (stored < raw) != row.packed:
            raise RdcError(f"entry {k}: raw {raw}, stored {stored}, storage flag {flag}")
        if last is not None and row.key <= last:
            raise RdcError(f"entry {k}: keys are not in ascending order")
        if offset != at:
            raise RdcError(f"entry {k}: data at {offset}, expected {at}")
        last = row.key
        at += stored
        rows.append(row)
    if at != file_size:
        raise RdcError(f"the data ends at {at}, the file at {file_size}")
    return rows


def read_table_file(path: Path) -> list[Row]:
    size = path.stat().st_size
    with open(path, "rb") as fh:
        head = fh.read(HEADER_SIZE)
        if len(head) == HEADER_SIZE and head[:4] == MAGIC:
            # Never trust the table-size field for the read: a corrupt one asks for exabytes.
            head += fh.read(min(struct.unpack_from("<Q", head, 12)[0], max(size - HEADER_SIZE, 0)))
    return read_table(head, size)


def read(data: bytes) -> list[Entry]:
    return [Entry(r.owner, r.data_id, r.type_guid, r.raw_size, bytes(data[r.offset:r.offset + r.stored_size]),
                  r.version, r.hashes, r.packed) for r in read_table(data, len(data))]


def pack(entries: list[Entry]) -> bytes:
    """A cache file: the entries in key order, offsets computed, the stored bytes as given."""
    rows = sorted(entries, key=lambda e: e.key)
    for a, b in zip(rows, rows[1:]):
        if a.key == b.key:
            raise RdcError(f"two entries share the key {a.key.hex()}")
    at = HEADER_SIZE + ENTRY_SIZE * len(rows)
    table = b""
    for e in rows:
        if len(e.hashes) != 64 or len(e.key) != 48:
            raise RdcError("an entry field has the wrong length")
        if len(e.stored) > e.raw_size or (len(e.stored) < e.raw_size) != e.packed:
            raise RdcError(f"entry {e.key.hex()}: raw {e.raw_size}, stored {len(e.stored)}, packed {e.packed}")
        table += (e.key + struct.pack("<QQQI", at, e.raw_size, len(e.stored), e.version) + e.hashes + MARK
                  + (b"\x01" if e.packed else b"\x00"))
        at += len(e.stored)
    return MAGIC + struct.pack("<IIQ", 0, len(rows), ENTRY_SIZE * len(rows)) + table + b"".join(e.stored for e in rows)


def payload(entry: Entry) -> bytes:
    if not entry.packed:
        return entry.stored
    import lz4.block
    return lz4.block.decompress(entry.stored, uncompressed_size=entry.raw_size)


def rdc_name(package_guid: bytes) -> str:
    return str(uuid.UUID(bytes_le=bytes(package_guid))).upper() + ".rdc"


def segment_type(item: tcm.Item, seg: tcm.Segment) -> bytes:
    return bytes(item.toc[seg.entry_pos + 40:seg.entry_pos + 56])


def segment_hash_bytes(item: tcm.Item, seg: tcm.Segment) -> bytes:
    return bytes(item.toc[seg.entry_pos + 56:seg.entry_pos + 64])


def edit_segments(pkg: tcm.Package) -> list[tuple[tcm.Item, tcm.Segment]]:
    return [(it, seg) for it in pkg.items if it.is_metamesh for seg in it.segments
            if segment_type(it, seg) == EDIT_DATA_TYPE]


def check_package(pkg: tcm.Package, entries) -> list[Problem]:
    """What the cache lacks for this package's meshes. `entries` are Entry or Row objects."""
    by_key = {e.key: e for e in entries}
    problems = []
    for item, seg in edit_segments(pkg):
        e = by_key.get(item.item_guid + seg.guid + VERTEX_STREAM_TYPE)
        if e is None:
            problems.append(Problem("NO-STREAM", item.name, seg.guid, "no vertex-stream entry for this edit segment"))
        elif e.version != VERTEX_STREAM_VERSION:
            problems.append(Problem("VERSION", item.name, seg.guid,
                                    f"entry has data version {e.version}, the client reads {VERTEX_STREAM_VERSION}"))
        elif e.h1 != segment_hash_bytes(item, seg):
            problems.append(Problem("STALE", item.name, seg.guid,
                                    f"entry was cooked from edit data {e.h1.hex()}, the package holds "
                                    f"{segment_hash_bytes(item, seg).hex()}"))
    return problems


def read_toc(path: Path) -> tcm.Package:
    """A package's items from its header and table of contents alone: every GUID, checksum and segment
    hash a check needs is there, and Native's packages are gigabytes of data."""
    size = path.stat().st_size
    with open(path, "rb") as fh:
        head = fh.read(tcm.HEADER_SIZE)
        if len(head) < tcm.HEADER_SIZE or head[:4] != tcm.MAGIC:
            raise tcm.CloneError("not a tpac")
        toc = struct.unpack_from("<Q", head, 28)[0]
        if toc > size - tcm.HEADER_SIZE:
            raise tcm.CloneError(f"table of contents of {toc} bytes in a file of {size}")
        head += fh.read(toc)
    return tcm.parse(head)


def animation_hashes(pkg: tcm.Package) -> dict[bytes, bytes]:
    """{skeletal animation item GUID: the stored hash of its key data segment}."""
    out = {}
    for it in pkg.items:
        if it.type_guid != SKELETAL_ANIMATION_ITEM:
            continue
        for seg in it.segments:
            if segment_type(it, seg) == ANIMATION_DEFINITION_TYPE:
                out[it.item_guid] = segment_hash_bytes(it, seg)
    return out


def clip_master(item: tcm.Item) -> bytes | None:
    """The item GUID of the animation a clip plays, or None when the record is too short to hold one."""
    start, end = tcm._metadata_span(item)
    if start + CLIP_MASTER_OFFSET + 16 > end:
        return None
    return bytes(item.toc[start + CLIP_MASTER_OFFSET:start + CLIP_MASTER_OFFSET + 16])


def check_clips(pkg: tcm.Package, entries, masters: dict[bytes, bytes]) -> tuple[list[Problem], int, int]:
    """(problems, clips checked, clips whose master is not in `masters`) for a package's animation clips.
    A clip's row has owner = data id = the clip. Its second hash is the clip record's checksum, and
    its first hash is the hash of the master animation's key data."""
    by_key = {e.key: e for e in entries}
    problems, checked, unknown = [], 0, 0
    for item in pkg.items:
        if item.type_guid != ANIMATION_CLIP_ITEM:
            continue
        checked += 1
        e = by_key.get(item.item_guid + item.item_guid + OPTIMIZED_ANIMATION_TYPE)
        if e is None:
            problems.append(Problem("NO-CLIP-CACHE", item.name, item.item_guid, "no cache row for this clip"))
            continue
        if e.version != CLIP_CACHE_VERSION:
            problems.append(Problem("VERSION", item.name, item.item_guid,
                                    f"row has data version {e.version}, the client reads {CLIP_CACHE_VERSION}"))
            continue
        if e.hashes[8:16] != item.checksum:
            problems.append(Problem("STALE-RECORD", item.name, item.item_guid,
                                    f"row was cooked from clip record {e.hashes[8:16].hex()}, the package holds {item.checksum.hex()}"))
            continue
        want = masters.get(clip_master(item) or b"")
        if want is None:
            unknown += 1
        elif e.h1 != want:
            problems.append(Problem("STALE-ANIM", item.name, item.item_guid,
                                    f"row was cooked from animation data {e.h1.hex()}, the master holds {want.hex()}"))
    return problems, checked, unknown


def module_of(package_path: Path) -> Path | None:
    """The module folder of a package under `<module>/Assets/`, else None."""
    for parent in package_path.resolve().parents:
        if parent.name.lower() == "assets":
            return parent.parent
    return None


def donor_index(rdc_dirs: list[Path]) -> tuple[dict[bytes, tuple[Path, Row]], list[str]]:
    """Edit-data hash -> the first current-version vertex-stream row cooked from it, and the files skipped."""
    index: dict[bytes, tuple[Path, Row]] = {}
    skipped = []
    for folder in rdc_dirs:
        for path in sorted(folder.glob("*.rdc")):
            try:
                rows = read_table_file(path)
            except (RdcError, OSError, struct.error) as exc:
                skipped.append(f"{path.name}: {exc}")
                continue
            for row in rows:
                if row.type_guid == VERTEX_STREAM_TYPE and row.version == VERTEX_STREAM_VERSION:
                    index.setdefault(row.h1, (path, row))
    return index, skipped


def cook_entries(pkg: tcm.Package, index: dict[bytes, tuple[Path, Row]]) -> tuple[list[Entry], list[str]]:
    """The cache entries for a mesh package, from donor rows with the same edit-data hash, and the refusals."""
    import lz4.block
    import xxhash
    refusals = [f"{it.name!r} is not a metamesh (type {it.type_guid.hex()}); cook writes mesh packages only"
                for it in pkg.items if not it.is_metamesh]
    entries = []
    for item, seg in edit_segments(pkg):
        where = f"{item.name!r} segment {seg.guid.hex()[:8]}"
        want = segment_hash_bytes(item, seg)
        try:
            edit = tcm.segment_payload(item, seg)
        except lz4.block.LZ4BlockError as exc:
            refusals.append(f"{where}: the packed edit data does not unpack ({exc})")
            continue
        if struct.pack("<Q", xxhash.xxh64(edit, seed=0).intdigest()) != want:
            refusals.append(f"{where}: the stored hash is not the hash of its data")
            continue
        hit = index.get(want)
        if hit is None:
            refusals.append(f"{where}: no cooked stream for edit data {want.hex()} in the donor caches")
            continue
        path, row = hit
        with open(path, "rb") as fh:
            fh.seek(row.offset)
            stored = fh.read(row.stored_size)
        entry = Entry(item.item_guid, seg.guid, VERTEX_STREAM_TYPE, row.raw_size, stored,
                      VERTEX_STREAM_VERSION, want.ljust(64, b"\0"), row.packed)
        try:
            unpacked = len(payload(entry))
        except lz4.block.LZ4BlockError:
            unpacked = -1
        if unpacked != row.raw_size:
            refusals.append(f"{where}: the donor row in {path.name} does not unpack to its raw size")
            continue
        entries.append(entry)
    if not entries and not refusals:
        refusals.append("the package holds no mesh edit data, so there is nothing to cook")
    return entries, refusals


def game_or_kit_running() -> list[str]:
    """The game or Kit processes that run. A process list that cannot be read counts as running: no write."""
    try:
        done = subprocess.run(["tasklist", "/FO", "CSV", "/NH"], capture_output=True, text=True)
    except OSError:
        return ["an unreadable process list"]
    out = (done.stdout or "").lower()
    if done.returncode != 0 or not out.strip():
        return ["an unreadable process list"]
    return [n for n in RUNNING_NAMES if n in out]


def _cmd_list(args) -> int:
    try:
        rows = read_table_file(Path(args.file))
    except (RdcError, OSError) as exc:
        print(f"refusing: {exc}")
        return 1
    for r in rows:
        print("  %-28s owner %s id %s  raw %9d stored %9d  v%d %s  h1 %s"
              % (TYPE_NAMES.get(r.type_guid, r.type_guid.hex()), r.owner.hex()[:8], r.data_id.hex()[:8], r.raw_size,
                 r.stored_size, r.version, "lz4" if r.packed else "raw", r.h1.hex()))
    print(f"entries={len(rows)}  ({args.file})")
    return 0


def _cmd_check(args) -> int:
    module = Path(args.module)
    rdc_dir = module / "RuntimeDataCache"
    root = module / "Assets" / args.under if args.under else module / "Assets"
    if not rdc_dir.is_dir() or not root.is_dir():
        print(f"no RuntimeDataCache or no {root}: nothing checked")
        return 1
    tables: dict[str, list[Row]] = {}
    unreadable = 0
    for path in sorted(rdc_dir.glob("*.rdc")):
        try:
            tables[path.stem.lower()] = read_table_file(path)
        except (RdcError, OSError, struct.error) as exc:
            unreadable += 1
            print(f"  UNREADABLE  {path.name}: {exc}")
    # Masters: every animation of the module (a clip under --under may play one from another folder)
    # and of the modules named with --masters-module.
    masters: dict[bytes, bytes] = {}
    packages: dict[Path, tcm.Package] = {}
    unparsed = 0
    folders = [module / "Assets"] + [Path(m) / sub for m in args.masters_module for sub in ("Assets", "AssetPackages", "EmAssetPackages")]
    for folder in folders:
        for path in sorted(folder.rglob("*.tpac")) if folder.is_dir() else []:
            try:
                pkg = read_toc(path)
            except (tcm.CloneError, struct.error, OSError, ValueError, MemoryError, OverflowError) as exc:
                if folder == module / "Assets" and (root == folder or root in path.parents):
                    unparsed += 1
                    print(f"  UNPARSED  {path.relative_to(module / 'Assets')}: {exc} (not checked)")
                continue
            masters.update(animation_hashes(pkg))
            if folder == module / "Assets" and (root == folder or root in path.parents):
                packages[path] = pkg
    mesh_packages = segments = no_file = clips = unknown_masters = clips_without_file = 0
    problems = []
    for path, pkg in packages.items():
        edits = edit_segments(pkg)
        has_clips = any(it.type_guid == ANIMATION_CLIP_ITEM for it in pkg.items)
        if not edits and not has_clips:
            continue
        rows = tables.get(str(uuid.UUID(bytes_le=pkg.package_guid)).lower())
        mesh_packages += bool(edits)
        if rows is None:
            no_file += bool(edits)
            clips_without_file += sum(1 for it in pkg.items if it.type_guid == ANIMATION_CLIP_ITEM)
            continue
        segments += len(edits)
        found = check_package(pkg, rows)
        clip_problems, checked, unknown = check_clips(pkg, rows, masters)
        clips += checked
        unknown_masters += unknown
        for p in found + clip_problems:
            problems.append(p)
            print(f"  {p.kind:13s} {path.relative_to(module / 'Assets')}  {p.item}  {p.segment.hex()[:8]}: {p.detail}")
    print(f"cache-files={len(tables)} unreadable={unreadable} mesh-packages={mesh_packages} without-cache-file={no_file} "
          f"edit-segments={segments} clips={clips} clips-without-cache-file={clips_without_file} "
          f"masters-not-found={unknown_masters} problems={len(problems)} unparsed-tpac={unparsed}  ({root})")
    if no_file or clips_without_file:
        print("  packages without a cache file: python tools/check_rdc_entries.py lists them")
    if unknown_masters:
        print("  a clip whose master animation is in another module is checked against its record only; "
              "name that module with --masters-module to check its animation hash too")
    if segments == 0 and clips == 0:
        print(f"no mesh or clip package with a cache file under {root}: nothing checked")
        return 1
    return 1 if problems or unreadable else 0


def _cmd_cook(args, running) -> int:
    package_path = Path(args.package)
    try:
        pkg = tcm.parse(package_path.read_bytes())
    except (tcm.CloneError, struct.error, OSError) as exc:
        print(f"refusing: {package_path}: {exc}")
        return 1
    module = module_of(package_path)
    if args.rdc_dir:
        out_dir = Path(args.rdc_dir)
    elif module is not None:
        out_dir = module / "RuntimeDataCache"
    else:
        print(f"refusing: {package_path} is not under a module's Assets folder; name the cache folder with --rdc-dir")
        return 1
    donors = [Path(m) / "RuntimeDataCache" for m in args.donor_module] or ([module / "RuntimeDataCache"] if module else [])
    absent = [str(d) for d in donors if not d.is_dir()]
    if absent or not donors or not out_dir.is_dir():
        print(f"refusing: no such cache folder: {', '.join(absent) or (str(out_dir) if donors else 'no donor module named')}")
        return 1
    index, skipped = donor_index(donors)
    for line in skipped:
        print(f"  donor file skipped: {line}")
    entries, refusals = cook_entries(pkg, index)
    if refusals:
        for line in refusals:
            print(f"refusing: {line}")
        print("  nothing written; a Kit save of the module cooks what no cache holds")
        return 1
    data = pack(entries)
    if check_package(pkg, read(data)):
        print("refusing: the built cache file does not pass check_package")
        return 1
    out = out_dir / rdc_name(pkg.package_guid)
    print(f"  {package_path.name}: {len(entries)} vertex stream(s) for {len({e.owner for e in entries})} metamesh(es), "
          f"{len(data)} bytes -> {out}")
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
    left = check_package(pkg, read(out.read_bytes()))
    if left:
        print(f"written, but the file on disk fails the check: {[p.kind for p in left]}")
        return 1
    print("  written and read back")
    return 0


def main(argv: list[str] | None = None, running=game_or_kit_running) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    p = sub.add_parser("list", help="print the entries of one .rdc file")
    p.add_argument("file")
    p = sub.add_parser("check", help="gate: every cache file parses and matches its mesh package")
    p.add_argument("--module", default=DEFAULT_MODULE)
    p.add_argument("--under", default="", help="subfolder of Assets to restrict to, e.g. creature/troll")
    p.add_argument("--masters-module", action="append", default=[],
                   help="another module whose animations clips of this one play (e.g. Native); repeatable")
    p = sub.add_parser("cook", help="write the cache file of a tool-written mesh package from donor entries")
    p.add_argument("package")
    p.add_argument("--donor-module", action="append", default=[],
                   help="module whose RuntimeDataCache holds the cooked streams (default: the package's module); repeatable")
    p.add_argument("--rdc-dir", default=None, help="folder to write into (default: the package's module RuntimeDataCache)")
    p.add_argument("--apply", action="store_true", help="write the file (default: dry run)")
    args = ap.parse_args(argv)
    if args.cmd == "list":
        return _cmd_list(args)
    if args.cmd == "check":
        return _cmd_check(args)
    return _cmd_cook(args, running)


if __name__ == "__main__":
    sys.exit(main())
