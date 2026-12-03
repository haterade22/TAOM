#!/usr/bin/env python3
"""Fits the duel calculator's constants to real battles (#1678, step 1) and reports what the battles can and cannot say.

Reads the duel runner's result files (tools/run_troop_duels.py), each with the role folder it was fought under, predicts
every battle with the calculator (tools/troop_duel.py), fits the constants that a record ratio reads directly, holds pairs
back to test the fit, and writes a report and a proposed constants file. It changes no default: a person copies a value
into troop_duel_constants.py after review.

Usage:
    python tools/troop_duel_fit.py --battles [NAME:]RESULTS.jsonl=ROLEDIR [--battles ...] [--blocks-root DIR] --out DIR

    --battles       one results file and the folder its battles were fought under (it holds troop_roles/troop_roles.json
                    and troop_roles_generated.json). There is no default role data.
    --blocks-root   every DIR/<block>/results.jsonl with DIR/<block>/moduledata as its role folder. A block is refused when
                    its load_check.txt does not say clean, when it holds a SUSPECT.txt, or when data.sha256 does not match.
    --out           required; never inside this checkout. Writes fit_report.md, fit_report.json, proposed_constants.json
                    and units.csv.
    --holdout-set   a set that is never fitted, only scored (repeatable).
    --bootstrap     rounds of the stage B outcome bootstrap only; it no longer controls stage A, whose interval is a t
                    interval over the pair estimates (at least 20).
    --min-pairs     pairs that must inform a constant before a verdict may rest on it (default 10; only raised).
    --variant-set   a set whose records' meta is the checkout's role data by design (a variant fought under changed role
                    data); its meta mismatch is reported, not refused. Any other set whose meta differs from its own role
                    folder is refused. (repeatable)

Exit codes: 0 report written and a constant moved; 3 report written, no constant moved; 2 input error, nothing written
(a bad number such as --bootstrap under 20, --folds under 2 or --min-pairs under the pair floor of 10 included); 1 internal
error. Doc: docs/features/troop-duel-calculator.md, "Fitting the constants to battles".
"""
from __future__ import annotations

import argparse
import csv
import json
import os
import subprocess
import sys
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import melee_catalogue as mc  # noqa: E402
import rebalance_troops as rb  # noqa: E402
import troop_duel_constants as C  # noqa: E402
import troop_duel_engine as E  # noqa: E402
import troop_duel_fit_data as FD  # noqa: E402
import troop_duel_fit_model as FM  # noqa: E402
import troop_duel_fit_solve as S  # noqa: E402

REPO = Path(__file__).resolve().parent.parent
MODULEDATA_DIR = REPO / "Main" / "_Module" / "ModuleData"
REPORT_MD, REPORT_JSON, PROPOSED_JSON, UNITS_CSV = "fit_report.md", "fit_report.json", "proposed_constants.json", "units.csv"


def num(value, places: int = 3) -> str:
    if value is None:
        return "none"
    if isinstance(value, bool):
        return "yes" if value else "no"
    if isinstance(value, float):
        return f"{value:.{places}f}"
    if isinstance(value, (list, tuple)):
        return "(" + ", ".join(num(v, places) for v in value) + ")"
    return str(value)


def table(header, rows) -> list:
    lines = ["| " + " | ".join(header) + " |", "|" + "---|" * len(header)]
    return lines + ["| " + " | ".join(str(cell) for cell in row) + " |" for row in rows] + [""]


def shown(interval, row=None) -> str:
    """An interval with its method and what it rests on: n pairs, their SD, the degrees of freedom and the range of the pair
    estimates. Nominal two-sided 90 percent; the coverage at the real mix is UNVERIFIED."""
    if not interval:
        return "none"
    text = f"{num(interval)} (t interval, nominal 90 percent"
    if row and row.get("pair_estimates"):
        values = list(row["pair_estimates"].values())
        text += (f"; n {row['n_pairs']}, sd {num(row['pair_sd'])}, df {row['df']}, pair estimates {num(min(values))} to "
                 f"{num(max(values))}")
    return text + ")"


def eligibility(row: dict) -> str:
    return " [descriptive, not decision-eligible]" if row.get("fitted") is not None and row.get("decision_eligible") is False else ""


def able_text(report: dict) -> str:
    """Which constants the gates can move at all on this input, and why the others did not: the verdict of each."""
    able = report.get("able_to_move", {})
    reasons = "; ".join(f"{name}: {v['verdict']}" for name, v in able.items())
    terms = "; ".join(f"{name}: {row['verdict']}" for name, row in report.get("new_terms", {}).items())
    names = [name for name, v in able.items() if v["able"]]
    head = ("No constant proposed; no existing constant had sufficient eligible data to move." if not names else
            f"No constant moved; {', '.join(names)} had enough pairs and a gate did not pass it.")
    return f"{head} Reasons, one per constant that could move: {reasons}. Terms, never moved into the calculator: {terms}."


def first_line(report: dict) -> str:
    moved = report["moved"]
    if not moved:
        return able_text(report)
    return f"{len(moved)} constant(s) moved: " + ", ".join(f"{name} to {num(value)}" for name, value in sorted(moved.items())) + "."


def render(report: dict) -> str:
    """The report as plain text a person can read. No em or en dash."""
    counts, out = report["counts"], ["# Duel calculator fit", "", first_line(report), ""]
    out += ["## What was read", ""]
    out += table(["Set", "Records", "Ok used", "Skipped", "Same key twice", "Excluded troops", "Meta check", "Role data", "Held out",
                  "May still be running", "Pace"],
                 [[s["name"], s["records"], s["ok_used"], ", ".join(f"{k} {v}" for k, v in sorted(s["skipped"].items())) or "0",
                   s["duplicates"], s["excluded"], f"{s['meta_equal']} of {s['meta_sides']} sides equal"
                   + ("" if s["meta_equal"] == s["meta_sides"] else ": role data not proven by meta"), s["roledir"],
                   "yes" if s["name"] in report["held_out_sets"] else "no",
                   "yes: its file was written to in the last 30 minutes" if s.get("may_be_running") else "no", "; ".join(s.get("pace", []))]
                  for s in report["sets"]])
    out += [f"Battles used: {counts['battles']} ({counts['battles_fitted']} fitted), in {counts['units']} units of "
            f"{counts['pairs']} distinct troop pairs ({counts['pairs_fitted']} fitted). A unit is one pair under one results set "
            "and one pair of counts, its repeats averaged.", "",
            "Role data is read per set, from the set's own folder. Troops, items and the install are one tree for every set "
            "(--troop-data and --game-modules): the tool does not check that they equal the tree the battles were fought on.", ""]
    for block in report.get("blocks_waiting", []):
        out += [f"Block {block} has no results file yet and was not read.", ""]
    out += table(["Kind of matchup", "Pairs", "Units", "Battles", "At the limit"],
                 [[k, v["pairs"], v["units"], v["battles"], v["limit_battles"]] for k, v in counts["by_kind"].items()])
    if counts["sides_left_out"]:
        out += ["Sides left out of a direct measure, with the reason:", ""]
        out += [f"- {reason}: {n}" for reason, n in counts["sides_left_out"].items()] + [""]
    out += ["## Constants", "",
            "Fitted is the mean over pairs of one estimate a pair (every pair weighs the same); a value under the pair floor "
            "is descriptive and not decision-eligible. Proposed is the default unless the verdict is MOVED. The interval is "
            f"the mean plus or minus t(0.95, n - 1) x sd / sqrt(n) over the n informing pairs ({S.INTERVAL_NOTE}).", ""]
    out += table(["Constant", "Default", "Fitted", "Interval", "Proposed", "Informing", "Verdict", "Reason"],
                 [[r["name"], num(r["default"]), num(r["fitted"]) + eligibility(r), shown(r["interval"], r), num(r["proposed"]),
                   f"{r['informing']} {r.get('informing_unit', '')}".strip() if r["informing"] else "0", r["verdict"], r["reason"]]
                  for r in report["constants"]])
    weighed = [report["new_terms"]["PARRY_SHARE"]] + [r for r in report["constants"] if r.get("pair_estimates")]
    for r in weighed:
        if r["fitted"] is None:
            continue
        line = f"- {r['name']}: mean of {r['n_pairs']} pair estimates {num(r['fitted'])}"
        if r.get("Q") is not None:
            line += (f"; heterogeneity Q {num(r['Q'], 1)} on {r['df_Q']} df, p_Q {num(r['p_Q'], 4)}, I2 {num(r['I2'], 2)}")
        spread = r.get("by_victim_troop")
        if spread:
            line += f"; the pooled share by victim troop runs {num(spread['min'])} to {num(spread['max'])} over {spread['troops']} " \
                    f"troops (SD {num(spread['sd'])})"
        out += [line + "."]
    out += [""]
    out += ["## Terms the calculator has no constant for", ""]
    parry, shield = report["new_terms"]["PARRY_SHARE"], report["new_terms"]["SHIELD_BLOCK_SHARE"]
    out += [f"- PARRY_SHARE (the share of melee blows blocked by a man with no shield; the calculator has 0): fitted "
            f"{num(parry['fitted'])}{eligibility(parry)}, interval {shown(parry['interval'], parry)}, {parry['informing']} pairs, "
            f"verdict {parry['verdict']} "
            f"({parry['reason']}).",
            f"- SHIELD_BLOCK_SHARE read beside it: fitted {num(shield['fitted'])}{eligibility(shield)}, interval "
            f"{shown(shield['interval'], shield)}, "
            f"{shield['informing']} pairs, verdict {shield['verdict']}. It is every blocked blow on a man with a shield in "
            "hand, parries included (whether the game's blocked flag covers a parry is not verified). The pair of values holds "
            "only in a calculator with a parry term.",
            "- The shield in hand rule (best_strike puts the shield away for a two-hander) is a stand-in too: see the blocked "
            "share by victim class below.", ""]
    shares = report["diagnostics"].get("blocked_share_by_victim_class", {})
    if shares:
        out += table(["Victim class", "Cells", "Pairs", "Victim troops", "Blocked share, pooled", "Model twin at defaults",
                      "Model shield in hand"],
                     [[k, v["cells"], v["pairs"], v["victim_troops"], num(v["pooled_blocked_share"]), num(v.get("model_twin_at_defaults")),
                       num(v.get("model_shield_in_hand_share"))] for k, v in shares.items()])
    out += ["## Direct measures: error before and after", "",
            "RMS error of the measure in its own unit (a share, or a natural log for damage and hits per shot). Out of fold: "
            "each cell predicted by a fit that never saw its pair.", ""]
    for name, m in report["measures"].items():
        out += [f"### {name} ({m['constant']}; {m['scale']} scale; hold-out: {m['hold_out_rule'] or 'none'})", "",
                f"Noise of one battle: {num(m['noise']['one_battle_sd'])} from {m['noise']['source']}. Distinct twin values on the "
                f"grid: {m['profile']['distinct_twin_values']}.", ""]
        out += table(["Kind", "Cells", "Pairs", "Battles", "Of them at the limit", "Default", "Fitted, in sample",
                      "Fitted, out of fold", "Default, same held-out cells", "Default in noise SDs", "Fitted, in sample, in noise SDs",
                      "Note"],
                     [[r["kind"], r["cells"], r["pairs"], r["battles"], r.get("limit_battles", 0), num(r["default"]),
                       num(r["fitted_in_sample"]), num(r["fitted_out_of_fold"]), num(r["default_on_the_same_held_out_cells"]),
                       num(r["default_in_noise_sds"], 1), num(r.get("fitted_in_noise_sds"), 1), r["note"]] for r in m["errors"]])
        if m["by_set"]:
            out += ["Mean residual by results set (a set that stands off zero means a data mismatch, not a constant): "
                    + "; ".join(f"{r['set']} {num(r['mean_residual'])} (se {num(r['standard_error'])}, {r['cells']} cells)"
                                for r in m["by_set"]) + ".", ""]
    b = report["outcome"]
    out += ["## Outcome: does the calculator call battles better", "", b["verdict_line"], "",
            "Kill margin in men at 30 a side, pair mean in one set. No model predicts a margin of 0. Before uses the default "
            "constants, after the moved ones; each arm has its own slope, so the table shows what the constants add. Held out: "
            "slope and constants fitted without the pair. The headline covers foot melee and shooter pairs with equal counts "
            "and at least one decided battle.", ""]
    for name, arm in b["arms"].items():
        slopes = "; ".join(f"{family} {num(s['slope'])}" + (" (shared)" if s["shared_with_pooled"] and family != "pooled" else "")
                           for family, s in arm["slopes"].items())
        out += [f"- Arm {name}: constants {arm['constants'] or 'the defaults'}; slopes: {slopes}."]
    out += [f"- Count exponent: {b['count_exponent']['verdict']}.",
            f"- Noise of one battle's kill share margin: {num(b['noise']['one_battle_sd'])} from {b['noise']['source']}.", ""]
    if "shield share as read, no parry" in b["arms"]:
        out += ["The arm with the shield share as read is not a proposal: the calculator has no parry term, so this arm gives "
                "shields their read share and men without a shield no block at all. It distorts shield against no shield.", ""]
    arm_names = ["no model"] + list(b["arms"])

    def outcome_rows(rows):
        body = []
        for r in rows:
            cells = [r["kind"], r["pairs"], r["battles"], r.get("decided_battles", ""), num(r.get("noise_floor_men"), 1)]
            for where in ("in_sample", "held_out"):
                cells.append(" / ".join(num((r["arms"].get(arm, {}).get(where) or {}).get("rmse_men"), 1) for arm in arm_names))
            cells.append(" / ".join(num((r["arms"].get(arm, {}).get("held_out") or r["arms"].get(arm, {}).get("in_sample") or {})
                                        .get("median_abs_men"), 1) for arm in arm_names))
            diff = r.get("after_minus_before_held_out") or {}
            cells.append(f"{num(diff.get('interval_men'), 1)} {diff.get('word', '')}".strip() if diff else "none")
            nomodel = r.get("no_model_minus_before_held_out") or {}
            cells.append(f"{num(nomodel.get('interval_men'), 1)} {nomodel.get('word', '')}".strip() if nomodel else "none")
            sign = r.get("sign_agreement_on_clear_pairs")
            cells.append("; ".join(f"{arm} {sign[arm]['agree']} of {sign[arm]['battles']}" for arm in b["arms"]) if sign else "none")
            cells.append(r["note"])
            body.append(cells)
        return body
    header = ["Kind", "Pairs", "Battles", "Decided battles", "Noise floor", "RMSE in sample: " + " / ".join(arm_names),
              "RMSE held out: " + " / ".join(arm_names), "Median abs error: " + " / ".join(arm_names),
              "After minus before, held out (men)", "No model minus before, held out (men)",
              "Sign on clear pairs, decided battles", "Note"]
    out += table(header, outcome_rows(b["rows"]))
    if b["other_rows"]:
        out += ["Rows outside the headline:", ""] + table(header, outcome_rows(b["other_rows"]))
    d = report["diagnostics"]
    out += ["## Diagnostics (no constant moved on these)", ""]
    dmg = d.get("damage_per_landed_blow")
    if dmg:
        at = dmg["at_default"]
        out += [f"- Damage per landed blow, {dmg['cells']} cells of {dmg['pairs']} pairs: log(observed over model) at the default "
                f"has mean {num(at['uncut_mean_log'])} and SD {num(at['uncut_sd_log'])} with the full blow, mean "
                f"{num(at['cut_mean_log'])} and SD {num(at['cut_sd_log'])} with the killing blow cut at the health left. The grid "
                f"value of PROGRESS_EFFECT with the least squared error is {num(dmg['grid_minimum_uncut'])} uncut and "
                f"{num(dmg['grid_minimum_cut'])} cut. {dmg['note']}. Victim health differs from the model in "
                f"{dmg['victim_health_differs_from_the_model']} cells."]
    for key, label in (("hits_per_shot_capped_cone", "Hits per shot, cone no wider than a man"),
                       ("hits_per_shot_wide_cone", "Hits per shot, cone wider than a man")):
        if key in d:
            row = d[key]
            out += [f"- {label}: {row['cells']} cells of {row['pairs']} pairs, observed median {num(row['observed_median'])}, model "
                    f"range {row['model_range_m']} m"
                    + (f", implied aim share median {num(row['implied_aim_share_median'])} (range "
                       f"{num(row['implied_aim_share_range'])})" if "implied_aim_share_median" in row else "") + "."]
    for kind, row in d.get("animal_share_by_attacker", {}).items():
        out += [f"- The animal's share of blows from {kind} attackers: {num(row['pooled_share'])} ({row['cells']} cells, "
                f"{row['pairs']} pairs)."]
    for name, row in d.get("rates", {}).items():
        out += [f"- {name}: observed {num(row['observed_mean'])} over {row['sides']} sides, the model's stroke and pause give "
                f"{num(row['model_mean_per_second'])} a second ({row['note']})."]
    for name, row in d.get("gap_at_the_charge_m", {}).items():
        out += [f"- Gap at the charge in set {name}: mean {num(row['mean'], 1)} m ({num(row['min'], 1)} to {num(row['max'], 1)}, "
                f"{row['battles']} battles); the model opens fire at {num(d['engage_range_m_of_the_model'], 1)} m."]
    out += ["", "## What this report cannot say", "",
            "- It fits no constant on who won. A constant with no record ratio of its own keeps its default, with the missing "
            "record field named in its row.",
            "- The battles are the duel drill: both sides held, then a charge, 30 men a side on one scene. A value read here "
            "describes that drill.",
            "- Pairs share troops, so a split by pair leaks a troop's own error between folds.",
            f"- {S.COVERAGE} A MOVED verdict is a proposal to check, not a result. The intervals of the outcome table are "
            "percentile intervals of the stage B bootstrap and their coverage was not measured.",
            "- The parry share and the shield share are means over the pairs read, not identified constants. The "
            "heterogeneity gate (Cochran Q and I2 over the pair estimates) refuses every affirmative verdict when the pairs "
            "disagree; its power is low at these sizes, so a pass does not show that one constant describes the cells. The "
            "table shows the error in blow weighted RMS, while the fit weights every pair the same.",
            "- The kill margin map is one slope a family. It holds everything between a duel and a battle that the calculator "
            "does not model: how many men strike at once, the rout, whole blows.",
            "- Riders and machines are scored as a diagnostic only.", ""]
    return "\n".join(out)


def calculator_head() -> dict:
    """The checkout's HEAD and whether the calculator's files differ from it (git, read only)."""
    try:
        head = subprocess.run(["git", "rev-parse", "HEAD"], cwd=REPO, capture_output=True, text=True, timeout=30).stdout.strip()
        dirty = subprocess.run(["git", "status", "--porcelain", "--", "tools"], cwd=REPO, capture_output=True, text=True,
                               timeout=30).stdout
        changed = sorted(line[3:].strip() for line in dirty.splitlines() if "troop_duel" in line)
        return {"head": head, "uncommitted_calculator_files": changed}
    except (OSError, subprocess.SubprocessError):
        return {"head": "", "uncommitted_calculator_files": []}


def proposed(report: dict, args_settings: dict) -> dict:
    keys = ("name", "default", "proposed", "fitted", "interval", "verdict", "reason", "informing")
    return {"constants": [{k: row.get(k) for k in keys} for row in report["constants"]],
            "new_terms": {name: {k: row.get(k) for k in keys} for name, row in report["new_terms"].items()},
            "moved": report["moved"],
            "inputs": {"sets": [{"name": s["name"], "results": s["results"], "roledir": s["roledir"], "ok_used": s["ok_used"],
                                 "sha256": s["hashes"], "held_out": s["name"] in report["held_out_sets"]}
                                for s in report["sets"]],
                       "calculator": report["calculator"], "settings": args_settings},
            "note": "A proposal for review. The tool never edits troop_duel_constants.py."}


def write_outputs(out_dir: Path, report: dict) -> None:
    out_dir.mkdir(parents=True, exist_ok=True)
    units = report.pop("units")
    clean = S.rounded(report)
    (out_dir / REPORT_JSON).write_bytes((json.dumps(clean, indent=1, sort_keys=True) + "\n").encode("utf-8"))
    (out_dir / REPORT_MD).write_bytes(render(clean).encode("utf-8"))
    (out_dir / PROPOSED_JSON).write_bytes((json.dumps(proposed(clean, clean["settings"]), indent=1, sort_keys=True) + "\n")
                                          .encode("utf-8"))
    columns = []
    for row in units:
        columns += [k for k in row if k not in columns]
    with open(out_dir / UNITS_CSV, "w", encoding="utf-8", newline="") as handle:
        writer = csv.DictWriter(handle, fieldnames=columns)
        writer.writeheader()
        for row in units:
            writer.writerow(S.rounded(row))


def inside(path: Path, folder: Path) -> bool:
    try:
        path.resolve().relative_to(folder.resolve())
        return True
    except ValueError:
        return False


def excluded_troops(args) -> set:
    return {t for part in args.exclude_troops for t in part.split(",") if t}


def collect(args, held_sets=()) -> tuple:
    sets, waiting = [FD.parse_battles(text) for text in args.battles], []
    for root in args.blocks_root:
        found, late = FD.block_sets(root)
        sets += found
        waiting += late
    if not sets:
        raise FD.InputError("no results file: give --battles RESULTS.jsonl=ROLEDIR or a --blocks-root with a finished block")
    names = [s.name for s in sets]
    for name in sorted(set(names)):
        if names.count(name) > 1:
            raise FD.InputError(f"two results sets are named {name}: give one a NAME: prefix")
    for flag, chosen in (("--holdout-set", held_sets), ("--variant-set", args.variant_set)):
        for name in chosen:
            if name not in names:
                raise FD.InputError(f"{flag} {name} is not a set that was read ({', '.join(names)})")
    return sets, waiting


def provider_of(args, folders: dict, ids: dict, provider_factory=None):
    """The fighters of each results set (role folders and troop ids by set), or an InputError for a missing install or an unknown troop."""
    if provider_factory is None:
        if not os.path.isdir(args.game_modules):
            raise FD.InputError(f"Bannerlord Modules folder not found: {args.game_modules} (weapons, armour and horses are read "
                                f"from the install)")
        try:
            provider = FM.GameProvider(args.troop_data, args.game_modules, E.MODES[args.mode], folders, ids)
        except mc.CatalogueError as error:
            raise FD.InputError(f"the crafted weapons of {args.game_modules} could not be read: {error}") from error
    else:
        provider = provider_factory(folders, ids)
    for name in sorted(ids):
        missing = provider.missing(name, ids[name])
        if missing:
            raise FD.InputError(f"set {name}: unknown troop {', '.join(missing)} (not in the troop data or not in the role folder)")
    return provider


def read_inputs(args, provider_factory=None, held_sets=()) -> tuple:
    """([Battle], [SetSummary], [block with no results yet], provider) of the input arguments, or an InputError: nothing here may read
    as data when it is not. provider_factory(role folders by set, troop ids by set) replaces the game data in tests."""
    sets, waiting = collect(args, held_sets)
    exclude = excluded_troops(args)
    battles, summaries = [], []
    for rs in sets:
        got, summary = FD.read_set(rs, exclude)
        battles += got
        summaries.append(summary)
    for index, summary in enumerate(summaries):
        for other in summaries[:index]:
            if summary.hashes["results"] == other.hashes["results"]:
                raise FD.InputError(f"sets {other.name} and {summary.name} are the same results file (sha256 "
                                    f"{summary.hashes['results'][:12]}): its battles would count twice")
    if not battles:
        raise FD.InputError("no unit is left after the filters: every ok record names an excluded troop")
    ids = {}
    for b in battles:
        ids.setdefault(b.set, set()).update((b.a, b.b))
    provider = provider_of(args, {rs.name: rs.roledir for rs in sets if rs.name in ids}, ids, provider_factory)
    for summary in summaries:
        FD.meta_check([b for b in battles if b.set == summary.name], summary,
                      lambda troop, culture, name=summary.name: provider.meta(name, troop, culture))
        if summary.meta_equal != summary.meta_sides and summary.name not in args.variant_set:
            first = summary.meta_differences[0] if summary.meta_differences else {}
            raise FD.InputError(f"set {summary.name}: {summary.meta_sides - summary.meta_equal} of {summary.meta_sides} sides do "
                                f"not match their record's meta under the role folder {summary.roledir} (first: "
                                f"{first.get('troop', '?')} {', '.join(first.get('fields', []))}). It is the wrong role folder, or a "
                                f"variant set: name a variant set with --variant-set {summary.name}")
    return battles, summaries, waiting, provider


def run(args, provider_factory=None) -> tuple:
    """(report, exit code)."""
    battles, summaries, waiting, provider = read_inputs(args, provider_factory, args.holdout_set)
    settings = S.Settings(min_pairs=args.min_pairs, folds=args.folds, seed=args.seed, bootstrap=args.bootstrap)
    report = S.fit(battles, provider, E.MODES[args.mode], settings, args.holdout_set)
    report["sets"] = [vars(s) for s in summaries]
    report["blocks_waiting"] = waiting
    report["excluded_troops"] = sorted(excluded_troops(args))
    report["mode"] = args.mode
    report["calculator"] = calculator_head()
    report["first_line"] = first_line(report)
    return report, 0 if report["moved"] else 3


def add_input_arguments(ap: argparse.ArgumentParser) -> None:
    """What read_inputs reads: the battles, their role folders and the trees of troops, items and the install."""
    ap.add_argument("--battles", action="append", default=[], metavar="[NAME:]RESULTS.jsonl=ROLEDIR")
    ap.add_argument("--blocks-root", action="append", default=[], metavar="DIR")
    ap.add_argument("--variant-set", action="append", default=[], metavar="NAME")
    ap.add_argument("--exclude-troops", action="append", default=[], metavar="ID[,ID...]")
    ap.add_argument("--troop-data", default=str(MODULEDATA_DIR), help="the ModuleData tree of troops, items and combat data")
    ap.add_argument("--game-modules", default=rb.DEFAULT_GAME_MODULES)
    ap.add_argument("--mode", choices=sorted(E.MODES), default="custom")


def parser() -> argparse.ArgumentParser:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    add_input_arguments(ap)
    ap.add_argument("--out", default=None, help="required: the folder the four files are written to")
    ap.add_argument("--folds", type=int, default=S.Settings.folds)
    ap.add_argument("--seed", type=int, default=S.Settings.seed)
    ap.add_argument("--bootstrap", type=int, default=S.Settings.bootstrap,
                    help="rounds of the stage B outcome bootstrap (after minus before, no model minus before); it no longer "
                         "controls stage A, whose interval is a t interval over pair estimates")
    ap.add_argument("--min-pairs", type=int, default=S.Settings.min_pairs,
                    help="pairs that must inform a constant before a verdict may rest on it; never lower than the default")
    ap.add_argument("--holdout-set", action="append", default=[], metavar="NAME")
    return ap


def check_numbers(args) -> None:
    if args.bootstrap < S.MIN_BOOTSTRAP:
        raise FD.InputError(f"--bootstrap {args.bootstrap} is under {S.MIN_BOOTSTRAP}: the stage B intervals need rounds")
    if args.folds < 2:
        raise FD.InputError(f"--folds {args.folds} is under 2: a hold-out needs a fold left out and a fold to fit")
    if args.min_pairs < S.Settings.min_pairs:
        raise FD.InputError(f"--min-pairs {args.min_pairs} is under the pair floor of {S.Settings.min_pairs}: the floor is a gate, "
                            f"and the command line may only raise it")


def main(argv=None, provider_factory=None) -> int:
    args = parser().parse_args(argv)
    try:
        check_numbers(args)
        if not args.out:
            raise FD.InputError("--out is required: the fit writes nothing by default")
        out_dir = Path(args.out)
        if inside(out_dir, REPO):
            raise FD.InputError(f"--out {out_dir} is inside the checkout {REPO}: the fit writes nothing into the repo")
        if out_dir.exists() and not out_dir.is_dir():
            raise FD.InputError(f"--out {out_dir} is a file: give a folder, which the fit creates when it is missing")
        report, code = run(args, provider_factory)
    except FD.InputError as error:
        print(f"ERROR: {error}")
        return 2
    except S.InternalError as error:
        print(f"INTERNAL ERROR: {error}")
        return 1
    finally:
        leaked = FM.leaked()
        if leaked:
            for name, value, _ in C.ASSUMPTIONS:
                setattr(C, name, value)
    if leaked:
        print(f"INTERNAL ERROR: constants not restored: {leaked}")
        return 1
    print(report["first_line"])
    for row in [report["new_terms"]["PARRY_SHARE"]] + report["constants"]:
        if row.get("fitted") is not None:
            print(f"  {row['name']}: default {num(row['default'])}, fitted {num(row['fitted'])}, interval {shown(row['interval'], row)}, "
                  f"{row['verdict']}")
    print(report["outcome"]["verdict_line"])
    write_outputs(out_dir, report)
    for name in (REPORT_MD, REPORT_JSON, PROPOSED_JSON, UNITS_CSV):
        print(f"wrote {out_dir / name}")
    return code


if __name__ == "__main__":
    sys.exit(main())
