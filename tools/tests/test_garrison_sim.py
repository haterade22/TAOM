"""Tests for tools/sim/siege_ai/garrison_sim.py: the ported engine formulas with literal numbers, and each rule of --check broken alone."""
import contextlib
import io
import math
import os
import re
import sys
import unittest
from unittest import mock

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "sim", "siege_ai"))
import garrison_sim as gs  # noqa: E402

STRENGTH = {"enabled": True, "limitBonusStandard": 0.25, "limitBonusKey": 0.5, "limitBonusCrown": 0.85, "wageRelief": 0.35,
            "dailyRecruitsCastle": 1, "dailyRecruitsTown": 2, "recruitUpToShareOfLimit": 0.6,
            "weightExponent": 0.5, "weightKey": 1.25, "weightCrown": 1.6}
FOOD = {"garrisonFoodDivisor": 30, "prosperityFoodDivisor": 45, "townBaseFood": 30, "castleBaseFood": 18, "villageFoodMultiplier": 8,
        "flatFoodBonus": 5, "hinterlandFoodPerProsperity": 0.02, "foodStocksUpperLimit": 300, "castleFoodStockUpperLimitBonus": 150}
ON = gs.Knobs(STRENGTH, FOOD)


def fort(castle=True, tier="standard", strategic=1.0, prosperity=1250.0, hearths=(300, 300), waterworks=0, name="x", traits=gs.NO_TRAITS):
    return {"name": name, "castle": castle, "tier": tier, "strategic": strategic, "prosperity": prosperity,
            "hearths": list(hearths), "waterworks": waterworks, "traits": traits}


GONDOR = gs.Traits(limit=0.15, old_wage=-0.2)
MORDOR = gs.Traits(food=0.25, muster=1.0)
EREBOR = gs.Traits(limit=0.15, old_wage=-0.25)


class FormulaTests(unittest.TestCase):
    def test_prosperity_effect(self):
        for prosperity, expected in ((0, 0.22), (1250, 1.21), (5000, 2.2), (9000, 2.2)):
            self.assertAlmostEqual(gs.prosperity_effect(prosperity), expected, places=6, msg=prosperity)

    def test_food_effect_counts_the_hearth_level_of_each_village_up_to_50_points(self):
        for hearths, expected in (([], 0.5), ([199], 0.55), ([200], 0.6), ([599], 0.6), ([600], 0.65), ([300, 300], 0.7), ([700] * 4, 1.0)):
            self.assertAlmostEqual(gs.food_effect(hearths), expected, places=6, msg=hearths)

    def test_ideal_garrison(self):
        self.assertAlmostEqual(gs.ideal_garrison(4000, 3, [2.0, 2.0]), 206.875, places=6)
        self.assertAlmostEqual(gs.ideal_garrison(4000, 3, [2.0, 2.0], economy=2.0), 5 + (171.875 + 120) / 2, places=6)

    def test_weights_keep_a_mean_of_one(self):
        w = gs.weights({"a": 1.0, "b": 2.0, "c": 3.0})
        self.assertEqual(w, {"a": 0.5, "b": 1.0, "c": 1.5})

    def test_raw_weight_is_danger_to_the_exponent_times_the_rank(self):
        self.assertAlmostEqual(gs.raw_weight(2.25, "standard", ON), 1.5, places=6)
        self.assertAlmostEqual(gs.raw_weight(2.25, "key", ON), 1.875, places=6)
        self.assertAlmostEqual(gs.raw_weight(2.25, "crown", ON), 2.4, places=6)

    def test_size_limit_by_kind_and_rank(self):
        for castle, tier, expected in ((True, "standard", 250), (True, "key", 300), (True, "crown", 370), (False, "standard", 500), (False, "crown", 740)):
            self.assertAlmostEqual(gs.size_limit(castle, tier, ON), expected, places=6, msg=(castle, tier))
        self.assertEqual(gs.size_limit(False, "crown", gs.before(ON)), 400)

    def test_men_fed_is_the_garrison_with_a_food_change_of_zero(self):
        # 18 + 2 x 16 + 5 + 25 - 1250 / 45 = 52.22 food, 30 men per food
        self.assertAlmostEqual(gs.men_fed(True, 1250, [300, 300], 0, ON), 1566.6667, places=3)
        fed = gs.men_fed(True, 1250, [300, 300], 2, ON)
        self.assertAlmostEqual(gs.sv.fort_food_balance(False, 1250, [300, 300], FOOD, fed, 2), 0.0, places=6)
        # 18 + 5 + 240 - 266.67 is below 0
        self.assertEqual(gs.men_fed(True, 12000, [], 0, ON), 0.0, "a fort that cannot feed its own people feeds no garrison")

    def test_recruitment_stops_at_the_smallest_of_the_three(self):
        self.assertAlmostEqual(gs.recruit_level(500, 130, 1000, ON), 200, places=6)
        self.assertEqual(gs.recruit_level(150, 130, 1000, ON), 150)
        self.assertEqual(gs.recruit_level(500, 130, 90, ON), 90)
        self.assertEqual(gs.recruit_level(500, 130, 1000, gs.before(ON)), 130, "no wage relief when it is off")

    def test_the_lords_leave_the_budget_in_men_times_what_the_relief_keeps(self):
        self.assertAlmostEqual(gs.men_per_wage(ON), 1 / 0.65, places=9)
        self.assertEqual(gs.men_per_wage(gs.before(ON)), 1.0)
        self.assertAlmostEqual(gs.lord_level(True, 300, 130, 1000, ON), 200, places=6)
        self.assertEqual(gs.lord_level(True, 300, 130, 1000, gs.before(ON)), 130)
        self.assertEqual(gs.lord_level(True, 150, 130, 1000, ON), 150, "the size limit")
        self.assertEqual(gs.lord_level(True, 300, 130, 90, ON), 90, "the men fed")

    def test_the_lords_level_stays_inside_the_engines_clamp(self):
        for castle, low, high in ((True, 75, 500), (False, 125, 750)):
            self.assertEqual(gs.lord_level(castle, 5000, 10, 5000, ON), low)
            self.assertEqual(gs.lord_level(castle, 5000, 5000, 5000, ON), high)

    def test_a_free_garrison_is_bound_by_its_size_limit_only(self):
        free = gs.Traits(free=True)
        self.assertEqual((gs.wage_factor(ON, free), gs.food_per_man(1, ON, free)), (0.0, 0.0))
        self.assertEqual(gs.men_fed(True, 1250, [300, 300], 0, ON, free), math.inf)
        self.assertEqual(gs.men_fed(True, 12000, [], 0, ON, free), 0.0)
        self.assertEqual(gs.recruit_level(260, 10, math.inf, ON, free), 260)

    def test_refill_days(self):
        self.assertAlmostEqual(gs.refill_days(True, "standard", ON), 75, places=6)
        self.assertAlmostEqual(gs.refill_days(False, "standard", ON), 100, places=6)
        self.assertAlmostEqual(gs.refill_days(True, "standard", gs.before(ON)), 120, places=6)

    def test_before_is_off_and_has_the_old_food_numbers(self):
        old = gs.before(ON)
        self.assertFalse(old.on)
        self.assertFalse(old.traits)
        self.assertEqual((old.food["garrisonFoodDivisor"], old.food["castleBaseFood"], old.food["townBaseFood"]), (20, 10, 30))

    def test_the_switch_off_keeps_the_culture_traits_as_the_game_does(self):
        off = gs.Knobs(dict(STRENGTH, enabled=False), FOOD)
        self.assertAlmostEqual(gs.size_limit(False, "crown", off, GONDOR), 460.0, places=6)
        self.assertAlmostEqual(gs.food_per_man(0, off, MORDOR), 1.25 / 30, places=9)
        self.assertAlmostEqual(gs.wage_factor(off, gs.Traits(wage=0.15)), 1.15, places=9)
        self.assertAlmostEqual(gs.refill_days(True, "standard", off, MORDOR), 60.0, places=6)

    def test_the_party_size_feats_are_in_the_garrisons_own_limit_and_not_in_the_lords(self):
        mordor = gs.Traits(size=0.05)
        self.assertAlmostEqual(gs.size_limit(False, "crown", ON, mordor), 760.0, places=6)
        self.assertAlmostEqual(gs.size_limit(False, "crown", gs.before(ON), mordor), 420.0, places=6)
        self.assertAlmostEqual(gs.size_limit(False, "crown", ON, mordor, party_feats=False), 740.0, places=6)


class TraitTests(unittest.TestCase):
    SOURCE = '''
        _garrisonHungry = Register("taom_garrison_hungry");
        _garrisonFrugal = Register("taom_garrison_frugal");
        _gondorGarrisonWage = Register("taom_gondor_garrison_wage");
        _garrisonHungry.Initialize(
            "{=a}Hungry Garrisons",
            "{=b}Garrisons eat 25% more food.",
            0.25f, isPositiveEffect: false, FeatObject.AdditionType.AddFactor);
        _garrisonFrugal.Initialize("{=c}Lean", "{=d}Less.", -0.2f, isPositiveEffect: true, FeatObject.AdditionType.AddFactor);
        _gondorGarrisonWage.Initialize("{=e}x", "{=f}y", -0.15f, isPositiveEffect: true, FeatObject.AdditionType.AddFactor);
    '''

    def test_the_numbers_come_from_the_register_and_initialize_calls(self):
        self.assertEqual(gs.feat_numbers(self.SOURCE),
                         {"taom_garrison_hungry": 0.25, "taom_garrison_frugal": -0.2, "taom_gondor_garrison_wage": -0.15})

    def test_the_shipped_source_has_a_number_for_every_feat_the_simulator_reads(self):
        with open(gs.FEATS_SOURCE, encoding="utf-8-sig") as fh:
            numbers = gs.feat_numbers(fh.read())
        self.assertEqual({f: numbers.get(f) for f in gs.TRAITS},
                         {"taom_garrison_strong_walls": 0.15, "taom_garrison_thin_ranks": -0.15, "taom_garrison_costly": 0.15,
                          "taom_garrison_hungry": 0.25, "taom_garrison_frugal": -0.2, "taom_garrison_muster": 1.0,
                          "taom_garrison_last_stronghold": 0.5})
        self.assertEqual({f: numbers.get(f, gs.ENGINE_FEATS.get(f)) for f in gs.OLD_WAGE_FEATS},
                         {"taom_erebor_garrison_wage": -0.25, "taom_lothlorien_garrison_wage": -0.2, "taom_isengard_garrison_wage": -0.2,
                          "taom_gondor_garrison_wage": -0.2, "taom_mordor_wage": 0.2, "taom_gundabad_wage": 0.1, "taom_umbar_wage": 0.08,
                          "aserai_increased_wages": 0.05})
        self.assertEqual(len([f for f in numbers if gs.PARTY_SIZE_FEAT.fullmatch(f)]), 12)

    def test_the_constants_and_ranges_are_the_ones_of_the_game_code(self):
        feature = os.path.join(gs.sv.REPO, "Main", "Features", "GarrisonStrength")
        with open(os.path.join(feature, "GarrisonStrengthService.cs"), encoding="utf-8-sig") as fh:
            self.assertEqual(float(re.search(r"MinWageMultiplier = ([\d.]+)f;", fh.read()).group(1)), gs.MIN_WAGE)
        with open(os.path.join(feature, "GarrisonStrengthConfigProvider.cs"), encoding="utf-8-sig") as fh:
            game = {name: float(value) for name, value in re.findall(r"const (?:float|int) (\w+) = ([\d.]+)f?;", fh.read())}
        self.assertEqual(gs.RANGES, dict(
            {k: (0, game["MaxBonus"]) for k in ("limitBonusStandard", "limitBonusKey", "limitBonusCrown")},
            **{k: (0, game["MaxRecruits"]) for k in ("dailyRecruitsCastle", "dailyRecruitsTown")},
            **{k: (game["MinWeight"], game["MaxWeight"]) for k in ("weightKey", "weightCrown")},
            wageRelief=(0, game["MaxWageRelief"]), weightExponent=(0, game["MaxExponent"]), recruitUpToShareOfLimit=(0, 1), enabled=(0, 1)))

    def test_a_culture_is_the_sum_of_its_garrison_feats(self):
        t = gs.traits_of(["taom_garrison_hungry", "taom_gondor_garrison_wage", "taom_other"], gs.feat_numbers(self.SOURCE))
        self.assertEqual((t.limit, t.wage, t.food, t.muster, t.old_wage, t.names), (0.0, 0.0, 0.25, 0.0, -0.15, ("hungry",)))
        self.assertEqual((t.size, t.free), (0.0, False))

    def test_a_party_wage_and_a_party_size_feat_count_for_a_garrison(self):
        t = gs.traits_of(["taom_mordor_wage", "taom_mordor_party_size"], {"taom_mordor_wage": 0.2, "taom_mordor_party_size": 0.05}, free=True)
        self.assertEqual((t.old_wage, t.size, t.free, t.names), (0.2, 0.05, True, ()))

    def test_a_garrison_feat_the_simulator_does_not_know_is_an_error(self):
        with self.assertRaisesRegex(ValueError, "taom_garrison_new"):
            gs.traits_of(["taom_garrison_new"], {"taom_garrison_new": 1.0})

    def test_the_limit_trait_adds_to_the_rank_bonus_and_is_off_before(self):
        self.assertAlmostEqual(gs.size_limit(False, "crown", ON, GONDOR), 800.0, places=6)
        self.assertAlmostEqual(gs.size_limit(True, "standard", ON, gs.Traits(limit=-0.15)), 220.0, places=6)
        self.assertEqual(gs.size_limit(False, "crown", gs.before(ON), GONDOR), 400.0)

    def test_the_food_trait_is_on_the_garrisons_own_term_and_not_scaled_by_waterworks(self):
        self.assertAlmostEqual(gs.food_per_man(0, ON, MORDOR), 1.25 / 30, places=9)
        self.assertAlmostEqual(gs.food_per_man(2, ON, MORDOR), 1.15 / 30, places=9)
        self.assertAlmostEqual(gs.food_per_man(0, gs.before(ON), MORDOR), 1.0 / 20, places=9)
        self.assertAlmostEqual(gs.men_fed(True, 1250, [300, 300], 0, ON, MORDOR), 1566.6667 / 1.25, places=3)

    def test_the_wage_factor_takes_feats_and_relief_together_down_to_a_fifth(self):
        self.assertAlmostEqual(gs.wage_factor(ON), 0.65, places=9)
        self.assertAlmostEqual(gs.wage_factor(ON, gs.Traits(wage=0.15)), 0.80, places=9)
        self.assertAlmostEqual(gs.wage_factor(ON, EREBOR), 0.40, places=9)
        self.assertAlmostEqual(gs.wage_factor(ON, gs.Traits(old_wage=-0.6)), 0.20, places=9)
        self.assertAlmostEqual(gs.wage_factor(ON, gs.Traits(old_wage=-0.9)), 0.10, places=9, msg="the relief adds nothing under the floor")
        self.assertAlmostEqual(gs.wage_factor(gs.before(ON), EREBOR), 0.75, places=9)

    def test_the_muster_shortens_the_refill(self):
        self.assertAlmostEqual(gs.refill_days(True, "standard", ON, MORDOR), 50.0, places=6)


class RealmTests(unittest.TestCase):
    def held(self, forts, knobs, strength=100, clans=1):
        return gs.held(gs.realm_levels(forts, knobs, strength, clans))

    def test_a_fort_at_the_front_holds_more_men_than_an_inland_one_and_the_crown_the_most(self):
        men = self.held({"inland": fort(), "front": fort(strategic=3.0), "crown": fort(strategic=3.0, tier="crown")}, ON)
        self.assertLess(men["inland"], men["front"])
        self.assertLess(men["front"], men["crown"])

    def test_before_gives_two_equal_forts_the_same_men_whatever_their_rank(self):
        men = self.held({"a": fort(), "b": fort(strategic=3.0, tier="crown")}, gs.before(ON))
        self.assertEqual(men["a"], men["b"])

    def test_two_castles_with_traits_by_hand(self):
        """Prosperity 1250 and two villages of 300 hearths: effect 1.21 x 0.7 = 0.847 per fort. Raw weights 1 and 1.6, mean 1.3, so
        0.769231 and 1.230769. Strength 2 x 100 and 3 clans: (200 + 1500) / 4 = 425 men. The weights have a mean of 1, so the effects
        add up to 1.694 and the ideal is 5 + (425 / 1.694 + 60) / 2 = 160.442739. The budget is the ideal x 1.5 x 0.847 x the weight:
        156.802 and 250.883 men."""
        forts = {"a": fort(traits=gs.Traits(limit=-0.15, wage=0.15)), "b": fort(tier="crown", traits=gs.Traits(size=0.05))}
        levels = gs.realm_levels(forts, ON, 100, 3)
        self.assertAlmostEqual(levels["a"][0], 196.002, places=2, msg="156.802 at 80 percent of the wage")
        self.assertAlmostEqual(levels["a"][1], 220.0, places=6, msg="156.802 / 0.65 = 241 men, over the limit of 200 x 1.1")
        self.assertAlmostEqual(levels["b"][0], 380.0, places=6, msg="250.883 / 0.65 = 386 men, over the limit of 200 x 1.9")
        self.assertAlmostEqual(levels["b"][1], 370.0, places=6, msg="the lords' limit is without the party size feat")
        self.assertEqual(gs.held(levels), {"a": levels["a"][0], "b": levels["b"][1]})

    def test_before_by_hand(self):
        """One clan less: (200 + 1000) / 4 = 300, ideal 5 + (300 / 1.694 + 60) / 2 = 123.547816, budget x 1.5 x 0.847 = 156.968 men."""
        old = gs.before(ON)
        levels = gs.realm_levels({"a": fort(), "b": fort(tier="crown")}, old, 100, 3)
        self.assertEqual(levels["a"], levels["b"])
        self.assertAlmostEqual(levels["a"][0], 200.0, places=6, msg="203.843 men of the budget, over the limit of 200")
        low = gs.realm_levels({"a": fort(), "b": fort(tier="crown")}, old, 100, 2)
        self.assertAlmostEqual(low["a"][0], 156.968, places=2)
        self.assertAlmostEqual(low["a"][1], low["a"][0], places=6, msg="without the wage relief both levels are the same number")

    def test_the_wage_bill_is_men_times_the_wage_factor(self):
        forts = {"a": fort(), "b": fort(traits=gs.Traits(wage=0.15)), "c": fort(traits=gs.Traits(free=True))}
        self.assertAlmostEqual(gs.wage_bill(forts, {"a": 100, "b": 200, "c": 300}, ON), 65 + 160, places=6)


class CheckTests(unittest.TestCase):
    FORTS = {"c1": fort(name="c1"), "c2": fort(name="c2", tier="crown"), "t1": fort(castle=False, name="t1")}
    OLD = {"c1": 100.0, "c2": 100.0, "t1": 200.0}
    GOOD = {"c1": 120.0, "c2": 150.0, "t1": 210.0}

    def bad(self, **new):
        return gs.failures("k", self.FORTS, self.OLD, dict(self.GOOD, **new))

    def test_a_good_realm_passes(self):
        self.assertEqual(self.bad(), [])

    def test_a_realm_with_fewer_men_fails(self):
        self.assertEqual(len([b for b in self.bad(t1=160.0, c1=116.0, c2=117.0) if "the garrisons hold" in b]), 1)

    def test_castles_with_too_little_gain_fail(self):
        self.assertEqual(len([b for b in self.bad(c1=100.0, c2=110.0) if "median castle" in b]), 1)

    def test_a_standard_castle_above_the_crown_castle_fails_and_a_town_above_it_does_not(self):
        self.assertEqual(len([b for b in self.bad(c1=160.0) if "the crown fort c2" in b]), 1)
        self.assertEqual(self.bad(t1=900.0), [])

    def test_a_fort_that_loses_more_than_a_quarter_fails(self):
        self.assertEqual(self.bad(t1=150.0), [])
        self.assertEqual(len([b for b in self.bad(t1=149.0) if "t1 falls" in b]), 1)


class CommandTests(unittest.TestCase):
    def run_main(self, argv, realms=None, gaps=()):
        out = io.StringIO()
        realms = realms or {"k": (1, CheckTests.FORTS)}
        with mock.patch.object(gs.ls, "missing_data", return_value=[]), mock.patch.object(gs, "live_realms", return_value=(realms, list(gaps))), \
                mock.patch.object(gs, "load_json", side_effect=lambda p: STRENGTH if p == gs.CONFIG_PATH else FOOD), \
                contextlib.redirect_stdout(out), contextlib.redirect_stderr(io.StringIO()):
            try:
                code = gs.main(argv)
            except SystemExit as err:
                code = err.code
        return code, out.getvalue()

    def test_a_row_per_realm_and_the_refill_line(self):
        code, text = self.run_main([])
        self.assertEqual(code, 0)
        self.assertIn("| k | 3 |", text)
        self.assertIn("all garrisons: ", text)
        self.assertIn("castle 120 > 75, town 240 > 100", text)
        self.assertRegex(text, r"all garrisons: \d+ > \d+ men, times \d\.\d\d; pay \d+% of before")
        self.assertRegex(text, r"recruitment alone, with no lord who takes men: \d+ > \d+ men")

    def test_a_row_per_fort_of_one_realm(self):
        code, text = self.run_main(["--kingdom", "k"])
        self.assertEqual((code, text.count("| castle |"), text.count("| town |")), (0, 2, 1))

    def test_check_exits_1_on_a_broken_rule(self):
        code, text = self.run_main(["--check", "--set", "limitBonusStandard=0", "--set", "limitBonusKey=0", "--set", "limitBonusCrown=0",
                                    "--set", "wageRelief=0"])
        self.assertEqual(code, 1)
        self.assertIn("median castle", text)

    def test_check_exits_0_with_its_coverage_when_every_rule_holds(self):
        code, text = self.run_main(["--check"])
        self.assertEqual(code, 0, text)
        self.assertIn("every rule holds (3 forts, 1 realms)", text)

    def test_check_names_a_failing_realm_that_is_not_the_last(self):
        """In the first of two realms the standard castle is rich and the crown castle has no people and no village."""
        poor = {"p1": fort(name="p1", prosperity=5000.0, hearths=(700,) * 4), "p2": fort(name="p2", tier="crown", prosperity=1.0, hearths=())}
        realms = {"first": (1, poor), "second": (1, CheckTests.FORTS)}
        code, text = self.run_main(["--check"], realms=realms)
        self.assertEqual(code, 1)
        self.assertIn("first: p1 holds", text)
        self.assertNotIn("second:", text)
        self.assertEqual(self.run_main(["--check", "--kingdom", "second"], realms=realms)[0], 0)

    def test_the_numbers_of_the_command_line_reach_the_model(self):
        def after(argv, realms=None):
            return re.search(r"all garrisons: \d+ > (\d+) men", self.run_main(argv, realms=realms)[1]).group(1)
        self.assertNotEqual(after([]), after(["--strength-per-fort", "50"]))
        # 18 + 2 x 8 + 5 + 0.02 x 13000 - 13000 / 45 = 10.11 food: a fort that feeds 303 men
        hungry = {"k": (40, {"a": fort(prosperity=13000.0, hearths=(300,), tier="crown")})}
        fed = after(["--castle-base-food", "18"], hungry)
        self.assertNotEqual(fed, after(["--castle-base-food", "14"], hungry))
        self.assertNotEqual(fed, after(["--castle-base-food", "18", "--garrison-div", "20"], hungry))

    def test_usage_errors_and_missing_data_exit_2(self):
        for argv in (["--set", "wageRelif=0.2"], ["--set", "wageRelief=x"], ["--kingdom", "nowhere"], ["--set", "wageRelief=nan"],
                     ["--set", "wageRelief=0.9"], ["--set", "dailyRecruitsCastle=-1"], ["--set", "weightCrown=0.5"],
                     ["--set", "limitBonusStandard=0.6"], ["--set", "limitBonusKey=0.9"], ["--set", "weightKey=1.7"],
                     ["--garrison-div", "0"], ["--garrison-div", "nan"], ["--strength-per-fort", "nan"], ["--strength-per-fort", "0"],
                     ["--castle-base-food", "inf"]):
            self.assertEqual(self.run_main(argv)[0], 2, argv)
        with mock.patch.object(gs.ls, "missing_data", return_value=["distance cache"]), contextlib.redirect_stderr(io.StringIO()):
            self.assertEqual(gs.main([]), 2)

    def test_a_gap_in_the_map_data_exits_2_and_not_0(self):
        self.assertEqual(self.run_main(["--check"], gaps=["town_X: its owner 'clan_x' has no realm"])[0], 2)


class DataGapTests(unittest.TestCase):
    ALL = {"c1": {"id": "c1", "owner": "clan_1", "kingdom": "k"}, "c2": {"id": "c2", "owner": "clan_1", "kingdom": "k"}}
    REALMS = {"k": (2, {"c1": fort(), "c2": fort(tier="crown")})}

    def test_a_complete_map_has_no_gap(self):
        self.assertEqual(gs.data_gaps(self.ALL, {"k": {}}, self.REALMS), [])

    def test_each_gap_alone_is_named(self):
        lost = dict(self.ALL, c3={"id": "c3", "owner": "clan_9", "kingdom": None})
        for text, gaps in (("c3: its owner 'clan_9' has no realm", gs.data_gaps(lost, {"k": {}}, self.REALMS)),
                           ("gone: in fort_tiers.json", gs.data_gaps(self.ALL, {"k": {}, "gone": {}}, self.REALMS)),
                           ("k: no crown fort", gs.data_gaps(self.ALL, {"k": {}}, {"k": (2, {"c1": fort()})})),
                           ("k: no clan", gs.data_gaps(self.ALL, {"k": {}}, {"k": (0, self.REALMS["k"][1])})),
                           ("no fort on the map", gs.data_gaps({}, {}, {}))):
            self.assertEqual(len(gaps), 1, (text, gaps))
            self.assertIn(text, gaps[0])


@unittest.skipUnless(gs.ls.live_data_present(), "the live map is not on this machine")
class LiveMapTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.realms, cls.gaps = gs.live_realms()

    def test_every_fort_has_a_realm_a_crown_and_feats(self):
        self.assertEqual(self.gaps, [])
        self.assertEqual((sum(len(forts) for _, forts in self.realms.values()), len(self.realms)), (280, 30))

    def test_the_clans_are_counted_with_the_landless_ones(self):
        self.assertEqual({k: self.realms[k][0] for k in ("vlandia", "goblin", "mistymountainorcs")},
                         {"vlandia": 22, "goblin": 5, "mistymountainorcs": 15})

    def test_one_crown_by_hand(self):
        tirith = next(f for f in self.realms["empire_w"][1].values() if f["name"] == "Minas Tirith")
        self.assertEqual((tirith["castle"], tirith["tier"]), (False, "crown"))
        self.assertEqual((tirith["traits"].limit, tirith["traits"].old_wage, tirith["traits"].size), (0.15, -0.2, 0.025))
        self.assertAlmostEqual(gs.size_limit(False, "crown", gs.shipped(), tirith["traits"]), 810.0, places=6)

    def test_the_realm_that_feeds_its_garrisons_for_nothing_is_free(self):
        self.assertTrue(all(f["traits"].free for f in self.realms["bluecraig"][1].values()))
        self.assertFalse(any(f["traits"].free for f in self.realms["empire_w"][1].values()))


if __name__ == "__main__":
    unittest.main()
