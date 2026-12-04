#!/usr/bin/env python3
"""Siege clock simulator: on which day does an AI siege end, for every realm (read-only, #1688). No game process.

Run:
  python tools/sim/siege_ai/siege_clock.py                         median end day of a full town and a full castle, per realm
  python tools/sim/siege_ai/siege_clock.py --check                 exit 1 on a castle that outlasts the town, or a map median town outside 35 to 50, with the engines and by hunger alone;
                                                                   on a strong camp that is in too early, a small realm without Last Stronghold, or a siege that outlasts its War Chronicle event
  python tools/sim/siege_ai/siege_clock.py --garrison-scale 1.5    what if: garrison men times 1.5
  python tools/sim/siege_ai/siege_clock.py --garrison-div 30       what if: men per food under siege (shipped: garrisonFoodDivisor)
  python tools/sim/siege_ai/siege_clock.py --town-bonus 900        what if: extra town store (shipped: townFoodStockBonus)
  python tools/sim/siege_ai/siege_clock.py --ration 0.25           what if: town prosperity food use under siege (shipped: townSiegeRation)
  python tools/sim/siege_ai/siege_clock.py --storm-caution 1.5      what if: the power on a fort's advantage in the storm rule (shipped: stormCaution)
  python tools/sim/siege_ai/siege_clock.py --caution-days 21 42     what if: the days on which the caution is down to 1, castle and town (shipped: stormCautionDaysCastle, -Town)
  python tools/sim/siege_ai/siege_clock.py --storm-earliest 10      what if: earliest day a fed castle may be stormed (shipped: stormEarliestDayCastle)
  python tools/sim/siege_ai/siege_clock.py --wall-hits 1            what if: the share of their hits on a wall that AI camps keep (shipped: aiWallHitFactor)
  python tools/sim/siege_ai/siege_clock.py --castle-base-food 18   what if: castle food per day in peace (moves the refill days, not the end day:
                                                                   production stops under siege, SettlementFoodService.cs:32-36)
  Exit 2: the live map, the game, the engine dump or lxml is not on this machine, or a usage error.

Read at run time, never typed in:
  Main/_Module/ModuleData/settlement_food/settlement_food_config.json  the food divisors, store limits and base food
  Main/_Module/ModuleData/configs/siege_clock.json                      starveClock, townSiegeRation, townFoodStockBonus, stormCaution, stormCautionDaysCastle, stormCautionDaysTown, stormEarliestDayCastle, aiWallHitFactor
  Main/_Module/ModuleData/configs/battle_balance_config.json            the realms whose garrisons eat nothing (UpkeepFreeGarrisons)
  Main/_Module/ModuleData/war_chronicle/war_chronicle.json, ChronicleService.cs  the targets of its siege events, and how long an event waits for a camp
  Main/_Module/ModuleData/configs/garrison_strength.json                the garrison size by the fort's rank (garrison_sim.py)
  tools/sim/siege_ai/fort_tiers.json, the culture files                 the rank of each fort, and the garrison traits of its owner, Last Stronghold too (garrison_sim.py)
  Modules/TAOM_Map/ModuleData/settlements.xml and the clan files        every fort, its prosperity, walls, store and Waterworks level, its realm (settlement_values.py)

The model: one siege, hour by hour. The fort eats on the engine's daily tick; its garrison wounds and its morale fall while
it starves; the besieger builds the engines of its strategy, breaks the walls with them and asks each hour whether to assault.
An AI camp takes one of three strategies at random (STRATEGIES), so a fort's end day is the middle one of three sieges. The fort starts with a full store
and a full garrison: the size limit of its rank and its owner's traits (garrison_sim.size_limit). The besieger is the weakest one that can still assault: 1.2 times
the defenders' power, and it never leaves, so the fort's own clock sets the end day. A table gives stronger camps too. Every shot
of an onager or a trebuchet is aimed at a wall, and the fort shoots no engine to pieces, so the walls fall on the earliest day they can.
Left out: the besieger's food and cohesion, market food, policies, perks, militia buildings, the player, the fort's engines, relief armies. Every formula cites the v1.5.7 dump (Campaign/TaleWorlds.CampaignSystem) or the TAOM file it ports.
"""
import argparse
import json
import math
import os
import re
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
STRONG_CAMPS = {3.0: ((14, None), (28, None)),  # times the defenders: the first and the last day on which the median castle, and the median town, may end
                5.0: ((10, 20), (20, 34))}
WALL_FIRE_DAYS = (28, 56)        # four trebuchets of an AI camp break walls of level 3 in so many days of fire
SMALL_REALM = 6                  # forts on day 1
STARVING_MARGIN = 0.01           # SiegeClockService.StarvingMarginPerDay
PREP_MAN_DAYS = 48               # Native siegeengines.xml line 9
MAN_DAYS = {"ram": 12, "tower": 16, "ballista": 8, "onager": 20, "trebuchet": 24}  # siegeengines.xml lines 138, 20, 39, 86, 119
WALL_DAMAGE_A_DAY = {"onager": 14 * 640 * 0.62, "trebuchet": 10 * 1360 * 0.58}  # shots x damage x hit chance, lines 82-88, 115-120; a ballista hits
                                                                                # no wall (BesiegerCamp.FindAttackableWallSectionWithHighestPriority)
WALL_POINTS = {1: 30000, 2: 50000, 3: 67000}  # DefaultWallHitPointCalculationModel.cs:24-34, both sections together
STRATEGIES = {                   # DefaultSiegeStrategyActionModel.cs:244-278, built in this order, one third each (DefaultSiegeEventModel.cs:348)
    "PrepareAssault": ("ram", "tower", "tower", "ballista", "ballista", "onager", "onager"),
    "BreachWalls": ("ram", "tower") + ("onager",) * 4,
    "WearOutDefenders": ("ram", "tower") + ("trebuchet",) * 4,
}
WEAKEST_CAMP = 1.2
CAMPS = (1.2, 1.5, 2.0, 2.5, 3.0, 3.5, 4.0, 5.0, 8.0)
RANGES = {"townSiegeRation": (0, 1), "townFoodStockBonus": (0, 100000), "besiegerSiegeForage": (0, 0.95), "stormCaution": (1, 3),
          "stormCautionDaysCastle": (0, 365), "stormCautionDaysTown": (0, 365), "stormEarliestDayCastle": (0, 60), "aiWallHitFactor": (0, 1)}  # SiegeClockConfigProvider
WHOLE = {"townFoodStockBonus", "stormCautionDaysCastle", "stormCautionDaysTown", "stormEarliestDayCastle"}  # int in SiegeClockConfig
AI_CHECKS_PER_HOUR = 1.0 / (0.25 * 0.65 * 2.0)  # DefaultMobilePartyAIModel.cs:16; MobilePartyAi.cs:321, 329

CHRONICLE_PATH = os.path.join(sv.MODULE_DATA, "war_chronicle", "war_chronicle.json")
CHRONICLE_SOURCE = os.path.join(sv.REPO, "Main", "Features", "WarChronicle", "Events", "ChronicleService.cs")
FOOD_CONFIG_PATH = os.path.join(sv.MODULE_DATA, "settlement_food", "settlement_food_config.json")


@dataclass(frozen=True)
class Knobs:
    """The food config plus the siege clock values; every field comes from the shipped files or a what-if option."""
    cfg: dict
    ration: float
    town_bonus: float
    starve_clock: bool
    storm_caution: float = 1.0
    caution_days_castle: int = 0
    caution_days_town: int = 0
    storm_earliest_castle: int = 0
    wall_hits: float = 1.0


def load_json(path):
    with open(path, encoding="utf-8-sig") as fh:
        return json.load(fh)


def checked(clock):
    """The siege clock config as the game takes it. The game puts the engine's value in place of a bad one, so a bad one is refused here."""
    if not isinstance(clock.get("starveClock"), bool):
        raise ValueError("siege_clock.json: starveClock must be true or false")
    for name, (low, high) in RANGES.items():
        value = clock.get(name)
        kind = int if name in WHOLE else (int, float)
        if isinstance(value, bool) or not isinstance(value, kind) or not low <= value <= high:
            raise ValueError(f"siege_clock.json: {name}={value!r} is not a {'whole ' if name in WHOLE else ''}number from {low} to {high}: the game refuses it")
    return clock


def shipped_knobs(overrides=None):
    """Knobs from the shipped config files; overrides: garrison_div, castle_base_food, town_bonus, ration, storm_caution, caution_days_castle, caution_days_town, storm_earliest_castle, wall_hits."""
    over = {k: v for k, v in (overrides or {}).items() if v is not None}
    cfg = dict(load_json(FOOD_CONFIG_PATH))
    clock = checked(sv.load_siege_clock())
    if "garrison_div" in over:
        cfg["garrisonFoodDivisor"] = over["garrison_div"]
    if "castle_base_food" in over:
        cfg["castleBaseFood"] = over["castle_base_food"]
    return Knobs(cfg=cfg,
                 ration=over.get("ration", clock["townSiegeRation"]),
                 town_bonus=over.get("town_bonus", clock["townFoodStockBonus"]),
                 starve_clock=bool(clock["starveClock"]),
                 storm_caution=over.get("storm_caution", clock["stormCaution"]),
                 caution_days_castle=over.get("caution_days_castle", clock["stormCautionDaysCastle"]),
                 caution_days_town=over.get("caution_days_town", clock["stormCautionDaysTown"]),
                 storm_earliest_castle=over.get("storm_earliest_castle", clock["stormEarliestDayCastle"]),
                 wall_hits=over.get("wall_hits", clock["aiWallHitFactor"]))


def ration_of(fort, knobs):
    """SiegeClockService.Ration: the share of their meal that the people still eat under siege. hold: the trait Last Stronghold."""
    return (1.0 if fort["castle"] else knobs.ration) * (1.0 - fort["hold"])


def militia_equilibrium(prosperity):
    """DefaultSettlementMilitiaModel.cs:92 (+2), :98 (-0.025 x militia), :107 (+prosperity/1000)."""
    return (2.0 + prosperity / 1000.0) / 0.025


def store_cap(fort, knobs):
    """Town.FoodStocksUpperLimit, Town.cs:460-468, with Warehouse or Granary (settlement_values.food_store), plus the town bonus."""
    return sv.food_store(fort["castle"], fort["store_level"], knobs.cfg) + (0.0 if fort["castle"] else knobs.town_bonus)


def trait_food(fort, garrison, knobs):
    """Hungry Garrisons or Lean Rations: a line of its own on the garrison term that Waterworks does not scale (TaomSettlementFoodModel).
    A free garrison has none."""
    return 0.0 if fort["free_garrison"] else fort["food_trait"] * garrison / knobs.cfg["garrisonFoodDivisor"]


def siege_food_change(fort, prosperity, garrison, knobs):
    """DefaultSettlementFoodModel.cs:43-101 under siege: no village or land food (:68-82), only the eating, scaled by
    Waterworks, less the refund of a free garrison (TaomSettlementFoodModel.CalculateTownFoodStocksChange)."""
    return -sv.food_use(prosperity, garrison, knobs.cfg, ration_of(fort, knobs), fort["waterworks"], fort["free_garrison"]) \
        - trait_food(fort, garrison, knobs)


def garrison_starving(stock, food_change, fort, prosperity, knobs):
    """SettlementHelper.IsGarrisonStarving (SettlementHelper.cs:550-558) or, for a fort on a ration, SiegeClockService.IsStarvingOnRation."""
    if stock > 0:
        return False
    meal = prosperity / knobs.cfg["prosperityFoodDivisor"]
    ration = ration_of(fort, knobs)
    if ration < 1.0 and food_change < -(ration * meal * (1.0 + sv.WATERWORKS[fort["waterworks"]])) - STARVING_MARGIN:
        return True
    return food_change < -meal


def caution_on(siege_days, castle, knobs):
    """SiegeClockService.Caution: from stormCaution to 1 in a straight line; 0 days: it does not fall."""
    days = knobs.caution_days_castle if castle else knobs.caution_days_town
    if days < 1:
        return knobs.storm_caution
    return 1.0 if siege_days >= days else knobs.storm_caution - (knobs.storm_caution - 1.0) * siege_days / days


def settlement_advantage(walls, ram, towers, ranged=0, breached=False, hold=0.0):
    """DefaultCombatSimulationModel.cs:168-216, perks left out, times HomelandStronghold.Raise."""
    num5 = 1.0 + (4.0 + (walls - 1)) * (0.25 if breached else 1.0)
    num6 = 1.0 + (0.25 if (ram or towers > 0) else 0.0) + (0.16 if ram else 0.0)
    num6 += 0.24 if towers > 1 else (0.16 if towers == 1 else 0.0)
    return num5 / (num6 + 0.08 * ranged) * (1.0 + hold)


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


def assault_chance_per_check(att, dfn, walls, ram, towers, max_progress, hours, starve_clock, since, ranged=0, breached=False, caution=1.0,
                            hold=0.0):
    """BesiegerCamp.cs:375-433: the chance that one AI check starts the assault. caution: SiegeClockService.StormAdvantage."""
    if dfn <= 0:
        return 1.0
    adv = settlement_advantage(walls, ram, towers, ranged, breached, hold)
    adv = adv ** caution if adv > 1.0 else adv
    ratio = att / (dfn * math.pow(adv, assault_exponent(hours, ram, towers > 0, starve_clock, since)))
    if ratio <= 1.0:
        return 0.0
    built = (1 if ram else 0) + towers + ranged
    ratio *= min(3, built) / 3.0
    num8 = max_progress + 0.25 * (5 - built)
    ratio *= 1.0 - 0.85 * num8 * num8
    return min(1.0, max(0.0, ratio * 0.1))


def defender_power(fort):
    return fort["garrison"] + MILITIA_POWER * militia_equilibrium(fort["prosperity"])


def weak_besieger(fort, mult=WEAKEST_CAMP):
    """The men of a besieger mult times the defenders, by default the weakest one that can still assault."""
    return mult * defender_power(fort)


def simulate(fort, besieger_men, knobs, horizon_days=HORIZON_DAYS, engines=("ram", "tower")):
    """One siege, hour by hour, until the assault: the day the food ran out, the day the walls fell, the day the siege ended (each
    None when it did not happen) and the prosperity at that time. engines: what the camp builds, in this order; the default has no ranged
    engine, so the fort's hunger alone decides. fort: castle, prosperity, garrison, walls, store_level, waterworks, free_garrison, food_trait, hold."""
    P = fort["prosperity"]
    G = float(fort["garrison"])
    wounded = 0.0
    M = militia_equilibrium(P)
    stock = store_cap(fort, knobs)
    A = float(besieger_men)
    speed = math.sqrt(max(A, 1.0)) / 24.0
    prep = progress = 0.0
    built = {"ram": 0, "tower": 0}
    queue = list(engines)
    walls_left = float(WALL_POINTS[fort["walls"]])
    no_assault = 1.0
    food_out = food_out_hour = walls_down = None
    for h in range(horizon_days * 24):
        day = h // 24 + 1
        if prep < 1.0:
            prep = min(1.0, prep + speed / PREP_MAN_DAYS)
        elif queue:
            progress += speed / MAN_DAYS[queue[0]]
            if progress >= 1.0:
                built[queue[0]] = built.get(queue[0], 0) + 1
                queue.pop(0)
                progress = 0.0
        if walls_left > 0:
            walls_left -= knobs.wall_hits * sum(WALL_DAMAGE_A_DAY.get(e, 0.0) * n for e, n in built.items()) / 24.0
            if walls_left <= 0:
                walls_down = day
        fc = siege_food_change(fort, P, G, knobs)
        starving = garrison_starving(stock, fc, fort, P, knobs)
        if h % 6 == 0 and starving:
            wounded = min(G, wounded + G * GARRISON_STARVE_WOUND / 4.0)
        if prep >= 1.0:
            g_pow = (G - wounded) * (STARVE_MORALE_STRENGTH if starving else 1.0)
            m_pow = M * MILITIA_POWER * (STARVE_MORALE_STRENGTH if stock <= 0 else 1.0)
            held = (fort["castle"] and food_out_hour is None and knobs.starve_clock
                    and h / 24.0 < knobs.storm_earliest_castle and g_pow + m_pow > 0)
            since = None if food_out_hour is None else float(h - food_out_hour)
            ranged = sum(n for e, n in built.items() if e not in ("ram", "tower"))
            p = 0.0 if held else assault_chance_per_check(
                A, g_pow + m_pow, fort["walls"], built["ram"] > 0, built["tower"], progress, float(h),
                knobs.starve_clock, since, ranged, walls_left <= 0, caution_on(h / 24.0, fort["castle"], knobs), fort["hold"])
            no_assault *= (1.0 - p) ** AI_CHECKS_PER_HOUR
            if no_assault <= 0.5:
                return {"food_out": food_out, "walls_down": walls_down, "end_day": day, "prosperity_end": P}
        if h % 24 == 23:
            stock = max(0.0, stock + fc)
            if stock <= 0:
                if food_out is None:
                    food_out, food_out_hour = day, h
                P = max(0.0, P + int(fc) * 0.5)
            M += 2.0 + P / 1000.0 - 0.025 * M
    return {"food_out": food_out, "walls_down": walls_down, "end_day": None, "prosperity_end": P}


def by_strategy(fort, knobs, mult=WEAKEST_CAMP):
    """One siege of a full fort for each strategy, against a camp of mult times the defenders."""
    return {name: simulate(fort, weak_besieger(fort, mult), knobs, engines=engines) for name, engines in STRATEGIES.items()}


def end_day(fort, knobs, mult=WEAKEST_CAMP):
    """The middle end day of the three strategies; HORIZON_DAYS stands for a siege that nothing ends."""
    return sv.median([r["end_day"] or HORIZON_DAYS for r in by_strategy(fort, knobs, mult).values()])


def slowest_day(fort, knobs):
    """The last end day of the three strategies, HORIZON_DAYS when one of them never ends."""
    return max(r["end_day"] or HORIZON_DAYS for r in by_strategy(fort, knobs).values())


def food_end_day(fort, knobs, mult=WEAKEST_CAMP):
    """The end day of a siege without a ranged engine: the walls stand, so the hunger alone ends it."""
    return simulate(fort, weak_besieger(fort, mult), knobs)["end_day"] or HORIZON_DAYS


def refill_days(fort, knobs):
    """Days to refill the store from empty at the pre-siege balance (production minus eating), None when it never fills."""
    hearths = [v["hearth"] for v in fort["villages"]]
    balance = sv.fort_food_balance(not fort["castle"], fort["prosperity"], hearths, knobs.cfg,
                                   fort["garrison"], fort["waterworks"], fort["free_garrison"]) - trait_food(fort, fort["garrison"], knobs)
    return balance, (store_cap(fort, knobs) / balance if balance > 0 else None)


def with_garrison(forts, scale, garrison_knobs, facts):
    """Every fort with its full garrison times scale, and its owner's food trait and, in the owner's homeland, its siege trait. facts: {fort id: {tier, traits}} (garrison_sim.live_realms)."""
    out = {}
    for fid, f in forts.items():
        tier, traits = facts[fid]["tier"], facts[fid]["traits"]
        out[fid] = dict(f, garrison=gs.size_limit(f["castle"], tier, garrison_knobs, traits) * scale, food_trait=traits.food,
                        hold=traits.hold if f["homeland"] else 0.0)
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
        f["homeland"] = f["culture"] == cultures.get(f["owner"])
    flat = [f"{fid}: walls of level {f['walls']}, not 1 to 3" for fid, f in forts.items() if f["walls"] not in WALL_POINTS]
    if flat:
        raise DataGap("\n  ".join(flat))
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


def realm_medians(forts, knobs, mult=WEAKEST_CAMP, day=end_day):
    """realm -> (town end days, castle end days), each list one entry per full fort."""
    by_realm = {}
    for f in forts.values():
        towns, castles = by_realm.setdefault(f["kingdom"] or "none", ([], []))
        (castles if f["castle"] else towns).append(day(f, knobs, mult))
    return by_realm


def camp_rows(forts, knobs, mults=CAMPS):
    """For each camp strength: (times the defenders, the median end day of the towns, of the castles)."""
    rows = []
    for mult in mults:
        by_realm = realm_medians(forts, knobs, mult)
        towns = [d for t, _ in by_realm.values() for d in t]
        castles = [d for _, c in by_realm.values() for d in c]
        rows.append((mult, sv.median(towns) if towns else None, sv.median(castles) if castles else None))
    return rows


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


def check_strong(by_realm, mult):
    """The sieges by a camp of mult times the defenders, over the whole map: not over in days, and for a huge camp not as long as for a weak one."""
    out = []
    for kind, i, (first, last) in zip(("castle", "town"), (1, 0), STRONG_CAMPS[mult]):
        med = sv.median([d for realm in by_realm.values() for d in realm[i]])
        if med < first:
            out.append(f"a camp of {mult:g} times the defenders is in the median {kind} on day {med:g}, before day {first}")
        if last is not None and med > last:
            out.append(f"a camp of {mult:g} times the defenders is in the median {kind} only on day {med:g}, after day {last}")
    return out


def wall_fire_days(wall_hits):
    return WALL_POINTS[3] / (4 * WALL_DAMAGE_A_DAY["trebuchet"] * wall_hits) if wall_hits > 0 else math.inf


def check_walls(wall_hits):
    first, last = WALL_FIRE_DAYS
    days = wall_fire_days(wall_hits)
    return [] if first <= days <= last else [f"four trebuchets break walls of level 3 in {days:.0f} days, not in {first} to {last}"]


def check_small_realms(forts):
    """Last Stronghold is the bonus of a realm with few forts: each realm of at most SMALL_REALM forts has it on every one, and no larger realm has it."""
    out = []
    by_realm = {}
    for f in forts.values():
        if f["kingdom"]:
            by_realm.setdefault(f["kingdom"], []).append(f["hold"] > 0)
    for realm, held in sorted(by_realm.items()):
        if len(held) <= SMALL_REALM and not all(held):
            out.append(f"{realm}: {len(held)} forts, but {held.count(False)} without the trait Last Stronghold")
        if len(held) > SMALL_REALM and any(held):
            out.append(f"{realm}: {len(held)} forts, over {SMALL_REALM}, and {held.count(True)} with the trait Last Stronghold")
    return out


def chronicle():
    """(the days a siege event of the War Chronicle waits for a camp that stands at its close, event id -> target fort)"""
    with open(CHRONICLE_SOURCE, encoding="utf-8-sig") as fh:
        overtime = re.search(r"\bconst int SiegeOvertimeDays = (\d+);", fh.read())
    if not overtime:
        raise ValueError("ChronicleService.cs: no SiegeOvertimeDays")
    return int(overtime.group(1)), {e["id"]: e["target"] for e in load_json(CHRONICLE_PATH)["events"] if e["kind"] == "Siege"}


def check_chronicle(forts, knobs, overtime, targets):
    """The event of a target that holds longer ends as "held" while the camp still stands there, and the town may fall after it."""
    out = [f"War Chronicle event {event}: its target {fort} is no town or castle of the map" for event, fort in targets.items() if fort not in forts]
    ends = {event: slowest_day(forts[fort], knobs) for event, fort in targets.items() if fort in forts}
    return out + [f"War Chronicle event {event}: the siege of {targets[event]} lasts {'for ever' if day >= HORIZON_DAYS else f'{day:.0f} days'}, over the {overtime} days that the event waits"
                  for event, day in ends.items() if day > overtime]


def problems(forts, knobs):
    """check() on the middle end days, and on the food alone: the walls end a siege that the food would let last for ever.
    Then the strong camps, which the weakest camp does not stand for, the walls, the trait of the small realms, and the events of the War Chronicle."""
    return check(realm_medians(forts, knobs)) + ["food alone: " + p for p in check(realm_medians(forts, knobs, day=food_end_day))] \
        + [p for mult in STRONG_CAMPS for p in check_strong(realm_medians(forts, knobs, mult), mult)] + check_walls(knobs.wall_hits) + check_small_realms(forts) + check_chronicle(forts, knobs, *chronicle())


def fmt(x):
    return "-" if x is None else (f"{x:g}" if isinstance(x, float) else str(x))


def table(head, rows):
    return ["| " + " | ".join(head) + " |", "|" + "---|" * len(head)] + ["| " + " | ".join(fmt(c) for c in r) + " |" for r in rows]


def report(forts, knobs, by_realm):
    mode = "the starve clock" if knobs.starve_clock else "vanilla assault clock (siege start)"
    lines = [f"siege clock: {mode}, town ration {knobs.ration:g}, town store bonus {knobs.town_bonus:g}, "
             f"garrison divisor {knobs.cfg['garrisonFoodDivisor']:g}, castle base food {knobs.cfg['castleBaseFood']:g}, "
             f"storm caution {knobs.storm_caution:g} down to 1 on day {knobs.caution_days_castle} (castle) and {knobs.caution_days_town} (town), "
             f"castle storm floor day {knobs.storm_earliest_castle}, AI wall hits {knobs.wall_hits:g}", "",
             "## Median end day of a full town and a full castle, per realm", ""]
    rows = [(r, len(t), sv.median(t) if t else None, len(c), sv.median(c) if c else None) for r, (t, c) in sorted(by_realm.items())]
    lines += table(["Realm", "Towns", "Town median", "Castles", "Castle median"], rows)
    towns = [d for t, _ in by_realm.values() for d in t]
    castles = [d for _, c in by_realm.values() for d in c]
    lines += ["", f"Map: {len(towns)} towns, median {fmt(sv.median(towns))}; {len(castles)} castles, median {fmt(sv.median(castles))}.", "",
              "## Median end day by the camp's strength (times the defenders)", ""]
    lines += table(["Camp", "Towns", "Castles"], camp_rows(forts, knobs))
    lines += ["", "## Named cases, the weakest camp, its three strategies in the order " + ", ".join(STRATEGIES), ""]
    rows = []
    for name, f in named_cases(forts, knobs).items():
        sieges = by_strategy(f, knobs).values()
        balance, refill = refill_days(f, knobs)
        rows.append((name, f["name"], store_cap(f, knobs)) + tuple(" / ".join(fmt(r[k]) for r in sieges) for k in ("food_out", "walls_down", "end_day"))
                    + (f"{balance:+.1f}", None if refill is None else f"{refill:.0f}"))
    lines += table(["Case", "Fort", "Store cap", "Food out", "Walls down", "Ends", "Peace balance/day", "Days to refill"], rows)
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


def caution_value(text):
    value = non_negative(text)
    if not 1 <= value <= 3:
        raise argparse.ArgumentTypeError("must be between 1 and 3")
    return value


def caution_days(text):
    value = int(text)
    if not 0 <= value <= 365:
        raise argparse.ArgumentTypeError("must be a whole number from 0 to 365")
    return value


def storm_earliest(text):
    value = int(text)
    if not 0 <= value <= 60:
        raise argparse.ArgumentTypeError("must be a whole number from 0 to 60")
    return value


def main(argv=None):
    ap = argparse.ArgumentParser(description="Median day on which an AI siege of a full town and of a full castle ends, per realm.")
    ap.add_argument("--check", action="store_true", help="exit 1 when a realm's castle siege outlasts its town siege, the map median town is outside 35 to 50, "
                                                               "a strong camp is in too early, a huge one too early or too late, AI camps break walls too soon or never, "
                                                               "a small realm has no Last Stronghold, or a siege outlasts its War Chronicle event")
    ap.add_argument("--garrison-scale", type=positive, default=1.0, metavar="F", help="multiply the garrison men")
    ap.add_argument("--garrison-div", type=positive, metavar="N", help="men that eat one food a day under siege (shipped: garrisonFoodDivisor)")
    ap.add_argument("--castle-base-food", type=non_negative, metavar="N", help="castle food production in peace (shipped: castleBaseFood)")
    ap.add_argument("--town-bonus", type=non_negative, metavar="N", help="extra town store (shipped: townFoodStockBonus)")
    ap.add_argument("--ration", type=ration_value, metavar="F", help="town prosperity food use under siege, 0 to 1 (shipped: townSiegeRation)")
    ap.add_argument("--storm-caution", type=caution_value, metavar="F", help="the power on a fort's advantage in the storm rule, 1 to 3 (shipped: stormCaution)")
    ap.add_argument("--caution-days", type=caution_days, nargs=2, metavar=("CASTLE", "TOWN"),
                    help="the days of a siege on which the storm caution is down to 1, 0: it does not fall (shipped: stormCautionDaysCastle, stormCautionDaysTown)")
    ap.add_argument("--storm-earliest", type=storm_earliest, metavar="N",
                    help="earliest day on which a fed castle may be stormed, 0: off (shipped: stormEarliestDayCastle)")
    ap.add_argument("--wall-hits", type=ration_value, metavar="F", help="the share of their hits on a wall that AI camps keep, 0 to 1 (shipped: aiWallHitFactor)")
    args = ap.parse_args(argv)
    missing = gs.ls.missing_data()
    if missing:
        print("ERROR: not on this machine:\n  " + "\n  ".join(missing), file=sys.stderr)
        return 2
    castle_days, town_days = args.caution_days or (None, None)
    try:
        knobs = shipped_knobs({"garrison_div": args.garrison_div, "castle_base_food": args.castle_base_food,
                               "town_bonus": args.town_bonus, "ration": args.ration,
                               "storm_caution": args.storm_caution,
                               "caution_days_castle": castle_days, "caution_days_town": town_days,
                               "storm_earliest_castle": args.storm_earliest, "wall_hits": args.wall_hits})
    except ValueError as bad:
        print(f"ERROR: {bad}", file=sys.stderr)
        return 1
    try:
        forts = load_forts(args.garrison_scale)
    except DataGap as gap:
        print(f"ERROR: the map data has a gap:\n  {gap}", file=sys.stderr)
        return 2
    except ValueError as bad:
        print(f"ERROR: {bad}", file=sys.stderr)
        return 1
    if {f["castle"] for f in forts.values()} != {True, False}:
        print("ERROR: the live map has no towns or no castles, so nothing was checked", file=sys.stderr)
        return 2
    if args.check:
        try:
            found = problems(forts, knobs)
        except ValueError as bad:
            print(f"ERROR: {bad}", file=sys.stderr)
            return 1
        print("\n".join(found) if found else "siege clock check: every realm's castle siege is no longer than its town siege, the map median town siege is in range, "
              "strong camps are in neither early nor late, walls hold their time, Last Stronghold is on the small realms, and the War Chronicle waits long enough")
        return 1 if found else 0
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    print(report(forts, knobs, realm_medians(forts, knobs)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
