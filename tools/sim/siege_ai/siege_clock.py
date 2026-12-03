#!/usr/bin/env python3
"""Siege clock simulator: on which day does an AI siege end, for every realm (read-only, #1688). No game process.

Run:
  python tools/sim/siege_ai/siege_clock.py                         median end day of a full town and a full castle, per realm
  python tools/sim/siege_ai/siege_clock.py --check                 exit 1 on a castle that outlasts the town, or a map median town outside 35 to 50
  python tools/sim/siege_ai/siege_clock.py --garrison-scale 1.5    what if: garrison men times 1.5
  python tools/sim/siege_ai/siege_clock.py --garrison-div 30       what if: men per food under siege (shipped: garrisonFoodDivisor)
  python tools/sim/siege_ai/siege_clock.py --town-bonus 900        what if: extra town store (shipped: townFoodStockBonus)
  python tools/sim/siege_ai/siege_clock.py --ration 0.25           what if: town prosperity food use under siege (shipped: townSiegeRation)
  python tools/sim/siege_ai/siege_clock.py --castle-base-food 18   what if: castle food per day in peace (moves the refill days, not the end day:
                                                                   production stops under siege, SettlementFoodService.cs:32-36)
  Exit 2: the live map, the game, the engine dump or lxml is not on this machine, or a usage error.

Read at run time, never typed in:
  Main/_Module/ModuleData/settlement_food/settlement_food_config.json  the food divisors, store limits and base food
  Main/_Module/ModuleData/configs/siege_clock.json                      starveClock, townSiegeRation, townFoodStockBonus
  Main/_Module/ModuleData/configs/battle_balance_config.json            the realms whose garrisons eat nothing (UpkeepFreeGarrisons)
  Main/_Module/ModuleData/configs/garrison_strength.json                the garrison size by the fort's rank (garrison_sim.py)
  tools/sim/siege_ai/fort_tiers.json, the culture files                 the rank of each fort, and the garrison traits of its owner (garrison_sim.py)
  Modules/TAOM_Map/ModuleData/settlements.xml and the clan files        every fort, its prosperity, walls, store and Waterworks level, its realm (settlement_values.py)

The model: one siege, hour by hour. The fort eats on the engine's daily tick; its garrison wounds and its morale fall while
it starves; the besieger builds a ram and a tower and asks each hour whether to assault. The fort starts with a full store
and a full garrison: the size limit of its rank and its owner's traits (garrison_sim.size_limit). The besieger is the weakest one that can still assault: 1.2 times
the defenders' power, and it never leaves, so the fort's own clock sets the end day. Left out: the besieger's food and
cohesion, market food, policies, perks, militia buildings, the player, ranged engines, the second tower of the PrepareAssault strategy, relief armies. Every formula cites the v1.5.7 dump (Campaign/TaleWorlds.CampaignSystem) or the TAOM file it ports.
"""
import argparse
import json
import math
import os
import sys
from dataclasses import dataclass

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import garrison_sim as gs  # noqa: E402
import settlement_values as sv  # noqa: E402

TOWN_END_DAY_RANGE = (35, 50)
HORIZON_DAYS = 400
GARRISON_STARVE_WOUND = 0.10     # DefaultPartyHealingModel.cs:136-139
STARVE_MORALE_STRENGTH = 0.7     # DefaultPartyMoraleModel.cs:38-41, :247-249; DefaultMilitaryPowerModel.cs:116-118
MILITIA_POWER = 0.6              # ASSUMPTION: one militia man counts 0.6 of a garrison man
STARVING_MARGIN = 0.01           # SiegeClockService.StarvingMarginPerDay
PREP_MAN_DAYS, RAM_MAN_DAYS, TOWER_MAN_DAYS = 48, 12, 16  # Native siegeengines.xml lines 9, 138, 20
AI_CHECKS_PER_HOUR = 1.0 / (0.25 * 0.65 * 2.0)  # DefaultMobilePartyAIModel.cs:16; MobilePartyAi.cs:321, 329

FOOD_CONFIG_PATH = os.path.join(sv.MODULE_DATA, "settlement_food", "settlement_food_config.json")


@dataclass(frozen=True)
class Knobs:
    """The food config plus the three siege clock values; every field comes from the shipped files or a what-if option."""
    cfg: dict
    ration: float
    town_bonus: float
    starve_clock: bool


def load_json(path):
    with open(path, encoding="utf-8-sig") as fh:
        return json.load(fh)


def shipped_knobs(overrides=None):
    """Knobs from the shipped config files; overrides: garrison_div, castle_base_food, town_bonus, ration."""
    over = {k: v for k, v in (overrides or {}).items() if v is not None}
    cfg = dict(load_json(FOOD_CONFIG_PATH))
    clock = sv.load_siege_clock()
    if "garrison_div" in over:
        cfg["garrisonFoodDivisor"] = over["garrison_div"]
    if "castle_base_food" in over:
        cfg["castleBaseFood"] = over["castle_base_food"]
    return Knobs(cfg=cfg,
                 ration=over.get("ration", clock["townSiegeRation"]),
                 town_bonus=over.get("town_bonus", clock["townFoodStockBonus"]),
                 starve_clock=bool(clock["starveClock"]))


def town_only(fort, knobs):
    """The ration and the store bonus apply to a town under siege; a castle keeps the full food term and its own store."""
    return (1.0, 0.0) if fort["castle"] else (knobs.ration, knobs.town_bonus)


def militia_equilibrium(prosperity):
    """DefaultSettlementMilitiaModel.cs:92 (+2), :98 (-0.025 x militia), :107 (+prosperity/1000)."""
    return (2.0 + prosperity / 1000.0) / 0.025


def store_cap(fort, knobs):
    """Town.FoodStocksUpperLimit, Town.cs:460-468, with Warehouse or Granary (settlement_values.food_store), plus the town bonus."""
    return sv.food_store(fort["castle"], fort["store_level"], knobs.cfg) + town_only(fort, knobs)[1]


def trait_food(fort, garrison, knobs):
    """Hungry Garrisons or Lean Rations: a line of its own on the garrison term that Waterworks does not scale (TaomSettlementFoodModel).
    A free garrison has none."""
    return 0.0 if fort["free_garrison"] else fort["food_trait"] * garrison / knobs.cfg["garrisonFoodDivisor"]


def siege_food_change(fort, prosperity, garrison, knobs):
    """DefaultSettlementFoodModel.cs:43-101 under siege: no village or land food (:68-82), only the eating, scaled by
    Waterworks, less the refund of a free garrison (TaomSettlementFoodModel.CalculateTownFoodStocksChange)."""
    return -sv.food_use(prosperity, garrison, knobs.cfg, town_only(fort, knobs)[0], fort["waterworks"], fort["free_garrison"]) \
        - trait_food(fort, garrison, knobs)


def garrison_starving(stock, food_change, fort, prosperity, knobs):
    """SettlementHelper.IsGarrisonStarving (SettlementHelper.cs:550-558) or, for a town on a ration, SiegeClockService.IsStarvingOnRation."""
    if stock > 0:
        return False
    meal = prosperity / knobs.cfg["prosperityFoodDivisor"]
    ration = town_only(fort, knobs)[0]
    if ration < 1.0 and food_change < -(ration * meal * (1.0 + sv.WATERWORKS[fort["waterworks"]])) - STARVING_MARGIN:
        return True
    return food_change < -meal


def settlement_advantage(walls, ram, towers):
    """DefaultCombatSimulationModel.cs:168-216, perks left out, walls intact."""
    num5 = 1.0 + 4.0 + (walls - 1)
    num6 = 1.0 + (0.25 if (ram or towers > 0) else 0.0) + (0.16 if ram else 0.0)
    num6 += 0.24 if towers > 1 else (0.16 if towers == 1 else 0.0)
    return num5 / num6


def assault_exponent(hours, ram, tower, starve_clock, since_foodout):
    """BesiegerCamp.cs:375-433: 0.8 - 0.02 x (hours past 96), x1.25 without a ram, x1.25 without a tower.
    The hours count from the siege start, or with starve_clock (Patch182_SiegeClock) from the day the fort's food ran out."""
    elapsed = (since_foodout if since_foodout is not None else 0.0) if starve_clock else hours
    e = 0.8 - ((elapsed - 96.0) * 0.02 if elapsed > 96.0 else 0.0)
    if not ram:
        e *= 1.25
    if not tower:
        e *= 1.25
    return e


def assault_chance_per_check(att, dfn, walls, ram, towers, max_progress, hours, starve_clock, since):
    """BesiegerCamp.cs:375-433: the chance that one AI check starts the assault."""
    if dfn <= 0:
        return 1.0
    adv = settlement_advantage(walls, ram, towers)
    ratio = att / (dfn * math.pow(adv, assault_exponent(hours, ram, towers > 0, starve_clock, since)))
    if ratio <= 1.0:
        return 0.0
    built = (1 if ram else 0) + towers
    ratio *= min(3, built) / 3.0
    num8 = max_progress + 0.25 * (5 - built)
    ratio *= 1.0 - 0.85 * num8 * num8
    return min(1.0, max(0.0, ratio * 0.1))


def defender_power(fort):
    return fort["garrison"] + MILITIA_POWER * militia_equilibrium(fort["prosperity"])


def weak_besieger(fort, mult=1.2):
    """The men of the weakest besieger that can still assault: mult times the defenders."""
    return mult * defender_power(fort)


def simulate(fort, besieger_men, knobs, horizon_days=HORIZON_DAYS):
    """One siege, hour by hour, until the assault: the day the food ran out, the day the siege ended (each None when it did
    not happen) and the prosperity at that time. fort: castle, prosperity, garrison, walls, store_level, waterworks, free_garrison, food_trait."""
    P = fort["prosperity"]
    G = float(fort["garrison"])
    wounded = 0.0
    M = militia_equilibrium(P)
    stock = store_cap(fort, knobs)
    A = float(besieger_men)
    speed = math.sqrt(max(A, 1.0)) / 24.0
    prep = ram = tower = 0.0
    no_assault = 1.0
    food_out = food_out_hour = None
    for h in range(horizon_days * 24):
        day = h // 24 + 1
        if prep < 1.0:
            prep = min(1.0, prep + speed / PREP_MAN_DAYS)
        elif ram < 1.0:
            ram = min(1.0, ram + speed / RAM_MAN_DAYS)
        elif tower < 1.0:
            tower = min(1.0, tower + speed / TOWER_MAN_DAYS)
        fc = siege_food_change(fort, P, G, knobs)
        starving = garrison_starving(stock, fc, fort, P, knobs)
        if h % 6 == 0 and starving:
            wounded = min(G, wounded + G * GARRISON_STARVE_WOUND / 4.0)
        if prep >= 1.0:
            g_pow = (G - wounded) * (STARVE_MORALE_STRENGTH if starving else 1.0)
            m_pow = M * MILITIA_POWER * (STARVE_MORALE_STRENGTH if stock <= 0 else 1.0)
            since = None if food_out_hour is None else float(h - food_out_hour)
            max_prog = ram if ram < 1.0 else (tower if tower < 1.0 else 0.0)
            p = assault_chance_per_check(A, g_pow + m_pow, fort["walls"], ram >= 1.0, 1 if tower >= 1.0 else 0,
                                         max_prog, float(h), knobs.starve_clock, since)
            no_assault *= (1.0 - p) ** AI_CHECKS_PER_HOUR
            if no_assault <= 0.5:
                return {"food_out": food_out, "end_day": day, "prosperity_end": P}
        if h % 24 == 23:
            stock = max(0.0, stock + fc)
            if stock <= 0:
                if food_out is None:
                    food_out, food_out_hour = day, h
                P = max(0.0, P + int(fc) * 0.5)
            M += 2.0 + P / 1000.0 - 0.025 * M
    return {"food_out": food_out, "end_day": None, "prosperity_end": P}


def end_day(fort, knobs):
    """The day a siege of a full fort ends against the weakest besieger; HORIZON_DAYS when nothing ends it."""
    return simulate(fort, weak_besieger(fort), knobs)["end_day"] or HORIZON_DAYS


def refill_days(fort, knobs):
    """Days to refill the store from empty at the pre-siege balance (production minus eating), None when it never fills."""
    hearths = [v["hearth"] for v in fort["villages"]]
    balance = sv.fort_food_balance(not fort["castle"], fort["prosperity"], hearths, knobs.cfg,
                                   fort["garrison"], fort["waterworks"], fort["free_garrison"]) - trait_food(fort, fort["garrison"], knobs)
    return balance, (store_cap(fort, knobs) / balance if balance > 0 else None)


def with_garrison(forts, scale, garrison_knobs, facts):
    """Every fort with its full garrison times scale, and its owner's food trait. facts: {fort id: {tier, traits}} (garrison_sim.live_realms)."""
    out = {}
    for fid, f in forts.items():
        tier, traits = facts[fid]["tier"], facts[fid]["traits"]
        out[fid] = dict(f, garrison=gs.size_limit(f["castle"], tier, garrison_knobs, traits) * scale, food_trait=traits.food)
    return out


class DataGap(Exception):
    """The live map lacks something that the garrison sizes need; the message holds one gap a line."""


def load_forts(garrison_scale=1.0):
    realms, gaps = gs.live_realms()
    if gaps:
        raise DataGap("\n  ".join(gaps))
    forts, clans = sv.load_settlements(), sv.load_clans()
    cultures, free = sv.load_clan_cultures(), sv.load_free_garrison_cultures()
    for f in forts.values():
        f["kingdom"], f["free_garrison"] = clans.get(f["owner"]), cultures.get(f["owner"]) in free
    facts = {fid: fact for _, of_realm in realms.values() for fid, fact in of_realm.items()}
    return with_garrison(forts, garrison_scale, gs.shipped(), facts)


def named_cases(forts, knobs):
    """The four cases of the siege clock sizing: a median Gondor town and castle (ranked by the food-only siege days), Minas Tirith, a small orc castle."""
    def days(f):
        return sv.siege_days(sv.food_store(f["castle"], f["store_level"], knobs.cfg), f["prosperity"],
                             f["garrison"], knobs.cfg)
    gondor = [f for f in forts.values() if f["kingdom"] == "empire_w"]
    towns = sorted([f for f in gondor if not f["castle"]], key=days)
    castles = sorted([f for f in gondor if f["castle"]], key=days)
    return {"median Gondor town": towns[len(towns) // 2], "median Gondor castle": castles[(len(castles) - 1) // 2],
            "Minas Tirith": forts["town_EW1"], "small orc castle": forts["castle_ES8"]}


def realm_medians(forts, knobs):
    """realm -> (town end days, castle end days), each list one entry per full fort."""
    by_realm = {}
    for f in forts.values():
        towns, castles = by_realm.setdefault(f["kingdom"] or "none", ([], []))
        (castles if f["castle"] else towns).append(end_day(f, knobs))
    return by_realm


def check(by_realm):
    """The reasons the clock misses its targets: a realm whose median castle siege outlasts its median town siege,
    or a map median town siege outside TOWN_END_DAY_RANGE. Empty when it holds."""
    problems = []
    for realm in sorted(by_realm):
        towns, castles = by_realm[realm]
        if towns and castles and sv.median(castles) > sv.median(towns):
            problems.append(f"{realm}: median castle siege {sv.median(castles):g} days is longer than its median town siege {sv.median(towns):g}")
    all_towns = [d for towns, _ in by_realm.values() for d in towns]
    if all_towns:
        low, high = TOWN_END_DAY_RANGE
        med = sv.median(all_towns)
        if not low <= med <= high:
            problems.append(f"map median town siege {med:g} days is outside {low} to {high}")
    return problems


def fmt(x):
    return "-" if x is None else (f"{x:g}" if isinstance(x, float) else str(x))


def table(head, rows):
    return ["| " + " | ".join(head) + " |", "|" + "---|" * len(head)] + ["| " + " | ".join(fmt(c) for c in r) + " |" for r in rows]


def report(forts, knobs, by_realm):
    mode = "the starve clock" if knobs.starve_clock else "vanilla assault clock (siege start)"
    lines = [f"siege clock: {mode}, town ration {knobs.ration:g}, town store bonus {knobs.town_bonus:g}, "
             f"garrison divisor {knobs.cfg['garrisonFoodDivisor']:g}, castle base food {knobs.cfg['castleBaseFood']:g}", "",
             "## Median end day of a full town and a full castle, per realm", ""]
    rows = [(r, len(t), sv.median(t) if t else None, len(c), sv.median(c) if c else None) for r, (t, c) in sorted(by_realm.items())]
    lines += table(["Realm", "Towns", "Town median", "Castles", "Castle median"], rows)
    towns = [d for t, _ in by_realm.values() for d in t]
    castles = [d for _, c in by_realm.values() for d in c]
    lines += ["", f"Map: {len(towns)} towns, median {fmt(sv.median(towns))}; {len(castles)} castles, median {fmt(sv.median(castles))}.", "",
              "## Named cases", ""]
    rows = []
    for name, f in named_cases(forts, knobs).items():
        r = simulate(f, weak_besieger(f), knobs)
        balance, refill = refill_days(f, knobs)
        rows.append((name, f["name"], store_cap(f, knobs), r["food_out"], r["end_day"],
                     f"{balance:+.1f}", None if refill is None else f"{refill:.0f}"))
    lines += table(["Case", "Fort", "Store cap", "Food out", "Ends", "Peace balance/day", "Days to refill"], rows)
    return "\n".join(lines)


def positive(text):
    value = float(text)
    if not math.isfinite(value) or value <= 0:
        raise argparse.ArgumentTypeError("must be a finite number above 0")
    return value


def non_negative(text):
    value = float(text)
    if not math.isfinite(value) or value < 0:
        raise argparse.ArgumentTypeError("must be a finite number, 0 or more")
    return value


def ration_value(text):
    value = non_negative(text)
    if value > 1:
        raise argparse.ArgumentTypeError("must be between 0 and 1")
    return value


def main(argv=None):
    ap = argparse.ArgumentParser(description="Median day on which an AI siege of a full town and of a full castle ends, per realm.")
    ap.add_argument("--check", action="store_true", help="exit 1 when a realm's castle siege outlasts its town siege or the map median town is outside 35 to 50")
    ap.add_argument("--garrison-scale", type=positive, default=1.0, metavar="F", help="multiply the garrison men")
    ap.add_argument("--garrison-div", type=positive, metavar="N", help="men that eat one food a day under siege (shipped: garrisonFoodDivisor)")
    ap.add_argument("--castle-base-food", type=non_negative, metavar="N", help="castle food production in peace (shipped: castleBaseFood)")
    ap.add_argument("--town-bonus", type=non_negative, metavar="N", help="extra town store (shipped: townFoodStockBonus)")
    ap.add_argument("--ration", type=ration_value, metavar="F", help="town prosperity food use under siege, 0 to 1 (shipped: townSiegeRation)")
    args = ap.parse_args(argv)
    missing = gs.ls.missing_data()
    if missing:
        print("ERROR: not on this machine:\n  " + "\n  ".join(missing), file=sys.stderr)
        return 2
    knobs = shipped_knobs({"garrison_div": args.garrison_div, "castle_base_food": args.castle_base_food,
                           "town_bonus": args.town_bonus, "ration": args.ration})
    try:
        forts = load_forts(args.garrison_scale)
    except DataGap as gap:
        print(f"ERROR: the map data has a gap:\n  {gap}", file=sys.stderr)
        return 2
    if {f["castle"] for f in forts.values()} != {True, False}:
        print("ERROR: the live map has no towns or no castles, so nothing was checked", file=sys.stderr)
        return 2
    by_realm = realm_medians(forts, knobs)
    if args.check:
        problems = check(by_realm)
        print("\n".join(problems) if problems else "siege clock check: every realm's castle siege is no longer than its town siege, and the map median town siege is in range")
        return 1 if problems else 0
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    print(report(forts, knobs, by_realm))
    return 0


if __name__ == "__main__":
    sys.exit(main())
