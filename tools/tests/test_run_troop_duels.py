#!/usr/bin/env python
"""tools/run_troop_duels.py: the pair list, the plan, the result line, the resume, the gate and a whole night with the wrapper faked.

Run:  python -m unittest tools.tests.test_run_troop_duels
"""
import contextlib
import io
import json
import os
import subprocess
import sys
import tempfile
import unittest
from datetime import datetime
from pathlib import Path
from unittest import mock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import run_command_trial as trial  # noqa: E402
import run_fords_autorun as runner  # noqa: E402
import run_troop_duels as duels  # noqa: E402

REPO = Path(__file__).resolve().parents[2]

STAMP = "[2026-12-01 01:00:00] [INFO] [BuildStamp] TAOM=v2.0.43.0 build.20261201-005900Z+a5cde9833 TAOM.Dependencies=v0.1.0.0 build.20261201-005900Z+a5cde9833 (pair OK)"
FACTS = ("a={a} b={b} a_side={side} a_culture=vlandia b_culture=gundabad winner=a ended=wipe real_s=61.3 mission_s=60.0 step_ms={step} drawn={drawn} a_count={ca} a_start={ca} a_left=12 a_hp=800.5 "
         "a_hp_start=3600.0 b_count={cb} b_start={cb} b_left=0 hero_gave=0 hero_took=0 hero_kills=0 hero_moved=80.0 live=true calls=12 seconds=61.5")


# The checkout the STAMP was built from: HEAD a5cde9833 and no uncommitted file, so autorun_build.stale_build passes it.
CHECKOUT = ("a5cde9833" + "0" * 31, {})
# A checkout the STAMP is not: a later HEAD, as after a commit the game has not had deployed.
OTHER_CHECKOUT = ("1234567" + "0" * 33, {})
# A dirty build of the same HEAD, built at 00:59:00 from a tree whose one uncommitted watched file was saved at 00:50:00.
DIRTY_STAMP = STAMP.replace("+a5cde9833 TAOM.Dependencies", "+a5cde9833.dirty TAOM.Dependencies")
DIRTY_CHECKOUT = (CHECKOUT[0], {"Main/Features/TroopRoles/DuelTally.cs": datetime(2026, 12, 1, 0, 50, 0)})
# The same file saved again at 01:30:00 and the build deployed again: the same HEAD, other uncommitted edits.
EDITED_CHECKOUT = (CHECKOUT[0], {"Main/Features/TroopRoles/DuelTally.cs": datetime(2026, 12, 1, 1, 30, 0)})
EDITED_STAMP = DIRTY_STAMP.replace("005900Z", "013100Z")
# What the real judge (run_command_trial.judge) says of a run whose only battle the launcher refused: the launcher ends a refused duel as final, so its FAIL line is the reason.
REFUSED_REASON = "FAIL lines: roles_duel"
CRASH_BLOCK = "[2026-12-01 01:03:00] [ERROR] [CrashReport] System.NullReferenceException"
UNLOAD = "[2026-12-01 01:09:00] [INFO] " + trial.UNLOAD_LINE


def duel_line(result="PASS", facts=None, step="0.0", drawn="true", **values):
    text = facts if facts is not None else FACTS.format(step=step, drawn=drawn, **values)
    return f"[2026-12-01 01:02:00] [INFO] [SeatTrial] step=roles_duel result={result} {text}"


def refused_line(a, b):
    return duel_line("FAIL", f"why=refused a={a} b={b} bad_key=none missing=character:{b}")


def wrapper_reason(log, battles, checkout=CHECKOUT):
    """What the wrapper's judge says of a run that ended with reason=final: the first fault of the whole log, from the judge's own function."""
    return trial.log_problem(log, (duels.STEP,), checkout, battles)


def batch_log(battles, build=STAMP, unload=True, of=None):
    """The TAOM log of a run: the stamp, each battle's marker with the battle's own lines, and the clean unload."""
    lines = [build] if build else []
    for n, own in enumerate(battles, start=1):
        lines += [f"[2026-12-01 01:0{n % 10}:00] [INFO] [SeatTrial] battle {n} of {of or len(battles)}", *own]
    return "\n".join(lines + ([UNLOAD] if unload else []))


def run_log(*lines, **kwargs):
    """The log of a run of one battle."""
    return batch_log([lines], **kwargs)


def asked(command):
    """(the battles a wrapper command asks for as (a, count_a, b, count_b, side), its other flags as the wrapper's own parsers read them)."""
    known, rest = trial.build_parser().parse_known_args(command[2:])
    rows = [row.split(",") for row in known.duel]
    return [(a, int(ca), b, int(cb), side) for a, ca, b, cb, side in rows], known, runner.build_parser().parse_args(rest)


class FakeWrapper:
    """Stands in for one wrapper process: it writes the run folder the real runner writes (runner_status.txt and the copied TAOM log) and returns an exit code.
    script maps the launch number (1-based) to (exit code, stop reason, log text or None, and True when the wrapper killed the game); a launch with no entry passes with a good line for each battle."""

    def __init__(self, script=None, build=STAMP):
        self.script = script or {}
        self.build = build
        self.commands = []

    def keys(self, launch):
        """(a, b) of each battle the launch asked for."""
        return [(a, b) for a, _, b, _, _ in asked(self.commands[launch - 1])[0]]

    def lines(self, command):
        rows, known, _ = asked(command)
        step = f"{known.fixed_step_ms or 0:.1f}"
        return [[duel_line(a=a, b=b, side=side, ca=ca, cb=cb, step=step, drawn="false" if known.no_draw else "true")] for a, ca, b, cb, side in rows]

    def __call__(self, command, **kwargs):
        self.commands.append(command)
        n = len(self.commands)
        root = Path(asked(command)[2].runs_root)
        folder = root / f"20261201-0100{n:02d}"
        while folder.exists():
            folder = folder.with_name(folder.name + "b")
        folder.mkdir(parents=True)
        code, reason, log, *killed = self.script.get(n, (0, "reason=final, 1 steps with a PASS line", batch_log(self.lines(command), build=self.build)))
        (folder / "runner_status.txt").write_text(f"stop_reason={reason}\nrunner_killed={bool(killed and killed[0])}\nexit_code={code}\n", encoding="utf-8")
        if log is not None:
            (folder / "taom_debug_2026-12-01_01-00-00.log").write_text(log, encoding="utf-8")
        return subprocess.CompletedProcess(command, code)


class PairsTests(unittest.TestCase):

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.dir = Path(self.tmp.name)

    def write(self, name, text):
        path = self.dir / name
        path.write_text(text, encoding="utf-8")
        return path

    def test_a_json_list_with_defaults_from_the_flags(self):
        path = self.write("p.json", json.dumps([{"a": "x", "b": "y"}, {"a": "x", "b": "z", "count_a": 10, "count_b": 12, "repeats": 5}]))
        pairs = duels.read_pairs(path, count=30, repeats=3)
        self.assertEqual(pairs, [dict(a="x", b="y", count_a=30, count_b=30, repeats=3), dict(a="x", b="z", count_a=10, count_b=12, repeats=5)])

    def test_a_json_object_carries_its_own_defaults(self):
        path = self.write("p.json", json.dumps({"count": 20, "repeats": 2, "pairs": [{"a": "x", "b": "y"}]}))
        self.assertEqual(duels.read_pairs(path, count=30, repeats=3), [dict(a="x", b="y", count_a=20, count_b=20, repeats=2)])

    def test_a_csv_with_a_header_and_comment_lines(self):
        path = self.write("p.csv", "a,b,count_a,count_b,repeats\n# a comment\nx,y,,,\nx,z,10,12,4\n")
        pairs = duels.read_pairs(path, count=30, repeats=3)
        self.assertEqual(pairs, [dict(a="x", b="y", count_a=30, count_b=30, repeats=3), dict(a="x", b="z", count_a=10, count_b=12, repeats=4)])

    def test_a_bad_row_is_refused_naming_the_row(self):
        for text, part in (("a,b\nx,\n", "row 2"), ("a,b,count_a\nx,y,0\n", "count_a"), ("a,b,count_b\nx,y,100\n", "count_b"), ("a,b\nx y,z\n", "x y"),
                           ("a,b,repeats\nx,y,0\n", "repeats"), ("b\ny\n", "a"), ("a,b\nx,y\nx,y\n", "twice")):
            with self.subTest(text=text):
                with self.assertRaisesRegex(ValueError, part):
                    duels.read_pairs(self.write("p.csv", text), count=30, repeats=3)

    def test_an_empty_list_is_refused(self):
        with self.assertRaisesRegex(ValueError, "no pair"):
            duels.read_pairs(self.write("p.json", "[]"), count=30, repeats=3)

    def test_the_count_cap_is_the_wrappers(self):
        self.assertEqual(duels.MAX_COUNT, trial.MAX_DUEL_COUNT)
        self.assertIs(duels.TROOP_ID, trial.DUEL_ID)


class PlanTests(unittest.TestCase):

    PAIRS = [dict(a="x", b="y", count_a=30, count_b=30, repeats=3), dict(a="x", b="z", count_a=10, count_b=12, repeats=1)]

    def test_each_pair_gets_its_repeats_and_a_stands_with_the_enemy_on_the_even_ones(self):
        plan = duels.plan(self.PAIRS)
        rows = [(b.a, b.b, b.repeat, b.a_side) for b in plan]
        self.assertEqual(rows, [("x", "y", 1, "player"), ("x", "z", 1, "player"), ("x", "y", 2, "enemy"), ("x", "y", 3, "player")],
                         "the first repeat of every pair comes first, so a run that stops early still has each pair once")

    def test_every_battle_has_its_own_key(self):
        plan = duels.plan(self.PAIRS)
        self.assertEqual(len({b.key for b in plan}), len(plan))
        self.assertEqual(plan[0].key, "x|30|y|30|r1")

    def command(self, battles, *flags):
        args = duels.build_parser().parse_args(["--pairs", "p.json", "--runs-root", "E:/runs", *flags])
        return duels.wrapper_command(battles, args)

    def test_the_wrapper_command_names_each_battle_in_order_and_the_runs_root(self):
        command = self.command(duels.plan(self.PAIRS)[1:3], "--live-limit", "77", "--scene", "other_scene")
        self.assertEqual(command[:2], [sys.executable, str(REPO / "tools" / "run_command_trial.py")])
        rows, known, rest = asked(command)
        self.assertEqual(rows, [("x", 10, "z", 12, "player"), ("x", 30, "y", 30, "enemy")])
        self.assertEqual((known.steps, known.scene, known.live_limit), ("roles_duel", "other_scene", 77.0))
        self.assertIsNone(trial.duel_problem(known, trial.normalised_steps(known.steps)))
        self.assertEqual(rest.require_idle_minutes, 10.0)
        self.assertEqual(Path(rest.runs_root), Path("E:/runs") / "x_10_z_12_r1_and_1_more")

    def test_a_single_battle_has_a_folder_of_its_own_name(self):
        rest = asked(self.command(duels.plan(self.PAIRS)[:1]))[2]
        self.assertEqual(Path(rest.runs_root), Path("E:/runs") / "x_30_y_30_r1")

    def test_the_pace_flags_reach_the_wrapper(self):
        battles = duels.plan(self.PAIRS)[:1]
        known = asked(self.command(battles, "--fixed-step-ms", "16.7", "--no-draw"))[1]
        self.assertEqual((known.fixed_step_ms, known.no_draw), (16.7, True))
        known = asked(self.command(battles, "--fixed-step-ms", "0", "--draw"))[1]
        self.assertEqual((known.fixed_step_ms, known.no_draw), (None, False), "0 is the frame's own real time, which the wrapper has no flag for")
        known = asked(self.command(battles))[1]
        self.assertEqual((known.fixed_step_ms, known.no_draw), (16.7, True), "a fast battle unless the night asks for real time")

    def test_the_wrappers_timeout_outlasts_its_own_deadline_at_every_batch_size(self):
        for battles in (1, 2, 20, duels.MAX_BATCH):
            for live_limit in (60.0, 420.0):
                with self.subTest(battles=battles, live_limit=live_limit):
                    deadline = trial.wall_limit(battles, live_limit) + runner.OVERTIME_SECONDS
                    self.assertEqual(duels.wrapper_timeout(battles, live_limit), deadline + duels.WRAPPER_MARGIN_SECONDS)

    def test_the_longest_command_fits_a_windows_command_line(self):
        long = duels.Battle("a" * 64, 99, "b" * 64, 99, 2)
        self.assertLess(len(subprocess.list2cmdline(self.command([long] * duels.MAX_BATCH))), 32767)

    def test_real_time_is_written_as_any_zero_number(self):
        one = duels.plan(self.PAIRS)[:1]
        for text in ("0", "0.0", "00", " 0.00 "):
            with self.subTest(text=text):
                self.assertEqual(duels.step_or_real_time(text), 0.0)
                self.assertEqual(self.command(one, "--fixed-step-ms", text.strip()), self.command(one, "--fixed-step-ms", "0"))

    def test_a_batch_out_of_range_and_a_bad_step_are_refused(self):
        for flags in (["--batch", "0"], ["--batch", str(duels.MAX_BATCH + 1)], ["--batch", "x"], ["--fixed-step-ms", "0.5"], ["--fixed-step-ms", "51"], ["--fixed-step-ms", "x"]):
            with self.subTest(flags=flags), contextlib.redirect_stderr(io.StringIO()) as err:
                with self.assertRaises(SystemExit):
                    self.command([], *flags)
                self.assertIn(flags[0], err.getvalue())


class ResultLineTests(unittest.TestCase):

    def test_the_line_is_read_into_numbers_and_words(self):
        log = "\n".join([STAMP, duel_line(a="x", b="y", side="player", ca=30, cb=25)])
        result, facts = duels.parse_result(log)
        self.assertEqual(result, "PASS")
        self.assertEqual(facts["a"], "x")
        self.assertEqual(facts["a_start"], 30)
        self.assertEqual(facts["a_hp"], 800.5)
        self.assertEqual(facts["live"], "true")
        self.assertEqual(facts["winner"], "a")

    def test_a_nan_stays_a_word(self):
        _, facts = duels.parse_result(duel_line(facts="a=x b=y hero_moved=nan"))
        self.assertEqual(facts["hero_moved"], "nan")

    def test_no_line_is_none(self):
        self.assertIsNone(duels.parse_result(STAMP))

    def test_the_last_line_wins(self):
        log = "\n".join([duel_line("FAIL", "why=live a=x b=y"), duel_line(facts="a=x b=y winner=b")])
        self.assertEqual(duels.parse_result(log)[1]["winner"], "b")

    def test_a_log_is_cut_at_the_battle_lines(self):
        boot, parts = duels.battle_parts(batch_log([["one", "end of one"], ["two"]]))
        self.assertEqual(boot, STAMP)
        self.assertEqual([[line.rpartition("] ")[2] for line in part.splitlines()] for part in parts],
                         [["battle 1 of 2", "one", "end of one"], ["battle 2 of 2", "two", trial.UNLOAD_LINE.rpartition("] ")[2]]])

    def test_a_log_with_no_battle_line_is_all_boot(self):
        self.assertEqual(duels.battle_parts(STAMP), (STAMP, []))
        self.assertEqual(duels.battle_parts(""), ("", []))

    def test_battle_lines_out_of_order_are_an_error_and_not_a_wrong_result(self):
        log = batch_log([["one"], ["two"]]).replace("battle 2 of 2", "battle 3 of 3")
        with self.assertRaisesRegex(ValueError, "battle 3"):
            duels.battle_parts(log)

    def test_the_battle_line_is_the_one_the_launcher_writes(self):
        launcher = (REPO / "Client" / "Features" / "SeatOfSeeing" / "Trial" / "CommandTrialLauncher.cs").read_text(encoding="utf-8")
        self.assertIn('$"[SeatTrial] battle {CommandTrialRun.Battle + 1} of {CommandTrialRun.Battles}"', launcher)

    def test_the_build_label_is_the_stamps(self):
        self.assertEqual(duels.build_label(STAMP), "20261201-005900Z+a5cde9833")
        self.assertIsNone(duels.build_label("no stamp"))

    def test_the_line_shape_is_the_one_the_game_writes(self):
        rules = (REPO / "Main" / "Features" / "SeatOfSeeing" / "Domain" / "SeatTrialRules.cs").read_text(encoding="utf-8")
        self.assertIn('"[SeatTrial] step=" + step + " result="', rules)
        duel = (REPO / "Main" / "Features" / "TroopRoles" / "DuelTrialRules.cs").read_text(encoding="utf-8")
        for key in ('"a="', '" winner="', '" gap="', '" step_ms="', '" drawn="', '"_moved="', '"_left="', '"_hp_start="', '" hero_gave="', '" hero_took="', '" hero_kills="'):
            self.assertIn(key, duel)


class MetaTests(unittest.TestCase):
    """Each record carries what the roles data says of both troops, through the calculator's port of the game's merge (troop_duel_roles), so the numbers can be read by role and tier later."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.moduledata = Path(self.tmp.name)
        (self.moduledata / "troop_roles").mkdir()

    def write(self, hand, troops):
        folder = self.moduledata / "troop_roles"
        (folder / "troop_roles.json").write_text(json.dumps(hand), encoding="utf-8")
        (folder / "troop_roles_generated.json").write_text(json.dumps({"troops": troops}), encoding="utf-8")
        return duels.load_roles_data(self.moduledata)

    def test_the_troops_weight_function_and_traits(self):
        roles = self.write({"functions": {"line": {"might": {"meleePercent": 5}}}}, {"x": {"weight": "heavy", "function": "line"}})
        meta = duels.troop_meta(roles, "x", "erebor")
        self.assertEqual((meta["known"], meta["weight"], meta["function"], meta["culture"]), (True, "heavy", "line", "erebor"))
        self.assertEqual(meta["traits"], ["might"])

    def test_with_no_specialty_data_the_troop_has_no_tier_and_no_mark(self):
        roles = self.write({}, {"x": {"weight": "heavy", "function": "line"}})
        meta = duels.troop_meta(roles, "x", "erebor")
        self.assertEqual((meta["tier"], meta["function_tier"], meta["weight_tier"], meta["assassin"]), ("", "", "", False))

    def test_the_specialty_of_the_culture_gives_the_higher_tier(self):
        roles = self.write({"specialtyTiers": {"rare": 1.3, "legendary": 1.5},
                            "cultures": {"erebor": {"specialties": {"line": "rare", "heavy": "legendary"}}}},
                           {"x": {"weight": "heavy", "function": "line"}})
        meta = duels.troop_meta(roles, "x", "erebor")
        self.assertEqual((meta["function_tier"], meta["weight_tier"], meta["tier"]), ("rare", "legendary", "legendary"))

    def test_the_assassin_mark_and_the_machinery_traits_are_read(self):
        roles = self.write({"assassins": {"troops": ["c"], "traits": {"armorPiercing": {"share": 0.2}}},
                            "functions": {"machinery": {"ramCharge": {"damagePercent": 30}, "mountWeakness": {"missilePercent": 20}}}},
                           {"c": {"weight": "medium", "function": "machinery"}})
        meta = duels.troop_meta(roles, "c", "khuzait")
        self.assertTrue(meta["assassin"])
        self.assertEqual(meta["traits"], ["armorPiercing", "mountWeakness", "ramCharge"])

    def test_a_troop_the_data_does_not_know_is_no_failure(self):
        roles = self.write({}, {})
        self.assertEqual(duels.troop_meta(roles, "nobody", None), {"culture": None, "known": False})

    def test_missing_or_broken_files_read_as_no_data_and_no_failure(self):
        self.assertIsNone(duels.load_roles_data(self.moduledata))
        (self.moduledata / "troop_roles" / "troop_roles.json").write_text("{not json", encoding="utf-8")
        (self.moduledata / "troop_roles" / "troop_roles_generated.json").write_text("{}", encoding="utf-8")
        self.assertIsNone(duels.load_roles_data(self.moduledata))
        self.assertEqual(duels.troop_meta(None, "x", "erebor"), {"culture": "erebor", "known": False})

    def test_the_shipped_files_load(self):
        roles = duels.load_roles_data(duels.MODULEDATA)
        self.assertIsNotNone(roles)
        self.assertGreater(len(roles.troops), 100)


class RunnerCase(unittest.TestCase):
    """The whole runner with the wrapper and the gate faked: nothing starts a game."""

    BATCH = 1

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.dir = Path(self.tmp.name)
        self.pairs = self.dir / "pairs.json"
        self.pairs.write_text(json.dumps([{"a": "x", "b": "y"}, {"a": "x", "b": "z"}]), encoding="utf-8")
        self.out = self.dir / "results.jsonl"
        self.gate_calls = 0

    def run_main(self, wrapper, gate_problems=(), extra=(), checkout=CHECKOUT):
        def gate(minutes):
            self.gate_calls += 1
            return list(gate_problems)

        answer = {"side_effect": checkout} if isinstance(checkout, Exception) else {"return_value": checkout}
        state = mock.patch.object(duels.autorun_build, "checkout_state", **answer)
        argv = ["--pairs", str(self.pairs), "--out", str(self.out), "--runs-root", str(self.dir / "runs"), "--repeats", "2", "--batch", str(self.BATCH),
                "--fixed-step-ms", "0", "--draw", *extra]
        with mock.patch.object(duels, "launch_wrapper", wrapper), mock.patch.object(duels, "gate", gate), state, \
                contextlib.redirect_stdout(io.StringIO()) as out:
            code = duels.main(argv)
        return code, out.getvalue()

    def records(self):
        return [json.loads(line) for line in self.out.read_text(encoding="utf-8").splitlines() if line.strip()] if self.out.exists() else []


class NightTests(RunnerCase):
    """One battle for each game start."""

    def test_every_battle_runs_once_and_is_appended_with_its_numbers(self):
        wrapper = FakeWrapper()
        code, _ = self.run_main(wrapper)
        self.assertEqual(code, 0)
        records = self.records()
        self.assertEqual([r["key"] for r in records], ["x|30|y|30|r1", "x|30|z|30|r1", "x|30|y|30|r2", "x|30|z|30|r2"])
        self.assertEqual([r["a_side"] for r in records], ["player", "player", "enemy", "enemy"])
        first = records[0]
        self.assertEqual((first["status"], first["exit_code"], first["result"]), ("ok", 0, "PASS"))
        self.assertEqual(first["facts"]["a_start"], 30)
        self.assertEqual(first["build"], "20261201-005900Z+a5cde9833")
        self.assertEqual(first["meta"]["a"]["culture"], "vlandia")
        self.assertEqual((first["head"], first["tree"], first["scene"], first["live_limit"], first["step_ms"], first["drawn"]),
                         (CHECKOUT[0], "", trial.DEFAULT_SCENE, float(trial.DEFAULT_LIVE_LIMIT), 0.0, True))
        self.assertEqual(self.gate_calls, 4, "the gate runs before every launch")

    def test_each_result_is_on_disk_before_the_next_launch(self):
        seen = []

        def wrapper(command, **kwargs):
            seen.append(len(self.records()))
            return inner(command, **kwargs)

        inner = FakeWrapper()
        self.run_main(wrapper)
        self.assertEqual(seen, [0, 1, 2, 3])

    def test_a_second_run_resumes_and_runs_only_what_is_not_done(self):
        self.run_main(FakeWrapper(), extra=["--max-battles", "1"])
        self.assertEqual(len(self.records()), 1)
        wrapper = FakeWrapper()
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 0)
        self.assertEqual(len(wrapper.commands), 3)
        self.assertEqual([r["key"] for r in self.records()].count("x|30|y|30|r1"), 1)
        self.assertIn("1 of 4 already done", out)

    def test_a_failed_battle_is_run_again_on_resume_and_a_refused_one_is_not(self):
        refused = run_log(refused_line("x", "y"))
        self.run_main(FakeWrapper({1: (1, REFUSED_REASON, refused), 2: (1, "no done file", None)}), extra=["--max-battles", "2"])
        self.assertEqual([r["status"] for r in self.records()], ["refused", "failed"])
        wrapper = FakeWrapper()
        self.run_main(wrapper)
        self.assertEqual([wrapper.keys(n) for n in (1, 2, 3)], [[("x", "z")], [("x", "y")], [("x", "z")]], "the failed x-z battle runs again, the refused x-y one does not")

    def test_a_partial_last_line_is_skipped_on_resume_and_every_later_record_parses(self):
        done = {"key": "x|30|y|30|r1", "status": "ok", "head": CHECKOUT[0], "tree": "", "scene": trial.DEFAULT_SCENE,
                "live_limit": trial.DEFAULT_LIVE_LIMIT, "step_ms": 0, "drawn": True}
        self.out.write_text(json.dumps(done) + "\n{\"key\": \"x|30|z", encoding="utf-8")
        wrapper = FakeWrapper()
        self.run_main(wrapper)
        self.assertEqual(len(wrapper.commands), 3)
        lines = self.out.read_text(encoding="utf-8").splitlines()
        self.assertEqual(lines[1], "{\"key\": \"x|30|z", "the partial line stays on a line of its own")
        self.assertEqual([json.loads(line)["key"] for line in lines[2:]], ["x|30|z|30|r1", "x|30|y|30|r2", "x|30|z|30|r2"])

    def test_a_resume_after_a_new_head_is_refused_before_it_skips_anything(self):
        self.run_main(FakeWrapper(), extra=["--max-battles", "1"])
        wrapper = FakeWrapper()
        code, out = self.run_main(wrapper, checkout=OTHER_CHECKOUT)
        self.assertEqual(code, 1)
        self.assertEqual(wrapper.commands, [])
        self.assertEqual(len(self.records()), 1)
        for text in (CHECKOUT[0][:9], OTHER_CHECKOUT[0][:9], "another --out"):
            self.assertIn(text, out)

    def test_a_resume_with_another_scene_live_limit_or_pace_is_refused(self):
        self.run_main(FakeWrapper(), extra=["--max-battles", "1"])
        for extra, named in ((["--scene", "other_scene"], ("other_scene", trial.DEFAULT_SCENE)), (["--live-limit", "77"], ("77", "420")),
                             (["--fixed-step-ms", "16.7"], ("has step_ms=0,", "has step_ms=16.7;")), (["--no-draw"], ("has drawn=True,", "has drawn=False;"))):
            with self.subTest(extra=extra):
                wrapper = FakeWrapper()
                code, out = self.run_main(wrapper, extra=extra)
                self.assertEqual(code, 1)
                self.assertEqual(wrapper.commands, [])
                for text in named:
                    self.assertIn(text, out)

    def test_a_resume_after_other_uncommitted_edits_of_the_same_head_is_refused_before_it_skips_anything(self):
        self.run_main(FakeWrapper(build=DIRTY_STAMP), extra=["--max-battles", "1"], checkout=DIRTY_CHECKOUT)
        self.assertEqual(self.records()[0]["status"], "ok")
        wrapper = FakeWrapper(build=EDITED_STAMP)
        code, out = self.run_main(wrapper, checkout=EDITED_CHECKOUT)
        self.assertEqual(code, 1)
        self.assertEqual(wrapper.commands, [])
        self.assertEqual(len(self.records()), 1)
        self.assertIn("tree=", out)
        self.assertIn("another --out", out)

    def test_a_resume_of_the_same_dirty_tree_is_not_refused(self):
        self.run_main(FakeWrapper(build=DIRTY_STAMP), extra=["--max-battles", "1"], checkout=DIRTY_CHECKOUT)
        wrapper = FakeWrapper(build=DIRTY_STAMP)
        code, _ = self.run_main(wrapper, checkout=DIRTY_CHECKOUT)
        self.assertEqual(code, 0)
        self.assertEqual(len(wrapper.commands), 3)

    def test_the_tree_value_is_empty_for_a_clean_tree_and_follows_each_path_and_time(self):
        self.assertEqual(duels.tree_value({}), "")
        dirty = duels.tree_value(DIRTY_CHECKOUT[1])
        self.assertRegex(dirty, r"^[0-9a-f]{12}$")
        self.assertNotEqual(dirty, duels.tree_value(EDITED_CHECKOUT[1]))
        self.assertNotEqual(dirty, duels.tree_value({"Main/Other.cs": datetime(2026, 12, 1, 0, 50, 0)}))
        both = {**DIRTY_CHECKOUT[1], "Main/Gone.cs": datetime.min}
        self.assertEqual(duels.tree_value(both), duels.tree_value(dict(reversed(list(both.items())))), "the order git lists the files in does not count")

    def test_a_done_record_with_no_run_values_is_not_resumed(self):
        self.out.write_text(json.dumps({"key": "x|30|y|30|r1", "status": "ok"}) + "\n", encoding="utf-8")
        wrapper = FakeWrapper()
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertEqual(wrapper.commands, [])
        self.assertIn("another --out", out)

    def test_a_resume_takes_the_build_from_the_file_so_a_rebuild_of_the_same_head_stops_the_night(self):
        self.run_main(FakeWrapper(), extra=["--max-battles", "1"])
        wrapper = FakeWrapper(build=STAMP.replace("005900Z", "020000Z"))
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 1)
        self.assertIn("build changed", out)

    def test_a_refusal_with_a_crash_report_is_not_done(self):
        self.run_main(FakeWrapper({1: (1, REFUSED_REASON, run_log(refused_line("x", "y"), CRASH_BLOCK))}), extra=["--max-battles", "1"])
        self.assertEqual(self.records()[0]["status"], "judged")
        self.assertIn("CrashReport block", self.records()[0]["stop_reason"])

    def test_a_refusal_from_a_stale_build_stops_the_night_at_once(self):
        wrapper = FakeWrapper({1: (1, REFUSED_REASON, run_log(refused_line("x", "y")))})
        code, out = self.run_main(wrapper, checkout=OTHER_CHECKOUT)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 1)
        self.assertIn("is not this checkout", self.records()[0]["stop_reason"])

    def test_a_crash_report_block_behind_a_fail_line_stops_the_night_at_once(self):
        wrapper = FakeWrapper({1: (1, "FAIL lines: roles_duel", run_log(duel_line("FAIL", "why=live a=x b=y"), CRASH_BLOCK))})
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 1)
        self.assertIn("CrashReport block: " + CRASH_BLOCK, self.records()[0]["stop_reason"])

    def test_a_run_folder_with_no_status_file_gives_the_wrappers_last_log_line(self):
        def wrapper(command, **kwargs):
            folder = Path(asked(command)[2].runs_root) / "20261201-010001"
            folder.mkdir(parents=True)
            if log is not None:
                (folder / "runner_log.txt").write_text(log, encoding="utf-8")
            return subprocess.CompletedProcess(command, 1)

        for log, expected in (("01:00:01 run folder F\n01:00:02 preflight refused: idle 2 min\n", "01:00:02 preflight refused: idle 2 min"),
                              (None, "the wrapper wrote no runner_status.txt and no runner_log.txt")):
            with self.subTest(log=log):
                if self.out.exists():
                    self.out.unlink()
                self.run_main(wrapper, extra=["--max-battles", "1", "--runs-root", str(self.dir / f"runs{log is None}")])
                record = self.records()[0]
                self.assertEqual(record["status"], "failed")
                self.assertIn(expected, record["stop_reason"])

    def test_an_error_after_the_wrapper_still_appends_the_battle(self):
        with mock.patch.object(duels, "parse_result", side_effect=RuntimeError("boom")):
            code, out = self.run_main(FakeWrapper(), extra=["--max-battles", "1"])
        record = self.records()[0]
        self.assertEqual((record["key"], record["status"]), ("x|30|y|30|r1", "failed"))
        self.assertIn("RuntimeError: boom", record["stop_reason"])
        self.assertIsNotNone(record["folder"])

    def test_a_wrapper_timeout_stops_the_night_and_says_the_game_may_still_run(self):
        def wrapper(command, **kwargs):
            raise subprocess.TimeoutExpired(command, kwargs["timeout"])

        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertIn("the game may still run", self.records()[0]["stop_reason"])

    def test_a_wrapper_timeout_stops_the_night_after_its_first_launch(self):
        calls = []

        def wrapper(command, **kwargs):
            calls.append(command)
            raise subprocess.TimeoutExpired(command, kwargs["timeout"])

        code, out = self.run_main(wrapper)
        self.assertEqual((code, len(calls)), (1, 1), "a failed battle alone does not stop a night: the timeout does")
        self.assertIn("the night stops: timeout", out)

    def test_a_wrapper_timeout_stays_the_reason_when_the_run_cannot_be_read(self):
        calls = []

        def wrapper(command, **kwargs):
            calls.append(command)
            raise subprocess.TimeoutExpired(command, kwargs["timeout"])

        with mock.patch.object(duels, "_read_run", side_effect=PermissionError("locked")):
            code, out = self.run_main(wrapper)
        self.assertEqual((code, len(calls)), (1, 1), "the game may still run: no second launch")
        reason = self.records()[0]["stop_reason"]
        self.assertTrue(reason.startswith("timeout"), reason)
        self.assertIn("PermissionError: locked", reason)

    def test_a_pass_line_without_the_step_or_the_drawing_is_not_a_result(self):
        whole = FACTS.format(a="x", b="y", side="player", ca=30, cb=30, step="0.0", drawn="true")
        for missing in ("step_ms", "drawn"):
            with self.subTest(missing=missing):
                if self.out.exists():
                    self.out.unlink()
                facts = " ".join(part for part in whole.split() if not part.startswith(missing + "="))
                self.run_main(FakeWrapper({1: (0, "reason=final", run_log(duel_line(facts=facts)))}), extra=["--max-battles", "1"])
                record = self.records()[0]
                self.assertEqual(record["status"], "judged")
                self.assertIn(f"the line is for another battle: {missing}=None", record["stop_reason"])

    def test_the_gate_refusal_starts_nothing_and_stops(self):
        wrapper = FakeWrapper()
        code, out = self.run_main(wrapper, gate_problems=["Bannerlord.exe pid 12 is already running"])
        self.assertEqual(code, 1)
        self.assertEqual(wrapper.commands, [])
        self.assertIn("Bannerlord.exe pid 12 is already running", out)
        self.assertEqual(self.records(), [])

    def test_a_gate_refusal_mid_run_stops_before_the_next_launch(self):
        wrapper = FakeWrapper()
        answers = iter([[], ["the Modding Kit is open (its Watchdog.exe pid 9)"]])
        with mock.patch.object(duels, "launch_wrapper", wrapper), mock.patch.object(duels, "gate", lambda minutes: next(answers)), \
                mock.patch.object(duels.autorun_build, "checkout_state", return_value=CHECKOUT), contextlib.redirect_stdout(io.StringIO()):
            code = duels.main(["--pairs", str(self.pairs), "--out", str(self.out), "--runs-root", str(self.dir / "runs"), "--batch", "1"])
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 1)

    def test_a_crash_stops_the_night(self):
        wrapper = FakeWrapper({1: (1, "crash: Watchdog.exe reports a crash", None)})
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 1)
        self.assertEqual(self.records()[0]["status"], "failed")
        self.assertIn("crash", out)

    def test_two_failures_in_a_row_stop_the_night_and_one_does_not(self):
        code, _ = self.run_main(FakeWrapper({1: (1, "no done file", None)}))
        self.assertEqual(code, 0)
        self.out.unlink()
        wrapper = FakeWrapper({1: (1, "no done file", None), 2: (1, "stall", None)})
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 2)
        self.assertIn("two failures in a row", out)

    def test_a_new_build_stamp_stops_the_night(self):
        other = STAMP.replace("005900Z", "020000Z")

        class Changing(FakeWrapper):
            def __call__(inner, command, **kwargs):
                inner.build = STAMP if not inner.commands else other
                return FakeWrapper.__call__(inner, command, **kwargs)

        wrapper = Changing()
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 2)
        self.assertIn("build changed", out)

    def test_a_pass_line_with_a_failed_judge_keeps_its_facts_but_is_not_ok(self):
        good = run_log(duel_line(a="x", b="y", side="player", ca=30, cb=30))
        code, _ = self.run_main(FakeWrapper({1: (1, "a troop roles check line failed: taom.troop-roles.damage", good)}), extra=["--max-battles", "1"])
        self.assertEqual(code, 0, "one judged battle does not stop the night")
        record = self.records()[0]
        self.assertEqual((record["status"], record["exit_code"], record["result"]), ("judged", 1, "PASS"))
        self.assertEqual(record["facts"]["winner"], "a")
        self.assertIn("taom.troop-roles.damage", record["stop_reason"])

    def test_a_judged_battle_is_run_again_on_resume(self):
        good = run_log(duel_line(a="x", b="y", side="player", ca=30, cb=30))
        self.run_main(FakeWrapper({1: (1, "the game did not exit by itself after the done file and was killed", good)}), extra=["--max-battles", "1"])
        wrapper = FakeWrapper()
        self.run_main(wrapper)
        self.assertEqual(len(wrapper.commands), 4, "the judged x-y r1 battle runs again")

    def test_two_judged_battles_in_a_row_stop_the_night(self):
        logs = [run_log(duel_line(a="x", b=b, side="player", ca=30, cb=30)) for b in ("y", "z")]
        wrapper = FakeWrapper({n: (1, "a troop roles check line failed: taom.troop-roles.damage", log) for n, log in enumerate(logs, start=1)})
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 2)
        self.assertIn("two failures in a row", out)

    def test_a_judge_reason_that_says_the_data_is_not_this_builds_stops_the_night(self):
        good = run_log(duel_line(a="x", b="y", side="player", ca=30, cb=30))
        for reason in ("the game ran a build that is not this checkout: the stamp 20261201-005900Z+a5cde9833 is not HEAD 1234567",
                       "the checkout was not read at launch, so the build cannot be judged",
                       "the TAOM log holds a CrashReport block: [CrashReport] System.NullReferenceException"):
            with self.subTest(reason=reason):
                if self.out.exists():
                    self.out.unlink()
                wrapper = FakeWrapper({1: (1, reason, good)})
                code, out = self.run_main(wrapper)
                self.assertEqual(code, 1)
                self.assertEqual(len(wrapper.commands), 1, "the night stops after the first battle")
                self.assertEqual(self.records()[0]["status"], "judged")
                self.assertIn("the night stops: " + reason, out)

    def test_a_refusal_from_a_stale_build_is_not_done(self):
        # The judge never reaches its build check for a refused run, so the runner checks the stamp against the checkout itself.
        refused = run_log(refused_line("x", "y"))
        self.run_main(FakeWrapper({1: (1, REFUSED_REASON, refused)}), extra=["--max-battles", "1"], checkout=OTHER_CHECKOUT)
        self.assertEqual(self.records()[0]["status"], "judged", "a stale build may lack a troop this checkout has")
        wrapper = FakeWrapper()
        self.run_main(wrapper, checkout=CHECKOUT)
        self.assertEqual(len(wrapper.commands), 4, "the refused x-y r1 battle runs again on resume, here after the redeploy")

    def test_a_refusal_with_no_build_stamp_is_not_done(self):
        refused = run_log(refused_line("x", "y"), build=None)
        self.run_main(FakeWrapper({1: (1, REFUSED_REASON, refused)}), extra=["--max-battles", "1"])
        self.assertEqual(self.records()[0]["status"], "judged", "a log with no stamp cannot say which build refused the troop")

    def test_a_refusal_from_this_checkouts_build_is_done(self):
        refused = run_log(refused_line("x", "y"))
        self.run_main(FakeWrapper({1: (1, REFUSED_REASON, refused)}), extra=["--max-battles", "1"], checkout=CHECKOUT)
        self.assertEqual(self.records()[0]["status"], "refused")

    def test_a_checkout_git_cannot_read_starts_nothing(self):
        wrapper = FakeWrapper()
        code, out = self.run_main(wrapper, checkout=OSError("git rev-parse HEAD exited 128"))
        self.assertEqual(code, 1)
        self.assertEqual(wrapper.commands, [])
        self.assertEqual(self.records(), [])
        self.assertIn("cannot read the checkout from git", out)

    def test_the_judges_passing_reason_does_not_stop_the_night(self):
        reason = ("reason=final, 1 steps with a PASS line, no FAIL line, no CrashReport block, no failed Seat, Marshal's Word, crew seat, stamina or troop roles check, "
                  "no Seat, Marshal's Word, stamina or troop roles [ERROR] line, clean unload, [Session] swallowed=0 shield_swallowed=0, build 20261201-005900Z+a5cde9833")
        self.assertIsNone(duels.stop_reason({"stop_reason": reason, "status": "ok", "build": "b"}, previous_failed=True, first_build="b"))

    def test_a_dry_run_prints_the_plan_and_starts_nothing(self):
        wrapper = FakeWrapper()
        code, out = self.run_main(wrapper, extra=["--dry-run"])
        self.assertEqual(code, 0)
        self.assertEqual(wrapper.commands, [])
        self.assertFalse(self.out.exists())
        self.assertIn("4 battles", out)
        self.assertIn("4 game starts of at most 1 battles", out)
        self.assertIn("x|30|y|30|r2 a_side=enemy", out)
        self.assertIn("run_command_trial.py --steps roles_duel --duel x,30,y,30,player", out)
        self.assertIn("preflight: ok", out)

    def test_a_dry_run_says_when_the_gate_would_refuse(self):
        code, out = self.run_main(FakeWrapper(), gate_problems=["idle 2 min"], extra=["--dry-run"])
        self.assertEqual(code, 1)
        self.assertIn("preflight: idle 2 min", out)

    def test_a_bad_pair_file_is_exit_2(self):
        self.pairs.write_text("[]", encoding="utf-8")
        with contextlib.redirect_stderr(io.StringIO()):
            with self.assertRaises(SystemExit) as stop:
                duels.main(["--pairs", str(self.pairs), "--out", str(self.out)])
        self.assertEqual(stop.exception.code, 2)

    def test_the_gate_is_the_wrappers_preflight(self):
        with mock.patch.object(duels.runner, "preflight", return_value=["x"]) as preflight, mock.patch.object(duels.runner, "game_dir", return_value=Path("G:/game")):
            self.assertEqual(duels.gate(10.0), ["x"])
        preflight.assert_called_once_with(Path("G:/game"), 10.0)

    def test_a_line_for_another_duel_or_another_pace_is_no_result_of_this_battle(self):
        good = dict(a="x", b="y", side="player", ca=30, cb=30)
        for change in (dict(a="z"), dict(b="z"), dict(side="enemy"), dict(ca=29), dict(cb=31), dict(step="16.7"), dict(drawn="false")):
            with self.subTest(change=change):
                if self.out.exists():
                    self.out.unlink()
                self.run_main(FakeWrapper({1: (0, "reason=final", run_log(duel_line(**{**good, **change})))}), extra=["--max-battles", "1"])
                record = self.records()[0]
                self.assertEqual(record["status"], "judged")
                self.assertIn("the line is for another battle", record["stop_reason"])
                self.assertIn(str(next(iter(change.values()))), record["stop_reason"])

    def test_a_refusal_that_names_another_troop_is_not_done(self):
        self.run_main(FakeWrapper({1: (1, REFUSED_REASON, run_log(refused_line("x", "q")))}), extra=["--max-battles", "1"])
        self.assertEqual(self.records()[0]["status"], "judged")

    def test_the_asked_pace_is_what_the_line_must_say(self):
        self.run_main(FakeWrapper(), extra=["--max-battles", "1", "--fixed-step-ms", "16.67", "--no-draw"])
        record = self.records()[0]
        self.assertEqual((record["status"], record["step_ms"], record["drawn"], record["facts"]["step_ms"]), ("ok", 16.67, False, 16.7))

    def test_a_step_one_tenth_off_is_another_battle(self):
        args = mock.Mock(fixed_step_ms=16.7, draw=False)
        battle = mock.Mock(a="x", b="y", count_a=30, count_b=30, a_side="player")
        facts = {"a": "x", "b": "y", "a_count": 30, "b_count": 30, "a_side": "player", "step_ms": 16.7, "drawn": "false"}
        self.assertIsNone(duels._other_battle(battle, ("PASS", facts), args))
        self.assertIn("step_ms=16.6", duels._other_battle(battle, ("PASS", {**facts, "step_ms": 16.6}), args))


class BatchTests(RunnerCase):
    """Several battles for each game start (#1678): each battle is judged by its own part of the log."""

    BATCH = 3
    FIRST = [("x", "y"), ("x", "z"), ("x", "y")]

    def lines(self, n, side="player"):
        a, b = self.FIRST[n - 1]
        return [duel_line(a=a, b=b, side="enemy" if n == 3 else side, ca=30, cb=30)]

    def test_the_battles_are_launched_in_batches_and_each_gets_its_own_record(self):
        wrapper = FakeWrapper()
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 0)
        self.assertEqual([wrapper.keys(n) for n in (1, 2)], [self.FIRST, [("x", "z")]])
        self.assertEqual(self.gate_calls, 2)
        records = self.records()
        self.assertEqual([r["key"] for r in records], ["x|30|y|30|r1", "x|30|z|30|r1", "x|30|y|30|r2", "x|30|z|30|r2"])
        self.assertEqual([(r["status"], r["battle"], r["battles"]) for r in records], [("ok", 1, 3), ("ok", 2, 3), ("ok", 3, 3), ("ok", 1, 1)])
        self.assertEqual([r["facts"]["b"] for r in records], ["y", "z", "y", "z"])
        self.assertEqual(len({r["folder"] for r in records}), 2)
        self.assertEqual({r["build"] for r in records}, {"20261201-005900Z+a5cde9833"})
        self.assertIn("done: 4 battles in this run", out)

    def test_max_battles_cuts_the_last_batch(self):
        wrapper = FakeWrapper()
        self.run_main(wrapper, extra=["--max-battles", "2"])
        self.assertEqual([wrapper.keys(1)], [self.FIRST[:2]])
        self.assertEqual(len(self.records()), 2)

    def test_a_refused_battle_in_the_middle_is_done_and_the_others_stay_ok(self):
        log = batch_log([self.lines(1), [refused_line("x", "z")], self.lines(3)])
        code, _ = self.run_main(FakeWrapper({1: (1, "FAIL lines: roles_duel", log)}), extra=["--max-battles", "3"])
        self.assertEqual(code, 0)
        self.assertEqual([r["status"] for r in self.records()], ["ok", "refused", "ok"])

    def test_a_failed_battle_in_the_middle_is_judged_by_its_own_part_alone(self):
        bad = [*self.lines(2), "[2026-12-01 01:02:00] [WARNING] [Verdict] id=taom.troop-roles.damage result=fail n=1"]
        log = batch_log([self.lines(1), bad, self.lines(3)])
        self.run_main(FakeWrapper({1: (1, wrapper_reason(log, 3), log)}), extra=["--max-battles", "3"])
        records = self.records()
        self.assertEqual([r["status"] for r in records], ["ok", "judged", "ok"])
        self.assertIn("taom.troop-roles.damage", records[1]["stop_reason"])
        self.assertEqual(records[1]["facts"]["winner"], "a", "the facts stay as evidence")

    def test_a_fault_at_boot_is_every_battles(self):
        bad = STAMP + "\n[2026-12-01 01:00:30] [WARNING] [Verdict] id=taom.troop-roles.data result=fail n=1"
        log = batch_log([self.lines(1), self.lines(2), self.lines(3)], build=bad)
        code, out = self.run_main(FakeWrapper({1: (1, "a troop roles check line failed: taom.troop-roles.data", log)}), extra=["--max-battles", "3"])
        self.assertEqual([r["status"] for r in self.records()], ["judged"] * 3)
        self.assertEqual(code, 1)
        self.assertIn("two failures in a row", out)

    def test_a_crash_fails_the_battle_that_ran_and_keeps_those_before_it(self):
        log = batch_log([self.lines(1), ["the battle runs"]], of=3, unload=False)
        wrapper = FakeWrapper({1: (1, "crash: Watchdog.exe reports a crash", log, True)})
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 1)
        records = self.records()
        self.assertEqual([(r["key"], r["status"]) for r in records], [("x|30|y|30|r1", "ok"), ("x|30|z|30|r1", "failed")], "the third battle never started, so it has no record")
        self.assertIn("the night stops: crash: Watchdog.exe reports a crash", out)
        wrapper = FakeWrapper()
        self.run_main(wrapper)
        self.assertEqual(wrapper.keys(1), [("x", "z"), ("x", "y"), ("x", "z")], "the failed battle and those never reached run on resume")

    def test_a_run_that_ends_early_without_a_crash_goes_on_with_the_battles_it_never_reached(self):
        log = batch_log([self.lines(1), ["the battle runs"]], of=3)
        wrapper = FakeWrapper({1: (1, "reason=live_limit", log)})
        code, _ = self.run_main(wrapper)
        self.assertEqual(code, 0)
        self.assertEqual([wrapper.keys(n) for n in (1, 2)], [self.FIRST, [("x", "y"), ("x", "z")]])
        self.assertEqual([(r["key"], r["status"]) for r in self.records()],
                         [("x|30|y|30|r1", "ok"), ("x|30|z|30|r1", "failed"), ("x|30|y|30|r2", "ok"), ("x|30|z|30|r2", "ok")])
        self.assertEqual(self.records()[1]["stop_reason"], "reason=live_limit")

    def test_a_bad_end_of_the_run_is_charged_to_its_last_battle_only(self):
        good = [self.lines(1), self.lines(2), self.lines(3)]
        for name, entry in (("no unload line", (1, "reason=final but the TAOM log has no clean module unload line", batch_log(good, unload=False))),
                            ("killed", (1, "the game did not exit by itself after the done file and was killed", batch_log(good), True)),
                            ("no battle explains it", (1, "the game exited with code 3", batch_log(good)))):
            with self.subTest(name):
                if self.out.exists():
                    self.out.unlink()
                self.run_main(FakeWrapper({1: entry}), extra=["--max-battles", "3"])
                self.assertEqual([r["status"] for r in self.records()], ["ok", "ok", "judged"])
                self.assertEqual(self.records()[2]["stop_reason"], entry[1])

    def test_a_crash_at_the_end_stops_the_night_also_behind_a_refused_last_battle(self):
        log = batch_log([self.lines(1), self.lines(2), [refused_line("x", "y")]], unload=False)
        code, out = self.run_main(FakeWrapper({1: (1, "crash: Watchdog.exe reports a crash", log, True)}))
        self.assertEqual(code, 1)
        self.assertEqual([r["status"] for r in self.records()], ["ok", "ok", "refused"])
        self.assertIn("the night stops:", out)
        self.assertIn("crash: Watchdog.exe reports a crash", out)

    def test_a_battle_with_two_lines_is_not_a_result(self):
        log = batch_log([self.lines(1) * 2, self.lines(2), self.lines(3)])
        self.run_main(FakeWrapper({1: (1, "the log has 4 roles_duel lines for 3 battles", log)}), extra=["--max-battles", "3"])
        self.assertEqual([r["status"] for r in self.records()], ["judged", "ok", "ok"])

    def test_a_log_the_runner_cannot_cut_fails_one_battle_and_not_the_batch(self):
        log = batch_log([self.lines(1), self.lines(2)]).replace("battle 2 of 2", "battle 3 of 3")
        wrapper = FakeWrapper({1: (0, "reason=final", log)})
        code, _ = self.run_main(wrapper)
        self.assertEqual(code, 0)
        self.assertEqual([wrapper.keys(1), wrapper.keys(2)], [self.FIRST, [("x", "z"), ("x", "y"), ("x", "z")]], "the battles the cut run never reached run in the next game")
        records = self.records()
        self.assertEqual([r["status"] for r in records], ["failed", "ok", "ok", "ok"])
        self.assertIn("battle 3", records[0]["stop_reason"])
        self.assertNotIn("is not this checkout", records[0]["stop_reason"], "the log has its stamp: it is only the cut that failed")

    def test_a_log_the_runner_cannot_cut_is_still_scanned_for_a_crash_report(self):
        log = batch_log([self.lines(1), self.lines(2) + [CRASH_BLOCK]]).replace("battle 2 of 2", "battle 3 of 3")
        wrapper = FakeWrapper({1: (0, "reason=final", log)})
        code, out = self.run_main(wrapper)
        self.assertEqual((code, len(wrapper.commands)), (1, 1))
        self.assertEqual(self.records()[0]["status"], "failed")
        self.assertIn("CrashReport block", self.records()[0]["stop_reason"])

    def test_a_fault_the_process_logs_once_is_every_battles_after_it(self):
        once = {"a CrashReport block": CRASH_BLOCK,
                "a patch that failed to apply": "[2026-12-01 01:02:30] [ERROR] [PatchApply] Patch171_Stamina FAILED (Harmony stops a category at its first failing class): System.Exception: boom",
                "the thread guard": "[2026-12-01 01:02:31] [ERROR] [TAOM] SeatHeroAdapter.StandFast ran off the main mission thread (thread 7, main 1). An engine callback here is parked.",
                "the career share reader": "[2026-12-01 01:02:32] [ERROR] [TroopRoles] the career share of a man could not be read, so his hits carry none; a further fault is not logged: System.Exception: boom",
                "the roles data parse error": "[2026-12-01 01:02:33] [ERROR] TroopRolesConfigProvider: Failed to parse troop_roles.json: Unexpected character",
                "the stamina data parse error": "[2026-12-01 01:02:34] [ERROR] StaminaConfigProvider: failed to parse stamina.json, using the compiled defaults: Unexpected character"}
        for name, line in once.items():
            with self.subTest(name):
                if self.out.exists():
                    self.out.unlink()
                log = batch_log([[*self.lines(1), line], self.lines(2), self.lines(3)])
                wrapper = FakeWrapper({1: (1, wrapper_reason(log, 3), log)})
                code, _ = self.run_main(wrapper, extra=["--max-battles", "3"])
                self.assertEqual([r["status"] for r in self.records()], ["judged"] * 3, "the process logged it once, in battle 1, and it holds for every battle")
                self.assertEqual((code, len(wrapper.commands)), (1, 1), "the night stops after this one launch")

    def test_the_once_a_process_texts_are_the_ones_the_game_writes(self):
        for path, text in (("Main/Features/TroopRoles/Hooks/CareerShareReader.cs", "[TroopRoles] the career share of a man could not be read"),
                           ("Main/Features/TroopRoles/TroopRolesConfigProvider.cs", "TroopRolesConfigProvider: Failed to parse"),
                           ("Main/Features/Stamina/StaminaConfigProvider.cs", "StaminaConfigProvider: failed to parse")):
            with self.subTest(path):
                self.assertIn(text, (REPO / path).read_text(encoding="utf-8"), "the game no longer writes the text the pattern is tied to")
                self.assertIsNotNone(duels.ONCE_PER_PROCESS.search("[2026-12-01 01:02:33] [ERROR] " + text))

    def test_a_crash_report_in_a_later_battle_leaves_those_before_it_ok(self):
        for at, expected in ((3, ["ok", "ok", "judged"]), (2, ["ok", "judged", "judged"])):
            with self.subTest(at=at):
                if self.out.exists():
                    self.out.unlink()
                parts = [self.lines(n) + ([CRASH_BLOCK] if n == at else []) for n in (1, 2, 3)]
                log = batch_log(parts)
                code, _ = self.run_main(FakeWrapper({1: (1, wrapper_reason(log, 3), log)}), extra=["--max-battles", "3"])
                self.assertEqual([r["status"] for r in self.records()], expected)
                self.assertEqual(code, 1)

    def test_an_error_line_that_is_not_once_a_process_stays_with_its_battle(self):
        bad = "[2026-12-01 01:02:30] [ERROR] [TroopRoles] a gate failed"
        log = batch_log([[*self.lines(1), bad], self.lines(2), self.lines(3)])
        code, _ = self.run_main(FakeWrapper({1: (1, wrapper_reason(log, 3), log)}), extra=["--max-battles", "3"])
        self.assertEqual([r["status"] for r in self.records()], ["judged", "ok", "ok"])
        self.assertEqual(code, 0)

    def test_a_failure_of_the_run_is_charged_to_the_last_battle_also_behind_a_refused_one(self):
        log = batch_log([self.lines(1), [refused_line("x", "z")], self.lines(3)])
        for reason in ("reason=next_stalled", "reason=final+exit_stalled"):
            with self.subTest(reason):
                if self.out.exists():
                    self.out.unlink()
                self.run_main(FakeWrapper({1: (1, reason, log)}), extra=["--max-battles", "3"])
                self.assertEqual([r["status"] for r in self.records()], ["ok", "refused", "judged"])
                self.assertEqual(self.records()[2]["stop_reason"], reason)

    def test_a_build_that_is_not_this_checkout_fails_every_battle_behind_a_refused_one(self):
        log = batch_log([self.lines(1), [refused_line("x", "z")], self.lines(3)])
        reason = wrapper_reason(log, 3, OTHER_CHECKOUT)
        self.assertIn("is not this checkout", reason)
        wrapper = FakeWrapper({1: (1, reason, log)})
        code, out = self.run_main(wrapper, extra=["--max-battles", "3"], checkout=OTHER_CHECKOUT)
        self.assertEqual((code, len(wrapper.commands)), (1, 1))
        self.assertEqual([r["status"] for r in self.records()], ["judged"] * 3)
        self.assertIn("the night stops: the game ran a build that is not this checkout", out)

    def test_the_judges_own_reason_for_a_refused_battle_is_not_charged_to_the_last_one(self):
        log = batch_log([self.lines(1), [refused_line("x", "z")], self.lines(3)])
        self.run_main(FakeWrapper({1: (1, wrapper_reason(log, 3), log)}), extra=["--max-battles", "3"])
        self.assertEqual([r["status"] for r in self.records()], ["ok", "refused", "ok"])

    def test_a_killed_game_or_a_missing_unload_is_charged_to_the_last_battle_though_the_judge_names_a_refusal(self):
        for name, unload, killed in (("killed", True, True), ("no unload line", False, False)):
            with self.subTest(name):
                if self.out.exists():
                    self.out.unlink()
                log = batch_log([self.lines(1), [refused_line("x", "z")], self.lines(3)], unload=unload)
                self.run_main(FakeWrapper({1: (1, wrapper_reason(log, 3), log, killed)}), extra=["--max-battles", "3"])
                self.assertEqual([r["status"] for r in self.records()], ["ok", "refused", "judged"])

    def test_a_crash_after_the_unload_is_charged_to_the_last_battle_and_stops_the_night_behind_a_refused_one(self):
        log = batch_log([self.lines(1), [refused_line("x", "z")], self.lines(3)])
        reason = runner.final_verdict((1, wrapper_reason(log, 3)), "rgl_log_1.txt reports a crash", False)
        wrapper = FakeWrapper({1: (1, reason, log)})
        code, out = self.run_main(wrapper, extra=["--max-battles", "3"])
        self.assertEqual([r["status"] for r in self.records()], ["ok", "refused", "judged"])
        self.assertEqual((code, len(wrapper.commands)), (1, 1))
        self.assertIn("the night stops:", out)
        self.assertIn("rgl_log_1.txt reports a crash", self.records()[2]["stop_reason"])

    def test_a_bad_exit_code_after_the_unload_is_charged_to_the_last_battle_behind_a_refused_one(self):
        log = batch_log([self.lines(1), [refused_line("x", "z")], self.lines(3)])
        reason = runner.final_verdict((1, wrapper_reason(log, 3)), None, False, 0xC0000005)
        self.run_main(FakeWrapper({1: (1, reason, log)}), extra=["--max-battles", "3"])
        self.assertEqual([r["status"] for r in self.records()], ["ok", "refused", "judged"])
        self.assertIn("0xC0000005", self.records()[2]["stop_reason"])

    def test_a_run_that_stops_short_with_a_clean_unload_fails_its_last_battle_though_every_battle_is_ok(self):
        log = batch_log([self.lines(1), self.lines(2)], of=3)
        reason = wrapper_reason(log, 3)
        self.assertEqual(reason, "the log has 2 roles_duel lines for 3 battles")
        self.run_main(FakeWrapper({1: (1, reason, log)}), extra=["--max-battles", "3"])
        self.assertEqual([r["status"] for r in self.records()][:2], ["ok", "judged"])

    def test_a_timeout_behind_a_refused_last_battle_stops_the_night(self):
        log = batch_log([self.lines(1), self.lines(2), [refused_line("x", "y")]])
        inner = FakeWrapper({1: (1, wrapper_reason(log, 3), log)})

        def wrapper(command, **kwargs):
            inner(command, **kwargs)
            raise subprocess.TimeoutExpired(command, kwargs["timeout"])

        code, out = self.run_main(wrapper)
        self.assertEqual([r["status"] for r in self.records()], ["ok", "ok", "refused"])
        self.assertEqual((code, len(inner.commands)), (1, 1))
        self.assertIn("the night stops:", out)
        self.assertIn("the game may still run", out)

    def test_a_timeout_that_follows_a_battles_own_reason_stops_the_night(self):
        reason = "FAIL lines: roles_duel; the run ended: timeout: the wrapper ran past 1 s; the game may still run"
        for status in ("refused", "judged"):
            with self.subTest(status):
                self.assertEqual(duels.stop_reason({"status": status, "stop_reason": reason, "build": None}, False, None), reason)

    def test_max_battles_counts_the_battles_a_run_reached_and_not_those_it_was_asked_for(self):
        log = batch_log([self.lines(1), ["the battle runs"]], of=3)
        wrapper = FakeWrapper({1: (1, "reason=live_limit", log)})
        code, out = self.run_main(wrapper, extra=["--max-battles", "3"])
        self.assertEqual(code, 0)
        self.assertEqual(wrapper.keys(2), [("x", "y")], "two battles were reached, so one more is left of the three, the first of the next battles")
        self.assertIn("stopped after 3 battles", out)

    def test_an_error_in_one_battles_reading_leaves_the_others(self):
        real = duels.troop_meta

        def meta(roles, troop_id, culture_id):
            if troop_id == "z":
                raise RuntimeError("boom")
            return real(roles, troop_id, culture_id)

        with mock.patch.object(duels, "troop_meta", side_effect=meta):
            self.run_main(FakeWrapper(), extra=["--max-battles", "3"])
        self.assertEqual([r["status"] for r in self.records()], ["ok", "failed", "ok"])
        self.assertIn("RuntimeError: boom", self.records()[1]["stop_reason"])

    def test_the_wrapper_gets_the_time_of_every_battle(self):
        seen = []
        inner = FakeWrapper()

        def wrapper(command, **kwargs):
            seen.append(kwargs["timeout"])
            return inner(command, **kwargs)

        self.run_main(wrapper, extra=["--live-limit", "100"])
        self.assertEqual(seen, [duels.wrapper_timeout(3, 100.0), duels.wrapper_timeout(1, 100.0)])

    def test_a_dry_run_stops_at_max_battles_as_the_run_does(self):
        _, out = self.run_main(FakeWrapper(), extra=["--dry-run", "--max-battles", "2"])
        self.assertIn("1 game starts of at most 3 battles", out)
        self.assertEqual(out.count(" --duel "), 2, "the first command asks for the two battles the run would fight")

    def test_a_dry_run_counts_the_game_starts(self):
        _, out = self.run_main(FakeWrapper(), extra=["--dry-run"])
        self.assertIn("2 game starts of at most 3 battles", out)


if __name__ == "__main__":
    unittest.main()
