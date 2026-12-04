#!/usr/bin/env python3
"""Troop roles (#1649): each troop's weight and function, read from its kit.

A role is a weight (light, medium, heavy, extra_heavy, colossal) and a function (line, shock, spear,
skirmisher, berserker, bowman, crossbowman, melee_cavalry, shock_cavalry, horse_archer, support,
beast, machinery, beast_rider, outrider, mounted_skirmisher, pike, shieldbearer, dual_wielder,
hybrid_archer, longbowman, charioteer). A function may have variants (#1691): small trait rows that some troops of it
get in addition, by a rule of classifier.variants; the generated row names them. Shared variants (#1720) are the same for a
troop of any function but the beast, by a rule of classifier.everyFunctionVariants (the veterans of tier 7 and 9). The game reads the roles from
Main/_Module/ModuleData/troop_roles/troop_roles_generated.json, which this tool writes. The hand-kept
file beside it, troop_roles.json, holds the weight limits, the overrides (berserker and the seven
hand-assigned functions cannot be read from a kit) and the trait tables; this tool never writes that file.

The kit is read as the skill table reads it (rebalance_troops.troop_battle_rows, troop_purpose):
battle sets only, troop-level <equipment> rows laid over every set.

  function  mounted: a launcher troop is a horse_archer, a polearm in Item0 is shock_cavalry,
            every other rider is melee_cavalry.
            on foot: a launcher troop is a bowman or crossbowman, a thrown weapon in Item0 is a
            skirmisher, a polearm is spear, a two-hander is shock, a one-hander is line with a
            shield in half its battle sets or more and shock without.
  weight    head + body + arm + leg armour of the Head, Body, Leg, Gloves and Cape items, the mean
            over the battle sets, against the usual armour of the troop's engine tier
            (classifier.armourByTier): heavy from heavyFrom times it, light under lightBelow times it.

A character of a race under classifier.raceRoles (a troll), or one whose mount is an item under
classifier.mountRoles (the mumak, the war elephant, the wargs, wolves, spiders, rams, elks, the chariots),
takes the role that row names; a mount's role wins over a race's, and one such mount in any battle set
fixes the troop. A row that names a weight fixes the whole role and its kit is not read. A mountRoles
row may name a function and no weight (the chariots and every creature mount): the character takes that
function and the weight its kit gives, in troops/ or outside it, and a character with no weapon (the
riderless brood spiders) needs an override that names its weight and function. These are read from every
character file under ModuleData, not only troops/. A character of the files under ROLELESS_FILES (the
Fords of War roster and the tournament equipment sets) takes no role from a mount row that has no weight, and
that row is not counted as ridden by it: the dry run and --check print a NOTE line for each file with the
count and the ids. The weighted race and mount rows (the Fords of War trolls, the mumak and elephant riders)
still give those characters their roles. A NOTE is not a problem. A race under classifier.racesWithoutRole
(none today) gets no role and takes its rules from its race row. A race row alone (orcs in daylight) adds
traits to the troops of that race, and they keep their roles.

An override that names beast_rider, machinery or charioteer is a problem unless the character's mount row gives that
function, and one that names beast is a problem unless a race or a mount row fixes the character's role (a
creature) or the same override names a weight (a deliberate, whole role, as for a man made a beast by hand). The seven hand-assigned functions (pike, shieldbearer, dual_wielder, hybrid_archer, longbowman,
outrider, mounted_skirmisher) each pass a sanity rule on the kit; the four that never shoot
refuse a launcher in every battle set.

A culture row's "specialties" member (#1670) is checked here too, also with no game install: specialtyTiers
names only uncommon, rare, legendary and unique, each with a factor from 1 to 3; each role name is a function, a weight or
"assassin" and not a hero function, each tier a key of specialtyTiers that loads, a bandit culture carries its
parent's whole row (note keys aside), and each specialty reaches a troop of the culture or its pair (for
"assassin", a troop on the assassins list). The "assassins" block (#1670 slice 2) is a trait row, an optional
rangedTraits row and a list of troop ids: every id has a generated role, none is named twice, and none is of a
race under classifier.raceRoles. The classifier's race and mount rows are checked with no game install too. A
culture's conditional row with a "functions" filter is matched by exact function in the game, so a row that names
a function must also name each function specialised from it (FUNCTION_SOURCES) that a troop of the culture or its
pair has: a troop moved to longbowman leaves a row that names only bowman, and nothing in the game shows it. The
variants (#1691) are checked too, also with no game install: classifier.variants and the functions' variants
members name the same variants, each rule is legal, each variant reaches a troop, and a generated row names only
variants its function has. The "uniqueTroops" block (#1716) is a table of culture ids to lists of troop ids: the unique tier
loads in specialtyTiers, each id is a troop of the culture that keys it, has a generated role and is named once. A problem is exit 1.

Usage:
    python tools/troop_roles.py                    # dry run: counts and problems
    python tools/troop_roles.py --report gundabad  # each troop of one troop file, with its armour
    python tools/troop_roles.py --apply            # write troop_roles_generated.json
    python tools/troop_roles.py --check            # exit 1 when the generated file is stale
"""
import argparse
import glob
import hashlib
import json
import os
import sys
import traceback
import xml.etree.ElementTree as ET
from collections import Counter
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import ranged_ladder as rl  # noqa: E402
import rebalance_troops as rb  # noqa: E402
import taom_schema as ts  # noqa: E402
import troop_purpose as tp  # noqa: E402

MODULEDATA_DIR = Path(__file__).resolve().parent.parent / "Main" / "_Module" / "ModuleData"
ROLES_DIR = "troop_roles"
HAND_FILE = "troop_roles.json"
GENERATED_FILE = "troop_roles_generated.json"

WEIGHTS = ("light", "medium", "heavy", "extra_heavy", "colossal")
FUNCTIONS = ("line", "shock", "spear", "skirmisher", "berserker", "bowman", "crossbowman",
             "melee_cavalry", "shock_cavalry", "horse_archer", "support", "beast", "machinery",
             "beast_rider", "outrider", "mounted_skirmisher", "pike", "shieldbearer",
             "dual_wielder", "hybrid_archer", "longbowman", "charioteer")
# The seven functions the maintainer gives a troop by hand (#1671): a kit never reads them, so an override names
# them and build_roles holds each to the sanity rule of its function (_hand_role_problem). beast_rider is not here:
# a mount row gives it.
FOOT_ROLES = ("pike", "shieldbearer", "dual_wielder", "hybrid_archer", "longbowman")
RIDER_ROLES = ("outrider", "mounted_skirmisher")
# The functions a kit gives the troops of each specialised function (#1671), from the worksheet of 2026-12-01: where a
# troop of that function was before the maintainer moved it. conditional_filter_problems holds a culture's conditional
# filter to it. dual_wielder has no source.
FUNCTION_SOURCES = {"pike": ("spear",), "shieldbearer": ("line", "spear"),
                    "longbowman": ("bowman",), "hybrid_archer": ("bowman", "crossbowman"),
                    "outrider": ("shock_cavalry", "melee_cavalry"),
                    "mounted_skirmisher": ("shock_cavalry", "melee_cavalry")}
# Heroes take these in the game (the general of a side, and every other hero). No kit gives
# them and no override may name them.
HERO_FUNCTIONS = ("commander", "captain")
# The assassin mark (#1670 slice 2): a third role name a culture's specialties may name, which is
# neither a function nor a weight; the troops that carry it are listed in the "assassins" block.
ASSASSIN = "assassin"
# Functions that never receive shared variants from classifier.everyFunctionVariants / everyFunction.variants.
SHARED_VARIANT_EXCLUDED = ("beast",)
ASSASSINS = "assassins"
ASSASSIN_MEMBERS = ("traits", "rangedTraits", "troops")
# The tiers the game's SpecialtyConfigReader.ReadTiers loads, and the range of a factor it accepts.
TIER_NAMES = ("uncommon", "rare", "legendary", "unique")
# The unique tier (#1716): a culture names it in specialties, and the uniqueTroops block lists single troops that take it.
UNIQUE = "unique"
UNIQUE_TROOPS = "uniqueTroops"
TIER_FACTOR_RANGE = (1.0, 3.0)
ARMOUR_SLOTS = ("Head", "Body", "Leg", "Gloves", "Cape")
MOUNTED_GROUPS = ("Cavalry", "HorseArcher")
# The four hand roles that never shoot (#1671): a kit with a launcher in every battle set is a shooter to the game. shieldbearer stays here: the
# #1673 carry-over (a shield troop may carry a ranged weapon) is left to a troop that needs it, and none does (#1691).
NON_SHOOTING_ROLES = ("pike", "shieldbearer", "dual_wielder", "outrider")
# Files under ModuleData whose characters take no role (tool policy, not a key the game reads): a path relative to
# ModuleData with "/" separators, a prefix when it ends in "/", and what its characters are, for the NOTE line.
# The Fords of War roster may differ from the campaign (the maintainer, D-B), and the tournament templates are
# equipment sets of tournament fighters, not roster troops.
ROLELESS_FILES = {
    "fords_of_war/": "creature riders",
    "characters/taom_tournament_templates.xml": "tournament equipment sets",
}
GENERATED_NOTE = "Generated by python tools/troop_roles.py --apply. Do not edit: change troop_roles.json."


class UnknownItem(KeyError):
    """A weapon slot names an item no loaded item file classes, or an armour slot one no file gives armour."""


@dataclass(frozen=True)
class Role:
    weight: str
    function: str
    armour: int


def weight_of(armour, tier, limits) -> str:
    """Armour follows tier closely, so a fixed limit would only repeat the tier. The troop is
    judged against the usual armour of its own tier: heavy from heavyFrom times that value, light
    under lightBelow times it."""
    table = limits["armourByTier"]
    usual = table[min(max(tier, 0), len(table) - 1)]
    if armour >= usual * limits["heavyFrom"]:
        return "heavy"
    return "light" if armour < usual * limits["lightBelow"] else "medium"


def _launcher_class(kit, main):
    if main in tp.LAUNCHERS:
        return main
    return max(tp.LAUNCHERS, key=lambda c: kit.counts.get(c, 0))


def _main_class(kit):
    return tp.main_class(kit) or max((c for c in tp.WEAPON_CLASSES if kit.counts.get(c)), key=lambda c: kit.counts[c])


def function_of(kit, group, mounted) -> str:
    main = _main_class(kit)
    launcher = main in tp.LAUNCHERS or tp.is_launcher_troop(kit, group)
    if mounted:
        if launcher:
            return "horse_archer"
        return "shock_cavalry" if main == "Polearm" else "melee_cavalry"
    if launcher:
        return "bowman" if _launcher_class(kit, main) == "Bow" else "crossbowman"
    if main == tp.THROWING:
        return "skirmisher"
    if main == "Polearm":
        return "spear"
    if main == "TwoHanded":
        return "shock"
    shielded = kit.counts.get("Shield", 0) * 2 >= kit.sets
    return "line" if shielded else "shock"


def variants_of(rules, function, weight, main, tier, troop_id=None):
    """The names of the variants (#1691) a troop of this function gets, sorted: each variant of classifier.variants[function]
    whose every condition holds. tierFrom holds from that engine tier up, mainWeapon when it is the kit's main class, weight when
    it is the troop's final weight, troops when the troop id is in the list. A name that starts with an underscore is a note. A function with no rules gives none."""
    table = rules.get(function) if isinstance(rules, dict) else None
    if not isinstance(table, dict):
        return []
    found = []
    for name, rule in table.items():
        if name.startswith("_") or not isinstance(rule, dict):
            continue
        tier_from = rule.get("tierFrom", 0)
        if isinstance(tier_from, int) and tier_from <= tier and rule.get("mainWeapon", main) == main and rule.get("weight", weight) == weight:
            if "troops" in rule:
                listed = rule["troops"]
                if not isinstance(listed, list) or troop_id is None or troop_id not in listed:
                    continue
            found.append(name)
    return sorted(found)


def shared_variants_of(table, function, weight, main, tier, troop_id=None):
    """The names of the shared variants (classifier.everyFunctionVariants) a troop gets, sorted.
    Excluded functions (beast) get none. Among matching rules that name tierFrom, only the highest
    tierFrom wins, so tiered variants such as steadfast (7) and unshaken (9) never stack."""
    if function in SHARED_VARIANT_EXCLUDED or not isinstance(table, dict):
        return []
    best_tier_name, best_tier = None, -1
    found = []
    for name, rule in table.items():
        if name.startswith("_") or not isinstance(rule, dict):
            continue
        tier_from = rule.get("tierFrom")
        if tier_from is not None and (isinstance(tier_from, bool) or not isinstance(tier_from, int) or tier_from > tier):
            continue
        if rule.get("mainWeapon", main) != main or rule.get("weight", weight) != weight:
            continue
        if "troops" in rule:
            listed = rule["troops"]
            if not isinstance(listed, list) or troop_id is None or troop_id not in listed:
                continue
        if tier_from is not None:
            if tier_from > best_tier:
                best_tier, best_tier_name = tier_from, name
        else:
            found.append(name)
    if best_tier_name is not None:
        found.append(best_tier_name)
    return sorted(found)


def classify_troop(npc, item_classes, armour_totals, thresholds, strict=False):
    """The Role of one NPCCharacter element, or None when no battle set holds a weapon. With
    strict, a weapon slot whose item has no class raises UnknownItem, and so does an armour slot
    whose item no file gives armour: a kit read with a hole in it would be classed with no word
    (an Armory that is not installed reads as no bow, and a renamed armour id reads as no armour,
    which turns the troop light)."""
    rows, _ = rb.troop_battle_rows(npc)
    sets = []
    for _, row in rows:
        slots = {}
        for slot, item in row.items():
            if slot not in tp.WEAPON_SLOTS or not item:
                continue
            cls = item_classes.get(item)
            if cls is None and strict:
                raise UnknownItem(f"{npc.get('id')}: {slot} holds {item}, which no item file classes")
            slots[slot] = cls
        sets.append(slots)
    kit = tp.kit_of(sets)
    if not kit.sets or not any(kit.counts.get(c) for c in tp.WEAPON_CLASSES):
        return None
    group = npc.get("default_group", "Infantry")
    mounted = group in MOUNTED_GROUPS or any(row.get("Horse") for _, row in rows)
    if strict:
        for _, row in rows:
            for slot in ARMOUR_SLOTS:
                item = row.get(slot)
                if item and item not in armour_totals:
                    raise UnknownItem(f"{npc.get('id')}: {slot} holds {item}, which no item file gives armour")
    totals = [sum(armour_totals.get(row.get(s) or "", 0) for s in ARMOUR_SLOTS) for _, row in rows]
    armour = round(sum(totals) / len(totals))
    tier = rl.engine_tier(int(npc.get("level") or 1))
    return Role(weight_of(armour, tier, thresholds), function_of(kit, group, mounted), armour)


_PARSED = {}


def parsed_root(path):
    """The root element of an XML file, parsed once for a run: the cache holds, for a path, the digest of the bytes
    it parsed, so a file that changed is read again. The modified time and the size cannot be the key: a rewrite of
    the same size inside one step of the disk's clock would serve the old tree. A file that does not parse raises
    ParseError and is never cached. Callers only read the tree."""
    path = os.path.normpath(str(path))
    data = Path(path).read_bytes()
    digest = hashlib.blake2b(data, digest_size=16).digest()
    held = _PARSED.get(path)
    if held is None or held[0] != digest:
        held = _PARSED[path] = (digest, ET.fromstring(data))
    return held[1]


def troop_elements(moduledata):
    """(file culture token, NPCCharacter element) for every troop in troops/troops_*.xml. A parsed
    tree holds no comment, so a troop inside one is not a troop."""
    for path in sorted(glob.glob(str(Path(moduledata) / "troops" / "troops_*.xml"))):
        token = Path(path).stem[len("troops_"):]
        for npc in parsed_root(path).iter("NPCCharacter"):
            yield token, npc


def _hand_role_problem(troop_id, function, npc, item_classes, given, weighted=False):
    """The problem of an override that names a function a kit never gives, or None. beast_rider, machinery and
    charioteer come from a mount row of classifier.mountRoles: the override must name the function the row gives this
    character (given, its fixed role, or None). beast is for a creature, a character whose role a race or a
    mount row fixes, or any troop whose override also names a weight (weighted). The seven hand-assigned functions take a character whose role is not fixed (npc may be None
    when it is), whose kit fits the function's rule. A rider is a troop in a mounted group or with a Horse in any
    battle set, as classify_troop reads it. In every set means kit.counts[class] == kit.sets, with at least one
    set."""
    start = f"override {troop_id}: {function}"
    if function in ("beast_rider", "machinery", "charioteer") and (given or {}).get("function") != function:
        return f"{start} is given by a mount row of classifier.mountRoles, and this troop's mount does not give it"
    if function == "beast" and given is None and not weighted:
        return f"{start} is for a creature, a character whose role a race or a mount row fixes, and this one is not, and the override names no weight"
    if function not in FOOT_ROLES + RIDER_ROLES:
        return None
    if given is not None:
        return f"{start} cannot be set on a troop whose role comes from its mount or its race"
    rows, _ = rb.troop_battle_rows(npc)
    rides = npc.get("default_group") in MOUNTED_GROUPS or any(row.get("Horse") for _, row in rows)
    if function in FOOT_ROLES and rides:
        return f"{start} is a foot troop, and this one rides"
    if function in RIDER_ROLES and not rides:
        return f"{start} is a rider, and this one is on foot"
    kit = tp.kit_of([s for _, s in rb.troop_battle_sets(npc, item_classes)])

    def every_set(*classes):
        return kit.sets > 0 and all(kit.counts.get(c, 0) == kit.sets for c in classes)

    if function in NON_SHOOTING_ROLES and kit.launcher_in_every_set:
        return f"{start} refuses a kit with a launcher (a bow or a crossbow) in every battle set: the game counts him a shooter"
    if function == "pike" and not every_set("Polearm"):
        return f"{start} needs a polearm in every battle set"
    if function == "pike" and _main_class(kit) != "Polearm":
        return f"{start} needs the polearm as his main class, not a side weapon"
    if function == "shieldbearer" and not every_set("Shield"):
        return f"{start} needs a shield in every battle set"
    if function == "hybrid_archer" and not kit.launcher_in_every_set:
        return f"{start} needs a launcher (a bow or a crossbow) in every battle set"
    if function == "longbowman" and not every_set("Bow"):
        return f"{start} needs a bow in every battle set"
    if function == "mounted_skirmisher" and (kit.sets == 0 or kit.counts.get(tp.THROWING, 0) * 2 < kit.sets):
        return f"{start} needs a throwing weapon in half his battle sets or more"
    return None


def build_roles(moduledata, item_classes, armour_totals, thresholds, overrides, skip=(), fixed=None):
    """({troop id: {"weight", "function"}} sorted by id, problems). A troop in fixed (troop id to a
    role, from fixed_roles) takes that role and its kit is not read; an override still replaces the
    part it names. A fixed row with no weight (a mount row that leaves the weight to the kit) gives the
    function only: the kit is read for the weight, for a character outside the troop files as for a troop
    (a character with no weapon needs an override that gives it a weight and a function). The characters
    of the files under ROLELESS_FILES take no role, and roleless_notes counts them. An override that names
    a function a kit never gives is held to its sanity rule (_hand_role_problem)."""
    fixed = fixed or {}
    roles, problems, seen = {}, [], set()
    # A key that starts with "_" is a note, as in the game's reader.
    overrides = {name: row for name, row in overrides.items() if not name.startswith("_")}
    for name, row in overrides.items():
        if not isinstance(row, dict):
            problems.append(f"override {name}: needs a table that names a function, a weight or both")
            overrides[name] = {}
            continue
        if row.get("function", FUNCTIONS[0]) not in FUNCTIONS:
            problems.append(f"override {name}: function {row.get('function')} is not one of {', '.join(FUNCTIONS)}")
        if row.get("weight", WEIGHTS[0]) not in WEIGHTS:
            problems.append(f"override {name}: weight {row.get('weight')} is not one of {', '.join(WEIGHTS)}")

    def read_kit(troop_id, npc, given):
        override = overrides.get(troop_id, {})
        sanity = _hand_role_problem(troop_id, override.get("function"), npc, item_classes, given, "weight" in override)
        if sanity:
            problems.append(sanity)
        try:
            role = classify_troop(npc, item_classes, armour_totals, thresholds, strict=True)
        except UnknownItem as exc:
            problems.append(exc.args[0])
            return
        weight = override.get("weight") or (role.weight if role else None)
        function = override.get("function") or (given or {}).get("function") or (role.function if role else None)
        if not weight or not function:
            problems.append(f"{troop_id}: no battle set holds a weapon, and no override gives it a "
                            f"weight and a function")
            return
        row = {"weight": weight, "function": function}
        tier = rl.engine_tier(int(npc.get("level") or 1))
        rules = thresholds.get("variants")
        shared_rules = thresholds.get("everyFunctionVariants")
        need_main = (isinstance(rules, dict) and function in rules) or (
            isinstance(shared_rules, dict) and function not in SHARED_VARIANT_EXCLUDED
            and any(isinstance(r, dict) and "mainWeapon" in r for k, r in shared_rules.items() if not k.startswith("_")))
        main = None
        if need_main:
            # Only a function with rules reads the kit again: _main_class raises on a character with no weapon.
            kit = tp.kit_of([s for _, s in rb.troop_battle_sets(npc, item_classes)])
            main = _main_class(kit) if any(kit.counts.get(c) for c in tp.WEAPON_CLASSES) else None
        found = []
        if isinstance(rules, dict) and function in rules:
            found.extend(variants_of(rules, function, weight, main, tier, troop_id))
        if isinstance(shared_rules, dict):
            found.extend(shared_variants_of(shared_rules, function, weight, main, tier, troop_id))
        if found:
            row["variants"] = sorted(dict.fromkeys(found))
        roles[troop_id] = row

    for _, npc in troop_elements(moduledata):
        troop_id = npc.get("id")
        if not troop_id:
            problems.append("a troop file holds an NPCCharacter with no id")
            continue
        if troop_id in seen:
            problems.append(f"{troop_id}: the troop files hold this id more than once")
            continue
        seen.add(troop_id)
        if troop_id in skip:
            if troop_id in overrides:
                problems.append(f"override {troop_id}: this troop takes its rules from its race and has no role")
            continue
        given = fixed.get(troop_id)
        if given is not None and "weight" in given:
            continue
        read_kit(troop_id, npc, given)
    # A character outside troops/ whose mount row gives a function and no weight (a spider rider, a brood husk) is read as a troop is.
    for relative, npc in character_files(moduledata):
        troop_id = npc.get("id")
        given = fixed.get(troop_id)
        if given is not None and "weight" in given:
            continue
        if given is None or troop_id in seen or troop_id in skip or _roleless_entry(relative):
            continue
        seen.add(troop_id)
        read_kit(troop_id, npc, given)
    # Every character with a fixed role, in troops/ or outside it (a troll bandit, a Fords of War troll): the one place the row is built.
    shared_rules = thresholds.get("everyFunctionVariants")
    levels = {}
    if isinstance(shared_rules, dict) and any("weight" in given for given in fixed.values()):
        levels = {npc.get("id"): npc.get("level") for _, npc in character_files(moduledata)}
    for troop_id, given in fixed.items():
        if troop_id in skip:
            continue
        if "weight" not in given:
            continue
        seen.add(troop_id)
        override = overrides.get(troop_id, {})
        sanity = _hand_role_problem(troop_id, override.get("function"), None, item_classes, given, "weight" in override)
        if sanity:
            problems.append(sanity)
        row = {"weight": override.get("weight") or given["weight"], "function": override.get("function") or given["function"]}
        # His kit is not read, so a shared rule that asks for a main weapon does not reach him; the veterans' rules ask for the tier alone.
        found = shared_variants_of(shared_rules, row["function"], row["weight"], None, rl.engine_tier(int(levels.get(troop_id) or 1)), troop_id)
        if found:
            row["variants"] = found
        roles[troop_id] = row
    unseen = [name for name in overrides if name not in seen]
    roleless = {npc.get("id"): _roleless_entry(relative) for relative, npc in character_files(moduledata)} if unseen else {}
    for name in unseen:
        entry = roleless.get(name)
        problems.append(f"override {name}: the character is in {entry}, whose characters take no role" if entry
                        else f"override {name}: no troop file holds this troop")
    return dict(sorted(roles.items())), problems


def _roleless_entry(relative):
    """The ROLELESS_FILES key that covers this path relative to ModuleData, or None."""
    return next((e for e in ROLELESS_FILES if relative == e or (e.endswith("/") and relative.startswith(e))), None)


def roleless_notes(moduledata, hand) -> list:
    """One NOTE line for each file under ROLELESS_FILES that holds characters with a mount row and no weight,
    which fixed_roles leaves out and build_roles leaves without a role: the count and the ids. A NOTE is not a problem."""
    found = _scan_fixed_roles(moduledata, hand)[2]
    return [f"NOTE {entry.rstrip('/')}: {len(ids)} {ROLELESS_FILES[entry]} take no role: {', '.join(sorted(ids))}"
            for entry, ids in sorted(found.items())]


def write_generated(path, roles):
    doc = {"_note": GENERATED_NOTE, "troops": dict(sorted(roles.items()))}
    lines = ["{", f'  "_note": {json.dumps(doc["_note"])},', '  "troops": {']
    rows = [f"    {json.dumps(k)}: {json.dumps(v)}" for k, v in doc["troops"].items()]
    lines.append(",\n".join(rows))
    lines += ["  }", "}"]
    Path(path).write_bytes(("\n".join(lines) + "\n").encode("utf-8"))


def check_generated(path, fresh) -> list:
    """What differs between the file on disk and the roles the data gives now (the kits, the race and mount rows
    and the overrides), one line a troop."""
    path = Path(path)
    if not path.is_file():
        return [f"{path.name} is missing: run python tools/troop_roles.py --apply"]
    on_disk = json.loads(path.read_text(encoding="utf-8-sig")).get("troops", {})
    problems = []
    for troop_id in sorted(set(on_disk) | set(fresh)):
        have, want = on_disk.get(troop_id), fresh.get(troop_id)
        if have != want:
            problems.append(f"{troop_id}: the file has {have}, the data gives {want}")
    return problems


def load_hand_file(moduledata=MODULEDATA_DIR) -> dict:
    return json.loads((Path(moduledata) / ROLES_DIR / HAND_FILE).read_text(encoding="utf-8-sig"))


def roleless_races(hand) -> set:
    """The races whose troops get no role: classifier.racesWithoutRole. A row under "races" is not
    enough: it only adds that race's traits to a troop that has a role."""
    return set(hand.get("classifier", {}).get("racesWithoutRole", []))


def character_files(moduledata):
    """(path relative to ModuleData with "/" separators, NPCCharacter element) for every character of every XML
    file under ModuleData, the language files left out: the troop files and also the characters that live
    elsewhere (the troll bandits of characters/, the troops of fords_of_war/). A file that does not parse is not
    this tool's to report."""
    root = Path(moduledata)
    for path in sorted(root.rglob("*.xml")):
        relative = path.relative_to(root)
        if "Languages" in relative.parts:
            continue
        try:
            tree_root = parsed_root(path)
        except ET.ParseError:
            continue
        for npc in tree_root.iter("NPCCharacter"):
            yield relative.as_posix(), npc


def character_elements(moduledata):
    """Every NPCCharacter element of every XML file under ModuleData (character_files without the path)."""
    for _, npc in character_files(moduledata):
        yield npc


def fixed_roles(moduledata, hand):
    """({character id: {"weight", "function"}}, problems) for the characters whose role the hand file
    gives by race (classifier.raceRoles) or by mount (classifier.mountRoles, the item in the Horse slot
    of any battle set, with or without the "Item." prefix). A mount's role wins over a race's. It reads
    every character file, not only troops/: a troll bandit is a troll too. A row that is not a weight
    and a function (a mount row may have no weight: its troops are {"function"} only, and build_roles
    reads the weight from the kit), a race that is also under racesWithoutRole, and a race or a mount
    that no character has are problems. A character of a file under ROLELESS_FILES whose mount row has no
    weight is left out of the table and does not count as riding that mount; one whose race or mount row has a
    weight keeps its role."""
    return _scan_fixed_roles(moduledata, hand)[:2]


def _scan_fixed_roles(moduledata, hand):
    """(fixed, problems, {ROLELESS_FILES key: [ids left out]}): the work of fixed_roles, and the characters it left out for roleless_notes."""
    classifier = hand.get("classifier", {})
    problems = []
    tables = {}
    for kind in ("raceRoles", "mountRoles"):
        table = classifier.get(kind) or {}
        if not isinstance(table, dict):
            problems.append(f"classifier.{kind}: needs a table of names to roles")
            table = {}
        tables[kind] = {k.replace("Item.", ""): v for k, v in table.items() if not k.startswith("_")}
    by_race, by_mount = tables["raceRoles"], tables["mountRoles"]
    for kind, table in (("raceRoles", by_race), ("mountRoles", by_mount)):
        # A mount row may leave the weight to the kit (the chariots, #1670 slice 3); a race row may not, because a troll's kit says nothing of its weight.
        kit_weight = kind == "mountRoles"
        for name, row in table.items():
            weight_ok = isinstance(row, dict) and (row.get("weight") in WEIGHTS or (kit_weight and "weight" not in row))
            if not weight_ok or row.get("function") not in FUNCTIONS:
                weight_text = f"a weight of {', '.join(WEIGHTS)} or none (the kit gives it)" if kit_weight else f"a weight of {', '.join(WEIGHTS)}"
                problems.append(f"classifier.{kind}.{name}: needs {weight_text} and a function of {', '.join(FUNCTIONS)}")
    for race in sorted(set(by_race) & roleless_races(hand)):
        problems.append(f"classifier.raceRoles.{race}: this race is also under racesWithoutRole, which gives it no role")
    if problems:
        return {}, problems, {}
    fixed, used_races, used_mounts, left_out = {}, set(), set(), {}
    for relative, npc in character_files(moduledata):
        troop_id = npc.get("id")
        if not troop_id:
            continue
        rows, _ = rb.troop_battle_rows(npc)
        mounts = {(row.get("Horse") or "").replace("Item.", "") for _, row in rows}
        mount = next((m for m in sorted(mounts) if m in by_mount), None)
        entry = _roleless_entry(relative)
        if entry and mount is not None and "weight" not in by_mount[mount]:
            left_out.setdefault(entry, []).append(troop_id)
            continue
        if npc.get("race") in by_race:
            used_races.add(npc.get("race"))
        # Every listed mount a character rides is ridden, though only the first sorted one gives the role.
        used_mounts.update(m for m in mounts if m in by_mount)
        if mount is not None:
            fixed[troop_id] = dict(by_mount[mount])
        elif npc.get("race") in by_race:
            fixed[troop_id] = dict(by_race[npc.get("race")])
    problems += [f"classifier.raceRoles.{name}: no character is of this race" for name in by_race if name not in used_races]
    problems += [f"classifier.mountRoles.{name}: no character rides this item" for name in by_mount if name not in used_mounts]
    return fixed, problems, left_out


def _culture_of(npc):
    culture = npc.get("culture") or ""
    return culture[len("Culture."):] if culture.startswith("Culture.") else culture or None


def troop_cultures(moduledata) -> dict:
    """{character id: culture id} for the troop files first, then every other character file (a troll
    bandit, a Fords of War troop), so a character given its role by race or mount counts for its own
    culture. A profile in the game keys on the troop's own culture, so this is the culture a specialty
    reaches."""
    cultures = {}
    for _, npc in troop_elements(moduledata):
        cultures.setdefault(npc.get("id"), _culture_of(npc))
    for npc in character_elements(moduledata):
        cultures.setdefault(npc.get("id"), _culture_of(npc))
    return cultures


def bandit_parents(moduledata, cultures, roles) -> dict:
    """{bandit culture: parent culture}. A bandit culture is one with is_bandit="true" in
    taom_spcultures.xml; its parent is the culture that is not a bandit one with the most troops that
    have a role in the troop files that hold the bandit's troops (every troop when roles is None). A bandit
    culture alone in its files (the feral orcs) has none."""
    path = Path(moduledata) / "taom_spcultures.xml"
    if not path.is_file():
        return {}
    bandits = {c.get("id") for c in parsed_root(path).iter("Culture") if c.get("is_bandit") == "true"}
    by_file = {}
    for token, npc in troop_elements(moduledata):
        troop_id = npc.get("id")
        if roles is None or troop_id in roles:
            by_file.setdefault(token, Counter())[cultures.get(troop_id)] += 1
    parents = {}
    for bandit in sorted(bandits):
        counts = Counter()
        for in_file in by_file.values():
            if in_file.get(bandit):
                counts.update({c: n for c, n in in_file.items() if c and c not in bandits})
        if counts:
            parents[bandit] = max(sorted(counts), key=lambda c: counts[c])
    return parents


def _specialties(row):
    return row.get("specialties") if isinstance(row, dict) else None


def specialty_problems(hand, roles, cultures, parents) -> list:
    """The problems of the specialties members of hand["cultures"] (#1670). A role name is a function, a
    weight or the assassin mark, and never a hero function; a tier is a key of specialtyTiers; a role is not
    also under the row's functions or weights, because the tier replaces that factor; a bandit culture carries
    the same specialties member as its parent (pair_member_problems compares the rest of the row); and each specialty reaches a troop of the culture or its pair (the mark: a
    troop on the assassins list, which needs no roles). roles is {troop id:
    {"weight", "function"}}, or None when there is nothing to count, which leaves out that last check only."""
    problems, tiers = _tier_problems(hand.get("specialtyTiers"))
    cultures_block = hand.get("cultures") or {}
    if not isinstance(cultures_block, dict):
        return problems + ["cultures: needs a table of culture ids to rows"]
    rows = {k: v for k, v in cultures_block.items() if not k.startswith("_")}
    for culture, row in sorted(rows.items()):
        member = _specialties(row)
        if member is None:
            continue
        where = f"cultures.{culture}.specialties"
        if not isinstance(member, dict):
            problems.append(f"{where}: needs a table of role names to tiers")
            continue
        group = {culture} | {b for b, p in parents.items() if p == culture} | ({parents[culture]} if culture in parents else set())
        for role, tier in member.items():
            if role.startswith("_"):
                continue
            if role in HERO_FUNCTIONS:
                problems.append(f"{where}.{role}: a hero function has no specialty")
            elif role not in FUNCTIONS and role not in WEIGHTS and role != ASSASSIN:
                problems.append(f"{where}.{role}: not a function, a weight or assassin")
            elif not isinstance(tier, str) or tier not in tiers:
                problems.append(f"{where}.{role}: {tier} is not a key of specialtyTiers ({', '.join(sorted(tiers))})")
            elif role == ASSASSIN:
                if not any(cultures.get(t) in group for t in _assassin_ids(hand)):
                    problems.append(f"{where}.{role}: no troop of {' or '.join(sorted(group))} is on the assassins list")
            elif role in (row.get("functions") or {}) or role in (row.get("weights") or {}):
                block = "functions" if role in FUNCTIONS else "weights"
                problems.append(f"{where}.{role}: also under {block}; the tier replaces that factor, so name the role once")
            elif roles is not None and not any(
                    cultures.get(t) in group and role in (r.get("function"), r.get("weight")) for t, r in roles.items()):
                problems.append(f"{where}.{role}: no troop of {' or '.join(sorted(group))} has this role")
    for bandit, parent in sorted(parents.items()):
        if _without_notes(_specialties(rows.get(bandit))) != _without_notes(_specialties(rows.get(parent))):
            problems.append(f"cultures.{bandit}.specialties: a bandit culture carries the specialties of its parent {parent}")
    return problems


def _without_notes(member):
    """A specialties member as the game reads it: its "_" note keys left out. Anything that is not a table is
    compared as it is (the member check reports it)."""
    return {k: v for k, v in member.items() if not k.startswith("_")} if isinstance(member, dict) else (member or {})


def _tier_problems(block):
    """(problems, the tier names that load) for hand["specialtyTiers"], as SpecialtyConfigReader.ReadTiers reads it:
    a table, each key that is not a note one of TIER_NAMES, each factor a finite number (a bool is not one) from 1
    to 3. A tier with a bad name or factor does not load, so a culture that names it is a problem too."""
    if block is None:
        return [], set()
    if not isinstance(block, dict):
        return ["specialtyTiers: needs a table of tier names to factors"], set()
    problems, tiers = [], set()
    low, high = TIER_FACTOR_RANGE
    for name, factor in block.items():
        if name.startswith("_"):
            continue
        if name not in TIER_NAMES:
            problems.append(f"specialtyTiers.{name}: the game loads only uncommon, rare, legendary or unique")
        elif isinstance(factor, bool) or not isinstance(factor, (int, float)) or not low <= factor <= high:
            problems.append(f"specialtyTiers.{name}: {json.dumps(factor)} is not a number from 1 to 3")
        else:
            tiers.add(name)
    return problems, tiers


def _filters(row):
    """(index, function names) of each conditional entry of a culture row that carries a functions filter. An entry that also lists its
    troops (#1720) names each man it reaches, so it cannot miss one by his function and is left out."""
    entries = row.get("conditional") if isinstance(row, dict) else None
    return [(i, e["functions"]) for i, e in enumerate(entries if isinstance(entries, list) else [])
            if isinstance(e, dict) and isinstance(e.get("functions"), list) and "troops" not in e]


def _conditional(row):
    """The conditional entries of a culture row, as written. A note key is not left out: the game refuses an entry
    with any member but when, traits, functions and troops (ConditionalRowsReader.ReadEntry), so a note on one side of a
    bandit pair is a difference. A row with no list of entries has none."""
    entries = row.get("conditional") if isinstance(row, dict) else None
    return entries if isinstance(entries, list) else []


def _parity_problem(bandit, parent, own, parents_entries):
    first = next((i for i, (a, b) in enumerate(zip(own, parents_entries)) if a != b), min(len(own), len(parents_entries)))
    return (f"cultures.{bandit}.conditional: a bandit culture carries the conditional entries of its parent {parent} "
            f"({len(parents_entries)} entries in {parent}, {len(own)} here; first difference at [{first}])")


def conditional_filter_problems(hand, roles, cultures, parents) -> list:
    """The conditional entries of hand["cultures"] whose functions filter names a source of a specialised function
    (FUNCTION_SOURCES) and not that function, while a troop of the culture or its bandit pair has it (#1671). The
    game matches a filter by exact function, so such a troop misses the row. An entry with no filter reaches every
    troop. roles is {troop id: {"weight", "function"}}; with none there is nothing to count. A bandit culture also
    carries the conditional entries of its parent, in the same order and as written, as it carries its specialties
    (the maintainer's word of 2026-12-01, #1673)."""
    rows = hand.get("cultures")
    if not isinstance(rows, dict):
        return []
    parity = [_parity_problem(bandit, parent, _conditional(rows.get(bandit)), _conditional(rows.get(parent)))
              for bandit, parent in sorted(parents.items()) if _conditional(rows.get(bandit)) != _conditional(rows.get(parent))]
    if not roles:
        return parity
    have = {}
    for troop_id, role in roles.items():
        have.setdefault(cultures.get(troop_id), Counter())[role.get("function")] += 1
    problems = []
    for culture, row in sorted(rows.items()):
        if culture.startswith("_"):
            continue
        group = {culture} | {b for b, p in parents.items() if p == culture} | ({parents[culture]} if culture in parents else set())
        for index, names in _filters(row):
            for special, sources in FUNCTION_SOURCES.items():
                named = [s for s in sources if s in names]
                count = sum(have.get(c, {}).get(special, 0) for c in group)
                if named and special not in names and count:
                    problems.append(f"cultures.{culture}.conditional[{index}].functions names {', '.join(named)} and not {special}: "
                                    f"{special} troops of {' or '.join(sorted(group))} that miss the row: {count}")
        for index, entry in enumerate(_conditional(row)):
            if not isinstance(entry, dict) or "troops" not in entry:
                continue
            troops = entry["troops"]
            if not isinstance(troops, list) or not troops:
                problems.append(f"cultures.{culture}.conditional[{index}].troops: needs a non-empty list of troop ids")
                continue
            seen = set()
            for i, troop_id in enumerate(troops):
                where = f"cultures.{culture}.conditional[{index}].troops[{i}]"
                if not isinstance(troop_id, str) or not troop_id.strip():
                    problems.append(f"{where}: {json.dumps(troop_id)} is not a troop id")
                elif troop_id in seen:
                    problems.append(f"{where}: {troop_id} is named twice")
                else:
                    seen.add(troop_id)
                    if troop_id not in roles:
                        problems.append(f"{where}: {troop_id} has no generated role")
                    elif cultures.get(troop_id) not in group:
                        problems.append(f"{where}: {troop_id} is a troop of {cultures.get(troop_id)!r}, not of {' or '.join(sorted(group))}")
    return problems + parity


COMPARED_ELSEWHERE = {"specialties", "conditional"}


def pair_member_problems(hand, parents) -> list:
    """The members of a bandit culture's row that differ from its parent's row, whichever members they are (a note key
    starting with "_" aside; specialties and conditional have their own checks). The game reads each culture row alone,
    so a bandit troop with no morale row, or another scale, stands in a battle beside kinsmen who have the parent's."""
    rows = hand.get("cultures")
    if not isinstance(rows, dict):
        return []
    problems = []
    for bandit, parent in sorted(parents.items()):
        own, theirs = (row if isinstance(row, dict) else {} for row in (rows.get(bandit), rows.get(parent)))
        problems += [f"cultures.{bandit}.{member}: a bandit culture carries the {member} of its parent {parent}"
                     for member in sorted((own.keys() | theirs.keys()) - COMPARED_ELSEWHERE)
                     if not member.startswith("_") and own.get(member) != theirs.get(member)]
    return problems


def repo_specialty_problems(moduledata, hand, roles) -> list:
    """specialty_problems, conditional_filter_problems and pair_member_problems for a ModuleData folder. It reads no game install, so
    --check runs it on a machine with none. When no culture row holds anything only the tier table is checked."""
    rows = hand.get("cultures") or {}
    if not isinstance(rows, dict):
        return specialty_problems(hand, roles, {}, {})
    named = [row for name, row in rows.items() if not name.startswith("_")]
    if not any(named):
        return _tier_problems(hand.get("specialtyTiers"))[0]
    cultures = troop_cultures(moduledata)
    parents = bandit_parents(moduledata, cultures, roles)
    problems = (specialty_problems(hand, roles, cultures, parents) + conditional_filter_problems(hand, roles, cultures, parents)
                + pair_member_problems(hand, parents))
    if roles is None:
        problems.append(f"{GENERATED_FILE} is missing, so no specialty was counted against the troops")
    return problems


def unique_troop_problems(hand, roles, cultures) -> list:
    """The problems of hand["uniqueTroops"] (#1716): a table of culture ids to lists of troop ids, the unique tier loaded in
    specialtyTiers (the game skips the whole block without it), every id a troop of the culture that keys it, with a generated role
    (roles is {troop id: role}, or None when there is nothing to count, which leaves out that check only), and no id named twice in
    the block. cultures is {character id: culture id}."""
    block = hand.get(UNIQUE_TROOPS)
    if block is None:
        return []
    if not isinstance(block, dict):
        return [f"{UNIQUE_TROOPS}: needs a table of culture ids to lists of troop ids"]
    if UNIQUE not in _tier_problems(hand.get("specialtyTiers"))[1]:
        return [f"{UNIQUE_TROOPS}: needs a unique tier in specialtyTiers that loads; the game skips the block without it"]
    problems, seen = [], set()
    for culture, ids in block.items():
        if culture.startswith("_"):
            continue
        if not isinstance(ids, list):
            problems.append(f"{UNIQUE_TROOPS}.{culture}: needs a list of troop ids")
            continue
        for i, troop_id in enumerate(ids):
            where = f"{UNIQUE_TROOPS}.{culture}[{i}]"
            if not isinstance(troop_id, str) or not troop_id.strip():
                problems.append(f"{where}: {json.dumps(troop_id)} is not a troop id")
            elif troop_id in seen:
                problems.append(f"{where}: {troop_id} is named twice")
            else:
                seen.add(troop_id)
                if cultures.get(troop_id) != culture:
                    problems.append(f"{where}: {troop_id} is a troop of {cultures.get(troop_id)!r}, not of {culture}")
                if roles is not None and troop_id not in roles:
                    problems.append(f"{where}: {troop_id} has no generated role")
    return problems


def repo_unique_problems(moduledata, hand, roles) -> list:
    """unique_troop_problems for a ModuleData folder. It reads no game install, so --check runs it on a machine with none.
    Nothing is read when the hand file has no uniqueTroops block (a null block is none, as the game reads it)."""
    if hand.get(UNIQUE_TROOPS) is None:
        return []
    problems = unique_troop_problems(hand, roles, troop_cultures(moduledata))
    if roles is None:
        problems.append(f"{GENERATED_FILE} is missing, so no unique troop was checked against the troops")
    return problems


def _assassin_ids(hand) -> list:
    """The string ids of hand["assassins"]["troops"], in file order; empty for a block or list of the wrong shape."""
    block = hand.get(ASSASSINS)
    troops = block.get("troops") if isinstance(block, dict) else None
    return [t for t in troops if isinstance(t, str)] if isinstance(troops, list) else []


def assassin_problems(hand, roles, races) -> list:
    """The problems of hand["assassins"] (#1670 slice 2): a table of a traits row and a troops list, every
    id a troop with a role (roles is {troop id: role}, or None when there is nothing to count, which leaves
    out that check only), no id twice, and no troop of a race under classifier.raceRoles: Troll Strikes
    replaces a troll's swing damage after the trait, so the mark's lines would be false on its page (RCA
    rca-beast-charge-2026-11-30.md findings 1 and 8). races is {character id: race or None}."""
    block = hand.get(ASSASSINS)
    if block is None:
        return []
    if not isinstance(block, dict):
        return [f"{ASSASSINS}: needs a table with a traits row and a troops list"]
    problems = [f"{ASSASSINS}.{name}: not a member of the block ({', '.join(ASSASSIN_MEMBERS)})"
                for name in block if not name.startswith("_") and name not in ASSASSIN_MEMBERS]
    if not isinstance(block.get("traits"), dict):
        problems.append(f"{ASSASSINS}.traits: needs a trait row, as a function row is written")
    if block.get("rangedTraits") is not None and not isinstance(block.get("rangedTraits"), dict):
        problems.append(f"{ASSASSINS}.rangedTraits: needs a trait row, as a function row is written")
    troops = block.get("troops")
    if not isinstance(troops, list):
        problems.append(f"{ASSASSINS}.troops: needs a list of troop ids")
        return problems
    race_roles = {k for k in (hand.get("classifier", {}).get("raceRoles") or {}) if not k.startswith("_")}
    seen, twice = set(), set()
    for i, troop_id in enumerate(troops):
        if not isinstance(troop_id, str) or not troop_id:
            problems.append(f"{ASSASSINS}.troops[{i}]: {json.dumps(troop_id)} is not a troop id")
            continue
        if troop_id in seen:
            if troop_id not in twice:
                problems.append(f"{ASSASSINS}.troops: {troop_id} is named more than once")
            twice.add(troop_id)
            continue
        seen.add(troop_id)
        if roles is not None and troop_id not in roles:
            problems.append(f"{ASSASSINS}.troops: {troop_id} has no role in {GENERATED_FILE}")
        race = races.get(troop_id)
        if race in race_roles:
            problems.append(f"{ASSASSINS}.troops: {troop_id} is a {race}, a race under classifier.raceRoles (another feature owns its blows)")
    return problems


def repo_assassin_problems(moduledata, hand, roles) -> list:
    """assassin_problems for a ModuleData folder, with each character's race read from every character file.
    It reads no game install, so --check runs it on a machine with none. Nothing is read when the hand file
    has no assassins block (a null block is none, as the game reads it)."""
    if hand.get(ASSASSINS) is None:
        return []
    races = {}
    for npc in character_elements(moduledata):
        races.setdefault(npc.get("id"), npc.get("race"))
    problems = assassin_problems(hand, roles, races)
    if roles is None:
        problems.append(f"{GENERATED_FILE} is missing, so no assassin was checked against the troops")
    return problems


VARIANT_MEMBERS = ("tierFrom", "mainWeapon", "weight", "troops")


def _variant_names(table):
    """{function: {variant names}} of a block of tables, notes left out. A function whose member is not a table has no names."""
    out = {}
    for function, member in (table or {}).items():
        if not function.startswith("_"):
            out[function] = {n for n in member if not n.startswith("_")} if isinstance(member, dict) else set()
    return out


def _variant_rule_problem(where, rule):
    """The problem of one classifier.variants rule, or None: a table of at least one of tierFrom, mainWeapon, weight and troops, each with a legal value."""
    if not isinstance(rule, dict) or not rule:
        return f"{where}: a rule needs at least one of {', '.join(VARIANT_MEMBERS)}"
    for member, value in rule.items():
        if member not in VARIANT_MEMBERS:
            return f"{where}.{member}: not a rule member ({', '.join(VARIANT_MEMBERS)})"
        if member == "tierFrom" and (isinstance(value, bool) or not isinstance(value, int) or not 1 <= value <= 10):
            return f"{where}.tierFrom: needs a whole number from 1 to 10, not {value!r}"
        if member == "mainWeapon" and value not in tp.WEAPON_CLASSES:
            return f"{where}.mainWeapon: {value!r} is not a weapon class ({', '.join(tp.WEAPON_CLASSES)})"
        if member == "weight" and value not in WEIGHTS:
            return f"{where}.weight: {value!r} is not a weight ({', '.join(WEIGHTS)})"
        if member == "troops":
            if not isinstance(value, list) or not value:
                return f"{where}.troops: needs a non-empty list of troop ids"
            seen = set()
            for i, troop_id in enumerate(value):
                if not isinstance(troop_id, str) or not troop_id.strip():
                    return f"{where}.troops[{i}]: {json.dumps(troop_id)} is not a troop id"
                if troop_id in seen:
                    return f"{where}.troops: {troop_id} is named twice"
                seen.add(troop_id)
    return None


def variant_problems(hand, roles) -> list:
    """The problems of the variants (#1691): classifier.variants (the rule that gives a troop a variant) and the variants member of each function row
    (what it adds) must name the same functions and variants; each rule needs legal members; each variant must reach a troop; and a role must name only
    the variants its function has. roles is {troop id: {"weight", "function", "variants"?}}, or None when there is nothing to count, which leaves out the
    last two checks."""
    classifier = hand.get("classifier") or {}
    rules = classifier.get("variants")
    problems = []
    if rules is not None and not isinstance(rules, dict):
        return ["classifier.variants: needs a table of function names to tables of variant rules"]
    rules = rules or {}
    functions = hand.get("functions") or {}
    tables = {f: (row or {}).get("variants") for f, row in functions.items() if not f.startswith("_") and isinstance(row, dict) and "variants" in row}
    for function, table in sorted(tables.items()):
        if not isinstance(table, dict):
            problems.append(f"functions.{function}.variants: needs a table of variant names to trait rows")
            continue
        for name, row in sorted(table.items()):
            if not name.startswith("_") and (not isinstance(row, dict) or any(k == "conditional" or k.startswith("_") for k in row)):
                problems.append(f"functions.{function}.variants.{name}: needs a trait row, with no conditional entry and no note")
    tables = {f: t for f, t in tables.items() if isinstance(t, dict)}
    by_rule, by_table = _variant_names(rules), _variant_names(tables)
    for function in sorted(set(by_rule) | set(by_table)):
        if function not in FUNCTIONS:
            problems.append(f"variants: {function} is not one of {', '.join(FUNCTIONS)}")
        for name in sorted(by_rule.get(function, set()) - by_table.get(function, set())):
            problems.append(f"classifier.variants.{function}.{name}: functions.{function}.variants has no such variant")
        for name in sorted(by_table.get(function, set()) - by_rule.get(function, set())):
            problems.append(f"functions.{function}.variants.{name}: classifier.variants has no rule for it")
    for function, table in sorted(rules.items()):
        if function.startswith("_"):
            continue
        if not isinstance(table, dict):
            problems.append(f"classifier.variants.{function}: needs a table of variant rules")
            continue
        for name, rule in sorted(table.items()):
            if not name.startswith("_") and (problem := _variant_rule_problem(f"classifier.variants.{function}.{name}", rule)):
                problems.append(problem)
    shared_rules = classifier.get("everyFunctionVariants")
    every_block = hand.get("everyFunction")
    shared_table = None
    if shared_rules is not None and not isinstance(shared_rules, dict):
        problems.append("classifier.everyFunctionVariants: needs a table of variant rules")
        shared_rules = {}
    if every_block is not None and not isinstance(every_block, dict):
        problems.append("everyFunction: needs a table with a variants member")
    elif isinstance(every_block, dict) and "variants" in every_block:
        raw_shared = every_block.get("variants")
        if not isinstance(raw_shared, dict):
            problems.append("everyFunction.variants: needs a table of variant names to trait rows")
        else:
            shared_table = raw_shared
            for name, row in sorted(raw_shared.items()):
                if not name.startswith("_") and (not isinstance(row, dict) or any(k == "conditional" or k.startswith("_") for k in row)):
                    problems.append(f"everyFunction.variants.{name}: needs a trait row, with no conditional entry and no note")
    shared_rule_names = {n for n in (shared_rules or {}) if not n.startswith("_")}
    shared_table_names = {n for n in (shared_table or {}) if not n.startswith("_")}
    all_fn_variants = {n for names in by_table.values() for n in names}
    for name in sorted(shared_rule_names - shared_table_names):
        problems.append(f"classifier.everyFunctionVariants.{name}: everyFunction.variants has no such variant")
    for name in sorted(shared_table_names - shared_rule_names):
        problems.append(f"everyFunction.variants.{name}: classifier.everyFunctionVariants has no rule for it")
    for name in sorted((shared_rule_names | shared_table_names) & all_fn_variants):
        problems.append(f"everyFunction.variants.{name}: collides with a function variant of the same name")
    seen_tiers = {}
    for name, rule in sorted((shared_rules or {}).items()):
        if name.startswith("_"):
            continue
        if problem := _variant_rule_problem(f"classifier.everyFunctionVariants.{name}", rule):
            problems.append(problem)
        elif "tierFrom" in rule:
            if rule["tierFrom"] in seen_tiers:
                problems.append(f"classifier.everyFunctionVariants.{name}: same tierFrom {rule['tierFrom']} as {seen_tiers[rule['tierFrom']]}")
            seen_tiers[rule["tierFrom"]] = name
    if roles is None:
        return problems
    for function, table in sorted(rules.items()):
        if function.startswith("_") or not isinstance(table, dict):
            continue
        for name, rule in sorted(table.items()):
            if name.startswith("_") or not isinstance(rule, dict):
                continue
            if isinstance(rule.get("troops"), list):
                for troop_id in dict.fromkeys(t for t in rule["troops"] if isinstance(t, str) and t.strip()):
                    if troop_id not in roles:
                        problems.append(f"classifier.variants.{function}.{name}.troops: {troop_id} has no role in {GENERATED_FILE}")
                    elif roles[troop_id].get("function") != function or name not in (roles[troop_id].get("variants") or []):
                        problems.append(f"classifier.variants.{function}.{name}.troops: {troop_id} is listed, but its function or another member of the rule shuts it out")
    for name, rule in sorted((shared_rules or {}).items()):
        if name.startswith("_") or not isinstance(rule, dict):
            continue
        if isinstance(rule.get("troops"), list):
            for troop_id in dict.fromkeys(t for t in rule["troops"] if isinstance(t, str) and t.strip()):
                if troop_id not in roles:
                    problems.append(f"classifier.everyFunctionVariants.{name}.troops: {troop_id} has no role in {GENERATED_FILE}")
                elif roles[troop_id].get("function") in SHARED_VARIANT_EXCLUDED:
                    problems.append(f"classifier.everyFunctionVariants.{name}.troops: {troop_id} has function {roles[troop_id].get('function')}, which gets no shared variant")
                elif name not in (roles[troop_id].get("variants") or []):
                    problems.append(f"classifier.everyFunctionVariants.{name}.troops: {troop_id} is listed, but another member of the rule shuts it out")
    named = {}
    for troop_id, row in sorted(roles.items()):
        names = row.get("variants", [])
        if not isinstance(names, list) or not all(isinstance(n, str) for n in names) or len(set(names)) != len(names):
            problems.append(f"{troop_id}: variants needs a list of names, each once, not {names!r}")
            names = []
        named[troop_id] = names
    given = Counter((row.get("function"), n) for troop_id, row in roles.items() for n in named[troop_id])
    shared_given = Counter(n for troop_id in roles for n in named[troop_id])
    for function, names in sorted(by_rule.items()):
        for name in sorted(names):
            if not given[(function, name)]:
                problems.append(f"classifier.variants.{function}.{name}: no troop gets this variant")
    for name in sorted(shared_rule_names):
        if not shared_given[name]:
            problems.append(f"classifier.everyFunctionVariants.{name}: no troop gets this variant")
    for troop_id, row in sorted(roles.items()):
        for name in named[troop_id]:
            fn = row.get("function")
            if name in shared_table_names:
                if fn in SHARED_VARIANT_EXCLUDED:
                    problems.append(f"{troop_id}: variant {name} does not apply to {fn}")
            elif name not in by_table.get(fn, set()):
                problems.append(f"{troop_id}: variant {name} is not one of the variants of {row.get('function')}")
    return problems


def generated_on_disk(moduledata):
    """The troops of troop_roles_generated.json as it is on disk, or None when there is no such file."""
    path = Path(moduledata) / ROLES_DIR / GENERATED_FILE
    return json.loads(path.read_text(encoding="utf-8-sig")).get("troops", {}) if path.is_file() else None


def race_skips(moduledata, races) -> set:
    return {npc.get("id") for _, npc in troop_elements(moduledata) if npc.get("race") in races}


def _rank(names, name):
    """The place of a name in its list, after the last one for a name an override invented: its PROBLEM line must still print."""
    return names.index(name) if name in names else len(names)


def _report(moduledata, token, item_classes, armour_totals, thresholds, roles, fixed=()):
    print(f"{'troop':<44}{'lvl':>4}{'armour':>8}  kit role{'':<14}final role")
    for file_token, npc in troop_elements(moduledata):
        if file_token != token:
            continue
        troop_id = npc.get("id")
        try:
            kit_role = classify_troop(npc, item_classes, armour_totals, thresholds)
        except UnknownItem:
            kit_role = None
        kit_text = f"{kit_role.weight} {kit_role.function}" if kit_role else "-"
        final = roles.get(troop_id)
        final_text = f"{final['weight']} {final['function']}" if final else "(no role)"
        mark = "" if final_text == kit_text else "  <- race or mount" if troop_id in fixed else "  <- override"
        armour = kit_role.armour if kit_role else 0
        print(f"{troop_id:<44}{npc.get('level', ''):>4}{armour:>8}  {kit_text:<22}{final_text}{mark}")


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    mode = ap.add_mutually_exclusive_group()
    mode.add_argument("--apply", action="store_true", help="write troop_roles_generated.json")
    mode.add_argument("--check", action="store_true", help="exit 1 when the generated file is stale")
    ap.add_argument("--report", metavar="TOKEN", help="list each troop of troops_<TOKEN>.xml")
    ap.add_argument("--game-modules", default=rb.DEFAULT_GAME_MODULES)
    ap.add_argument("--moduledata", default=str(MODULEDATA_DIR))
    args = ap.parse_args(argv)

    try:
        return _run(args)
    except (json.JSONDecodeError, ET.ParseError, KeyError, TypeError) as exc:
        # Exit 1 means "problems" or "stale". A file this tool cannot read is neither. The traceback goes to
        # stderr, so a fault in this tool is not mistaken for a bad file.
        traceback.print_exc()
        print(f"ERROR: {type(exc).__name__}: {exc}. Nothing was written.")
        return 2


def _run(args) -> int:
    moduledata = Path(args.moduledata)
    hand = load_hand_file(moduledata)
    if not os.path.isdir(args.game_modules):
        # The race and mount rows, the specialty and the assassin checks read only the repo, so they still run here, against the generated file on disk.
        on_disk = generated_on_disk(moduledata)
        specialty = (fixed_roles(moduledata, hand)[1] + repo_specialty_problems(moduledata, hand, on_disk)
                     + repo_assassin_problems(moduledata, hand, on_disk) + repo_unique_problems(moduledata, hand, on_disk)
                     + variant_problems(hand, on_disk))
        for p in specialty:
            print(f"PROBLEM {p}")
        print(f"ERROR: Bannerlord Modules folder not found: {args.game_modules}\n"
              f"       A troop's weapons and armour are read from the game install.")
        return 1 if specialty else 2
    thresholds = hand["classifier"]
    item_classes = ts.build_item_class_registry(moduledata, args.game_modules)
    armour_totals = ts._armour_totals(
        ts.build_item_armour_stats(rl.default_item_roots(args.game_modules, moduledata)))
    skip = race_skips(moduledata, roleless_races(hand))
    fixed, fixed_problems = fixed_roles(moduledata, hand)
    roles, problems = build_roles(moduledata, item_classes, armour_totals, thresholds,
                                  hand.get("overrides", {}), skip, fixed)
    problems = (fixed_problems + problems + repo_specialty_problems(moduledata, hand, roles)
                + repo_assassin_problems(moduledata, hand, roles) + repo_unique_problems(moduledata, hand, roles)
                + variant_problems(hand, roles))
    out = moduledata / ROLES_DIR / GENERATED_FILE
    if not roles and not problems:
        print(f"ERROR: no troop with a role under {moduledata / 'troops'}. Nothing was written.")
        return 2

    if args.report:
        _report(moduledata, args.report, item_classes, armour_totals, thresholds, roles, fixed)
    counts = Counter(f"{r['weight']} {r['function']}" for r in roles.values())
    print(f"\n{len(roles)} troops with a role, {len(skip)} left to their race, {len(problems)} problems")
    for note in roleless_notes(moduledata, hand):
        print(note)
    if not args.report:
        for name, n in sorted(counts.items(), key=lambda kv: (_rank(FUNCTIONS, kv[0].split()[1]), _rank(WEIGHTS, kv[0].split()[0]))):
            print(f"  {name:<24}{n:>5}")
        for name, n in sorted(Counter(f"{r['function']}.{v}" for r in roles.values() for v in r.get("variants", [])).items()):
            print(f"  {name:<24}{n:>5}")
    for p in problems:
        print(f"PROBLEM {p}")
    if problems:
        print("Nothing was written." if args.apply else "")
        return 1
    if args.check:
        stale = check_generated(out, roles)
        for p in stale:
            print(f"STALE {p}")
        if stale:
            print("Run python tools/troop_roles.py --apply to write the file again.")
        return 1 if stale else 0
    if args.apply:
        write_generated(out, roles)
        print(f"wrote {out}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
