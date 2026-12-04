#!/usr/bin/env python3
"""Ladder and target-score simulator: which fort does an AI army attack or defend, and with which weights.

Run:
  python tools/sim/siege_ai/ladder_sim.py                          scenario table for trunk, phase 1 and the ladder
  python tools/sim/siege_ai/ladder_sim.py --sweep                  also the pass range of every weight
  python tools/sim/siege_ai/ladder_sim.py --set w_exposure=1.5     try another value (repeatable)
  python tools/sim/siege_ai/ladder_sim.py --out-dir <folder>       also writes scenarios.md, sweep.md, strategic.csv
  python tools/sim/siege_ai/ladder_sim.py --map-check              the rungs over every real fort pair at war

Read at run time: settlement_values.py (fort values, production, tiers, wars), army_targeting.json, diplomacy.json and
the engine's own distance cache in TAOM_Map (path distances and fort neighbours). Nothing is written to the game.

Ported engine code (dump v1.5.7, Campaign/TaleWorlds.CampaignSystem):
  GetTargetScoreForFaction, all three missions     DefaultTargetScoreCalculatingModel.cs:124-383
    defender strength 173-187, siege gate 233-244, nearby defenders 245-279, cap 2 at 282, distance ramp 284,
    value term 285-286, raid terms 288-296, mission base 297-302, approaching attacker 303-310, relations 311-323,
    current target 349-361, joining a siege 362-380, product 381
  outer multiply                                   AiMilitaryBehavior.cs:463-474
    cohesion 125-133, food 179-209, party size 211-241, siege front score 273-320, raid distance 322-349, defend travel
  score 351-426
  winner = the highest score                       AiPartyThinkBehavior.cs:78-91
    absolute limits, not ported                      AiPartyThinkBehavior.cs:94-109, 196-201: the winner is used only above 0.1
    (0.03 for a patrol or a visit; times 2 to gather an army, times 0.33 for an army leader), else a leader disbands his army.
    They count only when AiEngagePartyBehavior wrote an objective value of 0.05 or more; else the winner is always used
  settlement value and geography factor            DefaultSettlementValueModel.cs:272-289, 316-331
  mid settlement, nearest fort not its own         FactionHelper.cs:461-530
  town gap = mean path distance to the nearest town  Campaign.cs:1252-1330
  distance cache layout                            NavigationCache.cs:496-533 (Serialize)
TAOM code ported: ArmyTargetingService.cs:68-97 (commitment, priority), :134-171 (theaters), :185-206 (relief threat: an enemy
  army counts when its strength is strictly above ours times relief_ratio, then the radius and the line of the multiplier),
  :239-260 (phase 1: home siege rule, besieged-fort defender), AiMilitaryBehavior_CalculateDistanceScoreForBesieging_Patch.cs
  (border floor). Modes: "trunk" is TAOM before phase 1, "phase1" phase 1 with the ladder off, "ladder" the shipped ladder.

The ladder. TAOM divides the engine value term out of the engine score and multiplies its own:
  value     = (engine value without its geography factor / 50000)^0.33 * production^p * strategic * tier
              tier (crown, key, 1) counts only for a fort the army's own realm holds or lost, and the last fort of a
              realm is its crown; production is the index
              of settlement_values.py (kingdom median 1, crown and key at least 1)
  strategic = 1 + w_exposure * f(exposure), seen from the realm that holds or lost the fort
              exposure = path gaps to the nearest fort at war; f = max(0, 1 - exposure / 3)
  rungs     = attack town, attack castle, starve town (a weak siege of a non-stronghold town); retake town, retake castle
              (always, for a fort the realm lost); defend town, defend castle
  odds      = an attack is legal at 1.5 times the engine's defence estimate (the engine asks 2), a retake at 1.2, and a
              weak siege of a non-stronghold town at starve_town_odds (1.0) on rung starve_town (2.25); below that only a
              realm with an aggression multiplier attacks, at rung 1. A defender's strength counts up to 1.1
              times the besiegers, so a bigger army is not drawn to a smaller siege; below relief_min_odds (the army
              plus the friends on their way) there is no relief, or the crown multiplier sends 500 men against 3,000.
              A normal castle (no crown, no key fort, not the last fort) needs castle_relief_min_odds
  travel    = a siege takes the engine's defend travel score too (AiMilitaryBehavior.cs:351-426). The engine gives it only
              to the defender, and the order of the rungs then changes with distance. It never falls below the engine map's
              low end (0.1). In C# it belongs in Patch22, which only the outer multiply reads: the score model also feeds
              CurrentObjectiveValue, and a committed army whose value drops under 0.01 stops buying cohesion (Army.cs:286-299)
  running siege = the rung and the engine's factor 4 do not stack: the product is max(4, 1.3 * rung), so an army does not
              turn around at the moment its camp stands. A standing weak camp (starve town or rung 1) keeps that running
              rung in the score and moves its weak_camp_factor hold term into the distance factor (Patch22 in C#), so it
              leaves for a besieged own fort in reach without lowering CurrentObjectiveValue
  one army per castle siege = a castle that the own realm besieges with castle_join_odds times the men inside scores nothing
              for an army outside that siege. Every own siege here is led by an AI; C# leaves out one that a player leads
  one relief per siege = once the other armies of the realm that defend the fort have cover_odds times the besiegers
              together, the tier no longer counts and the score takes relief_damping. A relief starts its battle above
              1.2 times the camp (MobilePartyAi.cs:1243), so two armies at 1.0 go to one fort and not to one each
  scale     = 0.25 on every siege and relief score, the defence of forts not yet besieged included. Raids, patrols and
              visits keep the engine's scores, and without the scale an attack on a castle would score 4.7 times and on a
              town 14 times what it scores in phase 1 (the map test in test_ladder_sim.py holds the castle near 1)
  villages  = the defence of a village keeps its phase 1 score times village_defence (0.5). Only a lone lord is offered
              one, so no scenario holds it; a rule test holds it between a raid and the relief of a castle
  allied relief = a besieged fort of a Permanent ally, weight allied_weight (0 ships), only while no army of the owner's
              realm is inside the 8.02-day reach

f is a line to zero at 3 gaps because that is how the map behaves: the share of real forts an enemy can besiege now
(front score above 0) falls almost straight with exposure and is 0 beyond 3 gaps (--map-check prints it). 1/(1+x) never
reaches zero, so it lifts interior forts too.

Left out: the leader's random roll (0 to 0.1) and aggressiveness term (0 to 0.2), nearby-defender scans on real parties, the kingdom reserve term (0 in the
scenarios, tested in the fidelity case), food and influence costs, ships and ports (TAOM_Map has no port), the War
Chronicle focus, the culture conversion store (stronghold tests the current holder realm's majority culture against the fort's culture
only; C# reads the culture of the owner clan), battles and sieges themselves, army gathering, and every candidate outside the listed ones (patrols,
raids, visits). Distances between real forts are the engine's path lengths; scenario distances are given in town gaps.
The party-size score (AiMilitaryBehavior.cs GetPartySizeScore) is ported as outer_multiply's size factor, but no scenario
uses it. Measured with every candidate of an army scaled by it (fill ^ (min(towns / 5, 2.5), at least 1, times 0.5 for a
defence, 1 for a siege), CHOSEN weights): nothing fails down to 82% fill. Scenario e fails from 81% (168 of 180; 138 at
60%) and scenario f from 75% (42 of 54; 36 at 60%), because an attack takes the full exponent and a defence half of it.

Columns: a "no rival" count in a cell is the number of cases where the losing option scores 0 although the scenario does not
expect that, so the comparison there says nothing. Scenarios s and t are the checks of the relief rule and of the production
exponent; a TIE case in s expects no change and is left out of the smallest margin.
"""
import argparse
import csv
import json
import math
import os
import struct
import sys
from dataclasses import dataclass, field, fields, replace

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import settlement_values as sv  # noqa: E402

DISTANCE_CACHE = os.path.join(sv.GAME, "TAOM_Map", "ModuleData", "DistanceCaches", "settlements_distance_cache_Default.bin")
ARMY_TARGETING_JSON = os.path.join(sv.MODULE_DATA, "configs", "army_targeting.json")
DIPLOMACY_JSON = os.path.join(sv.MODULE_DATA, "diplomacy", "diplomacy.json")

DEFEND, BESIEGE, RAID = "defend", "besiege", "raid"
LORD_SPEED = 3.36
UNITS_PER_DAY = LORD_SPEED * 24.0
SIEGE_REACH_DAYS = 8.02
NORMAL_REACH_DAYS = 4.01
NO_PATH = 1e8


def clamp(x, lo, hi):
    return max(lo, min(hi, x))


def map_range(x, in_lo, in_hi, out_lo, out_hi):
    return (clamp(x, in_lo, in_hi) - in_lo) * (out_hi - out_lo) / (in_hi - in_lo) + out_lo


@dataclass(frozen=True)
class EngineInputs:
    our_strength: float
    distance: float
    gap: float
    value: float
    is_village: bool = False
    is_town: bool = True
    other_defenders: float = 0.0
    besieger_strength: float = 0.0
    attacker_days_away: float = None
    inside_strength: float = 0.0
    lords_inside: float = 0.0
    wall_level: int = 0
    food_stocks: float = 100.0
    target_total_strength: float = 0.0
    target_settlements: int = 0
    leader_roll: float = 0.0
    nearby_defenders: tuple = ()
    siege_running: bool = False
    besieging_target: bool = False
    raiding_target: bool = False
    target_raided: bool = False
    relation: float = 0.0
    stance: float = 1.0
    is_current_target: bool = False
    join_siege: tuple = None
    in_army: bool = True
    leader_clan_gold: float = 10000.0
    hit_points: float = 1.0


def _defender_strength(i):
    total = i.our_strength + i.other_defenders
    needed = max(100.0, i.besieger_strength) * 1.1
    ratio = total / i.besieger_strength if i.besieger_strength > 0 else math.inf
    if total < needed:
        ratio *= 0.9
    if i.other_defenders > needed * 1.75:
        ratio *= 0.25
    if i.our_strength < i.besieger_strength:
        ratio *= (i.our_strength / i.besieger_strength) ** 0.25
    return ratio


def _attacker_strength(mission, i):
    siege = mission == BESIEGE
    reserve_scale = 1.0 if not siege or i.besieging_target else (4.0 if i.is_town else 3.0)
    reserve_scale *= 1.0 - 0.6 * (1.0 - 0.7) * (1.0 - 0.7)
    if i.inside_strength < 100.0 and siege:
        reserve_scale *= 0.5 + 0.5 * (i.inside_strength / 100.0)
    if not siege:
        reserve_scale *= 0.66
    at_target = i.raiding_target
    reserve = 0.0
    if not at_target and i.target_total_strength > 0:
        share = (i.target_total_strength * 0.25 - i.inside_strength - i.lords_inside) / (i.target_settlements + 10.0)
        reserve = max(0.0, share) * reserve_scale
    walls = 1.0 + 0.33 * i.wall_level if siege else 1.0
    if siege and i.food_stocks < 100.0:
        walls -= 0.5 * (walls - 1.0) * ((100.0 - i.food_stocks) / 100.0)
    estimate = i.inside_strength * (walls - (i.leader_roll if siege else 0.0)) + reserve + 0.1
    if not i.siege_running and i.our_strength < estimate * (2.0 if siege else 0.75):
        return 0.0
    if siege or i.target_raided:
        radius = LORD_SPEED * (2.0 if siege else 1.0)
        near = 0.0
        if i.distance < max(i.gap, radius):
            for strength, path in i.nearby_defenders:
                near += clamp(radius / (path + 0.001), 0.3, 1.2 if siege else 0.8) * strength
        if near < i.our_strength:
            near = max(0.0, near - i.our_strength * 0.33)
        estimate += near - reserve
        if i.target_total_strength > 0:
            share = (i.target_total_strength * 0.5 - (i.lords_inside + near)) / (i.target_settlements + 10.0)
            reserve = max(0.0, share) * reserve_scale
        estimate += reserve
    return i.our_strength / estimate


def engine_score(mission, i):
    strength = _defender_strength(i) if mission == DEFEND else _attacker_strength(mission, i)
    if strength == 0.0:
        return 0.0
    strength = min(strength, 2.0)
    ramp = map_range((5.0 * i.gap - i.distance) / i.gap, 0.0, 5.0, 0.9, 3.0 if mission == RAID else 10.0)
    value = (i.value / 50000.0) ** (0.5 if i.is_village else 0.33)
    poverty = 1.0
    if mission == RAID:
        if i.food_stocks < 100.0:
            value *= 1.0 + 0.3 * ((100.0 - i.food_stocks) / 100.0)
        value *= 1.5
        if i.leader_clan_gold < 10000.0:
            poverty += (0.5 if i.in_army else 1.0) * (10000.0 - i.leader_clan_gold) / 20000.0
    base = {BESIEGE: 0.8, DEFEND: 1.28 if i.is_village else 1.75, RAID: 0.875 * (1.0 + (1.0 - i.hit_points))}[mission]
    if mission == DEFEND and i.attacker_days_away is not None:
        t = min(0.5, i.attacker_days_away) / 0.5
        base = t * 0.8 + (1.0 - t) * base
    relation = 1.0
    if mission != DEFEND and i.relation > 0:
        relation = 1.0 - (0.4 if mission == BESIEGE else 0.8) * (math.sqrt(i.relation) / 10.0)
    elif mission != DEFEND and i.relation < 0:
        relation = 1.0 + (0.1 if mission == BESIEGE else 0.05) * (math.sqrt(-i.relation) / 10.0)
    sticky = 1.0
    if i.is_current_target:
        sticky = 1.5 if i.raiding_target else (4.0 if i.besieging_target else 1.3)
    crowd = 1.0
    if i.join_siege is not None and not i.besieging_target:
        besiegers, defenders = i.join_siege
        crowd = 1.0 - clamp(besiegers / defenders - 5.0, 0.0, 1.0) if defenders > 0 else 0.0
    return max(0.0, relation * strength * value * poverty * base * i.stance * sticky * crowd * ramp)


def besiege_front_score(target, attacker, owner, links):
    holder = owner[target]
    seen = set(links[target])
    foreign, ours = 0.01, 0.0001
    for n in links[target]:
        if owner[n] != holder:
            foreign += 1.0
            ours += owner[n] == attacker
    foreign2, ours2 = 0.01, 0.0001
    for n in links[target]:
        for m in links[n]:
            if m == target or m in seen:
                continue
            seen.add(m)
            if owner[m] != holder:
                foreign2 += 1.0
                ours2 += owner[m] == attacker
    score = ours / foreign + ours2 / foreign2 * 0.25
    return 0.0 if score < 0.1 else score


def defend_travel_score(distance, besieged=True, units_per_day=UNITS_PER_DAY):
    days, reach = distance / units_per_day, SIEGE_REACH_DAYS if besieged else NORMAL_REACH_DAYS
    return 0.0 if days >= reach else map_range(1.0 - days / (reach + 0.01), 0.0, 1.0, 0.1, 1.25)


def raid_distance_score(distance, gap):
    return 0.0 if distance > 5.0 * gap else map_range(0.75 - distance / (5.0 * gap), 0.0, 1.0, 0.1, 1.0)


def food_score(days, needed, gathering_or_raiding=False):
    if days >= needed:
        return 1.0
    return 0.0 if gathering_or_raiding else 0.1 + 0.9 * days / needed


def outer_multiply(score, distance_score, mission, cohesion=100.0, party_fill=1.0, towns=5, food=1.0, disbanding=False):
    cohesion_score = cohesion / 40.0 if cohesion < 40.0 else 1.0
    if not cohesion_score > 0.25 or not distance_score > 0.0:
        return 0.0
    exponent = max(1.0, min(towns / 5.0, 2.5)) * {DEFEND: 0.5, RAID: 0.75, BESIEGE: 1.0}[mission]
    size = min(1.0, party_fill ** exponent)
    return score * distance_score * cohesion_score * size * food * (0.25 if disbanding else 1.0)


@dataclass(frozen=True)
class TaomConfig:
    commitment: float = 4.0
    priority_boost: float = 3.0
    defender: float = 1.6
    border_floor: float = 0.15
    besieged_fort_defender: float = 3.0
    relief_radius: float = 2.0
    relief_ratio: float = 0.85
    relief_near: float = 0.35
    relief_edge: float = 0.85
    rescue_radius: float = 3.2
    primary: float = 1.25
    secondary: float = 1.0
    foreign: float = 0.35
    theaters: dict = field(default_factory=dict)
    priorities: dict = field(default_factory=dict)
    aggression: dict = field(default_factory=dict)

    @classmethod
    def load(cls, path=ARMY_TARGETING_JSON):
        with open(path, encoding="utf-8-sig") as f:
            c = json.load(f)
        return cls(besieged_fort_defender=c["BesiegedFortDefenderMultiplier"], relief_radius=c["ReliefThreatRadiusInTownGaps"],
                   relief_ratio=c["ReliefThreatStrengthRatio"], relief_near=c["ReliefThreatNearMultiplier"],
                   relief_edge=c["ReliefThreatEdgeMultiplier"], rescue_radius=c["BorderRescueRadiusInTownGaps"],
                   primary=c["PrimaryTheaterWeight"], secondary=c["SecondaryTheaterWeight"], foreign=c["ForeignTheaterWeight"],
                   theaters=c["KingdomTheaters"], priorities=c["FactionPriorityTargets"], aggression=c["FactionAggressionMultipliers"])


def theater_weight(cfg, attacker, holder):
    mine, theirs = cfg.theaters.get(attacker), cfg.theaters.get(holder)
    if attacker == holder or not mine or not theirs:
        return 1.0
    return cfg.primary if mine[0] in theirs else (cfg.secondary if any(t in theirs for t in mine[1:]) else cfg.foreign)


def offence_factors(cfg, attacker, holder, target, committed, home_siege=False):
    """Commitment, priority list and theater. A home siege takes the bonuses away and keeps the theater penalty."""
    if home_siege:
        return min(1.0, theater_weight(cfg, attacker, holder))
    factor = cfg.commitment if committed else 1.0
    wanted = list(cfg.priorities.get(attacker, ()))
    if target in wanted:
        t = wanted.index(target) / (len(wanted) - 1) if len(wanted) > 1 else 0.0
        factor *= cfg.priority_boost - t * (cfg.priority_boost - 1.0)
    return factor * theater_weight(cfg, attacker, holder)


def qualifies_as_relief_threat(cfg, enemy_strength, our_strength):
    """ArmyTargetingService.IsQualifyingReliefThreat: an enemy army counts when it is stronger than our real
    strength times ReliefThreatStrengthRatio (strictly), and both strengths are finite and ours is above 0."""
    if not (math.isfinite(enemy_strength) and math.isfinite(our_strength)) or not our_strength > 0.0:
        return False
    return enemy_strength > our_strength * cfg.relief_ratio


def nearest_relief_threat(cfg, our_strength, enemy_armies):
    """Gaps from the target to the nearest qualifying enemy army, inf when none; enemy_armies is (strength, gaps)."""
    return min((gaps for strength, gaps in enemy_armies if qualifies_as_relief_threat(cfg, strength, our_strength)),
               default=math.inf)


def relief_threat_multiplier(cfg, gaps):
    if not 0.0 <= gaps <= cfg.relief_radius:
        return 1.0
    return cfg.relief_near + gaps / cfg.relief_radius * (cfg.relief_edge - cfg.relief_near)


@dataclass(frozen=True)
class LadderParams:
    production_exponent: float
    w_exposure: float
    crown: float
    key: float
    defend_town: float
    defend_castle: float
    attack_town: float
    retake_town: float
    attack_castle: float
    retake_castle: float
    relief_damping: float
    starve_town: float = 2.25
    weak_camp_factor: float = 2.0
    home_siege_weak_scale: float = 0.35
    home_siege_weak_full_days: float = 2.5
    home_siege_weak_fade_days: float = 5.0
    allied_weight: float = 0.0
    attack_odds: float = 1.5
    retake_odds: float = 1.2
    starve_town_odds: float = 1.0
    relief_min_odds: float = 0.5
    castle_relief_min_odds: float = 1.0
    cover_odds: float = 1.25
    castle_join_odds: float = 2.0
    defender_odds_cap: float = 1.1
    exposure_range: float = 3.0
    attack_travel: float = 1.0
    overall_scale: float = 0.25
    village_defence: float = 0.5


LADDER_JSON_KEYS = {
    "OverallScale": "overall_scale",
    "VillageDefence": "village_defence",
    "ProductionExponent": "production_exponent",
    "ExposureWeight": "w_exposure",
    "ExposureRangeInTownGaps": "exposure_range",
    "CrownMultiplier": "crown",
    "KeyMultiplier": "key",
    "AttackTown": "attack_town",
    "AttackCastle": "attack_castle",
    "StarveTown": "starve_town",
    "WeakCampFactor": "weak_camp_factor",
    "HomeSiegeWeakScale": "home_siege_weak_scale",
    "HomeSiegeWeakFullDays": "home_siege_weak_full_days",
    "HomeSiegeWeakFadeDays": "home_siege_weak_fade_days",
    "RetakeTown": "retake_town",
    "RetakeCastle": "retake_castle",
    "DefendTown": "defend_town",
    "DefendCastle": "defend_castle",
    "CoveredReliefMultiplier": "relief_damping",
    "AttackOdds": "attack_odds",
    "RetakeOdds": "retake_odds",
    "StarveTownOdds": "starve_town_odds",
    "ReliefMinOdds": "relief_min_odds",
    "CastleReliefMinOdds": "castle_relief_min_odds",
    "CoverOdds": "cover_odds",
    "CastleJoinOdds": "castle_join_odds",
    "DefenderOddsCap": "defender_odds_cap",
}


def load_chosen(path=ARMY_TARGETING_JSON):
    with open(path, encoding="utf-8-sig") as f:
        section = json.load(f)["Ladder"]
    return LadderParams(**{field_name: float(section[json_key]) for json_key, field_name in LADDER_JSON_KEYS.items()})


CHOSEN = load_chosen()


@dataclass(frozen=True)
class Fort:
    id: str
    name: str
    kingdom: str
    castle: bool
    tier: str
    walls: int
    value: float
    production: float
    stronghold: bool = False
    culture: str = ""


def exposure_weight(gaps, reach):
    return 0.0 if gaps is None else max(0.0, 1.0 - gaps / reach)


def strategic_term(p, exposure):
    return 1.0 + p.w_exposure * exposure_weight(exposure, p.exposure_range)


def home_siege_weak_term(p, days):
    scale, full, fade = p.home_siege_weak_scale, p.home_siege_weak_full_days, p.home_siege_weak_fade_days
    if not math.isfinite(days) or not (days >= 0.0) or not (fade > full) or not (days < fade):
        return 1.0
    if days <= full:
        return scale
    return scale + (days - full) / (fade - full) * (1.0 - scale)


def read_distance_cache(path):
    with open(path, "rb") as f:
        raw = f.read()
    pos = 8

    def number(fmt):
        nonlocal pos
        value = struct.unpack_from(fmt, raw, pos)[0]
        pos += 4
        return value

    def text():
        nonlocal pos
        size = shift = 0
        while True:
            byte = raw[pos]
            pos += 1
            size |= (byte & 0x7F) << shift
            shift += 7
            if byte < 128:
                break
        value = raw[pos:pos + size].decode("utf-8")
        pos += size
        return value

    distances, links = {}, {}
    for _ in range(number("<i")):
        a = text()
        pos += 1
        for _ in range(number("<i")):
            b = text()
            pos += 1
            distances[(a, b)] = number("<f")
    for _ in range(number("<i")):
        a, b = text(), text()
        if b not in links.setdefault(a, []):
            links[a].append(b)
    return distances, links


class World:
    """Forts, owners, wars and path distances. A change of owner drops the cached strategic data."""

    def __init__(self, forts, path, links, wars, gap, allies=(), villages=None, points=None, kingdom_cultures=None):
        self.forts, self.path, self.links, self.gap = dict(forts), path, links, gap
        self.wars, self.allies = {frozenset(w) for w in wars}, {frozenset(a) for a in allies}
        self.villages, self.points = villages or {}, points or {}
        self.kingdom_cultures = dict(kingdom_cultures or {})
        self.owner = {f.id: f.kingdom for f in self.forts.values()}
        self._memo = {}

    @classmethod
    def synthetic(cls, forts, points, links, wars, gap, owners=None, allies=(), kingdom_cultures=None):
        w = cls(forts, lambda a, b: math.dist(points[a], points[b]), links, wars, gap, allies, None, points, kingdom_cultures)
        w.owner.update(owners or {})
        return w

    @classmethod
    def live(cls):
        ctx = sv.load_context()
        rows = sv.analyse(ctx)["rows"]
        distances, links = read_distance_cache(DISTANCE_CACHE)

        def path(a, b):
            return 0.0 if a == b else distances.get((a, b), distances.get((b, a), NO_PATH))
        stronghold_cultures = {c for c, feats in ctx["feats"].items() if "taom_garrison_last_stronghold" in feats}
        culture_counts = {}
        for r in rows:
            if r["f"]["owner_culture"]:
                counts = culture_counts.setdefault(r["kingdom"], {})
                counts[r["f"]["owner_culture"]] = counts.get(r["f"]["owner_culture"], 0) + 1
        kingdom_cultures = {k: max(counts, key=counts.get) for k, counts in culture_counts.items()}
        forts = {r["id"]: Fort(r["id"], r["name"], r["kingdom"], r["castle"], r["tier"], r["f"]["walls"],
                               sv.engine_value(r["castle"], r["f"]["prosperity"], [v["hearth"] for v in r["f"]["villages"]], r["f"]["port"]),
                               r["econ_index"],
                               r["f"]["culture"] in stronghold_cultures,
                               r["f"]["culture"] or "") for r in rows}
        towns = [f.id for f in forts.values() if not f.castle]
        gap = sum(min(path(a, b) for b in towns if b != a) for a in towns) / len(towns)
        with open(DIPLOMACY_JSON, encoding="utf-8-sig") as f:
            allies = [(r["kingdomA"], r["kingdomB"]) for r in json.load(f)["relationships"] if r["tier"] == "Permanent"]
        return cls(forts, path, links, ctx["pairs"], gap, allies, {v["id"]: r["id"] for r in rows for v in r["f"]["villages"]},
                   kingdom_cultures=kingdom_cultures)

    def with_owners(self, changes):
        w = World(self.forts, self.path, self.links, self.wars, self.gap, self.allies, self.villages, self.points, self.kingdom_cultures)
        w.owner = dict(self.owner, **changes)
        return w

    def is_stronghold(self, fort):
        f = self.forts[fort]
        if not f.stronghold:
            return False
        if not f.culture:
            return self.owner[fort] == f.kingdom
        holder_culture = self.kingdom_cultures.get(self.owner[fort])
        return bool(holder_culture) and holder_culture == f.culture

    def set_owner(self, fort, kingdom):
        self.owner[fort] = kingdom
        self._memo = {}

    def at_war(self, a, b):
        return frozenset((a, b)) in self.wars

    def allied(self, a, b):
        return frozenset((a, b)) in self.allies

    def _cached(self, key, compute):
        if key not in self._memo:
            self._memo[key] = compute()
        return self._memo[key]

    def tier(self, fort, kingdom):
        f = self.forts[fort]
        if all(x == fort or self.owner[x] != kingdom for x in self.forts):
            return "crown"
        return f.tier if f.kingdom == kingdom else "standard"

    def enemies(self, kingdom):
        return self._cached(("enemies", kingdom), lambda: [x for x in self.forts if self.at_war(kingdom, self.owner[x])])

    def exposure(self, fort, kingdom):
        def compute():
            near = [self.path(fort, e) for e in self.enemies(kingdom) if e != fort]
            near = [d for d in near if d < NO_PATH]
            return min(near) / self.gap if near else None
        return self._cached(("exposure", fort, kingdom), compute)

    def front(self, fort, attacker):
        return self._cached(("front", fort, attacker), lambda: besiege_front_score(fort, attacker, self.owner, self.links))

    def mid_settlement(self, kingdom):
        def compute():
            mine = [(f, 0.25 if self.forts[f].castle else 1.0) for f in self.forts if self.owner[f] == kingdom]
            mine += [(v, 0.1) for v, f in self.villages.items() if self.owner.get(f) == kingdom]
            return min((s for s, _ in mine), key=lambda s: sum(self.path(s, t) * w for t, w in mine if t != s)) if mine else None
        return self._cached(("mid", kingdom), compute)

    def geography(self, fort, kingdom):
        mid = self.mid_settlement(kingdom)
        if mid is None:
            return 1.0
        nearest = self._cached(("foreign", kingdom), lambda: min(self.path(f, mid) for f in self.forts if self.owner[f] != kingdom))
        d = self.path(fort, mid)
        if self.owner[fort] == kingdom and d < nearest:
            return clamp(self.gap / (nearest - d), 1.0, 4.0)
        return 1.0 / (1.0 + (d - nearest) / self.gap)

    def value_for(self, fort, kingdom):
        f = self.forts[fort]
        own = 1.0 if self.owner[fort] == kingdom else 1.0 / 1.1
        culture = 1.0 if f.kingdom == kingdom else 1.0 / 1.1
        return f.value * own * culture

    def engine_value(self, fort, kingdom):
        return self.value_for(fort, kingdom) * self.geography(fort, kingdom)


@dataclass(frozen=True)
class Army:
    id: str
    kingdom: str
    strength: float
    gaps: dict = field(default_factory=dict)
    at: str = None
    target: str = None
    mission: str = None
    sieging: bool = False


@dataclass
class Situation:
    """defence is the engine's defence estimate (num15 at the siege gate); sieges is fort -> (besieging realm, strength)."""
    world: World
    armies: list
    sieges: dict = field(default_factory=dict)
    defence: dict = field(default_factory=dict)
    lost: dict = field(default_factory=dict)
    front: dict = field(default_factory=dict)
    strategic: dict = field(default_factory=dict)
    threats: dict = field(default_factory=dict)
    config: TaomConfig = field(default_factory=TaomConfig)

    def gaps(self, army, fort):
        if fort in army.gaps:
            return army.gaps[fort]
        return self.world.path(army.at, fort) / self.world.gap if army.at else math.inf

    def in_reach(self, army, fort):
        return defend_travel_score(self.gaps(army, fort) * self.world.gap) > 0.0

    def nearest_home_siege_days(self, army):
        days = (self.gaps(army, g) * self.world.gap / UNITS_PER_DAY
                for g, (besieger, _) in self.sieges.items()
                if self.world.owner[g] == army.kingdom and self.world.at_war(besieger, army.kingdom))
        return min((d for d in days if math.isfinite(d) and d >= 0.0), default=math.inf)

    def home_siege(self, army):
        return self.nearest_home_siege_days(army) < SIEGE_REACH_DAYS


@dataclass(frozen=True)
class Score:
    total: float
    parts: dict


NOTHING = Score(0.0, {"rung": 0.0, "relief": 0.0, "value": 0.0, "distance": 0.0})


def value_term(s, p, fort, army_kingdom, viewer, own):
    f = s.world.forts[fort]
    strategic = s.strategic.get(fort)
    if strategic is None:
        strategic = strategic_term(p, s.world.exposure(fort, viewer))
    tier = {"crown": p.crown, "key": p.key, "standard": 1.0}[s.world.tier(fort, viewer)] if own else 1.0
    return sv.engine_value_term(s.world.value_for(fort, army_kingdom)) * max(f.production, 0.05) ** p.production_exponent * strategic * tier


def _defend(s, army, fort, mode, p):
    w, holder = s.world, s.world.owner[fort]
    if fort not in s.sieges or s.sieges[fort][0] == army.kingdom:
        return NOTHING
    ally = holder != army.kingdom
    if ally:
        absent = not any(a.kingdom == holder and s.in_reach(a, fort) for a in s.armies)
        if mode != "ladder" or p.allied_weight <= 0.0 or not w.allied(army.kingdom, holder) or not absent:
            return NOTHING
    besiegers = s.sieges[fort][1]
    friends = [a for a in s.armies if a.id != army.id and a.target == fort and a.mission == DEFEND and
               (a.kingdom == army.kingdom or (ally and w.allied(a.kingdom, holder)))]
    going = sum(a.strength for a in friends)
    normal_castle = w.forts[fort].castle and w.tier(fort, holder) == "standard"
    if mode == "ladder" and army.strength + going < (p.castle_relief_min_odds if normal_castle else p.relief_min_odds) * besiegers:
        return NOTHING
    strength = min(army.strength, p.defender_odds_cap * besiegers) if mode == "ladder" else army.strength
    distance = s.gaps(army, fort) * w.gap
    engine_value = w.engine_value(fort, holder)
    base = engine_score(DEFEND, EngineInputs(our_strength=strength, other_defenders=going,
                                             besieger_strength=besiegers, distance=distance, gap=w.gap, value=engine_value,
                                             is_current_target=army.target == fort and army.mission == DEFEND))
    travel = defend_travel_score(distance)
    if mode != "ladder":
        rung = s.config.besieged_fort_defender if mode == "phase1" else s.config.defender
        return Score(base * rung * travel, {"rung": rung, "relief": 1.0, "value": sv.engine_value_term(engine_value), "distance": travel})
    rung = p.defend_castle if w.forts[fort].castle else p.defend_town
    covered = 0.0 < going >= p.cover_odds * besiegers
    relief = p.relief_damping if covered else 1.0
    value = value_term(s, p, fort, holder, holder, not covered) * (p.allied_weight if ally else 1.0)
    total = base / sv.engine_value_term(engine_value) * value * rung * relief * travel * p.overall_scale
    return Score(total, {"rung": rung, "relief": relief, "value": value, "distance": travel})


def _besiege(s, army, fort, mode, p):
    w, holder, f = s.world, s.world.owner[fort], s.world.forts[fort]
    if not w.at_war(army.kingdom, holder) or (fort in s.sieges and s.sieges[fort][0] != army.kingdom):
        return NOTHING
    front = s.front.get(fort)
    if front is None:
        front = w.front(fort, army.kingdom)
        if front == 0.0 and fort in s.config.priorities.get(army.kingdom, ()):
            own = [w.path(fort, x) for x in w.forts if w.owner[x] == army.kingdom]
            front = s.config.border_floor if own and min(own) / w.gap < s.config.rescue_radius else 0.0
    if front <= 0.0:
        return NOTHING
    running = army.sieging and army.target == fort
    estimate = s.defence[fort]
    walls = 1.0 + 0.33 * f.walls
    if mode == "ladder" and f.castle and fort in s.sieges and not running:
        camp, inside = s.sieges[fort][1], estimate / walls
        if camp > 0.0 and inside >= 0.0 and camp >= p.castle_join_odds * inside:
            return NOTHING
    engine_value = w.engine_value(fort, army.kingdom)

    def engine(inflation):
        return engine_score(BESIEGE, EngineInputs(
            our_strength=army.strength * inflation, inside_strength=(estimate - 0.1) / walls, is_town=not f.castle, wall_level=f.walls,
            distance=s.gaps(army, fort) * w.gap, gap=w.gap, value=engine_value, siege_running=fort in s.sieges or running,
            besieging_target=running, is_current_target=army.target == fort and army.mission == BESIEGE,
            join_siege=(s.sieges[fort][1], estimate / walls) if fort in s.sieges and not running else None))

    aggression = s.config.aggression.get(army.kingdom, 1.0)
    relief = 1.0 if mode == "trunk" else relief_threat_multiplier(s.config, s.threats.get(fort, math.inf))
    home_siege = mode != "trunk" and s.home_siege(army)
    offence = offence_factors(s.config, army.kingdom, holder, fort, army.target == fort, home_siege)
    if mode != "ladder":
        base = engine(aggression)
        return Score(base * offence * relief * front, {"rung": offence, "relief": relief, "value": sv.engine_value_term(engine_value),
                                                       "distance": front})
    retake = s.lost.get(fort) == army.kingdom
    normal_factor = max(aggression, 2.0 / p.retake_odds) if retake else 2.0 / p.attack_odds
    can_starve = not f.castle and not w.is_stronghold(fort)
    starve_factor = 2.0 / p.starve_town_odds if can_starve and 2.0 / p.starve_town_odds > normal_factor else 0.0
    normal_rung = (p.retake_castle if f.castle else p.retake_town) if retake else (p.attack_castle if f.castle else p.attack_town)
    own_siege = running or fort in s.sieges
    weak = False
    is_starve = False
    if own_siege:
        camp = s.sieges[fort][1] if fort in s.sieges else army.strength
        camp_total = camp if running else camp + army.strength
        normal_odds = p.retake_odds if retake else p.attack_odds
        base = engine(normal_factor)
        starve_on = not f.castle and 2.0 / p.starve_town_odds > normal_factor
        if not starve_on or not (math.isfinite(camp_total) and math.isfinite(estimate) and estimate >= 0.0)                 or camp_total >= normal_odds * estimate:
            rung = normal_rung
        else:
            is_starve = starve_factor > 0.0
            rung = p.starve_town if is_starve else 1.0
            weak = True
    else:
        agg_factor = aggression if not retake and aggression > normal_factor else 0.0
        base = engine(normal_factor)
        if base > 0.0:
            rung = normal_rung
        else:
            if starve_factor > 0.0:
                base = engine(starve_factor)
                rung = p.starve_town
                weak = True
                is_starve = True
            if base <= 0.0 and agg_factor > starve_factor:
                base = engine(agg_factor)
                rung = 1.0
                weak = True
                is_starve = False
    if base <= 0.0:
        return NOTHING
    hold = 1.0
    if running:
        running_rung = max(1.0, rung * 1.3 / 4.0)
        if weak:
            configured = (rung * p.weak_camp_factor / 4.0) / running_rung
            start_factor = 2.0 / p.starve_town_odds if is_starve else (aggression if math.isfinite(aggression) and aggression > 0.0 else 1.0)
            parity = 1.3 * rung * start_factor / normal_factor / 4.0 / running_rung
            hold = max(configured, parity)
        rung = running_rung
    weak_home = home_siege_weak_term(p, s.nearest_home_siege_days(army)) if weak and not f.castle else 1.0
    value = value_term(s, p, fort, army.kingdom, army.kingdom if retake else holder, retake)
    travel = max(0.1, defend_travel_score(s.gaps(army, fort) * w.gap)) ** p.attack_travel * hold
    total = base / sv.engine_value_term(engine_value) * value * rung * weak_home * offence * relief * front * travel * p.overall_scale
    return Score(total, {"rung": rung, "relief": relief, "value": value, "distance": front * travel})


def score(s, army, fort, mission, mode, p=None):
    return (_defend if mission == DEFEND else _besiege)(s, army, fort, mode, p or CHOSEN)


def options(s, army):
    return [(f, DEFEND) for f in s.sieges] + [(f, BESIEGE) for f in s.defence]


def decide(s, army, mode, p=None):
    ranked = sorted(((score(s, army, f, m, mode, p).total, f, m) for f, m in options(s, army)), key=lambda t: -t[0])
    return (ranked[0][1], ranked[0][2]) if ranked and ranked[0][0] > 0.0 else (None, None)


def settle(s, mode, p=None, rounds=20):
    """Armies think in turn, each seeing the others' present target, until nobody changes."""
    armies = list(s.armies)
    for n in range(rounds):
        changed = False
        for i, a in enumerate(armies):
            choice = decide(replace_situation(s, armies), a, mode, p)
            if choice != (a.target, a.mission):
                armies[i], changed = replace(a, target=choice[0], mission=choice[1], sieging=False), True
        if not changed:
            return armies, n
    return armies, None


def replace_situation(s, armies, sieges=None):
    return Situation(s.world, armies, s.sieges if sieges is None else sieges, s.defence, s.lost, s.front, s.strategic, s.threats, s.config)


def march(s, army, points, start, mode, p=None, days=12.0, step_hours=3.0):
    """Walk one army over a flat map (coordinates in gaps) and list its targets; a siege starts on arrival."""
    pos, sieges, log = start, dict(s.sieges), []
    step = UNITS_PER_DAY * step_hours / 24.0 / s.world.gap
    for _ in range(int(days * 24.0 / step_hours)):
        army = replace(army, gaps={f: math.dist(pos, xy) for f, xy in points.items()})
        now = replace_situation(s, [army], sieges)
        target, mission = decide(now, army, mode, p)
        if (target, mission) != (army.target, army.mission):
            if army.sieging:
                sieges.pop(army.target, None)
            army = replace(army, target=target, mission=mission, sieging=False)
            log.append((target, mission))
        if target is None:
            break
        away = math.dist(pos, points[target])
        if away <= step:
            pos = points[target]
            if mission == DEFEND:
                break
            if not army.sieging:
                army = replace(army, sieging=True)
                sieges[target] = (army.kingdom, army.strength)
        else:
            pos = tuple(a + (b - a) * step / away for a, b in zip(pos, points[target]))
    return log


@dataclass(frozen=True)
class Scenario:
    key: str
    title: str
    expected: str
    cases: tuple


@dataclass(frozen=True)
class Result:
    key: str
    title: str
    expected: str
    ok: bool
    worst: str
    margin: float
    passed: int
    total: int
    no_rival: int = 0


def ratio(high, low):
    if high <= 0.0:
        return 0.0
    return math.inf if low <= 0.0 else high / low


ZERO, TIE = "zero", "tie"


def evaluate(scenario, mode, p):
    """A case is (label, fn) or (label, fn, kind). fn returns the margin of the expected option over its rival; 1.0 or
    more passes. no_rival counts margins of infinity, where the rival scores 0, unless the case says kind ZERO (the
    scenario expects that zero). A TIE case checks that nothing changed (fn returns 1.0 for that, below 1.0 if not); it
    is left out of the smallest margin because it is 1.0 by design."""
    rows = [(case[1](mode, p), case[0], case[2] if len(case) > 2 else None) for case in scenario.cases]
    shown = [(m, label) for m, label, kind in rows if kind != TIE] or [(1.0, rows[0][1])]
    worst = min(shown, key=lambda t: t[0])
    good = sum(m >= 1.0 for m, _, _ in rows)
    no_rival = sum(math.isinf(m) and kind != ZERO for m, _, kind in rows)
    return Result(scenario.key, scenario.title, scenario.expected, good == len(rows), worst[1], worst[0], good, len(rows), no_rival)


def cell(result):
    return f"{'PASS' if result.ok else 'FAIL'} {result.passed}/{result.total}" + (f" ({result.no_rival} no rival)" if result.no_rival else "")


GONDOR, MORDOR, ROHAN, ISENGARD = "empire_w", "empire_s", "vlandia", "isengard"
MINAS_TIRITH, WEST_OSGILIATH, EAST_OSGILIATH, PELARGIR, DOL_AMROTH = "town_EW1", "town_EW2", "town_EW3", "town_EW4", "town_EW5"
CAIR_ANDROS, MINAS_MORGUL, EDORAS, HELMS_DEEP = "castle_EW4", "town_ES2", "town_V1", "town_V2"
MEN = 3000.0
WIN_ODDS = (1.5, 2.0)
RELIEF_ODDS = (1.0, 1.25, 2.0)
ENGINE_ATTACK_ODDS = 1.2  # MobilePartyAi.cs:1243: a relief attacks a fort's besiegers above this
TWO_ARMY_ODDS = (1.0, 1.2, 1.25, 2.0)
EQUAL_GAPS = (0.5, 1.0, 2.0)
ALLY_TEST_WEIGHT = 0.15
RETAKE_FRONT = {"town": 1.09, "castle": 0.86}


def build_scenarios(world, ally_weight=ALLY_TEST_WEIGHT, config=None):
    name = {f.id: f.name for f in world.forts.values()}
    cfg = config or TaomConfig.load()

    def pick(kingdom, castle=None, tier=None):
        return [f.id for f in world.forts.values() if f.kingdom == kingdom and (castle is None or f.castle == castle) and
                (tier is None or f.tier == tier)]

    def versus(w, kingdom, good, bad, sieges=None, defence=None, lost=None, men=MEN, **kw):
        """Margin of the option `good` over `bad`; each is (fort, mission, gaps)."""
        def fn(mode, p):
            g, b = good, bad
            army = Army("x", kingdom, men, gaps={g[0]: g[2], b[0]: b[2]}, **kw.get("army", {}))
            s = Situation(w, [army], sieges or {}, defence or {}, lost or {}, kw.get("front", {}), kw.get("strategic", {}), config=cfg)
            return ratio(score(s, army, g[0], g[1], mode, p).total, score(s, army, b[0], b[1], mode, p).total)
        return fn

    def both_besieged(kingdom, good, bad, gaps, w=world, odds=1.0):
        return versus(w, kingdom, (good, DEFEND, gaps), (bad, DEFEND, gaps), sieges={good: ("foe", MEN / odds), bad: ("foe", MEN / odds)})

    out = []
    fallen = world.with_owners({WEST_OSGILIATH: MORDOR, EAST_OSGILIATH: MORDOR})
    lost = {WEST_OSGILIATH: GONDOR, EAST_OSGILIATH: GONDOR}
    cases = []
    for w, target, was_lost in ((fallen, WEST_OSGILIATH, lost), (fallen, EAST_OSGILIATH, lost), (world, MINAS_MORGUL, {})):
        for odds in WIN_ODDS:
            for relief in RELIEF_ODDS:
                cases.append((f"{name[target]} winnable at {odds}x, relief {relief}x the besiegers",
                              versus(w, GONDOR, (MINAS_TIRITH, DEFEND, 3.0), (target, BESIEGE, 1.0), {MINAS_TIRITH: (MORDOR, MEN / relief)},
                                     {target: MEN / odds}, was_lost)))
    out.append(Scenario("a", "Minas Tirith besieged 3 gaps away, Osgiliath (or Minas Morgul) winnable 1 gap away", "defend Minas Tirith", tuple(cases)))

    interior = [f for f in pick(GONDOR, castle=False) if world.exposure(f, GONDOR) >= 2.0 and world.forts[f].tier == "standard"]
    out.append(Scenario("b", "West (and East) Osgiliath besieged against an interior Gondor town besieged, one army", "Osgiliath", tuple(
        (f"{name[o]} against {name[t]} at {g} gaps", both_besieged(GONDOR, o, t, g))
        for o in (WEST_OSGILIATH, EAST_OSGILIATH) for t in interior for g in EQUAL_GAPS)))

    better = [f for f in pick(GONDOR, castle=True) if world.exposure(f, GONDOR) >= 2.0 and
              world.forts[f].production > world.forts[CAIR_ANDROS].production]
    out.append(Scenario("c", "Cair Andros (a front fort) against an interior castle with better villages, both besieged", "Cair Andros", tuple(
        (f"{name[CAIR_ANDROS]} against {name[t]}", both_besieged(GONDOR, CAIR_ANDROS, t, 1.0)) for t in better)))

    kingdoms = sorted({f.kingdom for f in world.forts.values()})
    out.append(Scenario("d", "A crown fort besieged against a key fort besieged at equal distance, every realm", "the crown fort", tuple(
        (f"{k}: {name[c]} against {name[x]}", both_besieged(k, c, x, 1.0))
        for k in kingdoms for c in pick(k, tier="crown") for x in pick(k, tier="key"))))

    def attack_against_defence(k, target, own, odds, relief, g):
        return versus(world, k, (target, BESIEGE, g), (own, DEFEND, g), {own: (world.owner[target], MEN / relief)}, {target: MEN / odds})
    out.append(Scenario("e", "A front-line town winnable at 1.5x to 2x against defending a standard town at equal distance",
                        "attack scores at least as high", tuple(
                            (f"{k}: attack {name[t]} at {odds}x, defend {name[o]} ({relief}x) at {g} gaps",
                             attack_against_defence(k, t, o, odds, relief, g))
                            for k, t in ((GONDOR, MINAS_MORGUL), (MORDOR, EAST_OSGILIATH))
                            for o in pick(k, castle=False, tier="standard") for odds in WIN_ODDS for relief in RELIEF_ODDS for g in EQUAL_GAPS)))

    def median_fort(castle):
        mine = [world.forts[f] for f in pick(GONDOR, castle=castle, tier="standard")]
        return Fort("castle" if castle else "town", "median", GONDOR, castle, "standard", 2, sv.median([f.value for f in mine]), 1.0)

    def rung_world():
        forts = {n + m.id: replace(m, id=n + m.id) for n in ("own ", "lost ") for m in (median_fort(False), median_fort(True))}
        forts["foe castle"] = replace(median_fort(True), id="foe castle", kingdom=MORDOR)
        forts["foe town"] = replace(median_fort(False), id="foe town", kingdom=MORDOR)
        forts["foe town 2"] = replace(median_fort(False), id="foe town 2", kingdom=MORDOR)
        forts["foe town strong"] = replace(median_fort(False), id="foe town strong", kingdom=MORDOR, stronghold=True)
        pts = {n: (0.0, 100.0 * i) for i, n in enumerate(forts)}
        return World.synthetic(forts, pts, {n: [] for n in forts}, [(GONDOR, MORDOR)], world.gap,
                               owners={n: MORDOR for n in forts if n.startswith("lost")})
    rw = rung_world()

    def rung_case(high, low, g, relief, odds):
        lost_forts = {n: GONDOR for n in rw.forts if n.startswith("lost")}
        mission = {"own": DEFEND, "lost": BESIEGE, "foe": BESIEGE}
        return versus(rw, GONDOR, (high, mission[high.split()[0]], g), (low, mission[low.split()[0]], g),
                      {n: (MORDOR, MEN / relief) for n in rw.forts if n.startswith("own")}, {n: MEN / odds for n in rw.forts if not n.startswith("own")}, lost_forts,
                      front={n: RETAKE_FRONT[n.split()[1]] for n in rw.forts}, strategic={n: 1.0 for n in rw.forts})
    out.append(Scenario("f", "Equal strategic role: defend town, retake town, defend castle, retake castle (retakes at 1.25x and 2x)",
                        "that order, at equal distance", tuple(
                            (f"{h} over {lo} at {g} gaps, relief {r}x, retake {odds}x", rung_case(h, lo, g, r, odds))
                            for h, lo in (("own town", "lost town"), ("lost town", "own castle"), ("own castle", "lost castle"))
                            for g in EQUAL_GAPS for r in RELIEF_ODDS for odds in (1.25, 2.0))))

    out.append(Scenario("o", "Equal strategic role and front score: retake a castle against attack a castle (both winnable)", "retake the castle", tuple(
        (f"{odds}x at {g} gaps", rung_case("lost castle", "foe castle", g, 1.0, odds)) for odds in WIN_ODDS for g in EQUAL_GAPS)))

    out.append(Scenario("g", "A besieged castle beyond the 8-day reach against a reachable town attack (2.5x)", "attack the town", tuple(
        (f"{name[CAIR_ANDROS]} {far} gaps away, {name[MINAS_MORGUL]} {near} gaps away",
         versus(world, GONDOR, (MINAS_MORGUL, BESIEGE, near), (CAIR_ANDROS, DEFEND, far), {CAIR_ANDROS: (MORDOR, MEN)}, {MINAS_MORGUL: MEN / 2.5}),
         ZERO)
        for far in (7.4, 9.0) for near in (1.0, 4.0))))

    def two_armies(kingdom, first, second, gaps, odds):
        def fn(mode, p):
            men = MEN * odds
            armies = [Army(i, kingdom, men, gaps={first: gaps, second: gaps}) for i in ("x", "y")]
            s = Situation(world, armies, {first: ("foe", MEN), second: ("foe", MEN)}, config=cfg)
            done, rounds = settle(s, mode, p)
            lead = decide(s, armies[0], mode, p)[0]
            if lead is None:
                return 0.0
            other = second if lead == first else first
            placed = replace_situation(s, [replace(armies[0], target=lead, mission=DEFEND), armies[1]])
            alone, with_him = (score(placed, armies[1], f, DEFEND, mode, p).total for f in (other, lead))
            together = odds <= ENGINE_ATTACK_ODDS
            margin = ratio(with_him, alone) if together else ratio(alone, with_him)
            return margin if rounds is not None and {a.target for a in done} == ({lead} if together else {first, second}) else min(margin, 0.999)
        return fn
    home = pick(GONDOR)
    pairs = [(a, b) for i, a in enumerate(home) for b in home[i + 1:]]
    out.append(Scenario("h", "Two Gondor forts besieged (every pair), two armies at the same place",
                        f"one army each when each can attack its camp alone (above {ENGINE_ATTACK_ODDS}x), else both at one fort", tuple(
        (f"{name[a]} and {name[b]}, each army {odds}x the besiegers", two_armies(GONDOR, a, b, 1.5, odds))
        for a, b in pairs for odds in TWO_ARMY_ODDS)))

    others = [f for f in pick(ROHAN) if f not in (EDORAS, HELMS_DEEP)]
    out.append(Scenario("i", "Rohan: Edoras is the crown, Helm's Deep is second", "Edoras, then Helm's Deep, then every other Rohan fort; two armies as in h", tuple(
        [("Edoras against Helm's Deep", both_besieged(ROHAN, EDORAS, HELMS_DEEP, 1.0))] +
        [(f"{name[c]} against {name[f]}", both_besieged(ROHAN, c, f, 1.0)) for c in (EDORAS, HELMS_DEEP) for f in others] +
        [(f"two armies at {odds}x", two_armies(ROHAN, EDORAS, HELMS_DEEP, 1.5, odds)) for odds in TWO_ARMY_ODDS])))

    weak = [f for f in world.forts if world.at_war(GONDOR, world.owner[f]) and world.front(f, GONDOR) > 0.0]
    out.append(Scenario("j", "A weak garrison (10x odds) 4 gaps away while an own key fort is besieged 2 gaps away", "defend the key fort", tuple(
        (f"{name[k]} (relief {r}x) against {name[f]}",
         versus(world, GONDOR, (k, DEFEND, 2.0), (f, BESIEGE, 4.0), {k: (MORDOR, MEN / r)}, {f: MEN / 10.0}))
        for k in pick(GONDOR, tier="key") for f in weak for r in (0.75, 1.0, 1.25))))

    prizes = [f for f in world.forts if world.at_war(ROHAN, world.owner[f]) and world.front(f, ROHAN) > 0.0]

    def ally(target, own_near, weight_zero=False):
        def fn(mode, p):
            q = replace(p, allied_weight=0.0 if weight_zero else ally_weight)
            rohan = Army("r", ROHAN, MEN, gaps={MINAS_TIRITH: 1.0, target: 1.0})
            armies = [rohan] + ([Army("g", GONDOR, MEN, gaps={MINAS_TIRITH: 4.0})] if own_near else [])
            s = Situation(world, armies, {MINAS_TIRITH: (MORDOR, MEN)}, {target: MEN / 2.0}, config=cfg)
            help_, take = score(s, rohan, MINAS_TIRITH, DEFEND, mode, q).total, score(s, rohan, target, BESIEGE, mode, q).total
            return (math.inf if help_ == 0.0 else 0.0) if own_near or weight_zero else ratio(help_, take)
        return fn

    def own_first(own):
        def fn(mode, p):
            q = replace(p, allied_weight=ally_weight)
            army = Army("r", ROHAN, MEN, gaps={MINAS_TIRITH: 1.0, own: 1.0})
            s = Situation(world, [army], {MINAS_TIRITH: (MORDOR, MEN), own: ("foe", MEN)}, config=cfg)
            return ratio(score(s, army, own, DEFEND, mode, q).total, score(s, army, MINAS_TIRITH, DEFEND, mode, q).total)
        return fn
    tiered = [f for f in pick(ROHAN) if world.forts[f].tier != "standard"]
    out.append(Scenario("k", f"Allied relief: a Rohan army 1 gap from besieged Minas Tirith, a winnable fort 1 gap away (weight {ally_weight})",
                        "relieve with no Gondor army in reach; no effect with one, or at weight 0; own crown and key forts come first", tuple(
                            [(f"no Gondor army, {name[t]} winnable", ally(t, False)) for t in prizes] +
                            [(f"own {name[f]} besieged too", own_first(f)) for f in tiered] + [("a Gondor army 4 gaps away", ally(prizes[0], True), ZERO), ("weight 0", ally(prizes[0], False, True), ZERO)])))

    def lone(tiered):
        forts = {"last": Fort("last", "last castle", "home", True, "crown" if tiered else "standard", 2, sv.engine_value(True, 900, [400, 400], False), 1.0),
                 "prize": Fort("prize", "prize town", "foe", False, "standard", 2, sv.engine_value(False, 4000, [400, 400, 400], False), 1.0)}
        return World.synthetic(forts, {"last": (0.0, 0.0), "prize": (1.5 * world.gap, 0.0)}, {"last": ["prize"], "prize": ["last"]},
                               [("home", "foe")], world.gap)
    out.append(Scenario("p", "Fake data: a kingdom with one castle, besieged 2 gaps away; a winnable town (2.5x) 1 gap away", "defend the last castle", tuple(
        (f"{'in' if t else 'not in'} the tier table, relief {r}x",
         versus(lone(t), "home", ("last", DEFEND, 2.0), ("prize", BESIEGE, 1.0), {"last": ("foe", MEN / r)}, {"prize": MEN / 2.5}))
        for t in (True, False) for r in RELIEF_ODDS)))

    big = 10.0 * MEN
    out.append(Scenario("q", "Fake data: an army of 10x, ours or theirs", "ours keeps the same order; none marches to 10x besiegers for nothing", (
        ("ours 10x: Minas Tirith 3 gaps away before Minas Morgul 1 gap away",
         versus(world, GONDOR, (MINAS_TIRITH, DEFEND, 3.0), (MINAS_MORGUL, BESIEGE, 1.0), {MINAS_TIRITH: (MORDOR, MEN)}, {MINAS_MORGUL: MEN}, men=big)),
        ("ours 10x: Pelargir 2 gaps away before a weak castle 1 gap away",
         versus(world, GONDOR, (PELARGIR, DEFEND, 2.0), ("castle_ES3", BESIEGE, 1.0), {PELARGIR: (MORDOR, MEN)}, {"castle_ES3": MEN}, men=big)),
        ("theirs 10x at Minas Tirith: attack winnable Minas Morgul at equal distance",
         versus(world, GONDOR, (MINAS_MORGUL, BESIEGE, 1.0), (MINAS_TIRITH, DEFEND, 1.0), {MINAS_TIRITH: (MORDOR, big)}, {MINAS_MORGUL: MEN / 1.5}), ZERO),
        ("theirs 10x at Minas Tirith: relieve Pelargir (equal strength) at equal distance",
         versus(world, GONDOR, (PELARGIR, DEFEND, 1.0), (MINAS_TIRITH, DEFEND, 1.0), {MINAS_TIRITH: (MORDOR, big), PELARGIR: ("foe", MEN)}), ZERO))))

    def relief_alone(fort, men):
        go = men >= 3000.0 * (0.5 if fort == MINAS_TIRITH else 1.0)

        def fn(mode, p):
            army = Army("x", GONDOR, men, gaps={fort: 1.0})
            total = score(Situation(world, [army], {fort: (MORDOR, 3000.0)}, config=cfg), army, fort, DEFEND, mode, p).total
            return math.inf if (total > 0.0) == go else 0.0
        return fn
    out.append(Scenario("r", "One army alone near a fort besieged by 3,000, no other target", "to a crown from half of the camp, to a normal castle from the camp's strength", tuple(
        (f"{men} men at {name[f]}", relief_alone(f, men), ZERO)
        for f in (MINAS_TIRITH, CAIR_ANDROS) for men in (500.0, 1000.0, 2000.0, 2999.0, 3000.0))))

    def in_siege(own, gaps, stay, relief):
        me = {"target": MINAS_MORGUL, "mission": BESIEGE, "sieging": True}
        attack, defend = (MINAS_MORGUL, BESIEGE, 0.0), (own, DEFEND, gaps)
        w = world
        return versus(w, GONDOR, attack if stay else defend, defend if stay else attack,
                      {own: (MORDOR, MEN / relief), MINAS_MORGUL: (GONDOR, MEN)}, {MINAS_MORGUL: MEN / 2.0}, army=me)
    castles = pick(GONDOR, castle=True)
    out.append(Scenario("l", "An army besieging a winnable town while an own castle is besieged 2 gaps away", "stay at the town", tuple(
        (f"{name[c]}, relief {r}x", in_siege(c, 2.0, True, r)) for c in castles for r in RELIEF_ODDS)))
    out.append(Scenario("m", "An army besieging a winnable town while Minas Tirith is besieged 1 gap away", "leave for Minas Tirith", tuple(
        (f"relief {r}x", in_siege(MINAS_TIRITH, 1.0, False, r)) for r in RELIEF_ODDS)))

    def steady(own, own_at, town_at, start, relief):
        def fn(mode, p):
            s = Situation(world, [], {own: (MORDOR, MEN / relief)}, {MINAS_MORGUL: MEN / 2.0}, config=cfg)
            log = march(s, Army("x", GONDOR, MEN), {own: own_at, MINAS_MORGUL: town_at}, start, mode, p)
            return math.inf if len(log) == 1 else 1.0 / max(len(log), 1) if log else 0.0
        return fn
    out.append(Scenario("n", "One army marches between a besieged own fort and a winnable town, 12 days", "it never turns around", tuple(
        (f"{name[o]} {d} gaps from the town, start {x} gaps along, relief {r}x", steady(o, (d, 0.0), (0.0, 0.0), (d * x, 0.3), r), ZERO)
        for o in (MINAS_TIRITH, PELARGIR, EAST_OSGILIATH, "town_EW7", CAIR_ANDROS, "castle_EW1") for d in (0.5, 1.0, 2.0, 4.0)
        for x in (0.25, 0.5, 0.75) for r in RELIEF_ODDS)))

    def two_castles():
        forts = {"base": Fort("base", "base", "home", False, "standard", 2, sv.engine_value(False, 4000, [400, 400, 400], False), 1.0),
                 "castle A": Fort("castle A", "castle A", "foe", True, "standard", 2, sv.engine_value(True, 900, [400, 400], False), 1.0),
                 "castle B": Fort("castle B", "castle B", "foe", True, "standard", 2, sv.engine_value(True, 900, [400, 400], False), 1.0)}
        return World.synthetic(forts, {"base": (0.0, 0.0), "castle A": (world.gap, 0.0), "castle B": (-world.gap, 0.0)},
                               {"base": ["castle A", "castle B"], "castle A": ["base"], "castle B": ["base"]}, [("home", "foe")], world.gap)
    twins = two_castles()

    def strictly(margin):
        return margin if margin > 1.0 + 1e-9 else min(margin, 0.999)

    def enemy_army_near(gaps, factor, counts):
        def fn(mode, p):
            army = Army("x", "home", MEN, gaps={"castle A": 1.0, "castle B": 1.0})
            enemy = MEN * cfg.relief_ratio * factor
            threats = {"castle A": nearest_relief_threat(cfg, MEN, [(enemy, gaps)])}
            s = Situation(twins, [army], {}, {"castle A": MEN / 2.5, "castle B": MEN / 2.5}, threats=threats, config=cfg)
            a, b = (score(s, army, c, BESIEGE, mode, p).total for c in ("castle A", "castle B"))
            if counts:
                return strictly(ratio(b, a))
            return 1.0 if a > 0.0 and abs(a - b) <= 1e-9 * a else 0.5
        return fn
    out.append(Scenario("s", "Two equal winnable castles at equal distance, an enemy army at 0, 1 and 2.5 gaps from one, just above and just below "
                             "the relief strength ratio", "take the other castle when the army counts; no change when it is beyond the radius or below the ratio", tuple(
        (f"enemy army {gaps} gaps from castle A, {label} {cfg.relief_ratio} times ours", enemy_army_near(gaps, factor, counts),
         None if counts else TIE)
        for gaps in (0.0, 1.0, 2.5) for label, factor in (("just above", 1.01), ("just below", 0.99))
        for counts in [factor > 1.0 and gaps <= cfg.relief_radius])))

    def goods_world():
        value = sv.engine_value(True, 900, [400, 400], False)
        forts = {"rich": Fort("rich", "rich castle", "home", True, "standard", 2, value, 2.0),
                 "poor": Fort("poor", "poor castle", "home", True, "standard", 2, value, 1.0),
                 "front": Fort("front", "enemy town", "foe", False, "standard", 2, value, 1.0)}
        return World.synthetic(forts, {"rich": (world.gap, 0.0), "poor": (-world.gap, 0.0), "front": (0.0, 2.0 * world.gap)},
                               {n: [] for n in forts}, [("home", "foe")], world.gap)
    richer = goods_world()

    def richer_first(gaps, relief):
        inner = versus(richer, "home", ("rich", DEFEND, gaps), ("poor", DEFEND, gaps),
                       sieges={"rich": ("foe", MEN / relief), "poor": ("foe", MEN / relief)})
        return lambda mode, p: strictly(inner(mode, p))
    out.append(Scenario("t", "Fake data: two own castles at the same exposure, the same tier and the same distance, both besieged; "
                             "one has villages with twice the goods", "the richer castle", tuple(
        (f"{gaps} gaps away, relief {r}x", richer_first(gaps, r)) for gaps in EQUAL_GAPS for r in RELIEF_ODDS)))

    join_defence = MEN / 2.5
    join_inside = join_defence / (1.0 + 0.33 * twins.forts["castle A"].walls)
    out.append(Scenario("u", "Fake data: an enemy castle our realm already besieges with 2x, 3x or 4x the men inside, "
                             "and another winnable castle farther away", "take the other castle", tuple(
        (f"camp {mult:g}x the men inside",
         versus(twins, "home", ("castle B", BESIEGE, 2.0), ("castle A", BESIEGE, 1.0),
                {"castle A": ("home", mult * join_inside)}, {"castle A": join_defence, "castle B": join_defence}),
         ZERO)
        for mult in (2.0, 3.0, 4.0))))

    def town_and_castle():
        forts = {"base": twins.forts["base"],
                 "town A": Fort("town A", "town A", "foe", False, "standard", 2, sv.engine_value(False, 4000, [400, 400, 400], False), 1.0),
                 "castle B": twins.forts["castle B"]}
        return World.synthetic(forts, {"base": (0.0, 0.0), "town A": (world.gap, 0.0), "castle B": (-world.gap, 0.0)},
                               {"base": ["town A", "castle B"], "town A": ["base"], "castle B": ["base"]}, [("home", "foe")], world.gap)
    town_siege = town_and_castle()

    def can_join(w, fort, mult):
        inside = join_defence / (1.0 + 0.33 * w.forts[fort].walls)

        def fn(mode, p):
            army = Army("x", "home", MEN, gaps={fort: 1.0})
            s = Situation(w, [army], {fort: ("home", mult * inside)}, {fort: join_defence}, config=cfg)
            return math.inf if score(s, army, fort, BESIEGE, mode, p).total > 0.0 else 0.0
        return fn
    out.append(Scenario("v", "Fake data: an own siege at a castle with 1x or 1.5x the men inside, or at a town with 2x or 3x",
                        "the army may join", tuple(
        [(f"castle, camp {mult:g}x", can_join(twins, "castle A", mult), ZERO) for mult in (1.0, 1.5)] +
        [(f"town, camp {mult:g}x", can_join(town_siege, "town A", mult), ZERO) for mult in (2.0, 3.0)])))

    def starve_alone(kingdom, target, go):
        def fn(mode, p):
            army = Army("x", kingdom, MEN, gaps={target: 1.0})
            total = score(Situation(world, [army], {}, {target: MEN / 1.2}, config=cfg), army, target, BESIEGE, mode, p).total
            return math.inf if (total > 0.0) == go else 0.0
        return fn
    stronghold_towns = [(k, f.id) for k in kingdoms if cfg.aggression.get(k, 1.0) <= 1.0
                        for f in sorted(world.forts.values(), key=lambda x: x.id)
                        if not f.castle and world.is_stronghold(f.id) and world.at_war(k, f.kingdom) and world.front(f.id, k) > 0.0]
    if not stronghold_towns:
        raise ValueError("scenario w: no Last Stronghold town in reach")
    out.append(Scenario("w", "One army at 1.2x and one foreign town in reach",
                        "starts the siege at a normal town, does not at a stronghold town", tuple(
                            [(f"{k}: {name[t]}", starve_alone(k, t, True), ZERO) for k, t in ((GONDOR, MINAS_MORGUL), (MORDOR, EAST_OSGILIATH))] +
                            [(f"{k}: stronghold {name[t]}", starve_alone(k, t, False), ZERO) for k, t in stronghold_towns])))

    def starve_case(high, low, g, relief, odds):
        lost_forts = {n: GONDOR for n in rw.forts if n.startswith("lost")}
        mission = {"own": DEFEND, "lost": BESIEGE, "foe": BESIEGE}
        defence = {n: MEN / (1.2 if n == "foe town" else odds) for n in rw.forts if not n.startswith("own")}
        return versus(rw, GONDOR, (high, mission[high.split()[0]], g), (low, mission[low.split()[0]], g),
                      {n: (MORDOR, MEN / relief) for n in rw.forts if n.startswith("own")}, defence, lost_forts,
                      front={n: 0.6 for n in rw.forts}, strategic={n: 1.0 for n in rw.forts})
    out.append(Scenario("x", "Equal strategic role: starve town at 1.2x against attack castle, defend castle, defend town and retake town",
                        "above attack castle (1.5x or 2x), below defend castle, defend town and retake town (1.25x or 2x), at equal distance", tuple(
                            [(f"starve town over foe castle at {g} gaps, attack {odds}x", starve_case("foe town", "foe castle", g, 1.0, odds))
                             for g in EQUAL_GAPS for odds in WIN_ODDS] +
                            [(f"{h} over starve town at {g} gaps, relief {r}x", starve_case(h, "foe town", g, r, 1.2))
                             for h in ("own castle", "own town") for g in EQUAL_GAPS for r in RELIEF_ODDS] +
                            [(f"lost town over starve town at {g} gaps, retake {odds}x", starve_case("lost town", "foe town", g, 1.0, odds))
                             for g in EQUAL_GAPS for odds in (1.25, 2.0)])))

    def weak_camp_leave(camp, own, g, relief):
        me = {"target": camp, "mission": BESIEGE, "sieging": True}
        return versus(rw, GONDOR, (own, DEFEND, g), (camp, BESIEGE, 0.0),
                      {own: (MORDOR, MEN / relief), camp: (GONDOR, MEN)}, {camp: MEN / 1.2},
                      front={n: 0.6 for n in rw.forts}, strategic={n: 1.0 for n in rw.forts}, army=me)
    out.append(Scenario("y", "Equal strategic role: standing weak camp (starve town or rung 1 at 1.2x) while an own castle or town is besieged in reach",
                        "leave for the besieged own castle or own town", tuple(
                            [(f"leave {camp} for {own} at {g} gaps, relief {r}x", weak_camp_leave(camp, own, g, r))
                             for camp in ("foe town", "foe town strong") for own in ("own castle", "own town")
                             for g in (1.0, 2.0) for r in RELIEF_ODDS])))

    def weak_camp_stay(camp, rival, g, odds):
        me = {"target": camp, "mission": BESIEGE, "sieging": True}
        return versus(rw, GONDOR, (camp, BESIEGE, 0.0), (rival, BESIEGE, g),
                      {camp: (GONDOR, MEN)}, {camp: MEN / 1.2, rival: MEN / odds},
                      front={n: 0.6 for n in rw.forts}, strategic={n: 1.0 for n in rw.forts}, army=me)
    out.append(Scenario("z", "Equal strategic role: standing weak camp (starve town or rung 1 at 1.2x) against another weak town (1.2x) or a castle attack (1.5x or 2x)",
                        "stay at the standing weak camp", tuple(
                            [(f"stay at {camp} over weak town at {g} gaps", weak_camp_stay(camp, "foe town 2", g, 1.2))
                             for camp in ("foe town", "foe town strong") for g in (1.0, 2.0)] +
                            [(f"stay at {camp} over foe castle ({odds}x) at {g} gaps", weak_camp_stay(camp, "foe castle", g, odds))
                             for camp in ("foe town", "foe town strong") for g in (1.0, 2.0) for odds in WIN_ODDS])))

    def no_flip(own, g, relief, with_castle):
        def fn(mode, p):
            gaps = {"foe town": 0.0, own: g}
            defence = {"foe town": MEN / 1.2}
            if with_castle:
                gaps["foe castle"] = 1.0
                defence["foe castle"] = MEN / 1.5
            front = {n: 0.6 for n in rw.forts}
            strategic = {n: 1.0 for n in rw.forts}
            standing = Army("x", GONDOR, MEN, gaps=gaps, target="foe town", mission=BESIEGE, sieging=True)
            s_stay = Situation(rw, [standing], {own: (MORDOR, MEN / relief), "foe town": (GONDOR, MEN)}, defence, front=front, strategic=strategic, config=cfg)
            stay = score(s_stay, standing, "foe town", BESIEGE, mode, p).total
            rival_stay = max((score(s_stay, standing, f, m, mode, p).total for f, m in options(s_stay, standing) if (f, m) != ("foe town", BESIEGE)), default=0.0)
            if decide(s_stay, standing, mode, p) == ("foe town", BESIEGE):
                return ratio(stay, rival_stay)
            lifted = replace(standing, sieging=False)
            s_lifted = Situation(rw, [lifted], {own: (MORDOR, MEN / relief)}, defence, front=front, strategic=strategic, config=cfg)
            restart = score(s_lifted, lifted, "foe town", BESIEGE, mode, p).total
            rival_after = max((score(s_lifted, lifted, f, m, mode, p).total for f, m in options(s_lifted, lifted) if (f, m) != ("foe town", BESIEGE)), default=0.0)
            return min(ratio(rival_after, restart), 0.999) if decide(s_lifted, lifted, mode, p) == ("foe town", BESIEGE) else ratio(rival_after, restart)
        return fn
    out.append(Scenario("aa", "No flip: standing weak camp at foe town (1.2x) while an own fort is besieged at 1, 2 or 4 gaps, with or without an open foe castle (1.5x)",
                        "stay at the camp, or leave and pick something other than the town", tuple(
                            (f"{own} at {g} gaps, relief {r}x" + (", foe castle open" if c else ""), no_flip(own, g, r, c),
                             ZERO if not c and r < (1.0 if own == "own castle" else 0.5) else None)
                            for own in ("own castle", "own town") for g in (1.0, 2.0, 4.0)
                            for r in (0.4, 0.75, 1.0, 1.25, 2.0) for c in (False, True))))
    return out


def run_scenarios(world, mode, p=None, scenarios=None):
    return [evaluate(sc, mode, p or CHOSEN) for sc in scenarios or build_scenarios(world)]


SWEEP = {
    "production_exponent": [round(0.05 * i, 2) for i in range(0, 31)],
    "w_exposure": [round(0.1 * i, 2) for i in range(0, 81)],
    "crown": [round(0.1 * i, 2) for i in range(10, 101)],
    "key": [round(0.05 * i, 2) for i in range(20, 81)],
    "defend_town": [round(0.1 * i, 2) for i in range(10, 101)],
    "defend_castle": [round(0.1 * i, 2) for i in range(10, 101)],
    "attack_town": [round(0.1 * i, 2) for i in range(10, 121)],
    "retake_town": [round(0.05 * i, 2) for i in range(20, 161)],
    "attack_castle": [round(0.1 * i, 2) for i in range(10, 101)],
    "starve_town": [round(0.05 * i, 2) for i in range(30, 71)],
    "weak_camp_factor": [round(0.05 * i, 2) for i in range(4, 41)],
    "home_siege_weak_scale": [round(0.05 * i, 2) for i in range(1, 21)],
    "home_siege_weak_full_days": [round(0.25 * i, 2) for i in range(0, 33)],
    "home_siege_weak_fade_days": [round(0.25 * i, 2) for i in range(1, 33)] + [8.02],
    "retake_castle": [round(0.1 * i, 2) for i in range(10, 101)],
    "defender_odds_cap": [1.0, 1.1, 1.15, 1.2, 1.25, 1.3, 1.4, 1.5, 1.75, 2.0],
    "relief_damping": [round(0.01 * i, 2) for i in range(1, 101)],
    "attack_odds": [1.0, 1.1, 1.2, 1.25, 1.3, 1.4, 1.5, 1.6, 1.75, 2.0],
    "relief_min_odds": [round(0.05 * i, 2) for i in range(1, 31)],
    "castle_relief_min_odds": [round(0.05 * i, 2) for i in range(1, 41)],
    "cover_odds": [round(0.05 * i, 2) for i in range(20, 61)],
    "castle_join_odds": [round(0.25 * i, 2) for i in range(4, 25)],
    "retake_odds": [1.0, 1.1, 1.2, 1.25, 1.3, 1.5, 2.0],
    "starve_town_odds": [round(0.05 * i, 2) for i in range(15, 31)],
    "exposure_range": [round(0.25 * i, 2) for i in range(4, 33)],
    "attack_travel": [round(0.1 * i, 2) for i in range(0, 31)],
}


def pass_range(values, chosen, failures):
    """Walk from the chosen value to both sides; returns (lowest pass, highest pass, what breaks below, what breaks above)."""
    if failures(chosen):
        return None, None, failures(chosen), failures(chosen)

    def walk(side):
        last = chosen
        for v in side:
            broken = failures(v)
            if broken:
                return last, broken
            last = v
        return last, []
    low, below = walk(sorted((v for v in values if v < chosen), reverse=True))
    high, above = walk(sorted(v for v in values if v > chosen))
    return low, high, below, above


def sweep(world, p, names=None):
    scenarios = build_scenarios(world)

    def failures(key):
        return lambda v: [f"{r.key} ({r.worst})" for r in run_scenarios(world, "ladder", replace(p, **{key: v}), scenarios) if not r.ok]
    rows = [(key, getattr(p, key)) + pass_range(SWEEP[key], getattr(p, key), failures(key)) + (min(SWEEP[key]), max(SWEEP[key]))
            for key in names or SWEEP]
    if not names:
        def ally(a):
            return [f"{r.key} ({r.worst})" for r in (evaluate(sc, "ladder", p) for sc in build_scenarios(world, a) if sc.key == "k") if not r.ok]
        rows.append(("allied_weight (scenario k only)", ALLY_TEST_WEIGHT) +
                    pass_range([round(0.01 * i, 2) for i in range(1, 101)], ALLY_TEST_WEIGHT, ally) + (0.01, 1.0))
    return rows


def map_check(world, p):
    """The ladder over real forts: every attackable enemy fort against every own besieged fort, 1 gap each."""
    lines, bins = [], {}
    for f in world.forts:
        x = world.exposure(f, world.owner[f])
        if x is not None:
            hit = any(world.front(f, k) > 0.0 for k in {world.owner[e] for e in world.enemies(world.owner[f])})
            bins.setdefault(min(int(x / 0.5), 8), []).append(hit)
    lines.append("exposure (gaps) | forts | share an enemy can besiege now | f at the middle")
    for b in sorted(bins):
        lines.append(f"{b * 0.5:.1f}{' and more' if b == 8 else f' to {b * 0.5 + 0.5:.1f}'} | {len(bins[b])} | "
                     f"{sum(bins[b]) / len(bins[b]):.2f} | {exposure_weight(b * 0.5 + 0.25, p.exposure_range):.2f}")
    table = {}
    for k in sorted({f.kingdom for f in world.forts.values()}):
        for t in world.enemies(k):
            front = world.front(t, k)
            if front <= 0.0 or world.forts[t].castle:
                continue
            for o in [f.id for f in world.forts.values() if f.kingdom == k and not f.castle and world.exposure(f.id, k) is not None and
                      world.exposure(f.id, k) <= 2.0]:
                army = Army("x", k, MEN, gaps={t: 1.0, o: 1.0})
                s = Situation(world, [army], {o: (world.owner[t], MEN)}, {t: MEN / 1.5})
                wins = score(s, army, t, BESIEGE, "ladder", p).total >= score(s, army, o, DEFEND, "ladder", p).total
                band = "front line (0.6 and more)" if front >= 0.6 else ("0.3 to 0.6" if front >= 0.3 else "under 0.3")
                table.setdefault((band, world.tier(o, k)), []).append(wins)
    lines += ["", "attack a winnable town (1.5x) against defend an own frontier town, both 1 gap away, every real pair at war",
              "front score of the target | tier of the own town | pairs | attack wins"]
    for (band, tier), v in sorted(table.items()):
        lines.append(f"{band} | {tier} | {len(v)} | {sum(v) / len(v):.0%}")
    return lines


def strategic_rows(world, p):
    for f in sorted(world.forts.values(), key=lambda f: (f.kingdom, f.id)):
        x = world.exposure(f.id, f.kingdom)
        s = Situation(world, [])
        yield {"id": f.id, "name": f.name, "kingdom": f.kingdom, "type": "castle" if f.castle else "town", "tier": f.tier,
               "exposure_path_gaps": "" if x is None else round(x, 2), "exposure_weight": round(exposure_weight(x, p.exposure_range), 3),
               "strategic": round(strategic_term(p, x), 3), "production_index": round(f.production, 3),
               "value_term": round(value_term(s, p, f.id, f.kingdom, f.kingdom, True), 3), "engine_geography": round(world.geography(f.id, f.kingdom), 3)}


def show(margin):
    return "only option" if math.isinf(margin) else f"{margin:.2f}"


def scenario_table(world, p):
    scenarios = build_scenarios(world)
    runs = {m: run_scenarios(world, m, p, scenarios) for m in ("trunk", "phase1", "ladder")}
    lines = ["| # | Scenario | Expected | Trunk | Phase 1 | Ladder | Smallest margin (ladder) | Where |", "|---|---|---|---|---|---|---|---|"]
    for i, sc in enumerate(scenarios):
        cells = [cell(runs[m][i]) for m in runs]
        r = runs["ladder"][i]
        lines.append(f"| {sc.key} | {sc.title} | {sc.expected} | " + " | ".join(cells) + f" | {show(r.margin)} | {r.worst} |")
    return lines


def sweep_table(world, p):
    lines = ["| Weight | Chosen | Passes from | Passes to | Breaks first below | Breaks first above |", "|---|---|---|---|---|---|"]
    for key, chosen, lo, hi, below, above, first, last in sweep(world, p):
        def edge(value, bound, broken):
            return "fails" if value is None else f"{value}{' (end of the sweep)' if value == bound and not broken else ''}"
        lines.append(f"| {key} | {chosen} | {edge(lo, first, below)} | {edge(hi, last, above)} | {'; '.join(below[:2]) or 'nothing'} | "
                     f"{'; '.join(above[:2]) or 'nothing'} |")
    return lines


def missing_data():
    return sv.missing_live_data() + ([] if os.path.exists(DISTANCE_CACHE) else [DISTANCE_CACHE])


def live_data_present():
    return not missing_data()


def main(argv=None):
    ap = argparse.ArgumentParser(description="Ladder and target-score simulator for TAOM's siege AI.")
    ap.add_argument("--sweep", action="store_true", help="print the pass range of every weight")
    ap.add_argument("--map-check", action="store_true", help="print the ladder over every real fort pair at war")
    ap.add_argument("--set", action="append", default=[], metavar="NAME=VALUE", help="change one weight: " + ", ".join(f.name for f in fields(LadderParams)))
    ap.add_argument("--out-dir", help="write scenarios.md, strategic.csv and (with --sweep, --map-check) sweep.md, map_check.md here")
    args = ap.parse_args(argv)
    sys.stdout.reconfigure(encoding="utf-8")
    missing = missing_data()
    if missing:
        print("ERROR: not on this machine:\n  " + "\n  ".join(missing), file=sys.stderr)
        return 2
    names = {f.name for f in fields(LadderParams)}
    changes = {}
    for item in args.set:
        key, _, value = item.partition("=")
        if key not in names:
            ap.error(f"unknown weight {key}")
        changes[key] = float(value)
    p, world = replace(CHOSEN, **changes), World.live()
    print(f"{len(world.forts)} forts, town gap {world.gap:.2f} map units ({world.gap / UNITS_PER_DAY:.2f} days)")
    print("weights: " + ", ".join(f"{f.name} {getattr(p, f.name)}" for f in fields(LadderParams)))
    parts = {"scenarios.md": scenario_table(world, p)}
    if args.sweep:
        parts["sweep.md"] = sweep_table(world, p)
    if args.map_check:
        parts["map_check.md"] = map_check(world, p)
    for lines in parts.values():
        print("\n" + "\n".join(lines))
    if args.out_dir:
        os.makedirs(args.out_dir, exist_ok=True)
        for file, lines in parts.items():
            with open(os.path.join(args.out_dir, file), "w", encoding="utf-8", newline="\n") as f:
                f.write("\n".join(lines) + "\n")
        rows = list(strategic_rows(world, p))
        with open(os.path.join(args.out_dir, "strategic.csv"), "w", encoding="utf-8", newline="") as f:
            writer = csv.DictWriter(f, list(rows[0]))
            writer.writeheader()
            writer.writerows(rows)
    return 0


if __name__ == "__main__":
    sys.exit(main())
