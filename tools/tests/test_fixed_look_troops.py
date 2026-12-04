"""Fixed-look troops (Mike, 2026-12-03): a troop whose kit is a chosen look, which no tool may change.

The kits are written here as literals, not read from the tool's own table, so a tool that rewrites
one of these troops fails this test. Each exemption the tools read is checked on its own.
"""
import json
import sys
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[1]
REPO = TOOLS.parent
sys.path.insert(0, str(TOOLS))
import taom_schema as ts  # noqa: E402
import fix_upgrade_armour_regressions as fur  # noqa: E402

ISENGARD = REPO / "Main" / "_Module" / "ModuleData" / "troops" / "troops_isengard.xml"
FORDS = REPO / "Main" / "_Module" / "ModuleData" / "fords_of_war" / "fords_troops.xml"

# The looks Mike chose on 2026-12-03, slot by slot. One battle set each. The Fords of War twin
# took the berserker's look on 2026-12-04 (Mike) and keeps its own sword.
EXPECTED_KITS = {
    "urukhai_champion": {
        "Item0": "taom_ph_isengard_berserker_sword_2h_t5",
        "Head": "sk_uruk_hai_helmet_officer_a2",
        "Body": "sk_uruk_hai_plate_med_b1",
        "Gloves": "sk_uruk_hai_bracer_medium_a3",
        "Leg": "sk_uruk_hai_greaves_medium_a3",
    },
    "urukhai_berserker": {
        "Item0": "taom_ph_isengard_berserker_sword_2h_t5",
        "Body": "sk_uruk_hai_skirt_a1",
        "Gloves": "sk_uruk_hai_gloves_a1",
        "Leg": "sk_uruk_hai_shoes_a1",
    },
    "fow_urukhai_berserker": {
        "Item0": "isengard_berserker_sword_2h",
        "Body": "sk_uruk_hai_skirt_a1",
        "Gloves": "sk_uruk_hai_gloves_a1",
        "Leg": "sk_uruk_hai_shoes_a1",
    },
}

TROOP_FILES = {"urukhai_champion": ISENGARD, "urukhai_berserker": ISENGARD, "fow_urukhai_berserker": FORDS}
# The campaign troops are the schema's fixed-look list, which the ladder tools read. The Fords twin is not
# in it (the ladder lists name only troops/ ids): generate_armour_band_clones reads a fow_ copy under its
# campaign troop's rule (rule_id), so urukhai_berserker's exemption covers it, and its kit literal above
# catches any other change.
CAMPAIGN = tuple(t for t in EXPECTED_KITS if TROOP_FILES[t] == ISENGARD)


def battle_sets(troop_id):
    """The troop's battle sets. The engine also lays an <equipment> written directly under
    <Equipments> over every set and reads <EquipmentSet> references, so either fails here."""
    path = TROOP_FILES[troop_id]
    root = ET.parse(path).getroot()
    for npc in root.iter("NPCCharacter"):
        if npc.get("id") != troop_id:
            continue
        equipments = npc.find("Equipments")
        assert equipments is not None, f"{troop_id} has no <Equipments>"
        assert equipments.findall("equipment") == [], f"{troop_id} has troop-level <equipment> rows"
        assert list(npc.iter("EquipmentSet")) == [], f"{troop_id} references an <EquipmentSet>"
        sets = []
        for roster in npc.iter("EquipmentRoster"):
            if roster.get("civilian") == "true" or roster.get("equipmentType") == "Civilian":
                continue
            sets.append({e.get("slot"): e.get("id", "").replace("Item.", "", 1)
                         for e in roster.findall("equipment")})
        return sets
    raise AssertionError(f"{troop_id} is not in {path.name}")


class FixedLookKits(unittest.TestCase):
    def test_each_kit_is_the_chosen_look(self):
        for troop_id, kit in EXPECTED_KITS.items():
            with self.subTest(troop=troop_id):
                self.assertEqual(battle_sets(troop_id), [kit])

    def test_the_schema_lists_exactly_these_troops(self):
        self.assertEqual(set(ts.Validator._FIXED_LOOK_TROOPS), set(CAMPAIGN))

    def test_the_revamp_script_writes_the_same_kits(self):
        # tools/apply_isengard_troop_revamp.py rewrites every Isengard kit when it runs.
        import apply_isengard_troop_revamp as revamp
        for troop_id in CAMPAIGN:
            with self.subTest(troop=troop_id):
                self.assertEqual(dict(revamp.EQUIPMENT[troop_id]), EXPECTED_KITS[troop_id])


class FixedLookExemptions(unittest.TestCase):
    def test_every_armour_ladder_tool_skips_them(self):
        # derive_armor_tiers, fix_armour_mesh_ladder, generate_armour_band_clones, fix_lord_kits,
        # analyze_kingdom_armour and the validator's ladder gates all read this set.
        for troop_id in CAMPAIGN:
            self.assertIn(troop_id, ts.Validator._ARMOUR_LADDER_EXEMPT)

    def test_melee_ladder_skips_them(self):
        spec = json.loads((TOOLS / "melee_ladders.json").read_text(encoding="utf-8"))
        for troop_id in CAMPAIGN:
            self.assertIn(troop_id, spec["exempt_troops"])

    def test_upgrade_regression_fixer_compares_no_slot_on_their_edges(self):
        plain = {"id": "some_parent"}
        for troop_id in CAMPAIGN:
            fixed = {"id": troop_id}
            self.assertEqual(fur.compared_slots(plain, fixed), ())
            self.assertEqual(fur.compared_slots(fixed, plain), ())
        self.assertEqual(fur.compared_slots(plain, {"id": "other_child"}), fur.ARMOUR_SLOTS)

    def test_hero_kit_demotion_skips_them(self):
        # A Rivendell lord torso on a low troop is demoted (DEMOTE); on a fixed-look troop it stays.
        def troop(tid):
            return {"id": tid, "external": False, "level": 1, "file": "troops_x.xml",
                    "sets": [{"Body": "rivendell_torso_lord_a"}]}
        items = {"rivendell_torso_lord_a": {"value": 90}, "plain_chest": {"value": 10}}
        for troop_id in CAMPAIGN:
            troops = {troop_id: troop(troop_id)}
            troops[troop_id]["sets"].append({"Body": "plain_chest"})
            self.assertEqual(fur.demote_hero_kit(troops, items), [], troop_id)
        plain = {"plain_x": troop("plain_x")}
        plain["plain_x"]["sets"].append({"Body": "plain_chest"})
        self.assertNotEqual(fur.demote_hero_kit(plain, items), [])


if __name__ == "__main__":
    unittest.main()
