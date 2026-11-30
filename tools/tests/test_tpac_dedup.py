#!/usr/bin/env python3
"""Contract tests for tools/tpac_dedup.py.

Run:  python -m unittest tools.tests.test_tpac_dedup

The synthetic packages reuse the byte-level item builder of test_tpac_slim_package and are laid
out by tpac_clone_metamesh.serialize, the packed writer every TAOM tpac tool shares.
"""
import io
import os
import struct
import sys
import tempfile
import unittest
import uuid
from contextlib import redirect_stdout
from pathlib import Path

import lz4.block

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import tpac_clone_metamesh as tcm  # noqa: E402
import tpac_dedup as td  # noqa: E402
from tools.tests.test_tpac_slim_package import build_item  # noqa: E402

TEX = bytes.fromhex("11" * 16)
MESH = tcm.METAMESH_TYPE_GUID
PACKED = b"P" * 300


def _guid(n: int) -> bytes:
    return uuid.UUID(int=n).bytes_le


def make_package(shared: bool = True) -> bytes:
    """Three textures; tex_a and tex_b hold the same pixels, and the two meshes share one packed segment."""
    lz = lz4.block.compress(PACKED, store_size=False)
    other = b"Q" * 300
    items = [
        build_item(TEX, "tex_a", _guid(1), b"meta-a", [b"PIXELS" * 20]),
        build_item(TEX, "tex_b", _guid(2), b"meta-b", [b"PIXELS" * 20 if shared else b"OTHERS" * 20]),
        build_item(TEX, "tex_c", _guid(3), b"meta-c", [b"UNIQUE" * 20]),
        build_item(MESH, "mesh_a", _guid(4), b"mesh-a", [(lz, PACKED), b"edit-a"]),
        build_item(MESH, "mesh_b", _guid(5), b"mesh-b", [(lz if shared else lz4.block.compress(other, store_size=False),
                                                           PACKED if shared else other), b"edit-b"]),
    ]
    return tcm.serialize(_guid(99), items)


class DedupTests(unittest.TestCase):
    def test_identical_segments_are_stored_once(self):
        src = make_package()
        out, merged, saved = td.dedup(src)
        self.assertEqual(merged, 2)
        self.assertEqual(saved, len(src) - len(out))
        self.assertEqual(saved, len(b"PIXELS" * 20) + len(lz4.block.compress(PACKED, store_size=False)))
        pkg = tcm.parse(out)
        offsets = {it.name: [s.offset for s in it.segments] for it in pkg.items}
        self.assertEqual(offsets["tex_a"], offsets["tex_b"])
        self.assertEqual(offsets["mesh_a"][0], offsets["mesh_b"][0])
        self.assertNotEqual(offsets["mesh_a"][1], offsets["mesh_b"][1])

    def test_copy_keeps_every_field_but_offsets(self):
        src = make_package()
        out, _, _ = td.dedup(src)
        td.check_same(tcm.parse(src), tcm.parse(out))     # raises on any difference
        a, b = tcm.parse(src), tcm.parse(out)
        self.assertEqual(a.package_guid, b.package_guid)
        for x, y in zip(a.items, b.items):
            self.assertEqual(x.blobs, y.blobs)
            self.assertEqual([tcm.segment_payload(x, s) for s in x.segments],
                             [tcm.segment_payload(y, s) for s in y.segments])

    def test_package_without_duplicates_is_unchanged(self):
        src = make_package(shared=False)
        out, merged, saved = td.dedup(src)
        self.assertEqual((merged, saved), (0, 0))
        self.assertEqual(out, src)

    def test_deduplicated_package_deduplicates_to_itself(self):
        once, _, _ = td.dedup(make_package())
        twice, merged, _ = td.dedup(once)
        self.assertEqual(merged, 2)          # the shared entries still count as merged
        self.assertEqual(twice, once)

    def test_check_same_refuses_a_changed_payload(self):
        src = tcm.parse(make_package())
        changed = tcm.parse(make_package(shared=False))
        with self.assertRaises(td.DedupError):
            td.check_same(src, changed)

    def test_check_same_refuses_a_changed_toc_field(self):
        src = make_package()
        pkg = tcm.parse(src)
        bad = bytearray(pkg.items[2].toc)
        struct.pack_into("<I", bad, 32, 8)          # the item version field; offsets are untouched
        pkg.items[2] = tcm._reparse(bad, pkg.items[2].blobs)
        with self.assertRaises(td.DedupError):
            td.check_same(tcm.parse(src), pkg)


class CompareTests(unittest.TestCase):
    def test_dedup_copy_compares_identical(self):
        src = make_package()
        out, _, _ = td.dedup(src)
        self.assertEqual(td.compare(src, out), [])

    def test_compare_names_the_differing_item(self):
        diffs = td.compare(make_package(), make_package(shared=False))
        self.assertTrue(any("tex_b" in d for d in diffs), diffs)
        self.assertTrue(any("mesh_b" in d for d in diffs), diffs)
        self.assertFalse(any("tex_a" in d for d in diffs), diffs)

    def test_compare_reports_items_present_on_one_side(self):
        a = make_package()
        pkg = tcm.parse(a)
        fewer = tcm.serialize(pkg.package_guid, pkg.items[:-1])
        diffs = td.compare(a, fewer)
        self.assertTrue(any("mesh_b" in d and "only in A" in d for d in diffs), diffs)


class CliTests(unittest.TestCase):
    def run_main(self, *argv):
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = td.main(list(argv))
        return code, buf.getvalue()

    def test_dry_run_writes_nothing(self):
        with tempfile.TemporaryDirectory() as tmp:
            src = Path(tmp, "a.tpac"); src.write_bytes(make_package())
            out = Path(tmp, "out", "a.tpac")
            code, text = self.run_main("dedup", str(src), "--out", str(out))
            self.assertEqual(code, 0)
            self.assertFalse(out.exists())
            self.assertIn("dry run", text)

    def test_apply_writes_a_checked_copy(self):
        with tempfile.TemporaryDirectory() as tmp:
            src = Path(tmp, "a.tpac"); src.write_bytes(make_package())
            out = Path(tmp, "out", "a.tpac")
            code, _ = self.run_main("dedup", str(src), "--out", str(out), "--apply")
            self.assertEqual(code, 0)
            self.assertEqual(td.compare(src.read_bytes(), out.read_bytes()), [])
            self.assertLess(out.stat().st_size, src.stat().st_size)
            self.assertFalse(Path(str(out) + ".part").exists())

    def test_apply_never_overwrites(self):
        with tempfile.TemporaryDirectory() as tmp:
            src = Path(tmp, "a.tpac"); src.write_bytes(make_package())
            out = Path(tmp, "b.tpac"); out.write_bytes(b"keep")
            code, _ = self.run_main("dedup", str(src), "--out", str(out), "--apply")
            self.assertEqual(code, 2)
            self.assertEqual(out.read_bytes(), b"keep")

    def test_out_equal_to_source_is_refused(self):
        with tempfile.TemporaryDirectory() as tmp:
            src = Path(tmp, "a.tpac"); src.write_bytes(make_package())
            code, _ = self.run_main("dedup", str(src), "--out", str(src), "--apply")
            self.assertEqual(code, 2)

    def test_compare_exit_codes(self):
        with tempfile.TemporaryDirectory() as tmp:
            a = Path(tmp, "a.tpac"); a.write_bytes(make_package())
            b = Path(tmp, "b.tpac"); b.write_bytes(make_package(shared=False))
            self.assertEqual(self.run_main("compare", str(a), str(a))[0], 0)
            self.assertEqual(self.run_main("compare", str(a), str(b))[0], 1)


if __name__ == "__main__":
    unittest.main()
