"""What recorded battles say about the group fight simulator (#1678), for troop_duel_sim.py --battles.

measures() reads again, from the records, every number the simulator's Rules and the calculator's pauses rest on: a ratio of counts or
seconds of the battles, never who won. score() fights each recorded pair in the simulator and compares the two with the calculator
beside it. Nothing is fitted on the result of a battle but the calculator's own slope, which never sees the pair it predicts.
"""
from __future__ import annotations

import math
import random
import statistics
from dataclasses import dataclass, replace

import troop_duel_constants as C
import troop_duel_data as D
import troop_duel_fit_data as FD
import troop_duel_fit_model as FM
import troop_duel_fit_solve as S
import troop_duel_sim_model as M

GAP_M = 245.0            # metres between the lines at the charge, for a record with no gap of its own (the others hold 232 to 260)
MISSILES_ONLY = 0.9      # a side whose landed blows are missiles from this share up gives the damage of a landed missile
BAND = (0.10, 0.90)      # the fights between these two shares are the band a forecast shows
BOTH = "foot and shooters"      # the two kinds the fit's headline covers, in one row: the simulator must not do worse than the calculator here
LAUNCHERS = {"Bow": ("bow_hit", "BOW_PAUSE_SECONDS", "bow_range"), "Crossbow": ("crossbow_hit", "CROSSBOW_PAUSE_SECONDS", "crossbow_range"),
             "Thrown": ("throw_hit", None, "throw_range")}


@dataclass(frozen=True)
class Reading:
    """One measure: the value in use, and the mean over pairs of what the records show (each pair one value, its battles averaged). With
    is_log the measure is the natural log of recorded over modelled damage at the value in use, and 0 is agreement."""
    name: str
    in_use: float
    is_log: bool
    measured: float | None
    error: float | None       # standard error of the mean; None under two pairs
    pairs: int
    what: str


def mean_over_kinds(setup: M.Setup, side: int, value):
    """The mean of value(exchange) over the kinds of man both sides bring, or None when one of them has no such value."""
    total = 0.0
    for i, own in enumerate(setup.kinds[side].shares):
        for j, foe in enumerate(setup.kinds[1 - side].shares):
            got = value(setup.table[side][i][j])
            if got is None:
                return None
            total += own * foe * got
    return total


def at_regions(damage) -> float | None:
    """The mean of a blow's damage over the body regions."""
    return None if damage is None else sum(w * d for (_, w), d in zip(C.HIT_WEIGHTS, damage))


def man_seconds(start: float, lost: float, seconds: float, gap: float) -> float:
    """The men alive on average by the time left after two lines on foot have walked the gap."""
    return (start - lost / 2.0) * max(0.0, seconds - max(0.0, gap) / (2.0 * C.FOOT_RUN_SPEED))


def seconds_at_the_enemy(side: FD.Side, gap_left: float) -> float | None:
    """Man-seconds of one side from the moment its line is gap_left metres from the enemy's; None for a record with no mission time and for
    a battle that ended at the watch limit, where men stood with no enemy left to reach."""
    facts = side.battle.facts
    seconds = float(facts.get("mission_s", 0) or 0)
    if seconds <= 0 or side.battle.limit:
        return None
    return man_seconds(side.get("start"), side.other("kills"), seconds, float(facts.get("gap") or GAP_M) - gap_left)


def hand_to_hand(side: FD.Side) -> bool:
    """Whether a blow that was no missile landed in the battle, on either side."""
    return side.get("hits") > side.get("mhits") or side.other("hits") > side.other("mhits")


def log_error(side: FD.Side, flesh: float) -> float:
    """Natural log of the recorded damage of a landed blow over the arithmetic's, the killing blow cut at the health left."""
    hits = side.get("hits")
    return math.log(side.get("dmg") / hits / FM.cut_damage(flesh, side.victim_health, side.get("kills"), hits))


def _melee(side: FD.Side, setup: M.Setup, s: int, shield: str, put) -> None:
    if side.blows <= 0:
        return
    if shield == "noshield":
        put("parry", side.get("blocked") / side.blows)
    elif mean_over_kinds(setup, s, lambda x: float(x.shield_in_hand)) >= 0.999:
        put("shield", side.get("blocked") / side.blows)
    cycle, seconds = mean_over_kinds(setup, s, lambda x: x.strike and x.strike.cycle), seconds_at_the_enemy(side, 0.0)
    if cycle is not None and seconds is not None:
        put("MELEE_PAUSE_SECONDS", seconds / side.blows - cycle)
    # A charge on foot is in each man's first blow. Dents grow from blow to blow, and the records do not say how deep they were.
    firsts = min(1.0, side.get("start") / side.blows)
    flesh = mean_over_kinds(setup, s, lambda x: None if x.sunder else at_regions(x.melee and x.melee[0]))
    charged = mean_over_kinds(setup, s, lambda x: at_regions((x.first or x.melee or [None])[0]))
    if flesh and side.get("hits") > 0 and side.get("dmg") > 0:
        flesh += firsts * (charged - flesh)
        two = mean_over_kinds(setup, s, lambda x: float(x.strike.kind == "swing" and x.strike.weapon_class in D.TWO_HANDED_SWINGS))
        if two >= 0.999 or two <= 0.001:
            put("TWO_HANDED_SWING_SHARE" if two > 0.5 else "other blows", log_error(side, flesh))


def _missiles(side: FD.Side, setup: M.Setup, s: int, rules: M.Rules, duel: bool, put) -> None:
    launchers = {x.launcher for row in setup.table[s] for x in row}
    if len(launchers) != 1 or launchers == {""}:
        return
    launcher = launchers.pop()
    hit, pause, distance = LAUNCHERS[launcher]
    rate = side.get("mhits") / side.get("shots")
    held = mean_over_kinds(setup, s, lambda x: float(x.shot_shield_in_hand))
    if held <= 0.001:
        put(hit, rate)
    elif held >= 0.999:
        ward = mean_over_kinds(setup, s, lambda x: x.ward)
        put("missile_block", 1.0 - rate / rules.hit(launcher) / (1.0 - ward))
    seconds = seconds_at_the_enemy(side, rules.opening)
    if duel and pause and seconds is not None and not hand_to_hand(side):     # a man at blades shoots no more, and his time would count as a pause
        put(pause, seconds / side.get("shots") - mean_over_kinds(setup, s, lambda x: x.shot_strike.cycle))
    if side.get("mhits") >= MISSILES_ONLY * side.get("hits") > 0 and side.get("dmg") > 0:
        flesh = mean_over_kinds(setup, s, lambda x: None if x.sunder else at_regions(x.shot and x.shot[0]))
        if flesh:
            put(distance, log_error(side, flesh))


ROWS = (
    ("parry", None, "blows a man with no shield stops, over the blows at him"),
    ("shield", None, "blows a man with a shield in the hand stops, over the blows at him"),
    ("MELEE_PAUSE_SECONDS", None, "living men's seconds after the approach over their blows, less the stroke"),
    ("BOW_PAUSE_SECONDS", None, "living archers' seconds in range of archers over their shots, less the draw; battles with no blow at blades"),
    ("CROSSBOW_PAUSE_SECONDS", None, "the same for crossbows, less the reload"),
    ("TWO_HANDED_SWING_SHARE", "share", "the share in use times the damage of a landed two-handed swing over the arithmetic's"),
    ("other blows", "log", "damage of every other landed melee blow over the arithmetic's"),
    ("bow_hit", None, "arrows that hit a man with no shield in the hand, over the shots"),
    ("crossbow_hit", None, "the same for bolts"),
    ("throw_hit", None, "the same for thrown weapons"),
    ("missile_block", None, "of the missiles that would hit, those a shield in the hand stops"),
    ("bow_range", "log", "damage of a landed arrow over the arithmetic's at the range in use"),
    ("crossbow_range", "log", "the same for bolts; no reading from troops that dent, which every crossbowman does since #1719"),
    ("throw_range", "log", "the same for thrown weapons"),
)


def measures(battles, described: dict, setups: dict, rules: M.Rules) -> list:
    """[Reading] of every row of ROWS. `setups` has a Setup for each (set, a, b) of the battles."""
    found = {name: {} for name, _, _ in ROWS}
    for side in FD.sides(battles):
        b = side.battle
        kinds = described[(b.set, side.att)]["kind"], described[(b.set, side.vic)]["kind"]
        setup, s = setups[(b.set, b.a, b.b)], "ab".index(side.p)

        def put(name, value, pair=FD.pair_key(b.pair)):
            found[name].setdefault(pair, []).append(value)
        if kinds == ("foot", "foot") and not side.get("shots") and not side.other("shots"):
            _melee(side, setup, s, described[(b.set, side.vic)]["shield"], put)
        elif side.get("shots") > 0 and set(kinds) <= {"foot", "shooter"}:
            _missiles(side, setup, s, rules, kinds == ("shooter", "shooter"), put)
    out = []
    for name, scale, what in ROWS:
        in_use = getattr(C, name) if name.isupper() else getattr(rules, name, 0.0)
        values = [statistics.fmean(v) for _, v in sorted(found[name].items())]
        mean = statistics.fmean(values) if values else None
        error = statistics.stdev(values) / math.sqrt(len(values)) if len(values) > 1 else None
        if scale == "share" and values:
            mean, error = in_use * math.exp(mean), error and in_use * math.exp(mean) * error
        out.append(Reading(name, in_use, scale == "log", mean, error, len(values), what))
    return out


# ---- the score --------------------------------------------------------------------------------------------------------

def setups_of(battles, forces: dict, mode, rules: M.Rules) -> dict:
    """(set, a, b) -> Setup for every pair of the battles. `forces` has the Force of each (set, troop)."""
    keys = sorted({(b.set, b.a, b.b) for b in battles})
    return {(name, a, b): M.Setup(forces[(name, a)], forces[(name, b)], mode, rules) for name, a, b in keys}


def fights(setup: M.Setup, counts: tuple, runs: int, seed) -> list:
    rng = random.Random(str(seed))
    return [M.fight(setup, counts, rng) for _ in range(runs)]


def group_of(unit: S.Unit) -> str:
    return unit.kind if unit.family is None else unit.family if unit.equal else "unequal counts"


def first_ahead(results) -> float:
    """The share of the fights where the first side has the larger kill share, a draw as half of one."""
    return statistics.fmean(1.0 if r.margin > 0 else 0.5 if r.margin == 0 else 0.0 for r in results)


def _by_pair(units, predicted: dict) -> dict:
    out = {}
    for u in units:
        out.setdefault(u.pair, []).append(predicted[u.key] - u.margin)
    return out


def _men(by_pair: dict) -> float:
    return S.score([e for errors in by_pair.values() for e in errors])["rmse_men"]


def _side_right(units, predicted: dict) -> int:
    return sum((m > 0) == (predicted[u.key] > 0) for u in units for m in u.margins if m and predicted[u.key])


def blow_facts(rows) -> tuple | None:
    """(seconds a blow, share of the blows stopped, damage a landed blow) of (man-seconds, blows, blocked, damage) rows; None with no landed blow."""
    seconds, blows, blocked, damage = (sum(column) for column in zip(*rows))
    return (seconds / blows, blocked / blows, damage / (blows - blocked)) if blows > blocked else None


def _simulated_blows(results, gap: float, s: int) -> tuple | None:
    return blow_facts([(man_seconds(r.counts[s], r.kills[1 - s], r.seconds, gap), r.blows[s], r.blocked[s], r.damage[s]) for r in results])


def _recorded_blows(battles, s: int) -> tuple | None:
    sides = [side for side in FD.sides(battles) if side.p == "ab"[s] and seconds_at_the_enemy(side, 0.0) is not None]
    return blow_facts([(seconds_at_the_enemy(side, 0.0), side.blows, side.get("blocked"), side.get("dmg")) for side in sides]) if sides else None


BLOW_FACTS = ("seconds a blow", "blows stopped", "damage a landed blow")


def _process(units, results: dict, recorded: dict, setups: dict) -> dict:
    """name -> (simulated, recorded), each a mean over the units of what happens inside a fight. The blow facts are means over the sides of the
    fights on foot with no missile; (None, None) when the group has none."""
    def kill_shares(row, u):
        return sorted((row[0] / u.key[4], row[1] / u.key[2]))
    rows = {name: [] for name in ("the side ahead lost", "the side behind lost", "fights where men fled", *BLOW_FACTS)}
    for u in units:
        sim, real = results[u.key], recorded[u.key]
        for place, name in enumerate(list(rows)[:2]):
            rows[name].append((statistics.fmean(kill_shares(r.kills, u)[place] for r in sim),
                               statistics.fmean(kill_shares((b.facts["a_kills"], b.facts["b_kills"]), u)[place] for b in real)))
        rows["fights where men fled"].append((statistics.fmean(sum(r.fled) > 0 for r in sim),
                                              statistics.fmean(b.facts.get("ended") == "rout" for b in real)))
        if u.family == FM.FOOT_MELEE and not any(sum(r.shots) for r in sim) and not any(side.get("shots") for side in FD.sides(real)):
            for s in (0, 1):
                mine, theirs = _simulated_blows(sim, setups[u.tkey].gap, s), _recorded_blows(real, s)
                if mine and theirs:
                    for name, pair in zip(BLOW_FACTS, zip(mine, theirs)):
                        rows[name].append(pair)
    return {name: tuple(statistics.fmean(side) for side in zip(*pairs)) if pairs else (None, None) for name, pairs in rows.items()}


def score(battles, described: dict, provider, setups: dict, mode, runs: int, seed: int, settings: S.Settings = S.Settings()) -> list:
    """One dict for each kind of battle: errors in men of 30, of no model (a draw), of the calculator (its slope fitted without the pair)
    and of the simulator, and how often each names the side that did better. The seed is that of the fights, of the calculator's folds and of
    the intervals."""
    settings = replace(settings, seed=seed)
    units = [u for u in S.build_units(battles, described, FD.side_terms(battles, settings.outcome_pairs)) if u.margins]
    outcome = S.Outcome(units, FM.Twins(provider, mode, [], [u.tkey for u in units]), settings)
    calculator = outcome.held_out({"calculator": {}}, lambda name, held: {})["calculator"]
    recorded = {}
    for b in battles:
        if not b.limit:
            recorded.setdefault(b.unit, []).append(b)
    results = {u.key: fights(setups[u.tkey], (u.key[2], u.key[4]), runs, (seed,) + u.key) for u in units}
    groups = {}
    for u in units:
        groups.setdefault(group_of(u), []).append(u)
    if FM.FOOT_MELEE in groups and FM.SHOOTS in groups:
        groups[BOTH] = groups[FM.FOOT_MELEE] + groups[FM.SHOOTS]
    out = []
    for name in sorted(groups, key=lambda g: (-len(groups[g]), g)):
        group = groups[name]
        sim = {u.key: statistics.fmean(r.margin for r in results[u.key]) for u in group}
        none, mine = _by_pair(group, dict.fromkeys(sim, 0.0)), _by_pair(group, sim)
        row = {"kind": name, "pairs": len(none), "units": len(group), "battles": sum(len(u.margins) for u in group),
               "decided": sum(1 for u in group for m in u.margins if m),
               "no_model": _men(none), "simulator": _men(mine), "calculator": None,
               "simulator_less_no_model": S.paired_difference(none, mine, settings), "simulator_right": _side_right(group, sim)}
        if all(calculator.get(u.key) is not None for u in group):
            theirs = _by_pair(group, calculator)
            row.update(calculator=_men(theirs), simulator_less_calculator=S.paired_difference(theirs, mine, settings),
                       calculator_right=_side_right(group, calculator))
        inside = brier = 0.0
        for u in group:
            margins, share = [r.margin for r in results[u.key]], first_ahead(results[u.key])
            for m in u.margins:
                rank = statistics.fmean(1.0 if x < m else 0.5 if x == m else 0.0 for x in margins)
                inside += BAND[0] <= rank <= BAND[1]
                brier += (share - (m > 0)) ** 2 if m else 0.0
        row.update(band_holds=inside / row["battles"], brier=brier / row["decided"] if row["decided"] else None,
                   process=_process(group, results, recorded, setups))
        out.append(row)
    return out
