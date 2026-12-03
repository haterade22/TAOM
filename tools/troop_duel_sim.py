#!/usr/bin/env python3
"""Forecasts a group fight between two troops, or scores the forecasts against recorded battles (#1678).

The fight is a Monte Carlo model on the duel calculator's arithmetic (troop_duel_sim_model): two lines of men close, shoot, strike, lose
heart and run. It starts no game. A forecast is a first look at a pair, not a result: what it gets wrong is measured, and the doc has
the numbers.

Usage:
    python tools/troop_duel_sim.py --pair TROOP[:MEN] TROOP[:MEN] [--pair ...] [--roles DIR]
    python tools/troop_duel_sim.py --battles [NAME:]RESULTS.jsonl=ROLEDIR [--battles ...] [--blocks-root DIR] [--variant-set NAME]

    --pair          the two troops of a fight and how many men each brings (30 when no number is given).
    --roles         the folder that holds troop_roles/ for a forecast (default: the --troop-data tree). A copy with a changed
                    troop_roles.json shows what the change does.
    --battles, --blocks-root, --variant-set, --exclude-troops
                    the recorded battles, as tools/troop_duel_fit.py reads them. Prints each measure the model rests on beside the
                    value in use, then its error against the battles beside the calculator's.
    --mode          custom (default) or campaign: the calculator's numbers of each, and the campaign's morale by tier.
    --runs          fights for each pair (2000 for a forecast, 100 for each recorded pair).
    --seed          the seed of every draw; one seed gives one output.

Exit codes: 0 printed; 2 input error. It writes no file. Doc: docs/features/troop-duel-calculator.md, "The group fight simulator".
"""
from __future__ import annotations

import argparse
import json
import os
import statistics
import sys
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import troop_duel_engine as E  # noqa: E402
import troop_duel_fit as FIT  # noqa: E402
import troop_duel_fit_data as FD  # noqa: E402
import troop_duel_fit_model as FM  # noqa: E402
import troop_duel_fit_solve as S  # noqa: E402
import troop_duel_sim_model as M  # noqa: E402
import troop_duel_sim_score as SC  # noqa: E402

DOCTRINES = Path("culture_doctrine") / "culture_doctrines.json"
MEN = 30
FORECAST_RUNS, SCORE_RUNS = 2000, 100
HERE = "of the forecast"     # the name of its one role folder, as a refusal says it


def doctrines_of(troop_data) -> dict:
    path = Path(troop_data) / DOCTRINES
    if not path.is_file():
        raise FD.InputError(f"{path} does not exist: the morale of a culture is read from it")
    return json.loads(path.read_text(encoding="utf-8-sig"))["doctrines"]


def forces_of(provider, names, doctrines: dict, mode: E.Mode) -> dict:
    """(set, troop id) -> Force, the sway of a culture from the set's own role file."""
    out = {}
    for name in names:
        for tid, fighter in provider.fighters(name).items():
            troop = provider.troops[tid]
            out[(name, tid)] = M.force(fighter, troop.culture, troop.level, doctrines, provider.roles[name].hand, campaign=not mode.custom)
    return out


def side_of(text: str) -> tuple:
    """(troop id, men) of TROOP[:MEN]."""
    tid, sep, men = text.partition(":")
    if not tid or (sep and not (men.isdecimal() and 0 < int(men) <= 500)):
        raise FD.InputError(f"--pair {text!r}: write TROOP or TROOP:MEN with 1 to 500 men")
    return tid, int(men) if sep else MEN


def band(values) -> str:
    """The middle of the fights, and the numbers that 80 percent of them lie between."""
    values = sorted(values)
    low, high = (values[min(len(values) - 1, int(q * len(values)))] for q in SC.BAND)
    return f"{statistics.median(values):.0f} ({low} to {high})"


def forecast(args, provider_factory=None) -> list:
    pairs = [tuple(side_of(text) for text in pair) for pair in args.pair]
    ids = sorted({tid for pair in pairs for tid, _ in pair})
    roles = Path(args.roles or args.troop_data)
    FD.check_role_folder(FD.ResultSet(HERE, Path(), roles))
    provider = FIT.provider_of(args, {HERE: roles}, {HERE: ids}, provider_factory)
    mode = E.MODES[args.mode]
    forces = forces_of(provider, [HERE], doctrines_of(args.troop_data), mode)
    unarmed = [tid for tid in ids if not M.can_fight(forces[(HERE, tid)].fighter)]
    if unarmed:
        raise FD.InputError(f"{', '.join(unarmed)}: no weapon the calculator knows (a beast's bite is not in the weapon data), so there is no fight to forecast")
    runs, rows = args.runs or FORECAST_RUNS, []
    for (a, men_a), (b, men_b) in pairs:
        setup = M.Setup(forces[(HERE, a)], forces[(HERE, b)], mode)
        results = SC.fights(setup, (men_a, men_b), runs, (args.seed, a, men_a, b, men_b))
        share = SC.first_ahead(results)
        for side, (tid, men, ahead) in enumerate(((a, men_a, share), (b, men_b, 1.0 - share))):
            rows.append([tid, men, f"{100 * ahead:.0f}%", band([r.kills[1 - side] for r in results]), band([r.fled[side] for r in results]),
                         f"{statistics.median(r.seconds for r in results):.0f}"])
    return [f"{'Custom Battle' if mode.custom else 'Campaign'} numbers, {runs} fights for each pair, seed {args.seed}; men as the middle of the "
            f"fights and the band that holds 80 percent of them.", "",
            *FIT.table(["Troop", "Men", "Ahead in kills", "Dead", "Fled", "Seconds"], rows),
            'The band is the model\'s own spread and is too narrow: "The group fight simulator" in '
            "docs/features/troop-duel-calculator.md says how often a real battle lies outside it."]


def measure_rows(readings) -> list:
    rows = []
    for r in readings:
        value = "none" if r.measured is None else f"{r.measured:+.3f} (log error)" if r.is_log else f"{r.measured:.3f}"
        rows.append([r.name, FIT.num(r.in_use) if r.in_use else "", value, FIT.num(r.error), r.pairs, r.what])
    return rows


def score_rows(groups) -> list:
    rows = []
    for g in groups:
        less = g.get("simulator_less_calculator") or {}
        rows.append([g["kind"], g["pairs"], g["battles"], FIT.num(g["no_model"], 1), FIT.num(g["calculator"], 1), FIT.num(g["simulator"], 1),
                     f"{FIT.num(less.get('interval_men'), 1)} {less.get('word', '')}".strip(),
                     f"{FIT.num(g['simulator_less_no_model']['interval_men'], 1)} {g['simulator_less_no_model']['word']}",
                     f"{g['simulator_right']} / {g.get('calculator_right', 'none')} of {g['decided']}",
                     f"{100 * g['band_holds']:.0f}%", FIT.num(g["brier"])])
    return rows


def judged(args, provider_factory=None) -> list:
    battles, summaries, waiting, provider = FIT.read_inputs(args, provider_factory)
    mode, rules = E.MODES[args.mode], M.Rules()
    names = sorted({b.set for b in battles})
    described = {(name, tid): FM.describe(f) for name in names for tid, f in provider.fighters(name).items()}
    setups = SC.setups_of(battles, forces_of(provider, names, doctrines_of(args.troop_data), mode), mode, rules)
    runs = args.runs or SCORE_RUNS
    groups = SC.score(battles, described, provider, setups, mode, runs, args.seed)
    lines = [f"{len(battles)} battles of {len({b.pair for b in battles})} pairs in {len(summaries)} results sets, {sum(b.limit for b in battles)} of them "
             f"ended at the watch limit and are in no error and no pause; {runs} fights for each pair, {args.mode} numbers, seed {args.seed}. "
             f"The morale rows are today's, whatever the battles were fought under.",
             *(f"Block {name} has no results yet and was not read." for name in waiting), ""]
    lines += ["## What the model rests on", "", *FIT.table(["Number", "In use", "Measured, mean of pairs", "Standard error", "Pairs", "What"],
                                                          measure_rows(SC.measures(battles, described, setups, rules)))]
    lines += ["## Error against the battles", "",
              "Error is the RMS of predicted less recorded kill margin, in men at 30 a side. The calculator's slope is fitted without the "
              "pair it predicts; the simulator has nothing to fit. Right side counts battles with a side ahead. The band is the middle 80 percent "
              "of the simulated margins, and should hold that share of the battles. A Brier score of 0.25 is a coin.", ""]
    lines += FIT.table(["Kind", "Pairs", "Battles", "No model", "Calculator", "Simulator", "Simulator less calculator",
                        "Simulator less no model", "Right side, simulator / calculator", "Battles in the band", "Brier"], score_rows(groups))
    lines += ["## Inside the fights", "", "Simulated / recorded, each a mean over the pairs of each results set. The last three are of fights on foot.", ""]
    lines += FIT.table(["Kind", *(groups[0]["process"] if groups else ())],
                       [[g["kind"], *(f"{FIT.num(a, 2)} / {FIT.num(b, 2)}" for a, b in g["process"].values())] for g in groups])
    return lines


def parser() -> argparse.ArgumentParser:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("--pair", action="append", nargs=2, default=[], metavar="TROOP[:MEN]")
    ap.add_argument("--roles", default=None, metavar="DIR", help="the folder with troop_roles/ for a forecast (default: --troop-data)")
    FIT.add_input_arguments(ap)
    ap.add_argument("--runs", type=int, default=None)
    ap.add_argument("--seed", type=int, default=S.Settings.seed)
    return ap


def main(argv=None, provider_factory=None) -> int:
    args = parser().parse_args(argv)
    try:
        recorded = bool(args.battles or args.blocks_root)
        if recorded == bool(args.pair):
            raise FD.InputError("give --pair for a forecast, or --battles or --blocks-root to score the model, not both")
        unread = [flag for flag, value in ((("--roles", args.roles),) if recorded else (("--variant-set", args.variant_set),
                                                                                       ("--exclude-troops", args.exclude_troops))) if value]
        if unread:
            raise FD.InputError(f"{', '.join(unread)}: not read {'with recorded battles, which name their own role folders' if recorded else 'for a forecast'}")
        if args.runs is not None and args.runs < 1:
            raise FD.InputError(f"--runs {args.runs} is under 1")
        lines = judged(args, provider_factory) if recorded else forecast(args, provider_factory)
    except FD.InputError as error:
        print(f"ERROR: {error}")
        return 2
    print("\n".join(lines))
    return 0


if __name__ == "__main__":
    sys.exit(main())
