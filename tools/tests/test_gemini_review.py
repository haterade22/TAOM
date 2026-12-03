#!/usr/bin/env python
"""Unit tests for the headless Gemini review dispatcher (tools/gemini_review.py).

Run:  python tools/tests/test_gemini_review.py
  or:  python -m unittest discover -s tools/tests -t .

Pure stdlib, no network and no model call: the agy process is a fake runner.
"""
import json
import os
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import gemini_review as gr  # noqa: E402

FIXTURES = Path(__file__).parent / "fixtures" / "review_bench"
GOOD = {"conversation_id": "c1", "status": "SUCCESS", "response": "{\"findings\": []}\n", "duration_seconds": 12.5,
        "num_turns": 1, "usage": {"input_tokens": 10, "output_tokens": 5, "thinking_tokens": 3, "total_tokens": 15}}


class BuildCommandTests(unittest.TestCase):
    def test_the_prompt_is_one_line_that_names_the_prompt_file(self):
        argv = gr.build_command("agy.exe", "docs/reviews/x.prompt.md", "gemini-4-neon-high", "s.json", 3600)

        self.assertEqual("Read the file docs/reviews/x.prompt.md in this directory and follow it exactly.", argv[argv.index("-p") + 1])

    def test_plan_mode_is_never_passed(self):
        # --mode plan puts /plan in front of the prompt and changes the task (2026-11-28).
        argv = gr.build_command("agy.exe", "p.md", "gemini-4-neon-high", "s.json", 3600)

        self.assertNotIn("--mode", argv)
        self.assertNotIn("--dangerously-skip-permissions", argv)

    def test_the_session_settings_and_the_model_are_passed(self):
        argv = gr.build_command("agy.exe", "p.md", "gemini-4-neon-xhigh", "E:/x/settings.json", 60)

        self.assertEqual("gemini-4-neon-xhigh", argv[argv.index("--model") + 1])
        self.assertEqual("E:/x/settings.json", argv[argv.index("--settings") + 1])
        self.assertEqual("json", argv[argv.index("--output-format") + 1])
        self.assertEqual("60s", argv[argv.index("--print-timeout") + 1])


class JudgeTests(unittest.TestCase):
    def test_a_response_with_text_is_valid(self):
        self.assertEqual((True, ""), gr.judge(GOOD))

    def test_the_recorded_denied_run_is_invalid_and_names_the_denial(self):
        # The real envelope of the first benchmark attempt: empty response, one denied shell command.
        envelope = gr.parse_envelope((FIXTURES / "agy-denied.json").read_text(encoding="utf-8"))

        ok, reason = gr.judge(envelope)

        self.assertFalse(ok)
        self.assertIn("denied", reason)

    def test_an_empty_response_is_invalid_even_with_success_status(self):
        ok, reason = gr.judge(dict(GOOD, response="  \n"))

        self.assertFalse(ok)
        self.assertIn("empty", reason)

    def test_a_failed_status_is_invalid(self):
        ok, reason = gr.judge(dict(GOOD, status="ERROR", error="unknown model"))

        self.assertFalse(ok)
        self.assertIn("unknown model", reason)

    def test_a_denied_action_beside_a_full_answer_stays_valid(self):
        # Headless soft-denies a write and goes on: the answer still counts, the denial is reported.
        self.assertEqual((True, ""), gr.judge(dict(GOOD, denied_actions=[{"action": "write_file"}])))

    def test_output_that_is_not_json_raises(self):
        with self.assertRaises(ValueError):
            gr.parse_envelope("jetski: no output produced")


class SettingsFileTests(unittest.TestCase):
    def setUp(self):
        self.settings = json.loads(Path(gr.SETTINGS_PATH).read_text(encoding="utf-8"))

    def test_every_write_and_every_url_is_denied(self):
        deny = self.settings["permissions"]["deny"]

        for rule in ("write_file(*)", "read_url(*)", "execute_url(*)", "download_url(*)", "mcp(*)"):
            self.assertIn(rule, deny)

    def test_the_allow_rule_does_not_cover_a_write_command(self):
        import re
        allow = [r for r in self.settings["permissions"]["allow"] if r.startswith("command(regex:")]
        self.assertEqual(1, len(allow))
        pattern = re.compile(allow[0][len("command(regex:"):-1])

        self.assertTrue(pattern.match("Get-ChildItem -Path _bench -Force"))
        self.assertTrue(pattern.match("git diff HEAD~1"))
        self.assertFalse(pattern.match("Remove-Item x.cs"))
        self.assertFalse(pattern.match("git commit -m x"))
        self.assertFalse(pattern.match("dotnet build"))

    def test_the_deny_rule_catches_a_write_chained_after_a_read(self):
        import re
        deny = [r for r in self.settings["permissions"]["deny"] if r.startswith("command(regex:")]
        pattern = re.compile(deny[0][len("command(regex:"):-1])

        self.assertTrue(pattern.match("Get-Content a.cs; Remove-Item a.cs"))
        self.assertTrue(pattern.match("Get-Content a.cs > b.cs"))
        self.assertTrue(pattern.match("git status; git checkout -- ."))
        self.assertFalse(pattern.match("Get-Content a.cs | Select-String foo"))

    def is_allowed(self, command):
        import re
        rules = {kind: [re.compile(r[len("command(regex:"):-1]) for r in self.settings["permissions"][kind] if r.startswith("command(regex:")]
                 for kind in ("allow", "deny")}
        return any(p.search(command) for p in rules["allow"]) and not any(p.search(command) for p in rules["deny"])

    def test_a_write_program_at_a_command_position_is_denied(self):
        for command in ("ls && touch b.txt", "ls | tee b.txt", "ls; python3 x.py", "ls; perl -e 1", "ls; wget http://x", "ls; TOUCH b",
                        "ls | xargs -n 1 touch", "find . -name '*.cs' -exec touch {} ;", "find . -name '*.cs' -delete",
                        "ls; sed -i s/a/b/ c.cs", "ls; git am x.patch", "ls; git -C . commit -m x", "ls; set-content b.txt x",
                        "ls; [IO.File]::WriteAllText('b','x')", "ls | % { copy a b }",
                        "ls; gh release delete v1", "git status && gh.exe issue close 5", "git diff --output=x.patch", "git log -p --output x",
                        "ls; git format-patch -1", "ls; git archive -o x.zip HEAD", "ls; git bundle create x HEAD"):
            with self.subTest(command=command):
                self.assertFalse(self.is_allowed(command))

    def test_a_read_that_only_mentions_a_write_word_stays_allowed(self):
        for command in ("grep -rn touch src", "cat tools/run.sh", "rg -l install docs | xargs grep -n make", "git log -S 'start' -- docs",
                        "git grep -n 'New game' -- docs", "git show HEAD:tools/sh/x.py", "Select-String -Pattern 'node|perl' -Path a.cs",
                        "Get-ChildItem | Where-Object { $_.Name -like '*.md' } | Sort-Object Name", "find . -name '*.cs' | head -5",
                        "grep -rn 'gh issue' docs", "rg -n outputPath tools", "git log --oneline -- tools/gh.py"):
            with self.subTest(command=command):
                self.assertTrue(self.is_allowed(command))


class RunTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.cwd = Path(self.tmp.name)
        (self.cwd / "p.md").write_text("review this", encoding="utf-8")
        self.states = iter(["?? p.md", "?? p.md"])

    def run_review(self, envelope_text, states=None, runs=1):
        calls = []
        seq = iter(states) if states else self.states

        def runner(argv, cwd):
            calls.append(argv)
            return envelope_text

        code = gr.run_review(cwd=str(self.cwd), prompt_file="p.md", out=str(self.cwd / "out.md"), model="gemini-4-neon-high",
                             runs=runs, timeout_s=60, agy="agy.exe", runner=runner, tree_state=lambda _cwd: next(seq))
        return code, calls

    def test_a_valid_run_writes_the_response_with_its_run_record(self):
        code, calls = self.run_review(json.dumps(GOOD))

        text = (self.cwd / "out.md").read_text(encoding="utf-8")
        self.assertEqual(0, code)
        self.assertEqual(1, len(calls))
        self.assertIn("model: gemini-4-neon-high", text)
        self.assertIn("total_tokens: 15", text)
        self.assertIn('{"findings": []}', text)
        self.assertTrue((self.cwd / "out.md.envelope.json").exists())

    def test_an_invalid_run_exits_3_and_still_keeps_the_envelope(self):
        code, _ = self.run_review((FIXTURES / "agy-denied.json").read_text(encoding="utf-8"))

        self.assertEqual(3, code)
        self.assertTrue((self.cwd / "out.md.envelope.json").exists())
        self.assertIn("INVALID", (self.cwd / "out.md").read_text(encoding="utf-8"))

    def test_a_changed_working_tree_exits_4(self):
        code, _ = self.run_review(json.dumps(GOOD), states=["?? p.md", " M Main/X.cs\n?? p.md"])

        self.assertEqual(4, code)

    def test_two_runs_write_two_numbered_files(self):
        code, calls = self.run_review(json.dumps(GOOD), states=["a", "a", "a"], runs=2)

        self.assertEqual(0, code)
        self.assertEqual(2, len(calls))
        self.assertTrue((self.cwd / "out-1.md").exists())
        self.assertTrue((self.cwd / "out-2.md").exists())

    def test_a_prompt_file_outside_the_working_directory_is_refused(self):
        with self.assertRaises(SystemExit):
            gr.run_review(cwd=str(self.cwd), prompt_file="../elsewhere.md", out=str(self.cwd / "o.md"), model="m", runs=1,
                          timeout_s=60, agy="agy.exe", runner=lambda a, c: "", tree_state=lambda c: "")


if __name__ == "__main__":
    unittest.main()
