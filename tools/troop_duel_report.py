"""Round robins, ratings and the report tables of the troop duel calculator (#1670).

Pure over Fighters: troop_duel.py builds them, this module duels them and shapes every table the
JSON and the HTML show. A rating is a win share (a draw is half a win) and a mean margin (the
geometric mean of the opponent's kill time over one's own: above 1 is better).
"""
from __future__ import annotations

import math
from collections import defaultdict
from dataclasses import dataclass, field

import troop_duel_constants as C
import troop_duel_fight as F
from troop_duel_roles import TIER_ORDER

# Renamed vanilla culture ids (docs/modding/id-cheatsheet.md; DESIGN_V2's kingdom table).
KINGDOM_NAMES = {"vlandia": "Rohan", "sturgia": "Dale", "khuzait": "Rhun", "aserai": "Harad",
                 "battania": "Khand", "empire": "Dunland", "shaghana": "Near Harad", "abanissa": "Far Harad",
                 "lothlorien": "Lorien", "eredluin": "Blue Mountains", "dolguldur": "Dol Guldur",
                 "mistymountainorcs": "Misty Mountain Orcs"}
REFERENCE_WEIGHTS = ("light", "medium", "heavy")

UNKNOWNS = (
    ("AI skill", "How well the AI aims, times its blows and picks its target is native. Missile hits use AI_AIM_SHARE."),
    ("Blocking and parrying", "Whether a man blocks is an AI choice in native code. A shield stops SHIELD_BLOCK_SHARE of blows; "
                              "a parry without a shield is not counted, for either side. The group fight simulator (#1678) has both."),
    ("Attack choice", "The calculator takes the weapon that kills each opponent soonest, with the blows his shield blocks and their stun "
                      "counted. The AI may not. A grip that has a swing is swung and never thrust, as the recorded battles show (#1678)."),
    ("Hit location", "Where a blow lands is native. Every blow is spread over HIT_WEIGHTS."),
    ("Whole blows", "A kill takes a whole number of blows, each of the expected damage. A bonus that removes no whole blow "
                    "changes no duel, so a might or tier bonus of 5 to 15 percent often shows as no change. The scores "
                    "(damage a second) have no such step; real battles of #1670 changed their winner where the duel did not move."),
    ("Absolute swing time", "The stroke comes from melee_damage's cycle model (the crafting speed simulation plus the attacker's stun when "
                            "blocked), the draw from a stated constant over the launcher's speed_rating. The AI's pause before each blow "
                            "and shot is measured on recorded battles (#1678) as one mean for every troop of a weapon kind: a "
                            "better or braver troop does not strike more often here."),
    ("Formations and crowding", "A duel is one man against one man. Crowds strike less often and hit friends."),
    ("Morale and routing", "Nobody runs. holdNerve, rally, sway and fear count for nothing here."),
    ("Terrain, light and weather", "No ground, light, weather, siege or home-ground effect."),
    ("Auras", "Banner auras, melee auras, rally auras and rage after a leader falls are not applied."),
    ("Conditional rows", "No conditional row of a weight, function, culture or race is applied (ground, light, weather, siege, "
                         "shield wall, outnumbered, braced, the dynamic rules). Outside a mission the game applies none either."),
    ("Stamina", "Stamina pools and regeneration do not tire anyone."),
    ("Knockdown, stagger, knockback, dismount, stun", "The traits that resist or cause them change no number here."),
    ("Bleed and dents after the duel", "A bleed, a puncture and a dent (#1690, #1719) count between the blows and shots of one duel, and run out "
                                       "when no hit lands in their seconds. The bleed a man still has when his enemy turns away, and the blows other "
                                       "men land on a dented man, are not counted: in a crowd a dent is worth more than here. "
                                       "The scores (melee damage a second, charge, blows to die) price one blow on a fresh man and hold neither."),
    ("Poison, bane, set spear, reach", "Poison ticks, bane rules, a braced spear against a rider and the non-tip thrust are not applied; "
                                       "every thrust lands with the tip."),
    ("Movement", "Run speed, the horse's acceleration and the AI's kiting are native. A rider charges once, then fights from the saddle."),
    ("Item modifiers", "A campaign battle rolls a random modifier (cracked, masterwork) per item. Base values are used."),
    ("Perks and captains", "No party, captain or career perk; no MCM setting other than the shipped data."),
    ("TAOM combat services", "Crush through, cleaving blows, troll strikes, signature strikes and the troll shield floor are not modelled."),
    ("Race abilities", "Berserk, bloodlust, stand fast and the other triggered race abilities (race_abilities.json) are not applied."),
    ("Shields that block no missile", "The engine gives a shield without the CanBlockRanged flag no damage from any blow; the "
                                      "calculator damages every shield. Whether a TAOM shield lacks the flag was not checked."),
    ("Missile speed", "A missile's damage is taken at the launcher's base speed (its launch speed is not read), and its magnitude "
                      "is held to 500 before the drag, not after; the victim's own speed is not counted."),
    ("Opening range", "Every missile troop opens at ENGAGE_RANGE_M, whatever range the game's AI gives it. A marksman's range "
                      "percent (the longbowman's, #1680) moves that AI range and leaves the shot as it was, so it changes "
                      "no number of a duel."),
)


@dataclass
class Entry:
    id: str
    name: str
    culture: str
    level: int
    race: str
    weight: str
    function: str
    fighter: object
    base: object = None            # the fighter without specialties and the assassin row
    function_tier: str = ""
    weight_tier: str = ""
    assassin: bool = False
    assassin_tier: str = ""
    scores: dict = field(default_factory=dict)
    rating: dict = field(default_factory=dict)

    @property
    def kingdom(self) -> str:
        return kingdom_name(self.culture)

    @property
    def tiered(self) -> bool:
        return bool(self.function_tier or self.weight_tier or self.assassin)


def kingdom_name(culture: str) -> str:
    return KINGDOM_NAMES.get(culture, culture.replace("_", " ").title())


def reference_armour(entries) -> dict:
    """Light, medium and heavy reference armour: each region's REFERENCE_PERCENTILES point over every troop
    with a role. Not the weight classes: a troop's weight is judged against its own tier, so a heavy recruit
    wears less than a medium veteran."""
    out = {}
    for weight, pct in zip(REFERENCE_WEIGHTS, C.REFERENCE_PERCENTILES):
        out[weight] = {r: round(_percentile([e.fighter.armour[r] for e in entries], pct), 1)
                       for r in ("head", "body", "arm", "leg")}
    return out


def _percentile(values, pct: float) -> float:
    v = sorted(values)
    if not v:
        return 0.0
    k = (len(v) - 1) * pct / 100.0
    lo = math.floor(k)
    hi = min(lo + 1, len(v) - 1)
    return v[lo] + (v[hi] - v[lo]) * (k - lo)


def scores(entry: Entry, refs: dict, mode) -> dict:
    f = entry.fighter
    out = {f"melee_dps_{w}": round(F.melee_dps(f, refs[w]), 2) for w in REFERENCE_WEIGHTS}
    out.update({f"missile_dps_{w}": round(F.missile_dps(f, refs[w]), 2) for w in REFERENCE_WEIGHTS})
    for dtype in ("Cut", "Pierce", "Blunt"):
        out[f"blows_{dtype.lower()}"] = _num(F.blows_to_die(f, dtype))
    out["blows_arrow"] = _num(F.blows_to_die(f, "Pierce", missile=True))
    missiles = [lo.missile for lo in f.loadouts if lo.missile]
    out["missile_range_m"] = round(max(_range(m.launch_speed) for m in missiles), 1) if missiles else 0.0
    out["charge_medium"] = round(F.charge_damage(f, refs["medium"], mode), 2)
    out["health"] = f.health
    out["armour"] = {k: round(v, 1) for k, v in f.armour.items()}
    out["shield_hp"] = round(sum(lo.share * lo.shield_hp for lo in f.loadouts), 1)
    out["mounted_share"] = round(f.mounted_share, 2)
    out["ward"] = round(min(C.MISSILE_WARD_MAX, (f.traits.get("missileWard") or {}).get("chance", 0.0)), 3)
    return out


def _range(speed: float) -> float:
    import ranged_ladder as rl
    return rl.flight_range(int(speed)) if speed > 0 else 0.0


def _num(x):
    return None if x == F.INF else x


def round_robin(fighters, mode) -> dict:
    """Every pair once. {"ids", "log2": row i col j = log2(j's time to kill i / i's time to kill j), "rating"}."""
    n = len(fighters)
    grid = [[0.0] * n for _ in range(n)]
    wins = [0.0] * n
    for i in range(n):
        for j in range(i + 1, n):
            d = F.duel(fighters[i], fighters[j], mode)
            lg = math.log2(max(min(d.b_time, C.DUEL_TIME_CAP), 1e-6) / max(min(d.a_time, C.DUEL_TIME_CAP), 1e-6))
            grid[i][j], grid[j][i] = lg, -lg
            w = d.winner
            if w == fighters[i].id and lg > 0:
                wins[i] += 1
            elif w == fighters[j].id and lg < 0:
                wins[j] += 1
            else:
                wins[i] += 0.5
                wins[j] += 0.5
    ratings = {}
    for i, f in enumerate(fighters):
        others = n - 1
        mean = sum(grid[i]) / others if others else 0.0
        ratings[f.id] = {"win_share": round(wins[i] / others, 4) if others else 0.5, "mean_margin": round(2 ** mean, 3)}
    return {"ids": [f.id for f in fighters], "log2": [[round(x, 3) for x in row] for row in grid], "rating": ratings}


def rank_key(rating: dict):
    return (rating.get("win_share", 0.0), rating.get("mean_margin", 0.0))


def by_function(entries) -> dict:
    groups = defaultdict(list)
    for e in entries:
        groups[e.function].append(e)
    return {k: sorted(v, key=lambda e: e.id) for k, v in sorted(groups.items())}


def panel_of(entries, function_rr: dict) -> list:
    """The median troop of each function by its function rating: the yardstick of the overall score."""
    panel = []
    for function, group in by_function(entries).items():
        rated = sorted(group, key=lambda e: (rank_key(function_rr[function]["rating"][e.id]), e.id))
        panel.append(rated[len(rated) // 2])
    return panel


def panel_duels(fighter, panel, mode, skip_id: str) -> list:
    """[(panel entry, log2 margin, score)] for this fighter against each panel troop but `skip_id` (a troop never
    duels itself). The log2 margin is log2(the panel troop's time to kill him / his time to kill it): above 0 he
    wins. The score is 1 for a win, 0 for a loss, 0.5 for a draw."""
    out = []
    for p in panel:
        if p.id == skip_id:
            continue
        d = F.duel(fighter, p.fighter, mode)
        lg = math.log2(max(min(d.b_time, C.DUEL_TIME_CAP), 1e-6) / max(min(d.a_time, C.DUEL_TIME_CAP), 1e-6))
        out.append((p, lg, 1.0 if lg > 0 and d.winner == d.a else 0.0 if lg < 0 and d.winner == d.b else 0.5))
    return out


def panel_rating(duels) -> dict:
    """The overall rating from panel_duels: the win share and 2 to the mean log2 margin."""
    n = len(duels)
    if not n:
        return {"win_share": 0.5, "mean_margin": 1.0}
    return {"win_share": round(sum(s for _, _, s in duels) / n, 4), "mean_margin": round(2 ** (sum(lg for _, lg, _ in duels) / n), 3)}


def tier_label(e: Entry) -> str:
    """"assassin" for any troop with the mark, else the higher of its function and weight tier."""
    if e.assassin:
        return "assassin"
    tiers = [t for t in (e.function_tier, e.weight_tier) if t]
    return max(tiers, key=lambda t: (TIER_ORDER.index(t) if t in TIER_ORDER else -1, t)) if tiers else ""


def tier_effect_by_opponent(entries, with_panel: dict, without_panel: dict) -> list:
    """One row per (troop function, tier label, opponent function): each tiered troop against the panel with its
    tiers and mark and without them, the panel unchanged. Means of the log2 margin (above 0: the troop wins), the
    share of duels whose result (win, draw, loss) changes, and the TIER_EFFECT_TOP_TROOPS troops whose log2
    margin moves most (ties by id; a troop it does not move is not listed)."""
    cells = defaultdict(list)
    for e in entries:
        if not e.tiered or e.id not in without_panel:
            continue
        before = {p.id: (lg, s) for p, lg, s in without_panel[e.id]}
        for p, lg, s in with_panel[e.id]:
            lg0, s0 = before[p.id]
            cells[(e.function, tier_label(e), p.function)].append((e.id, lg, lg0, s != s0))
    rank = {t: i for i, t in enumerate(TIER_ORDER + ("assassin",))}
    rows = []
    for (function, label, opponent), cell in sorted(cells.items(), key=lambda kv: (kv[0][0], rank.get(kv[0][1], -1),
                                                                                    kv[0][1], kv[0][2])):
        n = len(cell)
        moved = sorted((c for c in cell if round(c[1] - c[2], 4) != 0.0), key=lambda c: (-abs(c[1] - c[2]), c[0]))
        rows.append({"function": function, "tier": label, "opponent": opponent, "troops": n,
                     "mean_log2_with": round(sum(c[1] for c in cell) / n, 4),
                     "mean_log2_without": round(sum(c[2] for c in cell) / n, 4),
                     "mean_change": round(sum(c[1] - c[2] for c in cell) / n, 4),
                     "winners_changed": round(sum(1 for c in cell if c[3]) / n, 4),
                     "largest": [c[0] for c in moved[:C.TIER_EFFECT_TOP_TROOPS]]})
    return rows


def min_max(entries, function_rr: dict, mode, by_tier: bool = False) -> list:
    """The best and the worst troop of each function (or of each function at each engine tier, for a
    tier with two troops or more) by the function rating, the gap between them and their own duel."""
    import ranged_ladder as rl
    rows = []
    for function, group in by_function(entries).items():
        ratings = function_rr[function]["rating"]
        cells = defaultdict(list)
        for e in group:
            cells[rl.engine_tier(e.level) if by_tier else ""].append(e)
        for tier, cell in sorted(cells.items()):
            if len(cell) < 2:
                continue
            rows.append(_gap_row(function, tier, cell, ratings, mode))
    return rows


def _gap_row(function, tier, group, ratings, mode) -> dict:
    rated = sorted(group, key=lambda e: (rank_key(ratings[e.id]), e.id), reverse=True)
    best, worst = rated[0], rated[-1]
    d = F.duel(best.fighter, worst.fighter, mode)
    return {"function": function, "tier": tier, "troops": len(group), "best": best.id, "best_kingdom": best.kingdom,
            "best_win_share": ratings[best.id]["win_share"], "worst": worst.id, "worst_kingdom": worst.kingdom,
            "worst_win_share": ratings[worst.id]["win_share"],
            "win_share_gap": round(ratings[best.id]["win_share"] - ratings[worst.id]["win_share"], 4),
            "duel_margin": round(d.margin, 2), "duel_winner": d.winner,
            "dps_gap": round(best.scores["melee_dps_medium"] - worst.scores["melee_dps_medium"], 2)}


def kingdom_best(entries, function_rr: dict, overall: dict) -> list:
    rows = []
    cultures = sorted({e.culture for e in entries})
    for culture in cultures:
        mine = [e for e in entries if e.culture == culture]
        top = max(mine, key=lambda e: (rank_key(overall[e.id]), e.id))
        row = {"culture": culture, "kingdom": kingdom_name(culture), "troops": len(mine), "best_overall": top.id,
               "overall_win_share": overall[top.id]["win_share"], "by_function": {}}
        for function, group in by_function(mine).items():
            ratings = function_rr[function]["rating"]
            best = max(group, key=lambda e: (rank_key(ratings[e.id]), e.id))
            row["by_function"][function] = {"id": best.id, "win_share": ratings[best.id]["win_share"]}
        rows.append(row)
    return rows


def level_fit(entries, overall: dict) -> dict:
    """Least squares of the overall win share on level; each troop's residual is its value for its level. No troop: a flat
    line through 0 and no row."""
    xs = [e.level for e in entries]
    ys = [overall[e.id]["win_share"] for e in entries]
    n = len(xs)
    if not n:
        return {"slope": 0.0, "intercept": 0.0, "rows": []}
    mx, my = sum(xs) / n, sum(ys) / n
    sxx = sum((x - mx) ** 2 for x in xs) or 1.0
    slope = sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / sxx
    icpt = my - slope * mx
    rows = sorted(({"id": e.id, "kingdom": e.kingdom, "function": e.function, "level": e.level,
                    "win_share": overall[e.id]["win_share"],
                    "residual": round(overall[e.id]["win_share"] - (icpt + slope * e.level), 4)} for e in entries),
                  key=lambda r: (-r["residual"], r["id"]))
    return {"slope": round(slope, 5), "intercept": round(icpt, 4), "rows": rows}


def kingdom_rank(entries, function_rr: dict) -> list:
    rows = []
    for function, group in by_function(entries).items():
        ratings = function_rr[function]["rating"]
        per = defaultdict(list)
        for e in group:
            per[e.culture].append(ratings[e.id]["win_share"])
        cells = [{"culture": c, "kingdom": kingdom_name(c), "troops": len(v), "mean": round(sum(v) / len(v), 4),
                  "best": round(max(v), 4)} for c, v in per.items()]
        rows.append({"function": function,
                     "by_mean": sorted(cells, key=lambda r: (-r["mean"], r["culture"])),
                     "by_best": sorted(cells, key=lambda r: (-r["best"], r["culture"]))})
    return rows


def specialty_effect(entries, with_rr: dict, without_rr: dict, overall: dict, overall_without: dict) -> list:
    """Each tiered troop's win share in its function and against the panel, with its tiers and mark and without."""
    rows = []
    for e in entries:
        if not e.tiered:
            continue
        a = with_rr[e.function]["rating"][e.id]
        b = without_rr[e.function]["rating"][e.id]
        rows.append({"id": e.id, "kingdom": e.kingdom, "function": e.function, "weight": e.weight,
                     "function_tier": e.function_tier, "weight_tier": e.weight_tier, "assassin": e.assassin,
                     "with": a["win_share"], "without": b["win_share"], "change": round(a["win_share"] - b["win_share"], 4),
                     "margin_with": a["mean_margin"], "margin_without": b["mean_margin"],
                     "overall_with": overall[e.id]["win_share"], "overall_without": overall_without[e.id]["win_share"]})
    return sorted(rows, key=lambda r: (-r["change"], r["id"]))


def pairs_to_check(entries, function_rr: dict) -> dict:
    """Five pairs lopsided for A, five for B, five near even, from the popular functions; each troop once,
    the two troops of a pair from different kingdoms. A lopsided pair is the one nearest twice as fast;
    a near-even pair is the nearest to even that is not two troops with the same numbers (a clone)."""
    by_id = {e.id: e for e in entries}
    pools = {"a": [], "b": [], "even": []}
    for function in C.CHECK_PAIR_FUNCTIONS:
        rr = function_rr.get(function)
        if not rr:
            continue
        ids = rr["ids"]
        for i in range(len(ids)):
            for j in range(i + 1, len(ids)):
                if by_id[ids[i]].culture == by_id[ids[j]].culture:
                    continue
                lg = rr["log2"][i][j]
                margin = 2 ** abs(lg)
                row = (function, ids[i], ids[j], round(margin, 2), lg)
                if abs(lg) < C.CLONE_LOG2:
                    continue
                if margin < C.NEAR_EVEN_MARGIN:
                    pools["even"].append(row)
                elif margin >= C.LOPSIDED_MARGIN:
                    pools["a" if lg > 0 else "b"].append(row)
    out, used = {}, set()
    for kind in ("a", "b", "even"):
        rows = sorted(pools[kind], key=lambda r: (abs(abs(r[4]) - (1.0 if kind != "even" else 0.0)), r[1], r[2]))
        picked, functions = [], defaultdict(int)
        for r in rows:
            if len(picked) == 5:
                break
            if r[1] in used or r[2] in used or functions[r[0]] >= 2:
                continue
            picked.append(r)
            used.update((r[1], r[2]))
            functions[r[0]] += 1
        out[kind] = [{"function": f, "a": a, "b": b, "margin": m, "predicted": a if lg > 0 else b if lg < 0 else "",
                      "a_kingdom": by_id[a].kingdom, "b_kingdom": by_id[b].kingdom} for f, a, b, m, lg in picked]
    return out


def pair_lines(pairs: dict) -> list:
    labels = {"a": "lopsided for A", "b": "lopsided for B", "even": "near even"}
    lines = []
    for kind in ("a", "b", "even"):
        for p in pairs.get(kind, []):
            lines.append(f"--steps roles_duel --duel-a {p['a']} --count-a {C.CHECK_PAIR_COUNT} --duel-b {p['b']} --count-b {C.CHECK_PAIR_COUNT}"
                         f"  # {labels[kind]}: {p['function']}, predicted {p['predicted'] or 'even'} by {p['margin']}x")
    return lines


def factor_change(rows_by_function: dict) -> list:
    """Per function: the mean share by which the rare factor shortens a troop's kill time against the
    function's median troop, and lengthens the median troop's kill time against him. Little: under LITTLE_CHANGE_SHARE."""
    out = []
    for function, row in sorted(rows_by_function.items()):
        out.append(dict(row, function=function, little=row["attack"] < C.LITTLE_CHANGE_SHARE
                        and row["defence"] < C.LITTLE_CHANGE_SHARE))
    return out
