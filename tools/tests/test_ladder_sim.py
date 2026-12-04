#!/usr/bin/env python3
"""Fidelity and scenario tests for tools/sim/siege_ai/ladder_sim.py.

The two fidelity cases carry literals worked by hand from the engine lines (steps in the comments), not from the
simulator's own functions.

Run:  python -m unittest tools.tests.test_ladder_sim
"""
import importlib.util
import json
import math
import os
import struct
import sys
import tempfile
import statistics
import unittest
from dataclasses import replace
from unittest import mock

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPT = os.path.join(TOOLS, "sim", "siege_ai", "ladder_sim.py")
spec = importlib.util.spec_from_file_location("ladder_sim", SCRIPT)
ls = importlib.util.module_from_spec(spec)
sys.modules["ladder_sim"] = ls
spec.loader.exec_module(ls)

TOL = 1e-6
sv = ls.sv


class FidelityDefenderTests(unittest.TestCase):
    """Army of 1000 and 500 friends against 1200 besiegers, 2.5 gaps away, fort value 400,000.

    strength: 1500/1200 = 1.25, not below max(100,1200)*1.1 = 1320, friends 500 not above 2310, own 1000 < 1200 so
              * (1000/1200)^0.25 = 0.9554427922                                   -> 1.1943034903
    distance: (500-250)/100 = 2.5 -> 2.5*9.1/5 + 0.9                              -> 5.45
    value:    (400000/50000)^0.33 = 8^0.33                                        -> 1.9861849909
    base:     1.75 * the three                                                    -> 22.6239768730
    travel:   250/(3.36*24) = 3.1001984127 days; (1 - 3.1001984127/8.03)*1.15+0.1 -> 0.8060114353
    cohesion 30/40 = 0.75; party fill 0.64 with 6 towns: 0.64^(0.5*1.2)           -> 0.7650819998
    """
    INPUT = dict(our_strength=1000.0, other_defenders=500.0, besieger_strength=1200.0, distance=250.0, gap=100.0, value=400000.0)

    def test_engine_score(self):
        self.assertAlmostEqual(ls.engine_score(ls.DEFEND, ls.EngineInputs(**self.INPUT)), 22.623976873000666, delta=TOL)

    def test_outer_multiply_with_the_phase_one_multiplier(self):
        base = ls.engine_score(ls.DEFEND, ls.EngineInputs(**self.INPUT))
        travel = ls.defend_travel_score(250.0)
        self.assertAlmostEqual(travel, 0.8060114352922572, delta=TOL)
        total = ls.outer_multiply(base * 3.0, travel, ls.DEFEND, cohesion=30.0, party_fill=0.64, towns=6)
        self.assertAlmostEqual(total, 31.390674967511668, delta=TOL)


class FidelityBesiegerTests(unittest.TestCase):
    """Mordor-style siege: 900 men counted as 1800 (aggression 2.0), walls 2, food 50, a defending party near.

    walls:    1 + 0.33*2 = 1.66; food 50 of 100: - 0.5*0.66*0.5                   -> 1.495; leader roll 0.15 -> 1.345
    reserve:  (8000*0.25 - 500 - 100)/(40+10) = 28 * 4*(1-0.6*0.3*0.3) = 3.784    -> 105.952
    gate:     500*1.345 + 105.952 + 0.1 = 778.552; twice that is 1557.104 <= 1800, so the siege is legal
    near:     6.72/5.001 = 1.344 clamped to 1.2 * 900 = 1080; below 1800, so - 1800*0.33 = 594 -> 486
    estimate: 778.552 + 486 - 105.952 + ((8000*0.5 - 586)/50)*3.784 = 258.37152   -> 1416.97152
    strength: 1800/1416.97152                                                     -> 1.2703148755
    distance: (500-80)/100 = 4.2 -> 8.544; value 27^0.33 -> 2.9672220125; siege 0.8; relation -25 -> 1.05; target 1.3
    TAOM:     commitment 4, second of four priorities 3 - 2/3 = 2.3333333, primary theater 1.25, threat at 1 gap 0.6
    front:    1.0001/2.01 + 0.0001/2.01*0.25                                      -> 0.4975746269
    """
    INPUT = dict(our_strength=1800.0, inside_strength=500.0, lords_inside=100.0, is_town=True, wall_level=2, food_stocks=50.0,
                 target_total_strength=8000.0, target_settlements=40, leader_roll=0.15, nearby_defenders=((900.0, 5.0),),
                 distance=80.0, gap=100.0, value=1350000.0, relation=-25, is_current_target=True)

    def test_engine_score(self):
        self.assertAlmostEqual(ls.engine_score(ls.BESIEGE, ls.EngineInputs(**self.INPUT)), 35.16780834535346, delta=TOL)

    def test_phase_one_total(self):
        cfg = ls.TaomConfig(theaters={"a": ("south",), "b": ("south",)}, priorities={"a": ("w", "t", "y", "z")})
        base = ls.engine_score(ls.BESIEGE, ls.EngineInputs(**self.INPUT))
        front = ls.besiege_front_score("t", "a", {"t": "b", "n1": "a", "n2": "c", "n3": "b", "m1": "c", "m2": "c"},
                                       {"t": ["n1", "n2", "n3"], "n1": ["t", "m1"], "n2": ["t", "m2"], "n3": ["t"],
                                        "m1": ["n1"], "m2": ["n2"]})
        self.assertAlmostEqual(front, 0.49757462686567163, delta=TOL)
        offence = ls.offence_factors(cfg, "a", "b", "t", committed=True)
        relief = ls.relief_threat_multiplier(cfg, 1.0)
        self.assertAlmostEqual(ls.outer_multiply(base * offence * relief, front, ls.BESIEGE), 122.49026380589301, delta=TOL)
        self.assertAlmostEqual(ls.outer_multiply(base * relief, front, ls.BESIEGE), 10.499165469073623, delta=TOL)


class EngineBranchTests(unittest.TestCase):
    def siege(self, **kw):
        base = dict(our_strength=2000.0, inside_strength=1000.0, distance=100.0, gap=100.0, value=50000.0, food_stocks=500.0)
        return ls.engine_score(ls.BESIEGE, ls.EngineInputs(**dict(base, **kw)))

    def test_siege_gate_is_twice_the_estimate(self):
        self.assertEqual(self.siege(), 0.0)
        self.assertGreater(self.siege(inside_strength=999.9), 0.0)

    def test_gate_is_skipped_once_a_siege_runs(self):
        self.assertGreater(self.siege(siege_running=True), 0.0)

    def test_strength_is_capped_at_two(self):
        self.assertAlmostEqual(self.siege(our_strength=2e6), self.siege(our_strength=4000.4), delta=TOL)

    def test_own_siege_counts_four_times(self):
        kw = dict(inside_strength=500.0, siege_running=True, besieging_target=True)
        self.assertAlmostEqual(self.siege(is_current_target=True, **kw) / self.siege(**kw), 4.0, delta=TOL)

    def test_joining_a_crowded_siege_falls_to_zero(self):
        kw = dict(inside_strength=500.0, siege_running=True)
        full = self.siege(join_siege=(2500.0, 500.0), **kw)
        self.assertAlmostEqual(self.siege(join_siege=(2750.0, 500.0), **kw) / full, 0.5, delta=TOL)
        self.assertEqual(self.siege(join_siege=(3000.0, 500.0), **kw), 0.0)

    def test_distance_ramp_ends(self):
        near, far = self.siege(inside_strength=10.0, distance=0.0), self.siege(inside_strength=10.0, distance=900.0)
        self.assertAlmostEqual(near / far, 10.0 / 0.9, delta=TOL)

    def test_defender_crowding_quarter(self):
        def d(friends):
            return ls.engine_score(ls.DEFEND, ls.EngineInputs(our_strength=1000.0, other_defenders=friends, besieger_strength=1000.0,
                                                              distance=100.0, gap=100.0, value=50000.0))
        self.assertAlmostEqual(d(1925.0) / d(1926.0), 2.0 / (2.926 * 0.25), delta=TOL)

    def test_defender_before_the_siege_scores_lower(self):
        kw = dict(our_strength=1000.0, besieger_strength=1000.0, distance=100.0, gap=100.0, value=50000.0)
        besieged = ls.engine_score(ls.DEFEND, ls.EngineInputs(**kw))
        approaching = ls.engine_score(ls.DEFEND, ls.EngineInputs(attacker_days_away=0.5, **kw))
        self.assertAlmostEqual(approaching / besieged, 0.8 / 1.75, delta=TOL)

    def test_raid_village_value_and_ramp(self):
        # 2000/(100+0.1) capped at 2; ramp at 1 gap 4*2.1/5+0.9 = 2.58; (200000/50000)^0.5 = 2, * 1.5; 0.875
        kw = dict(our_strength=2000.0, inside_strength=100.0, distance=100.0, gap=100.0, value=200000.0, is_village=True)
        self.assertAlmostEqual(ls.engine_score(ls.RAID, ls.EngineInputs(**kw)), 2 * 2.58 * 3 * 0.875, delta=TOL)

    def test_defend_reach_ends_at_eight_days(self):
        self.assertGreater(ls.defend_travel_score(8.01 * 80.64), 0.0)
        self.assertEqual(ls.defend_travel_score(8.02 * 80.64), 0.0)
        self.assertEqual(ls.defend_travel_score(4.01 * 80.64, besieged=False), 0.0)

    def test_front_score_under_a_tenth_is_zero(self):
        owner = {"t": "b", **{f"n{i}": "c" for i in range(11)}}
        owner["n0"] = "a"
        links = {"t": [f"n{i}" for i in range(11)], **{f"n{i}": ["t"] for i in range(11)}}
        self.assertEqual(ls.besiege_front_score("t", "a", owner, links), 0.0)

    def test_outer_gates(self):
        self.assertEqual(ls.outer_multiply(10.0, 1.0, ls.DEFEND, cohesion=10.0), 0.0)
        self.assertAlmostEqual(ls.outer_multiply(10.0, 1.0, ls.DEFEND, cohesion=20.0), 5.0, delta=TOL)
        self.assertAlmostEqual(ls.outer_multiply(10.0, 1.0, ls.BESIEGE, disbanding=True), 2.5, delta=TOL)


class PhaseOneTests(unittest.TestCase):
    def test_relief_threat_line(self):
        cfg = ls.TaomConfig()
        self.assertEqual([round(ls.relief_threat_multiplier(cfg, g), 6) for g in (0.0, 1.0, 2.0, 2.01, math.inf)],
                         [0.35, 0.6, 0.85, 1.0, 1.0])

    def test_priority_and_theater(self):
        cfg = ls.TaomConfig(theaters={"a": ("south", "east"), "b": ("east",), "c": ("north",), "p": ()},
                            priorities={"a": ("one", "two", "three")})
        self.assertAlmostEqual(ls.offence_factors(cfg, "a", "b", "one", committed=False), 3.0, delta=TOL)
        self.assertAlmostEqual(ls.offence_factors(cfg, "a", "c", "three", committed=False), 0.35, delta=TOL)
        self.assertAlmostEqual(ls.offence_factors(cfg, "a", "p", "other", committed=True), 4.0, delta=TOL)
        self.assertAlmostEqual(ls.offence_factors(cfg, "a", "new_kingdom", "two", committed=False), 2.0, delta=TOL)

    def test_a_home_siege_takes_the_bonuses_and_keeps_the_theater_penalty(self):
        cfg = ls.TaomConfig(theaters={"a": ("south", "east"), "b": ("south",), "c": ("north",)}, priorities={"a": ("one",)})
        self.assertEqual(ls.offence_factors(cfg, "a", "b", "one", committed=True, home_siege=True), 1.0)
        self.assertEqual(ls.offence_factors(cfg, "a", "c", "one", committed=True, home_siege=True), 0.35)

    def test_config_matches_the_worktree_file(self):
        cfg = ls.TaomConfig.load(ls.ARMY_TARGETING_JSON)
        self.assertEqual((cfg.besieged_fort_defender, cfg.relief_near, cfg.relief_edge, cfg.relief_radius, cfg.relief_ratio),
                         (3.0, 0.35, 0.85, 2.0, 0.85))
        self.assertEqual(cfg.aggression["empire_s"], 2.0)


def fake_world(**owners):
    """Five forts on a line, one gap (100 units) apart: h1 h2 h3 belong to 'home', f1 f2 to 'foe'."""
    names = ["h1", "h2", "h3", "f1", "f2"]
    forts = {n: ls.Fort(n, n, "home" if n[0] == "h" else "foe", n in ("h3", "f2"), "standard", 2,
                        1000000.0 if n not in ("h3", "f2") else 600000.0, 1.0) for n in names}
    return ls.World.synthetic(forts, {n: (100.0 * i, 0.0) for i, n in enumerate(names)},
                              {a: [b for b in names if abs(names.index(a) - names.index(b)) == 1] for a in names},
                              [("home", "foe")], gap=100.0, owners=owners)


class StrategicTermTests(unittest.TestCase):
    def test_exposure_falls_linearly_to_zero_at_the_range(self):
        self.assertEqual([ls.exposure_weight(x, 3.0) for x in (0.0, 1.5, 3.0, 7.0, None)], [1.0, 0.5, 0.0, 0.0, 0.0])

    def test_strategic_term_grows_with_exposure(self):
        p = replace(ls.CHOSEN, w_exposure=2.0)
        self.assertAlmostEqual(ls.strategic_term(p, 1.5), 1 + 2 * 0.5, delta=TOL)
        self.assertEqual(ls.strategic_term(p, None), 1.0)

    def test_exposure_is_the_path_to_the_nearest_fort_at_war(self):
        w = fake_world()
        self.assertAlmostEqual(w.exposure("h1", "home"), 3.0, delta=TOL)
        self.assertAlmostEqual(w.exposure("h3", "home"), 1.0, delta=TOL)
        w.set_owner("h3", "foe")
        self.assertAlmostEqual(w.exposure("h1", "home"), 2.0, delta=TOL)

    def test_lone_fort_without_a_tier_counts_as_the_crown(self):
        w = ls.World.synthetic({"only": ls.Fort("only", "only", "home", True, "standard", 2, 6e5, 1.0),
                                "foe": ls.Fort("foe", "foe", "foe", False, "standard", 2, 1e6, 1.0)},
                               {"only": (0.0, 0.0), "foe": (100.0, 0.0)}, {"only": ["foe"], "foe": ["only"]}, [("home", "foe")], gap=100.0)
        self.assertEqual(w.tier("only", "home"), "crown")
        self.assertEqual(fake_world().tier("h1", "home"), "standard")

    def test_the_last_fort_of_a_realm_is_its_crown_though_its_tiered_forts_are_lost(self):
        w = fake_world()
        w.forts["h1"] = replace(w.forts["h1"], tier="crown")
        w.set_owner("h1", "foe")
        w.set_owner("h3", "foe")
        self.assertEqual(w.tier("h2", "home"), "crown")


class LadderRuleTests(unittest.TestCase):
    def setUp(self):
        self.w = fake_world()

    def situation(self, armies, **kw):
        return ls.Situation(self.w, armies, **kw)

    def test_attack_needs_the_high_chance_odds_not_the_engine_two(self):
        a = ls.Army("a", "home", 1500.0, gaps={"f2": 1.0})
        for defence, legal in ((999.9, True), (1000.1, False)):
            s = self.situation([a], defence={"f2": defence})
            self.assertEqual(ls.score(s, a, "f2", ls.BESIEGE, "ladder").total > 0, legal)
            self.assertEqual(ls.score(s, a, "f2", ls.BESIEGE, "phase1").total, 0.0)

    def test_retake_is_legal_at_lower_odds_and_takes_the_retake_rung(self):
        self.w.set_owner("h3", "foe")
        a = ls.Army("a", "home", 1250.0, gaps={"h3": 1.0})
        s = self.situation([a], defence={"h3": 1000.0}, lost={"h3": "home"})
        self.assertEqual(ls.score(s, a, "h3", ls.BESIEGE, "ladder").parts["rung"], ls.CHOSEN.retake_castle)
        self.assertEqual(ls.score(self.situation([a], defence={"h3": 1000.0}), a, "h3", ls.BESIEGE, "ladder").total, 0.0)

    def test_a_lost_fort_keeps_the_retake_rung_at_high_odds(self):
        self.w.set_owner("h3", "foe")
        a = ls.Army("a", "home", 4000.0, gaps={"h3": 1.0})
        s = self.situation([a], defence={"h3": 1000.0}, lost={"h3": "home"})
        self.assertEqual(ls.score(s, a, "h3", ls.BESIEGE, "ladder").parts["rung"], ls.CHOSEN.retake_castle)

    def test_below_the_high_odds_only_an_aggressive_realm_attacks_at_rung_one(self):
        a = ls.Army("a", "home", 1200.0, gaps={"f2": 1.0})
        for aggression, rung in ((1.0, 0.0), (2.0, 1.0)):
            s = self.situation([a], defence={"f2": 1000.0}, config=ls.TaomConfig(aggression={"home": aggression}))
            self.assertEqual(ls.score(s, a, "f2", ls.BESIEGE, "ladder").parts["rung"], rung)

    def test_starve_town_opens_weak_siege_for_normal_towns_only(self):
        for men, rung in ((950.0, 0.0), (1000.0, ls.CHOSEN.starve_town), (1200.0, ls.CHOSEN.starve_town), (1500.0, ls.CHOSEN.attack_town)):
            a = ls.Army("a", "home", men, gaps={"f1": 1.0})
            s = self.situation([a], defence={"f1": 999.9})
            self.assertEqual(ls.score(s, a, "f1", ls.BESIEGE, "ladder").parts["rung"], rung, men)

        self.w.forts["f1"] = replace(self.w.forts["f1"], stronghold=True)
        a = ls.Army("a", "home", 1200.0, gaps={"f1": 1.0})
        for aggression, rung in ((1.0, 0.0), (2.0, 1.0)):
            s = self.situation([a], defence={"f1": 1000.0}, config=ls.TaomConfig(aggression={"home": aggression}))
            self.assertEqual(ls.score(s, a, "f1", ls.BESIEGE, "ladder").parts["rung"], rung, aggression)

        a_castle = ls.Army("a", "home", 1200.0, gaps={"f2": 1.0})
        self.assertEqual(ls.score(self.situation([a_castle], defence={"f2": 1000.0}), a_castle, "f2", ls.BESIEGE, "ladder").total, 0.0)

    def test_starve_town_applies_to_retake_below_retake_odds_and_turns_off_at_normal_odds(self):
        self.w.set_owner("h2", "foe")
        a_weak = ls.Army("a", "home", 1100.0, gaps={"h2": 1.0})
        s_weak = self.situation([a_weak], defence={"h2": 1000.0}, lost={"h2": "home"})
        self.assertEqual(ls.score(s_weak, a_weak, "h2", ls.BESIEGE, "ladder").parts["rung"], ls.CHOSEN.starve_town)

        s_agg = self.situation([a_weak], defence={"h2": 1000.0}, lost={"h2": "home"}, config=ls.TaomConfig(aggression={"home": 2.0}))
        self.assertEqual(ls.score(s_agg, a_weak, "h2", ls.BESIEGE, "ladder").parts["rung"], ls.CHOSEN.retake_town)

        a_ok = ls.Army("a", "home", 1250.0, gaps={"h2": 1.0})
        s_ok = self.situation([a_ok], defence={"h2": 1000.0}, lost={"h2": "home"})
        self.assertEqual(ls.score(s_ok, a_ok, "h2", ls.BESIEGE, "ladder").parts["rung"], ls.CHOSEN.retake_town)

        off = replace(ls.CHOSEN, starve_town_odds=1.5)
        a_town = ls.Army("a", "home", 1200.0, gaps={"f1": 1.0})
        s_town = self.situation([a_town], defence={"f1": 1000.0})
        self.assertEqual(ls.score(s_town, a_town, "f1", ls.BESIEGE, "ladder", off).total, 0.0)
        self.assertEqual(ls.score(s_weak, a_weak, "h2", ls.BESIEGE, "ladder", off).total, 0.0)

    def test_starve_rule_off_and_high_aggression_separate_starve_from_aggression(self):
        off = replace(ls.CHOSEN, starve_town_odds=1.5)
        a = ls.Army("a", "home", 1200.0, gaps={"f1": 1.0})
        s = self.situation([a], defence={"f1": 1000.0}, config=ls.TaomConfig(aggression={"home": 2.0}))
        self.assertEqual(ls.score(s, a, "f1", ls.BESIEGE, "ladder", off).parts["rung"], 1.0)

        for men, expected in ((900.0, 1.0), (1100.0, ls.CHOSEN.starve_town), (1600.0, ls.CHOSEN.attack_town)):
            high = ls.Army("a", "home", men, gaps={"f1": 1.0})
            s_high = self.situation([high], defence={"f1": 1000.0}, config=ls.TaomConfig(aggression={"home": 2.5}))
            self.assertEqual(ls.score(s_high, high, "f1", ls.BESIEGE, "ladder").parts["rung"], expected, men)

    def test_stronghold_checks_current_holder_culture_against_fort_culture(self):
        forts = {
            "h1": ls.Fort("h1", "h1", "home", False, "standard", 2, 1e6, 1.0, stronghold=True, culture="elves"),
            "f1": ls.Fort("f1", "f1", "foe", False, "standard", 2, 1e6, 1.0),
        }
        w = ls.World.synthetic(forts, {"h1": (0.0, 0.0), "f1": (100.0, 0.0)}, {"h1": ["f1"], "f1": ["h1"]},
                               [("home", "foe"), ("home", "orcs")], gap=100.0, owners={"h1": "foe"},
                               kingdom_cultures={"home": "elves", "foe": "elves", "orcs": "orcs"})
        a = ls.Army("a", "home", 1100.0, gaps={"h1": 1.0})
        self.assertTrue(w.is_stronghold("h1"))
        s_same = ls.Situation(w, [a], defence={"h1": 1000.0}, lost={"h1": "home"}, front={"h1": 1.0})
        self.assertEqual(ls.score(s_same, a, "h1", ls.BESIEGE, "ladder").total, 0.0)
        self.assertGreater(ls.score(ls.Situation(w, [a], defence={"h1": 700.0}, lost={"h1": "home"}, front={"h1": 1.0}),
                                    a, "h1", ls.BESIEGE, "ladder").total, 0.0, "the stronghold still falls to the normal odds")

        w.set_owner("h1", "orcs")
        self.assertFalse(w.is_stronghold("h1"))
        s_other = ls.Situation(w, [a], defence={"h1": 1000.0}, lost={"h1": "home"}, front={"h1": 1.0})
        self.assertEqual(ls.score(s_other, a, "h1", ls.BESIEGE, "ladder").parts["rung"], ls.CHOSEN.starve_town)

    def test_standing_camp_keeps_class_from_odds_and_moves_weak_hold_to_distance(self):
        camper = ls.Army("a", "home", 1200.0, gaps={"f1": 0.0}, target="f1", mission=ls.BESIEGE, sieging=True)
        front_travel = self.w.front("f1", "home") * ls.defend_travel_score(0.0)
        s_starve = self.situation([camper], defence={"f1": 1000.0}, sieges={"f1": ("home", 1200.0)})
        starve_res = ls.score(s_starve, camper, "f1", ls.BESIEGE, "ladder")
        starve_running = max(1.0, ls.CHOSEN.starve_town * 1.3 / 4.0)
        self.assertAlmostEqual(starve_res.parts["rung"], starve_running, delta=TOL)
        self.assertAlmostEqual(starve_res.parts["distance"],
                               front_travel * (ls.CHOSEN.starve_town * ls.CHOSEN.weak_camp_factor / 4.0) / starve_running, delta=TOL)

        high_starve = replace(ls.CHOSEN, starve_town=4.0)
        high_res = ls.score(s_starve, camper, "f1", ls.BESIEGE, "ladder", high_starve)
        self.assertAlmostEqual(high_res.parts["rung"], 4.0 * 1.3 / 4.0, delta=TOL)
        self.assertAlmostEqual(high_res.parts["distance"],
                               front_travel * (4.0 * high_starve.weak_camp_factor / 4.0) / (4.0 * 1.3 / 4.0), delta=TOL)

        self.w.forts["f1"] = replace(self.w.forts["f1"], stronghold=True)
        stronghold_res = ls.score(s_starve, camper, "f1", ls.BESIEGE, "ladder")
        self.assertAlmostEqual(stronghold_res.parts["rung"], 1.0, delta=TOL)
        self.assertAlmostEqual(stronghold_res.parts["distance"],
                               front_travel * (1.0 * ls.CHOSEN.weak_camp_factor / 4.0), delta=TOL)

        self.w.forts["f1"] = replace(self.w.forts["f1"], stronghold=False)
        strong = replace(camper, strength=1500.0)
        s_normal = self.situation([strong], defence={"f1": 1000.0}, sieges={"f1": ("home", 1500.0)})
        normal_res = ls.score(s_normal, strong, "f1", ls.BESIEGE, "ladder")
        self.assertAlmostEqual(normal_res.parts["rung"], ls.CHOSEN.attack_town * 1.3 / 4.0, delta=TOL)
        self.assertAlmostEqual(normal_res.parts["distance"], front_travel, delta=TOL)

        joiner = ls.Army("b", "home", 1000.0, gaps={"f1": 1.0})
        weak_join = ls.score(self.situation([joiner], defence={"f1": 1000.0}, sieges={"f1": ("home", 400.0)}),
                             joiner, "f1", ls.BESIEGE, "ladder")
        self.assertEqual(weak_join.parts["rung"], ls.CHOSEN.starve_town)
        self.assertAlmostEqual(weak_join.parts["distance"], self.w.front("f1", "home") * ls.defend_travel_score(1.0 * self.w.gap), delta=TOL)
        self.assertEqual(ls.score(self.situation([joiner], defence={"f1": 1000.0}, sieges={"f1": ("home", 500.0)}),
                                  joiner, "f1", ls.BESIEGE, "ladder").parts["rung"], ls.CHOSEN.attack_town)

    def test_a_siege_takes_the_defend_travel_score(self):
        for gaps in (1.0, 4.0):
            a = ls.Army("a", "home", 4000.0, gaps={"f1": gaps})
            s = self.situation([a], defence={"f1": 500.0})
            got = ls.score(s, a, "f1", ls.BESIEGE, "ladder").total
            without = ls.score(s, a, "f1", ls.BESIEGE, "ladder", replace(ls.CHOSEN, attack_travel=0.0)).total
            self.assertAlmostEqual(got / without, ls.defend_travel_score(gaps * self.w.gap), delta=TOL)

    def test_a_hopeless_relief_is_no_option_until_enough_armies_go(self):
        self.assertFalse(self.w.forts["h1"].castle)
        a = ls.Army("a", "home", 500.0, gaps={"h1": 1.0})
        friend = ls.Army("b", "home", 1000.0, gaps={"h1": 1.0}, target="h1", mission=ls.DEFEND)
        for armies, besiegers, legal in (([a], 1000.0, True), ([a], 1001.0, False), ([a], 3000.0, False), ([a, friend], 3000.0, True)):
            got = ls.score(self.situation(armies, sieges={"h1": ("foe", besiegers)}), a, "h1", ls.DEFEND, "ladder").total
            self.assertEqual(got > 0.0, legal, (len(armies), besiegers))

    def test_a_normal_castle_needs_the_strength_of_the_camp_and_a_tiered_or_last_one_half_of_it(self):
        a = ls.Army("a", "home", 500.0, gaps={"h3": 1.0})
        friend = ls.Army("b", "home", 400.0, gaps={"h3": 1.0}, target="h3", mission=ls.DEFEND)

        def goes(armies, besiegers):
            return ls.score(self.situation(armies, sieges={"h3": ("foe", besiegers)}), a, "h3", ls.DEFEND, "ladder").total > 0.0
        self.assertTrue(self.w.forts["h3"].castle and self.w.tier("h3", "home") == "standard")
        self.assertEqual([goes([a], 500.0), goes([a], 501.0), goes([a, friend], 900.0), goes([a, friend], 901.0)], [True, False, True, False])
        standard = self.w.forts["h3"]
        for tier in ("key", "crown"):
            self.w.forts["h3"] = replace(standard, tier=tier)
            self.assertEqual([goes([a], 1000.0), goes([a], 1001.0)], [True, False], tier)
        self.w.forts["h3"] = standard
        for fort in ("h1", "h2"):
            self.w.set_owner(fort, "foe")
        self.assertEqual([goes([a], 1000.0), goes([a], 1001.0)], [True, False], "the last fort")

    def test_a_far_siege_is_damped_and_never_vetoed(self):
        far = 1.1 * ls.SIEGE_REACH_DAYS * ls.UNITS_PER_DAY / self.w.gap
        a = ls.Army("a", "home", 4000.0, gaps={"f1": far})
        s = self.situation([a], defence={"f1": 500.0})
        got = ls.score(s, a, "f1", ls.BESIEGE, "ladder").total
        without = ls.score(s, a, "f1", ls.BESIEGE, "ladder", replace(ls.CHOSEN, attack_travel=0.0)).total
        self.assertAlmostEqual(got / without, 0.1, delta=TOL)

    def test_the_tier_pays_for_the_first_relief_only(self):
        self.w.forts["h1"] = replace(self.w.forts["h1"], tier="crown")
        a = ls.Army("a", "home", 1250.0, gaps={"h1": 1.0}, target="h1", mission=ls.DEFEND)
        b = ls.Army("b", "home", 1000.0, gaps={"h1": 1.0})
        siege = {"h1": ("foe", 1000.0)}
        first = ls.score(self.situation([b], sieges=siege), b, "h1", ls.DEFEND, "ladder")
        second = ls.score(self.situation([a, b], sieges=siege), b, "h1", ls.DEFEND, "ladder")
        self.assertAlmostEqual(first.parts["value"] / second.parts["value"], ls.CHOSEN.crown, delta=TOL)

    def test_running_siege_is_never_stickier_than_the_march(self):
        a = ls.Army("a", "home", 2000.0, gaps={"f1": 0.0}, target="f1", mission=ls.BESIEGE)
        marching = ls.score(self.situation([a], defence={"f1": 500.0}), a, "f1", ls.BESIEGE, "ladder").total
        b = replace(a, sieging=True)
        running = ls.score(self.situation([b], defence={"f1": 500.0}, sieges={"f1": ("home", 2000.0)}), b, "f1", ls.BESIEGE, "ladder").total
        self.assertAlmostEqual(running, marching, delta=1e-6 * marching)

    def test_a_lone_lord_defends_his_village_before_he_raids_one_and_relieves_a_castle_before_both(self):
        strength, gap = 200.0, ls.UNITS_PER_DAY * 1.09
        village = ls.sv.engine_value(True, 1000.0, [250.0], False) - ls.sv.engine_value(True, 1000.0, [], False)
        castle = ls.sv.engine_value(True, 1000.0, [250.0] * 3, False)
        for gaps in (0.5, 1.0, 2.0, 3.0):
            common = dict(our_strength=strength, distance=gaps * gap, gap=gap)
            defence = ls.engine_score(ls.DEFEND, ls.EngineInputs(value=village, is_village=True, is_town=False, besieger_strength=strength, **common))
            raid = ls.engine_score(ls.RAID, ls.EngineInputs(value=village, is_village=True, is_town=False, inside_strength=50.0, **common))
            relief = ls.engine_score(ls.DEFEND, ls.EngineInputs(value=castle, is_town=False, besieger_strength=strength, **common))
            defence *= ls.TaomConfig().defender * ls.CHOSEN.village_defence * ls.defend_travel_score(gaps * gap, besieged=False)
            raid *= ls.raid_distance_score(gaps * gap, gap)
            relief *= ls.CHOSEN.defend_castle * ls.CHOSEN.overall_scale * ls.defend_travel_score(gaps * gap)
            self.assertTrue(raid < defence < relief, (gaps, raid, defence, relief))

    def test_one_relief_per_siege(self):
        going = [ls.Army(i, "home", 625.0, gaps={"h1": 1.0}, target="h1", mission=ls.DEFEND) for i in ("a", "c")]
        b = ls.Army("b", "home", 1000.0, gaps={"h1": 1.0})
        for besiegers, damped in ((1000.0, True), (1001.0, False)):
            s = self.situation([*going, b], sieges={"h1": ("foe", besiegers)})
            self.assertEqual(ls.score(s, b, "h1", ls.DEFEND, "ladder").parts["relief"], ls.CHOSEN.relief_damping if damped else 1.0)
            self.assertEqual(ls.score(s, going[0], "h1", ls.DEFEND, "ladder").parts["relief"], 1.0)

    def test_offence_factors_return_once_no_home_fort_is_besieged(self):
        cfg = ls.TaomConfig(priorities={"home": ("f1",)})
        a = ls.Army("a", "home", 4000.0, gaps={"f1": 1.0, "h1": 2.0}, target="f1", mission=ls.BESIEGE)
        calm = ls.score(self.situation([a], defence={"f1": 500.0}, config=cfg), a, "f1", ls.BESIEGE, "ladder")
        home = ls.score(self.situation([a], defence={"f1": 500.0}, sieges={"h1": ("foe", 900.0)}, config=cfg), a, "f1", ls.BESIEGE, "ladder")
        self.assertAlmostEqual(calm.total / home.total, 12.0, delta=TOL)

    def test_ally_relief_needs_a_weight_and_an_absent_owner(self):
        self.w.forts["ally1"] = ls.Fort("ally1", "ally1", "friend", False, "standard", 2, 1e6, 1.0)
        w = ls.World.synthetic(self.w.forts, {**self.w.points, "ally1": (0.0, 100.0)}, {**self.w.links, "ally1": []},
                               [("home", "foe"), ("friend", "foe")], gap=100.0, allies=[("home", "friend")])
        a = ls.Army("a", "home", 1000.0, gaps={"ally1": 1.0})
        owner_army = ls.Army("o", "friend", 1000.0, gaps={"ally1": 2.0})
        siege = {"ally1": ("foe", 900.0)}
        on = replace(ls.CHOSEN, allied_weight=0.5)
        self.assertEqual(ls.score(ls.Situation(w, [a], sieges=siege), a, "ally1", ls.DEFEND, "ladder", ls.CHOSEN).total, 0.0)
        self.assertGreater(ls.score(ls.Situation(w, [a], sieges=siege), a, "ally1", ls.DEFEND, "ladder", on).total, 0.0)
        self.assertEqual(ls.score(ls.Situation(w, [a, owner_army], sieges=siege), a, "ally1", ls.DEFEND, "ladder", on).total, 0.0)

    def test_a_castle_siege_with_enough_besiegers_takes_no_second_army(self):
        defence = 1000.0
        inside = defence / (1.0 + 0.33 * self.w.forts["f2"].walls)
        outsider = ls.Army("a", "home", 2000.0, gaps={"f2": 1.0, "f1": 1.0})
        in_camp = ls.Army("b", "home", 2000.0, gaps={"f2": 0.0}, target="f2", mission=ls.BESIEGE, sieging=True)
        full = self.situation([outsider], defence={"f2": defence}, sieges={"f2": ("home", 2.0 * inside)})
        under = self.situation([outsider], defence={"f2": defence}, sieges={"f2": ("home", 1.99 * inside)})
        town = self.situation([outsider], defence={"f1": defence}, sieges={"f1": ("home", 3.0 * inside)})
        self.assertTrue(self.w.forts["f2"].castle and not self.w.forts["f1"].castle)
        self.assertEqual(ls.score(full, outsider, "f2", ls.BESIEGE, "ladder").total, 0.0)
        self.assertGreater(ls.score(full, outsider, "f2", ls.BESIEGE, "phase1").total, 0.0)
        self.assertGreater(ls.score(under, outsider, "f2", ls.BESIEGE, "ladder").total, 0.0)
        self.assertGreater(ls.score(town, outsider, "f1", ls.BESIEGE, "ladder").total, 0.0)
        self.assertGreater(ls.score(self.situation([in_camp], defence={"f2": defence}, sieges={"f2": ("home", 3.0 * inside)}),
                                    in_camp, "f2", ls.BESIEGE, "ladder").total, 0.0)
        self.assertGreater(ls.score(full, outsider, "f2", ls.BESIEGE, "ladder", replace(ls.CHOSEN, castle_join_odds=6.0)).total, 0.0)

    def test_home_siege_weak_term_edges_and_weak_town_damping(self):
        for days, expected in ((0.0, 0.35), (2.5, 0.35), (3.75, 0.675), (5.0, 1.0), (7.0, 1.0),
                               (math.inf, 1.0), (-math.inf, 1.0), (math.nan, 1.0), (-1.0, 1.0)):
            self.assertAlmostEqual(ls.home_siege_weak_term(ls.CHOSEN, days), expected, delta=TOL, msg=days)
        off = replace(ls.CHOSEN, home_siege_weak_scale=1.0)
        for days in (0.0, 2.5, 3.75, 5.0, math.inf, math.nan, -1.0):
            self.assertEqual(ls.home_siege_weak_term(off, days), 1.0)
        self.assertEqual(ls.home_siege_weak_term(replace(ls.CHOSEN, home_siege_weak_fade_days=2.5), 1.0), 1.0)

        gap_days = ls.UNITS_PER_DAY / self.w.gap
        fresh = ls.Army("a", "home", 1200.0, gaps={"f1": 1.0, "h1": 2.0 * gap_days})
        calm = ls.score(self.situation([fresh], defence={"f1": 1000.0}), fresh, "f1", ls.BESIEGE, "ladder").total
        near = ls.score(self.situation([fresh], defence={"f1": 1000.0}, sieges={"h1": ("foe", 1000.0)}),
                        fresh, "f1", ls.BESIEGE, "ladder").total
        self.assertAlmostEqual(near / calm, 0.35, delta=TOL)
        mid_army = replace(fresh, gaps={"f1": 1.0, "h1": 3.75 * gap_days})
        mid = ls.score(self.situation([mid_army], defence={"f1": 1000.0}, sieges={"h1": ("foe", 1000.0)}),
                       mid_army, "f1", ls.BESIEGE, "ladder").total
        self.assertAlmostEqual(mid / calm, 0.675, delta=TOL)

        camper_near = ls.Army("c", "home", 1200.0, gaps={"f1": 0.0, "h1": 2.0 * gap_days}, target="f1", mission=ls.BESIEGE, sieging=True)
        camper_far = replace(camper_near, gaps={"f1": 0.0, "h1": 6.0 * gap_days})
        camp_near = ls.score(self.situation([camper_near], defence={"f1": 1000.0}, sieges={"f1": ("home", 1200.0), "h1": ("foe", 1000.0)}),
                             camper_near, "f1", ls.BESIEGE, "ladder").total
        camp_far = ls.score(self.situation([camper_far], defence={"f1": 1000.0}, sieges={"f1": ("home", 1200.0), "h1": ("foe", 1000.0)}),
                            camper_far, "f1", ls.BESIEGE, "ladder").total
        self.assertAlmostEqual(camp_near / camp_far, 0.35, delta=TOL)

        strong = replace(fresh, strength=2000.0)
        self.assertAlmostEqual(
            ls.score(self.situation([strong], defence={"f1": 1000.0}, sieges={"h1": ("foe", 1000.0)}), strong, "f1", ls.BESIEGE, "ladder").total,
            ls.score(self.situation([strong], defence={"f1": 1000.0}), strong, "f1", ls.BESIEGE, "ladder").total, delta=TOL)

    def test_peace_besieger_does_not_count_as_home_siege(self):
        gap_days = ls.UNITS_PER_DAY / self.w.gap
        fresh = ls.Army("a", "home", 1200.0, gaps={"f1": 1.0, "h1": 2.0 * gap_days})
        peace_s = self.situation([fresh], defence={"f1": 1000.0}, sieges={"h1": ("neutral", 1000.0)})
        self.assertEqual(peace_s.nearest_home_siege_days(fresh), math.inf)
        self.assertFalse(peace_s.home_siege(fresh))
        self.assertAlmostEqual(
            ls.score(peace_s, fresh, "f1", ls.BESIEGE, "ladder").total,
            ls.score(self.situation([fresh], defence={"f1": 1000.0}), fresh, "f1", ls.BESIEGE, "ladder").total, delta=TOL)

    def test_standing_weak_camp_hold_covers_aggression_six(self):
        self.w.forts["f1"] = replace(self.w.forts["f1"], stronghold=True)
        cfg = ls.TaomConfig(aggression={"home": 6.0}, commitment=1.0)
        camper = ls.Army("a", "home", 1000.0, gaps={"f1": 0.0}, target="f1", mission=ls.BESIEGE, sieging=True)
        lifted = replace(camper, sieging=False)
        stay = ls.score(self.situation([camper], defence={"f1": 2999.0}, sieges={"f1": ("home", 1000.0)}, config=cfg),
                        camper, "f1", ls.BESIEGE, "ladder")
        start = ls.score(self.situation([lifted], defence={"f1": 2999.0}, config=cfg),
                         lifted, "f1", ls.BESIEGE, "ladder")
        self.assertAlmostEqual(stay.parts["distance"], self.w.front("f1", "home") * ls.defend_travel_score(0.0) * 1.4625, delta=TOL)
        self.assertGreaterEqual(stay.total, start.total)

class ReliefRuleTests(unittest.TestCase):
    def test_an_enemy_army_counts_only_above_the_ratio(self):
        cfg = ls.TaomConfig(relief_ratio=0.85)
        self.assertTrue(ls.qualifies_as_relief_threat(cfg, 2551.0, 3000.0))
        self.assertFalse(ls.qualifies_as_relief_threat(cfg, 2550.0, 3000.0))
        self.assertFalse(ls.qualifies_as_relief_threat(cfg, 2549.0, 3000.0))

    def test_no_real_strength_or_a_non_finite_one_never_counts(self):
        cfg = ls.TaomConfig(relief_ratio=0.85)
        for enemy, ours in ((1000.0, 0.0), (1000.0, -5.0), (math.inf, 3000.0), (math.nan, 3000.0), (1000.0, math.inf)):
            self.assertFalse(ls.qualifies_as_relief_threat(cfg, enemy, ours), (enemy, ours))

    def test_the_nearest_counting_army_sets_the_distance(self):
        cfg = ls.TaomConfig(relief_ratio=0.85)
        armies = [(5000.0, 3.0), (2000.0, 0.5), (4000.0, 1.5)]
        self.assertEqual(ls.nearest_relief_threat(cfg, 3000.0, armies), 1.5)
        self.assertEqual(ls.nearest_relief_threat(cfg, 3000.0, [(2000.0, 0.5)]), math.inf)

    def test_the_multiplier_is_one_beyond_the_radius(self):
        cfg = ls.TaomConfig()
        self.assertEqual(ls.relief_threat_multiplier(cfg, 2.5), 1.0)
        self.assertEqual(ls.relief_threat_multiplier(cfg, math.inf), 1.0)


class EvaluateTests(unittest.TestCase):
    def scenario(self, *cases):
        return ls.Scenario("z", "title", "expected", tuple(cases))

    def test_a_margin_of_infinity_counts_as_no_rival_unless_zero_is_expected(self):
        scenario = self.scenario(("a", lambda m, p: math.inf), ("b", lambda m, p: 2.0), ("c", lambda m, p: math.inf, ls.ZERO))
        r = ls.evaluate(scenario, "ladder", ls.CHOSEN)
        self.assertEqual((r.ok, r.passed, r.total, r.no_rival), (True, 3, 3, 1))
        self.assertEqual(ls.cell(r), "PASS 3/3 (1 no rival)")

    def test_a_cell_without_a_vacuous_case_has_no_count(self):
        r = ls.evaluate(self.scenario(("a", lambda m, p: 1.5)), "ladder", ls.CHOSEN)
        self.assertEqual(ls.cell(r), "PASS 1/1")
        r = ls.evaluate(self.scenario(("a", lambda m, p: 0.9)), "ladder", ls.CHOSEN)
        self.assertEqual(ls.cell(r), "FAIL 0/1")

    def test_a_tie_case_passes_and_stays_out_of_the_smallest_margin(self):
        r = ls.evaluate(self.scenario(("tie", lambda m, p: 1.0, ls.TIE), ("real", lambda m, p: 1.7)), "ladder", ls.CHOSEN)
        self.assertEqual((r.ok, r.margin, r.worst), (True, 1.7, "real"))

    def test_the_table_cell_is_used_for_every_mode(self):
        scenario = self.scenario(("a", lambda m, p: math.inf if m == "trunk" else 2.0))
        world = fake_world()
        with mock.patch.object(ls, "build_scenarios", return_value=[scenario]):
            line = ls.scenario_table(world, ls.CHOSEN)[2]
        self.assertIn("| PASS 1/1 (1 no rival) | PASS 1/1 | PASS 1/1 |", line)


class DataPresenceTests(unittest.TestCase):
    def test_a_missing_lxml_means_no_live_data_for_the_simulator_too(self):
        with mock.patch.object(os.path, "exists", return_value=True), mock.patch.object(sv.importlib.util, "find_spec", return_value=None):
            self.assertFalse(ls.live_data_present())

    def test_a_missing_distance_cache_means_no_live_data(self):
        with mock.patch.object(os.path, "exists", side_effect=lambda path: path != ls.DISTANCE_CACHE), \
                mock.patch.object(sv.importlib.util, "find_spec", return_value=object()):
            self.assertEqual(ls.missing_data(), [ls.DISTANCE_CACHE])

    def test_the_config_is_not_a_data_check_because_the_import_already_needs_it(self):
        with mock.patch.object(os.path, "exists", side_effect=lambda path: path != ls.ARMY_TARGETING_JSON), \
                mock.patch.object(sv.importlib.util, "find_spec", return_value=object()):
            self.assertEqual(ls.missing_data(), [])

    def test_the_main_function_exits_2_without_the_data(self):
        with mock.patch.object(ls, "missing_data", return_value=["x"]), mock.patch.object(sys, "stderr"):
            self.assertEqual(ls.main([]), 2)


class OuterFactorTests(unittest.TestCase):
    def test_raid_distance_ends_at_five_gaps(self):
        for distance, expected in ((0.0, 0.775), (250.0, 0.325), (375.0, 0.1), (500.0, 0.1), (500.1, 0.0)):
            self.assertAlmostEqual(ls.raid_distance_score(distance, 100.0), expected, delta=TOL)

    def test_food_below_the_need_lowers_the_score_and_stops_a_raid_or_a_gathering(self):
        self.assertEqual(ls.food_score(8.0, 8.0), 1.0)
        self.assertAlmostEqual(ls.food_score(4.0, 8.0), 0.55, delta=TOL)
        self.assertEqual(ls.food_score(4.0, 8.0, gathering_or_raiding=True), 0.0)


class PassRangeTests(unittest.TestCase):
    def test_walks_out_from_the_chosen_value_and_stops_at_the_first_failure(self):
        bad = {1: ["low"], 5: ["high"]}
        self.assertEqual(ls.pass_range([1, 2, 3, 4, 5, 6], 3, lambda v: bad.get(v, [])), (2, 4, ["low"], ["high"]))

    def test_an_end_without_a_failure_is_reported_as_open(self):
        self.assertEqual(ls.pass_range([1, 2, 3], 2, lambda v: []), (1, 3, [], []))

    def test_a_failing_chosen_value_has_no_range(self):
        self.assertEqual(ls.pass_range([1, 2, 3], 2, lambda v: ["x"])[:2], (None, None))


class CacheReaderTests(unittest.TestCase):
    def test_reads_the_engine_binary_layout(self):
        def s(text):
            raw = text.encode()
            return bytes([len(raw)]) + raw
        blob = struct.pack("<IIi", 1, 2, 1) + s("a") + b"\x00" + struct.pack("<i", 2)
        blob += s("b") + b"\x00" + struct.pack("<f", 12.5) + s("c") + b"\x00" + struct.pack("<f", 30.0)
        blob += struct.pack("<i", 2) + s("a") + s("b") + s("b") + s("a")
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "cache.bin")
            with open(path, "wb") as f:
                f.write(blob)
            distances, links = ls.read_distance_cache(path)
        self.assertEqual(distances[("a", "b")], 12.5)
        self.assertEqual(distances[("a", "c")], 30.0)
        self.assertEqual(links, {"a": ["b"], "b": ["a"]})


@unittest.skipUnless(ls.live_data_present(), "TAOM_Map, the distance cache or the engine dump is not on this machine")
class LiveScenarioTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.world = ls.World.live()

    def test_town_gap_uses_the_engine_path_cache(self):
        # read the cache file directly, not through World.path, and compare with the straight-line gap of the map
        distances, _ = ls.read_distance_cache(ls.DISTANCE_CACHE)
        towns = [f for f in sv.load_settlements().values() if not f["castle"]]
        ids = [f["id"] for f in towns]
        from_cache = [min(distances.get((a, b), distances.get((b, a), ls.NO_PATH)) for b in ids if b != a) for a in ids]
        straight = [min(math.hypot(a["x"] - b["x"], a["y"] - b["y"]) for b in towns if b is not a) for a in towns]
        self.assertAlmostEqual(self.world.gap, sum(from_cache) / len(from_cache), delta=TOL)
        self.assertGreater(abs(self.world.gap - sum(straight) / len(straight)) / self.world.gap, 0.1)

    def test_every_scenario_passes_with_the_chosen_values(self):
        failed = [(r.key, r.title, r.worst) for r in ls.run_scenarios(self.world, "ladder", ls.CHOSEN) if not r.ok]
        self.assertEqual(failed, [])

    def test_the_requested_scenarios_are_all_there(self):
        self.assertTrue((set("abcdefghijklmnopqrstuvwxyz") | {"aa"}) <= {r.key for r in ls.run_scenarios(self.world, "ladder", ls.CHOSEN)})

    def test_no_scenario_of_the_ladder_column_has_a_vacuous_case(self):
        self.assertEqual([(r.key, r.no_rival) for r in ls.run_scenarios(self.world, "ladder", ls.CHOSEN) if r.no_rival], [])

    def test_in_scenario_p_the_losing_score_is_above_zero_in_every_mode(self):
        p_scenario = next(sc for sc in ls.build_scenarios(self.world) if sc.key == "p")
        for mode in ("trunk", "phase1", "ladder"):
            for case in p_scenario.cases:
                margin = case[1](mode, ls.CHOSEN)
                self.assertTrue(0.0 < margin < math.inf, (mode, case[0], margin))

    def test_in_scenario_g_the_attack_scores_in_every_mode(self):
        g_scenario = next(sc for sc in ls.build_scenarios(self.world) if sc.key == "g")
        for mode in ("trunk", "phase1", "ladder"):
            self.assertTrue(all(case[1](mode, ls.CHOSEN) > 0.0 for case in g_scenario.cases), mode)

    def test_a_change_to_relief_near_changes_the_relief_scenario_margin(self):
        def margin(near):
            cfg = replace(ls.TaomConfig.load(), relief_near=near)
            scenario = next(sc for sc in ls.build_scenarios(self.world, config=cfg) if sc.key == "s")
            return ls.evaluate(scenario, "ladder", ls.CHOSEN)
        low, high = margin(0.35), margin(0.55)
        self.assertTrue(low.ok and high.ok)
        # the smallest counted case is the army at 1 gap: 1 / (near + 0.5 * (edge - near)), edge 0.85
        self.assertAlmostEqual(low.margin, 1.0 / 0.6, delta=1e-6)
        self.assertAlmostEqual(high.margin, 1.0 / 0.7, delta=1e-6)

    def test_the_relief_scenario_fails_where_the_threat_is_ignored(self):
        scenario = next(sc for sc in ls.build_scenarios(self.world) if sc.key == "s")
        self.assertFalse(ls.evaluate(scenario, "trunk", ls.CHOSEN).ok)
        for mode in ("phase1", "ladder"):
            self.assertTrue(ls.evaluate(scenario, mode, ls.CHOSEN).ok, mode)

    def test_each_remaining_weight_is_held_by_a_scenario_when_it_alone_is_neutral(self):
        for change, expected in ((dict(production_exponent=0.0), {"t"}), (dict(w_exposure=0.0), {"b", "c"}),
                                 (dict(crown=1.0), {"a", "d", "p"}), (dict(key=1.0), {"j"}),
                                 (dict(cover_odds=1.2), {"h", "i"}), (dict(castle_relief_min_odds=0.5), {"r"}),
                                 (dict(castle_join_odds=6.0), {"u"}), (dict(weak_camp_factor=4.0), {"y"}),
                                 (dict(home_siege_weak_scale=1.0), {"y"})):
            failed = {r.key for r in ls.run_scenarios(self.world, "ladder", replace(ls.CHOSEN, **change)) if not r.ok}
            self.assertTrue(expected <= failed, (change, failed))

    def test_a_castle_limit_above_an_equal_army_fails_scenarios_and_raises_nothing(self):
        failed = {r.key for r in ls.run_scenarios(self.world, "ladder", replace(ls.CHOSEN, castle_relief_min_odds=1.05)) if not r.ok}
        self.assertTrue({"h", "r"} <= failed, failed)

    def test_the_sweep_gives_a_range_around_both_relief_limits(self):
        rows = {r[0]: r[1:4] for r in ls.sweep(self.world, ls.CHOSEN, ("castle_relief_min_odds", "cover_odds", "castle_join_odds"))}
        self.assertEqual(rows["castle_relief_min_odds"], (1.0, 1.0, 1.0))
        self.assertEqual(rows["cover_odds"], (1.25, 1.25, 1.25))
        self.assertEqual(rows["castle_join_odds"], (2.0, 1.75, 2.0))

    def attack_ratios(self, castle):
        """Ladder score over phase 1 score of an attack on every real fort at war with front score above 0, 3,000 men against 1,200."""
        ratios = {}
        for gaps in (1.0, 3.0):
            for k in {f.kingdom for f in self.world.forts.values()}:
                for t in self.world.enemies(k):
                    if self.world.forts[t].castle == castle and self.world.front(t, k) > 0.0:
                        a = ls.Army("x", k, 3000.0, gaps={t: gaps})
                        s = ls.Situation(self.world, [a], {}, {t: 1200.0}, config=ls.TaomConfig.load())
                        ratios.setdefault(gaps, []).append(ls.score(s, a, t, ls.BESIEGE, "ladder").total /
                                                           ls.score(s, a, t, ls.BESIEGE, "phase1").total)
        return statistics.median(ratios[1.0]), statistics.median(ratios[3.0])

    def test_an_attack_on_a_castle_keeps_its_score_against_raids_and_patrols(self):
        near, far = self.attack_ratios(True)
        self.assertTrue(1.0 <= near <= 1.5, near)
        self.assertTrue(0.67 <= far <= 1.0, far)

    def test_an_attack_on_a_town_scores_about_four_times_what_it_does_today_at_one_gap(self):
        near, far = self.attack_ratios(False)
        self.assertTrue(3.3 <= near <= 4.2, near)
        self.assertTrue(2.2 <= far <= 3.2, far)

    def test_without_the_overall_scale_a_castle_attack_scores_almost_five_times_and_a_town_attack_fourteen_times(self):
        unscaled = replace(ls.CHOSEN, overall_scale=1.0)
        for castle, low, high in ((True, 4.2, 5.2), (False, 12.6, 15.4)):
            ratios = []
            for k in {f.kingdom for f in self.world.forts.values()}:
                for t in self.world.enemies(k):
                    if self.world.forts[t].castle == castle and self.world.front(t, k) > 0.0:
                        a = ls.Army("x", k, 3000.0, gaps={t: 1.0})
                        s = ls.Situation(self.world, [a], {}, {t: 1200.0}, config=ls.TaomConfig.load())
                        ratios.append(ls.score(s, a, t, ls.BESIEGE, "ladder", unscaled).total / ls.score(s, a, t, ls.BESIEGE, "phase1").total)
            self.assertTrue(low <= statistics.median(ratios) <= high, (castle, statistics.median(ratios)))

    def test_the_scenarios_can_fail(self):
        flat = replace(ls.CHOSEN, w_exposure=0.0, crown=1.0, key=1.0)
        failed = {r.key for r in ls.run_scenarios(self.world, "ladder", flat) if not r.ok}
        self.assertTrue({"b", "c", "d", "i"} <= failed, failed)

    def test_scenario_w_raises_when_no_stronghold_town_is_in_reach(self):
        with mock.patch.object(self.world, "is_stronghold", return_value=False):
            with self.assertRaisesRegex(ValueError, "^scenario w: no Last Stronghold town in reach$"):
                ls.build_scenarios(self.world)


class LadderJsonSyncTests(unittest.TestCase):
    def test_mapped_keys_cover_every_ladder_json_key_except_enabled(self):
        with open(ls.ARMY_TARGETING_JSON, encoding="utf-8-sig") as f:
            section = json.load(f)["Ladder"]
        self.assertIn("Enabled", section)
        self.assertEqual(set(ls.LADDER_JSON_KEYS), set(section) - {"Enabled"})

    def test_load_chosen_reads_values_from_json_and_keeps_python_defaults(self):
        with open(ls.ARMY_TARGETING_JSON, encoding="utf-8-sig") as f:
            section = json.load(f)["Ladder"]
        loaded = ls.load_chosen()
        self.assertEqual(loaded, ls.CHOSEN)
        for json_key, field_name in ls.LADDER_JSON_KEYS.items():
            self.assertEqual(getattr(loaded, field_name), float(section[json_key]), json_key)
        self.assertEqual((loaded.allied_weight, loaded.attack_travel), (0.0, 1.0))


if __name__ == "__main__":
    unittest.main()
