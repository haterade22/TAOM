"""Unit tests for the read-only list of processes that sessions left running (tools/stale_processes.py).

Run:  python -m unittest discover -s tools/tests -p "test_stale_processes.py"
"""
import os
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import stale_processes as sp  # noqa: E402


def proc(name, age_h, cpu_h, cmd="", mb=10, pid=100):
    return {"pid": pid, "name": name, "age_h": age_h, "cpu_h": cpu_h, "mb": mb, "cmd": cmd}


class Classify(unittest.TestCase):
    def heavy(self, *rows):
        return [r["pid"] for r in sp.classify(rows)["heavy"]]

    def watchers(self, *rows):
        return [r["pid"] for r in sp.classify(rows)["watchers"]]

    def test_the_blender_job_of_2026_12_02_is_heavy(self):
        row = proc("blender.exe", 72.2, 69.6, "blender.exe -b --factory-startup -P E:/LOTRAOMAssets/x/blender_export_kit_r11.py", pid=3096)
        self.assertEqual([3096], self.heavy(row))

    def test_a_blender_window_is_a_person_s_and_never_listed(self):
        self.assertEqual([], self.heavy(proc("blender.exe", 72, 40, r'"C:\Blender\blender.exe" E:\work\mallorn.blend')))

    def test_a_young_job_is_not_stale_however_busy(self):
        self.assertEqual([], self.heavy(proc("python.exe", 2.9, 2.9, "python render_all.py")))

    def test_an_old_job_that_waits_is_not_heavy(self):
        self.assertEqual([], self.heavy(proc("python.exe", 9, 0.1, "python perf_series.py run")))

    def test_the_share_limit_is_a_quarter_core_over_the_whole_life(self):
        self.assertEqual([1], self.heavy(proc("python.exe", 8, 2.0, "python a.py", pid=1), proc("python.exe", 8, 1.99, "python b.py", pid=2)))

    def test_servers_that_belong_to_a_live_tool_are_not_jobs(self):
        for cmd in ("python -m blender_mcp", "python -m pylance.language_server --stdio", r"pythonw.exe server.py", "python -m debugpy --listen 5678",
                    "python taom_moduledata_server.py"):
            self.assertEqual([], self.heavy(proc("python.exe", 100, 90, cmd)), cmd)

    def test_a_job_whose_path_only_contains_the_letters_of_a_service_is_still_a_job(self):
        self.assertEqual([100], self.heavy(proc("python.exe", 10, 9, "python E:/repos/taom-x/tools/observer_bake.py")))

    def test_a_test_host_and_a_versioned_python_are_jobs(self):
        self.assertEqual([1, 2], self.heavy(proc("testhost.net472.exe", 5, 4, "testhost --port 1", pid=1), proc("python3.13.exe", 5, 4, "python3.13 x.py", pid=2)))

    def test_other_programs_are_never_listed(self):
        self.assertEqual([], self.heavy(proc("Code.exe", 170, 60), proc("claude.exe", 120, 50), proc("OneDrive.exe", 170, 50)))

    def test_log_watchers_count_after_a_day(self):
        self.assertEqual([3, 1], self.watchers(proc("tail.exe", 24, 0, "tail -f run.log", pid=1), proc("tail.exe", 23.9, 0, "tail -f run.log", pid=2),
                                               proc("grep.exe", 169, 0.2, "grep --line-buffered -E STOP", pid=3), proc("bash.exe", 30, 0, "bash", pid=4)))

    def test_heavy_rows_come_with_the_largest_cpu_time_first(self):
        self.assertEqual([2, 1], self.heavy(proc("python.exe", 10, 5, "a.py", pid=1), proc("python.exe", 10, 9, "b.py", pid=2)))


class Text(unittest.TestCase):
    def test_nothing_stale_prints_nothing_in_the_banner(self):
        self.assertEqual("", sp.brief(sp.classify([proc("python.exe", 1, 1, "a.py")])))

    def test_the_banner_names_the_heavy_job_and_the_rule(self):
        line = sp.brief(sp.classify([proc("blender.exe", 72.2, 69.6, "blender -b -P x.py", pid=3096, mb=900)]))
        self.assertIn("blender.exe 3096: 72 h old, 70 CPU hours", line)
        self.assertIn("python tools/stale_processes.py", line)
        self.assertIn("End only what your session started", line)
        self.assertNotIn("\n", line)

    def test_the_banner_counts_watchers_in_one_number(self):
        line = sp.brief(sp.classify([proc("tail.exe", 30 + i, 0, "tail -f x", pid=i, mb=6) for i in range(200)]))
        self.assertIn("200 log watchers older than 24 h", line)
        self.assertLess(len(line), 400)

    def test_a_few_watchers_alone_are_no_banner_line(self):
        self.assertEqual("", sp.brief(sp.classify([proc("tail.exe", 30, 0, "tail -f x", pid=i) for i in range(sp.WATCHER_BANNER_MIN - 1)])))

    def test_the_owner_hint_reads_the_session_the_worktree_or_the_work_folder(self):
        sid = "1d7c7c62-b782-4c5f-b711-eae544db621e"
        self.assertEqual("session 1d7c7c62", sp.owner(rf"python E:\Temp\claude\1d198fa1037d6973\{sid}\scratchpad\a.py"))
        self.assertEqual("E:/repos/taom-field-ballista", sp.owner("python E:/repos/taom-field-ballista/tools/x.py"))
        self.assertEqual("_auto_workspace/kingdom_kits/mirkwood", sp.owner("blender -b -P E:/LOTRAOMAssets/_auto_workspace/kingdom_kits/mirkwood/kit_v2/x.py"))
        self.assertEqual("unknown", sp.owner("python a.py"))


@unittest.skipUnless(os.name == "nt", "the process list is read from Windows")
class RealList(unittest.TestCase):
    def test_this_process_is_listed_with_its_command_line(self):
        mine = [r for r in sp.list_processes() if r["pid"] == os.getpid()]
        self.assertEqual(1, len(mine))
        self.assertTrue(mine[0]["name"].lower().startswith("python"), mine[0]["name"])
        self.assertIn("python", mine[0]["cmd"].lower())
        self.assertGreater(mine[0]["mb"], 1)
        self.assertGreaterEqual(mine[0]["age_h"], 0)
        self.assertLess(mine[0]["age_h"], 24)


if __name__ == "__main__":
    unittest.main()
