#!/usr/bin/env python3
"""Hold the dwarven war chariot's rows in the LIVE LOTRLOME_Armory: four items and their English names, in two units.

    python tools/apply_dwarf_chariot_armory.py            # dry run: prints what would change, writes nothing
    python tools/apply_dwarf_chariot_armory.py --check    # exit 1 when the Armory differs from this file
    python tools/apply_dwarf_chariot_armory.py --apply    # Modding Kit and game CLOSED
    python tools/apply_dwarf_chariot_armory.py --remove   # take out exactly the rows this file writes

The Armory is unversioned, so a reinstall loses these rows while troops_erebor.xml still names the items. This file
is their record (docs/features/chariot.md "Dwarven war chariot"), and --check is the gate.

  1. ModuleData/LOTRLOME_items/LOTRAOM_horses.xml: each unit's block of items. The Horse row of unit 1 takes the
     values of taom_chariot_a except speed 70 and maneuver 20 (75 and 25 there): the rams are slower and turn wider
     (the maintainer, 2026-12-01). It has no skeleton_scale: the engine applies a scale by bone index of
     horse_skeleton, and on horse_skeleton_chariot those indices are the rig root and bones of one animal only.
  2. ModuleData/Languages/loc_LOTRAOM_horses.xml (the root English file only): one row per item.

The two units are separate (the tuple UNITS): each has its own block, rows, meshes, materials, anchors and state.
  - Unit 1, the war chariot: taom_ram_chariot_a, taom_chariot_armour_dwarf and taom_chariot_armour_dwarf_b. Its items
    go after the item taom_chariot_armour_imperial, its rows after the row of taom_chariot_a.
  - Unit 2, the lord's car: taom_chariot_armour_dwarf_d. Its item goes directly after taom_chariot_armour_dwarf_b, its
    row directly after that item's row. Unit 1 is not changed by it: the unit 1 block reads "present" with or without it.
    Because its anchor is a unit 1 row, unit 2 goes in only with unit 1 or after it: on an Armory without unit 1, and
    with unit 1's packages missing, --apply reports ANCHOR and writes nothing.

An item row that names a mesh with no cooked package can hang the game at load. So a unit's rows go in, and count as
right, only while each of its meshes has its package <mesh>_geo.tpac with a RuntimeDataCache entry and each of its
materials its <material>_mtl.tpac (a material package has no cache entry). When unit 1 is in, one unit's packages do
not gate the other: --apply writes the unit whose packages are all there, prints the PACKAGE lines of the other, and
exits 1. An item row whose packages are gone is a PROBLEM even when its name row is gone too. The file
name must be exact: dwarf_war_chariot_b_geo.tpac holds the bytes "dwarf_war_chariot" too. The Modding Kit writes
those packages from AssetSources/creature/chariot. --check is red while a unit is absent.

Byte-faithful: BOM and line endings kept, every changed file parsed before anything is written, a write-once backup
with a non-.xml suffix (.bak-dwarfchariot-<YYYYMMDD-HHMMSS>). A block that is in the file with other bytes than this
file's is DRIFT: --check fails, and --apply and --remove refuse, because a person changed it, or this file changed
after the apply, and someone must decide which. --remove
takes out only this file's bytes, so an edit made after the apply stays. Rows that are in a file two times are DRIFT
too. Exit 1 on drift, a missing anchor, a missing or doubled package or rows partly present; exit 2 when the Armory
is not there or the game or the Kit runs; exit 3 when an input cannot be read (the codes of tools/data_gates.py).
--game-dir points the script at a synthetic tree (tools/tests/test_apply_dwarf_chariot_armory.py).
"""
import argparse
import datetime as dt
import os
import re
import sys
import xml.etree.ElementTree as ET
from typing import NamedTuple
from xml.sax.saxutils import escape

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from _gamedir import ensure_exists, game_dir, game_or_kit_running  # noqa: E402
from apply_animalia_armory import nl_of, read, write  # noqa: E402
from check_rdc_entries import package_guid  # noqa: E402

_DEFAULT_GAME_DIR = r"E:\Steam\steamapps\common\Mount & Blade II Bannerlord"
BACKUP_PREFIX = ".bak-dwarfchariot-"
ITEM_ANCHOR = "taom_chariot_armour_imperial"
LOC_ANCHOR = "taom_chariot_a"
ITEM_NAMES = {
    "taom_ram_chariot_a": "Dwarven War Chariot",
    "taom_chariot_armour_dwarf": "[Erebor] War Chariot Plating",
    "taom_chariot_armour_dwarf_b": "[Erebor] War Chariot Steel Plating",
}
MESHES = ("dwarf_chariot_rams", "dwarf_war_chariot", "dwarf_war_chariot_b")
MATERIALS = ("m_eb_ram_a1", "dwarf_war_chariot_iron", "dwarf_war_chariot_wood", "m_eb_ram_barding_a1",
             "m_eb_ram_barding_a2")

ITEMS_BLOCK = '''    <!-- Dwarven war chariot. Two war rams (the Horse item) pull an iron-plated cart; the cart and the rams' harness
         are one HorseHarness mesh. Both meshes are on horse_skeleton_chariot and use Monster.chariot, as the
         Wainrider chariot above; the Horse row takes its values except speed 70 and maneuver 20 (75 and 25 there),
         so the rams are slower and turn wider (the maintainer, 2026-12-01). family_type 4 is the chariot's. The
         rams carry no mane mesh, so mane_cover_type is inert. Sources: AssetSources/creature/chariot. -->
    <Item
        id="taom_ram_chariot_a"
        name="{=taom_ram_chariot_a}Dwarven War Chariot"
        mesh="dwarf_chariot_rams"
        subtype="horse"
        item_category="war_horse"
        weight="370"
        difficulty="120"
        is_merchandise="false"
        Type="Horse">
        <ItemComponent>
            <Horse
                monster="Monster.chariot"
                maneuver="20"
                speed="70"
                charge_damage="80"
                body_length="100"
                is_mountable="true" />
        </ItemComponent>
        <Flags Civilian="true" />
    </Item>
    <Item
        id="taom_chariot_armour_dwarf"
        name="{=taom_chariot_armour_dwarf}[Erebor] War Chariot Plating"
        mesh="dwarf_war_chariot"
        culture="Culture.erebor"
        weight="50"
        is_merchandise="false"
        appearance="0.65"
        Type="HorseHarness">
        <ItemComponent>
            <Armor
                body_armor="50"
                mane_cover_type="all"
                family_type="4"
                material_type="Plate" />
        </ItemComponent>
        <Flags Civilian="true" UseTeamColor="true" />
    </Item>
    <!-- Dwarven war chariot b: the same ram team and barding as above, with a steel cart built on the ram barding's
         own two materials (plate courses with the gold band, pointed tile fields). The cloth takes the team colour. -->
    <Item
        id="taom_chariot_armour_dwarf_b"
        name="{=taom_chariot_armour_dwarf_b}[Erebor] War Chariot Steel Plating"
        mesh="dwarf_war_chariot_b"
        culture="Culture.erebor"
        weight="50"
        is_merchandise="false"
        appearance="0.65"
        Type="HorseHarness">
        <ItemComponent>
            <Armor
                body_armor="54"
                mane_cover_type="all"
                family_type="4"
                material_type="Plate" />
        </ItemComponent>
        <Flags Civilian="true" UseTeamColor="true" />
    </Item>'''

LORD_ITEM_NAMES = {"taom_chariot_armour_dwarf_d": "[Erebor] Lord's War Chariot Plating"}
LORD_MESHES = ("dwarf_war_chariot_d",)
LORD_MATERIALS = ("dwarf_ram_armour_d", "dwarf_war_chariot_d_base", "dwarf_war_chariot_d_front",
                  "dwarf_war_chariot_d_harness")
LORD_ITEMS_BLOCK = '''    <!-- Dwarven war chariot d, the lord's car: cart d with the gilt shield front, the blue scale ram barding with its
         crinet lames on both rams, the collar and reins. One mesh on horse_skeleton_chariot. Values equal to chariot b. -->
    <Item
        id="taom_chariot_armour_dwarf_d"
        name="{=taom_chariot_armour_dwarf_d}[Erebor] Lord's War Chariot Plating"
        mesh="dwarf_war_chariot_d"
        culture="Culture.erebor"
        weight="50"
        is_merchandise="false"
        appearance="0.65"
        Type="HorseHarness">
        <ItemComponent>
            <Armor
                body_armor="54"
                mane_cover_type="all"
                family_type="4"
                material_type="Plate" />
        </ItemComponent>
        <Flags Civilian="true" UseTeamColor="true" />
    </Item>'''


class Unit(NamedTuple):
    """One independent set of rows: its items block, loc rows, packages, anchors and the tag its report lines carry."""
    label: str
    tag: str
    block: str
    names: dict
    meshes: tuple
    materials: tuple
    item_anchor: str
    loc_anchor: str


UNITS = (
    Unit("war chariot", "", ITEMS_BLOCK, ITEM_NAMES, MESHES, MATERIALS, ITEM_ANCHOR, LOC_ANCHOR),
    Unit("lord's car", " (lord's car)", LORD_ITEMS_BLOCK, LORD_ITEM_NAMES, LORD_MESHES, LORD_MATERIALS,
         "taom_chariot_armour_dwarf_b", "taom_chariot_armour_dwarf_b"),
)


def backup_suffix():
    return BACKUP_PREFIX + dt.datetime.now().strftime("%Y%m%d-%H%M%S")


def resolve_paths(root):
    armory = os.path.join(str(root), "Modules", "LOTRLOME_Armory")
    return {
        "armory": armory,
        "horses": os.path.join(armory, "ModuleData", "LOTRLOME_items", "LOTRAOM_horses.xml"),
        "loc": os.path.join(armory, "ModuleData", "Languages", "loc_LOTRAOM_horses.xml"),
        "assets": os.path.join(armory, "Assets"),
        "cache": os.path.join(armory, "RuntimeDataCache"),
    }


def _masked(text):
    """The text with every comment blanked and every offset kept: a commented-out row is not installed."""
    return re.sub(r"<!--.*?-->", lambda m: " " * len(m.group(0)), text, flags=re.S)


def _state(text, unit, block, what, problems):
    """'present' when the block is there one time, byte for byte, and each id one time; 'absent' when none of its
    ids is; else a problem and None. The ids are read from the parsed document, so a row written with other
    quotes or spacing counts, and a document that does not parse is a problem whatever it holds."""
    try:
        root = ET.fromstring(text.lstrip("﻿"))
    except ET.ParseError as exc:
        problems.append("PARSE FAILED: %s: %s" % (what, exc))
        return None
    names = unit.names
    ids = [e.get("id") for e in root.iter() if e.get("id") in names]
    present = [i for i in names if i in ids]
    if text.count(block) == 1 and len(ids) == len(names) == len(present):
        return "present"
    if not present:
        return "absent"
    if len(ids) > len(present):
        problems.append("DRIFT: %s: a dwarf chariot id of the %s is in the file more than one time; "
                        "a person pasted it and must decide" % (what, unit.label))
    elif len(present) == len(names):
        problems.append("DRIFT: %s: the %d %s rows are there but differ from this file's; "
                        "a person changed them, or this file's rows changed after they were applied "
                        "(git log -p tools/apply_dwarf_chariot_armory.py); decide which" % (what, len(names), unit.label))
    else:
        problems.append("%s: the %s rows are partly present: %s" % (what, unit.label, present))
    return None


def _count(n, noun):
    return "%d %s%s" % (n, noun, "" if n == 1 else "s")


def plan_items(text, unit, remove, add, report, problems):
    """Returns (the text after this unit, the unit's state in it or None). add is False while the unit's packages
    are missing: an absent unit is then left out."""
    what = "LOTRAOM_horses.xml"
    nl = nl_of(text)
    block = nl + unit.block.replace("\n", nl)
    state = _state(text, unit, block, what, problems)
    if state is None:
        return text, None
    n = _count(len(unit.names), "item")
    if remove:
        if state == "present":
            report.append("%s%s: remove %s" % (what, unit.tag, n))
            return text.replace(block, "", 1), state
        report.append("%s%s: already absent" % (what, unit.tag))
        return text, state
    if state == "present":
        report.append("%s%s: already present" % (what, unit.tag))
        return text, state
    if not add:
        report.append("%s%s: absent, not added: its packages are missing" % (what, unit.tag))
        return text, state
    live = _masked(text)
    marks = [m.start() for m in re.finditer(re.escape('id="%s"' % unit.item_anchor), live)]
    end = live.find("</Item>", marks[0]) if len(marks) == 1 else -1
    # the next <Item ...> element, not <ItemComponent>: a self-closing anchor would end at another item's </Item>
    following = re.compile(r"<Item[\s/>]").search(live, marks[0]) if len(marks) == 1 else None
    nxt = following.start() if following else -1
    if end < 0 or (0 <= nxt < end):
        problems.append("ANCHOR: %s has no single item %s that closes with </Item>" % (what, unit.item_anchor))
        return text, state
    end += len("</Item>")
    report.append("%s%s: add %s" % (what, unit.tag, n))
    return text[:end] + block + text[end:], state


def plan_loc(text, unit, remove, add, report, problems):
    """As plan_items, for the unit's English rows."""
    what = "loc_LOTRAOM_horses.xml"
    nl = nl_of(text)
    rows = "".join('    <string id="%s" text="%s"/>%s' % (i, escape(n, {'"': "&quot;"}), nl) for i, n in unit.names.items())
    state = _state(text, unit, rows, what, problems)
    if state is None:
        return text, None
    n = _count(len(unit.names), "row")
    if remove:
        if state == "present":
            report.append("%s%s: remove %s" % (what, unit.tag, n))
            return text.replace(rows, "", 1), state
        report.append("%s%s: already absent" % (what, unit.tag))
        return text, state
    if state == "present":
        report.append("%s%s: already present" % (what, unit.tag))
        return text, state
    if not add:
        report.append("%s%s: absent, not added: its packages are missing" % (what, unit.tag))
        return text, state
    found = list(re.finditer(r'[ \t]*<string id="%s"[^>]*/>\r?\n' % re.escape(unit.loc_anchor), _masked(text)))
    if len(found) != 1:
        problems.append("ANCHOR: %s has no single %s row outside a comment" % (what, unit.loc_anchor))
        return text, state
    report.append("%s%s: add %s" % (what, unit.tag, n))
    return text[:found[0].end()] + rows + text[found[0].end():], state


def missing_packages(assets, cache, unit):
    """One line per package the unit's items need and the Armory lacks. The file name is matched whole, without case."""
    by_name = {}
    for folder, _dirs, files in os.walk(assets):
        for name in files:
            if name.lower().endswith(".tpac"):
                by_name.setdefault(name.lower(), []).append(os.path.join(folder, name))
    cached = {n.lower() for n in os.listdir(cache)} if os.path.isdir(cache) else set()
    lines = []
    for names, tail, needs_cache in ((unit.meshes, "_geo.tpac", True), (unit.materials, "_mtl.tpac", False)):
        for name in names:
            found = by_name.get(name + tail, [])
            if not found:
                lines.append("PACKAGE: no %s%s under the Armory's Assets (import it in the Modding Kit)" % (name, tail))
                continue
            if len(found) > 1:
                lines.append("PACKAGE: %s%s is under the Armory's Assets twice: %s" % (name, tail, ", ".join(sorted(found))))
                continue
            guid = package_guid(found[0])              # "" when the file has no package header
            with open(found[0], "rb") as fh:
                data = fh.read()
            if not guid:
                lines.append("PACKAGE: %s%s is not a package (no TPAC header)" % (name, tail))
            elif name.encode("ascii") not in data.lower():
                lines.append("PACKAGE: %s%s does not hold the name %s" % (name, tail, name))
            elif needs_cache and guid + ".rdc" not in cached:
                lines.append("PACKAGE: %s%s has no RuntimeDataCache entry (the Modding Kit writes it)" % (name, tail))
    return lines


def main(argv=None):
    try:
        return _main(argv)
    except (OSError, UnicodeDecodeError, ValueError) as exc:    # an unreadable input is a crash, not a finding
        print("CRASH: %s: %s" % (type(exc).__name__, exc))
        return 3


def _main(argv):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    mode = ap.add_mutually_exclusive_group()
    mode.add_argument("--apply", action="store_true", help="write the rows (Modding Kit and game closed)")
    mode.add_argument("--remove", action="store_true", help="take out exactly the rows this file writes")
    mode.add_argument("--check", action="store_true", help="exit 1 when the Armory differs from this file")
    ap.add_argument("--game-dir", default=None, help="Bannerlord install root (default: $BANNERLORD_GAME_DIR or the desktop path)")
    args = ap.parse_args(argv)
    if args.game_dir is not None and not args.game_dir.strip():
        print("ERROR: --game-dir is empty; pass the Bannerlord install root or leave --game-dir out")
        return 2
    if (args.apply or args.remove) and game_or_kit_running():
        print("REFUSED: Bannerlord or the Modding Kit is running; close it and re-run")
        return 2
    paths = resolve_paths(args.game_dir or game_dir(_DEFAULT_GAME_DIR))
    for key in ("armory", "horses", "loc"):
        ensure_exists(paths[key], "the Armory's %s" % key)

    report, problems, package_lines, held, changed = [], [], [], [], []
    originals = {key: read(paths[key]) for key in ("horses", "loc")}
    texts = dict(originals)
    for unit in UNITS:                  # each unit on the text the units before it left, so a later anchor can be a new row
        lines = [] if args.remove else missing_packages(paths["assets"], paths["cache"], unit)
        texts["horses"], item_state = plan_items(texts["horses"], unit, args.remove, not lines, report, problems)
        texts["loc"], loc_state = plan_loc(texts["loc"], unit, args.remove, not lines, report, problems)
        package_lines.extend(lines)
        if lines:
            held.append((unit, item_state == "present"))    # the item row alone names the mesh: the load hazard
    changed = [(paths[key], texts[key]) for key in ("horses", "loc") if texts[key] != originals[key]]

    suffix = backup_suffix()
    for path, text in changed:  # parse every document before writing any
        try:
            write(path, text, apply=False, suffix=suffix)
        except ET.ParseError as exc:
            problems.append("PARSE FAILED: %s: %s" % (os.path.basename(path), exc))
    for line in report + problems + package_lines:
        print(line)
    if problems:
        print("refusing to write: no drift, every anchor found, every file must parse")
        return 1
    names = ", ".join(os.path.basename(p) for p, _ in changed)
    if args.check and changed:
        print("CHECK FAILED: %d file(s) differ from this file (%s); run --apply with the Kit and the game closed" % (len(changed), names))
    elif changed and (args.apply or args.remove):
        for path, text in changed:
            write(path, text, apply=True, suffix=suffix)
        print("%s %d file(s): %s (backups: *%s)" % ("APPLIED" if args.apply else "REMOVED", len(changed), names, suffix))
    elif changed:
        print("dry run: %d file(s) would change (%s), all parse; nothing written (--apply to write, Kit and game closed)"
              % (len(changed), names))
    elif not held:
        print("nothing to write: the Armory holds this file's rows" if not args.remove else "nothing to write: the rows are absent")
    for unit, installed in held:
        if installed:
            print("PROBLEM: the %s rows are in the Armory but its packages are missing (the PACKAGE lines above)" % unit.label)
        else:
            print("NOT WRITTEN: the %s rows were not written: its packages are missing (the PACKAGE lines above)" % unit.label)
    if held or (args.check and changed):
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
