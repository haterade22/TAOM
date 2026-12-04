#!/usr/bin/env python3
"""Unit tests for the reader of a warg_full run (tools/warg_scan_windows.py, #1717).

Run:  python -B -m unittest tools.tests.test_warg_scan_windows

Pure stdlib, with synthetic logs in the real line formats: the FileLogger prefix, the [SeatTrial] warg_window line of Main/Features/TroopRoles/WargFullTrialRules.cs, the
[TickProfile] line of Main/Features/MissionPerf/TickProfileLines.cs and the [MissionPerf] heartbeat.
"""
import contextlib
import io
import os
import sys
import tempfile
import unittest
from datetime import datetime, timedelta
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import warg_scan_windows as w  # noqa: E402
import ingame_verdict as iv  # noqa: E402

START = datetime(2026, 12, 3, 10, 0, 0)


def stamp(seconds):
    return "[" + (START + timedelta(seconds=seconds)).strftime("%Y-%m-%d %H:%M:%S") + "] [INFO] "


def window_line(seconds, n, at, bites=100, landed=60, wargs=170, mean="17.2", p95="24.0", frames=290):
    return (stamp(seconds) + f"[SeatTrial] warg_window n={n} at={at} frames={frames} frame_mean_ms={mean} frame_p95_ms={p95} wargs_live={wargs} soldiers=1651 "
            f"bites_started={bites} bites_landed={landed}")


def profile_line(seconds, frames=300, tick=900.0, trees=450.0, combat=60.0, top=None):
    names = top if top is not None else f"BehaviorTreeMissionLogic:{trees:.2f}/{frames}/3.10/512,AdvancedCombatBehavior:{combat:.2f}/{frames * 3}/1.50/64"
    return (stamp(seconds) + f"[TickProfile] t=+{int(seconds)}s frames={frames} wallMs=5000.00 preDisplayMs=12.50 cameraMs=20.50 missionTickMs={tick:.2f} preTickMs=40.10 "
            f"waitTickMs=95.00 agentTickMs=1500.00 otherMs=4019.50 allocKB=2048 top={names}")


def heartbeat_line(seconds, avg=17.0, main=15.5, render=9.0):
    return (stamp(seconds) + f"[MissionPerf] t=+{int(seconds)}s frames=300 fps=58.8 avgMs={avg:.2f} p95Ms=25.50 maxMs=40.3 agents=1800 active=1700 formations=9 gc0=1 gc1=0 gc2=0 "
            f"mainMs={main:.2f} renderMs={render:.2f}")


def run_log(windows=6, bites_from=2, trees=450.0, bites=100, shift=0.0, step_result="PASS"):
    """A run with 5 s windows: the heartbeat and profile lines close at 5, 10, ..., the step's windows `shift` seconds later."""
    lines = ["[2026-12-03 09:59:00] [INFO] [SeatTrial] armed: steps=warg_full"]
    for n in range(1, windows + 1):
        close = 5.0 * n
        lines.append(profile_line(close, trees=trees))
        lines.append(heartbeat_line(close))
        lines.append(window_line(close + shift, n, f"{close:.1f}", bites=bites if n >= bites_from else 0, landed=bites // 2 if n >= bites_from else 0))
    if step_result is not None:
        lines.append(stamp(5.0 * windows + shift + 1) + f"[SeatTrial] step=warg_full result={step_result} frames=1000 contact_at=5.0 windows={windows} watched=180.0")
    return "\n".join(lines)


class ParseWindowTests(unittest.TestCase):
    def test_a_window_line_gives_its_numbers(self):
        row = w.parse_window(window_line(5, 1, "5.0"))
        self.assertEqual((row["n"], row["at"], row["frames"], row["wargs_live"], row["bites_started"], row["bites_landed"]), (1, 5.0, 290, 170, 100, 60))
        self.assertEqual((row["frame_mean_ms"], row["frame_p95_ms"]), (17.2, 24.0))

    def test_a_window_with_no_frames_says_nan_and_keeps_none_for_the_times(self):
        row = w.parse_window(window_line(5, 1, "5.0", mean="nan", p95="nan", frames=0))
        self.assertIsNone(row["frame_mean_ms"])
        self.assertIsNone(row["frame_p95_ms"])
        self.assertEqual(row["frames"], 0)

    def test_a_line_that_is_no_window_or_holds_no_number_is_left_out(self):
        self.assertIsNone(w.parse_window("[SeatTrial] step=warg_full result=PASS frames=1"))
        self.assertIsNone(w.parse_window(window_line(5, 1, "5.0").replace("bites_started=100", "bites_started=many")))
        self.assertIsNone(w.parse_window(window_line(5, 1, "5.0").replace("n=1 ", "")))


class ReadWindowsTests(unittest.TestCase):
    def test_the_windows_start_at_the_first_bite_and_each_takes_the_profile_and_heartbeat_written_nearest(self):
        rows = w.windows_after_contact(run_log(windows=6, bites_from=3))
        self.assertEqual([row["at"] for row in rows], [15.0, 20.0, 25.0, 30.0])
        for row in rows:
            self.assertAlmostEqual(row["tick_ms"], 3.0)
            self.assertAlmostEqual(row["trees_ms"], 1.5)
            self.assertAlmostEqual(row["combat_ms"], 0.2)
            self.assertEqual((row["avg_ms"], row["main_ms"], row["render_ms"]), (17.0, 15.5, 9.0))
            self.assertEqual((row["wargs"], row["bites_started"], row["bites_landed"]), (170, 100, 50))

    def test_a_step_that_writes_its_window_a_second_after_the_profiler_is_still_matched_by_its_own_line(self):
        rows = w.windows_after_contact(run_log(windows=4, bites_from=1, shift=1.0))
        self.assertEqual(len(rows), 4)
        self.assertTrue(all(row["trees_ms"] == 1.5 for row in rows))

    def test_a_profile_line_is_used_for_one_window_only(self):
        log = "\n".join([profile_line(5), window_line(4, 1, "5.0"), window_line(6, 2, "10.0")])
        rows = w.windows_after_contact(log)
        self.assertEqual([row["trees_ms"] for row in rows], [1.5, None], "the second window has no profile line of its own and says so, never the first's")

    def test_a_line_farther_than_three_seconds_is_not_a_match(self):
        rows = w.windows_after_contact("\n".join([profile_line(1), window_line(5, 1, "5.0")]))
        self.assertIsNone(rows[0]["trees_ms"])

    def test_a_profile_that_does_not_name_the_trees_gives_none_for_them_and_keeps_the_tick(self):
        rows = w.windows_after_contact("\n".join([profile_line(5, top="none"), window_line(5, 1, "5.0")]))
        self.assertIsNone(rows[0]["trees_ms"])
        self.assertAlmostEqual(rows[0]["tick_ms"], 3.0)

    def test_the_trees_may_stand_anywhere_in_the_top_list(self):
        top = "AdvancedCombatBehavior:60.00/900/1.50/64,BehaviorTreeMissionLogic:600.00/300/3.10/512"
        rows = w.windows_after_contact("\n".join([profile_line(5, top=top), window_line(5, 1, "5.0")]))
        self.assertAlmostEqual(rows[0]["trees_ms"], 2.0)

    def test_a_log_with_no_window_line_is_refused_with_the_reason(self):
        with self.assertRaisesRegex(ValueError, "no .*warg_window line"):
            w.windows_after_contact(profile_line(5))

    def test_a_log_where_no_window_holds_a_bite_is_refused_with_the_reason(self):
        with self.assertRaisesRegex(ValueError, "never bit"):
            w.windows_after_contact(run_log(windows=3, bites_from=99))

    def test_lines_with_no_log_stamp_are_left_out(self):
        log = "\n".join([window_line(5, 1, "5.0")[len(stamp(5)):], window_line(10, 2, "10.0")])
        rows = w.windows_after_contact(log)
        self.assertEqual([row["at"] for row in rows], [10.0])


class SummaryTests(unittest.TestCase):
    def test_the_median_of_each_column_and_the_bites_for_each_minute(self):
        rows = w.windows_after_contact(run_log(windows=6, bites_from=2, bites=100))
        med = w.median_row(rows)
        self.assertEqual(med["windows"], 5)
        self.assertAlmostEqual(med["trees_ms"], 1.5)
        self.assertAlmostEqual(med["bites_started_per_minute"], 5 * 100 * 60.0 / 25.0)
        self.assertAlmostEqual(med["bites_landed_per_minute"], 5 * 50 * 60.0 / 25.0)

    def test_a_column_no_row_holds_is_none_and_not_zero(self):
        rows = w.windows_after_contact("\n".join([window_line(5, 1, "5.0")]))
        med = w.median_row(rows)
        self.assertIsNone(med["trees_ms"])
        self.assertIsNone(med["avg_ms"])
        self.assertEqual(w.fmt(med["trees_ms"]), "-")

    def test_the_table_has_one_row_for_each_window_and_a_dash_for_what_is_missing(self):
        rows = w.windows_after_contact("\n".join([window_line(5, 1, "5.0"), window_line(10, 2, "10.0")]))
        lines = w.table(rows).splitlines()
        self.assertEqual(len(lines), 3)
        self.assertIn("-", lines[1])


class CompareTests(unittest.TestCase):
    def rows(self, trees, bites=100):
        return w.windows_after_contact(run_log(windows=8, bites_from=2, trees=trees, bites=bites))

    def test_the_rule_passes_when_the_trees_fall_three_ms_and_the_bites_keep_three_quarters(self):
        lines, passed = w.compare(self.rows(trees=2400.0), self.rows(trees=450.0, bites=90))
        self.assertTrue(passed)
        self.assertIn("PASS", lines[-1])
        self.assertIn("6.50", lines[-1])

    def test_the_rule_fails_when_the_trees_fall_less_than_three_ms(self):
        lines, passed = w.compare(self.rows(trees=900.0), self.rows(trees=450.0))
        self.assertFalse(passed)
        self.assertIn("FAIL", lines[-1])

    def test_the_rule_fails_when_the_bites_fall_by_more_than_a_quarter(self):
        lines, passed = w.compare(self.rows(trees=2400.0), self.rows(trees=450.0, bites=70))
        self.assertFalse(passed)
        self.assertIn("70 percent", lines[-1])

    def test_the_rule_stays_unverified_when_a_run_names_no_trees(self):
        silent = w.windows_after_contact("\n".join([profile_line(5, top="none"), window_line(5, 1, "5.0")]))
        lines, passed = w.compare(silent, self.rows(trees=450.0))
        self.assertIsNone(passed)
        self.assertIn("UNVERIFIED", lines[-1])

    def test_the_rule_stays_unverified_when_the_first_run_started_no_bite_in_its_windows(self):
        quiet = w.windows_after_contact("\n".join([window_line(5, 1, "5.0", bites=1), profile_line(5)]))
        quiet[0]["bites_started"] = 0
        lines, passed = w.compare(quiet, self.rows(trees=450.0))
        self.assertIsNone(passed)

    def test_the_lines_give_each_column_before_and_after(self):
        lines, _ = w.compare(self.rows(trees=2400.0), self.rows(trees=450.0))
        text = "\n".join(lines)
        for key in ("avg_ms", "main_ms", "render_ms", "tick_ms", "trees_ms", "combat_ms", "step_mean_ms"):
            self.assertIn(key, text)


class RunValidityTests(unittest.TestCase):
    def test_a_complete_passing_run_has_no_problem(self):
        self.assertEqual(w.run_problems(run_log()), [])

    def test_missing_or_failed_step_line_is_reported(self):
        self.assertTrue(any("no finished warg_full step" in p for p in w.run_problems(run_log(step_result=None))))
        self.assertTrue(any("FAIL" in p for p in w.run_problems(run_log(step_result="FAIL"))))
        two_steps = run_log() + "\n" + stamp(40) + "[SeatTrial] step=warg_full result=PASS frames=1000"
        self.assertTrue(any("2 warg_full step" in p for p in w.run_problems(two_steps)))

    def test_non_consecutive_window_numbers_are_reported(self):
        step = stamp(20) + "[SeatTrial] step=warg_full result=PASS frames=1000"
        for label, lines in (
            ("gap", [window_line(5, 1, "5.0"), window_line(10, 3, "10.0"), step]),
            ("starts at 2", [window_line(5, 2, "5.0"), window_line(10, 3, "10.0"), step]),
            ("duplicate", [window_line(5, 1, "5.0"), window_line(10, 1, "10.0"), step]),
        ):
            with self.subTest(case=label):
                self.assertTrue(any("window numbers" in p for p in w.run_problems("\n".join(lines))))

    def test_non_rising_at_or_log_timestamps_are_reported(self):
        step = stamp(25) + "[SeatTrial] step=warg_full result=PASS frames=1000"
        self.assertTrue(any("at=" in p for p in w.run_problems("\n".join([window_line(5, 1, "5.0"), window_line(10, 2, "5.0"), step]))))
        self.assertTrue(any("at=" in p for p in w.run_problems("\n".join([window_line(5, 1, "10.0"), window_line(10, 2, "5.0"), step]))))
        self.assertTrue(any("at=" in p for p in w.run_problems("\n".join([window_line(5, 1, "0.0"), window_line(10, 2, "5.0"), step]))))
        self.assertTrue(any("timestamps" in p for p in w.run_problems("\n".join([window_line(10, 1, "5.0"), window_line(10, 2, "10.0"), step]))))
        self.assertTrue(any("timestamps" in p for p in w.run_problems("\n".join([window_line(10, 1, "5.0"), window_line(5, 2, "10.0"), step]))))


    def test_an_error_of_the_wargs_is_reported(self):
        line = stamp(12).replace("[INFO]", "[ERROR]") + "[Warg] HandleWargTargetHit error: System.NullReferenceException: x"
        self.assertEqual(w.run_problems(run_log()), [])
        self.assertTrue(any("[ERROR]" in p for p in w.run_problems(run_log() + "\n" + line)))

    def test_a_lost_or_unreadable_last_window_is_reported(self):
        whole = run_log(windows=6).splitlines()
        last = next(i for i in reversed(range(len(whole))) if "warg_window n=6 " in whole[i])
        lost = "\n".join(whole[:last] + whole[last + 1:])
        self.assertTrue(any("counts 6 windows and the log has 5" in p for p in w.run_problems(lost)))
        broken = "\n".join(whole[:last] + [whole[last].split(" bites_started=")[0]] + whole[last + 1:])
        self.assertTrue(any("cannot be read" in p for p in w.run_problems(broken)))
        uncounted = run_log(windows=6).replace(" windows=6", "")
        self.assertTrue(any("counts no windows" in p for p in w.run_problems(uncounted)))


class CommandLineTests(unittest.TestCase):
    def write(self, folder, name, text):
        path = Path(folder) / name
        path.write_text(text, encoding="utf-8")
        return str(path)

    def test_one_log_prints_the_table_and_exits_zero(self):
        with tempfile.TemporaryDirectory() as folder:
            self.assertEqual(w.main([self.write(folder, "a.log", run_log())]), 0)

    def test_two_logs_exit_by_the_rule(self):
        with tempfile.TemporaryDirectory() as folder:
            before = self.write(folder, "before.log", run_log(trees=2400.0))
            after = self.write(folder, "after.log", run_log(trees=450.0))
            self.assertEqual(w.main([before, after]), 0)
            self.assertEqual(w.main([after, before]), 1)

    def test_two_logs_with_an_invalid_run_print_numbers_and_unverified_and_exit_nonzero(self):
        step_pass = stamp(40) + "[SeatTrial] step=warg_full result=PASS frames=1000"
        bad_cases = (
            ("missing step", run_log(trees=450.0, step_result=None), "no finished warg_full step"),
            ("failed step", run_log(trees=450.0, step_result="FAIL"), "FAIL"),
            ("skipped window", "\n".join([profile_line(5, trees=450.0), window_line(5, 1, "5.0"), profile_line(15, trees=450.0), window_line(15, 3, "15.0"), step_pass]), "window numbers"),
            ("flat at", "\n".join([profile_line(5, trees=450.0), window_line(5, 1, "5.0"), profile_line(10, trees=450.0), window_line(10, 2, "5.0"), step_pass]), "at="),
            ("backward stamp", "\n".join([profile_line(10, trees=450.0), window_line(10, 1, "5.0"), profile_line(5, trees=450.0), window_line(5, 2, "10.0"), step_pass]), "timestamps"),
        )
        with tempfile.TemporaryDirectory() as folder:
            good = self.write(folder, "before.log", run_log(trees=2400.0))
            for label, bad_text, expected_reason in bad_cases:
                with self.subTest(case=label):
                    bad = self.write(folder, f"{label.replace(' ', '_')}.log", bad_text)
                    buf = io.StringIO()
                    with contextlib.redirect_stdout(buf):
                        code = w.main([good, bad])
                    out = buf.getvalue()
                    self.assertNotEqual(code, 0, out)
                    self.assertIn("trees_ms:", out)
                    self.assertIn("UNVERIFIED", out)
                    self.assertIn(expected_reason, out)
                    self.assertNotIn(": PASS", out)
                    self.assertNotIn(": FAIL", out)

    def test_a_missing_file_or_a_log_of_another_run_exits_two(self):
        with tempfile.TemporaryDirectory() as folder:
            self.assertEqual(w.main([str(Path(folder) / "none.log")]), 2)
            self.assertEqual(w.main([self.write(folder, "other.log", "nothing here")]), 2)

    def test_no_argument_or_three_exit_two(self):
        self.assertEqual(w.main([]), 2)
        self.assertEqual(w.main(["a", "b", "c"]), 2)


class Manifest1717Tests(unittest.TestCase):
    def test_1717_manifest_loads_and_matches_trial_lines_and_human_check(self):
        manifest_path = Path(__file__).resolve().parents[1] / "ingame_checks" / "1717.toml"
        manifest = iv.load_manifest(manifest_path, 1717)
        self.assertEqual([c.id for c in manifest.checks], ["taom.warg.trial-full"])
        check = manifest.checks[0]
        self.assertTrue(any(p.search(stamp(35) + "[SeatTrial] step=warg_full result=PASS frames=1000") for p in check.passes))
        self.assertTrue(any(p.search(profile_line(10)) for p in check.passes))
        self.assertTrue(any(p.search(stamp(35) + "[SeatTrial] step=warg_full result=FAIL why=wargs") for p in check.fails))
        self.assertTrue(any(p.search("[2026-12-03 10:01:30] [ERROR] [Warg] HandleWargTargetHit error (x)") for p in check.fails))
        self.assertTrue(any("wargs bite as often as before" in h.lower() for h in manifest.human))


if __name__ == "__main__":
    unittest.main()
