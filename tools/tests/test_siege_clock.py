#!/usr/bin/env python3
"""Tests for tools/sim/siege_ai/siege_clock.py: hand-worked fidelity cases, the what-if options, the shipped-value
reads and the --check rule.

The fidelity cases carry literals worked by hand from the engine lines (steps in the comments), not from the simulator's own
functions. The rows that need the live map are skipped on a machine without it.

Run:  python -W ignore -m unittest tools.tests.test_siege_clock
"""
import contextlib
import importlib.util
import io
import json
import os
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from dataclasses import replace
from unittest import mock

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPT = os.path.join(TOOLS, "sim", "siege_ai", "siege_clock.py")
spec = importlib.util.spec_from_file_location("siege_clock", SCRIPT)
sc = importlib.util.module_from_spec(spec)
sys.modules["siege_clock"] = sc
spec.loader.exec_module(sc)

CFG = {"townBaseFood": 30, "castleBaseFood": 10, "villageFoodMultiplier": 8, "flatFoodBonus": 5,
       "hinterlandFoodPerProsperity": 0.02, "prosperityFoodDivisor": 45, "garrisonFoodDivisor": 20,
       "foodStocksUpperLimit": 300, "castleFoodStockUpperLimitBonus": 150}
KNOBS = sc.Knobs(cfg=CFG, ration=1.0, town_bonus=0.0, starve_clock=True)
TOWN = {"name": "T", "castle": False, "prosperity": 4500.0, "garrison": 400, "walls": 2, "store_level": 1,
        "waterworks": 0, "villages": [{"hearth": 404}], "free_garrison": False, "food_trait": 0.0}
CASTLE = {"name": "C", "castle": True, "prosperity": 900.0, "garrison": 200, "walls": 1, "store_level": 0,
          "waterworks": 0, "villages": [{"hearth": 404}], "free_garrison": False, "food_trait": 0.0}
LIVE = sc.gs.ls.live_data_present()


def ends(fort, knobs):
    return sc.simulate(fort, sc.weak_besieger(fort), knobs)


class FidelityTests(unittest.TestCase):
    def test_case_1_fort_food(self):
        # Town P=4420, garrison 400, warehouse 3 (+500), waterworks 2 (-10 percent): cap = 300 + 500 = 800.
        # use = (4420/45 + 400/20) x 0.9 = (98.222222 + 20) x 0.9 = 106.4 a day. After 3 days 800 - 319.2 = 480.8,
        # after 7 days 55.2; day 8 clamps to 0, so the food is out on day 8 and prosperity falls (int)(-106.4) x 0.5 = -53: 4367.
        fort = dict(TOWN, prosperity=4420.0, store_level=3, waterworks=2)
        fc = sc.siege_food_change(fort, 4420.0, 400, KNOBS)
        self.assertAlmostEqual(fc, -106.4, places=6)
        self.assertAlmostEqual(sc.store_cap(fort, KNOBS), 800.0, places=6)
        self.assertAlmostEqual(sc.store_cap(fort, KNOBS) + 3 * fc, 480.8, places=6)
        r = sc.simulate(fort, 10, replace(KNOBS, starve_clock=False), horizon_days=8)
        self.assertEqual(r["food_out"], 8)
        self.assertAlmostEqual(r["prosperity_end"], 4367.0, places=6)

    def test_case_2_assault(self):
        # Hour 120, walls 2, ram and one tower built. advantage = (1 + 4 + 1) / (1 + 0.25 + 0.16 + 0.16) = 6 / 1.57 = 3.821656.
        # exponent = 0.8 - (120 - 96) x 0.02 = 0.32; 3.821656^0.32 = e^(0.32 x 1.340684) = e^0.429019 = 1.535750.
        adv = sc.settlement_advantage(2, True, 1)
        self.assertAlmostEqual(adv, 3.821656050955414, places=6)
        e = sc.assault_exponent(120.0, True, True, False, None)
        self.assertAlmostEqual(e, 0.32, places=6)
        self.assertAlmostEqual(adv ** e, 1.5357499553, places=6)
        self.assertAlmostEqual(adv ** sc.assault_exponent(0.0, True, True, False, None), 2.9228146695, places=6)

    def test_case_3_starving_on_a_ration(self):
        # Town P=7000, garrison 200, waterworks 3 (-15 percent), ration 0.5: it eats (155.556 x 0.5 + 10) x 0.85 = 74.611 a day.
        # The rationed meal alone is 155.556 x 0.5 x 0.85 = 66.111, so the garrison's 8.5 are missing and it starves.
        # With no garrison it eats just that meal, inside the 0.01 margin: not starving.
        fort = dict(TOWN, prosperity=7000.0, waterworks=3)
        knobs = replace(KNOBS, ration=0.5)
        fc = sc.siege_food_change(fort, 7000.0, 200, knobs)
        self.assertAlmostEqual(fc, -74.611111, places=5)
        self.assertTrue(sc.garrison_starving(0.0, fc, fort, 7000.0, knobs))
        self.assertFalse(sc.garrison_starving(1.0, fc, fort, 7000.0, knobs))
        self.assertFalse(sc.garrison_starving(0.0, sc.siege_food_change(fort, 7000.0, 0, knobs), fort, 7000.0, knobs))

    def test_a_free_garrison_gets_its_food_back_under_siege_and_in_peace(self):
        # P=4500, 400 men, ration 0.25: it eats 100 x 0.25 + 20 = 45 a day, and the refund of a free garrison gives 20 back.
        fort = dict(TOWN, free_garrison=True)
        self.assertAlmostEqual(sc.siege_food_change(TOWN, 4500.0, 400, replace(KNOBS, ration=0.25)), -45.0, places=6)
        self.assertAlmostEqual(sc.siege_food_change(fort, 4500.0, 400, replace(KNOBS, ration=0.25)), -25.0, places=6)
        self.assertAlmostEqual(sc.refill_days(fort, KNOBS)[0] - sc.refill_days(TOWN, KNOBS)[0], 20.0, places=6)

    def test_a_food_trait_is_a_line_on_the_garrison_term_that_waterworks_does_not_scale(self):
        # P=4500, 400 men, ration 0.25, waterworks 2 (-10 percent): (25 + 20) x 0.9 = 40.5 a day. Hungry Garrisons adds 0.25 x 20 = 5,
        # Lean Rations takes 0.20 x 20 = 4, in peace too; a free garrison has neither line.
        quarter = replace(KNOBS, ration=0.25)
        town = dict(TOWN, waterworks=2)
        hungry, lean = dict(town, food_trait=0.25), dict(town, food_trait=-0.20)
        self.assertAlmostEqual(sc.siege_food_change(town, 4500.0, 400, quarter), -40.5, places=6)
        self.assertAlmostEqual(sc.siege_food_change(hungry, 4500.0, 400, quarter), -45.5, places=6)
        self.assertAlmostEqual(sc.siege_food_change(lean, 4500.0, 400, quarter), -36.5, places=6)
        self.assertAlmostEqual(sc.refill_days(hungry, KNOBS)[0] - sc.refill_days(town, KNOBS)[0], -5.0, places=6)
        free = dict(hungry, free_garrison=True)
        self.assertAlmostEqual(sc.siege_food_change(free, 4500.0, 400, quarter), -20.5, places=6)

    def test_case_4_starving_in_a_castle_reads_the_engines_own_limit(self):
        # Castle P=900, no ration: the limit is 900/45 = 20 a day. 200 men eat 10 more, so it starves; with waterworks 3 and
        # 40 men it eats (20 + 2) x 0.85 = 18.7, under the limit, so the engine does not call it starving.
        self.assertTrue(sc.garrison_starving(0.0, -30.0, CASTLE, 900.0, replace(KNOBS, ration=0.25)))
        self.assertFalse(sc.garrison_starving(0.0, -18.7, dict(CASTLE, waterworks=3), 900.0, replace(KNOBS, ration=0.25)))


class ClockRuleTests(unittest.TestCase):
    def test_the_starve_clock_counts_from_the_food_out_the_vanilla_clock_from_the_siege_start(self):
        self.assertAlmostEqual(sc.assault_exponent(500.0, True, True, True, None), 0.8, places=6)
        self.assertAlmostEqual(sc.assault_exponent(500.0, True, True, True, 120.0), 0.32, places=6)
        self.assertAlmostEqual(sc.assault_exponent(120.0, True, True, False, None), 0.32, places=6)

    def test_without_a_ram_or_a_tower_the_exponent_is_scaled_up_by_1_25_each(self):
        self.assertAlmostEqual(sc.assault_exponent(0.0, False, False, False, None), 0.8 * 1.25 * 1.25, places=6)

    def test_the_vanilla_clock_ends_a_siege_far_sooner_than_the_starve_clock(self):
        self.assertEqual(ends(TOWN, replace(KNOBS, starve_clock=False))["end_day"], 5)
        self.assertEqual(ends(CASTLE, replace(KNOBS, starve_clock=False))["end_day"], 6)
        self.assertEqual(ends(TOWN, KNOBS)["end_day"], 9)
        self.assertEqual(ends(CASTLE, KNOBS)["end_day"], 20)

    def test_a_fed_fort_is_not_assaulted_by_a_besieger_no_stronger_than_its_defenders(self):
        self.assertEqual(sc.assault_chance_per_check(100.0, 100.0, 2, True, 1, 0.0, 0.0, True, None), 0.0)


class OptionTests(unittest.TestCase):
    def test_the_town_ration_lengthens_a_town_siege_and_never_touches_a_castle(self):
        rationed = replace(KNOBS, ration=0.25)
        self.assertEqual(ends(TOWN, rationed)["end_day"], 14)
        self.assertEqual(ends(CASTLE, rationed)["end_day"], ends(CASTLE, KNOBS)["end_day"])
        # P=4500: 4500/45 = 100 a day plus 400/20 = 20: -120; rationed 25 plus 20: -45. A castle keeps -(900/45 + 200/20) = -30.
        self.assertAlmostEqual(sc.siege_food_change(TOWN, 4500.0, 400, KNOBS), -120.0, places=6)
        self.assertAlmostEqual(sc.siege_food_change(TOWN, 4500.0, 400, rationed), -45.0, places=6)
        self.assertAlmostEqual(sc.siege_food_change(CASTLE, 900.0, 200, rationed), -30.0, places=6)

    def test_the_town_bonus_adds_to_a_town_store_only(self):
        bonus = replace(KNOBS, town_bonus=900.0)
        self.assertAlmostEqual(sc.store_cap(TOWN, bonus), 300 + 100 + 900, places=6)
        self.assertAlmostEqual(sc.store_cap(CASTLE, bonus), 300 + 150, places=6)
        self.assertEqual(ends(TOWN, bonus)["end_day"], 16)
        self.assertEqual(ends(CASTLE, bonus)["end_day"], 20)

    def test_the_ration_and_the_bonus_together(self):
        self.assertEqual(ends(TOWN, replace(KNOBS, ration=0.25, town_bonus=900.0))["end_day"], 34)

    def test_the_garrison_divisor_changes_what_the_garrison_eats(self):
        # 900/45 = 20; 200/20 = 10 gives -30, 200/30 = 6.666667 gives -26.666667.
        thirty = replace(KNOBS, cfg=dict(CFG, garrisonFoodDivisor=30))
        self.assertAlmostEqual(sc.siege_food_change(CASTLE, 900.0, 200, KNOBS), -30.0, places=6)
        self.assertAlmostEqual(sc.siege_food_change(CASTLE, 900.0, 200, thirty), -26.666667, places=6)
        self.assertEqual(ends(CASTLE, thirty)["end_day"], 22)

    def test_the_garrison_is_the_size_limit_of_the_rank_and_the_traits_times_the_scale(self):
        # A crown town of a Strong Walls realm: 400 x (1 + 0.85 + 0.15) = 800 men; a standard castle of a Few Defenders realm that is
        # hungry: 200 x (1 + 0.30 - 0.15) = 230 men. Times 1.5: 1,200 and 345. The castle eats 900/45 + 345/20 x 1.25 = 41.5625 a day.
        gs = sc.gs
        garrison = gs.Knobs({"enabled": True, "limitBonusStandard": 0.3, "limitBonusKey": 0.5, "limitBonusCrown": 0.85}, CFG)
        facts = {"t": {"tier": "crown", "traits": gs.Traits(limit=0.15)}, "c": {"tier": "standard", "traits": gs.Traits(limit=-0.15, food=0.25)}}
        scaled = sc.with_garrison({"t": TOWN, "c": CASTLE}, 1.5, garrison, facts)
        self.assertAlmostEqual(scaled["t"]["garrison"], 1200.0, places=6)
        self.assertAlmostEqual(scaled["c"]["garrison"], 345.0, places=6)
        self.assertAlmostEqual(sc.siege_food_change(scaled["c"], 900.0, scaled["c"]["garrison"], KNOBS), -41.5625, places=6)

    def test_the_castle_base_food_moves_the_refill_days_and_not_the_end_day(self):
        # Pre-siege balance = 10 + 5 + (404 hearth: level 1, (1+1) x 8 = 16) + 900 x 0.02 - (900/45 + 200/20) = 19 a day.
        balance, days = sc.refill_days(CASTLE, KNOBS)
        self.assertAlmostEqual(balance, 19.0, places=6)
        self.assertAlmostEqual(days, 450 / 19.0, places=6)
        eighteen = replace(KNOBS, cfg=dict(CFG, castleBaseFood=18))
        balance18, days18 = sc.refill_days(CASTLE, eighteen)
        self.assertAlmostEqual(balance18, 27.0, places=6)
        self.assertAlmostEqual(days18, 450 / 27.0, places=6)
        self.assertEqual(ends(CASTLE, eighteen)["end_day"], ends(CASTLE, KNOBS)["end_day"])

    def test_a_fort_that_never_refills_has_no_refill_days(self):
        poor = dict(CASTLE, prosperity=9000.0, villages=[])
        balance, days = sc.refill_days(poor, KNOBS)
        self.assertLess(balance, 0)
        self.assertIsNone(days)


class HorizonTests(unittest.TestCase):
    def test_a_siege_nothing_ends_returns_the_horizon_day(self):
        self.assertEqual(sc.end_day(TOWN, replace(KNOBS, town_bonus=1e9, starve_clock=True)), sc.HORIZON_DAYS)


class ShippedValueTests(unittest.TestCase):
    def write(self, tmp, name, data):
        path = os.path.join(tmp, name)
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(data, fh)
        return path

    def test_knobs_come_from_the_two_config_files_not_from_the_script(self):
        with tempfile.TemporaryDirectory() as tmp:
            food = self.write(tmp, "food.json", dict(CFG, garrisonFoodDivisor=77, castleBaseFood=3))
            clock = {"starveClock": False, "townSiegeRation": 0.5, "townFoodStockBonus": 123}
            with mock.patch.object(sc, "FOOD_CONFIG_PATH", food), mock.patch.object(sc.sv, "load_siege_clock", return_value=clock):
                k = sc.shipped_knobs()
        self.assertEqual((k.cfg["garrisonFoodDivisor"], k.cfg["castleBaseFood"]), (77, 3))
        self.assertEqual((k.ration, k.town_bonus, k.starve_clock), (0.5, 123, False))

    def test_each_option_overrides_only_its_own_value(self):
        base = sc.shipped_knobs()
        for over, expected in (({"garrison_div": 31}, replace(base, cfg=dict(base.cfg, garrisonFoodDivisor=31))),
                               ({"castle_base_food": 18}, replace(base, cfg=dict(base.cfg, castleBaseFood=18))),
                               ({"town_bonus": 321}, replace(base, town_bonus=321)),
                               ({"ration": 0.4}, replace(base, ration=0.4))):
            with self.subTest(over=over):
                self.assertEqual(sc.shipped_knobs(over), expected)
                self.assertNotEqual(expected, base)
        self.assertEqual(sc.shipped_knobs({"ration": None}), base)

    def test_the_shipped_files_read_the_files_in_the_module_data(self):
        self.assertTrue(sc.FOOD_CONFIG_PATH.replace("\\", "/").endswith("ModuleData/settlement_food/settlement_food_config.json"))
        k = sc.shipped_knobs()
        with open(os.path.join(sc.sv.MODULE_DATA, "configs", "siege_clock.json"), encoding="utf-8-sig") as fh:
            clock = json.load(fh)
        self.assertEqual((k.ration, k.town_bonus, k.starve_clock),
                         (clock["townSiegeRation"], clock["townFoodStockBonus"], clock["starveClock"]))


class CheckRuleTests(unittest.TestCase):
    OK = {"a": ([40, 42, 44], [25, 26]), "b": ([45], [30])}

    def test_a_clock_that_holds_reports_nothing(self):
        self.assertEqual(sc.check(self.OK), [])

    def test_a_realm_whose_median_castle_outlasts_its_median_town_is_named(self):
        problems = sc.check({"a": ([40, 42, 44], [25, 26]), "gondor": ([40, 42], [46, 50, 52])})
        self.assertEqual(len(problems), 1)
        self.assertIn("gondor", problems[0])
        self.assertIn("longer than its median town siege", problems[0])

    def test_equal_medians_pass(self):
        self.assertEqual(sc.check({"a": ([40], [40])}), [])

    def test_a_one_day_longer_castle_median_fails(self):
        self.assertEqual(len(sc.check({"a": ([40], [41])})), 1)

    def test_a_realm_with_castles_and_no_town_is_not_compared(self):
        self.assertEqual(sc.check({"a": ([], [60]), "b": ([40], [20])}), [])

    def test_the_map_median_town_must_be_35_to_50_inclusive(self):
        for median, ok in ((34, False), (35, True), (50, True), (51, False)):
            with self.subTest(median=median):
                problems = sc.check({"a": ([median], [])})
                self.assertEqual(problems == [], ok, problems)

    def test_the_map_median_is_over_every_town_not_the_median_of_realm_medians(self):
        self.assertEqual(sc.check({"a": ([30, 30, 30], []), "b": ([60], [])}), ["map median town siege 30 days is outside 35 to 50"])

    def test_both_failures_are_reported_together(self):
        self.assertEqual(len(sc.check({"a": ([20], [90])})), 2)


class MainTests(unittest.TestCase):
    def run_main(self, argv):
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            code = sc.main(argv)
        return code, out.getvalue(), err.getvalue()

    def test_without_the_live_map_it_exits_2_and_names_the_files(self):
        with mock.patch.object(sc.gs.ls, "missing_data", return_value=["E:/x/settlements.xml"]):
            for argv in ([], ["--check"]):
                code, _, err = self.run_main(argv)
                self.assertEqual(code, 2)
                self.assertIn("settlements.xml", err)

    def test_without_the_distance_cache_of_the_garrison_weights_it_exits_2(self):
        with mock.patch.object(sc.sv, "missing_live_data", return_value=[]), \
                mock.patch.object(sc.gs.ls, "DISTANCE_CACHE", "E:/x/no_such_cache.bin"):
            code, _, err = self.run_main(["--check"])
        self.assertEqual(code, 2)
        self.assertIn("no_such_cache.bin", err)

    def test_a_gap_in_the_map_data_exits_2_and_names_it(self):
        """garrison_sim.py refuses such a map, and the clock takes its garrisons from there: a pass would judge the rest of it."""
        gaps = ["gondor: in fort_tiers.json, with no fort on the map", "c9: no feats for its owner's culture 'x'"]
        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), \
                mock.patch.object(sc.gs, "live_realms", return_value=({}, gaps)):
            for argv in ([], ["--check"]):
                with self.subTest(argv=argv):
                    code, out, err = self.run_main(argv)
                    self.assertEqual((code, out), (2, ""))
                    for gap in gaps:
                        self.assertIn(gap, err)

    def test_a_map_without_towns_or_without_castles_checks_nothing_and_exits_2(self):
        for forts in ({}, {"t": TOWN}, {"c": CASTLE}):
            for argv in ([], ["--check"]):
                with self.subTest(forts=list(forts), argv=argv), mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), \
                        mock.patch.object(sc, "load_forts", return_value=forts), \
                        mock.patch.object(sc, "realm_medians", return_value={"a": ([40], [25])}):
                    code, out, err = self.run_main(argv)
                    self.assertEqual((code, out), (2, ""))
                    self.assertIn("nothing was checked", err)

    def test_check_exits_1_on_a_problem_and_0_when_the_clock_holds(self):
        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), \
                mock.patch.object(sc, "load_forts", return_value={"t": TOWN, "c": CASTLE}):
            with mock.patch.object(sc, "realm_medians", return_value={"a": ([40], [60])}):
                code, out, _ = self.run_main(["--check"])
                self.assertEqual(code, 1)
                self.assertIn("longer than its median town siege", out)
            with mock.patch.object(sc, "realm_medians", return_value={"a": ([40], [25])}):
                self.assertEqual(self.run_main(["--check"])[0], 0)

    def test_the_report_puts_the_town_and_castle_medians_in_their_own_columns(self):
        with mock.patch.object(sc, "named_cases", return_value={"case": TOWN}):
            text = sc.report({}, KNOBS, {"gondor": ([40, 44], [25]), "x": ([], [30])})
        self.assertIn("| gondor | 2 | 42 | 1 | 25 |", text)
        self.assertIn("| x | 0 | - | 1 | 30 |", text)
        self.assertIn("Map: 2 towns, median 42; 2 castles, median 27.5.", text)
        self.assertIn("| case | T | ", text)

    def test_without_check_it_prints_the_report_and_exits_0(self):
        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]),                 mock.patch.object(sc, "load_forts", return_value={"t": TOWN, "c": CASTLE}),                 mock.patch.object(sc, "realm_medians", return_value={"a": ([40], [25])}),                 mock.patch.object(sc, "named_cases", return_value={"case": TOWN}):
            code, out, err = self.run_main([])
        self.assertEqual((code, err), (0, ""))
        self.assertIn("| a | 1 | 40 | 1 | 25 |", out)

    def test_every_option_reaches_the_knobs_and_the_garrison(self):
        seen = {}

        def fake_forts(scale):
            seen["scale"] = scale
            return {"t": TOWN, "c": CASTLE}

        def fake_medians(forts, knobs):
            seen["knobs"] = knobs
            return {"a": ([40], [25])}

        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), \
                mock.patch.object(sc, "load_forts", side_effect=fake_forts), \
                mock.patch.object(sc, "realm_medians", side_effect=fake_medians):
            code, _, _ = self.run_main(["--check", "--garrison-scale", "1.5", "--garrison-div", "30",
                                        "--castle-base-food", "18", "--town-bonus", "700", "--ration", "0.3"])
        self.assertEqual(code, 0)
        k = seen["knobs"]
        self.assertEqual((seen["scale"], k.cfg["garrisonFoodDivisor"], k.cfg["castleBaseFood"], k.town_bonus, k.ration),
                         (1.5, 30, 18, 700, 0.3))

    def test_a_bad_option_value_is_a_usage_error_with_exit_2(self):
        for argv in (["--ration", "1.5"], ["--ration", "-0.1"], ["--garrison-scale", "0"], ["--garrison-div", "-1"],
                     ["--town-bonus", "nan"], ["--castle-base-food", "inf"], ["--ration", "x"]):
            with self.subTest(argv=argv), contextlib.redirect_stderr(io.StringIO()):
                with self.assertRaises(SystemExit) as cm:
                    sc.main(argv)
                self.assertEqual(cm.exception.code, 2)


@unittest.skipUnless(LIVE, "the live TAOM_Map is not on this machine")
class LiveMapTests(unittest.TestCase):
    """The four named cases and a realm on the shipped values, with the garrisons of garrison-strength.md (2026-12-02)."""

    @classmethod
    def setUpClass(cls):
        cls.knobs = sc.shipped_knobs()
        cls.forts = sc.load_forts()

    def test_the_four_named_cases_end_on_the_sized_days(self):
        days = {name: sc.simulate(f, sc.weak_besieger(f), self.knobs)["end_day"]
                for name, f in sc.named_cases(self.forts, self.knobs).items()}
        self.assertEqual(days, {"median Gondor town": 42, "median Gondor castle": 27, "Minas Tirith": 42, "small orc castle": 31})

    def test_gondor_towns_and_castles(self):
        towns, castles = sc.realm_medians(self.forts, self.knobs)["empire_w"]
        self.assertEqual((len(towns), sc.sv.median(towns), len(castles), sc.sv.median(castles)), (11, 43, 16, 27.5))

    def test_the_free_garrisons_are_the_forts_of_the_realm_the_config_names(self):
        free = {f["kingdom"] for f in self.forts.values() if f["free_garrison"]}
        self.assertEqual(free, {"bluecraig"})
        self.assertTrue(all(f["free_garrison"] for f in self.forts.values() if f["kingdom"] == "bluecraig"))

    def test_the_shipped_clock_passes_its_own_check(self):
        self.assertEqual(sc.check(sc.realm_medians(self.forts, self.knobs)), [])

    def test_a_ration_of_one_and_no_bonus_breaks_the_town_median_range(self):
        knobs = sc.shipped_knobs({"ration": 1.0, "town_bonus": 0.0})
        problems = sc.check(sc.realm_medians(self.forts, knobs))
        self.assertTrue(any("outside 35 to 50" in p for p in problems), problems)

    def test_every_realm_is_listed_with_its_town_and_castle_count(self):
        by_realm = sc.realm_medians(self.forts, self.knobs)
        path = os.path.join(sc.sv.GAME, "TAOM_Map", "ModuleData", "settlements.xml")
        kinds = [t.get("is_castle") == "true" for t in ET.parse(path).getroot().iter("Town")]
        self.assertEqual(sum(len(t) for t, _ in by_realm.values()), kinds.count(False))
        self.assertEqual(sum(len(c) for _, c in by_realm.values()), kinds.count(True))


if __name__ == "__main__":
    unittest.main()
