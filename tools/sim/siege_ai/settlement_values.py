#!/usr/bin/env python3
"""Settlement value data for every kingdom, from the live module data and the engine formulas (v2).

Run:
  python tools/sim/siege_ai/settlement_values.py --all --out-dir <folder>
      every fort of the 30 kingdoms: <folder>/fort_values.csv and <folder>/all-kingdoms.html
  python tools/sim/siege_ai/settlement_values.py --kingdom empire_w --out <file.html>
      one kingdom's page (the Gondor page)
  Scenario: --castle-bonus (default: castleVillageBonus of fort_production.json), --feats decided|today.
  Exit 2: the live data is not on this machine, or the data has gaps (a production item with no price, a village
  type with no production list); the gaps are printed.

Sources (read at run time, never typed in):
  settlements, villages, hearth, prosperity, buildings: Modules/TAOM_Map/ModuleData/settlements.xml
  every TAOM file below comes from this checkout's Main/_Module/ModuleData, never from the installed TAOM module, so a
      table and its check read the tree that they ship with
  clan to kingdom: Modules/SandBox/ModuleData/spclans.xml, then TAOM characters/clans.xml
  clan culture: SandBox spclans.xml through TAOM spclans.xslt, then TAOM characters/clans.xml
  culture feats today: SandBox spcultures.xml through TAOM spcultures.xslt, plus TAOM taom_spcultures.xml; the decided
      set is today minus Nurn Farmlands plus the four decided feats
  kingdom names: SandBox spkingdoms.xml and TAOM *kingdom* files
  item prices, horse stats: every <Item> in Native, SandBoxCore, SandBox, TAOM, LOTRLOME_Armory, TAOM_Map
  code-made trade goods (grain, hardwood, iron ore): engine DefaultItems.cs InitializeTradeGood
  item category ids: engine DefaultItemCategories.cs Create lines (C# member Wood is the id "hardwood")
  village production lists: engine DefaultVillageTypes.cs Initialize and AddProductions
  food knobs: Main/_Module/ModuleData/settlement_food/settlement_food_config.json
  siege ration and town store bonus: Main/_Module/ModuleData/configs/siege_clock.json
  castle village bonus, its garrison floor and its switch: Main/_Module/ModuleData/configs/fort_production.json
  realms with free garrisons: Main/_Module/ModuleData/configs/battle_balance_config.json (SiegeDefence.UpkeepFreeGarrisons)
  sides: Main/_Module/ModuleData/execution/alignment.json
  wars from day 44: diplomacy/diplomacy.json Hostile rows (autoWarBetweenHostileTiers) plus
      war_of_the_ring.json phase2 wars; WarOfTheRingService.cs:291-292, :354
  crown and key forts: tools/sim/siege_ai/fort_tiers.json

Engine formulas ported (dump v1.5.7):
  production per day = rate * (hearth level + 1) * 0.5 * (1 + building, feat and TAOM factors)
                                                           DefaultVillageProductionCalculatorModel.cs:31-69
  factors add, they do not multiply                         ExplainedNumber AddFactor; TaomVillageProductionModel
  hearth level = 0 below 200, 1 below 600, else 2         Settlements/Village.cs:320-331
  Roads and Paths: village production +5/10/15 percent     DefaultBuildingTypes.cs:241,294
  village food to its fort = (hearth level + 1) * 6        DefaultSettlementFoodModel.cs:77 (TAOM: config multiplier)
  food store = 300 (+150 castle) + warehouse 100/300/500 or granary 100/200/300
                                                           Town.cs:460-468, DefaultBuildingTypes.cs:222,277
  waterworks: food use -5/-10/-15 percent                  DefaultBuildingTypes.cs:232, DefaultSettlementFoodModel.cs:62
      the factor scales prosperity and garrison use together (ExplainedNumber bonuses2), in the daily surplus and in a siege
  free garrison (UpkeepFreeGarrisons): the garrison eats nothing; TaomSettlementFoodModel adds back members / men per
      food, unscaled, after the engine's use (waterworks and perks included), so a free garrison still lets Waterworks
      cut its share (GarrisonUpkeep.GarrisonFoodRefund)
  settlement value = (base + prosperity*1000 + sum(100000 + hearth*250)) * castle 1.25 * faction 1.1
                     * culture 1.1 * port 1.2 * 0.33       Settlement.cs:812-842, DefaultSettlementValueModel.cs:272-289
  target score value term = (value / 50000) ^ 0.33         DefaultTargetScoreCalculatingModel.cs:286
  horse price = (int)(100 * 2.75^clamp(tier, -1, 7.5) * (1 + 0.2*(appearance - 1)) + 100*max(0, appearance - 1)),
      tier = speed*0.12 + maneuver*0.07 + extra_health*0.01 + charge_damage*0.15 - 11.5
                                                           Core DefaultItemValueModel.cs:33, 251, 266, 283-286
      an explicit value attribute wins; a missing appearance reads 0.5
                                                           Core ItemObject.cs:554, 672-679; HorseComponent.cs:144-151
  food goods = items whose category has BonusToFoodStores: grain, fish, meat, cheese, butter, grape,
      olives, date_fruit, beer                             Core DefaultItemCategories.cs:349-356, 370
  culture production feats                                 DefaultCulturalFeats.cs:126, 128, 132;
      DefaultVillageProductionCalculatorModel.cs:55-70; CulturalFeatsService.cs:196-206; TaomCulturalFeats.cs feats
      taom_gondor_food_production, taom_rohan_horse_production, taom_isengard_war_production,
      taom_mordor_food_war_production

The engine value index here leaves out the engine geography factor on purpose. The engine multiplies the
value by GeographicalAdvantageForFaction (DefaultSettlementValueModel.cs:278, num4 at :288), which measures
a fort's distance from its realm's mid settlement against the nearest fort of any other realm, allies
included, and refreshes only when a fief changes hands. It does not measure exposure to the enemy. This tool
writes exposure (gaps to the nearest at-war fort) and gateway (own crown and key forts screened) as columns;
the ladder simulator (ladder_sim.py) sets the weights that are used, and it does not use the gateway.

Production index = weighted goods / kingdom median, floored at 1.0 for crown and key forts. Weights: food x2,
war goods x1.5 (iron, hardwood and horses), trade x1 (livestock is trade). Horses at the engine price, with
tier 2 and tier 3 horses (the t2_ and t3_ ids) at their tier 1 twin's price; charger, hunter and war_camel
have no twin and keep the engine price. The ranked list is by the engine value term (rank 1 = highest).
Left out: market prices (base values are used), perks, workshops, building effects other than Roads and
Paths, Warehouse, Granary and Waterworks, navigation-mesh distances (gaps are straight lines), and the
realm culture of a free garrison (the owner clan's culture stands in for it).
"""
import argparse
import csv
import glob
import html
import importlib.util
import json
import math
import os
import re
import sys
import xml.etree.ElementTree as ET

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(os.path.dirname(HERE))
if TOOLS not in sys.path:
    sys.path.insert(0, TOOLS)
from _gamedir import game_dir  # noqa: E402

GAME = os.path.join(game_dir(r"E:\Steam\steamapps\common\Mount & Blade II Bannerlord"), "Modules")
DUMP = r"E:\Decompiled_Bannerlord\_categories_v1.5.7\Campaign\TaleWorlds.CampaignSystem"
REPO = os.path.dirname(TOOLS)
MODULE_DATA = os.path.join(REPO, "Main", "_Module", "ModuleData")
TAOM_DATA = MODULE_DATA
TIERS_PATH = os.path.join(os.path.dirname(os.path.abspath(__file__)), "fort_tiers.json")
ITEM_MODULES = ["Native", "SandBoxCore", "SandBox", "TAOM", "LOTRLOME_Armory", "TAOM_Map"]
CORE_DUMP = r"E:\Decompiled_Bannerlord\_categories_v1.5.7\Core\TaleWorlds.Core\TaleWorlds.Core"
CATEGORIES_SRC = os.path.join(CORE_DUMP, "DefaultItemCategories.cs")

WEIGHTS = {"food": 2.0, "war": 1.5, "trade": 1.0}
FOOD_STORE_CATEGORIES = {"grain", "fish", "meat", "cheese", "butter", "grape", "olives", "date_fruit", "beer"}
WAR_CATEGORIES = {"iron", "hardwood"}
HORSE_CATEGORIES = {"horse", "war_horse", "noble_horse", "sumpter_horse"}
KHUZAIT_ANIMAL = {"sheep", "cow", "war_horse", "horse", "sumpter_horse"}
ROADS = [0.0, 0.05, 0.10, 0.15]
TOWN_STORE = [0, 100, 300, 500]
CASTLE_STORE = [0, 100, 200, 300]
WATERWORKS = [0.0, -0.05, -0.10, -0.15]
BASE_GARRISON = {"town": 400, "castle": 200}
CASTLE_BONUS_SWEEP = [0.0, 0.15, 0.25, 0.40]
GATEWAY_REACH_GAPS = 4.0
GATEWAY_DETOUR = 1.2

FEAT_EFFECTS = {
    "taom_erebor_production": (0.10, "all"),
    "taom_gundabad_grain_production": (0.15, "grain"),
    "taom_mordor_grain_production": (0.20, "grain"),
    "khuzait_increased_animal_production": (0.25, "khuzait_animal"),
    "sturgian_increased_grain_production": (0.10, "grain"),
    "vlandian_villages_production_bonus": (0.10, "castle"),
    "taom_gondor_food_production": (0.15, "food"),
    "taom_rohan_horse_production": (0.15, "horse"),
    "taom_isengard_war_production": (0.40, "war"),
    "taom_mordor_food_war_production": (0.15, "food_war"),
}
DECIDED_FEATS = {
    "gondor": (["taom_gondor_food_production"], []),
    "vlandia": (["taom_rohan_horse_production"], []),
    "isengard": (["taom_isengard_war_production"], []),
    "mordor": (["taom_mordor_food_war_production"], ["taom_mordor_grain_production"]),
}


def hearth_level(hearth):
    if hearth >= 600:
        return 2
    if hearth >= 200:
        return 1
    return 0


def production_multiplier(hearth):
    return (hearth_level(hearth) + 1) * 0.5


def village_food(hearth, village_food_multiplier):
    return (hearth_level(hearth) + 1) * village_food_multiplier


def engine_value(is_castle, prosperity, village_hearths, has_port, same_culture=True):
    base = (250000.0 if is_castle else 750000.0) + prosperity * 1000.0
    base += sum(100000.0 + h * 250.0 for h in village_hearths)
    value = base * (1.25 if is_castle else 1.0) * 1.1 * (1.1 if same_culture else 1.0)
    value *= 1.2 if has_port else 1.0
    return value * 0.33


def engine_value_term(value):
    return math.pow(value / 50000.0, 0.33)


def food_store(is_castle, store_building_level, cfg):
    table = CASTLE_STORE if is_castle else TOWN_STORE
    return cfg["foodStocksUpperLimit"] + (cfg["castleFoodStockUpperLimitBonus"] if is_castle else 0) + table[store_building_level]


def food_use(prosperity, garrison, cfg, ration=1.0, waterworks=0, free_garrison=False):
    """Daily food eaten: prosperity and garrison use, scaled together by Waterworks, less the refund of a free
    garrison (members / men per food, unscaled, added back after the engine's use)."""
    gross = (prosperity / cfg["prosperityFoodDivisor"] * ration + garrison / cfg["garrisonFoodDivisor"]) * (1.0 + WATERWORKS[waterworks])
    return gross - (garrison / cfg["garrisonFoodDivisor"] if free_garrison else 0.0)


def siege_days(store, prosperity, garrison, cfg, ration=1.0, waterworks=0, free_garrison=False):
    return store / food_use(prosperity, garrison, cfg, ration, waterworks, free_garrison)


def load_siege_clock():
    with open(os.path.join(MODULE_DATA, "configs", "siege_clock.json"), encoding="utf-8-sig") as fh:
        return json.load(fh)


def load_fort_production(path=None):
    """enabled, castleVillageBonus and castleMinGarrisonMen of the shipped fort_production.json."""
    with open(path or os.path.join(MODULE_DATA, "configs", "fort_production.json"), encoding="utf-8-sig") as fh:
        raw = json.load(fh)
    return {"enabled": bool(raw["enabled"]), "castleVillageBonus": float(raw["castleVillageBonus"]),
            "castleMinGarrisonMen": int(raw["castleMinGarrisonMen"])}


def load_free_garrison_cultures(path=None):
    """Culture ids whose garrisons are upkeep free (SiegeDefence.UpkeepFreeGarrisons with the value true)."""
    with open(path or os.path.join(MODULE_DATA, "configs", "battle_balance_config.json"), encoding="utf-8-sig") as fh:
        rows = json.load(fh)["SiegeDefence"]["UpkeepFreeGarrisons"]
    return {culture for culture, free in rows.items() if free}


def clock_siege_days(is_castle, store, prosperity, garrison, cfg, clock, waterworks=0, free_garrison=False):
    if is_castle:
        return siege_days(store, prosperity, garrison, cfg, 1.0, waterworks, free_garrison)
    return siege_days(store + clock["townFoodStockBonus"], prosperity, garrison, cfg,
                      clock["townSiegeRation"], waterworks, free_garrison)


def fort_food_balance(is_town, prosperity, village_hearths, cfg, garrison=0, waterworks=0, free_garrison=False):
    produced = (cfg["townBaseFood"] if is_town else cfg["castleBaseFood"])
    produced += sum(village_food(h, cfg["villageFoodMultiplier"]) for h in village_hearths)
    produced += cfg["flatFoodBonus"] + prosperity * cfg["hinterlandFoodPerProsperity"]
    return produced - food_use(prosperity, garrison, cfg, 1.0, waterworks, free_garrison)


def production_index(weighted, kingdom_median, tier):
    index = weighted / kingdom_median if kingdom_median > 0 else 0.0
    return max(1.0, index) if tier in ("crown", "key") else index


def castle_bonus_active(is_castle, garrison_men, besieged, min_men):
    return is_castle and not besieged and garrison_men >= min_men


def horse_tier(attrs):
    def g(key):
        return float(attrs.get(key) or 0)
    return g("speed") * 0.12 + g("maneuver") * 0.07 + g("extra_health") * 0.01 + g("charge_damage") * 0.15 - 11.5


def horse_price(attrs, appearance, explicit_value):
    if explicit_value is not None:
        return int(explicit_value)
    app = float(appearance) if appearance is not None else 0.5
    tier = min(7.5, max(-1.0, horse_tier(attrs)))
    return int(100.0 * math.pow(2.75, tier) * (1.0 + 0.2 * (app - 1.0)) + 100.0 * max(0.0, app - 1.0))


def capped_horse_price(item_id, prices):
    for prefix in ("t2_", "t3_"):
        if item_id.startswith(prefix) and item_id[len(prefix):] in prices:
            return prices[item_id[len(prefix):]]
    return prices[item_id]


def parse_category_ids(text):
    fields = dict(re.findall(r"_itemCategory(\w+)\s*=\s*Create\(\"(\w+)\"\)", text))
    members = re.findall(r"public static ItemCategory (\w+) => Instance\._itemCategory(\w+);", text)
    return {member: fields[field] for member, field in members if field in fields}


def parse_food_store_categories(text):
    fields = dict(re.findall(r"_itemCategory(\w+)\s*=\s*Create\(\"(\w+)\"\)", text))
    food = re.findall(r"_itemCategory(\w+)\.InitializeObject\([^;]*?ItemCategory\.Property\.BonusToFoodStores", text)
    return {fields[f] for f in food if f in fields}


def strip_loc(text):
    return re.sub(r"^\{+=[^}]*\}+", "", text or "")


def median(xs):
    xs = sorted(xs)
    n = len(xs)
    if n == 0:
        return 0.0
    return xs[n // 2] if n % 2 else 0.5 * (xs[n // 2 - 1] + xs[n // 2])


def dist(a, b):
    return math.hypot(a["x"] - b["x"], a["y"] - b["y"])


def required_files():
    """Every file the loaders read from the install, the engine dump and the clan and culture data of the checkout."""
    return [os.path.join(GAME, "TAOM_Map", "ModuleData", "settlements.xml"), CATEGORIES_SRC,
            os.path.join(DUMP, "TaleWorlds.CampaignSystem", "DefaultItems.cs"),
            os.path.join(DUMP, "TaleWorlds.CampaignSystem.Settlements", "DefaultVillageTypes.cs"),
            os.path.join(GAME, "SandBox", "ModuleData", "spclans.xml"),
            os.path.join(GAME, "SandBox", "ModuleData", "spkingdoms.xml"),
            os.path.join(GAME, "SandBoxCore", "ModuleData", "spcultures.xml"),
            os.path.join(TAOM_DATA, "spclans.xslt"),
            os.path.join(TAOM_DATA, "characters", "clans.xml"),
            os.path.join(TAOM_DATA, "spcultures.xslt"),
            os.path.join(TAOM_DATA, "taom_spcultures.xml")]


def missing_live_data():
    missing = [p for p in required_files() if not os.path.exists(p)]
    if importlib.util.find_spec("lxml") is None:
        missing.append("the Python package lxml (the clan and culture files are read through their XSLT)")
    return missing


def live_data_present():
    return not missing_live_data()


def item_roots():
    """The parsed XML files that can hold an <Item>. A file in UTF-16 is parsed always, the byte search cannot read it."""
    for module in ITEM_MODULES:
        folder = TAOM_DATA if module == "TAOM" else os.path.join(GAME, module, "ModuleData")
        for path in sorted(glob.glob(os.path.join(folder, "**", "*.xml"), recursive=True)):
            try:
                with open(path, "rb") as f:
                    data = f.read()
                if b"<Item" in data or data[:2] in (b"\xff\xfe", b"\xfe\xff"):
                    yield ET.fromstring(data)
            except (ET.ParseError, OSError):
                continue


def load_items():
    items = {}
    category_ids = parse_category_ids(open(CATEGORIES_SRC, encoding="utf-8", errors="replace").read())
    src = os.path.join(DUMP, "TaleWorlds.CampaignSystem", "DefaultItems.cs")
    text = open(src, encoding="utf-8", errors="replace").read()
    ids = dict(re.findall(r"_item(\w+)\s*=\s*Create\(\"(\w+)\"\)", text))
    for var, cat, value, food in re.findall(
            r"InitializeTradeGood\(_item(\w+),.*?DefaultItemCategories\.(\w+),\s*(\d+),[^\n]*?(isFood: true)?\);", text):
        if var in ids:
            items[ids[var]] = {"value": float(value), "food": bool(food), "category": category_ids.get(cat, cat.lower()),
                               "type": "goods"}
    for root in item_roots():
        for el in root.iter("Item"):
            iid = el.get("id")
            if not iid:
                continue
            value = el.get("value")
            horse = el.find(".//Horse")
            info = {
                "value": float(value) if value is not None else None,
                "food": (el.get("IsFood") or "").lower() == "true",
                "category": (el.get("item_category") or "").lower(),
                "type": (el.get("Type") or "").lower(),
            }
            if horse is not None:
                info["engine_value"] = float(horse_price(horse.attrib, el.get("appearance"), value))
            items[iid] = info
    engine_prices = {iid: info["engine_value"] for iid, info in items.items() if "engine_value" in info}
    for iid in engine_prices:
        items[iid]["value"] = float(capped_horse_price(iid, engine_prices))
    return items


def load_village_types():
    path = os.path.join(DUMP, "TaleWorlds.CampaignSystem.Settlements", "DefaultVillageTypes.cs")
    text = open(path, encoding="utf-8", errors="replace").read()
    names = dict(re.findall(r"_villageType(\w+)\s*=\s*Create\(\"(\w+)\"\)", text))
    if not names:
        names = dict(re.findall(r"VillageType(\w+)\s*=\s*\w+\(\"(\w+)\"\)", text))
    prods = {}
    for var, item, rate in re.findall(r"VillageType(\w+)\.Initialize\(.*?\(DefaultItems\.(\w+),\s*([\d.]+)f\)", text):
        prods.setdefault(var, []).append((item.lower(), float(rate)))
    for var, body in re.findall(r"AddProductions\(VillageType(\w+),\s*new\(string, float\)\[\d+\]\s*\{(.*?)\}\);", text, re.S):
        for item, rate in re.findall(r"\(\"(\w+)\",\s*([\d.]+)f\)", body):
            prods.setdefault(var, []).append((item, float(rate)))
    return {names.get(var, var): lst for var, lst in prods.items()}


def load_clans():
    owner = {}
    for path in [os.path.join(GAME, "SandBox", "ModuleData", "spclans.xml"),
                 os.path.join(TAOM_DATA, "characters", "clans.xml")]:
        for el in ET.parse(path).getroot().iter("Faction"):
            sf = el.get("super_faction")
            if el.get("id"):
                owner[el.get("id")] = sf.split(".", 1)[1] if sf else None
    return owner


def load_clan_cultures():
    from lxml import etree
    transformed = etree.XSLT(etree.parse(os.path.join(TAOM_DATA, "spclans.xslt")))(
        etree.parse(os.path.join(GAME, "SandBox", "ModuleData", "spclans.xml")))
    culture = {}
    for root in (transformed.getroot(), etree.parse(os.path.join(TAOM_DATA, "characters", "clans.xml")).getroot()):
        for el in root.iter("Faction"):
            if el.get("id") and el.get("culture"):
                culture[el.get("id")] = el.get("culture").replace("Culture.", "")
    return culture


def load_culture_feats():
    from lxml import etree
    transformed = etree.XSLT(etree.parse(os.path.join(TAOM_DATA, "spcultures.xslt")))(
        etree.parse(os.path.join(GAME, "SandBoxCore", "ModuleData", "spcultures.xml")))
    feats = {}
    for root in (transformed.getroot(), etree.parse(os.path.join(TAOM_DATA, "taom_spcultures.xml")).getroot()):
        for c in root.iter("Culture"):
            feats.setdefault(c.get("id"), []).extend(f.get("id") for f in c.iter("feat"))
    return feats


def decided_culture_feats(today):
    feats = {c: list(f) for c, f in today.items()}
    for culture, (add, remove) in DECIDED_FEATS.items():
        kept = [f for f in feats.get(culture, []) if f not in remove]
        feats[culture] = kept + [f for f in add if f not in kept]
    return feats


def load_kingdom_names():
    names = {}
    paths = [os.path.join(GAME, "SandBox", "ModuleData", "spkingdoms.xml")] + \
        glob.glob(os.path.join(TAOM_DATA, "*kingdom*.x*"))
    for path in paths:
        text = open(path, encoding="utf-8", errors="replace").read()
        for kid, name in re.findall(r"<Kingdom\s[^>]*?id=\"(\w+)\"[^>]*?\sname=\"([^\"]+)\"", text, re.S):
            names[kid] = strip_loc(name)
        for kid, name in re.findall(r"match=\"Kingdom\[@id='(\w+)'\]\".*?<xsl:attribute name=\"name\">([^<]+)</xsl:attribute>", text, re.S):
            names[kid] = strip_loc(name)
    return names


def load_settlements():
    root = ET.parse(os.path.join(GAME, "TAOM_Map", "ModuleData", "settlements.xml")).getroot()
    forts, villages = {}, []
    for s in root.iter("Settlement"):
        comps = s.find("Components")
        if comps is None:
            continue
        town, vil = comps.find("Town"), comps.find("Village")
        base = {"id": s.get("id"), "name": strip_loc(s.get("name")), "owner": (s.get("owner") or "").replace("Faction.", ""),
                "x": float(s.get("posX") or 0), "y": float(s.get("posY") or 0),
                "culture": (s.get("culture") or "").replace("Culture.", ""), "port": s.get("port_posX") is not None}
        if town is not None:
            levels = {}
            for b in town.iter("Building"):
                bid = b.get("id") or ""
                for key in ("fortifications", "roads_and_paths", "warehouse", "granary", "waterworks"):
                    if bid.endswith(key):
                        levels[key] = int(b.get("level") or 0)
            base.update({"castle": town.get("is_castle") == "true", "prosperity": float(town.get("prosperity") or 0),
                         "walls": levels.get("fortifications", 0), "roads": levels.get("roads_and_paths", 0),
                         "store_level": levels.get("granary" if town.get("is_castle") == "true" else "warehouse", 0),
                         "waterworks": levels.get("waterworks", 0), "villages": []})
            forts[base["id"]] = base
        elif vil is not None:
            base.update({"type": (vil.get("village_type") or "").replace("VillageType.", ""),
                         "hearth": float(vil.get("hearth") or 0), "bound": (vil.get("bound") or "").replace("Settlement.", "")})
            villages.append(base)
    for v in villages:
        if v["bound"] in forts:
            forts[v["bound"]]["villages"].append(v)
    return forts


def item_class(item, info):
    if info["category"] in HORSE_CATEGORIES:
        return "horse"
    if info["category"] in FOOD_STORE_CATEGORIES:
        return "food"
    if info["category"] in WAR_CATEGORIES:
        return "war"
    return "trade"


def feat_factor(feats, item, info, is_castle=False):
    cls = item_class(item, info)
    category = info["category"]
    total = 0.0
    for feat in feats:
        effect = FEAT_EFFECTS.get(feat)
        if effect is None:
            continue
        bonus, scope = effect
        if (scope == "all" or scope == cls or (scope == "grain" and category == "grain")
                or (scope == "khuzait_animal" and category in KHUZAIT_ANIMAL)
                or (scope == "food_war" and cls in ("food", "war")) or (scope == "castle" and is_castle)):
            total += bonus
    return total


OUT_KEYS = ("food", "war", "trade", "horses", "horse_value", "food_units")


def village_output(v, roads_factor, prods, items, castle_bonus=0.0, feats=(), is_castle=False):
    base_mult = production_multiplier(v["hearth"])
    out = dict.fromkeys(OUT_KEYS, 0.0)
    for item, rate in prods.get(v["type"], []):
        info = items.get(item)
        if info is None:
            continue
        cls = item_class(item, info)
        factor = 1.0 + roads_factor + castle_bonus + feat_factor(feats, item, info, is_castle)
        amount = rate * base_mult * factor
        if cls == "horse":
            out["horses"] += amount
            out["horse_value"] += amount * (info["value"] or 0.0)
            continue
        if info["value"] is None:
            continue
        if cls == "food":
            out["food_units"] += amount
        out[cls] += amount * info["value"]
    return out


def fort_output(f, prods, items, castle_bonus=0.0, feats=()):
    total = dict.fromkeys(OUT_KEYS, 0.0)
    bonus = castle_bonus if f["castle"] else 0.0
    for v in f["villages"]:
        for k, val in village_output(v, ROADS[f["roads"]], prods, items, bonus, feats, f["castle"]).items():
            total[k] += val
    total["war_total"] = total["war"] + total["horse_value"]
    total["weighted"] = WEIGHTS["food"] * total["food"] + WEIGHTS["war"] * total["war_total"] + WEIGHTS["trade"] * total["trade"]
    total["raw"] = total["food"] + total["war_total"] + total["trade"]
    return total


def war_pairs(dipl, wotr, live):
    phase2 = wotr.get("phase2", {})
    pairs = set()
    for war in phase2.get("wars", []):
        if war["attacker"] in live and war["defender"] in live:
            pairs.add(frozenset((war["attacker"], war["defender"])))
    if phase2.get("autoWarBetweenHostileTiers", False):
        for r in dipl["relationships"]:
            if r["tier"] == "Hostile" and r["kingdomA"] in live and r["kingdomB"] in live:
                pairs.add(frozenset((r["kingdomA"], r["kingdomB"])))
    return pairs


def exposure(f, enemies, gap):
    if not enemies:
        return None, None
    d, nearest = min(((dist(f, e), e) for e in enemies), key=lambda t: t[0])
    return d / gap, nearest


def gateway(f, crowns, enemies, gap, reach=GATEWAY_REACH_GAPS, detour=GATEWAY_DETOUR):
    tol = 1e-9
    near = [e for e in enemies if dist(e, f) / gap <= reach + tol]
    screened = []
    for c in crowns:
        if c["id"] == f["id"]:
            continue
        d_fc = dist(f, c)
        for e in near:
            d_ec = dist(e, c)
            if d_fc < d_ec and dist(e, f) + d_fc <= detour * d_ec * (1 + tol):
                screened.append(c["id"])
                break
    return sorted(screened)


def town_gap(forts):
    towns = [f for f in forts.values() if not f["castle"]]
    return median([min(dist(a, b) for b in towns if b is not a) for a in towns])


def load_context(feat_mode="decided"):
    forts = load_settlements()
    clans, cultures = load_clans(), load_clan_cultures()
    for f in forts.values():
        f["kingdom"] = clans.get(f["owner"])
        f["owner_culture"] = cultures.get(f["owner"])
    today = load_culture_feats()
    cfg = json.load(open(os.path.join(MODULE_DATA, "settlement_food", "settlement_food_config.json")))
    sides = json.load(open(os.path.join(MODULE_DATA, "execution", "alignment.json"), encoding="utf-8"))
    dipl = json.load(open(os.path.join(MODULE_DATA, "diplomacy", "diplomacy.json"), encoding="utf-8"))
    wotr = json.load(open(os.path.join(MODULE_DATA, "diplomacy", "war_of_the_ring.json"), encoding="utf-8"))
    live = {f["kingdom"] for f in forts.values() if f["kingdom"]}
    return {"forts": forts, "items": load_items(), "prods": load_village_types(), "cfg": cfg,
            "fort_production": load_fort_production(), "free_cultures": load_free_garrison_cultures(),
            "names": load_kingdom_names(), "tiers": json.load(open(TIERS_PATH, encoding="utf-8")),
            "sides": sides, "pairs": war_pairs(dipl, wotr, live), "gap": town_gap(forts),
            "feats_today": today, "feats": decided_culture_feats(today) if feat_mode == "decided" else today,
            "feat_mode": feat_mode}


def default_castle_bonus(ctx):
    fp = ctx["fort_production"]
    return fp["castleVillageBonus"] if fp["enabled"] else 0.0


def fort_goods(ctx, f, castle_bonus=None, feats=None):
    """Goods per day of a fort at the start: the castle bonus applies to a castle whose base garrison reaches the
    floor of fort_production.json. castle_bonus None means the shipped bonus (0 when the file switches it off)."""
    garrison = BASE_GARRISON["castle" if f["castle"] else "town"]
    if castle_bonus is None:
        castle_bonus = default_castle_bonus(ctx)
    bonus = castle_bonus if castle_bonus_active(f["castle"], garrison, False, ctx["fort_production"]["castleMinGarrisonMen"]) else 0.0
    feats = ctx["feats"] if feats is None else feats
    return fort_output(f, ctx["prods"], ctx["items"], bonus, feats.get(f["owner_culture"], []))


def data_gaps(forts, prods, items):
    """What the tables lack for the village types in use: a type with no production list, and a produced item that is
    missing or has no price. A gap would otherwise count as zero goods."""
    gaps = []
    used = sorted({v["type"] for f in forts.values() for v in f["villages"]})
    for vtype in used:
        if not prods.get(vtype):
            gaps.append(f"village type {vtype!r}: no production list")
    produced = sorted({item for vtype in used for item, _ in prods.get(vtype, [])})
    for item in produced:
        if item not in items:
            gaps.append(f"production item {item!r}: not found in any item file or engine table")
        elif items[item]["value"] is None:
            gaps.append(f"production item {item!r}: no value")
    return gaps


def tier_of(ctx, f):
    t = ctx["tiers"].get(f["kingdom"], {})
    if f["id"] in t.get("crown", []):
        return "crown"
    if f["id"] in t.get("key", []):
        return "key"
    return "standard"


def analyse(ctx, castle_bonus=None):
    forts, cfg, gap = ctx["forts"], ctx["cfg"], ctx["gap"]
    if castle_bonus is None:
        castle_bonus = default_castle_bonus(ctx)
    clock = load_siege_clock()
    rows = []
    for f in forts.values():
        if not f["kingdom"]:
            continue
        hearths = [v["hearth"] for v in f["villages"]]
        garrison = BASE_GARRISON["castle" if f["castle"] else "town"]
        store = food_store(f["castle"], f["store_level"], cfg)
        free = f["owner_culture"] in ctx["free_cultures"]
        enemies = [o for o in forts.values() if o["kingdom"] and frozenset((f["kingdom"], o["kingdom"])) in ctx["pairs"]]
        crowns = [o for o in forts.values() if o["kingdom"] == f["kingdom"] and tier_of(ctx, o) != "standard"]
        exp_gaps, nearest = exposure(f, enemies, gap)
        rows.append({
            "f": f, "id": f["id"], "name": f["name"], "kingdom": f["kingdom"], "side": ctx["sides"].get(f["kingdom"], "neutral"),
            "castle": f["castle"], "tier": tier_of(ctx, f), "out": fort_goods(ctx, f, castle_bonus),
            "engine_term": engine_value_term(engine_value(f["castle"], f["prosperity"], hearths, f["port"])),
            "food_balance": fort_food_balance(not f["castle"], f["prosperity"], hearths, cfg, 0, f["waterworks"]),
            "free_garrison": free, "store": store,
            "siege_days": siege_days(store, f["prosperity"], garrison, cfg, 1.0, f["waterworks"], free),
            "siege_days_clock": clock_siege_days(f["castle"], store, f["prosperity"], garrison, cfg,
                                                  clock, f["waterworks"], free),
            "exposure": exp_gaps, "nearest": nearest, "gateway": gateway(f, crowns, enemies, gap)})
    by_kingdom = {}
    for r in rows:
        by_kingdom.setdefault(r["kingdom"], []).append(r)
    for k, mine in by_kingdom.items():
        econ_ref = median([r["out"]["weighted"] for r in mine])
        term_ref = median([r["engine_term"] for r in mine]) or 1.0
        crown_ids = ctx["tiers"].get(k, {}).get("crown", [])
        for r in mine:
            r["econ_ref"] = econ_ref
            r["econ_raw"] = r["out"]["weighted"] / econ_ref if econ_ref > 0 else 0.0
            r["econ_index"] = production_index(r["out"]["weighted"], econ_ref, r["tier"])
            r["engine_index"] = r["engine_term"] / term_ref
            crown_forts = [forts[c] for c in crown_ids if c in forts]
            r["gaps_crown"] = min((dist(r["f"], c) for c in crown_forts), default=float("nan")) / gap
        mine.sort(key=lambda r: -r["engine_term"])
        for i, r in enumerate(mine):
            r["engine_rank"] = i + 1
    return {"rows": rows, "by_kingdom": by_kingdom, "castle_bonus": castle_bonus}


def castle_sweep(ctx, kingdom):
    mine = [f for f in ctx["forts"].values() if f["kingdom"] == kingdom]
    out = []
    for bonus in CASTLE_BONUS_SWEEP:
        vals = [(f, fort_goods(ctx, f, bonus)) for f in mine]
        castles = [o["raw"] for f, o in vals if f["castle"]]
        towns = [o["raw"] for f, o in vals if not f["castle"]]
        all_out = sum(o["raw"] for f, o in vals)
        goods_ratio = median(castles) / median(towns) if castles and towns and median(towns) > 0 else float("nan")
        out.append({"bonus": bonus, "castle_share": sum(castles) / all_out if all_out else 0.0, "goods_ratio": goods_ratio})
    return out


CSV_FIELDS = ["id", "name", "kingdom", "kingdom_name", "side", "type", "tier", "owner_culture", "village_count", "villages",
              "prosperity", "walls", "food_goods", "war_goods_iron_wood", "horse_count", "horse_value", "war_goods_total",
              "trade_goods", "gold_value", "food_units", "weighted", "kingdom_median_weighted", "production_index_raw",
              "production_index", "engine_value_term", "engine_value_index", "engine_rank",
              "exposure_gaps", "nearest_at_war_fort", "nearest_at_war_kingdom", "gateway_count", "gateway_forts",
              "food_surplus", "food_surplus_feeds_men", "store", "siege_days_today", "siege_days_clock", "x", "y"]


def csv_row(ctx, r):
    f, o = r["f"], r["out"]
    return {"id": r["id"], "name": r["name"], "kingdom": r["kingdom"], "kingdom_name": ctx["names"].get(r["kingdom"], r["kingdom"]),
            "side": r["side"], "type": "castle" if r["castle"] else "town", "tier": r["tier"],
            "owner_culture": f["owner_culture"], "village_count": len(f["villages"]),
            "villages": "; ".join(f'{v["id"]}:{v["name"]}:{v["type"]}:{int(v["hearth"])}' for v in f["villages"]),
            "prosperity": round(f["prosperity"]), "walls": f["walls"], "food_goods": round(o["food"], 1),
            "war_goods_iron_wood": round(o["war"], 1), "horse_count": round(o["horses"], 2),
            "horse_value": round(o["horse_value"], 1), "war_goods_total": round(o["war_total"], 1),
            "trade_goods": round(o["trade"], 1), "gold_value": round(o["raw"], 1), "food_units": round(o["food_units"], 1),
            "weighted": round(o["weighted"], 1), "kingdom_median_weighted": round(r["econ_ref"], 1),
            "production_index_raw": round(r["econ_raw"], 3), "production_index": round(r["econ_index"], 3),
            "engine_value_term": round(r["engine_term"], 3), "engine_value_index": round(r["engine_index"], 3),
            "engine_rank": r["engine_rank"],
            "exposure_gaps": "" if r["exposure"] is None else round(r["exposure"], 2),
            "nearest_at_war_fort": r["nearest"]["id"] if r["nearest"] else "",
            "nearest_at_war_kingdom": r["nearest"]["kingdom"] if r["nearest"] else "",
            "gateway_count": len(r["gateway"]), "gateway_forts": " ".join(r["gateway"]),
            "food_surplus": round(r["food_balance"], 1),
            "food_surplus_feeds_men": round(r["food_balance"] * ctx["cfg"]["garrisonFoodDivisor"]),
            "store": r["store"], "siege_days_today": round(r["siege_days"], 1),
            "siege_days_clock": round(r["siege_days_clock"], 1), "x": f["x"], "y": f["y"]}


CSS = """
body{font:14px/1.45 system-ui,Segoe UI,sans-serif;margin:24px auto;max-width:1500px;padding:0 16px;color:#1d232b;background:#fbfaf7}
h1{font-size:22px;margin:0 0 4px}h2{font-size:17px;margin:28px 0 8px;border-bottom:1px solid #d9d4c7;padding-bottom:4px}
p,li{max-width:980px}.sub{color:#5b6470;margin:0 0 16px}
table{border-collapse:collapse;width:100%;font-size:13px;background:#fff}th,td{padding:5px 7px;border-bottom:1px solid #e6e1d6;text-align:right;vertical-align:top}
th{background:#f1ede3;position:sticky;top:0;font-weight:600}td.l,th.l{text-align:left}
.vil{color:#5b6470;font-size:12px}.crown{background:#fff3cf}.key{background:#f2f7ea}
.tag{display:inline-block;padding:0 6px;border-radius:9px;font-size:11px;font-weight:600}
.t-crown{background:#e9b949;color:#3a2a00}.t-key{background:#9cc27a;color:#1f3010}.t-standard{background:#e3e0d8;color:#444}
.up{color:#1f7a3a;font-weight:600}.down{color:#a3322a;font-weight:600}.warn{color:#a3322a;font-weight:600}
.box{background:#fff;border:1px solid #e6e1d6;border-radius:6px;padding:10px 14px;margin:10px 0;max-width:980px}
.wrap{overflow-x:auto}small{color:#5b6470}nav{display:flex;flex-wrap:wrap;gap:4px 12px}nav a{white-space:nowrap}
"""


def fmt(x, d=0):
    if x is None or (isinstance(x, float) and math.isnan(x)):
        return "-"
    return f"{x:,.{d}f}"


def kingdom_table(ctx, mine):
    e = html.escape
    forts = ctx["forts"]
    rows = []
    for r in mine:
        f, o = r["f"], r["out"]
        vil = ", ".join(f'{v["type"].replace("_", " ")} {int(v["hearth"])}' for v in f["villages"])
        near = r["nearest"]
        near_txt = f'{e(near["name"])} <small>{e(near["kingdom"])}</small>' if near else "none at war"
        gate = ", ".join(e(forts[c]["name"]) for c in r["gateway"])
        floored = " <small>(floor)</small>" if r["econ_index"] > r["econ_raw"] + 1e-9 else ""
        rows.append(
            f'<tr class="{r["tier"]}"><td>{r["engine_rank"]}</td>'
            f'<td class="l"><b>{e(r["name"])}</b> <span class="tag t-{r["tier"]}">{r["tier"]}</span><div class="vil">{e(vil)}</div></td>'
            f'<td class="l">{"castle" if r["castle"] else "town"}</td>'
            f'<td><b>{fmt(r["engine_index"], 2)}</b></td>'
            f'<td>{fmt(o["raw"])}</td><td>{fmt(o["food"])} / {fmt(o["war"])} / {fmt(o["trade"])}</td>'
            f'<td>{fmt(o["horses"], 1)} <small>({fmt(o["horse_value"])})</small></td>'
            f'<td>{fmt(r["econ_index"], 2)}{floored}</td><td>{fmt(f["prosperity"])}</td><td>{f["walls"]}</td>'
            f'<td>{fmt(r["food_balance"], 0)} <small>({fmt(r["food_balance"] * ctx["cfg"]["garrisonFoodDivisor"])})</small></td>'
            f'<td>{fmt(r["siege_days"], 1)}</td><td>{fmt(r["siege_days_clock"], 1)}</td>'
            f'<td>{fmt(r["exposure"], 2)} <div class="vil">{near_txt}</div></td>'
            f'<td>{len(r["gateway"])}<div class="vil">{gate}</div></td>'
            f'<td>{fmt(r["gaps_crown"], 1)}</td></tr>')
    head = ('<tr><th>#</th><th class="l">Settlement and villages (type, hearth)</th><th class="l">Type</th>'
            '<th>Engine value index</th><th>Goods/day</th><th>Food / war (iron, wood) / trade</th><th>Horses/day (value)</th>'
            '<th>Production index</th><th>Prosperity</th><th>Walls</th><th>Food surplus (feeds)</th><th>Siege days today</th>'
            '<th>Food-out day with the siege clock config</th><th>Exposure (gaps, nearest fort at war)</th><th>Gateway (crown and key forts screened)</th>'
            '<th>Gaps from crown</th></tr>')
    return f'<div class="wrap"><table><thead>{head}</thead><tbody>{"".join(rows)}</tbody></table></div>'


def column_notes(ctx, res):
    return (f'<p><small><b>#</b>: rank by the engine value term. '
            f'<b>Engine value index</b>: the engine value term without the geography factor, indexed to the kingdom median. '
            f'<b>Goods/day</b>: denars at base price after Roads and Paths, the castle village bonus '
            f'(+{int(res["castle_bonus"] * 100)}%, castles whose garrison reaches the floor of fort_production.json, no siege) and the culture feats ({ctx["feat_mode"]} set). '
            f'<b>Food</b>: only categories with BonusToFoodStores; livestock is trade. <b>Horses</b>: count, and in brackets their value at the engine '
            f'price with tier 2 and 3 horses at the tier 1 price; the value counts as war goods. <b>Production index</b>: weighted goods '
            f'(food &times;2, war goods and horses &times;1.5, trade &times;1) over the kingdom median, floored at 1.0 for crown and key forts. '
            f'<b>Food surplus</b>: food per day with no garrison, and in brackets the garrison it feeds. <b>Siege days</b>: full store over daily '
            f'use with the base garrison (400 town, 200 castle) and Waterworks; the second column adds the town ration and the town store bonus '
            f'of siege_clock.json (castles unchanged). <b>Exposure</b>: straight-line distance in median town gaps '
            f'({fmt(ctx["gap"], 1)} map units) to the nearest fort of a kingdom at war from day 44. <b>Gateway</b>: own crown and key forts C '
            f'this fort screens from a fort E at war within 4 gaps of it: d(E,F) + d(F,C) &le; 1.2 &times; d(E,C) and d(F,C) &lt; d(E,C). '
            f'The game measures path length on the navigation mesh, not straight lines.</small></p>')


def render_kingdom_page(ctx, res, kingdom):
    e = html.escape
    mine = res["by_kingdom"][kingdom]
    name = ctx["names"].get(kingdom, kingdom)
    towns = [r for r in mine if not r["castle"]]
    castles = [r for r in mine if r["castle"]]
    tiers = ctx["tiers"].get(kingdom, {"crown": [], "key": []})
    forts = ctx["forts"]
    crown_names = " and ".join(forts[c]["name"] for c in tiers["crown"])
    key_names = ", ".join(forts[c]["name"] for c in tiers["key"])
    eng_ratio = median([r["engine_index"] for r in castles]) / median([r["engine_index"] for r in towns]) if castles and towns else None
    sweep = castle_sweep(ctx, kingdom)
    by_bonus = {s["bonus"]: s for s in sweep}
    base, chosen = by_bonus[0.0], by_bonus[res["castle_bonus"]] if res["castle_bonus"] in by_bonus else None
    sweep_rows = "".join(
        f'<tr{" class=key" if s["bonus"] == res["castle_bonus"] else ""}><td>+{int(round(s["bonus"] * 100))}%'
        f'{" (decided)" if s["bonus"] == res["castle_bonus"] else ""}</td><td>{fmt(s["goods_ratio"], 2)}</td><td>{fmt(s["castle_share"] * 100, 0)}%</td></tr>' for s in sweep)
    today_ctx = dict(ctx, feats=ctx["feats_today"])
    trait_rows = []
    for k, culture, text in (("empire_w", "gondor", "food +15% (BonusToFoodStores goods: grain, fish, olives, cheese, butter, grapes, dates)"),
                             ("vlandia", "vlandia", "horses +15% (every mount and pack animal)"),
                             ("khuzait", "khuzait", "no new trait; the vanilla Khuzait feat stays: +25% horse, mule, cow and sheep"),
                             ("isengard", "isengard", "war goods +40% (iron, hardwood)"),
                             ("empire_s", "mordor", "food +15% and war goods +15%, replacing Nurn Farmlands (grain +20%)"),
                             ("erebor", "erebor", "unchanged: Dwarven Industry, all production +10%"),
                             ("gundabad", "gundabad", "unchanged: Plundered Stores, grain +15%")):
        ks = [f for f in forts.values() if f["kingdom"] == k]
        now = sum(fort_goods(today_ctx, f, res["castle_bonus"])["raw"] for f in ks)
        new = sum(fort_goods(ctx, f, res["castle_bonus"])["raw"] for f in ks)
        trait_rows.append(f'<tr><td class="l">{e(ctx["names"].get(k, k))}</td><td class="l">{e(text)}</td>'
                          f'<td>{fmt(now)}</td><td>{fmt(new)}</td><td>{fmt((new / now - 1) * 100 if now else 0, 1)}%</td></tr>')
    town_days, castle_days = median([r["siege_days"] for r in towns]), median([r["siege_days"] for r in castles])
    town_days_r = median([r["siege_days_clock"] for r in towns])
    fed = median([r["food_balance"] * ctx["cfg"]["garrisonFoodDivisor"] for r in castles])
    ports = sum(1 for f in forts.values() if f["port"])
    all_goods = sum(r["out"]["raw"] for r in mine)
    horse_share = sum(r["out"]["horse_value"] for r in mine) / all_goods if all_goods else 0.0
    floored = [r for r in mine if r["econ_index"] > r["econ_raw"] + 1e-9]
    exposed = sorted([r for r in mine if r["exposure"] is not None], key=lambda r: r["exposure"])[:3]
    gates = sorted(mine, key=lambda r: -len(r["gateway"]))[:3]
    top = mine[:10]
    return f"""<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>{e(name)}: settlement values</title><style>{CSS}</style></head><body>
<h1>{e(name)}: settlement values</h1>
<p class="sub">Computed {len(mine)} fortifications ({len(towns)} towns, {len(castles)} castles) from TAOM_Map settlements.xml and the v1.5.7 engine formulas. Script: tools/sim/siege_ai/settlement_values.py. Start-of-game data; a running campaign changes hearth and prosperity.</p>

<div class="box"><b>Value columns.</b> The engine value index leaves out the engine geography factor. The production index is floored at 1.0 for crown and key forts.
Tiers: {e(crown_names) or "none"} crown; {e(key_names) or "none"} key; the rest standard. The weights the AI uses are in the ladder simulator (ladder_sim.py), not here.
Production weights: food &times;2 (BonusToFoodStores goods only), war goods &times;1.5 (iron, hardwood and horses), trade &times;1 (livestock is trade).
Scenario: castle village bonus +{int(res["castle_bonus"] * 100)}% and the decided kingdom traits.</div>

<h2>1. The ranked list</h2>
{column_notes(ctx, res)}
{kingdom_table(ctx, mine)}

<h2>2. Castles against towns</h2>
<p>The engine value term of a median {e(name)} castle is <b>{fmt(eng_ratio * 100, 0) if eng_ratio is not None else "-"}%</b> of a median town's. The gap comes from the base value: 250,000 for a castle and 750,000 for a town, before prosperity.</p>
<p>With horses priced, the median castle's villages make <b>{fmt(base["goods_ratio"] * 100, 0)}%</b> of a median town's goods with no castle bonus, and <b>{fmt(chosen["goods_ratio"] * 100, 0) if chosen else "-"}%</b> with the decided +{int(res["castle_bonus"] * 100)}%. Castles make {fmt(base["castle_share"] * 100, 0)}% of {e(name)}'s goods today and {fmt(chosen["castle_share"] * 100, 0) if chosen else "-"}% with the bonus.</p>
<p>The table sweeps the castle village bonus. The bonus applies only while the castle's garrison reaches the floor of fort_production.json and it has no siege; this start-of-game table assumes both. The owner clan takes each village's trade tax (DefaultClanFinanceModel, lines 420 and 472), so the bonus raises castle lords' income; castle village goods go to the trade-bound town's market, not into the castle.</p>
<table style="max-width:760px"><thead><tr><th>Castle village bonus</th><th>Castle / town goods (medians)</th><th>Castles' share of goods</th></tr></thead><tbody>{sweep_rows}</tbody></table>

<h2>3. Kingdom production traits (decided)</h2>
<p>The engine applies culture feats by the <b>owner clan's culture</b> (DefaultVillageProductionCalculatorModel, lines 55-70; TaomVillageProductionModel), so a captured fort produces with its new owner's traits. Goods per day in denars for the whole kingdom, with the castle bonus in both columns.</p>
<table style="max-width:980px"><thead><tr><th class="l">Kingdom</th><th class="l">Trait</th><th>Goods/day, feats today</th><th>Goods/day, decided</th><th>Change</th></tr></thead><tbody>{"".join(trait_rows)}</tbody></table>
<p>A food trait on goods does not feed the fort. A fort's own food comes from a second engine path: (hearth level + 1) &times; {ctx["cfg"]["villageFoodMultiplier"]} per village (TAOM villageFoodMultiplier), whatever the village makes.</p>

<h2>4. Findings from the run</h2>
<ul>
<li><b>Siege days.</b> Median food-out day with today's food use: towns {fmt(town_days, 1)}, castles {fmt(castle_days, 1)}. With the shipped siege_clock.json (town ration and town store bonus): towns {fmt(town_days_r, 1)}. The assault odds start to decay 4 days after that, so a siege ends a few days later.</li>
<li><b>Food does not limit a garrison's size in peace.</b> The median castle's surplus feeds about {fmt(fed)} men; the base castle garrison is 200.</li>
<li><b>Horses are {fmt(horse_share * 100, 0)}% of {e(name)}'s goods value</b> at the capped engine price.</li>
<li><b>Floor.</b> {len(floored)} crown or key fort(s) sit below the kingdom median and take the 1.0 floor: {e(", ".join(r["name"] for r in floored)) or "none"}.</li>
<li><b>Most exposed:</b> {e("; ".join(f'{r["name"]} {fmt(r["exposure"], 2)} gaps from {r["nearest"]["name"]}' for r in exposed)) or "none at war"}.
<b>Top gateways:</b> {e("; ".join(f'{r["name"]} screens {len(r["gateway"])}' for r in gates))}.</li>
<li><b>Ports.</b> {ports} settlement(s) in TAOM_Map declare a port. The engine reads a port only from a port_posX attribute (Settlement.cs, line 969), so the port factor (&times;1.2) never applies.</li>
</ul>

<h2>5. Top ten by the engine value term</h2>
<ol>{"".join(f'<li>{e(r["name"])} ({r["tier"]}, {"castle" if r["castle"] else "town"}): {fmt(r["engine_index"], 2)}</li>' for r in top)}</ol>

<h2>6. Still open</h2>
<ol>
<li>The town siege store size for the 42-day town: the siege track.</li>
</ol>
<p><small>Left out: the engine geography factor (by design), market prices, perks, workshops, and building effects other than Roads and Paths, Warehouse, Granary and Waterworks. The simulator shows what the design intends; a campaign run must still confirm what the game does.</small></p>
</body></html>"""


def render_all_page(ctx, res):
    e = html.escape
    by = res["by_kingdom"]
    order = sorted(by, key=lambda k: ({"free": 0, "evil": 1}.get(ctx["sides"].get(k, "neutral"), 2), ctx["names"].get(k, k)))
    summary, sections, nav = [], [], []
    for k in order:
        mine = by[k]
        name = ctx["names"].get(k, k)
        tot = {key: sum(r["out"][key] for r in mine) for key in ("food", "war", "horses", "horse_value", "trade", "raw", "weighted")}
        towns = [r for r in mine if not r["castle"]]
        castles = [r for r in mine if r["castle"]]
        ratio = (median([r["out"]["raw"] for r in castles]) / median([r["out"]["raw"] for r in towns])) if castles and towns else None
        exp = [r["exposure"] for r in mine if r["exposure"] is not None]
        enemies = sorted({ctx["names"].get(x, x) for p in ctx["pairs"] if k in p for x in p if x != k})
        nav.append(f'<a href="#{k}">{e(name)}</a>')
        summary.append(f'<tr><td class="l"><a href="#{k}">{e(name)}</a> <small>{k}</small></td><td class="l">{ctx["sides"].get(k, "neutral")}</td>'
                       f'<td>{len(towns)}/{len(castles)}</td><td>{fmt(tot["food"])}</td><td>{fmt(tot["war"])}</td>'
                       f'<td>{fmt(tot["horses"], 1)} <small>({fmt(tot["horse_value"])})</small></td><td>{fmt(tot["trade"])}</td>'
                       f'<td>{fmt(tot["raw"])}</td><td>{fmt(tot["weighted"])}</td><td>{fmt(ratio, 2)}</td>'
                       f'<td>{fmt(median(exp), 2) if exp else "-"}</td><td>{len(enemies)}</td></tr>')
        tiers = ctx["tiers"].get(k, {"crown": [], "key": []})
        sections.append(f'<h2 id="{k}">{e(name)} <small>({k}, {ctx["sides"].get(k, "neutral")}; crown '
                        f'{e(", ".join(ctx["forts"][c]["name"] for c in tiers["crown"]))}; key '
                        f'{e(", ".join(ctx["forts"][c]["name"] for c in tiers["key"])) or "none"}; at war from day 44 with '
                        f'{e(", ".join(enemies)) or "nobody"})</small></h2>' + kingdom_table(ctx, mine))
    return f"""<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Settlement values, every kingdom</title><style>{CSS}</style></head><body>
<h1>Settlement values, every kingdom</h1>
<p class="sub">{len(res["rows"])} fortifications in {len(by)} kingdoms from TAOM_Map settlements.xml and the v1.5.7 engine formulas. Script: tools/sim/siege_ai/settlement_values.py --all. Castle village bonus +{int(res["castle_bonus"] * 100)}%, {ctx["feat_mode"]} culture feats. Start-of-game data.</p>
<nav>{"".join(nav)}</nav>
<h2>Kingdom totals (goods per day, denars at base price)</h2>
<div class="wrap"><table><thead><tr><th class="l">Kingdom</th><th class="l">Side</th><th>Towns/castles</th><th>Food</th><th>War (iron, wood)</th><th>Horses/day (value)</th><th>Trade</th><th>Gold value</th><th>Weighted</th><th>Castle/town goods (medians)</th><th>Median exposure (gaps)</th><th>Kingdoms at war</th></tr></thead><tbody>{"".join(summary)}</tbody></table></div>
{column_notes(ctx, res)}
{"".join(sections)}
</body></html>"""


def write_csv(ctx, res, path):
    rows = sorted(res["rows"], key=lambda r: (r["kingdom"], r["engine_rank"]))
    with open(path, "w", newline="", encoding="utf-8") as fh:
        w = csv.DictWriter(fh, fieldnames=CSV_FIELDS)
        w.writeheader()
        for r in rows:
            w.writerow(csv_row(ctx, r))


def write_kingdom_page(ctx, res, kingdom, path):
    """Renders first and opens the file after, so a wrong kingdom id leaves an existing file alone."""
    if kingdom not in res["by_kingdom"]:
        raise ValueError(f"unknown kingdom {kingdom!r}; known: {', '.join(sorted(res['by_kingdom']))}")
    text = render_kingdom_page(ctx, res, kingdom)
    with open(path, "w", encoding="utf-8") as fh:
        fh.write(text)


def main(argv=None):
    ap = argparse.ArgumentParser()
    ap.add_argument("--all", action="store_true", help="write fort_values.csv and all-kingdoms.html into --out-dir")
    ap.add_argument("--out-dir")
    ap.add_argument("--kingdom", default="empire_w")
    ap.add_argument("--out", help="one kingdom's page")
    ap.add_argument("--castle-bonus", type=float, default=None,
                    help="castle village bonus; default is castleVillageBonus of fort_production.json (0 when its switch is off)")
    ap.add_argument("--feats", choices=["decided", "today"], default="decided")
    args = ap.parse_args(argv)
    if not args.all and not args.out:
        ap.error("give --all with --out-dir, or --out")
    missing = missing_live_data()
    if missing:
        print("ERROR: not on this machine:\n  " + "\n  ".join(missing), file=sys.stderr)
        return 2
    ctx = load_context(args.feats)
    gaps = data_gaps(ctx["forts"], ctx["prods"], ctx["items"])
    if gaps:
        print("ERROR: the data has gaps, so goods would count as zero:\n  " + "\n  ".join(gaps), file=sys.stderr)
        return 2
    res = analyse(ctx, args.castle_bonus)
    if args.all:
        if not args.out_dir:
            ap.error("--all needs --out-dir")
        os.makedirs(args.out_dir, exist_ok=True)
        write_csv(ctx, res, os.path.join(args.out_dir, "fort_values.csv"))
        with open(os.path.join(args.out_dir, "all-kingdoms.html"), "w", encoding="utf-8") as fh:
            fh.write(render_all_page(ctx, res))
        print(f'wrote {len(res["rows"])} forts in {len(res["by_kingdom"])} kingdoms to {args.out_dir}')
    if args.out:
        try:
            write_kingdom_page(ctx, res, args.kingdom, args.out)
        except ValueError as err:
            print(f"ERROR: {err}", file=sys.stderr)
            return 2
        for r in res["by_kingdom"][args.kingdom]:
            print(f'{r["engine_rank"]:>2} {r["name"]:<16} {"C" if r["castle"] else "T"} {r["tier"]:<8} '
                  f'eng={r["engine_index"]:.2f} raw={r["out"]["raw"]:.0f} econ={r["econ_index"]:.2f} '
                  f'exp={fmt(r["exposure"], 2)} gate={len(r["gateway"])} days={r["siege_days"]:.1f}/{r["siege_days_clock"]:.1f}')
    return 0


if __name__ == "__main__":
    sys.exit(main())
