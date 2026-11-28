"""Write the English rows of the lore greetings into taom_module_strings.xml.

LoreGreetingsService builds each line's key at run time
(taom_loregreet_<speaker>_<listener>, plus _hostile or _first), so
harvest_literal_loc_keys.py cannot see them. This tool reads
Main/_Module/ModuleData/lore_greetings/lore_greetings.json and rewrites the
block between the "Lore greetings" sentinel comments, one row per line, in
the JSON's order. Idempotent. ShippedLoreGreetingsTests fails while the block
and the JSON differ.

Usage:
  python tools/harvest_lore_greeting_strings.py           # dry run: prints what would change
  python tools/harvest_lore_greeting_strings.py --apply   # writes the block
  python tools/harvest_lore_greeting_strings.py --check   # exit 1 when the block is stale

Exit 2: the strings file is not pure CRLF, its block sentinels are broken, or the result does not
parse; nothing is written. Exit 3: a crash.
"""

from __future__ import annotations

import argparse
import json
import sys
import traceback
from pathlib import Path
from xml.etree import ElementTree
from xml.sax.saxutils import escape

REPO_ROOT = Path(__file__).resolve().parents[1]
GREETINGS_JSON = REPO_ROOT / "Main" / "_Module" / "ModuleData" / "lore_greetings" / "lore_greetings.json"
STRINGS_XML = REPO_ROOT / "Main" / "_Module" / "ModuleData" / "taom_module_strings.xml"

KEY_PREFIX = "taom_loregreet_"
SUFFIXES = (("text", ""), ("hostile", "_hostile"), ("first", "_first"))
BLOCK_START = "\t<!-- ===== Lore greetings: written by tools/harvest_lore_greeting_strings.py from lore_greetings.json ===== -->"
BLOCK_END = "\t<!-- ===== END Lore greetings ===== -->"
CLOSE = "</strings>"


def rows(greetings: list[dict]) -> list[str]:
    """One row per line, trimmed as LoreGreetingsConfigProvider trims; a blank line is no line."""
    out = []
    for pair in greetings:
        speaker, listener = (pair.get("speaker") or "").strip(), (pair.get("listener") or "").strip()
        for field, suffix in SUFFIXES:
            line = (pair.get(field) or "").strip()
            if line:
                key = KEY_PREFIX + speaker + "_" + listener + suffix
                text = escape("{=" + key + "}" + line, {'"': "&quot;"})
                out.append(f'\t<string id="{key}" text="{text}" />')
    return out


def rewrite(text: str, block: list[str]) -> str:
    """Replace the one sentinel block, or add it before the closing tag. Raise ValueError on a broken block."""
    starts, ends = text.count(BLOCK_START), text.count(BLOCK_END)
    if (starts, ends) not in ((0, 0), (1, 1)) or (starts and text.find(BLOCK_END) < text.find(BLOCK_START)):
        raise ValueError(f"the block sentinels are broken ({starts} start, {ends} end, or the end comes first): "
                         "repair them by hand")
    new_block = "\r\n".join([BLOCK_START, *block, BLOCK_END])
    if starts:
        start, end = text.find(BLOCK_START), text.find(BLOCK_END)
        return text[:start] + new_block + text[end + len(BLOCK_END):]
    close = text.rfind(CLOSE)
    if close < 0:
        raise ValueError(f"no {CLOSE} closing tag")
    # One blank line stays before the closing tag (CareerEffectLocalizationTests).
    return text[:close] + new_block + "\r\n\r\n" + text[close:]


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--apply", action="store_true", help="write the block")
    mode.add_argument("--check", action="store_true", help="exit 1 when the block is stale")
    args = parser.parse_args()

    greetings = json.loads(GREETINGS_JSON.read_text(encoding="utf-8"))["greetings"]
    raw = STRINGS_XML.read_bytes().decode("utf-8")
    if raw.count("\n") != raw.count("\r\n"):
        print(f"{STRINGS_XML.name} is not pure CRLF: stop", file=sys.stderr)
        return 2
    block = rows(greetings)
    try:
        updated = rewrite(raw, block)
    except ValueError as error:
        print(f"{STRINGS_XML.name}: {error}: stop", file=sys.stderr)
        return 2
    if updated == raw:
        print(f"up to date: {len(block)} rows")
        return 0
    if args.check:
        print(f"stale: run python tools/harvest_lore_greeting_strings.py --apply ({len(block)} rows expected)")
        return 1
    try:
        ElementTree.fromstring(updated.encode("utf-8"))
    except ElementTree.ParseError as error:
        print(f"the rewritten {STRINGS_XML.name} does not parse ({error}): stop", file=sys.stderr)
        return 2
    if not args.apply:
        print(f"dry run: would write {len(block)} rows; pass --apply")
        return 0
    STRINGS_XML.write_bytes(updated.encode("utf-8"))
    print(f"wrote {len(block)} rows -> {STRINGS_XML.name}")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except SystemExit:
        raise
    except Exception:
        traceback.print_exc()
        sys.exit(3)
