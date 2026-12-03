"""Tests for tools/stale_names.py: names a change removed from the code that a living document still holds."""

import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TOOL = ROOT / "tools" / "stale_names.py"
sys.path.insert(0, str(ROOT))

from tools import stale_names as sn  # noqa: E402


class DeclaredNamesTests(unittest.TestCase):
    def test_csharp_declarations_give_their_own_name_only(self):
        for line, expected in (
            ("public sealed class WolfPackService : IWolfPackService", {"WolfPackService"}),
            ("    internal bool TryClaimWave(int wave, Formation target)", {"TryClaimWave"}),
            ("    private const int MaxSlotsPerRow = 12;", {"MaxSlotsPerRow"}),
            ("    public float WaveSpacing { get; set; }", {"WaveSpacing"}),
            ("    private readonly Dictionary<string, int> _waveCounts = new();", {"_waveCounts"}),
            ("        formation.SetMovementOrder(order);", set()),
            ("        var total = CountSomething(agents);", set()),
            ("        return Mission.Current.GetNearbyAgents(p, r);", set()),
        ):
            with self.subTest(line=line):
                self.assertEqual(sn.declared_names("Main/A.cs", line), expected)

    def test_other_files_give_functions_flags_constants_and_ids(self):
        for path, line, expected in (
            ("tools/a.py", "def count_waves(rows):", {"count_waves"}),
            ("tools/a.py", "MAX_WAVE_ROWS = 4", {"MAX_WAVE_ROWS"}),
            ("tools/a.py", '    p.add_argument("--wave-rows", type=int)', {"--wave-rows"}),
            ("tools/a.ps1", "function Get-WaveRows {", {"Get-WaveRows"}),
            ("Main/_Module/ModuleData/t.xml", '  <NPCCharacter id="gondor_wave_rider" level="26">', {"gondor_wave_rider"}),
            ("Main/_Module/ModuleData/t.xml", '    <skill id="Riding" value="100"/>', set()),
        ):
            with self.subTest(line=line):
                self.assertEqual(sn.declared_names(path, line), expected)

    def test_a_dated_row_is_history(self):
        self.assertTrue(sn.is_history("- 2026-10-02: renamed `OldWaveName`."))
        self.assertTrue(sn.is_history("- **2026-10-02** `OldWaveName` added"))
        self.assertTrue(sn.is_history("| 2026-10-02 | OldWaveName |"))
        self.assertFalse(sn.is_history("- `OldWaveName` counts the waves (2026-10-02)."))


class RunTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.repo = Path(self.tmp.name)
        self.git("init", "-q", "-b", "main")
        self.git("config", "user.email", "t@example.invalid")
        self.git("config", "user.name", "t")
        self.write("Main/Wave.cs", "public class WaveScheduler\n{\n    public int CountWaveRows() => 1;\n"
                                   "    public int KeptWaveMember() => 2;\n}\n")
        self.write("Main/OldWaveFile.cs", "public class OldWaveHolder { }\n")
        self.write("docs/features/wave.md", "`WaveScheduler` calls `CountWaveRows`.\nSee Main/OldWaveFile.cs.\n\n"
                                            "## Changelog\n\n- 2026-01-01: added `CountWaveRows`.\n")
        self.write("docs/reviews/rca-wave.md", "`CountWaveRows` was wrong.\n")
        self.git("add", "-A")
        self.git("commit", "-q", "-m", "base")

    def git(self, *args):
        return subprocess.run(["git", "-C", str(self.repo), *args], check=True, capture_output=True, text=True).stdout

    def write(self, rel, text):
        path = self.repo / rel
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(text.encode("utf-8"))

    def run_tool(self, *args, cwd=None):
        env = {**os.environ, "PYTHONIOENCODING": "utf-8"}
        return subprocess.run([sys.executable, "-B", str(TOOL), "--base", "HEAD", *args], cwd=cwd or self.repo, env=env,
                              capture_output=True, text=True, encoding="utf-8")

    def rename_member(self):
        self.write("Main/Wave.cs", "public class WaveScheduler\n{\n    public int CountWaveLines() => 1;\n"
                                   "    public int KeptWaveMember() => 2;\n}\n")

    def test_a_removed_member_still_in_a_living_doc_is_reported_once(self):
        self.rename_member()
        proc = self.run_tool()
        self.assertEqual(proc.returncode, 1, proc.stdout + proc.stderr)
        self.assertIn("docs/features/wave.md:1: CountWaveRows", proc.stdout)
        self.assertEqual(proc.stdout.count("CountWaveRows"), 1, proc.stdout)
        self.assertIn("1 dated line left out", proc.stdout)

    def test_a_name_that_lives_on_in_an_untracked_file_is_not_gone(self):
        self.rename_member()
        self.write("Main/New.cs", "public class Other { public int CountWaveRows() => 3; }\n")
        proc = self.run_tool()
        self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)

    def test_a_longer_name_does_not_keep_a_removed_one_alive(self):
        self.rename_member()
        self.write("Main/New.cs", "public class Other { public int CountWaveRowsNow() => 3; }\n")
        self.assertEqual(self.run_tool().returncode, 1)

    def test_a_longer_flag_does_not_hold_a_removed_one(self):
        rows = [("a.md", 1, "run it with --wave-rows-max 3"), ("a.md", 2, "run it with --wave-rows.")]
        self.assertEqual(list(sn.names_in(rows, {"--wave-rows"})), rows[1:])

    def test_a_deleted_file_named_in_a_doc_is_reported(self):
        (self.repo / "Main/OldWaveFile.cs").unlink()
        proc = self.run_tool()
        self.assertEqual(proc.returncode, 1)
        self.assertIn("docs/features/wave.md:2: OldWaveFile.cs", proc.stdout)

    def test_a_deletion_that_is_already_staged_is_reported_too(self):
        self.git("rm", "-q", "Main/OldWaveFile.cs")
        self.assertIn("OldWaveFile.cs", self.run_tool().stdout)

    def test_a_clean_run_says_what_it_compared(self):
        self.write("Main/Wave.cs", "public class WaveScheduler\n{\n    public int CountWaveRows() => 9;\n"
                                   "    public int KeptWaveMember() => 2;\n}\n")
        proc = self.run_tool()
        self.assertEqual(proc.returncode, 0)
        self.assertIn("1 removed declaration, 0 gone from the code", proc.stdout)

    def test_a_base_that_does_not_exist_is_an_error_not_a_pass(self):
        proc = self.run_tool("--base", "no-such-ref")
        self.assertEqual(proc.returncode, 2)
        self.assertIn("no-such-ref", proc.stderr)
        self.assertIn("NOT CHECKED", proc.stderr)

    def test_a_run_outside_a_repository_is_an_error(self):
        with tempfile.TemporaryDirectory() as empty:
            proc = subprocess.run([sys.executable, "-B", str(TOOL)], cwd=empty, capture_output=True, text=True,
                                  env={**os.environ, "GIT_CEILING_DIRECTORIES": str(Path(empty).parent)})
        self.assertEqual(proc.returncode, 2, proc.stdout + proc.stderr)

    def test_a_run_from_a_subfolder_reads_the_whole_repository(self):
        self.rename_member()
        proc = self.run_tool(cwd=self.repo / "docs")
        self.assertEqual(proc.returncode, 1, proc.stdout + proc.stderr)
        self.assertIn("docs/features/wave.md:1", proc.stdout)


if __name__ == "__main__":
    unittest.main()
