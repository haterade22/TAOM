#!/usr/bin/env python3
"""tools/harvest_lore_greeting_strings.py: one English row per lore greeting line, in one sentinel block.

A block with a missing or misplaced sentinel is refused, never rewritten, so no row outside the block is lost."""
import io
import os
import sys
import tempfile
import unittest
from contextlib import redirect_stderr, redirect_stdout
from pathlib import Path
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import harvest_lore_greeting_strings as hlg  # noqa: E402

HEAD = '<?xml version="1.0" encoding="utf-8"?>\r\n<strings>\r\n\t<string id="other" text="{=other}Other" />\r\n'
TAIL = "</strings>\r\n"
ROW = ['\t<string id="taom_loregreet_a_b" text="{=taom_loregreet_a_b}Hail." />']


class Rows(unittest.TestCase):
    def test_each_line_gets_its_key_in_the_services_form(self):
        rows = hlg.rows([{"speaker": "a", "listener": "b", "text": "Hail.", "hostile": "Begone.", "first": "Well met."}])
        self.assertEqual(rows, [
            '\t<string id="taom_loregreet_a_b" text="{=taom_loregreet_a_b}Hail." />',
            '\t<string id="taom_loregreet_a_b_hostile" text="{=taom_loregreet_a_b_hostile}Begone." />',
            '\t<string id="taom_loregreet_a_b_first" text="{=taom_loregreet_a_b_first}Well met." />',
        ])

    def test_lines_and_ids_are_trimmed_and_a_blank_line_is_no_line(self):
        rows = hlg.rows([{"speaker": " a ", "listener": "b ", "text": " Hail. ", "hostile": "   ", "first": None}])
        self.assertEqual(rows, ['\t<string id="taom_loregreet_a_b" text="{=taom_loregreet_a_b}Hail." />'])

    def test_xml_characters_are_escaped(self):
        rows = hlg.rows([{"speaker": "a", "listener": "b", "text": 'Say "friend" & enter <now>'}])
        self.assertIn('text="{=taom_loregreet_a_b}Say &quot;friend&quot; &amp; enter &lt;now&gt;"', rows[0])


class Rewrite(unittest.TestCase):
    def test_a_file_without_the_block_gets_it_before_the_close_and_a_second_run_changes_nothing(self):
        once = hlg.rewrite(HEAD + TAIL, ROW)
        self.assertEqual(once, HEAD + hlg.BLOCK_START + "\r\n" + ROW[0] + "\r\n" + hlg.BLOCK_END + "\r\n\r\n" + TAIL)
        self.assertEqual(hlg.rewrite(once, ROW), once)

    def test_an_existing_block_is_replaced_and_the_rows_around_it_stay(self):
        old = HEAD + hlg.BLOCK_START + "\r\n\told row\r\n" + hlg.BLOCK_END + "\r\n\tafter\r\n" + TAIL
        new = hlg.rewrite(old, ROW)
        self.assertNotIn("old row", new)
        self.assertIn('id="other"', new)
        self.assertIn("\tafter\r\n", new)

    def test_a_broken_block_is_refused(self):
        start, end = hlg.BLOCK_START + "\r\n", hlg.BLOCK_END + "\r\n"
        for name, text in {
            "start only": HEAD + start + TAIL,
            "end only": HEAD + end + TAIL,
            "end before start": HEAD + end + start + TAIL,
            "two blocks": HEAD + start + end + start + end + TAIL,
            "no close": HEAD,
        }.items():
            with self.subTest(name), self.assertRaises(ValueError):
                hlg.rewrite(text, ROW)


class Main(unittest.TestCase):
    def run_main(self, xml: str, *args):
        with tempfile.TemporaryDirectory() as tmp:
            strings, greetings = Path(tmp) / "s.xml", Path(tmp) / "g.json"
            strings.write_bytes(xml.encode("utf-8"))
            greetings.write_text('{"greetings": [{"speaker": "a", "listener": "b", "text": "Hail."}]}', encoding="utf-8")
            out, err = io.StringIO(), io.StringIO()
            with mock.patch.object(hlg, "STRINGS_XML", strings), mock.patch.object(hlg, "GREETINGS_JSON", greetings), \
                    mock.patch.object(sys, "argv", ["hlg", *args]), redirect_stdout(out), redirect_stderr(err):
                code = hlg.main()
            return code, strings.read_bytes().decode("utf-8"), out.getvalue() + err.getvalue()

    def test_a_broken_block_exits_2_and_writes_nothing(self):
        xml = HEAD + hlg.BLOCK_START + "\r\n" + TAIL
        code, after, out = self.run_main(xml, "--apply")
        self.assertEqual(code, 2, out)
        self.assertEqual(after, xml)

    def test_check_exits_1_when_stale_and_0_after_apply(self):
        self.assertEqual(self.run_main(HEAD + TAIL, "--check")[0], 1)
        code, after, _ = self.run_main(HEAD + TAIL, "--apply")
        self.assertEqual(code, 0)
        self.assertEqual(self.run_main(after, "--check")[0], 0)

    def test_a_byte_order_mark_survives(self):
        code, after, out = self.run_main("﻿" + HEAD + TAIL, "--apply")
        self.assertEqual(code, 0, out)
        self.assertTrue(after.startswith("﻿<?xml"))


if __name__ == "__main__":
    unittest.main()
