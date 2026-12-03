"""The fit itself (#1678): direct measures, the robust one-dimensional search, the pair bootstrap, the hold-out by pair, the
outcome map and the verdict of every constant.

Stage A reads a constant only from the one record ratio that carries it, on the sides that isolate it, in a fixed order:
the parry share (a term the calculator has no constant for), SHIELD_BLOCK_SHARE, AI_AIM_SHARE, MISSILE_SHIELD_BLOCK_SHARE,
MOUNT_HIT_SHARE. No constant is ever tuned on who won. Stage B maps the two kill times to a kill share margin with one slope
per family, fitted once under the default constants and once under the moved ones, and scores both on pairs held out.

Stage A's estimand is the plain mean over troop pairs of one estimate a pair. A pair's cells (one per results set and side)
are weighted by the inverse of their sampling variance inside the pair only, normalised to sum 1, so a pair weighs the same
whatever its sets, repeats, blows or shots. The full fit, every leave-pair-out refit, the proposal and the interval use this
one estimand. The interval is mean +- t(0.95, n - 1) x sd / sqrt(n) over the n informing pairs, nominal two-sided 90 percent;
a Cochran Q test with I squared over the pair estimates refuses every affirmative verdict when the pairs disagree. Stage B
keeps its seeded outcome bootstrap. Every hold-out is by pair, the same pair in one fold in every results set. A constant
moves only when all gates hold (verdict()); the thresholds are in Settings.
"""
from __future__ import annotations

import math
import random
import statistics
from dataclasses import dataclass, field

import troop_duel_constants as C
import troop_duel_fit_data as FD
import troop_duel_fit_model as FM
import troop_duel_fit_stats as ST

# One-battle noise as the readers measured it on the night before the first fit (E:/Temp/troop-duels/night2/reads_for_fit.json, keys
# read:lastnight, read:fitneeds and read:harness; the night plan E:/Temp/troop-duels/night2/plan.md quotes the same figures
# under "What each question can and cannot conclude"): damage per landed blow in foot melee 9.2 percent, blocked share 24.4
# percent, hits per shot 25.5 percent, kill share margin 0.241. Used only when the input has too few repeat pairs of its own.
# They enter the cell weights and the pair variances, so they reach Cochran's Q and the heterogeneity gate, and they scale the
# reported noise; no constant is read from them. Relative SD but for the margin. There is no mount row: under ten repeat pairs
# the animal share's cells take the binomial count variance only.
READER_NOISE = {"damage": (0.092, "damage per landed blow, foot melee, 9.2 percent"),
                "parry": (0.244, "blocked share, 24.4 percent of the share"),
                "shield": (0.244, "blocked share, 24.4 percent of the share"),
                "stand_in": (0.244, "blocked share, 24.4 percent of the share"),
                "aim": (0.255, "hits per shot, 25.5 percent"), "aim_wide": (0.255, "hits per shot, 25.5 percent"),
                "missile_shield": (0.255, "hits per shot, 25.5 percent"),
                "margin": (0.241, "kill share margin, 0.241")}
# What the 90 percent bootstrap interval holds in fact, from generated battles that keep the real battles' sets, pairs, repeats
# and blow counts (2026-12-01, 100 seeds a row: check_stats/a3.py and the results a3_A0.json, a3_A1.json, a3_B1.json in
# E:/Temp/troop-roles/fit).
INTERVAL_NOTE = "nominal two-sided 90 percent t interval over pair estimates, real-mix coverage UNVERIFIED"
COVERAGE = ("The stage A interval is the mean of the pair estimates plus or minus t(0.95, n - 1) x sd / sqrt(n), nominal "
            "two-sided 90 percent. Its coverage at the real battle and pair mix is UNVERIFIED until a run of 1000 seeds or more "
            "at that mix; the 40 seed tests pin regression limits only (the interval holds the truth in at least 32 of 40 "
            "seeds, a constant moves on default data in at most 8 of 40). It is approximate: pairs share troops, the pair "
            "estimates are skewed or bounded, and the shield pair estimates take the fitted parry mean as given, so its "
            "uncertainty is not in the shield interval. The older percentile bootstrap interval (measured 72 to 84 of 100 "
            "at this mix) was replaced and its figures do not describe this one. --bootstrap no longer controls stage A: it "
            "sets the rounds of the stage B outcome intervals only.")


MIN_BOOTSTRAP = 20   # rounds under which the command line refuses a run: a percentile of a handful of rounds is no interval


@dataclass(frozen=True)
class Settings:
    """The thresholds of the fit. They are choices, set once; a change is a change to a gate."""
    min_pairs: int = 10           # pairs (or shooter troops) that must inform a constant before a verdict may rest on it
    outcome_pairs: int = 6        # pairs a family needs for its own outcome slope, and units a set needs for a side term
    het_p: float = 0.01           # heterogeneity gate: refuse every affirmative verdict when p of Cochran's Q is under this
    het_i2: float = 0.50          # ... or when I squared is at least this
    blow_floor: int = 50          # blows a melee side must have struck in a battle to be read
    shot_floor: int = 100         # shots a shooting side must have fired in a battle to be read
    grid: int = 41                # points of the search grid over a constant's bounds
    huber: float = 2.5            # corner of the Huber loss, in robust SDs of the residuals
    clear_log2: float = 0.5       # a pair is clear when the default calculator's log2 margin is at least this
    leave_one_under: int = 15     # under this many pairs the hold-out leaves one pair out instead of hash folds
    own_noise_pairs: int = 10     # repeat pairs a measure needs before its own noise replaces the readers' figure
    folds: int = 5
    seed: int = 1678
    bootstrap: int = 200          # rounds of the stage B outcome bootstrap; stage A has none
    interval: tuple = (5.0, 95.0)


@dataclass(frozen=True)
class Param:
    name: str
    measure: str
    bounds: tuple
    term: bool = False            # a term of the tool, not a constant of the calculator


PARRY = "PARRY_SHARE"
PARAMS = (Param(PARRY, "parry", (0.0, 0.6), term=True),
          Param("SHIELD_BLOCK_SHARE", "shield", (0.05, 0.90)),
          Param("AI_AIM_SHARE", "aim", (0.10, 1.00)),
          Param("MISSILE_SHIELD_BLOCK_SHARE", "missile_shield", (0.05, 0.95)),
          Param("MOUNT_HIT_SHARE", "mount", (0.05, 0.60)))
PROGRESS = Param("PROGRESS_EFFECT", "damage", (0.5, 1.0))
LOG_MEASURES = ("damage", "aim", "aim_wide", "missile_shield")
SLOPE_BOUNDS = (0.05, 5.0)
LAM_BOUNDS = (1.0, 2.0)

# Constants no record ratio of this tool isolates: the partner they cannot be told from, the record field that would give a
# measure, or the other tool that measures them.
APART = "troop_duel_sim.py --battles measures it: "
HELD = {
    "HIT_WEIGHTS": ("CONFOUNDED", "with PROGRESS_EFFECT in damage per landed blow; hits per body part are not on the duel line"),
    "IMPACT_POINTS": ("CONFOUNDED", "with PROGRESS_EFFECT in damage per landed blow"),
    "PROGRESS_EFFECT": ("CONFOUNDED", "with HIT_WEIGHTS, IMPACT_POINTS and the AI's real weapon choice; whether the killing "
                                      "blow is cut at the health left is not verified in the engine"),
    "TARGET_RADIUS_M": ("CONFOUNDED", "with AI_AIM_SHARE as one product where the cone is wider than a man"),
    "MISSILE_DRAG_PER_M": ("NO DIRECT MEASURE", "the distance of a missile hit is not on the duel line"),
    "BOW_SHOT_SECONDS": ("CONFOUNDED", "with BOW_PAUSE_SECONDS: the battles give the sum of the two"),
    "CROSSBOW_SHOT_SECONDS": ("CONFOUNDED", "with CROSSBOW_PAUSE_SECONDS: the battles give the sum of the two"),
    "THROW_SECONDS": ("NO DIRECT MEASURE", "a thrower's shots and blows share his time, and the duel line gives one sum"),
    "MELEE_PAUSE_SECONDS": ("MEASURED APART", APART + "living men's seconds after the approach over their blows, less the swing"),
    "BOW_PAUSE_SECONDS": ("MEASURED APART", APART + "living men's seconds in range over their shots, less the draw"),
    "CROSSBOW_PAUSE_SECONDS": ("MEASURED APART", APART + "living men's seconds in range over their shots, less the reload"),
    "THROW_PAUSE_SECONDS": ("NO DIRECT MEASURE", "a thrower's shots and blows share his time; it takes the bow's value"),
    "TWO_HANDED_SWING_SHARE": ("MEASURED APART", APART + "damage of a landed two-handed swing over the arithmetic's; confounded with "
                                                 "IMPACT_POINTS and PROGRESS_EFFECT for these weapons"),
    "SPEED_RATING_REF": ("CONFOUNDED", "an exact multiplier of the three shot seconds"),
    "ENGAGE_RANGE_M": ("NO DIRECT MEASURE", "the distance of a missile hit and the time of the first shot are not on the duel "
                                            "line; gap is the distance at the charge, not the range of fire"),
    "FOOT_RUN_SPEED": ("NO DIRECT MEASURE", "the time of first contact is not on the duel line"),
    "FOOT_CHARGE_SPEED": ("NO DIRECT MEASURE", "the speed of a first blow is not on the duel line"),
    "POINT_BLANK_RANGE_M": ("NO DIRECT MEASURE", "the distance of a missile hit is not on the duel line"),
    "WARD_SHIELD_IN_HAND_SHARE": ("NO DIRECT MEASURE", "ward_rolls and warded are totals of both sides, and what a ward roll "
                                                       "counts is not verified"),
}
EXCLUDED = {
    "MOUNT_SPEED_PER_POINT": "rider model: the readers found no skill of the rider duel against the battles",
    "MOUNTED_MELEE_SPEED": "rider model: the readers found no skill of the rider duel against the battles",
    "CHARGE_DOT": "rider model: the readers found no skill of the rider duel against the battles",
    "MISSILE_WARD_MAX": "a copy of a C# cap, not native behaviour",
    "THROWN_STACK": "stands for a data value the loader does not read",
    "DUEL_TIME_CAP": "a setting of the calculator",
    "MAX_LOADOUTS": "a setting of the calculator",
    "LOADOUT_ENUM_CAP": "a setting of the calculator",
}
SETTING_REASON = "a setting of the report, not native behaviour"
# Constants that can reach MOVED by the code of verdict(): the shield share stops at NEEDS TERM, the parry share at TERM, the
# animal share at BOUNDED, and the three damage constants are held CONFOUNDED.
MOVABLE = ("AI_AIM_SHARE", "MISSILE_SHIELD_BLOCK_SHARE")
# A held-out set's pairs, scored apart: a pair that a fitted set also holds is a replication under other role data, not a
# hold-out by pair.
HELD_NEW = "held-out sets, pairs never fitted"
HELD_SAME = "held-out sets, same pair in a fitted set"


@dataclass
class Cell:
    """One attacking side of one pair in one results set, its repeats averaged: observed numerator over denominator."""
    measure: str
    key: tuple          # (set, attacker, victim)
    pair: tuple
    kind: str           # kind of matchup of its unit
    att_kind: str
    num: float
    den: float
    battles: int
    kills: float = 0.0
    health: float = 0.0
    values: tuple = ()  # the measure in each battle, in repeat order
    limit_battles: int = 0   # how many of its battles ended at the watch limit

    @property
    def y(self) -> float:
        return self.num / self.den if self.den > 0 else 0.0


@dataclass
class Unit:
    """One pair under one results set and one pair of counts."""
    key: tuple          # (set, a, count_a, b, count_b)
    kind: str
    family: str | None
    battles: int
    margins: list       # adjusted kill share margin of each decided battle
    limit: list         # the same for the battles that ended at the limit

    @property
    def pair(self) -> tuple:
        return (self.key[1], self.key[3])

    @property
    def tkey(self) -> tuple:
        return (self.key[0], self.key[1], self.key[3])

    @property
    def equal(self) -> bool:
        return self.key[2] == self.key[4]

    @property
    def margin(self):
        return statistics.fmean(self.margins) if self.margins else None


def build_cells(battles, exchanges: dict, described: dict, settings: Settings) -> tuple:
    """({measure: [Cell]}, {reason: sides left out}). `exchanges` are the default calculator's, by (set, attacker, victim)."""
    rows, dropped = {}, {}

    def drop(reason):
        dropped[reason] = dropped.get(reason, 0) + 1

    def put(measure, side, kind, att_kind, num, den, value):
        rows.setdefault((measure,) + side.key, []).append((side, kind, att_kind, num, den, value))

    for side in FD.sides(battles):
        b = side.battle
        ad, vd = described[(b.set, side.att)], described[(b.set, side.vic)]
        kind = FM.matchup(described[(b.set, b.a)], described[(b.set, b.b)])[0]
        x = exchanges[side.key]
        shots, hits, blocked = side.get("shots"), side.get("hits"), side.get("blocked")
        if ad["kind"] == "foot" and vd["kind"] == "foot":
            if shots > 0 or side.other("shots") > 0:
                drop("foot melee side in a battle where a side shot or threw")
            elif side.blows < settings.blow_floor:
                drop(f"foot melee side under {settings.blow_floor} blows")
            else:
                measure = ("parry" if vd["shield"] == "noshield" else "shield" if x.shield_in_hand >= 0.999 else "stand_in")
                put(measure, side, kind, ad["kind"], blocked, side.blows, blocked / side.blows)
                if hits > 0:
                    put("damage", side, kind, ad["kind"], side.get("dmg"), hits, math.log(max(1e-9, side.get("dmg") / hits)))
        if ad["kind"] == "shooter" and vd["kind"] in ("foot", "shooter") and x.missile > 0:
            if shots < settings.shot_floor:
                drop(f"shooting side under {settings.shot_floor} shots")
            else:
                value = math.log(max(1e-9, side.get("mhits") / shots))
                if x.missile_shield_in_hand <= 0.001:
                    measure = "aim" if x.capped >= 0.999 else "aim_wide" if x.capped <= 0.001 else None
                    if measure is None:
                        drop("shooting side whose loadouts are part inside and part outside the spread cone")
                    else:
                        put(measure, side, kind, ad["kind"], side.get("mhits"), shots, value)
                closing = vd["kind"] == "foot" and not vd["thrower"]
                if closing and vd["shield"] == "noshield":
                    put("ms_bare", side, kind, ad["kind"], side.get("mhits"), shots, value)
                elif closing and x.missile_shield_in_hand >= 0.999:
                    if vd["ward"]:
                        drop("shooting side at a shield with missileWard")
                    else:   # the blocked count is never read here: it mixes missile and melee blocks
                        put("ms_shield", side, kind, ad["kind"], side.get("mhits"), shots, value)
        if vd["kind"] == "rider" and ad["kind"] in ("foot", "rider") and shots == 0:
            through = hits + side.get("mount_hits")
            if side.blows + side.get("mount_hits") < settings.blow_floor or through <= 0:
                drop(f"side against riders under {settings.blow_floor} blows")
            else:
                put("mount", side, kind, ad["kind"], side.get("mount_hits"), through, side.get("mount_hits") / through)
    cells = {}
    for (measure, *_), group in sorted(rows.items(), key=lambda kv: kv[0]):
        group.sort(key=lambda g: g[0].battle.repeat)
        side, kind, att_kind = group[0][:3]
        # One row a battle: the two sides of a mirror (a == b) share one key, and their rows are one battle's, pooled.
        battles = {}
        for g in group:
            battles.setdefault(id(g[0].battle), []).append(g)
        merged = [(sum(g[3] for g in each), sum(g[4] for g in each), statistics.fmean(g[5] for g in each),
                   statistics.fmean(g[0].get("kills") for g in each), statistics.fmean(g[0].victim_health for g in each),
                   each[0][0].battle.limit) for each in battles.values()]
        n = len(merged)
        cells.setdefault(measure, []).append(Cell(
            measure, side.key, side.battle.pair, kind, att_kind, sum(m[0] for m in merged) / n, sum(m[1] for m in merged) / n, n,
            kills=sum(m[3] for m in merged) / n, health=sum(m[4] for m in merged) / n, values=tuple(m[2] for m in merged),
            limit_battles=sum(1 for m in merged if m[5])))
    return cells, dropped


def build_units(battles, described: dict, side_terms: dict) -> list:
    groups = {}
    for b in battles:
        groups.setdefault(b.unit, []).append(b)
    units = []
    for key, group in sorted(groups.items()):
        kind, family = FM.matchup(described[(key[0], key[1])], described[(key[0], key[3])])
        units.append(Unit(key, kind, family, len(group), [FD.adjusted_margin(b, side_terms) for b in group if not b.limit],
                          [FD.adjusted_margin(b, side_terms) for b in group if b.limit]))
    return units


# ---- the robust one-dimensional search -------------------------------------------------------------------------------

def weighted_median(values, weights) -> float:
    order = sorted(zip(values, weights))
    half, run = sum(weights) / 2.0, 0.0
    for value, weight in order:
        run += weight
        if run >= half:
            return value
    return order[-1][0] if order else 0.0


def huber(u: float, corner: float) -> float:
    a = abs(u)
    return 0.5 * a * a if a <= corner else corner * (a - 0.5 * corner)


def grid_of(bounds, n: int) -> list:
    lo, hi = bounds
    return [lo + (hi - lo) * i / (n - 1) for i in range(n)]


def golden(f, a: float, b: float, tol: float) -> float:
    g = (math.sqrt(5.0) - 1.0) / 2.0
    c, d = b - g * (b - a), a + g * (b - a)
    fc, fd = f(c), f(d)
    while b - a > tol:
        if fc <= fd:
            b, d, fd = d, c, fc
            c = b - g * (b - a)
            fc = f(c)
        else:
            a, c, fc = c, d, fd
            d = a + g * (b - a)
            fd = f(d)
    return (a + b) / 2.0


@dataclass
class Fit:
    theta: float
    loss: float
    scale: float
    profile: list = field(default_factory=list)   # the Huber loss at each grid point
    points: int = 0


def robust_min(points_at, bounds, settings: Settings) -> Fit | None:
    """The value in the bounds that minimises the weighted Huber loss of the residuals points_at(value) -> [(residual,
    weight)]. The Huber corner is in robust SDs of the residuals themselves (1.4826 x their weighted median size at the
    value of least absolute error), not in battle noise: the calculator's structure error is several times the noise, so a
    noise scale would put nearly every cell past the corner. Grid first, then golden section between the neighbours of the
    best grid point."""
    grid = grid_of(bounds, settings.grid)
    rows = [points_at(t) for t in grid]
    if not rows[0]:
        return None
    absolute = [sum(w * abs(r) for r, w in pts) for pts in rows]
    first = min(range(len(grid)), key=lambda i: (absolute[i], i))
    scale = max(1e-9, 1.4826 * weighted_median([abs(r) for r, _ in rows[first]], [w for _, w in rows[first]]))

    def loss(pts):
        return sum(w * huber(r / scale, settings.huber) for r, w in pts)
    profile = [loss(pts) for pts in rows]
    best = min(range(len(grid)), key=lambda i: (profile[i], i))
    theta = golden(lambda t: loss(points_at(t)), grid[max(0, best - 1)], grid[min(len(grid) - 1, best + 1)],
                   1e-3 * (bounds[1] - bounds[0]))
    final = loss(points_at(theta))
    if final > profile[best]:
        theta, final = grid[best], profile[best]
    return Fit(theta, final, scale, profile, len(rows[0]))


def least_squares(points_at, bounds, settings: Settings) -> float | None:
    """The value in the bounds that minimises the weighted sum of squared residuals points_at(value) -> [(residual, weight)]:
    the grid first, then golden section between the neighbours of the best grid point. None when the first grid value has no
    point."""
    grid = grid_of(bounds, settings.grid)
    rows = [points_at(t) for t in grid]
    if not rows[0]:
        return None

    def loss(pts):
        return sum(w * r * r for r, w in pts)
    profile = [loss(pts) for pts in rows]
    best = min(range(len(grid)), key=lambda i: (profile[i], i))
    theta = golden(lambda t: loss(points_at(t)), grid[max(0, best - 1)], grid[min(len(grid) - 1, best + 1)],
                   1e-3 * (bounds[1] - bounds[0]))
    return grid[best] if loss(points_at(theta)) > profile[best] else theta


@dataclass
class PairFit(Fit):
    """A constant as the mean over pairs of one estimate a pair: `estimates` is cluster -> pair estimate, `variances` is cluster
    -> the sampling variance of that estimate from the cell noise (None where it cannot be read)."""
    estimates: dict = field(default_factory=dict)
    variances: dict = field(default_factory=dict)
    n: int = 0
    sd: float | None = None


def pair_fit(estimates: dict, variances: dict) -> PairFit | None:
    if not estimates:
        return None
    values = list(estimates.values())
    return PairFit(statistics.fmean(values), 0.0, None, [], len(values), dict(estimates), dict(variances), len(values),
                   statistics.stdev(values) if len(values) > 1 else None)


def interval_of(fit: PairFit | None):
    """(low, high): mean +- t(0.95, n - 1) x sd / sqrt(n). None under two pairs."""
    got = ST.t_interval(list(fit.estimates.values())) if fit else None
    return (got[1], got[2]) if got else None


def heterogeneity(fit: PairFit | None) -> dict | None:
    """Cochran's Q over the pair estimates with their sampling variances, its p and I squared."""
    if fit is None:
        return None
    keys = sorted(fit.estimates, key=FD.pair_key)
    return ST.cochran([fit.estimates[k] for k in keys], [fit.variances.get(k) for k in keys])


# ---- direct measures -------------------------------------------------------------------------------------------------

class Direct:
    """One direct measure: its cells, the calculator's twin of each cell on the search grid, and the residuals at a value."""

    def __init__(self, param: Param, cells, table: dict | None, settings: Settings):
        self.param, self.cells, self.table, self.settings = param, cells, table, settings
        self.name = param.measure
        self.log = self.name in LOG_MEASURES
        self.grid = grid_of(param.bounds, settings.grid)
        self.kind = ("share" if self.name in ("parry", "shield", "mount")
                     else "hit" if self.name in ("aim", "aim_wide", "missile_shield") else "plain")
        self._noise, self._by = None, None

    def cluster(self, cell: Cell) -> tuple:
        return cell.pair

    def noise(self) -> dict:
        if self._noise is None:
            self._noise = measure_noise(self.name, self.cells, self.settings)
        return self._noise

    def cell_variance(self, cell: Cell) -> float:
        """The sampling variance of a cell's value on the measure's scale: the one-battle noise (the input's own repeats, else
        the readers' figure) over the cell's battle count, and for a share or hit rate never under the count variance of its
        blows or shots (binomial; for a hit rate on the log scale). Strictly positive."""
        sd = self.noise()["one_battle_sd"]
        repeat = sd * sd / max(1, cell.battles) if sd else 0.0
        total = max(1.0, cell.den * cell.battles)
        p = min(1.0 - 0.5 / total, max(0.5 / total, cell.y))
        count = p * (1.0 - p) / total if self.kind == "share" else (1.0 - p) / (p * total) if self.kind == "hit" else 0.0
        return max(repeat, count, 1e-12)

    def by_cluster(self) -> dict:
        if self._by is None:
            self._by = {}
            for cell in self.cells:
                self._by.setdefault(self.cluster(cell), []).append(cell)
        return self._by

    def cluster_points(self, cluster, theta: float, terms: dict, skip=frozenset()) -> list:
        """[(residual, weight, variance)] of one cluster's cells at this value, the cells of the pairs in `skip` left out:
        weights are the inverse variances normalised to sum 1 inside the cluster."""
        raw = []
        for cell in self.by_cluster().get(cluster, []):
            if cell.pair in skip:
                continue
            r = self.residual(cell.y, self.twin(cell, theta, terms))
            if r is not None:
                raw.append((r, self.cell_variance(cell)))
        total = sum(1.0 / v for _, v in raw)
        return [(r, 1.0 / v / total, v) for r, v in raw] if total > 0 else []

    def pair_estimate(self, cluster, terms: dict, skip=frozenset()):
        """(estimate, sampling variance or None) of one cluster: the least squares fit of that cluster alone with its normalised
        weights, the cells of the pairs in `skip` left out. The variance is 1 over the sum of (d residual / d theta)^2 / cell
        variance at the estimate."""
        lo, hi = self.param.bounds
        theta = least_squares(lambda t: [(r, w) for r, w, _ in self.cluster_points(cluster, t, terms, skip)], self.param.bounds,
                              self.settings)
        if theta is None:
            return None
        h = 0.01 * (hi - lo)
        up, down = min(hi, theta + h), max(lo, theta - h)
        a, b = self.cluster_points(cluster, up, terms, skip), self.cluster_points(cluster, down, terms, skip)
        info = 0.0
        if len(a) == len(b) and up > down:
            info = sum(((ra - rb) / (up - down)) ** 2 / v for (ra, _, v), (rb, _, _) in zip(a, b))
        return theta, (1.0 / info if info > 0 else None)

    def mu(self, x, terms: dict) -> float:
        if self.name == "shield":
            return FM.blocked_twin(x, terms.get(PARRY) or 0.0)
        if self.name == "mount":
            return x.animal_share
        return FM.shot_twin(x)

    def twin(self, cell: Cell, theta: float, terms: dict) -> float:
        if self.table is None:
            return theta
        lo, hi = self.param.bounds
        pos = (theta - lo) / (hi - lo) * (len(self.grid) - 1)
        i = max(0, min(len(self.grid) - 2, int(pos)))
        xs = self.table[cell.key]
        return self.mu(xs[i], terms) + (pos - i) * (self.mu(xs[i + 1], terms) - self.mu(xs[i], terms))

    def residual(self, y: float, mu: float):
        if not self.log:
            return y - mu
        return math.log(y / mu) if y > 0 and mu > 0 else None

    def points(self, theta: float, terms: dict, skip=frozenset(), only=None, detail: bool = False) -> list:
        """[(residual, weight)] of the cells at this value; with detail, [(residual, weight, cell)]. A cell weighs its blows:
        this is the error the report shows, not the fit's weighting (a pair weighs 1 in the fit). `skip` holds pairs left out,
        `only` holds the clusters to score."""
        out = []
        for cell in self.cells:
            if cell.pair in skip or (only is not None and self.cluster(cell) not in only):
                continue
            r = self.residual(cell.y, self.twin(cell, theta, terms))
            if r is not None:
                out.append((r, cell.den, cell) if detail else (r, cell.den))
        return out

    def victim_spread(self):
        """The pooled share of each victim troop (a share measure only): how far one constant is from describing them all."""
        if self.log or self.name == "mount" or not self.cells:
            return None
        by = {}
        for cell in self.cells:
            n, d = by.get(cell.key[2], (0.0, 0.0))
            by[cell.key[2]] = (n + cell.num, d + cell.den)
        shares = [n / d for n, d in by.values() if d > 0]
        return {"troops": len(shares), "min": min(shares), "max": max(shares),
                "sd": statistics.stdev(shares) if len(shares) > 1 else None}

    def clusters(self, skip=frozenset()) -> list:
        return sorted({self.cluster(c) for c in self.cells if c.pair not in skip}, key=FD.pair_key)

    def pairs_of(self, clusters) -> set:
        return {c.pair for c in self.cells if self.cluster(c) in clusters}

    def moves(self) -> bool:
        """The dependence probe: does any cell's twin differ between the two bounds."""
        if self.table is None:
            return bool(self.cells)
        terms = {PARRY: 0.0}
        return any(abs(self.mu(self.table[c.key][0], terms) - self.mu(self.table[c.key][-1], terms)) > 1e-12
                   for c in self.cells)

    def distinct_twins(self, cells=None) -> int:
        """The median over cells of how many distinct twin values the grid gives (`cells` default to all of them)."""
        cells = self.cells if cells is None else cells
        if self.table is None or not cells:
            return len(self.grid) if cells else 0
        return int(statistics.median(len({round(self.mu(x, {PARRY: 0.0}), 9) for x in self.table[c.key]}) for c in cells))


class ShieldRatio(Direct):
    """MISSILE_SHIELD_BLOCK_SHARE: for one bow or crossbow troop in one results set, its hits per shot at shield foot over
    its hits per shot at foot with no shield. The record has no split of blocked blows into missile and melee, so the
    blocked count is not used. A cluster is the shooter troop."""

    def __init__(self, param, shield_cells, bare_cells, table, settings):
        super().__init__(param, list(shield_cells) + list(bare_cells), table, settings)
        both = {(c.key[0], c.key[1]) for c in shield_cells} & {(c.key[0], c.key[1]) for c in bare_cells}
        self.cells = [c for c in self.cells if (c.key[0], c.key[1]) in both]

    def cluster(self, cell: Cell) -> tuple:
        return (cell.key[1], cell.key[1])

    def groups(self, cluster, theta, terms, skip=frozenset()) -> list:
        """[(residual, variance, cells, shots)] of the cluster's groups, one a results set, the cells of the pairs in `skip`
        left out: the log of its hits per shot at shield foot over its hits per shot at foot with no shield, less the twin's.
        `cells` are all the cells the group pools. The variance adds the two sides' (a side is the pooled rate of its cells,
        so its variance is the sum of (hits of a cell over all hits of the side) squared times the cell's variance)."""
        groups = {}
        for cell in self.by_cluster().get(cluster, []):
            if cell.pair in skip:
                continue
            g = groups.setdefault(cell.key[0], {"ms_shield": [0.0, 0.0, 0.0, 0.0], "ms_bare": [0.0, 0.0, 0.0, 0.0], "cells": []})
            row = g[cell.measure]
            row[0] += cell.num
            row[1] += cell.den
            row[2] += cell.den * self.twin(cell, theta, terms)
            row[3] += cell.num * cell.num * self.cell_variance(cell)
            g["cells"].append(cell)
        out = []
        for _, g in sorted((k, v) for k, v in groups.items()):
            s_, n_ = g["ms_shield"], g["ms_bare"]
            if min(s_[0], s_[1], s_[2], s_[3], n_[0], n_[1], n_[2], n_[3]) <= 0:
                continue
            r = math.log((s_[0] / s_[1]) / (n_[0] / n_[1])) - math.log((s_[2] / s_[1]) / (n_[2] / n_[1]))
            out.append((r, s_[3] / (s_[0] * s_[0]) + n_[3] / (n_[0] * n_[0]), g["cells"], min(s_[1], n_[1])))
        return out

    def cluster_points(self, cluster, theta: float, terms: dict, skip=frozenset()) -> list:
        raw = self.groups(cluster, theta, terms, skip)
        total = sum(1.0 / v for _, v, _, _ in raw)
        return [(r, 1.0 / v / total, v) for r, v, _, _ in raw] if total > 0 else []

    def points(self, theta, terms, skip=frozenset(), only=None, detail=False) -> list:
        """The groups of the clusters scored, each weighing the lesser of its two shot counts (the error the report shows). With
        detail the third item is the list of the group's cells."""
        out = []
        for cluster in self.clusters(skip):
            if only is not None and cluster not in only:
                continue
            for r, _, cells, w in self.groups(cluster, theta, terms, skip):
                out.append((r, w, cells) if detail else (r, w))
        return out

    def distinct_twins(self, cells=None) -> int:
        return super().distinct_twins([c for c in self.cells if c.measure == "ms_shield"] if cells is None else cells)


def build_tables(twins: FM.Twins, cells: dict, settings: Settings) -> dict:
    """measure -> {(set, attacker, victim): [Exchange at each grid value of the measure's constant]}."""
    tables = {}
    for param, names in ((PARAMS[1], ("shield",)), (PARAMS[2], ("aim",)), (PARAMS[3], ("ms_shield", "ms_bare")),
                         (PARAMS[4], ("mount",)), (PROGRESS, ("damage",))):
        keys = sorted({c.key for name in names for c in cells.get(name, [])})
        table = {k: [] for k in keys}
        if keys:
            for value in grid_of(param.bounds, settings.grid):
                for key, x in twins.exchanges(keys, **{param.name: value}).items():
                    table[key].append(x)
        tables[param.measure] = table
    return tables


def build_directs(cells: dict, tables: dict, settings: Settings) -> list:
    return [Direct(PARAMS[0], cells.get("parry", []), None, settings),
            Direct(PARAMS[1], cells.get("shield", []), tables["shield"], settings),
            Direct(PARAMS[2], cells.get("aim", []), tables["aim"], settings),
            ShieldRatio(PARAMS[3], cells.get("ms_shield", []), cells.get("ms_bare", []), tables["missile_shield"], settings),
            Direct(PARAMS[4], cells.get("mount", []), tables["mount"], settings)]


def fit_chain(directs, skip=frozenset()) -> dict:
    """{constant: PairFit or None}, in the fixed order: each step uses only the terms fitted before it. A constant is the mean
    over the pairs not in `skip` of one estimate a pair."""
    fits, terms = {}, {PARRY: 0.0}
    for d in directs:
        estimates, variances = {}, {}
        for cluster in d.clusters(skip):
            got = d.pair_estimate(cluster, terms, skip)
            if got is not None:
                estimates[cluster], variances[cluster] = got
        fit = pair_fit(estimates, variances)
        fits[d.param.name] = fit
        if d.param.name == PARRY and fit is not None:
            terms[PARRY] = fit.theta
    return fits


def terms_of(fits: dict) -> dict:
    return {PARRY: fits[PARRY].theta if fits.get(PARRY) else 0.0}


def rms(points) -> float | None:
    total = sum(w for _, w, *_ in points)
    return math.sqrt(sum(w * r * r for r, w, *_ in points) / total) if total > 0 else None


def default_of(param: Param) -> float:
    return 0.0 if param.term else getattr(C, param.name)


def percentile(values, q: float) -> float:
    ordered = sorted(values)
    if not ordered:
        return float("nan")
    pos = (len(ordered) - 1) * q / 100.0
    lo = int(math.floor(pos))
    hi = min(len(ordered) - 1, lo + 1)
    return ordered[lo] + (ordered[hi] - ordered[lo]) * (pos - lo)


def verdict(param: Param, d: Direct, fit: PairFit | None, interval, het, oof: dict, settings: Settings,
            wide_cells: int = 0) -> tuple:
    """(verdict word, reason, moved): the gates of a proposed move, in order. Only "MOVED" changes a constant. `het` is the
    Cochran Q result of the pair estimates (heterogeneity())."""
    lo, hi = param.bounds
    default = default_of(param)
    informing = fit.n if fit else 0
    what = "shooter troops" if isinstance(d, ShieldRatio) else "pairs"
    if fit is None or informing == 0:
        if param.name == "AI_AIM_SHARE" and wide_cells:
            return ("CONFOUNDED", "every shooting cell has a cone wider than a man at the model's range, where the aim share "
                    "is one product with TARGET_RADIUS_M over the range; the range of fire is not on the duel line", False)
        return "NO DATA", f"no battle of the kind that reads it ({d.name})", False
    if informing < settings.min_pairs:
        if param.name == "AI_AIM_SHARE" and wide_cells:
            return ("CONFOUNDED", f"{informing} of {settings.min_pairs} {what} with a cone no wider than a man; in the others "
                    "the aim share is one product with TARGET_RADIUS_M over the range, and the range is not on the duel line",
                    False)
        return (f"TOO FEW PAIRS ({informing} of {settings.min_pairs})", f"{informing} {what} inform it; the value is "
                "descriptive and not decision-eligible", False)
    if not d.moves():
        return "FLAT", "no cell's twin moves between the bounds", False
    if param.name == "MOUNT_HIT_SHARE":
        return ("BOUNDED", "a lower limit: blows on riders who lost the animal are in the denominator, and attackers on foot "
                "and in the saddle give different shares", False)
    edge = 2e-3 * (hi - lo)
    low, high = interval
    if min(fit.theta, low) <= lo + edge or max(fit.theta, high) >= hi - edge:
        return "AT BOUND", "the estimate or an end of its interval is on a bound: a structure error, not a value", False
    if high - low >= 0.5 * (hi - lo):
        return "WIDE INTERVAL", "the 90 percent interval is half the bound range or wider", False
    ordered = sorted(fit.estimates.values())
    # Q counts only the pairs that have a sampling variance: say so when that is fewer than the pairs that inform the constant
    rests = (f"; Q rests on {het['pairs']} of the {informing} {what}, the others have no sampling variance"
             if het is not None and het.get("pairs", informing) < informing else "")
    if het is None or het["p"] is None or het["p"] < settings.het_p or het["i2"] >= settings.het_i2:
        stats = ("Q cannot be computed (fewer than two pairs have a sampling variance)" if het is None or het["Q"] is None else
                 f"Q {het['Q']:.1f} on {het['df']} df, p_Q {het['p']:.4f}, I2 {het['i2']:.2f}")
        return ("HETEROGENEOUS PAIRS", f"{stats}; the {informing} {what} do not share one value (estimates {ordered[0]:.3f} to "
                f"{ordered[-1]:.3f}), so the mean describes the mix of pairs, not a constant; no verdict that proposes or "
                f"excludes a value is given{rests}", False)
    if low <= default <= high:
        return ("DEFAULT NOT EXCLUDED", "the 90 percent interval holds the default: not excluded, which is not evidence for it"
                + rests, False)
    gain_fitted, gain_default = rms(oof["fitted"]), rms(oof["default"])
    if gain_fitted is None or gain_default is None or not gain_fitted < gain_default:
        return "NO HOLD-OUT GAIN", "the error on held-out pairs is not lower than the default's" + rests, False
    if param.name == "SHIELD_BLOCK_SHARE":
        return ("NEEDS TERM (parry)", "the mean over these pairs, read beside the parry share: the pair of values holds only in "
                "a calculator that has a parry term, which today's has not; written under new_terms, never under moved" + rests,
                False)
    if param.term:
        return ("TERM", "a term the calculator has no constant for: the mean over these pairs, not an identified constant; "
                "written under new_terms" + rests, False)
    return "MOVED", "all gates hold" + rests, True


# ---- stage B: the outcome ---------------------------------------------------------------------------------------------

def fit_slope(rows, settings: Settings, lam: float = 1.0) -> Fit | None:
    """rows: [(margin, log2 margin, count_a, count_b, weight)]."""
    def points_at(k):
        return [(m - FM.predicted_margin(k, l2, ca, cb, lam), w) for m, l2, ca, cb, w in rows if w > 0]
    return robust_min(points_at, SLOPE_BOUNDS, settings)


def men(share: float) -> float:
    return 30.0 * share


def score(errors) -> dict:
    """errors: [signed error in kill share]. RMSE and median absolute error in men at 30 a side."""
    if not errors:
        return {"units": 0, "rmse_men": None, "median_abs_men": None}
    return {"units": len(errors), "rmse_men": men(math.sqrt(statistics.fmean(e * e for e in errors))),
            "median_abs_men": men(statistics.median(abs(e) for e in errors))}


def paired_difference(by_pair_a: dict, by_pair_b: dict, settings: Settings) -> dict:
    """The interval of RMSE(b) minus RMSE(a) in men, pairs drawn whole. The word says better or worse only when the interval
    leaves zero out."""
    pairs = sorted(set(by_pair_a) & set(by_pair_b), key=FD.pair_key)
    if len(pairs) < 3:
        return {"pairs": len(pairs), "interval_men": None, "word": "too few pairs to judge"}
    rng, diffs = random.Random(settings.seed), []
    for _ in range(settings.bootstrap):
        picks = [pairs[rng.randrange(len(pairs))] for _ in pairs]
        ea = [e for p in picks for e in by_pair_a[p]]
        eb = [e for p in picks for e in by_pair_b[p]]
        diffs.append(men(math.sqrt(statistics.fmean(e * e for e in eb))) - men(math.sqrt(statistics.fmean(e * e for e in ea))))
    low, high = percentile(diffs, settings.interval[0]), percentile(diffs, settings.interval[1])
    word = "better" if high < 0 else "worse" if low > 0 else "not distinguishable"
    return {"pairs": len(pairs), "interval_men": [low, high], "word": word}


def calculator_over_no_model(before: dict, no_model: dict, settings: Settings) -> dict:
    """The interval of RMSE(no model) minus RMSE(before) in men, pairs drawn whole. Positive means the default calculator calls
    battles better; the word says so only when the interval leaves zero out."""
    got = paired_difference(before, no_model, settings)
    got["word"] = {"worse": "calculator better", "better": "calculator worse"}.get(got["word"], got["word"])
    return got


class Outcome:
    """Stage B. An arm is a constants set; its log2 margins come from the calculator, its slope from the training pairs."""

    def __init__(self, units, twins: FM.Twins, settings: Settings, held_sets=frozenset()):
        self.units, self.twins, self.settings, self.held_sets = units, twins, settings, set(held_sets)
        mirrors = [u for u in units if u.family and not u.equal and u.margins and u.key[0] not in self.held_sets]
        self.unequal_pairs = len({u.pair for u in mirrors})

    def fitting(self, family=None, skip=frozenset()) -> list:
        return [u for u in self.units if u.family and (family is None or u.family == family) and u.margins and u.equal
                and u.key[0] not in self.held_sets and u.pair not in skip]

    def rows(self, units, consts: dict, mult=None) -> list:
        log2 = self.twins.margins(**consts)
        return [(u.margin, log2[u.tkey][0], u.key[2], u.key[4], 1 if mult is None else mult.get(u.pair, 0)) for u in units]

    def slopes(self, consts: dict, skip=frozenset(), mult=None) -> dict:
        """family -> (slope, shared): a family under the pair floor shares the slope of both families pooled."""
        pooled = fit_slope(self.rows(self.fitting(skip=skip), consts, mult), self.settings)
        out = {None: (pooled.theta if pooled else None, True)}
        for family in (FM.FOOT_MELEE, FM.SHOOTS):
            units = self.fitting(family, skip)
            own = fit_slope(self.rows(units, consts, mult), self.settings) if len({u.pair for u in units}) >= self.settings.outcome_pairs \
                else None
            out[family] = (own.theta, False) if own else out[None]
        return out

    def predict(self, unit: Unit, consts: dict, slopes: dict, lam: float = 1.0):
        slope = slopes.get(unit.family, slopes[None])[0]
        if slope is None:
            return None
        return FM.predicted_margin(slope, self.twins.margins(**consts)[unit.tkey][0], unit.key[2], unit.key[4], lam)

    def held_out(self, arms: dict, fold_consts) -> dict:
        """arm -> {unit key: prediction from slopes (and, for a fitted arm, constants) that never saw the unit's pair}.
        fold_consts(arm name, held pairs) gives the constants of an arm for a fold."""
        out = {name: {} for name in arms}
        for family in (FM.FOOT_MELEE, FM.SHOOTS):
            units = self.fitting(family)
            folds = FD.fold_map([u.pair for u in units], self.settings.seed, self.settings.folds, self.settings.leave_one_under)
            for number in sorted(set(folds.values())):
                held = {pair for pair, f in folds.items() if f == number}
                for name in arms:
                    consts = fold_consts(name, held)
                    slopes = self.slopes(consts, skip=held)
                    for u in units:
                        if u.pair in held:
                            out[name][u.key] = self.predict(u, consts, slopes)
        return out

    def fit_lam(self, consts: dict, slopes: dict) -> Fit | None:
        """The count exponent from the unequal-count units of the two families, the slopes held. None under the pair floor:
        equal counts cannot show it, and no value is assumed."""
        if self.unequal_pairs < self.settings.outcome_pairs:
            return None
        log2 = self.twins.margins(**consts)
        rows = [(u.margin, slopes.get(u.family, slopes[None])[0], log2[u.tkey][0], u.key[2], u.key[4])
                for u in self.units if u.family and not u.equal and u.margins and u.key[0] not in self.held_sets]
        return robust_min(lambda lam: [(m - FM.predicted_margin(k, l2, ca, cb, lam), 1.0) for m, k, l2, ca, cb in rows if k],
                          LAM_BOUNDS, self.settings)


def measure_noise(name: str, cells, settings: Settings) -> dict:
    """The one-battle noise SD of a measure on its own scale: from the input's repeat pairs when there are enough, else the
    readers' relative figure (times the mean share for a share measure). It scales the reported error, and (through the cell weights and the pair variances) feeds Cochran's Q."""
    pairs = [(c.values[0], c.values[1]) for c in cells if len(c.values) >= 2]
    own = FD.one_battle_sd(pairs) if len(pairs) >= settings.own_noise_pairs else None
    repeats = statistics.fmean(c.battles for c in cells) if cells else 1.0
    if own is not None:
        sd, source = own, f"the input's own {len(pairs)} repeat pairs"
    elif name in READER_NOISE and cells:
        relative, text = READER_NOISE[name]
        mean_y = statistics.fmean(c.y for c in cells)
        sd = relative if name in LOG_MEASURES else FD.absolute_sd(mean_y, relative)
        source = f"the readers' figure ({text}); the input has {len(pairs)} repeat pairs of {settings.own_noise_pairs}"
    else:
        return {"one_battle_sd": None, "cell_sd": None, "source": "not known"}
    return {"one_battle_sd": sd, "cell_sd": sd / math.sqrt(repeats), "source": source}


def cells_of(item, kind=None) -> list:
    """The cells behind the third item of a detailed point: a Cell for a direct measure, a list of Cells for a shield ratio
    group. With `kind`, only the cells of that kind of matchup."""
    cells = item if isinstance(item, list) else [item]
    return cells if kind is None else [c for c in cells if c.kind == kind]


def ident(point) -> tuple:
    """A key that names the cells of a detailed point and is the same for the same cells in every list of points."""
    return tuple(id(c) for c in cells_of(point[2]))


def by_kind(points) -> dict:
    """kind -> the points with a cell of that kind (a shield ratio group has cells of two kinds and is in both)."""
    groups = {}
    for point in points:
        for kind in dict.fromkeys(c.kind for c in cells_of(point[2])):
            groups.setdefault(kind, []).append(point)
    return groups


def error_rows(d: Direct, fit: Fit | None, fits: dict, oof: dict, noise: dict, held: Direct | None) -> list:
    """Per kind of matchup and in total: the measure's RMS error under the default, the fitted value in-sample and the fitted
    value out of fold, in its own unit and as a multiple of a cell mean's noise. A point that pools several cells counts all
    of them (the cells of a kind, in that kind's row)."""
    default = d.points(default_of(d.param), {PARRY: 0.0}, detail=True)
    fitted = d.points(fit.theta, terms_of(fits), detail=True) if fit else []
    oof_f = {ident(p): p for p in oof.get("fitted_detail", [])}
    oof_d = {ident(p): p for p in oof.get("default_detail", [])}
    rows = []
    kinds = [("all", default)] + sorted(by_kind(default).items())
    for kind, points in kinds:
        only = None if kind == "all" else kind
        cells = {ident(p) for p in points}
        row = {"kind": kind, "cells": len(points), "pairs": len({c.pair for p in points for c in cells_of(p[2], only)}),
               "battles": sum(c.battles for p in points for c in cells_of(p[2], only)), "default": rms(points),
               "fitted_in_sample": rms([p for p in fitted if ident(p) in cells]) if fit else None,
               "fitted_out_of_fold": rms([p for i, p in oof_f.items() if i in cells]),
               "default_on_the_same_held_out_cells": rms([p for i, p in oof_d.items() if i in cells]),
               "limit_battles": sum(c.limit_battles for p in points for c in cells_of(p[2], only))}
        cell_sd = noise.get("cell_sd")
        row["default_in_noise_sds"] = row["default"] / cell_sd if cell_sd and row["default"] is not None else None
        row["fitted_in_noise_sds"] = (row["fitted_in_sample"] / cell_sd
                                      if cell_sd and row["fitted_in_sample"] is not None else None)
        held_pairs = len({c.pair for i, p in oof_f.items() if i in cells for c in cells_of(p[2], only)})
        row["note"] = "too few pairs to judge" if held_pairs < 3 else ""
        rows.append(row)
    if held is not None and held.cells:
        h_default = held.points(default_of(d.param), {PARRY: 0.0}, detail=True)
        h_fitted = held.points(fit.theta, terms_of(fits), detail=True) if fit else []
        fitted_pairs = {c.pair for c in d.cells}

        def replicated(point) -> bool:
            return any(c.pair in fitted_pairs for c in cells_of(point[2]))
        for label, replication in ((HELD_NEW, False), (HELD_SAME, True)):
            h_d = [p for p in h_default if replicated(p) == replication]
            h_f = [p for p in h_fitted if replicated(p) == replication]
            if not h_d:
                continue
            pairs = {c.pair for p in h_d for c in cells_of(p[2])}
            rows.append({"kind": label, "cells": len(h_d), "pairs": len(pairs),
                         "battles": sum(c.battles for p in h_d for c in cells_of(p[2])), "default": rms(h_d),
                         "fitted_in_sample": None, "fitted_out_of_fold": rms(h_f) if fit else None,
                         "default_on_the_same_held_out_cells": rms(h_d), "default_in_noise_sds": None, "fitted_in_noise_sds": None,
                         "limit_battles": sum(c.limit_battles for p in h_d for c in cells_of(p[2])),
                         "note": "too few pairs to judge" if len(pairs) < 3 else ""})
    return rows


def out_of_fold_detail(d: Direct, directs, settings: Settings) -> dict:
    """out_of_fold with the cell of every held-out residual kept, for the per-kind rows."""
    folds = FD.fold_map(d.clusters(), settings.seed, settings.folds, settings.leave_one_under)
    out = {"fitted": [], "default": [], "estimates": [], "fitted_detail": [], "default_detail": [],
           "folds": len(set(folds.values())), "rule": "leave one pair out" if len(folds) < settings.leave_one_under
           else f"{settings.folds} hash folds"}
    for number in sorted(set(folds.values())):
        held = {cluster for cluster, f in folds.items() if f == number}
        fits = fit_chain(directs, skip=d.pairs_of(held))
        fit = fits[d.param.name]
        if fit is None:
            continue
        out["estimates"].append(fit.theta)
        out["fitted_detail"] += d.points(fit.theta, terms_of(fits), only=held, detail=True)
        out["default_detail"] += d.points(default_of(d.param), {PARRY: 0.0}, only=held, detail=True)
    out["fitted"] = [p[:2] for p in out["fitted_detail"]]
    out["default"] = [p[:2] for p in out["default_detail"]]
    return out


def set_residuals(d: Direct, fit: Fit | None, fits: dict, held: Direct | None) -> list:
    """Per results set: the mean residual of the measure at the fitted value (the default with no fit), with its standard
    error. A set whose mean stands off zero points at a data mismatch, not at a constant."""
    theta, terms = (fit.theta, terms_of(fits)) if fit else (default_of(d.param), {PARRY: 0.0})
    points = d.points(theta, terms, detail=True) + (held.points(theta, terms, detail=True) if held else [])
    groups = {}
    for r, _, cell in points:
        groups.setdefault(cells_of(cell)[0].key[0], []).append(r)
    return [{"set": name, "cells": len(rs), "mean_residual": statistics.fmean(rs),
             "standard_error": statistics.stdev(rs) / math.sqrt(len(rs)) if len(rs) > 1 else None}
            for name, rs in sorted(groups.items())]


def stage_a(cells: dict, held_cells: dict, tables: dict, settings: Settings) -> dict:
    """The chain on all training pairs (a constant is the mean over pairs of one estimate a pair), its t interval, its
    heterogeneity test, its hold-out and the verdict of each fitted constant."""
    directs = build_directs(cells, tables, settings)
    held = build_directs(held_cells, tables, settings)
    fits = fit_chain(directs)
    rows, moved, measures = {}, {}, {}
    for d, h in zip(directs, held):
        p, fit = d.param, fits[d.param.name]
        interval = interval_of(fit)
        het = heterogeneity(fit)
        oof = out_of_fold_detail(d, directs, settings) if fit else {"fitted": [], "default": [], "estimates": []}
        word, reason, move = verdict(p, d, fit, interval, het, oof, settings, wide_cells=len(cells.get("aim_wide", [])))
        if move:
            moved[p.name] = fit.theta
        noise = measure_noise(d.name, d.cells, settings)
        rows[p.name] = {"name": p.name, "term": p.term, "default": default_of(p), "bounds": list(p.bounds),
                        "fitted": fit.theta if fit else None, "interval": list(interval) if interval else None,
                        "proposed": fit.theta if move else default_of(p), "verdict": word, "reason": reason,
                        "informing": fit.n if fit else 0,
                        "informing_unit": "shooter troops" if isinstance(d, ShieldRatio) else "pairs",
                        "decision_eligible": bool(fit) and fit.n >= settings.min_pairs,
                        "estimand": "mean over pairs of one estimate a pair, equal weight",
                        "interval_method": "t(0.95, n - 1) x sd / sqrt(n), nominal two-sided 90 percent",
                        "n_pairs": fit.n if fit else 0, "pair_sd": fit.sd if fit else None,
                        "df": fit.n - 1 if fit else None,
                        "pair_estimates": {FD.pair_key(k): v for k, v in sorted(fit.estimates.items(), key=lambda kv: FD.pair_key(kv[0]))}
                        if fit else {},
                        "Q": het["Q"] if het else None, "df_Q": het["df"] if het else None, "p_Q": het["p"] if het else None,
                        "I2": het["i2"] if het else None, "by_victim_troop": d.victim_spread(),
                        "cells": len(d.cells), "fold_estimates": oof.get("estimates", []), "measure": d.name}
        measures[d.name] = {"constant": p.name, "scale": "log" if d.log else "share", "noise": noise,
                            "hold_out_rule": oof.get("rule"), "errors": error_rows(d, fit, fits, oof, noise, h),
                            "by_set": set_residuals(d, fit, fits, h),
                            "profile": {"grid": d.grid, "distinct_twin_values": d.distinct_twins()}}
    return {"rows": rows, "moved": moved, "measures": measures, "directs": directs, "fits": fits}


def refit_moved(directs, moved: dict, held_pairs) -> dict:
    """The moved constants as a chain fitted without these pairs gives them (the full value where that chain has none)."""
    if not moved:
        return {}
    fits = fit_chain(directs, skip=set(held_pairs))
    return {name: (fits[name].theta if fits.get(name) else value) for name, value in moved.items()}


def margin_noise(units, settings: Settings) -> dict:
    pairs = [(u.margins[0], u.margins[1]) for u in units if len(u.margins) >= 2]
    own = FD.one_battle_sd(pairs) if len(pairs) >= settings.own_noise_pairs else None
    if own is not None:
        return {"one_battle_sd": own, "source": f"the input's own {len(pairs)} repeat pairs"}
    return {"one_battle_sd": READER_NOISE["margin"][0],
            "source": f"the readers' figure ({READER_NOISE['margin'][1]}); the input has {len(pairs)} repeat pairs"}


def outcome_row(label: str, units, observed: dict, in_sample: dict, held_out: dict | None, log2: dict, noise_sd: float,
                settings: Settings, note: str = "", battles: int | None = None, decided: int | None = None,
                signs_wanted: bool = True) -> dict:
    """One row of the outcome table. in_sample and held_out: arm -> {unit key: predicted kill share margin}. `battles` and
    `decided` replace the counts of the units' own battles (the limit row counts the limit battles and no decided one). The
    sign of a kill margin on clear pairs is read only for decided battles of equal counts: never for a pool with unequal
    counts, and not when `signs_wanted` is false (the limit row)."""
    row = {"kind": label, "pairs": len({u.pair for u in units}), "units": len(units),
           "battles": sum(u.battles for u in units) if battles is None else battles,
           "decided_battles": sum(len(u.margins) for u in units) if decided is None else decided, "note": note, "arms": {}}
    if not units:
        return row
    repeats = statistics.fmean(max(1, len(u.margins) or len(u.limit)) for u in units)
    row["noise_floor_men"] = men(noise_sd / math.sqrt(repeats))
    by_pair = {}
    for where, preds in (("in_sample", in_sample), ("held_out", held_out)):
        if preds is None:
            continue
        for arm in sorted(preds):
            errors = {}
            for u in units:
                pred = preds[arm].get(u.key)
                if pred is not None and observed.get(u.key) is not None:
                    errors.setdefault(u.pair, []).append(pred - observed[u.key])
            by_pair[(where, arm)] = errors
            row["arms"].setdefault(arm, {})[where] = score([e for es in errors.values() for e in es])
    for where in ("in_sample", "held_out"):
        if (where, "before") in by_pair and (where, "after") in by_pair:
            row[f"after_minus_before_{where}"] = paired_difference(by_pair[(where, "before")], by_pair[(where, "after")], settings)
        if (where, "before") in by_pair and (where, "no model") in by_pair:
            row[f"no_model_minus_before_{where}"] = calculator_over_no_model(by_pair[(where, "before")], by_pair[(where, "no model")],
                                                                          settings)
    held, ins = row.get("after_minus_before_held_out"), row.get("after_minus_before_in_sample")
    if held and held["pairs"] < 3:
        row["note"] = (row["note"] + " too few pairs to judge").strip()
    elif held and ins and ins["word"] == "better" and held["word"] != "better":
        row["note"] = (row["note"] + " OVERFIT").strip()
    if not signs_wanted or any(not u.equal for u in units):
        row["sign_agreement_on_clear_pairs"] = None
        return row
    signs = {}
    clear = [u for u in units if abs(log2["before"][u.tkey][0]) >= settings.clear_log2]
    for arm in sorted(log2):
        decided = [(m, log2[arm][u.tkey][0]) for u in clear for m in u.margins if m != 0]
        signs[arm] = {"battles": len(decided), "agree": sum(1 for m, l2 in decided if l2 != 0 and (m > 0) == (l2 > 0))}
    row["sign_agreement_on_clear_pairs"] = {"clear_pairs": len({u.pair for u in clear}), **signs}
    return row


def stage_b(units, twins: FM.Twins, settings: Settings, held_sets, a: dict) -> dict:
    """The outcome check: what the moved constants add to calling a battle, with each arm given its own slope."""
    outcome = Outcome(units, twins, settings, held_sets)
    moved, directs = a["moved"], a["directs"]
    arms = {"before": {}, "after": dict(moved)}
    shield = a["rows"]["SHIELD_BLOCK_SHARE"]
    if shield["verdict"].startswith("NEEDS TERM"):
        arms["shield share as read, no parry"] = dict(moved, SHIELD_BLOCK_SHARE=shield["fitted"])
    noise = margin_noise(outcome.fitting(), settings)
    slopes = {name: outcome.slopes(consts) for name, consts in arms.items()}
    lam = outcome.fit_lam(arms["before"], slopes["before"])
    log2 = {name: twins.margins(**consts) for name, consts in arms.items()}

    def predictions(pool, lam_value=1.0):
        out = {name: {u.key: outcome.predict(u, consts, slopes[name], lam_value) for u in pool} for name, consts in arms.items()}
        out["no model"] = {u.key: 0.0 for u in pool}
        return out

    def fold_consts(name, held):
        return refit_moved(directs, arms[name], held)

    fitting = outcome.fitting()
    held_out = outcome.held_out(arms, fold_consts)
    held_out["no model"] = {u.key: 0.0 for u in fitting}
    observed = {u.key: u.margin for u in units}
    rows = [outcome_row("all foot melee and shooter pairs (the headline)", fitting, observed, predictions(fitting), held_out,
                        log2, noise["one_battle_sd"], settings)]
    for kind in sorted({u.kind for u in fitting}):
        pool = [u for u in fitting if u.kind == kind]
        rows.append(outcome_row(kind, pool, observed, predictions(pool), held_out, log2, noise["one_battle_sd"], settings))
    extra = []
    for kind in ("riders", "machines"):
        pool = [u for u in units if u.kind == kind and u.margins and u.key[0] not in outcome.held_sets]
        if pool:
            lam_value = lam.theta if lam else 1.0
            extra.append(outcome_row(kind, pool, observed, predictions(pool, lam_value), None, log2, noise["one_battle_sd"],
                                     settings, "a diagnostic: out of the slope fit and the headline, scored with the pooled slope"
                                     + ("" if all(u.equal for u in pool)
                                        else f"; unequal counts scored at count exponent {lam_value:g}")))
    limit = [u for u in units if u.family and u.limit and u.equal and u.key[0] not in outcome.held_sets]
    if limit:
        extra.append(outcome_row("battles that ended at the 150 s limit", limit, {u.key: statistics.fmean(u.limit) for u in limit},
                                 predictions(limit), None, log2, noise["one_battle_sd"], settings,
                                 "out of the slope fit: the map has no watch limit", battles=sum(len(u.limit) for u in limit),
                                 decided=0, signs_wanted=False))
    unequal = [u for u in units if u.family and not u.equal and u.margins and u.key[0] not in outcome.held_sets]
    if unequal:
        for lam_value in ([lam.theta] if lam else list(LAM_BOUNDS)):
            extra.append(outcome_row(f"unequal counts, count exponent {lam_value:g}", unequal, observed,
                                     predictions(unequal, lam_value), None, log2, noise["one_battle_sd"], settings,
                                     "fitted exponent" if lam else "no exponent is assumed: scored at the linear and the square law"))
    held_units = [u for u in units if u.key[0] in outcome.held_sets and u.family and u.equal and u.margins]
    fitted_pairs = {u.pair for u in fitting}
    for label, replication in ((HELD_NEW, False), (HELD_SAME, True)):
        part = [u for u in held_units if (u.pair in fitted_pairs) == replication]
        if not part:
            continue
        extra.append(outcome_row(label, part, observed, None, predictions(part), log2, noise["one_battle_sd"], settings))
        for kind in sorted({u.kind for u in part}):
            pool = [u for u in part if u.kind == kind]
            extra.append(outcome_row(f"{label}: {kind}", pool, observed, None, predictions(pool), log2, noise["one_battle_sd"],
                                     settings))
    headline = rows[0]
    verdict_line = "The outcome table has no pair to score."
    difference = headline.get("after_minus_before_held_out")
    if not moved:
        verdict_line = ("No constant moved, so the after arm is the before arm: this run says nothing on whether fitted "
                        "constants call battles better.")
    elif difference and difference["word"] == "better":
        verdict_line = "On held-out pairs the fitted constants call the kill margin better than the defaults."
    elif difference:
        verdict_line = ("The held-out margin error did not fall after stage A (" + difference["word"]
                        + "): the constants were not the calculator's main error on outcomes.")
    return {"arms": {name: {"constants": consts,
                            "slopes": {str(family or "pooled"): {"slope": s, "shared_with_pooled": shared}
                                       for family, (s, shared) in slopes[name].items()}} for name, consts in arms.items()},
            "count_exponent": {"value": lam.theta if lam else None, "unequal_count_pairs": outcome.unequal_pairs,
                               "verdict": "fitted" if lam else f"NO DATA ({outcome.unequal_pairs} of {settings.outcome_pairs} pairs with "
                               "unequal counts): equal counts cannot show it, and no value is assumed"},
            "noise": noise, "rows": rows, "other_rows": extra, "verdict_line": verdict_line,
            "log2": log2, "slopes_raw": slopes}


def grid_minimum(profile, key: str):
    """The grid value whose `key` is least, over the grid points that have one; None when none has (no cell with a damage figure)."""
    live = [p for p in profile if p[key] is not None]
    return min(live, key=lambda p: p[key])["value"] if live else None


def diagnostics(battles, cells: dict, tables: dict, exchanges: dict, described: dict, a: dict, settings: Settings) -> dict:
    """Readings that move no constant."""
    out = {}
    grid = grid_of(PROGRESS.bounds, settings.grid)
    damage, profile = cells.get("damage", []), []
    for i, value in enumerate(grid):
        cut, uncut = [], []
        for c in damage:
            flesh = tables["damage"][c.key][i].flesh
            if flesh > 0 and c.y > 0:
                uncut.append(math.log(c.y / flesh))
                cut.append(math.log(c.y / FM.cut_damage(flesh, c.health, c.kills, c.den)))
        profile.append({"value": value, "cut_mean_square": statistics.fmean(r * r for r in cut) if cut else None,
                        "uncut_mean_square": statistics.fmean(r * r for r in uncut) if uncut else None,
                        "cut_mean_log": statistics.fmean(cut) if cut else None,
                        "uncut_mean_log": statistics.fmean(uncut) if uncut else None,
                        "cut_sd_log": statistics.stdev(cut) if len(cut) > 1 else None,
                        "uncut_sd_log": statistics.stdev(uncut) if len(uncut) > 1 else None})
    if damage:
        mismatch = sum(1 for c in damage if abs(c.health - exchanges[c.key].health) > 0.5)
        out["damage_per_landed_blow"] = {
            "cells": len(damage), "pairs": len({c.pair for c in damage}), "at_default": profile[-1],
            "grid_minimum_cut": grid_minimum(profile, "cut_mean_square"),
            "grid_minimum_uncut": grid_minimum(profile, "uncut_mean_square"),
            "profile": profile, "noise": measure_noise("damage", damage, settings),
            "victim_health_differs_from_the_model": mismatch,
            "note": "PROGRESS_EFFECT is never proposed: it cannot be told from HIT_WEIGHTS, IMPACT_POINTS and the weapon the AI "
                    "really uses, and the cut of the killing blow at the health left is not verified in the engine"}
    shares = {}
    for name, label in (("parry", "victims with no shield in any loadout"), ("shield", "victims with a shield in hand in every loadout"),
                        ("stand_in", "victims who carry a shield that the model puts away or that only some loadouts have")):
        group = cells.get(name, [])
        if group:
            shares[label] = {"cells": len(group), "pairs": len({c.pair for c in group}), "victim_troops": len({c.key[2] for c in group}),
                             "pooled_blocked_share": sum(c.num for c in group) / sum(c.den for c in group),
                             "model_twin_at_defaults": statistics.fmean(exchanges[c.key].blocked_share for c in group),
                             "model_shield_in_hand_share": statistics.fmean(exchanges[c.key].shield_in_hand for c in group)}
    carried = cells.get("shield", []) + cells.get("stand_in", [])
    if carried:
        shares["all victims who carry a shield (the other class rule)"] = {
            "cells": len(carried), "pairs": len({c.pair for c in carried}), "victim_troops": len({c.key[2] for c in carried}),
            "pooled_blocked_share": sum(c.num for c in carried) / sum(c.den for c in carried)}
    out["blocked_share_by_victim_class"] = shares
    wide = cells.get("aim_wide", [])
    if wide:
        implied = sorted(c.y / (exchanges[c.key].hit / C.AI_AIM_SHARE) for c in wide if exchanges[c.key].hit > 0)
        out["hits_per_shot_wide_cone"] = {
            "cells": len(wide), "pairs": len({c.pair for c in wide}), "observed_median": statistics.median(c.y for c in wide),
            "implied_aim_share_median": statistics.median(implied), "implied_aim_share_range": [implied[0], implied[-1]],
            "model_range_m": sorted({exchanges[c.key].distance for c in wide}),
            "note": "the product aim share x target radius over (spread x range); never pooled with the capped cells"}
    capped = cells.get("aim", [])
    if capped:
        out["hits_per_shot_capped_cone"] = {"cells": len(capped), "pairs": len({c.pair for c in capped}),
                                            "observed_median": statistics.median(c.y for c in capped),
                                            "model_range_m": sorted({exchanges[c.key].distance for c in capped})}
    mount = {}
    for c in cells.get("mount", []):
        mount.setdefault(c.att_kind, []).append(c)
    out["animal_share_by_attacker"] = {kind: {"cells": len(g), "pairs": len({c.pair for c in g}),
                                              "pooled_share": sum(c.num for c in g) / sum(c.den for c in g)}
                                       for kind, g in sorted(mount.items())}
    rates, gaps = {}, {}
    for side in FD.sides(battles):
        d, x = described[(side.battle.set, side.att)], exchanges[side.key]
        if side.man_seconds <= 0:
            continue
        if d["kind"] == "shooter" and side.get("shots") >= settings.shot_floor and x.shot_cycle > 0:
            row = rates.setdefault("shots per man-second: " + "+".join(x.launchers), [[], []])
            row[0].append(side.get("shots") / side.man_seconds)
            row[1].append(1.0 / x.shot_cycle)
        elif d["kind"] == "foot" and side.get("shots") == 0 and side.blows >= settings.blow_floor and x.cycle > 0:
            row = rates.setdefault("landed blows per man-second: foot melee", [[], []])
            row[0].append(side.get("hits") / side.man_seconds)
            row[1].append(1.0 / x.cycle)
    out["rates"] = {name: {"sides": len(obs), "observed_mean": statistics.fmean(obs), "model_mean_per_second": statistics.fmean(model),
                           "note": "the observed rate counts the whole watch, approach included: it is not a blow or shot time"}
                    for name, (obs, model) in sorted(rates.items())}
    for b in battles:
        if "gap" in b.facts:
            gaps.setdefault(b.set, []).append(float(b.facts["gap"]))
    out["gap_at_the_charge_m"] = {name: {"battles": len(g), "mean": statistics.fmean(g), "min": min(g), "max": max(g)}
                                  for name, g in sorted(gaps.items())}
    out["engage_range_m_of_the_model"] = C.ENGAGE_RANGE_M
    return out


def constant_rows(a: dict) -> list:
    """Exactly one row for every name of troop_duel_constants.ASSUMPTIONS."""
    rows = []
    for name, value, why in C.ASSUMPTIONS:
        if name in a["rows"]:
            row = dict(a["rows"][name])
        elif name in HELD:
            row = {"name": name, "default": value, "proposed": value, "fitted": None, "interval": None, "verdict": HELD[name][0],
                   "reason": HELD[name][1], "informing": 0}
        else:
            row = {"name": name, "default": value, "proposed": value, "fitted": None, "interval": None, "verdict": "EXCLUDED",
                   "reason": EXCLUDED.get(name, SETTING_REASON), "informing": 0}
        row["stands_for"] = why
        rows.append(row)
    return rows


def rounded(value, places: int = 6):
    """The report's numbers at six places, so the same seed gives the same bytes."""
    if isinstance(value, float):
        return None if math.isnan(value) or math.isinf(value) else round(value, places)
    if isinstance(value, dict):
        return {str(k): rounded(v, places) for k, v in value.items()}
    if isinstance(value, (list, tuple)):
        return [rounded(v, places) for v in value]
    return value


class InternalError(Exception):
    """The fit broke its own rule: exit 1."""


def fit(battles, provider, mode, settings: Settings, held_sets=()) -> dict:
    """The whole fit of these battles. Returns the report as plain data (no rounding)."""
    held_sets = set(held_sets)
    twins = FM.Twins(provider, mode, [s.key for s in FD.sides(battles)], [(b.set, b.a, b.b) for b in battles])
    described, exchanges = twins.described(), twins.exchanges()
    training = [b for b in battles if b.set not in held_sets]
    if not training:
        raise FD.InputError("no battle is left to fit: every results set is held out")
    cells, dropped = build_cells(training, exchanges, described, settings)
    held_cells, _ = build_cells([b for b in battles if b.set in held_sets], exchanges, described, settings)
    tables = build_tables(twins, {name: cells.get(name, []) + held_cells.get(name, []) for name in set(cells) | set(held_cells)},
                          settings)
    units = build_units(battles, described, FD.side_terms(battles, settings.outcome_pairs))
    if not units:
        raise FD.InputError("no unit is left after the filters")
    kind_of = {}
    for u in units:
        if u.key[0] not in held_sets:
            kind_of.setdefault(u.pair, u.kind)
    a = stage_a(cells, held_cells, tables, settings)
    b = stage_b(units, twins, settings, held_sets, a)
    diag = diagnostics(training, cells, tables, exchanges, described, a, settings)
    if FM.leaked():
        raise InternalError(f"constants not restored after the fit: {FM.leaked()}")
    kinds = {}
    for u in units:
        row = kinds.setdefault(u.kind, {"pairs": set(), "units": 0, "battles": 0, "limit_battles": 0})
        row["pairs"].add(u.pair)
        row["units"] += 1
        row["battles"] += u.battles
        row["limit_battles"] += len(u.limit)
    log2, slopes = b.pop("log2"), b.pop("slopes_raw")
    unit_rows = []
    for u in units:
        row = {"set": u.key[0], "a": u.key[1], "count_a": u.key[2], "b": u.key[3], "count_b": u.key[4], "kind": u.kind,
               "family": u.family or "", "held_out_set": u.key[0] in held_sets, "battles": u.battles, "limit_battles": len(u.limit),
               "observed_margin_men": men(u.margin) if u.margin is not None else None}
        for arm in ("before", "after"):
            l2, capped = log2[arm][u.tkey]
            slope = slopes[arm].get(u.family, slopes[arm][None])[0]
            row[f"log2_{arm}"] = l2
            row[f"both_kill_times_at_the_cap_{arm}"] = capped
            row[f"predicted_margin_men_{arm}"] = (men(FM.predicted_margin(slope, l2, u.key[2], u.key[4]))
                                                  if slope is not None and u.equal else None)
        for p, att, vic in (("a", u.key[1], u.key[3]), ("b", u.key[3], u.key[1])):
            x = exchanges[(u.key[0], att, vic)]
            row[f"{p}_class"] = described[(u.key[0], att)]["kind"] + " " + described[(u.key[0], att)]["shield"]
            row[f"{p}_model_blocked_share"] = x.blocked_share if x.melee > 0 else None
            row[f"{p}_model_damage_per_blow"] = x.flesh if x.melee > 0 else None
            row[f"{p}_model_hits_per_shot"] = FM.shot_twin(x) if x.missile > 0 else None
            for measure, column in (("parry", "blocked_share"), ("shield", "blocked_share"), ("stand_in", "blocked_share"),
                                    ("damage", "damage_per_blow"), ("aim", "hits_per_shot"), ("aim_wide", "hits_per_shot"),
                                    ("ms_shield", "hits_per_shot"), ("ms_bare", "hits_per_shot"), ("mount", "animal_share")):
                for c in cells.get(measure, []) + held_cells.get(measure, []):
                    if c.key == (u.key[0], att, vic):
                        row[f"{p}_observed_{column}"] = c.y
        unit_rows.append(row)
    able = {name: {"informing": a["rows"][name]["informing"], "unit": a["rows"][name]["informing_unit"],
                   "able": a["rows"][name]["informing"] >= settings.min_pairs, "verdict": a["rows"][name]["verdict"]}
            for name in MOVABLE}
    return {"settings": {k: getattr(settings, k) for k in sorted(settings.__dataclass_fields__)}, "able_to_move": able,
            "held_out_sets": sorted(held_sets),
            "counts": {"battles": len(battles), "battles_fitted": len(training), "units": len(units),
                       "pairs": len({u.pair for u in units}), "pairs_fitted": len(kind_of),
                       "by_kind": {k: {"pairs": len(v["pairs"]), "units": v["units"], "battles": v["battles"],
                                       "limit_battles": v["limit_battles"]} for k, v in sorted(kinds.items())},
                       "cells": {name: len(group) for name, group in sorted(cells.items())},
                       "sides_left_out": dict(sorted(dropped.items()))},
            "constants": constant_rows(a),
            "new_terms": {"PARRY_SHARE": a["rows"][PARRY], "SHIELD_BLOCK_SHARE": a["rows"]["SHIELD_BLOCK_SHARE"]},
            "moved": a["moved"], "measures": a["measures"], "outcome": b, "diagnostics": diag, "units": unit_rows}
