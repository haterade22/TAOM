"""Who the shipped bane rules reach (#1652, review of 2026-11-29).

A bane rule selects a weapon. A troop of one culture can carry another culture's weapon: Gondor and Umbar
archers carry elven arrows, and the first arrow rule gave them the elven bane. Two rules keep that from
coming back: a rule that selects by item culture names its wielders, and a rule that selects by item id
with no wielder list names only items that elven troops alone carry.
"""
import json
import sys
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "tools"))

import rebalance_troops as rb  # noqa: E402
import troop_roles as tr  # noqa: E402

MODULE_DATA = ROOT / "Main" / "_Module" / "ModuleData"
ELVEN = {"rivendell", "lindon", "lothlorien", "mirkwood"}


def shipped_rules():
    hand = json.loads((MODULE_DATA / "troop_roles" / "troop_roles.json").read_text(encoding="utf-8"))
    return hand.get("banes", [])


def carriers(items):
    """The troop file tokens (cultures) whose battle kits hold one of the items, with one troop id each."""
    found = {}
    for token, npc in tr.troop_elements(MODULE_DATA):
        rows, _ = rb.troop_battle_rows(npc)
        for _, row in rows:
            if any(row.get(slot) in items for slot in ("Item0", "Item1", "Item2", "Item3")):
                found.setdefault(token, npc.get("id"))
    return found


def problems(rules):
    """One line for each rule that reaches a troop it was not written for."""
    out = []
    for index, rule in enumerate(rules):
        if rule.get("wielderCultures"):
            continue
        if rule.get("itemCultures"):
            out.append(f"banes[{index}] selects by item culture and has no wielderCultures")
        if rule.get("items"):
            found = carriers(set(rule["items"]))
            if not found:
                out.append(f"banes[{index}]: no troop carries any of its items")
            for token in sorted(set(found) - ELVEN):
                out.append(f"banes[{index}] has no wielderCultures and {found[token]} ({token}) carries one of its items")
    return out


class BaneReachTests(unittest.TestCase):
    def test_the_shipped_rules_reach_only_the_troops_they_were_written_for(self):
        rules = shipped_rules()
        self.assertTrue(rules, "no bane rule: this test would pass on nothing")
        self.assertEqual([], problems(rules))

    def test_a_culture_rule_with_no_wielders_is_a_problem(self):
        found = problems([{"itemCultures": ["rivendell"], "weaponClasses": ["Arrow"], "races": {"orc": 15}}])
        self.assertEqual(["banes[0] selects by item culture and has no wielderCultures"], found)

    def test_a_culture_rule_with_wielders_is_not(self):
        self.assertEqual([], problems([{"itemCultures": ["rivendell"], "wielderCultures": ["rivendell"], "races": {"orc": 15}}]))

    def test_an_item_rule_for_everyone_whose_item_another_culture_carries_is_a_problem(self):
        # troops_umbar.xml and troops_gondor.xml give troops this elven arrow (2026-11-29).
        found = problems([{"items": ["wm_elven_arrow_v4_a"], "races": {"orc": 15}}])
        self.assertTrue(any("(umbar)" in line for line in found), found)

    def test_an_item_rule_that_names_an_item_nobody_carries_is_a_problem(self):
        self.assertEqual(["banes[0]: no troop carries any of its items"], problems([{"items": ["no_such_item_xyz"], "races": {"orc": 15}}]))


    def test_every_culture_a_shipped_rule_names_is_the_culture_of_some_troop(self):
        # A misspelled culture id shrinks the rule with no warning: the game compares ids and finds nobody.
        real = {npc.get("culture", "").split(".")[-1] for _, npc in tr.troop_elements(MODULE_DATA)}
        self.assertIn("rivendell", real, "the troop files were not read")
        for index, rule in enumerate(shipped_rules()):
            for culture in rule.get("wielderCultures", []):
                self.assertIn(culture, real, f"banes[{index}].wielderCultures names {culture}, the culture of no troop")

if __name__ == "__main__":
    unittest.main()
