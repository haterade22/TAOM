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
"""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path
from xml.etree import ElementTree
from xml.sax.saxutils import quoteattr

REPO_ROOT = Path(__file__).resolve().parents[1]
GREETINGS_JSON = REPO_ROOT / "Main" / "_Module" / "ModuleData" / "lore_greetings" / "lore_greetings.json"
STRINGS_XML = REPO_ROOT / "Main" / "_Module" / "ModuleData" / "taom_module_strings.xml"

KEY_PREFIX = "taom_loregreet_"
SUFFIXES = (("text", ""), ("hostile", "_hostile"), ("first", "_first"))
BLOCK_START = "\t<!-- ===== Lore greetings: written by tools/harvest_lore_greeting_strings.py from lore_greetings.json ===== -->"
BLOCK_END = "\t<!-- ===== END Lore greetings ===== -->"
CLOSE = "</strings>"


def rows(greetings: list[dict]) -> list[str]:
    out = []
    for pair in greetings:
        for field, suffix in SUFFIXES:
            line = pair.get(field)
            if line:
                key = KEY_PREFIX + pair["speaker"] + "_" + pair["listener"] + suffix
                out.append(f'\t<string id="{key}" text={quoteattr("{=" + key + "}" + line)} />')
    return out


def rewrite(text: str, block: list[str]) -> str:
    new_block = "\r\n".join([BLOCK_START, *block, BLOCK_END])
    start, end = text.find(BLOCK_START), text.find(BLOCK_END)
    if start >= 0 and end > start:
        return text[:start] + new_block + text[end + len(BLOCK_END):]
    close = text.rindex(CLOSE)
    return text[:close] + new_block + "\r\n" + text[close:]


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
    updated = rewrite(raw, block)
    if updated == raw:
        print(f"up to date: {len(block)} rows")
        return 0
    if args.check:
        print(f"stale: run python tools/harvest_lore_greeting_strings.py --apply ({len(block)} rows expected)")
        return 1
    try:
        ElementTree.fromstring(updated.lstrip("﻿").encode("utf-8"))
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
    sys.exit(main())
