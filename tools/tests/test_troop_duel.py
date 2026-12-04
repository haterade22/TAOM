"""Tests for the troop duel calculator (#1670): the trait merge port, the blow arithmetic, the duel and the
report. Literals come from the engine source (taom-src v1.5.7) and from the C# tests the merge port must
match (TAOM.Tests/Features/TroopRoles/ShippedTroopRolesResolveTests.cs)."""
import contextlib
import io
import json
import math
import os
import re
import sys
import tempfile
import unittest
from pathlib import Path
from types import SimpleNamespace
from unittest import mock

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))
import melee_damage as md  # noqa: E402
import run_command_trial as trial  # noqa: E402
import troop_duel as TD  # noqa: E402
import troop_duel_constants as C  # noqa: E402
import troop_duel_data as D  # noqa: E402
import troop_duel_engine as E  # noqa: E402
import troop_duel_fight as F  # noqa: E402
import troop_duel_html as H  # noqa: E402
import troop_duel_report as R  # noqa: E402
import troop_duel_roles as TR  # noqa: E402

REPO = Path(__file__).resolve().parents[2]
SHIPPED = REPO / "Main" / "_Module" / "ModuleData"
CUSTOM, CAMPAIGN = E.MODES["custom"], E.MODES["campaign"]
NO_ARMOUR = {"head": 0.0, "body": 0.0, "arm": 0.0, "leg": 0.0}


def hand(**extra):
    base = {
        "weights": {"medium": {}, "heavy": {"missileWard": {"chance": 0.1}}},
        "functions": {"shock": {"chargeImpact": {"minSpeed": 2.0, "fullSpeed": 4.5, "damagePercent": 25, "knockdownChance": 0.15}},
                      "shieldbearer": {"missileWard": {"chance": 0.4}, "variants": {
                          "elite": {"missileWard": {"chance": 0.1}, "rallyAura": {"radius": 8, "moralePerSecond": 1.5, "ceiling": 70}},
                          "spear": {"bonusVs": {"mountedPercent": 30}, "setSpear": {"mountedPercent": 40, "rearChance": 0.35}}}},
                      "shock_cavalry": {"chargeImpact": {"minSpeed": 5.0, "fullSpeed": 10.0, "damagePercent": 30, "knockdownChance": 0.0}},
                      "spear": {"bonusVs": {"mountedPercent": 30}, "conditional": [{"when": {"braced": True},
                                                                                   "traits": {"resist": {"piercePercent": 10}}}]},
                      "machinery": {"ramCharge": {"damagePercent": 100}, "mountWeakness": {"missilePercent": 200}}},
        "races": {"orc": {"might": {"meleePercent": 5}, "conditional": [{"when": {"light": "day"},
                                                                          "traits": {"might": {"meleePercent": -10}}}]}},
        "cultures": {"gund": {"functions": {"shock": 1.3, "shock_cavalry": 1.2}},
                     "roh": {"functions": {"shock_cavalry": 1.2}, "specialties": {"shock_cavalry": "legendary", "assassin": "legendary"}},
                     "blue": {"specialties": {"shieldbearer": "legendary", "heavy": "rare", "machinery": "rare"}}},
        "specialtyTiers": {"rare": 1.3, "legendary": 1.5},
        "overrides": {"x_over": {"traits": {"might": {"meleePercent": 50}}}},
        "assassins": {"traits": {"might": {"meleePercent": 15, "missilePercent": 15}, "armorPiercing": {"share": 0.15}},
                      "rangedTraits": {"might": {"missilePercent": 15}, "marksman": {"reloadPercent": 10}},
                      "troops": ["x_rider", "x_over", "x_bow"]},
    }
    base.update(extra)
    return base


def roles(**extra):
    return TR.RolesData(hand=hand(**extra), troops={
        "x_shock": {"weight": "medium", "function": "shock"}, "x_elite": {"weight": "heavy", "function": "shieldbearer", "variants": ["elite"]},
        "x_shield": {"weight": "heavy", "function": "shieldbearer"},
        "x_rider": {"weight": "medium", "function": "shock_cavalry"}, "x_over": {"weight": "medium", "function": "shock"},
        "x_spear": {"weight": "medium", "function": "spear"}, "x_ram": {"weight": "heavy", "function": "machinery"},
        "x_bow": {"weight": "medium", "function": "bowman"}})


class TraitMergePortTests(unittest.TestCase):
    def test_culture_factor_scales_strength_values_but_never_speeds(self):
        charge = TR.resolve(roles(), "x_shock", "gund", None).traits["chargeImpact"]
        self.assertAlmostEqual(charge["damagePercent"], 32.5)
        self.assertAlmostEqual(charge["knockdownChance"], 0.195)
        self.assertEqual((charge["minSpeed"], charge["fullSpeed"]), (2.0, 4.5))

    def test_a_culture_with_no_row_leaves_the_traits_unscaled(self):
        self.assertAlmostEqual(TR.resolve(roles(), "x_shock", "nowhere", None).traits["chargeImpact"]["damagePercent"], 25.0)
        self.assertAlmostEqual(TR.resolve(roles(), "x_shock", None, None).traits["chargeImpact"]["damagePercent"], 25.0)

    def test_specialty_tier_replaces_the_old_factor(self):
        res = TR.resolve(roles(), "x_rider", "roh", None)
        self.assertAlmostEqual(res.traits["chargeImpact"]["damagePercent"], 45.0)
        self.assertEqual(res.function_tier, "legendary")

    def test_without_specialties_the_old_factor_stands(self):
        res = TR.resolve(roles(), "x_rider", "roh", None, specialties=False, assassins=False)
        self.assertAlmostEqual(res.traits["chargeImpact"]["damagePercent"], 36.0)
        self.assertEqual(res.function_tier, "")

    def test_weight_and_function_tiers_both_scale_their_rows(self):
        res = TR.resolve(roles(), "x_shield", "blue", None)
        self.assertAlmostEqual(res.traits["missileWard"]["chance"], 0.4 * 1.5 + 0.1 * 1.3, msg="under the cap, so each tier shows")
        self.assertEqual((res.function_tier, res.weight_tier, res.top_tier), ("legendary", "rare", "legendary"))

    def test_the_merged_missile_ward_is_held_at_the_games_cap(self):
        res = TR.resolve(roles(), "x_elite", "blue", None)
        self.assertAlmostEqual(res.traits["missileWard"]["chance"], 0.75, msg="(0.4 + 0.1) x 1.5 + 0.1 x 1.3 = 0.88 merged")

    def test_a_variant_is_added_to_the_function_row_before_the_cultures_factor(self):
        res = TR.resolve(roles(), "x_elite", "blue", None)
        self.assertAlmostEqual(res.traits["rallyAura"]["moralePerSecond"], 1.5 * 1.5, msg="the rally of the variant is scaled by the legendary tier")
        plain = TR.resolve(roles(), "x_shield", "blue", None)
        self.assertNotIn("rallyAura", plain.traits)
        self.assertAlmostEqual(res.traits["missileWard"]["chance"], 0.75, msg="held to the cap after the sum")

    def test_two_variants_add_up_and_a_name_the_function_lacks_adds_nothing(self):
        data = roles()
        data.troops["x_both"] = {"weight": "medium", "function": "shieldbearer", "variants": ["elite", "spear"]}
        data.troops["x_gone"] = {"weight": "medium", "function": "shieldbearer", "variants": ["gone"]}
        both = TR.resolve(data, "x_both", None, None).traits
        self.assertAlmostEqual(both["missileWard"]["chance"], 0.5)
        self.assertEqual(both["bonusVs"]["mountedPercent"], 30)
        self.assertEqual(both["setSpear"]["mountedPercent"], 40)
        self.assertAlmostEqual(TR.resolve(data, "x_gone", None, None).traits["missileWard"]["chance"], 0.4)

    def test_a_row_with_no_variants_member_resolves_as_before(self):
        data = roles()
        data.troops["x_plain"] = {"weight": "medium", "function": "shock_cavalry"}
        self.assertAlmostEqual(TR.resolve(data, "x_plain", None, None).traits["chargeImpact"]["damagePercent"], 30.0)

    def test_rally_rate_is_scaled_and_radius_and_ceiling_are_not(self):
        rally = TR.resolve(roles(), "x_elite", "blue", None).traits["rallyAura"]
        self.assertAlmostEqual(rally["moralePerSecond"], 2.25)
        self.assertEqual((rally["radius"], rally["ceiling"]), (8, 70))

    def test_race_row_adds_unscaled_and_its_conditional_rows_are_not_applied(self):
        might = TR.resolve(roles(), "x_shock", "gund", "orc").traits["might"]
        self.assertAlmostEqual(might["meleePercent"], 5.0)

    def test_function_conditional_rows_are_not_applied(self):
        self.assertNotIn("resist", TR.resolve(roles(), "x_spear", None, None).traits)

    def test_assassin_row_takes_the_cultures_assassin_tier(self):
        res = TR.resolve(roles(), "x_rider", "roh", None)
        self.assertTrue(res.assassin)
        self.assertAlmostEqual(res.traits["might"]["meleePercent"], 22.5)
        self.assertAlmostEqual(res.traits["armorPiercing"]["share"], 0.225)

    def test_assassin_row_is_one_for_a_culture_that_names_no_assassin_tier(self):
        res = TR.resolve(roles(), "x_rider", "gund", None)
        self.assertAlmostEqual(res.traits["might"]["meleePercent"], 15.0)

    def test_override_replaces_the_whole_trait_after_the_assassin_row(self):
        res = TR.resolve(roles(), "x_over", None, None)
        self.assertEqual(res.traits["might"], {"meleePercent": 50})
        self.assertAlmostEqual(res.traits["armorPiercing"]["share"], 0.15)

    def test_shield_break_is_scaled_by_the_tier_and_bound(self):
        data = roles()
        data.hand["functions"]["machinery"]["shieldBreak"] = {"damagePercent": 40}
        self.assertAlmostEqual(TR.resolve(data, "x_ram", "blue", None).traits["shieldBreak"]["damagePercent"], 52.0)
        self.assertAlmostEqual(TR.resolve(data, "x_ram", None, None).traits["shieldBreak"]["damagePercent"], 40.0)
        data.hand["functions"]["machinery"]["shieldBreak"] = {"damagePercent": 900}
        self.assertAlmostEqual(TR.resolve(data, "x_ram", None, None).traits["shieldBreak"]["damagePercent"], 200.0)

    def test_a_marksman_range_percent_is_scaled_by_the_functions_tier_and_summed(self):
        data = roles()
        data.hand["functions"]["bowman"] = {"marksman": {"reloadPercent": 8, "rangePercent": 8}}
        data.hand["cultures"]["dale"] = {"specialties": {"bowman": "legendary"}}
        marks = TR.resolve(data, "x_bow", "dale", None).traits["marksman"]
        self.assertAlmostEqual(marks["rangePercent"], 12.0)
        self.assertAlmostEqual(marks["reloadPercent"], 8 * 1.5 + 10, msg="the assassins' ranged row adds its reload and no range")
        self.assertAlmostEqual(TR.resolve(data, "x_bow", None, None).traits["marksman"]["rangePercent"], 8.0)
        data.hand["functions"]["bowman"] = {"marksman": {"reloadPercent": 8}}
        self.assertEqual(TR.resolve(data, "x_bow", "dale", None).traits["marksman"]["rangePercent"], 0.0)

    def test_ram_is_scaled_and_mount_weakness_is_not(self):
        traits = TR.resolve(roles(), "x_ram", "blue", None).traits
        self.assertAlmostEqual(traits["ramCharge"]["damagePercent"], 130.0)
        self.assertAlmostEqual(traits["mountWeakness"]["missilePercent"], 200.0)

    def test_data_without_the_v2_blocks_still_resolves(self):
        data = roles()
        for key in ("specialtyTiers", "assassins"):
            del data.hand[key]
        res = TR.resolve(data, "x_rider", "roh", None)
        self.assertAlmostEqual(res.traits["chargeImpact"]["damagePercent"], 30.0, msg="a tier with no factor counts as 1")
        self.assertFalse(res.assassin)

    def test_forced_factor_wins_over_tier_and_old_factor(self):
        res = TR.resolve(roles(), "x_rider", "roh", None, forced={"shock_cavalry": 1.0})
        self.assertAlmostEqual(res.traits["chargeImpact"]["damagePercent"], 30.0)

    def test_poison_blade_scales_rate_keeps_longer_seconds_and_bounds(self):
        data = roles()
        data.hand["functions"]["shock"]["poisonBlade"] = {"damagePerSecond": 1.5, "seconds": 8}
        data.hand["everyFunction"] = {"variants": {"venom_blade": {"poisonBlade": {"damagePerSecond": 1.5, "seconds": 10}}}}
        data.troops["x_shock"]["variants"] = ["venom_blade"]
        res = TR.resolve(data, "x_shock", "gund", None).traits["poisonBlade"]
        self.assertAlmostEqual(res["damagePerSecond"], 1.5 * 1.3 + 1.5)
        self.assertAlmostEqual(res["seconds"], 10.0)

        capped = TR.bounded({"poisonBlade": {"damagePerSecond": 40.0, "seconds": 90.0}})["poisonBlade"]
        self.assertEqual(capped, {"damagePerSecond": 20.0, "seconds": 60.0})

        data.hand["overrides"]["x_over"]["traits"]["poisonBlade"] = {"damagePerSecond": 3.0, "seconds": 5}
        over = TR.resolve(data, "x_over", "gund", None).traits["poisonBlade"]
        self.assertEqual(over["damagePerSecond"], 3.0)
        self.assertEqual(over["seconds"], 5)

    def test_hold_block_combines_by_or_and_frenzy_is_unscaled_and_bounded(self):
        self.assertTrue(TR.combine({"holdBlock": True}, 1.5, {}, 1.0)["holdBlock"])
        self.assertFalse(TR.combine({"holdBlock": False}, 1.0, {"holdBlock": False}, 1.0)["holdBlock"])
        self.assertNotIn("holdBlock", TR.combine({}, 1.0, {}, 1.0))

        frenzy = TR.combine({"frenzy": {"belowHealthPercent": 50}}, 1.75, {}, 1.0)["frenzy"]
        self.assertEqual(frenzy["belowHealthPercent"], 50.0)
        second = TR.combine({"frenzy": {"belowHealthPercent": 40}}, 1.5, {"frenzy": {"belowHealthPercent": 60}}, 1.5)["frenzy"]
        self.assertEqual(second["belowHealthPercent"], 60.0)

        self.assertEqual(TR.bounded({"frenzy": {"belowHealthPercent": 5}})["frenzy"]["belowHealthPercent"], 10.0)
        self.assertEqual(TR.bounded({"frenzy": {"belowHealthPercent": 95}})["frenzy"]["belowHealthPercent"], 90.0)

        data = roles()
        data.hand["races"]["berserker"] = {"frenzy": {"belowHealthPercent": 50}}
        self.assertEqual(TR.resolve(data, "x_shock", "gund", "berserker").traits["frenzy"], {"belowHealthPercent": 50.0})


class ShippedParityTests(unittest.TestCase):
    """The literals ShippedTroopRolesResolveTests.cs pins, through this port, for the data in this tree."""

    @classmethod
    def setUpClass(cls):
        cls.roles = TR.load_roles(SHIPPED)
        cls.v2 = bool(cls.roles.tiers)

    def traits(self, troop, culture):
        return TR.resolve(self.roles, troop, culture, "human").traits

    def test_gundabad_grunt_charge(self):
        charge = self.traits("gundabad_grunt", "gundabad")["chargeImpact"]
        self.assertAlmostEqual(charge["damagePercent"], 37.5, places=4)  # 25 x the legendary 1.5 (rare 1.3 until 2026-12-03)
        self.assertAlmostEqual(charge["knockdownChance"], 0.225, places=4)  # 0.15 x 1.5
        self.assertEqual((charge["minSpeed"], charge["fullSpeed"]), (2.0, 4.5))

    def test_gundabad_bolgs_ironfang_elite_shieldbearer_ward_and_rally(self):
        t = self.traits("gundabad_bolgs_ironfang", "gundabad")
        self.assertAlmostEqual(t["missileWard"]["chance"], 0.65 if self.v2 else 0.5, places=4)
        self.assertAlmostEqual(t["rallyAura"]["moralePerSecond"], 1.95 if self.v2 else 1.5, places=4)
        self.assertEqual(t["rallyAura"]["radius"], 8)

    def test_gundabad_lurker_heavy_ward(self):
        self.assertAlmostEqual(self.traits("gundabad_lurker", "gundabad")["missileWard"]["chance"], 0.13 if self.v2 else 0.1, places=4)

    def test_no_culture_leaves_the_charge_unscaled(self):
        self.assertAlmostEqual(self.traits("gundabad_grunt", "no_such_culture")["chargeImpact"]["damagePercent"], 25.0)
        self.assertAlmostEqual(self.traits("gundabad_grunt", None)["chargeImpact"]["damagePercent"], 25.0)

    def test_v2_tier_literals(self):
        if not self.v2:
            self.skipTest("this tree's troop_roles.json has no specialtyTiers (the v2 literals are pinned in the fixture tests)")
        self.assertAlmostEqual(self.traits("gundabad_dire_wolf_rider", "gundabad")["chargeImpact"]["damagePercent"], 39.0, places=4)
        self.assertAlmostEqual(self.traits("rohan_eastemnet_lance_rider", "vlandia")["chargeImpact"]["damagePercent"], 45.0, places=4)
        self.assertAlmostEqual(self.traits("rohan_eastemnet_lance_rider", "battania")["chargeImpact"]["damagePercent"], 33.0, places=4)
        # The royal warden is a unique troop since 2026-12-03 (#1716): the elite shieldbearer's 0.4 + 0.1 at the unique 1.75 is 0.875, held at the 0.75 cap
        # (it was 0.5 x the rare 1.3 = 0.65).
        self.assertAlmostEqual(self.traits("erebor_noble_royal_warden", "erebor")["missileWard"]["chance"], 0.75, places=4)
        self.assertAlmostEqual(self.traits("eredluin_kings_guard", "eredluin")["missileWard"]["chance"], 0.75, places=4)

    def test_shield_break_literals(self):
        if "shieldBreak" not in (self.roles.hand.get("functions", {}).get("shock") or {}):
            self.skipTest("this tree's troop_roles.json has no shieldBreak row")
        self.assertAlmostEqual(self.traits("gundabad_grunt", "no_such_culture")["shieldBreak"]["damagePercent"], 40.0, places=4)
        self.assertAlmostEqual(self.traits("isengard_orc_berserker", "isengard")["shieldBreak"]["damagePercent"], 60.0, places=4)
        self.assertNotIn("shieldBreak", self.traits("gundabad_bolgs_ironfang", "gundabad"))

    def test_role_effect_literals(self):
        """ShippedRoleEffectsTests.cs (#1690, #1719): the bleed, the puncture, the dent and the stun of the shipped rows."""
        if "bleed" not in (self.roles.hand.get("functions", {}).get("berserker") or {}):
            self.skipTest("this tree's troop_roles.json has no bleed row")
        self.assertEqual(self.traits("isengard_orc_berserker", "no_such_culture")["bleed"], {"step": 1.0, "cap": 5.0, "seconds": 6.0})
        self.assertEqual(self.traits("isengard_orc_berserker", "isengard")["bleed"], {"step": 1.5, "cap": 7.5, "seconds": 6.0})
        # #1719: spear and pike moved from bleed to puncture, and crossbowmen and the three Ironpass arbalests gained it.
        for troop in ("mordor_orc_impaler", "urukhai_crossbowman"):
            got = self.traits(troop, "no_such_culture")
            self.assertEqual(got["puncture"], {"step": 0.5, "cap": 1.0, "seconds": 6.0}, troop)
            self.assertNotIn("bleed", got, troop)
        pike = self.traits("urukhai_pikeman", "no_such_culture")
        self.assertEqual(pike["puncture"], {"step": 0.75, "cap": 1.5, "seconds": 6.0})
        self.assertNotIn("bleed", pike)
        self.assertEqual(self.traits("mordor_orc_impaler", "mordor")["puncture"], {"step": 0.65, "cap": 1.3, "seconds": 6.0})
        self.assertEqual(self.traits("urukhai_pikeman", "isengard")["puncture"], {"step": 1.125, "cap": 2.25, "seconds": 6.0})
        self.assertEqual(self.traits("urukhai_crossbowman", "isengard")["puncture"], {"step": 0.65, "cap": 1.3, "seconds": 6.0})
        self.assertEqual(self.traits("urukhai_crossbowman", "no_such_culture")["sunder"], {"step": 4.0, "cap": 12.0, "seconds": 8.0})
        xbow_sunder = self.traits("urukhai_crossbowman", "isengard")["sunder"]
        self.assertAlmostEqual(xbow_sunder["step"], 5.2, places=4)
        self.assertAlmostEqual(xbow_sunder["cap"], 15.6, places=4)
        self.assertEqual(xbow_sunder["seconds"], 8.0)
        self.assertEqual(self.traits("dale_longbowman", "no_such_culture")["puncture"], {"step": 0.25, "cap": 0.5, "seconds": 6.0})
        dale_punc = self.traits("dale_longbowman", "sturgia")["puncture"]
        self.assertAlmostEqual(dale_punc["step"], 0.375, places=4)
        self.assertAlmostEqual(dale_punc["cap"], 0.75, places=4)
        self.assertEqual(dale_punc["seconds"], 6.0)
        for troop in ("ironpass_arbalest", "ironpass_veteran_arbalest", "ironpass_sharpshooter"):
            got = self.traits(troop, "erebor")
            self.assertEqual(got["puncture"], {"step": 0.5, "cap": 1.0, "seconds": 6.0}, troop)
            self.assertNotIn("bleed", got, troop)
            self.assertEqual(got["sunder"], {"step": 4.0, "cap": 12.0, "seconds": 8.0}, troop)
        shock = self.traits("dg_uruk_warrior", "no_such_culture")
        self.assertEqual(shock["sunder"], {"step": 5.0, "cap": 25.0, "seconds": 8.0})
        self.assertEqual(shock["stun"], {"chance": 0.05, "weaponClasses": ["Mace", "TwoHandedMace"]})
        self.assertNotIn("bleed", shock)
        self.assertNotIn("puncture", shock)

    def test_longbow_range_literals(self):
        """ShippedLongbowRangeTests.cs (#1680): the longbowman row's range percent under each culture's longbowman tier."""
        self.assertAlmostEqual(self.traits("dale_longbowman", "sturgia")["marksman"]["rangePercent"], 12.0, places=4)
        self.assertAlmostEqual(self.traits("gondor_mt_sharpshooter", "gondor")["marksman"]["rangePercent"], 10.4, places=4)
        self.assertAlmostEqual(self.traits("black_sun_longbowman", "khuzait")["marksman"]["rangePercent"], 8.0, places=4)
        self.assertEqual(self.traits("dale_militia_archer", "sturgia")["marksman"]["rangePercent"], 0.0, "a Dale bowman")
        self.assertEqual(self.traits("lorien_gl_archer", "lothlorien")["marksman"]["rangePercent"], 0.0, "a hybrid archer")
        self.assertEqual(self.traits("balcoth_horse_archer", "khuzait")["marksman"]["rangePercent"], 0.0, "a horse archer")

    def test_hybrid_skirmisher_and_charioteer_rows(self):
        """ShippedHybridAndThrowerRolesTests.cs (#1681), through this port, with no culture tier."""
        seen = {"charioteer": 0, "skirmisher": 0, "mounted_skirmisher": 0, "hybrid_archer": 0, "bowman": 0, "longbowman": 0}
        for tid in self.roles.troops:
            r = TR.resolve(self.roles, tid, "a_culture_with_no_row", "human")
            if r is None or r.function not in seen:
                continue
            seen[r.function] += 1
            t, might = r.traits, r.traits.get("might") or {}
            # A troop of the uniqueTroops block (#1716) has the unique factor whatever its culture: the row's value times 1.75.
            k = 1.75 if tid in self.roles.unique_troops else 1.0
            if r.function == "charioteer":
                self.assertAlmostEqual(might.get("missilePercent", 0.0), 5.0 * k, places=4, msg=tid)
                self.assertNotIn("marksman", t, tid)
            elif r.assassin:
                continue
            elif r.function == "hybrid_archer":
                self.assertAlmostEqual(t["marksman"]["reloadPercent"], 4.0 * k, places=4, msg=tid)
                self.assertAlmostEqual(t["armorPiercing"]["share"], 0.03 * k, places=4, msg=tid)
                self.assertAlmostEqual(might.get("meleePercent", 0.0), 10.0 * k, places=4, msg=tid)
            elif r.function in ("bowman", "longbowman"):
                reload, piercing = (12.0, 0.05) if r.function == "bowman" else (4.0, 0.12)
                self.assertAlmostEqual(t["marksman"]["reloadPercent"], reload * k, places=4, msg=tid)
                self.assertAlmostEqual(t["armorPiercing"]["share"], piercing * k, places=4, msg=tid)
            else:
                self.assertAlmostEqual(might.get("missilePercent", 0.0), 10.0, places=4, msg=tid)
                self.assertAlmostEqual(might.get("meleePercent", 0.0), 0.0, places=4, msg=tid)
        self.assertTrue(all(seen.values()), seen)

    def test_the_range_bounds_are_the_ones_marksman_math_declares(self):
        source = (REPO / "Main" / "Features" / "TroopRoles" / "Domain" / "MarksmanMath.cs").read_text(encoding="utf-8-sig")
        low = re.search(r"public const float RangeMin = (-?[0-9.]+)f;", source)
        high = re.search(r"public const float RangeMax = (-?[0-9.]+)f;", source)
        self.assertTrue(low and high, "MarksmanMath.cs no longer declares RangeMin and RangeMax as plain literals")
        self.assertEqual(TR.BOUNDS["marksman"]["rangePercent"], (float(low.group(1)), float(high.group(1))))


class BlowTests(unittest.TestCase):
    def test_compute_raw_damage_literals_at_armour_50_magnitude_50(self):
        self.assertAlmostEqual(E.compute_raw_damage("Cut", 50, 50), 2.5)
        self.assertAlmostEqual(E.compute_raw_damage("Pierce", 50, 50), 12.625)
        self.assertAlmostEqual(E.compute_raw_damage("Blunt", 50, 50), 21.0)

    def test_absorbed_damage_ratio_multiplies_the_raw_damage(self):
        self.assertAlmostEqual(E.compute_raw_damage("Blunt", 50, 50, 0.5), 10.5)

    def test_bone_multipliers(self):
        self.assertEqual(E.bone_multiplier("head", "Cut"), 1.2)
        self.assertEqual(E.bone_multiplier("head", "Pierce"), 1.25)
        self.assertEqual(E.bone_multiplier("head", "Pierce", missile=True), 2.0)
        self.assertEqual(E.bone_multiplier("head", "Pierce", human=False, missile=True), 1.2)
        self.assertEqual(E.bone_multiplier("body", "Cut"), 1.0)
        self.assertEqual(E.bone_multiplier("arm", "Cut", human=False), 0.8)
        self.assertEqual(E.bone_multiplier("leg", "Blunt"), 0.8)

    def test_skill_multipliers(self):
        self.assertAlmostEqual(E.skill_damage_multiplier("OneHanded", 100), 1.15)
        self.assertAlmostEqual(E.skill_damage_multiplier("TwoHanded", 100), 1.16)
        self.assertAlmostEqual(E.skill_damage_multiplier("Polearm", 100), 1.07)
        self.assertAlmostEqual(E.skill_damage_multiplier("Bow", 100), 1.11)
        self.assertAlmostEqual(E.skill_damage_multiplier("Throwing", 100), 1.06)
        self.assertAlmostEqual(E.skill_damage_multiplier("Crossbow", 100), 1.0)

    def test_role_factor_order_bonus_might_resist(self):
        strike = E.Strike("swing", "Cut", 100.0, 1.0)
        att = {"bonusVs": {"mountedPercent": 30}, "might": {"meleePercent": 10}}
        vic = {"resist": {"cutPercent": 20}}
        f = E.role_factor(att, vic, strike, victim_mounted=True)
        self.assertAlmostEqual(E.scale_damage(100.0, f), 114.4)

    def test_clamp_at_zero_only_when_might_or_resist_moved(self):
        strike = E.Strike("swing", "Cut", 100.0, 1.0)
        weak_only = E.role_factor({"bonusVs": {"mountedPercent": -150}}, {}, strike, victim_mounted=True)
        self.assertAlmostEqual(E.scale_damage(100.0, weak_only), -50.0)
        with_might = E.role_factor({"bonusVs": {"mountedPercent": -150}, "might": {"meleePercent": 10}}, {}, strike,
                                   victim_mounted=True)
        self.assertEqual(E.scale_damage(100.0, with_might), 0.0)

    def test_weak_to_counts_a_thrust_only_rule_for_a_thrust_alone(self):
        vic = {"weakTo": [{"weaponClasses": ["TwoHandedPolearm"], "thrustOnly": True, "percent": 50}]}
        thrust = E.Strike("thrust", "Pierce", 1.0, 1.0, "TwoHandedPolearm")
        swing = E.Strike("swing", "Cut", 1.0, 1.0, "TwoHandedPolearm")
        self.assertAlmostEqual(E.role_factor({}, vic, thrust)[0], 1.5)
        self.assertAlmostEqual(E.role_factor({}, vic, swing)[0], 1.0)

    def test_armour_piercing_acts_on_the_armour_before_raw_damage(self):
        armour = {r: 40.0 for r in E.REGIONS}
        half = {r: 20.0 for r in E.REGIONS}
        strike = E.Strike("swing", "Cut", 60.0, 1.0)
        piercer = fighter("p", traits={"armorPiercing": {"share": 0.5}})
        plain = fighter("q")
        self.assertAlmostEqual(E.flesh_damage(strike, 60.0, piercer, fighter("v", armour=armour)),
                               E.flesh_damage(strike, 60.0, plain, fighter("w", armour=half)))

    def test_in_mission_sampler_clamps_both_ends_at_093(self):
        args = dict(length=1.0, weight=1.2, inertia=0.1, com=0.4)
        got = E.mission_swing_magnitude(90, points=(0.93,), **args)
        from melee_damage import strike_magnitude_swing, SWING_SPEED_CONST
        want = strike_magnitude_swing(90 / SWING_SPEED_CONST, 0.93, 1.2, 1.0, 0.1, 0.4)
        self.assertAlmostEqual(got, want)

    def test_in_mission_sampler_takes_the_best_of_five_points_across_its_window(self):
        # A 1.0 m blade: the window is 0.4, so from 0.6 the five samples are 0.6 .. 0.93 (MCMH.cs:585-597).
        # With this centre of mass the best is the middle sample, 0.765, not the first.
        got = E.mission_swing_magnitude(90, 1.0, 1.2, 0.05, 0.7, points=(0.6,))
        self.assertAlmostEqual(got, 22.93122953, places=6)

    def test_reload_factor_campaign_bow_takes_the_marksman_percent(self):
        self.assertAlmostEqual(E.reload_factor(CAMPAIGN, "Bow", 200, 10), 0.93 * 0.95 * 1.1)

    def test_campaign_two_handed_swing_speed_is_six_ten_thousandths_a_point(self):
        self.assertAlmostEqual(E.swing_speed_multiplier(CAMPAIGN, "TwoHanded", 100), 0.99)
        self.assertAlmostEqual(E.swing_speed_multiplier(CUSTOM, "TwoHanded", 100), 1.0)

    def test_attacker_speed_adds_seven_tenths_to_a_swing_and_half_to_a_thrust(self):
        from melee_damage import strike_magnitude_thrust, THRUST_SPEED_CONST
        self.assertAlmostEqual(E.mission_thrust_magnitude(90, 2.0, 4.0),
                               strike_magnitude_thrust(90 / THRUST_SPEED_CONST, 2.0, 2.0))
        self.assertGreater(E.mission_swing_magnitude(90, 1.0, 1.2, 0.1, 0.4, 4.0),
                           E.mission_swing_magnitude(90, 1.0, 1.2, 0.1, 0.4, 0.0))

    def test_couch_is_zero_below_ten(self):
        self.assertEqual(E.couch_magnitude(2.0, 0.5), 0.0)
        self.assertGreater(E.couch_magnitude(2.0, 10.0), 10.0)

    def test_mode_switch_charge_and_shield(self):
        self.assertAlmostEqual(E.horse_charge_magnitude(10, 20, CUSTOM) / E.horse_charge_magnitude(10, 20, CAMPAIGN), 2.5)
        self.assertAlmostEqual(E.horse_charge_magnitude(10, 20, CAMPAIGN), 100 * 20 * 0.004)
        strike = E.Strike("swing", "Blunt", 200.0, 1.0)
        self.assertEqual(E.shield_damage(strike, 200.0, 0.0, CAMPAIGN), float(int(200 * 0.7 * 0.7)))
        self.assertEqual(E.shield_damage(strike, 200.0, 0.0, CUSTOM), float(int(200 * 0.7 * 0.7 * 1.25)))

    def test_missile_shield_damage_by_class(self):
        arrow = E.Strike("missile", "Pierce", 100.0, 1.0, "Arrow")
        piercing = E.Strike("missile", "Pierce", 100.0, 1.0, "Arrow", penetrates=True)
        javelin = E.Strike("missile", "Pierce", 100.0, 1.0, "Javelin")
        self.assertEqual(E.shield_damage(arrow, 100.0, 0.0, CAMPAIGN), float(int(100 * 0.15 * 0.7)))
        self.assertEqual(E.shield_damage(piercing, 100.0, 0.0, CAMPAIGN), float(int(100 * 0.5 * 0.7)))
        self.assertEqual(E.shield_damage(javelin, 100.0, 0.0, CAMPAIGN), float(int(100 * 0.5 * 0.7)))

    def test_missile_speed_share_falls_with_distance(self):
        self.assertAlmostEqual(E.missile_speed_share(0.0), 1.0)
        self.assertAlmostEqual(E.missile_speed_share(60.0), 0.6976763, places=6)

    def test_a_missile_at_the_head_takes_the_two_times_bone(self):
        arrow = E.Strike("missile", "Pierce", 10.0, 1.0, "Arrow")
        with mock.patch.object(C, "HIT_WEIGHTS", (("head", 1.0),)):
            self.assertAlmostEqual(E.flesh_damage(arrow, 10.0, fighter("a"), fighter("v")), 20.0)

    def test_horse_charge_takes_the_dot_three_times(self):
        self.assertAlmostEqual(E.horse_charge_magnitude(10, 20, CUSTOM, dot=0.5), (10 * 0.5) ** 2 * 0.5 * 20 * 0.01)

    def test_a_blow_on_the_mount_ignores_the_race_bonus(self):
        racist = fighter("a", traits={"bonusVs": {"races": {"human": 100}}})
        vic = fighter("v", mount=E.Mount(100.0, 0.0, 10.0, 0.0), mounted=1.0)
        self.assertAlmostEqual(E.mount_damage(SWORD, 40.0, racist, vic), E.mount_damage(SWORD, 40.0, fighter("p"), vic))
        self.assertAlmostEqual(E.flesh_damage(SWORD, 40.0, racist, vic), 2 * E.flesh_damage(SWORD, 40.0, fighter("p"), vic))

    def test_spread_and_marksman(self):
        self.assertAlmostEqual(E.missile_spread(90, "Bow", 100), 10 * 0.91 * 0.001)
        self.assertAlmostEqual(E.missile_spread(90, "Crossbow", 100), 10 * 0.95 * 0.001)
        self.assertAlmostEqual(E.missile_spread(90, "Bow", 0, 50), 0.005)

    def test_the_spread_takes_no_range_percent(self):
        """#1680: the range percent moves the AI's range in the game and leaves WeaponInaccuracy and the shot
        (TroopRoleHooks.Scale, MarksmanMath.RangeShift), so the spread has no such input."""
        import inspect
        self.assertEqual(list(inspect.signature(E.missile_spread).parameters),
                         ["accuracy", "launcher", "skill", "accuracy_percent"])

    def test_the_swing_and_thrust_follow_the_progress_constant(self):
        # sqrt(progress) scales the weapon speed (MCMH.cs:573-583): a thrust with no body speed carries energy with
        # speed squared, so a progress of 0.25 leaves a quarter of it. The constant is read when the call is made (#1678).
        swing, thrust = E.mission_swing_magnitude(90, 1.0, 1.2, 0.1, 0.4), E.mission_thrust_magnitude(90, 2.0)
        with mock.patch.object(C, "PROGRESS_EFFECT", 0.25):
            self.assertLess(E.mission_swing_magnitude(90, 1.0, 1.2, 0.1, 0.4), swing)
            self.assertAlmostEqual(E.mission_thrust_magnitude(90, 2.0), thrust * 0.25)
        self.assertAlmostEqual(E.mission_thrust_magnitude(90, 2.0, progress=0.25), thrust * 0.25)

    def test_the_swing_follows_the_impact_points_constant(self):
        with mock.patch.object(C, "IMPACT_POINTS", (0.6,)):
            self.assertAlmostEqual(E.mission_swing_magnitude(90, 1.0, 1.2, 0.05, 0.7), 22.93122953, places=6)

    def test_the_horse_charge_follows_the_dot_constant(self):
        with mock.patch.object(C, "CHARGE_DOT", 0.5):
            self.assertAlmostEqual(E.horse_charge_magnitude(10, 20, CUSTOM), (10 * 0.5) ** 2 * 0.5 * 20 * 0.01)


def fighter(fid="f", health=100.0, armour=None, strikes=(), shield=0.0, traits=None, mount=None, mounted=0.0, missile=None):
    lo = E.Loadout(1.0, foot=tuple(strikes), saddle=tuple(strikes), missile=missile, shield_hp=shield, shield_armour=10.0 if shield else 0.0)
    return E.Fighter(fid, "line", health, dict(armour or NO_ARMOUR), (lo,), traits or {}, mount=mount, mounted_share=mounted)


SWORD = E.Strike("swing", "Cut", 40.0, 1.0, "OneHandedSword")


class RoleEffectTests(unittest.TestCase):
    """The bleed, the puncture and the dent of #1690 and #1719 in a duel: what landed blows and missiles leave."""

    BLEED = {"bleed": {"step": 1.0, "cap": 5.0, "seconds": 6.0}}
    PUNCTURE = {"puncture": {"step": 0.5, "cap": 1.0, "seconds": 6.0}}
    SUNDER = {"sunder": {"step": 5.0, "cap": 25.0, "seconds": 8.0}}

    def test_two_rows_add_their_scaled_steps_and_caps_and_keep_the_longer_time_unscaled(self):
        row = {"bleed": {"step": 1.0, "cap": 4.0, "seconds": 6.0}, "stun": {"chance": 0.1, "weaponClasses": ["Mace"]}}
        more = {"bleed": {"step": 2.0, "cap": 3.0, "seconds": 9.0}, "stun": {"chance": 0.05, "weaponClasses": ["Mace", "TwoHandedMace"]}}

        out = TR.combine(row, 2.0, more, 1.0)

        self.assertEqual(out["bleed"], {"step": 4.0, "cap": 11.0, "seconds": 9.0})
        self.assertAlmostEqual(out["stun"]["chance"], 0.25)
        self.assertEqual(out["stun"]["weaponClasses"], ["Mace", "TwoHandedMace"])

    def test_the_sum_is_held_to_the_builders_bounds(self):
        out = TR.bounded({"bleed": {"step": 9.0, "cap": 40.0, "seconds": 90.0}, "sunder": {"step": 30.0, "cap": 80.0, "seconds": 8.0},
                          "stun": {"chance": 0.6, "weaponClasses": ["Mace"]}})
        self.assertEqual(out["bleed"], {"step": 5.0, "cap": 15.0, "seconds": 30.0})
        self.assertEqual(out["sunder"], {"step": 25.0, "cap": 50.0, "seconds": 8.0})
        self.assertEqual(out["stun"]["chance"], 0.25)

    def test_a_bleed_grows_with_every_blow_and_shortens_the_fight(self):
        plain = F._Blow(24.0, 0.0, 0.0, 0.0)
        bleeding = F._Blow(24.0, 0.0, 0.0, 0.0, cycle=1.0, bleed=1.0, bleed_cap=5.0)
        self.assertEqual(F._step(F._Pools(100.0, 0.0, 0.0), plain, 100), 5)
        self.assertEqual(F._step(F._Pools(100.0, 0.0, 0.0), bleeding, 100), 4, "24 and 1, 24 and 2, 24 and 3, then the last blow")

    def test_a_bleed_alone_never_kills(self):
        pools = F._Pools(100.0, 0.0, 0.0)
        blow = F._Blow(50.0, 0.0, 0.0, 0.0, cycle=1.0, bleed=90.0, bleed_cap=90.0)
        self.assertEqual(F._step(pools, blow, 1), F.INF)
        self.assertEqual(pools.health, 1.0, "the store leaves one health")
        self.assertEqual(F._step(pools, blow, 1), 1)

    def test_a_dent_makes_every_later_blow_heavier_up_to_the_cap(self):
        dented = F._Blow(20.0, 0.0, 0.0, 0.0, cycle=1.0, sunder=5.0, sunder_cap=25.0, flesh_dented=30.0)
        self.assertEqual(F._step(F._Pools(110.0, 0.0, 0.0), F._Blow(20.0, 0.0, 0.0, 0.0), 100), 6)
        pools = F._Pools(110.0, 0.0, 0.0)
        self.assertEqual(F._step(pools, dented, 100), 5, "20, 22, 24, 26, 28")
        self.assertEqual(F._step(F._Pools(1000.0, 0.0, 0.0), dented, 1000), 35, "the first five give 120, then 30 a blow: 880 / 30")

    def test_a_blow_the_shield_stops_leaves_nothing(self):
        pools = F._Pools(1000.0, 1e6, 0.0)
        F._step(pools, F._Blow(10.0, 1.0, 0.0, 0.5, cycle=1.0, bleed=1.0, bleed_cap=5.0, sunder=5.0, sunder_cap=25.0, flesh_dented=12.0), 2)
        self.assertAlmostEqual(pools.bleed, 1.0)
        self.assertAlmostEqual(pools.sunder, 5.0)

    def test_the_mean_blow_of_an_exchange_holds_the_dents_its_blows_met(self):
        armoured = fighter("v", health=300.0, armour={r: 40.0 for r in E.REGIONS})
        plain = F.exchange(fighter("p", strikes=[SWORD]), armoured, CUSTOM)
        dented = F.exchange(fighter("a", strikes=[SWORD], traits=self.SUNDER), armoured, CUSTOM)
        first = F._blow(fighter("a", strikes=[SWORD], traits=self.SUNDER), SWORD, 40.0, armoured, armoured.loadouts[0], CUSTOM)
        self.assertAlmostEqual(plain.flesh, first.flesh)
        self.assertGreater(dented.flesh, first.flesh)
        self.assertLess(dented.flesh, first.flesh_dented)
        self.assertGreaterEqual(dented.flesh * dented.on_man, 300.0 - 1e-6, "the blows of the walk take the man's health")
        self.assertLess(dented.flesh * (dented.on_man - 1.0), 300.0)

    def test_the_mean_blow_of_an_exchange_is_the_standing_blow_for_every_role(self):
        """The foot charge's first blow is in no man's mean, so a role that dents and one that does not are compared alike."""
        armoured = fighter("v", health=300.0, armour={r: 40.0 for r in E.REGIONS})
        charge = {"chargeImpact": {"damagePercent": 40.0, "knockdownChance": 0.0, "minSpeed": 2.0, "fullSpeed": 4.5}}
        standing = F._blow(fighter("p", strikes=[SWORD]), SWORD, 40.0, armoured, armoured.loadouts[0], CUSTOM).flesh
        nothing = {"sunder": {"step": 1e-9, "cap": 1e-9, "seconds": 8.0}}
        for traits in (charge, dict(charge, **nothing)):
            self.assertAlmostEqual(F.exchange(fighter("a", strikes=[SWORD], traits=traits), armoured, CUSTOM).flesh, standing, places=5)

    def test_the_blow_reads_the_attackers_rows_and_a_missile_dents_without_plain_bleed(self):
        armoured = fighter("v", armour={r: 40.0 for r in E.REGIONS})
        lo = armoured.loadouts[0]
        att = fighter("a", strikes=[SWORD], traits=dict(self.BLEED, **self.SUNDER))
        blow = F._blow(att, SWORD, 40.0, armoured, lo, CUSTOM)
        self.assertEqual((blow.bleed, blow.bleed_cap, blow.sunder, blow.sunder_cap, blow.cycle), (1.0, 5.0, 5.0, 25.0, 1.0))
        thinner = fighter("w", armour={r: 30.0 for r in E.REGIONS})
        self.assertAlmostEqual(blow.flesh_dented, F._blow(fighter("b", strikes=[SWORD]), SWORD, 40.0, thinner, thinner.loadouts[0], CUSTOM).flesh)
        arrow = E.Strike("missile", "Pierce", 100.0, 1.0, "Arrow")
        mblow = F._blow(att, arrow, 100.0, armoured, lo, CUSTOM)
        self.assertEqual(mblow.bleed_cap, 0.0)
        self.assertEqual((mblow.sunder, mblow.sunder_cap), (5.0, 25.0))
        self.assertAlmostEqual(mblow.flesh_dented, F._blow(fighter("b"), arrow, 100.0, thinner, thinner.loadouts[0], CUSTOM).flesh)

    def test_a_duel_gains_by_each_effect_and_an_armourless_man_is_not_dented(self):
        armoured, bare = fighter("v", health=300.0, armour={r: 40.0 for r in E.REGIONS}), fighter("u", health=300.0)
        plain = fighter("p", strikes=[SWORD])
        for traits in (self.BLEED, self.SUNDER):
            self.assertLess(F.expected_kill_time(fighter("a", strikes=[SWORD], traits=traits), armoured, CUSTOM),
                            F.expected_kill_time(plain, armoured, CUSTOM))
        self.assertEqual(F.expected_kill_time(fighter("a", strikes=[SWORD], traits=self.SUNDER), bare, CUSTOM),
                         F.expected_kill_time(plain, bare, CUSTOM))

    def test_terror_adds_scales_and_is_bounded(self):
        self.assertEqual(TR.combine({"terror": {"percent": 100}}, 1.75, None, 1.0)["terror"], {"percent": 175.0})
        self.assertEqual(TR.combine({"terror": {"percent": 100}}, 1.0, {"terror": {"percent": 40}}, 0.5)["terror"], {"percent": 120.0})
        self.assertEqual(TR.bounded({"terror": {"percent": 260.0}})["terror"], {"percent": 200.0})

    def test_puncture_merges_bounds_and_scales_by_tier(self):
        row = {"puncture": {"step": 0.5, "cap": 1.0, "seconds": 6.0}}
        more = {"puncture": {"step": 0.5, "cap": 2.0, "seconds": 9.0}}
        self.assertEqual(TR.combine(row, 2.0, more, 1.0)["puncture"], {"step": 1.5, "cap": 4.0, "seconds": 9.0})
        self.assertEqual(TR.bounded({"puncture": {"step": 9.0, "cap": 40.0, "seconds": 90.0}})["puncture"],
                         {"step": 5.0, "cap": 15.0, "seconds": 30.0})
        self.assertEqual(TR.bounded({"puncture": {"step": -1.0, "cap": -2.0, "seconds": 0.2}})["puncture"],
                         {"step": 0.0, "cap": 0.0, "seconds": 1.0})
        data = roles()
        data.hand["functions"]["spear"]["puncture"] = {"step": 0.5, "cap": 1.0, "seconds": 6.0}
        data.hand["cultures"]["roh"]["specialties"]["spear"] = "legendary"
        self.assertEqual(TR.resolve(data, "x_spear", "roh", None).traits["puncture"], {"step": 0.75, "cap": 1.5, "seconds": 6.0})
        self.assertEqual(TR.resolve(data, "x_spear", None, None).traits["puncture"], {"step": 0.5, "cap": 1.0, "seconds": 6.0})

    def test_a_spear_thrust_punctures_and_its_swing_leaves_nothing(self):
        thrust = E.Strike("thrust", "Pierce", 40.0, 1.0, "TwoHandedPolearm")
        swing = E.Strike("swing", "Cut", 40.0, 1.0, "TwoHandedPolearm")
        vic = fighter("v", health=300.0)
        spearman = fighter("s", strikes=[thrust], traits=self.PUNCTURE)
        got_t = F._blow(spearman, thrust, 40.0, vic, vic.loadouts[0], CUSTOM)
        got_s = F._blow(spearman, swing, 40.0, vic, vic.loadouts[0], CUSTOM)
        self.assertEqual((got_t.bleed, got_t.bleed_cap, got_t.bleed_seconds), (0.5, 1.0, 6.0))
        self.assertEqual((got_s.bleed, got_s.bleed_cap), (0.0, 0.0))
        nearly = fighter("w", health=290.0)   # eight thrusts without a wound, seven with one
        self.assertLess(F.expected_kill_time(spearman, nearly, CUSTOM),
                        F.expected_kill_time(fighter("p", strikes=[thrust]), nearly, CUSTOM))
        self.assertEqual(F.expected_kill_time(fighter("s", strikes=[swing], traits=self.PUNCTURE), vic, CUSTOM),
                         F.expected_kill_time(fighter("p", strikes=[swing]), vic, CUSTOM))

    def test_a_man_with_both_rows_punctures_on_pierce_and_bleeds_on_other_melee(self):
        thrust = E.Strike("thrust", "Pierce", 40.0, 1.0, "TwoHandedPolearm")
        bolt = E.Strike("missile", "Pierce", 40.0, 1.0, "Bolt", pause=0.3)
        vic = fighter("v")
        lo = vic.loadouts[0]
        both = fighter("a", strikes=[SWORD, thrust], traits=dict(self.BLEED, **self.PUNCTURE))
        pierce_blow = F._blow(both, thrust, 40.0, vic, lo, CUSTOM)
        cut_blow = F._blow(both, SWORD, 40.0, vic, lo, CUSTOM)
        shot_blow = F._blow(both, bolt, 40.0, vic, lo, CUSTOM)
        self.assertEqual((pierce_blow.bleed, pierce_blow.bleed_cap), (0.5, 1.0))
        self.assertEqual((cut_blow.bleed, cut_blow.bleed_cap), (1.0, 5.0))
        self.assertEqual((shot_blow.bleed, shot_blow.bleed_cap), (0.5, 1.0))
        bleeder = fighter("b", strikes=[thrust], traits=self.BLEED)
        fallback = F._blow(bleeder, thrust, 40.0, vic, lo, CUSTOM)
        self.assertEqual((fallback.bleed, fallback.bleed_cap), (1.0, 5.0))

    def test_a_wounding_bolt_punctures_and_grows_while_blocked_bolts_and_arrows_leave_nothing(self):
        bolt = E.Strike("missile", "Pierce", 24.0, 1.0, "Bolt", pause=0.0)
        arrow = E.Strike("missile", "Pierce", 24.0, 1.0, "Arrow", pause=0.0)
        vic = fighter("v", health=100.0)
        xbow = fighter("x", traits=self.PUNCTURE)
        with mock.patch.object(C, "HIT_WEIGHTS", (("body", 1.0),)):
            blow = F._blow(xbow, bolt, 24.0, vic, vic.loadouts[0], CUSTOM, hit=1.0)
            self.assertEqual((blow.bleed, blow.bleed_cap, blow.bleed_seconds, blow.cycle, blow.pause), (0.5, 1.0, 6.0, 1.0, 0.0))
            pools = F._Pools(100.0, 0.0, 0.0)
            F._step(pools, blow, 1)
            self.assertEqual((pools.bleed, pools.health), (0.5, 75.5))
            F._step(pools, blow, 1)
            self.assertEqual((pools.bleed, pools.health), (1.0, 50.5))
            shielded = fighter("s", health=100.0, shield=1e6)
            with mock.patch.object(C, "MISSILE_SHIELD_BLOCK_SHARE", 1.0):
                blocked = F._blow(xbow, bolt, 24.0, shielded, shielded.loadouts[0], CUSTOM, hit=1.0)
            pools_b = F._Pools(100.0, 1e6, 0.0)
            F._step(pools_b, blocked, 2)
            self.assertEqual((pools_b.bleed, pools_b.health), (0.0, 100.0))
            bowman = fighter("b", traits=self.BLEED)
            ablow = F._blow(bowman, arrow, 24.0, vic, vic.loadouts[0], CUSTOM, hit=1.0)
            self.assertEqual((ablow.bleed, ablow.bleed_cap), (0.0, 0.0))
            shot = E.Missile(E.Strike("missile", "Pierce", 24.0, 1.0, "Bolt", pause=0.3), 20, 0.0, "Crossbow", 60.0)
            target = fighter("t", health=76.0)   # one bolt fewer with a wound
            self.assertLess(F.expected_kill_time(fighter("x", missile=shot, traits=self.PUNCTURE), target, CUSTOM),
                            F.expected_kill_time(fighter("p", missile=shot), target, CUSTOM))

    def test_a_wounding_bolt_dents_and_lasts_into_melee_only_for_its_seconds(self):
        armour = {r: 40.0 for r in E.REGIONS}
        big_sunder = {"sunder": {"step": 25.0, "cap": 50.0, "seconds": 8.0}}
        volley = E.Missile(E.Strike("missile", "Pierce", 40.0, 1.0, "Bolt", pause=0.3), 40, 0.0, "Crossbow", 60.0)
        armoured = fighter("v", health=500.0, armour=armour)
        self.assertLess(F.expected_kill_time(fighter("x", missile=volley, traits=big_sunder), armoured, CUSTOM),
                        F.expected_kill_time(fighter("p", missile=volley), armoured, CUSTOM))

        sword = E.Strike("swing", "Cut", 60.0, 1.0, "OneHandedSword", pause=0.0)
        one_bolt = E.Missile(E.Strike("missile", "Pierce", 40.0, 1.0, "Bolt", pause=0.0), 1, 0.0, "Crossbow", 60.0)
        short_dent = {"sunder": {"step": 100.0, "cap": 50.0, "seconds": 8.0}}
        long_dent = {"sunder": {"step": 100.0, "cap": 50.0, "seconds": 20.0}}
        a_short = fighter("s", strikes=[sword], missile=one_bolt, traits=short_dent)
        a_long = fighter("l", strikes=[sword], missile=one_bolt, traits=long_dent)
        dummy = fighter("d", health=500.0, armour=armour)
        sword_dented = F._blow(a_short, sword, sword.magnitude, dummy, dummy.loadouts[0], CUSTOM).flesh_dented

        # Ranged victim: 60 m walk takes 13.33 s, so an 8 s dent expires before melee while a 20 s dent survives.
        s60, m60 = F._missile_strike(one_bolt, C.ENGAGE_RANGE_M)
        b60 = F._blow(a_short, s60, m60, dummy, dummy.loadouts[0], CUSTOM).flesh * C.AI_AIM_SHARE   # a share of the bolts misses
        ranged_vic = fighter("rv", health=b60 + sword_dented - 2.0, armour=armour, missile=one_bolt)
        t_short = F.kill_time(a_short, a_short.loadouts[0], False, ranged_vic, ranged_vic.loadouts[0], False, True, CUSTOM)
        t_long = F.kill_time(a_long, a_long.loadouts[0], False, ranged_vic, ranged_vic.loadouts[0], False, True, CUSTOM)
        self.assertAlmostEqual(t_short - t_long, 1.0)

        # Foot victim walking in: 1 bolt at 1 s leaves a 12.33 s gap (8 s expires); a 7 s cycle leaves a 6.33 s gap (8 s lasts).
        s30, m30 = F._missile_strike(one_bolt, C.ENGAGE_RANGE_M / 2.0)
        b30 = F._blow(a_short, s30, m30, dummy, dummy.loadouts[0], CUSTOM).flesh * C.AI_AIM_SHARE
        foot_vic = fighter("fv", health=b30 + sword_dented - 2.0, armour=armour)
        self.assertAlmostEqual(F.kill_time(a_short, a_short.loadouts[0], False, foot_vic, foot_vic.loadouts[0], False, False, CUSTOM)
                               - F.kill_time(a_long, a_long.loadouts[0], False, foot_vic, foot_vic.loadouts[0], False, False, CUSTOM), 1.0)
        # One more than an undented sword blow takes: one blow with any dent left, two with none.
        late_vic = fighter("lv", health=b30 + F._blow(a_short, sword, sword.magnitude, dummy, dummy.loadouts[0], CUSTOM).flesh + 1.0, armour=armour)
        late_bolt = E.Missile(E.Strike("missile", "Pierce", 40.0, 7.0, "Bolt", pause=0.0), 1, 0.0, "Crossbow", 60.0)
        times = [F.kill_time(a, a.loadouts[0], False, late_vic, late_vic.loadouts[0], False, False, CUSTOM)
                 for a in (fighter("ls", strikes=[sword], missile=late_bolt, traits=short_dent), fighter("ln", strikes=[sword], missile=late_bolt))]
        self.assertAlmostEqual(times[1] - times[0], 1.0)


class PaceOfTheBattlesTests(unittest.TestCase):
    """What the recorded battles of #1678 corrected: the AI's pause before each blow and shot, the swing it takes when a weapon
    has one, and the two-handed swing that lands weaker than its arithmetic."""

    SPEAR_AND_SWING = ({"weapon_class": "TwoHandedPolearm", "weapon_length": "150", "swing_damage": "30", "speed_rating": "80",
                        "thrust_damage": "40", "thrust_speed": "90", "flags": frozenset()},)

    def loadout(self, weapon, launcher=None):
        items = {"w": D.ItemRec("w", "Polearm", 2.0, weapon)}
        row = {"Item0": "w"}
        if launcher:
            items["b"] = D.ItemRec("b", launcher, 1.0, ({"weapon_class": launcher, "thrust_damage": "10", "speed_rating": "90",
                                                         "accuracy": "90", "missile_speed": "60", "flags": frozenset()},))
            items["q"] = D.ItemRec("q", "Arrows", 0.1, ({"weapon_class": "Arrow" if launcher == "Bow" else "Bolt",
                                                         "thrust_damage": "5", "stack_amount": "20", "flags": frozenset()},))
            row.update(Item1="b", Item2="q")
        world = D.World(items=items, armour={}, priced={}, monsters={}, race_rows={}, charge_factors={}, stun=(0.1, 0.67))
        return D.build_loadouts(world, D.TroopRec("t", "", "x", 20, "human", "Infantry", {}, [row]), {}, CUSTOM, 10.0)[0]

    def test_the_numbers_of_the_battles(self):
        self.assertEqual((C.MELEE_PAUSE_SECONDS, C.TWO_HANDED_SWING_SHARE), (4.8, 0.8))
        self.assertEqual((C.BOW_PAUSE_SECONDS, C.CROSSBOW_PAUSE_SECONDS, C.THROW_PAUSE_SECONDS), (3.4, 0.3, 3.4))

    def test_a_blow_comes_after_its_swing_and_the_pause(self):
        paused = E.Strike("swing", "Cut", 40.0, 1.0, "OneHandedSword", pause=4.8)
        self.assertAlmostEqual(paused.interval, 5.8)
        vic = fighter("v", health=100.0)
        att, quick = fighter("a", strikes=[paused]), fighter("q", strikes=[SWORD])
        self.assertAlmostEqual(F.expected_kill_time(quick, vic, CUSTOM), 3.0, msg="40.8 a blow: three blows of one second")
        self.assertAlmostEqual(F.expected_kill_time(att, vic, CUSTOM), 17.4)
        self.assertAlmostEqual(F.exchange(att, vic, CUSTOM).cycle, 5.8)
        self.assertAlmostEqual(F.melee_dps(att, NO_ARMOUR), 40.8 / 5.8)

    def test_a_weapon_with_a_swing_is_swung(self):
        lo = self.loadout(self.SPEAR_AND_SWING)
        self.assertEqual([s.kind for s in lo.foot], ["swing"])
        self.assertEqual([s.kind for s in lo.saddle], ["swing"])
        self.assertEqual([s.kind for s in lo.contact], ["swing", "thrust"], "a rider's contact blow keeps both")

    def test_a_weapon_with_no_swing_thrusts(self):
        spear = (dict(self.SPEAR_AND_SWING[0], swing_damage="0"),)
        self.assertEqual([s.kind for s in self.loadout(spear).foot], ["thrust"])

    def test_a_swing_that_needs_both_hands_leaves_the_thrust_a_shield_allows(self):
        both = E.Strike("swing", "Cut", 60.0, 1.0, "TwoHandedPolearm", shield_ok=False)
        one = E.Strike("thrust", "Pierce", 30.0, 1.0, "OneHandedPolearm")
        own = E.Strike("thrust", "Pierce", 50.0, 1.0, "TwoHandedPolearm", shield_ok=False)
        self.assertEqual(D.as_the_ai_strikes([both, one, own]), [both, one])

    def test_a_two_handed_swing_lands_with_its_share_and_a_thrust_whole(self):
        def made(cls):
            return self.loadout((dict(self.SPEAR_AND_SWING[0], weapon_class=cls),)).contact
        two, one = made("TwoHandedPolearm"), made("OneHandedPolearm")
        self.assertAlmostEqual(two[0].magnitude, 0.8 * one[0].magnitude)
        self.assertAlmostEqual(two[1].magnitude, one[1].magnitude)

    def test_each_launcher_has_its_own_pause(self):
        for launcher, pause in (("Bow", 3.4), ("Crossbow", 0.3)):
            shot = self.loadout(self.SPEAR_AND_SWING, launcher).missile.strike
            self.assertEqual(shot.pause, pause)
            self.assertAlmostEqual(shot.interval, shot.cycle + pause)
        javelin = ({"weapon_class": "Javelin", "thrust_damage": "40", "speed_rating": "90", "accuracy": "90",
                    "missile_speed": "30", "stack_amount": "4", "flags": frozenset()},)
        self.assertEqual(self.loadout(javelin).missile.strike.pause, 3.4)

    def test_the_riding_penalty_slows_the_swing_and_not_the_pause(self):
        lo = self.loadout(self.SPEAR_AND_SWING)
        self.assertAlmostEqual(lo.saddle[0].cycle, lo.foot[0].cycle / 0.7)
        self.assertEqual((lo.saddle[0].pause, lo.foot[0].pause), (4.8, 4.8))

    def test_the_walk_under_fire_takes_the_shots_the_pause_leaves(self):
        # 60 m at 4.5 m a second is 13.3 s: two shots of 5.9 s, or thirteen of one second. A shot is 0.6 x 79.1 = 47.5.
        def seconds(pause):
            shot = E.Missile(E.Strike("missile", "Pierce", 80.0, 1.0, "Arrow", pause=pause), 30, 0.0, "Bow", 60.0)
            archer = E.Fighter("a", "bowman", 100.0, dict(NO_ARMOUR), (E.Loadout(1.0, missile=shot),))
            vic = fighter("v", strikes=[SWORD], health=200.0)
            return F.kill_time(archer, archer.loadouts[0], False, vic, vic.loadouts[0], False, False, CUSTOM)
        self.assertAlmostEqual(seconds(0.0), 5.0)
        self.assertGreater(seconds(4.9), 60.0 / 4.5, "two shots do not kill him on the way")

    def test_a_stack_that_one_mans_blows_do_not_refresh_in_time_is_lost(self):
        # The gap to the next landed blow is the swing and an exponential pause. Every blow lands: the share of gaps
        # inside the stack's time is 1 - exp(-(6 - 1) / 4.8) = 0.64713.
        run, keep = F.stack_life(1.0, 1.0, 4.8, 6.0)
        self.assertAlmostEqual(keep, 0.64713, places=5)
        self.assertAlmostEqual(run, 4.10624, places=4, msg="1 + 4.8 x 0.64713: mean seconds until the next blow or the stack's end")
        self.assertEqual(F.stack_life(1.0, 7.0, 4.8, 6.0), (6.0, 0.0), "the swing alone is longer than the stack")
        self.assertEqual(F.stack_life(1.0, 1.0, 0.0, 6.0), (1.0, 1.0), "no pause: the stack never ends")
        self.assertEqual(F.stack_life(0.5, 1.0, 4.8, math.inf), (5.8, 1.0))

    def test_a_blocked_blow_lets_a_stack_run_out(self):
        # Half the blows land: the mean gap between landed blows is 11.6 s, 10.6 s of it pause, and keep = 1 - exp(-5 / 10.6)
        # = 0.37606 of the landed blows meet the stack before them. A step of 1 then stands at keep / (1 - keep) = 0.60271
        # when a blow falls, and the bleed takes 0.5 x (1 + 10.6 x 0.37606) / (1 - 0.37606) = 3.9957 health a blow.
        run, keep = F.stack_life(0.5, 1.0, 4.8, 6.0)
        level = 0.0
        for _ in range(200):
            level = (level + 0.5) * keep
        self.assertAlmostEqual(level, 0.60271, places=4)
        self.assertAlmostEqual(run * (level + 0.5), 3.9957, places=3)

    def test_a_dent_of_one_man_helps_less_at_the_pace_of_the_battles(self):
        armoured = fighter("v", health=300.0, armour={r: 40.0 for r in E.REGIONS})
        traits = {"sunder": {"step": 5.0, "cap": 25.0, "seconds": 8.0}}

        def gain(pause):
            strike = E.Strike("swing", "Cut", 40.0, 1.0, "OneHandedSword", pause=pause)
            plain = F.expected_kill_time(fighter("p", strikes=[strike]), armoured, CUSTOM)
            return plain / F.expected_kill_time(fighter("d", strikes=[strike], traits=traits), armoured, CUSTOM)
        self.assertGreater(gain(4.8), 1.0)
        self.assertLess(gain(4.8), gain(0.0))


class DuelTests(unittest.TestCase):
    def test_hits_to_kill_is_a_ceiling(self):
        pools = F._Pools(100.0, 0.0, 0.0)
        self.assertEqual(F._step(pools, F._Blow(34.0, 0.0, 0.0, 0.0), 100), 3)

    def test_a_shield_takes_blows_until_it_breaks(self):
        pools = F._Pools(100.0, 50.0, 0.0)
        blows = F._step(pools, F._Blow(50.0, 50.0, 0.0, 0.5), 100)
        self.assertEqual(blows, 3, "two blows half on the shield break it (25 + 25 through), then one whole blow")

    def test_a_mirror_match_is_even(self):
        a, b = fighter("a", strikes=[SWORD]), fighter("b", strikes=[SWORD])
        d = F.duel(a, b, CUSTOM)
        self.assertEqual(d.a_time, d.b_time)
        self.assertEqual(d.winner, "")
        self.assertEqual(d.margin, 1.0)

    def test_more_armour_never_shortens_the_time_to_die(self):
        att = fighter("a", strikes=[SWORD])
        times = [F.expected_kill_time(att, fighter("v", armour={r: a for r in E.REGIONS}, strikes=[SWORD]), CUSTOM)
                 for a in (0, 10, 20, 40, 80)]
        self.assertEqual(times, sorted(times))

    def test_harder_hitter_wins_and_the_margin_is_the_time_ratio(self):
        strong = fighter("s", strikes=[E.Strike("swing", "Cut", 80.0, 1.0)])
        weak = fighter("w", strikes=[SWORD])
        d = F.duel(strong, weak, CUSTOM)
        self.assertEqual(d.winner, "s")
        self.assertAlmostEqual(d.margin, d.b_time / d.a_time)

    def test_a_troop_with_no_attack_never_kills(self):
        d = F.duel(fighter("a", strikes=[SWORD]), fighter("b"), CUSTOM)
        self.assertEqual(d.b_time, C.DUEL_TIME_CAP)
        self.assertEqual(d.winner, "a")

    def test_missile_ward_lowers_missile_damage_with_a_shield_in_hand(self):
        missile = E.Missile(E.Strike("missile", "Pierce", 80.0, 2.0, "Arrow"), 30, 0.0, "Bow", 60.0)
        archer = fighter("a", missile=missile)
        plain = fighter("v", strikes=[SWORD], shield=1000.0)
        warded = fighter("w", strikes=[SWORD], shield=1000.0, traits={"missileWard": {"chance": 0.5}})
        lo = plain.loadouts[0]
        b1 = F._blow(archer, missile.strike, 80.0, plain, lo, CUSTOM)
        b2 = F._blow(archer, missile.strike, 80.0, warded, warded.loadouts[0], CUSTOM)
        self.assertEqual((b1.ward, b2.ward), (0.0, 0.5))

    def test_missile_ward_is_capped_as_the_game_caps_it(self):
        missile = E.Missile(E.Strike("missile", "Pierce", 80.0, 2.0, "Arrow"), 30, 0.0, "Bow", 60.0)
        archer = fighter("a", missile=missile)
        warded = fighter("w", strikes=[SWORD], shield=1000.0, traits={"missileWard": {"chance": 0.9}})
        blow = F._blow(archer, missile.strike, 80.0, warded, warded.loadouts[0], CUSTOM)
        self.assertEqual(blow.ward, C.MISSILE_WARD_MAX)
        self.assertEqual(C.MISSILE_WARD_MAX, 0.75)

    def test_ram_multiplies_the_horse_bump(self):
        mount = E.Mount(200.0, 0.0, 10.0, 20.0, war_machine=1.0)
        plain = fighter("a", strikes=[SWORD], mount=mount, mounted=1.0)
        ram = fighter("r", strikes=[SWORD], mount=mount, mounted=1.0, traits={"ramCharge": {"damagePercent": 100}})
        ref = {r: 0.0 for r in E.REGIONS}
        self.assertGreater(F.charge_damage(ram, ref, CUSTOM), F.charge_damage(plain, ref, CUSTOM))

    def test_custom_charge_is_stronger_than_campaign(self):
        mount = E.Mount(200.0, 0.0, 10.0, 20.0)
        rider = fighter("a", strikes=[SWORD], mount=mount, mounted=1.0)
        ref = {r: 20.0 for r in E.REGIONS}
        self.assertGreater(F.charge_damage(rider, ref, CUSTOM), F.charge_damage(rider, ref, CAMPAIGN))

    def test_a_blow_that_is_not_blocked_pays_no_stun(self):
        thrust = E.Strike("thrust", "Pierce", 40.0, 1.0, "OneHandedSword", stun=0.67)
        att, vic = fighter("a", strikes=[thrust]), fighter("v", strikes=[SWORD])
        per = E.flesh_damage(thrust, 40.0, att, vic)
        blows = math.ceil(100.0 / per - 1e-9)
        self.assertAlmostEqual(F.expected_kill_time(att, vic, CUSTOM), blows * 1.0)

    def test_a_blow_on_a_raised_shield_pays_the_stun_times_the_block_share(self):
        pools = F._Pools(100.0, 1e6, 0.0)
        F._step(pools, F._Blow(10.0, 1.0, 0.0, C.SHIELD_BLOCK_SHARE, stun=0.67), 1)
        self.assertAlmostEqual(pools.delay, 0.67 * C.SHIELD_BLOCK_SHARE)

    def test_kill_time_adds_the_stun_of_the_blocked_blows(self):
        thrust = E.Strike("thrust", "Pierce", 40.0, 1.0, "OneHandedSword", stun=0.67)
        plain = E.Strike("thrust", "Pierce", 40.0, 1.0, "OneHandedSword")
        vic = fighter("v", strikes=[SWORD], shield=1e6)
        slower = F.expected_kill_time(fighter("a", strikes=[thrust]), vic, CUSTOM)
        free = F.expected_kill_time(fighter("b", strikes=[plain]), vic, CUSTOM)
        self.assertAlmostEqual(slower - free, (free / 1.0) * 0.67 * C.SHIELD_BLOCK_SHARE)

    def test_a_shield_does_not_count_while_its_bearer_fights_two_handed(self):
        great = E.Strike("swing", "Cut", 90.0, 1.0, "TwoHandedSword", shield_ok=False)
        vic = fighter("v", strikes=[great], shield=700.0)
        att = fighter("a", strikes=[SWORD])
        defences = F.defence_loadouts(vic, att, False, False, CUSTOM)
        self.assertEqual([lo.shield_hp for lo in defences], [0.0])
        bare = fighter("w", strikes=[great])
        self.assertAlmostEqual(F.expected_kill_time(att, vic, CUSTOM), F.expected_kill_time(att, bare, CUSTOM))

    def test_a_shield_counts_while_its_bearer_fights_one_handed(self):
        vic = fighter("v", strikes=[SWORD], shield=700.0)
        defences = F.defence_loadouts(vic, fighter("a", strikes=[SWORD]), False, False, CUSTOM)
        self.assertEqual([lo.shield_hp for lo in defences], [700.0])

    def test_the_mode_is_chosen_by_kill_time_not_by_flesh_over_cycle(self):
        # Thrust: Pierce 20 at armour 0 is 25/20/20/16 by region, 20.6 a blow, 41.2 a second: more than the
        # swing's 40.8 (Cut 40: 48/40/40/32, 40.8 a blow, cycle 1). On a 1e6 shield 0.4 of blows are blocked:
        # the thrust needs ceil(100 / (0.6 x 20.6)) = 9 blows, 9 x 0.5 + 9 x 0.4 x 0.67 = 6.912 s; the swing
        # ceil(100 / (0.6 x 40.8)) = 5 blows, 5 x 1 + 5 x 0.4 x 0.1 = 5.2 s.
        self.assertEqual(C.SHIELD_BLOCK_SHARE, 0.40, "the hand arithmetic is for this block share")
        thrust = E.Strike("thrust", "Pierce", 20.0, 0.5, "OneHandedSword", stun=0.67)
        swing = E.Strike("swing", "Cut", 40.0, 1.0, "OneHandedSword", stun=0.1)
        vic = fighter("v", strikes=[SWORD], shield=1e6)
        both = F.expected_kill_time(fighter("a", strikes=[thrust, swing]), vic, CUSTOM)
        self.assertAlmostEqual(both, 5.2)
        self.assertAlmostEqual(both, F.expected_kill_time(fighter("s", strikes=[swing]), vic, CUSTOM))

    def test_the_shield_choice_follows_the_same_kill_time_choice(self):
        # Against a shielded opponent the fast thrust (one-handed) loses to the two-handed swing, so the
        # bearer puts his shield away: the shield is not counted.
        thrust = E.Strike("thrust", "Pierce", 20.0, 0.5, "OneHandedSword", stun=0.67)
        great = E.Strike("swing", "Cut", 40.0, 1.0, "TwoHandedSword", shield_ok=False, stun=0.1)
        vic = fighter("v", strikes=[thrust, great], shield=700.0)
        opp = fighter("o", strikes=[SWORD], shield=1e6)
        self.assertEqual([lo.shield_hp for lo in F.defence_loadouts(vic, opp, False, False, CUSTOM)], [0.0])

    def test_an_archer_walked_at_shoots_at_half_range_then_at_point_blank(self):
        # Arrow 12 at launch, spread 0, cycle 2. At 30 m it is 12 x exp(-0.18) = 10.023: 21/11/11/9 by region
        # (head x2.0 for a missile), 12.8 a hit, 7.68 a shot at 0.6 aim. The sword man walks 60 m at 4.5 m/s,
        # 13.33 s: 6 shots, 46.08. At 5 m: 11.645, 24/12/12/10, 14.2, 8.52 a shot: ceil(53.92 / 8.52) = 7 more.
        self.assertEqual((C.ENGAGE_RANGE_M, C.FOOT_RUN_SPEED, C.AI_AIM_SHARE, C.MISSILE_DRAG_PER_M, C.POINT_BLANK_RANGE_M),
                         (60.0, 4.5, 0.60, 0.003, 5.0), "the hand arithmetic is for these values")
        archer = fighter("a", missile=E.Missile(E.Strike("missile", "Pierce", 12.0, 2.0, "Arrow"), 30, 0.0, "Bow", 60.0))
        sword = fighter("s", strikes=[SWORD])
        self.assertAlmostEqual(F.expected_kill_time(archer, sword, CUSTOM), 60.0 / 4.5 + 7 * 2.0)
        # The sword man walks the whole 60 m in, then kills in ceil(100 / 40.8) = 3 blows.
        self.assertAlmostEqual(F.expected_kill_time(sword, archer, CUSTOM), 60.0 / 4.5 + 3 * 1.0)

    def test_two_archers_spend_the_quiver_at_full_range_then_walk_in(self):
        # Three shots at 60 m: 12 x exp(-0.36) = 8.372, 17/9/9/7, 10.4 a hit, 6.24 a shot, 18.72 in all. Then
        # the walk-in, then ceil(81.28 / 40.8) = 2 sword blows.
        missile = E.Missile(E.Strike("missile", "Pierce", 12.0, 2.0, "Arrow"), 3, 0.0, "Bow", 60.0)
        a, b = fighter("a", strikes=[SWORD], missile=missile), fighter("b", strikes=[SWORD], missile=missile)
        self.assertAlmostEqual(F.expected_kill_time(a, b, CUSTOM), 3 * 2.0 + 60.0 / 4.5 + 2 * 1.0)

    def test_a_bow_archer_has_his_shield_on_his_back_while_he_shoots(self):
        missile = E.Missile(E.Strike("missile", "Pierce", 60.0, 2.0, "Arrow"), 30, 0.0, "Bow", 60.0)
        shooter = fighter("a", strikes=[SWORD], missile=missile)
        shielded = fighter("v", strikes=[SWORD], missile=missile, shield=1e6)
        bare = fighter("w", strikes=[SWORD], missile=missile)
        self.assertAlmostEqual(F.expected_kill_time(shooter, shielded, CUSTOM), F.expected_kill_time(shooter, bare, CUSTOM))

    def test_a_bow_archers_shield_counts_once_it_is_hand_to_hand(self):
        missile = E.Missile(E.Strike("missile", "Pierce", 60.0, 2.0, "Arrow"), 30, 0.0, "Bow", 60.0)
        sword = fighter("s", strikes=[SWORD])
        shielded = fighter("v", strikes=[SWORD], missile=missile, shield=1e6)
        bare = fighter("w", strikes=[SWORD], missile=missile)
        self.assertGreater(F.expected_kill_time(sword, shielded, CUSTOM), F.expected_kill_time(sword, bare, CUSTOM))

    def test_a_thrower_keeps_his_shield_in_hand_while_he_throws(self):
        javelin = E.Missile(E.Strike("missile", "Pierce", 60.0, 2.0, "Javelin"), 3, 0.0, "Thrown", 25.0)
        shooter = fighter("a", strikes=[SWORD], missile=E.Missile(E.Strike("missile", "Pierce", 60.0, 2.0, "Arrow"), 30, 0.0,
                                                                  "Bow", 60.0))
        shielded = fighter("v", strikes=[SWORD], missile=javelin, shield=1e6)
        bare = fighter("w", strikes=[SWORD], missile=javelin)
        self.assertEqual([lo.stows_shield_to_shoot for lo in F.defence_loadouts(shielded, shooter, False, False, CUSTOM)], [False])
        self.assertGreater(F.expected_kill_time(shooter, shielded, CUSTOM), F.expected_kill_time(shooter, bare, CUSTOM))

    def test_a_bow_archer_with_no_melee_weapon_never_raises_his_shield(self):
        missile = E.Missile(E.Strike("missile", "Pierce", 60.0, 2.0, "Arrow"), 30, 0.0, "Bow", 60.0)
        archer = fighter("v", missile=missile, shield=700.0)
        self.assertEqual([lo.shield_hp for lo in F.defence_loadouts(archer, fighter("s", strikes=[SWORD]), False, False, CUSTOM)],
                         [0.0])

    def test_a_riders_horse_bump_hits_a_man_on_foot_before_the_first_blow(self):
        # Custom bump: (10 x 1)^2 x 1 x 20 x 0.01 = 20 Blunt at armour 0, 24/20/20/16, 20.4. Then the sword:
        # ceil(79.6 / 40.8) = 2 blows; with no bump it is 3.
        rider = fighter("r", strikes=[SWORD], mount=E.Mount(200.0, 0.0, 10.0, 20.0), mounted=1.0)
        vic = fighter("v", strikes=[SWORD])
        self.assertAlmostEqual(F.kill_time(rider, rider.loadouts[0], True, vic, vic.loadouts[0], False, False, CUSTOM), 2.0)

    def test_the_horse_bump_takes_no_role_trait_of_the_victim(self):
        # TroopRoleHooks.Declined: a horse charge skips the role scaling. A 50% blunt resist would leave
        # 10.2 of the bump and need a third blow.
        rider = fighter("r", strikes=[SWORD], mount=E.Mount(200.0, 0.0, 10.0, 20.0), mounted=1.0)
        vic = fighter("v", strikes=[SWORD], traits={"resist": {"bluntPercent": 50}})
        self.assertAlmostEqual(F.kill_time(rider, rider.loadouts[0], True, vic, vic.loadouts[0], False, False, CUSTOM), 2.0)

    def test_charge_damage_takes_no_role_trait_of_the_victim(self):
        rider = fighter("r", strikes=[SWORD], mount=E.Mount(200.0, 0.0, 10.0, 20.0), mounted=1.0)
        bump = E.Strike("charge", "Blunt", 20.0, 0.0)
        tough = fighter("v", traits={"resist": {"bluntPercent": 50}})
        self.assertAlmostEqual(E.flesh_damage(bump, 20.0, rider, tough, attacker_traits={}, scaled=False), 20.4)
        self.assertAlmostEqual(E.flesh_damage(bump, 20.0, rider, tough, attacker_traits={}), 10.2)

    def test_the_animal_takes_its_share_of_blows_until_it_dies(self):
        # First blow: 0.7 x 40.8 = 28.56 to the man, the 1 hp horse dies. Then ceil(71.44 / 40.8) = 2 whole
        # blows: 3. A horse that never dies takes 0.3 of every blow: ceil(100 / 28.56) = 4.
        self.assertEqual(C.MOUNT_HIT_SHARE, 0.30, "the hand arithmetic is for this share")
        att = fighter("a", strikes=[SWORD])
        for hp, blows in ((1.0, 3), (1e6, 4)):
            vic = fighter("v", strikes=[SWORD], mount=E.Mount(hp, 0.0, 10.0, 0.0), mounted=1.0)
            got = F.kill_time(att, att.loadouts[0], False, vic, vic.loadouts[0], True, False, CUSTOM)
            self.assertAlmostEqual(got, blows * 1.0, msg=f"horse hp {hp}")

    def test_exchange_matches_the_hand_arithmetic(self):
        # The pair of test_the_mode_is_chosen_by_kill_time: the swing (40.8 a blow) needs ceil(100 / (0.6 x 40.8)) = 5
        # blows on a 1e6 shield, 0.4 of each blocked: 2 blocked and 3 on the man. With no shield: ceil(100 / 40.8) = 3.
        self.assertEqual(C.SHIELD_BLOCK_SHARE, 0.40, "the hand arithmetic is for this block share")
        swing = E.Strike("swing", "Cut", 40.0, 1.0, "OneHandedSword", stun=0.1)
        att = fighter("a", strikes=[swing])
        x = F.exchange(att, fighter("v", strikes=[SWORD], shield=1e6), CUSTOM)
        self.assertAlmostEqual(x.blows, 5.0)
        self.assertAlmostEqual(x.blocked, 2.0)
        self.assertAlmostEqual(x.on_man, 3.0)
        self.assertAlmostEqual(x.blocked_share, 0.4)
        self.assertAlmostEqual(x.flesh, 40.8)
        self.assertEqual((x.melee, x.shield_in_hand, x.bare, x.on_animal, x.missile, x.health), (1.0, 1.0, 0.0, 0.0, 0.0, 100.0))
        bare = F.exchange(att, fighter("w", strikes=[SWORD]), CUSTOM)
        self.assertEqual((bare.blows, bare.blocked, bare.on_man, bare.bare, bare.shield_in_hand), (3.0, 0.0, 3.0, 3.0, 0.0))

    def test_exchange_counts_the_blows_after_a_shield_breaks(self):
        # A blocked sword blow takes int(compute_raw(Cut, 40, armour 10) x 0.7 x 0.7 x 1.25) from the shield; a shield of
        # one such blow's blocked share (0.4 of it a blow) is gone after the first blow, and the rest land bare.
        att, probe = fighter("a", strikes=[SWORD]), fighter("p", strikes=[SWORD], shield=1e6)
        per = F._blow(att, SWORD, 40.0, probe, probe.loadouts[0], CUSTOM).shield
        x = F.exchange(att, fighter("v", strikes=[SWORD], shield=0.4 * per), CUSTOM)
        # Blow 1: 0.4 blocked, 24.48 to the man, the shield gone. Then ceil(75.52 / 40.8) = 2 whole blows.
        self.assertEqual((x.blows, x.bare), (3.0, 2.0))
        self.assertAlmostEqual(x.blocked, 0.4)
        self.assertAlmostEqual(x.on_man, 2.6)

    def test_exchange_gives_the_animal_its_share_while_it_lives(self):
        # test_the_animal_takes_its_share_of_blows_until_it_dies: a horse that never dies takes 0.3 of 4 blows.
        vic = fighter("v", strikes=[SWORD], mount=E.Mount(1e6, 0.0, 10.0, 0.0), mounted=1.0)
        x = F.exchange(fighter("a", strikes=[SWORD]), vic, CUSTOM)
        self.assertEqual(x.blows, 4.0)
        self.assertAlmostEqual(x.on_animal, 1.2)
        self.assertAlmostEqual(x.animal_share, 0.3)

    def test_exchange_gives_the_shot_of_a_missile_troop(self):
        # test_an_archer_walked_at: spread 0 at half the engage range, 0.6 aim, 12.8 a hit, cycle 2, 30 shots.
        archer = fighter("a", missile=E.Missile(E.Strike("missile", "Pierce", 12.0, 2.0, "Arrow"), 30, 0.0, "Bow", 60.0))
        x = F.exchange(archer, fighter("s", strikes=[SWORD], shield=700.0), CUSTOM)
        self.assertEqual((x.melee, x.missile, x.distance, x.capped, x.shots, x.shot_cycle, x.launchers),
                         (0.0, 1.0, 30.0, 1.0, 30.0, 2.0, ("Bow",)))
        self.assertAlmostEqual(x.hit, 0.6)
        self.assertAlmostEqual(x.missile_flesh, 12.8)
        self.assertEqual((x.missile_shield_in_hand, x.missile_block), (1.0, C.MISSILE_SHIELD_BLOCK_SHARE))
        other = F.exchange(archer, fighter("b", strikes=[SWORD], shield=700.0, missile=archer.loadouts[0].missile), CUSTOM)
        self.assertEqual((other.distance, other.missile_shield_in_hand), (60.0, 0.0))

    def test_the_exchange_walk_counts_the_same_blows_as_the_step(self):
        cases = ((100.0, 0.0, 0.0, F._Blow(34.0, 0.0, 0.0, 0.0), 100), (100.0, 50.0, 0.0, F._Blow(40.0, 30.0, 0.0, 0.4), 100),
                 (100.0, 0.0, 0.0, F._Blow(100.0 / 3.0, 0.0, 0.0, 0.0), 100), (100.0, 1e6, 40.0, F._Blow(40.0, 1.0, 30.0, 0.4), 100),
                 (100.0, 0.0, 0.0, F._Blow(10.0, 0.0, 0.0, 0.0), 4), (100.0, 80.0, 0.0, F._Blow(30.0, 50.0, 0.0, 0.5, 0.2, 0.6), 60))
        for health, shield, mount, blow, limit in cases:
            plain, counted, tally = F._Pools(health, shield, mount), F._Pools(health, shield, mount), F._Tally()
            want = F._step(plain, blow, limit)
            self.assertEqual(F._step(counted, blow, limit, tally), want, msg=str(blow))
            self.assertEqual(counted, plain, msg=str(blow))
            self.assertEqual(tally.blows, limit if want == F.INF else want, msg=str(blow))
            self.assertAlmostEqual(tally.blocked + tally.on_man + tally.on_animal + tally.warded, tally.blows * blow.hit, msg=str(blow))
        third = F._Tally()
        self.assertEqual(F._step(F._Pools(100.0, 0.0, 0.0), F._Blow(100.0 / 3.0, 0.0, 0.0, 0.0), 100, third), 3)
        self.assertEqual(third.blows, 3)

    def test_exchange_changes_no_duel_time(self):
        thrust = E.Strike("thrust", "Pierce", 20.0, 0.5, "OneHandedSword", stun=0.67)
        a = fighter("a", strikes=[thrust, SWORD], traits={"chargeImpact": {"minSpeed": 2.0, "fullSpeed": 4.5, "damagePercent": 25}})
        b = fighter("b", strikes=[SWORD], shield=300.0, mount=E.Mount(60.0, 0.0, 10.0, 20.0), mounted=0.5)
        before = F.duel(a, b, CUSTOM)
        F.exchange(a, b, CUSTOM), F.exchange(b, a, CUSTOM)
        self.assertEqual(F.duel(a, b, CUSTOM), before)

    def test_blows_to_die_counts_resist_and_incoming(self):
        tough = fighter("t", traits={"resist": {"cutPercent": 50}})
        self.assertGreater(F.blows_to_die(tough, "Cut"), F.blows_to_die(fighter("p"), "Cut"))
        troll = fighter("x")
        troll.incoming = 0.5
        self.assertGreater(F.blows_to_die(troll, "Cut"), F.blows_to_die(fighter("p"), "Cut"))


class DataTests(unittest.TestCase):
    def test_weapon_combos_mix_slots_independently(self):
        rows = [{"Item0": "a", "Item1": "s"}, {"Item0": "b", "Item1": ""}]
        combos = D.weapon_combos(rows)
        self.assertEqual(len(combos), 4)
        self.assertAlmostEqual(sum(s for s, _ in combos), 1.0)
        self.assertIn((0.25, {"Item0": "b", "Item1": "s", "Item2": "", "Item3": ""}), combos)

    def test_region_armour_is_the_mean_of_each_slot_summed(self):
        armour = {"h1": {"head_armor": 10}, "h2": {"head_armor": 30}, "b": {"body_armor": 20, "arm_armor": 4}}
        rows = [{"Head": "h1", "Body": "b"}, {"Head": "h2"}]
        self.assertEqual(D.region_armour(rows, armour), {"head": 20.0, "body": 10.0, "arm": 2.0, "leg": 0.0})

    def test_load_troops_reads_the_deserializer_rule(self):
        xml = ("<NPCCharacters><NPCCharacter id=\"t1\" level=\"16\" culture=\"Culture.vlandia\" race=\"elf\">"
               "<skills><skill id=\"OneHanded\" value=\"80\"/></skills><Equipments>"
               "<EquipmentRoster><equipment slot=\"Item0\" id=\"Item.a\"/><equipment slot=\"Body\" id=\"Item.b1\"/></EquipmentRoster>"
               "<EquipmentRoster><equipment slot=\"Item0\" id=\"Item.c\"/></EquipmentRoster>"
               "<EquipmentRoster civilian=\"true\"><equipment slot=\"Item0\" id=\"Item.civ\"/></EquipmentRoster>"
               "<equipment slot=\"Head\" id=\"Item.helm\"/><equipment slot=\"Body\" id=\"\"/></Equipments>"
               "</NPCCharacter></NPCCharacters>")
        with tempfile.TemporaryDirectory() as tmp:
            (Path(tmp) / "troops").mkdir()
            (Path(tmp) / "troops" / "troops_x.xml").write_text(xml, encoding="utf-8")
            t = D.load_troops(tmp, ["t1"])["t1"]
        self.assertEqual((t.culture, t.race, t.level, t.skills), ("vlandia", "elf", 16, {"OneHanded": 80}))
        self.assertEqual([r["Item0"] for r in t.rows], ["a", "c"], "the civilian set is skipped")
        self.assertTrue(all(r["Head"] == "helm" and r["Body"] == "" for r in t.rows), "a troop-level row covers every set")

    def test_load_items_reads_shields_horses_and_flags(self):
        xml = ("<Items><Item id=\"sh\" Type=\"Shield\" weight=\"4\"><ItemComponent><Weapon weapon_class=\"LargeShield\" "
               "body_armor=\"5\" hit_points=\"220\"><WeaponFlags CanBlockRanged=\"true\" HasHitPoints=\"false\"/></Weapon>"
               "</ItemComponent></Item><Item id=\"hr\" Type=\"Horse\"><ItemComponent><Horse monster=\"Monster.horse\" "
               "speed=\"45\" charge_damage=\"20\" extra_health=\"30\"/></ItemComponent></Item></Items>")
        with tempfile.TemporaryDirectory() as tmp:
            (Path(tmp) / "items.xml").write_text(xml, encoding="utf-8")
            items = D.load_items([tmp])
        self.assertEqual(items["sh"].weapons[0]["hit_points"], "220")
        self.assertEqual(items["sh"].weapons[0]["flags"], frozenset({"CanBlockRanged"}))
        self.assertEqual(items["hr"].horse["charge_damage"], "20")

    def test_load_monsters_inherits_from_its_base(self):
        xml = ("<Monsters><Monster id=\"horse\" hit_points=\"200\" absorbed_damage_ratio=\"0.9\"/>"
               "<Monster id=\"elk\" base_monster=\"horse\" hit_points=\"250\"/></Monsters>")
        with tempfile.TemporaryDirectory() as tmp:
            (Path(tmp) / "M" / "ModuleData").mkdir(parents=True)
            (Path(tmp) / "M" / "ModuleData" / "monsters.xml").write_text(xml, encoding="utf-8")
            monsters = D.load_monsters(tmp)
        self.assertEqual(monsters["horse"], (200.0, 0.9))
        self.assertEqual(monsters["elk"], (250.0, 0.9))

    def test_plain_strike_cycle_has_no_stun_and_carries_it(self):
        sword = D.ItemRec("s", "OneHandedWeapon", 1.2, ({"weapon_class": "OneHandedSword", "weapon_length": "90",
                                                         "swing_damage": "30", "speed_rating": "90", "thrust_damage": "20",
                                                         "thrust_speed": "90", "item_usage": "onehanded",
                                                         "flags": frozenset()},))
        swing, thrust = D.plain_strikes(sword, {}, CUSTOM, (0.1, 0.67), False, {})
        self.assertAlmostEqual(thrust.cycle, md.thrust_cycle_time(90 / md.THRUST_SPEED_CONST, 0.0) / 0.93)
        self.assertAlmostEqual(swing.cycle, md.swing_cycle_time(90 / md.SWING_SPEED_CONST, 0.0) / 0.93)
        self.assertEqual((swing.stun, thrust.stun), (0.1, 0.67))

    def test_a_plain_two_hander_with_a_shield_still_strikes_but_not_shield_ok(self):
        great = D.ItemRec("g", "TwoHandedWeapon", 3.0, ({"weapon_class": "TwoHandedSword", "weapon_length": "120",
                                                        "swing_damage": "40", "speed_rating": "80",
                                                        "item_usage": "twohanded", "flags": frozenset()},))
        flags = {"twohanded": frozenset({"requires_no_shield"})}
        strikes = D.plain_strikes(great, {}, CUSTOM, (0.1, 0.67), True, flags)
        self.assertEqual([(s.kind, s.shield_ok) for s in strikes], [("swing", False)])

    def test_a_plain_two_hander_with_no_usage_set_is_not_shield_ok(self):
        great = D.ItemRec("g", "TwoHandedWeapon", 3.0, ({"weapon_class": "TwoHandedAxe", "weapon_length": "110",
                                                        "swing_damage": "40", "speed_rating": "80", "flags": frozenset()},))
        self.assertFalse(D.plain_strikes(great, {}, CUSTOM, (0.1, 0.67), True, {})[0].shield_ok)

    def test_a_launchers_shots_are_the_sum_of_its_ammunition_stacks(self):
        bow = D.ItemRec("bow", "Bow", 1.0, ({"weapon_class": "Bow", "thrust_damage": "10", "speed_rating": "90",
                                             "accuracy": "90", "missile_speed": "60", "flags": frozenset()},))
        quiver_a = D.ItemRec("qa", "Arrows", 0.1, ({"weapon_class": "Arrow", "thrust_damage": "5", "stack_amount": "20",
                                                    "flags": frozenset()},))
        quiver_b = D.ItemRec("qb", "Arrows", 0.1, ({"weapon_class": "Arrow", "thrust_damage": "5", "stack_amount": "15",
                                                    "flags": frozenset()},))
        world = D.World(items={"bow": bow, "qa": quiver_a, "qb": quiver_b}, armour={}, priced={}, monsters={},
                        race_rows={}, charge_factors={}, stun=(0.1, 0.67))
        missile = D._missile(world, {"Item0": "bow", "Item1": "qa", "Item2": "qb"}, {}, {}, CUSTOM)
        self.assertEqual((missile.shots, missile.launcher), (35, "Bow"))
        longbow = D._missile(world, {"Item0": "bow", "Item1": "qa"}, {}, {"marksman": {"rangePercent": 25}}, CUSTOM)
        self.assertEqual(longbow.spread, missile.spread, "a marksman's range percent leaves the launcher's spread as it was")
        steady = D._missile(world, {"Item0": "bow", "Item1": "qa"}, {}, {"marksman": {"accuracyPercent": 25}}, CUSTOM)
        self.assertAlmostEqual(steady.spread, missile.spread * 0.75, msg="the accuracy percent still reaches it")

    def test_mount_speed_is_022_times_two_plus_speed_plus_harness(self):
        horse = D.ItemRec("h", "Horse", 0.0, horse={"monster": "Monster.horse", "speed": "45", "charge_damage": "20"})
        harness = D.ItemRec("hn", "HorseHarness", 0.0, armor={"body_armor": "10", "speed_bonus": "5"})
        world = D.World(items={"h": horse, "hn": harness}, armour={}, priced={}, monsters={"horse": (200.0, 1.0)},
                        race_rows={}, charge_factors={}, stun=(0.1, 0.67))
        bare = D.TroopRec("r", "", "vlandia", 20, "human", "Cavalry", {}, [{"Horse": "h"}])
        harnessed = D.TroopRec("q", "", "vlandia", 20, "human", "Cavalry", {}, [{"Horse": "h", "HorseHarness": "hn"}])
        self.assertAlmostEqual(D.build_mount(world, bare)[0].speed, 0.22 * 47)
        self.assertAlmostEqual(D.build_mount(world, harnessed)[0].speed, 0.22 * 52)

    def test_health_custom_reads_the_monster_and_campaign_the_race_row(self):
        world = D.World(items={}, armour={}, priced={}, monsters={"dwarf": (105.0, 1.0), "cave_troll": (1000.0, 1.0)},
                        race_rows={"cave_troll": {"baseHitPoints": 1000}}, charge_factors={}, stun=(0.1, 0.67))
        dwarf = D.TroopRec("d", "", "erebor", 10, "dwarf", "Infantry", {}, [])
        troll = D.TroopRec("t", "", "mordor", 30, "cave_troll", "Infantry", {}, [])
        self.assertEqual((D.health_of(world, dwarf, CUSTOM), D.health_of(world, dwarf, CAMPAIGN)), (105.0, 100.0))
        self.assertEqual((D.health_of(world, troll, CUSTOM), D.health_of(world, troll, CAMPAIGN)), (1000.0, 1000.0))


def entry(eid, culture, function="line", level=10, strikes=(SWORD,)):
    f = fighter(eid, strikes=list(strikes))
    e = R.Entry(eid, eid, culture, level, "human", "medium", function, f, base=f)
    e.scores = {"melee_dps_medium": 1.0}
    return e


class ReportTests(unittest.TestCase):
    def test_round_robin_is_deterministic_and_rates_the_stronger_higher(self):
        es = [entry("a", "x", strikes=[E.Strike("swing", "Cut", 80.0, 1.0)]), entry("b", "y"), entry("c", "z")]
        one = R.round_robin([e.fighter for e in es], CUSTOM)
        two = R.round_robin([e.fighter for e in es], CUSTOM)
        self.assertEqual(json.dumps(one, sort_keys=True), json.dumps(two, sort_keys=True))
        self.assertEqual(one["rating"]["a"]["win_share"], 1.0)
        self.assertEqual(one["rating"]["b"]["win_share"], 0.25)

    def test_pairs_skip_one_kingdom_and_clones(self):
        es = [entry("a", "x"), entry("b", "x", strikes=[E.Strike("swing", "Cut", 200.0, 1.0)]), entry("c", "y")]
        rr = {"line": R.round_robin([e.fighter for e in es], CUSTOM)}
        pairs = R.pairs_to_check(es, rr)
        flat = [(p["a"], p["b"]) for kind in pairs.values() for p in kind]
        self.assertNotIn(("a", "b"), flat, "same kingdom")
        self.assertNotIn(("a", "c"), flat, "a clone pair")
        self.assertIn(("b", "c"), flat)

    def test_pair_lines_are_the_duel_step_flags(self):
        pairs = {"a": [{"a": "x1", "b": "y1", "function": "line", "predicted": "x1", "margin": 2.0}]}
        line = R.pair_lines(pairs)[0]
        flags, _ = line.split("  # ")
        known = trial.build_parser().parse_known_args(flags.split())[0]
        self.assertIsNone(trial.duel_problem(known, trial.normalised_steps(known.steps)), "the wrapper takes the printed line")
        self.assertEqual(known.duel, ["x1,30,y1,30,player"])

    def test_level_fit_finds_the_slope(self):
        es = [entry(str(i), "x", level=i) for i in (10, 20, 30)]
        overall = {"10": {"win_share": 0.1}, "20": {"win_share": 0.2}, "30": {"win_share": 0.3}}
        fit = R.level_fit(es, overall)
        self.assertAlmostEqual(fit["slope"], 0.01)
        self.assertTrue(all(abs(r["residual"]) < 1e-9 for r in fit["rows"]))

    def test_renamed_vanilla_cultures_have_kingdom_names(self):
        self.assertEqual([R.kingdom_name(c) for c in ("vlandia", "empire", "battania", "gondor")],
                         ["Rohan", "Dunland", "Khand", "Gondor"])

    def test_html_is_self_contained(self):
        doc = {"meta": {"troops_rated": 0, "troops_with_role": 0, "mode": "custom", "moduledata": "x", "specialty_tiers": {},
                        "assassins_listed": 0, "has_specialties": False, "reference_armour": {}, "unpriced_items": {}},
               "troops": [], "min_max": [], "min_max_by_tier": [], "kingdom_best": [],
               "level": {"rows": [], "slope": 0, "intercept": 0}, "kingdom_rank": [], "specialty_effect": [],
               "tier_effect_by_opponent": [{"function": "spear", "tier": "rare", "opponent": "shock_cavalry",
                                            "troops": 2, "mean_log2_with": 0.5, "mean_log2_without": 0.25,
                                            "mean_change": 0.25, "winners_changed": 0.5, "largest": ["s1", "s2"]}],
               "war_machines_and_beasts": [], "factor_change": [], "cross_function": {"ids": [], "rating": {}},
               "pairs_to_check": {}, "pair_lines": [], "unknowns": [{"topic": "AI skill", "text": "native"}],
               "assumptions": [{"name": n, "value": v, "why": w} for n, v, w in C.ASSUMPTIONS]}
        page = H.render(doc)
        for banned in ("http://", "https://", "<script src", "<link", "@import", "url("):
            self.assertNotIn(banned, page)
        self.assertIn("What this calculator does not know", page)
        self.assertIn("prefers-color-scheme:dark", page)
        self.assertEqual(page.count(H.DESIGN_ONLY_NOTE), 3,
                         "the specialty table, the tier by opponent table and the war machine table say it")
        self.assertIn("UNVERIFIED", H.DESIGN_ONLY_NOTE)
        self.assertIn("What a tier changes against each kind of opponent", page)
        self.assertIn('<table class="t" id="t_tiervs">', page)
        self.assertIn('href="#tiervs"', page)
        self.assertIn(">s1, s2</td>", page)
        self.assertLess(page.index('id="specialty"'), page.index('id="tiervs"'))
        self.assertLess(page.index('id="tiervs"'), page.index('id="machines"'))

    def test_attack_choice_unknown_names_the_kill_time_rule(self):
        text = dict(R.UNKNOWNS)["Attack choice"]
        self.assertIn("kills", text)
        self.assertNotIn("most damage a second", text)

    def test_html_states_how_the_reference_armour_is_taken(self):
        doc = {"meta": {"troops_rated": 0, "troops_with_role": 0, "mode": "custom", "moduledata": "x", "specialty_tiers": {},
                        "assassins_listed": 0, "reference_armour": {"light": {"head": 1, "body": 2, "arm": 3, "leg": 4}},
                        "unpriced_items": {}}}
        intro = H._intro(doc)
        self.assertIn("REFERENCE_PERCENTILES", intro)
        self.assertNotIn("median of each weight", intro)

    def test_weight_group_median_is_taken_by_rating_not_by_id(self):
        es = [entry(i, "x") for i in ("a", "b", "c")]
        ratings = {"a": {"win_share": 0.1}, "b": {"win_share": 0.9}, "c": {"win_share": 0.5}}
        self.assertEqual(TD.median_troop(es, ratings).id, "c")
        ratings = {"a": {"win_share": 0.5}, "b": {"win_share": 0.9}, "c": {"win_share": 0.1}}
        self.assertEqual(TD.median_troop(es, ratings).id, "a")

    def test_factor_groups_take_a_weights_median_by_the_overall_rating(self):
        es = [entry(i, "x") for i in ("a", "b", "c")]
        for e, share in zip(es, (0.5, 0.9, 0.1)):
            e.rating = {"overall": {"win_share": share}}
        function_rr = {"line": {"rating": {"a": {"win_share": 0.1}, "b": {"win_share": 0.9}, "c": {"win_share": 0.5}}}}
        medians = {(kind, name): m.id for name, _, kind, m in TD.factor_groups(es, function_rr)}
        self.assertEqual(medians, {("function", "line"): "c", ("weight", "medium"): "a"})

    def test_every_assumption_is_named_once(self):
        names = [n for n, _, _ in C.ASSUMPTIONS]
        self.assertEqual(len(names), len(set(names)))
        for name in names:
            self.assertEqual(getattr(C, name), dict((n, v) for n, v, _ in C.ASSUMPTIONS)[name])


RIDER_MOUNT = E.Mount(1.0, 0.0, 10.0, 0.0)


def tier_entry(eid, function, fighter_, base=None, function_tier="", weight_tier="", assassin=False):
    e = R.Entry(eid, eid, "x", 10, "human", "medium", function, fighter_, base=base or fighter_,
                function_tier=function_tier, weight_tier=weight_tier, assassin=assassin)
    e.scores = {"melee_dps_medium": 1.0}
    return e


def spear_fixture():
    """A spear troop whose rare tier lifts its bonus against riders from 30 to 45 percent, and a panel of
    one rider (a 1 hp horse) and one spear troop. Against the rider the first blow is 0.7 of the body damage
    (the horse takes the rest and dies), then whole blows: at 1.3 x 40.8 = 53.04 a blow that is 3 blows, at
    1.45 x 40.8 = 59.16 it is 2. The spear panel troop is on foot, so the bonus never acts on him."""
    tiered = tier_entry("s", "spear", fighter("s", strikes=[SWORD], traits={"bonusVs": {"mountedPercent": 45}}),
                        base=fighter("s", strikes=[SWORD], traits={"bonusVs": {"mountedPercent": 30}}),
                        function_tier="rare")
    rider = tier_entry("r", "shock_cavalry", fighter("r", strikes=[SWORD], mount=RIDER_MOUNT, mounted=1.0))
    spear = tier_entry("p", "spear", fighter("p", strikes=[SWORD]))
    return tiered, [rider, spear]


def tier_rows(entries, panel):
    with_panel = {e.id: R.panel_duels(e.fighter, panel, CUSTOM, e.id) for e in entries}
    without_panel = TD.panel_without(entries, panel, CUSTOM, with_panel)
    return R.tier_effect_by_opponent(entries, with_panel, without_panel), with_panel, without_panel


class TierEffectByOpponentTests(unittest.TestCase):
    def test_a_spear_tier_changes_the_duel_against_a_rider_and_not_against_a_spear_troop(self):
        tiered, panel = spear_fixture()
        rows, _, _ = tier_rows([tiered] + panel, panel)
        by_opp = {(r["function"], r["tier"], r["opponent"]): r for r in rows}
        self.assertEqual(set(by_opp), {("spear", "rare", "shock_cavalry"), ("spear", "rare", "spear")})
        rider = by_opp[("spear", "rare", "shock_cavalry")]
        self.assertEqual(rider["troops"], 1)
        self.assertGreater(rider["mean_change"], 0.0)
        self.assertAlmostEqual(rider["mean_change"], rider["mean_log2_with"] - rider["mean_log2_without"], places=3)
        self.assertEqual(rider["largest"], ["s"])
        foot = by_opp[("spear", "rare", "spear")]
        self.assertEqual((foot["mean_change"], foot["winners_changed"], foot["largest"]), (0.0, 0.0, []))

    def test_the_kill_time_against_the_rider_falls_from_three_blows_to_two(self):
        tiered, panel = spear_fixture()
        rider = panel[0].fighter
        self.assertAlmostEqual(F.expected_kill_time(tiered.base, rider, CUSTOM), 3.0)
        self.assertAlmostEqual(F.expected_kill_time(tiered.fighter, rider, CUSTOM), 2.0)

    def test_the_margin_sign_is_above_zero_when_the_troop_wins(self):
        strong = tier_entry("w", "line", fighter("w", strikes=[SWORD], traits={"might": {"meleePercent": 50}}),
                            base=fighter("w", strikes=[SWORD]), function_tier="legendary")
        mirror = tier_entry("m", "line", fighter("m", strikes=[SWORD]))
        rows, with_panel, _ = tier_rows([strong, mirror], [mirror])
        self.assertEqual(len(rows), 1)
        row = rows[0]
        self.assertGreater(row["mean_log2_with"], 0.0, "the tiered troop kills faster: a positive log2 margin")
        self.assertEqual(row["mean_log2_without"], 0.0, "without the tier it is a mirror match")
        self.assertEqual(row["winners_changed"], 1.0, "a draw became a win")
        self.assertEqual(with_panel["w"][0][2], 1.0)

    def test_a_troop_with_no_tier_and_no_mark_gives_no_row(self):
        plain = tier_entry("u", "spear", fighter("u", strikes=[SWORD], traits={"bonusVs": {"mountedPercent": 30}}))
        _, panel = spear_fixture()
        rows, _, without_panel = tier_rows([plain] + panel, panel)
        self.assertEqual(rows, [])
        self.assertEqual(without_panel, {})

    def test_the_without_fighter_is_the_one_function_without_uses(self):
        tiered, panel = spear_fixture()
        entries = [tiered] + panel
        real = F.duel
        seen = {"rr": [], "panel": []}

        def recorder(bucket):
            def wrapped(a, b, mode):
                seen[bucket] += [x for x in (a, b) if x.id == "s"]
                return real(a, b, mode)
            return wrapped
        with mock.patch.object(F, "duel", side_effect=recorder("rr")):
            TD.function_round_robins(entries, CUSTOM, base=True)
        with_panel = {e.id: R.panel_duels(e.fighter, panel, CUSTOM, e.id) for e in entries}
        with mock.patch.object(F, "duel", side_effect=recorder("panel")):
            TD.panel_without(entries, panel, CUSTOM, with_panel)
        for bucket in ("rr", "panel"):
            self.assertTrue(seen[bucket], bucket)
            self.assertTrue(all(x is tiered.base for x in seen[bucket]), bucket)
            self.assertTrue(all(x is TD.without_fighter(tiered) for x in seen[bucket]), bucket)

    def test_a_tiered_troop_whose_traits_do_not_change_reuses_the_with_duels(self):
        same = fighter("s", strikes=[SWORD])
        tiered = tier_entry("s", "spear", same, base=same, function_tier="rare")
        _, panel = spear_fixture()
        entries = [tiered] + panel
        with_panel = {e.id: R.panel_duels(e.fighter, panel, CUSTOM, e.id) for e in entries}
        with mock.patch.object(F, "duel", side_effect=AssertionError("no new duel")):
            without_panel = TD.panel_without(entries, panel, CUSTOM, with_panel)
        self.assertIs(without_panel["s"], with_panel["s"])

    def test_a_panel_troop_does_not_duel_itself(self):
        tiered, panel = spear_fixture()
        tiered_panel = tier_entry("p", "spear", fighter("p", strikes=[SWORD], traits={"might": {"meleePercent": 20}}),
                                  base=panel[1].fighter, function_tier="legendary")
        panel = [panel[0], tiered_panel]
        rows, _, _ = tier_rows([tiered_panel, panel[0]], panel)
        self.assertEqual([(r["function"], r["opponent"]) for r in rows], [("spear", "shock_cavalry")])

    def test_rows_are_deterministic(self):
        tiered, panel = spear_fixture()
        other = tier_entry("t", "spear", fighter("t", strikes=[SWORD], traits={"bonusVs": {"mountedPercent": 60}}),
                           base=fighter("t", strikes=[SWORD]), weight_tier="legendary")
        one = tier_rows([other, tiered] + panel, panel)[0]
        two = tier_rows([tiered, other] + panel, panel)[0]
        self.assertEqual(json.dumps(one, sort_keys=True), json.dumps(two, sort_keys=True))
        rider = [r for r in one if r["opponent"] == "shock_cavalry"]
        self.assertEqual([(r["tier"], r["largest"]) for r in rider], [("rare", ["s"]), ("legendary", ["t"])])

    def test_the_largest_change_lists_at_most_the_top_troops_by_size(self):
        # Against the bare 100 hp spear troop a sword blow is 40.8, three blows; might 10% still needs three
        # (no change), 40% and 100% need two (log2 1.5), 200% and 300% one (log2 3). Ties go by id.
        self.assertEqual(C.TIER_EFFECT_TOP_TROOPS, 3)
        _, panel = spear_fixture()
        tiered = [tier_entry(f"s{pct}", "spear",
                             fighter(f"s{pct}", strikes=[SWORD], traits={"might": {"meleePercent": pct}}),
                             base=fighter(f"s{pct}", strikes=[SWORD]), function_tier="rare")
                  for pct in (10, 40, 100, 200, 300)]
        rows, _, _ = tier_rows(tiered + panel, panel)
        foot = [r for r in rows if r["opponent"] == "spear"][0]
        self.assertEqual(foot["troops"], 5)
        self.assertEqual(foot["largest"], ["s200", "s300", "s100"])
        self.assertAlmostEqual(foot["mean_change"], round((2 * math.log2(1.5) + 2 * math.log2(3)) / 5, 4), places=4)

    def test_the_tier_label(self):
        f = fighter("a")
        self.assertEqual(R.tier_label(tier_entry("a", "line", f, function_tier="rare")), "rare")
        self.assertEqual(R.tier_label(tier_entry("a", "line", f, function_tier="rare", weight_tier="legendary")),
                         "legendary")
        self.assertEqual(R.tier_label(tier_entry("a", "line", f, function_tier="legendary", assassin=True)), "assassin")
        self.assertEqual(R.tier_label(tier_entry("a", "line", f, assassin=True)), "assassin")

    def test_specialty_effect_carries_the_overall_win_share_with_and_without(self):
        tiered, panel = spear_fixture()
        rr = {"spear": {"rating": {"s": {"win_share": 0.6, "mean_margin": 1.2}}}}
        rows = R.specialty_effect([tiered], rr, rr, {"s": {"win_share": 0.75}}, {"s": {"win_share": 0.5}})
        self.assertEqual((rows[0]["overall_with"], rows[0]["overall_without"]), (0.75, 0.5))

    def test_panel_rating_is_the_win_share_and_the_mean_margin(self):
        tiered, panel = spear_fixture()
        duels = R.panel_duels(tiered.fighter, panel, CUSTOM, tiered.id)
        rating = R.panel_rating(duels)
        self.assertEqual(rating["win_share"], round(sum(s for _, _, s in duels) / 2, 4))
        self.assertEqual(rating["mean_margin"], round(2 ** (sum(lg for _, lg, _ in duels) / 2), 3))
        self.assertEqual(R.panel_rating([]), {"win_share": 0.5, "mean_margin": 1.0})


class AssassinRangedRowTests(unittest.TestCase):
    """TroopRoleResolver.AddMark (the roles-ranged tree): the mark's row for every listed troop, its ranged row only for a
    function that shoots, both at the culture's assassin tier factor, and both before the race row."""

    def test_a_shooting_assassin_takes_the_ranged_row_at_the_assassin_tier(self):
        traits = TR.resolve(roles(), "x_bow", "roh", None).traits
        self.assertAlmostEqual(traits["might"]["missilePercent"], 15 * 1.5 + 15 * 1.5)
        self.assertAlmostEqual(traits["marksman"]["reloadPercent"], 10 * 1.5)

    def test_every_shooting_function_takes_the_ranged_row(self):
        for function in ("bowman", "crossbowman", "horse_archer", "skirmisher"):
            data = roles()
            data.troops["x_bow"] = {"weight": "medium", "function": function}
            self.assertAlmostEqual(TR.resolve(data, "x_bow", None, None).traits["marksman"]["reloadPercent"], 10.0, msg=function)

    def test_a_shock_assassin_does_not_take_the_ranged_row(self):
        traits = TR.resolve(roles(), "x_rider", "roh", None).traits
        self.assertNotIn("marksman", traits)
        self.assertAlmostEqual(traits["might"]["missilePercent"], 15 * 1.5)

    def test_data_without_a_ranged_row_gives_the_mark_alone(self):
        data = roles()
        del data.hand["assassins"]["rangedTraits"]
        traits = TR.resolve(data, "x_bow", "roh", None).traits
        self.assertNotIn("marksman", traits)
        self.assertAlmostEqual(traits["might"]["missilePercent"], 15 * 1.5)

    def test_the_race_row_is_added_after_the_mark_so_its_speeds_win(self):
        data = roles(races={"warg": {"chargeImpact": {"minSpeed": 1.0, "fullSpeed": 2.0, "damagePercent": 0}}})
        data.hand["assassins"]["traits"]["chargeImpact"] = {"minSpeed": 7.0, "fullSpeed": 9.0, "damagePercent": 10}
        charge = TR.resolve(data, "x_bow", None, "warg").traits["chargeImpact"]
        self.assertEqual((charge["minSpeed"], charge["fullSpeed"]), (1.0, 2.0))
        self.assertAlmostEqual(charge["damagePercent"], 10.0)


class TraitBoundsTests(unittest.TestCase):
    """TroopTraitsBuilder.Build holds the merged might, resist, marksman, ram and mount weakness values inside the bounds of
    TraitValidator and MarksmanMath, after the override."""

    def test_a_value_past_a_bound_is_held_at_the_bound(self):
        data = roles(overrides={"x_shock": {"traits": {
            "might": {"meleePercent": 500, "missilePercent": -95}, "resist": {"cutPercent": 200, "piercePercent": -400, "fearPercent": 400},
            "marksman": {"reloadPercent": -80, "accuracyPercent": 95, "rangePercent": 60}, "ramCharge": {"damagePercent": 900},
            "mountWeakness": {"missilePercent": -5}}}})
        t = TR.resolve(data, "x_shock", None, None).traits
        self.assertEqual((t["might"]["meleePercent"], t["might"]["missilePercent"]), (300.0, -90.0))
        self.assertEqual((t["resist"]["cutPercent"], t["resist"]["piercePercent"], t["resist"]["fearPercent"]), (90.0, -300.0, 75.0))
        self.assertEqual((t["marksman"]["reloadPercent"], t["marksman"]["accuracyPercent"]), (-50.0, 90.0))
        self.assertEqual(t["marksman"]["rangePercent"], 50.0)
        data.hand["overrides"]["x_shock"]["traits"]["marksman"]["rangePercent"] = -5
        self.assertEqual(TR.resolve(data, "x_shock", None, None).traits["marksman"]["rangePercent"], 0.0, "a bonus is never below zero")
        self.assertEqual((t["ramCharge"]["damagePercent"], t["mountWeakness"]["missilePercent"]), (500.0, 0.0))

    def test_a_value_inside_the_bounds_is_kept(self):
        data = roles(overrides={"x_shock": {"traits": {"might": {"meleePercent": 10}, "resist": {"cutPercent": -20}}}})
        t = TR.resolve(data, "x_shock", None, None).traits
        self.assertEqual((t["might"]["meleePercent"], t["resist"]["cutPercent"]), (10, -20))

    def test_every_function_variant_adds_after_culture_scaling_caps_at_75_and_skips_beast(self):
        hand = {
            "specialtyTiers": {"legendary": 1.5},
            "functions": {
                "shieldbearer": {"variants": {"elite": {"resist": {"fearPercent": 25}}}},
                "beast": {"resist": {"fearPercent": 50}},
            },
            "everyFunction": {"variants": {"steadfast": {"resist": {"fearPercent": 25}}, "unshaken": {"resist": {"fearPercent": 50}}}},
            "cultures": {"c": {"specialties": {"shieldbearer": "legendary"}}},
        }
        troops = {
            "t7": {"weight": "heavy", "function": "shieldbearer", "variants": ["elite", "steadfast"]},
            "t9": {"weight": "heavy", "function": "shieldbearer", "variants": ["elite", "unshaken"]},
            "b9": {"weight": "extra_heavy", "function": "beast", "variants": ["unshaken"]},
        }
        data = TR.RolesData(hand=hand, troops=troops)
        self.assertAlmostEqual(TR.resolve(data, "t7", "c", None).traits["resist"]["fearPercent"], 62.5)
        self.assertAlmostEqual(TR.resolve(data, "t9", "c", None).traits["resist"]["fearPercent"], 75.0)
        self.assertAlmostEqual(TR.resolve(data, "b9", "c", None).traits["resist"]["fearPercent"], 50.0)


class WarMachineGateTests(unittest.TestCase):
    """TroopRoleService.RamDamage and MountWeaknessPercent (the roles-ranged tree): only a war machine's mount rams or is weak to
    missiles, and a charge blocked with a shield takes no ram (TroopRoleHooks.RamCharge)."""

    RAM = {"ramCharge": {"damagePercent": 100}}

    def test_war_machine_mounts_are_the_machinery_rows_of_mount_roles_without_the_item_prefix(self):
        data = roles(classifier={"mountRoles": {"_note": "x", "Item.chariot_a": {"function": "machinery"},
                                                "ram_b": {"function": "machinery"}, "warg": {"function": "beast"},
                                                "bad": "machinery"}})
        self.assertEqual(data.war_machine_mounts, frozenset({"chariot_a", "ram_b"}))

    def test_data_with_no_mount_roles_has_no_war_machine_mount(self):
        self.assertEqual(roles().war_machine_mounts, frozenset())
        self.assertEqual(roles(classifier={"mountRoles": None}).war_machine_mounts, frozenset())

    def test_a_blocked_melee_blow_of_a_shield_breaker_hits_the_shield_harder_and_a_missile_does_not(self):
        mode, cut = E.MODES["custom"], E.Strike("swing", "Cut", 20.0, 1.0)
        vic = fighter("v", shield=100.0)
        lo = vic.loadouts[0]
        brk, plain = fighter("a", traits={"shieldBreak": {"damagePercent": 40}}), fighter("b")
        self.assertEqual(F._blow(plain, cut, 20.0, vic, lo, mode).shield, 7.0)
        self.assertEqual(F._blow(brk, cut, 20.0, vic, lo, mode).shield, 10.0, "the whole part is taken once, after the factor: 7.45 x 1.4")
        self.assertEqual(F._blow(brk, cut, 20.0, vic, lo, mode, traits={}).shield, 7.0, "the traits argument stands for the attacker's")
        arrow = E.Strike("missile", "Pierce", 100.0, 1.0, "Arrow")
        self.assertEqual(F._blow(brk, arrow, 100.0, vic, lo, mode).shield, F._blow(plain, arrow, 100.0, vic, lo, mode).shield)

    def test_a_shield_break_multiplies_a_melee_blow_on_a_shield_and_no_missile(self):
        traits = {"shieldBreak": {"damagePercent": 40}}
        self.assertAlmostEqual(E.shield_break_factor(traits, missile=False), 1.4)
        self.assertEqual(E.shield_break_factor(traits, missile=True), 1.0)
        self.assertEqual(E.shield_break_factor({}, missile=False), 1.0)
        self.assertEqual(E.shield_break_factor({"shieldBreak": {"damagePercent": 0}}, missile=False), 1.0)
        self.assertEqual(E.shield_break_factor({"shieldBreak": None}, missile=False), 1.0)

    def test_the_ram_needs_a_war_machine_mount(self):
        self.assertEqual(E.ram_factor(self.RAM, E.Mount(200.0, 0.0, 10.0, 20.0), shield_up=False), 1.0)
        self.assertEqual(E.ram_factor(self.RAM, E.Mount(200.0, 0.0, 10.0, 20.0, war_machine=1.0), shield_up=False), 2.0)
        self.assertEqual(E.ram_factor(self.RAM, E.Mount(200.0, 0.0, 10.0, 20.0, war_machine=0.5), shield_up=False), 1.5)

    def test_a_charge_blocked_with_a_shield_takes_no_ram(self):
        got = E.ram_factor(self.RAM, E.Mount(200.0, 0.0, 10.0, 20.0, war_machine=1.0), shield_up=True)
        self.assertAlmostEqual(got, 1.0 + 1.0 * (1.0 - C.SHIELD_BLOCK_SHARE))

    def test_a_ram_on_a_plain_horse_adds_nothing_to_the_charge(self):
        ref = {r: 0.0 for r in E.REGIONS}
        plain = fighter("a", strikes=[SWORD], mount=E.Mount(200.0, 0.0, 10.0, 20.0), mounted=1.0)
        ram = fighter("r", strikes=[SWORD], mount=E.Mount(200.0, 0.0, 10.0, 20.0), mounted=1.0, traits=dict(self.RAM))
        self.assertEqual(F.charge_damage(ram, ref, CUSTOM), F.charge_damage(plain, ref, CUSTOM))

    def test_mount_weakness_needs_the_victims_war_machine_mount(self):
        arrow = E.Strike("missile", "Pierce", 50.0, 2.0, "Arrow")
        att = fighter("a")
        weak = {"mountWeakness": {"missilePercent": 100}}
        horse = fighter("v", traits=weak, mount=E.Mount(200.0, 0.0, 10.0, 0.0), mounted=1.0)
        chariot = fighter("c", traits=weak, mount=E.Mount(200.0, 0.0, 10.0, 0.0, war_machine=1.0), mounted=1.0)
        bare = fighter("n", mount=E.Mount(200.0, 0.0, 10.0, 0.0, war_machine=1.0), mounted=1.0)
        self.assertEqual(E.mount_damage(arrow, 50.0, att, horse), E.mount_damage(arrow, 50.0, att, bare))
        self.assertGreater(E.mount_damage(arrow, 50.0, att, chariot), 1.9 * E.mount_damage(arrow, 50.0, att, bare))

    def test_build_mount_takes_the_war_machine_share_from_the_mount_item(self):
        horse = {"monster": "Monster.horse", "speed": "45", "charge_damage": "20"}
        world = D.World(items={"h": D.ItemRec("h", "Horse", 0.0, horse=horse), "ch": D.ItemRec("ch", "Horse", 0.0, horse=horse)},
                        armour={}, priced={}, monsters={"horse": (200.0, 1.0)}, race_rows={}, charge_factors={},
                        stun=(0.1, 0.67), war_machine_mounts=frozenset({"ch"}))
        troop = D.TroopRec("r", "", "x", 20, "human", "Cavalry", {}, [{"Horse": "ch"}, {"Horse": "h"}])
        self.assertEqual(D.build_mount(world, troop)[0].war_machine, 0.5)


class MountedPenaltyTests(unittest.TestCase):
    """A rider's weapon penalty in both models: CustomBattleAgentStatCalculateModel.SetMountedWeaponPenaltiesOnAgent (:416-437)
    and SandboxAgentStatCalculateModel.SetMountedPenaltiesOnAgent (:1250-1275, the MountedWeaponSpeedPenalty skill effect)."""

    SWORD_ITEM = D.ItemRec("s", "OneHandedWeapon", 1.2, ({"weapon_class": "OneHandedSword", "weapon_length": "90",
                                                         "swing_damage": "30", "speed_rating": "90", "item_usage": "onehanded",
                                                         "flags": frozenset()},))
    BOW = D.ItemRec("bow", "Bow", 1.0, ({"weapon_class": "Bow", "thrust_damage": "10", "speed_rating": "90", "accuracy": "90",
                                         "missile_speed": "60", "flags": frozenset()},))
    ARROWS = D.ItemRec("q", "Arrows", 0.1, ({"weapon_class": "Arrow", "thrust_damage": "5", "stack_amount": "20",
                                             "flags": frozenset()},))

    def loadout(self, riding, mode=CUSTOM):
        world = D.World(items={"s": self.SWORD_ITEM, "bow": self.BOW, "q": self.ARROWS}, armour={}, priced={}, monsters={},
                        race_rows={}, charge_factors={}, stun=(0.1, 0.67))
        troop = D.TroopRec("r", "", "x", 20, "human", "Cavalry", {"Riding": riding},
                           [{"Item0": "s", "Item1": "bow", "Item2": "q", "Horse": "h"}])
        return D.build_loadouts(world, troop, {}, mode, 10.0)[0]

    def test_the_speed_penalty_is_three_tenths_less_three_thousandths_a_riding_point_never_below_zero(self):
        self.assertAlmostEqual(E.mounted_speed_penalty(0), 0.3)
        self.assertAlmostEqual(E.mounted_speed_penalty(60), 0.12)
        self.assertEqual(E.mounted_speed_penalty(100), 0.0)
        self.assertEqual(E.mounted_speed_penalty(250), 0.0)

    def test_the_inaccuracy_factor_is_the_modes(self):
        self.assertAlmostEqual(E.mounted_inaccuracy_factor(CUSTOM, 0), 16.0)
        self.assertAlmostEqual(E.mounted_inaccuracy_factor(CUSTOM, 60), 7.0)
        self.assertAlmostEqual(E.mounted_inaccuracy_factor(CAMPAIGN, 60), 3.0)
        self.assertEqual((E.mounted_inaccuracy_factor(CUSTOM, 100), E.mounted_inaccuracy_factor(CAMPAIGN, 100)), (1.0, 1.0))

    def test_saddle_blows_and_a_mounted_shot_take_the_riding_penalty(self):
        lo = self.loadout(60)
        self.assertAlmostEqual(lo.saddle[0].cycle, lo.foot[0].cycle / 0.88)
        self.assertAlmostEqual(lo.contact[0].cycle, lo.foot[0].cycle / 0.88)
        self.assertAlmostEqual(lo.saddle_missile.strike.cycle, lo.missile.strike.cycle / 0.88)
        self.assertAlmostEqual(lo.saddle_missile.spread, lo.missile.spread * 7.0)
        self.assertAlmostEqual(self.loadout(60, CAMPAIGN).saddle_missile.spread, self.loadout(60, CAMPAIGN).missile.spread * 3.0)

    def test_a_rider_with_riding_100_takes_no_penalty(self):
        lo = self.loadout(100)
        self.assertAlmostEqual(lo.saddle[0].cycle, lo.foot[0].cycle)
        self.assertEqual(lo.saddle_missile, lo.missile)

    def test_a_mounted_attacker_shoots_with_his_saddle_missile(self):
        shot = E.Missile(E.Strike("missile", "Pierce", 80.0, 1.0, "Arrow"), 30, 0.0, "Bow", 60.0)
        slow = E.Missile(E.Strike("missile", "Pierce", 80.0, 2.0, "Arrow"), 30, 0.0, "Bow", 60.0)
        archer = E.Fighter("a", "horse_archer", 100.0, dict(NO_ARMOUR), (E.Loadout(1.0, missile=shot, saddle_missile=slow),))
        vic = fighter("v", strikes=[SWORD])
        lo = archer.loadouts[0]
        foot = F.kill_time(archer, lo, False, vic, vic.loadouts[0], False, False, CUSTOM)
        saddle = F.kill_time(archer, lo, True, vic, vic.loadouts[0], False, False, CUSTOM)
        self.assertAlmostEqual(saddle, 2 * foot)


class ReviewFixTests(unittest.TestCase):
    """The smaller fixes of the tier 1 review: thrown stacks, monsters across files, an empty kit, the ward without a shield, the
    shot count, the report's edges and labels."""

    @staticmethod
    def thrown(iid, cls, stack):
        return D.ItemRec(iid, "Thrown", 2.0, ({"weapon_class": cls, "thrust_damage": "30", "speed_rating": "90", "accuracy": "92",
                                               "missile_speed": "25", "stack_amount": str(stack), "flags": frozenset()},))

    @staticmethod
    def world(items):
        return D.World(items=items, armour={}, priced={}, monsters={}, race_rows={}, charge_factors={}, stun=(0.1, 0.67))

    def test_two_stacks_of_one_thrown_weapon_are_summed(self):
        items = {"j1": self.thrown("j1", "Javelin", 3), "j2": self.thrown("j2", "Javelin", 2), "ax": self.thrown("ax", "ThrowingAxe", 4)}
        missile = D._missile(self.world(items), {"Item0": "j1", "Item1": "j2", "Item2": "ax"}, {}, {}, CUSTOM)
        self.assertEqual((missile.shots, missile.strike.weapon_class), (5, "Javelin"))

    def test_a_launcher_with_no_ammunition_leaves_the_thrown_weapon(self):
        items = {"bow": MountedPenaltyTests.BOW, "j1": self.thrown("j1", "Javelin", 3)}
        missile = D._missile(self.world(items), {"Item0": "bow", "Item1": "j1"}, {}, {}, CUSTOM)
        self.assertEqual((missile.launcher, missile.shots), ("Thrown", 3))

    def test_a_troop_with_no_battle_set_has_one_empty_loadout_and_never_kills(self):
        troop = D.TroopRec("t", "", "x", 1, "human", "Infantry", {}, [])
        loadouts = D.build_loadouts(self.world({}), troop, {}, CUSTOM, 0.0)
        self.assertEqual(loadouts, (E.Loadout(1.0),))
        empty = E.Fighter("t", "line", 100.0, dict(NO_ARMOUR), loadouts)
        self.assertEqual(F.expected_kill_time(empty, fighter("v", strikes=[SWORD]), CUSTOM), C.DUEL_TIME_CAP)

    def test_load_monsters_inherits_across_module_files_and_survives_a_loop(self):
        first = ("<Monsters><Monster id=\"elk\" base_monster=\"Monster.horse\" hit_points=\"250\"/>"
                 "<Monster id=\"x\" base_monster=\"y\"/><Monster id=\"y\" base_monster=\"x\" hit_points=\"5\"/></Monsters>")
        second = "<Monsters><Monster id=\"horse\" hit_points=\"200\" absorbed_damage_ratio=\"0.9\"/><Monster id=\"elk\" hit_points=\"1\"/></Monsters>"
        with tempfile.TemporaryDirectory() as tmp:
            for module, xml in (("A", first), ("B", second)):
                (Path(tmp) / module / "ModuleData").mkdir(parents=True)
                (Path(tmp) / module / "ModuleData" / "monsters.xml").write_text(xml, encoding="utf-8")
            monsters = D.load_monsters(tmp)
        self.assertEqual(monsters["elk"], (250.0, 0.9), "the first definition wins, and its base is read from a later file")
        self.assertEqual((monsters["x"], monsters["y"]), ((5.0, 1.0), (5.0, 1.0)))

    def test_missile_ward_stops_when_the_shield_is_gone(self):
        pools = F._Pools(100.0, 0.0, 0.0)
        self.assertEqual(F._step(pools, F._Blow(34.0, 0.0, 0.0, 0.5, ward=0.5), 100), 3)

    def test_the_shots_in_a_phase_keep_a_whole_shot_that_float_error_would_drop(self):
        self.assertEqual(F.shots_in(60.0 / 4.5, 1.0256410256410258), 13)

    def test_an_archer_keeps_the_last_whole_shot_of_the_approach(self):
        # A man on foot closes 60 m in 60 / 4.5 s: that is exactly 13 shots of this cycle, and the 13th kills him.
        cycle = C.ENGAGE_RANGE_M / C.FOOT_RUN_SPEED / 13
        missile = E.Missile(E.Strike("missile", "Pierce", 80.0, cycle, "Arrow"), 13, 0.0, "Bow", 60.0)
        archer = fighter("a", missile=missile)
        probe = fighter("b", strikes=[SWORD])
        strike, mag = F._missile_strike(missile, C.ENGAGE_RANGE_M / 2.0)
        blow = F._blow(archer, strike, mag, probe, probe.loadouts[0], CUSTOM, victim_mounted=False,
                       hit=E.hit_chance(0.0, C.ENGAGE_RANGE_M / 2.0))
        runner = fighter("b", health=blow.flesh * blow.hit * 12.5, strikes=[SWORD])
        got = F.kill_time(archer, archer.loadouts[0], False, runner, runner.loadouts[0], False, False, CUSTOM)
        self.assertAlmostEqual(got, 13 * cycle)

    def test_two_archers_spend_every_shot_of_the_quiver_at_range(self):
        # 3 x 0.35 is 1.05 s, but (3 x 0.35) / 0.35 is 2.9999999999999996: a floor would keep 2 shots for the range.
        missile = E.Missile(E.Strike("missile", "Pierce", 80.0, 0.35, "Arrow"), 3, 0.0, "Bow", 60.0)
        archer = fighter("a", missile=missile)
        other = fighter("b", strikes=[SWORD], missile=missile)
        got = F.kill_time(archer, archer.loadouts[0], False, other, other.loadouts[0], False, True, CUSTOM)
        self.assertAlmostEqual(got, 3 * 0.35)

    def test_level_fit_of_no_troop_is_flat_and_empty(self):
        self.assertEqual(R.level_fit([], {}), {"slope": 0.0, "intercept": 0.0, "rows": []})

    def test_the_level_table_lists_each_troop_once(self):
        few = {"rows": [{"id": str(i)} for i in range(50)]}
        self.assertEqual([r["id"] for r in H.level_rows(few)], [str(i) for i in range(50)])
        many = {"rows": [{"id": str(i)} for i in range(100)]}
        self.assertEqual([r["id"] for r in H.level_rows(many)], [str(i) for i in range(40)] + [str(i) for i in range(60, 100)])

    def test_a_never_cell_sorts_after_every_number(self):
        self.assertIn('data-v="Infinity"', H._cell(None))
        self.assertIn("fa===fc?0:fa-fc", H.SCRIPT)

    def test_the_attack_share_is_the_share_the_kill_time_shortens(self):
        self.assertAlmostEqual(TD.shorter_by(10.0, 8.0), 0.2)
        self.assertEqual(TD.shorter_by(0.0, 8.0), 0.0)

    def test_the_rare_factor_falls_back_to_a_named_assumption(self):
        self.assertEqual(C.RARE_FACTOR_FALLBACK, dict((n, v) for n, v, _ in C.ASSUMPTIONS)["RARE_FACTOR_FALLBACK"])
        data = roles()
        del data.hand["specialtyTiers"]
        self.assertEqual(TD.rare_factor(data), C.RARE_FACTOR_FALLBACK)
        self.assertEqual(TD.rare_factor(roles(specialtyTiers={"rare": 1.4})), 1.4)

    def test_the_ward_score_is_capped_as_the_duel_caps_it(self):
        e = entry("w", "x")
        e.fighter.traits = {"missileWard": {"chance": 0.9}}
        self.assertEqual(R.scores(e, R.reference_armour([e]), CUSTOM)["ward"], C.MISSILE_WARD_MAX)

    def test_the_cross_function_table_says_its_win_share_is_inside_the_top_sample(self):
        doc = {"meta": {"troops_rated": 0, "troops_with_role": 0, "mode": "custom", "moduledata": "x", "specialty_tiers": {},
                        "assassins_listed": 0, "has_specialties": False, "reference_armour": {}, "unpriced_items": {}},
               "troops": [], "min_max": [], "min_max_by_tier": [], "kingdom_best": [],
               "level": {"rows": [], "slope": 0, "intercept": 0}, "kingdom_rank": [], "specialty_effect": [],
               "tier_effect_by_opponent": [], "war_machines_and_beasts": [], "factor_change": [],
               "cross_function": {"ids": [], "rating": {}}, "pairs_to_check": {}, "pair_lines": [], "unknowns": [],
               "assumptions": []}
        page = H.render(doc)
        cross = page[page.index('id="cross"'):page.index('id="t_cross"')]
        self.assertIn("TOP_PER_FUNCTION", cross)

    def test_the_unpriced_list_says_how_many_more_it_cut(self):
        doc = {"meta": {"troops_rated": 0, "troops_with_role": 0, "mode": "custom", "moduledata": "x", "specialty_tiers": {},
                        "assassins_listed": 0, "reference_armour": {},
                        "unpriced_items": {f"item_{i:02d}": 1 for i in range(25)}}}
        intro = H._intro(doc)
        self.assertIn("item_19 (1)", intro)
        self.assertNotIn("item_20", intro)
        self.assertIn("and 5 more", intro)

    def test_the_unknowns_name_the_shield_flag_and_the_launch_speed(self):
        text = " ".join(x for _, x in R.UNKNOWNS)
        self.assertIn("CanBlockRanged", text)
        self.assertIn("launch speed", text)

    def test_the_unknowns_name_the_whole_blow_count(self):
        self.assertIn("Whole blows", [topic for topic, _ in R.UNKNOWNS])
        self.assertIn("removes no whole blow", dict(R.UNKNOWNS)["Whole blows"])

    def test_the_unknowns_say_a_range_percent_moves_no_opening_range(self):
        self.assertIn("ENGAGE_RANGE_M", dict(R.UNKNOWNS)["Opening range"])
        self.assertIn("changes no number of a duel", dict(R.UNKNOWNS)["Opening range"])


class CliTests(unittest.TestCase):
    def test_missing_install_is_exit_2(self):
        out = io.StringIO()
        with contextlib.redirect_stdout(out):
            code = TD.main(["--game-modules", str(REPO / "no_such_install"), "--out", str(REPO / "no_such_out")])
        self.assertEqual(code, 2)
        self.assertIn("Bannerlord Modules folder not found", out.getvalue())
        self.assertFalse((REPO / "no_such_out").exists())


class RoleKeysOfTheFourTierBuildTests(unittest.TestCase):
    """Plan S7 and brief B1: nine new function keys, the tiers uncommon, rare and legendary, and troops that moved to beast_rider."""

    def test_the_tier_order_is_uncommon_rare_legendary_unique_and_the_old_key_is_gone(self):
        self.assertEqual(TR.TIER_ORDER, ("uncommon", "rare", "legendary", "unique"))

    def test_the_tier_label_takes_the_higher_of_the_three_tiers(self):
        f = fighter("a")
        self.assertEqual(R.tier_label(tier_entry("a", "line", f, function_tier="uncommon")), "uncommon")
        self.assertEqual(R.tier_label(tier_entry("a", "line", f, function_tier="uncommon", weight_tier="rare")), "rare")
        self.assertEqual(R.tier_label(tier_entry("a", "line", f, function_tier="legendary", weight_tier="rare")), "legendary")

    def test_the_top_tier_of_a_resolved_troop_reads_the_uncommon_factor_from_the_data(self):
        data = roles(specialtyTiers={"uncommon": 1.15, "rare": 1.3, "legendary": 1.5},
                     cultures={"u": {"specialties": {"shieldbearer": "uncommon"}}})
        res = TR.resolve(data, "x_elite", "u", None)
        self.assertEqual((res.function_tier, res.top_tier), ("uncommon", "uncommon"))
        self.assertAlmostEqual(res.traits["missileWard"]["chance"], (0.4 + 0.1) * 1.15 + 0.1)

    def test_the_new_shooting_functions_take_the_ranged_row(self):
        for function in ("hybrid_archer", "longbowman", "mounted_skirmisher"):
            data = roles()
            data.troops["x_bow"] = {"weight": "medium", "function": function}
            self.assertAlmostEqual(TR.resolve(data, "x_bow", None, None).traits["marksman"]["reloadPercent"], 10.0, msg=function)

    def test_the_other_new_functions_do_not_take_the_ranged_row(self):
        for function in ("beast_rider", "outrider", "pike", "shieldbearer", "dual_wielder"):
            data = roles()
            data.troops["x_bow"] = {"weight": "medium", "function": function}
            self.assertNotIn("marksman", TR.resolve(data, "x_bow", None, None).traits, msg=function)

    def test_a_beast_rider_mount_row_is_not_a_war_machine_mount(self):
        data = roles(classifier={"mountRoles": {"warg_brown": {"function": "beast_rider"}, "chariot_a": {"function": "machinery"}}})
        self.assertEqual(data.war_machine_mounts, frozenset({"chariot_a"}))

    def test_machines_lists_a_beast_rider_troop_and_not_a_plain_one(self):
        rider, plain = entry("r", "x", function="beast_rider"), entry("p", "x", function="line")
        for e in (rider, plain):
            e.scores = {"charge_medium": 1.0, "melee_dps_medium": 1.0}
            e.rating = {"overall": {"win_share": 0.5}, "function": {"win_share": 0.5}}
        self.assertEqual([r["id"] for r in TD.machines([rider, plain], roles())], ["r"])

    def test_the_beast_flag_is_off_for_a_beast_rider_and_on_for_a_beast(self):
        world = D.World(items={}, armour={}, priced={}, monsters={}, race_rows={}, charge_factors={}, stun=(0.1, 0.67))
        troop = D.TroopRec("t", "", "x", 20, "human", "Cavalry", {}, [])
        for function, expected in (("beast_rider", False), ("beast", True)):
            with self.subTest(function=function):
                built = D.build_fighter(world, troop, TR.Resolved("medium", function, {}), CUSTOM)
                self.assertIs(built.beast, expected)

    def test_the_panel_holds_one_troop_for_each_function_that_has_a_troop(self):
        es = [entry("a", "x", function="line"), entry("b", "x", function="beast_rider"), entry("c", "x", function="longbowman")]
        rr = {e.function: {"rating": {e.id: {"win_share": 0.5, "mean_margin": 1.0}}} for e in es}
        self.assertEqual(sorted(p.function for p in R.panel_of(es, rr)), ["beast_rider", "line", "longbowman"])


class StaminaUnderATierTests(unittest.TestCase):
    """Slice 2 W2: the literals of TroopRoleResolverTests.cs (Resolve_ATierOnALightWeight_ScalesTheStaminaBonusOnly and its
    siblings): a factor scales a stamina value above 1 as 1 + (value - 1) x factor and never one of 1 or below."""

    def stamina(self, weight, function, weights, functions, culture):
        data = roles(weights=weights, functions=functions, cultures={"c": culture})
        data.troops["t"] = {"weight": weight, "function": function}
        return TR.resolve(data, "t", "c", None).traits["stamina"]

    def test_a_tier_on_a_light_weight_scales_the_bonus_only(self):
        s = self.stamina("light", "line", {"light": {"stamina": {"pool": 1.15, "regen": 1.25}}}, {},
                         {"specialties": {"light": "rare"}})
        self.assertAlmostEqual(s["pool"], 1.0 + 0.15 * 1.3)
        self.assertAlmostEqual(s["regen"], 1.0 + 0.25 * 1.3)

    def test_a_tier_on_a_heavy_weight_keeps_the_penalty(self):
        s = self.stamina("heavy", "line", {"heavy": {"stamina": {"pool": 0.9, "regen": 0.9}}}, {},
                         {"specialties": {"heavy": "legendary"}})
        self.assertAlmostEqual(s["pool"], 0.9)
        self.assertAlmostEqual(s["regen"], 0.9)

    def test_no_tier_leaves_the_rows_as_they_are(self):
        s = self.stamina("light", "line", {"light": {"stamina": {"pool": 1.15, "regen": 1.25}}}, {}, {})
        self.assertAlmostEqual(s["pool"], 1.15)
        self.assertAlmostEqual(s["regen"], 1.25)

    def test_a_function_row_is_scaled_by_its_own_functions_factor(self):
        s = self.stamina("medium", "berserker", {"medium": {"stamina": {"pool": 1.0, "regen": 1.0}}},
                         {"berserker": {"stamina": {"pool": 1.2, "regen": 1.0}}}, {"specialties": {"berserker": "legendary"}})
        self.assertAlmostEqual(s["pool"], 1.0 + 0.2 * 1.5)

    def test_a_function_stamina_penalty_is_not_scaled(self):
        s = self.stamina("medium", "berserker", {"medium": {"stamina": {"pool": 1.0, "regen": 1.0}}},
                         {"berserker": {"stamina": {"pool": 0.8, "regen": 1.0}}}, {"specialties": {"berserker": "legendary"}})
        self.assertAlmostEqual(s["pool"], 0.8)

    def test_the_old_culture_scale_and_function_factor_scale_a_bonus_and_never_a_penalty(self):
        s = self.stamina("heavy", "berserker", {"heavy": {"stamina": {"pool": 0.9, "regen": 0.9}}},
                         {"berserker": {"stamina": {"pool": 1.2, "regen": 1.0}}},
                         {"scale": 2.0, "functions": {"berserker": 1.5}})
        self.assertAlmostEqual(s["pool"], 0.9 * (1.0 + 0.2 * 3.0), msg="C# Resolve_CultureScale_MultipliesOnlyStrengthValues")
        self.assertAlmostEqual(s["regen"], 0.9)


class CharioteerTests(unittest.TestCase):
    """Slice 2 W3: a charioteer is a war machine like machinery: its mount rows, its ram, its mount weakness."""

    CHARIOT = {"ramCharge": {"damagePercent": 100}, "mountWeakness": {"missilePercent": 200}}

    def data(self):
        return roles(functions={"charioteer": self.CHARIOT,
                                "machinery": {"ramCharge": {"damagePercent": 100}, "mountWeakness": {"missilePercent": 200}}},
                     cultures={"c": {"specialties": {"charioteer": "rare"}}},
                     classifier={"mountRoles": {"taom_chariot_a": {"function": "charioteer"},
                                                "Item.taom_ram_chariot_a": {"function": "machinery"},
                                                "warg": {"function": "beast_rider"}}})

    def test_the_war_machine_mounts_are_the_charioteer_and_machinery_rows(self):
        self.assertEqual(self.data().war_machine_mounts, frozenset({"taom_chariot_a", "taom_ram_chariot_a"}))

    def test_a_charioteer_takes_the_ram_scaled_and_the_mount_weakness_unscaled(self):
        data = self.data()
        data.troops["x_char"] = {"weight": "medium", "function": "charioteer"}
        traits = TR.resolve(data, "x_char", "c", None).traits
        self.assertAlmostEqual(traits["ramCharge"]["damagePercent"], 130.0)
        self.assertAlmostEqual(traits["mountWeakness"]["missilePercent"], 200.0)

    def test_machinery_reads_its_own_weakness(self):
        data = self.data()
        data.troops["x_ram"] = {"weight": "heavy", "function": "machinery"}
        self.assertAlmostEqual(TR.resolve(data, "x_ram", None, None).traits["mountWeakness"]["missilePercent"], 200.0)

    def test_machines_lists_a_charioteer_with_no_ram_trait_too(self):
        e = entry("c", "x", function="charioteer")
        e.scores = {"charge_medium": 1.0, "melee_dps_medium": 1.0}
        e.rating = {"overall": {"win_share": 0.5}, "function": {"win_share": 0.5}}
        self.assertEqual([r["id"] for r in TD.machines([e], roles())], ["c"])


class UniqueTierTests(unittest.TestCase):
    """#1716: a troop of the uniqueTroops block takes the unique factor for his function and his mark, as the game does; a sibling of the same role keeps the culture's."""

    def data(self, **extra):
        return roles(specialtyTiers={"rare": 1.3, "legendary": 1.5, "unique": 1.75}, uniqueTroops={"_note": "n", "c": ["x_shock", "x_bow"]},
                     cultures={"c": {"specialties": {"shock": "legendary", "assassin": "rare"}}}, **extra)

    def test_a_listed_troop_scales_by_the_unique_factor_and_a_sibling_by_the_cultures_tier(self):
        data = self.data()
        data.troops["x_sibling"] = {"weight": "medium", "function": "shock"}
        listed, sibling = TR.resolve(data, "x_shock", "c", None), TR.resolve(data, "x_sibling", "c", None)
        self.assertEqual((listed.function_tier, sibling.function_tier), ("unique", "legendary"))
        self.assertAlmostEqual(listed.traits["chargeImpact"]["damagePercent"], 25 * 1.75)
        self.assertAlmostEqual(sibling.traits["chargeImpact"]["damagePercent"], 25 * 1.5)
        self.assertEqual(listed.top_tier, "unique")

    def test_a_listed_assassin_takes_the_mark_at_the_unique_factor_and_an_unlisted_one_the_cultures_tier(self):
        data = self.data()
        listed, other = TR.resolve(data, "x_bow", "c", None), TR.resolve(data, "x_rider", "c", None)
        self.assertEqual((listed.assassin_tier, other.assassin_tier), ("unique", "rare"))
        self.assertAlmostEqual(listed.traits["might"]["meleePercent"], 15 * 1.75)
        self.assertAlmostEqual(other.traits["might"]["meleePercent"], 15 * 1.3)

    def test_the_without_columns_leave_the_unique_tier_out_with_every_other_tier(self):
        res = TR.resolve(self.data(), "x_shock", "c", None, specialties=False)
        self.assertAlmostEqual(res.traits["chargeImpact"]["damagePercent"], 25.0)
        self.assertEqual(res.function_tier, "")

    def test_a_culture_row_that_has_the_role_under_functions_still_gives_the_unique_factor(self):
        data = roles(specialtyTiers={"unique": 1.75}, uniqueTroops={"c": ["x_shock"]}, cultures={"c": {"functions": {"shock": 1.2}}})
        self.assertAlmostEqual(TR.resolve(data, "x_shock", "c", None).traits["chargeImpact"]["damagePercent"], 25 * 1.75)
        self.assertAlmostEqual(TR.resolve(data, "x_over", "c", None).traits["chargeImpact"]["damagePercent"], 25 * 1.2)

    def test_no_unique_factor_or_a_bad_block_lists_nobody(self):
        for extra in ({"specialtyTiers": {"rare": 1.3}, "uniqueTroops": {"c": ["x_shock"]}},
                      {"specialtyTiers": {"unique": 9}, "uniqueTroops": {"c": ["x_shock"]}},
                      {"specialtyTiers": {"unique": True}, "uniqueTroops": {"c": ["x_shock"]}},
                      {"specialtyTiers": {"unique": "1.75"}, "uniqueTroops": {"c": ["x_shock"]}},
                      {"specialtyTiers": {"unique": 1.75}, "uniqueTroops": ["x_shock"]},
                      {"specialtyTiers": {"unique": 1.75}, "uniqueTroops": {"c": "x_shock"}},
                      {"specialtyTiers": {"unique": 1.75}, "uniqueTroops": {"c": [3, None, ""]}}):
            with self.subTest(extra=extra):
                self.assertEqual(roles(**extra).unique_troops, frozenset())
                self.assertEqual(TR.resolve(roles(**extra), "x_shock", "c", None).function_tier, "")

    def test_the_shipped_data_gives_a_listed_troop_the_unique_factor_and_its_sibling_the_cultures(self):
        data = TR.load_roles(SHIPPED)
        listed, sibling = TR.resolve(data, "dg_khamul_shadow_reaper", "dolguldur", "human"), TR.resolve(data, "dg_orc_reaver", "dolguldur", "human")
        self.assertEqual((listed.function_tier, sibling.function_tier), ("unique", "legendary"))
        self.assertAlmostEqual(listed.traits["chargeImpact"]["damagePercent"], 25 * 1.75)
        self.assertAlmostEqual(sibling.traits["chargeImpact"]["damagePercent"], 25 * 1.5)
        self.assertEqual(len(data.unique_troops), 36)
        self.assertEqual(TR.resolve(data, "mordor_num_archer", "mordor", "human").assassin_tier, "unique")

    def test_the_report_orders_the_unique_tier_above_legendary(self):
        f = fighter("a", strikes=[SWORD])
        self.assertEqual(R.tier_label(tier_entry("a", "line", f, function_tier="unique", weight_tier="legendary")), "unique")
        unique = tier_entry("u", "line", fighter("u", strikes=[SWORD], traits={"might": {"meleePercent": 50}}), base=f, function_tier="unique")
        legendary = tier_entry("l", "line", fighter("l", strikes=[SWORD], traits={"might": {"meleePercent": 50}}), base=f, function_tier="legendary")
        panel = [tier_entry("m", "line", fighter("m", strikes=[SWORD]))]
        rows, _, _ = tier_rows([unique, legendary] + panel, panel)
        self.assertEqual([r["tier"] for r in rows], ["legendary", "unique"])


class PoisonedBladesHaveAnEdge(unittest.TestCase):
    """A blunt blow never poisons (TroopRoleHooks.Effects.cs), so a troop of the variant venom_blade needs an edge or a point in at least half of its battle sets (#1720:
    nine troops with maces alone carried the variant and its page line)."""

    @staticmethod
    def wounds(item):
        """The damage types of the melee strikes an item permits: a crafted item by its modes, a plain one by its <Weapon> rows."""
        types = set()
        if hasattr(item, "usages"):
            for usage in item.usages:
                types |= {usage.stats.swing_type} if usage.can_swing and usage.stats.swing_factor else set()
                types |= {usage.stats.thrust_type} if usage.can_thrust and usage.stats.thrust_factor else set()
            return types
        for w in item.weapons if item else ():
            if w.get("weapon_class", "") in D.MELEE_CLASSES:
                types |= {w.get("swing_damage_type", "Blunt")} if D._num(w.get("swing_damage")) > 0 else set()
                types |= {w.get("thrust_damage_type", "Blunt")} if D._num(w.get("thrust_damage")) > 0 else set()
        return types

    def test_a_strike_the_weapon_does_not_permit_is_no_edge(self):
        stats = SimpleNamespace(swing_type="Blunt", swing_factor=1.0, thrust_type="Pierce", thrust_factor=1.0)
        mace = SimpleNamespace(usages=(SimpleNamespace(stats=stats, can_swing=True, can_thrust=False),))
        self.assertEqual(self.wounds(mace), {"Blunt"})
        spiked = SimpleNamespace(usages=(SimpleNamespace(stats=stats, can_swing=True, can_thrust=True),))
        self.assertEqual(self.wounds(spiked), {"Blunt", "Pierce"})

    def test_a_plain_weapon_counts_by_its_rows_and_an_empty_hand_by_nothing(self):
        sword = SimpleNamespace(weapons=[{"weapon_class": "OneHandedSword", "swing_damage": "60", "swing_damage_type": "Cut", "thrust_damage": "0", "thrust_damage_type": "Pierce"}])
        self.assertEqual(self.wounds(sword), {"Cut"})
        arrows = SimpleNamespace(weapons=[{"weapon_class": "Arrow", "thrust_damage": "3", "thrust_damage_type": "Pierce"}])
        self.assertEqual(self.wounds(arrows), set())
        self.assertEqual(self.wounds(None), set())

    @unittest.skipUnless(Path(TD.rb.DEFAULT_GAME_MODULES).is_dir(), "the weapons are read from the game install")
    def test_every_troop_of_the_variant(self):
        roles = json.loads((SHIPPED / "troop_roles" / "troop_roles_generated.json").read_text(encoding="utf-8-sig"))["troops"]
        ids = sorted(k for k, row in roles.items() if "venom_blade" in row.get("variants", []))
        self.assertGreater(len(ids), 20)
        world = D.load_world(TD.rb.DEFAULT_GAME_MODULES, SHIPPED)
        troops = D.load_troops(SHIPPED, ids)
        weak = {}
        for troop_id in ids:
            edge = total = 0.0
            for share, combo in D.weapon_combos(troops[troop_id].rows):
                total += share
                types = set().union(*(self.wounds(world.priced.get(combo[slot]) or world.items.get(combo[slot])) for slot in D.WEAPON_SLOTS))
                edge += share if types & {"Cut", "Pierce"} else 0.0
            if not total or edge < total / 2:
                weak[troop_id] = round(edge / total, 2) if total else "no battle set"
        self.assertEqual(weak, {}, "these troops strike with a mace: take them out of classifier.everyFunctionVariants.venom_blade.troops")


if __name__ == "__main__":
    unittest.main()
