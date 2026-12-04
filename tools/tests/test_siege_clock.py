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
        "waterworks": 0, "villages": [{"hearth": 404}], "free_garrison": False, "food_trait": 0.0, "hold": 0.0}
CASTLE = {"name": "C", "castle": True, "prosperity": 900.0, "garrison": 200, "walls": 1, "store_level": 0,
          "waterworks": 0, "villages": [{"hearth": 404}], "free_garrison": False, "food_trait": 0.0, "hold": 0.0}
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


    def test_case_5_ranged_engines_and_fallen_walls_lower_the_advantage(self):
        # Walls 2, a ram, one tower and four onagers: 6 / (1 + 0.25 + 0.16 + 0.16 + 4 x 0.08) = 6 / 1.89 = 3.174603.
        # With both wall sections down the 4 + (2 - 1) = 5 counts a quarter: (1 + 1.25) / 1.89 = 1.190476.
        self.assertAlmostEqual(sc.settlement_advantage(2, True, 1, 4), 3.1746031746, places=6)
        self.assertAlmostEqual(sc.settlement_advantage(2, True, 1, 4, True), 1.1904761905, places=6)

    def test_case_6_four_onagers_break_the_walls(self):
        # 10,000 men build 100 man-days a day, 4.1667 an hour. Preparations 48: 12 hours, ram 12: 3, tower 16: 4, each onager 20: 5,
        # so the onagers shoot from hour 23, 28, 33 and 38 on (from 0). One does 14 x 640 x 0.62 / 24 = 231.4667 an hour; walls 1 have 30,000
        # points: 129.608 onager hours. At hour h there are 4h + 4 - (23 + 28 + 33 + 38) = 4h - 118, so h = 62, day 3.
        # At 0.06 of the hits 2,160.1 onager hours: h = 570, day 24. The fort has food for ever and five times the men.
        strong = dict(TOWN, walls=1, garrison=50000, free_garrison=True)
        fed = replace(KNOBS, town_bonus=1e9)
        camp = sc.STRATEGIES["BreachWalls"]
        self.assertEqual(sc.simulate(strong, 10000, fed, horizon_days=30, engines=camp)["walls_down"], 3)
        self.assertEqual(sc.simulate(strong, 10000, replace(fed, wall_hits=0.06), horizon_days=30, engines=camp)["walls_down"], 24)
        self.assertIsNone(sc.simulate(strong, 10000, replace(fed, wall_hits=0.0), horizon_days=30, engines=camp)["walls_down"])

    def test_case_7_the_storm_caution_is_a_power_on_the_advantage(self):
        # Walls 2, a ram and one tower: 3.821656. The rule's own exponent 0.8 gives a limit of 2.9228 times the defenders;
        # a caution of 1.25 makes it 3.821656^(1.25 x 0.8) = 3.821656.
        def chance(camp, caution):
            return sc.assault_chance_per_check(camp, 1.0, 2, True, 1, 0.0, 0.0, True, None, caution=caution)
        self.assertEqual(chance(2.92, 1.0), 0.0)
        self.assertGreater(chance(2.93, 1.0), 0.0)
        self.assertEqual(chance(3.82, 1.25), 0.0)
        self.assertGreater(chance(3.83, 1.25), 0.0)

    def test_case_8_four_trebuchets_break_the_walls_of_each_level(self):
        # 10,000 men, 4.1667 man-days an hour: preparations 12 hours, ram 3, tower 4, each trebuchet 24 man-days = 5.76 hours, so a little over 5:
        # the last one stands on hour 42 of the hourly count. One does 10 x 1360 x 0.58 / 24 = 328.6667 an hour. Walls 3 have 67,000 points: 203.85
        # trebuchet hours, so hour 83 (day 4); at 0.06 3,397.6 hours, hour 882 (day 37). Walls 2, 50,000 points: 152.1 hours, day 3, and 2,535.5, day 28.
        strong = dict(TOWN, garrison=50000, free_garrison=True)
        fed = replace(KNOBS, town_bonus=1e9)
        for walls, whole, share in ((2, 3, 28), (3, 4, 37)):
            with self.subTest(walls=walls):
                fort = dict(strong, walls=walls)
                wear = sc.STRATEGIES["WearOutDefenders"]
                self.assertEqual(sc.simulate(fort, 10000, fed, horizon_days=60, engines=wear)["walls_down"], whole)
                self.assertEqual(sc.simulate(fort, 10000, replace(fed, wall_hits=0.06), horizon_days=60, engines=wear)["walls_down"], share)

    def test_case_9_the_chance_of_one_check_with_every_engine(self):
        # Walls 2, a ram, two towers, four ranged engines: advantage 6 / (1 + 0.25 + 0.16 + 0.24 + 0.32) = 6 / 1.97 = 3.045685. To the power 0.8:
        # e^(0.8 x 1.113726) = e^0.890981 = 2.437519. Ratio 10 / 2.437519 = 4.102532, times min(3, 7) / 3 = 1. num8 = 0 + 0.25 x (5 - 7) = -0.5:
        # 1 - 0.85 x 0.25 = 0.7875. 4.102532 x 0.7875 x 0.1 = 0.323074. With one tower: 6 / 1.89 = 3.174603, 2.519602, ratio 3.968880; num8 = 0.25 x
        # (5 - 6) = -0.25: 1 - 0.85 x 0.0625 = 0.946875; 0.375803 (rounded steps; the exact chain gives 0.375786).
        def chance(towers):
            return sc.assault_chance_per_check(10, 1, 2, True, towers, 0, 0, True, None, ranged=4)
        self.assertAlmostEqual(chance(2), 0.32307, places=4)
        self.assertAlmostEqual(chance(1), 0.37579, places=4)

    def test_case_10_the_siege_passes_the_caution_and_its_ranged_engines_to_the_storm_rule(self):
        # A fed fort of walls 2 whose walls never break, a camp of 3.3 times the defenders, caution 1.25. A ram and one tower: the limit is
        # 3.82, never. With four onagers or four trebuchets the advantage is 3.174603 and the limit 3.17: the storm comes when the fourth one stands.
        fed = replace(KNOBS, town_bonus=1e9, storm_caution=1.25, wall_hits=0.0)
        camp = 3.3 * sc.defender_power(TOWN)
        def end(engines):
            return sc.simulate(TOWN, camp, fed, horizon_days=60, engines=engines)["end_day"]
        self.assertIsNone(end(("ram", "tower")))
        self.assertIsNone(end(("ram", "tower") + ("onager",) * 3))
        onagers, trebuchets = end(sc.STRATEGIES["BreachWalls"]), end(sc.STRATEGIES["WearOutDefenders"])
        self.assertLess(onagers, 10)
        self.assertLessEqual(onagers, trebuchets)

    def test_case_11_the_caution_falls_in_a_straight_line_to_one(self):
        # 3 to 1 in 20 days for a castle, in 40 for a town: day 5 is a quarter of the castle's way, 3 - 2 x 0.25 = 2.5, and an eighth of the town's, 2.75.
        knobs = replace(KNOBS, storm_caution=3.0, caution_days_castle=20, caution_days_town=40)
        for castle, day, expected in ((True, 0, 3.0), (True, 5, 2.5), (True, 20, 1.0), (True, 90, 1.0), (False, 5, 2.75), (False, 30, 1.5), (False, 40, 1.0)):
            with self.subTest(castle=castle, day=day):
                self.assertAlmostEqual(sc.caution_on(day, castle, knobs), expected, places=9)
        self.assertEqual(sc.caution_on(90, True, replace(KNOBS, storm_caution=1.5)), 1.5, "0 days: the caution does not fall")

    def test_case_12_the_siege_asks_the_caution_of_its_own_day(self):
        # A fed fort whose walls never break, walls 2, a ram and one tower, a camp of 4.2 times the defenders. The limit is 3.821656^(0.8 c): 2.92 at c = 1,
        # 4.2 at c = ln 4.2 / (0.8 x 1.340684) = 1.435085 / 1.072547 = 1.338. A caution from 3 to 1 in 40 days passes 1.338 on day 40 x 1.662 / 2 = 33.2.
        fed = replace(KNOBS, town_bonus=1e9, wall_hits=0.0, storm_caution=3.0, caution_days_town=40, caution_days_castle=7)
        end = sc.simulate(TOWN, 4.2 * sc.defender_power(TOWN), fed, horizon_days=60)["end_day"]
        self.assertGreaterEqual(end, 34)
        self.assertLessEqual(end, 36)
        self.assertIsNone(sc.simulate(TOWN, 4.2 * sc.defender_power(TOWN), replace(fed, caution_days_town=0), horizon_days=60)["end_day"])

    def test_case_13_the_last_stronghold_raises_the_walls_and_halves_the_meal(self):
        # Walls 2, ram and one tower: 3.821656 x 1.5 = 5.732484. The people of the town eat 4500 / 45 = 100, at a ration of 0.25 25 and with the trait 12.5;
        # its garrison 400 / 20 = 20. The people of the castle eat 900 / 45 = 20, with the trait 10; its garrison 200 / 20 = 10.
        self.assertAlmostEqual(sc.settlement_advantage(2, True, 1, hold=0.5), 5.732484, places=6)
        rationed = replace(KNOBS, ration=0.25)
        held_town, held_castle = dict(TOWN, hold=0.5), dict(CASTLE, hold=0.5)
        self.assertAlmostEqual(sc.siege_food_change(TOWN, 4500.0, 400, rationed), -45.0, places=9)
        self.assertAlmostEqual(sc.siege_food_change(held_town, 4500.0, 400, rationed), -32.5, places=9)
        self.assertAlmostEqual(sc.siege_food_change(CASTLE, 900.0, 200, rationed), -30.0, places=9)
        self.assertAlmostEqual(sc.siege_food_change(held_castle, 900.0, 200, rationed), -20.0, places=9)
        self.assertTrue(sc.garrison_starving(0, -20.0, held_castle, 900.0, rationed), "the garrison lacks its 10")
        self.assertFalse(sc.garrison_starving(0, -10.0, held_castle, 900.0, rationed), "only the people eat")
        # The trait is in the advantage before the caution raises it: (3.821656 x 1.5) to the power 1.25, and 0.8 of that is 5.732484 again.
        # 20 / 5.732484 x 2 engines of 3 x (1 - 0.85 x 0.75 squared) x 0.1 = 0.121384. The trait after the caution would give 0.131638.
        self.assertAlmostEqual(sc.assault_chance_per_check(20.0, 1.0, 2, True, 1, 0.0, 0.0, True, None, caution=1.25, hold=0.5), 0.121384, places=6)

    def test_the_siege_of_a_stronghold_lasts_longer_by_its_walls_and_by_its_food(self):
        fed = replace(KNOBS, town_bonus=1e9, wall_hits=0.0, storm_caution=3.0, caution_days_castle=20, caution_days_town=40)
        camp = 4.2 * sc.defender_power(TOWN)
        self.assertGreater(sc.simulate(dict(TOWN, hold=0.5), camp, fed, horizon_days=60)["end_day"] or 999, sc.simulate(TOWN, camp, fed, horizon_days=60)["end_day"])
        self.assertGreater(ends(dict(CASTLE, hold=0.5), KNOBS)["food_out"], ends(CASTLE, KNOBS)["food_out"])

    def test_the_caution_never_lowers_an_advantage_under_one(self):
        with mock.patch.object(sc, "settlement_advantage", return_value=0.5):
            self.assertEqual(sc.assault_chance_per_check(1.0, 1.0, 1, True, 1, 0.0, 0.0, True, None, caution=1.0),
                             sc.assault_chance_per_check(1.0, 1.0, 1, True, 1, 0.0, 0.0, True, None, caution=3.0))


class StrategyTests(unittest.TestCase):
    def test_the_three_strategies_build_what_the_engine_lists(self):
        self.assertEqual({name: {e: engines.count(e) for e in engines} for name, engines in sc.STRATEGIES.items()},
                         {"PrepareAssault": {"ram": 1, "tower": 2, "ballista": 2, "onager": 2},
                          "BreachWalls": {"ram": 1, "tower": 1, "onager": 4}, "WearOutDefenders": {"ram": 1, "tower": 1, "trebuchet": 4}})

    def test_a_ballista_hits_no_wall(self):
        strong = dict(TOWN, walls=1, garrison=50000, free_garrison=True)
        fed = replace(KNOBS, town_bonus=1e9)
        self.assertIsNone(sc.simulate(strong, 10000, fed, horizon_days=60, engines=("ram", "tower", "ballista", "ballista"))["walls_down"])

    def test_the_end_day_is_the_middle_one_of_the_three(self):
        results = {"a": {"end_day": 9}, "b": {"end_day": None}, "c": {"end_day": 21}}
        with mock.patch.object(sc, "by_strategy", return_value=results):
            self.assertEqual(sc.end_day(TOWN, KNOBS), 21)

    def test_walls_that_fall_end_a_fed_siege_soon_after(self):
        fed = replace(KNOBS, town_bonus=1e9)
        for name, r in sc.by_strategy(TOWN, fed, 1.5).items():
            with self.subTest(strategy=name):
                self.assertIsNone(r["food_out"])
                self.assertGreaterEqual(r["end_day"], r["walls_down"])
                self.assertLessEqual(r["end_day"], r["walls_down"] + 2)

    def test_a_stronger_camp_never_takes_longer(self):
        forts = {"t": dict(TOWN, kingdom="a"), "c": dict(CASTLE, kingdom="a")}
        rows = sc.camp_rows(forts, replace(KNOBS, storm_caution=1.25, wall_hits=0.06), (1.2, 2.0, 5.0))
        self.assertEqual([r[0] for r in rows], [1.2, 2.0, 5.0])
        for kind in (1, 2):
            days = [r[kind] for r in rows]
            self.assertEqual(days, sorted(days, reverse=True))
            self.assertLess(days[2], days[0])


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

    def test_a_fed_castle_is_not_stormed_before_the_earliest_day(self):
        camp = 12.0 * sc.defender_power(CASTLE)
        self.assertLess(sc.simulate(CASTLE, camp, KNOBS, horizon_days=30)["end_day"], 10)
        floored = replace(KNOBS, storm_earliest_castle=10)
        self.assertEqual(sc.simulate(CASTLE, camp, floored, horizon_days=30)["end_day"], 11)
        self.assertLess(sc.simulate(TOWN, 12.0 * sc.defender_power(TOWN), floored, horizon_days=30)["end_day"], 10, "towns are not held")
        self.assertLess(sc.simulate(CASTLE, camp, replace(floored, starve_clock=False), horizon_days=30)["end_day"], 10, "starve clock off: not held")
        hungry = dict(CASTLE, prosperity=18000.0)
        self.assertLess(sc.simulate(hungry, 12.0 * sc.defender_power(hungry), floored, horizon_days=30)["end_day"], 10, "starving castle: not held")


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
        scaled = sc.with_garrison({"t": dict(TOWN, homeland=True), "c": dict(CASTLE, homeland=True)}, 1.5, garrison, facts)
        self.assertAlmostEqual(scaled["t"]["garrison"], 1200.0, places=6)
        self.assertAlmostEqual(scaled["c"]["garrison"], 345.0, places=6)
        self.assertAlmostEqual(sc.siege_food_change(scaled["c"], 900.0, scaled["c"]["garrison"], KNOBS), -41.5625, places=6)

    def test_the_last_stronghold_holds_in_the_homeland_only(self):
        gs = sc.gs
        facts = {fid: {"tier": "standard", "traits": gs.Traits(hold=0.5)} for fid in ("home", "taken")}
        forts = {"home": dict(CASTLE, homeland=True), "taken": dict(CASTLE, homeland=False)}
        held = sc.with_garrison(forts, 1.0, gs.Knobs({"enabled": False}, CFG), facts)
        self.assertEqual((held["home"]["hold"], held["taken"]["hold"]), (0.5, 0.0))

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
    def test_the_food_end_day_has_no_ranged_engine(self):
        breach = replace(KNOBS, town_bonus=1e9)
        self.assertLess(sc.end_day(TOWN, breach), 30)
        self.assertEqual(sc.food_end_day(TOWN, breach), sc.HORIZON_DAYS)
        self.assertEqual(sc.food_end_day(TOWN, KNOBS), ends(TOWN, KNOBS)["end_day"])

    def test_a_siege_nothing_ends_returns_the_horizon_day(self):
        self.assertEqual(sc.end_day(TOWN, replace(KNOBS, town_bonus=1e9, starve_clock=True, wall_hits=0.0)), sc.HORIZON_DAYS)


class ShippedValueTests(unittest.TestCase):
    def write(self, tmp, name, data):
        path = os.path.join(tmp, name)
        with open(path, "w", encoding="utf-8") as fh:
            json.dump(data, fh)
        return path

    def test_knobs_come_from_the_two_config_files_not_from_the_script(self):
        with tempfile.TemporaryDirectory() as tmp:
            food = self.write(tmp, "food.json", dict(CFG, garrisonFoodDivisor=77, castleBaseFood=3))
            clock = {"starveClock": False, "townSiegeRation": 0.5, "townFoodStockBonus": 123, "besiegerSiegeForage": 0.5, "stormCaution": 1.7, "aiWallHitFactor": 0.3,
                     "stormCautionDaysCastle": 11, "stormCautionDaysTown": 33, "stormEarliestDayCastle": 12}
            with mock.patch.object(sc, "FOOD_CONFIG_PATH", food), mock.patch.object(sc.sv, "load_siege_clock", return_value=clock):
                k = sc.shipped_knobs()
        self.assertEqual((k.cfg["garrisonFoodDivisor"], k.cfg["castleBaseFood"]), (77, 3))
        self.assertEqual((k.ration, k.town_bonus, k.starve_clock, k.storm_caution, k.wall_hits), (0.5, 123, False, 1.7, 0.3))
        self.assertEqual((k.caution_days_castle, k.caution_days_town, k.storm_earliest_castle), (11, 33, 12))

    def test_each_option_overrides_only_its_own_value(self):
        base = sc.shipped_knobs()
        for over, expected in (({"garrison_div": 31}, replace(base, cfg=dict(base.cfg, garrisonFoodDivisor=31))),
                               ({"castle_base_food": 18}, replace(base, cfg=dict(base.cfg, castleBaseFood=18))),
                               ({"town_bonus": 321}, replace(base, town_bonus=321)),
                               ({"ration": 0.4}, replace(base, ration=0.4)),
                               ({"storm_caution": 2.0}, replace(base, storm_caution=2.0)),
                               ({"caution_days_castle": 9}, replace(base, caution_days_castle=9)),
                               ({"caution_days_town": 99}, replace(base, caution_days_town=99)),
                               ({"storm_earliest_castle": 14}, replace(base, storm_earliest_castle=14)),
                               ({"wall_hits": 0.0}, replace(base, wall_hits=0.0))):
            with self.subTest(over=over):
                self.assertEqual(sc.shipped_knobs(over), expected)
                self.assertNotEqual(expected, base)
        self.assertEqual(sc.shipped_knobs({"ration": None}), base)

    def test_the_shipped_files_read_the_files_in_the_module_data(self):
        self.assertTrue(sc.FOOD_CONFIG_PATH.replace("\\", "/").endswith("ModuleData/settlement_food/settlement_food_config.json"))
        k = sc.shipped_knobs()
        with open(os.path.join(sc.sv.MODULE_DATA, "configs", "siege_clock.json"), encoding="utf-8-sig") as fh:
            clock = json.load(fh)
        self.assertEqual((k.ration, k.town_bonus, k.starve_clock, k.storm_caution, k.wall_hits),
                         (clock["townSiegeRation"], clock["townFoodStockBonus"], clock["starveClock"], clock["stormCaution"], clock["aiWallHitFactor"]))
        self.assertEqual((k.caution_days_castle, k.caution_days_town, k.storm_earliest_castle),
                         (clock["stormCautionDaysCastle"], clock["stormCautionDaysTown"], clock["stormEarliestDayCastle"]))
        self.assertEqual(set(clock), set(sc.RANGES) | {"starveClock"}, "each key of the file has a range here")


class ConfigRangeTests(unittest.TestCase):
    """SiegeClockConfigProvider puts the engine's value in place of a bad one, with a warning in the player's log: the clock the file asks for is off."""
    GOOD = {"starveClock": True, "townSiegeRation": 0.25, "townFoodStockBonus": 900, "besiegerSiegeForage": 0.55, "stormCaution": 1.25, "aiWallHitFactor": 0.06,
            "stormCautionDaysCastle": 21, "stormCautionDaysTown": 42, "stormEarliestDayCastle": 10}

    def knobs(self, **changes):
        clock = {k: v for k, v in dict(self.GOOD, **changes).items() if v != "gone"}
        with mock.patch.object(sc.sv, "load_siege_clock", return_value=clock):
            return sc.shipped_knobs()

    def test_the_ranges_are_those_of_the_provider(self):
        with open(os.path.join(sc.sv.REPO, "Main", "Features", "SiegeClock", "SiegeClockConfigProvider.cs"), encoding="utf-8-sig") as fh:
            source = fh.read()
        for key, (low, high) in sc.RANGES.items():
            prop = key[0].upper() + key[1:]
            bounds = (f"parsed.{prop} < {low} || parsed.{prop} > {high}" if key in sc.WHOLE else f"(parsed.{prop}, {low:g}f, {high:g}f)")
            with self.subTest(key=key):
                self.assertIn(bounds, source)

    def test_the_edges_pass(self):
        self.knobs()
        for key, (low, high) in sc.RANGES.items():
            for value in (low, high):
                with self.subTest(key=key, value=value):
                    self.knobs(**{key: value})

    def test_a_bad_value_is_refused_by_its_name(self):
        for key, (low, high) in sc.RANGES.items():
            for value in (low - 0.01, high + 0.01, low - 1, high + 1, float("nan"), float("inf"), "1", None, True, "gone"):
                with self.subTest(key=key, value=value), self.assertRaisesRegex(ValueError, key):
                    self.knobs(**{key: value})

    def test_a_whole_number_key_refuses_a_fraction(self):
        for key in sorted(sc.WHOLE):
            with self.subTest(key=key), self.assertRaisesRegex(ValueError, key):
                self.knobs(**{key: 7.5})

    def test_the_switch_must_be_true_or_false(self):
        for value in ("true", 1, None, "gone"):
            with self.subTest(value=value), self.assertRaisesRegex(ValueError, "starveClock"):
                self.knobs(starveClock=value)

    def test_main_names_the_bad_value_and_exits_1(self):
        out, err = io.StringIO(), io.StringIO()
        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), contextlib.redirect_stdout(out), contextlib.redirect_stderr(err), \
                mock.patch.object(sc.sv, "load_siege_clock", return_value=dict(self.GOOD, stormCaution=0.5)):
            self.assertEqual(sc.main(["--check"]), 1)
        self.assertIn("stormCaution", out.getvalue() + err.getvalue())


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


def medians(town=40, castle=25, food_town=None):
    """A stand-in for realm_medians: one realm with these medians, and against a huge camp with medians that its check accepts."""
    def fake(forts, knobs, mult=sc.WEAKEST_CAMP, day=sc.end_day):
        if mult == 5.0:
            return {"a": ([27], [14])}
        return {"a": ([food_town if food_town and day is sc.food_end_day else town], [castle])}
    return fake


class StrongCampTests(unittest.TestCase):
    """A camp of 3 and of 5 times the defenders, against the median castle and the median town of the map."""

    def test_a_strong_camp_is_not_in_early(self):
        for castle, town, bad in ((14, 28, 0), (27, 41, 0), (13, 28, 1), (14, 27, 1), (13, 27, 2)):
            with self.subTest(castle=castle, town=town):
                self.assertEqual(len(sc.check_strong({"a": ([town], [castle])}, 3.0)), bad)

    def test_a_huge_camp_is_not_in_early_and_does_not_wait_as_long_as_a_weak_one(self):
        for castle, town, bad in ((10, 20, 0), (20, 34, 0), (9, 20, 1), (21, 20, 1), (10, 19, 1), (10, 35, 1), (3, 3, 2), (26, 40, 2)):
            with self.subTest(castle=castle, town=town):
                self.assertEqual(len(sc.check_strong({"a": ([town], [castle])}, 5.0)), bad)

    def test_both_camps_are_judged(self):
        self.assertEqual(sorted(sc.STRONG_CAMPS), [3.0, 5.0])


class WallFireTests(unittest.TestCase):
    """The days in which four trebuchets of an AI camp break walls of level 3: 67000 points, 4 x 10 x 1360 x 0.58 a day at full hits."""

    def test_the_days_of_fire(self):
        self.assertAlmostEqual(sc.wall_fire_days(1.0), 67000 / 31552, places=9)
        self.assertAlmostEqual(sc.wall_fire_days(0.06), 35.391, places=3)
        self.assertEqual(sc.wall_fire_days(0.0), float("inf"))

    def test_walls_that_fall_too_soon_or_never_are_named(self):
        for hits, bad in ((0.06, 0), (0.04, 0), (0.07, 0), (0.1, 1), (1.0, 1), (0.02, 1), (0.0, 1)):
            with self.subTest(hits=hits):
                self.assertEqual(len(sc.check_walls(hits)), bad)


class HomelandTests(unittest.TestCase):
    def test_a_fort_of_another_culture_than_its_owners_has_no_trait(self):
        """HomelandStronghold.BonusOf: on the first day of a campaign every fort of the live map is homeland, so the map alone cannot show it."""
        fact = {"tier": "normal", "traits": mock.Mock(food=0.0, hold=0.5)}
        forts = {"home": {"owner": "c", "culture": "elves", "walls": 2, "castle": False}, "taken": {"owner": "c", "culture": "orcs", "walls": 2, "castle": False}}
        with mock.patch.object(sc.gs, "live_realms", return_value=({"r": (None, {"home": fact, "taken": fact})}, [])), \
                mock.patch.object(sc.sv, "load_settlements", return_value=forts), mock.patch.object(sc.sv, "load_clans", return_value={"c": "r"}), \
                mock.patch.object(sc.sv, "load_clan_cultures", return_value={"c": "elves"}), \
                mock.patch.object(sc.sv, "load_free_garrison_cultures", return_value=set()), \
                mock.patch.object(sc.gs, "shipped", return_value=None), mock.patch.object(sc.gs, "size_limit", return_value=100.0):
            loaded = sc.load_forts()
        self.assertEqual({fid: f["hold"] for fid, f in loaded.items()}, {"home": 0.5, "taken": 0.0})


class SmallRealmTests(unittest.TestCase):
    """Last Stronghold belongs to the realms with at most SMALL_REALM forts, and to no other."""

    @staticmethod
    def realm(name, count, hold):
        return {f"{name}{i}": {"kingdom": name, "hold": hold} for i in range(count)}

    def test_a_small_realm_with_it_and_a_large_one_without_it_pass(self):
        self.assertEqual(sc.check_small_realms({**self.realm("a", sc.SMALL_REALM, 0.5), **self.realm("b", sc.SMALL_REALM + 1, 0.0)}), [])

    def test_a_small_realm_without_it_and_a_large_one_with_it_are_named(self):
        found = sc.check_small_realms({**self.realm("elves", sc.SMALL_REALM, 0.0), **self.realm("orcs", sc.SMALL_REALM + 1, 0.5)})
        self.assertEqual(len(found), 2)
        self.assertIn("elves", found[0])
        self.assertIn("orcs", found[1])

    def test_one_fort_of_a_small_realm_without_it_is_enough(self):
        forts = self.realm("elves", 3, 0.5)
        forts["elves0"]["hold"] = 0.0
        self.assertEqual(len(sc.check_small_realms(forts)), 1)


    def test_a_fort_with_no_realm_is_no_realm_of_its_own(self):
        self.assertEqual(sc.check_small_realms({**self.realm("elves", 3, 0.5), **self.realm(None, 1, 0.0)}), [])


class ChronicleTests(unittest.TestCase):
    """A siege event of the War Chronicle waits SiegeOvertimeDays for a camp that still stands at its close."""

    def test_a_target_that_holds_longer_than_the_overtime_is_named(self):
        forts = {"town_A": TOWN, "town_B": TOWN}
        with mock.patch.object(sc, "by_strategy", return_value=self.plans(61, 57, 41)):
            self.assertEqual(sc.check_chronicle(forts, None, 61, {"lorien": "town_A"}), [])
            found = sc.check_chronicle(forts, None, 60, {"lorien": "town_A"})
        self.assertEqual(len(found), 1)
        self.assertIn("lorien", found[0])
        self.assertIn("61 days", found[0], "the slowest of the three plans decides, not the middle one")

    def test_a_siege_that_never_ends_is_named(self):
        with mock.patch.object(sc, "by_strategy", return_value=self.plans(41, 41, None)):
            found = sc.check_chronicle({"town_A": TOWN}, None, 60, {"lorien": "town_A"})
        self.assertEqual(len(found), 1)
        self.assertIn("for ever", found[0])

    def test_a_target_that_is_not_on_the_map_is_named(self):
        with mock.patch.object(sc, "by_strategy", return_value=self.plans(41, 41, 41)):
            found = sc.check_chronicle({"town_A": TOWN}, None, 60, {"lorien": "town_A", "gone": "town_Z"})
        self.assertEqual(len(found), 1)
        self.assertIn("town_Z", found[0])

    @staticmethod
    def plans(*days):
        return {name: {"end_day": day} for name, day in zip(sc.STRATEGIES, days)}

    def test_the_overtime_and_the_targets_come_from_the_shipped_files(self):
        overtime, targets = sc.chronicle()
        self.assertEqual(overtime, 75)
        self.assertEqual(targets["lorien"], "town_L1")
        self.assertNotIn("breaking", targets, "a narrative has no siege")


class MainTests(unittest.TestCase):
    SMALL = {"t": dict(TOWN, kingdom="a", hold=0.5), "c": dict(CASTLE, kingdom="a", hold=0.5)}

    def run_main(self, argv):
        out, err = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(out), contextlib.redirect_stderr(err), mock.patch.object(sc, "chronicle", self.chronicle):
            code = sc.main(argv)
        return code, out.getvalue(), err.getvalue()

    @staticmethod
    def chronicle():
        """One siege event at the town of SMALL, and time enough for it: the shipped targets are not on an invented map."""
        return 400, {"event": "t"}

    def test_a_chronicle_source_without_the_overtime_exits_1_with_one_line(self):
        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), mock.patch.object(sc, "load_forts", return_value=self.SMALL),                 mock.patch.object(sc, "realm_medians", side_effect=medians()),                 mock.patch.object(self, "chronicle", side_effect=ValueError("ChronicleService.cs: no SiegeOvertimeDays")):
            code, out, err = self.run_main(["--check"])
        self.assertEqual((code, out), (1, ""))
        self.assertEqual(err.strip(), "ERROR: ChronicleService.cs: no SiegeOvertimeDays")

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

    def test_walls_of_a_level_the_engine_does_not_have_exit_2_and_name_the_fort(self):
        """The game gives the walls of every fort in its settlement file: a 0 is a fort the file says nothing about."""
        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), mock.patch.object(sc.gs, "live_realms", return_value=({}, [])), \
                mock.patch.object(sc.sv, "load_settlements", return_value={"castle_X1": {"owner": "c", "culture": "q", "walls": 0}}), \
                mock.patch.object(sc.sv, "load_clans", return_value={}), mock.patch.object(sc.sv, "load_clan_cultures", return_value={}), \
                mock.patch.object(sc.sv, "load_free_garrison_cultures", return_value=set()):
            code, out, err = self.run_main(["--check"])
        self.assertEqual((code, out), (2, ""))
        self.assertIn("castle_X1: walls of level 0", err)

    def test_an_unknown_garrison_feat_exits_1_with_one_line(self):
        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), \
                mock.patch.object(sc.gs, "live_realms", side_effect=ValueError("no garrison trait of this name: 'taom_garrison_x'")):
            code, out, err = self.run_main(["--check"])
        self.assertEqual((code, out, err), (1, "", "ERROR: no garrison trait of this name: 'taom_garrison_x'\n"))

    def test_a_map_without_towns_or_without_castles_checks_nothing_and_exits_2(self):
        for forts in ({}, {"t": TOWN}, {"c": CASTLE}):
            for argv in ([], ["--check"]):
                with self.subTest(forts=list(forts), argv=argv), mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), \
                        mock.patch.object(sc, "load_forts", return_value=forts), \
                        mock.patch.object(sc, "realm_medians", side_effect=medians()):
                    code, out, err = self.run_main(argv)
                    self.assertEqual((code, out), (2, ""))
                    self.assertIn("nothing was checked", err)

    def test_check_exits_1_on_a_problem_and_0_when_the_clock_holds(self):
        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), \
                mock.patch.object(sc, "load_forts", return_value=self.SMALL):
            with mock.patch.object(sc, "realm_medians", side_effect=medians(castle=60)):
                code, out, _ = self.run_main(["--check"])
                self.assertEqual(code, 1)
                self.assertIn("longer than its median town siege", out)
            with mock.patch.object(sc, "realm_medians", side_effect=medians()):
                self.assertEqual(self.run_main(["--check"])[0], 0)
                code, out, _ = self.run_main(["--check", "--wall-hits", "0"])
                self.assertEqual((code, out.count("\n")), (1, 1))
                self.assertIn("walls of level 3", out)
                with mock.patch.object(sc, "load_forts", return_value=dict(self.SMALL, t=dict(TOWN, kingdom="a"))):
                    code, out, _ = self.run_main(["--check"])
                self.assertEqual(code, 1)
                self.assertIn("1 without the trait Last Stronghold", out)

    def test_check_judges_the_food_without_the_engines_too(self):
        """The walls end a siege that the food would let last for ever, so the middle end day alone passes any food value."""
        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), mock.patch.object(sc, "load_forts", return_value=self.SMALL), \
                mock.patch.object(sc, "realm_medians", side_effect=medians(food_town=400)):
            code, out, _ = self.run_main(["--check"])
        self.assertEqual(code, 1)
        self.assertEqual(out.strip(), "food alone: map median town siege 400 days is outside 35 to 50")

    def test_the_report_puts_the_town_and_castle_medians_in_their_own_columns(self):
        with mock.patch.object(sc, "named_cases", return_value={"case": TOWN}):
            text = sc.report({}, KNOBS, {"gondor": ([40, 44], [25]), "x": ([], [30])})
        self.assertIn("castle storm floor day 0", text.splitlines()[0])
        self.assertIn("| 1.2 | - | - |", text)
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
            return self.SMALL

        def fake_medians(forts, knobs, mult=sc.WEAKEST_CAMP, day=None):
            seen["knobs"] = knobs
            return medians()(forts, knobs, mult)

        with mock.patch.object(sc.gs.ls, "missing_data", return_value=[]), \
                mock.patch.object(sc, "load_forts", side_effect=fake_forts), \
                mock.patch.object(sc, "realm_medians", side_effect=fake_medians):
            code, _, _ = self.run_main(["--check", "--garrison-scale", "1.5", "--garrison-div", "30",
                                        "--castle-base-food", "18", "--town-bonus", "700", "--ration", "0.3",
                                        "--storm-caution", "1.5", "--caution-days", "20", "41",
                                        "--storm-earliest", "12", "--wall-hits", "0.07"])
        self.assertEqual(code, 0)
        k = seen["knobs"]
        self.assertEqual((seen["scale"], k.cfg["garrisonFoodDivisor"], k.cfg["castleBaseFood"], k.town_bonus, k.ration, k.storm_caution,
                          k.caution_days_castle, k.caution_days_town, k.storm_earliest_castle, k.wall_hits),
                         (1.5, 30, 18, 700, 0.3, 1.5, 20, 41, 12, 0.07))

    def test_a_bad_option_value_is_a_usage_error_with_exit_2(self):
        for argv in (["--ration", "1.5"], ["--ration", "-0.1"], ["--garrison-scale", "0"], ["--garrison-div", "-1"],
                     ["--town-bonus", "nan"], ["--castle-base-food", "inf"], ["--ration", "x"],
                     ["--storm-caution", "0.9"], ["--storm-caution", "3.1"], ["--caution-days", "21"],
                     ["--caution-days", "-1", "42"], ["--caution-days", "21", "366"], ["--caution-days", "7.5", "42"],
                     ["--storm-earliest", "-1"], ["--storm-earliest", "61"], ["--storm-earliest", "7.5"], ["--wall-hits", "1.1"], ["--wall-hits", "nan"]):
            with self.subTest(argv=argv), contextlib.redirect_stderr(io.StringIO()):
                with self.assertRaises(SystemExit) as cm:
                    sc.main(argv)
                self.assertEqual(cm.exception.code, 2)


@unittest.skipUnless(LIVE, "the live TAOM_Map is not on this machine")
class LiveMapTests(unittest.TestCase):
    """The four named cases and a realm on the shipped values, with the garrisons of garrison-strength.md (2026-12-02) and the storm rule and walls of 2026-12-03."""

    @classmethod
    def setUpClass(cls):
        cls.knobs = sc.shipped_knobs()
        cls.forts = sc.load_forts()

    def test_the_four_named_cases_end_on_the_sized_days(self):
        days = {name: sc.end_day(f, self.knobs)
                for name, f in sc.named_cases(self.forts, self.knobs).items()}
        self.assertEqual(days, {"median Gondor town": 42, "median Gondor castle": 26, "Minas Tirith": 42, "small orc castle": 30})

    def test_gondor_towns_and_castles(self):
        towns, castles = sc.realm_medians(self.forts, self.knobs)["empire_w"]
        self.assertEqual((len(towns), sc.sv.median(towns), len(castles), sc.sv.median(castles)), (11, 42, 16, 26.5))

    def test_the_free_garrisons_are_the_forts_of_the_realm_the_config_names(self):
        free = {f["kingdom"] for f in self.forts.values() if f["free_garrison"]}
        self.assertEqual(free, {"bluecraig"})
        self.assertTrue(all(f["free_garrison"] for f in self.forts.values() if f["kingdom"] == "bluecraig"))

    def test_the_shipped_clock_passes_its_own_check(self):
        self.assertEqual(sc.problems(self.forts, self.knobs), [])

    def test_food_that_never_runs_out_fails_the_check(self):
        for over in ({"town_bonus": 100000.0}, {"ration": 0.0}):
            with self.subTest(over=over):
                found = sc.problems(self.forts, sc.shipped_knobs(over))
                self.assertTrue(any(p.startswith("food alone: ") for p in found), found)

    def test_a_storm_rule_that_lets_armies_in_early_or_freezes_the_map_fails_the_check(self):
        for over, text in (({"storm_caution": 1.0}, "3 times the defenders"), ({"storm_caution": 1.75}, "5 times the defenders"),
                           ({"storm_caution": 2.0}, "5 times the defenders"), ({"caution_days_castle": 0, "caution_days_town": 0}, "5 times the defenders"),
                           ({"caution_days_castle": 42}, "5 times the defenders"), ({"caution_days_town": 60}, "5 times the defenders")):
            with self.subTest(over=over):
                found = sc.problems(self.forts, sc.shipped_knobs(over))
                self.assertTrue(any(text in p for p in found), found)

    def test_the_first_remedy_of_the_doc_for_a_frozen_map_passes_the_check(self):
        self.assertEqual(sc.problems(self.forts, sc.shipped_knobs({"caution_days_castle": 15})), [])

    def test_the_homeland_forts_of_the_small_realms_carry_the_trait(self):
        held = {f["kingdom"] for f in self.forts.values() if f["hold"]}
        self.assertTrue({"rivendell", "lothlorien", "isengard"} <= held, held)
        self.assertEqual({f["hold"] for f in self.forts.values()}, {0.0, 0.5})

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
