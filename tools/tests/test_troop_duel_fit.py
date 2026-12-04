"""Tests for the duel calculator fit (#1678): the record reader, the twins, the search, the gates and the command line.

Fighters are built by hand and records come from the tool's own generator or are written by hand: no install and no data
file of the repo is read. Expectations a hand can work are literals.
"""
import contextlib
import hashlib
import io
import json
import math
import os
import random
import shutil
import statistics
import sys
import tempfile
import time
import types
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
import troop_duel_constants as C  # noqa: E402
import troop_duel_engine as E  # noqa: E402
import troop_duel_fight as F  # noqa: E402
import troop_duel_fit as FIT  # noqa: E402
import troop_duel_fit_data as FD  # noqa: E402
import troop_duel_fit_model as FM  # noqa: E402
import troop_duel_fit_solve as S  # noqa: E402
import troop_duel_fit_stats as ST  # noqa: E402

CUSTOM = E.MODES["custom"]
NO_ARMOUR = {"head": 0.0, "body": 0.0, "arm": 0.0, "leg": 0.0}
QUICK = S.Settings(bootstrap=40)
# The literal list of the verdict test: every name of troop_duel_constants.ASSUMPTIONS at the time of #1678.
ALL_CONSTANTS = (
    "HIT_WEIGHTS", "IMPACT_POINTS", "PROGRESS_EFFECT", "SHIELD_BLOCK_SHARE", "MISSILE_SHIELD_BLOCK_SHARE",
    "WARD_SHIELD_IN_HAND_SHARE", "MISSILE_WARD_MAX", "ENGAGE_RANGE_M", "POINT_BLANK_RANGE_M", "FOOT_RUN_SPEED",
    "FOOT_CHARGE_SPEED", "MOUNTED_MELEE_SPEED", "CHARGE_DOT", "MOUNT_HIT_SHARE", "MOUNT_SPEED_PER_POINT", "BOW_SHOT_SECONDS",
    "CROSSBOW_SHOT_SECONDS", "THROW_SECONDS", "SPEED_RATING_REF", "MELEE_PAUSE_SECONDS", "BOW_PAUSE_SECONDS",
    "CROSSBOW_PAUSE_SECONDS", "THROW_PAUSE_SECONDS", "TWO_HANDED_SWING_SHARE", "AI_AIM_SHARE", "TARGET_RADIUS_M", "MISSILE_DRAG_PER_M",
    "THROWN_STACK", "DUEL_TIME_CAP", "REF_MELEE_MAGNITUDE", "REF_ARROW_MAGNITUDE", "REFERENCE_PERCENTILES", "LOADOUT_ENUM_CAP",
    "MAX_LOADOUTS", "TOP_PER_FUNCTION", "CHECK_PAIR_COUNT", "CHECK_PAIR_FUNCTIONS", "LOPSIDED_MARGIN", "NEAR_EVEN_MARGIN",
    "CLONE_LOG2", "LITTLE_CHANGE_SHARE", "RARE_FACTOR_FALLBACK", "TIER_EFFECT_TOP_TROOPS")
NEVER_MOVED = ("PROGRESS_EFFECT", "SHIELD_BLOCK_SHARE", "MOUNT_HIT_SHARE")


def sword(magnitude=40.0, cycle=1.0):
    return E.Strike("swing", "Cut", magnitude, cycle, "OneHandedSword")


def man(fid, magnitude=40.0, health=100.0, shield=0.0, missile=None, mount=None, function="line", traits=None, spread=0.0):
    if missile == "bow":
        missile = E.Missile(E.Strike("missile", "Pierce", magnitude, 2.0, "Arrow"), 30, spread, "Bow", 60.0)
    elif missile == "javelin":
        missile = E.Missile(E.Strike("missile", "Pierce", magnitude, 2.0, "Javelin"), 3, spread, "Thrown", 25.0)
    lo = E.Loadout(1.0, foot=(sword(magnitude),), saddle=(sword(magnitude),), missile=missile, shield_hp=shield,
                   shield_armour=10.0 if shield else 0.0)
    return E.Fighter(fid, function, health, dict(NO_ARMOUR), (lo,), traits or {}, mount=mount, mounted_share=1.0 if mount else 0.0)


def cast(name="synth"):
    """Twelve of each class (ten pairs of a kind need ten troops): n no shield, s shield in hand, b bowmen (spread 0: the cone is never wider than a man), r riders
    on an animal that does not die."""
    out = {}
    for k in range(12):
        out[f"n{k}"] = man(f"n{k}", 30.0 + 3 * k)
        out[f"s{k}"] = man(f"s{k}", 28.0 + 4 * k, shield=1e6)
        out[f"b{k}"] = man(f"b{k}", 30.0 + 2 * k, missile="bow")
        out[f"r{k}"] = man(f"r{k}", 32.0 + 2 * k, mount=E.Mount(1e6, 0.0, 10.0, 0.0))
    return out


def ring(prefix, count, step=1):
    return [(f"{prefix}{k}", f"{prefix}{(k + step) % 12}") for k in range(count)]


def cross(left, right, count, shift=0):
    return [(f"{left}{k}", f"{right}{(k + shift) % 12}") for k in range(count)]


def full_pairs(count=12):
    return (ring("n", count) + ring("n", count, 3) + ring("s", count) + ring("s", count, 3) + ring("b", count) + ring("b", count, 3)
            + cross("b", "s", count) + cross("b", "n", count) + cross("n", "r", count))


TRUTH = {"SHIELD_BLOCK_SHARE": 0.313, "AI_AIM_SHARE": 0.437, "MISSILE_SHIELD_BLOCK_SHARE": 0.353, "MOUNT_HIT_SHARE": 0.223}
PROVIDER = FM.StaticProvider(cast)


def write_set(folder, name, records, roles=True):
    """A results file and its role folder under `folder`; returns the --battles text."""
    root = Path(folder) / name
    (root / "roles" / "troop_roles").mkdir(parents=True, exist_ok=True)
    (root / "results.jsonl").write_text("".join(json.dumps(r) + "\n" for r in records), encoding="utf-8")
    if roles:
        for file_name in FD.ROLE_FILES:
            (root / "roles" / "troop_roles" / file_name).write_text("{}", encoding="utf-8")
    return f"{name}:{root / 'results.jsonl'}={root / 'roles'}"


def remove_written(folder, parent_existed):
    """Removes what a broken refusal wrote into the checkout: the folder, and its parent when the run made it."""
    shutil.rmtree(folder, ignore_errors=True)
    if not parent_existed and folder.parent.is_dir() and not any(folder.parent.iterdir()):
        folder.parent.rmdir()


def battles_of(records, name="synth"):
    with tempfile.TemporaryDirectory() as tmp:
        return FD.read_set(FD.parse_battles(write_set(tmp, name, records)))[0]


def fit(records, settings=QUICK, held=(), provider=PROVIDER):
    battles = []
    for name, recs in (records.items() if isinstance(records, dict) else [("synth", records)]):
        battles += battles_of(recs, name)
    return S.fit(battles, provider, CUSTOM, settings, held)


def row(report, name):
    if name == "PARRY_SHARE":
        return report["new_terms"]["PARRY_SHARE"]
    return next(r for r in report["constants"] if r["name"] == name)


def run_cli(argv, build=cast):
    out = io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
        code = FIT.main(argv, provider_factory=lambda folders, ids: FM.StaticProvider(build))
    return code, out.getvalue()


def record(a, b, repeat=1, status="ok", **facts):
    base = {"a": a, "b": b, "ended": "wipe", "winner": "a", "mission_s": 60.0}
    for p in "ab":
        base.update({f"{p}_start": 30, f"{p}_hp_start": 3000.0, f"{p}_kills": 15, f"{p}_hits": 60, f"{p}_blocked": 40,
                     f"{p}_dmg": 2400.0, f"{p}_shots": 0, f"{p}_mhits": 0, f"{p}_mount_hits": 0})
    base.update(facts)
    return {"key": f"{a}|30|{b}|30|r{repeat}", "a": a, "b": b, "count_a": 30, "count_b": 30, "repeat": repeat,
            "a_side": "player" if repeat % 2 else "enemy", "status": status, "build": "t", "facts": base, "meta": {}}


def directs_of(records, settings=QUICK):
    """The five direct measures of these records, as the fit builds them."""
    battles = battles_of(records)
    twins = FM.Twins(PROVIDER, CUSTOM, [s.key for s in FD.sides(battles)], [(b.set, b.a, b.b) for b in battles])
    cells, _ = S.build_cells(battles, twins.exchanges(), twins.described(), settings)
    return S.build_directs(cells, S.build_tables(twins, cells, settings), settings)


def partial_man(fid):
    """A troop that carries a shield in half of its loadouts: the model never puts it in hand in every case."""
    shield = E.Loadout(0.5, foot=(sword(),), saddle=(sword(),), shield_hp=1e6, shield_armour=10.0)
    bare = E.Loadout(0.5, foot=(sword(),), saddle=(sword(),))
    return E.Fighter(fid, "line", 100.0, dict(NO_ARMOUR), (shield, bare), {})


def mixed_cone_man(fid):
    """A bowman with half of his loadouts inside the cone of a man at the model's range and half outside it."""
    def bow(spread):
        return E.Missile(E.Strike("missile", "Pierce", 30.0, 2.0, "Arrow"), 30, spread, "Bow", 60.0)
    tight = E.Loadout(0.5, foot=(sword(),), saddle=(sword(),), missile=bow(0.0))
    wide = E.Loadout(0.5, foot=(sword(),), saddle=(sword(),), missile=bow(0.02))
    return E.Fighter(fid, "line", 100.0, dict(NO_ARMOUR), (tight, wide), {})


class ConstantsTests(unittest.TestCase):
    def test_the_constants_are_restored_after_a_fit_and_after_an_error(self):
        with self.assertRaises(RuntimeError):
            with FM.constants(SHIELD_BLOCK_SHARE=0.1, PROGRESS_EFFECT=0.7):
                self.assertEqual((C.SHIELD_BLOCK_SHARE, C.PROGRESS_EFFECT), (0.1, 0.7))
                self.assertEqual(sorted(FM.leaked()), ["PROGRESS_EFFECT", "SHIELD_BLOCK_SHARE"])
                raise RuntimeError("inside")
        self.assertEqual(FM.leaked(), [])
        fit(FM.synthesise(PROVIDER, CUSTOM, ring("n", 6) + ring("s", 6), TRUTH, parry=0.2))
        for name, value, _ in C.ASSUMPTIONS:
            self.assertEqual(getattr(C, name), value, msg=name)

    def test_an_unknown_constant_name_is_an_error(self):
        with self.assertRaises(KeyError):
            with FM.constants(SHIELD_BLOCK_SHAER=0.1):
                pass
        self.assertFalse(hasattr(C, "SHIELD_BLOCK_SHAER"))

    def test_the_thrown_stack_is_refused(self):
        with self.assertRaises(ValueError):
            with FM.constants(THROWN_STACK=6):
                pass

    def test_a_fighter_built_inside_the_block_takes_a_build_time_constant(self):
        def build(_):
            return {"a": man("a", E.mission_thrust_magnitude(90, 2.0)), "v": man("v")}
        twins = FM.Twins(FM.StaticProvider(build), CUSTOM, [("x", "a", "v")], [("x", "a", "v")])
        full = twins.exchanges()[("x", "a", "v")].flesh
        self.assertLess(twins.exchanges(PROGRESS_EFFECT=0.5)[("x", "a", "v")].flesh, full)
        self.assertEqual(twins.exchanges()[("x", "a", "v")].flesh, full)


class RecordTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.out = Path(self.tmp.name) / "out"
        self.good = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6) + ring("s", 6), {}, parry=0.2)

    def cli(self, *battles, extra=()):
        return run_cli([x for b in battles for x in ("--battles", b)] + ["--out", str(self.out), "--bootstrap", "20", *extra])

    def test_the_report_names_the_pace_each_set_was_fought_at(self):
        half = len(self.good) // 2
        paced = {"fast": [dict(r, step_ms=16.7, drawn=False) for r in self.good], "real": [dict(r, step_ms=0.0, drawn=True) for r in self.good],
                 "mixed": [dict(r, step_ms=16.7 if n < half else 0.0, drawn=n >= half) for n, r in enumerate(self.good)], "old": self.good}
        code, text = self.cli(*(write_set(self.tmp.name, name, records) for name, records in paced.items()))
        self.assertIn(code, (0, 3), msg=text)
        report = json.loads((self.out / "fit_report.json").read_text(encoding="utf-8"))
        self.assertEqual({s["name"]: s["pace"] for s in report["sets"]},
                         {"fast": ["16.7 ms, not drawn"], "real": ["real time, drawn"], "mixed": ["16.7 ms, not drawn", "real time, drawn"],
                          "old": ["step not recorded, drawing not recorded"]})
        markdown = (self.out / "fit_report.md").read_text(encoding="utf-8")
        self.assertIn("| fast |", markdown)
        for shown in ("16.7 ms, not drawn", "real time, drawn", "16.7 ms, not drawn; real time, drawn", "step not recorded, drawing not recorded"):
            self.assertIn(shown, markdown)

    def refused(self, *battles, word, extra=(), also=""):
        code, text = self.cli(*battles, extra=extra)
        self.assertEqual(code, 2, msg=text)
        self.assertIn(word, text)
        self.assertIn(also, text)
        self.assertFalse(self.out.exists(), "an input error writes nothing")

    def test_an_empty_results_file_is_an_error(self):
        self.refused(write_set(self.tmp.name, "void", []), word="results.jsonl holds no record", also="set void")

    def test_a_results_file_with_no_ok_record_is_an_error(self):
        bad = [dict(r, status="failed") for r in self.good[:3]]
        self.refused(write_set(self.tmp.name, "allfailed", bad), word="no ok record")

    def test_one_empty_file_among_good_files_is_an_error(self):
        self.refused(write_set(self.tmp.name, "good", self.good), write_set(self.tmp.name, "hollow", []),
                     word="results.jsonl holds no record", also="set hollow")

    def test_a_line_that_is_not_json_is_an_error(self):
        text = write_set(self.tmp.name, "torn", self.good)
        with open(Path(self.tmp.name) / "torn" / "results.jsonl", "a", encoding="utf-8") as handle:
            handle.write('{"key": "half\n')
        self.refused(text, word="not JSON")

    def test_battles_without_a_role_folder_is_refused(self):
        text = write_set(self.tmp.name, "good", self.good)
        self.refused(text.split("=")[0], word="names no role folder")

    def test_a_role_folder_without_troop_roles_json_is_an_error(self):
        self.refused(write_set(self.tmp.name, "noroles", self.good, roles=False), word="troop_roles.json")

    def test_an_unknown_troop_is_an_error_that_names_it(self):
        self.refused(write_set(self.tmp.name, "good", self.good + [record("n0", "nobody_knows_me")]), word="nobody_knows_me")

    def test_no_input_at_all_is_an_error(self):
        code, text = run_cli(["--out", str(self.out)])
        self.assertEqual((code, self.out.exists()), (2, False), msg=text)

    def test_out_is_required_and_refused_inside_the_checkout(self):
        good = write_set(self.tmp.name, "good", self.good)
        code, text = run_cli(["--battles", good])
        self.assertEqual(code, 2)
        self.assertIn("--out is required", text)
        inside = FIT.REPO / "tools" / "reports" / "fit-test-never-written"
        self.addCleanup(remove_written, inside, inside.parent.exists())   # if the refusal breaks, the run must not litter the repo
        code, text = run_cli(["--battles", good, "--out", str(inside)])
        self.assertEqual(code, 2)
        self.assertIn("inside the checkout", text)
        self.assertFalse(inside.exists())

    def test_a_good_run_writes_the_four_files_and_exits_3_when_nothing_moved(self):
        code, text = self.cli(write_set(self.tmp.name, "good", self.good))
        self.assertEqual(code, 3, msg=text)
        self.assertEqual(sorted(p.name for p in self.out.iterdir()), ["fit_report.json", "fit_report.md", "proposed_constants.json",
                                                                      "units.csv"])
        proposed = json.loads((self.out / "proposed_constants.json").read_text(encoding="utf-8"))
        self.assertEqual(proposed["moved"], {})
        self.assertTrue((self.out / "fit_report.md").read_text(encoding="utf-8").splitlines()[2].startswith("No constant proposed"))
        results = Path(self.tmp.name) / "good" / "results.jsonl"
        self.assertEqual(proposed["inputs"]["sets"][0]["sha256"]["results"], hashlib.sha256(results.read_bytes()).hexdigest())

    def test_the_last_ok_record_of_a_key_counts(self):
        first, later = record("n0", "n1", a_kills=3), record("n0", "n1", a_kills=27)
        with tempfile.TemporaryDirectory() as tmp:
            battles, summary = FD.read_set(FD.parse_battles(write_set(tmp, "xs", [first, later])))
        self.assertEqual((len(battles), battles[0].facts["a_kills"], summary.duplicates, summary.ok_used), (1, 27, 1, 1))

    def test_failed_refused_and_judged_records_are_left_out_and_counted(self):
        recs = [record("n0", "n1"), record("n0", "n2", status="failed"), record("n0", "n3", status="refused"),
                record("n0", "n4", status="judged"), record("n0", "n5", status="judged")]
        with tempfile.TemporaryDirectory() as tmp:
            battles, summary = FD.read_set(FD.parse_battles(write_set(tmp, "xs", recs)))
        self.assertEqual(([b.b for b in battles], summary.records, summary.skipped), (["n1"], 5, {"failed": 1, "refused": 1, "judged": 2}))

    def test_a_record_written_b_first_is_turned_to_the_same_pair(self):
        swapped = record("n1", "n0", a_kills=20, b_kills=5, a_hits=70, b_hits=33, winner="a")
        battle = battles_of([swapped])[0]
        self.assertEqual((battle.a, battle.b, battle.facts["a_kills"], battle.facts["b_kills"], battle.facts["a_hits"],
                          battle.facts["winner"], battle.a_side), ("n0", "n1", 5, 20, 33, "b", "enemy"))
        self.assertAlmostEqual(battle.margin, 5 / 30 - 20 / 30)

    def test_excluded_troops_are_left_out_and_counted(self):
        code, text = self.cli(write_set(self.tmp.name, "good", self.good), extra=("--exclude-troops", "n0,s0"))
        self.assertEqual(code, 3, msg=text)
        report = json.loads((self.out / "fit_report.json").read_text(encoding="utf-8"))
        self.assertEqual(report["sets"][0]["excluded"], 4)   # one pair of each ring of 6 names the troop, 2 repeats each
        self.assertEqual(report["sets"][0]["ok_used"], 20)

    def test_the_meta_check_counts_a_mismatch_and_does_not_fail(self):
        meta = {"known": True, "weight": "heavy", "function": "line", "function_tier": "", "weight_tier": "", "tier": "",
                "assassin": False, "assassin_tier": "", "traits": ["might"]}
        recs = [dict(record("n0", "n1"), meta={"a": meta, "b": dict(meta, weight="light")})]
        battles = battles_of(recs)
        summary = FD.SetSummary("x", "", "")
        FD.meta_check(battles, summary, lambda troop, culture: {k: meta[k] for k in FD.META_KEYS})
        self.assertEqual((summary.meta_sides, summary.meta_equal), (2, 1))
        self.assertEqual(summary.meta_differences, [{"key": "n0|30|n1|30|r1", "troop": "n1", "fields": ["weight"]}])

    def test_each_results_file_is_resolved_under_its_own_role_folder(self):
        def build(name):
            out = cast()
            if name == "strong":
                out["n0"] = man("n0", 60.0)
            return out
        seen = {}

        def factory(folders, ids):
            seen.update(folders)
            return FM.StaticProvider(lambda set_name: build(Path(folders[set_name]).parent.name))
        recs = [record("n0", "n1"), record("n0", "n1", 2)]
        other = [record("n0", "n1", a_kills=14), record("n0", "n1", 2, a_kills=14)]   # not a copy of the first file
        one, two = write_set(self.tmp.name, "strong", recs), write_set(self.tmp.name, "plain", other)
        for first, second in (("strong", "plain"), ("plain", "strong")):
            swapped = [one.replace("strong:", f"{first}:", 1), two.replace("plain:", f"{second}:", 1)] if first != "strong" else [one, two]
            out = io.StringIO()
            with contextlib.redirect_stdout(out):
                code = FIT.main(["--battles", swapped[0], "--battles", swapped[1], "--out", str(self.out), "--bootstrap", "20"],
                                provider_factory=factory)
            self.assertEqual(code, 3, msg=out.getvalue())
            units = {r.split(",")[0]: r for r in (self.out / "units.csv").read_text(encoding="utf-8").splitlines()[1:]}
            header = (self.out / "units.csv").read_text(encoding="utf-8").splitlines()[0].split(",")
            damage = {name: float(line.split(",")[header.index("a_model_damage_per_blow")]) for name, line in units.items()}
            # the set whose role folder is "strong" has the 60 magnitude sword (61.2 a blow), whatever the set is called
            self.assertEqual((damage[first], damage[second]), (61.2, 30.6))


class BlockTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name) / "results"
        self.block = self.root / "01_shipped"
        roles = self.block / "moduledata" / "troop_roles"
        roles.mkdir(parents=True)
        sums = []
        for name in FD.ROLE_FILES:
            (roles / name).write_text('{"n": "%s"}' % name, encoding="utf-8")
            sums.append(f"{hashlib.sha256((roles / name).read_bytes()).hexdigest()} *{name}")
        (self.block / "data.sha256").write_text("\n".join(sums) + "\n", encoding="utf-8")
        # the line format of the night script: date, time, word, a count, the run folder
        (self.block / "load_check.txt").write_text("2026-12-01 21:03:31 clean 0 runs/x_30_y_30_r1/20261201-210128\n",
                                                   encoding="utf-8")
        (self.block / "results.jsonl").write_text(json.dumps(record("n0", "n1")) + "\n", encoding="utf-8")

    def refused(self, word):
        with self.assertRaises(FD.InputError) as caught:
            FD.block_sets(self.root)
        self.assertIn("01_shipped", str(caught.exception))
        self.assertIn(word, str(caught.exception))

    def test_a_clean_block_is_read_with_its_own_role_folder(self):
        sets, waiting = FD.block_sets(self.root)
        self.assertEqual([(s.name, s.roledir) for s in sets], [("01_shipped", self.block / "moduledata")])
        self.assertEqual(waiting, [])

    def test_a_block_with_no_results_file_yet_is_named_and_not_read(self):
        (self.root / "02_running" / "moduledata").mkdir(parents=True)
        sets, waiting = FD.block_sets(self.root)
        self.assertEqual(([s.name for s in sets], waiting), (["01_shipped"], ["02_running"]))

    def test_a_block_with_a_suspect_file_is_refused(self):
        (self.block / "SUSPECT.txt").write_text("changed", encoding="utf-8")
        self.refused("SUSPECT")

    def test_a_block_whose_load_check_is_not_clean_is_refused(self):
        for text in ("2026-12-01 21:03:31 dirty 2 path\n", "2026-12-01 21:03:31 nolog\n", "",
                     "2026-12-01 21:03:31 clean 0 path\n2026-12-01 22:00:00 dirty 1 path\n"):
            (self.block / "load_check.txt").write_text(text, encoding="utf-8")
            self.refused("load_check")
        (self.block / "load_check.txt").unlink()
        self.refused("load_check")

    def test_a_data_sha256_that_starts_with_a_byte_order_mark_is_read(self):
        path = self.block / "data.sha256"
        path.write_bytes(b"\xef\xbb\xbf" + path.read_bytes())
        sets, _ = FD.block_sets(self.root)
        self.assertEqual([s.name for s in sets], ["01_shipped"])

    def test_a_block_whose_role_file_hash_differs_is_refused(self):
        (self.block / "moduledata" / "troop_roles" / "troop_roles.json").write_text('{"n": "edited"}', encoding="utf-8")
        self.refused("data.sha256")

    def test_a_block_whose_generated_file_hash_differs_is_refused(self):
        (self.block / "moduledata" / "troop_roles" / "troop_roles_generated.json").write_text('{"n": "edited"}', encoding="utf-8")
        self.refused("troop_roles_generated.json does not match data.sha256")

    def test_a_block_with_only_the_generated_file_missing_is_refused(self):
        (self.block / "moduledata" / "troop_roles" / "troop_roles_generated.json").unlink()
        self.refused("troop_roles_generated.json does not match data.sha256")

    def test_a_blocks_root_with_no_block_folder_is_refused(self):
        shutil.rmtree(self.block)
        with self.assertRaises(FD.InputError) as caught:
            FD.block_sets(self.root)
        self.assertIn("holds no block folder", str(caught.exception))

    def test_a_block_without_moduledata_is_refused(self):
        for name in FD.ROLE_FILES:
            (self.block / "moduledata" / "troop_roles" / name).unlink()
        (self.block / "moduledata" / "troop_roles").rmdir()
        self.refused("moduledata")

    def test_a_refused_block_is_exit_2_from_the_command_line(self):
        (self.block / "SUSPECT.txt").write_text("changed", encoding="utf-8")
        out = Path(self.tmp.name) / "out"
        code, text = run_cli(["--blocks-root", str(self.root), "--out", str(out)])
        self.assertEqual((code, out.exists()), (2, False), msg=text)


class MeasureTests(unittest.TestCase):
    def cells(self, records, settings=QUICK):
        battles = battles_of(records)
        twins = FM.Twins(PROVIDER, CUSTOM, [s.key for s in FD.sides(battles)], [(b.set, b.a, b.b) for b in battles])
        return S.build_cells(battles, twins.exchanges(), twins.described(), settings)

    def test_a_hand_record_gives_each_measure_its_ratio(self):
        # n0 against n1, no shot: 40 blocked of 100 blows is 0.4; 2400 damage over 60 landed blows is 40 a blow.
        cells, _ = self.cells([record("n0", "n1")])
        self.assertEqual({c.key[1]: c.y for c in cells["parry"]}, {"n0": 0.4, "n1": 0.4})
        self.assertEqual({c.key[1]: c.y for c in cells["damage"]}, {"n0": 40.0, "n1": 40.0})
        # s0 against s1 with a shield in every hand reads the shield share, not the parry.
        cells, _ = self.cells([record("s0", "s1", a_blocked=20, a_hits=80)])
        self.assertEqual(sorted(cells), ["damage", "shield"])
        self.assertEqual({c.key[1]: c.y for c in cells["shield"]}, {"s0": 0.2, "s1": 0.4})
        # b0 against b1: 120 hits of 300 shots is 0.4 a shot, a cone no wider than a man.
        cells, _ = self.cells([record("b0", "b1", a_shots=300, a_mhits=120, b_shots=200, b_mhits=50)])
        self.assertEqual({c.key[1]: c.y for c in cells["aim"]}, {"b0": 0.4, "b1": 0.25})
        # n0 against the rider r0: 30 blows on the animal and 60 on the man is a third.
        cells, _ = self.cells([record("n0", "r0", a_mount_hits=30)])
        self.assertAlmostEqual(next(c.y for c in cells["mount"] if c.key[1] == "n0"), 1 / 3)

    def test_repeats_are_averaged_into_one_cell(self):
        cells, _ = self.cells([record("n0", "n1", 1, a_blocked=40, a_hits=60), record("n0", "n1", 2, a_blocked=10, a_hits=90)])
        cell = next(c for c in cells["parry"] if c.key[1] == "n0")
        self.assertEqual((cell.y, cell.battles, cell.den, cell.values), (0.25, 2, 100.0, (0.4, 0.1)))

    def test_a_side_under_the_blow_floor_is_left_out(self):
        cells, dropped = self.cells([record("n0", "n1", a_blocked=19, a_hits=30)])
        self.assertEqual([c.key[1] for c in cells["parry"]], ["n1"])
        self.assertEqual(dropped, {"foot melee side under 50 blows": 1})
        cells, dropped = self.cells([record("n0", "n1", a_blocked=20, a_hits=30)])
        self.assertEqual(len(cells["parry"]), 2)

    def test_a_melee_side_that_threw_is_left_out_of_the_melee_measures(self):
        cells, dropped = self.cells([record("n0", "n1", a_shots=4)])
        self.assertEqual(cells, {})
        self.assertEqual(dropped, {"foot melee side in a battle where a side shot or threw": 2})

    def test_a_shooting_side_under_the_shot_floor_is_left_out(self):
        cells, dropped = self.cells([record("b0", "b1", a_shots=99, a_mhits=30, b_shots=100, b_mhits=30)])
        self.assertEqual(([c.key[1] for c in cells["aim"]], dropped), (["b1"], {"shooting side under 100 shots": 1}))

    def test_a_thrower_is_foot_and_never_an_aim_cell(self):
        def build(_):
            return dict(cast(), j0=man("j0", missile="javelin"))
        thrower = FM.describe(build("x")["j0"])
        self.assertEqual((thrower["kind"], thrower["thrower"]), ("foot", True))
        battles = battles_of([record("j0", "n1", a_shots=120, a_mhits=20)])
        twins = FM.Twins(FM.StaticProvider(build), CUSTOM, [s.key for s in FD.sides(battles)], [("synth", "j0", "n1")])
        cells, _ = S.build_cells(battles, twins.exchanges(), twins.described(), QUICK)
        self.assertEqual(cells, {})

    def test_a_wide_cone_is_never_pooled_with_the_capped_cells(self):
        def build(_):
            return dict(cast(), w0=man("w0", missile="bow", spread=0.02))   # 0.02 x 60 m = 1.2 m, wider than 0.35
        battles = battles_of([record("b1", "w0", a_shots=300, a_mhits=90, b_shots=300, b_mhits=30)])
        twins = FM.Twins(FM.StaticProvider(build), CUSTOM, [s.key for s in FD.sides(battles)], [("synth", "b1", "w0")])
        cells, _ = S.build_cells(battles, twins.exchanges(), twins.described(), QUICK)
        self.assertEqual(([c.key[1] for c in cells["aim"]], [c.key[1] for c in cells["aim_wide"]]), (["b1"], ["w0"]))

    def test_the_blocked_count_never_enters_the_missile_shield_reading(self):
        # A shooting side's blocked blows are mostly its own melee blows on shields: 254 blocked of 229 shots was seen.
        pairs = cross("b", "s", 6) + cross("b", "n", 6)
        plain = FM.synthesise(PROVIDER, CUSTOM, pairs, TRUTH)
        loud = json.loads(json.dumps(plain))
        for rec in loud:
            rec["facts"]["a_blocked"] = rec["facts"]["a_shots"] + 25
        a, b = fit(plain), fit(loud)
        self.assertAlmostEqual(row(a, "MISSILE_SHIELD_BLOCK_SHARE")["fitted"], 0.353, delta=0.005)
        self.assertEqual(row(a, "MISSILE_SHIELD_BLOCK_SHARE")["fitted"], row(b, "MISSILE_SHIELD_BLOCK_SHARE")["fitted"])

    def test_a_victim_with_missile_ward_is_left_out_of_the_missile_shield_reading(self):
        def build(_):
            return dict(cast(), s0=man("s0", shield=1e6, traits={"missileWard": {"chance": 0.3}}))
        battles = battles_of(FM.synthesise(FM.StaticProvider(build), CUSTOM, [("b0", "s0"), ("b0", "s1")], {}))
        twins = FM.Twins(FM.StaticProvider(build), CUSTOM, [s.key for s in FD.sides(battles)], [(b.set, b.a, b.b) for b in battles])
        cells, dropped = S.build_cells(battles, twins.exchanges(), twins.described(), QUICK)
        self.assertEqual([c.key[2] for c in cells["ms_shield"]], ["s1"])
        self.assertEqual(dropped["shooting side at a shield with missileWard"], 2)

    def test_a_mirror_battle_is_one_battle_and_not_two(self):
        cells, _ = self.cells([record("n0", "n0")])
        cell = cells["parry"][0]
        self.assertEqual((len(cells["parry"]), cell.battles, len(cell.values)), (1, 1, 1))
        self.assertEqual((cell.y, cell.den), (0.4, 200.0))   # both sides' blows pooled: 80 blocked of 200
        cells, _ = self.cells([record("n0", "n0", 1), record("n0", "n0", 2, a_blocked=10, a_hits=90, b_blocked=10, b_hits=90)])
        cell = cells["parry"][0]
        self.assertEqual((cell.battles, len(cell.values)), (2, 2))
        self.assertEqual(cell.values, (0.4, 0.1))
        self.assertEqual(cell.limit_battles, 0)
        limit, _ = self.cells([record("n0", "n0", ended="limit", winner="none")])
        self.assertEqual(limit["parry"][0].limit_battles, 1)

    def test_a_victim_with_a_shield_in_some_loadouts_is_a_stand_in_cell(self):
        provider = FM.StaticProvider(lambda _: dict(cast(), p0=partial_man("p0")))
        battles = battles_of([record("n0", "p0")])
        twins = FM.Twins(provider, CUSTOM, [s.key for s in FD.sides(battles)], [(b.set, b.a, b.b) for b in battles])
        cells, _ = S.build_cells(battles, twins.exchanges(), twins.described(), QUICK)
        self.assertEqual([c.key[1:] for c in cells["stand_in"]], [("n0", "p0")])     # n0 strikes a part-shielded man
        self.assertEqual([c.key[1:] for c in cells["parry"]], [("p0", "n0")])        # p0 strikes a man with no shield
        self.assertNotIn("shield", cells)

    def test_a_shooter_with_loadouts_inside_and_outside_the_cone_is_left_out_of_the_aim_cells(self):
        provider = FM.StaticProvider(lambda _: dict(cast(), m0=mixed_cone_man("m0")))
        battles = battles_of([record("m0", "n1", a_shots=300, a_mhits=90)])
        twins = FM.Twins(provider, CUSTOM, [s.key for s in FD.sides(battles)], [(b.set, b.a, b.b) for b in battles])
        cells, dropped = S.build_cells(battles, twins.exchanges(), twins.described(), QUICK)
        self.assertEqual(dropped["shooting side whose loadouts are part inside and part outside the spread cone"], 1)
        self.assertNotIn("aim", cells)
        self.assertNotIn("aim_wide", cells)

    def test_the_killing_blow_cut(self):
        # health 100, 40 a blow: 3 blows a kill. 3 kills in 9 landed blows: (3 x 100 + (9 - 9) x 40) / 9 = 33.33.
        self.assertAlmostEqual(FM.cut_damage(40.0, 100.0, 3, 9), 33.3333333, places=6)
        # 3 kills in 12 blows: (300 + 3 x 40) / 12 = 35; no kill: the full 40; never under 100 / 3 or over 40.
        self.assertAlmostEqual(FM.cut_damage(40.0, 100.0, 3, 12), 35.0)
        self.assertEqual(FM.cut_damage(40.0, 100.0, 0, 9), 40.0)
        self.assertAlmostEqual(FM.cut_damage(40.0, 100.0, 9, 9), 100.0 / 3.0)

    def test_the_parry_term_counts_the_blows_at_no_shield(self):
        swing = E.Strike("swing", "Cut", 40.0, 1.0, "OneHandedSword")
        att = man("a")
        self.assertAlmostEqual(FM.blocked_twin(F.exchange(att, man("v"), CUSTOM), 0.2), 0.2)
        probe = man("p", shield=1e6)
        per = F._blow(att, swing, 40.0, probe, probe.loadouts[0], CUSTOM).shield
        # test_exchange_counts_the_blows_after_a_shield_breaks: 0.4 blocked, then 2 bare blows of 3: (0.4 + 0.2 x 2) / 3.
        self.assertAlmostEqual(FM.blocked_twin(F.exchange(att, man("v", shield=0.4 * per), CUSTOM), 0.2), 0.8 / 3.0)

    def test_the_shot_twin_takes_the_shield_block_off_the_hit_chance(self):
        x = F.exchange(man("b", missile="bow"), man("s", shield=1e6), CUSTOM)
        self.assertAlmostEqual(FM.shot_twin(x), 0.6 * (1.0 - 0.5))
        self.assertAlmostEqual(FM.shot_twin(F.exchange(man("b", missile="bow"), man("n"), CUSTOM)), 0.6)

    def test_share_noise_from_the_readers_is_relative(self):
        self.assertAlmostEqual(FD.absolute_sd(0.3, 0.244), 0.0732)
        self.assertAlmostEqual(FD.one_battle_sd([(0.4, 0.2), (0.3, 0.3), (0.5, 0.1)]), 0.2 / math.sqrt(2.0))
        cells = [S.Cell("parry", ("x", "a", "b"), ("a", "b"), "k", "foot", 30.0, 100.0, 2, values=(0.3, 0.3))]
        noise = S.measure_noise("parry", cells, QUICK)
        self.assertAlmostEqual(noise["one_battle_sd"], 0.0732)
        self.assertAlmostEqual(noise["cell_sd"], 0.0732 / math.sqrt(2.0))
        self.assertIn("readers", noise["source"])

    def test_kinds_come_from_the_fighters(self):
        people = cast()
        d = {k: FM.describe(people[k]) for k in ("n0", "s0", "b0", "r0")}
        self.assertEqual([d[k]["kind"] for k in ("n0", "s0", "b0", "r0")], ["foot", "foot", "shooter", "rider"])
        self.assertEqual(FM.matchup(d["n0"], d["n0"]), ("no shield v no shield", FM.FOOT_MELEE))
        self.assertEqual(FM.matchup(d["n0"], d["s0"]), ("shield v no shield", FM.FOOT_MELEE))
        self.assertEqual(FM.matchup(d["s0"], d["s0"]), ("shield v shield", FM.FOOT_MELEE))
        self.assertEqual(FM.matchup(d["s0"], d["b0"]), ("shooters v shield foot", FM.SHOOTS))
        self.assertEqual(FM.matchup(d["b0"], d["n0"]), ("shooters v no-shield foot", FM.SHOOTS))
        self.assertEqual(FM.matchup(d["b0"], d["b0"]), ("shooters v shooters", FM.SHOOTS))
        self.assertEqual(FM.matchup(d["r0"], d["b0"]), ("riders", None))
        self.assertEqual(FM.matchup(d["r0"], FM.describe(man("m", function="machinery"))), ("machines", None))


class MappingTests(unittest.TestCase):
    def test_the_mapping_saturates_and_is_antisymmetric(self):
        self.assertEqual(FM.predicted_margin(0.7, 0.0, 30, 30), 0.0)
        self.assertAlmostEqual(FM.predicted_margin(0.7, 1.0, 30, 30), 0.6043677771)
        self.assertAlmostEqual(FM.predicted_margin(0.7, -1.0, 30, 30), -0.6043677771)
        self.assertAlmostEqual(FM.predicted_margin(5.0, 4.0, 30, 30), 1.0)
        # a 30 against 20 mirror: log2(1.5) = 0.5849625; tanh(0.7 x 0.5849625) and tanh(0.7 x 2 x 0.5849625)
        self.assertAlmostEqual(FM.predicted_margin(0.7, 0.0, 30, 20, 1.0), 0.3880258, places=6)
        self.assertAlmostEqual(FM.predicted_margin(0.7, 0.0, 30, 20, 2.0), 0.6744966, places=6)
        self.assertAlmostEqual(FM.predicted_margin(0.7, 0.0, 20, 30, 2.0), -0.6744966, places=6)

    def test_the_before_arm_uses_default_constants(self):
        people = cast()
        twins = FM.Twins(PROVIDER, CUSTOM, [], [("x", "n0", "s3")])
        duel = F.duel(people["n0"], people["s3"], CUSTOM)
        self.assertAlmostEqual(twins.margins()[("x", "n0", "s3")][0], math.log2(duel.b_time / duel.a_time))
        self.assertNotEqual(twins.margins(SHIELD_BLOCK_SHARE=0.8)[("x", "n0", "s3")][0], twins.margins()[("x", "n0", "s3")][0])

    def test_a_known_slope_comes_back_from_noise_free_battles(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, ring("n", 8) + ring("s", 8) + ring("b", 8), {}, slope=0.8))
        slopes = report["outcome"]["arms"]["before"]["slopes"]
        for family in ("foot melee", "a side shoots", "pooled"):
            self.assertAlmostEqual(slopes[family]["slope"], 0.8, delta=0.005, msg=family)
        headline = report["outcome"]["rows"][0]
        self.assertLess(headline["arms"]["before"]["held_out"]["rmse_men"], 0.1)
        self.assertGreater(headline["arms"]["no model"]["held_out"]["rmse_men"], 1.0)

    def test_a_limit_battle_is_out_of_the_slope_fit_and_in_its_own_row(self):
        recs = FM.synthesise(PROVIDER, CUSTOM, ring("n", 8), {}, slope=0.8)
        for rec in recs:
            if rec["a"] == "n0":
                rec["facts"].update(ended="limit", winner="none", a_kills=0, b_kills=0)
        report = fit(recs)
        self.assertAlmostEqual(report["outcome"]["arms"]["before"]["slopes"]["pooled"]["slope"], 0.8, delta=0.005)
        self.assertEqual(report["outcome"]["rows"][0]["pairs"], 7)
        limit = next(r for r in report["outcome"]["other_rows"] if "limit" in r["kind"])
        self.assertEqual((limit["pairs"], limit["battles"]), (1, 2))

    def test_rider_and_machine_units_are_out_of_the_slope_fit(self):
        def build(_):
            return dict(cast(), m0=man("m0", function="machinery"))
        provider = FM.StaticProvider(build)
        recs = FM.synthesise(provider, CUSTOM, ring("n", 8), {}, slope=0.8)
        odd = FM.synthesise(provider, CUSTOM, cross("n", "r", 4) + [("m0", "n1")], {}, slope=0.1)
        report = fit(recs + odd, provider=provider)
        self.assertAlmostEqual(report["outcome"]["arms"]["before"]["slopes"]["pooled"]["slope"], 0.8, delta=0.005)
        self.assertEqual(report["outcome"]["rows"][0]["pairs"], 8)
        self.assertEqual({r["kind"]: r["pairs"] for r in report["outcome"]["other_rows"]}, {"riders": 4, "machines": 1})

    def test_unequal_counts_take_no_assumed_exponent(self):
        recs = FM.synthesise(PROVIDER, CUSTOM, ring("n", 8) + [("n0", 30, "n0", 20)], {}, slope=0.8, lam=1.5)
        report = fit(recs)
        self.assertEqual(report["outcome"]["count_exponent"]["value"], None)
        self.assertIn("NO DATA (1 of 6", report["outcome"]["count_exponent"]["verdict"])
        self.assertEqual(report["outcome"]["rows"][0]["pairs"], 8)
        self.assertEqual([r["kind"] for r in report["outcome"]["other_rows"]],
                         ["unequal counts, count exponent 1", "unequal counts, count exponent 2"])

    def test_six_mirrors_give_the_count_exponent(self):
        mirrors = [(f"n{k}", 30, f"n{k}", 20) for k in range(6)]
        report = fit(FM.synthesise(PROVIDER, CUSTOM, ring("n", 8) + mirrors, {}, slope=0.8, lam=1.5))
        self.assertAlmostEqual(report["outcome"]["count_exponent"]["value"], 1.5, delta=0.01)

    def test_the_side_term_is_half_the_mean_difference_between_the_sides(self):
        recs = [record("n0", "n1", 1, a_kills=20, b_kills=10), record("n0", "n1", 2, a_kills=14, b_kills=10)]
        battles = battles_of(recs)
        terms = FD.side_terms(battles, 1)
        self.assertAlmostEqual(terms["synth"], (10 / 30 - 4 / 30) / 2.0)
        self.assertAlmostEqual(FD.adjusted_margin(battles[0], terms), FD.adjusted_margin(battles[1], terms))

    def test_the_outcome_table_says_not_distinguishable_for_a_difference_inside_its_interval(self):
        rng = random.Random(3)
        pairs = [(f"a{k}", f"b{k}") for k in range(12)]
        before = {p: [rng.gauss(0.0, 0.3)] for p in pairs}
        wobble = {p: [e + rng.gauss(0.0, 0.05)] for p, (e,) in before.items()}
        self.assertEqual(S.paired_difference(before, wobble, QUICK)["word"], "not distinguishable")
        self.assertEqual(S.paired_difference(before, {p: [e * 0.2] for p, (e,) in before.items()}, QUICK)["word"], "better")
        self.assertEqual(S.paired_difference(before, {p: [e * 3.0] for p, (e,) in before.items()}, QUICK)["word"], "worse")
        self.assertEqual(S.paired_difference({pairs[0]: [0.1]}, {pairs[0]: [0.0]}, QUICK)["word"], "too few pairs to judge")


class SplitTests(unittest.TestCase):
    def test_the_split_keeps_a_pair_together(self):
        self.assertEqual(FD.fold_of(("n0", "n1"), 1678, 5), FD.fold_of(("n1", "n0"), 1678, 5))
        recs = FM.synthesise(PROVIDER, CUSTOM, ring("n", 8), {}, parry=0.2)
        turned = [dict(record("n1", "n0", r), facts=dict(record("n1", "n0", r)["facts"])) for r in (1, 2)]
        battles = battles_of(recs, "one") + battles_of(recs, "two") + battles_of(turned, "three")
        twins = FM.Twins(PROVIDER, CUSTOM, [s.key for s in FD.sides(battles)], [(b.set, b.a, b.b) for b in battles])
        cells, _ = S.build_cells(battles, twins.exchanges(), twins.described(), QUICK)
        d = S.build_directs(cells, S.build_tables(twins, cells, QUICK), QUICK)[0]
        self.assertEqual(len(d.clusters()), 8)
        held = d.pairs_of({("n0", "n1")})
        self.assertEqual(held, {("n0", "n1")})
        left = {c.key[0] for c in d.cells if c.pair in held}
        self.assertEqual(left, {"one", "two", "three"})
        self.assertEqual([p for p in d.points(0.2, {}, skip=held, detail=True) if p[2].pair == ("n0", "n1")], [])

    def test_fold_assignment_does_not_change_when_battles_are_added(self):
        pairs = [(f"t{k}", f"u{k}") for k in range(20)]
        early = FD.fold_map(pairs, 1678, 5, 15)
        late = FD.fold_map(pairs + [(f"v{k}", f"w{k}") for k in range(30)], 1678, 5, 15)
        self.assertEqual({p: late[p] for p in pairs}, early)
        self.assertEqual(set(early.values()), {0, 1, 2, 3, 4})
        self.assertNotEqual(FD.fold_map(pairs, 7, 5, 15), early)

    def test_few_pairs_are_held_out_one_at_a_time(self):
        pairs = [(f"t{k}", f"u{k}") for k in range(14)]
        self.assertEqual(sorted(FD.fold_map(pairs, 1678, 5, 15).values()), list(range(14)))
        self.assertEqual(len(set(FD.fold_map(pairs + [("z", "z")], 1678, 5, 15).values())), 5)

    def test_a_fold_fit_is_not_held_to_the_pair_floor(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, ring("b", 6), {"AI_AIM_SHARE": 0.437}))
        aim = row(report, "AI_AIM_SHARE")
        self.assertEqual((aim["informing"], len(aim["fold_estimates"])), (6, 6))   # six fits on five pairs each
        self.assertEqual(report["measures"]["aim"]["hold_out_rule"], "leave one pair out")

    def test_a_held_out_set_is_never_fitted(self):
        train = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6) + ring("s", 6) + ring("b", 6), TRUTH, parry=0.2)
        test = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6, 3) + ring("b", 6, 3), TRUTH, parry=0.2, seed=5)
        other = json.loads(json.dumps(test))
        for rec in other:
            rec["facts"].update(a_blocked=rec["facts"]["a_blocked"] * 0.3, a_mhits=rec["facts"]["a_mhits"] * 0.2, a_kills=1.0)
        a, b = fit({"train": train, "night": test}, held=["night"]), fit({"train": train, "night": other}, held=["night"])
        for name in ("PARRY_SHARE", "SHIELD_BLOCK_SHARE", "AI_AIM_SHARE"):
            self.assertEqual((row(a, name)["fitted"], row(a, name)["interval"]), (row(b, name)["fitted"], row(b, name)["interval"]))
        self.assertEqual(a["outcome"]["arms"], b["outcome"]["arms"])
        self.assertEqual(a["counts"]["battles_fitted"], len(train))
        held_a = next(r for r in a["measures"]["parry"]["errors"] if r["kind"] == S.HELD_NEW)
        held_b = next(r for r in b["measures"]["parry"]["errors"] if r["kind"] == S.HELD_NEW)
        self.assertLess(held_a["fitted_out_of_fold"], 0.001)
        self.assertGreater(held_b["fitted_out_of_fold"], 0.05)
        self.assertTrue(any(r["kind"].startswith("held-out sets") for r in a["outcome"]["other_rows"]))
        alone = fit({"train": train})
        self.assertEqual(row(alone, "AI_AIM_SHARE")["fitted"], row(a, "AI_AIM_SHARE")["fitted"])


class SearchTests(unittest.TestCase):
    def test_the_search_finds_a_value_off_the_grid(self):
        got = S.robust_min(lambda t: [(t - 0.3137, 1.0), (t - 0.3137, 2.0)], (0.05, 0.90), QUICK)
        self.assertAlmostEqual(got.theta, 0.3137, delta=0.001)
        self.assertEqual(len(got.profile), 41)
        self.assertIsNone(S.robust_min(lambda t: [], (0.0, 1.0), QUICK))

    def test_one_wild_cell_does_not_steer_the_value(self):
        cells = [(0.30, 1.0)] * 9 + [(0.90, 1.0)]
        got = S.robust_min(lambda t: [(y - t, w) for y, w in cells], (0.0, 1.0), QUICK)
        self.assertAlmostEqual(got.theta, 0.30, delta=0.002)   # the mean would be 0.36

    def test_the_weighted_median_and_the_percentile(self):
        self.assertEqual(S.weighted_median([1.0, 2.0, 10.0], [1.0, 1.0, 5.0]), 10.0)
        self.assertEqual(S.percentile([1.0, 2.0, 3.0, 4.0, 5.0], 50.0), 3.0)
        self.assertAlmostEqual(S.percentile([0.0, 10.0], 5.0), 0.5)


class RecoveryTests(unittest.TestCase):
    def test_noise_free_synthetic_battles_give_the_constants_back(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, full_pairs(), TRUTH, parry=0.207))
        self.assertAlmostEqual(row(report, "PARRY_SHARE")["fitted"], 0.207, delta=0.005)
        for name, value in TRUTH.items():
            self.assertAlmostEqual(row(report, name)["fitted"], value, delta=0.005, msg=name)
        self.assertEqual(sorted(report["moved"]), ["AI_AIM_SHARE", "MISSILE_SHIELD_BLOCK_SHARE"])
        self.assertAlmostEqual(report["moved"]["AI_AIM_SHARE"], 0.437, delta=0.005)
        # the after arm really runs the moved constants: its calls, its shooter units and its error differ from the before arm
        self.assertEqual(report["outcome"]["arms"]["after"]["constants"], report["moved"])
        shooters = [u for u in report["units"] if u["a_class"].startswith("shooter")]
        self.assertTrue(shooters)
        self.assertTrue(any(abs(u["log2_after"] - u["log2_before"]) > 1e-6 for u in shooters))
        arms = report["outcome"]["rows"][0]["arms"]
        self.assertLess(arms["after"]["in_sample"]["rmse_men"], arms["before"]["in_sample"]["rmse_men"])

    def test_noise_free_damage_gives_the_progress_grid_value_back(self):
        def build(_):
            return {f"n{k}": man(f"n{k}", E.mission_thrust_magnitude(150 + 10 * k, 2.0)) for k in range(12)}
        provider = FM.StaticProvider(build)
        truth = S.grid_of(S.PROGRESS.bounds, 41)[26]
        report = fit(FM.synthesise(provider, CUSTOM, ring("n", 8), {"PROGRESS_EFFECT": truth}), provider=provider)
        damage = report["diagnostics"]["damage_per_landed_blow"]
        self.assertAlmostEqual(damage["grid_minimum_uncut"], truth)
        self.assertLess(damage["at_default"]["uncut_mean_log"], -0.05)
        self.assertEqual(row(report, "PROGRESS_EFFECT")["verdict"], "CONFOUNDED")
        self.assertNotIn("PROGRESS_EFFECT", report["moved"])

    def test_synthetic_battles_with_the_readers_noise_give_the_constants_back(self):
        # One-battle noise at the readers' levels. Each tolerance is one and a half times the largest departure of a 20 seed
        # run of this generator (seeds 100 to 119, 2026-12-01: parry 0.022, shield 0.016, aim 0.020, missile shield 0.086,
        # animal 0.042), rounded up to 0.005. The doc quotes the run.
        noise = {"damage": 0.09, "blocked": 0.22, "shots": 0.19, "animal": 0.22, "margin": 0.241}
        tolerance = {"PARRY_SHARE": 0.035, "SHIELD_BLOCK_SHARE": 0.025, "AI_AIM_SHARE": 0.030, "MISSILE_SHIELD_BLOCK_SHARE": 0.130,
                     "MOUNT_HIT_SHARE": 0.065}
        truth = dict(TRUTH, PARRY_SHARE=0.207)
        for seed in (1, 2, 3):
            report = fit(FM.synthesise(PROVIDER, CUSTOM, full_pairs(), TRUTH, parry=0.207, noise=noise, seed=seed))
            for name, value in truth.items():
                self.assertAlmostEqual(row(report, name)["fitted"], value, delta=tolerance[name], msg=f"{name} seed {seed}")

    def test_the_shield_share_does_not_absorb_the_parry(self):
        # Shields that break after a blow or two: the rest of the blows land on a man with no shield, who parries. The
        # truth is a grid value: between grid points the twin of a breaking shield is interpolated, and it is a step function.
        probe = man("p", shield=1e6)
        per = F._blow(man("a"), sword(), 40.0, probe, probe.loadouts[0], CUSTOM).shield
        truth = S.grid_of((0.05, 0.90), 41)[16]
        self.assertAlmostEqual(truth, 0.39)

        def build(_):
            out = {f"n{k}": man(f"n{k}", 30.0 + 3 * k) for k in range(12)}
            out.update({f"s{k}": man(f"s{k}", 28.0 + 4 * k, shield=0.5 * per) for k in range(12)})
            return out
        provider = FM.StaticProvider(build)
        shields = FM.synthesise(provider, CUSTOM, ring("s", 8) + ring("s", 8, 3), {"SHIELD_BLOCK_SHARE": truth}, parry=0.20)
        bare = FM.synthesise(provider, CUSTOM, ring("n", 8), {"SHIELD_BLOCK_SHARE": truth}, parry=0.20)
        with_parry = fit(shields + bare, provider=provider)
        self.assertAlmostEqual(row(with_parry, "PARRY_SHARE")["fitted"], 0.20, delta=0.005)
        self.assertAlmostEqual(row(with_parry, "SHIELD_BLOCK_SHARE")["fitted"], truth, delta=0.005)
        without = fit(shields, provider=provider)      # no cell reads the parry: the term is 0, as in today's calculator
        self.assertIsNone(row(without, "PARRY_SHARE")["fitted"])
        self.assertGreater(row(without, "SHIELD_BLOCK_SHARE")["fitted"], truth + 0.05)

    def test_the_interval_holds_the_truth_at_the_pair_floor_in_most_seeds(self):
        """Ten pairs a kind (the floor), the readers' noise, and a spread between sides of 0.2 of the share. 40 seeds. A
        correct 90 percent interval holds the truth in C of 40 seeds with C binomial (40, 0.90), so the floor of 32 fails a
        correct method with P(C <= 31) = 0.0155. The old floor of 26 passed a method whose true coverage is 65 percent in 57
        percent of runs."""
        pairs = ring("n", 10) + ring("s", 10)
        noise, spread = {"blocked": 0.22, "margin": 0.241}, {"blocked": 0.2}
        inside = {"PARRY_SHARE": 0, "SHIELD_BLOCK_SHARE": 0}
        truth = {"PARRY_SHARE": 0.24, "SHIELD_BLOCK_SHARE": 0.44}
        for seed in range(40):
            recs = FM.synthesise(PROVIDER, CUSTOM, pairs, {"SHIELD_BLOCK_SHARE": 0.44}, parry=0.24, noise=noise,
                                 pair_spread=spread, seed=seed)
            report = fit(recs, S.Settings(bootstrap=20))
            for name in inside:
                low, high = row(report, name)["interval"]
                inside[name] += low <= truth[name] <= high
        for name, count in inside.items():
            self.assertGreaterEqual(count, 32, msg=f"{name}: the interval held the truth in {count} of 40 seeds")

    def moved_in_40_seeds(self, spread):
        """Seeds of 40 on which any constant moved, on battles made at the default constants."""
        pairs = ring("b", 10) + cross("b", "s", 10) + cross("b", "n", 10, 1)
        noise = {"shots": 0.19, "margin": 0.241}
        moved = 0
        for seed in range(40):
            report = fit(FM.synthesise(PROVIDER, CUSTOM, pairs, {}, noise=noise, pair_spread=spread, seed=seed),
                         S.Settings(bootstrap=20))
            moved += bool(report["moved"])
        return moved

    def test_data_at_the_default_constants_moves_nothing_in_most_seeds(self):
        """Battles made at the default constants. AI_AIM_SHARE reads 20 pairs here and MISSILE_SHIELD_BLOCK_SHARE reads 10
        shooter troops. A seed counts when any constant of the family of movable constants moves, so M is a family-wise count
        of false moves, not the rate of one constant. A method whose family-wise false move rate is 10 percent moves M of 40
        seeds with M binomial (40, 0.10), so the ceiling of 8 fails it with P(M >= 9) = 0.0155. The old ceiling of 12 passed a
        method with a true rate of 20 percent in 96 percent of runs."""
        moved = self.moved_in_40_seeds({"shots": 0.15})
        self.assertLessEqual(moved, 8, msg=f"a constant moved on default data in {moved} of 40 seeds")

    def test_data_at_the_default_constants_moves_nothing_in_most_seeds_when_the_pairs_do_not_differ(self):
        """The same 40 seeds and the same ceiling of 8, with no spread between the pairs' own departures from the model: the
        sampling noise alone must not move a constant either."""
        moved = self.moved_in_40_seeds(None)
        self.assertLessEqual(moved, 8, msg=f"a constant moved on default data with no pair spread in {moved} of 40 seeds")


class VerdictTests(unittest.TestCase):
    def test_every_native_constant_has_one_verdict(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, ring("n", 6), {}, parry=0.2))
        names = [r["name"] for r in report["constants"]]
        self.assertEqual(names, list(ALL_CONSTANTS))
        self.assertEqual(names, [n for n, _, _ in C.ASSUMPTIONS], "a new constant needs its verdict row and this list")
        for r in report["constants"]:
            self.assertTrue(r["verdict"] and r["reason"], msg=r["name"])
        words = {r["name"]: r["verdict"] for r in report["constants"]}
        self.assertEqual((words["HIT_WEIGHTS"], words["ENGAGE_RANGE_M"], words["CHARGE_DOT"], words["TOP_PER_FUNCTION"]),
                         ("CONFOUNDED", "NO DIRECT MEASURE", "EXCLUDED", "EXCLUDED"))
        self.assertEqual((words["MELEE_PAUSE_SECONDS"], words["THROW_PAUSE_SECONDS"], words["TWO_HANDED_SWING_SHARE"]),
                         ("MEASURED APART", "NO DIRECT MEASURE", "MEASURED APART"))

    def test_a_constant_with_no_battles_of_its_kind_is_no_data(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / "out"
            code, text = run_cli(["--battles", write_set(tmp, "bare", FM.synthesise(PROVIDER, CUSTOM, ring("n", 12), {}, parry=0.2)),
                                  "--out", str(out), "--bootstrap", "20"])
            self.assertEqual(code, 3, msg=text)
            proposed = json.loads((out / "proposed_constants.json").read_text(encoding="utf-8"))
        self.assertEqual(proposed["moved"], {})
        rows = {r["name"]: r for r in proposed["constants"]}
        for name in ("SHIELD_BLOCK_SHARE", "MISSILE_SHIELD_BLOCK_SHARE", "AI_AIM_SHARE", "MOUNT_HIT_SHARE"):
            self.assertEqual((rows[name]["verdict"], rows[name]["proposed"]), ("NO DATA", getattr(C, name)), msg=name)
        self.assertEqual(proposed["new_terms"]["PARRY_SHARE"]["verdict"], "TERM")

    def test_nine_pairs_are_too_few_and_ten_move(self):
        nine = fit(FM.synthesise(PROVIDER, CUSTOM, ring("b", 9), {"AI_AIM_SHARE": 0.437}))
        self.assertEqual((row(nine, "AI_AIM_SHARE")["verdict"], nine["moved"]), ("TOO FEW PAIRS (9 of 10)", {}))
        self.assertEqual(row(nine, "AI_AIM_SHARE")["proposed"], 0.60)
        self.assertAlmostEqual(row(nine, "AI_AIM_SHARE")["fitted"], 0.437, delta=0.005)
        self.assertFalse(row(nine, "AI_AIM_SHARE")["decision_eligible"])
        ten = fit(FM.synthesise(PROVIDER, CUSTOM, ring("b", 10), {"AI_AIM_SHARE": 0.437}))
        self.assertEqual((row(ten, "AI_AIM_SHARE")["verdict"], sorted(ten["moved"])), ("MOVED", ["AI_AIM_SHARE"]))
        self.assertEqual(row(ten, "AI_AIM_SHARE")["proposed"], ten["moved"]["AI_AIM_SHARE"])
        self.assertTrue(row(ten, "AI_AIM_SHARE")["decision_eligible"])

    def test_nine_shooter_troops_are_too_few_for_the_missile_shield_share(self):
        nine = fit(FM.synthesise(PROVIDER, CUSTOM, cross("b", "s", 9) + cross("b", "n", 9), TRUTH))
        self.assertEqual(row(nine, "MISSILE_SHIELD_BLOCK_SHARE")["verdict"], "TOO FEW PAIRS (9 of 10)")
        ten = fit(FM.synthesise(PROVIDER, CUSTOM, cross("b", "s", 10) + cross("b", "n", 10), TRUTH))
        self.assertEqual((row(ten, "MISSILE_SHIELD_BLOCK_SHARE")["verdict"], row(ten, "MISSILE_SHIELD_BLOCK_SHARE")["informing_unit"]),
                         ("MOVED", "shooter troops"))
        lonely = fit(FM.synthesise(PROVIDER, CUSTOM, cross("b", "s", 8), TRUTH))   # shields only: no ratio to read
        self.assertEqual(row(lonely, "MISSILE_SHIELD_BLOCK_SHARE")["verdict"], "NO DATA")

    def test_only_wide_cones_leave_the_aim_share_confounded(self):
        def build(_):
            return {f"b{k}": man(f"b{k}", 30.0 + 2 * k, missile="bow", spread=0.02) for k in range(12)}
        provider = FM.StaticProvider(build)
        report = fit(FM.synthesise(provider, CUSTOM, ring("b", 8), {"AI_AIM_SHARE": 0.437}), provider=provider)
        self.assertEqual((row(report, "AI_AIM_SHARE")["verdict"], row(report, "AI_AIM_SHARE")["fitted"]), ("CONFOUNDED", None))
        wide = report["diagnostics"]["hits_per_shot_wide_cone"]
        self.assertAlmostEqual(wide["implied_aim_share_median"], 0.437, delta=0.001)

    CALM = {"Q": 4.0, "df": 9, "p": 0.91, "i2": 0.0, "pairs": 10}

    def gate(self, param, cells, fit_value, interval, oof, het=None, estimates=None):
        d = S.Direct(param, cells, None, QUICK)
        values = estimates or {f"k{i}": fit_value for i in range(len(cells))}
        fit = S.PairFit(fit_value, 0.0, None, [], len(values), dict(values), {}, len(values), 0.05)
        return S.verdict(param, d, fit, interval, het or self.CALM, oof, QUICK)

    def cells(self, n):
        return [S.Cell("aim", ("s", f"a{k}", f"b{k}"), (f"a{k}", f"b{k}"), "k", "shooter", 40.0, 100.0, 2) for k in range(n)]

    def test_the_gates_one_at_a_time(self):
        aim, good = S.PARAMS[2], {"fitted": [(0.01, 1.0)], "default": [(0.2, 1.0)]}
        self.assertEqual(self.gate(aim, self.cells(10), 0.40, (0.35, 0.45), good)[::2], ("MOVED", True))
        self.assertEqual(self.gate(aim, self.cells(9), 0.40, (0.35, 0.45), good)[::2], ("TOO FEW PAIRS (9 of 10)", False))
        self.assertEqual(self.gate(aim, self.cells(10), 0.40, (0.35, 0.61), good)[::2], ("DEFAULT NOT EXCLUDED", False))
        self.assertEqual(self.gate(aim, self.cells(10), 0.40, (0.12, 0.58), good)[::2], ("WIDE INTERVAL", False))
        self.assertEqual(self.gate(aim, self.cells(10), 0.40, (0.20, 0.58), good)[::2], ("MOVED", True))
        worse = {"fitted": [(0.2, 1.0)], "default": [(0.2, 1.0)]}
        self.assertEqual(self.gate(aim, self.cells(10), 0.40, (0.35, 0.45), worse)[::2], ("NO HOLD-OUT GAIN", False))
        self.assertEqual(self.gate(aim, self.cells(10), 0.40, (0.35, 0.45), {"fitted": [], "default": []})[::2],
                         ("NO HOLD-OUT GAIN", False))
        self.assertNotIn("DEFAULT HOLDS", Path(S.__file__).read_text(encoding="utf-8"))

    def test_the_heterogeneity_gate_refuses_every_affirmative_verdict(self):
        """p_Q under 0.01, or I2 of 0.50 and over, each alone; the gate sits before every affirmative verdict."""
        aim, good = S.PARAMS[2], {"fitted": [(0.01, 1.0)], "default": [(0.2, 1.0)]}
        worse = {"fitted": [(0.2, 1.0)], "default": [(0.2, 1.0)]}
        spread = {f"k{i}": 0.30 + 0.02 * i for i in range(10)}
        for label, het in (("p_Q", {"Q": 27.9, "df": 9, "p": 0.00098, "i2": 0.30}), ("I2", {"Q": 18.0, "df": 9, "p": 0.035, "i2": 0.50})):
            for oof, interval in ((good, (0.35, 0.45)), (good, (0.35, 0.61)), (worse, (0.35, 0.45))):   # MOVED, NOT EXCLUDED, NO GAIN
                word, reason, moved = self.gate(aim, self.cells(10), 0.40, interval, oof, het=het, estimates=spread)
                self.assertEqual((word, moved), ("HETEROGENEOUS PAIRS", False), msg=label)
                self.assertIn(f"Q {het['Q']:.1f} on 9 df", reason)
                self.assertIn("0.300 to 0.480", reason)
        edge = {"Q": 20.0, "df": 9, "p": 0.0179, "i2": 0.4499}   # both just inside: passes
        self.assertEqual(self.gate(aim, self.cells(10), 0.40, (0.35, 0.45), good, het=edge)[::2], ("MOVED", True))
        self.assertEqual(self.gate(aim, self.cells(10), 0.40, (0.35, 0.45), good, het={"Q": None, "df": 0, "p": None, "i2": None})[0],
                         "HETEROGENEOUS PAIRS")
        # the new terms go through the same gate
        for param in (S.PARAMS[0], S.PARAMS[1]):
            cells = [S.Cell("parry", ("s", f"a{k}", f"b{k}"), (f"a{k}", f"b{k}"), "k", "foot", 30.0, 100.0, 2) for k in range(10)]
            d = S.Direct(param, cells, None, QUICK)
            fit_ = S.PairFit(0.3, 0.0, None, [], 10, dict(spread), {}, 10, 0.06)
            word = S.verdict(param, d, fit_, (0.25, 0.35), {"Q": 40.0, "df": 9, "p": 0.00001, "i2": 0.78}, good, QUICK)[0]
            self.assertEqual(word, "HETEROGENEOUS PAIRS", msg=param.name)

    def test_the_heterogeneity_gate_fires_on_pairs_that_disagree_and_not_on_pairs_that_agree(self):
        """Scenario C: each pair keeps its own parry share (spread 0.6 of the share), battle noise small."""
        pairs = ring("n", 12)
        for spread, expect in ((0.6, "HETEROGENEOUS PAIRS"), (0.0, "TERM")):
            words = []
            for seed in range(6):
                recs = FM.synthesise(PROVIDER, CUSTOM, pairs, {}, parry=0.24, noise={"blocked": 0.05, "margin": 0.1},
                                     pair_spread={"blocked": spread} if spread else None, seed=seed)
                words.append(row(fit(recs), "PARRY_SHARE")["verdict"])
            self.assertEqual(set(words), {expect}, msg=f"spread {spread}: {words}")

    def test_the_verdict_names_the_pairs_q_rests_on_when_some_have_no_variance(self):
        aim, good = S.PARAMS[2], {"fitted": [(0.01, 1.0)], "default": [(0.2, 1.0)]}
        spread = {f"k{i}": 0.30 + 0.02 * i for i in range(10)}
        het = {"Q": 27.9, "df": 7, "p": 0.00025, "i2": 0.30, "pairs": 8}
        word, reason, moved = self.gate(aim, self.cells(10), 0.40, (0.35, 0.45), good, het=het, estimates=spread)
        self.assertEqual((word, moved), ("HETEROGENEOUS PAIRS", False))
        self.assertIn("Q rests on 8 of the 10 pairs", reason)
        calm = dict(self.CALM, pairs=8)
        word, reason, moved = self.gate(aim, self.cells(10), 0.40, (0.35, 0.45), good, het=calm)
        self.assertEqual((word, moved), ("MOVED", True))
        self.assertIn("Q rests on 8 of the 10 pairs", reason)
        self.assertNotIn("Q rests on", self.gate(aim, self.cells(10), 0.40, (0.35, 0.45), good)[1])

    def test_an_estimate_on_a_bound_is_not_moved(self):
        aim, good = S.PARAMS[2], {"fitted": [(0.01, 1.0)], "default": [(0.2, 1.0)]}
        self.assertEqual(self.gate(aim, self.cells(10), 0.10, (0.10, 0.12), good)[::2], ("AT BOUND", False))
        self.assertEqual(self.gate(aim, self.cells(10), 0.95, (0.90, 1.00), good)[::2], ("AT BOUND", False))
        report = fit(FM.synthesise(PROVIDER, CUSTOM, ring("b", 12), {"AI_AIM_SHARE": 0.06}))   # under the bound of 0.10
        self.assertEqual((row(report, "AI_AIM_SHARE")["verdict"], report["moved"]), ("AT BOUND", {}))

    def test_an_interval_that_holds_the_default_is_not_excluded(self):
        noise = {"shots": 0.19}
        report = fit(FM.synthesise(PROVIDER, CUSTOM, ring("b", 12), {}, noise=noise, seed=4))
        aim = row(report, "AI_AIM_SHARE")
        self.assertEqual((aim["verdict"], aim["proposed"]), ("DEFAULT NOT EXCLUDED", 0.60))
        self.assertTrue(aim["interval"][0] <= 0.60 <= aim["interval"][1])

    def test_the_shield_share_and_the_animal_share_never_move(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, full_pairs(), TRUTH, parry=0.207))
        self.assertEqual(row(report, "SHIELD_BLOCK_SHARE")["verdict"], "NEEDS TERM (parry)")
        self.assertEqual(row(report, "MOUNT_HIT_SHARE")["verdict"], "BOUNDED")
        for name in NEVER_MOVED:
            self.assertNotIn(name, report["moved"])
            self.assertEqual(row(report, name)["proposed"], getattr(C, name))
        self.assertIn("shield share as read, no parry", report["outcome"]["arms"])
        self.assertEqual(report["new_terms"]["SHIELD_BLOCK_SHARE"]["fitted"], row(report, "SHIELD_BLOCK_SHARE")["fitted"])

    def test_the_proposed_file_moves_only_gated_constants(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = Path(tmp) / "out"
            recs = FM.synthesise(PROVIDER, CUSTOM, full_pairs(), TRUTH, parry=0.207)
            code, text = run_cli(["--battles", write_set(tmp, "all", recs), "--out", str(out), "--bootstrap", "20"])
            self.assertEqual(code, 0, msg=text)
            proposed = json.loads((out / "proposed_constants.json").read_text(encoding="utf-8"))
            first = (out / "fit_report.md").read_text(encoding="utf-8").splitlines()[2]
        self.assertEqual(sorted(proposed["moved"]), ["AI_AIM_SHARE", "MISSILE_SHIELD_BLOCK_SHARE"])
        self.assertTrue(first.startswith("2 constant(s) moved: AI_AIM_SHARE to 0.43"), first)
        for r in proposed["constants"]:
            default = [list(v) for v in r["default"]] if r["name"] == "HIT_WEIGHTS" else list(r["default"]) \
                if isinstance(r["default"], list) else r["default"]
            if r["name"] in proposed["moved"]:
                self.assertEqual((r["verdict"], r["proposed"]), ("MOVED", proposed["moved"][r["name"]]))
            else:
                self.assertEqual(r["proposed"], default, msg=r["name"])
                self.assertNotEqual(r["verdict"], "MOVED")
        self.assertEqual(sorted(proposed["new_terms"]), ["PARRY_SHARE", "SHIELD_BLOCK_SHARE"])
        self.assertEqual(C.AI_AIM_SHARE, 0.60, "the tool never changes a default")


class ReportTests(unittest.TestCase):
    def run_once(self, tmp, name):
        out = Path(tmp) / name
        recs = FM.synthesise(PROVIDER, CUSTOM, full_pairs(6), TRUTH, parry=0.207, seed=9,
                             noise={"blocked": 0.2, "shots": 0.2, "margin": 0.2, "damage": 0.1, "animal": 0.2})
        code, text = run_cli(["--battles", write_set(tmp, "all", recs), "--out", str(out), "--bootstrap", "30"])
        self.assertIn(code, (0, 3), msg=text)
        return out

    def test_the_same_seed_gives_the_same_report(self):
        with tempfile.TemporaryDirectory() as tmp:
            one, two = self.run_once(tmp, "one"), self.run_once(tmp, "two")
            for name in ("fit_report.json", "fit_report.md", "units.csv", "proposed_constants.json"):
                self.assertEqual((one / name).read_bytes(), (two / name).read_bytes(), msg=name)

    def test_the_report_has_no_em_or_en_dash(self):
        with tempfile.TemporaryDirectory() as tmp:
            out = self.run_once(tmp, "one")
            for name in ("fit_report.json", "fit_report.md", "proposed_constants.json"):
                text = (out / name).read_text(encoding="utf-8")
                self.assertNotIn("\u2014", text, msg=name)
                self.assertNotIn("\u2013", text, msg=name)
            report = (out / "fit_report.md").read_text(encoding="utf-8")
        for heading in ("## What was read", "## Constants", "## Terms the calculator has no constant for",
                        "## Direct measures: error before and after", "## Outcome: does the calculator call battles better",
                        "## What this report cannot say"):
            self.assertIn(heading, report)

    def test_the_tool_docs_have_no_em_or_en_dash(self):
        for module in (FIT, FD, FM, S, ST):
            text = Path(module.__file__).read_text(encoding="utf-8")
            self.assertNotIn("\u2014", text, msg=module.__name__)
            self.assertNotIn("\u2013", text, msg=module.__name__)


def meta_of(weight):
    return {"known": True, "weight": weight, "function": "line", "function_tier": "", "weight_tier": "", "tier": "",
            "assassin": False, "assassin_tier": "", "traits": []}


class MetaProvider(FM.StaticProvider):
    """A provider whose role data says `weight` for every troop, as a role folder would resolve it."""

    def __init__(self, build, weight):
        super().__init__(build)
        self.weight = weight

    def meta(self, name, troop_id, culture):
        return {k: v for k, v in meta_of(self.weight).items() if k != "known"}


def meta_records(weight="heavy"):
    return [dict(r, meta={"a": meta_of(weight), "b": meta_of(weight)})
            for r in FM.synthesise(PROVIDER, CUSTOM, ring("n", 6) + ring("s", 6), {}, parry=0.2)]


def run_with(argv, provider_factory):
    out = io.StringIO()
    with contextlib.redirect_stdout(out), contextlib.redirect_stderr(out):
        code = FIT.main(argv, provider_factory=provider_factory)
    return code, out.getvalue()


class MetaTests(unittest.TestCase):
    """A mismatch between a record's meta and its role folder is an input error, unless the set is named a variant set."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.out = Path(self.tmp.name) / "out"
        self.set = write_set(self.tmp.name, "good", meta_records("heavy"))

    def go(self, weight, *extra):
        argv = ["--battles", self.set, "--out", str(self.out), "--bootstrap", "20", *extra]
        return run_with(argv, lambda folders, ids: MetaProvider(cast, weight))

    def test_a_set_whose_meta_matches_its_role_folder_runs(self):
        code, text = self.go("heavy")
        self.assertEqual(code, 3, msg=text)
        report = json.loads((self.out / "fit_report.json").read_text(encoding="utf-8"))
        self.assertEqual((report["sets"][0]["meta_sides"], report["sets"][0]["meta_equal"]), (48, 48))

    def test_a_set_whose_meta_differs_is_refused_with_nothing_written(self):
        code, text = self.go("light")
        self.assertEqual(code, 2, msg=text)
        self.assertIn("set good: 48 of 48 sides do not match", text)
        self.assertIn("--variant-set good", text)
        self.assertFalse(self.out.exists())

    def test_a_named_variant_set_is_read_and_its_mismatch_is_in_the_report(self):
        code, text = self.go("light", "--variant-set", "good")
        self.assertEqual(code, 3, msg=text)
        report = json.loads((self.out / "fit_report.json").read_text(encoding="utf-8"))
        self.assertEqual((report["sets"][0]["meta_sides"], report["sets"][0]["meta_equal"]), (48, 0))
        self.assertIn("0 of 48 sides equal: role data not proven by meta", (self.out / "fit_report.md").read_text(encoding="utf-8"))

    def test_a_variant_set_that_was_not_read_is_refused(self):
        code, text = self.go("heavy", "--variant-set", "nowhere")
        self.assertEqual(code, 2, msg=text)
        self.assertIn("--variant-set nowhere is not a set that was read", text)


class GameProviderTests(unittest.TestCase):
    """GameProvider resolves each set under its own role folder: the world and the troop table are stubs, the role files are real."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.folders = {name: self.roles(name, weight) for name, weight in (("a", "heavy"), ("b", "light"))}

        def load_troops(moduledata, ids):
            return {i: types.SimpleNamespace(id=i, culture="c", race="r") for i in ids if i != "ghost"}

        def build_fighter(world, troop, resolved, mode):
            return man(troop.id, health=150.0 if resolved.weight == "heavy" else 90.0)
        for name, new in (("load_world", lambda game, data: types.SimpleNamespace(war_machine_mounts=None)),
                          ("load_troops", load_troops), ("build_fighter", build_fighter)):
            patcher = mock.patch.object(FM.D, name, new)
            patcher.start()
            self.addCleanup(patcher.stop)

    def roles(self, name, weight):
        folder = self.root / name
        (folder / "troop_roles").mkdir(parents=True)
        (folder / "troop_roles" / "troop_roles.json").write_text("{}", encoding="utf-8")
        troops = {t: {"weight": weight, "function": "line"} for t in ("t", "u")}
        (folder / "troop_roles" / "troop_roles_generated.json").write_text(json.dumps({"troops": troops}), encoding="utf-8")
        return folder

    def provider(self):
        return FM.GameProvider(self.root, self.root, CUSTOM, self.folders, {"a": {"t", "u"}, "b": {"t", "u"}})

    def test_fighters_and_meta_follow_the_folder_of_the_set(self):
        provider = self.provider()
        for _ in range(2):   # twice, in turn: nothing is cached across sets
            self.assertEqual((provider.fighters("a")["t"].health, provider.fighters("b")["t"].health), (150.0, 90.0))
        self.assertEqual((provider.meta("a", "t", "c")["weight"], provider.meta("b", "t", "c")["weight"]), ("heavy", "light"))
        self.assertIsNone(provider.meta("a", "nobody", "c"))

    def test_missing_names_a_troop_the_data_lacks(self):
        provider = self.provider()
        self.assertEqual(provider.missing("a", ["t", "u"]), [])
        self.assertEqual(provider.missing("a", ["t", "ghost", "x"]), ["ghost", "x"])

    def test_the_meta_count_of_each_set_reaches_the_report(self):
        sets = []
        for name, kills in (("set_a", 15), ("set_b", 16)):   # two files that differ, or the second is refused as a copy
            recs = [dict(record("t", "u", r, a_kills=kills), meta={"a": meta_of("heavy"), "b": meta_of("heavy")}) for r in (1, 2)]
            results = self.root / f"{name}_results.jsonl"
            results.write_text("".join(json.dumps(r) + "\n" for r in recs), encoding="utf-8")
            sets.append(f"{name}:{results}={self.folders[name[-1]]}")
        out = self.root / "out"
        argv = ["--battles", sets[0], "--battles", sets[1], "--out", str(out), "--bootstrap", "20", "--troop-data", str(self.root),
                "--game-modules", str(self.root)]
        buffer = io.StringIO()
        with contextlib.redirect_stdout(buffer):
            refused = FIT.main(argv)
            self.assertFalse(out.exists())
            code = FIT.main(argv + ["--variant-set", "set_b"])
        self.assertEqual((refused, code), (2, 3), msg=buffer.getvalue())
        report = {s["name"]: s for s in json.loads((out / "fit_report.json").read_text(encoding="utf-8"))["sets"]}
        self.assertEqual([(report[n]["meta_sides"], report[n]["meta_equal"]) for n in ("set_a", "set_b")], [(4, 4), (4, 0)])


class HoldOutLeakTests(unittest.TestCase):
    """The numbers the report calls held out or out of fold are made without the pair they score. One pair far off the rest
    shows a leak: scored with a fit that saw it, its residual would be small."""

    def test_the_out_of_fold_residual_of_a_direct_measure_comes_from_a_fit_without_the_pair(self):
        shares = [0.20, 0.22, 0.24, 0.26, 0.28, 0.30, 0.80]
        cells = [S.Cell("parry", ("s", f"a{k}", f"b{k}"), (f"a{k}", f"b{k}"), "k", "foot", 100.0 * y, 100.0, 2)
                 for k, y in enumerate(shares)]
        d = S.Direct(S.PARAMS[0], cells, None, QUICK)
        oof = S.out_of_fold_detail(d, [d], QUICK)
        self.assertEqual((len(oof["fitted_detail"]), len(oof["default_detail"])), (7, 7))
        residual = {p[2].pair: p[0] for p in oof["fitted_detail"]}
        for k, y in enumerate(shares):
            pair = (f"a{k}", f"b{k}")
            by_hand = S.fit_chain([d], skip={pair})["PARRY_SHARE"].theta
            self.assertAlmostEqual(residual[pair], y - by_hand, places=9, msg=pair)
        full = S.fit_chain([d])["PARRY_SHARE"].theta
        self.assertGreater(abs(residual[("a6", "b6")] - (0.80 - full)), 1e-3, "the outlier's own fit moves the value")
        self.assertEqual(sorted(round(p[0], 9) for p in oof["default_detail"]), sorted(round(y, 9) for y in shares))

    def five_slopes(self):
        """Five foot melee pairs, each made with its own slope (0.30 to 0.50): the fitted slope is their middle, so leaving the
        middle pair out moves it."""
        recs = []
        for pair, k in zip((("n0", "s7"), ("n3", "s7"), ("n0", "n7"), ("n7", "s7"), ("s0", "s7")), (0.3, 0.35, 0.4, 0.45, 0.5)):
            recs += FM.synthesise(PROVIDER, CUSTOM, [pair], {}, slope=k)
        battles = battles_of(recs)
        twins = FM.Twins(PROVIDER, CUSTOM, [], [(b.set, b.a, b.b) for b in battles])
        return S.Outcome(S.build_units(battles, twins.described(), {}), twins, QUICK)

    def test_the_held_out_outcome_prediction_comes_from_slopes_that_never_saw_the_pair(self):
        outcome = self.five_slopes()
        held = outcome.held_out({"before": {}}, lambda name, pairs: {})["before"]
        u = next(u for u in outcome.units if u.pair == ("n0", "n7"))
        without = outcome.predict(u, {}, outcome.slopes({}, skip={u.pair}))
        within = outcome.predict(u, {}, outcome.slopes({}))
        self.assertEqual(held[u.key], without)
        self.assertGreater(abs(without - within), 1e-3, "the slope that saw the pair differs from the one that did not")

    def test_a_fold_refits_the_moved_constants_without_its_pairs(self):
        recs = FM.synthesise(PROVIDER, CUSTOM, ring("b", 8), {"AI_AIM_SHARE": 0.437}, noise={"shots": 0.05}, seed=2)
        for rec in recs:
            if rec["a"] == "b3":
                rec["facts"]["a_mhits"] *= 0.3
        battles = battles_of(recs)
        twins = FM.Twins(PROVIDER, CUSTOM, [s.key for s in FD.sides(battles)], [(b.set, b.a, b.b) for b in battles])
        cells, _ = S.build_cells(battles, twins.exchanges(), twins.described(), QUICK)
        directs = S.build_directs(cells, S.build_tables(twins, cells, QUICK), QUICK)
        full = S.fit_chain(directs)["AI_AIM_SHARE"].theta
        held = {("b3", "b4")}
        refit = S.refit_moved(directs, {"AI_AIM_SHARE": full}, held)["AI_AIM_SHARE"]
        self.assertEqual(refit, S.fit_chain(directs, skip=held)["AI_AIM_SHARE"].theta)
        self.assertGreater(abs(refit - full), 1e-3)
        self.assertEqual(S.refit_moved(directs, {}, held), {})

    def test_a_fold_refit_of_the_missile_shield_share_never_reads_the_held_pairs_cells(self):
        """The cluster of this share is the shooter troop, so the held pair's cells sit inside a cluster that stays in the
        fit. Changing them must leave the refit without that pair unchanged."""
        pairs = cross("b", "s", 10) + cross("b", "n", 10, 1)
        recs = FM.synthesise(PROVIDER, CUSTOM, pairs, {}, noise={"shots": 0.19}, pair_spread={"shots": 0.3}, seed=5)
        changed = json.loads(json.dumps(recs))
        for rec in changed:
            if (rec["a"], rec["b"]) == ("b0", "s0"):
                rec["facts"]["a_mhits"] *= 0.3
        name, held = "MISSILE_SHIELD_BLOCK_SHARE", {("b0", "s0")}
        plain, moved = directs_of(recs), directs_of(changed)
        self.assertEqual(S.refit_moved(plain, {name: 0.5}, held)[name], S.refit_moved(moved, {name: 0.5}, held)[name])
        self.assertGreater(abs(S.fit_chain(plain)[name].theta - S.fit_chain(moved)[name].theta), 1e-3,
                           "without the hold-out the change is felt")


class StatsTests(unittest.TestCase):
    """The stdlib statistics against the published tables (no scipy in tools/)."""

    def test_the_t_quantile_matches_the_table(self):
        for df, want in ((1, 6.3138), (2, 2.9200), (6, 1.9432), (9, 1.8331), (20, 1.7247), (100, 1.6602)):
            self.assertAlmostEqual(ST.t_quantile(0.95, df), want, places=4, msg=f"df {df}")

    def test_the_chi_square_survival_function_matches_the_table(self):
        for x, df, want in ((3.841, 1, 0.05), (16.919, 9, 0.05), (23.209, 10, 0.01), (4.605, 2, 0.10), (0.0, 4, 1.0)):
            self.assertAlmostEqual(ST.chi2_sf(x, df), want, places=3, msg=f"{x} on {df}")
        self.assertAlmostEqual(ST.chi2_sf(2.0, 2), math.exp(-1.0), places=12)   # df 2 is exp(-x / 2)
        self.assertLess(ST.chi2_sf(120.0, 17), 1e-15)

    def test_the_t_interval_of_hand_values(self):
        mean, low, high, sd, df = ST.t_interval([0.2, 0.3, 0.4, 0.25])
        self.assertAlmostEqual(mean, 0.2875)
        self.assertAlmostEqual(sd, 0.0853913, places=6)
        self.assertEqual(df, 3)
        self.assertAlmostEqual(high - mean, 2.3534 * sd / 2.0, places=4)     # t(0.95, 3) = 2.3534
        self.assertIsNone(ST.t_interval([0.3]))

    def test_cochran_q_on_hand_values(self):
        got = ST.cochran([0.0, 1.0, 2.0], [1.0, 1.0, 1.0])
        self.assertAlmostEqual(got["Q"], 2.0)
        self.assertEqual(got["df"], 2)
        self.assertAlmostEqual(got["p"], math.exp(-1.0), places=12)
        self.assertEqual(got["i2"], 0.0)                                       # Q = df: no excess
        far = ST.cochran([0.0, 1.0, 2.0], [0.01, 0.01, 0.01])                    # Q = 200
        self.assertAlmostEqual(far["i2"], (200.0 - 2.0) / 200.0)
        self.assertLess(far["p"], 1e-40)
        same = ST.cochran([0.3, 0.3, 0.3], [0.1, 0.1, 0.1])
        self.assertEqual((same["Q"], same["i2"], same["p"]), (0.0, 0.0, 1.0))
        self.assertIsNone(ST.cochran([0.1, 0.2], [0.1, None])["Q"])


class PairEstimandTests(unittest.TestCase):
    """A constant is the plain mean over pairs of one estimate a pair; a pair's cells are inverse-variance weighted inside it."""

    def parry_cells(self, pair, shares, battles=2, den=100.0, sets=None):
        sets = sets or [f"set{k}" for k in range(len(shares))]
        return [S.Cell("parry", (sets[k], pair[0], pair[1]), pair, "k", "foot", y * den, den, battles) for k, y in enumerate(shares)]

    def test_a_pair_in_many_sets_weighs_the_same_as_a_pair_in_one(self):
        heavy = self.parry_cells(("h", "v"), [0.20] * 6)
        light = [c for k, y in enumerate((0.30, 0.34, 0.38)) for c in self.parry_cells((f"a{k}", f"b{k}"), [y])]
        d = S.Direct(S.PARAMS[0], heavy + light, None, QUICK)
        fit_ = S.fit_chain([d])["PARRY_SHARE"]
        self.assertAlmostEqual(fit_.theta, (0.20 + 0.30 + 0.34 + 0.38) / 4.0, places=3)
        self.assertEqual(fit_.n, 4)
        self.assertAlmostEqual(fit_.sd, statistics.stdev(list(fit_.estimates.values())))
        self.assertAlmostEqual(fit_.estimates[("h", "v")], 0.20, places=3)

    def test_cells_are_weighted_by_inverse_variance_inside_their_pair_only(self):
        # battles 4 against 1: one-battle noise over the battle count gives the first cell four times the weight
        a = S.Cell("parry", ("s1", "x", "y"), ("x", "y"), "k", "foot", 20.0, 100.0, 4)
        b = S.Cell("parry", ("s2", "x", "y"), ("x", "y"), "k", "foot", 40.0, 100.0, 1)
        d = S.Direct(S.PARAMS[0], [a, b], None, QUICK)
        sd = d.noise()["one_battle_sd"]
        self.assertAlmostEqual(d.cell_variance(a), sd * sd / 4.0)
        points = d.cluster_points(("x", "y"), 0.2, {})
        self.assertAlmostEqual(sum(w for _, w, _ in points), 1.0)
        self.assertAlmostEqual(points[0][1], 0.8)
        self.assertAlmostEqual(S.fit_chain([d])["PARRY_SHARE"].theta, 0.8 * 0.2 + 0.2 * 0.4, places=3)

    def test_the_count_variance_is_a_floor_for_a_share(self):
        few = S.Cell("parry", ("s", "x", "y"), ("x", "y"), "k", "foot", 3.0, 10.0, 2)
        many = S.Cell("parry", ("s", "x", "z"), ("x", "z"), "k", "foot", 300.0, 1000.0, 2)
        d = S.Direct(S.PARAMS[0], [few, many], None, QUICK)
        self.assertGreaterEqual(d.cell_variance(few), 0.3 * 0.7 / 20.0 - 1e-12)        # p (1 - p) over blows
        self.assertGreater(d.cell_variance(few), d.cell_variance(many))
        self.assertGreater(d.cell_variance(many), 0.0)

    def test_the_interval_and_the_pair_figures_are_in_the_row_and_the_report(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, ring("n", 12), {}, parry=0.2, noise={"blocked": 0.15, "margin": 0.1}, seed=2))
        parry = row(report, "PARRY_SHARE")
        values = list(parry["pair_estimates"].values())
        mean, low, high, sd, df = ST.t_interval(values)
        self.assertEqual((parry["n_pairs"], parry["df"]), (12, 11))
        self.assertAlmostEqual(parry["fitted"], mean)
        self.assertAlmostEqual(parry["pair_sd"], sd)
        self.assertAlmostEqual(parry["interval"][0], low)
        self.assertAlmostEqual(parry["interval"][1], high)
        for key in ("Q", "df_Q", "p_Q", "I2"):
            self.assertIsNotNone(parry[key], msg=key)
        self.assertNotIn("bootstrap_rounds_with_a_fit", parry)
        text = FIT.render(S.rounded(dict(report, sets=[], blocks_waiting=[])))
        self.assertIn("t interval, nominal 90 percent; n 12, sd", text)
        self.assertIn("df 11, pair estimates", text)
        self.assertIn("heterogeneity Q", text)

    def test_the_bootstrap_flag_does_not_change_stage_a(self):
        with tempfile.TemporaryDirectory() as tmp:
            recs = FM.synthesise(PROVIDER, CUSTOM, ring("n", 12) + ring("s", 12), {}, parry=0.2, noise={"blocked": 0.1}, seed=3)
            text = write_set(tmp, "good", recs)
            rows = []
            for rounds in ("20", "60"):
                out = Path(tmp) / f"out{rounds}"
                code, _ = run_cli(["--battles", text, "--out", str(out), "--bootstrap", rounds])
                self.assertEqual(code, 3)
                rows.append(json.loads((out / "proposed_constants.json").read_text(encoding="utf-8")))
        for a, b in ((rows[0]["constants"], rows[1]["constants"]), ([rows[0]["new_terms"]], [rows[1]["new_terms"]])):
            self.assertEqual(a, b)
        self.assertIn("no longer controls stage A", Path(FIT.__file__).read_text(encoding="utf-8"))
        self.assertIn("no longer controls stage A", S.COVERAGE)

    def test_the_victim_spread_is_the_range_of_the_pooled_share_by_victim_troop(self):
        cells = [S.Cell("parry", ("s", f"a{k}", f"v{k}"), (f"a{k}", f"v{k}"), "k", "foot", n, 100.0, 2)
                 for k, n in enumerate((18.0, 25.0, 34.0))]
        got = S.Direct(S.PARAMS[0], cells, None, QUICK).victim_spread()
        self.assertEqual((got["troops"], got["min"], got["max"]), (3, 0.18, 0.34))
        self.assertIsNone(S.Direct(S.PARAMS[2], cells, {}, QUICK).victim_spread())   # a log measure has none


class OutcomeColumnTests(unittest.TestCase):
    def test_a_limit_battle_is_counted_apart_from_the_decided_ones(self):
        recs = FM.synthesise(PROVIDER, CUSTOM, ring("n", 8), {}, slope=0.8)
        for rec in recs:
            if rec["a"] == "n0" and rec["repeat"] == 2:
                rec["facts"].update(ended="limit", winner="none", a_kills=0, b_kills=0)
        report = fit(recs)
        headline = report["outcome"]["rows"][0]
        self.assertEqual((headline["battles"], headline["decided_battles"]), (16, 15))
        limit = next(r for r in report["outcome"]["other_rows"] if "limit" in r["kind"])
        self.assertEqual((limit["battles"], limit["decided_battles"]), (1, 0))
        self.assertEqual(report["measures"]["parry"]["errors"][0]["limit_battles"], 2)   # both sides of the one battle

    def test_a_cell_counts_its_limit_battles(self):
        recs = [record("n0", "n1", 1), record("n0", "n1", 2, ended="limit", winner="none")]
        battles = battles_of(recs)
        twins = FM.Twins(PROVIDER, CUSTOM, [s.key for s in FD.sides(battles)], [(b.set, b.a, b.b) for b in battles])
        cells, _ = S.build_cells(battles, twins.exchanges(), twins.described(), QUICK)
        self.assertEqual([c.limit_battles for c in cells["parry"]], [1, 1])

    def test_no_model_minus_before_has_its_own_interval(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, ring("n", 8) + ring("s", 8) + ring("b", 8), {}, slope=0.8))
        row0 = report["outcome"]["rows"][0]
        low, high = row0["no_model_minus_before_held_out"]["interval_men"]
        self.assertGreater(low, 1.0)
        self.assertGreater(high, low)
        self.assertEqual(row0["no_model_minus_before_held_out"]["word"], "calculator better")
        self.assertIn("No model minus before, held out (men)", FIT.render(S.rounded(dict(report, sets=[], blocks_waiting=[]))))
        # the words turn over: a model that is worse than none is said to be worse
        pairs = [(f"a{k}", f"b{k}") for k in range(5)]
        worse = S.calculator_over_no_model({p: [0.4, 0.5] for p in pairs}, {p: [0.1, 0.2] for p in pairs}, QUICK)
        self.assertEqual(worse["word"], "calculator worse")
        self.assertEqual(S.calculator_over_no_model({p: [0.1, 0.2] for p in pairs}, {p: [0.4, 0.5] for p in pairs}, QUICK)["word"],
                         "calculator better")
        self.assertEqual(S.calculator_over_no_model({("a", "b"): [0.1]}, {("a", "b"): [0.4]}, QUICK)["word"], "too few pairs to judge")

    def test_the_fitted_error_is_given_in_noise_sds(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, ring("n", 6) + ring("s", 6), {}, parry=0.2, noise={"blocked": 0.2, "margin": 0.2}))
        measure = report["measures"]["parry"]
        first = measure["errors"][0]
        self.assertAlmostEqual(first["fitted_in_noise_sds"], first["fitted_in_sample"] / measure["noise"]["cell_sd"])
        self.assertIn("Fitted, in sample, in noise SDs", FIT.render(S.rounded(dict(report, sets=[], blocks_waiting=[]))))


class HeldOutPairTests(unittest.TestCase):
    """A held-out set's pair that a fitted set also holds is a replication under other role data, scored in its own row."""

    def reports(self):
        train = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6) + ring("s", 6) + ring("b", 6), TRUTH, parry=0.2)
        night = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6) + ring("n", 6, 3) + ring("s", 6, 3), TRUTH, parry=0.2, seed=5)
        return fit({"train": train, "night": night}, held=["night"])

    def test_the_two_kinds_of_held_out_pair_get_two_rows_with_their_own_pair_counts(self):
        report = self.reports()
        kinds = {r["kind"]: r["pairs"] for r in report["outcome"]["other_rows"] if r["kind"].startswith("held-out sets")}
        self.assertEqual(kinds[S.HELD_NEW], 12)
        self.assertEqual(kinds[S.HELD_SAME], 6)
        self.assertNotIn("held-out sets", kinds)
        parry = {r["kind"]: r["pairs"] for r in report["measures"]["parry"]["errors"] if r["kind"].startswith("held-out sets")}
        self.assertEqual(parry, {S.HELD_NEW: 6, S.HELD_SAME: 6})

    def test_a_held_out_set_with_no_pair_in_a_fitted_set_has_one_row(self):
        train = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6), TRUTH, parry=0.2)
        night = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6, 3), TRUTH, parry=0.2, seed=5)
        report = fit({"train": train, "night": night}, held=["night"])
        kinds = [r["kind"] for r in report["outcome"]["other_rows"] if r["kind"].startswith("held-out sets")]
        self.assertEqual(kinds, [S.HELD_NEW, S.HELD_NEW + ": no shield v no shield"])


class SideTermTests(unittest.TestCase):
    def test_a_set_under_the_unit_floor_has_no_side_term(self):
        recs = [record("n0", "n1", 1, a_kills=20, b_kills=10), record("n0", "n1", 2, a_kills=14, b_kills=10)]
        battles = battles_of(recs)
        self.assertEqual(FD.side_terms(battles, 2), {})
        self.assertAlmostEqual(FD.side_terms(battles, 1)["synth"], (10 / 30 - 4 / 30) / 2.0)

    def test_a_one_pair_set_keeps_its_repeat_difference_in_the_noise(self):
        recs = [record("n0", "n1", 1, a_kills=20, b_kills=10), record("n0", "n1", 2, a_kills=14, b_kills=10)]
        battles = battles_of(recs)
        twins = FM.Twins(PROVIDER, CUSTOM, [], [(b.set, b.a, b.b) for b in battles])
        units = S.build_units(battles, twins.described(), FD.side_terms(battles, QUICK.outcome_pairs))
        self.assertEqual(len(units), 1)
        self.assertAlmostEqual(units[0].margins[0], 10 / 30)    # the player's side: not turned into 7 / 30 by a term of its own
        self.assertAlmostEqual(units[0].margins[1], 4 / 30)


class ReportTextTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.out = Path(self.tmp.name) / "out"
        recs = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6) + ring("s", 6), {}, parry=0.2)
        self.code, self.console = run_cli(["--battles", write_set(self.tmp.name, "good", recs), "--out", str(self.out),
                                           "--bootstrap", "20"])
        self.text = (self.out / "fit_report.md").read_text(encoding="utf-8")

    def test_every_interval_says_its_method_and_what_it_rests_on(self):
        note = "t interval, nominal 90 percent; n "
        for line in self.text.splitlines():
            if line.startswith("| SHIELD_BLOCK_SHARE") or line.startswith("- PARRY_SHARE (") or line.startswith("- SHIELD_BLOCK_SHARE read"):
                self.assertIn(note, line)
        for line in self.console.splitlines():
            if "interval (" in line:
                self.assertIn(note, line)
                self.assertIn("pair estimates", line)

    def test_the_caveat_says_the_coverage_is_unverified_and_quotes_no_old_figures(self):
        self.assertIn("UNVERIFIED until a run of 1000 seeds", self.text)
        self.assertIn("at least 32 of 40", self.text)
        self.assertIn("at most 8 of 40", self.text)
        self.assertIn("no longer controls stage A", self.text)
        self.assertNotIn("5th to 95th percentile of a bootstrap over troop pairs", self.text)
        self.assertNotIn("measured about 75 to 80", self.text)
        self.assertNotIn("a3_A0", self.text)

    def test_the_first_line_names_eligibility_and_links_the_reasons(self):
        first = self.text.splitlines()[2]
        self.assertTrue(first.startswith("No constant proposed; no existing constant had sufficient eligible data to move."), first)
        self.assertIn("AI_AIM_SHARE: NO DATA", first)
        self.assertIn("MISSILE_SHIELD_BLOCK_SHARE: NO DATA", first)
        self.assertIn("PARRY_SHARE: TOO FEW PAIRS (6 of 10)", first)

    def test_the_report_states_the_one_tree_limit_and_the_term_wording(self):
        self.assertIn("the tool does not check that they equal the tree the battles were fought on", self.text)
        self.assertIn("means over the pairs read, not identified constants", self.text)
        self.assertIn("[descriptive, not decision-eligible]", self.text)

    def test_a_set_written_just_now_may_still_be_running(self):
        self.assertIn("yes: its file was written to in the last 30 minutes", self.text)

    def test_the_first_line_says_which_constants_could_move_when_the_pairs_are_there(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, ring("b", 9), {"AI_AIM_SHARE": 0.437}))
        self.assertEqual((report["able_to_move"]["AI_AIM_SHARE"]["able"], report["able_to_move"]["AI_AIM_SHARE"]["informing"]), (False, 9))
        ten = fit(FM.synthesise(PROVIDER, CUSTOM, ring("b", 10), {"AI_AIM_SHARE": 0.437}))
        self.assertTrue(ten["able_to_move"]["AI_AIM_SHARE"]["able"])
        self.assertIn("No constant proposed; no existing constant had sufficient eligible data", FIT.first_line(report))
        quiet = fit(FM.synthesise(PROVIDER, CUSTOM, ring("b", 12), {}, noise={"shots": 0.19}, seed=4))
        self.assertTrue(FIT.first_line(quiet).startswith("No constant moved; AI_AIM_SHARE had enough pairs and a gate did not pass it."))
        self.assertIn("AI_AIM_SHARE: DEFAULT NOT EXCLUDED", FIT.first_line(quiet))


class RefusalTests(unittest.TestCase):
    """Each bound and each refusal of the fit is pinned: break one and a test fails."""

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.out = Path(self.tmp.name) / "out"
        self.good = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6) + ring("s", 6), {}, parry=0.2)

    def cli(self, *args, **kw):
        return run_cli(list(args) + ["--out", str(self.out), "--bootstrap", "20"], **kw)

    def refused(self, *args, word):
        code, text = self.cli(*args)
        self.assertEqual(code, 2, msg=text)
        self.assertIn(word, text)
        self.assertFalse(self.out.exists(), "an input error writes nothing")

    def test_the_bounds_of_every_constant_are_the_literals_of_the_design(self):
        self.assertEqual({p.name: p.bounds for p in S.PARAMS},
                         {"PARRY_SHARE": (0.0, 0.6), "SHIELD_BLOCK_SHARE": (0.05, 0.90), "AI_AIM_SHARE": (0.10, 1.00),
                          "MISSILE_SHIELD_BLOCK_SHARE": (0.05, 0.95), "MOUNT_HIT_SHARE": (0.05, 0.60)})
        self.assertEqual(S.PROGRESS.bounds, (0.5, 1.0))

    def test_an_unknown_holdout_set_is_refused(self):
        self.refused("--battles", write_set(self.tmp.name, "good", self.good), "--holdout-set", "nowhere",
                     word="--holdout-set nowhere is not a set that was read")

    def test_two_sets_with_one_name_are_refused(self):
        one, two = write_set(self.tmp.name, "good", self.good), write_set(self.tmp.name, "other", self.good[:20])
        self.refused("--battles", one, "--battles", two.replace("other:", "good:", 1), word="two results sets are named good")

    def test_every_set_held_out_is_refused(self):
        self.refused("--battles", write_set(self.tmp.name, "good", self.good), "--holdout-set", "good",
                     word="every results set is held out")

    def test_every_record_excluded_is_refused(self):
        ids = sorted({r["a"] for r in self.good} | {r["b"] for r in self.good})
        self.refused("--battles", write_set(self.tmp.name, "good", self.good), "--exclude-troops", ",".join(ids),
                     word="every ok record names an excluded troop")

    def test_a_missing_results_file_is_refused(self):
        text = write_set(self.tmp.name, "good", self.good)
        (Path(self.tmp.name) / "good" / "results.jsonl").unlink()
        self.refused("--battles", text, word="the results file")

    def test_a_role_folder_with_one_of_its_two_files_is_refused_for_each_file(self):
        for gone in FD.ROLE_FILES:
            text = write_set(self.tmp.name, "good", self.good)
            (Path(self.tmp.name) / "good" / "roles" / "troop_roles" / gone).unlink()
            self.refused("--battles", text, word=f"has no troop_roles/{gone}")

    def test_an_ok_record_without_its_facts_is_an_input_error_and_not_a_traceback(self):
        for bad in ({}, {"a_kills": 3}, {"a_kills": "x", "b_kills": 2}):
            recs = self.good[:2] + [dict(record("n0", "n3"), facts=bad)]
            self.refused("--battles", write_set(self.tmp.name, "good", recs), word="an ok record without")
        recs = [dict(record("n0", "n3"), count_a=None)]
        self.refused("--battles", write_set(self.tmp.name, "good", recs), word="count_a")

    def test_a_malformed_ok_record_is_an_input_error_for_each_field(self):
        base = record("n0", "n3")
        nan = dict(base, facts=dict(base["facts"], a_kills=float("nan")))
        cases = ((dict(base, count_a=0), "count_a"), (dict(base, count_a="x"), "count_a"), (dict(base, count_b=True), "count_b"),
                 (dict(base, count_b=-3), "count_b"), (dict(base, key=[]), "key"), (dict(base, a=["n0"]), "a"),
                 (dict(base, b=None), "b"), (dict(base, repeat="x"), "repeat"), (nan, "a_kills"))
        for bad, word in cases:
            code, text = self.cli("--battles", write_set(self.tmp.name, "good", self.good[:2] + [bad]))
            self.assertEqual(code, 2, msg=f"{word}: {text}")
            self.assertIn("an ok record without", text)
            self.assertIn(word, text.split("without", 1)[1])
            self.assertNotIn("Traceback", text)
            self.assertFalse(self.out.exists())

    def test_a_line_that_is_not_a_json_object_is_an_input_error(self):
        for bad in ([1, 2], None, "text", 7):
            code, text = self.cli("--battles", write_set(self.tmp.name, "good", self.good[:2] + [bad]))
            self.assertEqual(code, 2, msg=f"{bad!r}: {text}")
            self.assertIn("is not a JSON object", text)
            self.assertFalse(self.out.exists())

    def test_out_naming_an_existing_file_is_refused_before_the_fit_and_leaves_the_file(self):
        target = Path(self.tmp.name) / "report.txt"
        target.write_text("keep me", encoding="utf-8")
        with mock.patch.object(FIT, "run", side_effect=AssertionError("the fit ran")):
            code, text = run_cli(["--battles", write_set(self.tmp.name, "good", self.good), "--out", str(target),
                                  "--bootstrap", "20"])
        self.assertEqual(code, 2, msg=text)
        self.assertIn("is a file", text)
        self.assertNotIn("Traceback", text)
        self.assertEqual(target.read_text(encoding="utf-8"), "keep me")

    def test_bad_numbers_are_input_errors(self):
        text = write_set(self.tmp.name, "good", self.good)
        for flag, value, word in (("--bootstrap", "0", "--bootstrap 0 is under 20"), ("--bootstrap", "19", "--bootstrap 19"),
                                  ("--folds", "0", "--folds 0 is under 2"), ("--folds", "1", "--folds 1"),
                                  ("--min-pairs", "0", "--min-pairs 0 is under the pair floor of 10"),
                                  ("--min-pairs", "9", "--min-pairs 9")):
            code, out = run_cli(["--battles", text, "--out", str(self.out), "--bootstrap", "20", flag, value])
            self.assertEqual(code, 2, msg=f"{flag} {value}: {out}")
            self.assertIn(word, out)
            self.assertNotIn("Traceback", out)
            self.assertFalse(self.out.exists())

    def test_the_pair_floor_can_be_raised_and_is_not_below_ten(self):
        text = write_set(self.tmp.name, "good", self.good)
        code, out = run_cli(["--battles", text, "--out", str(self.out), "--bootstrap", "20", "--min-pairs", "11"])
        self.assertIn(code, (0, 3), msg=out)
        self.assertEqual(json.loads((self.out / "fit_report.json").read_text(encoding="utf-8"))["settings"]["min_pairs"], 11)
        self.assertEqual(S.Settings.min_pairs, 10)
        self.assertEqual(S.Settings.outcome_pairs, 6)
        self.assertEqual((S.Settings.het_p, S.Settings.het_i2), (0.01, 0.50))

    def test_main_returns_1_and_restores_when_the_fit_leaves_a_constant_set(self):
        self.addCleanup(lambda: [setattr(C, n, v) for n, v, _ in C.ASSUMPTIONS])

        def build(_):
            C.AI_AIM_SHARE = 0.123    # a provider that leaves a constant set
            return cast()
        code, text = self.cli("--battles", write_set(self.tmp.name, "good", self.good), build=build)
        self.assertEqual(code, 1, msg=text)
        self.assertIn("INTERNAL ERROR: constants not restored after the fit: ['AI_AIM_SHARE']", text)   # the check of fit()
        self.assertEqual(C.AI_AIM_SHARE, 0.60)

    def test_main_checks_for_a_leak_after_the_run_as_well(self):
        self.addCleanup(lambda: [setattr(C, n, v) for n, v, _ in C.ASSUMPTIONS])
        head = FIT.calculator_head

        def leaky():
            C.AI_AIM_SHARE = 0.123
            return head()
        with mock.patch.object(FIT, "calculator_head", leaky):
            code, text = self.cli("--battles", write_set(self.tmp.name, "good", self.good))
        self.assertEqual((code, C.AI_AIM_SHARE), (1, 0.60), msg=text)
        self.assertIn("INTERNAL ERROR: constants not restored: ['AI_AIM_SHARE']", text)
        self.assertFalse(self.out.exists())


class InputGuardTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.out = Path(self.tmp.name) / "out"
        self.good = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6) + ring("s", 6), {}, parry=0.2)

    def test_a_blocks_root_with_no_block_folder_is_refused(self):
        empty = Path(self.tmp.name) / "empty"
        empty.mkdir()
        code, text = run_cli(["--battles", write_set(self.tmp.name, "good", self.good), "--blocks-root", str(empty),
                              "--out", str(self.out)])
        self.assertEqual(code, 2, msg=text)
        self.assertIn("holds no block folder", text)

    def test_one_results_file_given_twice_under_two_names_is_refused(self):
        one, two = write_set(self.tmp.name, "t1", self.good), write_set(self.tmp.name, "t2", self.good)
        code, text = run_cli(["--battles", one, "--battles", two, "--out", str(self.out), "--bootstrap", "20"])
        self.assertEqual(code, 2, msg=text)
        self.assertIn("sets t1 and t2 are the same results file", text)
        self.assertFalse(self.out.exists())

    def test_a_role_file_that_is_no_json_is_refused_by_its_name(self):
        text = write_set(self.tmp.name, "good", self.good)
        broken = Path(self.tmp.name) / "good" / "roles" / "troop_roles" / FD.ROLE_FILES[1]
        broken.write_text('{"a": 1,}', encoding="utf-8")
        code, out = run_cli(["--battles", text, "--out", str(self.out)])
        self.assertEqual(code, 2, msg=out)
        self.assertIn(f"{FD.ROLE_FILES[1]} is not JSON", out)

    def test_weapon_data_that_does_not_load_is_refused_with_its_reason(self):
        args = types.SimpleNamespace(game_modules=self.tmp.name, troop_data=self.tmp.name, mode="custom")
        with mock.patch.object(FM, "GameProvider", side_effect=FIT.mc.CatalogueError("missing base XML: pieces")):
            with self.assertRaisesRegex(FD.InputError, "crafted weapons of .* could not be read: missing base XML: pieces"):
                FIT.provider_of(args, {}, {})

    def test_a_results_file_written_lately_may_still_be_running(self):
        text = write_set(self.tmp.name, "good", self.good)
        results = Path(self.tmp.name) / "good" / "results.jsonl"
        self.assertTrue(FD.read_set(FD.parse_battles(text))[1].may_be_running)
        old = time.time() - 3 * 3600
        os.utime(results, (old, old))
        self.assertFalse(FD.read_set(FD.parse_battles(text))[1].may_be_running)

    def test_the_reader_figures_are_pinned(self):
        # The file that holds these figures (E:/Temp/troop-duels/night2/reads_for_fit.json) is outside the repo: this test pins
        # the literals of READER_NOISE and cannot check them against their source.
        self.assertEqual({k: v[0] for k, v in S.READER_NOISE.items()},
                         {"damage": 0.092, "parry": 0.244, "shield": 0.244, "stand_in": 0.244, "aim": 0.255, "aim_wide": 0.255,
                          "missile_shield": 0.255, "margin": 0.241})


class ShieldRatioTests(unittest.TestCase):
    """MISSILE_SHIELD_BLOCK_SHARE reads a shooter troop's hits per shot at shield foot over the same at foot with no shield."""
    SHIELD, BARE = "shooters v shield foot", "shooters v no-shield foot"

    def cell(self, measure, victim, kind, battles, limit, num, den=100.0, set_name="s", att="b0"):
        return S.Cell(measure, (set_name, att, victim), (att, victim), kind, "shooter", num, den, battles, limit_battles=limit)

    def ratio(self, shield, bare):
        return S.ShieldRatio(S.PARAMS[3], shield, bare, None, QUICK)

    def test_the_pooled_variance_of_a_side_is_the_delta_method_variance_of_the_pooled_rate(self):
        # one-battle noise 0.255 (the readers', no repeat pairs), 2 battles: 0.255^2 / 2 = 0.0325125 on the log scale
        v = 0.255 ** 2 / 2.0
        small = self.cell("ms_shield", "s0", self.SHIELD, 2, 0, 10.0, 100.0)       # rate 0.1 on 100 shots: count variance 0.045
        large = self.cell("ms_shield", "s1", self.SHIELD, 2, 0, 100.0, 1000.0)     # rate 0.1 on 1000 shots: 0.0045, under v
        bare = self.cell("ms_bare", "n0", self.BARE, 2, 0, 50.0, 500.0)            # 0.009, under v
        d = self.ratio([small, large], [bare])
        (_, variance, _, _), = d.groups(("b0", "b0"), 0.5, {S.PARRY: 0.0})
        shield = (10.0 / 110.0) ** 2 * 0.045 + (100.0 / 110.0) ** 2 * v
        self.assertAlmostEqual(variance, shield + v, places=9)
        self.assertGreater(variance, 1.0 / (1.0 / 0.045 + 1.0 / v) + v, "not the harmonic pooling of the old rows")

    def test_the_error_rows_count_every_cell_of_a_group(self):
        shield = [self.cell("ms_shield", "s0", self.SHIELD, 2, 1, 30.0), self.cell("ms_shield", "s1", self.SHIELD, 3, 0, 30.0)]
        bare = [self.cell("ms_bare", "n0", self.BARE, 4, 2, 50.0)]
        d = self.ratio(shield, bare)
        held = self.ratio([self.cell("ms_shield", "s0", self.SHIELD, 2, 0, 30.0, set_name="h"),
                           self.cell("ms_shield", "s5", self.SHIELD, 2, 0, 30.0, set_name="h", att="b5"),
                           self.cell("ms_shield", "s6", self.SHIELD, 2, 0, 30.0, set_name="h", att="b6")],
                          [self.cell("ms_bare", "n7", self.BARE, 2, 0, 50.0, set_name="h"),
                           self.cell("ms_bare", "n5", self.BARE, 2, 0, 50.0, set_name="h", att="b5"),
                           self.cell("ms_bare", "n6", self.BARE, 2, 0, 50.0, set_name="h", att="b6")])
        rows = {r["kind"]: r for r in S.error_rows(d, None, {}, {}, {}, held)}
        self.assertEqual({k: (r["cells"], r["pairs"], r["battles"], r["limit_battles"]) for k, r in rows.items()
                          if k in ("all", self.SHIELD, self.BARE)},
                         {"all": (1, 3, 9, 3), self.SHIELD: (1, 2, 5, 1), self.BARE: (1, 1, 4, 2)})
        # a held group is a replication when any of its pairs is in the fit: b0 has (b0, s0); b5 and b6 are new pairs
        self.assertEqual((rows[S.HELD_SAME]["cells"], rows[S.HELD_SAME]["pairs"], rows[S.HELD_SAME]["battles"]), (1, 2, 4))
        self.assertEqual((rows[S.HELD_NEW]["cells"], rows[S.HELD_NEW]["pairs"], rows[S.HELD_NEW]["battles"]), (2, 4, 8))

    def test_the_distinct_twin_count_reads_the_shield_cells_only(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, cross("b", "s", 10) + cross("b", "n", 10, 1), {}))
        self.assertEqual(report["measures"]["missile_shield"]["profile"]["distinct_twin_values"], len(S.grid_of((0.05, 0.95), 41)))


class ReviewFixTests(unittest.TestCase):
    def test_a_record_with_no_damage_figure_leaves_the_damage_minimum_unread(self):
        recs = FM.synthesise(PROVIDER, CUSTOM, ring("n", 6), {}, parry=0.2)
        for rec in recs:
            for name in ("a_dmg", "b_dmg"):
                rec["facts"].pop(name)
        report = fit(recs)
        damage = report["diagnostics"]["damage_per_landed_blow"]
        self.assertEqual((damage["grid_minimum_cut"], damage["grid_minimum_uncut"]), (None, None))
        self.assertIn("none uncut and none cut", FIT.render(S.rounded(dict(report, sets=[], blocks_waiting=[]))))

    def test_units_csv_has_the_observed_hits_per_shot_at_a_shield_and_each_arms_cap_flag(self):
        report = fit(FM.synthesise(PROVIDER, CUSTOM, cross("b", "s", 3) + cross("b", "n", 3, 1), {}))
        unit = next(u for u in report["units"] if (u["a"], u["b"]) == ("b0", "s0"))
        self.assertIsNotNone(unit["a_observed_hits_per_shot"])           # b0 shoots s0: an ms_shield cell
        bare = next(u for u in report["units"] if (u["a"], u["b"]) == ("b0", "n1"))
        self.assertIsNotNone(bare["a_observed_hits_per_shot"])
        self.assertNotIn("both_kill_times_at_the_cap", unit)
        self.assertIn("both_kill_times_at_the_cap_before", unit)
        self.assertIn("both_kill_times_at_the_cap_after", unit)

    def test_sign_agreement_is_scored_only_on_equal_count_pools_and_not_on_the_limit_row(self):
        mirrors = [(f"n{k}", 30, f"n{k}", 20) for k in range(6)]
        recs = FM.synthesise(PROVIDER, CUSTOM, ring("n", 8) + mirrors, {}, slope=0.8, lam=1.5)
        for rec in recs:
            if (rec["a"], rec["b"], rec["repeat"]) == ("n0", "n1", 2):
                rec["facts"].update(ended="limit", winner="none", a_kills=0, b_kills=0)
        outcome = fit(recs)["outcome"]
        self.assertIsNotNone(outcome["rows"][0]["sign_agreement_on_clear_pairs"])
        unequal = [r for r in outcome["other_rows"] if r["kind"].startswith("unequal counts")]
        limit = [r for r in outcome["other_rows"] if "limit" in r["kind"]]
        self.assertTrue(unequal and limit)
        for r in unequal + limit:
            self.assertIsNone(r["sign_agreement_on_clear_pairs"], msg=r["kind"])

    def test_the_riders_note_names_the_count_exponent_that_was_used(self):
        mirrors = [(f"n{k}", 30, f"n{k}", 20) for k in range(6)]
        recs = (FM.synthesise(PROVIDER, CUSTOM, ring("n", 8) + mirrors, {}, slope=0.8, lam=1.5)
                + FM.synthesise(PROVIDER, CUSTOM, cross("n", "r", 4) + [("n0", 30, "r0", 20)], {}, slope=0.8, lam=1.5))
        outcome = fit(recs)["outcome"]
        lam = outcome["count_exponent"]["value"]
        self.assertIsNotNone(lam)
        riders = next(r for r in outcome["other_rows"] if r["kind"] == "riders")
        self.assertIn(f"unequal counts scored at count exponent {lam:g}", riders["note"])
        without = fit(FM.synthesise(PROVIDER, CUSTOM, ring("n", 8) + cross("n", "r", 4) + [("n0", 30, "r0", 20)], {}, slope=0.8))
        riders = next(r for r in without["outcome"]["other_rows"] if r["kind"] == "riders")
        self.assertIn("unequal counts scored at count exponent 1", riders["note"])


if __name__ == "__main__":
    unittest.main()
