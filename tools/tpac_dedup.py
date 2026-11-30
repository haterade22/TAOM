#!/usr/bin/env python3
"""Lossless size reduction for a Bannerlord tpac, and a payload compare of two packages.

  dedup SOURCE --out OUT [--apply]
      Write a copy in which segment data stored more than once is stored once, and every segment
      that used a copy points at the same offset. Nothing is re-encoded: each segment keeps its
      stored bytes, sizes, hash, data version and format byte, and every item keeps its TOC bytes
      except the segment offsets. The copy is checked against the source on exactly that before it
      is kept (`check_same`); a failed check leaves no output. Dry run by default; `--apply` writes
      to OUT through OUT.part, never over an existing file and never over SOURCE.

  compare A B
      Match the items of two packages by (type, name) and compare their metadata and every
      segment's UNPACKED payload. Prints one line per difference; exit 0 when there is none, 1 when
      there is. Use it after a rewrite or a Modding Kit re-save: two LZ4 encoders give different
      packed bytes for the same payload, so a byte compare of the files says nothing.

WHERE THIS COMES FROM. Urien586/bannerlord-tpac-importer `src/Compress.cs` (MIT, read at 41ac1ffd,
2026-11-27; #1642). The dedup and its check are a behavioural port; MIT License, Copyright (c) 2026 Urien586. Its author reports 4 to 12 percent smaller packages (a 2.1 GB mod 11.4 percent)
and helmets and gloves from a deduplicated package rendering the same as the original in game on
v1.5.7. TAOM has not run a deduplicated package in game yet; whether a deduplicated copy still
needs a Modding Kit save for its `RuntimeDataCache` entry is not known (the open question in
docs/reference/tpac-static-prop-authoring.md, "Package layout facts").

Shared offsets break the "data in TOC order, no gap" layout every Kit and vanilla package has, so
tpac_clone_metamesh.serialize does not round-trip a deduplicated file byte for byte; parse it and
use `compare` instead. The source's experimental mesh edit data strip is not taken.

The whole package is read into memory, as in the other TAOM tpac tools.
"""
from __future__ import annotations

import argparse
import struct
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import tpac_clone_metamesh as tcm  # noqa: E402


class DedupError(Exception):
    pass


def _toc_without_offsets(item: tcm.Item) -> bytes:
    toc = bytearray(item.toc)
    for seg in item.segments:
        struct.pack_into("<Q", toc, seg.entry_pos, 0)
    return bytes(toc)


def _write(pkg: tcm.Package) -> tuple[bytes, int]:
    """Header, TOC, then each distinct (unpacked size, stored bytes) once, in first-use order."""
    tocs = [bytearray(it.toc) for it in pkg.items]
    toc_size = sum(len(t) for t in tocs)
    cur = tcm.HEADER_SIZE + toc_size
    placed: dict[tuple[int, bytes], int] = {}
    blobs: list[bytes] = []
    merged = 0
    for it, toc in zip(pkg.items, tocs):
        if len(it.blobs) != len(it.segments):
            raise DedupError(f"{it.name!r}: {len(it.blobs)} blobs for {len(it.segments)} segments")
        for seg, blob in zip(it.segments, it.blobs):
            if len(blob) != seg.storage:
                raise DedupError(f"{it.name!r}: segment blob is {len(blob)} bytes, entry says {seg.storage}")
            key = (seg.actual, blob)
            at = placed.get(key)
            if at is None:
                at = placed[key] = cur
                blobs.append(blob)
                cur += len(blob)
            else:
                merged += 1
            struct.pack_into("<Q", toc, seg.entry_pos, at)
    header = (tcm.MAGIC + struct.pack("<I", pkg.version) + pkg.package_guid
              + struct.pack("<I", len(pkg.items)) + struct.pack("<Q", toc_size))
    return header + b"".join(bytes(t) for t in tocs) + b"".join(blobs), merged


def check_same(src: tcm.Package, out: tcm.Package) -> None:
    """Raise DedupError unless OUT holds the same items as SRC: package GUID, version, every TOC
    byte except the segment offsets, and every segment's stored bytes."""
    if (src.package_guid, src.version, len(src.items)) != (out.package_guid, out.version, len(out.items)):
        raise DedupError("check failed: package header or item count differs")
    for a, b in zip(src.items, out.items):
        if _toc_without_offsets(a) != _toc_without_offsets(b):
            raise DedupError(f"check failed: item {a.name!r} TOC differs")
        if a.blobs != b.blobs:
            raise DedupError(f"check failed: item {a.name!r} segment data differs")


def dedup(data: bytes) -> tuple[bytes, int, int]:
    """(new package bytes, segments that now share data, bytes saved). Checked before it returns."""
    try:
        src = tcm.parse(data)
        out, merged = _write(src)
        check_same(src, tcm.parse(out))
    except (tcm.CloneError, struct.error) as exc:
        raise DedupError(f"package does not parse: {exc}")
    return out, merged, len(data) - len(out)


def _metadata(item: tcm.Item) -> bytes:
    start, end = tcm._metadata_span(item)
    return bytes(item.toc[start:end])


def compare(data_a: bytes, data_b: bytes) -> list[str]:
    """One line per difference between two packages, matched by (type GUID, name); empty when equal."""
    def index(pkg: tcm.Package, label: str) -> dict[tuple[bytes, str], tcm.Item]:
        out: dict[tuple[bytes, str], tcm.Item] = {}
        for it in pkg.items:
            key = (it.type_guid, it.name)
            if key in out:
                raise DedupError(f"{label}: two items of one type are named {it.name!r}")
            out[key] = it
        return out

    try:
        a, b = index(tcm.parse(data_a), "A"), index(tcm.parse(data_b), "B")
    except (tcm.CloneError, struct.error) as exc:
        raise DedupError(f"package does not parse: {exc}")
    diffs = [f"{name}: only in A" for (t, name) in a if (t, name) not in b]
    diffs += [f"{name}: only in B" for (t, name) in b if (t, name) not in a]
    for key, x in a.items():
        y = b.get(key)
        if y is None:
            continue
        name = key[1]
        if _metadata(x) != _metadata(y):
            diffs.append(f"{name}: metadata differs")
        if len(x.segments) != len(y.segments):
            diffs.append(f"{name}: {len(x.segments)} segments in A, {len(y.segments)} in B")
            continue
        for k, (sx, sy) in enumerate(zip(x.segments, y.segments)):
            if sx.tag != sy.tag:
                diffs.append(f"{name}: segment {k} type differs")
            elif tcm.segment_payload(x, sx) != tcm.segment_payload(y, sy):
                diffs.append(f"{name}: segment {k} payload differs")
    return diffs


def _mb(n: int) -> str:
    return f"{n / 1048576:.1f} MB"


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    sub = ap.add_subparsers(dest="cmd", required=True)
    d = sub.add_parser("dedup", help="write a copy that stores identical segment data once")
    d.add_argument("source", help="the tpac to read (never written)")
    d.add_argument("--out", required=True, help="the copy to write (never overwritten)")
    d.add_argument("--apply", action="store_true", help="write the copy (default: dry run)")
    c = sub.add_parser("compare", help="compare two packages item by item on unpacked payloads")
    c.add_argument("a")
    c.add_argument("b")
    args = ap.parse_args(argv)

    try:
        if args.cmd == "compare":
            diffs = compare(Path(args.a).read_bytes(), Path(args.b).read_bytes())
            for line in diffs:
                print(line)
            print("COMPARE: identical payloads" if not diffs else f"COMPARE: {len(diffs)} difference(s)")
            return 0 if not diffs else 1

        src, out = Path(args.source), Path(args.out)
        if src.resolve() == out.resolve():
            print("error: --out is the source file", file=sys.stderr)
            return 2
        if args.apply and out.exists():
            print(f"error: {out} exists; this tool never overwrites", file=sys.stderr)
            return 2
        data = src.read_bytes()
        new, merged, saved = dedup(data)
        pct = 100.0 * saved / len(data) if data else 0.0
        print(f"{src.name}: {_mb(len(data))} -> {_mb(len(new))} ({pct:.1f}% smaller, "
              f"{merged} segment(s) share data)")
        if not args.apply:
            print("dry run: nothing written (add --apply)")
            return 0
        out.parent.mkdir(parents=True, exist_ok=True)
        part = out.with_name(out.name + ".part")
        part.write_bytes(new)
        if compare(data, part.read_bytes()):
            part.unlink()
            raise DedupError("the written copy does not compare equal to the source")
        part.replace(out)
        print(f"wrote {out}")
        return 0
    except DedupError as exc:
        print(f"error: {exc}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
