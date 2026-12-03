#!/usr/bin/env python3
"""Tests for tools/generate_fort_values.py: the table rows, the text and the drift check.

Run:  python -m unittest tools.tests.test_generate_fort_values
"""
import importlib.util
import contextlib
import io
import json
import math
import os
import shutil
import tempfile
import unittest
from unittest import mock

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
spec = importlib.util.spec_from_file_location("generate_fort_values", os.path.join(TOOLS, "generate_fort_values.py"))
gfv = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gfv)

ROWS = [{"id": "town_B", "kingdom": "empire_w", "tier": "crown", "econ_index": 1.23456},
        {"id": "castle_A", "kingdom": "vlandia", "tier": "standard", "econ_index": 0.7}]


class TableTests(unittest.TestCase):
    def test_rows_are_sorted_and_hold_home_tier_and_production(self):
        self.assertEqual(gfv.build_table(ROWS), {
            "castle_A": {"home": "vlandia", "tier": "standard", "production": 0.7},
            "town_B": {"home": "empire_w", "tier": "crown", "production": 1.23}})
        self.assertEqual(list(gfv.build_table(ROWS)), ["castle_A", "town_B"])

    def test_text_has_one_line_per_fort_and_parses_back(self):
        table = gfv.build_table(ROWS)
        text = gfv.render(table)
        self.assertEqual(json.loads(text)["forts"], table)
        self.assertEqual(sum('"home"' in line for line in text.splitlines()), 2)


class DriftTests(unittest.TestCase):
    def test_equal_tables_have_no_drift(self):
        table = gfv.build_table(ROWS)
        self.assertEqual(gfv.drift(table, table), [])

    def test_a_small_production_change_is_no_drift(self):
        old, new = gfv.build_table(ROWS), gfv.build_table(ROWS)
        new["castle_A"]["production"] += gfv.PRODUCTION_TOLERANCE * 0.9
        self.assertEqual(gfv.drift(old, new), [])
        new["castle_A"]["production"] += gfv.PRODUCTION_TOLERANCE
        self.assertEqual(len(gfv.drift(old, new)), 1)

    def test_a_missing_fort_a_new_fort_and_a_changed_home_or_tier_are_drift(self):
        old, new = gfv.build_table(ROWS), gfv.build_table(ROWS)
        new["town_C"] = new.pop("castle_A")
        new["town_B"]["tier"] = "key"
        self.assertEqual(sorted(line.split(":")[0] for line in gfv.drift(old, new)), ["castle_A", "town_B", "town_C"])

    def test_a_production_that_is_not_a_number_is_drift(self):
        old, new = gfv.build_table(ROWS), gfv.build_table(ROWS)
        old["castle_A"]["production"] = math.nan
        self.assertEqual([line.split(":")[0] for line in gfv.drift(old, new)], ["castle_A"])


BROKEN_TABLES = {
    "broken json": '{"forts": {"town_B": ',
    "empty file": "",
    "no forts key": '{"generatedBy": "x"}',
    "forts is a list": '{"forts": []}',
    "a row that is not an object": '{"forts": {"town_B": 5}}',
    "a production that is text": '{"forts": {"town_B": {"home": "empire_w", "tier": "crown", "production": "high"}}}',
    "a production that is NaN": '{"forts": {"town_B": {"home": "empire_w", "tier": "crown", "production": NaN}}}',
    "a production that is infinite": '{"forts": {"town_B": {"home": "empire_w", "tier": "crown", "production": Infinity}}}',
}


class FakeLiveTests(unittest.TestCase):
    """main with the live data replaced: one table of two forts."""

    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.out = os.path.join(folder.name, "fort_values.json")
        ctx = {"forts": {}, "prods": {}, "items": {}}
        for patch in (mock.patch.object(gfv, "OUT", self.out), mock.patch.object(gfv.sv, "missing_live_data", return_value=[]),
                      mock.patch.object(gfv.sv, "load_context", return_value=ctx),
                      mock.patch.object(gfv.sv, "analyse", return_value={"rows": ROWS})):
            patch.start()
            self.addCleanup(patch.stop)

    def run_main(self, *argv):
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = gfv.main(list(argv))
        return code, out.getvalue(), err.getvalue()

    def write(self, text):
        with open(self.out, "w", encoding="utf-8", newline="\n") as f:
            f.write(text)

    def read(self):
        with open(self.out, encoding="utf-8") as f:
            return f.read()

    def test_check_exits_1_on_a_drifted_table(self):
        table = gfv.build_table(ROWS)
        table["town_B"]["tier"] = "key"
        self.write(gfv.render(table))
        code, out, _ = self.run_main("--check")
        self.assertEqual(code, 1)
        self.assertIn("town_B: tier key -> crown", out)

    def test_check_exits_0_on_the_same_table(self):
        self.write(gfv.render(gfv.build_table(ROWS)))
        self.assertEqual(self.run_main("--check")[0], 0)

    def test_the_dry_run_writes_nothing(self):
        stale = gfv.render({"town_B": {"home": "vlandia", "tier": "key", "production": 1.0}})
        self.write(stale)
        self.assertEqual(self.run_main()[0], 0)
        self.assertEqual(self.read(), stale)
        os.remove(self.out)
        self.assertEqual(self.run_main()[0], 0)
        self.assertFalse(os.path.exists(self.out))

    def test_a_broken_table_fails_the_check_with_the_reason(self):
        for state, text in BROKEN_TABLES.items():
            with self.subTest(state):
                self.write(text)
                code, out, _ = self.run_main("--check")
                self.assertEqual(code, 1)
                self.assertIn("fort_values.json is unreadable, run --apply", out)
                self.assertEqual(self.read(), text)

    def test_apply_repairs_a_broken_table(self):
        for state, text in BROKEN_TABLES.items():
            with self.subTest(state):
                self.write(text)
                self.assertEqual(self.run_main("--apply")[0], 0)
                self.assertEqual(self.read(), gfv.render(gfv.build_table(ROWS)))

    def test_a_data_gap_exits_2_before_any_compare_or_write(self):
        ctx = {"forts": {"town_B": {"villages": [{"type": "iron_mine"}]}}, "prods": {}, "items": {}}
        stale = gfv.render({"town_B": {"home": "vlandia", "tier": "key", "production": 1.0}})
        for flag in ("--check", "--apply"):
            with self.subTest(flag), mock.patch.object(gfv.sv, "load_context", return_value=ctx):
                self.write(stale)
                code, out, err = self.run_main(flag)
                self.assertEqual(code, 2)
                self.assertIn("ERROR: ", err)
                self.assertIn("iron_mine", err)
                self.assertEqual(self.read(), stale)
                self.assertEqual(out, "")

    def test_missing_data_is_one_error_line(self):
        with mock.patch.object(gfv.sv, "missing_live_data", return_value=["a", "b", "c"]):
            code, out, err = self.run_main("--check")
        self.assertEqual((code, err), (2, "ERROR: not on this machine: a; b; c\n"))


class DataTests(unittest.TestCase):
    def test_a_machine_without_the_live_data_exits_2_and_names_what_is_missing(self):
        err = io.StringIO()
        with mock.patch.object(gfv.sv, "missing_live_data", return_value=["somewhere/spcultures.xslt"]), contextlib.redirect_stderr(err):
            self.assertEqual(gfv.main(["--check"]), 2)
        self.assertIn("spcultures.xslt", err.getvalue())


@unittest.skipUnless(gfv.sv.live_data_present(), "needs the live TAOM_Map, the engine dump, the checkout's clan and culture files and lxml")
class LiveTests(unittest.TestCase):
    def test_the_shipped_table_matches_the_live_map(self):
        self.assertEqual(gfv.main(["--check"]), 0)

    def copy_of_the_checkout_data(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        for name in ("spclans.xslt", "spcultures.xslt", "taom_spcultures.xml", os.path.join("characters", "clans.xml")):
            os.makedirs(os.path.dirname(os.path.join(folder.name, name)), exist_ok=True)
            shutil.copyfile(os.path.join(gfv.sv.MODULE_DATA, name), os.path.join(folder.name, name))
        return folder.name

    def run_check(self, taom_data):
        out = io.StringIO()
        with mock.patch.object(gfv.sv, "TAOM_DATA", taom_data), contextlib.redirect_stdout(out):
            return gfv.main(["--check"]), out.getvalue()

    def test_a_copy_of_the_checkout_files_passes_the_check(self):
        self.assertEqual(self.run_check(self.copy_of_the_checkout_data())[0], 0)

    def test_the_clan_file_of_the_checkout_decides_the_home_of_a_fort(self):
        folder = self.copy_of_the_checkout_data()
        path = os.path.join(folder, "characters", "clans.xml")
        with open(path, "rb") as f:
            data = f.read()
        marker = b'super_faction="Kingdom.empire_w"'
        self.assertIn(marker, data)
        with open(path, "wb") as f:
            f.write(data.replace(marker, b'super_faction="Kingdom.rivendell"', 1))
        code, out = self.run_check(folder)
        self.assertEqual(code, 1)
        self.assertIn("home empire_w -> rivendell", out)

    def test_the_culture_file_of_the_checkout_decides_the_goods_of_a_realm(self):
        folder = self.copy_of_the_checkout_data()
        path = os.path.join(folder, "taom_spcultures.xml")
        with open(path, "rb") as f:
            data = f.read()
        self.assertEqual(data.count(b'"taom_isengard_war_production"'), 1)
        with open(path, "wb") as f:
            f.write(data.replace(b'"taom_isengard_war_production"', b'"taom_isengard_smithing"'))
        code, out = self.run_check(folder)
        self.assertEqual(code, 1)
        self.assertIn("production ", out)

    def test_a_missing_production_type_is_a_gap_not_zero_goods(self):
        types = gfv.sv.load_village_types()
        del types["iron_mine"]
        err = io.StringIO()
        with mock.patch.object(gfv.sv, "load_village_types", return_value=types), contextlib.redirect_stderr(err):
            self.assertEqual(gfv.main(["--check"]), 2)
        self.assertIn("iron_mine", err.getvalue())


if __name__ == "__main__":
    unittest.main()
