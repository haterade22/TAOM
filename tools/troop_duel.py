#!/usr/bin/env python3
"""Troop duel calculator (#1670): every troop with a role against every other troop of its function.

Reads each troop that has a role (troop_roles_generated.json) with its battle sets, skills, level,
race and culture, the items of the install and the repo, and the roles data through a port of the
game's trait merge (troop_duel_roles). Duels each pair one man against one man in the engine's
arithmetic (troop_duel_engine, troop_duel_fight) and writes a JSON of everything and one HTML report.

Usage:
    python tools/troop_duel.py --moduledata <dir> --mode custom|campaign --out <dir>
    python tools/troop_duel.py --check-pairs      # also print the pairs to check in a real battle

Modes: "custom" is a Custom Battle (health is the race Monster's hit points, mount charge 2.5 times the
campaign's, shield damage 1.25 times); "campaign" is a campaign battle. Exit 2 without the game install.
Read-only: it writes only under --out. Doc: docs/features/troop-duel-calculator.md.
"""
from __future__ import annotations

import argparse
import json
import os
import sys
import time
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ranged_ladder as rl  # noqa: E402
import rebalance_troops as rb  # noqa: E402
import troop_duel_constants as C  # noqa: E402
import troop_duel_data as D  # noqa: E402
import troop_duel_engine as E  # noqa: E402
import troop_duel_fight as F  # noqa: E402
import troop_duel_html as H  # noqa: E402
import troop_duel_report as R  # noqa: E402
import troop_duel_roles as TR  # noqa: E402

MODULEDATA_DIR = Path(__file__).resolve().parent.parent / "Main" / "_Module" / "ModuleData"
DEFAULT_OUT = Path(__file__).resolve().parent / "reports" / "troop-duel"
JSON_NAME = "troop-duel.json"
HTML_NAME = "troop-duel.html"


def build_entries(roles, troops, world, mode) -> list:
    entries = []
    for tid in sorted(roles.troops):
        troop = troops.get(tid)
        if troop is None:
            continue
        res = TR.resolve(roles, tid, troop.culture, troop.race)
        fighter = D.build_fighter(world, troop, res, mode)
        entry = R.Entry(tid, troop.name, troop.culture, troop.level, troop.race, res.weight, res.function, fighter,
                        function_tier=res.function_tier, weight_tier=res.weight_tier, assassin=res.assassin,
                        assassin_tier=res.assassin_tier)
        base = TR.resolve(roles, tid, troop.culture, troop.race, specialties=False, assassins=False)
        entry.base = D.build_fighter(world, troop, base, mode) if base.traits != res.traits else fighter
        entries.append(entry)
    return entries


def without_fighter(e):
    """The troop without its specialty tiers and its assassin row: the fighter of every "without" number."""
    return e.base


def function_round_robins(entries, mode, base: bool = False) -> dict:
    return {function: R.round_robin([without_fighter(e) if base else e.fighter for e in group], mode)
            for function, group in R.by_function(entries).items()}


def panel_without(entries, panel, mode, with_panel: dict) -> dict:
    """Each tiered troop against the panel without its tiers and mark; the panel troops stay as they are. A troop
    the tiers do not change reuses its duels with them."""
    out = {}
    for e in entries:
        if not e.tiered:
            continue
        bare = without_fighter(e)
        out[e.id] = with_panel[e.id] if bare is e.fighter else R.panel_duels(bare, panel, mode, e.id)
    return out


def median_troop(group, ratings: dict):
    """The middle troop of a group by rating (a function's round robin, or the overall rating for a weight)."""
    return sorted(group, key=lambda e: (R.rank_key(ratings[e.id]), e.id))[len(group) // 2]


def factor_groups(entries, function_rr) -> list:
    """[(name, group, kind, median troop)]: each function by its round robin, then each weight by the overall rating."""
    groups = [(f, g, "function", median_troop(g, function_rr[f]["rating"])) for f, g in R.by_function(entries).items()]
    weights = {}
    for e in entries:
        weights.setdefault(e.weight, []).append(e)
    for w, g in sorted(weights.items()):
        g = sorted(g, key=lambda e: e.id)
        groups.append((w, g, "weight", median_troop(g, {e.id: e.rating["overall"] for e in g})))
    return groups


def rare_factor(roles) -> float:
    """The data's rare tier factor, or RARE_FACTOR_FALLBACK for data with no specialtyTiers."""
    return roles.tiers.get("rare", C.RARE_FACTOR_FALLBACK)


def shorter_by(before: float, after: float) -> float:
    """The share by which a time falls from `before` to `after`: 0.2 when 10 s becomes 8 s; 0 for no time before."""
    return 1.0 - after / before if before > 0 else 0.0


def factor_rows(entries, roles, troops, world, mode, function_rr) -> dict:
    """Per function and per weight: how much the rare factor moves a troop against the group's median troop. attack is
    the share by which the troop's kill time shortens; defence the share by which the median troop's kill time lengthens."""
    rare = rare_factor(roles)
    out = {}
    for name, group, kind, median in factor_groups(entries, function_rr):
        attack, defence = [], []
        for e in group:
            troop = troops[e.id]
            one = TR.resolve(roles, e.id, troop.culture, troop.race, forced={name: 1.0})
            spec = TR.resolve(roles, e.id, troop.culture, troop.race, forced={name: rare})
            if one.traits == spec.traits:
                attack.append(0.0)
                defence.append(0.0)
                continue
            f1, fs = D.build_fighter(world, troop, one, mode), D.build_fighter(world, troop, spec, mode)
            t1, ts_ = F.expected_kill_time(f1, median.base, mode), F.expected_kill_time(fs, median.base, mode)
            d1, ds = F.expected_kill_time(median.base, f1, mode), F.expected_kill_time(median.base, fs, mode)
            attack.append(shorter_by(t1, ts_))
            defence.append(ds / d1 - 1.0 if d1 > 0 else 0.0)
        out[f"{kind}:{name}"] = {"kind": kind, "name": name, "troops": len(group), "factor": rare,
                                 "attack": round(sum(attack) / len(attack), 4), "defence": round(sum(defence) / len(defence), 4)}
    return out


def run(moduledata, game_modules, mode_name, out_dir):
    """(the report document, seconds taken). Writes the JSON and the HTML under out_dir."""
    started = time.time()
    mode = E.MODES[mode_name]
    roles = TR.load_roles(moduledata)
    world = D.load_world(game_modules, moduledata)
    world.war_machine_mounts = roles.war_machine_mounts
    troops = D.load_troops(moduledata, roles.troops)
    entries = build_entries(roles, troops, world, mode)
    refs = R.reference_armour(entries)
    for e in entries:
        e.scores = R.scores(e, refs, mode)
    function_rr = function_round_robins(entries, mode)
    base_rr = function_round_robins(entries, mode, base=True)
    panel = R.panel_of(entries, function_rr)
    with_panel = {e.id: R.panel_duels(e.fighter, panel, mode, e.id) for e in entries}
    without_panel = panel_without(entries, panel, mode, with_panel)
    overall = {i: R.panel_rating(d) for i, d in with_panel.items()}
    overall_without = {i: R.panel_rating(d) for i, d in without_panel.items()}
    for e in entries:
        e.rating = {"function": function_rr[e.function]["rating"][e.id], "overall": overall[e.id],
                    "function_without": base_rr[e.function]["rating"][e.id]}
    top = []
    for function, group in R.by_function(entries).items():
        ratings = function_rr[function]["rating"]
        top += sorted(group, key=lambda e: (R.rank_key(ratings[e.id]), e.id), reverse=True)[:C.TOP_PER_FUNCTION]
    cross = R.round_robin([e.fighter for e in top], mode)
    factors = R.factor_change(factor_rows(entries, roles, troops, world, mode, function_rr))
    pairs = R.pairs_to_check(entries, function_rr)
    doc = {
        "meta": {"mode": mode_name, "moduledata": str(moduledata), "game_modules": str(game_modules),
                 "troops_with_role": len(roles.troops), "troops_rated": len(entries),
                 "missing_troops": sorted(set(roles.troops) - set(troops)),
                 "specialty_tiers": roles.tiers, "assassins_listed": len(roles.assassins),
                 "has_specialties": bool(roles.tiers), "has_assassins": bool(roles.assassins),
                 "war_machine_mounts": sorted(roles.war_machine_mounts),
                 "unpriced_items": dict(sorted(world.unpriced.items())), "reference_armour": refs,
                 "panel": [p.id for p in panel], "conditional_rows_applied": False},
        "assumptions": [{"name": n, "value": v, "why": w} for n, v, w in C.ASSUMPTIONS],
        "unknowns": [{"topic": t, "text": x} for t, x in R.UNKNOWNS],
        "troops": [entry_json(e) for e in entries],
        "min_max": R.min_max(entries, function_rr, mode),
        "min_max_by_tier": R.min_max(entries, function_rr, mode, by_tier=True),
        "kingdom_best": R.kingdom_best(entries, function_rr, overall),
        "level": R.level_fit(entries, overall),
        "kingdom_rank": R.kingdom_rank(entries, function_rr),
        "specialty_effect": R.specialty_effect(entries, function_rr, base_rr, overall, overall_without),
        "tier_effect_by_opponent": R.tier_effect_by_opponent(entries, with_panel, without_panel),
        "war_machines_and_beasts": machines(entries, roles),
        "factor_change": factors,
        "cross_function": {"ids": cross["ids"], "rating": cross["rating"], "log2": cross["log2"]},
        "pairs_to_check": pairs,
        "pair_lines": R.pair_lines(pairs),
        "function_round_robins": {k: {"ids": v["ids"], "log2": v["log2"]} for k, v in function_rr.items()},
    }
    out = Path(out_dir)
    out.mkdir(parents=True, exist_ok=True)
    (out / JSON_NAME).write_bytes((json.dumps(doc, indent=1, sort_keys=True) + "\n").encode("utf-8"))
    (out / HTML_NAME).write_bytes(H.render(doc).encode("utf-8"))
    return doc, round(time.time() - started, 1)


def entry_json(e) -> dict:
    return {"id": e.id, "name": e.name, "culture": e.culture, "kingdom": e.kingdom, "level": e.level,
            "tier": rl.engine_tier(e.level), "race": e.race, "weight": e.weight, "function": e.function,
            "function_tier": e.function_tier, "weight_tier": e.weight_tier, "assassin": e.assassin,
            "assassin_tier": e.assassin_tier, "scores": e.scores, "rating": e.rating,
            "traits": e.fighter.traits}


def machines(entries, roles) -> list:
    classifier = roles.hand.get("classifier") or {}
    races = set(classifier.get("raceRoles") or {})
    rows = []
    for e in entries:
        if e.function in ("beast", "beast_rider", "machinery", "charioteer") or e.race in races or "ramCharge" in e.fighter.traits:
            rows.append({"id": e.id, "kingdom": e.kingdom, "function": e.function, "weight": e.weight, "race": e.race,
                         "health": e.fighter.health, "mount_hp": e.fighter.mount.hp if e.fighter.mount else 0.0,
                         "charge_medium": e.scores["charge_medium"], "melee_dps_medium": e.scores["melee_dps_medium"],
                         "ram_percent": (e.fighter.traits.get("ramCharge") or {}).get("damagePercent", 0.0),
                         "mount_weakness": (e.fighter.traits.get("mountWeakness") or {}).get("missilePercent", 0.0),
                         "overall": e.rating["overall"]["win_share"], "function_rating": e.rating["function"]["win_share"]})
    return rows


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--moduledata", default=str(MODULEDATA_DIR))
    ap.add_argument("--game-modules", default=rb.DEFAULT_GAME_MODULES)
    ap.add_argument("--mode", choices=sorted(E.MODES), default="custom")
    ap.add_argument("--out", default=str(DEFAULT_OUT))
    ap.add_argument("--check-pairs", action="store_true", help="print the pairs to check in a real battle")
    args = ap.parse_args(argv)
    if not os.path.isdir(args.game_modules):
        print(f"ERROR: Bannerlord Modules folder not found: {args.game_modules}\n"
              f"       Weapons, armour, horses and race Monsters are read from the game install.")
        return 2
    if not (Path(args.moduledata) / TR.ROLES_DIR / TR.GENERATED_FILE).is_file():
        print(f"ERROR: no {TR.ROLES_DIR}/{TR.GENERATED_FILE} under {args.moduledata}.")
        return 2
    doc, seconds = run(Path(args.moduledata), Path(args.game_modules), args.mode, Path(args.out))
    meta = doc["meta"]
    print(f"{meta['troops_rated']} of {meta['troops_with_role']} troops with a role rated in {meta['mode']} mode "
          f"in {seconds} s; {len(meta['unpriced_items'])} item ids could not be priced")
    print(f"wrote {Path(args.out) / JSON_NAME}\nwrote {Path(args.out) / HTML_NAME}")
    if args.check_pairs:
        print("\nPairs to check in a real battle:")
        for line in doc["pair_lines"]:
            print("  " + line)
    return 0


if __name__ == "__main__":
    sys.exit(main())
