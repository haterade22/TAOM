#!/usr/bin/env python3
"""Generate the fort value table the siege AI reads (docs/features/target-ladder.md).

WHAT IT WRITES
Main/_Module/ModuleData/configs/fort_values.json, one row per town and castle that a kingdom holds at the start:

    "town_EW1": {"home": "empire_w", "tier": "crown", "production": 1.0}

  home        the kingdom that holds the fort at the start: only that realm retakes it, and only for it the tier counts
  tier        crown, key or standard, from tools/sim/siege_ai/fort_tiers.json
  production  the goods of its villages against the median of its realm (settlement_values.py, production index)

The sources are the live TAOM_Map, the item prices and culture feats, so the table goes stale when a village changes
its type, its hearth or its fort. The clan, culture and item files of TAOM come from this checkout, the tree the table
ships with, never from the installed TAOM module. The table is sorted and has no date, so equal sources give equal
bytes.

RUN
    python tools/generate_fort_values.py            # dry run: what would change
    python tools/generate_fort_values.py --apply    # write the table, also over a table that does not parse
    python tools/generate_fort_values.py --check    # exit 1 when a home or tier differs, or a production index by more
                                                    # than 0.05, or the table does not parse; exit 2 without the live map
                                                    # or with a gap in the village or item data
"""
import argparse
import json
import math
import os
import sys

TOOLS = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(TOOLS, "sim", "siege_ai"))
import settlement_values as sv  # noqa: E402

OUT = os.path.join(sv.MODULE_DATA, "configs", "fort_values.json")
PRODUCTION_TOLERANCE = 0.05
GENERATED_BY = "tools/generate_fort_values.py --apply (do not edit by hand)"


def build_table(rows):
    return {r["id"]: {"home": r["kingdom"], "tier": r["tier"], "production": round(r["econ_index"], 2)}
            for r in sorted(rows, key=lambda r: r["id"])}


def render(table):
    rows = ",\n".join(f"    {json.dumps(k)}: {json.dumps(v)}" for k, v in table.items())
    return f'{{\n  "generatedBy": {json.dumps(GENERATED_BY)},\n  "forts": {{\n{rows}\n  }}\n}}\n'


def drift(old, new):
    lines = [f"{k}: not in the live map any more" for k in old if k not in new]
    for k, row in new.items():
        if k not in old:
            lines.append(f"{k}: new in the live map")
            continue
        changed = [f"{field} {old[k].get(field)} -> {row[field]}" for field in ("home", "tier") if old[k].get(field) != row[field]]
        if not abs(old[k].get("production", 0.0) - row["production"]) <= PRODUCTION_TOLERANCE + 1e-9:
            changed.append(f"production {old[k].get('production')} -> {row['production']}")
        if changed:
            lines.append(f"{k}: " + ", ".join(changed))
    return lines


def shown(path):
    try:
        return os.path.relpath(path, sv.REPO)
    except ValueError:
        return path


def read_table(path):
    """The forts of the table at path, or ({}, message) when it cannot be read."""
    if not os.path.exists(path):
        return {}, None
    unreadable = ({}, f"{os.path.basename(path)} is unreadable, run --apply")
    try:
        with open(path, encoding="utf-8-sig") as f:
            forts = json.load(f)["forts"]
    except (ValueError, KeyError, TypeError, OSError):
        return unreadable
    if not isinstance(forts, dict):
        return unreadable
    for row in forts.values():
        if not isinstance(row, dict):
            return unreadable
        production = row.get("production", 0.0)
        if isinstance(production, bool) or not isinstance(production, (int, float)) or not math.isfinite(production):
            return unreadable
    return forts, None


def main(argv=None):
    ap = argparse.ArgumentParser(description="Generate the fort value table the siege AI reads.")
    mode = ap.add_mutually_exclusive_group()
    mode.add_argument("--apply", action="store_true", help="write the table")
    mode.add_argument("--check", action="store_true", help="exit 1 when the committed table is stale")
    args = ap.parse_args(argv)
    missing = sv.missing_live_data()
    if missing:
        print("ERROR: not on this machine: " + "; ".join(missing), file=sys.stderr)
        return 2
    ctx = sv.load_context(feat_mode="today")
    gaps = sv.data_gaps(ctx["forts"], ctx["prods"], ctx["items"])
    if gaps:
        print("ERROR: the data has gaps, so goods would count as zero: " + "; ".join(gaps), file=sys.stderr)
        return 2
    table = build_table(sv.analyse(ctx)["rows"])
    shipped, problem = read_table(OUT)
    if problem:
        print(problem)
    lines = drift(shipped, table)
    for line in lines[:20]:
        print(line)
    print(f"{len(table)} forts, {len(lines)} differ from {shown(OUT)}")
    if args.apply:
        with open(OUT, "w", encoding="utf-8", newline="\n") as f:
            f.write(render(table))
        print("written")
        return 0
    return 1 if args.check and (lines or problem) else 0


if __name__ == "__main__":
    sys.exit(main())
