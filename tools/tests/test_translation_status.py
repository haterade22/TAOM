"""translation_status.sh counts translation runs by their command line, and says "unknown" when it cannot ask (#1729)."""
import os
import shutil
import subprocess
import sys
import tempfile
import time
import unittest
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
SCRIPT = REPO / "tools" / "translation_status.sh"
BASH = shutil.which("bash")
PREFIX = "Translation runs in flight: "


def _count(env=None):
    p = subprocess.run([BASH, str(SCRIPT)], capture_output=True, cwd=REPO, env=env, timeout=60)
    out = p.stdout.decode("utf-8", "replace")
    for line in out.splitlines():
        if line.startswith(PREFIX):
            return line[len(PREFIX):].strip()
    raise AssertionError("no count line in: " + out[:300])


def _sleeper(name):
    """A python process whose command line ends in `name`, as a translation run's does."""
    return subprocess.Popen([sys.executable, "-c", "import time; time.sleep(60)", name])


@unittest.skipUnless(os.name == "nt" and BASH and shutil.which("powershell.exe"),
                     "needs Windows with Git Bash and powershell.exe")
class TranslationStatusCountTests(unittest.TestCase):
    def _start(self, name):
        proc = _sleeper(name)
        self.addCleanup(proc.wait, 10)
        self.addCleanup(proc.kill)
        return proc

    def test_a_running_translation_counts_once(self):
        before = int(_count())
        self._start("translate_with_claude.py")
        deadline = time.monotonic() + 15
        now = int(_count())
        while now != before + 1 and time.monotonic() < deadline:
            time.sleep(0.5)
            now = int(_count())
        self.assertEqual(before + 1, now)

    def test_a_command_line_that_only_names_the_tool_does_not_count(self):
        before = int(_count())
        self._start("translate_with_claude_notes")
        self.assertEqual(before, int(_count()))

    def test_a_failed_process_query_prints_unknown_not_zero(self):
        stub_dir = tempfile.mkdtemp()
        self.addCleanup(shutil.rmtree, stub_dir, True)
        # A powershell.exe that fails and writes a line to stdout, first on PATH.
        Path(stub_dir, "powershell.exe").write_text('#!/bin/sh\necho "WARNING: stub"\nexit 1\n', encoding="utf-8", newline="\n")
        env = dict(os.environ, PATH=stub_dir + os.pathsep + os.environ.get("PATH", ""))
        self.assertTrue(_count(env).startswith("unknown"), _count(env))


if __name__ == "__main__":
    unittest.main()
