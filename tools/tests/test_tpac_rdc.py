#!/usr/bin/env python3
"""Contract tests for tools/tpac_rdc.py.

Run:  python -m unittest tools.tests.test_tpac_rdc

Synthetic packages and cache files in a temp module; no game install needed. The cache files are
built byte by byte here (`rdc_bytes`), from the layout docs/reference/rdc-format.md records, so a
fault in the tool's own writer cannot hide behind its reader. The packages come from the item
builder of test_tpac_slim_package, with the segment type GUIDs patched to the real ones.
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
from unittest import mock

import lz4.block
import xxhash

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import tpac_clone_metamesh as tcm  # noqa: E402
import tpac_rdc as rdc  # noqa: E402
from tools.tests.test_tpac_slim_package import build_item  # noqa: E402

VSTREAM = bytes.fromhex("97f81dbb4f587047abf2663fe449f247")
EDIT = bytes.fromhex("5f98413dd224c14f82e46a6e0da3f4e2")
BINDING = bytes.fromhex("f6304064428a864cb9359b9daa9391c2")
PIXELS = bytes.fromhex("2c4eee70e4792d4b8d54d53ecd2a559c")
TEXTURE_ITEM = bytes.fromhex("11" * 16)
MARK = b"\xfa\xfa\xfa\xfa"


def _guid(n: int) -> bytes:
    return uuid.UUID(int=n).bytes_le


def _h(payload: bytes) -> bytes:
    return struct.pack("<Q", xxhash.xxh64(payload, seed=0).intdigest())


def mesh_item(name: str, item_guid: bytes, edits: list[bytes]):
    """A metamesh with one edit-data segment per payload, then the binding segment."""
    item = build_item(tcm.METAMESH_TYPE_GUID, name, item_guid, b"meta-" + name.encode(), list(edits) + [b"binding"])
    toc = bytearray(item.toc)
    for k, seg in enumerate(item.segments):
        toc[seg.entry_pos + 40:seg.entry_pos + 56] = EDIT if k < len(edits) else BINDING
    out, end = tcm._read_item(bytes(toc), 0, 2)
    assert end == len(toc)
    out.blobs = list(item.blobs)
    return out


def rdc_entry(owner, data_id, type_guid, payload, *, h1=None, version=1, pack=True, mark=MARK, flag=None):
    stored = lz4.block.compress(payload, store_size=False) if pack else payload
    if len(stored) >= len(payload):
        stored = payload
    packed = len(stored) < len(payload)
    return dict(owner=owner, id=data_id, type=type_guid, raw=len(payload), stored=stored, version=version,
                hashes=(h1 if h1 is not None else bytes(8)).ljust(64, b"\0"), mark=mark,
                flag=(1 if packed else 0) if flag is None else flag)


def rdc_bytes(entries, *, sort=True, header_u32=0, table_size=None, data_gap=0, tail=b""):
    """The cache file layout, written here by hand: 20-byte header, 145-byte rows, then the stored data."""
    rows = sorted(entries, key=lambda e: e["owner"] + e["id"] + e["type"]) if sort else list(entries)
    at = 20 + 145 * len(rows) + data_gap
    table = b""
    data = b"\0" * data_gap
    for e in rows:
        table += (e["owner"] + e["id"] + e["type"] + struct.pack("<QQQI", at, e["raw"], len(e["stored"]), e["version"])
                  + e["hashes"] + e["mark"] + bytes([e["flag"]]))
        data += e["stored"]
        at += len(e["stored"])
    assert len(table) == 145 * len(rows)
    size = 145 * len(rows) if table_size is None else table_size
    return b"RDC0" + struct.pack("<IIQ", header_u32, len(rows), size) + table + data + tail


class Module:
    """A temp module: Assets/<sub>/<name>.tpac packages and RuntimeDataCache/<GUID>.rdc files."""

    def __init__(self, root: Path, name: str = "Mod"):
        self.root = root / name
        (self.root / "Assets" / "set").mkdir(parents=True)
        (self.root / "RuntimeDataCache").mkdir()

    def package(self, filename: str, package_guid: bytes, items) -> Path:
        path = self.root / "Assets" / "set" / filename
        path.write_bytes(tcm.serialize(package_guid, items))
        return path

    def rdc_path(self, package_guid: bytes) -> Path:
        return self.root / "RuntimeDataCache" / (str(uuid.UUID(bytes_le=package_guid)).upper() + ".rdc")

    def cache(self, package_guid: bytes, data: bytes) -> Path:
        path = self.rdc_path(package_guid)
        path.write_bytes(data)
        return path


def stream_entries(item, payload_of=lambda edit: b"STREAM:" + edit * 3, **kw):
    """The Kit's entries for one metamesh: one vertex stream per edit segment, h1 = that segment's hash."""
    out = []
    for seg in item.segments:
        if bytes(item.toc[seg.entry_pos + 40:seg.entry_pos + 56]) != EDIT:
            continue
        edit = tcm.segment_payload(item, seg)
        out.append(rdc_entry(item.item_guid, seg.guid, VSTREAM, payload_of(edit), h1=_h(edit), **kw))
    return out


class ReadPackTests(unittest.TestCase):
    def setUp(self):
        self.a = rdc_entry(_guid(1), _guid(11), VSTREAM, b"A" * 400, h1=b"\x01" * 8)
        self.b = rdc_entry(_guid(2), _guid(12), PIXELS, bytes(range(256)), h1=b"\x02" * 8, version=0, pack=False)

    def test_read_returns_every_field(self):
        got = rdc.read(rdc_bytes([self.b, self.a]))
        self.assertEqual([e.owner for e in got], [_guid(1), _guid(2)])
        first = got[0]
        self.assertEqual((first.data_id, first.type_guid, first.raw_size, first.version, first.packed),
                         (_guid(11), VSTREAM, 400, 1, True))
        self.assertEqual(first.h1, b"\x01" * 8)
        self.assertEqual(rdc.payload(first), b"A" * 400)
        self.assertFalse(got[1].packed)
        self.assertEqual(rdc.payload(got[1]), bytes(range(256)))

    def test_pack_rebuilds_a_kit_file_byte_for_byte(self):
        data = rdc_bytes([self.a, self.b])
        self.assertEqual(rdc.pack(rdc.read(data)), data)

    def test_pack_sorts_by_owner_id_type(self):
        entries = rdc.read(rdc_bytes([self.a, self.b]))
        self.assertEqual(rdc.pack(list(reversed(entries))), rdc_bytes([self.a, self.b]))

    def test_pack_refuses_two_entries_with_one_key(self):
        entries = rdc.read(rdc_bytes([self.a]))
        with self.assertRaises(rdc.RdcError):
            rdc.pack(entries + entries)

    def test_empty_file_round_trips(self):
        data = rdc_bytes([])
        self.assertEqual(rdc.read(data), [])
        self.assertEqual(rdc.pack([]), data)

    def test_read_refuses_each_broken_field(self):
        good = [self.a, self.b]
        broken = {
            "magic": b"RDC1" + rdc_bytes(good)[4:],
            "header u32": rdc_bytes(good, header_u32=1),
            "table size": rdc_bytes(good, table_size=145),
            "unsorted": rdc_bytes([self.b, self.a], sort=False),
            "marker": rdc_bytes([dict(self.a, mark=b"\xfa\xfa\xfa\x00"), self.b]),
            "flag value": rdc_bytes([dict(self.a, flag=2), self.b]),
            "raw flag on a packed row": rdc_bytes([dict(self.a, flag=0), self.b]),
            "gap before the data": rdc_bytes(good, data_gap=4),
            "bytes after the data": rdc_bytes(good, tail=b"x"),
            "truncated data": rdc_bytes(good)[:-1],
            "truncated table": rdc_bytes(good)[:100],
            "two rows with one key": rdc_bytes([self.a, self.a], sort=False),
            "offset field": self._with_first_offset_moved(rdc_bytes(good)),
        }
        for what, data in broken.items():
            with self.subTest(what), self.assertRaises(rdc.RdcError):
                rdc.read(data)

    @staticmethod
    def _with_first_offset_moved(data: bytes) -> bytes:
        """The first row's offset one byte on: the sizes still add up to the file, only the offset is wrong."""
        out = bytearray(data)
        struct.pack_into("<Q", out, 20 + 48, struct.unpack_from("<Q", out, 20 + 48)[0] + 1)
        return bytes(out)

    def test_a_table_size_larger_than_the_file_is_refused_before_it_is_read(self):
        for count, table in ((0xFFFFFFFF, 145 * 0xFFFFFFFF), (1, 2 ** 63), (3, 435)):
            with self.subTest(count=count), tempfile.TemporaryDirectory() as tmp:
                path = Path(tmp) / "huge.rdc"
                path.write_bytes(b"RDC0" + struct.pack("<IIQ", 0, count, table) + b"\0" * 40)
                with self.assertRaises(rdc.RdcError):
                    rdc.read_table_file(path)

    def test_read_refuses_a_stored_size_above_the_raw_size(self):
        row = dict(self.b, raw=10)
        with self.assertRaises(rdc.RdcError):
            rdc.read(rdc_bytes([row]))

    def test_file_name_is_the_upper_case_package_guid(self):
        g = uuid.UUID("e83e3af3-0000-4000-8000-0000000000ab")
        self.assertEqual(rdc.rdc_name(g.bytes_le), "E83E3AF3-0000-4000-8000-0000000000AB.rdc")


class CheckTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.mod = Module(Path(self.tmp.name))
        self.item = mesh_item("mesh_a", _guid(1), [b"edit-lod0" * 30, b"edit-lod1" * 20])
        self.pkg_guid = _guid(100)
        self.path = self.mod.package("mesh_a_geo.tpac", self.pkg_guid, [self.item])
        self.entries = stream_entries(self.item)

    def problems(self):
        pkg = tcm.parse(self.path.read_bytes())
        return rdc.check_package(pkg, rdc.read(self.mod.rdc_path(self.pkg_guid).read_bytes()))

    def run_check(self, *extra):
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = rdc.main(["check", "--module", str(self.mod.root), *extra])
        return code, buf.getvalue()

    def test_a_kit_shaped_cache_passes(self):
        self.mod.cache(self.pkg_guid, rdc_bytes(self.entries))
        self.assertEqual(self.problems(), [])
        code, out = self.run_check()
        self.assertEqual(code, 0, out)
        self.assertIn("edit-segments=2", out)

    def test_missing_stream_entry_fails(self):
        self.mod.cache(self.pkg_guid, rdc_bytes(self.entries[:1]))
        self.assertEqual([p.kind for p in self.problems()], ["NO-STREAM"])
        self.assertEqual(self.run_check()[0], 1)

    def test_entry_of_older_edit_data_is_stale(self):
        stale = dict(self.entries[1], hashes=_h(b"the edit data before the patch").ljust(64, b"\0"))
        self.mod.cache(self.pkg_guid, rdc_bytes([self.entries[0], stale]))
        self.assertEqual([p.kind for p in self.problems()], ["STALE"])
        self.assertEqual(self.run_check()[0], 1)

    def test_entry_of_another_data_version_fails(self):
        self.mod.cache(self.pkg_guid, rdc_bytes([self.entries[0], dict(self.entries[1], version=0)]))
        self.assertEqual([p.kind for p in self.problems()], ["VERSION"])
        self.assertEqual(self.run_check()[0], 1)

    def test_entry_of_another_type_under_the_same_ids_does_not_count(self):
        wrong = dict(self.entries[1], type=PIXELS)
        self.mod.cache(self.pkg_guid, rdc_bytes([self.entries[0], wrong]))
        self.assertEqual([p.kind for p in self.problems()], ["NO-STREAM"])

    def test_entry_under_another_owner_does_not_count(self):
        wrong = dict(self.entries[1], owner=_guid(999))
        self.mod.cache(self.pkg_guid, rdc_bytes([self.entries[0], wrong]))
        self.assertEqual([p.kind for p in self.problems()], ["NO-STREAM"])

    def test_unreadable_cache_file_fails_the_module_check(self):
        self.mod.cache(self.pkg_guid, rdc_bytes(self.entries)[:-3])
        code, out = self.run_check()
        self.assertEqual(code, 1)
        self.assertIn("UNREADABLE", out)

    def test_package_without_a_cache_file_is_counted_not_failed(self):
        self.mod.cache(self.pkg_guid, rdc_bytes(self.entries))
        other = mesh_item("mesh_b", _guid(2), [b"edit-b" * 40])
        self.mod.package("mesh_b_geo.tpac", _guid(200), [other])
        code, out = self.run_check()
        self.assertEqual(code, 0, out)
        self.assertIn("without-cache-file=1", out)

    def test_a_run_that_compared_no_segment_fails(self):
        code, out = self.run_check()          # one mesh package, no cache file at all
        self.assertEqual(code, 1)
        self.assertIn("nothing checked", out)

    def test_a_tpac_that_does_not_parse_is_named(self):
        self.mod.cache(self.pkg_guid, rdc_bytes(self.entries))
        (self.mod.root / "Assets" / "set" / "broken_geo.tpac").write_bytes(b"TPAC" + b"\x07" * 9)
        code, out = self.run_check()
        self.assertEqual(code, 0, out)
        self.assertIn("UNPARSED", out)
        self.assertIn("broken_geo.tpac", out)
        self.assertIn("unparsed-tpac=1", out)

    def test_a_cache_file_with_a_huge_table_size_is_unreadable_not_a_crash(self):
        self.mod.cache(self.pkg_guid, rdc_bytes(self.entries))
        self.mod.cache(_guid(777), b"RDC0" + struct.pack("<IIQ", 0, 0xFFFFFFFF, 145 * 0xFFFFFFFF))
        code, out = self.run_check()
        self.assertEqual(code, 1)
        self.assertIn("UNREADABLE", out)

    def test_a_module_with_no_mesh_package_checked_nothing_and_fails(self):
        self.path.unlink()
        code, out = self.run_check()
        self.assertEqual(code, 1)
        self.assertIn("nothing checked", out)

    def test_under_limits_the_walk(self):
        self.mod.cache(self.pkg_guid, rdc_bytes(self.entries[:1]))
        other = self.mod.root / "Assets" / "other"
        other.mkdir()
        good = mesh_item("mesh_b", _guid(2), [b"edit-b" * 40])
        (other / "mesh_b_geo.tpac").write_bytes(tcm.serialize(_guid(200), [good]))
        self.mod.cache(_guid(200), rdc_bytes(stream_entries(good)))
        self.assertEqual(self.run_check("--under", "other")[0], 0)
        self.assertEqual(self.run_check("--under", "set")[0], 1)


OPTANIM = bytes.fromhex("6f131e6cb7d0ff41bb7a275f3630db25")
ANIM_DEF = bytes.fromhex("6d817dd0ed3c1c42a6afb793e75dc2be")
SKELANIM_ITEM = bytes.fromhex("07b0faba3f7e3f45bac6e7640043112b")
CLIP_ITEM = bytes.fromhex("c809655063e5a44cb166a53b92e913a7")


def animation_item(name: str, item_guid: bytes, keys: bytes):
    """A master animation: one segment of key data."""
    item = build_item(SKELANIM_ITEM, name, item_guid, b"animation-meta", [keys])
    toc = bytearray(item.toc)
    toc[item.segments[0].entry_pos + 40:item.segments[0].entry_pos + 56] = ANIM_DEF
    out, end = tcm._read_item(bytes(toc), 0, 2)
    assert end == len(toc)
    out.blobs = list(item.blobs)
    return out


def clip_item(name: str, item_guid: bytes, master_guid: bytes, tail: bytes = b"flags"):
    """A clip: no segments, and the master's GUID 40 bytes after the start of the metadata length field."""
    return build_item(CLIP_ITEM, name, item_guid, b"\0" * 32 + master_guid + tail)


def clip_row(clip, keys: bytes, **kw):
    """The Kit's cache row for a clip: owner = id = the clip, h1 = the master's key data hash, h2 = the clip checksum."""
    return rdc_entry(clip.item_guid, clip.item_guid, OPTANIM, b"COOKED:" + keys * 2, h1=_h(keys) + clip.checksum,
                     version=kw.pop("version", 2), **kw)


class ClipCheckTests(unittest.TestCase):
    KEYS = b"animation keys " * 40

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.mod = Module(Path(self.tmp.name))
        self.master = animation_item("troll_bash", _guid(1), self.KEYS)
        self.clip = clip_item("anim_troll_bash", _guid(2), _guid(1))
        self.mod.package("troll_bash_geo.tpac", _guid(100), [self.master])
        self.clip_guid = _guid(200)
        self.path = self.mod.package("anim_troll_bash_anm.tpac", self.clip_guid, [self.clip])
        self.masters = {_guid(1): _h(self.KEYS)}

    def problems(self, rows, masters=None):
        self.mod.cache(self.clip_guid, rdc_bytes(rows))
        pkg = rdc.read_toc(self.path)
        found, checked, unknown = rdc.check_clips(pkg, rdc.read(self.mod.rdc_path(self.clip_guid).read_bytes()),
                                                  self.masters if masters is None else masters)
        return [p.kind for p in found], checked, unknown

    def run_check(self, *extra):
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = rdc.main(["check", "--module", str(self.mod.root), *extra])
        return code, buf.getvalue()

    def test_a_kit_shaped_clip_row_passes_and_a_module_of_clips_alone_is_checked(self):
        self.assertEqual(self.problems([clip_row(self.clip, self.KEYS)]), ([], 1, 0))
        code, out = self.run_check()
        self.assertEqual(code, 0, out)
        self.assertIn("clips=1", out)
        self.assertIn("masters-not-found=0", out)

    def test_the_master_guid_is_read_from_the_clip_record(self):
        self.assertEqual(rdc.clip_master(self.clip), _guid(1))
        self.assertIsNone(rdc.clip_master(build_item(CLIP_ITEM, "short", _guid(9), b"tiny")))
        self.assertEqual(rdc.animation_hashes(tcm.parse(tcm.serialize(_guid(100), [self.master]))), self.masters)

    def test_a_clip_with_no_row_fails(self):
        other = clip_item("anim_other", _guid(3), _guid(1))
        self.assertEqual(self.problems([clip_row(other, self.KEYS)])[0], ["NO-CLIP-CACHE"])
        self.assertEqual(self.run_check()[0], 1)

    def test_a_row_cooked_from_another_clip_record_is_stale(self):
        row = clip_row(self.clip, self.KEYS)
        row["hashes"] = (_h(self.KEYS) + _h(b"the clip record before the patch")).ljust(64, b"\0")
        self.assertEqual(self.problems([row])[0], ["STALE-RECORD"])
        self.assertEqual(self.run_check()[0], 1)

    def test_a_row_cooked_from_other_animation_data_is_stale(self):
        row = clip_row(self.clip, b"the keys before the master changed")
        self.assertEqual(self.problems([row])[0], ["STALE-ANIM"])
        code, out = self.run_check()
        self.assertEqual(code, 1)
        self.assertIn("STALE-ANIM", out)

    def test_a_row_of_another_data_version_fails(self):
        self.assertEqual(self.problems([clip_row(self.clip, self.KEYS, version=1)])[0], ["VERSION"])

    def test_a_row_of_another_type_under_the_clips_ids_does_not_count(self):
        row = dict(clip_row(self.clip, self.KEYS), type=VSTREAM)
        self.assertEqual(self.problems([row])[0], ["NO-CLIP-CACHE"])

    def test_a_master_outside_the_index_is_counted_and_the_record_is_still_checked(self):
        self.assertEqual(self.problems([clip_row(self.clip, b"any keys")], masters={}), ([], 1, 1))
        row = clip_row(self.clip, self.KEYS)
        row["hashes"] = (_h(self.KEYS) + bytes(8)).ljust(64, b"\0")
        self.assertEqual(self.problems([row], masters={})[0], ["STALE-RECORD"])

    def test_a_master_in_another_module_is_found_with_masters_module(self):
        other = Module(Path(self.tmp.name), "Other")
        clip = clip_item("anim_far", _guid(5), _guid(6))
        other.package("anim_far_anm.tpac", _guid(300), [clip])
        other.cache(_guid(300), rdc_bytes([clip_row(clip, b"stale keys")]))
        native = Path(self.tmp.name) / "NativeLike"
        (native / "AssetPackages").mkdir(parents=True)
        (native / "AssetPackages" / "anims.tpac").write_bytes(tcm.serialize(_guid(400), [animation_item("far", _guid(6), b"current keys" * 30)]))
        buf = io.StringIO()
        with redirect_stdout(buf):
            alone = rdc.main(["check", "--module", str(other.root)])
            with_native = rdc.main(["check", "--module", str(other.root), "--masters-module", str(native)])
        out = buf.getvalue()
        self.assertEqual((alone, with_native), (0, 1), out)
        self.assertIn("masters-not-found=1", out)
        self.assertIn("STALE-ANIM", out)

    def test_a_clip_package_without_a_cache_file_is_counted_not_failed(self):
        self.mod.cache(self.clip_guid, rdc_bytes([clip_row(self.clip, self.KEYS)]))
        lone = clip_item("anim_lone", _guid(7), _guid(1))
        self.mod.package("anim_lone_anm.tpac", _guid(500), [lone])
        code, out = self.run_check()
        self.assertEqual(code, 0, out)
        self.assertIn("clips-without-cache-file=1", out)

    def test_check_reads_only_the_table_of_a_package(self):
        truncated = self.mod.root / "Assets" / "set" / "cut_geo.tpac"
        item = mesh_item("mesh_cut", _guid(8), [b"edit" * 200])
        data = tcm.serialize(_guid(600), [item])
        truncated.write_bytes(data[:tcm.HEADER_SIZE + len(item.toc)])            # the data is gone, the table is whole
        self.mod.cache(_guid(600), rdc_bytes(stream_entries(item)))
        self.mod.cache(self.clip_guid, rdc_bytes([clip_row(self.clip, self.KEYS)]))
        code, out = self.run_check()
        self.assertEqual(code, 0, out)
        self.assertIn("edit-segments=1", out)


class CookTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.mod = Module(Path(self.tmp.name))
        # The Kit-cooked source: two metameshes in one package, with their cache file.
        self.src_a = mesh_item("mesh_a", _guid(1), [b"edit-a-lod0" * 30, b"edit-a-lod1" * 20])
        self.src_b = mesh_item("mesh_b", _guid(2), [b"edit-b-lod0" * 25])
        self.mod.package("src_geo.tpac", _guid(100), [self.src_a, self.src_b])
        self.mod.cache(_guid(100), rdc_bytes(stream_entries(self.src_a) + stream_entries(self.src_b)))
        # The tool-written clone: the same edit data under new item, segment and package GUIDs.
        self.clone = mesh_item("mesh_c", _guid(3), [b"edit-a-lod0" * 30, b"edit-a-lod1" * 20])
        self.clone_guid = _guid(300)
        self.clone_path = self.mod.package("clone_geo.tpac", self.clone_guid, [self.clone])
        self.out = self.mod.rdc_path(self.clone_guid)

    def cook(self, *extra, running=()):
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = rdc.main(["cook", str(self.clone_path), *extra], running=lambda: list(running))
        return code, buf.getvalue()

    def test_dry_run_writes_nothing(self):
        code, out = self.cook()
        self.assertEqual(code, 0, out)
        self.assertFalse(self.out.exists())
        self.assertIn("dry run", out)

    def test_apply_writes_the_kit_stream_under_the_clone_keys(self):
        code, out = self.cook("--apply")
        self.assertEqual(code, 0, out)
        got = rdc.read(self.out.read_bytes())
        edit_segs = self.clone.segments[:2]
        self.assertEqual(sorted((e.owner, e.data_id, e.type_guid) for e in got),
                         sorted((_guid(3), s.guid, VSTREAM) for s in edit_segs))
        by_id = {e.data_id: e for e in got}
        for seg, edit in zip(edit_segs, [b"edit-a-lod0" * 30, b"edit-a-lod1" * 20]):
            e = by_id[seg.guid]
            self.assertEqual(rdc.payload(e), b"STREAM:" + edit * 3)
            self.assertEqual((e.h1, e.version, e.hashes[8:]), (_h(edit), 1, bytes(56)))
        self.assertEqual(rdc.check_package(tcm.parse(self.clone_path.read_bytes()), got), [])
        self.assertEqual(list(self.out.parent.glob("*.part")), [])

    def test_written_file_matches_a_hand_built_one(self):
        self.cook("--apply")
        self.assertEqual(self.out.read_bytes(), rdc_bytes(stream_entries(self.clone)))

    def test_segment_without_a_donor_refuses_and_writes_nothing(self):
        odd = mesh_item("mesh_c", _guid(3), [b"edit-a-lod0" * 30, b"geometry nobody cooked" * 9])
        self.clone_path.write_bytes(tcm.serialize(self.clone_guid, [odd]))
        code, out = self.cook("--apply")
        self.assertEqual(code, 1)
        self.assertIn("no cooked stream", out)
        self.assertFalse(self.out.exists())

    def test_donor_of_another_data_version_is_not_used(self):
        self.mod.cache(_guid(100), rdc_bytes(stream_entries(self.src_a, version=0) + stream_entries(self.src_b)))
        self.assertEqual(self.cook("--apply")[0], 1)
        self.assertFalse(self.out.exists())

    def test_donor_of_another_type_with_the_same_hash_is_not_used(self):
        rows = [dict(e, type=PIXELS) for e in stream_entries(self.src_a)] + stream_entries(self.src_b)
        self.mod.cache(_guid(100), rdc_bytes(rows))
        self.assertEqual(self.cook("--apply")[0], 1)

    def test_donor_module_can_be_another_module(self):
        other = Module(Path(self.tmp.name), "Other")
        clone_path = other.package("clone_geo.tpac", self.clone_guid, [self.clone])
        buf = io.StringIO()
        with redirect_stdout(buf):
            alone = rdc.main(["cook", str(clone_path), "--apply"], running=lambda: [])
            with_donor = rdc.main(["cook", str(clone_path), "--donor-module", str(self.mod.root), "--apply"],
                                  running=lambda: [])
        self.assertEqual((alone, with_donor), (1, 0), buf.getvalue())
        self.assertTrue(other.rdc_path(self.clone_guid).exists())
        self.assertFalse(self.out.exists())

    def test_never_overwrites_a_different_cache_file(self):
        self.out.write_bytes(rdc_bytes([]))
        code, out = self.cook("--apply")
        self.assertEqual(code, 1)
        self.assertIn("already exists", out)
        self.assertEqual(self.out.read_bytes(), rdc_bytes([]))

    def test_second_run_is_a_no_op(self):
        self.assertEqual(self.cook("--apply")[0], 0)
        before = self.out.read_bytes()
        code, out = self.cook("--apply")
        self.assertEqual(code, 0, out)
        self.assertIn("already cooked", out)
        self.assertEqual(self.out.read_bytes(), before)

    def test_refuses_while_the_kit_has_an_unfinished_write(self):
        Path(str(self.out) + ".rtemp").write_bytes(b"")
        code, out = self.cook("--apply")
        self.assertEqual(code, 1)
        self.assertIn("rtemp", out)
        self.assertFalse(self.out.exists())

    def test_apply_exits_2_while_the_game_or_kit_runs(self):
        code, out = self.cook("--apply", running=["bannerlord.exe"])
        self.assertEqual(code, 2)
        self.assertFalse(self.out.exists())
        self.assertEqual(self.cook(running=["bannerlord.exe"])[0], 0)   # a dry run touches nothing

    def test_refuses_a_package_with_an_item_that_is_not_a_metamesh(self):
        tex = build_item(TEXTURE_ITEM, "tex_a", _guid(9), b"meta", [b"settings"])
        self.clone_path.write_bytes(tcm.serialize(self.clone_guid, [self.clone, tex]))
        code, out = self.cook("--apply")
        self.assertEqual(code, 1)
        self.assertIn("tex_a", out)
        self.assertFalse(self.out.exists())

    def test_refuses_a_segment_whose_stored_hash_is_not_its_data(self):
        seg = self.clone.segments[0]
        toc = bytearray(self.clone.toc)
        toc[seg.entry_pos + 56:seg.entry_pos + 64] = _h(b"edit-a-lod1" * 20)   # a real donor hash, the wrong one
        bad, _ = tcm._read_item(bytes(toc), 0, 2)
        bad.blobs = list(self.clone.blobs)
        self.clone_path.write_bytes(tcm.serialize(self.clone_guid, [bad]))
        code, out = self.cook("--apply")
        self.assertEqual(code, 1)
        self.assertIn("hash", out)
        self.assertFalse(self.out.exists())

    def test_refuses_a_packed_segment_that_does_not_unpack(self):
        raw = b"edit-a-lod0" * 30
        item = build_item(tcm.METAMESH_TYPE_GUID, "mesh_c", _guid(3), b"meta", [(b"\xff" * 40, raw)])
        toc = bytearray(item.toc)
        toc[item.segments[0].entry_pos + 40:item.segments[0].entry_pos + 56] = EDIT
        bad, _ = tcm._read_item(bytes(toc), 0, 2)
        bad.blobs = list(item.blobs)
        self.clone_path.write_bytes(tcm.serialize(self.clone_guid, [bad]))
        code, out = self.cook("--apply")
        self.assertEqual(code, 1)
        self.assertIn("does not unpack", out)
        self.assertFalse(self.out.exists())

    def test_refuses_a_donor_whose_stored_bytes_do_not_unpack_to_the_raw_size(self):
        rows = stream_entries(self.src_a) + stream_entries(self.src_b)
        for row in rows:
            row["stored"] = b"\xff" * len(row["stored"])       # the table still parses; the data is rubbish
        self.mod.cache(_guid(100), rdc_bytes(rows))
        code, out = self.cook("--apply")
        self.assertEqual(code, 1)
        self.assertIn("donor", out)
        self.assertFalse(self.out.exists())

    def test_a_file_that_appears_during_the_write_is_kept_and_no_part_is_left(self):
        def kit_wins(src, dst):
            Path(dst).write_bytes(b"KITFILE")
            raise FileExistsError(dst)
        with mock.patch.object(rdc.os, "rename", side_effect=kit_wins):
            code, out = self.cook("--apply")
        self.assertEqual(code, 1)
        self.assertEqual(self.out.read_bytes(), b"KITFILE")
        self.assertEqual(list(self.out.parent.glob("*.part")), [])

    def test_a_failed_write_is_a_refusal_and_leaves_no_part(self):
        real = Path.write_bytes

        def disk_full(path, data):
            if str(path).endswith(".part"):
                real(path, data[:10])
                raise OSError(28, "No space left on device")
            return real(path, data)
        with mock.patch.object(Path, "write_bytes", disk_full):
            code, out = self.cook("--apply")
        self.assertEqual(code, 1)
        self.assertFalse(self.out.exists())
        self.assertEqual(list(self.out.parent.glob("*.part")), [])

    def test_an_output_path_that_is_a_folder_is_a_refusal(self):
        self.out.mkdir()
        code, out = self.cook("--apply")
        self.assertEqual(code, 1)

    def test_an_unreadable_process_list_blocks_the_write(self):
        done = mock.Mock(returncode=1, stdout="")
        with mock.patch.object(rdc.subprocess, "run", return_value=done):
            self.assertTrue(rdc.game_or_kit_running())
        done = mock.Mock(returncode=0, stdout='"python.exe","1"\n"Bannerlord.exe","2"\n')
        with mock.patch.object(rdc.subprocess, "run", return_value=done):
            self.assertEqual(rdc.game_or_kit_running(), ["bannerlord.exe"])
        done = mock.Mock(returncode=0, stdout='"python.exe","1"\n')
        with mock.patch.object(rdc.subprocess, "run", return_value=done):
            self.assertEqual(rdc.game_or_kit_running(), [])

    def test_refuses_a_package_outside_a_module_without_rdc_dir(self):
        loose = Path(self.tmp.name) / "loose_geo.tpac"
        loose.write_bytes(self.clone_path.read_bytes())
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = rdc.main(["cook", str(loose), "--apply"], running=lambda: [])
        self.assertEqual(code, 1)
        staged = Path(self.tmp.name) / "stage"
        staged.mkdir()
        with redirect_stdout(buf):
            code = rdc.main(["cook", str(loose), "--donor-module", str(self.mod.root), "--rdc-dir", str(staged),
                             "--apply"], running=lambda: [])
        self.assertEqual(code, 0, buf.getvalue())
        self.assertTrue((staged / rdc.rdc_name(self.clone_guid)).exists())


class ListTests(unittest.TestCase):
    def test_list_prints_one_row_per_entry(self):
        with tempfile.TemporaryDirectory() as tmp:
            path = Path(tmp) / "x.rdc"
            path.write_bytes(rdc_bytes([rdc_entry(_guid(1), _guid(11), VSTREAM, b"A" * 400, h1=b"\x01" * 8)]))
            buf = io.StringIO()
            with redirect_stdout(buf):
                code = rdc.main(["list", str(path)])
        self.assertEqual(code, 0)
        self.assertIn("Mesh vertex stream", buf.getvalue())
        self.assertIn("entries=1", buf.getvalue())


if __name__ == "__main__":
    unittest.main()
