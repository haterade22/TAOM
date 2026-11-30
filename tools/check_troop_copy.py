#!/usr/bin/env python3
"""The files that name a donor troop by id and do not name its copy.

A troop made by copying another troop's block carries what the block holds and nothing that other
files hold about the donor by id: its party weight, its special resource cost, a validator's
allow-list, an exemption in a test. No validator reads those tables, so the copy weighs 1.0 and
costs nothing with every gate green. This happened to two Ironpass chariot troops (2026-11-24) and
to the Gundabad mountain troll (#1649, 2026-11-28).

Run it before a copied troop goes to review, and decide each file it lists: add the copy's row, or
leave it out on purpose.

    python tools/check_troop_copy.py hill_troll gundabad_mountain_troll

Read: the data files (.xml, .xslt, .json) under Main/_Module except Languages and bin, the tools
(.py, .json, .toml) and the tests (.cs). An id is matched as a whole token, so fow_hill_troll and
hill_troll_a are not hill_troll. Read-only.

When the donor's troop id is also the name of its race (hill_troll), the files that key on the
race are listed too: a row with Race or race= needs no twin, a row with id= or troop= does.

Exit 0: every file that names the donor names the copy too. Exit 1: at least one does not (each is
printed with its line numbers). Exit 2: no file names the donor (a typo in its id), or the two ids
are the same.
"""
import argparse
import re
import sys
from dataclasses import dataclass
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
SCOPES = (
    ("Main/_Module", (".xml", ".xslt", ".json")),
    ("tools", (".py", ".json", ".toml")),
    ("TAOM.Tests", (".cs",)),
)
SKIPPED_DIRS = {"Languages", "bin", "obj", "__pycache__"}


@dataclass(frozen=True)
class Gap:
    path: Path
    lines: list


def _token(troop_id):
    return re.compile(r"(?<![A-Za-z0-9_])" + re.escape(troop_id) + r"(?![A-Za-z0-9_])")


def _files(root):
    for folder, suffixes in SCOPES:
        base = Path(root) / folder
        if not base.is_dir():
            continue
        for path in sorted(base.rglob("*")):
            if path.suffix.lower() in suffixes and path.is_file() and not SKIPPED_DIRS & set(path.relative_to(base).parts):
                yield path


def scan(root, donor, copy):
    """(gaps, the number of files that name the donor). A gap names the donor and not the copy."""
    donor_re, copy_re = _token(donor), _token(copy)
    gaps, named = [], 0
    for path in _files(root):
        # A file that is not UTF-8 is still read, so a donor row in it is reported rather than lost.
        text = path.read_bytes().decode("utf-8", errors="replace")
        if donor not in text:   # the token can only match where the id appears: the plain test is ten times faster
            continue
        lines = [n for n, line in enumerate(text.splitlines(), 1) if donor in line and donor_re.search(line)]
        if not lines:
            continue
        named += 1
        if not (copy in text and copy_re.search(text)):
            gaps.append(Gap(path, lines))
    return gaps, named


def find_gaps(root, donor, copy):
    return scan(root, donor, copy)[0]


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("donor", help="the id of the troop the block was copied from")
    ap.add_argument("copy", help="the id of the new troop")
    ap.add_argument("--root", default=str(ROOT), help="the checkout to read (default: this one)")
    args = ap.parse_args(argv)
    if args.donor == args.copy:
        print("ERROR: the donor and the copy are the same id.")
        return 2
    root = Path(args.root)
    gaps, named = scan(root, args.donor, args.copy)
    if not named:
        print(f"ERROR: no file names {args.donor}. Check the id: a typo must not read as no gap.")
        return 2
    print(f"{named} file(s) name {args.donor}; {len(gaps)} of them do not name {args.copy}.")
    for gap in gaps:
        rel = gap.path.relative_to(root).as_posix()
        print(f"  {rel}:{','.join(str(n) for n in gap.lines[:8])}{' ...' if len(gap.lines) > 8 else ''}")
    if gaps:
        print("Decide each file: add the copy's row, or leave it out on purpose and say why in the review.")
    return 1 if gaps else 0


if __name__ == "__main__":
    sys.exit(main())
