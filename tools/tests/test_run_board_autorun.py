#!/usr/bin/env python
"""tools/run_board_autorun.py: the arm file, the judge and the names it shares with the C# side, with no game.

Run:  python -m unittest tools.tests.test_run_board_autorun
"""
import contextlib
import io
import os
import re
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import run_board_autorun as board  # noqa: E402
import run_fords_autorun as runner  # noqa: E402

AUTORUN = Path(__file__).resolve().parents[2] / "Main" / "Features" / "BoardIsSet" / "Autorun"
MATCH = "result=West reason=ArmyBroken round=6 points=4:2 orders=90 refused=0 seconds=300 felled=41 shots=60 late=0 looks=90 wrong=0"


def done(**changes):
    return {"reason": "final", "match": MATCH, **changes}


class ArmFileTests(unittest.TestCase):
    def test_arm_text_holds_every_key_the_game_reads(self):
        known, _ = board.parse(["--west", "erebor", "--seed", "7"])
        text = board.arm_text("E:/x", known, 900)
        self.assertIn("west=erebor\neast=mordor\nseed=7\npictures=60\nwall_limit_seconds=900\nout=E:/x\n", text)
        plan = (AUTORUN / "BoardAutorunPlan.cs").read_text(encoding="utf-8")
        for key in (line.split("=")[0] for line in text.splitlines()):
            self.assertIn(f'"{key}"', plan)

    def test_every_flag_writes_a_key_the_game_reads_and_the_game_reads_no_other(self):
        known, _ = board.parse(["--scene", "s", "--west-troops", "a", "--east-troops", "b", "--no-panel", "--view-height", "9",
                                "--strike-camera", "--click-seconds", "0.5", "--again", "--by-hand", "--match-speed", "4",
                                "--looks", "x", "--then-match"])
        lines = board.arm_text("E:/x", known, 900).splitlines()
        pairs = dict(line.split("=", 1) for line in lines)
        self.assertEqual(len(lines), len(pairs), "every pair of arm_text is written once")
        plan = (AUTORUN / "BoardAutorunPlan.cs").read_text(encoding="utf-8")
        self.assertEqual(set(re.findall(r'(?:Text|Number)\("([a-z_]+)"', plan)), set(pairs))
        self.assertEqual({"west": "gondor", "east": "mordor", "scene": "s", "seed": "1721", "pictures": "60", "west_troops": "a",
                          "east_troops": "b", "no_panel": "1", "again": "1", "click_seconds": "0.5", "view_height": "9.0",
                          "strike_camera": "1", "by_hand": "1", "speed": "4", "looks": "x", "then_match": "1",
                          "wall_limit_seconds": "900", "out": "E:/x"}, pairs)

    def test_the_looks_go_to_the_game_without_spaces(self):
        known, _ = board.parse(["--looks", "harondor, mordor2 ,"])
        self.assertIn("looks=harondor,mordor2\n", board.arm_text("E:/x", known, 900))
        self.assertEqual(2, board.look_count(known))

    def test_names_are_those_of_the_driver(self):
        self.assertIn(f'"{board.ENV_VAR}"', (AUTORUN / "BoardAutorunPlan.cs").read_text(encoding="utf-8"))
        driver = (AUTORUN / "BoardAutorunDriver.cs").read_text(encoding="utf-8")
        self.assertIn(f'"{board.DONE_FILE}"', driver)
        self.assertIn(f'"{board.STATUS_FILE}"', driver)

    def test_looks_then_the_match_arm_both_and_judge_the_match(self):
        looks_only, _ = board.parse(["--looks", "harondor,mordor2"])
        both, _ = board.parse(["--looks", "harondor,mordor2", "--then-match", "--by-hand"])
        self.assertIn("then_match=1\n", board.arm_text("E:/x", both, 900))
        self.assertNotIn("then_match", board.arm_text("E:/x", looks_only, 900))
        self.assertIn('"then_match"', (AUTORUN / "BoardAutorunPlan.cs").read_text(encoding="utf-8"))
        self.assertEqual((False, True, True), (board.plays_a_match(looks_only), board.plays_a_match(both), board.plays_a_match(board.parse([])[0])))

    def test_unknown_arguments_go_to_the_shared_runner(self):
        _, rest = board.parse(["--dry-run", "--require-idle-minutes", "0"])
        self.assertEqual(["--dry-run", "--require-idle-minutes", "0"], rest)

    def test_a_flag_of_the_fords_runner_that_the_board_drops_is_refused(self):
        for flag in (["--speed", "10"], ["--screenshots", "5"], ["--west-ai"], ["--live-seconds=30"]):
            with self.subTest(flag=flag), contextlib.redirect_stderr(io.StringIO()) as err:
                with self.assertRaises(SystemExit) as raised:
                    board.parse(flag)
                self.assertEqual(2, raised.exception.code)
                self.assertIn("not a flag of this runner", err.getvalue())

    def test_help_is_the_boards_own(self):
        with contextlib.redirect_stdout(io.StringIO()) as out, self.assertRaises(SystemExit) as raised:
            board.parse(["--help"])
        self.assertEqual(0, raised.exception.code)
        self.assertIn("The Board Is Set", out.getvalue())
        self.assertIn("--match-speed", out.getvalue())
        self.assertNotIn("Fords of War match", out.getvalue())


class JudgeTests(unittest.TestCase):
    def test_a_finished_match_with_a_clean_log_passes(self):
        self.assertEqual(0, board.judge(done(), None, "[INFO] [BoardIsSet] fine")[0])

    def test_each_fault_fails(self):
        for changes, text in (
            ({"reason": "wall-limit"}, ""),
            ({"match": MATCH.replace("result=West", "result=unfinished")}, ""),
            ({"match": MATCH.replace("refused=0", "refused=1")}, ""),
            ({"match": MATCH.replace("wrong=0", "wrong=2 first=round3;#1:rules=4,field=5")}, ""),
            ({"match": ""}, ""),
            ({}, "[2026-12-03 10:00:00] [ERROR] [BoardIsSet] an act failed"),
            ({"reason": "no-start"}, ""),
            ({}, f"{MATCH_LINE}\n{AGAIN.replace('refused=0', 'refused=1')}"),
            ({}, f"{MATCH_LINE}\n[2026-12-04 01:02:00] [ERROR] [CrashReport] captured an exception"),
        ):
            with self.subTest(changes=changes, text=text):
                self.assertEqual(1, board.judge(done(**changes), None, text)[0])

    def test_a_run_that_did_not_end_says_what_the_log_says(self):
        verdict = board.judge({"reason": "no-start"}, None, ERROR)
        self.assertEqual(1, verdict[0])
        self.assertIn("reason=no-start; the log says: ", verdict[1])
        self.assertIn("an act failed", verdict[1])

    def test_the_log_must_be_of_this_checkout(self):
        sha = "fc010a66a4f937c2e1d42702072e05960b678ec4"
        stamp = f"[2026-12-04 00:57:55] [INFO] [BuildStamp] TAOM=v2.0.0.0 build.20261204-095657Z+{sha} TAOM.Dependencies=v0.1.0.0 build.20261204-095657Z+{sha} (pair OK)"
        self.assertEqual(1, board.judge(done(), None, MATCH_LINE, checkout=(sha, {}))[0], "a log with no stamp")
        self.assertEqual(1, board.judge(done(), None, f"{stamp}\n{MATCH_LINE}", checkout=("0" * 40, {}))[0], "another commit")
        self.assertEqual(0, board.judge(done(), None, f"{stamp}\n{MATCH_LINE}", checkout=(sha, {}))[0])

    def test_no_done_file_and_no_log_fail(self):
        self.assertEqual(1, board.judge({}, None, "")[0])
        self.assertEqual(1, board.judge(done(), None, None)[0])

    def test_a_look_only_run_reads_the_log_too(self):
        self.assertEqual(0, board.judge(done(match=""), None, "[INFO] [BoardIsSet] fine", looks=True)[0])
        self.assertEqual(1, board.judge(done(match=""), None, ERROR, looks=True)[0])
        self.assertEqual(1, board.judge(done(match=""), None, None, looks=True)[0])

    def test_a_look_whose_field_differs_from_the_rules_fails_even_when_the_match_is_clean(self):
        log = f"{LOOK.replace('wrong=0', 'wrong=1 first=round0;#3:rules=5,field=4')}\n{MATCH_LINE}"
        self.assertEqual(1, board.judge(done(match=""), None, log, looks=True)[0])
        self.assertEqual(1, board.judge(done(), None, log)[0])
        self.assertEqual(0, board.judge(done(), None, f"{LOOK}\n{MATCH_LINE}")[0])

    def test_each_look_needs_its_count_line_and_a_wrong_count_fails(self):
        self.assertEqual(0, board.judge(done(match=""), None, f"{COUNTED}\n{COUNTED}", looks=True, look_count=2)[0])
        one = board.judge(done(match=""), None, COUNTED, looks=True, look_count=2)
        self.assertEqual(1, one[0])
        self.assertIn("1 of 2 looks", one[1])
        wrong = COUNTED.replace("the field shows the soldiers of the rules", "WRONG #3:rules=5,field=4")
        self.assertEqual(1, board.judge(done(match=""), None, f"{COUNTED}\n{wrong}", looks=True, look_count=2)[0])
        self.assertEqual(1, board.judge(done(), None, f"{COUNTED}\n{MATCH_LINE}", look_count=2)[0], "the looks before a match count too")

    def test_a_hand_line_that_says_wrong_or_fail_fails(self):
        for line in (MOVED.replace(" ok", " WRONG"), POINTER.replace(": pass", ": FAIL")):
            with self.subTest(line=line):
                self.assertEqual(1, board.judge(done(), None, f"{HAND}\n{line}", hand_pictures=True)[0])

    def test_a_hand_match_with_pictures_needs_a_pointer_pass_a_popup_and_a_forecast(self):
        self.assertEqual(0, board.judge(done(), None, HAND, hand_pictures=True)[0])
        for missing, word in ((POINTER, "pointer"), (POPUP, "popup"), (FORECAST, "forecast")):
            with self.subTest(missing=word):
                verdict = board.judge(done(), None, HAND.replace(missing, ""), hand_pictures=True)
                self.assertEqual(1, verdict[0])
                self.assertIn(word, verdict[1])
        self.assertEqual(0, board.judge(done(), None, "[INFO] [BoardIsSet] fine")[0], "without the hand nothing of it is asked")

    def test_main_asks_for_the_hand_lines_only_with_the_hand_and_pictures(self):
        self.assertEqual((True, False, False), tuple(board.hand_pictures(board.parse(args)[0]) for args in (
            ["--by-hand"], ["--by-hand", "--pictures", "0"], [])))

    def test_main_counts_the_looks_it_armed(self):
        self.assertEqual((2, 0), tuple(board.look_count(board.parse(args)[0]) for args in (["--looks", "harondor,mordor2"], [])))


class ResultsAndCollectTests(unittest.TestCase):
    def _set_runner_attr(self, name, value):
        self.enterContext(mock.patch.object(runner, name, value))

    def test_show_results_prints_board_lines_and_no_final_header(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        log = Path(tmp.name) / "taom_debug.log"
        check_line = "[2026-12-04 01:00:05] [INFO] [Check] id=taom.board-is-set.match result=pass result=West"
        stamp_line = "[2026-12-04 00:57:55] [INFO] [BuildStamp] TAOM=v2.0.0.0 (pair OK)"
        army_line = "[2026-12-04 00:58:00] [INFO] [BoardIsSet][Army] West #1 x role=line"
        other_check = "[2026-12-04 00:58:36] [INFO] [Check] id=taom.troop-roles.armed result=pass"
        late_stamp = "[2026-12-04 01:00:20] [INFO] [BuildStamp] TAOM=v9 (later)"
        log.write_text("\n".join([
            "[2026-12-04 00:57:50] [INFO] unrelated noise",
            stamp_line,
            army_line,
            other_check,
            MATCH_LINE,
            check_line,
            "[2026-12-04 01:00:10] [INFO] [Shutdown] clean module unload",
            late_stamp,
        ]) + "\n", encoding="utf-8")
        said = []
        with contextlib.redirect_stdout(io.StringIO()) as out:
            board.show_results("reason=final\nmatch=ok\n", log, None, said.append)
        printed = out.getvalue()
        self.assertIn(f"---- {board.DONE_FILE} ----", printed)
        self.assertIn("reason=final", printed)
        self.assertIn(MATCH_LINE, printed)
        self.assertIn(check_line, printed)
        self.assertIn(stamp_line, printed)
        for line in ("unrelated noise", army_line, other_check, late_stamp):
            self.assertNotIn(line, printed)
        self.assertNotIn("final=1", printed)
        self.assertEqual(["clean module unload line: present"], said)

    def test_show_results_prints_the_check_id_the_mode_writes(self):
        source = Path(__file__).resolve().parents[2] / "Main" / "Features" / "BoardIsSet" / "BoardRunReport.cs"
        written = re.search(r'const string CheckId = "([^"]+)"', source.read_text(encoding="utf-8")).group(1)
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        log = Path(tmp.name) / "taom_debug.log"
        line = f"[2026-12-04 01:00:05] [INFO] [Check] id={written} result=pass"
        log.write_text(line + "\n", encoding="utf-8")
        with contextlib.redirect_stdout(io.StringIO()) as out:
            board.show_results("reason=final\n", log, None, [].append)
        self.assertIn(line, out.getvalue(), "BoardRunReport.CheckId and the printout name another check")

    def test_show_results_reports_absent_stamp_and_unload(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        log = Path(tmp.name) / "taom_debug.log"
        log.write_bytes(b"[INFO] noise \xff\r\n" + MATCH_LINE.encode() + b"\r\n")
        said = []
        with contextlib.redirect_stdout(io.StringIO()) as out:
            board.show_results("reason=final\n", log, None, said.append)
        self.assertIn(MATCH_LINE, out.getvalue(), "a byte that is not UTF-8 stops the printout")
        self.assertIn("no [BuildStamp] line", out.getvalue())
        self.assertEqual(["clean module unload line: ABSENT"], said)

    def test_main_replaces_show_results_and_disables_report_copy(self):
        for name in ("ENV_VAR", "DONE_FILE", "STATUS_FILE", "RUNS_ROOT", "COPIES_REPORT", "arm_text_for", "judge", "show_results"):
            self._set_runner_attr(name, getattr(runner, name, None))
        with mock.patch.object(board.autorun_build, "read_checkout_for_launch", return_value=(("0" * 40, {}), None)), \
                mock.patch.object(runner, "main", return_value=0):
            code = board.main(["--dry-run"])
        self.assertEqual(0, code)
        self.assertIs(board.show_results, runner.show_results)
        self.assertFalse(runner.COPIES_REPORT)


ERROR = "[2026-12-03 10:00:00] [ERROR] [BoardIsSet] an act failed"
MATCH_LINE = f"[2026-12-04 01:00:00] [INFO] [BoardIsSet][Match] {MATCH}"
AGAIN = "[2026-12-04 01:01:00] [INFO] [BoardIsSet][Match] result=unfinished reason=none round=1 points=0:0 orders=3 refused=0 seconds=25 felled=0 shots=0 late=0 looks=3 wrong=0"
LOOK = "[2026-12-04 00:58:00] [INFO] [BoardIsSet][Match] result=unfinished reason=none round=0 points=0:0 orders=0 refused=0 seconds=0 felled=0 shots=0 late=0 looks=1 wrong=0"
MOVED = "[2026-12-04 01:00:01] [INFO] [BoardIsSet][Hand] a squad moved at the muster: rules (2,3), its soldiers 0.4 m from that hex ok"
POINTER = "[2026-12-04 01:00:02] [INFO] [BoardIsSet][Hand] pointer check: aimed at (4,4) at 812,604 px, the pointer at 812,604 px meets the ground in (4,4), 0.3 m from its centre: pass"
FORECAST = "[2026-12-04 01:00:03] [INFO] [BoardIsSet][Hand] hud_hand_04_attack.bmp: squad 3 on 14, charged=True charge stopped=False own ground=None their ground=Wood"
POPUP = "[2026-12-04 01:00:02] [INFO] [BoardIsSet][Hand] the popup opens over (4,4) (Wood)"
HAND = f"{MOVED}\n{POPUP}\n{POINTER}\n{FORECAST}"
COUNTED = "[2026-12-04 00:58:00] [INFO] [BoardIsSet][Look] battle_terrain_biome_053: 12 squads counted, the field shows the soldiers of the rules"


if __name__ == "__main__":
    unittest.main()
