#!/usr/bin/env python3
"""Tests for tools/check_troop_copy.py: the files that name a donor troop by id and not its copy.

Run:  python -m unittest tools.tests.test_check_troop_copy
"""
import contextlib
import io
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import check_troop_copy as ctc  # noqa: E402


class CheckTroopCopyTests(unittest.TestCase):
    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.addCleanup(self._dir.cleanup)
        self.root = Path(self._dir.name)

    def write(self, rel, text):
        path = self.root / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(text, encoding="utf-8")
        return path

    def gaps(self, donor="hill_troll", copy="mountain_troll"):
        return [(g.path.relative_to(self.root).as_posix(), g.lines) for g in ctc.find_gaps(self.root, donor, copy)]

    def test_a_file_that_names_the_donor_and_not_the_copy_is_a_gap_with_its_lines(self):
        self.write("Main/_Module/ModuleData/weights.xml", '<W id="other" />\n<W id="hill_troll" weight="4.0" />\n')
        self.assertEqual(self.gaps(), [("Main/_Module/ModuleData/weights.xml", [2])])

    def test_a_file_that_names_both_is_not_a_gap(self):
        self.write("Main/_Module/ModuleData/weights.xml", '<W id="hill_troll" />\n<W id="mountain_troll" />\n')
        self.assertEqual(self.gaps(), [])

    def test_the_id_is_matched_as_a_whole_token(self):
        # fow_hill_troll, hill_troll_a and as_hill_troll_warrior are other things, not the donor troop.
        self.write("Main/_Module/ModuleData/a.xml", '<T id="fow_hill_troll" />\n<M mesh="hill_troll_a" />\n<A set="as_hill_troll_warrior" />\n')
        self.assertEqual(self.gaps(), [])
        self.write("Main/_Module/ModuleData/b.xml", '<T troop="NPCCharacter.hill_troll" />\n')
        self.write("tools/c.py", "SKIP = {'hill_troll'}\n")
        self.write("TAOM.Tests/D.cs", 'var x = troopId == "hill_troll";\n')
        self.assertEqual([p for p, _ in self.gaps()], ["Main/_Module/ModuleData/b.xml", "tools/c.py", "TAOM.Tests/D.cs"])  # data, then tools, then tests

    def test_a_copy_that_only_appears_inside_a_longer_id_does_not_close_the_gap(self):
        self.write("Main/_Module/ModuleData/a.xml", '<T id="hill_troll" />\n<T id="fow_mountain_troll" />\n')
        self.assertEqual([p for p, _ in self.gaps()], ["Main/_Module/ModuleData/a.xml"])

    def test_language_files_binaries_and_other_folders_are_not_read(self):
        self.write("Main/_Module/ModuleData/Languages/DE/x.xml", '<s id="hill_troll" />\n')
        self.write("Main/_Module/bin/x.xml", '<s id="hill_troll" />\n')
        self.write("docs/x.md", "hill_troll\n")
        self.write("Main/Features/X.cs", '"hill_troll"\n')
        self.assertEqual(self.gaps(), [])

    def test_a_file_that_is_not_utf8_is_reported_not_skipped(self):
        path = self.root / "Main/_Module/ModuleData/bad.xml"
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(b'<W id="hill_troll" />\xff\xfe\n')
        self.assertEqual([p for p, _ in self.gaps()], ["Main/_Module/ModuleData/bad.xml"])

    def run_main(self, *args):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = ctc.main(["--root", str(self.root), *args])
        return code, out.getvalue()

    def test_main_exits_1_and_names_each_gap_and_0_when_there_is_none(self):
        self.write("Main/_Module/ModuleData/weights.xml", '<W id="hill_troll" />\n')
        code, text = self.run_main("hill_troll", "mountain_troll")
        self.assertEqual(code, 1)
        self.assertIn("weights.xml:1", text)
        self.write("Main/_Module/ModuleData/weights.xml", '<W id="hill_troll" />\n<W id="mountain_troll" />\n')
        code, text = self.run_main("hill_troll", "mountain_troll")
        self.assertEqual(code, 0, text)

    def test_main_exits_2_when_no_file_names_the_donor_at_all(self):
        # A typo in the donor id must not read as "no gap".
        self.write("Main/_Module/ModuleData/weights.xml", '<W id="other" />\n')
        code, text = self.run_main("hil_troll", "mountain_troll")
        self.assertEqual(code, 2)
        self.assertIn("hil_troll", text)

    def test_main_exits_2_when_donor_and_copy_are_the_same_id(self):
        code, _ = self.run_main("hill_troll", "hill_troll")
        self.assertEqual(code, 2)


if __name__ == "__main__":
    unittest.main()
