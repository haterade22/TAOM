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
import run_troop_duels as duels  # noqa: E402

REPO = Path(__file__).resolve().parents[2]

STAMP = "[2026-12-01 01:00:00] [INFO] [BuildStamp] TAOM=v2.0.43.0 build.20261201-005900Z+a5cde9833 TAOM.Dependencies=v0.1.0.0 build.20261201-005900Z+a5cde9833 (pair OK)"
FACTS = ("a={a} b={b} a_side={side} a_culture=vlandia b_culture=gundabad winner=a ended=wipe real_s=61.3 mission_s=60.0 a_count={ca} a_start={ca} a_left=12 a_hp=800.5 "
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
# What the real judge (run_command_trial.judge) says of a run the launcher refused: the done reason is start_refused, never final.
REFUSED_REASON = "reason=start_refused"


def duel_line(result="PASS", facts=None, **values):
    text = facts if facts is not None else FACTS.format(**values)
    return f"[2026-12-01 01:02:00] [INFO] [SeatTrial] step=roles_duel result={result} {text}"


class FakeWrapper:
    """Stands in for one wrapper process: it writes the run folder the real runner writes (runner_status.txt and the copied TAOM log) and returns an exit code.
    script maps the launch number (1-based) to (exit code, stop reason, log text or None); a launch with no entry passes with a good line."""

    def __init__(self, script=None, build=STAMP):
        self.script = script or {}
        self.build = build
        self.commands = []

    def __call__(self, command, **kwargs):
        self.commands.append(command)
        n = len(self.commands)
        args = dict(zip(command[2::2], command[3::2]))
        root = Path(args["--runs-root"])
        folder = root / f"20261201-0100{n:02d}"
        while folder.exists():
            folder = folder.with_name(folder.name + "b")
        folder.mkdir(parents=True)
        good = "\n".join([self.build, duel_line(a=args["--duel-a"], b=args["--duel-b"], side=args["--a-side"], ca=args["--count-a"], cb=args["--count-b"])])
        code, reason, log = self.script.get(n, (0, "reason=final, 1 steps with a PASS line", good))
        (folder / "runner_status.txt").write_text(f"stop_reason={reason}\nrunner_killed=False\nexit_code={code}\n", encoding="utf-8")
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

    def test_the_wrapper_command_names_the_duel_and_the_runs_root(self):
        battle = duels.plan(self.PAIRS)[2]
        args = duels.build_parser().parse_args(["--pairs", "p.json", "--runs-root", "E:/runs"])
        command = duels.wrapper_command(battle, args)
        self.assertEqual(command[:2], [sys.executable, str(REPO / "tools" / "run_command_trial.py")])
        flags = dict(zip(command[2::2], command[3::2]))
        self.assertEqual(flags["--steps"], "roles_duel")
        self.assertEqual((flags["--duel-a"], flags["--duel-b"], flags["--count-a"], flags["--count-b"], flags["--a-side"]), ("x", "y", "30", "30", "enemy"))
        self.assertEqual(Path(flags["--runs-root"]), Path("E:/runs") / "x_30_y_30_r2")
        self.assertEqual(flags["--require-idle-minutes"], "10")

    def test_the_command_parses_with_the_wrappers_own_parser(self):
        battle = duels.plan(self.PAIRS)[0]
        args = duels.build_parser().parse_args(["--pairs", "p.json"])
        known, rest = trial.build_parser().parse_known_args(duels.wrapper_command(battle, args)[2:])
        self.assertEqual((known.duel_a, known.count_b, known.a_side), ("x", 30, "player"))
        self.assertIsNone(trial.duel_problem(known, trial.normalised_steps(known.steps)))
        self.assertIn("--runs-root", rest)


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

    def test_the_build_label_is_the_stamps(self):
        self.assertEqual(duels.build_label(STAMP), "20261201-005900Z+a5cde9833")
        self.assertIsNone(duels.build_label("no stamp"))

    def test_the_line_shape_is_the_one_the_game_writes(self):
        rules = (REPO / "Main" / "Features" / "SeatOfSeeing" / "Domain" / "SeatTrialRules.cs").read_text(encoding="utf-8")
        self.assertIn('"[SeatTrial] step=" + step + " result="', rules)
        duel = (REPO / "Main" / "Features" / "TroopRoles" / "DuelTrialRules.cs").read_text(encoding="utf-8")
        for key in ('"a="', '" winner="', '" gap="', '"_moved="', '"_left="', '"_hp_start="', '" hero_gave="', '" hero_took="', '" hero_kills="'):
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


class NightTests(unittest.TestCase):
    """The whole runner with the wrapper and the gate faked: nothing starts a game."""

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
        argv = ["--pairs", str(self.pairs), "--out", str(self.out), "--runs-root", str(self.dir / "runs"), "--repeats", "2", *extra]
        with mock.patch.object(duels, "launch_wrapper", wrapper), mock.patch.object(duels, "gate", gate), state, \
                contextlib.redirect_stdout(io.StringIO()) as out:
            code = duels.main(argv)
        return code, out.getvalue()

    def records(self):
        return [json.loads(line) for line in self.out.read_text(encoding="utf-8").splitlines() if line.strip()] if self.out.exists() else []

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
        self.assertEqual((first["head"], first["tree"], first["scene"], first["live_limit"]),
                         (CHECKOUT[0], "", trial.DEFAULT_SCENE, float(trial.DEFAULT_LIVE_LIMIT)))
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
        refused = "\n".join([STAMP, duel_line("FAIL", "why=refused a=x b=y bad_key=none missing=character:y")])
        self.run_main(FakeWrapper({1: (1, REFUSED_REASON, refused), 2: (1, "no done file", None)}), extra=["--max-battles", "2"])
        self.assertEqual([r["status"] for r in self.records()], ["refused", "failed"])
        wrapper = FakeWrapper()
        self.run_main(wrapper)
        keys = [dict(zip(c[2::2], c[3::2]))["--duel-b"] for c in wrapper.commands]
        self.assertEqual(keys, ["z", "y", "z"], "the failed x-z battle runs again, the refused x-y one does not")

    def test_a_partial_last_line_is_skipped_on_resume_and_every_later_record_parses(self):
        done = {"key": "x|30|y|30|r1", "status": "ok", "head": CHECKOUT[0], "tree": "", "scene": trial.DEFAULT_SCENE,
                "live_limit": trial.DEFAULT_LIVE_LIMIT}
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

    def test_a_resume_with_another_scene_or_live_limit_is_refused(self):
        self.run_main(FakeWrapper(), extra=["--max-battles", "1"])
        for extra, named in ((["--scene", "other_scene"], ("other_scene", trial.DEFAULT_SCENE)), (["--live-limit", "77"], ("77", "420"))):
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
        refused = "\n".join([STAMP, duel_line("FAIL", "why=refused a=x b=y bad_key=none missing=character:y")])
        reason = "the TAOM log holds a CrashReport block: [CrashReport] System.NullReferenceException"
        self.run_main(FakeWrapper({1: (1, reason, refused)}), extra=["--max-battles", "1"])
        self.assertEqual(self.records()[0]["status"], "judged")

    def test_a_refusal_from_a_stale_build_stops_the_night_at_once(self):
        refused = "\n".join([STAMP, duel_line("FAIL", "why=refused a=x b=y bad_key=none missing=character:y")])
        wrapper = FakeWrapper({1: (1, REFUSED_REASON, refused)})
        code, out = self.run_main(wrapper, checkout=OTHER_CHECKOUT)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 1)
        self.assertIn("is not this checkout", self.records()[0]["stop_reason"])

    def test_a_crash_report_block_behind_a_fail_line_stops_the_night_at_once(self):
        crash = "[2026-12-01 01:03:00] [ERROR] [CrashReport] System.NullReferenceException"
        log = "\n".join([STAMP, duel_line("FAIL", "why=live a=x b=y"), crash])
        wrapper = FakeWrapper({1: (1, "FAIL lines: roles_duel", log)})
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 1)
        self.assertIn("CrashReport block: " + crash, self.records()[0]["stop_reason"])

    def test_a_run_folder_with_no_status_file_gives_the_wrappers_last_log_line(self):
        def wrapper(command, **kwargs):
            folder = Path(dict(zip(command[2::2], command[3::2]))["--runs-root"]) / "20261201-010001"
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
            code = duels.main(["--pairs", str(self.pairs), "--out", str(self.out), "--runs-root", str(self.dir / "runs")])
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
        good = "\n".join([STAMP, duel_line(a="x", b="y", side="player", ca=30, cb=30)])
        code, _ = self.run_main(FakeWrapper({1: (1, "a troop roles check line failed: taom.troop-roles.damage", good)}), extra=["--max-battles", "1"])
        self.assertEqual(code, 0, "one judged battle does not stop the night")
        record = self.records()[0]
        self.assertEqual((record["status"], record["exit_code"], record["result"]), ("judged", 1, "PASS"))
        self.assertEqual(record["facts"]["winner"], "a")
        self.assertIn("taom.troop-roles.damage", record["stop_reason"])

    def test_a_judged_battle_is_run_again_on_resume(self):
        good = "\n".join([STAMP, duel_line(a="x", b="y", side="player", ca=30, cb=30)])
        self.run_main(FakeWrapper({1: (1, "the game did not exit by itself after the done file and was killed", good)}), extra=["--max-battles", "1"])
        wrapper = FakeWrapper()
        self.run_main(wrapper)
        self.assertEqual(len(wrapper.commands), 4, "the judged x-y r1 battle runs again")

    def test_two_judged_battles_in_a_row_stop_the_night(self):
        good = "\n".join([STAMP, duel_line(a="x", b="y", side="player", ca=30, cb=30)])
        wrapper = FakeWrapper({1: (1, "a troop roles check line failed: taom.troop-roles.damage", good), 2: (1, "a troop roles check line failed: taom.troop-roles.damage", good)})
        code, out = self.run_main(wrapper)
        self.assertEqual(code, 1)
        self.assertEqual(len(wrapper.commands), 2)
        self.assertIn("two failures in a row", out)

    def test_a_judge_reason_that_says_the_data_is_not_this_builds_stops_the_night(self):
        good = "\n".join([STAMP, duel_line(a="x", b="y", side="player", ca=30, cb=30)])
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
        refused = "\n".join([STAMP, duel_line("FAIL", "why=refused a=x b=y bad_key=none missing=character:y")])
        self.run_main(FakeWrapper({1: (1, REFUSED_REASON, refused)}), extra=["--max-battles", "1"], checkout=OTHER_CHECKOUT)
        self.assertEqual(self.records()[0]["status"], "judged", "a stale build may lack a troop this checkout has")
        wrapper = FakeWrapper()
        self.run_main(wrapper, checkout=CHECKOUT)
        self.assertEqual(len(wrapper.commands), 4, "the refused x-y r1 battle runs again on resume, here after the redeploy")

    def test_a_refusal_with_no_build_stamp_is_not_done(self):
        refused = duel_line("FAIL", "why=refused a=x b=y bad_key=none missing=character:y")
        self.run_main(FakeWrapper({1: (1, REFUSED_REASON, refused)}), extra=["--max-battles", "1"])
        self.assertEqual(self.records()[0]["status"], "judged", "a log with no stamp cannot say which build refused the troop")

    def test_a_refusal_from_this_checkouts_build_is_done(self):
        refused = "\n".join([STAMP, duel_line("FAIL", "why=refused a=x b=y bad_key=none missing=character:y")])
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
        self.assertIn("x|30|y|30|r2 a_side=enemy", out)
        self.assertIn("run_command_trial.py --steps roles_duel --duel-a x", out)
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


if __name__ == "__main__":
    unittest.main()
