#!/usr/bin/env python3
"""The parity fixture that the C# ladder is tested against must be what the simulator gives today.

Run:  python -m unittest tools.tests.test_ladder_parity
"""
import contextlib
import importlib.util
import io
import os
import tempfile
import unittest
from dataclasses import replace
from unittest import mock

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPT = os.path.join(TOOLS, "sim", "siege_ai", "ladder_parity.py")
spec = importlib.util.spec_from_file_location("ladder_parity", SCRIPT)
lp = importlib.util.module_from_spec(spec)
spec.loader.exec_module(lp)


class LadderParityFixtureTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.cases = lp.generate()

    def test_the_fixture_is_a_new_generation(self):
        self.assertEqual(lp.read_fixture(), self.cases, "run tools/sim/siege_ai/ladder_parity.py --write")

    def test_a_broken_or_missing_fixture_fails_the_check_with_the_reason(self):
        with tempfile.TemporaryDirectory() as folder:
            broken = os.path.join(folder, "broken.json")
            with open(broken, "w", encoding="utf-8") as f:
                f.write('[{"move": ')
            for path in (broken, os.path.join(folder, "missing.json")):
                err = io.StringIO()
                with mock.patch.object(lp.read_fixture, "__defaults__", (path,)), contextlib.redirect_stderr(err):
                    self.assertEqual(lp.main(["--check"]), 1)
                self.assertIn("the fixture is unreadable: run ladder_parity.py --write", err.getvalue())

    def test_a_changed_weight_changes_the_fixture(self):
        with mock.patch.object(lp.ls, "CHOSEN", replace(lp.ls.CHOSEN, w_exposure=lp.ls.CHOSEN.w_exposure + 0.1)):
            self.assertNotEqual(lp.generate(), self.cases)

    def test_every_rule_of_the_ladder_has_a_case(self):
        for move in lp.MOVES:
            self.assertGreaterEqual(sum(c["move"] == move and c["expected"] > 0.0 for c in self.cases), 10, move)
        scored = [c for c in self.cases if c["expected"] > 0.0]
        defends = [c for c in scored if c["move"].startswith("Defend")]
        attacks = [c for c in scored if c["move"].startswith("Attack")]
        retakes = [c for c in scored if c["move"].startswith("Retake")]
        cover = [c["friends"] / c["besiegers"] >= lp.ls.CHOSEN.cover_odds for c in defends]
        self.assertTrue(any(cover) and not all(cover))
        self.assertTrue(any(c["castle"] and c["tier"] == "standard" and not c["isLastFort"] and not c["expected"]
                            and c["strength"] + c["friends"] > lp.ls.CHOSEN.relief_min_odds * c["besiegers"] > 0.0
                            for c in self.cases), "a normal castle asks for more than the other forts")
        weak = [c for c in defends if c["castle"] and c["strength"] + c["friends"] < lp.ls.CHOSEN.castle_relief_min_odds * c["besiegers"]]
        self.assertTrue(any(c["tier"] != "standard" and c["home"] == c["holder"] and not c["isLastFort"] for c in weak), "a key castle keeps the low limit")
        self.assertTrue(any(c["tier"] == "standard" and c["isLastFort"] for c in weak), "the last fort keeps the low limit")
        self.assertTrue(any(c["isLastFort"] and c["tier"] == "key" for c in defends + retakes), "a last key fort is the crown")
        self.assertTrue(any(c["home"] != c["holder"] and c["tier"] != "standard" for c in defends), "a won fort has no tier")
        self.assertTrue(any(c["isRunningSiege"] for c in attacks) and any(c["isRunningSiege"] for c in retakes))
        self.assertTrue(any(c["isMarching"] for c in attacks) and any(c["isMarching"] for c in retakes),
                        "an army on its way to its own target has no running siege")
        self.assertTrue(any(c["travelTerm"] == 0.1 for c in attacks + retakes), "a siege beyond 8.02 days keeps 0.1")
        self.assertTrue(any(c["aggression"] > 2.0 / lp.ls.CHOSEN.attack_odds and c["engine"][0][1] == 0.0 < c["engine"][-1][1]
                            for c in attacks), "legal only by aggression")
        self.assertTrue(any(c["move"].startswith("Defend") and c["expected"] == 0.0 and not c["engine"]
                            and c["strength"] + c["friends"] < lp.ls.CHOSEN.relief_min_odds * c["besiegers"] for c in self.cases), "a hopeless relief asks nothing")
        self.assertTrue(any(c["castle"] and not c["isRunningSiege"] and c["camp"] > 0.0
                            and c["camp"] >= lp.ls.CHOSEN.castle_join_odds * c["inside"] and c["expected"] == 0.0 and not c["engine"]
                            for c in self.cases), "a full castle camp asks nothing")
        self.assertTrue(any(c["castle"] and not c["isRunningSiege"]
                            and 0.0 < c["camp"] < lp.ls.CHOSEN.castle_join_odds * c["inside"] and c["expected"] > 0.0
                            for c in self.cases), "a castle camp under the limit still scores")
        for move in ("AttackTown", "RetakeTown"):
            self.assertTrue(any(c["move"] == move and not c["isRunningSiege"] and c["camp"] > 0.0
                                and c["camp"] >= lp.ls.CHOSEN.castle_join_odds * c["inside"] and c["expected"] > 0.0
                                for c in self.cases), f"{move}: a town camp above the castle limit still scores")
        self.assertTrue(any(not c["move"].startswith("Defend") and not c["castle"] and not c["stronghold"]
                            and c["expected"] > 0.0 and len(c["engine"]) > 1
                            and c["engine"][0][1] == 0.0 < c["engine"][-1][1]
                            for c in self.cases), "a starve attempt that scores")
        self.assertTrue(any(c["move"].startswith("Attack") and not c["castle"] and c["stronghold"]
                            and c["expected"] == 0.0 and c["engine"] and c["engine"][0][1] == 0.0
                            for c in self.cases), "a stronghold town under the normal odds does not score")
        self.assertTrue(any(c["move"] == "RetakeTown" and not c["castle"] and c["stronghold"]
                            and c["expected"] == 0.0 and c["engine"] and c["engine"][0][1] == 0.0
                            for c in self.cases), "a stronghold town retake under retake odds does not score")
        p = lp.ls.CHOSEN
        starve_hold = (p.starve_town * p.weak_camp_factor / 4.0) / max(1.0, p.starve_town * 1.3 / 4.0)
        stronghold_hold = (1.0 * p.weak_camp_factor / 4.0) / max(1.0, 1.0 * 1.3 / 4.0)
        self.assertTrue(any(c["move"] == "AttackTown" and not c["stronghold"] and c["isRunningSiege"]
                            and c["camp"] > 0.0 and c["camp"] < p.attack_odds * c["inside"] * (1.0 + 0.33 * c["walls"])
                            and c["expected"] > 0.0
                            and abs(c["travelTerm"] - max(0.1, lp.ls.defend_travel_score(c["travelDays"] * lp.ls.UNITS_PER_DAY)) * starve_hold) < 1e-4
                            for c in self.cases), "a standing weak town camp moves its hold into travelTerm")
        self.assertTrue(any(c["move"] == "AttackTown" and not c["stronghold"] and not c["isRunningSiege"]
                            and c["camp"] > 0.0 and c["camp"] + c["strength"] < p.attack_odds * c["inside"] * (1.0 + 0.33 * c["walls"])
                            and c["expected"] > 0.0
                            and abs(c["travelTerm"] - max(0.1, lp.ls.defend_travel_score(c["travelDays"] * lp.ls.UNITS_PER_DAY))) < 1e-4
                            for c in self.cases), "an army that would join a weak town camp keeps plain travelTerm")
        self.assertTrue(any(c["move"] == "AttackTown" and c["stronghold"] and c["isRunningSiege"]
                            and c["camp"] > 0.0 and c["camp"] < p.attack_odds * c["inside"] * (1.0 + 0.33 * c["walls"])
                            and c["expected"] > 0.0
                            and abs(c["travelTerm"] - max(0.1, lp.ls.defend_travel_score(c["travelDays"] * lp.ls.UNITS_PER_DAY)) * stronghold_hold) < 1e-4
                            for c in self.cases), "a standing camp at a Last Stronghold town moves its rung-1 hold into travelTerm")
        self.assertTrue(any(c["move"] == "AttackTown" and not c["stronghold"] and not c["isRunningSiege"]
                            and c["camp"] == 0.0 and c["aggression"] == 2.5 and c["expected"] > 0.0
                            and len(c["engine"]) == 3 and c["engine"][0][1] == 0.0 and c["engine"][1][1] == 0.0 < c["engine"][2][1]
                            for c in self.cases), "an attack at aggression 2.5 below the starve odds scores on the third probe")


if __name__ == "__main__":
    unittest.main()
