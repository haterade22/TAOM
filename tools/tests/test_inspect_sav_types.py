"""Tests for tools/inspect_sav.py --types: the table of what a save holds, on small files this test builds.

The layout is the engine's own (v1.5.7): GameData.Write for the sections, SaveContext.WriteHeaders for the header, ObjectSaveData and
ContainerSaveData.SaveHeaderDataTo for its entries, and TypeSaveId, GenericSaveId and ContainerSaveId.WriteTo for the type ids.
Run: python -m unittest tools.tests.test_inspect_sav_types
"""
import contextlib
import io
import json
import struct
import sys
import tempfile
import unittest
import zlib
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

import inspect_sav  # noqa: E402

STANCE_LINK, HERO, UNKNOWN = 330188, 330048, 999999999


def type_id(number):
    return struct.pack("<bi", 0, number)


def generic_id(number, *arguments):
    return b"\x01" + type_id(number) + bytes([len(arguments)]) + b"".join(arguments)


def container_id(kind, *arguments):
    return bytes([2, kind]) + b"".join(arguments)


DICT_LONG_INT = container_id(2, type_id(30009), type_id(30001))


def int3(value):
    return struct.pack("<i", value)[:3]


def build_region(objects, containers, strings=b"text", config=None):
    """objects: [(type id bytes, member count, data bytes)], containers: [(type id bytes, kind, element count, data bytes)]."""
    total = len(objects) + len(containers)
    header = struct.pack("<i", total)
    for i in range(total):
        header += int3(-1) + int3(i) + int3(i) + (b"\x01" if i < len(objects) else b"\x03")
    header += struct.pack("<i", total + 1)
    for i, (sid, members, _) in enumerate(objects):
        payload = sid + struct.pack("<hh", members, 0)
        header += int3(i) + int3(-1) + b"\x08" + struct.pack("<h", len(payload)) + payload
    for i, (sid, kind, count, _) in enumerate(containers):
        payload = sid + struct.pack("<bi", kind, count)
        header += int3(len(objects) + i) + int3(-1) + b"\x09" + struct.pack("<h", len(payload)) + payload
    header += int3(-1) + int3(-1) + b"\x07" + struct.pack("<hiii", 12, *(config or (len(objects), 1, len(containers))))
    region = struct.pack("<i", len(header)) + header
    for blocks in ([o[2] for o in objects], [c[3] for c in containers]):
        region += struct.pack("<i", len(blocks)) + b"".join(struct.pack("<i", len(b)) + b for b in blocks)
    return region + struct.pack("<i", len(strings)) + strings, len(header)


def save_bytes(region, **meta):
    text = json.dumps({"List": dict({"ApplicationVersion": "v1.5.7.1", "DayLong": "3.5"}, **meta)}).encode("utf-8")
    deflate = zlib.compressobj(9, zlib.DEFLATED, -15)
    return struct.pack("<i", len(text)) + text + deflate.compress(region) + deflate.flush()


OBJECTS = [(type_id(STANCE_LINK), 17, b"a" * 300), (type_id(STANCE_LINK), 17, b"b" * 310), (type_id(HERO), 5, b"c" * 40),
           (generic_id(10040, type_id(10039)), 1, b"d" * 7), (type_id(UNKNOWN), 0, b"")]
CONTAINERS = [(DICT_LONG_INT, 2, 11, b"e" * 500), (DICT_LONG_INT, 2, 4, b"f" * 100), (container_id(3, type_id(330030)), 3, 6, b"g" * 60)]


class TypeTableTests(unittest.TestCase):
    def setUp(self):
        self.region, self.header = build_region(OBJECTS, CONTAINERS)

    def run_tool(self, data, *flags):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "tiny.sav"
            path.write_bytes(data)
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                code = inspect_sav.main([str(path), *flags])
            return code, out.getvalue()

    def test_counts_bytes_and_elements_are_grouped_by_type(self):
        table = inspect_sav.read_types(self.region)
        self.assertEqual({"330188": (2, 610), "330048": (1, 40), "10040<10039>": (1, 7), "999999999": (1, 0)},
                         {row.type_id: (row.count, row.size) for row in table.objects})
        self.assertEqual({"Dictionary<30009,30001>": (2, 15, 600), "Array<330030>": (1, 6, 60)},
                         {row.type_id: (row.count, row.elements, row.size) for row in table.containers})
        self.assertEqual([], table.problems)

    def test_rows_are_largest_first(self):
        table = inspect_sav.read_types(self.region)
        self.assertEqual([610, 40, 7, 0], [row.size for row in table.objects])

    def test_a_good_file_prints_names_shares_and_totals_and_exits_0(self):
        sizes = f"h={self.header} obj=657 ctr=660 str=4"
        code, out = self.run_tool(save_bytes(self.region, SavePredictedSizes=sizes), "--types")
        self.assertEqual(0, code, out)
        self.assertRegex(out, r"(?m)^ +2 +0\.00 +46\.3%  StanceLink$")  # 610 of 1317 bytes
        self.assertRegex(out, r"(?m)^ +2 +15 +0\.00 +45\.6%  Dictionary<long,int>$")
        self.assertRegex(out, r"PropertyOwner<SkillObject>")
        self.assertRegex(out, r"(?m)  999999999$")  # an unknown id prints as its number
        self.assertIn("5 objects", out)
        self.assertIn("Check: OK", out)

    def test_rows_past_the_limit_are_one_line_with_their_sum(self):
        code, out = self.run_tool(save_bytes(self.region), "--types", "--rows", "1")
        self.assertEqual(0, code, out)
        self.assertRegex(out, r"(?m)^ +3 +0\.00 +3\.6%  \(3 smaller types\)$")  # 47 of 1317 bytes
        self.assertNotIn("Hero", out)

    def test_without_the_flag_there_is_no_table(self):
        code, out = self.run_tool(save_bytes(self.region))
        self.assertEqual(0, code)
        self.assertNotIn("StanceLink", out)

    def test_a_file_whose_header_count_differs_exits_1(self):
        region, _ = build_region(OBJECTS, CONTAINERS, config=(4, 1, 3))
        code, out = self.run_tool(save_bytes(region), "--types")
        self.assertEqual(1, code)
        self.assertIn("header says 4 objects", out)

    def test_a_file_whose_container_count_differs_exits_1(self):
        region, _ = build_region(OBJECTS, CONTAINERS, config=(5, 1, 2))
        code, out = self.run_tool(save_bytes(region), "--types")
        self.assertEqual(1, code)
        self.assertIn("header says 2 containers", out)

    def test_each_size_the_engine_recorded_is_compared(self):
        good = {"h": self.header, "obj": 657, "ctr": 660, "str": 4}
        for key in good:
            sizes = " ".join(f"{k}={v + (k == key)}" for k, v in good.items())
            code, out = self.run_tool(save_bytes(self.region, SavePredictedSizes=sizes), "--types")
            self.assertEqual(1, code, key)
            self.assertIn(f"the engine recorded {key}={good[key] + 1}, the file has {key}={good[key]}", out)

    def test_bytes_after_the_last_section_exit_1(self):
        code, out = self.run_tool(save_bytes(self.region + b"x"), "--types")
        self.assertEqual(1, code)
        self.assertIn("1 byte(s) after", out)

    def test_an_entry_of_the_wrong_kind_exits_1(self):
        # The first entry says it is a container: the header order no longer matches the data sections.
        first_entry = 4 + 4 + 10 * (len(OBJECTS) + len(CONTAINERS)) + 4
        region = bytearray(self.region)
        region[first_entry + 6] = 9
        code, out = self.run_tool(save_bytes(bytes(region)), "--types")
        self.assertEqual(1, code)
        self.assertIn("entry 0", out)

    def test_a_region_cut_short_exits_1(self):
        code, out = self.run_tool(save_bytes(self.region[:-200]), "--types")
        self.assertEqual(1, code)
        self.assertIn("Check: FAILED", out)

    def test_an_empty_save_region_is_not_a_pass(self):
        code, out = self.run_tool(save_bytes(b""), "--types")
        self.assertEqual(1, code)
        self.assertIn("Check: FAILED", out)

    def test_a_truncated_deflate_stream_exits_1(self):
        code, out = self.run_tool(save_bytes(self.region)[:-10], "--types")
        self.assertEqual(1, code)
        self.assertIn("Check: FAILED", out)

    def test_bytes_after_the_compressed_stream_exit_1(self):
        code, out = self.run_tool(save_bytes(self.region) + b"xy", "--types")
        self.assertEqual(1, code)
        self.assertIn("Check: FAILED", out)
        self.assertIn("2 byte(s) after the compressed stream", out)

    def test_negative_section_counts_are_refused(self):
        for counts in ((-1, 0), (0, -2)):
            region = struct.pack("<i", 4) + b"\x00" * 4 + struct.pack("<iii", counts[0], counts[1], 0)
            code, out = self.run_tool(save_bytes(region), "--types")
            self.assertEqual(1, code, counts)
            self.assertIn("Check: FAILED", out)
            self.assertIn("negative", out)
            vcode, vout = self.run_tool(save_bytes(region), "--verify")
            self.assertEqual(2, vcode, counts)
            self.assertIn("CORRUPT", vout)
            self.assertIn("negative", vout)

    def test_negative_folder_count_is_refused(self):
        region = bytearray(self.region)
        struct.pack_into("<i", region, 4, -1)
        code, out = self.run_tool(save_bytes(bytes(region)), "--types")
        self.assertEqual(1, code)
        self.assertIn("Check: FAILED", out)
        self.assertIn("negative", out)

    def test_negative_entry_length_is_refused(self):
        first_entry = 4 + 4 + 10 * (len(OBJECTS) + len(CONTAINERS)) + 4
        region = bytearray(self.region)
        struct.pack_into("<h", region, first_entry + 7, -9)
        code, out = self.run_tool(save_bytes(bytes(region)), "--types")
        self.assertEqual(1, code)
        self.assertIn("Check: FAILED", out)
        self.assertIn("negative", out)

        config_region = bytearray(self.region)
        struct.pack_into("<h", config_region, 4 + self.header - 14, -1)
        code, out = self.run_tool(save_bytes(bytes(config_region)), "--types")
        self.assertEqual(1, code)
        self.assertIn("Check: FAILED", out)
        self.assertIn("negative", out)

    def test_rows_below_one_is_refused(self):
        for bad in ("0", "-1"):
            err = io.StringIO()
            with tempfile.TemporaryDirectory() as folder:
                path = Path(folder) / "tiny.sav"
                path.write_bytes(save_bytes(self.region))
                with contextlib.redirect_stderr(err):
                    with self.assertRaises(SystemExit) as cm:
                        inspect_sav.main([str(path), "--types", "--rows", bad])
            self.assertEqual(2, cm.exception.code, bad)
            self.assertIn("--rows", err.getvalue())


class TypeNameTests(unittest.TestCase):
    def test_definer_source_gives_base_plus_local_ids(self):
        source = """public sealed class D : SaveableTypeDefiner {
            private const int SaveBaseId = 1_000;
            public D() : base(SaveBaseId) { }
            protected override void DefineClassTypes() {
                // AddClassDefinition(typeof(Commented), 9);
                AddClassDefinition(typeof(Thing.Inner), 101);
                AddClassDefinition(typeof(Pair<, >), 103, x);
                AddEnumDefinition(typeof(Kind), 102); } }"""
        self.assertEqual({1101: "Thing.Inner", 1102: "Kind", 1103: "Pair"}, inspect_sav.definer_names(source))

    def test_every_taom_definer_is_read(self):
        names = inspect_sav.taom_type_names()
        root = Path(inspect_sav.__file__).resolve().parent.parent / "Main"
        definers = [p for p in root.rglob("*.cs") if ": SaveableTypeDefiner" in p.read_text(encoding="utf-8-sig")]
        self.assertGreater(len(definers), 5)
        for path in definers:
            found = inspect_sav.definer_names(path.read_text(encoding="utf-8-sig"))
            self.assertTrue(found, path.name)
            self.assertLessEqual(found.items(), names.items(), path.name)
        self.assertIn("SupplyOrder", names.values())

    def test_the_engine_table_holds_the_types_the_decision_rests_on(self):
        names = inspect_sav.engine_type_names()
        self.assertEqual(["StanceLink", "Hero", "int", "long"], [names[i] for i in (330188, 330048, 30001, 30009)])

    def test_write_names_writes_explicit_output_with_pinned_version(self):
        source = """public sealed class D : SaveableTypeDefiner {
            public D() : base(1000) { }
            protected override void DefineClassTypes() { AddClassDefinition(typeof(Thing), 5); } }"""
        pinned = (Path(inspect_sav.__file__).resolve().parent.parent / ".claude" / "pinned-game-version.txt").read_text(encoding="utf-8-sig").strip()
        with tempfile.TemporaryDirectory() as folder:
            src = Path(folder) / "FakeDefiner.cs"
            src.write_text(source, encoding="utf-8")
            out_file = Path(folder) / "names.json"
            stdout = io.StringIO()
            with contextlib.redirect_stdout(stdout):
                code = inspect_sav.main(["--write-names", str(out_file), str(src)])
            self.assertEqual(0, code, stdout.getvalue())
            payload = json.loads(out_file.read_text(encoding="utf-8"))
            self.assertIn(f"({pinned})", payload["source"])
            self.assertEqual({"1005": "Thing"}, payload["types"])

    def test_write_names_refuses_to_write_when_no_names_found(self):
        with tempfile.TemporaryDirectory() as folder:
            src = Path(folder) / "Empty.cs"
            src.write_text("public class NotADefiner {}", encoding="utf-8")
            out_file = Path(folder) / "names.json"
            stdout = io.StringIO()
            with contextlib.redirect_stdout(stdout):
                code = inspect_sav.main(["--write-names", str(out_file), str(src)])
            self.assertEqual(1, code, stdout.getvalue())
            self.assertFalse(out_file.exists())

            out_file.write_text("keep", encoding="utf-8")
            stdout = io.StringIO()
            with contextlib.redirect_stdout(stdout):
                code = inspect_sav.main(["--write-names", str(out_file), str(src)])
            self.assertEqual(1, code, stdout.getvalue())
            self.assertEqual("keep", out_file.read_text(encoding="utf-8"))

    def test_write_names_without_input_files_is_refused(self):
        with tempfile.TemporaryDirectory() as folder:
            out_file = Path(folder) / "names.json"
            err = io.StringIO()
            with contextlib.redirect_stderr(err):
                with self.assertRaises(SystemExit) as cm:
                    inspect_sav.main(["--write-names", str(out_file)])
            self.assertEqual(2, cm.exception.code)
            self.assertFalse(out_file.exists())


if __name__ == "__main__":
    unittest.main()
