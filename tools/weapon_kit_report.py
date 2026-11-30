#!/usr/bin/env python3
"""What every troop opens a battle with and what it carries, per kingdom (#1666). Read-only.

WHY
---
The combat AI picks its weapon in native code, and the only thing TAOM's data decides is the
weapon in hand at spawn: the first main-hand item in the order Item4, Item0, Item1, Item2, Item3
(`Equipment.GetInitialWeaponIndicesToEquip`, `Equipment.cs:623-630`, v1.5.7). The runtime rules
that steer the choice after that (docs/features/weapon-choice.md) act on what a troop carries,
so this report shows, for each kingdom, which troops each rule reaches. The categories go by item
class, so two kits the runtime rule leaves out still count here: a polearm beside a wide-grip
two-handed axe as its only sidearm, and a melee kit that also carries a bow or crossbow in Item1
to Item3 (`WeaponSlots.KindOf`, `WeaponFavorRules.IsDualCarrier`).

WHAT IT PRINTS
--------------
One category per troop, from its battle sets (civilian sets never count, troop-level `<equipment>`
rows laid over every set, as `rebalance_troops.troop_battle_rows` reads them):

    polearm            opens with a polearm, carries no one or two handed weapon
    polearm+sidearm    opens with a polearm, carries a one or two handed weapon too
    melee+polearm      opens with a one or two handed weapon, carries a spare polearm
    melee              opens with a one or two handed weapon, no polearm
    ranged             opens with a bow or crossbow (ranged+polearm when it carries a polearm)
    thrower            opens with a thrown weapon (thrower+polearm likewise)
    no-item0           carries a weapon, but no battle set holds one in Item0
    unarmed            no battle set holds a weapon

"Opens with" is the Item0 class, as `troop_purpose.main_class` reads it (#343): the slot the
maintainer's rule gives the main weapon. It is the engine's spawn weapon whenever Item4 is empty
and Item0 holds a main-hand weapon, which the validator enforces (TROOP_WEAPON_IN_EXTRA_SLOT,
TROOP_ITEM_ZERO_NOT_MAIN).

and these flags:

    DISPUTED_OPENING       the battle sets open with different classes (the class most sets open
                           with is the one reported, as `troop_purpose.main_class` picks it)
    SHIELD_BLOCKS_POLEARM  one set holds a shield and a polearm whose primary usage needs no
                           shield: a shield carrier never draws it (audit_polearm_shield_parity.py)
    SKILL_FAVOURS_OTHER    a melee troop whose best carried melee skill is not its opening class
    ITEM4_WEAPON           a weapon or shield in Item4, which the engine reads before Item0
                           (validate_moduledata.py fails it: TROOP_WEAPON_IN_EXTRA_SLOT)
    NO_ITEM0_WEAPON        a battle set holds a weapon but none in Item0 (category no-item0)

The weapon classes and the usage sets come from the game install. Without it, or when a roster
names a weapon the install does not class (a partial install, an Armory that is missing), the tool
exits 2: it never prints a report it could not read.

USAGE
-----
    python tools/weapon_kit_report.py                       # the table per kingdom
    python tools/weapon_kit_report.py --culture gondor --list
    python tools/weapon_kit_report.py --category melee+polearm --list
    python tools/weapon_kit_report.py --out <file.csv>      # one line per troop
"""
from __future__ import annotations

import argparse
import csv
import glob
import io
import os
import sys
import xml.etree.ElementTree as ET
from collections import Counter
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

import troop_purpose as tp  # noqa: E402

MELEE_SIDE = ("OneHanded", "TwoHanded")
POLEARM = "Polearm"
CARRIED = tp.WEAPON_CLASSES           # melee, launchers, thrown: never Shield or ammunition
CATEGORIES = ("polearm", "polearm+sidearm", "melee+polearm", "melee", "ranged", "ranged+polearm",
              "thrower", "thrower+polearm", "no-item0", "unarmed")
FLAGS = ("DISPUTED_OPENING", "SHIELD_BLOCKS_POLEARM", "SKILL_FAVOURS_OTHER", "ITEM4_WEAPON", "NO_ITEM0_WEAPON")
CSV_HEADER = ("culture", "file", "id", "name", "level", "group", "category", "opens", "carried", "shield",
              "polearm_grip", "skill_favours", "flags")


@dataclass(frozen=True)
class KitRead:
    opens: str | None        # the Item0 weapon class (troop_purpose.main_class), None when no set has one
    carried: tuple           # the weapon classes any battle set holds, in troop_purpose order
    shield: str              # "all", "some" or "none" of the battle sets
    polearm_grip: str        # "one-hand" (usable with a shield), "two-hand", "mixed", "" (no polearm)
    skill_favours: str       # the carried melee class with the highest skill, "" with no melee weapon
    category: str
    flags: tuple


@dataclass(frozen=True)
class Row:
    file: str
    id: str
    name: str
    culture: str
    level: int
    group: str
    kit: KitRead


def read_kit(id_sets, classes, no_shield_ids, skills) -> KitRead:
    """id_sets: one {slot: item id} per battle set. classes: item id -> weapon class.
    no_shield_ids: the melee weapons whose primary usage needs no shield. skills: skill -> value."""
    class_sets = [{s: classes.get(i) for s, i in row.items()} for row in id_sets]
    kit = tp.kit_of(class_sets)
    opens = tp.main_class(kit, skills)
    carried = tuple(c for c in CARRIED if kit.counts.get(c))
    flags = []
    if tp.main_disputed(kit):
        flags.append("DISPUTED_OPENING")

    with_shield = sum(1 for row in class_sets
                      if any(c == "Shield" for s, c in row.items() if s in tp.WEAPON_SLOTS))
    shield = "none" if not with_shield else "all" if with_shield == len(class_sets) else "some"

    grips = set()
    for ids, row in zip(id_sets, class_sets):
        polearms = [ids[s] for s, c in row.items() if s in tp.WEAPON_SLOTS and c == POLEARM]
        grips.update("two-hand" if i in no_shield_ids else "one-hand" for i in polearms)
        holds_shield = any(c == "Shield" for s, c in row.items() if s in tp.WEAPON_SLOTS)
        if holds_shield and any(i in no_shield_ids for i in polearms) and "SHIELD_BLOCKS_POLEARM" not in flags:
            flags.append("SHIELD_BLOCKS_POLEARM")
    grip = "" if not grips else "mixed" if len(grips) > 1 else next(iter(grips))

    melee = [c for c in tp.MELEE if c in carried]
    favours = ""
    if melee:
        best = max(skills.get(c, 0) for c in melee)
        top = [c for c in melee if skills.get(c, 0) == best]
        favours = opens if opens in top else top[0]
    if opens in tp.MELEE and favours and favours != opens:
        flags.append("SKILL_FAVOURS_OTHER")

    if any(classes.get(row.get("Item4")) for row in id_sets):
        flags.append("ITEM4_WEAPON")

    has_polearm = POLEARM in carried
    if opens is None and carried:
        category = "no-item0"
        flags.append("NO_ITEM0_WEAPON")
    elif opens is None:
        category = "unarmed"
    elif opens == POLEARM:
        category = "polearm+sidearm" if any(c in carried for c in MELEE_SIDE) else "polearm"
    elif opens in MELEE_SIDE:
        category = "melee+polearm" if has_polearm else "melee"
    elif opens in tp.LAUNCHERS:
        category = "ranged+polearm" if has_polearm else "ranged"
    else:
        category = "thrower+polearm" if has_polearm else "thrower"
    return KitRead(opens, carried, shield, grip, favours, category, tuple(flags))


def unclassed_ids(id_sets, classes) -> list:
    """The item ids in Item0..Item3 of these battle sets that the class registry does not hold,
    sorted. A weapon slot holds a weapon, a shield or ammunition, and the registry classes all
    three, so an id it lacks means the install (or the Armory in it) was not read."""
    return sorted({item for row in id_sets for slot, item in row.items()
                   if slot in tp.WEAPON_SLOTS and item and item not in classes})


def summarise(rows) -> dict:
    """culture -> {category: troops}."""
    out: dict[str, Counter] = {}
    for row in rows:
        out.setdefault(row.culture, Counter())[row.kit.category] += 1
    return {culture: dict(count) for culture, count in out.items()}


def flag_counts(rows) -> dict:
    return dict(Counter(flag for row in rows for flag in row.kit.flags))


def to_csv(rows) -> str:
    buffer = io.StringIO()
    writer = csv.writer(buffer, lineterminator="\n")
    writer.writerow(CSV_HEADER)
    for r in rows:
        k = r.kit
        writer.writerow([r.culture, r.file, r.id, r.name, r.level, r.group, k.category, k.opens or "",
                         " ".join(k.carried), k.shield, k.polearm_grip, k.skill_favours, " ".join(k.flags)])
    return buffer.getvalue()


# --------------------------------------------------------------------------- the install and the files

def no_shield_weapons(modules: Path, moduledata: Path) -> frozenset:
    """The melee weapons a shield carrier never draws, read as audit_polearm_shield_parity.py reads
    them: the playset of TAOM's SubModule.xml, with the checked tree in place of its installed copy."""
    import audit_polearm_shield_parity as ap
    own_sub = moduledata.parent / "SubModule.xml"
    own = moduledata.parent if own_sub.is_file() else None
    skip_from = own_sub if own is not None else ap.DEFAULT_ROSTERS.parent / "SubModule.xml"
    try:
        skip = ap.incompatible(skip_from) if skip_from.is_file() else frozenset()
        dirs = ap.module_dirs(modules, own, skip, own_sub if own is not None else None)
        descs, templs = ap.descriptions(dirs), ap.templates(dirs)
        if not descs or not templs:
            raise ValueError(f"no weapon descriptions or crafting templates under {modules}")
        crafted, plain, _ = ap.items(dirs)
        pieces = ap.crafting_pieces(dirs)
        flags = ap.usage_flags(modules)
    except ap.GateInputError as exc:
        raise ValueError(str(exc)) from exc
    if not flags:
        raise ValueError(f"no usage flags from Native/ModuleData/item_usage_sets.xml under {modules}: "
                         "every polearm would read as one-hand")
    return frozenset(ap.blocking_melee(crafted, plain, descs, templs, pieces, flags))


def skill_sets(modules: Path, moduledata: Path) -> dict:
    """The SkillSets in engine load order: the vanilla modules under `modules`, then TAOM's own.
    Read from `modules` itself, so a Modules folder of any name works. No vanilla SkillSet is an
    install that was not read (sync_lord_inline_skills.load_skill_sets, require_vanilla)."""
    import sync_lord_inline_skills as sl
    vanilla = []
    for module in sl.VANILLA_MODULES:
        vanilla += sorted(glob.glob(str(modules / module / "ModuleData" / "**" / "*skill_sets*.xml"), recursive=True))
    if not sl.load_skill_sets_from(vanilla):
        raise ValueError(f"the {', '.join(sl.VANILLA_MODULES)} modules under {modules} define no SkillSet")
    own = sorted(glob.glob(str(moduledata / "**" / "*skill_sets*.xml"), recursive=True))
    return sl.load_skill_sets_from(vanilla + own)


def collect(moduledata: Path, modules: Path) -> list:
    import rebalance_troops as rb
    import sync_lord_inline_skills as sl
    import taom_schema as ts
    classes = ts.build_item_class_registry(str(moduledata), str(modules))
    if not classes:
        raise ValueError(f"no weapon-classed item under {modules}")
    blocked = no_shield_weapons(modules, moduledata)
    sets = skill_sets(modules, moduledata)
    files = sorted(glob.glob(str(moduledata / "troops" / "troops_*.xml")))
    files += [str(moduledata / rel) for rel in tp.EXTRA_TROOP_FILES if (moduledata / rel).is_file()]
    rows = []
    unclassed = set()
    for path in files:
        rel = Path(path).relative_to(moduledata).as_posix()
        for npc in ET.parse(path).getroot().iter("NPCCharacter"):
            if (npc.get("is_hero") or "").lower() == "true":
                continue
            id_sets = [row for _, row in rb.troop_battle_rows(npc)[0]]
            unclassed.update(unclassed_ids(id_sets, classes))
            inline = {s.get("id"): int(s.get("value") or 0) for s in npc.iter("skill") if s.get("id")}
            skills = sl.effective_skills(npc.get("skill_template"), inline, sets)
            rows.append(Row(rel, npc.get("id") or "", rb.get_display_name(npc.get("name") or ""),
                            (npc.get("culture") or "").replace("Culture.", "", 1) or "(none)",
                            int(npc.get("level") or 0), npc.get("default_group") or "Infantry",
                            read_kit(id_sets, classes, blocked, skills)))
    if unclassed:
        names = sorted(unclassed)
        raise ValueError(f"{len(names)} weapon-slot item(s) the rosters name have no weapon class under {modules} "
                         f"(first few: {', '.join(names[:6])}). The install, or the Armory in it, was not read in "
                         f"full, so no report is printed")
    return rows


def print_report(rows, listing: bool) -> None:
    table = summarise(rows)
    used = [c for c in CATEGORIES if any(c in counts for counts in table.values())]
    width = max([len(c) for c in table] + [7])
    print(f"{'kingdom':<{width}}  " + "  ".join(f"{c:>15}" for c in used) + f"  {'troops':>6}")
    for culture in sorted(table):
        counts = table[culture]
        print(f"{culture:<{width}}  " + "  ".join(f"{counts.get(c, 0):>15}" for c in used)
              + f"  {sum(counts.values()):>6}")
    total = Counter(r.kit.category for r in rows)
    print(f"{'TOTAL':<{width}}  " + "  ".join(f"{total.get(c, 0):>15}" for c in used) + f"  {len(rows):>6}")
    flags = flag_counts(rows)
    print("\nFlags: " + (", ".join(f"{f} {n}" for f, n in sorted(flags.items())) or "none"))
    grips = Counter(r.kit.polearm_grip for r in rows if r.kit.polearm_grip)
    print("Polearm grip (troops that carry one): "
          + (", ".join(f"{g} {n}" for g, n in sorted(grips.items())) or "none"))
    if listing:
        print()
        for r in sorted(rows, key=lambda r: (r.culture, r.kit.category, r.level, r.id)):
            k = r.kit
            print(f"{r.culture:<{width}}  {k.category:<15}  L{r.level:<3} {r.id:<44} opens {k.opens or '-':<9} "
                  f"carries {'/'.join(k.carried) or '-':<28} shield {k.shield:<4} "
                  f"grip {k.polearm_grip or '-':<8} {' '.join(k.flags)}")


def main() -> int:
    from _gamedir import game_modules
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--game-modules", help="the Modules folder of the game install")
    parser.add_argument("--moduledata", help="the ModuleData folder holding troops/ (default: this checkout)")
    parser.add_argument("--culture", help="only this kingdom (the culture id without 'Culture.')")
    parser.add_argument("--category", choices=CATEGORIES, help="only this category")
    parser.add_argument("--flag", choices=FLAGS, help="only troops that carry this flag")
    parser.add_argument("--list", action="store_true", help="also print one line per troop")
    parser.add_argument("--out", help="write one CSV line per troop to this path")
    args = parser.parse_args()

    repo = Path(__file__).resolve().parent.parent
    moduledata = Path(args.moduledata) if args.moduledata else repo / "Main" / "_Module" / "ModuleData"
    modules = Path(args.game_modules) if args.game_modules else game_modules(
        r"E:\Steam\steamapps\common\Mount & Blade II Bannerlord")
    if modules is None or not Path(modules).is_dir():
        print(f"ERROR: no Bannerlord Modules folder at {modules}; the weapon classes come from the install. "
              f"Pass --game-modules.", file=sys.stderr)
        return 2
    if not (moduledata / "troops").is_dir():
        print(f"ERROR: no troops folder under {moduledata}", file=sys.stderr)
        return 2
    try:
        rows = collect(moduledata, Path(modules))
    except (ValueError, ET.ParseError, OSError) as exc:
        print(f"ERROR: {exc}", file=sys.stderr)
        return 2
    if args.culture:
        rows = [r for r in rows if r.culture == args.culture]
    if args.category:
        rows = [r for r in rows if r.kit.category == args.category]
    if args.flag:
        rows = [r for r in rows if args.flag in r.kit.flags]
    if not rows:
        print("ERROR: no troop matches; an empty report is not a clean one.", file=sys.stderr)
        return 2
    print_report(rows, args.list)
    if args.out:
        Path(args.out).write_text(to_csv(rows), encoding="utf-8", newline="")
        print(f"\nWrote {len(rows)} troops to {args.out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
