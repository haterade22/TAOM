#!/usr/bin/env python3
"""Fidelity tests for tools/sim/siege_ai/settlement_values.py: hand-worked cases from the engine lines.

Run:  python -m unittest tools.tests.test_settlement_values
"""
import contextlib
import importlib.util
import io
import json
import os
import tempfile
import unittest
from unittest import mock

TOOLS = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCRIPT = os.path.join(TOOLS, "sim", "siege_ai", "settlement_values.py")
spec = importlib.util.spec_from_file_location("settlement_values", SCRIPT)
sv = importlib.util.module_from_spec(spec)
spec.loader.exec_module(sv)

CFG = {"townBaseFood": 30, "castleBaseFood": 10, "villageFoodMultiplier": 8, "flatFoodBonus": 5,
       "hinterlandFoodPerProsperity": 0.02, "prosperityFoodDivisor": 45, "garrisonFoodDivisor": 20,
       "foodStocksUpperLimit": 300, "castleFoodStockUpperLimitBonus": 150}


class HearthTests(unittest.TestCase):
    def test_hearth_level_edges(self):
        self.assertEqual([sv.hearth_level(h) for h in (199.9, 200, 599.9, 600)], [0, 1, 1, 2])

    def test_production_multiplier(self):
        self.assertAlmostEqual(sv.production_multiplier(404), 1.0, places=6)
        self.assertAlmostEqual(sv.production_multiplier(603), 1.5, places=6)


class EngineValueTests(unittest.TestCase):
    def test_town_value_hand_worked(self):
        # (750000 + 5100*1000 + (100000+304*250) + (100000+404*250) + (100000+404*250)) * 1.1 * 1.1 * 0.33
        expected = (750000 + 5100000 + 176000 + 201000 + 201000) * 1.1 * 1.1 * 0.33
        self.assertAlmostEqual(sv.engine_value(False, 5100, [304, 404, 404], False), expected, places=6)

    def test_castle_value_hand_worked(self):
        expected = (250000 + 1000000 + 191500 + 216500) * 1.25 * 1.1 * 1.1 * 0.33
        self.assertAlmostEqual(sv.engine_value(True, 1000, [366, 466], False), expected, places=6)

    def test_value_term(self):
        self.assertAlmostEqual(sv.engine_value_term(50000 * 8), 8 ** 0.33, places=6)


class FoodTests(unittest.TestCase):
    def test_town_food_balance_hand_worked(self):
        # 30 + 3 villages at level 1 (2*8 each) + 5 + 5100*0.02 - 5100/45
        expected = 30 + 48 + 5 + 102 - 5100 / 45
        self.assertAlmostEqual(sv.fort_food_balance(True, 5100, [304, 404, 404], CFG), expected, places=6)

    def test_store_and_siege_days(self):
        self.assertEqual(sv.food_store(False, 3, CFG), 800)
        self.assertEqual(sv.food_store(True, 1, CFG), 550)
        self.assertAlmostEqual(sv.siege_days(800, 5100, 400, CFG), 800 / (5100 / 45 + 20), places=6)


class WaterworksAndFreeGarrisonTests(unittest.TestCase):
    """Prosperity 4500 eats 4500/45 = 100, a garrison of 400 eats 400/20 = 20. Waterworks level 2 cuts the sum by 10 percent:
    (100 + 20) * 0.9 = 108. A free garrison is refunded its 20 after that cut, unscaled: 108 - 20 = 88."""

    def test_waterworks_scales_the_daily_surplus(self):
        # 30 + one level 1 village (2 * 8) + 5 + 4500 * 0.02 = 141, less 100 * 0.9
        self.assertAlmostEqual(sv.fort_food_balance(True, 4500, [404], CFG, 0, 2), 141 - 90, places=6)
        self.assertAlmostEqual(sv.fort_food_balance(True, 4500, [404], CFG, 0, 0), 141 - 100, places=6)

    def test_waterworks_scales_the_garrison_too(self):
        self.assertAlmostEqual(sv.fort_food_balance(True, 4500, [404], CFG, 400, 2), 141 - 108, places=6)

    def test_free_garrison_gets_its_food_back_after_the_waterworks_cut(self):
        self.assertAlmostEqual(sv.fort_food_balance(True, 4500, [404], CFG, 400, 2, True), 141 - 88, places=6)
        self.assertAlmostEqual(sv.fort_food_balance(True, 4500, [404], CFG, 400, 0, True), 141 - 100, places=6)

    def test_siege_days_of_a_free_garrison(self):
        self.assertAlmostEqual(sv.siege_days(800, 4500, 400, CFG, 1.0, 2), 800 / 108, places=6)
        self.assertAlmostEqual(sv.siege_days(800, 4500, 400, CFG, 1.0, 2, True), 800 / 88, places=6)
        clock = {"townSiegeRation": 0.5, "townFoodStockBonus": 100}
        # town: (4500 / 45 * 0.5 + 20) * 0.9 = 63, less the refund 20 = 43; store 900
        self.assertAlmostEqual(sv.clock_siege_days(False, 800, 4500, 400, CFG, clock, 2, True), 900 / 43, places=6)

    def test_free_cultures_come_from_the_shipped_battle_balance_config(self):
        with open(os.path.join(sv.MODULE_DATA, "configs", "battle_balance_config.json"), encoding="utf-8-sig") as fh:
            rows = json.load(fh)["SiegeDefence"]["UpkeepFreeGarrisons"]
        self.assertEqual(sv.load_free_garrison_cultures(), {c for c, free in rows.items() if free})
        self.assertIn("bluecraig", sv.load_free_garrison_cultures())

    def test_a_false_row_is_not_free(self):
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "b.json")
            with open(path, "w", encoding="utf-8") as fh:
                json.dump({"SiegeDefence": {"UpkeepFreeGarrisons": {"a": True, "b": False}}}, fh)
            self.assertEqual(sv.load_free_garrison_cultures(path), {"a"})


class OutputTests(unittest.TestCase):
    def test_village_output_applies_factors_additively(self):
        items = {"grain": {"value": 10.0, "food": True, "category": "grain", "type": "goods"},
                 "iron": {"value": 50.0, "food": False, "category": "iron", "type": "goods"}}
        prods = {"mix": [("grain", 3.0), ("iron", 10.0)]}
        v = {"type": "mix", "hearth": 404}
        out = sv.village_output(v, 0.05, prods, items, castle_bonus=0.25, feats=["taom_gondor_food_production"])
        self.assertAlmostEqual(out["food"], 3.0 * 1.0 * (1 + 0.05 + 0.25 + 0.15) * 10.0, places=6)
        self.assertAlmostEqual(out["war"], 10.0 * 1.0 * (1 + 0.05 + 0.25) * 50.0, places=6)

    def test_unpriced_horse_is_counted_not_priced(self):
        items = {"empire_horse": {"value": None, "food": False, "category": "horse", "type": "horse"}}
        out = sv.village_output({"type": "ranch", "hearth": 100}, 0.0, {"ranch": [("empire_horse", 2.0)]}, items)
        self.assertAlmostEqual(out["horses"], 1.0, places=6)
        self.assertEqual(out["trade"], 0.0)

    def test_priced_horse_is_war_goods_in_the_weight(self):
        items = {"empire_horse": {"value": 240.0, "food": False, "category": "horse", "type": "horse"},
                 "grain": {"value": 10.0, "food": True, "category": "grain", "type": "goods"}}
        prods = {"ranch": [("grain", 3.0), ("empire_horse", 2.0)]}
        f = {"castle": False, "roads": 0, "villages": [{"type": "ranch", "hearth": 404}]}
        out = sv.fort_output(f, prods, items)
        self.assertAlmostEqual(out["horses"], 2.0, places=6)
        self.assertAlmostEqual(out["horse_value"], 480.0, places=6)
        self.assertAlmostEqual(out["war"], 0.0, places=6)
        self.assertAlmostEqual(out["weighted"], 2.0 * 30.0 + 1.5 * 480.0, places=6)
        self.assertAlmostEqual(out["raw"], 30.0 + 480.0, places=6)


class HorsePriceTests(unittest.TestCase):
    EMPIRE = {"speed": "47", "maneuver": "55", "charge_damage": "20", "extra_health": "10"}

    def test_empire_horse_engine_price(self):
        self.assertAlmostEqual(sv.horse_tier(self.EMPIRE), 1.09, places=6)
        self.assertEqual(sv.horse_price(self.EMPIRE, "0", None), 240)

    def test_missing_appearance_reads_as_half(self):
        expected = int(100 * 2.75 ** 1.09 * 0.9)
        self.assertEqual(sv.horse_price(self.EMPIRE, None, None), expected)

    def test_explicit_value_wins(self):
        self.assertEqual(sv.horse_price(self.EMPIRE, "0", "110"), 110)

    def test_tier_is_clamped(self):
        fast = {"speed": "200", "maneuver": "200", "charge_damage": "100", "extra_health": "300"}
        self.assertEqual(sv.horse_price(fast, "1", None), int(100 * 2.75 ** 7.5))
        slow = {"speed": "1", "maneuver": "1"}
        self.assertEqual(sv.horse_price(slow, "1", None), int(100 * 2.75 ** -1))

    def test_tier2_and_tier3_take_the_tier1_price(self):
        prices = {"empire_horse": 240, "t2_empire_horse": 1228, "t3_empire_horse": 8394, "charger": 953}
        self.assertEqual(sv.capped_horse_price("t2_empire_horse", prices), 240)
        self.assertEqual(sv.capped_horse_price("t3_empire_horse", prices), 240)
        self.assertEqual(sv.capped_horse_price("empire_horse", prices), 240)
        self.assertEqual(sv.capped_horse_price("charger", prices), 953)

    def test_tier_without_a_tier1_twin_keeps_its_price(self):
        self.assertEqual(sv.capped_horse_price("t2_lonely_horse", {"t2_lonely_horse": 900}), 900)


class ItemClassTests(unittest.TestCase):
    def info(self, category, food=False, kind="goods"):
        return {"value": 10.0, "food": food, "category": category, "type": kind}

    def test_food_is_bonus_to_food_stores_only(self):
        self.assertEqual(sv.FOOD_STORE_CATEGORIES,
                         {"grain", "fish", "meat", "cheese", "butter", "grape", "olives", "date_fruit", "beer"})
        for cat in ("grain", "fish", "cheese", "butter", "grape", "olives", "date_fruit"):
            self.assertEqual(sv.item_class(cat, self.info(cat)), "food", cat)

    def test_livestock_is_trade(self):
        for cat in ("cow", "sheep", "hog"):
            self.assertEqual(sv.item_class(cat, self.info(cat, kind="animal")), "trade", cat)

    def test_food_flag_alone_is_not_food(self):
        self.assertEqual(sv.item_class("oil", self.info("oil", food=True)), "trade")

    def test_iron_and_hardwood_are_war_goods(self):
        self.assertEqual(sv.item_class("iron", self.info("iron")), "war")
        self.assertEqual(sv.item_class("hardwood", self.info("hardwood")), "war")

    def test_every_mount_is_a_horse(self):
        for cat in ("horse", "war_horse", "noble_horse", "sumpter_horse"):
            self.assertEqual(sv.item_class("x", self.info(cat, kind="horse")), "horse", cat)

    def test_category_ids_come_from_the_create_lines(self):
        text = ('public static ItemCategory Wood => Instance._itemCategoryWood;\n'
                'public static ItemCategory DateFruit => Instance._itemCategoryDateFruit;\n'
                '_itemCategoryWood = Create("hardwood");\n_itemCategoryDateFruit = Create("date_fruit");\n')
        self.assertEqual(sv.parse_category_ids(text), {"Wood": "hardwood", "DateFruit": "date_fruit"})

    def test_food_store_categories_parse(self):
        text = ('_itemCategoryGrain = Create("grain");\n_itemCategoryOil = Create("oil");\n_itemCategoryBeer = Create("beer");\n'
                '_itemCategoryGrain.InitializeObject(isTradeGood: true, 140, 0, ItemCategory.Property.BonusToFoodStores, _itemCategoryFish, 0.9f);\n'
                '_itemCategoryOil.InitializeObject(isTradeGood: true, 26, 30, ItemCategory.Property.None, _itemCategoryButter, 0.1f);\n'
                '_itemCategoryBeer.InitializeObject(isTradeGood: true, 46, 20, ItemCategory.Property.BonusToFoodStores);\n')
        self.assertEqual(sv.parse_food_store_categories(text), {"grain", "beer"})

    @unittest.skipUnless(os.path.exists(sv.CATEGORIES_SRC), "engine dump not on this machine")
    def test_constants_match_the_dump(self):
        with open(sv.CATEGORIES_SRC, encoding="utf-8", errors="replace") as fh:
            text = fh.read()
        self.assertEqual(sv.parse_food_store_categories(text), sv.FOOD_STORE_CATEGORIES)
        ids = sv.parse_category_ids(text)
        self.assertEqual(ids["Wood"], "hardwood")
        self.assertEqual({ids["Iron"], ids["Wood"]}, sv.WAR_CATEGORIES)


class FeatTests(unittest.TestCase):
    def item(self, cat, kind="goods"):
        return {"value": 10.0, "food": False, "category": cat, "type": kind}

    def test_khuzait_animal_feat_categories(self):
        feats = ["khuzait_increased_animal_production"]
        for cat in ("horse", "war_horse", "sumpter_horse"):
            self.assertAlmostEqual(sv.feat_factor(feats, "x", self.item(cat, "horse")), 0.25, places=6, msg=cat)
        for cat in ("cow", "sheep"):
            self.assertAlmostEqual(sv.feat_factor(feats, cat, self.item(cat, "animal")), 0.25, places=6, msg=cat)
        self.assertEqual(sv.feat_factor(feats, "x", self.item("noble_horse", "horse")), 0.0)
        self.assertEqual(sv.feat_factor(feats, "hog", self.item("hog", "animal")), 0.0)

    def test_decided_mordor_replaces_nurn_grain(self):
        today = {"mordor": ["taom_mordor_grain_production"]}
        feats = sv.decided_culture_feats(today)["mordor"]
        self.assertAlmostEqual(sv.feat_factor(feats, "grain", self.item("grain")), 0.15, places=6)
        self.assertAlmostEqual(sv.feat_factor(feats, "iron", self.item("iron")), 0.15, places=6)
        self.assertEqual(sv.feat_factor(feats, "x", self.item("horse", "horse")), 0.0)
        self.assertEqual(sv.feat_factor(feats, "salt", self.item("salt")), 0.0)

    def test_decided_gondor_rohan_isengard(self):
        d = sv.decided_culture_feats({})
        self.assertAlmostEqual(sv.feat_factor(d["gondor"], "fish", self.item("fish")), 0.15, places=6)
        self.assertEqual(sv.feat_factor(d["gondor"], "cow", self.item("cow", "animal")), 0.0)
        self.assertAlmostEqual(sv.feat_factor(d["vlandia"], "x", self.item("noble_horse", "horse")), 0.15, places=6)
        self.assertEqual(sv.feat_factor(d["vlandia"], "grain", self.item("grain")), 0.0)
        self.assertAlmostEqual(sv.feat_factor(d["isengard"], "hardwood", self.item("hardwood")), 0.40, places=6)
        self.assertEqual(sv.feat_factor(d["isengard"], "x", self.item("horse", "horse")), 0.0)
        self.assertNotIn("khuzait", d)

    def test_feats_add_to_other_factors(self):
        items = {"grain": {"value": 10.0, "food": True, "category": "grain", "type": "goods"}}
        out = sv.village_output({"type": "farm", "hearth": 404}, 0.05, {"farm": [("grain", 10.0)]}, items,
                                castle_bonus=0.25, feats=["taom_erebor_production"])
        self.assertAlmostEqual(out["food"], 10.0 * (1 + 0.05 + 0.25 + 0.10) * 10.0, places=6)


class CastleBonusTests(unittest.TestCase):
    def test_conditions(self):
        self.assertTrue(sv.castle_bonus_active(True, 50, False, 50))
        self.assertFalse(sv.castle_bonus_active(True, 49, False, 50))
        self.assertFalse(sv.castle_bonus_active(True, 200, True, 50))
        self.assertFalse(sv.castle_bonus_active(False, 400, False, 50))


class SiegeDaysTests(unittest.TestCase):
    def test_waterworks_and_ration(self):
        self.assertAlmostEqual(sv.siege_days(800, 4420, 400, CFG, ration=1.0, waterworks=2),
                               800 / ((4420 / 45 + 20) * 0.9), places=6)
        self.assertAlmostEqual(sv.siege_days(800, 4420, 400, CFG, ration=0.25),
                               800 / (0.25 * 4420 / 45 + 20), places=6)

    def test_clock_days_use_the_shipped_config(self):
        with open(os.path.join(sv.MODULE_DATA, "configs", "siege_clock.json"), encoding="utf-8-sig") as fh:
            raw = json.load(fh)
        shipped = sv.load_siege_clock()
        self.assertEqual(shipped, raw)
        ration, bonus = raw["townSiegeRation"], raw["townFoodStockBonus"]
        # a town: store plus the bonus over (prosperity / 45 * ration + garrison / 20), written out by hand
        self.assertAlmostEqual(sv.clock_siege_days(False, 800, 4420, 400, CFG, shipped),
                               (800 + bonus) / (4420 / 45 * ration + 400 / 20), places=6)
        # a castle keeps the full ration and no bonus
        self.assertAlmostEqual(sv.clock_siege_days(True, 550, 900, 200, CFG, shipped), 550 / (900 / 45 + 200 / 20), places=6)
        # the shipped ration and bonus lengthen a town siege: without them the same store lasts 800 / (4420 / 45 + 20)
        self.assertGreater(sv.clock_siege_days(False, 800, 4420, 400, CFG, shipped), 800 / (4420 / 45 + 20))


class ValueTermTests(unittest.TestCase):
    def test_production_index_floor(self):
        self.assertEqual(sv.production_index(600.0, 1000.0, "crown"), 1.0)
        self.assertEqual(sv.production_index(600.0, 1000.0, "key"), 1.0)
        self.assertAlmostEqual(sv.production_index(600.0, 1000.0, "standard"), 0.6, places=6)
        self.assertAlmostEqual(sv.production_index(1400.0, 1000.0, "key"), 1.4, places=6)


def pos(fid, x, y, kingdom="k"):
    return {"id": fid, "x": float(x), "y": float(y), "kingdom": kingdom}


class WarStateTests(unittest.TestCase):
    def test_war_pairs_are_hostile_rows_of_live_kingdoms(self):
        dipl = {"relationships": [{"kingdomA": "a", "kingdomB": "b", "tier": "Hostile"},
                                  {"kingdomA": "a", "kingdomB": "c", "tier": "Permanent"},
                                  {"kingdomA": "b", "kingdomB": "c", "tier": "Natural"},
                                  {"kingdomA": "a", "kingdomB": "gone", "tier": "Hostile"}]}
        wotr = {"phase2": {"autoWarBetweenHostileTiers": True, "wars": []}}
        self.assertEqual(sv.war_pairs(dipl, wotr, {"a", "b", "c"}), {frozenset(("a", "b"))})

    def test_no_auto_war_keeps_only_listed_wars(self):
        dipl = {"relationships": [{"kingdomA": "a", "kingdomB": "b", "tier": "Hostile"}]}
        wotr = {"phase2": {"autoWarBetweenHostileTiers": False, "wars": [{"attacker": "b", "defender": "c"}]}}
        self.assertEqual(sv.war_pairs(dipl, wotr, {"a", "b", "c"}), {frozenset(("b", "c"))})

    def test_exposure_is_gaps_to_nearest_at_war_fort(self):
        f = pos("F", 0, 0, "a")
        enemies = [pos("E1", 30, 40, "b"), pos("E2", 0, 20, "c")]
        gaps, nearest = sv.exposure(f, enemies, 10.0)
        self.assertAlmostEqual(gaps, 2.0, places=6)
        self.assertEqual(nearest["id"], "E2")

    def test_exposure_without_enemies(self):
        self.assertEqual(sv.exposure(pos("F", 0, 0), [], 10.0), (None, None))


class GatewayTests(unittest.TestCase):
    def test_fort_on_the_line_screens_the_crown(self):
        f = pos("F", 3, 0)
        self.assertEqual(sv.gateway(f, [pos("C", 6, 0)], [pos("E", 0, 0, "x")], 1.0), ["C"])

    def test_enemy_beyond_reach_is_ignored(self):
        f = pos("F", 5, 0)
        self.assertEqual(sv.gateway(f, [pos("C", 10, 0)], [pos("E", 0, 0, "x")], 1.0), [])
        self.assertEqual(sv.gateway(pos("F", 4, 0), [pos("C", 8, 0)], [pos("E", 0, 0, "x")], 1.0), ["C"])

    def test_detour_limit_is_inclusive(self):
        e, c = pos("E", 0, 0, "x"), pos("C", 10, 0)
        on_limit = pos("F", 5, (6.0 ** 2 - 5.0 ** 2) ** 0.5)
        self.assertEqual(sv.gateway(on_limit, [c], [e], 3.0), ["C"])
        past = pos("F", 5, 3.4)
        self.assertEqual(sv.gateway(past, [c], [e], 3.0), [])

    def test_fort_behind_the_crown_does_not_screen_it(self):
        self.assertEqual(sv.gateway(pos("F", 5, 0), [pos("C", 3, 0)], [pos("E", 0, 0, "x")], 1.0), [])

    def test_self_and_duplicates(self):
        f = pos("F", 3, 0)
        crowns = [f, pos("C", 6, 0)]
        enemies = [pos("E1", 0, 0, "x"), pos("E2", 0, 0.1, "y")]
        self.assertEqual(sv.gateway(f, crowns, enemies, 1.0), ["C"])


TIERS = os.path.join(TOOLS, "sim", "siege_ai", "fort_tiers.json")


class TierTableTests(unittest.TestCase):
    def setUp(self):
        import json
        with open(TIERS, encoding="utf-8") as fh:
            self.tiers = json.load(fh)

    def test_thirty_kingdoms_each_with_a_crown_and_reasons(self):
        self.assertEqual(len(self.tiers), 30)
        for k, t in self.tiers.items():
            self.assertTrue(t["crown"], k)
            self.assertFalse(set(t["crown"]) & set(t["key"]), k)
            for fid in t["crown"] + t["key"]:
                self.assertTrue(t["reasons"].get(fid), f"{k} {fid}")

    def test_decided_crowns(self):
        self.assertEqual((self.tiers["vlandia"]["crown"], self.tiers["vlandia"]["key"]), (["town_V1"], ["town_V2", "town_V3"]))
        self.assertEqual(self.tiers["empire_s"]["crown"], ["town_ES1"])
        self.assertEqual(self.tiers["empire_w"]["crown"], ["town_EW1"])
        self.assertEqual(sorted(self.tiers["empire_w"]["key"]), ["town_EW2", "town_EW4", "town_EW5"])

    @unittest.skipUnless(os.path.exists(os.path.join(sv.GAME, "TAOM_Map", "ModuleData", "settlements.xml")),
                         "TAOM_Map not installed on this machine")
    def test_every_tier_fort_belongs_to_its_kingdom(self):
        forts, clans = sv.load_settlements(), sv.load_clans()
        for k, t in self.tiers.items():
            for fid in t["crown"] + t["key"]:
                self.assertIn(fid, forts, fid)
                self.assertEqual(clans.get(forts[fid]["owner"]), k, fid)


FORT_PRODUCTION = {"enabled": True, "castleVillageBonus": 0.25, "castleMinGarrisonMen": 50}
ITEMS = {"grain": {"value": 10.0, "food": True, "category": "grain", "type": "goods"},
         "iron": {"value": 50.0, "food": False, "category": "iron", "type": "goods"}}
PRODS = {"farm": [("grain", 3.0)], "mine": [("iron", 10.0)], "mix": [("grain", 3.0), ("iron", 10.0)]}


def write_json(folder, name, data):
    path = os.path.join(folder, name)
    with open(path, "w", encoding="utf-8") as fh:
        json.dump(data, fh)
    return path


def mini_fort(fid, kingdom, castle, vtypes=("mix",), prosperity=1000.0, x=0.0, culture="c", waterworks=0):
    villages = [{"id": f"{fid}_v{i}", "name": f"{fid} v{i}", "type": t, "hearth": 404.0, "bound": fid} for i, t in enumerate(vtypes)]
    return {"id": fid, "name": fid, "owner": "clan", "kingdom": kingdom, "owner_culture": culture, "castle": castle,
            "prosperity": prosperity, "walls": 1, "roads": 0, "store_level": 0, "waterworks": waterworks, "port": False,
            "x": x, "y": 0.0, "culture": culture, "villages": villages}


def mini_ctx(forts, crown, items=ITEMS, prods=PRODS, production=FORT_PRODUCTION):
    return {"forts": {f["id"]: f for f in forts}, "items": items, "prods": prods, "cfg": CFG, "names": {"k": "Kingdom K"},
            "tiers": {"k": {"crown": crown, "key": [], "reasons": {}}}, "sides": {"k": "free"}, "pairs": set(), "gap": 100.0,
            "feats_today": {}, "feats": {}, "feat_mode": "decided", "fort_production": production, "free_cultures": {"free"}}


class FortProductionTests(unittest.TestCase):
    CASTLE = {"castle": True, "roads": 0, "owner_culture": "c", "villages": [{"type": "mix", "hearth": 404}]}

    def ctx(self, production):
        return {"fort_production": production, "prods": PRODS, "items": ITEMS, "feats": {}}

    def test_a_config_bonus_of_040_reaches_the_goods(self):
        with tempfile.TemporaryDirectory() as d:
            path = write_json(d, "fort_production.json", {"enabled": True, "castleVillageBonus": 0.4, "castleMinGarrisonMen": 50})
            ctx = self.ctx(sv.load_fort_production(path))
        out = sv.fort_goods(ctx, self.CASTLE)
        self.assertAlmostEqual(out["food"], 3.0 * (1 + 0.4) * 10.0, places=6)
        self.assertAlmostEqual(out["war"], 10.0 * (1 + 0.4) * 50.0, places=6)

    def test_the_default_is_the_shipped_bonus(self):
        with open(os.path.join(sv.MODULE_DATA, "configs", "fort_production.json"), encoding="utf-8-sig") as fh:
            raw = json.load(fh)
        shipped = sv.load_fort_production()
        self.assertEqual((shipped["enabled"], shipped["castleVillageBonus"], shipped["castleMinGarrisonMen"]),
                         (raw["enabled"], raw["castleVillageBonus"], raw["castleMinGarrisonMen"]))
        self.assertEqual(sv.default_castle_bonus({"fort_production": shipped}), raw["castleVillageBonus"] if raw["enabled"] else 0.0)

    def test_a_switched_off_file_means_no_default_bonus_but_an_explicit_one_still_applies(self):
        ctx = self.ctx(dict(FORT_PRODUCTION, enabled=False))
        self.assertAlmostEqual(sv.fort_goods(ctx, self.CASTLE)["food"], 30.0, places=6)
        self.assertAlmostEqual(sv.fort_goods(ctx, self.CASTLE, 0.4)["food"], 42.0, places=6)

    def test_the_garrison_floor_comes_from_the_file(self):
        ctx = self.ctx(dict(FORT_PRODUCTION, castleMinGarrisonMen=250))
        self.assertAlmostEqual(sv.fort_goods(ctx, self.CASTLE)["food"], 30.0, places=6)
        town = dict(self.CASTLE, castle=False)
        self.assertAlmostEqual(sv.fort_goods(self.ctx(FORT_PRODUCTION), town)["food"], 30.0, places=6)


class DataGapTests(unittest.TestCase):
    def forts(self, *vtypes):
        return {"t": mini_fort("t", "k", False, vtypes)}

    def test_a_complete_table_has_no_gap(self):
        self.assertEqual(sv.data_gaps(self.forts("mix", "farm"), PRODS, ITEMS), [])

    def test_a_missing_item_a_priceless_item_and_a_type_without_a_list_are_reported(self):
        prods = dict(PRODS, wine=[("grape_x", 2.0)], silver=[("silver", 1.0)], empty=[])
        items = dict(ITEMS, silver={"value": None, "food": False, "category": "silver", "type": "goods"})
        gaps = sv.data_gaps(self.forts("wine", "silver", "empty", "unlisted"), prods, items)
        self.assertEqual(len(gaps), 4, gaps)
        self.assertTrue(any("grape_x" in g and "not found" in g for g in gaps))
        self.assertTrue(any("silver" in g and "no value" in g for g in gaps))
        self.assertTrue(any("'empty'" in g and "no production list" in g for g in gaps))
        self.assertTrue(any("'unlisted'" in g for g in gaps))

    def test_a_gap_in_a_type_no_village_uses_is_not_reported(self):
        self.assertEqual(sv.data_gaps(self.forts("farm"), dict(PRODS, wine=[("grape_x", 2.0)]), ITEMS), [])

    def run_main(self, args, ctx):
        out, err = io.StringIO(), io.StringIO()
        with mock.patch.object(sv, "missing_live_data", return_value=[]), mock.patch.object(sv, "load_context", return_value=ctx), \
                contextlib.redirect_stdout(out), contextlib.redirect_stderr(err):
            return sv.main(args), err.getvalue()

    def test_main_exits_2_with_the_gaps_and_writes_nothing(self):
        ctx = mini_ctx([mini_fort("t", "k", False, ("wine",))], ["t"], prods=dict(PRODS, wine=[("grape_x", 2.0)]))
        with tempfile.TemporaryDirectory() as d:
            code, err = self.run_main(["--all", "--out-dir", d], ctx)
            self.assertEqual(os.listdir(d), [])
        self.assertEqual(code, 2)
        self.assertIn("grape_x", err)

    def test_main_exits_0_on_a_complete_table(self):
        ctx = mini_ctx([mini_fort("t", "k", False)], ["t"])
        with tempfile.TemporaryDirectory() as d:
            code, err = self.run_main(["--all", "--out-dir", d], ctx)
            self.assertEqual(sorted(os.listdir(d)), ["all-kingdoms.html", "fort_values.csv"])
        self.assertEqual((code, err), (0, ""))

    def test_main_exits_2_when_the_live_data_is_absent(self):
        err = io.StringIO()
        with mock.patch.object(sv, "missing_live_data", return_value=["somewhere/spclans.xslt"]), contextlib.redirect_stderr(err):
            self.assertEqual(sv.main(["--all", "--out-dir", "unused"]), 2)
        self.assertIn("spclans.xslt", err.getvalue())


class LiveDataTests(unittest.TestCase):
    def test_the_files_the_loaders_read_are_required(self):
        names = {os.path.basename(p) for p in sv.required_files()}
        self.assertTrue({"spclans.xslt", "clans.xml", "spcultures.xslt", "taom_spcultures.xml", "spcultures.xml", "spclans.xml",
                         "settlements.xml", "DefaultItems.cs", "DefaultVillageTypes.cs"} <= names, names)

    def test_the_taom_files_come_from_the_checkout_and_none_from_the_installed_module(self):
        installed = os.path.join(sv.GAME, "TAOM") + os.sep
        self.assertEqual(sv.TAOM_DATA, sv.MODULE_DATA)
        self.assertEqual(sorted(os.path.basename(p) for p in sv.required_files() if p.startswith(sv.MODULE_DATA)),
                         ["clans.xml", "spclans.xslt", "spcultures.xslt", "taom_spcultures.xml"])
        self.assertFalse([p for p in sv.required_files() if p.startswith(installed)])

    def test_missing_live_data_names_the_missing_taom_files(self):
        elsewhere = os.path.join("somewhere", "else")
        with mock.patch.object(sv, "TAOM_DATA", elsewhere), mock.patch.object(sv.importlib.util, "find_spec", return_value=object()):
            self.assertEqual(sorted(os.path.basename(p) for p in sv.missing_live_data() if p.startswith(elsewhere)),
                             ["clans.xml", "spclans.xslt", "spcultures.xslt", "taom_spcultures.xml"])

    def test_the_items_of_taom_come_from_the_checkout_and_a_file_without_an_item_is_skipped(self):
        with tempfile.TemporaryDirectory() as folder:
            files = {"a_plain.xml": '<Items><Item id="plain"/></Items>'.encode("utf-8"),
                     "b_wide.xml": '<?xml version="1.0" encoding="utf-16"?><Items><Item id="wide"/></Items>'.encode("utf-16"),
                     "c_none.xml": b"<Strings><string id='x'/></Strings>", "d_broken.xml": b"<Items><Item id='broken'"}
            for name, data in files.items():
                with open(os.path.join(folder, name), "wb") as f:
                    f.write(data)
            with mock.patch.object(sv, "TAOM_DATA", folder), mock.patch.object(sv, "GAME", os.path.join(folder, "no game")):
                roots = list(sv.item_roots())
        self.assertEqual([root.find("Item").get("id") for root in roots], ["plain", "wide"])

    @unittest.skipUnless(importlib.util.find_spec("lxml"), "needs lxml")
    def test_the_xslt_loaders_open_their_files_in_the_taom_folder(self):
        with tempfile.TemporaryDirectory() as empty, mock.patch.object(sv, "TAOM_DATA", empty):
            for loader in (sv.load_clan_cultures, sv.load_culture_feats):
                with self.assertRaises(OSError) as raised:
                    loader()
                self.assertTrue(str(raised.exception).find(empty) >= 0, loader.__name__)

    @unittest.skipUnless(os.path.exists(os.path.join(sv.GAME, "SandBox", "ModuleData", "spclans.xml")), "SandBox not installed here")
    def test_the_clan_loader_reads_the_taom_folder(self):
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(sv, "TAOM_DATA", folder):
            os.makedirs(os.path.join(folder, "characters"))
            with open(os.path.join(folder, "characters", "clans.xml"), "w", encoding="utf-8") as f:
                f.write('<Factions><Faction id="clan_zz" super_faction="Kingdom.zz"/></Factions>')
            self.assertEqual(sv.load_clans()["clan_zz"], "zz")

    @unittest.skipUnless(os.path.exists(os.path.join(sv.GAME, "SandBox", "ModuleData", "spkingdoms.xml")), "SandBox not installed here")
    def test_the_kingdom_name_loader_reads_the_taom_folder(self):
        with tempfile.TemporaryDirectory() as folder, mock.patch.object(sv, "TAOM_DATA", folder):
            with open(os.path.join(folder, "taom_kingdoms.xml"), "w", encoding="utf-8") as f:
                f.write('<Kingdoms><Kingdom id="zz" name="Zed"/></Kingdoms>')
            self.assertEqual(sv.load_kingdom_names()["zz"], "Zed")

    def test_one_missing_file_means_no_live_data(self):
        for target in sv.required_files():
            def exists(path, target=target):
                return path != target
            with mock.patch.object(os.path, "exists", side_effect=exists), \
                    mock.patch.object(sv.importlib.util, "find_spec", return_value=object()):
                self.assertFalse(sv.live_data_present(), target)
                self.assertEqual(sv.missing_live_data(), [target])

    def test_no_lxml_means_no_live_data(self):
        with mock.patch.object(os.path, "exists", return_value=True), mock.patch.object(sv.importlib.util, "find_spec", return_value=None):
            self.assertFalse(sv.live_data_present())
            self.assertIn("lxml", sv.missing_live_data()[0])

    def test_everything_present_means_live_data(self):
        with mock.patch.object(os.path, "exists", return_value=True), mock.patch.object(sv.importlib.util, "find_spec", return_value=object()):
            self.assertTrue(sv.live_data_present())


class RemovedProposalTests(unittest.TestCase):
    def test_the_superseded_proposal_is_gone(self):
        for name in ("proposed_value", "TIER_MULTIPLIER", "ECONOMY_EXPONENT", "swap_delta", "CASTLE_VILLAGE_BONUS", "CASTLE_MIN_GARRISON_MEN"):
            self.assertFalse(hasattr(sv, name), name)
        self.assertFalse(any("proposed" in f for f in sv.CSV_FIELDS))

    def test_the_exponent_flag_is_gone(self):
        with contextlib.redirect_stderr(io.StringIO()), self.assertRaises(SystemExit) as stop:
            sv.main(["--all", "--out-dir", "unused", "--exponent", "0.5"])
        self.assertEqual(stop.exception.code, 2)

    def test_the_traits_parameter_is_gone(self):
        with self.assertRaises(TypeError):
            sv.village_output({"type": "farm", "hearth": 404}, 0.0, PRODS, ITEMS, traits={"food": 0.1})

    def test_analyse_keeps_what_the_other_tools_read(self):
        ctx = mini_ctx([mini_fort("t", "k", False), mini_fort("c", "k", True, x=300.0)], ["t"])
        rows = sv.analyse(ctx)["rows"]
        for row in rows:
            self.assertTrue({"econ_index", "tier", "out", "exposure", "engine_rank"} <= set(row))
            self.assertNotIn("proposed", row)
        self.assertEqual(sorted(r["engine_rank"] for r in rows), [1, 2])


class FoodFlowTests(unittest.TestCase):
    def test_a_free_realm_and_waterworks_reach_the_rows(self):
        ctx = mini_ctx([mini_fort("a", "k", False, prosperity=4500.0, culture="c", waterworks=2),
                        mini_fort("b", "k", False, prosperity=4500.0, culture="free", waterworks=2),
                        mini_fort("c", "k", False, prosperity=4500.0, culture="c", waterworks=0)], ["a"])
        by = {r["id"]: r for r in sv.analyse(ctx)["rows"]}
        self.assertTrue(by["b"]["free_garrison"] and not by["a"]["free_garrison"])
        self.assertAlmostEqual(by["b"]["siege_days"] / by["a"]["siege_days"], 108 / 88, places=6)
        # store 300 for a level 0 town; surplus of c has no waterworks, of a has 10 percent off 100
        self.assertAlmostEqual(by["a"]["food_balance"] - by["c"]["food_balance"], 10.0, places=6)


class PageTests(unittest.TestCase):
    def render(self, forts, crown):
        ctx = mini_ctx(forts, crown)
        res = sv.analyse(ctx)
        return sv.render_kingdom_page(ctx, res, "k"), sv.render_all_page(ctx, res)

    def test_a_kingdom_with_castles_only_renders(self):
        page, everything = self.render([mini_fort("c1", "k", True), mini_fort("c2", "k", True, x=200.0)], ["c1"])
        self.assertIn("<html", page)
        self.assertIn("<html", everything)

    def test_a_kingdom_with_towns_only_renders(self):
        page, everything = self.render([mini_fort("t1", "k", False), mini_fort("t2", "k", False, x=200.0)], ["t1"])
        self.assertIn("<html", page)
        self.assertIn("<html", everything)

    def test_a_kingdom_with_no_goods_renders(self):
        ctx = mini_ctx([mini_fort("t1", "k", False, vtypes=()), mini_fort("c1", "k", True, vtypes=())], ["t1"])
        res = sv.analyse(ctx)
        self.assertIn("<html", sv.render_kingdom_page(ctx, res, "k"))

    def test_a_wrong_kingdom_leaves_the_file_alone(self):
        ctx = mini_ctx([mini_fort("t1", "k", False)], ["t1"])
        res = sv.analyse(ctx)
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "page.html")
            with open(path, "w", encoding="utf-8") as fh:
                fh.write("KEEP")
            with self.assertRaises(ValueError):
                sv.write_kingdom_page(ctx, res, "no_such_kingdom", path)
            with open(path, encoding="utf-8") as fh:
                self.assertEqual(fh.read(), "KEEP")
            sv.write_kingdom_page(ctx, res, "k", path)
            with open(path, encoding="utf-8") as fh:
                self.assertIn("<html", fh.read())

    def test_main_with_a_wrong_kingdom_exits_2_and_keeps_the_file(self):
        ctx = mini_ctx([mini_fort("t1", "k", False)], ["t1"])
        with tempfile.TemporaryDirectory() as d:
            path = os.path.join(d, "page.html")
            with open(path, "w", encoding="utf-8") as fh:
                fh.write("KEEP")
            with mock.patch.object(sv, "missing_live_data", return_value=[]), mock.patch.object(sv, "load_context", return_value=ctx), \
                    contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
                self.assertEqual(sv.main(["--kingdom", "nope", "--out", path]), 2)
            with open(path, encoding="utf-8") as fh:
                self.assertEqual(fh.read(), "KEEP")

    def test_the_ranked_list_is_by_the_engine_value_term(self):
        ctx = mini_ctx([mini_fort("small", "k", False, prosperity=1000.0), mini_fort("big", "k", False, prosperity=9000.0, x=200.0)], ["big"])
        by = {r["id"]: r for r in sv.analyse(ctx)["rows"]}
        self.assertEqual((by["big"]["engine_rank"], by["small"]["engine_rank"]), (1, 2))


if __name__ == "__main__":
    unittest.main()
