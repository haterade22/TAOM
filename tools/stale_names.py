#!/usr/bin/env python3
"""List names that a change removed from the code and that a living document still holds.

A rename or a removal leaves its old name in feature docs, rules, skills and registries, and a search for the new
name cannot find it. This tool reads the diff, so nobody has to remember the old names:

    python tools/stale_names.py                 compare the working tree with the point where the branch left trunk
    python tools/stale_names.py --base <ref>    compare with another commit

It takes each declaration on a removed line (a C# type or member, a Python or PowerShell function, a constant, a
command line flag, an XML id) and each deleted file, keeps the names that no code file holds any more, untracked files
included, and prints each line of a living document that still names one. History stays out: docs/reviews, the changelog
archive, plans, migration notes, the translation backlog, and a line that starts with a date. It cannot see a changed number or a changed
behaviour: grep the old value for those.

Exit codes: 0 no hit (the counts say what was compared), 1 hits, 2 usage or git failed (nothing was compared).
"""

import argparse
import re
import subprocess
import sys
import tempfile
from pathlib import Path

TRUNK = "bannerlord-1.5.x"
CODE = ["Main", "Client", "Dependencies", "CoopCompat", "Native", "TAOM.Tests", "tools", ".claude/hooks", "*.props", "*.targets",
        "*.ps1", ":(exclude)*.md"]
LIVING = ["*.md", ":(exclude)docs/reviews/**", ":(exclude)docs/changelog-archive/**", ":(exclude)CHANGELOG.md",
          ":(exclude)plans/**", ":(exclude)docs/migration/**", ":(exclude)docs/audits/**",
          ":(exclude)docs/localization/translation-backlog.md"]

MODIFIER = (r"(?:public|internal|private|protected|static|sealed|override|virtual|abstract|async|readonly|const|extern|new|partial"
            r"|unsafe)")
CS_TYPE = re.compile(r"\b(?:class|interface|enum|struct|record)\s+(\w+)")
CS_MEMBER = re.compile(r"^\s*(?:\[[^\]]*\]\s*)*(?:" + MODIFIER + r"\s+)+(?:[\w.<>,?\[\]() ]+?\s+)?(\w+)\s*(?:<[\w, ]+>\s*)?"
                       r"(?:\(|\{|=|;|$)")
PY_DEF = re.compile(r"^\s*(?:def|class)\s+(\w+)")
PY_CONST = re.compile(r"^([A-Z][A-Z0-9_]{3,})\s*(?::[^=]+)?=")
PY_FLAG = re.compile(r"add_argument\(\s*[\"'](--[\w-]+)")
PS_FUNCTION = re.compile(r"^\s*function\s+([\w-]+)", re.IGNORECASE)
XML_ID = re.compile(r"\bid=\"([^\"]+)\"")
DATED = re.compile(r"^\s*(?:[-*]\s+|\|\s*)\**20\d\d-\d\d-\d\d")
MINIMUM_LENGTH = 8


class Failed(Exception):
    """git could not answer; nothing was compared."""


def distinctive(name: str) -> bool:
    """Long enough, and not one plain word that prose uses."""
    inner = name.strip("_-")
    return len(inner) >= MINIMUM_LENGTH and bool(re.search(r"[a-z0-9][A-Z]|[_-]", inner))


def declared_names(path: str, line: str) -> set:
    """The names this source line declares, never the names it uses."""
    low = path.lower()
    found = []
    if low.endswith(".cs"):
        found = CS_TYPE.findall(line) or CS_MEMBER.findall(line)
    elif low.endswith(".py"):
        found = PY_DEF.findall(line) + PY_CONST.findall(line) + PY_FLAG.findall(line)
    elif low.endswith(".ps1"):
        found = PS_FUNCTION.findall(line)
    elif low.endswith((".xml", ".xslt")):
        found = XML_ID.findall(line)
    return {name for name in found if distinctive(name)}


def is_history(line: str) -> bool:
    return bool(DATED.match(line))


def git(root, *args, ok=(0,)) -> str:
    proc = subprocess.run(["git", "-c", "core.quotePath=false", *args], cwd=root, capture_output=True)
    if proc.returncode not in ok:
        raise Failed(f"git {' '.join(args[:3])}: {proc.stderr.decode('utf-8', 'replace').strip() or 'failed'}")
    return proc.stdout.decode("utf-8", "replace")


def removed_names(root, base: str) -> set:
    """The names declared on removed lines and the names of deleted files, from base to the working tree."""
    deleted = git(root, "diff", "--no-renames", "--diff-filter=D", "--name-only", base, "--", *CODE)
    names = {path.rsplit("/", 1)[-1] for path in deleted.splitlines()}
    path, in_hunk = "", False
    for line in git(root, "diff", "--no-renames", "--no-color", "--no-ext-diff", "-U0", base, "--", *CODE).split("\n"):
        if line.startswith("diff --git "):
            path, in_hunk = "", False
        elif not in_hunk and line.startswith("--- a/"):
            path = line[6:].rstrip("\t")
        elif line.startswith("@@"):
            in_hunk = True
        elif in_hunk and line.startswith("-"):
            names |= declared_names(path, line[1:])
    return names


def lines_with(root, names, pathspecs) -> list:
    """(path, line number, text) of each line that holds one of the names as text, untracked files included."""
    if not names:
        return []
    with tempfile.NamedTemporaryFile("w", suffix=".txt", encoding="utf-8", newline="\n", delete=False) as handle:
        handle.write("\n".join(sorted(names)) + "\n")
    try:
        out = git(root, "grep", "--untracked", "-I", "-n", "-z", "-F", "-f", handle.name, "--", *pathspecs, ok=(0, 1))
    finally:
        Path(handle.name).unlink()
    split = (row.split("\0", 2) for row in out.split("\n"))
    return [(parts[0], int(parts[1]), parts[2]) for parts in split if len(parts) == 3]


def names_in(rows, names) -> dict:
    """Each row with the names it holds as whole words; a row without one is left out."""
    plain = {name for name in names if re.fullmatch(r"\w+", name)}
    special = {name: re.compile(r"(?<![\w-])" + re.escape(name) + r"(?![\w-])") for name in names - plain}
    result = {}
    for row in rows:
        hits = plain & set(re.findall(r"\w+", row[2]))
        hits |= {name for name, pattern in special.items() if pattern.search(row[2])}
        if hits:
            result[row] = hits
    return result


def files_on_disk(root) -> set:
    listed = git(root, "ls-files", "--cached", "--others", "--exclude-standard").splitlines()
    return {path.rsplit("/", 1)[-1] for path in listed if (Path(root) / path).exists()}


def count(number: int, noun: str) -> str:
    return f"{number} {noun}{'' if number == 1 else 's'}"


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--base", help=f"the commit to compare with (default: where HEAD left {TRUNK})")
    args = parser.parse_args(argv)
    try:
        root = git(None, "rev-parse", "--show-toplevel").strip()
        base = args.base or git(root, "merge-base", "HEAD", TRUNK).strip()
        git(root, "rev-parse", "--verify", base + "^{commit}")
        removed = removed_names(root, base)
        alive = set().union(*names_in(lines_with(root, removed, CODE), removed).values())
        gone = removed - alive - files_on_disk(root)
        hits = names_in(lines_with(root, gone, LIVING), gone)
    except Failed as ex:
        print(f"stale_names: NOT CHECKED (base {args.base or TRUNK}): {ex}", file=sys.stderr)
        return 2
    live = sorted(row for row in hits if not is_history(row[2]))
    for row in live:
        print(f"{row[0]}:{row[1]}: {', '.join(sorted(hits[row]))}")
    print(f"stale_names: {count(len(removed), 'removed declaration')}, {len(gone)} gone from the code, "
          f"{count(len(live), 'line')} in living documents, {count(len(hits) - len(live), 'dated line')} left out")
    return 1 if live else 0


if __name__ == "__main__":
    sys.exit(main())
