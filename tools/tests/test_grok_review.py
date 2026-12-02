#!/usr/bin/env python
"""Unit tests for the read-only Grok dispatcher (tools/grok_review.py). Pure stdlib, no model call.

Run:  python tools/tests/test_grok_review.py
"""
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import grok_review as gr  # noqa: E402


class RowTests(unittest.TestCase):
    """Grok has no OS sandbox on Windows: the tool list, the deny rules and the environment are the guard."""

    def setUp(self):
        self.row = gr.load_row()
        self.argv = self.row["argv"]

    def test_only_the_three_read_tools_are_offered(self):
        self.assertEqual("read_file,grep,list_dir", self.argv[self.argv.index("--tools") + 1])

    def test_shell_edit_write_web_and_mcp_calls_are_denied(self):
        denied = {self.argv[i + 1] for i, part in enumerate(self.argv) if part == "--deny"}
        self.assertEqual({"Bash", "Edit", "Write", "MCPTool", "WebFetch"}, denied)

    def test_nothing_is_approved_in_bulk(self):
        for part in ("--yolo", "--always-approve", "--permission-mode", "--allow"):
            self.assertNotIn(part, self.argv)

    def test_the_context_of_other_clients_stays_out(self):
        for vendor in ("CLAUDE", "CURSOR"):
            for cell in ("AGENTS", "HOOKS", "MCPS", "RULES", "SKILLS"):
                self.assertEqual("false", self.row["env"][f"GROK_{vendor}_{cell}_ENABLED"])
        self.assertEqual("false", self.row["env"]["GROK_MANAGED_MCPS_ENABLED"])
        self.assertEqual("0", self.row["env"]["GROK_MEMORY"])

    def test_session_traces_are_not_uploaded(self):
        self.assertEqual("false", self.row["env"]["GROK_TELEMETRY_ENABLED"])
        self.assertEqual("false", self.row["env"]["GROK_TELEMETRY_TRACE_UPLOAD"])


class JudgeTests(unittest.TestCase):
    def test_a_finished_answer_is_usable(self):
        self.assertEqual((True, ""), gr.judge({"text": "answer", "stopReason": "end_turn"}))

    def test_an_empty_a_cut_and_a_failed_answer_are_not(self):
        for envelope in ({"text": " ", "stopReason": "end_turn"}, {"text": "half", "stopReason": "max_tokens"},
                         {"type": "error", "message": "not signed in"}, {}):
            with self.subTest(envelope=envelope):
                usable, reason = gr.judge(envelope)
                self.assertFalse(usable)
                self.assertTrue(reason)


class RunTests(unittest.TestCase):
    GOOD = json.dumps({"text": "the answer", "stopReason": "end_turn"})

    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        (self.root / "p.md").write_text("ask", encoding="utf-8")
        self.out = self.root / "out" / "a.md"
        self.calls = []

    def run_with(self, raw, states=("", "")):
        states = iter(states)

        def runner(argv, cwd, env, timeout_s):
            self.calls.append((argv, env))
            return 0, raw, ""

        return gr.run_review(str(self.root), "p.md", str(self.out), "grok.exe", 60,
                             runner=runner, tree_state=lambda cwd: next(states))

    def test_a_good_run_writes_the_answer_and_passes_the_environment(self):
        self.assertEqual(0, self.run_with(self.GOOD))

        self.assertTrue(self.out.read_text(encoding="utf-8").endswith("the answer"))
        argv, env = self.calls[0]
        self.assertEqual("grok.exe", argv[0])
        self.assertIn("p.md", argv[argv.index("-p") + 1])
        self.assertEqual("false", env["GROK_CLAUDE_HOOKS_ENABLED"])

    def test_an_answer_that_is_not_json_exits_3(self):
        self.assertEqual(3, self.run_with("not signed in"))

    def test_a_changed_tree_exits_4(self):
        self.assertEqual(4, self.run_with(self.GOOD, states=("", "?? new.txt")))

    def test_a_prompt_outside_the_checkout_is_refused(self):
        with self.assertRaises(SystemExit):
            gr.run_review(str(self.root), "../p.md", str(self.out), "grok.exe", 60)


if __name__ == "__main__":
    unittest.main()
