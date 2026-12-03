#!/usr/bin/env python3
"""Contract tests for tools/tpac_mesh_levels.py (#1676).

Run:  python -m unittest tools.tests.test_tpac_mesh_levels

No game install: the module is made here, by the vendored mesh writer, with two metameshes in one
package. `damage` rewrites one part of it at a time, with its hashes right, so each refusal is met
alone.
"""
import argparse
import io
import json
import os
import shutil
import struct
import subprocess
import sys
import tempfile
import unittest
import uuid
from contextlib import redirect_stdout
from pathlib import Path
from unittest import mock

import numpy as np
import xxhash

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, TOOLS)

import tpac_clone_metamesh as tcm  # noqa: E402
import tpac_mesh_levels as tml  # noqa: E402
import tpac_rdc as rdc  # noqa: E402
import tpac_write_mesh as twm  # noqa: E402
from tools.tests.test_tpac_write_mesh import quad  # noqa: E402

_, writer = twm._modules()
REL = "Assets/beast/tower_geo.tpac"
QUADS = {0: 40, 1: 20, 2: 10, 3: 5}         # level -> quads in each of the two submeshes: 160, 80, 40, 20 triangles a level


def sub(name, level, quads, seed):
    s = quad(name, "m_test", offset=(seed, level, 0))
    s.update(name=name, lod=level, material="m_" + name.split(".")[1], material_guid=uuid.UUID(int=seed + 7), F=np.tile(s["F"], (quads, 1)))
    return s


def make_module(root: Path) -> Path:
    """<root>/Beasts with the metameshes `tower` (levels 0 to 3, submeshes base and roof) and `other` in one package."""
    module, work = root / "Beasts", root / "work"
    (module / "Assets" / "beast").mkdir(parents=True)
    (module / "RuntimeDataCache").mkdir()
    (module / "SubModule.xml").write_text("<Module/>", encoding="utf-8")
    work.mkdir()
    packages, rows = [], []
    for base in ("tower", "other"):
        subs = [sub(f"{base}.{part}" + (f".lod{n}" if n else ""), n, q, seed)
                for n, q in QUADS.items() for seed, part in enumerate(("base", "roof"))]
        tp, rp, _ = writer.write_package(base, subs, f"$BASE/{base}.fbx", str(work), str(work), namespace="test/" + base,
                                         source_bytes=base.encode())
        packages.append(tcm.parse(Path(tp).read_bytes()))
        rows += rdc.read(Path(rp).read_bytes())
    guid = packages[0].package_guid
    (module / REL).write_bytes(tcm.serialize(guid, packages[0].items + packages[1].items))
    (module / "RuntimeDataCache" / rdc.rdc_name(guid)).write_bytes(rdc.pack(rows))
    return module


def metamesh(pkg, name):
    return next(i for i in pkg.items if i.is_metamesh and i.name == name)


def load(module: Path):
    """(package, the metamesh `tower`, its cache file)"""
    pkg = tcm.parse((module / REL).read_bytes())
    return pkg, metamesh(pkg, "tower"), module / "RuntimeDataCache" / rdc.rdc_name(pkg.package_guid)


def damage(module: Path, record=None, names=None, entries=None, deps=bytes(4)) -> None:
    """Rewrite the item `tower` with one part changed. `record` and `names` get and give bytes; `entries` gets and
    gives the list of (table entry, stored bytes). The hashes are made right again."""
    pkg, item, _ = load(module)
    start, end = tcm._metadata_span(item)
    body = bytes(item.toc[start + 8:end])
    body = record(body) if record else body
    meta = struct.pack("<q", len(body)) + body
    rows = []
    for seg, blob in zip(item.segments, item.blobs):
        entry = bytearray(item.toc[seg.entry_pos:seg.entry_pos + 69])
        if seg.is_binding and names:
            blob = names(tcm.segment_payload(item, seg))
            struct.pack_into("<QQ", entry, 8, len(blob), len(blob))
            struct.pack_into("<Q", entry, 56, xxhash.xxh64(blob).intdigest())
        rows.append((bytes(entry), blob))
    rows = entries(rows) if entries else rows
    toc = (bytes(item.toc[:start]) + meta + struct.pack("<Q", xxhash.xxh64(meta).intdigest()) + struct.pack("<i", len(rows))
           + b"".join(e for e, _ in rows) + deps)
    new = tcm._reparse(toc, [b for _, b in rows])
    (module / REL).write_bytes(tcm.serialize(pkg.package_guid, [new if i is item else i for i in pkg.items]))


def rename(*pairs):
    """Bytes -> bytes: each sized string `a` becomes the sized string `b`. Each must be there once."""
    def do(data):
        for a, b in pairs:
            a, b = tcm._sized(a), tcm._sized(b)
            assert data.count(a) == 1, (a, data.count(a))
            data = data.replace(a, b)
        return data
    return do


class Case(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name).resolve()
        self.module = make_module(self.root)
        self.out = self.root / "stage"
        backups = mock.patch.object(tml, "BACKUPS", self.root / "backups")
        backups.start()
        self.addCleanup(backups.stop)

    def run_tool(self, *argv, running=list, **kw):      # `list` gives []: nothing runs
        buf = io.StringIO()
        with redirect_stdout(buf):
            code = tml.main([str(a) for a in argv], running=running, **kw)
        return code, buf.getvalue()

    def relevel(self, levels="1:0,2,3", metamesh="tower", package=None, out=None):
        return self.run_tool("relevel", package or self.module / REL, metamesh, "--levels", levels, "--out", out or self.out)

    def assert_refused(self, text, **kw):
        code, log = self.relevel(**kw)
        self.assertEqual(code, 1, log)
        self.assertIn("refusing", log)
        self.assertIn(text, log)
        self.assertFalse(self.out.exists())


class RelevelTests(Case):
    def test_the_kept_levels_have_the_new_numbers_and_names_and_the_kits_own_geometry_and_streams(self):
        before = {p: p.read_bytes() for p in self.module.rglob("*") if p.is_file()}
        code, log = self.relevel()
        self.assertEqual(code, 0, log)
        self.assertEqual(before, {p: p.read_bytes() for p in self.module.rglob("*") if p.is_file()})

        (old_pkg, old, old_cache), (new_pkg, new, new_cache) = load(self.module), load(self.out)
        self.assertEqual([(s.name.decode(), s.level, s.triangles) for s in tml.submeshes(new)],
                         [("tower.base", 0, 40), ("tower.roof", 0, 40), ("tower.base.lod2", 2, 20), ("tower.roof.lod2", 2, 20),
                          ("tower.base.lod3", 3, 10), ("tower.roof.lod3", 3, 10)])
        self.assertEqual(tml._names(new)[1], [(b"tower.base", b"m_base"), (b"tower.roof", b"m_roof"), (b"tower.base.lod2", b"m_base"),
                                              (b"tower.roof.lod2", b"m_roof"), (b"tower.base.lod3", b"m_base"), (b"tower.roof.lod3", b"m_roof")])

        # The geometry: each kept edit segment's stored bytes and its table entry, but for the offset in the file.
        def edits(item):
            return {s.guid: (b, bytes(item.toc[s.entry_pos + 8:s.entry_pos + 69])) for s, b in zip(item.segments, item.blobs) if not s.is_binding}

        # Each submesh record without its level and its name.
        def rest(item):
            return {s.guid: (s.raw[:1], s.raw[5:45], s.raw[49 + len(s.name):]) for s in tml.submeshes(item)}
        kept = [s.guid for s in tml.submeshes(old) if s.level != 0]
        self.assertEqual(edits(new), {g: edits(old)[g] for g in kept})
        self.assertEqual(rest(new), {g: rest(old)[g] for g in kept})

        old_rows, new_rows = rdc.read(old_cache.read_bytes()), rdc.read(new_cache.read_bytes())
        dropped = {s.guid for s in tml.submeshes(old) if s.level == 0}
        self.assertEqual((len(old_rows), len(dropped)), (16, 2))
        self.assertEqual(new_rows, [r for r in old_rows if r.data_id not in dropped])
        self.assertEqual([(i.name, i.item_guid, i.type_guid) for i in new_pkg.items], [(i.name, i.item_guid, i.type_guid) for i in old_pkg.items])
        self.assertEqual([i.blobs for i in new_pkg.items if i.name != "tower"], [i.blobs for i in old_pkg.items if i.name != "tower"])
        self.assertEqual(twm.verify_outputs(self.out / REL, new_cache), [])

    def test_a_level_in_the_middle_can_be_dropped_and_level_0_keeps_its_names(self):
        self.assertEqual(self.relevel(levels="0,2:1")[0], 0)
        self.assertEqual([s.name.decode() for s in tml.submeshes(load(self.out)[1])],
                         ["tower.base", "tower.roof", "tower.base.lod1", "tower.roof.lod1"])

    def test_a_names_segment_in_another_order_than_the_record_keeps_each_names_material(self):
        pairs = tml._names(load(self.module)[1])[1][::-1]
        damage(self.module, names=lambda _: struct.pack("<I", len(pairs)) + b"".join(tcm._sized(a) + tcm._sized(b) for a, b in pairs))
        self.assertEqual(self.relevel()[0], 0)
        self.assertEqual(tml._names(load(self.out)[1])[1][:3], [(b"tower.base", b"m_base"), (b"tower.roof", b"m_roof"), (b"tower.base.lod2", b"m_base")])

    def test_a_name_with_the_material_number_after_the_level_is_renamed_too(self):
        pairs = [(f"tower.{p}.lod1", f"tower.lod1.{p}") for p in ("base", "roof")]
        damage(self.module, record=rename(*pairs), names=rename(*pairs))
        self.assertEqual(self.relevel()[0], 0)
        self.assertEqual(tml.submeshes(load(self.out)[1])[0].name, b"tower.base")

    def test_a_bad_plan_is_refused(self):
        for text in ("", "a", "1:0,1:2", "1,2", "0,2:1,1:2", "0,1:0", "0,1:2,2", "0,1,1:2", "0:-1"):
            with self.subTest(text), self.assertRaises(argparse.ArgumentTypeError):
                tml.parse_plan(text)
        self.assertEqual(tml.parse_plan("1:0,2,5:3"), {1: 0, 2: 2, 5: 3})

    def test_a_level_that_does_not_exist_is_refused(self):
        self.assert_refused("no level [4]; it has [0, 1, 2, 3]", levels="1:0,2,4")

    def test_two_submeshes_with_one_name_are_refused(self):
        pair = ("tower.roof.lod2", "tower.base.lod2")
        damage(self.module, record=rename(pair), names=rename(pair))
        self.assert_refused("two submeshes have one name\n")

    def test_two_names_that_become_one_are_refused(self):
        pairs = (("tower.base", "tower.old"), ("tower.base.lod3", "tower.base"))      # level 3 has the name level 1 would get
        damage(self.module, record=rename(*pairs), names=rename(*pairs))
        self.assert_refused("one name under the new numbers")

    def test_a_name_that_does_not_say_its_level_is_refused_when_it_must_change(self):
        pair = ("tower.base.lod1", "tower.base.lod7")
        damage(self.module, record=rename(pair), names=rename(pair))
        self.assert_refused("does not say level 1")
        self.assertEqual(self.relevel(levels="0,1")[0], 0)

    def test_a_package_that_does_not_re_serialise_to_itself_is_refused(self):
        path = self.module / REL
        path.write_bytes(path.read_bytes() + b"\0")
        self.assert_refused("does not re-serialise to itself")

    def test_each_record_layout_it_does_not_know_is_refused(self):
        guids = [s.guid for s in tml.submeshes(load(self.module)[1])]
        good = (self.module / REL).read_bytes()

        def longer_first_submesh(body):         # as a cloth submesh has more parameters than a plain one
            at = body.index(guids[1]) - 29
            return body[:at] + b"\1\2\3" + body[at:]

        def exchanged(body):
            return body.replace(guids[2], b"?" * 16).replace(guids[3], guids[2]).replace(b"?" * 16, guids[3])
        for what, change in (("tail", lambda b: b[:-1] + b"\0"), ("longer tail", lambda b: b + b"\0"), ("cut", lambda b: b[:-30]),
                             ("longer submesh", longer_first_submesh), ("segment order", exchanged),
                             ("no submesh", lambda b: b[:52] + bytes(4) + tml.TAIL), ("count", lambda b: b[:52] + struct.pack("<I", 9) + b[56:])):
            with self.subTest(what):
                damage(self.module, record=change)
                self.assert_refused("a record layout this tool does not know")
                (self.module / REL).write_bytes(good)

    def test_a_segment_type_it_does_not_know_and_a_dependency_are_refused(self):
        good = (self.module / REL).read_bytes()
        damage(self.module, entries=lambda rows: rows + [(rows[0][0][:24] + b"n" * 16 + b"t" * 16 + rows[0][0][56:], rows[0][1])])
        self.assert_refused("segments this tool does not know")
        (self.module / REL).write_bytes(good)
        damage(self.module, entries=lambda rows: rows + [rows[-1]])          # the names segment is the last one
        self.assert_refused("segments this tool does not know")
        (self.module / REL).write_bytes(good)
        damage(self.module, deps=struct.pack("<i", 1) + b"d" * 48)
        self.assert_refused("it lists dependencies")

    def test_a_names_segment_that_does_not_fit_the_record_is_refused(self):
        good = (self.module / REL).read_bytes()
        for what, change, text in (("other name", rename(("tower.roof.lod3", "tower.door.lod3")), "does not list the record's submeshes"),
                                   ("left over", lambda raw: raw + b"\0", "bytes are left over"), ("cut", lambda raw: raw[:-3], "does not read")):
            with self.subTest(what):
                damage(self.module, names=change)
                self.assert_refused(text)
                (self.module / REL).write_bytes(good)

    def test_the_wrong_metamesh_package_or_target_is_refused(self):
        self.assert_refused("0 metameshes named 'towe'", metamesh="towe")
        loose = self.root / "loose_geo.tpac"
        loose.write_bytes((self.module / REL).read_bytes())
        self.assert_refused("not under a module's Assets folder", package=loose)
        (self.root / "Other").mkdir()
        (self.root / "Other" / "SubModule.xml").write_text("<Module/>", encoding="utf-8")
        (self.module / "SubModule.xml").unlink()            # the source's own module is known by its Assets folder
        for out in (self.module / "new", self.root / "Other" / "new"):
            code, log = self.relevel(out=out)
            self.assertEqual((code, out.exists()), (1, False))
            self.assertIn("is inside a module", log)
        self.out.mkdir()
        code, log = self.relevel()
        self.assertEqual((code, list(self.out.iterdir())), (1, []))
        self.assertIn("name a new folder", log)

    def test_a_missing_or_damaged_cache_file_is_refused(self):
        cache = load(self.module)[2]
        cache.write_bytes(cache.read_bytes() + b"\0")
        self.assert_refused("the data ends at")
        cache.unlink()
        self.assert_refused(cache.name)

    def test_a_pair_that_does_not_read_back_clean_leaves_no_folder(self):
        _, item, cache = load(self.module)
        lost = next(s.guid for s in tml.submeshes(item) if s.level == 2)
        cache.write_bytes(rdc.pack([r for r in rdc.read(cache.read_bytes()) if r.data_id != lost]))
        self.assert_refused("NO-STREAM tower")

    def test_a_cloth_flag_with_plain_parameters_is_refused(self):
        def add_cloth_flag(body):
            needle = tcm._sized(b"tower.base") + struct.pack("<II", 0, 0)
            assert body.count(needle) == 1
            return body.replace(needle, tcm._sized(b"tower.base") + struct.pack("<II", 0, 1) + tcm._sized(b"uses_cloth_simulation"))
        damage(self.module, record=add_cloth_flag)
        self.assert_refused("uses_cloth_simulation")

    def test_the_binding_storage_byte_matches_whether_the_names_compress(self):
        module, work = self.root / "Tiny", self.root / "tiny_work"
        (module / "Assets" / "x").mkdir(parents=True)
        (module / "RuntimeDataCache").mkdir()
        work.mkdir()
        s0 = quad("a", "m_x")
        s0.update(name="a", lod=0, material="m_x", material_guid=uuid.UUID(int=7))
        s1 = quad("a.lod1", "m_x", offset=(1, 0, 0))
        s1.update(name="a.lod1", lod=1, material="m_x", material_guid=uuid.UUID(int=7))
        tp, rp, _ = writer.write_package("a", [s0, s1], "$BASE/a.fbx", str(work), str(work), namespace="test/tiny", source_bytes=b"a")
        pkg = tcm.parse(Path(tp).read_bytes())
        rel = "Assets/x/a_geo.tpac"
        (module / rel).write_bytes(Path(tp).read_bytes())
        (module / "RuntimeDataCache" / rdc.rdc_name(pkg.package_guid)).write_bytes(Path(rp).read_bytes())
        out = self.root / "tiny_stage"
        code, log = self.relevel(levels="1:0", metamesh="a", package=module / rel, out=out)
        self.assertEqual(code, 0, log)
        item = metamesh(tcm.parse((out / rel).read_bytes()), "a")
        binding = next(s for s in item.segments if s.is_binding)
        self.assertEqual(binding.storage, binding.actual)              # raw: 16 bytes do not shrink under LZ4
        self.assertEqual(item.toc[binding.entry_pos + 68], 0)
        self.assertEqual(self.relevel()[0], 0)                         # six submeshes do compress
        big = load(self.out)[1]
        big_binding = next(s for s in big.segments if s.is_binding)
        self.assertLess(big_binding.storage, big_binding.actual)
        self.assertEqual(big.toc[big_binding.entry_pos + 68], 1)

    def test_a_corrupt_lz4_block_in_relevel_is_a_refusal(self):
        good = (self.module / REL).read_bytes()
        damage(self.module, entries=lambda rows: rows[:-1] + [(rows[-1][0], b"\xff" * len(rows[-1][1]))])
        self.assert_refused("does not unpack")
        (self.module / REL).write_bytes(good)
        damage(self.module, entries=lambda rows: rows[:2] + [(rows[2][0], b"\xff" * len(rows[2][1]))] + rows[3:])
        self.assert_refused("does not unpack")

    def test_relevel_warns_on_lost_level_0_names_materials_and_flags_or_says_none(self):
        code, log = self.relevel()
        self.assertEqual(code, 0, log)
        self.assertIn("level 0 lost no submesh name, material or flag", log)
        self.assertNotIn("warning:", log)

        def change_l0_record(body):
            body = rename(("tower.roof", "tower.trim"))(body)
            needle = tcm._sized(b"tower.trim") + struct.pack("<II", 0, 0)
            assert body.count(needle) == 1
            return body.replace(needle, tcm._sized(b"tower.trim") + struct.pack("<II", 0, 1) + tcm._sized(b"horse_body"))

        def change_l0_names(raw):
            old_pair = tcm._sized(b"tower.roof") + tcm._sized(b"m_roof")
            new_pair = tcm._sized(b"tower.trim") + tcm._sized(b"m_trim")
            assert raw.count(old_pair) == 1
            return raw.replace(old_pair, new_pair)

        damage(self.module, record=change_l0_record, names=change_l0_names)
        code, log = self.relevel(out=self.root / "stage2")
        self.assertEqual(code, 0, log)
        self.assertIn("a scene or prefab that names them changes nothing any more", log)
        self.assertIn("submesh: tower.trim", log)
        self.assertIn("material: m_trim", log)
        self.assertIn("flag: horse_body", log)

    def test_an_rtemp_beside_the_cache_file_is_refused(self):
        Path(str(load(self.module)[2]) + ".rtemp").write_bytes(b"kit")
        self.assert_refused(".rtemp")


class InstallTests(Case):
    def setUp(self):
        super().setUp()
        self.assertEqual(self.relevel()[0], 0)
        self.live = [self.module / REL, load(self.module)[2]]
        self.staged = [self.out / p.relative_to(self.module) for p in self.live]
        self.old, self.new = self.bytes_of(self.live), self.bytes_of(self.staged)

    @staticmethod
    def bytes_of(paths):
        return [p.read_bytes() for p in paths]

    def state(self):
        now = self.bytes_of(self.live)
        self.assertEqual([p.name for p in self.module.rglob("*.tmp")], [])
        return "old" if now == self.old else "new" if now == self.new else "mixed"

    def backup(self):
        return next((self.root / "backups").iterdir())

    def test_both_commands_are_a_dry_run_without_apply(self):
        code, log = self.run_tool("install", self.out)
        self.assertEqual((code, self.state(), (self.root / "backups").exists()), (0, "old", False))
        self.assertIn("dry run, nothing written", log)
        self.run_tool("install", self.out, "--apply")
        code, log = self.run_tool("undo", self.out)
        self.assertEqual((code, self.state()), (0, "new"))
        self.assertIn("dry run, nothing written", log)

    def test_apply_copies_the_pair_and_keeps_the_old_one_and_undo_puts_both_back(self):
        code, log = self.run_tool("install", self.out, "--apply")
        self.assertEqual((code, self.state()), (0, "new"), log)
        self.assertEqual(self.bytes_of([self.backup() / p.relative_to(self.module) for p in self.live]), self.old)
        self.assertIn("in already", self.run_tool("install", self.out, "--apply")[1])
        self.assertEqual(self.run_tool("undo", self.out, "--apply")[0], 0)
        self.assertEqual(self.state(), "old")
        code, log = self.run_tool("undo", self.out, "--apply")
        self.assertEqual(code, 0)
        self.assertIn("the old pair is in already", log)
        self.assertEqual(self.run_tool("install", self.out, "--apply")[0], 0)           # in again, over its own backup
        self.assertEqual(self.state(), "new")

    def test_undo_works_from_the_backup_when_the_stage_is_gone(self):
        self.run_tool("install", self.out, "--apply")
        for p in self.staged + [self.out / "stage.json"]:
            p.unlink()
        self.assertEqual(self.run_tool("undo", self.backup(), "--apply")[0], 0)
        self.assertEqual(self.state(), "old")

    def test_neither_command_writes_while_the_game_or_the_kit_runs(self):
        code, log = self.run_tool("install", self.out, "--apply", running=lambda: ["bannerlord.exe"])
        self.assertEqual((code, self.state(), (self.root / "backups").exists()), (2, "old", False))
        self.assertIn("bannerlord.exe", log)
        self.run_tool("install", self.out, "--apply")
        self.assertEqual(self.run_tool("undo", self.out, "--apply", running=lambda: ["bannerlord.exe"])[0], 2)
        self.assertEqual(self.state(), "new")

    def test_a_live_file_changed_or_gone_since_relevel_is_refused(self):
        for k in (0, 1):
            for what in ("changed", "gone"):
                with self.subTest(file=self.live[k].name, what=what):
                    self.live[k].write_bytes(b"a later Kit save") if what == "changed" else self.live[k].unlink()
                    code, log = self.run_tool("install", self.out, "--apply")
                    self.assertEqual(code, 1)
                    self.assertIn("is not the file the pair was built from", log)
                    self.assertFalse((self.root / "backups").exists())
                    self.live[k].write_bytes(self.old[k])

    def test_a_staged_file_changed_since_relevel_is_refused(self):
        for k in (0, 1):
            with self.subTest(self.staged[k].name):
                self.staged[k].write_bytes(b"x")
                self.assertEqual(self.run_tool("install", self.out)[0], 1)
                self.assertEqual(self.run_tool("install", self.out, "--apply")[0], 1)
                self.assertEqual((self.state(), (self.root / "backups").exists()), ("old", False))
                self.staged[k].write_bytes(self.new[k])

    def test_undo_refuses_a_live_file_of_a_later_change_and_a_damaged_backup(self):
        self.run_tool("install", self.out, "--apply")
        self.live[1].write_bytes(b"a later Kit save")
        code, log = self.run_tool("undo", self.out, "--apply")
        self.assertEqual((code, self.live[0].read_bytes(), self.live[1].read_bytes()), (1, self.new[0], b"a later Kit save"))
        self.assertIn("neither the old nor the new file", log)
        self.live[1].write_bytes(self.new[1])
        (self.backup() / REL).write_bytes(b"x")
        code, log = self.run_tool("undo", self.out, "--apply")
        self.assertEqual((code, self.state()), (1, "new"))
        self.assertIn("missing or changed", log)

    def test_a_copy_that_stops_half_way_puts_the_old_pair_back(self):
        real, calls = os.replace, []

        def second_fails(a, b):
            calls.append(b)
            if len(calls) == 2:
                raise PermissionError("in use")
            real(a, b)
        with mock.patch.object(tml.os, "replace", second_fails):
            code, log = self.run_tool("install", self.out, "--apply")
        self.assertEqual((code, self.state(), calls), (1, "old", [self.live[0], self.live[1], self.live[0]]), log)
        self.assertIn("in use", log)

    def test_a_copy_that_cannot_replace_a_live_file_leaves_nothing_beside_it(self):
        with mock.patch.object(tml.os, "replace", side_effect=PermissionError("in use")):
            self.assertEqual(self.run_tool("install", self.out, "--apply")[0], 1)
        self.assertEqual(self.state(), "old")               # `state` looks for a left .tmp file

    def test_undo_repairs_a_pair_with_one_new_and_one_old_file(self):
        self.run_tool("install", self.out, "--apply")
        self.live[0].write_bytes(self.old[0])
        self.assertIn("undo when an earlier copy stopped", self.run_tool("install", self.out, "--apply")[1])
        self.assertEqual(self.run_tool("undo", self.out, "--apply")[0], 0)
        self.assertEqual(self.state(), "old")

    def test_a_folder_that_relevel_did_not_write_is_refused(self):
        folder = self.root / "other"
        folder.mkdir()
        for text in (None, "{", "[]", '{"module": "x", "files": []}'):
            if text is not None:
                (folder / "stage.json").write_text(text, encoding="utf-8")
            for command in ("install", "undo"):
                with self.subTest(command=command, text=text):
                    code, log = self.run_tool(command, folder, "--apply")
                    self.assertEqual(code, 1)
                    self.assertIn("is not a folder that relevel wrote", log)

    def test_undo_whose_second_replace_fails_leaves_a_drawing_pair_and_a_second_undo_finishes(self):
        self.assertEqual(self.run_tool("install", self.out, "--apply")[0], 0)
        real, calls = os.replace, []

        def second_fails(a, b):
            calls.append(b)
            if len(calls) == 2:
                raise PermissionError("in use")
            real(a, b)
        with mock.patch.object(tml.os, "replace", second_fails):
            code, log = self.run_tool("undo", self.out, "--apply")
        self.assertEqual((code, calls), (1, [self.live[1], self.live[0]]), log)
        self.assertNotIn("refusing", log)
        self.assertIn("half done", log)
        self.assertIn(str(self.backup()), log)
        self.assertIn(f'undo "{self.backup()}" --apply', log)
        self.assertEqual(self.state(), "mixed")
        self.assertEqual(twm.verify_outputs(self.live[0], self.live[1]), [])
        code, log = self.run_tool("undo", self.out, "--apply")
        self.assertEqual((code, self.state()), (0, "old"), log)

    def test_a_rollback_that_fails_names_the_backup_and_undo_and_does_not_say_refusing(self):
        real, calls = os.replace, []

        def after_first_fails(a, b):
            calls.append(b)
            if len(calls) >= 2:
                raise PermissionError("locked")
            real(a, b)
        with mock.patch.object(tml.os, "replace", after_first_fails):
            code, log = self.run_tool("install", self.out, "--apply")
        self.assertEqual((code, self.state()), (1, "mixed"), log)
        self.assertNotIn("refusing", log)
        self.assertIn("half done", log)
        self.assertIn(str(self.backup()), log)
        self.assertIn(f'undo "{self.backup()}" --apply', log)
        self.assertEqual(twm.verify_outputs(self.live[0], self.live[1]), [])

    def test_two_modules_with_the_same_new_package_keep_separate_backups(self):
        mod2 = self.root / "Beasts2"
        shutil.copytree(self.module, mod2)
        out2 = self.root / "stage2"
        self.assertEqual(self.relevel(package=mod2 / REL, out=out2)[0], 0)
        self.assertEqual((self.out / REL).read_bytes(), (out2 / REL).read_bytes())
        self.assertEqual(self.run_tool("install", self.out, "--apply")[0], 0)
        self.assertEqual(self.run_tool("install", out2, "--apply")[0], 0)
        backups = sorted((self.root / "backups").iterdir())
        self.assertEqual(len(backups), 2)
        moved = self.root / "moved_backup"
        shutil.move(str(backups[0]), str(moved))
        self.assertEqual(self.run_tool("undo", moved, "--apply")[0], 0)

    def test_install_refuses_an_existing_backup_of_another_operation(self):
        self.assertEqual(self.run_tool("install", self.out, "--apply")[0], 0)
        self.assertEqual(self.run_tool("undo", self.out, "--apply")[0], 0)
        other = self.root / "stage_other"
        self.assertEqual(self.relevel(levels="0,2:1", out=other)[0], 0)
        code, log = self.run_tool("install", other, "--apply")
        self.assertEqual((code, self.state()), (1, "old"), log)
        self.assertIn("another operation", log)

    def test_a_manifest_with_one_entry_or_bad_fields_is_refused(self):
        good = json.loads((self.out / "stage.json").read_text(encoding="utf-8"))
        bad_cases = [
            dict(good, files=good["files"][:1]),
            dict(good, files=[dict(good["files"][0], path="../escape.tpac"), good["files"][1]]),
            dict(good, files=[dict(good["files"][0], path="C:/Assets/a.tpac"), good["files"][1]]),
            dict(good, files=[dict(good["files"][0], path="Assets/beast/tower_geo.txt"), good["files"][1]]),
            dict(good, files=[good["files"][0], dict(good["files"][1], path="RuntimeDataCache/00000000-0000-0000-0000-000000000000.txt")]),
            dict(good, files=[dict(good["files"][0], old="not-a-hash"), good["files"][1]]),
            dict(good, files=[good["files"][0], dict(good["files"][1], new="a" * 63)]),
        ]
        for i, bad in enumerate(bad_cases):
            folder = self.root / f"bad_stage_{i}"
            folder.mkdir()
            (folder / "stage.json").write_text(json.dumps(bad), encoding="utf-8")
            for command in ("install", "undo"):
                with self.subTest(i=i, command=command):
                    code, log = self.run_tool(command, folder, "--apply")
                    self.assertEqual(code, 1, log)
                    self.assertIn("refusing", log)
        wrong_rdc = "RuntimeDataCache/00000000-0000-0000-0000-000000000000.rdc"
        other_guid = self.root / "wrong_guid_stage"
        shutil.copytree(self.out, other_guid)
        shutil.copy2(other_guid / good["files"][1]["path"], other_guid / wrong_rdc)
        shutil.copy2(self.live[1], self.module / wrong_rdc)
        bad_guid = dict(good, files=[good["files"][0], dict(good["files"][1], path=wrong_rdc)])
        (other_guid / "stage.json").write_text(json.dumps(bad_guid), encoding="utf-8")
        code, log = self.run_tool("install", other_guid, "--apply")
        self.assertEqual((code, self.state()), (1, "old"), log)
        self.assertIn("is not the cache file of", log)

    def test_install_refuses_an_rtemp_beside_the_cache_file(self):
        Path(str(self.live[1]) + ".rtemp").write_bytes(b"kit")
        code, log = self.run_tool("install", self.out, "--apply")
        self.assertEqual((code, self.state(), (self.root / "backups").exists()), (1, "old", False), log)
        self.assertIn(".rtemp", log)


class CheckTests(Case):
    ROW = {"module": "Beasts", "package": REL, "metamesh": "tower", "levels": [0, 1, 2, 3], "max_triangles": 160}

    def assert_check(self, code, text, *rows, installed=False, content=None):
        path = self.root / "list.json"
        path.write_text(json.dumps(list(rows or (self.ROW,))) if content is None else content, encoding="utf-8")
        with mock.patch.dict(os.environ, {"BANNERLORD_GAME_MODULES": str(self.root)}):
            got, log = self.run_tool("check", *(() if installed else ("--module", self.module)), list_path=path)
        self.assertEqual(got, code, log)
        self.assertIn(text, log)

    def test_a_listed_model_in_order_passes_in_the_installed_module_and_in_a_named_folder(self):
        self.assert_check(0, "models=1 with-faults=0 not-judged=0")
        self.assert_check(0, "models=1 with-faults=0 not-judged=0", installed=True)

    def test_one_triangle_over_the_limit_is_a_fault_and_only_level_0_counts(self):
        self.assertEqual(sum(s.triangles for s in tml.submeshes(load(self.module)[1])), 300)
        self.assert_check(1, "160 triangles at level 0, the list allows 159", dict(self.ROW, max_triangles=159))

    def test_a_lost_level_and_an_extra_level_are_faults(self):
        self.assert_check(1, "levels [0, 1, 2, 3], the list says [0, 1, 2, 3, 4]", dict(self.ROW, levels=[0, 1, 2, 3, 4]))
        self.assert_check(1, "levels [0, 1, 2, 3], the list says [0, 2, 3]", dict(self.ROW, levels=[0, 2, 3]))

    def test_the_old_package_fails_and_the_new_pair_passes_in_its_stage_and_in_the_module(self):
        row = dict(self.ROW, levels=[0, 2, 3], max_triangles=80)
        self.relevel()
        self.assert_check(1, "160 triangles at level 0", row)
        with mock.patch.object(self, "module", self.out):
            self.assert_check(0, "with-faults=0", row)
        self.run_tool("install", self.out, "--apply")
        self.assert_check(0, "with-faults=0", row)

    def test_a_metamesh_that_is_gone_is_a_fault(self):
        self.assert_check(1, "0 metameshes of this name", dict(self.ROW, metamesh="towe"))

    def test_an_edit_segment_with_no_row_or_a_stale_row_is_a_fault_in_each_metamesh_of_the_package(self):
        pkg, _, cache = load(self.module)
        good = cache.read_bytes()
        rows = rdc.read(good)
        for name in ("tower", "other"):
            with self.subTest(name):
                lost = tml.submeshes(metamesh(pkg, name))[3].guid
                cache.write_bytes(rdc.pack([r for r in rows if r.data_id != lost]))
                self.assert_check(1, f"NO-STREAM {name}")
                cache.write_bytes(rdc.pack([rdc.Entry(r.owner, r.data_id, r.type_guid, r.raw_size, r.stored, r.version,
                                                      b"\1" * 64 if r.data_id == lost else r.hashes, r.packed) for r in rows]))
                self.assert_check(1, f"STALE {name}")
        cache.unlink()
        self.assert_check(1, "no cache file")

    def test_what_cannot_be_judged_is_not_run_and_never_a_pass(self):
        self.assert_check(2, "the module is not installed", dict(self.ROW, module="Absent"), installed=True)
        self.assert_check(2, "no such package", dict(self.ROW, package="Assets/absent_geo.tpac"))
        cache = load(self.module)[2]
        good = cache.read_bytes()
        cache.write_bytes(good[:40])
        self.assert_check(2, "NOT RUN")
        cache.write_bytes(good)
        damage(self.module, record=lambda b: b + b"\0")
        self.assert_check(2, "a record layout this tool does not know")
        (self.module / REL).write_bytes(b"not a tpac")
        self.assert_check(2, "not a tpac")

    def test_a_fault_wins_over_a_row_that_could_not_be_judged(self):
        absent = dict(self.ROW, package="Assets/absent_geo.tpac")
        self.assert_check(1, "models=3 with-faults=1 not-judged=1", self.ROW, dict(self.ROW, max_triangles=1), absent)
        self.assert_check(2, "models=2 with-faults=0 not-judged=1", self.ROW, absent)

    def test_a_list_that_is_empty_absent_or_bad_is_not_run(self):
        rows = [
            {k: v for k, v in self.ROW.items() if k != "max_triangles"},
            dict(self.ROW, max_triangles="160"),
            dict(self.ROW, max_triangles=0),
            dict(self.ROW, max_triangles=-1),
            dict(self.ROW, max_triangles=True),
            dict(self.ROW, levels=[]),
            dict(self.ROW, levels=[1, 2]),
            dict(self.ROW, levels=[0, 2, 2]),
            dict(self.ROW, levels=[0, 2, 1]),
            dict(self.ROW, levels=["0"]),
            dict(self.ROW, levels=3),
            dict(self.ROW, module=""),
            dict(self.ROW, module=1),
            dict(self.ROW, package=""),
            dict(self.ROW, package="../escape.tpac"),
            dict(self.ROW, package="C:/Assets/a.tpac"),
            dict(self.ROW, metamesh=""),
            dict(self.ROW, metamesh=None),
            dict(self.ROW, max_triangle=1),
        ]
        for content in ("[]", "{}", "{", "[1]", json.dumps([list(self.ROW)]), *(json.dumps([r]) for r in rows)):
            with self.subTest(content):
                self.assert_check(2, "NOT RUN", content=content)
        self.assertEqual(self.run_tool("check", "--module", self.module, list_path=self.root / "absent.json")[0], 2)

    def test_the_repos_list_holds_the_mumak_platform(self):
        self.assertIn({"module": "LOTRLOME_Armory", "package": "Assets/creature/mumakil/sk_mumakil_harad_01_geo.tpac",
                       "metamesh": "sk_mumakil_platform_a1", "levels": [0, 2, 3, 4, 5], "max_triangles": 221119}, tml._read_list(tml.LIST))

    def test_a_package_cut_by_one_byte_is_a_fault(self):
        path = self.module / REL
        path.write_bytes(path.read_bytes()[:-1])
        self.assert_check(1, "before the end of its segments")

    def test_check_on_a_stage_folder_judges_only_its_packages_rows(self):
        self.relevel()
        row = dict(self.ROW, levels=[0, 2, 3], max_triangles=80)
        other = dict(self.ROW, package="Assets/other/ship_geo.tpac", metamesh="ship")
        with mock.patch.object(self, "module", self.out):
            self.assert_check(0, "models=1 with-faults=0 not-judged=0", row, other)
            self.assert_check(2, "NOT RUN", other)

    def test_check_runs_without_lz4_or_xxhash_installed(self):
        list_path = self.root / "list.json"
        list_path.write_text(json.dumps([self.ROW]), encoding="utf-8")
        code = (
            "import sys\n"
            "from pathlib import Path\n"
            "class Block:\n"
            "    def find_spec(self, name, path=None, target=None):\n"
            "        if name in ('lz4', 'xxhash') or name.startswith('lz4.'):\n"
            "            raise ModuleNotFoundError(name)\n"
            "sys.meta_path.insert(0, Block())\n"
            f"sys.path.insert(0, {TOOLS!r})\n"
            "import tpac_mesh_levels as tml\n"
            f"sys.exit(tml.main(['check', '--module', {str(self.module)!r}], list_path=Path({str(list_path)!r})))\n"
        )
        done = subprocess.run([sys.executable, "-c", code], capture_output=True, text=True)
        self.assertEqual(done.returncode, 0, done.stdout + done.stderr)
        self.assertIn("models=1 with-faults=0 not-judged=0", done.stdout)


class ConstantTests(unittest.TestCase):
    def test_the_record_constants_are_those_of_the_vendored_writer(self):
        self.assertEqual((tml.NAMES_TYPE, tml.PARAMS), (writer.SUBMESH_NAMES, len(writer.SUB_PARAMS) + 1))


if __name__ == "__main__":
    unittest.main()
