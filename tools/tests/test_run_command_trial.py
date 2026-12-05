#!/usr/bin/env python
"""tools/run_command_trial.py: the judge, the build check, the arguments and one whole run with a fake game.

Run:  python -m unittest tools.tests.test_run_command_trial
"""
import contextlib
import io
import os
import re
import statistics
import subprocess
import sys
import tempfile
import unittest
from datetime import datetime
from pathlib import Path
from types import SimpleNamespace
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import autorun_build  # noqa: E402
import run_command_trial as trial  # noqa: E402
import run_fords_autorun as runner  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
TRIAL_SOURCE = REPO / "Client" / "Features" / "SeatOfSeeing" / "Trial"
DOMAIN_SOURCE = REPO / "Main" / "Features" / "SeatOfSeeing" / "Domain"
STEPS_SOURCE = DOMAIN_SOURCE / "SeatTrialRows.cs"
MARSHAL_DOMAIN_SOURCE = REPO / "Main" / "Features" / "MarshalsWord" / "Domain"
MARSHAL_STEPS_SOURCE = MARSHAL_DOMAIN_SOURCE / "MarshalTrialRows.cs"
MARSHAL_TRIAL_SOURCE = REPO / "Client" / "Features" / "MarshalsWord" / "Trial"

FINAL = {"reason": "final", "started": "2026-11-04T10:00:00"}
HEAD = "1735f2add88c0aa640afe3a1cdbb2dfa88b0dddc"
BUILT = datetime(2026, 11, 4, 9, 11, 4)

# The stamp line of the first real run (E:/Temp/command-trial-runs/20261104-031119): UTC build time 09:11:04, the log's own clock 03:11 local.
STAMP_LINE = ("[2026-11-04 03:11:29] [INFO] [BuildStamp] TAOM=v2.0.0.0 build.20261104-091104Z+1735f2add88c0aa640afe3a1cdbb2dfa88b0dddc.dirty "
              "TAOM.Dependencies=v0.1.0.0 build.20261104-091104Z+1735f2add88c0aa640afe3a1cdbb2dfa88b0dddc.dirty (pair OK)")
# The same build with a clean tree: a clean stamp is the default of full_log, because a dirty one needs a changed file to be this checkout.
CLEAN_STAMP_LINE = STAMP_LINE.replace(".dirty", "")
UNLOAD_LINE = "[2026-11-04 03:12:21] [INFO] [Shutdown] clean module unload"
OLDER_CHANGE = {"Main/a.cs": datetime(2026, 11, 4, 9, 0, 0)}

# The steps that run had: stage S1's six, the first six names of the table. Its lines are a stage S1 run, so it is judged against these.
S1_STEPS = trial.SEAT_STEPS[:6]

# A real run (E:/Temp/command-trial-runs/20261104-042903), copied from its log: the build stamp, the six step lines and the unload line.
REAL_RUN_LINES = (
    "[2026-11-04 04:29:13] [INFO] [BuildStamp] TAOM=v2.0.0.0 build.20261104-102854Z+1735f2add88c0aa640afe3a1cdbb2dfa88b0dddc.dirty "
    "TAOM.Dependencies=v0.1.0.0 build.20261104-102854Z+1735f2add88c0aa640afe3a1cdbb2dfa88b0dddc.dirty (pair OK)",
    "[2026-11-04 04:29:47] [INFO] [SeatTrial] step=refuse_in_deployment result=PASS taken=1 mode=Deployment state=Off",
    "[2026-11-04 04:29:55] [INFO] [SeatTrial] step=enter result=PASS rising=1 seated=1 frames=244 controller=Player",
    "[2026-11-04 04:29:57] [INFO] [SeatTrial] step=fly result=PASS moved=60.0 expected=59.9 height=22.0 seconds=2.0",
    "[2026-11-04 04:29:58] [INFO] [SeatTrial] step=hero_stands result=PASS speed=0.0 seconds=1.5",
    "[2026-11-04 04:29:59] [INFO] [SeatTrial] step=leave_glide result=PASS glide=1 before=55.0 after=37.1 near=10.0 seconds=0.4",
    "[2026-11-04 04:30:00] [INFO] [SeatTrial] step=reenter_keeps_height result=PASS before=22.0 after=22.0",
    "[2026-11-04 04:30:01] [INFO] [Shutdown] clean module unload",
)


def pass_line(step, facts="x=1", level="INFO"):
    return f"[2026-11-04 10:01:00] [{level}] [SeatTrial] step={step} result=PASS {facts}"


def fail_line(step, facts="reason=timeout"):
    return f"[2026-11-04 10:01:00] [WARNING] [SeatTrial] step={step} result=FAIL {facts}"


def full_log(skip=(), extra=(), stamp=CLEAN_STAMP_LINE, unload=True):
    rows = [stamp] if stamp else []
    rows += [pass_line(step) for step in trial.STEPS if step not in skip]
    rows += list(extra)
    if unload:
        rows.append(UNLOAD_LINE)
    return "\n".join(rows)


def judge(done, report_json, log_text=None, *, head=HEAD, changed=None, **kwargs):
    """trial.judge over a launch checkout of this HEAD and a clean tree (no changed file), unless a test says otherwise."""
    return trial.judge(done, report_json, log_text, checkout=(head, changed or {}), **kwargs)


RUNNER_NAMES = ("ENV_VAR", "DONE_FILE", "STATUS_FILE", "RUNS_ROOT", "judge", "arm_text_for")


def restoring_runner(**patches):
    """Patches module globals of the Fords runner and puts every one back afterwards: main() sets six of them, and other tests in the same
    process read them."""
    keep = {name: getattr(runner, name) for name in RUNNER_NAMES}
    keep.update(patches)
    return mock.patch.multiple(runner, **keep)


class JudgeTests(unittest.TestCase):

    def test_no_done_file_fails(self):
        self.assertEqual(judge(None, None, full_log())[0], 1)

    def test_a_full_log_with_reason_final_passes(self):
        code, why = judge(FINAL, None, full_log())
        self.assertEqual(code, 0, why)
        self.assertIn(str(len(trial.STEPS)), why)

    def test_the_pass_text_names_the_build_it_judged(self):
        code, why = judge(FINAL, None, full_log())
        self.assertEqual(code, 0, why)
        self.assertIn("1735f2add built", why)
        self.assertIn("20261104-091104", why)
        code, why = judge(FINAL, None, full_log(stamp=STAMP_LINE), changed=OLDER_CHANGE)
        self.assertEqual(code, 0, why)
        self.assertIn("1735f2add.dirty", why)

    def test_a_reason_other_than_final_fails_by_name(self):
        for reason in ("live_limit", "never_live", "wall_limit", "mission_closed", "start_refused", "start_failed", "script_failed", "exit_stalled", "final+exit_stalled"):
            self.assertEqual(judge({"reason": reason}, None, full_log()), (1, f"reason={reason}"), reason)

    def test_a_done_file_with_no_reason_fails(self):
        self.assertEqual(judge({}, None, full_log())[0], 1)

    def test_no_log_fails(self):
        self.assertEqual(judge(FINAL, None, None)[0], 1)
        self.assertEqual(judge(FINAL, None, "")[0], 1)

    def test_any_fail_line_fails_and_names_the_step(self):
        log = full_log(skip=("fly",), extra=(fail_line("fly"),))
        code, why = judge(FINAL, None, log)
        self.assertEqual(code, 1)
        self.assertIn("fly", why)
        self.assertIn("FAIL", why)

    def test_a_fail_line_beats_a_pass_line_of_the_same_step_in_either_order(self):
        passing_then_failing = full_log(extra=(fail_line("enter"),))
        failing_then_passing = "\n".join([CLEAN_STAMP_LINE, fail_line("enter"), full_log().replace(CLEAN_STAMP_LINE + "\n", "", 1)])
        for log in (passing_then_failing, failing_then_passing):
            code, why = judge(FINAL, None, log)
            self.assertEqual(code, 1)
            self.assertIn("enter", why)

    def test_a_result_fail_line_of_any_tag_fails(self):
        log = full_log(extra=("[2026-11-04 10:01:05] [WARNING] [OtherFeature] something result=FAIL else",))
        code, why = judge(FINAL, None, log)
        self.assertEqual(code, 1)
        self.assertIn("something result=FAIL", why)

    def test_each_missing_step_line_fails_by_name(self):
        for step in trial.STEPS:
            code, why = judge(FINAL, None, full_log(skip=(step,)))
            self.assertEqual(code, 1, step)
            self.assertIn(step, why)

    def test_a_step_named_only_in_the_armed_line_is_still_missing(self):
        log = full_log(skip=("fly",), extra=("[2026-11-04 10:00:31] [INFO] [SeatTrial] armed: steps=fly out=E:/x",))
        code, why = judge(FINAL, None, log)
        self.assertEqual(code, 1)
        self.assertIn("fly", why)

    def test_only_the_steps_that_were_armed_are_required(self):
        log = "\n".join([CLEAN_STAMP_LINE, pass_line("enter"), pass_line("fly"), UNLOAD_LINE])
        self.assertEqual(judge(FINAL, None, log, steps=("enter", "fly"))[0], 0)
        self.assertEqual(judge(FINAL, None, log, steps=("enter", "fly", "hero_stands"))[0], 1)

    def test_a_crash_report_block_fails_even_before_the_start(self):
        block = "[2026-11-04 09:59:59] [ERROR] [CrashReport] swallowed during the mission load"
        if runner.crash_report_line(block, None) is None:
            self.fail("the sample line does not match the runner's CrashReport pattern")
        code, why = judge(FINAL, None, full_log(extra=(block,)))
        self.assertEqual(code, 1)
        self.assertIn("CrashReport", why)

    def test_a_crash_report_info_line_is_only_a_startup_note(self):
        note = "[2026-11-04 10:00:00] [INFO] [CrashReport] handler installed"
        self.assertEqual(judge(FINAL, None, full_log(extra=(note,)))[0], 0)

    def test_a_seat_fault_check_line_fails_the_run(self):
        check = "[2026-11-04 10:01:04] [INFO] [Check] id=taom.seat-of-seeing.fault result=fail mission=1 error=NullReferenceException"
        code, why = judge(FINAL, None, full_log(extra=(check,)))
        self.assertEqual(code, 1)
        self.assertIn("taom.seat-of-seeing.fault", why)

    def test_another_features_failed_check_does_not_fail_the_run(self):
        check = "[2026-11-04 10:01:04] [WARNING] [Check] id=taom.other.thing result=fail mission=1"
        self.assertEqual(judge(FINAL, None, full_log(extra=(check,)))[0], 0)

    def test_a_passing_seat_check_line_is_not_a_failure(self):
        check = "[2026-11-04 10:01:04] [INFO] [Check] id=taom.seat-of-seeing.enter result=pass mission=1 blend=1"
        self.assertEqual(judge(FINAL, None, full_log(extra=(check,)))[0], 0)

    def test_the_fail_scan_cannot_pass_by_matching_nothing(self):
        """A sweep that returns zero proves nothing until it has seen a known instance."""
        self.assertEqual(judge(FINAL, None, full_log(extra=(fail_line("leave_glide"),)))[0], 1)
        self.assertEqual(judge(FINAL, None, full_log())[0], 0)

    def test_a_log_without_the_clean_unload_line_fails(self):
        code, why = judge(FINAL, None, full_log(unload=False))
        self.assertEqual(code, 1)
        self.assertIn("clean module unload", why)
        self.assertEqual(judge(FINAL, None, full_log(unload=True))[0], 0)

    def test_a_deploy_that_is_not_this_checkout_fails_the_run(self):
        for log, named in ((full_log(stamp=None), "BuildStamp"),
                           (full_log(stamp=STAMP_LINE.replace("1735f2add88c0aa640afe3a1cdbb2dfa88b0dddc", "0000000deadbeef")), "0000000de")):
            code, why = judge(FINAL, None, log)
            self.assertEqual(code, 1, named)
            self.assertIn(named, why)
        code, why = judge(FINAL, None, full_log(stamp=STAMP_LINE),
                          changed={"Client/Features/SeatOfSeeing/Trial/CommandTrialScript.cs": datetime(2026, 11, 4, 9, 30)})
        self.assertEqual(code, 1)
        self.assertIn("CommandTrialScript.cs", why)

    def test_the_newest_real_run_passes_and_one_step_turned_to_fail_does_not(self):
        """The judge on lines the game itself wrote, not lines this file made: a format drift fails here before a run does."""
        changed = {"Client/Features/SeatOfSeeing/Trial/CommandTrialScript.cs": datetime(2026, 11, 4, 10, 0, 0)}
        log = "\n".join(REAL_RUN_LINES)
        code, why = judge(FINAL, None, log, steps=S1_STEPS, changed=changed)
        self.assertEqual(code, 0, why)
        self.assertIn(f"{len(S1_STEPS)} steps with a PASS line", why)

        broken = log.replace("step=fly result=PASS", "step=fly result=FAIL")
        self.assertNotEqual(broken, log)
        code, why = judge(FINAL, None, broken, steps=S1_STEPS, changed=changed)
        self.assertEqual(code, 1)
        self.assertIn("fly", why)

    def test_the_real_run_lines_carry_the_tables_steps_in_order(self):
        names = [match.group(1) for match in map(trial.STEP_LINE.search, REAL_RUN_LINES) if match]
        self.assertEqual(tuple(names), S1_STEPS)

    def test_a_log_of_stage_one_alone_misses_every_later_step_by_name(self):
        """The same real lines judged against the whole table: every later step has no line, so the run fails."""
        code, why = judge(FINAL, None, "\n".join(REAL_RUN_LINES), changed={"Main/a.cs": datetime(2026, 11, 4, 10, 0, 0)})
        self.assertEqual(code, 1)
        for step in trial.STEPS[6:]:
            self.assertIn(step, why)


class MarshalJudgeTests(unittest.TestCase):
    """The judge reads Marshal's Word's own failure lines, as it reads the Seat's: a failed check line, a Patch141 apply failure and the thread guard."""

    def test_a_failed_marshal_check_line_fails_the_run_and_names_the_check(self):
        check = "[2026-11-04 10:01:04] [WARNING] [Check] id=taom.marshals-word.volley-hold result=fail mission=1 company=1 holding=6 shots=3"
        code, why = judge(FINAL, None, full_log(extra=(check,)))
        self.assertEqual(code, 1)
        self.assertIn("taom.marshals-word.volley-hold", why)

    def test_a_failing_step_and_a_failed_marshal_check_are_named_together_in_the_fail_text(self):
        check = "[2026-11-04 10:01:04] [WARNING] [Check] id=taom.marshals-word.hold-slot result=fail mission=1 company=1 qualified=18 far=7 order=Stop steered=9 closer=3 farther=6"
        step = fail_line("enter", "reason=timeout")
        code, why = judge(FINAL, None, full_log(extra=(step, check)))
        self.assertEqual(code, 1)
        self.assertIn("FAIL lines: enter", why)
        self.assertIn("failed checks: taom.marshals-word.hold-slot", why)

    def test_a_failing_step_with_no_failed_check_names_no_checks(self):
        code, why = judge(FINAL, None, full_log(extra=(fail_line("enter"),)))
        self.assertEqual(code, 1)
        self.assertNotIn("failed checks", why)

    def test_the_fault_check_of_marshals_word_fails_the_run(self):
        check = "[2026-11-04 10:01:04] [INFO] [Check] id=taom.marshals-word.fault result=fail mission=1 error=NullReferenceException"
        code, why = judge(FINAL, None, full_log(extra=(check,)))
        self.assertEqual(code, 1)
        self.assertIn("taom.marshals-word.fault", why)

    def test_a_passing_marshal_check_line_and_a_skip_line_are_not_failures(self):
        for result in ("pass", "skip"):
            check = f"[2026-11-04 10:01:04] [INFO] [Check] id=taom.marshals-word.march-spread result={result} mission=1"
            self.assertEqual(judge(FINAL, None, full_log(extra=(check,)))[0], 0, result)

    def test_both_features_failed_checks_are_named_together(self):
        seat = "[2026-11-04 10:01:04] [INFO] [Check] id=taom.seat-of-seeing.fault result=fail mission=1"
        marshal = "[2026-11-04 10:01:05] [INFO] [Check] id=taom.marshals-word.fault result=fail mission=1"
        code, why = judge(FINAL, None, full_log(extra=(seat, marshal)))
        self.assertEqual(code, 1)
        self.assertIn("taom.seat-of-seeing.fault", why)
        self.assertIn("taom.marshals-word.fault", why)

    def test_a_patch141_apply_failure_fails_the_run(self):
        error = "[2026-11-04 10:00:05] [ERROR] [PatchApply] Patch141_MarshalsWord FAILED (Harmony stops a category at its first failing class)"
        code, why = judge(FINAL, None, full_log(extra=(error,)))
        self.assertEqual(code, 1)
        self.assertIn("Patch141_MarshalsWord", why)

    def test_every_patch_class_of_the_marshal_category_that_the_applier_skips_fails_the_run(self):
        """The applier writes a skipped class by its full name. The classes of the category are named for what they patch and hold no Patch141_, so the
        names are read out of the source and each is judged as the applier would write it."""
        hooks = REPO / "Main" / "Features" / "MarshalsWord" / "Hooks"
        classes = [match.group(1) for path in hooks.glob("*.cs") for match in re.finditer(
            r"HarmonyPatchCategory\(MarshalsWordModule\.PatchCategory\)\]\s*public static class (\w+)", path.read_text(encoding="utf-8"))]
        self.assertTrue(classes, "the source names the category's classes")
        for name in classes:
            line = f"[2026-11-04 10:00:05] [ERROR] [PatchApply] TAOM.Features.MarshalsWord.Hooks.{name} SKIPPED (its attributes cannot be read, so its patches are off)"
            code, why = judge(FINAL, None, full_log(extra=(line,)))
            self.assertEqual(code, 1, name)
            self.assertIn(name, why)

    def test_the_category_failure_and_a_class_skip_are_read_at_the_error_level_only(self):
        for text in ("Patch141_MarshalsWord FAILED (x)", "TAOM.Features.MarshalsWord.Hooks.MarshalPacePatch SKIPPED (x)"):
            self.assertIsNotNone(trial.MARSHAL_ERROR.search(f"[2026-11-04 10:00:05] [ERROR] [PatchApply] {text}"), text)
            for level in ("WARNING", "INFO"):
                self.assertIsNone(trial.MARSHAL_ERROR.search(f"[2026-11-04 10:00:05] [{level}] [PatchApply] {text}"), (level, text))

    def test_the_marshals_word_mission_time_category_failing_to_apply_fails_the_run(self):
        """The two thrower patches are applied through Patch_MissionTime_MarshalsWord, and the applier writes its name, with no Patch141_ in it."""
        applier = (REPO / "Main" / "PatchCategoryApplier.cs").read_text(encoding="utf-8")
        self.assertIn("[PatchApply] {category} FAILED (Harmony stops a category at its first failing class)", applier, "the text below is the applier's own format")
        for text in ("Patch_MissionTime_MarshalsWord FAILED (x)",):
            code, why = judge(FINAL, None, full_log(extra=(f"[2026-11-05 10:00:05] [ERROR] [PatchApply] {text}",)))
            self.assertEqual(code, 1, text)
            self.assertIn("Patch_MissionTime_MarshalsWord", why)
            for level in ("WARNING", "INFO"):
                self.assertIsNone(trial.MARSHAL_ERROR.search(f"[2026-11-05 10:00:05] [{level}] [PatchApply] {text}"), (level, text))

    def test_every_thrower_patch_class_is_judged_when_the_applier_skips_it(self):
        """The thrower classes carry Patch_MissionTime_MarshalsWord, not Patch141_, so their names are read out of the source and each is judged as the applier writes it."""
        hooks = REPO / "Main" / "Features" / "MarshalsWord" / "Hooks"
        classes = [match.group(1) for path in hooks.glob("*.cs") for match in re.finditer(
            r'HarmonyPatchCategory\("Patch_MissionTime_MarshalsWord"\)\]\s*public static class (\w+)', path.read_text(encoding="utf-8"))]
        self.assertEqual(sorted(classes), ["MarshalThrowerPatch", "MarshalThrowerTimer"])
        for name in classes:
            line = f"[2026-11-05 10:00:05] [ERROR] [PatchApply] TAOM.Features.MarshalsWord.Hooks.{name} SKIPPED (its attributes cannot be read, so its patches are off)"
            code, why = judge(FINAL, None, full_log(extra=(line,)))
            self.assertEqual(code, 1, name)
            self.assertIn(name, why)

    def test_the_thrower_stand_fault_line_fails_the_run_and_the_driver_writes_it_at_the_error_level(self):
        line = "[2026-11-05 10:00:40] [ERROR] [MarshalsWord] the thrower stand failed: System.IndexOutOfRangeException: x"
        code, why = judge(FINAL, None, full_log(extra=[line]))
        self.assertEqual(code, 1)
        self.assertIn("the thrower stand failed", why)
        driver = (REPO / "Main" / "Features" / "MarshalsWord" / "MarshalThrowerDriver.cs").read_text(encoding="utf-8")
        self.assertIn('_logger.LogError("[MarshalsWord] the thrower stand failed: "', driver, "a warning here would pass a run whose stand is off")

    def test_a_hotkey_registration_failure_of_marshals_word_fails_the_run(self):
        """Every step presses by method and an unregistered key reads as not pressed, so only this line tells a run that the Marshal keys are dead."""
        text = "[MarshalsWord] hotkey registration failed, the Marshal's Word keys stay unbound: ArgumentOutOfRangeException: Index was out of range."
        code, why = judge(FINAL, None, full_log(extra=[f"[2026-11-04 10:00:30] [ERROR] {text}"]))
        self.assertEqual(code, 1)
        self.assertIn("hotkey registration failed", why)

    def test_the_line_the_module_writes_for_that_failure_is_at_the_error_level_the_scan_reads(self):
        module = (REPO / "Main" / "Features" / "MarshalsWord" / "MarshalsWordModule.cs").read_text(encoding="utf-8")
        catch = module[module.index("catch (Exception ex)"):]
        self.assertIn("LogError(", catch.split("hotkey registration failed")[0], "a warning here would pass a run whose keys are unbound")
        self.assertNotIn("LogWarning", catch.split("hotkey registration failed")[0])

    def test_a_session_that_could_not_start_fails_the_run(self):
        line = "[2026-11-04 10:00:40] [ERROR] [MarshalsWord] Marshal's Word could not start for this mission: System.InvalidOperationException: x"
        code, why = judge(FINAL, None, full_log(extra=[line]))
        self.assertEqual(code, 1)
        self.assertIn("could not start", why)

    def test_the_marshal_error_scan_needs_the_error_level_before_the_tag(self):
        text = "[MarshalsWord] hotkey registration failed, the keys stay unbound"
        self.assertIsNotNone(trial.MARSHAL_ERROR.search(f"[2026-11-04 10:00:30] [ERROR] {text}"))
        for level in ("WARNING", "INFO"):
            self.assertIsNone(trial.MARSHAL_ERROR.search(f"[2026-11-04 10:00:30] [{level}] {text}"), level)
        self.assertIsNone(trial.MARSHAL_ERROR.search("[2026-11-04 10:00:30] [INFO] [PatchApply] category applied max_category=Patch141_MarshalsWord"))
        self.assertIsNone(trial.MARSHAL_ERROR.search("[2026-11-04 10:01:30] [MarshalsWord] [ERROR] wrong order"))

    def test_the_thread_guards_line_for_a_marshal_site_fails_the_run(self):
        for site in ("MarshalOrderAdapter.Issue", "MarshalOrderAdapter.Mark", "MarshalFireAdapter.Sweep", "MarshalOutlineAdapter.Paint"):
            error = f"[2026-11-04 10:00:05] [ERROR] [TAOM] {site} ran off the main mission thread (thread 7, main 1)"
            code, why = judge(FINAL, None, full_log(extra=(error,)))
            self.assertEqual(code, 1, site)
            self.assertIn(site, why)

    def test_another_features_patch_failure_does_not_fail_the_run(self):
        error = "[2026-11-04 10:00:05] [ERROR] [PatchApply] Patch99_Other FAILED (x)"
        self.assertEqual(judge(FINAL, None, full_log(extra=(error,)))[0], 0)

    def test_a_marshal_step_without_its_line_is_missing_by_name(self):
        code, why = judge(FINAL, None, full_log(skip=("arrive_together",)))
        self.assertEqual(code, 1)
        self.assertIn("arrive_together", why)

    def test_a_marshal_step_fail_line_fails_the_run_and_names_the_step(self):
        code, why = judge(FINAL, None, full_log(extra=(fail_line("queue_two_moves", "captured=0 first_at=nan"),)))
        self.assertEqual(code, 1)
        self.assertIn("queue_two_moves", why)

    def test_only_the_armed_marshal_steps_are_required(self):
        steps = trial.MARSHAL_STEPS[:2]
        log = "\n".join([CLEAN_STAMP_LINE] + [pass_line(step) for step in steps] + [UNLOAD_LINE])
        self.assertEqual(judge(FINAL, None, log, steps=steps)[0], 0)


class SeatErrorLineTests(unittest.TestCase):
    """From stage S2 on, an [ERROR] line of the Seat or its trial fails a run that every step passed."""

    def error_line(self, tag, text="the Seat failed and is off for this mission"):
        return f"[2026-11-04 10:01:30] [ERROR] [{tag}] {text}"

    def test_an_error_line_of_the_seat_fails_the_run_and_is_quoted(self):
        code, why = judge(FINAL, None, full_log(extra=[self.error_line("SeatOfSeeing")]))
        self.assertEqual(code, 1)
        self.assertIn("[SeatOfSeeing]", why)
        self.assertIn("the Seat failed", why)

    def test_an_error_line_of_the_trial_fails_the_run(self):
        code, why = judge(FINAL, None, full_log(extra=[self.error_line("SeatTrial", "the script failed in step fly")]))
        self.assertEqual(code, 1)
        self.assertIn("the script failed in step fly", why)

    def test_an_error_line_of_another_feature_does_not_fail_the_run(self):
        code, why = judge(FINAL, None, full_log(extra=[self.error_line("FordsOfWar")]))
        self.assertEqual(code, 0, why)

    def test_a_warning_of_the_seat_is_not_an_error(self):
        # A level test: the Seat's own failures are written at LogError, so a warning of the Seat is a note and does not fail a passing run.
        code, why = judge(FINAL, None, full_log(extra=["[2026-11-04 10:01:30] [WARNING] [SeatOfSeeing] a note the run survives"]))
        self.assertEqual(code, 0, why)

    def test_a_hotkey_registration_failure_fails_the_run(self):
        """Every step presses by method and an unregistered key reads as not pressed, so only this line tells the run that the keys are dead."""
        text = "hotkey registration failed, the Seat key stays unbound: ArgumentOutOfRangeException: Index was out of range."
        code, why = judge(FINAL, None, full_log(extra=[self.error_line("SeatOfSeeing", text)]))
        self.assertEqual(code, 1)
        self.assertIn("hotkey registration failed", why)

    PATCH_FAILED = ("[2026-11-04 10:00:05] [ERROR] [PatchApply] Patch140_SeatOfSeeing FAILED (Harmony stops a category at its first failing class): "
                    "System.ArgumentException: No such field defined in class MissionFormationTargetSelectionHandler")
    PATCH_SKIPPED = ("[2026-11-04 10:00:05] [ERROR] [PatchApply] TAOM.Client.Features.SeatOfSeeing.Hooks.Patch140_CrosshairArrows SKIPPED "
                     "(its attributes cannot be read, so its patches are off; every other class still applies): System.TypeLoadException")

    def test_a_seat_patch_that_failed_to_apply_fails_the_run(self):
        code, why = judge(FINAL, None, full_log(extra=[self.PATCH_FAILED]))
        self.assertEqual(code, 1)
        self.assertIn("Patch140_SeatOfSeeing FAILED", why)

    def test_a_seat_patch_class_that_was_skipped_fails_the_run(self):
        code, why = judge(FINAL, None, full_log(extra=[self.PATCH_SKIPPED]))
        self.assertEqual(code, 1)
        self.assertIn("Patch140_CrosshairArrows SKIPPED", why)

    def test_another_features_patch_failure_does_not_fail_the_run(self):
        other = "[2026-11-04 10:00:05] [ERROR] [PatchApply] Patch95_FactionUI FAILED (Harmony stops a category at its first failing class): boom"
        info = "[2026-11-04 10:00:05] [INFO] [PatchApply] category applied max_category=Patch140_SeatOfSeeing"
        code, why = judge(FINAL, None, full_log(extra=[other, info]))
        self.assertEqual(code, 0, why)

    def test_the_thread_guards_line_for_a_trial_or_seat_site_fails_the_run(self):
        tail = " (thread 9, main 1). An engine callback here is parked for the next mission tick, which is expected; a TAOM blow is a regression."
        for site in ("CommandTrialHost.Kill", "CommandTrialHost.SelectChosenCompany", "SeatHeroAdapter.StandFast", "SeatHeroAdapter.BeginFighting",
                     "SeatScreenAdapter.TryTake"):
            with self.subTest(site=site):
                line = f"[2026-11-04 10:01:31] [ERROR] [TAOM] {site} ran off the main mission thread" + tail
                code, why = judge(FINAL, None, full_log(extra=[line]))
                self.assertEqual(code, 1)
                self.assertIn(site, why)

    def test_another_features_guard_line_does_not_fail_the_run_at_any_level(self):
        for level in ("ERROR", "WARNING", "INFO"):
            with self.subTest(level=level):
                line = f"[2026-11-04 10:01:31] [{level}] [TAOM] BehaviorTreeMissionLogic.OnAgentDismount ran off the main mission thread (thread 9, main 1)."
                code, why = judge(FINAL, None, full_log(extra=[line]))
                self.assertEqual(code, 0, why)

    def test_the_scan_needs_the_level_and_the_tag_in_that_order(self):
        self.assertIsNotNone(trial.SEAT_ERROR.search(self.error_line("SeatTrial")))
        self.assertIsNone(trial.SEAT_ERROR.search("[2026-11-04 10:01:30] [SeatTrial] [ERROR] wrong order"))
        self.assertIsNone(trial.SEAT_ERROR.search("[2026-11-04 10:01:30] [INFO] [SeatTrial] step=fly result=PASS reason=ok"))
        self.assertIsNone(trial.SEAT_ERROR.search(self.PATCH_FAILED.replace("[ERROR]", "[INFO]")), "a patch line below the error level is not a failure")
        self.assertIsNone(trial.SEAT_ERROR.search("[2026-11-04 10:01:30] [INFO] [Hot] max_category=Patch140_SeatOfSeeing"))


class SessionSwallowedTests(unittest.TestCase):
    """The PASS text carries the [Session] swallowed counts, so a run that passed with a swallowed exception says so."""

    SUMMARY = ("[2026-11-04 10:02:00] [INFO] [Session] summary reason=exit uptime_s=120 checks_pass=7 checks_fail=0 swallowed={n} "
               "shield_swallowed={s} checks_skip=1 errors=0 dropped=0")
    SITE = "[2026-11-04 10:02:00] [INFO] [Session] swallowed feature=SeatOfSeeing site=FaultLatch n=2 first=InvalidOperationException"

    def test_the_pass_text_carries_the_last_summarys_two_counters(self):
        log = full_log(extra=[self.SUMMARY.format(n=0, s=0)])
        code, why = judge(FINAL, None, log)
        self.assertEqual(code, 0, why)
        self.assertIn("[Session] swallowed=0 shield_swallowed=0", why)

    def test_a_swallowed_exception_still_passes_but_the_count_and_the_site_are_in_the_text(self):
        log = full_log(extra=[self.SUMMARY.format(n=2, s=1), self.SITE])
        code, why = judge(FINAL, None, log)
        self.assertEqual(code, 0, why)
        self.assertIn("swallowed=2 shield_swallowed=1", why)
        self.assertIn("SeatOfSeeing.FaultLatch=2", why)

    def test_six_sites_are_all_listed_and_the_first_is_not_dropped(self):
        sites = [self.SITE.replace("feature=SeatOfSeeing site=FaultLatch n=2", f"feature={name} n={n}")
                 for name, n in (("SeatOfSeeing site=Tick", 4), ("Tactics site=A", 3), ("TownScene site=B", 3), ("Siege site=C", 3),
                                 ("Camps site=D", 3), ("Wotr site=E", 2))]
        text = judge(FINAL, None, full_log(extra=[self.SUMMARY.format(n=18, s=0)] + sites))[1]
        self.assertIn("SeatOfSeeing.Tick=4", text)
        for name in ("Tactics.A=3", "TownScene.B=3", "Siege.C=3", "Camps.D=3", "Wotr.E=2"):
            self.assertIn(name, text)

    def test_a_site_written_twice_shows_its_last_count_once(self):
        first = self.SITE.replace("n=2", "n=1")
        text = judge(FINAL, None, full_log(extra=[self.SUMMARY.format(n=3, s=0), first, self.SITE]))[1]
        self.assertEqual(text.count("SeatOfSeeing.FaultLatch"), 1)
        self.assertIn("SeatOfSeeing.FaultLatch=2", text)

    def test_the_error_count_is_in_the_text_when_the_summary_has_one(self):
        log = full_log(extra=[self.SUMMARY.format(n=0, s=0).replace("errors=0", "errors=3")])
        code, why = judge(FINAL, None, log)
        self.assertEqual(code, 0, why)
        self.assertIn("errors=3", why)
        self.assertIn("errors=0", judge(FINAL, None, full_log(extra=[self.SUMMARY.format(n=0, s=0)]))[1])

    def test_the_last_summary_wins(self):
        log = full_log(extra=[self.SUMMARY.format(n=5, s=0), self.SUMMARY.format(n=1, s=0)])
        self.assertIn("swallowed=1 shield_swallowed=0", judge(FINAL, None, log)[1])

    def test_a_log_with_no_summary_says_so_and_still_passes(self):
        code, why = judge(FINAL, None, full_log())
        self.assertEqual(code, 0, why)
        self.assertIn("no [Session] summary line", why)

    def test_the_summary_pattern_reads_the_line_the_game_writes(self):
        """The writer is Main/Core/Logging/OutcomeLog.cs WriteSummary: the two counters are named and ordered there."""
        source = (REPO / "Main" / "Core" / "Logging" / "OutcomeLog.cs").read_text(encoding="utf-8")
        self.assertIn('.Append(" swallowed=")', source)
        self.assertIn('.Append(" shield_swallowed=")', source)
        self.assertLess(source.index('.Append(" swallowed=")'), source.index('.Append(" shield_swallowed=")'))
        self.assertIn("[Session] swallowed feature=", source)


class SourceTieTests(unittest.TestCase):
    """The judge and the arm text name strings the C# side owns. A rewording there would otherwise pass every test here."""

    def test_the_seats_steps_are_the_seats_row_lists_names_in_order(self):
        source = STEPS_SOURCE.read_text(encoding="utf-8")
        self.assertEqual(tuple(re.findall(r'new SeatTrialStep\(\s*"(\w+)"', source)), trial.SEAT_STEPS)

    def test_every_thread_guard_site_of_the_seat_is_one_the_judge_reads(self):
        """A site that the regex does not name would write its line and fail no run. The sites are read out of the code, and a known one proves the scan."""
        files = [REPO / "Client" / "Adapters" / "SeatScreenAdapter.cs", REPO / "Client" / "Adapters" / "SeatCommandAdapter.cs", REPO / "Main" / "Adapters" / "SeatHeroAdapter.cs", *sorted(TRIAL_SOURCE.glob("CommandTrialHost*.cs"))]
        sites = set()
        for path in files:
            source = path.read_text(encoding="utf-8")
            sites.update(re.findall(r'NoteCall\("([\w.]+)"', source))
            sites.update(re.findall(r'NoteWrite\("([\w.]+)"', source))
        for known in ("SeatScreenAdapter.TryTake", "SeatHeroAdapter.StandFast", "CommandTrialHost.Kill"):
            self.assertIn(known, sites, "the scan found a site it must find")
        for added in ("SeatScreenAdapter.ApplyFastTime", "SeatScreenAdapter.StopFastTime", "SeatScreenAdapter.AddSlowRequest",
                      "SeatScreenAdapter.RemoveSlowRequest", "SeatScreenAdapter.SetPanelLift"):
            self.assertIn(added, sites, "stages S6 and S7 guard each native write they make")
        for added in ("SeatCommandAdapter.Select", "SeatCommandAdapter.Charge", "SeatCommandAdapter.UseOrderable", "SeatCommandAdapter.MoveToProbed",
                      "SeatCommandAdapter.LineCommit", "CommandTrialHost.MouseSelectFirstCompany"):
            self.assertIn(added, sites, "the command mouse guards each order and selection it writes")
        for site in sorted(sites):
            with self.subTest(site=site):
                line = f"[2026-11-04 10:00:05] [ERROR] [TAOM] {site} ran off the main mission thread (thread 7, main 1). An engine callback here is parked"
                self.assertTrue(trial.SEAT_ERROR.search(line))

    def test_the_patch_failure_lines_are_the_ones_the_applier_and_the_module_write(self):
        applier = (REPO / "Main" / "PatchCategoryApplier.cs").read_text(encoding="utf-8")
        module = (REPO / "Main" / "Features" / "SeatOfSeeing" / "SeatOfSeeingModule.cs").read_text(encoding="utf-8")
        self.assertIn("$\"[PatchApply] {category} FAILED (", applier)
        self.assertIn("$\"[PatchApply] {name} SKIPPED (", applier)
        self.assertEqual(len(re.findall(r"LogError\(\s*\$\"\[PatchApply\]", applier)), 2, "both are written at LogError")
        category = re.search(r'PatchCategory = "(Patch140_\w+)"', module)
        self.assertIsNotNone(category)
        self.assertTrue(trial.SEAT_ERROR.search(f"[2026-11-04 10:00:05] [ERROR] [PatchApply] {category.group(1)} FAILED (Harmony stops a category"))
        template = re.search(r'\$"(\[PatchApply\] \{category\} FAILED \()', applier)
        self.assertIsNotNone(template)
        fixture = (REPO / "tools" / "tests" / "fixtures" / "ingame_verdict" / "seat_patch_failed.txt").read_text(encoding="utf-8")
        line = next(l for l in fixture.splitlines() if "[PatchApply]" in l)
        self.assertRegex(line, r"\] \[ERROR\] " + re.escape(template.group(1).replace("{category}", category.group(1))))
        self.assertTrue(trial.SEAT_ERROR.search("[2026-11-04 10:00:05] [ERROR] [PatchApply] TAOM.Features.SeatOfSeeing.Hooks.Patch140_CrosshairArrows SKIPPED (its"))
        guard = (REPO / "Main" / "Features" / "AdvancedCombat" / "MissionThreadGuard.cs").read_text(encoding="utf-8")
        self.assertIn("ran off the main mission thread", guard)
        self.assertIn('"[TAOM] {site} ran off', guard.replace("$", ""), "the line starts with the TAOM tag and the site")
        host = (TRIAL_SOURCE / "CommandTrialHost.Seat.cs").read_text(encoding="utf-8")
        hero = (REPO / "Main" / "Adapters" / "SeatHeroAdapter.cs").read_text(encoding="utf-8")
        self.assertIn('NoteCall("SeatHeroAdapter.StandFast", _logger.LogError)', hero)
        self.assertIn('NoteCall("SeatHeroAdapter.BeginFighting", _logger.LogError)', hero)
        screen = (REPO / "Client" / "Adapters" / "SeatScreenAdapter.cs").read_text(encoding="utf-8")
        self.assertIn('NoteCall("SeatScreenAdapter.TryTake", _logger.LogError)', screen)
        self.assertIn('MissionThreadGuard.NoteCall(site, _logger.LogError)', host)

    def test_the_thrower_steps_are_the_ones_the_roster_swaps_javelineers_in_for(self):
        source = (REPO / "Main" / "Features" / "SeatOfSeeing" / "Domain" / "SeatTrialRoster.cs").read_text(encoding="utf-8")
        match = re.search(r"ThrowerSteps = new\[\] \{([^}]*)\}", source)
        self.assertIsNotNone(match)
        self.assertEqual(tuple(re.findall(r"\"(\w+)\"", match.group(1))), trial.THROWER_STEPS)

    def test_every_step_is_a_features_steps_the_seats_then_marshals_word(self):
        self.assertEqual(trial.STEPS, trial.SEAT_STEPS + trial.MARSHAL_STEPS)
        self.assertEqual(len(set(trial.STEPS)), len(trial.STEPS), "no step name is shared by two features")

    def test_the_docstring_points_at_the_heading_of_the_feature_doc_that_lists_the_subsets(self):
        heading = "How to verify in game"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("## " + heading, (REPO / "docs" / "features" / "marshals-word.md").read_text(encoding="utf-8"))

    def test_the_marshal_steps_are_the_marshal_row_lists_names_in_order(self):
        source = MARSHAL_STEPS_SOURCE.read_text(encoding="utf-8")
        self.assertEqual(tuple(re.findall(r'new SeatTrialStep\(\s*"(\w+)"', source)), trial.MARSHAL_STEPS)

    def test_every_marshal_step_has_a_handler_in_one_of_the_four_marshal_script_files(self):
        script = "".join((MARSHAL_TRIAL_SOURCE / name).read_text(encoding="utf-8") for name in ("CommandTrialScript.Marshal.cs", "CommandTrialScript.MarshalM5.cs", "CommandTrialScript.MarshalHold.cs", "CommandTrialScript.MarshalThrowers.cs"))
        registered = tuple(re.findall(r'into\["(\w+)"\] = ', script))
        self.assertEqual(registered, trial.MARSHAL_STEPS)

    def test_the_marshal_fault_scan_matches_every_check_id_marshals_word_writes_and_the_line_the_log_writes(self):
        source = (MARSHAL_DOMAIN_SOURCE / "MarshalChecks.cs").read_text(encoding="utf-8")
        ids = re.findall(r'"(taom\.marshals-word\.[a-z0-9.-]+)"', source)
        self.assertIn("taom.marshals-word.fault", ids)
        self.assertIn("taom.marshals-word.volley-release", ids)
        for check in ids:
            self.assertTrue(trial.MARSHAL_CHECK_FAIL.search(f"[Check] id={check} result=fail mission=1"), check)
        self.assertFalse(trial.MARSHAL_CHECK_FAIL.search("[Check] id=taom.marshals-word.fault result=pass mission=1"))
        self.assertFalse(trial.MARSHAL_CHECK_FAIL.search("[Check] id=taom.seat-of-seeing.fault result=fail mission=1"))

    def test_the_marshal_patch_failure_line_is_the_one_the_applier_writes_for_the_modules_category(self):
        applier = (REPO / "Main" / "PatchCategoryApplier.cs").read_text(encoding="utf-8")
        module = (REPO / "Main" / "Features" / "MarshalsWord" / "MarshalsWordModule.cs").read_text(encoding="utf-8")
        category = re.search(r'PatchCategory = "(Patch141_\w+)"', module)
        self.assertIsNotNone(category)
        template = re.search(r'\$"(\[PatchApply\] \{category\} FAILED \()', applier)
        self.assertIsNotNone(template)
        line = "[2026-11-04 10:00:05] [ERROR] " + template.group(1).replace("{category}", category.group(1))
        self.assertTrue(trial.MARSHAL_ERROR.search(line), line)

    def test_the_marshal_thread_guard_sites_are_the_ones_the_adapters_pass(self):
        guard = (REPO / "Main" / "Features" / "AdvancedCombat" / "MissionThreadGuard.cs").read_text(encoding="utf-8")
        self.assertIn("ran off the main mission thread", guard)
        for adapter, site in (("MarshalOrderAdapter", "MarshalOrderAdapter.Issue"), ("MarshalOrderAdapter", "MarshalOrderAdapter.Mark"),
                              ("MarshalFireAdapter", "MarshalFireAdapter.Sweep"), ("MarshalOutlineAdapter", "MarshalOutlineAdapter.Paint")):
            source = (REPO / "Main" / "Adapters" / f"{adapter}.cs").read_text(encoding="utf-8")
            self.assertIn(f'NoteCall("{site}", _logger.LogError)', source)
            self.assertTrue(trial.MARSHAL_ERROR.search(f"[2026-11-04 10:00:05] [ERROR] [TAOM] {site} ran off the main mission thread"), site)

    def test_the_line_shape_is_the_one_the_game_writes(self):
        source = (DOMAIN_SOURCE / "SeatTrialRules.cs").read_text(encoding="utf-8")
        self.assertIn('"[SeatTrial] step="', source)
        self.assertIn('" result="', source)
        self.assertIn('"PASS"', source)
        self.assertIn('"FAIL"', source)

    def test_the_fault_scan_matches_every_check_id_the_seat_writes_and_the_line_the_log_writes(self):
        ids = re.findall(r'"(taom\.[a-z0-9.-]+)"', (DOMAIN_SOURCE / "SeatChecks.cs").read_text(encoding="utf-8"))
        self.assertIn("taom.seat-of-seeing.fault", ids)
        for check in ids:
            self.assertTrue(trial.SEAT_CHECK_FAIL.search(f"[Check] id={check} result=fail mission=1"), check)
        outcome_log = (REPO / "Main" / "Core" / "Logging" / "OutcomeLog.cs").read_text(encoding="utf-8")
        self.assertIn('"[Check] id=" + id + " result=" + result', outcome_log)

    def test_each_arm_key_is_one_the_options_read(self):
        source = (TRIAL_SOURCE / "CommandTrialOptions.cs").read_text(encoding="utf-8")
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="enter")
        keys = [key for key, _ in trial.arm_pairs(known, "E:/out")]
        self.assertGreaterEqual(len(keys), 5)
        for key in keys:
            self.assertIn(f'case "{key}":', source, key)

    def test_the_file_names_and_the_variable_match_the_game(self):
        autostart = (TRIAL_SOURCE / "CommandTrialAutostart.cs").read_text(encoding="utf-8")
        options = (TRIAL_SOURCE / "CommandTrialOptions.cs").read_text(encoding="utf-8")
        self.assertIn(f'DoneFile = "{trial.DONE_FILE}"', autostart)
        self.assertIn(f'StatusFile = "{trial.STATUS_FILE}"', autostart)
        self.assertIn(f'EnvVar = "{trial.ENV_VAR}"', options)

    def test_the_default_scene_and_limit_are_the_games_defaults(self):
        options = (TRIAL_SOURCE / "CommandTrialOptions.cs").read_text(encoding="utf-8")
        self.assertIn(f'DefaultScene = "{trial.DEFAULT_SCENE}"', options)
        self.assertIn(f"DefaultLiveLimitSeconds = {trial.DEFAULT_LIVE_LIMIT}f", options)

    def test_the_done_reasons_the_wrapper_cites_are_ones_the_game_writes(self):
        source = "".join(path.read_text(encoding="utf-8") for path in TRIAL_SOURCE.glob("*.cs"))
        for reason in ("final", "live_limit", "never_live", "wall_limit", "mission_closed", "start_refused", "start_failed", "script_failed"):
            self.assertIn(f'"{reason}"', source, reason)

    def test_the_done_file_the_game_writes_is_read_by_the_runners_own_parser(self):
        """The same literal as CommandTrialAutostartTests.DoneText_HasTheContractsKeys_InOrder_OnePerLine_WithLfOnly."""
        text = ("reason=final\nrun=1\nreport=none\nlog=E:\\Games\\Logs\\taom_debug_1.log\nlive_seconds=31.4\nwall_seconds=187.3\n"
                "started=2026-11-04T10:00:00.0000000+01:00\nended=2026-11-04T10:03:07.0000000+01:00\n")
        done = runner.parse_done(text)
        self.assertEqual(done["reason"], "final")
        self.assertEqual(done["log"], "E:\\Games\\Logs\\taom_debug_1.log")
        self.assertEqual(done["report"], "none")
        self.assertEqual(done["started"], "2026-11-04T10:00:00.0000000+01:00")
        self.assertEqual(judge(done, None, full_log())[0], 0)

    def test_the_runs_root_is_the_contracts(self):
        self.assertEqual(trial.RUNS_ROOT, r"E:\Temp\command-trial-runs")


class PatchTests(unittest.TestCase):

    def test_importing_the_wrapper_leaves_the_fords_runner_alone(self):
        self.assertEqual(runner.ENV_VAR, "TAOM_FORDS_AUTORUN")
        self.assertEqual(runner.DONE_FILE, "fords_autorun_done.txt")
        self.assertEqual(runner.RUNS_ROOT, r"E:\Temp\fords-runs")

    def test_main_points_the_runner_at_the_trial(self):
        seen = {}

        def fake_main(rest):
            seen.update(env=runner.ENV_VAR, done=runner.DONE_FILE, status=runner.STATUS_FILE, root=runner.RUNS_ROOT,
                        judge=runner.judge, arm=runner.arm_text_for, rest=rest)
            return 7

        with restoring_runner(main=fake_main), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})):
            self.assertEqual(trial.main(["--dry-run"]), 7)
        self.assertEqual(seen["env"], trial.ENV_VAR)
        self.assertEqual(seen["done"], trial.DONE_FILE)
        self.assertEqual(seen["status"], trial.STATUS_FILE)
        self.assertEqual(seen["root"], trial.RUNS_ROOT)
        self.assertEqual(seen["rest"], ["--dry-run"])
        text, limit = seen["arm"]("E:/out", SimpleNamespace(wall_limit=None))
        self.assertIn("out=E:/out\n", text)
        self.assertIn("quit=1\n", text)
        self.assertIn("scene=battle_terrain_a\n", text)
        self.assertNotIn("steps=", text, "no steps key means every step")
        self.assertEqual(limit, runner.DEFAULT_WALL_LIMIT_SECONDS)

    def test_the_judge_the_runner_gets_knows_the_armed_steps_and_the_checkout(self):
        seen = {}

        def fake_main(rest):
            seen["judge"] = runner.judge
            return 0

        # main reads the checkout once at launch and binds it into the judge.
        rows = [STAMP_LINE, pass_line("enter"), pass_line("fly"), UNLOAD_LINE]
        with restoring_runner(main=fake_main), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {"Main/a.cs": datetime(2026, 11, 4, 9, 30)})):
            trial.main(["--steps", "enter,fly"])
            self.assertEqual(seen["judge"](FINAL, None, "\n".join(rows))[0], 1, "Main/a.cs is newer than the build")
        clean_rows = [CLEAN_STAMP_LINE, pass_line("enter"), pass_line("fly"), UNLOAD_LINE]
        with restoring_runner(main=fake_main), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})):
            trial.main(["--steps", "enter,fly"])
            self.assertEqual(seen["judge"](FINAL, None, "\n".join(clean_rows))[0], 0)
            self.assertEqual(seen["judge"](FINAL, None, "\n".join([CLEAN_STAMP_LINE, pass_line("enter"), UNLOAD_LINE]))[0], 1)

    def test_a_wall_limit_flag_reaches_the_arm_text_result(self):
        seen = {}

        def fake_main(rest):
            seen["arm"] = runner.arm_text_for
            return 0

        with restoring_runner(main=fake_main), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})):
            trial.main(["--live-limit", "90", "--steps", "enter,fly", "--scene", "battle_terrain_b"])
        text, limit = seen["arm"]("E:/out", SimpleNamespace(wall_limit=1234.0))
        self.assertIn("live_limit_seconds=90\n", text)
        self.assertIn("steps=enter,fly\n", text)
        self.assertIn("scene=battle_terrain_b\n", text)
        self.assertEqual(limit, 1234.0)


class LaunchCheckoutTests(unittest.TestCase):
    """The checkout is read once, in main, before the game starts (autorun_build.read_checkout_for_launch), and the judge uses that state."""

    def launched(self, states):
        """Run main with autorun_build.checkout_state answering from states in turn; returns the judge main handed the runner and the mock."""
        seen = {}
        with restoring_runner(main=lambda rest: seen.update(judge=runner.judge) or 0), \
                mock.patch.object(autorun_build, "checkout_state", side_effect=states) as git:
            trial.main(["--dry-run"])
        return seen["judge"], git

    def test_a_head_that_moves_after_the_launch_does_not_fail_a_good_run(self):
        moved = "0000000deadbeefdeadbeefdeadbeefdeadbeef0"
        judge_it, git = self.launched([(HEAD, {}), (moved, {})])
        code, why = judge_it(FINAL, None, full_log())
        self.assertEqual(code, 0, why)
        self.assertEqual(git.call_count, 1, "the judge must not read git again")

    def test_an_edit_made_after_the_launch_does_not_fail_a_good_run(self):
        judge_it, git = self.launched([(HEAD, {}), (HEAD, {"Main/a.cs": datetime(2026, 11, 4, 9, 30)})])
        self.assertEqual(judge_it(FINAL, None, full_log())[0], 0)
        self.assertEqual(git.call_count, 1)

    def test_the_head_read_at_launch_is_the_one_judged(self):
        judge_it, _ = self.launched([("0000000deadbeefdeadbeefdeadbeefdeadbeef0", {})])
        code, why = judge_it(FINAL, None, full_log())
        self.assertEqual(code, 1)
        self.assertIn("0000000de", why)

    def test_a_dirty_stamp_with_a_clean_tree_at_launch_fails(self):
        judge_it, _ = self.launched([(HEAD, {})])
        code, why = judge_it(FINAL, None, full_log(stamp=STAMP_LINE))
        self.assertEqual(code, 1)
        self.assertIn("this tree has none", why)

    def test_a_clean_stamp_with_an_uncommitted_watched_file_at_launch_fails(self):
        judge_it, _ = self.launched([(HEAD, OLDER_CHANGE)])
        code, why = judge_it(FINAL, None, full_log())
        self.assertEqual(code, 1)
        self.assertIn("Main/a.cs", why)

    def test_a_git_that_fails_at_launch_returns_1_and_starts_nothing(self):
        for error in (OSError("git exited 128"), subprocess.TimeoutExpired("git", 60)):
            reached = []
            with self.subTest(error=type(error).__name__), restoring_runner(main=lambda rest: reached.append(rest) or 0), \
                    mock.patch.object(autorun_build, "checkout_state", side_effect=error), contextlib.redirect_stdout(io.StringIO()) as out:
                self.assertEqual(trial.main(["--dry-run"]), 1)
            self.assertEqual(reached, [])
            self.assertIn("cannot read the checkout from git", out.getvalue())

    def test_a_judge_with_no_checkout_fails(self):
        code, why = trial.judge(FINAL, None, full_log())
        self.assertEqual(code, 1)
        self.assertIn("not read at launch", why)

    def test_main_binds_the_steps_and_the_launch_checkout(self):
        judge_it, _ = self.launched([(HEAD, {})])
        self.assertEqual(sorted(judge_it.keywords), ["checkout", "duels", "steps"])
        self.assertEqual(judge_it.keywords["checkout"], (HEAD, {}))



class RunOnceTests(unittest.TestCase):
    """The whole wrapper through the real runner: only the machine (processes, the registry-backed folders, the game) is faked."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        (self.root / "bin" / "Logs").mkdir(parents=True)
        (self.root / "logs").mkdir()

    def fake_game(self, log_text, writes_done=True, exit_code=0):
        root = self.root
        started = []

        class FakeGame:
            def __init__(self, command, cwd=None, env=None, **kwargs):
                self.pid = 4242
                self.returncode = exit_code
                self.env = env
                started.append(self)
                arm = Path(env[trial.ENV_VAR])
                out = Path(dict(line.split("=", 1) for line in arm.read_text(encoding="utf-8").splitlines())["out"])
                log = root / "bin" / "Logs" / "taom_debug_2026-11-04_10-00-00.log"
                log.write_text(log_text, encoding="utf-8")
                if writes_done:
                    (out / trial.DONE_FILE).write_text(
                        f"reason=final\nrun=1\nreport=none\nlog={log}\nlive_seconds=14.8\nwall_seconds=50.1\n"
                        "started=2026-11-04T10:00:00.0000000+01:00\nended=2026-11-04T10:00:50.0000000+01:00\n", encoding="utf-8")

            def poll(self):
                return self.returncode

            def wait(self, timeout=None):
                return self.returncode

            def kill(self):
                pass

        return FakeGame, started

    def run_wrapper(self, game, argv=()):
        patches = dict(
            preflight=lambda game_folder, idle=0: [],
            my_documents=lambda: self.root / "docs",
            inspect_environment=lambda docs, game_folder, modules, say: (self.root / "engine_config.txt", self.root / "bin"),
            list_processes=lambda names: [],
            handle_dialogs=lambda pid, seen, say: None,
            game_dir=lambda root: self.root / "game",
            launch_modules=lambda *args: ["Native", "TAOM"],
            LOGS_DIR=str(self.root / "logs"),
        )
        runs = self.root / "runs"
        with restoring_runner(**patches), mock.patch.object(runner.subprocess, "Popen", game), mock.patch.object(runner.time, "sleep"), \
                mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})), contextlib.redirect_stdout(io.StringIO()):
            code = trial.main(["--require-idle-minutes", "0", "--runs-root", str(runs), *argv])
        folders = sorted(runs.iterdir())
        self.assertEqual(len(folders), 1)
        return code, folders[0]

    def test_a_good_run_exits_0_arms_the_game_and_names_the_build(self):
        game, started = self.fake_game(full_log())

        code, folder = self.run_wrapper(game)

        status = (folder / "runner_status.txt").read_text(encoding="utf-8")
        self.assertEqual(code, 0, status)
        self.assertIn("exit_code=0", status)
        self.assertIn("1735f2add built", status)
        arm = (folder / "arm.txt").read_text(encoding="utf-8")
        self.assertIn("scene=battle_terrain_a\n", arm)
        self.assertEqual(len(started), 1)
        self.assertEqual(Path(started[0].env[trial.ENV_VAR]), folder / "arm.txt")
        self.assertTrue((folder / trial.DONE_FILE).is_file())

    def test_a_run_with_no_done_file_exits_1(self):
        game, started = self.fake_game(full_log(), writes_done=False, exit_code=1)

        code, folder = self.run_wrapper(game)

        self.assertEqual(code, 1)
        self.assertEqual(len(started), 1)
        self.assertIn("exit_code=1", (folder / "runner_status.txt").read_text(encoding="utf-8"))

    def test_a_run_whose_log_comes_from_another_build_exits_1_and_says_so(self):
        game, started = self.fake_game(full_log(stamp=STAMP_LINE.replace(HEAD, "0000000deadbeef")))

        code, folder = self.run_wrapper(game)

        self.assertEqual(code, 1)
        self.assertIn("not this checkout", (folder / "runner_status.txt").read_text(encoding="utf-8"))


class ArgumentTests(unittest.TestCase):

    def parse(self, *argv):
        return trial.build_parser().parse_known_args(list(argv))[0]

    def test_the_defaults_parse(self):
        known = self.parse()
        self.assertEqual(known.scene, "battle_terrain_a")
        self.assertEqual(known.live_limit, 420)
        self.assertIsNone(known.steps)

    def test_an_unknown_step_is_refused(self):
        with self.assertRaises(SystemExit):
            trial.main(["--steps", "enter,flye", "--dry-run"])

    def test_a_blank_step_list_is_refused(self):
        with self.assertRaises(SystemExit):
            trial.main(["--steps", " , ", "--dry-run"])

    def test_a_negative_time_is_refused(self):
        with self.assertRaises(SystemExit):
            self.parse("--live-limit", "-1")

    def test_the_fords_runners_flags_pass_through(self):
        known, rest = trial.build_parser().parse_known_args(["--require-idle-minutes", "0", "--dry-run", "--keep-on-crash", "30"])
        self.assertEqual(rest, ["--require-idle-minutes", "0", "--dry-run", "--keep-on-crash", "30"])

    def test_the_help_says_which_flags_apply_and_which_are_ignored(self):
        epilog = trial.build_parser().epilog
        for flag in ("--require-idle-minutes", "--runs", "--keep-on-crash", "--runs-root", "--dry-run"):
            self.assertIn(flag, epilog)
        self.assertIn("--wall-limit moves only the runner's own deadline", epilog)
        self.assertIn("--west", epilog)
        self.assertIn("100000", epilog)

    def test_the_live_limit_is_in_real_seconds_because_the_games_clock_is_real_time(self):
        action = next(a for a in trial.build_parser()._actions if "--live-limit" in a.option_strings)
        self.assertIn("real seconds", action.help)
        self.assertNotIn("mission seconds", action.help, "at level 10 a mission second is a tenth of a real one")

    def test_a_thrower_step_beside_another_step_is_refused_and_one_alone_is_accepted(self):
        for text in ("advance_throwers,advance_throwers_vanilla", "hold_line_proof,advance_throwers", "ADVANCE_THROWERS_VANILLA, enter"):
            with self.subTest(steps=text), restoring_runner(main=lambda rest: 0), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})):
                with self.assertRaises(SystemExit) as stop:
                    trial.main(["--steps", text, "--dry-run"])
                self.assertEqual(stop.exception.code, 2)
        self.assertEqual(trial.normalised_steps("advance_throwers"), ("advance_throwers",))
        self.assertEqual(trial.normalised_steps(" Advance_Throwers_Vanilla ,advance_throwers_vanilla"), ("advance_throwers_vanilla",))
        with self.assertRaisesRegex(ValueError, "each run alone"):
            trial.normalised_steps("advance_throwers,enter")

    def test_the_steps_are_normalised_to_the_tables_order_and_names(self):
        # "fly" and "cursor_with_panel" are in the table's order and the reverse of the alphabetical one, so a sorting mutant is seen.
        self.assertEqual(trial.normalised_steps(" Fly , cursor_with_panel ,fly"), ("fly", "cursor_with_panel"))
        self.assertEqual(trial.normalised_steps(" Fly , enter ,fly"), ("enter", "fly"))
        self.assertEqual(trial.normalised_steps(None), trial.STEPS)


class CrewStepTests(unittest.TestCase):
    """The crew steps (#1503): known by name, left out of a run with no step list, and judged with the crew seat check lines of #1482."""

    CREW_RUN = ("enter", "crew_mumakil", "crew_howdah")

    def crew_log(self, extra=()):
        rows = [CLEAN_STAMP_LINE] + [pass_line(step) for step in self.CREW_RUN] + list(extra) + [UNLOAD_LINE]
        return "\n".join(rows)

    def test_the_crew_steps_are_the_crew_row_lists_names_in_order(self):
        source = (REPO / "Main" / "Features" / "Elephant" / "CrewTrialRows.cs").read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows, trial.CREW_STEPS)

    def test_the_known_steps_are_joined_the_way_the_game_joins_them(self):
        source = (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8")
        self.assertIn("All = SeatTrialRows.Rows.Concat(MarshalTrialRows.Rows)", source)
        self.assertIn("Known = All.Concat(CrewTrialRows.Rows).Concat(StaminaTrialRows.Rows).Concat(SpiderTrialRows.Rows)"
                      ".Concat(WargTrialRows.Rows).Concat(RolesTrialRows.Rows).Concat(ChariotTrialRows.Rows).Concat(MeshProbeTrialRows.Rows).Concat(FarCostTrialRows.Rows).Concat(HelmetsTrialRows.Rows).ToList();", source)
        self.assertEqual(trial.KNOWN_STEPS, trial.SEAT_STEPS + trial.MARSHAL_STEPS + trial.CREW_STEPS + trial.STAMINA_STEPS + trial.SPIDER_STEPS + trial.WARG_STEPS + trial.ROLES_STEPS + trial.CHARIOT_STEPS + trial.MESH_PROBE_STEPS + trial.FAR_COST_STEPS + trial.HELMETS_STEPS)
        self.assertEqual(len(set(trial.KNOWN_STEPS)), len(trial.KNOWN_STEPS), "no step name is shared by two features")

    def test_a_crew_step_beside_a_step_other_than_enter_is_refused_as_the_game_refuses_it(self):
        for text, other in (("enter,let_go_on_death,crew_mumakil", "let_go_on_death"), ("crew_howdah,fly,enter", "fly"), ("hero_falls,enter,crew_mumakil,crew_howdah", "hero_falls")):
            with self.subTest(steps=text):
                with self.assertRaisesRegex(ValueError, "crew step runs with enter only.*" + other):
                    trial.normalised_steps(text)
        self.assertIn("a crew step runs with 'enter' only", (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8"))

    def test_a_run_with_no_step_list_arms_no_crew_step(self):
        self.assertFalse(set(trial.normalised_steps(None)) & set(trial.CREW_STEPS))

    def test_a_named_crew_step_is_accepted_and_put_in_the_tables_order(self):
        self.assertEqual(trial.normalised_steps(" Crew_Howdah , ENTER ,crew_mumakil"), self.CREW_RUN)

    def test_an_unknown_step_is_refused_and_the_text_names_the_crew_steps(self):
        with self.assertRaisesRegex(ValueError, "unknown step: crew_oliphaunt; known: .*crew_mumakil, crew_howdah"):
            trial.normalised_steps("enter,crew_oliphaunt")

    def test_the_help_of_steps_names_the_crew_steps(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        for step in trial.CREW_STEPS:
            self.assertIn(step, action.help)

    def test_a_crew_run_with_no_line_for_a_crew_step_fails_and_names_it(self):
        log = self.crew_log().replace(pass_line("crew_howdah") + "\n", "")
        code, why = judge(FINAL, None, log, steps=self.CREW_RUN)
        self.assertEqual(code, 1)
        self.assertIn("crew_howdah", why)

    def test_a_failed_held_line_fails_the_run_also_after_the_steps_pass_line(self):
        # The shape of a real line (OutcomeLog.Record writes every result at INFO): run 20261120-132358 wrote this one with result=pass and rescues=0.
        check = "[2026-11-20 13:27:10] [INFO] [Check] id=taom.crew-seats.mumakil-held result=fail seat=[Mumakil#1]_seat0 rescues=2"
        code, why = judge(FINAL, None, self.crew_log(extra=(check,)), steps=self.CREW_RUN)
        self.assertEqual(code, 1)
        self.assertIn("taom.crew-seats.mumakil-held", why)

    def test_a_shot_line_that_was_skipped_does_not_fail_the_run(self):
        check = "[2026-11-20 13:27:33] [INFO] [Check] id=taom.crew-seats.howdah-shot result=skip seat=[Howdah#2]_seat0 shots=0"
        code, why = judge(FINAL, None, self.crew_log(extra=(check,)), steps=self.CREW_RUN)
        self.assertEqual(code, 0, why)
        self.assertIn("3 steps with a PASS line", why)

    def test_the_crew_fault_scan_matches_every_check_id_the_seats_write(self):
        source = (REPO / "Main" / "Features" / "Elephant" / "CrewSeatChecks.cs").read_text(encoding="utf-8")
        ids = re.findall(r'"(taom\.crew-seats\.[a-z0-9.-]+)"', source)
        self.assertEqual(len(ids), 4, ids)
        for check in ids:
            self.assertTrue(trial.CREW_CHECK_FAIL.search(f"[Check] id={check} result=fail mission=1"), check)
            self.assertFalse(trial.CREW_CHECK_FAIL.search(f"[Check] id={check} result=pass mission=1"), check)
        self.assertFalse(trial.CREW_CHECK_FAIL.search("[Check] id=taom.seat-of-seeing.fault result=fail mission=1"))

    def test_the_picture_name_is_one_the_runner_turns_into_a_png(self):
        source = (REPO / "Main" / "Features" / "SeatOfSeeing" / "Domain" / "SeatTrialRules.cs").read_text(encoding="utf-8")
        self.assertIn('"hud_" + step', source)
        self.assertIn('.bmp"', source)
        self.assertIn('glob("hud_*.bmp")', (REPO / "tools" / "run_fords_autorun.py").read_text(encoding="utf-8"))
        crew = (REPO / "Client" / "Features" / "Elephant" / "Trial" / "CommandTrialScript.Crew.cs").read_text(encoding="utf-8")
        self.assertIn("SeatTrialRules.PictureName(", crew)

    def test_the_docstring_points_at_the_heading_of_the_feature_doc_for_the_crew_steps(self):
        heading = "The crew steps of the command trial"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("### " + heading, (REPO / "docs" / "features" / "mumakil.md").read_text(encoding="utf-8"))


class SpiderStepTests(unittest.TestCase):
    """The spider step (#1541): known by name, left out of a run with no step list, and refused beside any step but enter."""

    SPIDER_RUN = ("enter", "spider_gaits")

    def test_the_spider_steps_are_the_spider_row_lists_names_in_order(self):
        source = (REPO / "Main" / "Features" / "Spider" / "SpiderTrialRows.cs").read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows, trial.SPIDER_STEPS)

    def test_a_run_with_no_step_list_arms_no_spider_step(self):
        self.assertFalse(set(trial.SPIDER_STEPS) & set(trial.STEPS))
        self.assertFalse(set(trial.normalised_steps(None)) & set(trial.SPIDER_STEPS))

    def test_a_named_spider_step_is_accepted_with_enter_and_put_in_the_tables_order(self):
        self.assertEqual(trial.normalised_steps(" Spider_Gaits , ENTER "), self.SPIDER_RUN)

    def test_the_spider_step_beside_a_step_other_than_enter_is_refused_as_the_game_refuses_it(self):
        for text, other in (("enter,fly,spider_gaits", "fly"), ("spider_gaits,enter,let_go_on_death", "let_go_on_death"), ("enter,crew_mumakil,spider_gaits", "crew_mumakil"),
                            ("enter,stamina_gate,spider_gaits", "stamina_gate"), ("spider_gaits,hero_falls,enter", "hero_falls")):
            with self.subTest(steps=text):
                with self.assertRaisesRegex(ValueError, "spider step runs with enter only.*" + other):
                    trial.normalised_steps(text)
        self.assertIn("a spider step runs with 'enter' only", (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8"))

    def test_an_unknown_step_is_refused_and_the_text_names_the_spider_step(self):
        with self.assertRaisesRegex(ValueError, "unknown step: spider_gait; known: .*spider_gaits"):
            trial.normalised_steps("enter,spider_gait")

    def test_the_help_of_steps_names_the_spider_step(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        for step in trial.SPIDER_STEPS:
            self.assertIn(step, action.help)

    def test_the_picture_name_is_one_the_runner_turns_into_a_png(self):
        step = (REPO / "Client" / "Features" / "Spider" / "Trial" / "CommandTrialScript.Spider.cs").read_text(encoding="utf-8")
        self.assertIn("SeatTrialRules.PictureName(", step)       # the one rule the runner's hud_*.bmp glob depends on

    def test_the_docstring_points_at_the_heading_of_the_feature_doc_for_the_spider_step(self):
        heading = "The spider gait step of the command trial"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("### " + heading, (REPO / "docs" / "features" / "spider.md").read_text(encoding="utf-8"))


class StaminaStepTests(unittest.TestCase):
    """The stamina steps (#1506): known by name, left out of a run with no step list, run in a battle of their own, and judged with the stamina check lines."""

    STAMINA_RUN = ("stamina_gate", "stamina_walk", "stamina_fight")
    ROWS_SOURCE = REPO / "Main" / "Features" / "Stamina" / "Domain" / "StaminaTrialRows.cs"
    RULES_SOURCE = REPO / "Main" / "Features" / "Stamina" / "Domain" / "StaminaTrialRules.cs"
    CHECK_LINE = "[2026-11-20 14:01:10] [INFO] [Check] id=taom.stamina.{id} result={result} {facts}"

    def stamina_log(self, extra=()):
        rows = [CLEAN_STAMP_LINE] + [pass_line(step) for step in self.STAMINA_RUN] + list(extra) + [UNLOAD_LINE]
        return "\n".join(rows)

    def judged(self, extra):
        return judge(FINAL, None, self.stamina_log(extra=extra), steps=self.STAMINA_RUN)

    def test_the_stamina_steps_are_the_stamina_row_lists_names_in_order(self):
        source = self.ROWS_SOURCE.read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows, trial.STAMINA_STEPS)

    def test_every_stamina_row_has_a_handler_in_the_clients_script(self):
        source = (REPO / "Client" / "Features" / "Stamina" / "Trial" / "CommandTrialScript.Stamina.cs").read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', self.ROWS_SOURCE.read_text(encoding="utf-8")))
        handled = tuple(names[key] for key in re.findall(r"into\[StaminaTrialRows\.(\w+)\]", source))
        self.assertEqual(handled, trial.STAMINA_STEPS)

    def test_the_stamina_rows_are_joined_into_known_and_not_into_all(self):
        source = (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8")
        self.assertNotIn("StaminaTrialRows", re.search(r"All = ([^;]*);", source).group(1))
        self.assertFalse(set(trial.STAMINA_STEPS) & set(trial.STEPS))
        self.assertFalse(set(trial.normalised_steps(None)) & set(trial.STAMINA_STEPS))

    def test_a_stamina_step_beside_a_step_of_another_feature_is_refused_as_the_game_refuses_it(self):
        for text, other in (("enter,stamina_gate", "enter"), ("stamina_gate,stamina_walk,fly", "fly"), ("stamina_fight,crew_mumakil", "stamina_fight"),
                            ("advance_throwers_vanilla,stamina_gate", "advance_throwers_vanilla")):
            with self.subTest(steps=text):
                with self.assertRaises(ValueError) as caught:
                    trial.normalised_steps(text)
                self.assertIn(other, str(caught.exception))
        with self.assertRaisesRegex(ValueError, "stamina step runs beside other stamina steps only.*enter"):
            trial.normalised_steps("enter,stamina_gate")
        self.assertIn("a stamina step runs only beside other stamina steps", (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8"))

    def test_the_stamina_steps_alone_or_together_are_accepted_in_the_tables_order(self):
        self.assertEqual(trial.normalised_steps(" Stamina_Fight , STAMINA_GATE ,stamina_walk"), self.STAMINA_RUN)
        self.assertEqual(trial.normalised_steps("stamina_gate"), ("stamina_gate",))
        self.assertEqual(trial.normalised_steps("stamina_gate,stamina_fight"), ("stamina_gate", "stamina_fight"))

    def test_an_unknown_step_is_refused_and_the_text_names_the_stamina_steps(self):
        with self.assertRaisesRegex(ValueError, "unknown step: stamina_run; known: .*stamina_gate, stamina_walk, stamina_fight"):
            trial.normalised_steps("stamina_run")

    def test_the_help_of_steps_names_the_stamina_steps(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        for step in trial.STAMINA_STEPS:
            self.assertIn(step, action.help)

    def test_a_stamina_run_that_passes_every_step_exits_zero_and_names_the_stamina_checks(self):
        extra = (self.CHECK_LINE.format(id="armed", result="pass", facts="armed=true"),
                 self.CHECK_LINE.format(id="lock", result="skip", facts="reason=nobody-exhausted"))
        code, why = self.judged(extra)
        self.assertEqual(code, 0, why)
        self.assertIn("3 steps with a PASS line", why)
        self.assertIn("stamina", why)

    def test_a_stamina_run_with_no_line_for_a_step_fails_and_names_it(self):
        log = self.stamina_log().replace(pass_line("stamina_fight") + "\n", "")
        code, why = judge(FINAL, None, log, steps=self.STAMINA_RUN)
        self.assertEqual(code, 1)
        self.assertIn("stamina_fight", why)

    def test_a_failed_stamina_check_line_fails_the_run_also_after_the_steps_pass_line(self):
        for check_id, facts in (("lock", "entered=4 recovered=3 stuck=1"), ("refresh", "refreshes=900 slowest_batch_ms=2.40"), ("armed", "armed=false")):
            with self.subTest(check=check_id):
                code, why = self.judged((self.CHECK_LINE.format(id=check_id, result="fail", facts=facts),))
                self.assertEqual(code, 1)
                self.assertIn("taom.stamina." + check_id, why)

    def test_a_lock_check_that_was_skipped_does_not_fail_the_run(self):
        check = self.CHECK_LINE.format(id="lock", result="skip", facts="reason=nobody-recovered")
        code, why = self.judged((check,))
        self.assertEqual(code, 0, why)

    def test_the_stamina_fault_scan_matches_every_check_id_the_stamina_feature_writes(self):
        source = (REPO / "Main" / "Features" / "Stamina" / "StaminaChecks.cs").read_text(encoding="utf-8")
        ids = re.findall(r'"(taom\.stamina\.[a-z0-9.-]+)"', source)
        self.assertEqual(len(ids), 3, ids)
        for check in ids:
            self.assertTrue(trial.STAMINA_CHECK_FAIL.search(f"[Check] id={check} result=fail mission=1"), check)
            self.assertFalse(trial.STAMINA_CHECK_FAIL.search(f"[Check] id={check} result=pass mission=1"), check)
            self.assertFalse(trial.STAMINA_CHECK_FAIL.search(f"[Check] id={check} result=skip mission=1"), check)
        self.assertFalse(trial.STAMINA_CHECK_FAIL.search("[Check] id=taom.crew-seats.mumakil-held result=fail mission=1"))

    def test_each_error_form_of_the_stamina_feature_fails_the_run(self):
        forms = (
            "[2026-11-20 14:01:11] [ERROR] [Stamina] OnMissionTick error: NullReferenceException: x",
            "[2026-11-20 14:01:11] [ERROR] StaminaConfigProvider: failed to parse stamina.json, using the compiled defaults: x",
            "[2026-11-20 14:01:11] [ERROR] [PatchApply] Patch171_Stamina FAILED: x",
            "[2026-11-20 14:01:11] [ERROR] [PatchApply] TAOM.Features.Stamina.Patches.Patch171_Foo SKIPPED: x",
        )
        for line in forms:
            with self.subTest(line=line):
                code, why = self.judged((line,))
                self.assertEqual(code, 1)
                self.assertIn("[ERROR]", why)
                self.assertIn("stamina", why)

    def test_a_stamina_error_line_also_fails_a_run_of_another_features_steps(self):
        line = "[2026-11-20 14:01:11] [ERROR] [Stamina] OnMissionTick error: NullReferenceException: x"
        code, why = judge(FINAL, None, full_log(extra=(line,)))
        self.assertEqual(code, 1)
        self.assertIn("stamina", why)

    def test_the_stamina_error_scan_leaves_the_lines_of_other_features_alone(self):
        others = (
            "[2026-11-20 14:01:11] [ERROR] [PatchApply] Patch141_MarshalsWord FAILED: x",
            "[2026-11-20 14:01:11] [ERROR] [MarshalsWord] the session could not start: x",
            "[2026-11-20 14:01:11] [ERROR] [SeatOfSeeing] the hot key was not registered",
            "[2026-11-20 14:01:11] [ERROR] [PatchApply] TAOM.Features.StaminaFoo.Patch SKIPPED: x",
        )
        for line in others:
            with self.subTest(line=line):
                self.assertIsNone(trial.STAMINA_ERROR.search(line))

    def test_a_stamina_line_below_error_level_does_not_fail_the_run(self):
        lines = ("[2026-11-20 14:01:12] [WARNING] [Stamina] one soldier had no cell", "[2026-11-20 14:01:13] [INFO] [Stamina][Pulse] tracked=290")
        code, why = self.judged(lines)
        self.assertEqual(code, 0, why)

    def test_each_error_form_of_the_troop_roles_feature_fails_the_run(self):
        # The manifest (tools/ingame_checks/1649.toml) counts three of these as a fail; the two judges must agree.
        forms = (
            "[2026-11-28 23:37:42] [ERROR] [TroopRoles] the mission end failed: NullReferenceException: x",
            "[2026-11-28 23:35:36] [ERROR] [TroopRoles] spawn assignment kept the engine's formations: InvalidOperationException: x",
            "[2026-11-28 23:35:36] [ERROR] [TroopRoles] gate failed, no troop has a role this mission: x",
            "[2026-11-28 23:36:00] [ERROR] [TroopRoles] the rally aura stands down for this mission after NullReferenceException: x",
            "[2026-11-28 23:34:06] [ERROR] TroopRolesConfigProvider: Failed to parse troop_roles.json: x",
            "[2026-11-28 23:34:06] [ERROR] [PatchApply] Patch179_PlayerRoleFormations FAILED: x",
            "[2026-11-28 23:34:06] [ERROR] [PatchApply] TAOM.Features.TroopRoles.Hooks.Patch179_SaveLayout SKIPPED: x",
        )
        for line in forms:
            with self.subTest(line=line):
                code, why = self.judged((line,))
                self.assertEqual(code, 1)
                self.assertIn("[ERROR]", why)
                self.assertIn("troop roles", why)

    def test_the_troop_roles_error_scan_leaves_other_lines_alone(self):
        others = (
            "[2026-11-28 23:35:36] [INFO] [TroopRoles] mission gate: eligible=True MCM=True rows=True combatType=Combat",
            "[2026-11-28 23:35:36] [WARNING] [TroopRoles] one row was skipped",
            "[2026-11-28 23:35:36] [ERROR] [PatchApply] TAOM.Features.TroopRolesFoo.Patch SKIPPED: x",
            "[2026-11-28 23:35:36] [ERROR] [Stamina] OnMissionTick error: x",
        )
        for line in others:
            with self.subTest(line=line):
                self.assertIsNone(trial.ROLES_ERROR.search(line))

    def test_the_picture_name_is_one_the_runner_turns_into_a_png(self):
        source = self.RULES_SOURCE.read_text(encoding="utf-8")
        self.assertIn('GatePicture = "hud_stamina_gate.bmp"', source)
        self.assertIn('glob("hud_*.bmp")', (REPO / "tools" / "run_fords_autorun.py").read_text(encoding="utf-8"))

    def test_the_docstring_points_at_the_heading_of_the_feature_doc_for_the_stamina_steps(self):
        heading = "The stamina steps of the command trial"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("### " + heading, (REPO / "docs" / "features" / "stamina.md").read_text(encoding="utf-8"))


class WargStepTests(unittest.TestCase):
    """The warg step (#1563): known by name, left out of a run with no step list, and refused beside any step but enter."""

    def test_a_run_with_no_step_list_arms_no_warg_step(self):
        self.assertFalse(set(trial.WARG_STEPS) & set(trial.STEPS))
        self.assertFalse(set(trial.normalised_steps(None)) & set(trial.WARG_STEPS))

    def test_a_named_warg_step_is_accepted_with_enter(self):
        self.assertEqual(trial.normalised_steps(" Warg_Gaits , ENTER "), ("enter", "warg_gaits"))

    def test_the_warg_step_beside_a_step_other_than_enter_is_refused_as_the_game_refuses_it(self):
        with self.assertRaisesRegex(ValueError, "warg step runs with enter only.*fly"):
            trial.normalised_steps("enter,fly,warg_gaits")
        with self.assertRaises(ValueError):
            trial.normalised_steps("enter,spider_gaits,warg_gaits")
        self.assertIn("a warg step runs with 'enter' only", (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8"))

    def test_the_warg_steps_are_the_warg_row_lists_names(self):
        source = (REPO / "Main" / "Features" / "Warg" / "WargTrialRows.cs").read_text(encoding="utf-8")
        self.assertIn('Gaits = "warg_gaits"', source)
        self.assertEqual(trial.WARG_STEPS, ("warg_gaits",))


class ChariotStepTests(unittest.TestCase):
    """The chariot step: known by name, left out of a run with no step list, and refused beside any step but enter."""

    CHARIOT_RUN = ("enter", "chariot_gaits")

    def test_the_chariot_steps_are_the_chariot_row_lists_names_in_order(self):
        source = (REPO / "Main" / "Features" / "Chariot" / "ChariotTrialRows.cs").read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows, trial.CHARIOT_STEPS)

    def test_a_run_with_no_step_list_arms_no_chariot_step(self):
        self.assertFalse(set(trial.CHARIOT_STEPS) & set(trial.STEPS))
        self.assertFalse(set(trial.normalised_steps(None)) & set(trial.CHARIOT_STEPS))

    def test_a_named_chariot_step_is_accepted_with_enter_and_put_in_the_tables_order(self):
        self.assertEqual(trial.normalised_steps(" Chariot_Gaits , ENTER "), self.CHARIOT_RUN)

    def test_the_chariot_step_beside_a_step_other_than_enter_is_refused_as_the_game_refuses_it(self):
        for text, other in (("enter,fly,chariot_gaits", "fly"), ("chariot_gaits,enter,let_go_on_death", "let_go_on_death"), ("enter,crew_mumakil,chariot_gaits", "crew_mumakil"),
                            ("enter,stamina_gate,chariot_gaits", "stamina_gate"), ("chariot_gaits,hero_falls,enter", "hero_falls")):
            with self.subTest(steps=text):
                with self.assertRaisesRegex(ValueError, "chariot step runs with enter only.*" + other):
                    trial.normalised_steps(text)
        self.assertIn("a chariot step runs with 'enter' only", (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8"))

    def test_the_chariot_step_beside_the_spider_or_the_warg_step_is_refused(self):
        # The spider and the warg rules run before the chariot rule, so it is their message that names the chariot step.
        for text, earlier in (("enter,spider_gaits,chariot_gaits", "spider"), ("enter,warg_gaits,chariot_gaits", "warg")):
            with self.subTest(steps=text):
                with self.assertRaisesRegex(ValueError, "a " + earlier + " step runs with enter only.*chariot_gaits"):
                    trial.normalised_steps(text)

    def test_an_unknown_step_is_refused_and_the_text_names_the_chariot_step(self):
        with self.assertRaisesRegex(ValueError, "unknown step: chariot_gait; known: .*chariot_gaits"):
            trial.normalised_steps("enter,chariot_gait")

    def test_the_help_of_steps_names_the_chariot_step(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        for step in trial.CHARIOT_STEPS:
            self.assertIn(step, action.help)

    def test_the_picture_name_is_one_the_runner_turns_into_a_png(self):
        step = (REPO / "Client" / "Features" / "Chariot" / "Trial" / "CommandTrialScript.Chariot.cs").read_text(encoding="utf-8")
        # The runner's hud_*.bmp glob depends on the rule, and the doc's hud_chariot_gaits_<n>.png names on the step's own name.
        self.assertIn("SeatTrialRules.PictureName(ChariotTrialRows.Gaits,", step)

    def test_the_view_facts_of_the_line_do_not_change_how_the_runner_reads_it(self):
        for facts in ("riders=6 view_pitch=0.05 view_distance=6.0 kind=Soldier", "riders=6 view_pitch=none view_distance=none kind=Soldier"):
            with self.subTest(facts=facts):
                match = trial.STEP_LINE.search(pass_line("chariot_gaits", facts))
                self.assertEqual(match.groups(), ("chariot_gaits", "PASS"))

    def test_the_docstring_points_at_the_heading_of_the_feature_doc_for_the_chariot_step(self):
        heading = "The chariot gait step of the command trial"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("### " + heading, (REPO / "docs" / "features" / "chariot.md").read_text(encoding="utf-8"))


class BraceProbeStepTests(unittest.TestCase):
    """The brace probe (#1652 slice 10, an experiment): a row of the roles list, known by name, left out of a run with no step list, run in a battle of its own beside enter at most, and judged by its line."""

    ROWS_SOURCE = REPO / "Main" / "Features" / "TroopRoles" / "RolesTrialRows.cs"
    RULES_SOURCE = REPO / "Main" / "Features" / "TroopRoles" / "BraceProbeTrialRules.cs"
    RUN = ("brace_probe",)
    FACTS = ("probes=12 can_brace=12 toggled=12 pre_usage_is_brace=1 pre_passive_met=2 pre_action_passive=0 usage_is_brace=5 end_usage_is_brace=4 passive_met=3 action_passive=2 mount_hits=4 armed_seconds=6.0 nearest=7.4 pictures=1")
    SPEAR_RUN = ("brace_probe_spear",)

    def brace_log(self, line=None):
        return "\n".join([CLEAN_STAMP_LINE, line or pass_line("brace_probe", self.FACTS), UNLOAD_LINE])

    def test_the_brace_tuple_is_the_last_name_of_the_roles_row_list_in_order(self):
        source = self.ROWS_SOURCE.read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows[-2:], trial.BRACE_STEPS)
        self.assertEqual(trial.BRACE_STEPS, ("brace_probe", "brace_probe_spear"))
        self.assertEqual(trial.ROLES_STEPS, ("roles_battle", "roles_outnumbered", "roles_spears", "roles_screen") + trial.THOUSAND_STEPS + trial.DUEL_STEPS + trial.SLOW_STEPS + trial.FULL_STEPS + trial.WARG_FULL_STEPS + trial.SHOW_STEPS + trial.BRACE_STEPS)

    def test_the_brace_row_has_a_handler_in_the_clients_script(self):
        source = (REPO / "Client" / "Features" / "TroopRoles" / "Trial" / "CommandTrialScript.Roles.cs").read_text(encoding="utf-8")
        self.assertIn("into[RolesTrialRows.BraceProbe] = s => s.BraceProbe();", source)
        self.assertIn("into[RolesTrialRows.BraceProbeSpear] = s => s.BraceProbe();", source)
        self.assertIn("IEnumerable<Verdict> BraceProbe()", (REPO / "Client" / "Features" / "TroopRoles" / "Trial" / "CommandTrialScript.Brace.cs").read_text(encoding="utf-8"))

    def test_the_brace_step_is_known_and_is_not_in_the_default_list(self):
        self.assertIn("brace_probe", trial.KNOWN_STEPS)
        self.assertFalse(set(trial.BRACE_STEPS) & set(trial.STEPS))
        self.assertFalse(set(trial.normalised_steps(None)) & set(trial.BRACE_STEPS))
        self.assertEqual(len(set(trial.KNOWN_STEPS)), len(trial.KNOWN_STEPS), "no step name is shared by two features")

    def test_the_brace_step_alone_or_beside_enter_is_accepted_in_the_tables_order(self):
        self.assertEqual(trial.normalised_steps(" Brace_Probe "), self.RUN)
        self.assertEqual(trial.normalised_steps("brace_probe,enter"), ("enter", "brace_probe"))

    def test_the_brace_step_beside_any_other_step_is_refused_as_the_game_refuses_it(self):
        for text in ("enter,fly,brace_probe", "brace_probe,hero_falls", "brace_probe,stamina_gate", "enter,crew_mumakil,brace_probe", "warg_gaits,enter,brace_probe",
                     "enter,spider_gaits,brace_probe", "advance_throwers,brace_probe", "brace_probe,roles_battle", "roles_outnumbered,brace_probe", "enter,roles_battle,roles_outnumbered,brace_probe"):
            with self.subTest(steps=text):
                with self.assertRaises(ValueError):
                    trial.normalised_steps(text)
        self.assertIn("a roles step runs with 'enter' only", (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8"))

    def test_the_other_roles_steps_still_refuse_the_brace_step_with_the_roles_message(self):
        with self.assertRaisesRegex(ValueError, "roles steps each run in a battle of their own.*roles_battle.*brace_probe"):
            trial.normalised_steps("roles_battle,brace_probe")

    def test_the_help_of_steps_names_the_brace_step(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        self.assertIn("brace_probe", action.help)

    def test_the_arm_text_carries_the_brace_step(self):
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="brace_probe")
        self.assertIn(("steps", "brace_probe"), trial.arm_pairs(known, "E:/out"))

    def test_a_brace_run_that_passes_exits_zero(self):
        code, why = judge(FINAL, None, self.brace_log(), steps=self.RUN)
        self.assertEqual(code, 0, why)
        self.assertIn("1 steps with a PASS line", why)

    def test_a_brace_probe_that_could_not_run_fails_the_run_and_names_the_step(self):
        line = fail_line("brace_probe", "why=never_armed probes=12 can_brace=0 toggled=0 pre_usage_is_brace=0 pre_passive_met=0 pre_action_passive=0 usage_is_brace=0 end_usage_is_brace=0 passive_met=0 action_passive=0 mount_hits=0 armed_seconds=0.0 nearest=88.0 pictures=0")
        code, why = judge(FINAL, None, self.brace_log(line), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("brace_probe", why)

    def test_a_brace_run_with_no_line_for_the_step_fails_and_names_it(self):
        code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, UNLOAD_LINE]), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("brace_probe", why)

    def test_the_spear_step_is_the_pikes_sibling_known_by_name_and_left_out_of_the_default_list(self):
        self.assertIn("brace_probe_spear", trial.KNOWN_STEPS)
        self.assertIn("brace_probe_spear", trial.ROLES_STEPS)
        self.assertNotIn("brace_probe_spear", trial.STEPS)
        self.assertNotIn("brace_probe_spear", trial.normalised_steps(None))
        self.assertEqual(trial.normalised_steps(" Brace_Probe_Spear "), self.SPEAR_RUN)
        self.assertEqual(trial.normalised_steps("brace_probe_spear,enter"), ("enter", "brace_probe_spear"))

    def test_the_spear_step_cannot_share_a_battle_with_its_sibling_or_any_other_step(self):
        for text in ("brace_probe,brace_probe_spear", "brace_probe_spear,brace_probe", "enter,brace_probe_spear,brace_probe", "brace_probe_spear,roles_battle",
                     "roles_outnumbered,brace_probe_spear", "enter,fly,brace_probe_spear", "brace_probe_spear,hero_falls", "brace_probe_spear,stamina_gate",
                     "enter,crew_mumakil,brace_probe_spear", "warg_gaits,enter,brace_probe_spear", "enter,spider_gaits,brace_probe_spear", "advance_throwers,brace_probe_spear"):
            with self.subTest(steps=text):
                with self.assertRaises(ValueError):
                    trial.normalised_steps(text)
        with self.assertRaisesRegex(ValueError, "roles steps each run in a battle of their own.*brace_probe.*brace_probe_spear"):
            trial.normalised_steps("brace_probe_spear,brace_probe")

    def test_the_help_and_the_arm_text_carry_the_spear_step(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        self.assertIn("brace_probe_spear", action.help)
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="brace_probe_spear")
        self.assertIn(("steps", "brace_probe_spear"), trial.arm_pairs(known, "E:/out"))

    def test_a_spear_run_that_passes_exits_zero_and_one_that_could_not_run_names_the_step(self):
        ok = "\n".join([CLEAN_STAMP_LINE, pass_line("brace_probe_spear", self.FACTS), UNLOAD_LINE])
        code, why = judge(FINAL, None, ok, steps=self.SPEAR_RUN)
        self.assertEqual(code, 0, why)
        self.assertIn("1 steps with a PASS line", why)
        bad = "\n".join([CLEAN_STAMP_LINE, fail_line("brace_probe_spear", "why=no_probes probes=0 can_brace=0 toggled=0"), UNLOAD_LINE])
        code, why = judge(FINAL, None, bad, steps=self.SPEAR_RUN)
        self.assertEqual(code, 1)
        self.assertIn("brace_probe_spear", why)

    def test_the_new_facts_of_the_verdict_line_follow_the_keys_the_brief_names(self):
        rules = self.RULES_SOURCE.read_text(encoding="utf-8")
        keys = (" toggled=", " pre_usage_is_brace=", " pre_passive_met=", " pre_action_passive=", " usage_is_brace=", " end_usage_is_brace=", " passive_met=")
        order = [rules.index(key) for key in keys]
        self.assertEqual(order, sorted(order))
        self.assertIn('" usage_names="', rules)

    def test_the_log_lines_of_the_probe_do_not_fail_the_run(self):
        look = "[2026-11-29 10:01:00] [INFO] [BraceProbe] t=3.0 probes=12 can_brace=12 usage_is_brace=0 passive_met=0 action_passive=0 action_passive_ch0=0 toggled=12 called=12 mount_hits=0 mount_blows=0 usage_names=polearm_block_long_shield_swing_thrust,polearm_bracing"
        log = "\n".join([CLEAN_STAMP_LINE, look, pass_line("brace_probe", self.FACTS), UNLOAD_LINE])
        code, why = judge(FINAL, None, log, steps=self.RUN)
        self.assertEqual(code, 0, why)

    def test_the_picture_name_is_one_the_runner_turns_into_a_png(self):
        self.assertIn('Picture = "hud_brace_probe.bmp"', self.RULES_SOURCE.read_text(encoding="utf-8"))
        self.assertIn('glob("hud_*.bmp")', (REPO / "tools" / "run_fords_autorun.py").read_text(encoding="utf-8"))

    def test_the_docstring_points_at_the_heading_of_the_feature_doc_for_the_brace_step(self):
        heading = "The brace probe (#1652 slice 10, an experiment)"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("#### " + heading, (REPO / "docs" / "features" / "troop-roles.md").read_text(encoding="utf-8"))


class RolesStepTests(unittest.TestCase):
    """The Troop Roles step (#1649): known by name, left out of a run with no step list, run in a battle of its own beside enter at most, and judged with the troop-roles check lines."""

    ROWS_SOURCE = REPO / "Main" / "Features" / "TroopRoles" / "RolesTrialRows.cs"
    RULES_SOURCE = REPO / "Main" / "Features" / "TroopRoles" / "RolesTrialRules.cs"
    ROLES_RUN = ("roles_battle",)
    OUTNUMBERED_RUN = ("roles_outnumbered",)
    OUTNUMBERED_FACTS = ("live=true calls=912 dynamic=40 might=3 resist=60 player_ratio=2.95 board_ticks=236 held=0 seconds=118.4 "
                         "watched=94.5 ended=loss allies_start=61 allies_left=11 enemies_start=180 enemies_left=90 pictures=1")
    CHECK_LINE = "[2026-11-28 14:01:10] [INFO] [Check] id=taom.troop-roles.{id} result={result} {facts}"
    FACTS = ("live=true calls=912 scaled=140 charge=96 bonus=30 weak=0 ward_rolls=44 warded=9 kd_rolls=25 knockdowns=6 pierced=4 "
             "rally_allies=12 placed=150 commanders=1 seconds=148.5 watched=142.0 ended=budget allies_start=151 allies_left=120 "
             "enemies_start=150 enemies_left=98 pictures=2")

    def roles_log(self, extra=(), steps=ROLES_RUN):
        rows = [CLEAN_STAMP_LINE] + [pass_line(step, self.FACTS) for step in steps] + list(extra) + [UNLOAD_LINE]
        return "\n".join(rows)

    def judged(self, extra):
        return judge(FINAL, None, self.roles_log(extra=extra), steps=self.ROLES_RUN)

    def test_the_roles_steps_are_the_roles_row_lists_names_in_order(self):
        source = self.ROWS_SOURCE.read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows, trial.ROLES_STEPS)
        self.assertEqual(trial.ROLES_STEPS, ("roles_battle", "roles_outnumbered", "roles_spears", "roles_screen", "roles_thousand", "roles_thousand_off", "roles_duel", "roles_slow", "roles_full", "warg_full", "roles_show", "brace_probe", "brace_probe_spear"))

    def test_every_roles_row_has_a_handler_in_the_clients_script(self):
        source = (REPO / "Client" / "Features" / "TroopRoles" / "Trial" / "CommandTrialScript.Roles.cs").read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', self.ROWS_SOURCE.read_text(encoding="utf-8")))
        handled = tuple(names[key] for key in re.findall(r"into\[RolesTrialRows\.(\w+)\]", source))
        self.assertEqual(handled, trial.ROLES_STEPS)

    def test_the_roles_rows_are_joined_into_known_and_not_into_all(self):
        source = (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8")
        self.assertNotIn("RolesTrialRows", re.search(r"All = ([^;]*);", source).group(1))
        self.assertIn("RolesTrialRows.Rows", re.search(r"Known = ([^;]*);", source).group(1))
        self.assertFalse(set(trial.ROLES_STEPS) & set(trial.STEPS))
        self.assertFalse(set(trial.normalised_steps(None)) & set(trial.ROLES_STEPS))

    def test_the_roles_step_alone_or_beside_enter_is_accepted_in_the_tables_order(self):
        self.assertEqual(trial.normalised_steps(" Roles_Battle "), self.ROLES_RUN)
        self.assertEqual(trial.normalised_steps("roles_battle,enter"), ("enter", "roles_battle"))

    def test_the_outnumbered_step_alone_or_beside_enter_is_accepted_in_the_tables_order(self):
        self.assertEqual(trial.normalised_steps(" Roles_Outnumbered "), self.OUTNUMBERED_RUN)
        self.assertEqual(trial.normalised_steps("roles_outnumbered,enter"), ("enter", "roles_outnumbered"))

    def test_the_two_roles_steps_cannot_share_a_battle_as_the_game_refuses_it(self):
        for text in ("roles_battle,roles_outnumbered", "roles_outnumbered,roles_battle", "enter,roles_outnumbered,roles_battle"):
            with self.subTest(steps=text):
                with self.assertRaisesRegex(ValueError, "roles steps each run in a battle of their own.*roles_battle.*roles_outnumbered"):
                    trial.normalised_steps(text)
        self.assertIn("a roles step runs with 'enter' only", (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8"))

    def test_the_outnumbered_step_beside_another_features_step_is_refused(self):
        for text in ("enter,fly,roles_outnumbered", "roles_outnumbered,hero_falls", "roles_outnumbered,stamina_gate", "enter,crew_mumakil,roles_outnumbered",
                     "warg_gaits,enter,roles_outnumbered", "advance_throwers,roles_outnumbered"):
            with self.subTest(steps=text):
                with self.assertRaises(ValueError):
                    trial.normalised_steps(text)

    def test_the_roles_step_beside_a_step_other_than_enter_is_refused_as_the_game_refuses_it(self):
        for text, other in (("enter,fly,roles_battle", "fly"), ("roles_battle,hero_falls", "hero_falls"), ("refuse_in_deployment,enter,roles_battle", "refuse_in_deployment")):
            with self.subTest(steps=text):
                with self.assertRaisesRegex(ValueError, "roles step runs with enter only.*" + other):
                    trial.normalised_steps(text)
        self.assertIn("a roles step runs with 'enter' only", (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8"))

    def test_the_roles_step_beside_another_features_battle_step_is_refused_whichever_message_comes_first(self):
        for text in ("enter,crew_mumakil,roles_battle", "roles_battle,stamina_gate", "enter,spider_gaits,roles_battle", "warg_gaits,enter,roles_battle", "advance_throwers,roles_battle"):
            with self.subTest(steps=text):
                with self.assertRaises(ValueError):
                    trial.normalised_steps(text)

    def test_an_unknown_step_is_refused_and_the_text_names_the_roles_step(self):
        with self.assertRaisesRegex(ValueError, "unknown step: roles_fight; known: .*roles_battle"):
            trial.normalised_steps("roles_fight")

    def test_the_help_of_steps_names_the_roles_step(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        for step in trial.ROLES_STEPS:
            self.assertIn(step, action.help)

    def test_the_arm_text_carries_the_outnumbered_step(self):
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="roles_outnumbered")
        self.assertIn(("steps", "roles_outnumbered"), trial.arm_pairs(known, "E:/out"))

    def test_an_outnumbered_run_that_passes_exits_zero_and_names_the_checks(self):
        log = "\n".join([CLEAN_STAMP_LINE, pass_line("roles_outnumbered", self.OUTNUMBERED_FACTS),
                         self.CHECK_LINE.format(id="resist", result="pass", facts="knock=3 stagger=1 fear=0"),
                         self.CHECK_LINE.format(id="nerve", result="skip", facts="reason=none"), UNLOAD_LINE])
        code, why = judge(FINAL, None, log, steps=self.OUTNUMBERED_RUN)
        self.assertEqual(code, 0, why)
        self.assertIn("1 steps with a PASS line", why)

    def test_an_outnumbered_run_with_no_line_for_the_step_fails_and_names_it(self):
        code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, UNLOAD_LINE]), steps=self.OUTNUMBERED_RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_outnumbered", why)

    def test_a_failed_outnumbered_step_fails_the_run_and_names_the_step(self):
        line = fail_line("roles_outnumbered", "why=player_ratio live=true calls=300 dynamic=0 player_ratio=1.40")
        code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, line, UNLOAD_LINE]), steps=self.OUTNUMBERED_RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_outnumbered", why)

    def test_a_failed_resist_check_line_fails_the_run(self):
        check = self.CHECK_LINE.format(id="resist", result="fail", facts="knock=0 stagger=0 fear=0")
        code, why = self.judged((check,))
        self.assertEqual(code, 1)
        self.assertIn("taom.troop-roles.resist", why)

    def test_the_arm_text_carries_the_roles_step(self):
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="roles_battle")
        self.assertIn(("steps", "roles_battle"), trial.arm_pairs(known, "E:/out"))

    def test_a_roles_run_that_passes_exits_zero_and_names_the_checks(self):
        extra = (self.CHECK_LINE.format(id="armed", result="pass", facts="armed=true profiles=61"),
                 self.CHECK_LINE.format(id="ward", result="skip", facts="reason=none-warded"))
        code, why = self.judged(extra)
        self.assertEqual(code, 0, why)
        self.assertIn("1 steps with a PASS line", why)
        self.assertIn("troop roles", why)

    def test_a_roles_run_with_no_line_for_the_step_fails_and_names_it(self):
        log = self.roles_log().replace(pass_line("roles_battle", self.FACTS) + "\n", "")
        code, why = judge(FINAL, None, log, steps=self.ROLES_RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_battle", why)

    def test_a_failed_roles_step_fails_the_run_and_names_the_step(self):
        line = fail_line("roles_battle", "why=scaled live=true calls=300 scaled=0")
        code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, line, UNLOAD_LINE]), steps=self.ROLES_RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_battle", why)

    def test_a_failed_troop_roles_check_line_fails_the_run_also_after_the_steps_pass_line(self):
        for check_id, facts in (("ward", "rolls=3 warded=5"), ("rally", "sources=4 pulses=9 allies=2 morale=1.0"), ("armed", "armed=false")):
            with self.subTest(check=check_id):
                code, why = self.judged((self.CHECK_LINE.format(id=check_id, result="fail", facts=facts),))
                self.assertEqual(code, 1)
                self.assertIn("taom.troop-roles." + check_id, why)

    def test_a_troop_roles_check_that_was_skipped_or_passed_does_not_fail_the_run(self):
        for result in ("skip", "pass"):
            with self.subTest(result=result):
                code, why = self.judged((self.CHECK_LINE.format(id="knockdown", result=result, facts="reason=none"),))
                self.assertEqual(code, 0, why)

    def test_a_troop_roles_check_line_also_fails_a_run_of_another_features_steps(self):
        check = self.CHECK_LINE.format(id="damage", result="fail", facts="calls=0")
        code, why = judge(FINAL, None, full_log(extra=(check,)))
        self.assertEqual(code, 1)
        self.assertIn("taom.troop-roles.damage", why)

    def test_the_troop_roles_fault_scan_matches_every_check_id_the_feature_writes(self):
        source = (REPO / "Main" / "Features" / "TroopRoles" / "TroopRoleChecks.cs").read_text(encoding="utf-8")
        ids = re.findall(r'"(taom\.troop-roles\.[a-z0-9.-]+)"', source)
        self.assertEqual(len(ids), 34, ids)   # the eight of #1649, board, nerve, resist, sway, aura, poison and spear (#1652), marksman, shield (#1675), range (#1680), and effects, bleed, sunder, slow, stun, morale and career (#1690), wheels, charged and reckless (#1719), terror (#1720), and walls, holds, rage and career-lead (the reasons of #1737 to #1740), and hearten (#1760)
        for check in ids:
            self.assertTrue(trial.ROLES_CHECK_FAIL.search(f"[Check] id={check} result=fail mission=1"), check)
            self.assertFalse(trial.ROLES_CHECK_FAIL.search(f"[Check] id={check} result=pass mission=1"), check)
            self.assertFalse(trial.ROLES_CHECK_FAIL.search(f"[Check] id={check} result=skip mission=1"), check)
        self.assertFalse(trial.ROLES_CHECK_FAIL.search("[Check] id=taom.stamina.lock result=fail mission=1"))
        self.assertTrue(re.search(r"\[Check\] id=taom\.troop-roles\.[a-z-]+ result=fail", "[Check] id=taom.troop-roles.damage result=fail"), "the brief's own pattern reads the same line")

    def test_the_check_line_is_the_one_the_outcome_log_writes(self):
        outcome_log = (REPO / "Main" / "Core" / "Logging" / "OutcomeLog.cs").read_text(encoding="utf-8")
        self.assertIn('"[Check] id=" + id + " result=" + result', outcome_log)

    def test_the_picture_names_are_ones_the_runner_turns_into_a_png(self):
        source = self.RULES_SOURCE.read_text(encoding="utf-8")
        self.assertIn('StartPicture = "hud_roles_start.bmp"', source)
        self.assertIn('FightPicture = "hud_roles_fight.bmp"', source)
        outnumbered = (REPO / "Main" / "Features" / "TroopRoles" / "OutnumberedTrialRules.cs").read_text(encoding="utf-8")
        self.assertIn('Picture = "hud_roles_outnumbered.bmp"', outnumbered)
        self.assertIn('glob("hud_*.bmp")', (REPO / "tools" / "run_fords_autorun.py").read_text(encoding="utf-8"))

    def test_the_docstring_points_at_the_heading_of_the_feature_doc_for_the_roles_step(self):
        heading = "The command trial step"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("### " + heading, (REPO / "docs" / "features" / "troop-roles.md").read_text(encoding="utf-8"))


class RolesSpearsStepTests(unittest.TestCase):
    """The roles_spears step (#1652 slice 10): a measurement of the reach trait. Known by name, left out of a run with no step list, run in a battle of its own beside enter at most, and judged with the troop-roles check lines."""

    RUN = ("roles_spears",)
    FACTS = ("live=true calls=912 reach_thrusts=120 reach_asks=70 reach_knockbacks=0 nontip_blows=14 set_blows=0 seconds=91.5 "
             "watched=88.0 ended=loss allies_start=61 allies_left=40 enemies_start=60 enemies_left=17 pictures=1")
    SPEAR_CHECK = "[2026-11-29 14:01:10] [INFO] [Check] id=taom.troop-roles.spear result={result} {facts}"

    def spears_log(self, line=None, extra=()):
        return "\n".join([CLEAN_STAMP_LINE, line or pass_line("roles_spears", self.FACTS)] + list(extra) + [UNLOAD_LINE])

    def test_the_spears_step_is_in_the_roles_tuple_where_the_rows_list_has_it(self):
        source = (REPO / "Main" / "Features" / "TroopRoles" / "RolesTrialRows.cs").read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows, trial.ROLES_STEPS)
        self.assertIn("roles_spears", trial.ROLES_STEPS)
        self.assertEqual(trial.ROLES_STEPS.index("roles_spears"), 2)

    def test_the_spears_row_has_a_handler_in_the_clients_script(self):
        source = (REPO / "Client" / "Features" / "TroopRoles" / "Trial" / "CommandTrialScript.Roles.cs").read_text(encoding="utf-8")
        self.assertIn("into[RolesTrialRows.Spears] = s => s.RolesSpears();", source)
        self.assertIn("IEnumerable<Verdict> RolesSpears()", (REPO / "Client" / "Features" / "TroopRoles" / "Trial" / "CommandTrialScript.RolesSpears.cs").read_text(encoding="utf-8"))

    def test_the_spears_step_is_known_and_is_not_in_the_default_list(self):
        self.assertIn("roles_spears", trial.KNOWN_STEPS)
        self.assertNotIn("roles_spears", trial.STEPS)
        self.assertNotIn("roles_spears", trial.normalised_steps(None))
        self.assertEqual(len(set(trial.KNOWN_STEPS)), len(trial.KNOWN_STEPS), "no step name is shared by two features")

    def test_the_spears_step_alone_or_beside_enter_is_accepted_in_the_tables_order(self):
        self.assertEqual(trial.normalised_steps(" Roles_Spears "), self.RUN)
        self.assertEqual(trial.normalised_steps("roles_spears,enter"), ("enter", "roles_spears"))

    def test_the_spears_step_cannot_share_a_battle_with_another_roles_step(self):
        for text in ("roles_spears,roles_battle", "roles_battle,roles_spears", "roles_spears,roles_outnumbered", "roles_outnumbered,roles_spears",
                     "roles_spears,brace_probe", "brace_probe_spear,roles_spears", "enter,roles_spears,roles_battle"):
            with self.subTest(steps=text):
                with self.assertRaisesRegex(ValueError, "roles steps each run in a battle of their own.*roles_spears"):
                    trial.normalised_steps(text)

    def test_the_spears_step_beside_another_features_step_is_refused(self):
        for text in ("enter,fly,roles_spears", "roles_spears,hero_falls", "roles_spears,stamina_gate", "enter,crew_mumakil,roles_spears",
                     "warg_gaits,enter,roles_spears", "enter,spider_gaits,roles_spears", "advance_throwers,roles_spears"):
            with self.subTest(steps=text):
                with self.assertRaises(ValueError):
                    trial.normalised_steps(text)

    def test_the_help_and_the_arm_text_carry_the_spears_step(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        self.assertIn("roles_spears", action.help)
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="roles_spears")
        self.assertIn(("steps", "roles_spears"), trial.arm_pairs(known, "E:/out"))

    def test_a_spears_run_that_passes_exits_zero_and_names_the_checks(self):
        extra = (self.SPEAR_CHECK.format(result="skip", facts="reason=none-fired set_blows=0 rear_rolls=0 rears=0 reach_thrusts=120 reach_asks=70 reach_knockbacks=0 nontip_blows=14 ai_braces=0 ai_screens=0"),)
        code, why = judge(FINAL, None, self.spears_log(extra=extra), steps=self.RUN)
        self.assertEqual(code, 0, why)
        self.assertIn("1 steps with a PASS line", why)

    def test_a_spears_run_with_no_line_for_the_step_fails_and_names_it(self):
        code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, UNLOAD_LINE]), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_spears", why)

    def test_a_failed_spears_step_fails_the_run_and_names_the_step(self):
        line = fail_line("roles_spears", "why=reach_thrusts live=true calls=300 reach_thrusts=0 reach_asks=0")
        code, why = judge(FINAL, None, self.spears_log(line=line), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_spears", why)

    def test_a_failed_spear_check_line_fails_the_run_and_a_skip_does_not(self):
        bad = self.SPEAR_CHECK.format(result="fail", facts="set_blows=0")
        code, why = judge(FINAL, None, self.spears_log(extra=(bad,)), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("taom.troop-roles.spear", why)

    def test_the_picture_name_is_one_the_runner_turns_into_a_png(self):
        source = (REPO / "Main" / "Features" / "TroopRoles" / "SpearsTrialRules.cs").read_text(encoding="utf-8")
        self.assertIn('Picture = "hud_roles_spears.bmp"', source)
        self.assertIn('glob("hud_*.bmp")', (REPO / "tools" / "run_fords_autorun.py").read_text(encoding="utf-8"))

    def test_the_manifest_regexes_read_the_spear_line_the_game_writes(self):
        pass_re = re.compile(r"\[Check\] id=taom\.troop-roles\.spear result=pass set_blows=[0-9]+ rear_rolls=[0-9]+ rears=[0-9]+ reach_thrusts=[0-9]+ reach_asks=[0-9]+ reach_knockbacks=[0-9]+ nontip_blows=[0-9]+ ai_braces=[0-9]+ ai_screens=[0-9]+$")
        skip_re = re.compile(r"\[Check\] id=taom\.troop-roles\.spear result=skip reason=(no-spear-blows|none-fired) set_blows=[0-9]+ rear_rolls=[0-9]+ rears=[0-9]+ reach_thrusts=[0-9]+ reach_asks=[0-9]+ reach_knockbacks=[0-9]+ nontip_blows=[0-9]+ ai_braces=[0-9]+ ai_screens=[0-9]+$")
        self.assertTrue(pass_re.search("[Check] id=taom.troop-roles.spear result=pass set_blows=0 rear_rolls=0 rears=0 reach_thrusts=120 reach_asks=70 reach_knockbacks=3 nontip_blows=0 ai_braces=0 ai_screens=0"))
        self.assertTrue(skip_re.search("[Check] id=taom.troop-roles.spear result=skip reason=none-fired set_blows=0 rear_rolls=0 rears=0 reach_thrusts=120 reach_asks=70 reach_knockbacks=0 nontip_blows=0 ai_braces=0 ai_screens=0"))
        self.assertTrue(skip_re.search("[Check] id=taom.troop-roles.spear result=skip reason=no-spear-blows set_blows=0 rear_rolls=0 rears=0 reach_thrusts=0 reach_asks=0 reach_knockbacks=0 nontip_blows=0 ai_braces=0 ai_screens=0"))
        self.assertFalse(pass_re.search("[Check] id=taom.troop-roles.spear result=pass set_blows=1 rear_rolls=0 rears=0 reach_knockbacks=0 nontip_blows=0"), "the old five-count line no longer matches")


class RolesScreenStepTests(unittest.TestCase):
    """The roles_screen step (#1649): the AI side of the spear behaviour. Known by name, left out of a run with no step list, run in a battle of its own beside enter at most, and judged with the step's line."""

    RUN = ("roles_screen",)
    FACTS = ("live=true calls=912 ai_screens=12 ai_braces=3 ai_rings=4 set_blows=7 rears=2 bonus=5 seconds=91.5 "
             "watched=88.0 ended=loss allies_start=60 allies_left=40 enemies_start=70 enemies_left=17 archers_start=30 archers_left=11 pictures=1")

    def screen_log(self, line=None, extra=()):
        return "\n".join([CLEAN_STAMP_LINE, line or pass_line("roles_screen", self.FACTS)] + list(extra) + [UNLOAD_LINE])

    def test_the_screen_step_is_in_the_roles_tuple_where_the_rows_list_has_it(self):
        source = (REPO / "Main" / "Features" / "TroopRoles" / "RolesTrialRows.cs").read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows, trial.ROLES_STEPS)
        self.assertEqual(trial.ROLES_STEPS.index("roles_screen"), trial.ROLES_STEPS.index("roles_spears") + 1)

    def test_the_screen_row_has_a_handler_in_the_clients_script(self):
        source = (REPO / "Client" / "Features" / "TroopRoles" / "Trial" / "CommandTrialScript.Roles.cs").read_text(encoding="utf-8")
        self.assertIn("into[RolesTrialRows.Screen] = s => s.RolesScreen();", source)
        self.assertIn("IEnumerable<Verdict> RolesScreen()", (REPO / "Client" / "Features" / "TroopRoles" / "Trial" / "CommandTrialScript.RolesScreen.cs").read_text(encoding="utf-8"))

    def test_the_screen_step_is_known_and_is_not_in_the_default_list(self):
        self.assertIn("roles_screen", trial.KNOWN_STEPS)
        self.assertNotIn("roles_screen", trial.STEPS)
        self.assertNotIn("roles_screen", trial.normalised_steps(None))
        self.assertEqual(len(set(trial.KNOWN_STEPS)), len(trial.KNOWN_STEPS), "no step name is shared by two features")

    def test_the_screen_step_alone_or_beside_enter_is_accepted_in_the_tables_order(self):
        self.assertEqual(trial.normalised_steps(" Roles_Screen "), self.RUN)
        self.assertEqual(trial.normalised_steps("roles_screen,enter"), ("enter", "roles_screen"))

    def test_the_screen_step_cannot_share_a_battle_with_another_roles_step(self):
        for text in ("roles_screen,roles_battle", "roles_battle,roles_screen", "roles_screen,roles_spears", "roles_spears,roles_screen",
                     "roles_screen,roles_outnumbered", "roles_screen,brace_probe", "brace_probe_spear,roles_screen", "enter,roles_screen,roles_spears"):
            with self.subTest(steps=text):
                with self.assertRaisesRegex(ValueError, "roles steps each run in a battle of their own.*roles_screen"):
                    trial.normalised_steps(text)

    def test_the_screen_step_beside_another_features_step_is_refused(self):
        for text in ("enter,fly,roles_screen", "roles_screen,hero_falls", "roles_screen,stamina_gate", "enter,crew_mumakil,roles_screen",
                     "warg_gaits,enter,roles_screen", "enter,spider_gaits,roles_screen", "advance_throwers,roles_screen"):
            with self.subTest(steps=text):
                with self.assertRaises(ValueError):
                    trial.normalised_steps(text)

    def test_the_help_and_the_arm_text_carry_the_screen_step(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        self.assertIn("roles_screen", action.help)
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="roles_screen")
        self.assertIn(("steps", "roles_screen"), trial.arm_pairs(known, "E:/out"))

    def test_a_screen_run_that_passes_exits_zero(self):
        code, why = judge(FINAL, None, self.screen_log(), steps=self.RUN)
        self.assertEqual(code, 0, why)
        self.assertIn("1 steps with a PASS line", why)

    def test_a_screen_run_with_no_line_for_the_step_fails_and_names_it(self):
        code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, UNLOAD_LINE]), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_screen", why)

    def test_a_failed_screen_step_fails_the_run_and_names_the_step(self):
        line = fail_line("roles_screen", "why=ai_idle live=true calls=300 ai_screens=0 ai_braces=0")
        code, why = judge(FINAL, None, self.screen_log(line=line), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_screen", why)

    def test_the_picture_name_is_one_the_runner_turns_into_a_png(self):
        source = (REPO / "Main" / "Features" / "TroopRoles" / "ScreenTrialRules.cs").read_text(encoding="utf-8")
        self.assertIn('Picture = "hud_roles_screen.bmp"', source)
        self.assertIn('glob("hud_*.bmp")', (REPO / "tools" / "run_fords_autorun.py").read_text(encoding="utf-8"))


class ThousandStepsTests(unittest.TestCase):
    """The two thousand-soldier steps (#1649): the frame time of 500 against 500 with the roles on, and its control with them off. Known by name, left out of a run with no step list, each run in a battle of its own beside enter at most."""

    ROWS_SOURCE = REPO / "Main" / "Features" / "TroopRoles" / "RolesTrialRows.cs"

    def test_the_thousand_tuple_is_the_two_rows_after_roles_screen_in_order(self):
        source = self.ROWS_SOURCE.read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(trial.THOUSAND_STEPS, ("roles_thousand", "roles_thousand_off"))
        at = rows.index("roles_screen")
        self.assertEqual(rows[at + 1:at + 3], trial.THOUSAND_STEPS)

    def test_the_steps_are_known_and_run_only_when_named(self):
        for step in trial.THOUSAND_STEPS:
            with self.subTest(step=step):
                self.assertIn(step, trial.KNOWN_STEPS)
                self.assertNotIn(step, trial.STEPS)
                self.assertNotIn(step, trial.normalised_steps(None))
                self.assertEqual(trial.normalised_steps(step), (step,))
                self.assertEqual(trial.normalised_steps(step + ",enter"), ("enter", step))

    def test_the_two_steps_never_share_a_game_and_share_one_with_no_other_roles_step(self):
        for text in ("roles_thousand,roles_thousand_off", "roles_thousand_off,roles_thousand", "roles_thousand,roles_battle", "roles_spears,roles_thousand_off"):
            with self.subTest(text=text):
                with self.assertRaisesRegex(ValueError, "roles steps each run in a battle of their own.*roles_thousand"):
                    trial.normalised_steps(text)

    def test_the_large_battle_is_known_by_name_shares_no_game_and_is_judged_by_its_line(self):
        self.assertEqual(trial.FULL_STEPS, ("roles_full",))
        self.assertIn("roles_full", trial.KNOWN_STEPS)
        self.assertNotIn("roles_full", trial.normalised_steps(None))
        self.assertEqual(trial.normalised_steps(" Roles_Full ,enter"), ("enter", "roles_full"))
        with self.assertRaisesRegex(ValueError, "roles steps each run in a battle of their own.*roles_full"):
            trial.normalised_steps("roles_full,roles_thousand")
        self.assertEqual(judge(FINAL, None, self.thousand_log(pass_line("roles_full", self.ON_FACTS.replace("1001", "1851"))), steps=("roles_full",))[0], 0)
        self.assertEqual(judge(FINAL, None, self.thousand_log(fail_line("roles_full", "why=field soldiers_peak=1001")), steps=("roles_full",))[0], 1)
        self.assertIn("The roles_full step", trial.__doc__)
        self.assertIn("a trial reads it as on", trial.__doc__)

    TREE_PROFILE = ("[2026-12-03 10:02:00] [INFO] [TickProfile] t=+65s frames=300 wallMs=5000.00 preDisplayMs=12.50 cameraMs=20.50 missionTickMs=812.40 preTickMs=40.10 "
                    "waitTickMs=95.00 agentTickMs=1500.00 otherMs=4019.50 allocKB=2048 top={top}")
    WARG_FACTS = "frames=11231 fps=60.1 frame_mean_ms=16.6 soldiers_peak=1761 wargs_start=180 wargs_peak=180 wargs_end=150 bites_started=900 bites_landed=500 contact_at=9.0 windows=22 watched=120.0 ended=budget pictures=1"

    def warg_log(self, top, line=None, extra=()):
        rows = ([] if top is None else [self.TREE_PROFILE.format(top=top)]) + list(extra)
        return self.thousand_log(line or pass_line("warg_full", self.WARG_FACTS), extra=rows)

    def test_the_warg_battle_is_known_by_name_shares_no_game_and_is_judged_by_its_line(self):
        self.assertEqual(trial.WARG_FULL_STEPS, ("warg_full",))
        self.assertIn("warg_full", trial.KNOWN_STEPS)
        self.assertNotIn("warg_full", trial.normalised_steps(None))
        self.assertEqual(trial.normalised_steps(" Warg_Full ,enter"), ("enter", "warg_full"))
        for text in ("warg_full,roles_full", "roles_thousand,warg_full", "warg_full,roles_battle"):
            with self.subTest(text=text):
                with self.assertRaisesRegex(ValueError, "roles steps each run in a battle of their own.*warg_full"):
                    trial.normalised_steps(text)
        for text in ("enter,fly,warg_full", "warg_full,warg_gaits", "warg_full,stamina_gate"):
            with self.subTest(text=text):
                with self.assertRaises(ValueError):
                    trial.normalised_steps(text)
        self.assertEqual(judge(FINAL, None, self.warg_log("BehaviorTreeMissionLogic:410.20/300/3.10/512,AdvancedCombatBehavior:120.00/900/1.50/64"), steps=("warg_full",))[0], 0)
        self.assertEqual(judge(FINAL, None, self.warg_log("BehaviorTreeMissionLogic:1.00/1/1.00/1", fail_line("warg_full", "why=wargs wargs_peak=20")), steps=("warg_full",))[0], 1)

    def test_the_warg_battle_fails_when_no_tick_profile_line_names_the_tree_logic(self):
        for top in (None, "none", "AdvancedCombatBehavior:120.00/900/1.50/64", "NotBehaviorTreeMissionLogicX:1.00/1/1.00/1"):
            with self.subTest(top=top):
                code, why = judge(FINAL, None, self.warg_log(top), steps=("warg_full",))
                self.assertEqual(code, 1, why)
                self.assertIn("BehaviorTreeMissionLogic", why)
                self.assertIn("full mode", why)

    def test_the_warg_battle_accepts_the_tree_logic_anywhere_in_the_top_list(self):
        code, why = judge(FINAL, None, self.warg_log("AdvancedCombatBehavior:120.00/900/1.50/64,BehaviorTreeMissionLogic:410.20/300/3.10/512"), steps=("warg_full",))
        self.assertEqual(code, 0, why)

    def test_the_profiler_rule_applies_to_the_warg_battle_only(self):
        code, why = judge(FINAL, None, self.thousand_log(pass_line("roles_full", self.ON_FACTS.replace("1001", "1851"))), steps=("roles_full",))
        self.assertEqual(code, 0, why)

    def test_the_warg_battle_fails_on_a_warg_error_line_in_the_real_format(self):
        service = (REPO / "Main" / "Features" / "Warg" / "WargAttackService.cs").read_text(encoding="utf-8")
        self.assertIn('_logger.LogError($"[Warg] HandleWargTargetHit error (', service)
        warg_error = "[2026-12-03 10:01:30] [ERROR] [Warg] HandleWargTargetHit error (victim='Rohan Spearman' monster=human mount=none): InvalidOperationException: boom"
        top = "BehaviorTreeMissionLogic:410.20/300/3.10/512"

        code, why = judge(FINAL, None, self.warg_log(top, extra=(warg_error,)), steps=("warg_full",))
        self.assertEqual(code, 1)
        self.assertIn("HandleWargTargetHit error", why)

        for benign in (
            "[2026-12-03 10:01:30] [WARNING] [Warg] HandleWargTargetHit: skipped TakeDamage",
            "[2026-12-03 10:01:30] [INFO] [Warg] Initialized",
            "[2026-12-03 10:01:30] [Warg] [ERROR] wrong order",
        ):
            with self.subTest(line=benign):
                self.assertEqual(judge(FINAL, None, self.warg_log(top, extra=(benign,)), steps=("warg_full",))[0], 0)

        other = self.thousand_log(pass_line("roles_full", self.ON_FACTS.replace("1001", "1851")), extra=(warg_error,))
        self.assertEqual(judge(FINAL, None, other, steps=("roles_full",))[0], 0)

    def test_the_help_text_names_the_warg_battle_its_window_lines_and_the_reader(self):
        for text in ("The warg_full step", "warg_window", "tools/warg_scan_windows.py", "BehaviorTreeMissionLogic", "full mode"):
            with self.subTest(text=text):
                self.assertIn(text, trial.__doc__)
        self.assertTrue((REPO / "tools" / "warg_scan_windows.py").is_file())

    def test_a_seat_step_beside_one_is_refused_by_the_roles_rule(self):
        for text in ("enter,fly,roles_thousand", "roles_thousand_off,select_box", "roles_thousand,hero_stands"):
            with self.subTest(text=text):
                with self.assertRaisesRegex(ValueError, "a roles step runs with enter only"):
                    trial.normalised_steps(text)

    def test_the_picture_name_is_one_the_runner_turns_into_a_png(self):
        source = (REPO / "Main" / "Features" / "TroopRoles" / "ThousandTrialRules.cs").read_text(encoding="utf-8")
        self.assertIn('Picture = "hud_roles_thousand.bmp"', source)
        self.assertIn('glob("hud_*.bmp")', (REPO / "tools" / "run_fords_autorun.py").read_text(encoding="utf-8"))

    def test_the_help_text_names_both_steps_the_switches_and_what_to_compare(self):
        self.assertIn("roles_thousand_off is its control", trial.__doc__)
        self.assertIn("frame_p95_ms", trial.__doc__)
        self.assertIn("turns Large Battles and the Troop Roles switches on in memory", trial.__doc__)

    ON_FACTS = "roles=on live=true calls=4395 frames=11231 fps=105.4 frame_mean_ms=9.5 soldiers_peak=1001 watched=106.5 ended=loss pictures=1"
    OFF_FACTS = "roles=off live=false calls=0 frames=13433 fps=111.4 frame_mean_ms=9.0 soldiers_peak=1001 watched=120.6 ended=budget pictures=1"
    SKIP_LINE = "[2026-11-30 16:02:22] [INFO] [Check] id=taom.troop-roles.armed result=skip reason=toggle-off"

    def thousand_log(self, line, extra=()):
        return "\n".join([CLEAN_STAMP_LINE, line] + list(extra) + [UNLOAD_LINE])

    def test_a_run_of_each_step_that_passes_exits_zero_and_the_controls_skipped_check_fails_nothing(self):
        code, why = judge(FINAL, None, self.thousand_log(pass_line("roles_thousand", self.ON_FACTS)), steps=("roles_thousand",))
        self.assertEqual(code, 0, why)
        code, why = judge(FINAL, None, self.thousand_log(pass_line("roles_thousand_off", self.OFF_FACTS), extra=[self.SKIP_LINE]), steps=("roles_thousand_off",))
        self.assertEqual(code, 0, why)

    def test_a_run_with_no_line_for_the_step_fails_and_names_it(self):
        code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, UNLOAD_LINE]), steps=("roles_thousand_off",))
        self.assertEqual(code, 1)
        self.assertIn("roles_thousand_off", why)

    def test_a_failed_step_fails_the_run_and_names_the_step(self):
        line = fail_line("roles_thousand", "why=field roles=on live=true calls=300 soldiers_peak=400")
        code, why = judge(FINAL, None, self.thousand_log(line), steps=("roles_thousand",))
        self.assertEqual(code, 1)
        self.assertIn("roles_thousand", why)


class DuelStepTests(unittest.TestCase):
    """The duel step (#1670): troop A against troop B, one --duel flag and one arm line for each battle of the run (#1678). Known by name, left out of a run with no step list, run in battles of its own
    beside enter at most, refused without a battle, and judged by one line for each battle."""

    ROWS_SOURCE = REPO / "Main" / "Features" / "TroopRoles" / "RolesTrialRows.cs"
    RULES_SOURCE = REPO / "Main" / "Features" / "TroopRoles" / "DuelTrialRules.cs"
    DUEL = ["--duel", "rohan_edoras_veteran_swordsman,30,gundabad_grunt,25"]
    FACTS = ("a=rohan_edoras_veteran_swordsman b=gundabad_grunt a_side=player a_culture=vlandia b_culture=gundabad winner=a ended=wipe real_s=61.3 mission_s=60.0 "
             "a_count=30 a_start=30 a_left=12 b_count=25 b_start=25 b_left=0 hero_gave=0 hero_took=0 hero_kills=0 hero_moved=80.0 live=true calls=12 seconds=61.5")

    def main_with(self, argv):
        """main with the runner's own main faked: returns (exit code, the arm text main built)."""
        seen = {}

        def fake_main(rest):
            seen["arm"] = runner.arm_text_for("E:/out", SimpleNamespace(wall_limit=None))[0]
            return 0

        with restoring_runner(main=fake_main), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})):
            code = trial.main(argv)
        return code, seen.get("arm")

    def refused(self, argv):
        with restoring_runner(main=lambda rest: 0), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})), \
                contextlib.redirect_stderr(io.StringIO()) as err:
            with self.assertRaises(SystemExit) as stop:
                trial.main(argv)
        self.assertEqual(stop.exception.code, 2)
        return err.getvalue()

    def test_the_duel_tuple_is_the_row_after_the_thousand_rows_and_before_the_brace_probes(self):
        source = self.ROWS_SOURCE.read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(trial.DUEL_STEPS, ("roles_duel",))
        at = rows.index("roles_thousand_off")
        self.assertEqual(rows[at + 1:at + 2], trial.DUEL_STEPS)
        self.assertEqual(rows[at + 2:at + 3], trial.SLOW_STEPS)
        self.assertEqual(rows[at + 3:at + 4], trial.FULL_STEPS)
        self.assertEqual(rows[at + 4:at + 5], trial.WARG_FULL_STEPS)
        self.assertEqual(rows[at + 5:at + 6], trial.SHOW_STEPS)
        self.assertEqual(rows[at + 6:], trial.BRACE_STEPS)

    def test_the_duel_row_has_a_handler_in_the_clients_script(self):
        source = (REPO / "Client" / "Features" / "TroopRoles" / "Trial" / "CommandTrialScript.Roles.cs").read_text(encoding="utf-8")
        self.assertIn("into[RolesTrialRows.Duel] = s => s.RolesDuel();", source)

    def test_the_step_is_known_left_out_of_the_default_list_and_runs_alone_or_beside_enter(self):
        self.assertIn("roles_duel", trial.KNOWN_STEPS)
        self.assertNotIn("roles_duel", trial.STEPS)
        self.assertNotIn("roles_duel", trial.normalised_steps(None))
        self.assertEqual(trial.normalised_steps(" Roles_Duel "), ("roles_duel",))
        self.assertEqual(trial.normalised_steps("roles_duel,enter"), ("enter", "roles_duel"))

    def test_the_step_beside_another_roles_step_or_a_seat_step_is_refused(self):
        for text in ("roles_duel,roles_battle", "brace_probe,roles_duel", "enter,fly,roles_duel", "roles_duel,stamina_gate", "enter,crew_mumakil,roles_duel"):
            with self.subTest(steps=text):
                with self.assertRaises(ValueError):
                    trial.normalised_steps(text)

    def arm_with(self, *argv):
        code, arm = self.main_with(["--steps", "roles_duel", *argv])
        self.assertEqual(code, 0)
        return arm.splitlines()

    def test_the_arm_file_lists_every_battle_in_the_order_of_the_flags(self):
        arm = self.arm_with("--duel", "x,30,y,25,enemy", *self.DUEL, "--duel", " x , 1 , y , 99 , player ")
        self.assertEqual([line for line in arm if line.startswith("duel")],
                         ["duel=x,30,y,25,enemy", "duel=rohan_edoras_veteran_swordsman,30,gundabad_grunt,25,player", "duel=x,1,y,99,player"])
        self.assertEqual(arm[-2:], ["out=E:/out", "quit=1"])

    def test_the_wall_order_of_a_is_written_and_a_charge_order_is_left_out_as_the_default(self):
        arm = self.arm_with("--duel", "x,3,y,3,player,wall", "--duel", "x,3,y,3,enemy, Wall ", "--duel", "x,3,y,3,,wall", "--duel", "x,3,y,3,enemy,charge")
        self.assertEqual([line for line in arm if line.startswith("duel")],
                         ["duel=x,3,y,3,player,wall", "duel=x,3,y,3,enemy,wall", "duel=x,3,y,3,player,wall", "duel=x,3,y,3,enemy"])

    def test_the_side_and_the_order_are_read_in_any_case_and_an_empty_order_is_charge(self):
        arm = self.arm_with("--duel", "x,3,y,3,ENEMY", "--duel", "x,3,y,3, Player ,wall", "--duel", "x,3,y,3,enemy,CHARGE",
                            "--duel", "x,3,y,3,player,", "--duel", "x,3,y,3,,")
        self.assertEqual([line for line in arm if line.startswith("duel")],
                         ["duel=x,3,y,3,enemy", "duel=x,3,y,3,player,wall", "duel=x,3,y,3,enemy", "duel=x,3,y,3,player", "duel=x,3,y,3,player"])

    def test_the_same_battle_twice_is_two_battles(self):
        self.assertEqual(self.arm_with("--duel", "x,3,y,3", "--duel", "x,3,y,3").count("duel=x,3,y,3,player"), 2)

    def test_main_writes_the_duel_beside_enter(self):
        code, arm = self.main_with(["--steps", "enter,roles_duel", *self.DUEL, "--dry-run"])
        self.assertEqual(code, 0)
        self.assertIn("steps=enter,roles_duel\nduel=rohan_edoras_veteran_swordsman,30,gundabad_grunt,25,player\n", arm)

    def test_each_duel_arm_key_is_one_the_options_read(self):
        source = (TRIAL_SOURCE / "CommandTrialOptions.cs").read_text(encoding="utf-8")
        keys = [line.partition("=")[0] for line in self.arm_with(*self.DUEL, "--fixed-step-ms", "16.7", "--no-draw")]
        self.assertEqual(keys, ["scene", "live_limit_seconds", "steps", "duel", "fixed_step_ms", "draw", "out", "quit"])
        for key in keys:
            self.assertIn(f'case "{key}":', source, key)

    def test_no_duel_flag_means_no_duel_key(self):
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="roles_battle")
        self.assertEqual([key for key, _ in trial.arm_pairs(known, "E:/out")], ["scene", "live_limit_seconds", "steps", "out", "quit"])

    def test_the_pace_keys_are_written_only_when_asked(self):
        self.assertFalse([line for line in self.arm_with(*self.DUEL) if line.startswith(("fixed_step_ms", "draw"))])
        arm = self.arm_with(*self.DUEL, "--fixed-step-ms", "16.7")
        self.assertIn("fixed_step_ms=16.7", arm)
        self.assertFalse([line for line in arm if line.startswith("draw")])
        self.assertIn("draw=0", self.arm_with(*self.DUEL, "--no-draw"))

    def test_the_step_range_is_the_games(self):
        source = (TRIAL_SOURCE / "CommandTrialOptions.cs").read_text(encoding="utf-8")
        self.assertIn(f"MinFixedStepMs = {trial.MIN_STEP_MS}f", source)
        self.assertIn(f"MaxFixedStepMs = {trial.MAX_STEP_MS}f", source)
        for step in (trial.MIN_STEP_MS, trial.MAX_STEP_MS):
            self.assertIn(f"fixed_step_ms={step}", self.arm_with(*self.DUEL, "--fixed-step-ms", str(step)))
        for bad in ("0", "0.9", "50.1", "-5", "nan", "inf", "x"):
            with self.subTest(bad=bad):
                self.assertIn("--fixed-step-ms", self.refused(["--steps", "roles_duel", *self.DUEL, f"--fixed-step-ms={bad}"]))

    def test_the_step_without_a_battle_is_refused(self):
        message = self.refused(["--steps", "roles_duel", "--dry-run"])
        self.assertIn("--duel", message)
        self.assertIn("charge|wall", message)

    def test_duel_flags_without_the_step_are_refused(self):
        for flags in (self.DUEL, ["--fixed-step-ms", "16.7"], ["--no-draw"]):
            with self.subTest(flags=flags):
                message = self.refused(["--steps", "roles_battle", *flags, "--dry-run"])
                self.assertIn("roles_duel", message)
                self.assertIn(flags[0], message)

    def test_a_bad_battle_is_refused_naming_its_value(self):
        for bad, named in (("x,0,y,3", "'0'"), ("x,-1,y,3", "'-1'"), (f"x,3,y,{trial.MAX_DUEL_COUNT + 1}", "'100'"), ("x,2.5,y,3", "'2.5'"), ("x,3,y,z", "'z'"), ("two words,3,y,3", "'two words'"),
                           ("x,3,a=b,3", "'a=b'"), (",3,y,3", "''"), ("x,3,y,3,left", "'left'"), ("x,3,y", "x,3,y"), ("x,3,y,3,player,9", "'9'"),
                           ("x,3,y,3,player,wall,9", "player,wall,9"), ("x,3,y,3,left,wall", "'left'"), ("x,\u0663,y,3", "count")):
            with self.subTest(bad=bad):
                message = self.refused(["--steps", "roles_duel", "--duel", bad, "--dry-run"])
                self.assertIn("--duel", message)
                self.assertIn(named, message)

    def test_the_cap_is_the_games(self):
        self.assertIn(f"MaxCount = {trial.MAX_DUEL_COUNT};", self.RULES_SOURCE.read_text(encoding="utf-8"))
        self.assertIn(f"duel=x,{trial.MAX_DUEL_COUNT},y,1,player", self.arm_with("--duel", f"x,{trial.MAX_DUEL_COUNT},y,1"))

    def test_the_sides_are_the_games(self):
        source = self.RULES_SOURCE.read_text(encoding="utf-8")
        for side in trial.DUEL_SIDES:
            self.assertIn(f'"{side}"', source)

    def test_the_orders_are_the_games(self):
        expected = 'order is "" or ' + " or ".join(f'"{order}"' for order in trial.DUEL_ORDERS)
        self.assertIn(expected, self.RULES_SOURCE.read_text(encoding="utf-8"))

    def wall_limit(self, *argv, wall=None):
        seen = {}

        def fake_main(rest):
            seen["limit"] = runner.arm_text_for("E:/out", SimpleNamespace(wall_limit=wall))[1]
            return 0

        with restoring_runner(main=fake_main), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})):
            trial.main(list(argv))
        return seen["limit"]

    def test_the_wall_limit_function_is_the_one_the_arm_text_uses(self):
        self.assertEqual(trial.wall_limit(1, 100.0), runner.DEFAULT_WALL_LIMIT_SECONDS)
        self.assertEqual(trial.wall_limit(3, 100.0), runner.DEFAULT_WALL_LIMIT_SECONDS + 200)
        self.assertEqual(trial.wall_limit(0, 100.0), runner.DEFAULT_WALL_LIMIT_SECONDS)

    def test_the_runners_deadline_grows_by_a_live_limit_for_each_battle_after_the_first(self):
        one = ["--steps", "roles_duel", *self.DUEL, "--live-limit", "100"]
        self.assertEqual(self.wall_limit(*one), runner.DEFAULT_WALL_LIMIT_SECONDS)
        self.assertEqual(self.wall_limit(*one, *self.DUEL, *self.DUEL), runner.DEFAULT_WALL_LIMIT_SECONDS + 200)
        self.assertEqual(self.wall_limit(*one, *self.DUEL, *self.DUEL, wall=77.0), 77.0, "a deadline the caller names stands")
        self.assertEqual(self.wall_limit("--steps", "roles_battle"), runner.DEFAULT_WALL_LIMIT_SECONDS)

    def test_the_id_rule_is_the_games(self):
        source = self.RULES_SOURCE.read_text(encoding="utf-8")
        self.assertIn("c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-')", source)
        for good in ("rohan_a", "a.b-c_1"):
            self.assertTrue(trial.DUEL_ID.fullmatch(good), good)
        for bad in ("", "a b", "a,b", "a=b", "caf\u00e9", "b\u0661"):
            self.assertFalse(trial.DUEL_ID.fullmatch(bad), bad)

    def test_the_help_names_the_step_and_its_flags(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        self.assertIn("roles_duel", action.help)
        flags = {flag for a in trial.build_parser()._actions for flag in a.option_strings}
        self.assertTrue({"--duel", "--fixed-step-ms", "--no-draw"} <= flags)

    def test_a_duel_run_that_passes_exits_zero(self):
        log = "\n".join([CLEAN_STAMP_LINE, pass_line("roles_duel", self.FACTS), UNLOAD_LINE])
        code, why = judge(FINAL, None, log, steps=("roles_duel",))
        self.assertEqual(code, 0, why)

    def test_a_run_of_three_battles_needs_three_lines(self):
        line = pass_line("roles_duel", self.FACTS)
        for lines, good in ((3, True), (2, False), (1, False), (4, False)):
            with self.subTest(lines=lines):
                code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, *[line] * lines, UNLOAD_LINE]), steps=("roles_duel",), duels=3)
                self.assertEqual(code == 0, good, why)
                if not good:
                    self.assertIn(f"{lines} roles_duel lines for 3 battles", why)

    def test_a_run_of_three_battles_beside_enter_needs_three_lines_of_each_step(self):
        duel, enter = pass_line("roles_duel", self.FACTS), pass_line("enter")
        for enters, duels_written, good, named in ((3, 3, True, ""), (1, 3, False, "1 enter lines for 3 battles"), (4, 3, False, "4 enter lines for 3 battles"),
                                                   (3, 2, False, "2 roles_duel lines for 3 battles")):
            with self.subTest(enters=enters, duels=duels_written):
                log = "\n".join([CLEAN_STAMP_LINE, *[enter] * enters, *[duel] * duels_written, UNLOAD_LINE])
                code, why = judge(FINAL, None, log, steps=("enter", "roles_duel"), duels=3)
                self.assertEqual(code == 0, good, why)
                self.assertIn(named, why)

    def test_a_run_with_no_duel_step_counts_no_step_by_battles(self):
        log = "\n".join([CLEAN_STAMP_LINE, pass_line("enter"), pass_line("fly"), UNLOAD_LINE])
        self.assertEqual(judge(FINAL, None, log, steps=("enter", "fly"), duels=3)[0], 0)

    def test_main_tells_the_judge_how_many_battles_it_asked_for(self):
        seen = {}

        def fake_main(rest):
            seen.update(runner.judge.keywords)
            return 0

        with restoring_runner(main=fake_main), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})):
            trial.main(["--steps", "roles_duel", *self.DUEL, *self.DUEL])
            self.assertEqual(seen["duels"], 2)
            trial.main(["--steps", "roles_battle"])
            self.assertEqual(seen["duels"], 0)

    def test_the_battle_judge_reads_a_battles_own_part_of_the_log_without_the_end_of_the_run(self):
        line = pass_line("roles_duel", self.FACTS)
        part = "\n".join([CLEAN_STAMP_LINE, line])
        self.assertIsNone(trial.log_problem(part, ("roles_duel",), (HEAD, {})))
        self.assertIn("no [SeatTrial] line", trial.log_problem(CLEAN_STAMP_LINE, ("roles_duel",), (HEAD, {})))
        self.assertIn("is not this checkout", trial.log_problem(part, ("roles_duel",), ("f" * 40, {})))
        self.assertIn("cannot be judged", trial.log_problem(part, ("roles_duel",), None))

    def test_a_refused_duel_fails_the_run_and_names_the_step(self):
        line = fail_line("roles_duel", "why=refused a=no_such_troop b=gundabad_grunt bad_key=none missing=character:no_such_troop")
        code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, line, UNLOAD_LINE]), steps=("roles_duel",))
        self.assertEqual(code, 1)
        self.assertIn("roles_duel", why)

    def test_the_refusal_facts_are_the_ones_the_launcher_writes(self):
        launcher = (TRIAL_SOURCE / "CommandTrialLauncher.cs").read_text(encoding="utf-8")
        self.assertIn("SeatTrialRules.Line(RolesTrialRows.Duel, false, DuelTrialRules.RefusedFacts(", launcher)
        self.assertIn('"why=refused a="', self.RULES_SOURCE.read_text(encoding="utf-8"))

    def test_the_docstring_points_at_the_heading_of_the_doc_for_the_duel_step(self):
        heading = "The duel step and the duel runner"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("### " + heading, (REPO / "docs" / "reference" / "unattended-game-runs.md").read_text(encoding="utf-8"))


class RolesSlowStepTests(unittest.TestCase):
    """The roles_slow probe (#1690): a MountSpeed slow on four groups of riders, two charges and a braking time. Known by name, left out of a run with no step list, run in a battle of its own beside enter at most,
    and judged with the step's line; its other lines (slow_row, slow_brake, slow_refresh) carry no step name, so the judge never reads them as a step."""

    RUN = ("roles_slow",)
    ROWS_SOURCE = REPO / "Main" / "Features" / "TroopRoles" / "RolesTrialRows.cs"
    FACTS = "rows=8 valid=8 enemy_min=62.3 brake_ms=250 refresh_count=60 refresh_p95_us=14.1"

    def slow_log(self, line=None, extra=()):
        return "\n".join([CLEAN_STAMP_LINE, line or pass_line("roles_slow", self.FACTS)] + list(extra) + [UNLOAD_LINE])

    def test_the_slow_tuple_is_the_row_between_the_duel_and_the_brace_probes(self):
        source = self.ROWS_SOURCE.read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(trial.SLOW_STEPS, ("roles_slow",))
        self.assertEqual(rows, trial.ROLES_STEPS)
        at = rows.index("roles_duel")
        self.assertEqual(rows[at + 1:at + 2], trial.SLOW_STEPS)
        self.assertEqual(rows[at + 2:], trial.FULL_STEPS + trial.WARG_FULL_STEPS + trial.SHOW_STEPS + trial.BRACE_STEPS)

    def test_the_slow_row_has_a_handler_in_the_clients_script(self):
        folder = REPO / "Client" / "Features" / "TroopRoles" / "Trial"
        self.assertIn("into[RolesTrialRows.Slow] = s => s.RolesSlow();", (folder / "CommandTrialScript.Roles.cs").read_text(encoding="utf-8"))
        self.assertIn("IEnumerable<Verdict> RolesSlow()", (folder / "CommandTrialScript.RolesSlow.cs").read_text(encoding="utf-8"))

    def test_the_slow_step_is_known_and_is_not_in_the_default_list(self):
        self.assertIn("roles_slow", trial.KNOWN_STEPS)
        self.assertNotIn("roles_slow", trial.STEPS)
        self.assertNotIn("roles_slow", trial.normalised_steps(None))
        self.assertEqual(len(set(trial.KNOWN_STEPS)), len(trial.KNOWN_STEPS), "no step name is shared by two features")

    def test_the_slow_step_alone_or_beside_enter_is_accepted_in_the_tables_order(self):
        self.assertEqual(trial.normalised_steps(" Roles_Slow "), self.RUN)
        self.assertEqual(trial.normalised_steps("roles_slow,enter"), ("enter", "roles_slow"))

    def test_the_slow_step_cannot_share_a_battle_with_another_roles_step(self):
        for text in ("roles_slow,roles_screen", "roles_screen,roles_slow", "roles_slow,roles_duel", "brace_probe,roles_slow", "enter,roles_slow,roles_battle"):
            with self.subTest(steps=text):
                with self.assertRaisesRegex(ValueError, "roles steps each run in a battle of their own.*roles_slow"):
                    trial.normalised_steps(text)

    def test_the_slow_step_beside_another_features_step_is_refused(self):
        for text in ("enter,fly,roles_slow", "roles_slow,hero_falls", "roles_slow,stamina_gate", "warg_gaits,enter,roles_slow", "advance_throwers,roles_slow"):
            with self.subTest(steps=text):
                with self.assertRaises(ValueError):
                    trial.normalised_steps(text)

    def test_the_help_and_the_arm_text_carry_the_slow_step(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        self.assertIn("roles_slow", action.help)
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="roles_slow")
        self.assertIn(("steps", "roles_slow"), trial.arm_pairs(known, "E:/out"))

    def test_a_slow_run_that_passes_exits_zero_with_its_other_lines_beside_the_step_line(self):
        written = (REPO / "TAOM.Tests" / "Features" / "TroopRoles" / "SlowTrialRulesTests.cs").read_text(encoding="utf-8")
        lines = re.findall(r'"(\[SeatTrial\] slow_\w+ [^"]*)"', written)
        self.assertEqual({line.split()[1] for line in lines}, {"slow_write", "slow_rest", "slow_row", "slow_brake", "slow_refresh"})
        rows = ["[2026-11-04 10:01:00] [INFO] " + line for line in lines]
        code, why = judge(FINAL, None, self.slow_log(extra=rows), steps=self.RUN)
        self.assertEqual(code, 0, why)
        self.assertIn("1 steps with a PASS line", why)

    def test_a_slow_run_with_no_line_for_the_step_fails_and_names_it(self):
        code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, UNLOAD_LINE]), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_slow", why)

    def test_a_failed_slow_step_fails_the_run_and_names_the_step(self):
        line = fail_line("roles_slow", "why=row_invalid phase=limiter_off group=3 rows=8 valid=7")
        code, why = judge(FINAL, None, self.slow_log(line=line), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_slow", why)

    def test_the_docs_list_the_slow_step_with_its_command(self):
        doc = (REPO / "docs" / "reference" / "unattended-game-runs.md").read_text(encoding="utf-8")
        self.assertIn("python tools/run_command_trial.py --steps roles_slow", doc)


class MeshProbeStepTests(unittest.TestCase):
    """The mesh probe step (#1676): the metamesh names from two wrapper flags written into the arm file. Known by name, left out of a run with no step list, refused without a name or with a
    name in both lists, and judged by its line."""

    ROWS_SOURCE = REPO / "Main" / "Features" / "MeshProbe" / "MeshProbeTrialRows.cs"
    RULES_SOURCE = REPO / "Main" / "Features" / "MeshProbe" / "MeshProbeTrialRules.cs"
    PROBE = ["--steps", "enter,mesh_probe", "--mesh-probe", "a_mesh,b_mesh", "--mesh-probe-absent", "gone_mesh"]
    FACTS = ("asked=2 found=2 missing=none meshes=a_mesh:2,b_mesh:1 faces=a_mesh:40,b_mesh:12 placed=2 picture=hud_mesh_probe.bmp absent_asked=1 absent_found=none")
    LEVEL_FACTS = (FACTS.replace("placed=2", "placed=5") + " levels=a_mesh:0/1/2,b_mesh:0/1 level_meshes=a_mesh:2/2/1,b_mesh:1/1 level_faces=a_mesh:40/20/8,b_mesh:12/6"
                   " default_materials=a_mesh:0/0/0,b_mesh:0/0 scale=a_mesh:1,b_mesh:1 not_shown=none")

    def main_with(self, argv):
        """main with the runner's own main faked: returns (exit code, the arm text main built)."""
        seen = {}

        def fake_main(rest):
            seen["arm"] = runner.arm_text_for("E:/out", SimpleNamespace(wall_limit=None))[0]
            return 0

        with restoring_runner(main=fake_main), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})):
            code = trial.main(argv)
        return code, seen.get("arm")

    def refused(self, argv):
        with restoring_runner(main=lambda rest: 0), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})), \
                contextlib.redirect_stderr(io.StringIO()) as err:
            with self.assertRaises(SystemExit) as stop:
                trial.main(argv)
        self.assertEqual(stop.exception.code, 2)
        return err.getvalue()

    def test_the_mesh_probe_tuple_is_the_row_list_names_in_order(self):
        source = self.ROWS_SOURCE.read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows, trial.MESH_PROBE_STEPS)

    def test_the_row_needs_enter_and_the_known_steps_are_joined_the_way_the_game_joins_them(self):
        self.assertRegex(self.ROWS_SOURCE.read_text(encoding="utf-8"), r'new SeatTrialStep\(Probe, new\[\] \{ "enter" \}, ')
        source = (DOMAIN_SOURCE / "SeatTrialSteps.cs").read_text(encoding="utf-8")
        self.assertIn(".Concat(ChariotTrialRows.Rows).Concat(MeshProbeTrialRows.Rows).Concat(FarCostTrialRows.Rows).Concat(HelmetsTrialRows.Rows).ToList();", source)
        self.assertEqual(trial.KNOWN_STEPS[-len(trial.HELMETS_STEPS) - len(trial.FAR_COST_STEPS) - len(trial.MESH_PROBE_STEPS):-len(trial.HELMETS_STEPS) - len(trial.FAR_COST_STEPS)], trial.MESH_PROBE_STEPS)
        self.assertEqual(len(set(trial.KNOWN_STEPS)), len(trial.KNOWN_STEPS), "no step name is shared by two features")

    def test_the_row_has_a_handler_in_the_clients_script(self):
        source = (REPO / "Client" / "Features" / "MeshProbe" / "Trial" / "CommandTrialScript.MeshProbe.cs").read_text(encoding="utf-8")
        self.assertIn("into[MeshProbeTrialRows.Probe] = s => s.MeshProbe();", source)
        self.assertIn("MeshProbeSteps(Handlers);", (TRIAL_SOURCE / "CommandTrialScript.cs").read_text(encoding="utf-8"))

    def test_the_step_is_known_left_out_of_the_default_list_and_runs_beside_enter(self):
        self.assertIn("mesh_probe", trial.KNOWN_STEPS)
        self.assertNotIn("mesh_probe", trial.STEPS)
        self.assertNotIn("mesh_probe", trial.normalised_steps(None))
        self.assertEqual(trial.normalised_steps(" Mesh_Probe , ENTER"), ("enter", "mesh_probe"))

    def test_the_arm_text_carries_both_lists_trimmed(self):
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="enter,mesh_probe", mesh_probe=" a_mesh , b_mesh", mesh_probe_absent="gone_mesh")
        pairs = trial.arm_pairs(known, "E:/out")
        self.assertIn(("mesh_probe", "a_mesh,b_mesh"), pairs)
        self.assertIn(("mesh_probe_absent", "gone_mesh"), pairs)
        self.assertEqual(pairs[-2:], [("out", "E:/out"), ("quit", 1)])

    def test_an_empty_absent_list_writes_no_key(self):
        for absent in (None, "", "  "):
            known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="enter,mesh_probe", mesh_probe="a_mesh", mesh_probe_absent=absent)
            self.assertEqual([key for key, _ in trial.arm_pairs(known, "E:/out") if key.startswith("mesh_probe")], ["mesh_probe"], absent)

    def test_each_arm_key_is_one_the_options_read(self):
        source = (TRIAL_SOURCE / "CommandTrialOptions.cs").read_text(encoding="utf-8")
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="enter,mesh_probe", mesh_probe="a", mesh_probe_absent="b")
        keys = [key for key, _ in trial.arm_pairs(known, "E:/out") if key.startswith("mesh_probe")]
        self.assertEqual(keys, ["mesh_probe", "mesh_probe_absent"])
        for key in keys:
            self.assertIn(f'case "{key}":', source, key)

    def test_no_probe_flag_means_no_probe_key(self):
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="enter,fly")
        self.assertFalse([key for key, _ in trial.arm_pairs(known, "E:/out") if key.startswith("mesh_probe")])

    def test_main_writes_both_lists_into_the_arm_file(self):
        code, arm = self.main_with([*self.PROBE, "--dry-run"])
        self.assertEqual(code, 0)
        for line in ("steps=enter,mesh_probe\n", "mesh_probe=a_mesh,b_mesh\n", "mesh_probe_absent=gone_mesh\n"):
            self.assertIn(line, arm)

    def test_the_step_with_one_name_and_no_control_is_accepted(self):
        code, arm = self.main_with(["--steps", "enter,mesh_probe", "--mesh-probe", "some_mesh", "--dry-run"])
        self.assertEqual(code, 0)
        self.assertIn("mesh_probe=some_mesh\n", arm)
        self.assertNotIn("mesh_probe_absent", arm)

    def test_the_step_with_no_name_or_an_empty_list_is_refused_naming_the_flag(self):
        for argv in (["--steps", "enter,mesh_probe", "--dry-run"], ["--steps", "enter,mesh_probe", "--mesh-probe", "", "--dry-run"],
                     ["--steps", "enter,mesh_probe", "--mesh-probe", "  ", "--mesh-probe-absent", "gone_mesh", "--dry-run"],
                     ["--steps", "enter,mesh_probe", "--mesh-probe-absent", "gone_mesh", "--dry-run"]):
            with self.subTest(argv=argv):
                self.assertIn("--mesh-probe", self.refused(argv))

    def test_a_name_in_both_lists_is_refused_whatever_its_case(self):
        for present, absent in (("a_mesh,b_mesh", "c_mesh,b_mesh"), ("A_Mesh", "a_mesh")):
            with self.subTest(present=present):
                message = self.refused(["--steps", "enter,mesh_probe", "--mesh-probe", present, "--mesh-probe-absent", absent, "--dry-run"])
                self.assertIn("both", message)

    def test_an_empty_or_illegal_name_in_either_list_is_refused(self):
        for bad in ("a,,b", "a,", ",a", "a b", "a=b", "caf\u00e9", "a;b"):
            with self.subTest(bad=bad):
                self.refused(["--steps", "enter,mesh_probe", "--mesh-probe", bad, "--dry-run"])
                self.refused(["--steps", "enter,mesh_probe", "--mesh-probe", "ok_mesh", "--mesh-probe-absent", bad, "--dry-run"])

    def test_the_flags_without_the_step_are_refused(self):
        self.assertIn("mesh_probe", self.refused(["--steps", "enter,fly", "--mesh-probe", "a_mesh", "--dry-run"]))
        self.assertIn("mesh_probe", self.refused(["--mesh-probe-absent", "a_mesh", "--dry-run"]))

    def test_the_name_rule_is_the_games(self):
        source = self.RULES_SOURCE.read_text(encoding="utf-8")
        self.assertIn("c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-')", source)
        for good in ("a_mesh", "a.b-c_1"):
            self.assertTrue(trial.MESH_NAME.fullmatch(good), good)
        for bad in ("", "a b", "a,b", "a=b", "caf\u00e9", "b\u0661"):
            self.assertFalse(trial.MESH_NAME.fullmatch(bad), bad)

    def test_the_help_names_the_step_and_its_flags(self):
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        self.assertIn("mesh_probe", action.help)
        flags = {flag for a in trial.build_parser()._actions for flag in a.option_strings}
        self.assertTrue({"--mesh-probe", "--mesh-probe-absent", "--mesh-probe-levels", "--mesh-probe-min-levels", "--mesh-probe-allow-default"} <= flags)

    def test_the_level_flags_write_their_arm_keys_as_whole_numbers(self):
        code, arm = self.main_with([*self.PROBE, "--mesh-probe-levels", "6", "--mesh-probe-min-levels", "3", "--dry-run"])
        self.assertEqual(code, 0)
        self.assertIn("mesh_probe_levels=6\n", arm)
        self.assertIn("mesh_probe_min_levels=3\n", arm)

    def test_with_no_level_flag_the_arm_file_has_no_level_or_allow_key(self):
        code, arm = self.main_with([*self.PROBE, "--dry-run"])
        self.assertEqual(code, 0)
        self.assertNotIn("levels", arm)
        self.assertNotIn("allow_default", arm)

    def test_the_minimum_alone_is_written_and_the_level_count_alone_too(self):
        _, arm = self.main_with(["--steps", "enter,mesh_probe", "--mesh-probe", "a_mesh", "--mesh-probe-min-levels", "8", "--dry-run"])
        self.assertIn("mesh_probe_min_levels=8\n", arm)
        self.assertNotIn("mesh_probe_levels", arm)
        _, arm = self.main_with(["--steps", "enter,mesh_probe", "--mesh-probe", "a_mesh", "--mesh-probe-levels", "1", "--dry-run"])
        self.assertIn("mesh_probe_levels=1\n", arm)

    def test_a_level_count_out_of_range_or_no_whole_number_is_refused(self):
        for flag, bad in (("--mesh-probe-levels", "0"), ("--mesh-probe-levels", "9"), ("--mesh-probe-levels", "-1"), ("--mesh-probe-levels", "2.5"), ("--mesh-probe-levels", "x"),
                          ("--mesh-probe-min-levels", "0"), ("--mesh-probe-min-levels", "9"), ("--mesh-probe-min-levels", "")):
            with self.subTest(flag=flag, bad=bad):
                self.assertIn("level count", self.refused([*self.PROBE, flag, bad, "--dry-run"]))

    def test_the_largest_counts_the_game_takes_are_accepted(self):
        code, arm = self.main_with([*self.PROBE, "--mesh-probe-levels", "8", "--mesh-probe-min-levels", "8", "--dry-run"])
        self.assertEqual(code, 0)
        self.assertIn("mesh_probe_levels=8\n", arm)

    def test_the_parser_takes_its_ranges_from_the_table(self):
        narrow = tuple((flag, attribute, key, 2, 3, text) for flag, attribute, key, _, _, text in trial.MESH_PROBE_COUNTS)
        with mock.patch.object(trial, "MESH_PROBE_COUNTS", narrow):
            parser = trial.build_parser()
            for flag, attribute, _, _, _, _ in narrow:
                self.assertEqual(getattr(parser.parse_args([flag, "3"]), attribute), 3)
                for bad in ("1", "4"):
                    with self.subTest(flag=flag, bad=bad), contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit):
                        parser.parse_args([flag, bad])
        self.assertEqual([(least, most) for _, _, _, least, most, _ in trial.MESH_PROBE_COUNTS], [(1, 8), (1, 8)])

    def test_the_level_flags_without_the_step_or_without_a_name_are_refused(self):
        for flag in ("--mesh-probe-levels", "--mesh-probe-min-levels"):
            with self.subTest(flag=flag):
                self.assertIn("mesh_probe", self.refused(["--steps", "enter,fly", flag, "3", "--dry-run"]))
                self.assertIn(flag, self.refused(["--steps", "enter,fly", "--mesh-probe", "a_mesh", flag, "3", "--dry-run"]))
                self.assertIn("--mesh-probe", self.refused(["--steps", "enter,mesh_probe", flag, "3", "--dry-run"]))

    def test_the_allow_default_flag_is_a_comma_list_or_repeated_and_is_written_flat(self):
        _, arm = self.main_with([*self.PROBE, "--mesh-probe-allow-default", "a_mesh", "--mesh-probe-allow-default", "b_mesh", "--dry-run"])
        self.assertIn("mesh_probe_allow_default=a_mesh,b_mesh\n", arm)
        _, arm = self.main_with([*self.PROBE, "--mesh-probe-allow-default", " a_mesh , b_mesh ", "--dry-run"])
        self.assertIn("mesh_probe_allow_default=a_mesh,b_mesh\n", arm)

    def test_the_allow_default_flag_is_refused_without_the_step_with_a_bad_name_or_with_a_name_the_probe_does_not_name(self):
        self.assertIn("mesh_probe", self.refused(["--steps", "enter,fly", "--mesh-probe-allow-default", "a_mesh", "--dry-run"]))
        self.assertIn("--mesh-probe-allow-default", self.refused(["--steps", "enter,fly", "--mesh-probe", "a_mesh", "--mesh-probe-allow-default", "a_mesh", "--dry-run"]))
        self.assertIn("not a metamesh name", self.refused([*self.PROBE, "--mesh-probe-allow-default", "a b", "--dry-run"]))
        self.assertIn("does not", self.refused([*self.PROBE, "--mesh-probe-allow-default", "other_mesh", "--dry-run"]))

    def test_each_level_and_allow_arm_key_is_one_the_options_read_and_the_range_is_the_games(self):
        options = (TRIAL_SOURCE / "CommandTrialOptions.cs").read_text(encoding="utf-8")
        rules = (REPO / "Main" / "Features" / "MeshProbe" / "MeshProbeLevelRules.cs").read_text(encoding="utf-8")
        for key in [key for _, _, key, _, _, _ in trial.MESH_PROBE_COUNTS] + ["mesh_probe_allow_default"]:
            self.assertIn(f'case "{key}":', options, key)
        self.assertIn("MaxLevels = 8;", rules)

    def test_the_picture_is_one_the_runner_turns_into_a_png(self):
        match = re.search(r'PictureFile = "([^"]+)"', self.RULES_SOURCE.read_text(encoding="utf-8"))
        self.assertTrue(match)
        self.assertTrue(match.group(1).startswith("hud_") and match.group(1).endswith(".bmp"), match.group(1))
        self.assertIn('glob("hud_*.bmp")', (REPO / "tools" / "run_fords_autorun.py").read_text(encoding="utf-8"))

    def test_a_mesh_probe_run_that_passes_exits_zero(self):
        log = "\n".join([CLEAN_STAMP_LINE, pass_line("enter"), pass_line("mesh_probe", self.FACTS), UNLOAD_LINE])
        code, why = judge(FINAL, None, log, steps=("enter", "mesh_probe"))
        self.assertEqual(code, 0, why)

    def test_a_probe_line_with_the_level_words_passes_and_one_with_reason_levels_or_material_fails(self):
        passing = "\n".join([CLEAN_STAMP_LINE, pass_line("enter"), pass_line("mesh_probe", self.LEVEL_FACTS), UNLOAD_LINE])
        code, why = judge(FINAL, None, passing, steps=("enter", "mesh_probe"))
        self.assertEqual(code, 0, why)
        for reason in ("levels", "material"):
            with self.subTest(reason=reason):
                log = "\n".join([CLEAN_STAMP_LINE, pass_line("enter"), fail_line("mesh_probe", f"reason={reason} " + self.LEVEL_FACTS), UNLOAD_LINE])
                code, why = judge(FINAL, None, log, steps=("enter", "mesh_probe"))
                self.assertEqual(code, 1)
                self.assertIn("mesh_probe", why)

    def test_the_new_reasons_and_words_are_the_ones_the_game_writes(self):
        rules = self.RULES_SOURCE.read_text(encoding="utf-8")
        level_rules = (REPO / "Main" / "Features" / "MeshProbe" / "MeshProbeLevelRules.cs").read_text(encoding="utf-8")
        for reason in ("levels", "material", "bad-levels"):
            self.assertIn(f'= "{reason}";', rules)
        for word in ("levels=", "level_meshes=", "level_faces=", "default_materials=", "scale=", "not_shown="):
            self.assertIn(f'" {word}"', level_rules)
        self.assertNotIn("distance_level", level_rules)

    def test_a_failed_probe_fails_the_run_and_names_the_step(self):
        line = fail_line("mesh_probe", "reason=absent-name-found " + self.FACTS.replace("absent_found=none", "absent_found=gone_mesh"))
        log = "\n".join([CLEAN_STAMP_LINE, pass_line("enter"), line, UNLOAD_LINE])
        code, why = judge(FINAL, None, log, steps=("enter", "mesh_probe"))
        self.assertEqual(code, 1)
        self.assertIn("mesh_probe", why)

    def test_a_run_with_no_line_for_the_probe_fails_and_names_it(self):
        log = "\n".join([CLEAN_STAMP_LINE, pass_line("enter"), UNLOAD_LINE])
        code, why = judge(FINAL, None, log, steps=("enter", "mesh_probe"))
        self.assertEqual(code, 1)
        self.assertIn("mesh_probe", why)

    def test_the_docstring_points_at_the_heading_of_the_doc_for_the_step(self):
        heading = "The mesh probe step"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("## " + heading, (REPO / "docs" / "features" / "kitless-mesh-export.md").read_text(encoding="utf-8"))


class RolesShowStepTests(unittest.TestCase):
    """The roles_show step: Gondor with a Fountain Guard hero against Gundabad for pictures of the effect bar, company marks and crosshair plate."""

    RUN = ("roles_show",)
    ROWS_SOURCE = REPO / "Main" / "Features" / "TroopRoles" / "RolesTrialRows.cs"
    FACTS = "effects_max=2 kinds=bleed+sunder bar_seconds=18.4 plate_seconds=6.2 panel=2 pictures=6 plate_pictures=3 target_effect_seconds=4.1 target_drain_seconds=2.6 healed=3 allies=180/221 enemies=95/270"

    def show_log(self, line=None):
        return "\n".join([CLEAN_STAMP_LINE, line or pass_line("roles_show", self.FACTS), UNLOAD_LINE])

    def test_the_show_tuple_is_between_warg_full_and_the_brace_probes(self):
        source = self.ROWS_SOURCE.read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(trial.SHOW_STEPS, ("roles_show",))
        self.assertEqual(rows, trial.ROLES_STEPS)
        at = rows.index("warg_full")
        self.assertEqual(rows[at + 1:at + 2], trial.SHOW_STEPS)
        self.assertEqual(rows[at + 2:], trial.BRACE_STEPS)

    def test_the_show_row_has_a_handler_in_the_clients_script(self):
        folder = REPO / "Client" / "Features" / "TroopRoles" / "Trial"
        self.assertIn("into[RolesTrialRows.Show] = s => s.RolesShow();", (folder / "CommandTrialScript.Roles.cs").read_text(encoding="utf-8"))
        self.assertIn("IEnumerable<Verdict> RolesShow()", (folder / "CommandTrialScript.RolesShow.cs").read_text(encoding="utf-8"))

    def test_the_show_step_is_known_and_left_out_of_the_default_list(self):
        self.assertIn("roles_show", trial.KNOWN_STEPS)
        self.assertNotIn("roles_show", trial.STEPS)
        self.assertNotIn("roles_show", trial.normalised_steps(None))

    def test_the_show_step_is_accepted_alone_and_refused_beside_enter(self):
        self.assertEqual(trial.normalised_steps(" Roles_Show "), self.RUN)
        with self.assertRaisesRegex(ValueError, "roles_show runs alone"):
            trial.normalised_steps("roles_show,enter")

    def test_the_show_step_cannot_share_a_battle_with_another_roles_step_or_other_feature(self):
        for text in ("roles_show,roles_battle", "warg_full,roles_show", "brace_probe,roles_show"):
            with self.subTest(steps=text):
                with self.assertRaisesRegex(ValueError, "roles steps each run in a battle of their own.*roles_show"):
                    trial.normalised_steps(text)
        for text in ("enter,fly,roles_show", "roles_show,hero_falls", "roles_show,stamina_gate", "warg_gaits,enter,roles_show"):
            with self.subTest(steps=text):
                with self.assertRaises(ValueError):
                    trial.normalised_steps(text)

    def test_the_docstring_help_and_arm_text_carry_the_show_step(self):
        self.assertIn("The roles_show step", trial.__doc__)
        action = next(a for a in trial.build_parser()._actions if a.dest == "steps")
        self.assertIn("roles_show", action.help)
        known = SimpleNamespace(scene="battle_terrain_a", live_limit=420, steps="roles_show")
        self.assertIn(("steps", "roles_show"), trial.arm_pairs(known, "E:/out"))

    def test_a_show_run_is_judged_by_its_step_line(self):
        code, why = judge(FINAL, None, self.show_log(), steps=self.RUN)
        self.assertEqual(code, 0, why)
        self.assertIn("1 steps with a PASS line", why)
        code, why = judge(FINAL, None, "\n".join([CLEAN_STAMP_LINE, UNLOAD_LINE]), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_show", why)
        code, why = judge(FINAL, None, self.show_log(fail_line("roles_show", "why=hero-dead " + self.FACTS)), steps=self.RUN)
        self.assertEqual(code, 1)
        self.assertIn("roles_show", why)


class FarCostStepTests(unittest.TestCase):
    """The far_cost step: step registration, window parsing, neighbour-A comparison, engine_config.txt check and docs."""

    ROWS_SOURCE = REPO / "Main" / "Features" / "MissionPerf" / "FarCostTrialRows.cs"
    FACTS = "windows=41/41 options_ok=1 restored=1 pictures=5/5 pictures_exist=1 paused=1850 hidden_left=0 min_field=1850"

    def window_line(self, number, arm, mean_ms, p95_ms=20.0, main_ms=10.0, render_ms=8.0, cpu_ms=30.0, hidden=0, options=None, no_change=False):
        if options is None:
            options = (1, 1, 4, 1, 5, 2) if arm == "S" else (2, 0, 0, 0, 0, 0) if arm == "L" else (2, 1, 4, 1, 5, 2)
        shadow, anim, char_detail, cloth, ragdolls, particle = options
        if no_change:
            opts_text = trial.format_far_cost_arm_options(arm, options)
            tail = f" no change on this PC ({opts_text})" if opts_text else " no change on this PC"
        else:
            tail = ""
        return (
            f"[2026-12-03 10:00:00] [INFO] [SeatTrial] far_cost_window step=far_cost arm={arm} number={number} frames=360 "
            f"frame_mean_ms={mean_ms:.2f} frame_p95_ms={p95_ms:.2f} main_ms={main_ms:.2f} render_ms={render_ms:.2f} cpu_ms={cpu_ms:.2f} "
            f"shadow_type={shadow} anim={anim} char_detail={char_detail} cloth={cloth} ragdolls={ragdolls} particle={particle} "
            f"hidden={hidden} bands=12,84,310,620,825{tail}"
        )

    def test_the_far_cost_tuple_matches_the_row_list_and_handler(self):
        source = self.ROWS_SOURCE.read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows, trial.FAR_COST_STEPS)
        self.assertEqual(trial.KNOWN_STEPS[-len(trial.HELMETS_STEPS) - len(trial.FAR_COST_STEPS):-len(trial.HELMETS_STEPS)], trial.FAR_COST_STEPS)
        script = (REPO / "Client" / "Features" / "MissionPerf" / "Trial" / "CommandTrialScript.FarCost.cs").read_text(encoding="utf-8")
        self.assertIn("into[FarCostTrialRows.FarCost] = s => s.FarCost();", script)
        self.assertIn("FarCostSteps(Handlers);", (TRIAL_SOURCE / "CommandTrialScript.cs").read_text(encoding="utf-8"))

    def test_the_step_is_known_left_out_of_default_and_runs_alone_or_with_enter(self):
        self.assertIn("far_cost", trial.KNOWN_STEPS)
        self.assertNotIn("far_cost", trial.STEPS)
        self.assertNotIn("far_cost", trial.normalised_steps(None))
        self.assertEqual(trial.normalised_steps("far_cost"), ("far_cost",))
        self.assertEqual(trial.normalised_steps(" FAR_COST , enter "), ("enter", "far_cost"))
        for bad, pattern in (
            ("enter,fly,far_cost", "far_cost step runs alone or with enter only.*fly"),
            ("enter,mesh_probe,far_cost", "far_cost step runs alone or with enter only.*mesh_probe"),
            ("far_cost,roles_full", "roles step runs with enter only.*far_cost"),
        ):
            with self.subTest(bad=bad), self.assertRaisesRegex(ValueError, pattern):
                trial.normalised_steps(bad)

    def test_default_live_limit_fits_far_cost_budget_and_keeps_other_defaults(self):
        self.assertEqual(trial.FAR_COST_LIVE_LIMIT, 540)
        self.assertEqual(trial.default_live_limit(("far_cost",)), 540)
        self.assertEqual(trial.default_live_limit(("enter", "far_cost")), 540)
        self.assertEqual(trial.default_live_limit(("enter", "fly")), trial.DEFAULT_LIVE_LIMIT)

    def test_parse_and_summarize_compare_each_arm_to_its_neighbouring_a_windows_and_apply_two_spread_verdict(self):
        # A alternates between 19.5 and 20.5 (stdev > 0); S is -3.0 (faster), L is -0.3 (no difference),
        # H30 is -2.5 (faster), H0 is +2.5 (slower).
        a_values = [19.5, 20.5, 19.5, 20.5]
        lines = []
        number = 0
        for _ in range(5):
            round_spec = [
                ("A", a_values[0]), ("S", 17.0),
                ("A", a_values[1]), ("L", 19.7),
                ("A", a_values[2]), ("H30", 17.5),
                ("A", a_values[3]), ("H0", 22.5),
            ]
            for arm, val in round_spec:
                number += 1
                lines.append(self.window_line(number, arm, val))
        lines.append(self.window_line(41, "A", 19.5))
        windows = trial.parse_far_cost_windows("\n".join(lines))
        self.assertEqual(len(windows), 41)
        summary = trial.summarize_far_cost(windows, "frame_mean_ms")
        self.assertEqual(summary["a_count"], 21)
        expected_a_mean = sum(a_values * 5 + [19.5]) / 21
        self.assertAlmostEqual(summary["a_mean"], expected_a_mean, places=5)
        self.assertGreater(summary["a_spread"], 0.9)
        self.assertLess(summary["a_spread"], 1.1)
        self.assertAlmostEqual(summary["arms"]["S"]["delta"], -3.0, places=5)
        self.assertEqual(summary["arms"]["S"]["verdict"], "faster")
        self.assertAlmostEqual(summary["arms"]["L"]["delta"], -0.3, places=5)
        self.assertEqual(summary["arms"]["L"]["verdict"], "no difference")
        self.assertAlmostEqual(summary["arms"]["H30"]["delta"], -2.5, places=5)
        self.assertEqual(summary["arms"]["H30"]["verdict"], "faster")
        self.assertAlmostEqual(summary["arms"]["H0"]["delta"], 2.5, places=5)
        self.assertEqual(summary["arms"]["H0"]["verdict"], "slower")

        report = trial.format_far_cost_report(windows)
        self.assertIn("a_spread=", report)
        self.assertIn("verdict=no difference", report)
        self.assertIn("arm=H30", report)
        self.assertNotIn("omitted=", report)

    def test_a_spread_leaves_out_a_steady_rise_over_the_battle(self):
        offsets = {"A": 0.0, "S": -2.0, "L": -0.2, "H30": -1.0, "H0": 1.5}
        order = ("A", "S", "A", "L", "A", "H30", "A", "H0") * 5 + ("A",)
        lines = []
        a_values = []
        a_index = 0
        for number, arm in enumerate(order, start=1):
            val = 10.0 + 0.5 * number + offsets[arm]
            if arm == "A":
                val += 0.1 if a_index % 2 == 0 else -0.1
                a_values.append(val)
                a_index += 1
            lines.append(self.window_line(number, arm, val))
        self.assertEqual(len(lines), 41)
        self.assertGreater(statistics.stdev(a_values), 5.0)

        windows = trial.parse_far_cost_windows("\n".join(lines))
        summary = trial.summarize_far_cost(windows, "frame_mean_ms")
        self.assertEqual(summary["a_count"], 21)
        self.assertIsNotNone(summary["a_spread"])
        self.assertGreater(summary["a_spread"], 0.0)
        self.assertLess(summary["a_spread"], 0.5)
        self.assertAlmostEqual(summary["arms"]["S"]["delta"], -2.0, places=5)
        self.assertEqual(summary["arms"]["S"]["verdict"], "faster")
        self.assertAlmostEqual(summary["arms"]["L"]["delta"], -0.2, places=5)
        self.assertEqual(summary["arms"]["L"]["verdict"], "no difference")
        self.assertAlmostEqual(summary["arms"]["H30"]["delta"], -1.0, places=5)
        self.assertEqual(summary["arms"]["H30"]["verdict"], "faster")
        self.assertAlmostEqual(summary["arms"]["H0"]["delta"], 1.5, places=5)
        self.assertEqual(summary["arms"]["H0"]["verdict"], "slower")

    def test_a_spread_skips_an_a_window_whose_a_neighbour_is_missing(self):
        # A windows on every odd number 1 to 17 rise by 1 ms a window; A window 5 is missing. A3 and A7 lose a
        # neighbour and give no residual, so the rise stays out of the spread and S (1 ms below its neighbours) is faster.
        lines = [self.window_line(number, "A", 10.0 + number) for number in range(1, 18, 2) if number != 5]
        lines.append(self.window_line(8, "S", 17.0))
        windows = trial.parse_far_cost_windows("\n".join(lines))
        summary = trial.summarize_far_cost(windows, "frame_mean_ms")
        self.assertEqual(summary["a_count"], 8)
        self.assertAlmostEqual(summary["a_spread"], 0.0, places=9)
        self.assertAlmostEqual(summary["arms"]["S"]["delta"], -1.0, places=9)
        self.assertEqual(summary["arms"]["S"]["verdict"], "faster")

    def test_a_spread_is_none_with_fewer_than_two_a_residuals(self):
        lines = [
            self.window_line(1, "A", 20.0),
            self.window_line(2, "S", 17.0),
            self.window_line(3, "A", 20.5),
            self.window_line(5, "A", 20.2),
        ]
        windows = trial.parse_far_cost_windows("\n".join(lines))
        summary = trial.summarize_far_cost(windows, "frame_mean_ms")
        self.assertEqual(summary["a_count"], 3)
        self.assertIsNone(summary["a_spread"])
        self.assertEqual(summary["arms"]["S"]["count"], 1)
        self.assertAlmostEqual(summary["arms"]["S"]["delta"], -3.25, places=5)
        self.assertEqual(summary["arms"]["S"]["verdict"], "inconclusive")

    def test_missing_neighbour_omits_window_by_window_number_and_report_says_so(self):
        lines = [
            self.window_line(1, "A", 20.0),
            self.window_line(2, "S", 17.0),
            # window 3 (A) is missing: window 2 has no number+1 and window 4 has no number-1.
            self.window_line(4, "L", 19.5),
            self.window_line(5, "A", 20.5),
            self.window_line(6, "H30", 17.5),
            self.window_line(7, "A", 19.5),
        ]
        windows = trial.parse_far_cost_windows("\n".join(lines))
        summary = trial.summarize_far_cost(windows, "frame_mean_ms")
        self.assertEqual(summary["arms"]["S"]["count"], 0)
        self.assertEqual(summary["arms"]["S"]["omitted"], 1)
        self.assertEqual(summary["arms"]["L"]["count"], 0)
        self.assertEqual(summary["arms"]["L"]["omitted"], 1)
        self.assertEqual(summary["arms"]["H30"]["count"], 1)
        self.assertEqual(summary["arms"]["H30"]["omitted"], 0)
        report = trial.format_far_cost_report(windows)
        self.assertIn("omitted=1 (missing neighbour)", report)

    def test_no_change_on_this_pc_is_reported_with_option_names_and_values(self):
        lines = [
            self.window_line(1, "A", 20.0, options=(1, 0, 1, 0, 2, 0)),
            self.window_line(2, "S", 20.0, options=(1, 0, 1, 0, 2, 0), no_change=True),
            self.window_line(3, "A", 20.5, options=(1, 0, 1, 0, 2, 0)),
            self.window_line(4, "L", 20.2, options=(1, 0, 1, 0, 2, 0), no_change=True),
            self.window_line(5, "A", 20.1, options=(1, 0, 1, 0, 2, 0)),
        ]
        windows = trial.parse_far_cost_windows("\n".join(lines))
        summary = trial.summarize_far_cost(windows, "frame_mean_ms")
        self.assertEqual(summary["arms"]["S"]["verdict"], "no change on this PC")
        self.assertEqual(summary["arms"]["L"]["verdict"], "no change on this PC")
        report = trial.format_far_cost_report(windows)
        self.assertIn("verdict=no change on this PC (shadow_type=1)", report)
        self.assertIn("verdict=no change on this PC (anim=0 char_detail=1 cloth=0 ragdolls=2 particle=0)", report)

    def test_judge_has_no_config_check_parameter_and_no_split_helper(self):
        self.assertNotIn("config_check", trial.judge.__code__.co_varnames)
        self.assertFalse(hasattr(trial, "_judge_core"))

    def test_write_bytes_atomically_uses_sibling_temp_and_preserves_target_on_error(self):
        with tempfile.TemporaryDirectory() as tmp_name:
            target = Path(tmp_name) / "engine_config.txt"
            target.write_bytes(b"original\r\n")
            seen_replace = []
            real_replace = os.replace

            def spy_replace(src, dst):
                seen_replace.append((Path(src), Path(dst)))
                return real_replace(src, dst)

            with mock.patch.object(trial.os, "replace", side_effect=spy_replace):
                trial.write_bytes_atomically(target, b"restored\r\n")
            self.assertEqual(target.read_bytes(), b"restored\r\n")
            self.assertEqual(len(seen_replace), 1)
            self.assertEqual(seen_replace[0][0].parent, target.parent)
            self.assertNotEqual(seen_replace[0][0], target)
            self.assertEqual([p.name for p in target.parent.iterdir()], ["engine_config.txt"])

            with mock.patch.object(trial.os, "replace", side_effect=OSError("replace blocked")):
                with self.assertRaises(OSError):
                    trial.write_bytes_atomically(target, b"half-written\r\n")
            self.assertEqual(target.read_bytes(), b"restored\r\n")
            self.assertEqual([p.name for p in target.parent.iterdir()], ["engine_config.txt"])

    def test_restore_engine_config_skips_same_restores_diff_and_guards_alive_or_write_error(self):
        with tempfile.TemporaryDirectory() as tmp_name:
            root = Path(tmp_name)
            cfg = root / "engine_config.txt"
            backup = root / "engine_config.before.txt"
            before = b"safely_exited = 1\r\nshadowmap_type = 2\r\n"
            mutated = b"safely_exited = 1\r\nshadowmap_type = 1\r\n"
            cfg.write_bytes(before)

            said = []
            with mock.patch.object(trial, "write_bytes_atomically", wraps=trial.write_bytes_atomically) as writer:
                self.assertIsNone(trial.restore_engine_config(cfg, before, backup, say=said.append, game_alive=False))
                writer.assert_not_called()
            self.assertEqual(said, [])

            cfg.write_bytes(mutated)
            with mock.patch.object(trial, "write_bytes_atomically", wraps=trial.write_bytes_atomically) as writer:
                err_alive = trial.restore_engine_config(cfg, before, backup, say=said.append, game_alive=True)
                writer.assert_not_called()
            self.assertIsNotNone(err_alive)
            self.assertIn(str(backup), err_alive)
            self.assertEqual(cfg.read_bytes(), mutated)

            err_restored = trial.restore_engine_config(cfg, before, backup, say=said.append, game_alive=False)
            self.assertIsNone(err_restored)
            self.assertEqual(cfg.read_bytes(), before)
            self.assertEqual(len(said), 1)
            self.assertIn("shadowmap_type", said[0])

            cfg.write_bytes(mutated)
            with mock.patch.object(trial, "write_bytes_atomically", side_effect=PermissionError("locked")):
                err_write = trial.restore_engine_config(cfg, before, backup, say=said.append, game_alive=False)
            self.assertIsNotNone(err_write)
            self.assertIn(str(backup), err_write)
            self.assertIsNotNone(trial.restore_engine_config(cfg, None, backup))

    def test_far_cost_run_restores_engine_config_on_every_end_and_prints_summary(self):
        with tempfile.TemporaryDirectory() as tmp_name:
            root = Path(tmp_name)
            (root / "bin" / "Logs").mkdir(parents=True)
            (root / "logs").mkdir()
            cfg = root / "engine_config.txt"
            before = b"safely_exited = 1\r\nshadowmap_type = 2\r\n"
            mutated = b"safely_exited = 1\r\nshadowmap_type = 1\r\n"
            cfg.write_bytes(before)
            window_lines = [self.window_line(1, "A", 16.0), self.window_line(2, "S", 14.0), self.window_line(3, "A", 16.2)]
            log_text = "\n".join([CLEAN_STAMP_LINE, *window_lines, pass_line("far_cost", self.FACTS), UNLOAD_LINE])
            seen_arms = []

            def run_case(mode, mutate, extra_argv=(), write_side_effect=None):
                cfg.write_bytes(before)
                seen_folder = []
                events = []
                last_proc = []

                class FakeGame:
                    def __init__(self, command, cwd=None, env=None, **kwargs):
                        self.pid = 4242
                        self.returncode = None if mode in ("kill", "kill_stuck", "user_stop") else (-1073741819 if mode == "crash" else 0)
                        last_proc.append(self)
                        arm = Path(env[trial.ENV_VAR])
                        kv = dict(line.split("=", 1) for line in arm.read_text(encoding="utf-8").splitlines())
                        seen_arms.append(kv)
                        out = Path(kv["out"])
                        seen_folder.append(out)
                        log = root / "bin" / "Logs" / "taom_debug_2026-12-03_10-00-00.log"
                        step_log = log_text if mode != "step_fail" else "\n".join([CLEAN_STAMP_LINE, fail_line("far_cost", "why=field"), UNLOAD_LINE])
                        log.write_text(step_log, encoding="utf-8")
                        if mode not in ("crash", "user_stop"):
                            done_reason = "live_limit" if mode == "live_limit" else "final"
                            (out / trial.DONE_FILE).write_text(
                                f"reason={done_reason}\nrun=1\nreport=none\nlog={log}\nlive_seconds=330.0\nwall_seconds=340.0\n"
                                "started=2026-12-03T10:00:00.0000000+00:00\nended=2026-12-03T10:05:40.0000000+00:00\n", encoding="utf-8")
                        if mutate:
                            cfg.write_bytes(mutated)

                    def poll(self):
                        return self.returncode

                    def wait(self, timeout=None):
                        if self.returncode is None:
                            raise subprocess.TimeoutExpired("Bannerlord.exe", timeout)
                        return self.returncode

                    def kill(self):
                        events.append("killed")
                        if mode != "kill_stuck":
                            self.returncode = 1

                real_atomic = trial.write_bytes_atomically

                def spy_atomic(target, data):
                    self.assertIsNotNone(last_proc[-1].poll(), "engine_config.txt must not be written while the game process is still alive")
                    events.append("restored")
                    if write_side_effect is not None:
                        raise write_side_effect
                    return real_atomic(target, data)

                def fake_dialogs(pid, seen, say):
                    if mode == "user_stop":
                        raise KeyboardInterrupt()
                    return None

                patches = dict(
                    preflight=lambda game_folder, idle=0: [],
                    my_documents=lambda: root / "docs",
                    inspect_environment=lambda docs, game_folder, modules, say: (cfg, root / "bin"),
                    list_processes=lambda names: [],
                    handle_dialogs=fake_dialogs,
                    game_dir=lambda r: root / "game",
                    launch_modules=lambda *args: ["Native", "TAOM"],
                    LOGS_DIR=str(root / "logs"),
                )
                out_buf = io.StringIO()
                runs = root / f"runs_{mode}_{'mut' if mutate else 'ok'}_{len(seen_arms)}"
                with restoring_runner(**patches), mock.patch.object(runner.subprocess, "Popen", FakeGame), mock.patch.object(runner.time, "sleep"), \
                        mock.patch.object(trial, "write_bytes_atomically", side_effect=spy_atomic), \
                        mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})), contextlib.redirect_stdout(out_buf):
                    if mode == "user_stop":
                        with self.assertRaises(KeyboardInterrupt):
                            trial.main(["--steps", "far_cost", "--require-idle-minutes", "0", "--runs-root", str(runs), *extra_argv])
                        code = None
                    else:
                        code = trial.main(["--steps", "far_cost", "--require-idle-minutes", "0", "--runs-root", str(runs), *extra_argv])
                return code, out_buf.getvalue(), seen_folder[-1], events

            code_same, text_same, folder_same, events_same = run_case("ok", False)
            self.assertEqual(code_same, 0, text_same)
            self.assertEqual(seen_arms[-1]["live_limit_seconds"], "540")
            self.assertEqual(events_same, [], "identical engine_config.txt must not be rewritten")
            self.assertTrue((folder_same / "engine_config.before.txt").is_file())
            self.assertTrue((folder_same / "engine_config.after.txt").is_file())
            self.assertIn("far_cost summary", text_same)
            self.assertIn("arm=S", text_same)

            code_explicit, text_explicit, _, _ = run_case("ok", False, ("--live-limit", "600"))
            self.assertEqual(code_explicit, 0, text_explicit)
            self.assertEqual(seen_arms[-1]["live_limit_seconds"], "600")

            code_ok, text_ok, folder_ok, events_ok = run_case("ok", True)
            self.assertEqual(code_ok, 0, text_ok)
            self.assertEqual(cfg.read_bytes(), before)
            self.assertEqual(events_ok, ["restored"])
            self.assertTrue((folder_ok / "engine_config.after.txt").is_file())
            self.assertIn("restored engine_config.txt (line 2: before='shadowmap_type = 2', after='shadowmap_type = 1')", text_ok)

            for mode, first_reason in (
                ("step_fail", "FAIL lines: far_cost"),
                ("crash", "the game exited (code -1073741819) before the done file"),
                ("live_limit", "reason=live_limit"),
                ("kill", "the game did not exit by itself after the done file and was killed"),
            ):
                with self.subTest(mode=mode):
                    code, text, folder, events = run_case(mode, True)
                    self.assertEqual(code, 1, text)
                    self.assertEqual(cfg.read_bytes(), before)
                    self.assertIn("restored", events)
                    if mode == "kill":
                        self.assertEqual(events, ["killed", "restored"])
                    self.assertIn("restored engine_config.txt (line 2: before='shadowmap_type = 2', after='shadowmap_type = 1')", text)
                    self.assertIn(f"FAIL: {first_reason}", text)
                    status = (folder / "runner_status.txt").read_text(encoding="utf-8")
                    self.assertIn(f"stop_reason={first_reason}", status)

            _, text_stop, _, events_stop = run_case("user_stop", True)
            self.assertEqual(events_stop, ["killed", "restored"])
            self.assertEqual(cfg.read_bytes(), before)
            self.assertIn("restored engine_config.txt (line 2: before='shadowmap_type = 2', after='shadowmap_type = 1')", text_stop)

            code_stuck, text_stuck, folder_stuck, events_stuck = run_case("kill_stuck", True)
            self.assertEqual(code_stuck, 1, text_stuck)
            self.assertEqual(events_stuck, ["killed"], "must not write while the game process is still alive")
            self.assertEqual(cfg.read_bytes(), mutated)
            self.assertIn(str(folder_stuck / "engine_config.before.txt"), text_stuck)

            code_err, text_err, folder_err, _ = run_case("ok", True, write_side_effect=PermissionError("locked"))
            self.assertEqual(code_err, 1, text_err)
            backup = str(folder_err / "engine_config.before.txt")
            self.assertIn("FAIL: could not restore engine_config.txt", text_err)
            self.assertIn(backup, text_err)
            self.assertIn(backup, (folder_err / "runner_status.txt").read_text(encoding="utf-8"))

    def test_the_docstring_points_at_the_heading_of_the_doc_for_far_cost(self):
        heading = "The far_cost step"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("## " + heading, (REPO / "docs" / "features" / "mission-perf-heartbeat.md").read_text(encoding="utf-8"))


class HelmetsFullStepTests(unittest.TestCase):
    """The helmets_full_off and helmets_full steps (#1728): registration, two battles in one launch, 2,900-soldier floor, [SkeletonBuffer] lines, FPS, and picture paths."""

    ROWS_SOURCE = REPO / "Main" / "Features" / "SkeletonBuffer" / "HelmetsTrialRows.cs"

    def helmets_log(self, lines):
        return "\n".join([CLEAN_STAMP_LINE] + list(lines) + [UNLOAD_LINE])

    def test_the_helmets_tuple_matches_the_row_list_and_handlers(self):
        source = self.ROWS_SOURCE.read_text(encoding="utf-8")
        names = dict(re.findall(r'const string (\w+) = "(\w+)"', source))
        rows = tuple(names[key] for key in re.findall(r"new SeatTrialStep\((\w+),", source))
        self.assertEqual(rows, trial.HELMETS_STEPS)
        self.assertEqual(trial.KNOWN_STEPS[-len(trial.HELMETS_STEPS):], trial.HELMETS_STEPS)
        script = (REPO / "Client" / "Features" / "SkeletonBuffer" / "Trial" / "CommandTrialScript.Helmets.cs").read_text(encoding="utf-8")
        self.assertIn("into[HelmetsTrialRows.FullOff] = s => s.Helmets(off: true);", script)
        self.assertIn("into[HelmetsTrialRows.Full] = s => s.Helmets(off: false);", script)
        self.assertIn("HelmetsSteps(Handlers);", (TRIAL_SOURCE / "CommandTrialScript.cs").read_text(encoding="utf-8"))

    def test_steps_are_known_left_out_of_default_and_run_alone_together_or_with_enter(self):
        for step in trial.HELMETS_STEPS:
            self.assertIn(step, trial.KNOWN_STEPS)
            self.assertNotIn(step, trial.STEPS)
            self.assertNotIn(step, trial.normalised_steps(None))
        self.assertEqual(trial.normalised_steps("helmets_full_off"), ("helmets_full_off",))
        self.assertEqual(trial.normalised_steps("helmets_full"), ("helmets_full",))
        self.assertEqual(trial.normalised_steps(" HELMETS_FULL , helmets_full_off "), ("helmets_full_off", "helmets_full"))
        self.assertEqual(trial.normalised_steps("enter,helmets_full_off,helmets_full"), ("enter", "helmets_full_off", "helmets_full"))
        for bad, pattern in (
            ("enter,fly,helmets_full", "helmets step runs alone, beside the other helmets step, or with enter only.*fly"),
            ("helmets_full_off,roles_full", "roles step runs with enter only.*helmets_full_off"),
            ("far_cost,helmets_full", "far_cost step runs alone or with enter only.*helmets_full"),
        ):
            with self.subTest(bad=bad), self.assertRaisesRegex(ValueError, pattern):
                trial.normalised_steps(bad)

    def test_judge_fails_when_soldiers_start_is_below_2900_or_missing(self):
        low_log = self.helmets_log([
            "[2026-12-03 10:00:00] [INFO] [SeatTrial] step=helmets_full result=PASS helmet_fit=on soldiers_start=2899 fps=25.0",
        ])
        code, why = judge({"reason": "final"}, None, low_log, steps=("helmets_full",))
        self.assertEqual(code, 1)
        self.assertIn("2899", why)
        self.assertIn("2900", why)

        missing_log = self.helmets_log([
            "[2026-12-03 10:00:00] [INFO] [SeatTrial] step=helmets_full result=PASS helmet_fit=on fps=25.0",
        ])
        code_missing, why_missing = judge({"reason": "final"}, None, missing_log, steps=("helmets_full",))
        self.assertEqual(code_missing, 1)
        self.assertIn("soldiers_start", why_missing)

    def test_judge_and_report_show_soldiers_skeleton_buffer_lines_fps_and_pictures_without_judging_pictures(self):
        sb1 = "[2026-12-03 10:01:00] [INFO] [SkeletonBuffer] guard ON pool 1: site=0x6A1B4"
        sb2 = "[2026-12-03 10:04:00] [WARNING] [SkeletonBuffer] mission peak: 65536 of 65536 entries (100.0 %); guard overflows this mission: 42"
        log = self.helmets_log([
            sb1,
            "[2026-12-03 10:03:00] [INFO] [SeatTrial] step=helmets_full_off result=PASS helmet_fit=off soldiers_start=3001 fps=22.4 pictures=4 pause_seconds=0 stall_sampler=on",
            sb2,
            "[2026-12-03 10:04:10] [INFO] [SeatTrial] helmets_pause begin",
            "[2026-12-03 10:05:15] [INFO] [SeatTrial] helmets_pause end seconds=65",
            "[2026-12-03 10:06:00] [INFO] [SeatTrial] step=helmets_full result=PASS helmet_fit=on soldiers_start=3001 fps=27.8 pictures=4 pause_seconds=65 stall_sampler=on",
            "[2026-12-03 10:06:01] [INFO] [Check] id=taom.skeleton-buffer.helmet-budget result=pass fitted=2100 not_fitted=900 guard_refusals=0",
        ])
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            # No pictures on disk yet: judge must still PASS because it never judges pictures.
            code_empty, why_empty = judge({"reason": "final"}, None, log, steps=trial.HELMETS_STEPS, folder=folder)
            self.assertEqual(code_empty, 0, why_empty)
            self.assertIn("soldiers_start=3001", why_empty)
            self.assertIn("fps=22.4", why_empty)
            self.assertIn("fps=27.8", why_empty)
            self.assertIn("pause_seconds=65", why_empty)
            self.assertIn("[MissionStall] lines=0", why_empty)
            self.assertIn("[SkeletonBuffer] lines=2", why_empty)

            pic_a = folder / "hud_helmets_full_off_front.png"
            pic_b = folder / "hud_helmets_full_high.png"
            pic_a.write_bytes(b"")
            pic_b.write_bytes(b"not-even-a-png")
            code, why = judge({"reason": "final"}, None, log, steps=trial.HELMETS_STEPS, folder=folder)
            self.assertEqual(code, 0, why)
            self.assertIn(str(pic_a), why)
            self.assertIn(str(pic_b), why)

            report = trial.format_helmets_report(log, trial.HELMETS_STEPS, folder)
            self.assertIn("step=helmets_full_off soldiers_start=3001 fps=22.4", report)
            self.assertIn("step=helmets_full soldiers_start=3001 fps=27.8 pause_seconds=65", report)
            self.assertIn("[MissionStall] lines: 0", report)
            self.assertIn(sb1, report)
            self.assertIn(sb2, report)
            self.assertIn(str(pic_a), report)
            self.assertIn(str(pic_b), report)

    def test_main_expands_wall_limit_for_two_helmets_battles_prints_report_and_restores_runner_hooks(self):
        seen = {}
        orig_show = runner.show_results

        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp)
            pic = folder / "hud_helmets_full_front.png"
            pic.write_bytes(b"png")
            log_copy = folder / "taom_debug.log"
            log_copy.write_text(
                self.helmets_log([
                    "[2026-12-03 10:01:00] [INFO] [SkeletonBuffer] mission peak: 50000 of 65536 entries",
                    "[2026-12-03 10:02:00] [INFO] [SeatTrial] step=helmets_full_off result=PASS helmet_fit=off soldiers_start=3000 fps=21.0 pictures=4 pause_seconds=0 stall_sampler=on",
                    "[2026-12-03 10:02:30] [INFO] [SeatTrial] helmets_pause begin",
                    "[2026-12-03 10:03:35] [INFO] [SeatTrial] helmets_pause end seconds=65",
                    "[2026-12-03 10:04:00] [INFO] [SeatTrial] step=helmets_full result=PASS helmet_fit=on soldiers_start=3000 fps=26.5 pictures=4 pause_seconds=65 stall_sampler=on",
                    "[2026-12-03 10:04:01] [INFO] [Check] id=taom.skeleton-buffer.helmet-budget result=pass fitted=2100 not_fitted=900 guard_refusals=0",
                ]),
                encoding="utf-8",
            )

            def fake_main(rest):
                arm, wall = runner.arm_text_for(str(folder), SimpleNamespace(wall_limit=None))
                seen["arm"] = arm
                seen["wall"] = wall
                runner.show_results("reason=final\n", log_copy, None, lambda *_: None)
                seen["judged"] = runner.judge({"reason": "final"}, None, log_copy.read_text(encoding="utf-8"))
                return seen["judged"][0]

            out = io.StringIO()
            with restoring_runner(main=fake_main), mock.patch.object(autorun_build, "checkout_state", return_value=(HEAD, {})), \
                    contextlib.redirect_stdout(out):
                code = trial.main(["--steps", "helmets_full_off,helmets_full"])

            self.assertEqual(code, 0)
            self.assertEqual(seen["wall"], trial.wall_limit(2, trial.DEFAULT_LIVE_LIMIT))
            self.assertIn("steps=helmets_full_off,helmets_full\n", seen["arm"])
            self.assertIn("[SkeletonBuffer] mission peak: 50000 of 65536 entries", out.getvalue())
            self.assertIn("pause_seconds=65", out.getvalue())
            self.assertIn("[MissionStall] lines: 0", out.getvalue())
            self.assertIn(str(pic), out.getvalue())
            self.assertIn(str(pic), seen["judged"][1])
            self.assertIs(runner.show_results, orig_show)

    def test_the_docstring_points_at_the_heading_of_the_doc_for_helmets(self):
        heading = "The helmets_full steps"
        self.assertIn('"' + heading + '"', " ".join(trial.__doc__.split()))
        self.assertIn("## " + heading, (REPO / "docs" / "features" / "skeleton-buffer-guard.md").read_text(encoding="utf-8"))

    def test_helmets_full_fails_on_budget_outcome_fail_or_patch_missing_call_and_helmets_full_off_allows_outcome_fail(self):
        check_fail = "[2026-12-03 10:05:00] [INFO] [Check] id=taom.skeleton-buffer.helmet-budget result=fail fitted=2100 not_fitted=900 guard_refusals=12"
        check_pass = "[2026-12-03 10:05:00] [INFO] [Check] id=taom.skeleton-buffer.helmet-budget result=pass fitted=2100 not_fitted=900 guard_refusals=0"
        patch_off = "[2026-12-03 10:00:05] [WARNING] [SkeletonBuffer] expected exactly one MetaMesh.UseHeadBoneFaceGenScaling call in MissionScreen.OnEquipItemsFromSpawnEquipment, found 0; helmet fit budget is off"
        pause_begin = "[2026-12-03 10:02:30] [INFO] [SeatTrial] helmets_pause begin"
        pause_end = "[2026-12-03 10:03:35] [INFO] [SeatTrial] helmets_pause end seconds=65"
        step_on = "[2026-12-03 10:04:00] [INFO] [SeatTrial] step=helmets_full result=PASS helmet_fit=on soldiers_start=3001 fps=27.0 pictures=4 pause_seconds=65 stall_sampler=on"
        step_off = "[2026-12-03 10:02:00] [INFO] [SeatTrial] step=helmets_full_off result=PASS helmet_fit=off soldiers_start=3001 fps=22.0 pictures=4 pause_seconds=0 stall_sampler=on"

        # Source tie: the sample lines match the exact writers in OutcomeLog.cs, SkeletonBufferWatchService.cs and HelmetFitGate.cs.
        outcome_source = (REPO / "Main" / "Core" / "Logging" / "OutcomeLog.cs").read_text(encoding="utf-8")
        watch_source = (REPO / "Main" / "Features" / "SkeletonBuffer" / "SkeletonBufferWatchService.cs").read_text(encoding="utf-8")
        gate_source = (REPO / "Client" / "Features" / "SkeletonBuffer" / "Hooks" / "HelmetFitGate.cs").read_text(encoding="utf-8")
        self.assertIn('"[Check] id=" + id + " result=" + result', outcome_source)
        self.assertIn('HelmetBudgetCheckId = "taom.skeleton-buffer.helmet-budget"', watch_source)
        self.assertIn("expected exactly one MetaMesh.UseHeadBoneFaceGenScaling call in MissionScreen.OnEquipItemsFromSpawnEquipment, found {sites.Count}; helmet fit budget is off", gate_source)

        code_pass, why_pass = judge({"reason": "final"}, None, self.helmets_log([pause_begin, pause_end, step_on, check_pass]), steps=("helmets_full",))
        self.assertEqual(code_pass, 0, why_pass)

        code_fail, why_fail = judge({"reason": "final"}, None, self.helmets_log([pause_begin, pause_end, step_on, check_fail]), steps=("helmets_full",))
        self.assertEqual(code_fail, 1)
        self.assertIn("taom.skeleton-buffer.helmet-budget", why_fail)
        self.assertIn("result=fail", why_fail)

        code_both_fail, why_both_fail = judge({"reason": "final"}, None, self.helmets_log([step_off, pause_begin, pause_end, step_on, check_fail]), steps=trial.HELMETS_STEPS)
        self.assertEqual(code_both_fail, 1)
        self.assertIn("taom.skeleton-buffer.helmet-budget", why_both_fail)

        code_patch_off, why_patch_off = judge({"reason": "final"}, None, self.helmets_log([patch_off, pause_begin, pause_end, step_on]), steps=("helmets_full",))
        self.assertEqual(code_patch_off, 1)
        self.assertIn("helmet fit budget is off", why_patch_off)

        code_off_ok, why_off_ok = judge({"reason": "final"}, None, self.helmets_log([step_off, check_fail]), steps=("helmets_full_off",))
        self.assertEqual(code_off_ok, 0, why_off_ok)

    def test_helmets_full_fails_on_patch191_apply_failure_or_missing_budget_pass_and_helmets_full_off_needs_neither(self):
        patch_failed = "[2026-12-03 10:00:05] [ERROR] [PatchApply] Patch191_SkeletonBuffer FAILED (Harmony stops a category at its first failing class): System.InvalidOperationException: boom"
        patch_skipped = "[2026-12-03 10:00:05] [ERROR] [PatchApply] TAOM.Features.SkeletonBuffer.Hooks.Patch191_HelmetFitBudget SKIPPED (its attributes cannot be read, so its patches are off; every other class still applies): System.IO.FileNotFoundException: missing"
        check_pass = "[2026-12-03 10:05:00] [INFO] [Check] id=taom.skeleton-buffer.helmet-budget result=pass fitted=2100 not_fitted=900 guard_refusals=0"
        check_skip_unknown = "[2026-12-03 10:05:00] [INFO] [Check] id=taom.skeleton-buffer.helmet-budget result=skip reason=guard-refusals-unknown fitted=2100 not_fitted=900 guard_refusals=na"
        check_skip_below = "[2026-12-03 10:05:00] [INFO] [Check] id=taom.skeleton-buffer.helmet-budget result=skip reason=below-budget fitted=1800 not_fitted=0 guard_refusals=0"
        check_skip_off = "[2026-12-03 10:02:01] [INFO] [Check] id=taom.skeleton-buffer.helmet-budget result=skip reason=guard-off"
        pause_begin = "[2026-12-03 10:02:30] [INFO] [SeatTrial] helmets_pause begin"
        pause_end = "[2026-12-03 10:03:35] [INFO] [SeatTrial] helmets_pause end seconds=65"
        step_on = "[2026-12-03 10:04:00] [INFO] [SeatTrial] step=helmets_full result=PASS helmet_fit=on soldiers_start=3001 fps=27.0 pictures=4 pause_seconds=65 stall_sampler=on"
        step_off = "[2026-12-03 10:02:00] [INFO] [SeatTrial] step=helmets_full_off result=PASS helmet_fit=off soldiers_start=3001 fps=22.0 pictures=4 pause_seconds=0 stall_sampler=on"

        applier_source = (REPO / "Main" / "PatchCategoryApplier.cs").read_text(encoding="utf-8")
        self.assertIn("[PatchApply] {category} FAILED (Harmony stops a category at its first failing class):", applier_source)
        self.assertIn("[PatchApply] {name} SKIPPED (its attributes cannot be read, so its patches are off; every other class still applies):", applier_source)

        code_failed, why_failed = judge({"reason": "final"}, None, self.helmets_log([patch_failed, pause_begin, pause_end, step_on, check_pass]), steps=("helmets_full",))
        self.assertEqual(code_failed, 1)
        self.assertIn("Patch191_SkeletonBuffer FAILED", why_failed)

        code_skipped, why_skipped = judge({"reason": "final"}, None, self.helmets_log([patch_skipped, pause_begin, pause_end, step_on, check_pass]), steps=("helmets_full",))
        self.assertEqual(code_skipped, 1)
        self.assertIn("Patch191_HelmetFitBudget SKIPPED", why_skipped)

        code_missing, why_missing = judge({"reason": "final"}, None, self.helmets_log([pause_begin, pause_end, step_on]), steps=("helmets_full",))
        self.assertEqual(code_missing, 1)
        self.assertIn("taom.skeleton-buffer.helmet-budget", why_missing)
        self.assertIn("result=pass", why_missing)

        code_skip_unknown, why_skip_unknown = judge({"reason": "final"}, None, self.helmets_log([pause_begin, pause_end, step_on, check_skip_unknown]), steps=("helmets_full",))
        self.assertEqual(code_skip_unknown, 1)
        self.assertIn("reason=guard-refusals-unknown", why_skip_unknown)

        code_skip_below, why_skip_below = judge({"reason": "final"}, None, self.helmets_log([pause_begin, pause_end, step_on, check_skip_below]), steps=("helmets_full",))
        self.assertEqual(code_skip_below, 1)
        self.assertIn("reason=below-budget", why_skip_below)

        code_two_skip, why_two_skip = judge({"reason": "final"}, None, self.helmets_log([step_off, check_skip_off, pause_begin, pause_end, step_on, check_skip_unknown]), steps=trial.HELMETS_STEPS)
        self.assertEqual(code_two_skip, 1)
        self.assertIn("reason=guard-refusals-unknown", why_two_skip)

        code_two_pass, why_two_pass = judge({"reason": "final"}, None, self.helmets_log([step_off, check_skip_off, pause_begin, pause_end, step_on, check_pass]), steps=trial.HELMETS_STEPS)
        self.assertEqual(code_two_pass, 0, why_two_pass)

        code_off_failed, why_off_failed = judge({"reason": "final"}, None, self.helmets_log([patch_failed, step_off]), steps=("helmets_full_off",))
        self.assertEqual(code_off_failed, 0, why_off_failed)

        code_off_skipped, why_off_skipped = judge({"reason": "final"}, None, self.helmets_log([patch_skipped, step_off, check_skip_off]), steps=("helmets_full_off",))
        self.assertEqual(code_off_skipped, 0, why_off_skipped)

        code_off_none, why_off_none = judge({"reason": "final"}, None, self.helmets_log([step_off]), steps=("helmets_full_off",))
        self.assertEqual(code_off_none, 0, why_off_none)

    def test_helmets_full_pause_judge_requires_begin_end_sampler_on_and_zero_mission_stall_after_begin(self):
        script_source = (REPO / "Client" / "Features" / "SkeletonBuffer" / "Trial" / "CommandTrialScript.Helmets.cs").read_text(encoding="utf-8")
        rules_source = (REPO / "Main" / "Features" / "SkeletonBuffer" / "HelmetsTrialRules.cs").read_text(encoding="utf-8")
        watchdog_source = (REPO / "Main" / "Features" / "BattleLoadDiagnostics" / "MissionTickStallWatchdog.cs").read_text(encoding="utf-8")
        self.assertIn('"[SeatTrial] helmets_pause begin"', script_source)
        self.assertIn('"[SeatTrial] helmets_pause end seconds="', script_source)
        self.assertIn('" pause_seconds="', rules_source)
        self.assertIn('" stall_sampler="', rules_source)
        self.assertIn('Tag = "[MissionStall]"', watchdog_source)

        pause_begin = "[2026-12-03 10:02:30] [INFO] [SeatTrial] helmets_pause begin"
        pause_end = "[2026-12-03 10:03:35] [INFO] [SeatTrial] helmets_pause end seconds=65"
        stall_line = "[2026-12-03 10:02:41] [ERROR] [MissionStall] no mission frame since 10 s; the last one ended normally"
        step_on = "[2026-12-03 10:04:00] [INFO] [SeatTrial] step=helmets_full result=PASS helmet_fit=on soldiers_start=3001 fps=27.0 pictures=4 pause_seconds=65 stall_sampler=on"
        step_sampler_off = step_on.replace("stall_sampler=on", "stall_sampler=off")
        step_off_sampler_off = "[2026-12-03 10:02:00] [INFO] [SeatTrial] step=helmets_full_off result=PASS helmet_fit=off soldiers_start=3001 fps=22.0 pictures=4 pause_seconds=0 stall_sampler=off"
        check_pass = "[2026-12-03 10:05:00] [INFO] [Check] id=taom.skeleton-buffer.helmet-budget result=pass fitted=2100 not_fitted=900 guard_refusals=0"

        code_ok, why_ok = judge({"reason": "final"}, None, self.helmets_log([pause_begin, pause_end, step_on, check_pass]), steps=("helmets_full",))
        self.assertEqual(code_ok, 0, why_ok)
        self.assertIn("pause_seconds=65", why_ok)
        self.assertIn("[MissionStall] lines=0", why_ok)

        code_no_begin, why_no_begin = judge({"reason": "final"}, None, self.helmets_log([pause_end, step_on, check_pass]), steps=("helmets_full",))
        self.assertEqual(code_no_begin, 1)
        self.assertIn("helmets_pause begin", why_no_begin)

        code_no_end, why_no_end = judge({"reason": "final"}, None, self.helmets_log([pause_begin, step_on, check_pass]), steps=("helmets_full",))
        self.assertEqual(code_no_end, 1)
        self.assertIn("helmets_pause end", why_no_end)

        stall_log = self.helmets_log([pause_begin, stall_line, pause_end, step_on, check_pass])
        code_stall, why_stall = judge({"reason": "final"}, None, stall_log, steps=("helmets_full",))
        self.assertEqual(code_stall, 1)
        self.assertIn("[MissionStall]", why_stall)
        report = trial.format_helmets_report(stall_log, ("helmets_full",))
        self.assertIn("pause_seconds=65", report)
        self.assertIn("[MissionStall] lines: 1", report)

        code_sampler_off, why_sampler_off = judge({"reason": "final"}, None, self.helmets_log([pause_begin, pause_end, step_sampler_off, check_pass]), steps=("helmets_full",))
        self.assertEqual(code_sampler_off, 1)
        self.assertIn("stall_sampler=off", why_sampler_off)

        patch91_fail = "[2026-12-03 10:00:05] [ERROR] [PatchApply] Patch91_MissionTickStall FAILED (Harmony stops a category at its first failing class): boom"
        code_p91, why_p91 = judge({"reason": "final"}, None, self.helmets_log([patch91_fail, pause_begin, pause_end, step_on, check_pass]), steps=("helmets_full",))
        self.assertEqual(code_p91, 1)
        self.assertIn("Patch91", why_p91)

        short_end = pause_end.replace("seconds=65", "seconds=0")
        code_short, why_short = judge({"reason": "final"}, None, self.helmets_log([pause_begin, short_end, step_on.replace("pause_seconds=65", "pause_seconds=0"), check_pass]), steps=("helmets_full",))
        self.assertEqual(code_short, 1)
        self.assertIn("seconds=0, under 65", why_short)

        code_differ, why_differ = judge({"reason": "final"}, None, self.helmets_log([pause_begin, pause_end, step_on.replace("pause_seconds=65", "pause_seconds=70"), check_pass]), steps=("helmets_full",))
        self.assertEqual(code_differ, 1)
        self.assertIn("pause_seconds=70", why_differ)

        code_off_only, why_off_only = judge({"reason": "final"}, None, self.helmets_log([step_off_sampler_off]), steps=("helmets_full_off",))
        self.assertEqual(code_off_only, 0, why_off_only)


if __name__ == "__main__":
    unittest.main()
