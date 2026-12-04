"""Unit tests for tools/apply_model_report.py.

Run:  python -B -m unittest tools.tests.test_apply_model_report
"""
import contextlib
import io
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import apply_model_report as amr  # noqa: E402

DIFF = """```diff
--- a/src/a.txt
+++ b/src/a.txt
@@ -1,9 +1,9 @@
 one
-two
+TWO
 three
```
"""


class ApplyModelReportTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name) / "repo"
        (self.root / "src").mkdir(parents=True)
        subprocess.run(["git", "init", "-q", str(self.root)], check=True)
        self.report = Path(tmp.name) / "report.md"

    def put(self, rel, data):
        (self.root / rel).write_bytes(data)

    def get(self, rel):
        return (self.root / rel).read_bytes()

    def run_tool(self, text, *args):
        self.report.write_text(text, encoding="utf-8", newline="\n")
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = amr.main([str(self.report), "--cwd", str(self.root), *args])
        return code, out.getvalue()

    def test_diff_with_wrong_counts_applies_to_a_crlf_file_and_keeps_its_line_ends(self):
        self.put("src/a.txt", b"one\r\ntwo\r\nthree\r\n")
        code, _ = self.run_tool(DIFF)
        self.assertEqual((code, self.get("src/a.txt")), (0, b"one\r\nTWO\r\nthree\r\n"))

    def test_diff_applies_to_an_lf_file(self):
        self.put("src/a.txt", b"one\ntwo\nthree\n")
        code, _ = self.run_tool(DIFF)
        self.assertEqual((code, self.get("src/a.txt")), (0, b"one\nTWO\nthree\n"))

    def test_failed_file_is_named_and_left_as_it_was_and_the_others_apply(self):
        self.put("src/a.txt", b"other\r\ntext\r\n")
        self.put("src/b.txt", b"one\ntwo\nthree\n")
        code, out = self.run_tool(DIFF + DIFF.replace("a.txt", "b.txt"))
        self.assertEqual((code, self.get("src/a.txt"), self.get("src/b.txt")), (1, b"other\r\ntext\r\n", b"one\nTWO\nthree\n"))
        self.assertIn("FAILED src/a.txt", out)

    def test_one_block_with_two_files_and_a_new_file(self):
        self.put("src/a.txt", b"one\r\ntwo\r\nthree\r\n")
        new = "--- /dev/null\n+++ b/src/new.txt\n@@ -0,0 +1,2 @@\n+x\n+y\n```\n"
        code, _ = self.run_tool(DIFF[:-4] + new)
        self.assertEqual((code, self.get("src/new.txt")), (0, b"x\r\ny\r\n"))

    def test_whole_files_with_and_without_fences_inside(self):
        self.put("src/a.cs", b"old\r\n")
        text = ("src/a.cs\n```csharp\nnew\n```\n\n`docs/page.md`\n```markdown\n# Page\n\n```\ncode\n```\n\n## End\n```\n\n"
                "## 2. Code\n\n" + DIFF)
        self.put("src/a.txt", b"one\ntwo\nthree\n")
        code, _ = self.run_tool(text)
        self.assertEqual(code, 0)
        self.assertEqual(self.get("src/a.cs"), b"new\r\n")
        self.assertEqual(self.get("docs/page.md"), b"# Page\n\n```\ncode\n```\n\n## End\n")
        self.assertEqual(self.get("src/a.txt"), b"one\nTWO\nthree\n")

    def test_list_only_and_skip_write_nothing_else(self):
        self.put("src/a.txt", b"one\ntwo\nthree\n")
        code, out = self.run_tool(DIFF, "--list")
        self.assertEqual((code, self.get("src/a.txt")), (0, b"one\ntwo\nthree\n"))
        self.assertIn("holds src/a.txt (diff, 1 hunks)", out)
        self.assertEqual(self.run_tool(DIFF, "--only", "docs/")[0], 2)
        self.assertEqual(self.run_tool(DIFF, "--skip", "src/")[0], 2)
        self.assertEqual(self.get("src/a.txt"), b"one\ntwo\nthree\n")

    def test_path_outside_the_checkout_is_refused(self):
        code, out = self.run_tool("x/../../../evil.txt\n```text\nx\n```\n")
        self.assertEqual(code, 1)
        self.assertIn("outside the checkout", out)
        self.assertFalse((self.root.parent / "evil.txt").exists())


if __name__ == "__main__":
    unittest.main()
