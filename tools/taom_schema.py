#!/usr/bin/env python3
"""Schema-driven cross-reference + validation engine for TAOM ModuleData XML.

Schema-driven validation engine —
its `SchemaDefinition`/`CrossReferenceService`/`ValidationService` — into TAOM's
Python tooling world. No external code is vendored; the architecture is
adopted: declarative JSON schemas as the source of truth, a cross-reference
graph resolved against id registries, and a severity-classified issue model.

Design goals:
  * Decoupled from the game install — `Registries` is injected, so the engine is
    unit-testable with synthetic data (see tools/tests/test_validate_moduledata.py).
  * Reuses the proven scan logic of the existing one-shot validators
    (audit_item_refs.py multi-module item registry, validate_all_troop_refs.py
    Armory scan) instead of reinventing it.
  * Prefix-based ref resolution (Item. / NPCCharacter. / Culture. / PartyTemplate.)
    — the prefixes are globally unambiguous in Bannerlord XML, exactly how the
    existing TAOM validators already match.

CLI entry point lives in tools/validate_moduledata.py.
"""
from __future__ import annotations

import fnmatch
import functools
import glob
import itertools
import json
import os
import re
import xml.etree.ElementTree as ET
from collections import defaultdict
from dataclasses import dataclass, field
from enum import Enum
from pathlib import Path


# --------------------------------------------------------------------------- #
# Issue model (severity + location + message)                                  #
# --------------------------------------------------------------------------- #
class Severity(Enum):
    ERROR = "ERROR"
    WARNING = "WARNING"
    INFO = "INFO"


_SEVERITY_ORDER = {Severity.ERROR: 0, Severity.WARNING: 1, Severity.INFO: 2}


@dataclass
class Issue:
    severity: Severity
    code: str
    file: str
    line: int
    entry_id: str
    message: str

    def sort_key(self):
        return (_SEVERITY_ORDER[self.severity], self.file, self.line, self.code)


# --------------------------------------------------------------------------- #
# Registries (the cross-reference targets; injected so the engine is testable) #
# --------------------------------------------------------------------------- #
@dataclass
class Registries:
    items: set                       # all defined Item ids (no "Item." prefix)
    item_def_files: dict             # Armory item id -> [files] when defined >1x (dup detection)
    npccharacters: set               # all defined NPCCharacter ids
    cultures: set                    # valid culture StringIds
    party_templates: set             # defined PartyTemplate ids
    # Optional (defaulted) so existing constructions stay valid.
    harness_family_types: dict = field(default_factory=dict)  # HorseHarness id -> (family_type|None, def file)
    mount_family_types: dict = field(default_factory=dict)    # Type="Horse" id -> Monster family_type (None = unknown)
    body_properties: set = field(default_factory=set)         # defined BodyProperty ids (face_key_template targets)
    settled_cultures: set = field(default_factory=set)        # cultures owning >=1 settlement in the live world
    settlement_economy: list = field(default_factory=list)    # live per-settlement (id, culture, kind, value, bound) records
    suspect_registries: list = field(default_factory=list)    # human-readable "this registry looks too small" warnings
    item_armour: dict = field(default_factory=dict)           # armour item id -> head+body+arm+leg (empty = unavailable)
    item_armour_stats: dict = field(default_factory=dict)     # armour item id -> {head_armor|body_armor|arm_armor|leg_armor: n} (empty = unavailable)
    item_folder: dict = field(default_factory=dict)           # armour item id -> LOTRLOME_items folder (None = vanilla/repo)
    launchers: dict = field(default_factory=dict)             # bow/crossbow id -> ranged_ladder.Launcher (empty = unavailable)
    mount_barred_usages: set = None                           # item_usage ids flagged requires_no_mount (None = unavailable)
    item_trade: dict = field(default_factory=dict)            # item id -> ItemTrade (empty = unavailable)
    hidden_pieces: dict = field(default_factory=dict)         # crafting piece id -> is_hidden (empty = unavailable)
    factions: set = field(default_factory=set)                # defined clan <Faction> ids (empty = unavailable)
    equipment_rosters: set = field(default_factory=set)       # defined <EquipmentRoster> ids (empty = unavailable)
    settlements: set = field(default_factory=set)             # <Settlement> ids of the world the game builds (empty = unavailable)
    item_classes: dict = field(default_factory=dict)          # weapon item id -> skill class, build_item_class_registry (empty = unavailable)
    couchable_ids: frozenset = None                           # weapon item ids with a couch usage (None = read the install when a pass needs it)
    skill_sets: dict = None   # SkillSet id -> {skill: value} (sync_lord_inline_skills.load_skill_sets; None = read the install when an edge has a templated side)


# --------------------------------------------------------------------------- #
# Schema model (the JSON files under tools/schemas/ are the source of truth)   #
# --------------------------------------------------------------------------- #
# Special-rule names that map to a handler in Validator. A schema declaring a
# name outside this set is a developer error (typo / unimplemented rule) and is
# rejected at load time rather than silently ignored (deep-review 2026-05-30).
KNOWN_SPECIAL_RULES = {"civilian_equipment_type"}


@dataclass
class Schema:
    name: str
    applies_to: list                 # globs relative to ModuleData root
    entry_element: str
    id_attribute: str = "id"
    duplicate_code: str = "DUPLICATE_ID"
    enums: dict = field(default_factory=dict)          # attr -> [allowed]
    special_rules: list = field(default_factory=list)
    description: str = ""

    @staticmethod
    def from_json(obj: dict) -> "Schema":
        for key in ("name", "applies_to", "entry_element"):
            if not obj.get(key):
                raise ValueError(f"schema is missing required field '{key}': {obj.get('name', obj)}")
        unknown = set(obj.get("special_rules", [])) - KNOWN_SPECIAL_RULES
        if unknown:
            raise ValueError(
                f"schema '{obj['name']}' declares unknown special_rules {sorted(unknown)}; "
                f"known rules: {sorted(KNOWN_SPECIAL_RULES)}")
        return Schema(
            name=obj["name"],
            applies_to=obj["applies_to"],
            entry_element=obj["entry_element"],
            id_attribute=obj.get("id_attribute", "id"),
            duplicate_code=obj.get("duplicate_code", "DUPLICATE_ID"),
            enums=obj.get("enums", {}),
            special_rules=obj.get("special_rules", []),
            description=obj.get("description", ""),
        )


def load_schemas(schema_dir) -> list:
    schema_dir = Path(schema_dir)
    schemas = []
    for p in sorted(schema_dir.glob("*.json")):
        if p.name.startswith("_"):
            continue
        with open(p, encoding="utf-8") as f:
            schemas.append(Schema.from_json(json.load(f)))
    return schemas


# --------------------------------------------------------------------------- #
# Cross-reference kinds (prefix-based, globally unambiguous)                   #
# --------------------------------------------------------------------------- #
@dataclass
class RefKind:
    name: str
    pattern: re.Pattern
    registry_attr: str
    severity: Severity
    code: str
    label: str
    prefix: str
    allow: set = field(default_factory=set)
    skip_files: frozenset = frozenset()   # paths as Validator._rel prints them, never swept for this kind


# Patterns are ATTRIBUTE-AGNOSTIC — they match the prefixed value on ANY
# attribute (`id="Item.x"`, `troop="NPCCharacter.x"`, `culture="Culture.x"`,
# `*_party_template="PartyTemplate.x"`). Anchoring on a specific attribute (e.g.
# `id=`) silently misses real refs: party-template stacks reference troops via
# `troop="NPCCharacter.x"`, not `id=` (deep-review 2026-05-30, HIGH). The prefix
# itself is unambiguous, so the attribute name is irrelevant. Definitions never
# carry the prefix in their value (`<NPCCharacter id="x">`, not `"NPCCharacter.x"`),
# so a def is never mistaken for a ref.
REF_KINDS = [
    RefKind("item", re.compile(r'="Item\.([A-Za-z0-9_.\-]+)"'),
            "items", Severity.ERROR, "BROKEN_ITEM_REF", "item", "Item.", {"None"}),
    RefKind("npccharacter", re.compile(r'="NPCCharacter\.([A-Za-z0-9_.\-]+)"'),
            "npccharacters", Severity.ERROR, "BROKEN_TROOP_REF", "troop/character", "NPCCharacter."),
    RefKind("culture", re.compile(r'="Culture\.([A-Za-z0-9_.\-]+)"'),
            "cultures", Severity.ERROR, "UNKNOWN_CULTURE", "culture", "Culture."),
    RefKind("party_template", re.compile(r'="PartyTemplate\.([A-Za-z0-9_.\-]+)"'),
            "party_templates", Severity.WARNING, "BROKEN_PARTY_TEMPLATE_REF", "party template", "PartyTemplate."),
    # face_key_template targets. An undefined one is not an XML error: the engine
    # registers a placeholder, MBObjectManager.UnregisterNonReadyObjects drops it
    # ("Null object reference found with ID: fighter_umbar"), and the character
    # silently loses its authored face. Nothing else cross-checked these.
    RefKind("body_property", re.compile(r'="BodyProperty\.([A-Za-z0-9_.\-]+)"'),
            "body_properties", Severity.ERROR, "BROKEN_BODY_PROPERTY_REF", "body property", "BodyProperty."),
    # Faction.X is a clan: a settlement owner= or Hero faction= naming an undefined one leaves the
    # object ownerless at load. `neutral` is the engine's clanless value (named companions,
    # docs/modding/wanderers-and-named-companions.md).
    RefKind("faction", re.compile(r'="Faction\.([A-Za-z0-9_.\-]+)"'),
            "factions", Severity.ERROR, "BROKEN_FACTION_REF", "clan", "Faction.", {"neutral"}),
    # Settlement.X: a clan's or kingdom's home, a village's bound town. Most of these cross from TAOM
    # into the unversioned TAOM_Map, and a package pair that disagrees points them at nothing. TAOM's
    # repo dropped its two settlement files on 2026-11-14 (no SubModule.xml row ever loaded them), but
    # deploys never delete, so an install or channel built before still holds them; the game never reads
    # them, and custom_settlements.xml names towns no map holds, so they are still never swept.
    RefKind("settlement", re.compile(r'="Settlement\.([A-Za-z0-9_.\-]+)"'),
            "settlements", Severity.ERROR, "BROKEN_SETTLEMENT_REF", "settlement", "Settlement.",
            skip_files=frozenset({"settlements.xml", "custom_settlements.xml"})),
]


def _lineno(text: str, pos: int) -> int:
    return text.count("\n", 0, pos) + 1


# TAOM's own .xslt files write a home settlement as an <xsl:attribute> element's text
# (`>Settlement.castle_EN6<`) as well as in an attribute value, and the REF_KINDS pattern reads only
# the second. The value must start right after a quote or a tag end, which keeps the loc key
# `{=Settlements.Settlement.name.x}` out: its "Settlement." follows a dot.
_SETTLEMENT_XSLT_RE = re.compile(r'(?:"|>)\s*Settlement\.([A-Za-z0-9_.\-]+)\s*(?=["<])')


# The mounts a dwarf may ride: the Dwarven war ram (#515), the three WildMesh3D dwarf mounts (#794, the
# War Boar, Bristleback Boar and Iron Hills Goat) and the ram team of the dwarven war chariot. The first four Monsters (the war ram's, which both ram items
# share, and the three WildMesh ones) inherit the vanilla horse's seat (rider_sit_bone and the rider
# adders, through base_monster="horse"); what makes them dwarf mounts is their
# size and the ram bardings that carry the seat mesh, so each seat is an in-game check, and if that check
# fails the three WildMesh ids come out. Every other mount stays a hard MOUNTED_DWARF error. The ids are
# pinned rather than prefix-matched, so a later mount has to be reviewed and added here on purpose instead
# of arriving by name alone.
# The chariot's ram team (taom_ram_chariot_a, Monster.chariot) is here for another reason, which is in
# docs/features/chariot.md "A dwarf on a chariot"; if its in-game check of the rider fails, the id comes out.
# The Wainrider horse team (taom_chariot_a) is not listed.
DWARF_MOUNT_IDS = frozenset({
    "taom_war_ram_a", "taom_war_ram_b",
    "taom_wildmesh_boar_a", "taom_wildmesh_warthog_a", "taom_wildmesh_mountaingoat_a",
    "taom_ram_chariot_a",
})


def _is_dwarf_mount(mount_id: str) -> bool:
    """Allowlist test that tolerates the `Item.` prefix. _mounts_in strips it
    (via _ITEM_REF_ATTR_RE), but a caller reading the raw attribute would not."""
    bare = mount_id[len("Item."):] if mount_id.startswith("Item.") else mount_id
    return bare in DWARF_MOUNT_IDS


@functools.lru_cache(maxsize=2)
def _armory_catalogue(modules: Path) -> tuple:
    """(catalogue, priced melee weapons) of the Armory, once per install path per process (~0.35 s
    each). The catalogue is shared between calls: a caller that adds to it works on a copy
    (price_placeholders does). A raised error is never cached, so a broken Armory is reported on
    every call."""
    import sys as _sys
    _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import melee_catalogue as mc
    import analyze_melee_ladder as mr
    cat = mc.load(modules, item_modules={mr.ARMORY_MODULE})
    priced, _failures = mc.price_all(cat)
    return cat, priced


@functools.lru_cache(maxsize=2)
def _shield_ids(modules: Path) -> frozenset:
    """Every shield item id in the installed modules, once per install path per process."""
    import sys as _sys
    _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import melee_catalogue as mc
    return frozenset(mc.load_shield_ids(modules))


@functools.lru_cache(maxsize=2)
def _vanilla_priced(modules: Path) -> dict:
    """The priced vanilla melee weapons (SandBoxCore and SandBox), once per install path. The melee
    ladder prices only the Armory, but a vanilla lance can be couched too and a troop may carry one."""
    import sys as _sys
    _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import melee_catalogue as mc
    import analyze_melee_ladder as mr
    priced, _failures = mc.price_all(mc.load(modules, item_modules=mr.VANILLA_MODULES))
    return priced


@functools.lru_cache(maxsize=2)
def _kit_weapon_catalogue(modules: Path) -> tuple:
    """(catalogue, priced melee weapons) of the Armory and SandBoxCore: the enlistment kits issue
    vanilla weapons as well (the aserai swords, the khuzait lance), which the Armory catalogue lacks."""
    import sys as _sys
    _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import melee_catalogue as mc
    import analyze_melee_ladder as mr
    cat = mc.load(modules, item_modules={mr.ARMORY_MODULE, "SandBoxCore"})
    priced, _failures = mc.price_all(cat)
    return cat, priced


def kit_weapon_info(moduledata, game_modules, launchers, mount_barred=None) -> tuple:
    """(item id -> generate_enlistment_rosters.KitWeapon, or None when unpriced, None) for every weapon
    of a compared category, or ({}, why not). Shared by ENLISTMENT_KIT_RANK_REGRESSION and the
    generator's --repair-ranks, so the repair is planned on the numbers the gate judges."""
    import sys as _sys
    _sys.path.insert(0, str(Path(__file__).resolve().parent))
    try:
        import analyze_melee_ladder as mr
        import generate_enlistment_rosters as ger
        import melee_catalogue as mc
    except (ImportError, AssertionError) as exc:   # the generator asserts its tables at import
        return {}, f"the melee tools cannot be imported ({exc!r})"
    modules = Path(game_modules or mr.MODULES)
    if not modules.is_dir():
        return {}, f"no install at {modules}"
    try:
        cat, priced = _kit_weapon_catalogue(modules)
        ph_priced, _problems = price_placeholders(cat, Path(moduledata) / PLACEHOLDER_DIR)
    except (mc.CatalogueError, OSError) as exc:
        return {}, f"the weapons could not be priced ({exc})"
    classes = build_item_class_registry(moduledata, modules)
    if mount_barred is None:
        mount_barred = build_mount_barred_usages(modules)
    if mount_barred is None:
        return {}, "the install's item usage sets could not be read, so a longbow cannot be told from a bow"
    # price() skips a usage that is not MeleeWeapon (a pilum's TwoHandedPolearm_Thrown), so the thrown
    # weapons are found from the descriptions the item matches.
    thrown = {iid for iid, p in priced.items()
              if any("MeleeWeapon" not in d.flags for d in mc.matching_descriptions(cat, p.item))}
    return ger.kit_weapon_outputs(classes, launchers, {**priced, **ph_priced}, mount_barred, thrown), None


# The files tools/generate_placeholder_weapons.py writes into the repo module (a test pins the names to
# the generator's). The taom_ph_ weapons are not in the install, so the melee gate reads them from the
# tree it validates.
PLACEHOLDER_DIR = "placeholder_weapons"
PLACEHOLDER_PIECES = "ph_crafting_pieces.xml"
PLACEHOLDER_ITEMS = "ph_items.xml"
PLACEHOLDER_DESCRIPTIONS = "ph_weapon_descriptions.xslt"
# A placeholder blade is generated from its donor's, so a restat of the blade piece is overwritten by the
# next generator run: the donor is restatted first, then the placeholders are regenerated from it.
_PLACEHOLDER_REPAIR = ("Repair: a taom_ph_ weapon is generated, so restat its donor "
                       "(python tools/restat_melee_blades.py) and then run "
                       "python tools/generate_placeholder_weapons.py --apply, then --verify")
_XSL_TEMPLATE = "{http://www.w3.org/1999/XSL/Transform}template"
_PH_DESCRIPTION_MATCH_RE = re.compile(r"WeaponDescription\[@id='([^']+)'\]/AvailablePieces")


def _placeholder_items(path: Path) -> dict:
    """{item id: melee_catalogue.Item} of a placeholder items file, read the way
    melee_catalogue.load_items reads the Armory's."""
    import melee_catalogue as mc
    items = (mc.item_from_node(node, "ph") for node in ET.parse(str(path)).getroot().iter("CraftedItem"))
    return {item.id: item for item in items if item is not None}


def _placeholder_description_pieces(path: Path) -> dict:
    """{WeaponDescription id: blade ids} that the description sheet adds to AvailablePieces.
    A missing sheet adds nothing, and the blades then fail to price with that reason."""
    out = {}
    if not path.is_file():
        return out
    for template in ET.parse(str(path)).getroot().iter(_XSL_TEMPLATE):
        match = _PH_DESCRIPTION_MATCH_RE.fullmatch(template.get("match") or "")
        if match:
            out.setdefault(match.group(1), set()).update(
                p.get("id") for p in template.iter("AvailablePiece") if p.get("id"))
    return out


def price_placeholders(cat, ph_dir: Path) -> tuple:
    """(priced, problems): each placeholder of the tree priced against a COPY of the Armory
    catalogue, the way tools/generate_placeholder_weapons.py price_new prices it, but from the
    files it wrote: the cloned blades, the items and the sheet that makes each blade available to its
    weapon description. `problems` is [(file, entry id, reason)], one per file that would not read
    and per item that would not price, so a placeholder the gate could not judge is said, not
    skipped. A tree with no placeholder items file gives ({}, [])."""
    import dataclasses
    import melee_catalogue as mc
    import melee_damage as md
    items_file = ph_dir / PLACEHOLDER_ITEMS
    if not items_file.is_file():
        return {}, []
    problems = []

    def read(name, reader):
        try:
            return reader(ph_dir / name)
        except (ET.ParseError, OSError) as exc:
            problems.append((name, name, f"{name} would not read ({exc})"))
            return {}

    pieces = read(PLACEHOLDER_PIECES, md.parse_crafting_pieces)
    items = read(PLACEHOLDER_ITEMS, _placeholder_items)
    available = read(PLACEHOLDER_DESCRIPTIONS, _placeholder_description_pieces)
    if problems:
        return {}, problems
    copy = dataclasses.replace(cat, pieces={**cat.pieces, **pieces}, descriptions=dict(cat.descriptions),
                               items={**cat.items, **items})
    for did, blades in available.items():
        if did in copy.descriptions:
            copy.descriptions[did] = dataclasses.replace(
                copy.descriptions[did], available=copy.descriptions[did].available | frozenset(blades))
    priced = {}
    for iid, item in sorted(items.items()):
        try:
            priced[iid] = mc.price(copy, item)
        except (mc.CatalogueError, md.MeleeDamageError) as exc:
            problems.append((PLACEHOLDER_ITEMS, iid, str(exc)))
    return priced, problems


def couchable_item_ids(modules: Path, ph_dir: Path) -> set:
    """The item ids that can be couched, from the priced usages of the Armory, vanilla and the
    placeholders of the tree at ph_dir (the validator's own pricing). The one source for the slot
    rule: tools/rebalance_troops.py --main-weapon-slots and TROOP_MAIN_WEAPON_NOT_ITEM0 both call it,
    so they cannot disagree on a lance. An item the catalogue cannot price is not couchable here, and
    the pricing failures of the placeholders, the Armory and vanilla are dropped, not reported."""
    import melee_catalogue as mc
    cat, priced = _armory_catalogue(Path(modules))
    ph_priced, _problems = price_placeholders(cat, Path(ph_dir))
    return mc.couchable_ids({**_vanilla_priced(Path(modules)), **priced, **ph_priced})


def melee_pass_rows(troops, priced, spec, shields=frozenset()):
    """(kits, carried) for the melee ladder gate, rows built the way tools/restat_melee_blades.py
    prices a troop. The craft key stands where the culture was, because a troop id prefix can pick
    the row (the Black Numenoreans are filed under mordor but forge at their own craft), and the
    attack flags are the dominant ones, because a spear whose thrust out-damages its swing takes its
    class top from the thrust. Rows from t.culture and the raw damage flags judge a troop against a
    different weapon than the restat arms it with. `carried` ends with (carrier tier, craft key) so
    blow_findings holds an ordinary weapon to the tier limit of its carrier. A troop that carries one
    of `shields` is priced on the modes a shield allows (melee_catalogue.Priced.with_shield), as
    tools/fix_melee_ladder.py does: a spear behind a shield only thrusts."""
    import sys as _sys
    _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import melee_ladder as ml
    kits, carried = [], []
    for t in troops:
        craft = ml.craft_key(t.id, t.culture, spec)
        # One best weapon per battle set. The engine draws each slot from its own set, so a spawn
        # carries the weak set's weapon about as often as the strong one's: the under check reads the
        # WEAKEST set, the over check and the ceiling the best (#1242). A shield is judged per set.
        per_set = []
        for items in getattr(t, "battle_sets", (t.items,)):
            shielded = any(i in shields for i in items)
            held = {i: (priced[i].with_shield() if shielded else priced[i]) for i in items if i in priced}
            if held:
                # A tie names the smallest id, as analyze_melee_ladder.py does (#1379).
                dps, iid = min(((p.best_dps, i) for i, p in held.items()), key=lambda b: (-b[0], b[1]))
                per_set.append((dps, iid, held[iid]))
        if per_set:
            best = min(per_set, key=lambda r: (-r[0], r[1]))
            worst = min(per_set, key=lambda r: (r[0], r[1]))
            rows = [(best, ())] if worst[0] == best[0] else [(worst, ("under",)), (best, ("over",))]
            for (dps, iid, p), only in rows:
                kits.append((t.id, craft, t.tier, iid, dps, p.blade_piece, p.class_template,
                             *ml.dominant_flags(p.class_template, p.swing_damage, p.thrust_damage,
                                                p.swing_dps, p.thrust_dps, spec), *only))
        shielded = any(i in shields for i in t.items)
        held = {i: (priced[i].with_shield() if shielded else priced[i]) for i in t.items if i in priced}
        for i in sorted(held):
            p = held[i]
            carried.append((t.id, i, p.class_template, p.blade_piece, p.swing_damage,
                            p.thrust_damage, p.swing_dps, p.thrust_dps, t.tier, craft))
    return kits, carried


# The severity of WORN_ARMOUR_CEILING, and of the "(tooling)" issue that stands in for the whole worn
# armour pass when the curve module cannot be imported. They share one constant on purpose: that
# import failure means the ceiling was not checked, so it must never be softer than the ceiling. A
# WARNING here while the ceiling is an ERROR would let a broken import pass the commit hook.
# TRANSITIONAL: a WARNING until every contributor has the rewritten Armory. The validator reads the
# Armory installed on the machine, so an ERROR blocks the commits of anyone still on the pre-#1271
# Armory. The flip step in docs/features/armor-balance.md ("The apply sequence") says what
# changes with this line: set it to Severity.ERROR and add `--code WORN_ARMOUR_CEILING` to BOTH
# .claude/hooks/check-moduledata-validation.sh and .githooks/pre-commit. CommitGateCoverageTests
# (_error_codes) reads this constant, so it fails until the first names the code; CodeList in
# test_githooks_pre_commit.py fails until the second matches the first. WORN_ARMOUR_FLOOR stays a WARNING.
WORN_ARMOUR_CEILING_SEVERITY = Severity.WARNING

# A WARNING while launcher troops remain whose ranged ladder cell sits under a melee skill: values
# never cross from melee to launcher, so those need a decision on the ladder or the melee curve
# (#343), and `rebalance_troops.py --fix-purpose` leaves them. Once that count is zero, set this to
# Severity.ERROR and add `--code TROOP_SKILL_KIT_MISMATCH` to .claude/hooks/check-moduledata-validation.sh
# and .githooks/pre-commit (CommitGateCoverageTests reads this constant).
TROOP_SKILL_KIT_MISMATCH_SEVERITY = Severity.WARNING

# ENLISTMENT_KIT_RANK_REGRESSION judges the shipped kits on the armour and weapon values of the
# installed Armory, so it is TRANSITIONAL like the ceiling above: an ERROR would block every
# contributor whose Armory predates #1271. Flip it the same way, with the ceiling.
ENLISTMENT_KIT_RANK_CODE = "ENLISTMENT_KIT_RANK_REGRESSION"
ENLISTMENT_KIT_RANK_SEVERITY = Severity.WARNING
ENLISTMENT_KITS_REL = "equipmentsets/taom_enlistment_equipment.xml"


# --------------------------------------------------------------------------- #
# Validator                                                                 #
# --------------------------------------------------------------------------- #
class Validator:
    # extra_ref_roots: ModuleData folders of OTHER modules TAOM authors into
    # (LOTRLOME_Armory). They are swept for broken cross-references ONLY -- the
    # schema contracts (duplicate ids, civilian equipmentType, enums) describe
    # TAOM's own files, and applying them to a foreign module would report
    # defects against a repo this validator does not own.
    def __init__(self, moduledata, schemas: list, registries: Registries, extra_ref_roots=None,
                 game_modules=None, shipped_troop_ids_file=None):
        self.moduledata = Path(moduledata)
        # TROOP_ID_REMOVED runs only when the caller names the baseline file; a scratch
        # ModuleData in a test has no shipped ids to lose.
        self.shipped_troop_ids_file = shipped_troop_ids_file
        # The install's Modules folder for the install-priced passes (MELEE_LADDER_INVERSION).
        # None falls back to the tool's own default install.
        self.game_modules = Path(game_modules) if game_modules else None
        self.schemas = schemas
        self.reg = registries
        requested = [Path(r) for r in (extra_ref_roots or [])]
        self.extra_ref_roots = [r for r in requested if r.exists()]
        # A root that silently vanished is the dangerous case: the sweep quietly
        # shrinks back to TAOM-only and the run still prints PASS, which is exactly
        # the under-coverage state this sweep was added to end. Record it so the
        # caller can say so out loud -- never drop it on the floor.
        self.missing_ref_roots = [r for r in requested if not r.exists()]

    # -- public ----------------------------------------------------------- #
    def run(self) -> list:
        issues = []
        issues += self._ref_sweep()
        issues += self._broken_roster_refs()
        issues += self._broken_settlement_xslt_refs()
        issues += self._schema_checks()
        issues += self._duplicate_item_defs()
        issues += self._education_coverage()
        issues += self._landless_cultures()
        issues += self._settlement_economy_floor()
        issues += self._settlement_assignment_drift()
        issues += self._fortifications_without_villages()
        issues += self._harness_family_types()
        issues += self._mounted_dwarves()
        issues += self._creature_gear_obtainable()
        issues += self._armour_slot_coverage()
        issues += self._weapon_slot_coverage()
        issues += self._troop_purpose()
        issues += self._townsfolk_without_battle_roster()
        issues += self._troop_ids_removed()
        issues += self._upgrade_skill_regressions()
        issues += self._upgrade_armour_regressions()
        issues += self._cross_culture_armour_inversions()
        issues += self._worn_armour_limits()
        issues += self._enlistment_kit_rank_regressions()
        issues += self._armour_mesh_tier_ladder()
        issues += self._top_tier_armour_worn_low()
        issues += self._band_clone_source_worn_low()
        issues += self._armour_colour_clashes()
        issues += self._lord_armour_range()
        issues += self._upgrade_tier_collapse()
        issues += self._ranged_ladder_inversions()
        issues += self._melee_ladder_inversions()
        issues.sort(key=lambda i: i.sort_key())
        return issues


    # -- MELEE_LADDER_INVERSION -------------------------------------------- #
    # A troop armed outside the sustained-damage band its tier and kingdom call for
    # (tools/melee_ladders.json). The unit is DPS, not one blow, because a lighter blade that
    # swings faster out-damages a heavier one and ranking on the displayed damage number gets
    # those backwards: 10 of the 49 apparent line regressions measured on 2026-09-20 were
    # weapons trading weight for speed, not faults. The ladder was flat before #631 (median
    # best-DPS by tier 66, 64, 66, 67, 69, 69, 81, 82, 82, 69, a climb of 1.04x against
    # vanilla's 2.23x over five tiers), so troop tier barely changed melee output at all.
    # Weapon stats are SIMULATED from the crafting pieces rather than stored, so this needs the
    # install and is skipped, never faked, without it. The same pure function (melee_ladder.findings)
    # drives the gate, tools/analyze_melee_ladder.py and tools/fix_melee_ladder.py. Only the gate
    # prices vanilla weapons and scores each battle set (#1242), so a vanilla finding names no fixer.
    # Warns rather than errors because the Armory is unversioned: a reinstall can revert the
    # weapon half of the fix while the rosters stay correct, and that must not block a commit.
    def _melee_ladder_inversions(self) -> list:
        import sys as _sys
        _sys.path.insert(0, str(Path(__file__).resolve().parent))
        code = "MELEE_LADDER_INVERSION"
        spec_rel = "tools/melee_ladders.json"
        try:
            import melee_ladder as ml
            import melee_catalogue as mc
            import analyze_melee_ladder as mr
        except ImportError as exc:
            return [Issue(
                severity=Severity.WARNING, code=code, file=spec_rel, line=0, entry_id="(tooling)",
                message=(f"the melee ladder tools cannot be imported ({exc}), so no troop's melee "
                         "output was checked. Not checked is not clean."),
            )]
        modules = self.game_modules or mr.MODULES
        if not modules.is_dir():
            return []   # no install: skipped, and the caller already reports install-gated passes
        try:
            spec = ml.load_spec()
        except ml.LadderError as exc:
            return [Issue(
                severity=Severity.WARNING, code=code, file=spec_rel, line=0, entry_id="(spec)",
                message=(f"the melee ladder spec cannot be used ({exc}), so no troop's melee output "
                         "was checked. Restore it from git rather than deleting the check."),
            )]
        try:
            # The troops of the tree being validated, never the repo's: a --moduledata run
            # must report on its own files. A tree with no troops/ folder checks nothing,
            # and then the Armory is not priced at all.
            troops_dir = self.moduledata / "troops"
            troops = mr.load_troops(troops_dir) if troops_dir.is_dir() else []
            cat, priced = _armory_catalogue(modules) if troops else (None, {})
            # The catalogue leaves TAOM's placeholder sheets out (#1372): price the taom_ph_ placeholders
            # from this tree's own files (#1271), so the troops that carry them are judged like any other
            # weapon and a registration the tree lost is not hidden by a deployed copy.
            ph_priced, ph_problems = (price_placeholders(cat, self.moduledata / PLACEHOLDER_DIR)
                                      if troops else ({}, []))
            # A troop that carries a vanilla weapon is judged like any other (#1242); an Armory item
            # of the same id wins.
            vanilla = _vanilla_priced(modules) if troops else {}
            own = {**priced, **ph_priced}
            # No tool restats or swaps a vanilla weapon, so its findings name a hand repair.
            vanilla_only = frozenset(vanilla.keys() - own.keys())
            priced = {**vanilla, **own}
        except (mc.CatalogueError, mr.AnalysisError, OSError) as exc:
            return [Issue(
                severity=Severity.WARNING, code=code, file=spec_rel, line=0, entry_id="(install)",
                message=f"the Armory could not be priced ({exc}), so no troop's melee output was checked",
            )]
        # Judged on the Armory and the placeholders alone: vanilla prices must not hide an Armory
        # that priced nothing.
        if not own or not troops:
            return [Issue(
                severity=Severity.WARNING, code=code, file=spec_rel, line=0, entry_id="(install)",
                message=("no melee weapon or no troop was loaded, so this pass checked nothing. "
                         "A gate that quietly checks nothing reads exactly like a clean run."),
            )]

        issues = []
        for file, entry, reason in ph_problems:
            issues.append(Issue(
                severity=Severity.WARNING, code=code,
                file=self._rel(self.moduledata / PLACEHOLDER_DIR / file), line=0, entry_id=entry,
                message=(f"placeholder {entry} could not be priced ({reason}), so no troop that carries "
                         "it was judged. Regenerate it: python tools/generate_placeholder_weapons.py "
                         "--apply, then --verify"),
            ))
        for stale in ml.stale_exemptions({t.id for t in troops}, spec):
            issues.append(Issue(
                severity=Severity.WARNING, code=code, file=spec_rel, line=0, entry_id=stale,
                message=(f'exempt_troops names "{stale}", which no longer exists. A stale allowlist '
                         "entry silently skips nothing and reads as a clean run; remove it."),
            ))

        def repair(item: str, armory_repair: str) -> str:
            if item in ph_priced:
                return _PLACEHOLDER_REPAIR
            if item in vanilla_only:
                return ("Repair: a vanilla weapon, which no tool restats or swaps: give its carriers an "
                        f"in-band Armory weapon by hand, or exempt the troop in {spec_rel} exempt_troops "
                        "with a reason (#1242)")
            return armory_repair

        by_id = {t.id: t for t in troops}
        kits, carried = melee_pass_rows(troops, priced, spec, _shield_ids(modules))
        for f in ml.findings(kits, spec, min_gap=1.0):
            troop = by_id.get(f.troop)
            issues.append(Issue(
                severity=Severity.WARNING, code=code,
                file=self._rel(Path(troop.path)) if troop and troop.path else "troops",
                line=0, entry_id=f.troop,
                message=f.describe() + ". " + repair(f.item,
                    "Repair: python tools/fix_melee_ladder.py (dry-run, then "
                    "--apply); where the culture owns no weapon in band the fix is a restat of "
                    "the blade piece, not a roster swap. Deliberate exceptions go in "
                    f"{spec_rel} exempt_troops with a reason (#631)"),
            ))
        # One blow and sustained damage per class and tier (class_limits scaled by tier_limit). A hero
        # blade is judged against its hero limit, the class limit plus its maker group's bonus.
        for b in ml.blow_findings(carried, spec):
            issues.append(Issue(
                severity=Severity.WARNING, code="MELEE_BLOW_CEILING", file=spec_rel, line=0,
                entry_id=b.item,
                message=b.describe() + ". " + repair(b.item,
                    "Repair: python tools/restat_melee_blades.py (dry-run, then "
                    "--apply) lowers the blade to the limit; a hero weapon goes in "
                    f"{spec_rel} hero_blades"),
            ))
        return issues

    # -- helpers ---------------------------------------------------------- #
    def _xml_files(self):
        yield from sorted(self.moduledata.rglob("*.xml"))

    def _extra_ref_files(self):
        for root in self.extra_ref_roots:
            yield from sorted(root.rglob("*.xml"))

    def _rel(self, path: Path) -> str:
        try:
            return path.relative_to(self.moduledata).as_posix()
        except ValueError:
            pass
        # Foreign module: prefix with the module name. A bare
        # "LOTRLOME_items/rhun/head_armors.xml" reads as a TAOM path and sends
        # the reader to the wrong repo -- and that file is not even in git.
        for root in self.extra_ref_roots:
            try:
                inner = path.relative_to(root).as_posix()
            except ValueError:
                continue
            # `or root.name` covers a root sitting at a drive root, where
            # pathlib gives the parent an empty name and the label would
            # degrade to a bare "/inner/path" naming no module at all.
            return f"{root.parent.name or root.name}/{inner}"
        return str(path)

    def _schema_for(self, rel: str):
        for s in self.schemas:
            if any(fnmatch.fnmatch(rel, g) for g in s.applies_to):
                return s
        return None

    @staticmethod
    def _read(path: Path) -> str:
        # utf-8-sig, not utf-8: the Armory sweep newly reads files authored by
        # other tools, 2 of which carry a BOM. Per tools/README.md "XML I/O
        # convention". Harmless on non-BOM files; keeps a stray U+FEFF out of
        # the first match for any future anchored pattern.
        return path.read_text(encoding="utf-8-sig", errors="ignore")

    # -- pass 1: cross-reference sweep ------------------------------------ #
    def _ref_sweep(self) -> list:
        issues = []
        active = [k for k in REF_KINDS if getattr(self.reg, k.registry_attr)]
        for path in itertools.chain(self._xml_files(), self._extra_ref_files()):
            rel = self._rel(path)
            # A commented-out row is not a live ref: it would fail a good channel and the commit gates.
            text = _blank_comments(self._read(path))
            schema = self._schema_for(rel)
            entry_el = schema.entry_element if schema else None
            id_attr = schema.id_attribute if schema else "id"
            line_entry = self._entry_by_line(text, entry_el, id_attr) if entry_el else {}
            for kind in active:
                if rel in kind.skip_files:
                    continue
                registry = getattr(self.reg, kind.registry_attr)
                for m in kind.pattern.finditer(text):
                    ref = m.group(1)
                    if ref in kind.allow or ref in registry:
                        continue
                    line = _lineno(text, m.start())
                    issues.append(Issue(
                        severity=kind.severity, code=kind.code, file=rel, line=line,
                        entry_id=line_entry.get(line, ""),
                        message=f'{kind.label} "{kind.prefix}{ref}" does not resolve to any known {kind.label}',
                    ))
        return issues

    # -- BROKEN_ROSTER_REF -------------------------------------------------- #
    # An <EquipmentSet id> naming no defined <EquipmentRoster> null-dereferences inside the
    # NPCCharacters load, and the engine's empty catch then stops every character after it in the
    # merged document from loading, with no crash at the typo (RCA 2026-10-04 M3). The refs are not
    # prefixed, so REF_KINDS cannot sweep them, and 778 of them sit in lords.xslt, which
    # _xml_files never reads. Roster ids come from TAOM, vanilla, the Armory and TAOM_Map.
    def _broken_roster_refs(self) -> list:
        known = self.reg.equipment_rosters
        if not known:
            return []   # no install: the registry is unavailable, and the caller reports the skip
        issues = []
        files = itertools.chain(self._xml_files(), self._extra_ref_files(),
                                sorted(self.moduledata.rglob("*.xslt")))
        for path in files:
            text = _blank_comments(self._read(path))
            rel = self._rel(path)
            line_entry = None
            for m in self._EQSET_REF_RE.finditer(text):
                ref = m.group(1)
                if ref in known:
                    continue
                if line_entry is None:
                    line_entry = self._entry_by_line(text, "NPCCharacter", "id")
                line = _lineno(text, m.start())
                issues.append(Issue(
                    severity=Severity.ERROR, code="BROKEN_ROSTER_REF", file=rel, line=line,
                    entry_id=line_entry.get(line, ""),
                    message=f'<EquipmentSet id="{ref}"> does not resolve to any known <EquipmentRoster>',
                ))
        return issues

    # -- BROKEN_SETTLEMENT_REF in TAOM's own XSLT ----------------------------------------------- #
    # spclans.xslt, spkingdoms.xslt and spcultures.xslt write their home settlements as element text
    # (<xsl:attribute name="initial_home_settlement">Settlement.castle_EN6</xsl:attribute>), which the
    # attribute-only sweep cannot see, so a channel missing one of those towns passed the pair check.
    def _broken_settlement_xslt_refs(self) -> list:
        known = self.reg.settlements
        if not known:
            return []   # no install: the registry is unavailable, and the caller reports the skip
        issues = []
        for path in sorted(self.moduledata.rglob("*.xslt")):
            text = _blank_comments(self._read(path))
            rel = self._rel(path)
            for m in _SETTLEMENT_XSLT_RE.finditer(text):
                ref = m.group(1)
                if ref in known:
                    continue
                issues.append(Issue(
                    severity=Severity.ERROR, code="BROKEN_SETTLEMENT_REF", file=rel,
                    line=_lineno(text, m.start(1)), entry_id="",
                    message=f'settlement "Settlement.{ref}" does not resolve to any known settlement',
                ))
        return issues

    def _entry_by_line(self, text: str, entry_el: str, id_attr: str) -> dict:
        """Best-effort map of line number -> owning entry id, for attribution.

        Handles both single-line and multi-line element opens (TAOM troop files
        spread NPCCharacter attributes across many lines)."""
        result = {}
        open_re = re.compile(r"<" + re.escape(entry_el) + r"\b")
        id_re = re.compile(r'\b' + re.escape(id_attr) + r'="([A-Za-z0-9_.\-]+)"')
        current = ""
        awaiting = False
        for i, line in enumerate(text.splitlines(), start=1):
            if open_re.search(line):
                awaiting = True
            if awaiting:
                mid = id_re.search(line)
                if mid:
                    current = mid.group(1)
                    awaiting = False
            result[i] = current
        return result

    # -- pass 2: per-schema dup-id / enum / special rules ----------------- #
    def _schema_checks(self) -> list:
        issues = []
        for schema in self.schemas:
            files = self._files_for(schema)
            issues += self._duplicate_ids(schema, files)
            issues += self._enums(schema, files)
            if "civilian_equipment_type" in schema.special_rules:
                issues += self._civilian_rule(files)
        return issues

    def _files_for(self, schema: Schema):
        out = []
        for path in self._xml_files():
            if any(fnmatch.fnmatch(self._rel(path), g) for g in schema.applies_to):
                out.append(path)
        return out

    def _duplicate_ids(self, schema: Schema, files) -> list:
        entry_re = re.compile(
            r"<" + re.escape(schema.entry_element) + r"\b[^>]*?\b"
            + re.escape(schema.id_attribute) + r'="([^"]+)"', re.S)
        seen = defaultdict(list)
        for path in files:
            text = self._read(path)
            for m in entry_re.finditer(text):
                seen[m.group(1)].append((self._rel(path), _lineno(text, m.start())))
        issues = []
        for entry_id, locs in seen.items():
            if len(locs) > 1:
                where = "; ".join(f"{f}:{ln}" for f, ln in locs)
                issues.append(Issue(
                    severity=Severity.ERROR, code=schema.duplicate_code,
                    file=locs[0][0], line=locs[0][1], entry_id=entry_id,
                    message=f'{schema.entry_element} id "{entry_id}" defined {len(locs)} times ({where})',
                ))
        return issues

    def _enums(self, schema: Schema, files) -> list:
        issues = []
        for attr, allowed in schema.enums.items():
            allowed_set = set(allowed)
            attr_re = re.compile(r'\b' + re.escape(attr) + r'="([^"]+)"')
            for path in files:
                text = self._read(path)
                line_entry = self._entry_by_line(text, schema.entry_element, schema.id_attribute)
                for m in attr_re.finditer(text):
                    val = m.group(1)
                    if val not in allowed_set:
                        line = _lineno(text, m.start())
                        issues.append(Issue(
                            severity=Severity.WARNING, code="INVALID_ENUM",
                            file=self._rel(path), line=line,
                            entry_id=line_entry.get(line, ""),
                            message=f'{attr}="{val}" is not one of {sorted(allowed_set)}',
                        ))
        return issues

    _ROSTER_RE = re.compile(
        r'<EquipmentRoster\b[^>]*\bid="([^"]+)"[^>]*>(.*?)</EquipmentRoster>', re.S)
    _EQSET_OPEN_RE = re.compile(r"<EquipmentSet\b[^>]*?>")

    @staticmethod
    def _is_civilian_roster(roster_id: str) -> bool:
        """Demonstrably-civilian roster id markers. `_civ` catches `_civilian_`;
        `child_template_` catches the child rosters (taom_child_equipment_templates.xml
        is 114/114 Civilian-tagged). The education templates (`child_education_*`,
        0/784 tagged) use a different, unconfirmed convention and are deliberately
        NOT treated as civilian, to avoid 784 false positives (Codex review
        2026-05-30 -- documented scope gap in docs/features/moduledata-validation.md)."""
        if "child_education" in roster_id:
            return False
        return "_civ" in roster_id or "child_template" in roster_id

    def _civilian_rule(self, files) -> list:
        """Civilian standalone rosters must tag EVERY EquipmentSet as Civilian.
        Mirrors .claude/rules/xml-data.md 'EquipmentRosters Schema'."""
        issues = []
        for path in files:
            text = self._read(path)
            for m in self._ROSTER_RE.finditer(text):
                roster_id, body = m.group(1), m.group(2)
                if not self._is_civilian_roster(roster_id):
                    continue
                untagged = [s for s in self._EQSET_OPEN_RE.findall(body)
                            if 'equipmentType="Civilian"' not in s]
                if untagged:
                    issues.append(Issue(
                        severity=Severity.WARNING, code="MISSING_CIVILIAN_TYPE",
                        file=self._rel(path), line=_lineno(text, m.start()),
                        entry_id=roster_id,
                        message=f'civilian roster "{roster_id}" has {len(untagged)} EquipmentSet(s) missing equipmentType="Civilian"',
                    ))
        return issues

    # -- pass 3: duplicate item definitions across folders ---------------- #
    def _duplicate_item_defs(self) -> list:
        issues = []
        for item_id, files in self.reg.item_def_files.items():
            uniq = sorted(set(files))
            if len(uniq) > 1:
                issues.append(Issue(
                    severity=Severity.WARNING, code="DUPLICATE_ITEM_DEF",
                    file=uniq[0], line=0, entry_id=item_id,
                    message=f'item "{item_id}" is defined in {len(uniq)} files ({"; ".join(uniq)}) — engine silently shadows one',
                ))
        return issues

    # -- pass 4: age-8 education template coverage ------------------------- #
    # The v1.4.7 engine resolves child_education_templates_stage_2_page_0_
    # branch_{0-5}_{culture.StringId} at the age-8 education stage and
    # dereferences the result WITHOUT a null guard (EducationCampaignBehavior.
    # GetSpecialCharacterPropertiesForOption). A main culture missing any of the
    # six templates is a guaranteed CTD when a child of that culture turns 8
    # (#354: lothlorien, umbar, goblin, mistymountainorcs all shipped without).
    _EDUCATION_BRANCHES = 6

    def _education_coverage(self) -> list:
        if not self.reg.npccharacters:
            return []  # degraded mode (no game install): registry unavailable
        path = self.moduledata / "taom_spcultures.xml"
        if not path.exists():
            return []
        # Mask comments but keep newlines so line attribution stays accurate.
        raw = self._read(path)
        text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), raw)
        rel = self._rel(path)
        issues = []
        for m in re.finditer(r"<Culture\b([^>]*?)/?>", text, re.S):
            attrs = m.group(1)
            if not re.search(r'\bis_main_culture="true"', attrs):
                continue
            idm = re.search(r'\bid="([A-Za-z0-9_.\-]+)"', attrs)
            if not idm:
                continue
            cid = idm.group(1)
            missing = [
                b for b in range(self._EDUCATION_BRANCHES)
                if f"child_education_templates_stage_2_page_0_branch_{b}_{cid}"
                not in self.reg.npccharacters
            ]
            if missing:
                issues.append(Issue(
                    severity=Severity.ERROR, code="MISSING_EDUCATION_TEMPLATES",
                    file=rel, line=_lineno(text, m.start()), entry_id=cid,
                    message=(
                        f'main culture "{cid}" is missing stage_2 education character '
                        f'template(s) for branch(es) {", ".join(map(str, missing))} '
                        f'(child_education_templates_stage_2_page_0_branch_N_{cid}) — '
                        f"age-8 child education CTDs on a null tutor template (#354)"
                    ),
                ))
        return issues

    # -- pass 4b: cultures whose lords have nowhere to spawn ---------------- #
    # Vanilla HeroSpawnCampaignBehavior.SpawnLordParty ends with an unguarded
    #     if (settlement == null) settlement = Settlement.All.First(x => x.Culture == hero.Culture);
    # reached whenever the hero's map faction has no InitialHomeSettlement. Vanilla
    # is safe there because every Calradian culture owns land; TAOM is not, because
    # TAOM_Map/settlements.xslt deletes every vanilla settlement and its 988
    # replacements do not cover all 38 defined cultures. A landless culture on a
    # Lord-occupation hero is therefore a latent CTD on the daily clan tick
    # (crash 099f650c, 2026-08-04). Patch65 catches it at runtime; this catches it
    # before it ships.
    #
    # Scope is TAOM's own ModuleData, matching the validator's stated contract.
    # Vanilla-inherited factions are Patch65's problem, not a TAOM data defect.
    _LORD_OCCUPATIONS = ("Lord",)
    # Landless by design — every entry is unreachable through the crash path, or
    # known-and-accepted. Adding to this list is a deliberate act: state why.
    _LANDLESS_BY_DESIGN = {
        # Bandit heroes are Occupation.Bandit, and GetBestAvailableCommander filters
        # on Occupation.Lord — they can never reach the throwing line.
        "looters", "sea_raiders", "mountain_bandits", "forest_bandits",
        "desert_bandits", "steppe_bandits",
        # Creature Bandits (#692): the spider brood, vanilla looters' shape. No heroes at all
        # (its troops are hidden Occupation.Bandit creatures) and a valid initial_home_settlement.
        "mirkwood_spiders",
        # Creature Bandits troll bands (#694): the same shape, hidden Occupation.Bandit trolls.
        "wild_trolls",
        # Vanilla placeholder culture; carried by no TAOM lord or clan.
        "neutral_culture",
        # Vanilla minor-faction cultures TAOM inherits but never re-cultured
        # (ghilman/darshi, skolderbrotva/nord, forest_people/vakken). All three
        # clans keep a valid initial_home_settlement, so vanilla never reaches the
        # First(); Patch65 covers them if a mod ever re-parents their lords.
        "darshi", "nord", "vakken",
    }
    _FACTION_DEF_RE = re.compile(r"<(?:Faction|Kingdom)\b([^>]*?)/?>", re.S)
    _NPC_DEF_ATTRS_RE = re.compile(r"<NPCCharacter\b([^>]*?)/?>", re.S)
    _CULTURE_REF_ATTR_RE = re.compile(r'\bculture="Culture\.([A-Za-z0-9_.\-]+)"')
    _OCCUPATION_ATTR_RE = re.compile(r'\boccupation="([A-Za-z]+)"')

    def _landless_cultures(self) -> list:
        if not self.reg.settled_cultures:
            return []  # degraded mode (no game install): registry unavailable

        issues = []
        for path in self._xml_files():
            text = self._read(path)
            rel = self._rel(path)
            for pattern, is_lord_gated in ((self._FACTION_DEF_RE, False),
                                           (self._NPC_DEF_ATTRS_RE, True)):
                for m in pattern.finditer(text):
                    attrs = m.group(1)
                    if is_lord_gated:
                        occ = self._OCCUPATION_ATTR_RE.search(attrs)
                        if not occ or occ.group(1) not in self._LORD_OCCUPATIONS:
                            continue
                    ref = self._CULTURE_REF_ATTR_RE.search(attrs)
                    if not ref:
                        continue
                    culture = ref.group(1)
                    if culture in self.reg.settled_cultures:
                        continue
                    if culture in self._LANDLESS_BY_DESIGN:
                        continue
                    idm = re.search(r'\bid="([A-Za-z0-9_.\-]+)"', attrs)
                    issues.append(Issue(
                        severity=Severity.ERROR, code="LANDLESS_CULTURE",
                        file=rel, line=_lineno(text, m.start()),
                        entry_id=idm.group(1) if idm else "(unnamed)",
                        message=(
                            f'culture "{culture}" owns no settlement in the world — vanilla '
                            f"SpawnLordParty's unguarded Settlement.All.First(culture) throws "
                            f"InvalidOperationException on the daily clan tick for any lord of "
                            f"this culture whose faction has no InitialHomeSettlement "
                            f"(crash 099f650c). Give the culture a settlement, retag the entry, "
                            f"or add it to _LANDLESS_BY_DESIGN with a reason"
                        ),
                    ))
        return issues

    # -- pass 4c: the live map still honours the settlement-economy floor --- #
    # The 2026-08-14 faction-economy pass raised every fief of eight fief-starved
    # cultures in the LIVE TAOM_Map settlements.xml. That file is unversioned, so a
    # module reinstall reverts the whole pass silently and nothing in this repo would
    # notice, the same class of loss the orientation.md "Unversioned modules" trap
    # describes, which closed seven issues in the 2026-08-08 triage. The floor spec is
    # committed at tools/settlement_economy_floor.json and is the single source of
    # truth: the rebalance tool writes from it, this check reads it. Neither restates
    # the numbers.
    _FLOOR_SPEC = Path(__file__).resolve().parent / "settlement_economy_floor.json"
    _FLOOR_KIND_KEY = {"town": "town", "castle": "castle", "village": "hearth"}
    # Read from the writer rather than restated here. Restating them is what created the original
    # defect: the writer clamped a floor to these caps and the checker did not, so a spec value
    # above a cap made the gate demand a number no --apply could ever produce (data-flow agent,
    # 2026-08-14). One source, or they drift again.
    @staticmethod
    @functools.lru_cache(maxsize=1)
    def _floor_caps() -> tuple:
        import importlib.util
        spec_path = Path(__file__).resolve().parent / "rebalance_settlement_prosperity.py"
        spec = importlib.util.spec_from_file_location("_rsp_caps", spec_path)
        mod = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(mod)
        return (("town", mod.PROSPERITY_CAP), ("castle", mod.PROSPERITY_CAP),
                ("hearth", mod.HEARTH_CAP))

    def _settlement_economy_floor(self) -> list:
        if not self._FLOOR_SPEC.exists():
            # A missing spec is a defect, not a pass: the gate exists because the file it guards
            # is unversioned, and a deleted spec disables the gate exactly when it is needed.
            return [Issue(
                severity=Severity.ERROR, code="SETTLEMENT_ECONOMY_FLOOR",
                file="tools/settlement_economy_floor.json", line=0, entry_id="(spec)",
                message=("the committed settlement-economy floor spec is missing, so the gate "
                         "protecting the LIVE TAOM_Map settlements.xml cannot run. Restore it "
                         "from git rather than deleting the check."),
            )]

        spec = json.loads(self._FLOOR_SPEC.read_text(encoding="utf-8-sig"))
        floor = spec.get("floor") or {}
        cultures = set(spec.get("cultures") or ())
        rel = self._rel(self._FLOOR_SPEC)
        if not floor or not cultures:
            return [Issue(
                severity=Severity.ERROR, code="SETTLEMENT_ECONOMY_FLOOR",
                file=rel, line=0, entry_id="(spec)",
                message="the floor spec declares no floor values or no cultures, so it gates nothing.",
            )]

        if not self.reg.settlement_economy:
            # Registry UNAVAILABLE (no game install) is not the same as "loaded and clean".
            # The CLI already exits 2 on a missing install, so stay silent here rather than
            # failing every install-less commit-hook run; the distinction is the point.
            return []

        caps = dict(self._floor_caps())
        observed = {c: 0 for c in cultures}
        issues = []
        for record in self.reg.settlement_economy:
            if record["culture"] not in cultures:
                continue
            observed[record["culture"]] += 1
            key = self._FLOOR_KIND_KEY.get(record["kind"])
            expected = floor.get(key)
            if expected is None:
                continue
            # Clamp exactly as the writer does, so a spec value above a cap asks for what
            # --apply can actually produce instead of failing forever.
            expected = min(expected, caps[key])
            if record["value"] >= expected:
                continue
            attr = "hearth" if key == "hearth" else "prosperity"
            issues.append(Issue(
                severity=Severity.ERROR, code="SETTLEMENT_ECONOMY_FLOOR",
                file=rel, line=0, entry_id=record["id"],
                message=(
                    f'{record["kind"]} of culture "{record["culture"]}" has {attr}='
                    f'{record["value"]:g}, below the committed floor of {expected:g}. The live '
                    f"TAOM_Map settlements.xml is unversioned, so the usual cause is a module "
                    f"reinstall that reverted the 2026-08-14 faction-economy pass. Re-apply with: "
                    f"python tools/rebalance_settlement_prosperity.py "
                    f"--culture-floor-file tools/settlement_economy_floor.json --apply"
                ),
            ))

        # A culture in the spec that matches no settlement means the gate silently covers
        # nothing for it — a retag or a typo'd id, both of which read as a clean run.
        for culture, count in sorted(observed.items()):
            if count == 0:
                issues.append(Issue(
                    severity=Severity.ERROR, code="SETTLEMENT_ECONOMY_FLOOR",
                    file=rel, line=0, entry_id=culture,
                    message=(f'culture "{culture}" is named in the floor spec but owns no '
                             f"settlement in the loaded world, so the floor gates nothing for it. "
                             f"Either the culture was retagged or the id is wrong."),
                ))
        return issues

    # -- pass 4c2: pinned owner and culture still hold in the live map ------ #
    # Mike moved castle_K4 to Khand and castle_FH8 to Abanissa on 2026-10-30 by editing the LIVE
    # TAOM_Map settlements.xml. That file is unversioned, so a reinstall, or an editor save from a
    # copy loaded before the edit, puts the old owner and culture back with nothing to notice it.
    # tools/settlement_assignments.json is the single source: apply_settlement_assignments.py
    # writes from it and this pass reads it. A village carries its own culture attribute, so a
    # bound village is checked against its fortification's pinned culture.
    _ASSIGNMENT_SPEC = Path(__file__).resolve().parent / "settlement_assignments.json"

    def _settlement_assignment_drift(self) -> list:
        rel = "tools/settlement_assignments.json"

        def spec_issue(message, entry_id="(spec)"):
            return Issue(severity=Severity.ERROR, code=ASSIGNMENT_DRIFT_CODE, file=rel, line=0,
                         entry_id=entry_id, message=message)

        if not self._ASSIGNMENT_SPEC.exists():
            return [spec_issue("the committed settlement assignment spec is missing, so nothing "
                               "guards the pinned owners and cultures in the LIVE TAOM_Map "
                               "settlements.xml. Restore it from git rather than deleting the check.")]
        spec = json.loads(self._ASSIGNMENT_SPEC.read_text(encoding="utf-8-sig"))
        pins = spec.get("settlements") or {}
        village_pins = spec.get("villages") or {}
        if not pins and not village_pins:
            return [spec_issue("the settlement assignment spec pins nothing, so it gates nothing.")]
        if not self.reg.settlement_economy:
            return []  # registry unavailable (no game install); the CLI already exits 2

        fix = "Re-apply with: python tools/apply_settlement_assignments.py --apply"
        world = {r["id"]: r for r in self.reg.settlement_economy}
        issues = []
        for sid, pin in sorted(pins.items()):
            missing = [k for k in ("owner", "culture", "reason") if not str(pin.get(k) or "").strip()]
            if missing:
                issues.append(spec_issue(f"spec entry has no {', '.join(missing)}", sid))
                continue
            record = world.get(sid)
            if record is None or record["kind"] not in ("town", "castle"):
                issues.append(spec_issue("is pinned in the spec but is not a town or castle in the "
                                         "loaded world: the id is wrong or the fief was retired", sid))
                continue
            drift = []
            if record.get("owner") != pin["owner"]:
                drift.append(f'owner is {record.get("owner")}, pinned {pin["owner"]}')
            if record["culture"] != pin["culture"]:
                drift.append(f'culture is {record["culture"]}, pinned {pin["culture"]}')
            if drift:
                issues.append(Issue(
                    severity=Severity.ERROR, code=ASSIGNMENT_DRIFT_CODE, file=self._LIVE_SETTLEMENTS,
                    line=0, entry_id=sid,
                    message=(f"{'; '.join(drift)} ({pin['reason']}). The live map is unversioned, "
                             f"so a reinstall or an editor save from an older copy reverted it. {fix}"),
                ))
        for record in self.reg.settlement_economy:
            pin = pins.get(record.get("bound") or "")
            if record["kind"] != "village" or not pin or not pin.get("culture"):
                continue
            if record["culture"] != pin["culture"]:
                issues.append(Issue(
                    severity=Severity.ERROR, code=ASSIGNMENT_DRIFT_CODE, file=self._LIVE_SETTLEMENTS,
                    line=0, entry_id=record["id"],
                    message=(f'village bound to {record["bound"]} has culture {record["culture"]}, '
                             f'but its fortification is pinned to {pin["culture"]}, so it spawns the '
                             f"old culture's notables and villagers. {fix}"),
                ))
        issues += self._village_type_drift(village_pins, world, fix, spec_issue)
        return issues

    # The pinned production types of villages. The engine's village types are defined in code, so
    # the known set is every type a village of the loaded world carries (TAOM_Map's
    # settlements.xml, whose xslt strips the vanilla settlements), the pinned villages left out: a typo in the spec matches none of
    # them, also when a hand edit put the same typo on the pinned village.
    def _village_type_drift(self, pins, world, fix, spec_issue) -> list:
        known = {r["village_type"] for r in world.values()
                 if r["kind"] == "village" and r.get("village_type") and r["id"] not in pins}
        issues = []
        for vid, pin in sorted(pins.items()):
            missing = [k for k in ("village_type", "reason") if not str(pin.get(k) or "").strip()]
            if missing:
                issues.append(spec_issue(f"village spec entry has no {', '.join(missing)}", vid))
                continue
            record = world.get(vid)
            if record is None or record["kind"] != "village":
                issues.append(spec_issue("is pinned under villages in the spec but is not a village in the "
                                         "loaded world: the id is wrong or the village was retired", vid))
                continue
            if pin["village_type"] not in known:
                issues.append(spec_issue(f'pinned village_type "{pin["village_type"]}" is carried by no unpinned '
                                         f"village of the loaded world, so it is not an engine village type (typo?)", vid))
                continue
            if record.get("village_type") != pin["village_type"]:
                issues.append(Issue(
                    severity=Severity.ERROR, code=ASSIGNMENT_DRIFT_CODE, file=self._LIVE_SETTLEMENTS,
                    line=0, entry_id=vid,
                    message=(f'village_type is {record.get("village_type")}, pinned '
                             f'{pin["village_type"]} ({pin["reason"]}). The live map is unversioned, '
                             f"so a reinstall or an editor save from an older copy reverted it. {fix}"),
                ))
        return issues

    # -- pass 4d: every town and castle has at least one bound village ------ #
    # A fortification no village is bound to starts every campaign with no village
    # trade, no villager parties and no rural notables, and its food runs on the
    # fief alone. town_EW10 and town_EW11 shipped that way until #597 (2026-09-13),
    # and the only thing that noticed was a hand count over the LIVE TAOM_Map
    # settlements.xml, which is unversioned. A warning rather than an error: the
    # fix is a map-editor placement plus a data row, not a commit, and the commit
    # hook cannot see the file it is about anyway.
    # id -> reason. Empty today: castle_G4 (Framsburg) sat here for an hour on 2026-09-13 until the
    # map author placed its two villages the same evening (#597).
    _VILLAGELESS_BY_DESIGN = {}
    _LIVE_SETTLEMENTS = "Modules/TAOM_Map/ModuleData/settlements.xml"

    def _fortifications_without_villages(self) -> list:
        if not self.reg.settlement_economy:
            return []  # registry unavailable (no game install); the CLI already exits 2
        villages_of = {}
        for r in self.reg.settlement_economy:
            if r["kind"] == "village" and r.get("bound"):
                villages_of[r["bound"]] = villages_of.get(r["bound"], 0) + 1
        fortifications = {r["id"]: r["kind"] for r in self.reg.settlement_economy
                          if r["kind"] in ("town", "castle")}
        issues = []
        for sid, kind in fortifications.items():
            if villages_of.get(sid) or sid in self._VILLAGELESS_BY_DESIGN:
                continue
            issues.append(Issue(
                severity=Severity.WARNING, code="FORTIFICATION_WITHOUT_VILLAGE",
                file=self._LIVE_SETTLEMENTS, line=0, entry_id=sid,
                message=(f"{kind} has no village bound to it, so it starts every campaign with no "
                         f"village trade, villager parties or rural notables. Place village "
                         f"entities in the map scene and add their rows with "
                         f"tools/add_map_villages.py, rebind a neighbour with "
                         f"tools/rename_map_settlements.py, or add it to _VILLAGELESS_BY_DESIGN "
                         f"with a reason"),
            ))
        # An allowlist entry rots two ways, and both read as a clean run.
        for sid, reason in sorted(self._VILLAGELESS_BY_DESIGN.items()):
            if sid not in fortifications:
                issues.append(Issue(
                    severity=Severity.WARNING, code="FORTIFICATION_WITHOUT_VILLAGE",
                    file=self._LIVE_SETTLEMENTS, line=0, entry_id=sid,
                    message=(f"_VILLAGELESS_BY_DESIGN names a fortification that is not in the "
                             f"loaded world ({reason!r}): the id is wrong or the fief was retired, "
                             f"so the entry covers nothing"),
                ))
            elif villages_of.get(sid):
                issues.append(Issue(
                    severity=Severity.WARNING, code="FORTIFICATION_WITHOUT_VILLAGE",
                    file=self._LIVE_SETTLEMENTS, line=0, entry_id=sid,
                    message=(f"is in the _VILLAGELESS_BY_DESIGN allowlist but now has "
                             f"{villages_of[sid]} bound village(s); remove the entry so the gate "
                             f"covers it again"),
                ))
        return issues

    # -- pass 5: horse-harness family_type integrity ----------------------- #
    # A HorseHarness whose <Armor> omits family_type deserializes to FamilyType 0
    # — the HUMAN family (ArmorComponent.cs:153, monsters.xml legend). The v1.4.7
    # inventory screen compares it against the equipped mount's
    # Monster.FamilyType and returns false with NO user-visible message
    # (SPInventoryVM.IsItemEquipmentPossible, :4112), so the harness is silently
    # unequippable on every mount; a harness placed by an equipment-set XML (which
    # bypasses the VM) is force-unequipped on the next inventory transfer (:3923).
    # Shipped once: starter_cavalry_gondor_horse_armor_a, 2026-05-21 -> 2026-07-29.
    # Scanned as two independent sweeps, NOT one alternation: a single finditer
    # pass is non-overlapping, so an outer <EquipmentRoster> match would swallow
    # its nested <EquipmentSet> blocks and they'd never be checked.
    _EQSET_BLOCK_RE = re.compile(r"<EquipmentSet\b[^>]*?>(.*?)</EquipmentSet>", re.S)
    _EQROSTER_BLOCK_RE = re.compile(r"<EquipmentRoster\b[^>]*?>(.*?)</EquipmentRoster>", re.S)
    _EQ_TAG_RE = re.compile(r"<[Ee]quipment\b[^>]*?/?>", re.S)
    _SLOT_ATTR_RE = re.compile(r'\bslot="([^"]+)"')
    _ITEM_REF_ATTR_RE = re.compile(r'\bid="Item\.([A-Za-z0-9_.\-]+)"')

    def _harness_family_types(self) -> list:
        # No early return on an empty registry. The loop below no-ops on one
        # anyway, and returning here would also skip _harness_pairings, whose
        # MOUNT_WITHOUT_HARNESS check reads repo XML and must survive a missing
        # game install. That early return is what made the first version of the
        # check silently dead.
        issues = []
        for item_id, (family_type, def_file) in sorted(self.reg.harness_family_types.items()):
            if family_type is not None:
                continue
            issues.append(Issue(
                severity=Severity.ERROR, code="MISSING_HARNESS_FAMILY_TYPE",
                file=def_file, line=0, entry_id=item_id,
                message=(
                    f'harness "{item_id}" has no <Armor family_type> — it defaults to 0 '
                    f"(human family), so the inventory screen silently refuses it on every "
                    f"mount; set it to the mount's Monster.family_type (1 for horses)"
                ),
            ))
        return issues + self._harness_pairings()

    def _owner_id(self, text: str, pos: int) -> str:
        """Nearest enclosing NPCCharacter id, else the standalone EquipmentRoster
        that contains pos. Names a finding, and keys _HARNESSLESS_BY_DESIGN, so an
        exemption survives its block moving within the file. Called only when a
        finding is about to be raised, which keeps _ROSTER_RE off the hot path."""
        owner = ""
        for m in _NPC_DEF_RE.finditer(text, 0, pos + 1):
            owner = m.group(1)
        if owner:
            return owner
        if "</EquipmentRoster>" in text:
            for m in self._ROSTER_RE.finditer(text):
                if m.start() <= pos < m.end():
                    return m.group(1)
        return ""

    def _harness_pairings(self) -> list:
        """Every Horse + HorseHarness pair inside one EquipmentSet (or one troop
        EquipmentRoster) must agree on family type, or the engine strips the
        harness the first time the player touches the inventory.

        Also reports MOUNT_WITHOUT_HARNESS for a saddleless mount left unharnessed.
        That check is deliberately NOT gated on self.reg.mount_family_types: the
        registry is built from the INSTALLED modules, so gating it would switch the
        check off in exactly the situation where LOTRLOME_Armory is missing or
        mid-reinstall, and the validator would still print PASS. Slot presence is
        answerable from the repo XML alone, so it stays answerable."""
        issues = []
        for path in self._xml_files():
            raw = self._read(path)
            # Mask comments but keep newlines so line attribution stays accurate.
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), raw)
            rel = self._rel(path)
            # Bail out when the close tag is absent instead of letting the regex look for
            # it. Both patterns REQUIRE the literal close tag, so "no close tag in the
            # file" and "no matches" are the same answer, but the regex arrives at it by
            # scanning the rest of the file from every opening tag. characters/lords.xml
            # has 2,368 self-closing <EquipmentSet .../> and zero </EquipmentSet>, which
            # made that quadratic: 16.5s of the validator's 20.6s total, on a pass that
            # could never report anything. This gates every ModuleData commit, so the cost
            # was paid on each one. Measured 2026-08-31: 20.6s -> 4.1s, identical output.
            if "</EquipmentSet>" in text:
                blocks = [(m.start(), m.group(1)) for m in self._EQSET_BLOCK_RE.finditer(text)]
            else:
                blocks = []
            # A roster is paired as a unit only when it holds equipment directly
            # (the troop-roster shape); one that wraps EquipmentSets is covered by
            # the sweep above, and pairing it whole would cross-pair set 1's mount
            # with set 2's harness.
            if "</EquipmentRoster>" in text:
                blocks += [(m.start(), m.group(1)) for m in self._EQROSTER_BLOCK_RE.finditer(text)
                           if "<EquipmentSet" not in m.group(1)]
            for start, body in blocks:
                slots = {}
                for tag in self._EQ_TAG_RE.finditer(body):
                    ms = self._SLOT_ATTR_RE.search(tag.group(0))
                    mi = self._ITEM_REF_ATTR_RE.search(tag.group(0))
                    if ms and mi and ms.group(1) in ("Horse", "HorseHarness"):
                        slots[ms.group(1)] = mi.group(1)
                mount_id, harness_id = slots.get("Horse"), slots.get("HorseHarness")
                if not mount_id:
                    continue
                if not harness_id:
                    owner = self._owner_id(text, start)
                    if owner not in self._HARNESSLESS_BY_DESIGN:
                        issues.append(Issue(
                            severity=Severity.ERROR, code="MOUNT_WITHOUT_HARNESS",
                            file=rel, line=_lineno(text, start),
                            entry_id=owner or mount_id,
                            message=(
                                f'mount "{mount_id}" is equipped with no HorseHarness in this set. '
                                f"A harness is required beside every Horse slot: on some mounts it "
                                f"carries the rider's seat and not just armour, so an empty slot can "
                                f"leave the rider on bare hide. Fill it in EVERY set of this troop, "
                                f"because the engine draws each slot from an independently chosen "
                                f"set. If this mount genuinely must not carry one, add the owner to "
                                f"_HARNESSLESS_BY_DESIGN with the reason"
                            ),
                        ))
                    continue
                # Past here the check needs the installed-game registry. Without it
                # family types are unknowable, and the slot-presence pass above is
                # all that can honestly be asserted.
                if not self.reg.mount_family_types:
                    continue
                mount_ft = self.reg.mount_family_types.get(mount_id)
                harness_ft = (self.reg.harness_family_types.get(harness_id) or (None, ""))[0]
                # None on either side = unknown (undefined item, unresolved or
                # ambiguous monster, or a harness already reported above).
                if mount_ft is None or harness_ft is None or mount_ft == harness_ft:
                    continue
                issues.append(Issue(
                    severity=Severity.ERROR, code="HARNESS_FAMILY_MISMATCH",
                    file=rel, line=_lineno(text, start), entry_id=harness_id,
                    message=(
                        f'harness "{harness_id}" (family_type={harness_ft}) is paired with '
                        f'mount "{mount_id}" (family_type={mount_ft}) — the engine silently '
                        f"unequips a mismatched harness on the next inventory transfer"
                    ),
                ))
        return issues

    # -- pass 6: dwarves never fight mounted ------------------------------- #
    # The dwarf skeleton is shorter than human and its rider bone is misaligned,
    # so a mounted dwarf spawns INSIDE the horse mesh. TAOM strips the mount for
    # dwarf tournament participants at runtime (Patch46_TournamentDwarfDismount,
    # keyed on race); this is the data-layer half of the same invariant, so a
    # troop revamp or a copy-pasted roster cannot reintroduce the defect.
    #
    # The two knobs are NOT interchangeable, and for a LORD the mount is the only
    # one that matters (decompiled v1.4.7, 2026-08-04):
    #   * CharacterObject.GetFormationClass() (:818-839) overrides the base and,
    #     when IsHero, ignores DefaultFormationClass entirely -- it derives the
    #     formation from live BattleEquipment: a HasHorseComponent item in slot
    #     EquipmentIndex.Horse (== ArmorItemEndSlot, 10) means Cavalry, plus a
    #     bow/crossbow means HorseArcher. So default_group="Infantry" on a lord
    #     holding a horse buys nothing; the mount alone spawns him mounted.
    #   * BasicCharacterObject.GetFormationClass() (:543) returns
    #     DefaultFormationClass, so for a TROOP (non-hero) default_group IS the
    #     battlefield formation.
    #   * For heroes default_group still drives party-screen icons, tooltips and
    #     CharacterCode previews, so a Cavalry-tagged dwarf lord is a visible lie
    #     even when he fights on foot.
    # Hence both are checked: the mount rule is the one that prevents the mesh
    # defect, the default_group rule keeps troops and the UI honest.
    #
    # Scope is a mount a DWARF CHARACTER can reach: their own inline rosters, or a
    # standalone roster they name. Culture-selected player rosters (character
    # creation, career starters) are deliberately out of scope -- no NPCCharacter
    # references them, and every culture ships the same sumpter-horse template.
    #
    # The carve-out is the set DWARF_MOUNT_IDS (the war ram, issue #515, the three
    # WildMesh3D dwarf mounts, #794, and the ram team of the dwarven war chariot). A dwarf on one of them is legal and is genuinely
    # Cavalry, so the group rule relaxes too -- but only for a character who actually
    # carries one, and only for the ids in that set: every OTHER mount he can reach is
    # still reported.
    _DWARF_RACE = "dwarf"
    _MOUNTED_GROUPS = ("Cavalry", "HorseArcher")
    _NPC_BLOCK_RE = re.compile(r"<NPCCharacter\b([^>]*?)(?:/>|>(.*?)</NPCCharacter>)", re.S)
    _RACE_ATTR_RE = re.compile(r'\brace="([A-Za-z0-9_.\-]+)"')
    _GROUP_ATTR_RE = re.compile(r'\bdefault_group="([A-Za-z]+)"')
    _EQSET_REF_RE = re.compile(r'<EquipmentSet\b[^>]*?\bid="([^"]+)"')

    def _mounts_in(self, body: str) -> list:
        """Every Horse-slot item in this block, in document order; empty if footed.
        Matches both <Equipment> and <equipment> -- TAOM ships both spellings, and
        a case-sensitive matcher reads one of them as 'no horses anywhere', which
        is a false CLEAN rather than a false alarm. Every mount is collected, not
        just the first: with the war-ram allowlist in play, a ram listed ahead of
        a horse would otherwise take the pass and hide the horse behind it."""
        mounts = []
        for tag in self._EQ_TAG_RE.finditer(body):
            slot = self._SLOT_ATTR_RE.search(tag.group(0))
            if not slot or slot.group(1) != "Horse":
                continue
            item = self._ITEM_REF_ATTR_RE.search(tag.group(0))
            mounts.append(item.group(1) if item else "(unnamed mount)")
        return mounts

    # ----------------------------------------------------------------- #
    # MISSING_BODY_ARMOUR / INCONSISTENT_ARMOUR_SLOT                      #
    # ----------------------------------------------------------------- #
    # Every gate TAOM owns asks "does this reference resolve". None asks "is
    # there anything in the slot at all", so a troop wearing nothing passes
    # clean: BROKEN_ITEM_REF cannot fire because there is no reference, and the
    # mesh gate cannot fire because there is no mesh to look up. That is how 15
    # of 16 Umbar troops shipped in peasant rags with no head, cape or gloves
    # while every check was green (2026-09-01).
    #
    # Two questions, deliberately at different severities:
    #
    #   MISSING_BODY_ARMOUR (error) -- no battle set fills Body. Every troop that
    #   does so on purpose is in the allowlist below (dg_goblin_slave and the trolls), so
    #   it is the whole of the known debt and a new one is a real regression. The
    #   Uruk-hai berserker stays listed although its Body item is the berserker skirt, which
    #   leaves the torso bare (covers_body=false); as a fixed-look troop (_FIXED_LOOK_TROOPS)
    #   it is skipped by the armour comparisons below before this list is read. The champion
    #   left the list on 2026-12-03 with its plate chest.
    #
    #   INCONSISTENT_ARMOUR_SLOT (warning) -- a slot filled in some battle sets
    #   and empty in others. `.claude/rules/troops.md`: the engine draws each
    #   slot from an INDEPENDENTLY chosen set, so this ships a combination nobody
    #   authored. It is a warning, not an error, because 96 exist across 10
    #   cultures today and a blocking gate on pre-existing debt gets disabled
    #   rather than fixed.
    _ARMOUR_SLOTS = ("Head", "Body", "Cape", "Gloves", "Leg")
    # Inline rosters under <NPCCharacter><Equipments>. Distinct from _ROSTER_RE,
    # which requires an id= and so matches only the STANDALONE pattern; an inline
    # roster has no id and a civilian one is marked civilian="true" on the
    # <EquipmentRoster> itself, not by an equipmentType on the set.
    #
    # The /> alternation is load-bearing. A SELF-CLOSING <EquipmentRoster /> --
    # 326 of them across vanilla SandBox and SandBoxCore -- otherwise matches on
    # its own ">" and then runs forward to consume the NEXT roster's close tag.
    # That both hides a genuinely empty set and invents a MISSING_BODY_ARMOUR
    # error on a correctly dressed troop, because the dressed set was swallowed.
    # _NPC_BLOCK_RE already handles it this way.
    _INLINE_ROSTER_RE = re.compile(
        r"<EquipmentRoster\b([^>]*?)(?:/>|>(.*?)</EquipmentRoster>)", re.S)
    # Anchored, and both quote styles. A bare `"civilian" in attrs` substring test
    # reads civilian="false" AS civilian, and reads id="x_civilian_y" as civilian
    # too, silently dropping a real battle set from the comparison.
    _CIVILIAN_ATTR_RE = re.compile(r"""\bcivilian\s*=\s*["'](?:true|True)["']""")
    _CIVILIAN_TYPE_RE = re.compile(r"""\bequipmentType\s*=\s*["']Civilian["']""")
    # Single-quoted slot='Body' is legal XML. The double-quote-only _SLOT_ATTR_RE
    # reads it as no slot at all, which turns a dressed troop into an ERROR.
    _SLOT_ANY_QUOTE_RE = re.compile(r"""\bslot=["']([^"']+)["']""")
    # Bare-chested by design, each for a stated reason. Removing an entry is what
    # makes this check start guarding that troop.
    # A Horse slot REQUIRES a HorseHarness slot in the same equipment set.
    #
    # The harness is not decoration and it is not only armour: on some mounts it
    # carries the rider's SEAT. Nothing in the XML says which, because where the
    # saddle is modelled is a property of a mesh nobody can see from here. The war
    # ram proved it. `sk_eb_goat_a` / `_b` are bare pelts and every saddle lives on
    # one of the eight `sk_eb_goat_bard_*` harness meshes, so `ironpass_ram_herder`
    # shipped four sets with an empty slot and players saw dwarves on bare hide.
    #
    # So the rule is universal and the exemptions are named here with a reason, in
    # the style of _BODYLESS_BY_DESIGN. Keyed by the owning NPCCharacter id, or by
    # the standalone EquipmentRoster id when there is no NPCCharacter above it. An
    # entry is a claim someone has to defend, which is the whole point: the ram's
    # empty slot was defended in a feature doc for nine days.
    _HARNESSLESS_BY_DESIGN = {
        "harad_mumakil_rider": (
            "a HorseHarness suppresses the Horse item's <AdditionalMeshes> (native mount "
            "compositing), and taom_mumakil carries its war-platform there, so equipping "
            "one would delete the howdah"
        ),
        "fow_harad_mumakil_rider": (
            "the Fords of War copy of harad_mumakil_rider, for the same reason: a HorseHarness "
            "would delete the howdah that taom_mumakil carries in its <AdditionalMeshes>"
        ),
        "taom_spider_creature": (
            "OPEN GAP rather than a design choice: no spider HorseHarness item has ever "
            "been authored, so there is nothing to equip. The rider sits on the spider "
            "with no saddle geometry, the same defect class as the war ram. Delete this "
            "entry when a spider_saddle harness item lands"
        ),
        "taom_spider_rider_brown": (
            "the Spider Rider's second rung (#616), same open gap as taom_spider_creature: "
            "the Great Spider is the same body at 1.10x and a HorseHarness surface "
            "was never authored for it. Delete with the base entry"
        ),
        "taom_spider_rider_pale": (
            "the Spider Rider's third rung (#616), same open gap as taom_spider_creature: "
            "the Pale Spider is the same body with another skin and a HorseHarness surface "
            "was never authored for it. Delete with the base entry"
        ),
        "goblin_spider_rider": (
            "the goblin tree's mountain spider rider (Mike 2026-09-29), same open gap as "
            "taom_spider_creature: the mountain spider rides the same Monster.spider body and "
            "no spider HorseHarness exists. Delete with the base entry"
        ),
        "goblin_spider_lord": (
            "the goblin mountain spider rider's second rung, same open gap as "
            "taom_spider_creature. Delete with the base entry"
        ),
        "fow_goblin_spider_rider": (
            "Fords of War's copy of goblin_spider_rider, same open gap as taom_spider_creature. "
            "Delete with the base entry"
        ),
        # Creature Bandits (#692): harnessless BY DESIGN, unlike the Spider Rider rows above. Patch93 passes this
        # troop's HorseHarness slot to Mission.SpawnMonster, which equips it on the riderless spider (v1.5.3
        # Mission.cs:4448-4456), so a harness would saddle every wild spider. The fallback husk (swap declined)
        # rides bare, accepted. Keep these when a spider harness lands.
        "taom_spider_brood_forest": "riderless creature bandit (#692): a harness here is worn by the wild spider (Patch93 hands this "
                                "HorseHarness slot to SpawnMonster); keep this even when a spider harness exists",
        "taom_spider_brood_brown": "riderless creature bandit (#692): a harness here is worn by the wild spider (Patch93 hands this "
                                "HorseHarness slot to SpawnMonster); keep this even when a spider harness exists",
        "taom_spider_brood_pale": "riderless creature bandit (#692): a harness here is worn by the wild spider (Patch93 hands this "
                                "HorseHarness slot to SpawnMonster); keep this even when a spider harness exists",
    }

    # Troops whose kit is a look the maintainer chose, piece by piece. No tool re-kits or re-tiers
    # their armour or weapons: _ARMOUR_LADDER_EXEMPT takes them in (every armour ladder tool and
    # gate reads it), the upgrade regression gate and its fixer compare no slot on their edges, and
    # tools/melee_ladders.json exempts them. Checks that do not change a kit (references, colour
    # clashes) still read them. tools/tests/test_fixed_look_troops.py holds the kits.
    _FIXED_LOOK_TROOPS = {
        "urukhai_champion": "Mike, 2026-12-03: the Medium Plate Armor III chest on the officer kit",
        "urukhai_berserker": "Mike, 2026-12-03: skirt, light leather gloves and light shoes, no helmet; "
                             "the bare torso and feet are the look",
    }

    _BODYLESS_BY_DESIGN = {
        "dg_goblin_slave": "a slave in rags; bare torso is the intended look",
        "urukhai_berserker": "Uruk-hai berserkers fight bare-chested by design",
        "hill_troll": "KEYForce's hill troll model wears its own cloth; the lotr_troll_* armour is skinned to "
                      "human_skeleton and would float on troll_skeleton_a (2026-09-25)",
        "gundabad_mountain_troll": "the hill troll under the Gundabad culture (#1649): the same model and reason",
    }

    def _armour_slot_coverage(self) -> list:
        issues = []
        for path in self._xml_files():
            if not path.name.startswith("troops_"):
                continue
            raw = self._read(path)
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), raw)
            rel = self._rel(path)
            for m in self._NPC_BLOCK_RE.finditer(text):
                attrs, body = m.group(1), m.group(2) or ""
                idm = re.search(r'\bid="([A-Za-z0-9_.\-]+)"', attrs)
                entry_id = idm.group(1) if idm else "(unnamed)"
                line = _lineno(text, m.start())

                # Battle sets only. Civilian sets never cross-draw with them.
                sets = []
                for r in self._INLINE_ROSTER_RE.finditer(body):
                    if self._CIVILIAN_ATTR_RE.search(r.group(1) or ""):
                        continue
                    # group(2) is None for a self-closing roster. That is an EMPTY
                    # battle set, which is the defect itself, so it is recorded as
                    # an empty slot-set rather than skipped.
                    sets.append({s.group(1)
                                 for s in self._SLOT_ANY_QUOTE_RE.finditer(r.group(2) or "")})
                if not sets:
                    continue

                if not any("Body" in s for s in sets) and entry_id not in self._BODYLESS_BY_DESIGN:
                    issues.append(Issue(
                        severity=Severity.ERROR, code="MISSING_BODY_ARMOUR",
                        file=rel, line=line, entry_id=entry_id,
                        message=(
                            "no battle equipment set fills the Body slot, so this troop spawns "
                            "bare-chested. No reference is broken and no mesh is missing, which is "
                            "why nothing else reports it. Add a Body item, or record the id in "
                            "_BODYLESS_BY_DESIGN with the reason"
                        ),
                    ))

                for slot in self._ARMOUR_SLOTS:
                    filled = [slot in s for s in sets]
                    if any(filled) and not all(filled):
                        issues.append(Issue(
                            severity=Severity.WARNING, code="INCONSISTENT_ARMOUR_SLOT",
                            file=rel, line=line, entry_id=entry_id,
                            message=(
                                f'slot "{slot}" is filled in {sum(filled)} of {len(filled)} battle '
                                f"sets. The engine draws each slot from an independently chosen "
                                f"set, so this troop can spawn with that slot empty. Fill it in "
                                f"every battle set or in none"
                            ),
                        ))
        return issues

    # ----------------------------------------------------------------- #
    # INCONSISTENT_WEAPON_SLOT                                            #
    # ----------------------------------------------------------------- #
    # The weapon half of the cross-set rule (`.claude/rules/troops.md`). Slots Item0 to Item3
    # draw from independently chosen battle sets, so three things ship a half-kit: a launcher in
    # a slot of some sets only (#529: a working archer 5% of the time), ammo at two indices or
    # missing from a set, and no slot that holds a weapon in every set (a draw can leave the
    # troop unarmed). Troop-level <equipment> lies over every set, as the deserializer does
    # (data-scripts.md). Heroes are exempt: the engine hands them one fixed kit. The launcher
    # and ammo halves need the install's item index and are skipped without it.
    _WEAPON_SLOTS = ("Item0", "Item1", "Item2", "Item3")
    _EQUIP_TAG_RE = re.compile(r"<equipment\b([^>]*?)/?>", re.S)
    _EQUIP_ID_RE = re.compile(r"""\bid=["'](?:Item\.)?([^"']*)["']""")
    _AMMO_TYPES = ("Arrows", "Bolts")

    def _battle_kits(self, body: str) -> list:
        """Each battle roster of an NPC body as slot -> item id, troop-level rows laid over."""
        def rows(text):
            out = {}
            for tag in self._EQUIP_TAG_RE.finditer(text):
                slot = self._SLOT_ANY_QUOTE_RE.search(tag.group(1))
                item = self._EQUIP_ID_RE.search(tag.group(1))
                if slot and item:
                    out[slot.group(1)] = item.group(1)
            return out

        loose = rows(self._INLINE_ROSTER_RE.sub("", body))
        kits = []
        for r in self._INLINE_ROSTER_RE.finditer(body):
            # The same test as ranged_ladder.is_civilian, which tools/rebalance_troops.py reads with.
            if self._CIVILIAN_ATTR_RE.search(r.group(1) or "") or self._CIVILIAN_TYPE_RE.search(r.group(1) or ""):
                continue
            kit = rows(r.group(2) or "")
            kit.update(loose)
            kits.append({slot: item for slot, item in kit.items() if item})   # an empty id clears the slot
        return kits

    def _weapon_slot_coverage(self) -> list:
        launchers = getattr(self.reg, "launchers", None) or {}
        trade = getattr(self.reg, "item_trade", None) or {}
        issues = []
        for path in self._xml_files():
            if not path.name.startswith("troops_"):
                continue
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), self._read(path))
            rel = self._rel(path)
            for m in self._NPC_BLOCK_RE.finditer(text):
                attrs, body = m.group(1), m.group(2) or ""
                if re.search(r"""\bis_hero\s*=\s*["']true["']""", attrs, re.I):
                    continue
                kits = [{s: v for s, v in k.items() if s in self._WEAPON_SLOTS}
                        for k in self._battle_kits(body)]
                if len(kits) < 2 or not any(kits):
                    continue
                idm = re.search(r'\bid="([A-Za-z0-9_.\-]+)"', attrs)
                entry_id = idm.group(1) if idm else "(unnamed)"
                line = _lineno(text, m.start())

                def warn(message):
                    issues.append(Issue(severity=Severity.WARNING, code="INCONSISTENT_WEAPON_SLOT",
                                        file=rel, line=line, entry_id=entry_id, message=message))

                if not set.intersection(*[set(k) for k in kits]):
                    warn(f"no weapon slot index is filled in every battle set ({len(kits)} sets), so a "
                         f"slot-by-slot draw can leave this troop with no weapon. Put a weapon in one "
                         f"slot index of every set")
                if launchers:
                    for slot in self._WEAPON_SLOTS:
                        has = [k.get(slot) in launchers for k in kits]
                        if any(has) and not all(has):
                            warn(f'slot "{slot}" holds a launcher in {sum(has)} of {len(has)} battle sets. '
                                 f"Slots draw independently, so the troop can spawn with a bow it never "
                                 f"draws or ammo and no bow. Put the launcher in that slot of every set")
                if trade:
                    ammo = [frozenset(s for s, v in k.items()
                                      if getattr(trade.get(v), "item_type", "") in self._AMMO_TYPES)
                            for k in kits]
                    if any(ammo) and (not all(ammo) or len(set(ammo)) > 1):
                        warn(f"ammo is not at one fixed slot index in every battle set "
                             f"({sum(1 for a in ammo if a)} of {len(ammo)} sets carry any). "
                             f"Slots draw independently, so a draw can pair a bow with no arrows. Put the "
                             f"ammo at one index of every set")
        return issues

    # ----------------------------------------------------------------- #
    # TROOP_SKILL_KIT_MISMATCH / TROOP_ITEM_ZERO_NOT_MAIN                     #
    # ----------------------------------------------------------------- #
    # Item0 is the weapon in hand at spawn (Equipment.GetInitialWeaponIndicesToEquip takes the first
    # weapon slot not held in the off hand). The rule is tools/troop_purpose.py (#343). Weapon
    # classes come from the install, so the pass is skipped, never faked, without it. Troops on
    # rebalance_troops.SKIP_TROOP_IDS (creatures, bespoke mounts) and heroes are not judged.
    def _couchable_ids(self, issues: list):
        """The item ids that can be couched (couchable_item_ids), or None when the install is not
        available and the slot rule is skipped, never faked. A registry that names the set (a test)
        wins. A failure to price is one warning, so a rule that could not run is not read as clean."""
        given = getattr(self.reg, "couchable_ids", None)
        if given is not None:
            return given
        if not self.game_modules or not self.game_modules.is_dir():
            return None
        if not hasattr(self, "_couch_memo"):
            try:
                self._couch_memo = couchable_item_ids(self.game_modules, self.moduledata / PLACEHOLDER_DIR)
            except Exception as exc:   # an install the catalogue cannot read: say so once
                issues.append(Issue(
                    severity=Severity.WARNING, code="TROOP_MAIN_WEAPON_NOT_ITEM0",
                    file="troops/", line=0, entry_id="(install)",
                    message=f"the Armory could not be priced ({exc}), so the main weapon slot rule was not checked"))
                self._couch_memo = None
        return self._couch_memo

    def _troop_purpose(self) -> list:
        classes = getattr(self.reg, "item_classes", None) or {}
        if not classes:
            return []
        import sys as _sys
        _sys.path.insert(0, str(Path(__file__).resolve().parent))
        import troop_purpose as tp
        from rebalance_troops import SKIP_TROOP_IDS, THROWN_PRIMARY_TROOP_IDS, get_display_name
        issues = []
        couch = self._couchable_ids(issues)
        for path in self._xml_files():
            # troops/troops_*.xml get every check; the second root (troop_purpose.EXTRA_TROOP_FILES)
            # gets the slot rule only, as tools/rebalance_troops.py --main-weapon-slots reads it.
            second_root = path.relative_to(self.moduledata).as_posix() in tp.EXTRA_TROOP_FILES
            if not path.name.startswith("troops_") and not second_root:
                continue
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), self._read(path))
            rel = self._rel(path)
            for m in self._NPC_BLOCK_RE.finditer(text):
                attrs, body = m.group(1), m.group(2) or ""
                if re.search(r"""\bis_hero\s*=\s*["']true["']""", attrs, re.I):
                    continue
                idm = re.search(r'\bid="([A-Za-z0-9_.\-]+)"', attrs)
                entry_id = idm.group(1) if idm else "(unnamed)"
                if entry_id in SKIP_TROOP_IDS:
                    continue
                id_kits = self._battle_kits(body)
                extra = [k["Item4"] for k in id_kits if classes.get(k.get("Item4"))]
                if extra:
                    issues.append(Issue(
                        severity=Severity.ERROR, code="TROOP_WEAPON_IN_EXTRA_SLOT", file=rel,
                        line=_lineno(text, m.start()), entry_id=entry_id,
                        message=(f"{len(extra)} of {len(id_kits)} battle sets hold a weapon, shield or "
                                 f"ammunition in Item4 ({extra[0]}). Item4 is the engine's extra slot for a "
                                 f"banner picked up in battle, and the engine reads the slots in the order "
                                 f"Item4, Item0, Item1, Item2, Item3: a main-hand weapon there is in hand at "
                                 f"spawn whatever Item0 holds, and a shield there takes the off hand first. "
                                 f"Move it to Item0..Item3")))
                kits = [{s: classes.get(v) for s, v in k.items() if s in self._WEAPON_SLOTS}
                        for k in id_kits]
                kit = tp.kit_of(kits)
                if not kit.sets:
                    continue
                gm = self._GROUP_ATTR_RE.search(attrs)
                launcher_troop = tp.is_launcher_troop(kit, gm.group(1) if gm else "Infantry")
                line = _lineno(text, m.start())
                if couch is not None:
                    nm = re.search(r'\bname="([^"]*)"', attrs)
                    plan, _, _ = tp.troop_main_weapon(
                        id_kits, classes, couch, gm.group(1) if gm else "Infantry",
                        (get_display_name(nm.group(1)) if nm else "", entry_id))
                    if plan.swaps:
                        issues.append(Issue(
                            severity=Severity.WARNING, code="TROOP_MAIN_WEAPON_NOT_ITEM0", file=rel, line=line,
                            entry_id=entry_id,
                            message=(f"rule {plan.rule}: {len(plan.swaps)} of {kit.sets} battle sets open with a "
                                     f"one or two handed weapon while the troop carries "
                                     f"{'a polearm that can be couched' if plan.rule == 'A' else 'a polearm its name calls for'}"
                                     f"; the polearm is the troop's main weapon, so it belongs in Item0 "
                                     f"(the engine wields the first weapon slot). Trade the two slots: "
                                     f"python tools/rebalance_troops.py --main-weapon-slots --apply")))
                if second_root:
                    continue
                bad = [p for p in (tp.item0_problem(k) for k in kits if k) if p]
                if bad:
                    issues.append(Issue(
                        severity=Severity.ERROR, code="TROOP_ITEM_ZERO_NOT_MAIN", file=rel, line=line,
                        entry_id=entry_id,
                        message=(f"{len(bad)} of {kit.sets} battle sets: {bad[0]}, so the rule reads no "
                                 f"main class from Item0 (the engine puts a shield in the off hand). "
                                 f"Exchange the two items' slots: python tools/rebalance_troops.py "
                                 f"--fix-purpose --apply")))
                late = [p for p in (tp.launcher_problem(k, launcher_troop) for k in kits if k) if p]
                if late:
                    issues.append(Issue(
                        severity=TROOP_SKILL_KIT_MISMATCH_SEVERITY, code="TROOP_SKILL_KIT_MISMATCH",
                        file=rel, line=line, entry_id=entry_id,
                        message=(f"launcher troop that does not open with its launcher: {len(late)} of "
                                 f"{kit.sets} battle sets: {late[0]}. No tool repairs this: vanilla ships "
                                 f"the layout, so a designer exchanges the slots by hand (#343)")))
                skills = {sid: int(val) for sid, val in self._SKILL_ENTRY_RE.findall(body)}
                skills.update({sid: int(val) for val, sid in self._SKILL_ENTRY_ALT_RE.findall(body)})
                fixed_kit = tp.kit_of(tp.fix_item0(k, launcher_troop)[0] for k in kits)
                found = tp.kit_mismatches(skills, fixed_kit)
                if not found:
                    continue
                main = tp.main_class(fixed_kit, skills)
                head = f"holds {main} in Item0, but {'; '.join(f.text for f in found)}."
                if all(f.cross_kind for f in found) and main == tp.THROWING:
                    listed = "in" if entry_id in THROWN_PRIMARY_TROOP_IDS else "not in"
                    head = (f"thrower below its melee skill: {head} Throwing keeps its value on disk; "
                            f"the troop is {listed} THROWN_PRIMARY_TROOP_IDS. A javelin in Item0 is the "
                            f"main weapon, so the role table gives Throwing the main number, at the top "
                            f"of its weapons (rebalance_troops.py --apply). Decide the value (#343)")
                elif all(f.cross_kind for f in found):
                    head = (f"melee skill above the launcher's ladder cell: {head} Values never cross "
                            f"from melee to launcher, so no reorder fixes this; the launcher's value is "
                            f"its ranged ladder cell (tools/ranged_ladders.json) and the melee value "
                            f"comes from the curve or the upgrade clamp. Decide one of them (#343)")
                else:
                    head += (" Reorder the troop's own values to its kit: python "
                             "tools/rebalance_troops.py --fix-purpose --apply")
                issues.append(Issue(
                    severity=TROOP_SKILL_KIT_MISMATCH_SEVERITY, code="TROOP_SKILL_KIT_MISMATCH",
                    file=rel, line=line, entry_id=entry_id, message=head))
        return issues

    # ----------------------------------------------------------------- #
    # TOWNSFOLK_WITHOUT_BATTLE_ROSTER                                     #
    # ----------------------------------------------------------------- #
    # Arena spectators are the settlement culture's townsfolk and notables, spawned with BATTLE
    # equipment according to #295's in-game log; the spawner was not found in managed code. A
    # character whose inline Equipments hold civilian rosters only has no battle set, so
    # GetRandomEquipmentElements returns an empty kit (naked); a fixed-equipment spawn would throw.
    # It stands naked in the stands while the town walk looks fine. Repair:
    # tools/add_townsfolk_battle_rosters.py --apply.
    def _townsfolk_without_battle_roster(self) -> list:
        issues = []
        for path in self._xml_files():
            rel = self._rel(path)
            if not fnmatch.fnmatch(rel, "characters/npcs_*.xml"):
                continue
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), self._read(path))
            for m in self._NPC_BLOCK_RE.finditer(text):
                attrs, body = m.group(1), m.group(2) or ""
                rosters = list(self._INLINE_ROSTER_RE.finditer(body))
                if not rosters or any(not self._CIVILIAN_ATTR_RE.search(r.group(1) or "")
                                      for r in rosters):
                    continue
                idm = re.search(r'\bid="([A-Za-z0-9_.\-]+)"', attrs)
                issues.append(Issue(
                    severity=Severity.WARNING, code="TOWNSFOLK_WITHOUT_BATTLE_ROSTER",
                    file=rel, line=_lineno(text, m.start()),
                    entry_id=idm.group(1) if idm else "(unnamed)",
                    message=("only civilian equipment rosters, so the arena stands spawn this character "
                             "with an empty battle kit and naked. Add a plain <EquipmentRoster> beside "
                             "the civilian one: python tools/add_townsfolk_battle_rosters.py --apply")))
        return issues

    # ----------------------------------------------------------------- #
    # TROOP_ID_REMOVED                                                    #
    # ----------------------------------------------------------------- #
    # A save holding a troop that no longer exists keeps a hollow CharacterObject whose null
    # UpgradeTargets the engine's daily ticks read unguarded (#670). Twice a tree replacement broke
    # it with no gate to say so. tools/shipped_troop_ids.txt is the newest release tag's troop ids
    # (/release regenerates it); an id absent from the troops files fails unless the file's
    # [exceptions] section names it with a reason. Off unless the caller names the file.
    _TROOP_ID_RE = re.compile(r'''<NPCCharacter\b[^>]*?\bid\s*=\s*["']([A-Za-z0-9_.\-]+)["']''', re.S)

    def _troop_ids_removed(self) -> list:
        path = self.shipped_troop_ids_file
        if path is None:
            return []
        path = Path(path)
        if not path.is_file():
            return [Issue(severity=Severity.ERROR, code="TROOP_ID_REMOVED", file=path.name, line=0,
                          entry_id="(baseline)",
                          message=f"{path} is missing, so no shipped troop id was checked. Restore it "
                                  f"or regenerate: python tools/validate_moduledata.py "
                                  f"--regenerate-shipped-troop-ids")]
        shipped, exceptions = read_shipped_troop_ids(path)
        if not shipped:
            return [Issue(severity=Severity.ERROR, code="TROOP_ID_REMOVED", file=path.name, line=0,
                          entry_id="(baseline)",
                          message=f"{path} lists no shipped troop id (emptied, or [exceptions] sits above "
                                  f"the ids), so none was checked. Restore it or regenerate: "
                                  f"python tools/validate_moduledata.py --regenerate-shipped-troop-ids")]
        present = set()
        for xml in self._xml_files():
            if fnmatch.fnmatch(self._rel(xml), "troops/troops_*.xml"):
                present |= set(self._TROOP_ID_RE.findall(
                    _COMMENT_RE.sub("", self._read(xml))))
        issues = []
        for tid in shipped:
            if tid in present or exceptions.get(tid, "").strip():
                continue
            issues.append(Issue(
                severity=Severity.ERROR, code="TROOP_ID_REMOVED", file=path.name, line=0, entry_id=tid,
                message=(f'shipped troop id "{tid}" is gone from the troops files, so a save holding it '
                         f"keeps a hollow CharacterObject (#670). Restore the id and retire the troop "
                         f"by removing it from every upgrade_targets, or record a deliberate break "
                         f"under [exceptions] in {path.name} as `id | reason`")))
        return issues

    def _mounted_rosters(self) -> dict:
        """Standalone EquipmentRoster id -> the mounts it equips. Footed rosters are
        omitted, so membership alone answers 'does this roster mount its wearer'."""
        mounted = {}
        for path in self._xml_files():
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), self._read(path))
            for m in self._ROSTER_RE.finditer(text):
                mounts = self._mounts_in(m.group(2))
                if mounts:
                    mounted[m.group(1)] = mounts
        return mounted

    # ----------------------------------------------------------------- #
    # UPGRADE_SKILL_REGRESSION                                            #
    # ----------------------------------------------------------------- #
    # A player reads the troop tree as a ladder, so an upgrade that lowers a stat is a bug however
    # it got there. Three causes shipped at once: the level-21 militia baseline leaking into a real
    # line through a name-substring match, a default_group that contradicted the carried equipment,
    # and the plain fact that the Ranged curve sits below the Infantry curve on Polearm/TwoHanded.
    # The worst edge cost 145 points across all 8 skills.
    #
    # A skill the target never declares reads as 0 in the engine (CharacterObject.GetSkillValue),
    # so an omitted <skill> element is a drop, not a "leave it alone". 34 troops shipped that way.
    #
    # The one exemption is militia to militia. Militia take the tier 4 row of the role table whatever
    # their real level so village defence stays costly, which makes a militia promotion flat by
    # design. The exemption is keyed off what a culture BINDS, never off the word "militia" in a
    # name -- name matching is what produced the bug.
    _COMBAT_SKILLS = ("Athletics", "Riding", "OneHanded", "TwoHanded",
                      "Polearm", "Bow", "Crossbow", "Throwing")
    # Both attribute-quoting styles. A single-quoted document is valid XML, and a matcher that
    # only accepts double quotes would parse zero skills, making every comparison 0 < 0 and the
    # gate silently clean on arbitrarily broken data.
    _SKILL_ENTRY_RE = re.compile(
        r'<skill\b[^>]*?\bid=["\']([A-Za-z]+)["\'][^>]*?\bvalue=["\'](-?\d+)["\']', re.S)
    _SKILL_ENTRY_ALT_RE = re.compile(
        r'<skill\b[^>]*?\bvalue=["\'](-?\d+)["\'][^>]*?\bid=["\']([A-Za-z]+)["\']', re.S)
    _UPGRADE_TARGET_RE = re.compile(r'<upgrade_target\b[^>]*?\bid=["\']([^"\']+)["\']')
    _SKILL_TEMPLATE_RE = re.compile(r'\bskill_template=["\']([^"\']+)["\']')
    # (?<![A-Za-z0-9_]) so a longer attribute merely ENDING in militia_troop is not read as one.
    # The tools' one militia binding reader: rebalance_troops.MILITIA_BINDING_RE is this object, so
    # the writer and the gate cannot disagree on who is militia (they did, on quote style, until
    # #617's first review). The C# TroopUpgradeSkillMonotonicityTests.LoadMilitiaBoundIds keeps its
    # own copy. Group 1 is the `elite_` marker (empty for a basic slot), group 2 the troop id.
    _MILITIA_BINDING_RE = re.compile(
        r'(?<![A-Za-z0-9_])(?:melee_|ranged_)?(elite_)?militia_troop["\']?\s*(?:=\s*["\']|>)\s*'
        r'NPCCharacter\.([A-Za-z0-9_]+)')

    def _militia_bound_ids(self) -> set:
        bound = set()
        for name in ("taom_spcultures.xml", "spcultures.xslt"):
            path = self.moduledata / name
            if path.exists():
                # Mask comments: a commented-out <Culture> block is not a live binding, and
                # counting one would silently widen the militia exemption.
                text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), self._read(path))
                bound.update(tid for _elite, tid in self._MILITIA_BINDING_RE.findall(text))
        return bound

    # The two upgrade-edge checks below read the same files and the same attributes, so the
    # parse happens once. Memoised because UPGRADE_INDEX_EMPTY is emitted from inside it, and
    # parsing twice would report it twice.
    def _upgrade_troop_index(self):
        cached = getattr(self, "_upgrade_index_cache", None)
        if cached is not None:
            return cached
        troops = {}
        issues = []
        # Sources also live OUTSIDE troops/: the 15 villager_<culture> entries in
        # characters/npcs_*.xml each upgrade into their culture's tier-1 troop, and six of those
        # edges regressed while the gate globbed only troops/. Scoping a gate to where the bug was
        # found is how the analyzer's militia exclusion hid the worst edge in the game.
        sources = (sorted((self.moduledata / "troops").glob("troops_*.xml"))
                   + sorted((self.moduledata / "characters").glob("npcs_*.xml")))
        for path in sources:
            raw = self._read(path)
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), raw)
            rel = self._rel(path)
            for m in self._NPC_BLOCK_RE.finditer(text):
                attrs, body = m.group(1), m.group(2) or ""
                idm = re.search(r'\bid=["\']([A-Za-z0-9_.\-]+)["\']', attrs)
                if not idm:
                    continue
                skills = {sid: int(val) for sid, val in self._SKILL_ENTRY_RE.findall(body)}
                skills.update({sid: int(val) for val, sid in self._SKILL_ENTRY_ALT_RE.findall(body)})
                upgrades = [t.split(".")[-1] for t in self._UPGRADE_TARGET_RE.findall(body)]
                line = _lineno(text, m.start())

                # The skill_template as written; _upgrade_skill_regressions resolves it (#626).
                # Whether a templated character's inline rows agree with its SkillSet stays
                # SKILL_TEMPLATE_MISMATCH's question (validate_moduledata.py).
                tmpl = self._SKILL_TEMPLATE_RE.search(attrs)

                lvlm = self._LEVEL_ATTR_RE.search(attrs)
                # Battle sets as {slot: item id}, for the armour ladder. Civilian sets never
                # cross-draw with battle sets, so they are not part of what a promotion keeps.
                sets = []
                for r in self._INLINE_ROSTER_RE.finditer(body):
                    if self._CIVILIAN_ATTR_RE.search(r.group(1) or ""):
                        continue
                    if r.group(2) is None or not self._EQUIPMENT_ELEM_RE.search(r.group(2)):
                        continue
                    slots = {}
                    for em in self._EQUIPMENT_ELEM_RE.finditer(r.group(2)):
                        sm = self._SLOT_ANY_QUOTE_RE.search(em.group(0))
                        im = self._ITEM_REF_ATTR_RE.search(em.group(0))
                        if sm and im and sm.group(1) in self._ARMOUR_SLOTS:
                            slots[sm.group(1)] = im.group(1)
                    sets.append(slots)
                # Culture and race pick the troops a lord of the same culture is held to (LORD_ARMOUR_RANGE).
                culm = self._CULTURE_ATTR_RE.search(attrs)
                racem = self._RACE_ATTR_RE.search(attrs)
                troops[idm.group(1)] = {
                    "file": rel, "line": line, "skills": skills, "upgrades": upgrades,
                    "template": tmpl.group(1) if tmpl else None,
                    "level": int(lvlm.group(1)) if lvlm else None,
                    "sets": sets,
                    "culture": culm.group(1) if culm else None,
                    "race": racem.group(1) if racem else None,
                }

        # A gate that silently checks nothing is worse than no gate. Both upgrade checks read two
        # hardcoded, non-recursive globs, so a renamed folder or a file moved one level deeper
        # drops them out of scope and every run afterwards reads exactly like a clean pass. Say so
        # instead. Emitted from the index so ONE guard covers both checks, and emitted once because
        # the index is memoised.
        levelled = sum(1 for t in troops.values() if t["level"] is not None)
        if not troops or not levelled:
            issues.append(Issue(
                severity=Severity.ERROR, code="UPGRADE_INDEX_EMPTY",
                file=self._rel(self.moduledata / "troops"), line=0, entry_id="(index)",
                message=(
                    f"the upgrade-edge index found {len(troops)} troop(s), {levelled} of them "
                    f"carrying a level, so UPGRADE_SKILL_REGRESSION and UPGRADE_TIER_COLLAPSE both "
                    f"checked nothing this run. Those two gates glob troops/troops_*.xml and "
                    f"characters/npcs_*.xml literally, without recursing, so a renamed folder or a "
                    f"file moved one directory deeper silently empties them. Restore the layout or "
                    f"widen the globs in _upgrade_troop_index"
                ),
            ))

        self._upgrade_index_cache = (troops, issues)
        return self._upgrade_index_cache

    _LEVEL_ATTR_RE = re.compile(r"""(?<![A-Za-z_])level=["'](\d+)["']""")
    _CULTURE_ATTR_RE = re.compile(r"""(?<![A-Za-z_])culture=["']Culture\.([^"']+)["']""")
    _RACE_ATTR_RE = re.compile(r"""(?<![A-Za-z_])race=["']([^"']+)["']""")

    # -- pass 4h: upgrade edges the engine prices at zero ------------------- #
    # Vanilla DefaultPartyTroopUpgradeModel.GetXpCostForUpgrade sums a per-tier table over
    #     for (i = characterObject.Tier + 1; i <= upgradeTarget.Tier; i++)
    # so an edge whose target does not reach a higher tier bracket exits the loop immediately
    # and the method returns 0. CharacterObject.Tier is CharacterStatsModel.GetTier, which is
    # clamp(ceil((level - 5) / 5), 0, MaxCharacterTier) -- a pure function of the level=
    # attribute in these files. Three engine consumers then read that zero:
    #   CampaignUIHelper.GetTroopXPTooltip   evaluates `troop.Xp % cost` and takes the game
    #                                        down (player CTD, bundle a7dc3a20, 2026-09-03)
    #   PartyUpgraderCampaignBehavior        gates on `cost > 0`, so AI parties promote the
    #                                        stack instantly for gold alone
    #   PartyBase.OnXpChanged           clamps roster XP to Number * maxCost, wiping it
    # TaomPartyTroopUpgradeModel.GetXpCostForUpgrade now floors the cost at runtime, so a new
    # collapse no longer crashes. This gate exists so it is still a decision someone made.
    _TIER_BAND = 5
    _TIER_BAND_FLOOR = 5
    # Mirrors TaomCharacterStatsModel.MaxCharacterTier (Main/Features/TroopProgression/Models).
    # The two must move together; vanilla's own value is 6.
    _MAX_CHARACTER_TIER = 10
    # Lateral by design -- a same-level branch the player chooses between rather than climbs.
    # Adding an entry is a deliberate act: state why, and remember the runtime guard prices it
    # off the TARGET's level, so a lateral at level 51 costs 4032 XP and one at level 1 costs 33.
    _LATERAL_BY_DESIGN = {
        # The uruk ranged side-branch: a veteran either climbs to swordsman (T3 -> T4) or steps
        # sideways into the skirmisher line, which then climbs to bowman.
        ("dg_uruk_veteran_warrior", "dg_uruk_skirmisher"):
            "ranged side-branch; the same troop's other target crosses a bracket",
        # troops.md "Three cultures, one goblin tree": the two borrowed-culture capstones are
        # reachable only from the shared chosen_of_tharzog, and both sit at its own level.
        ("goblin_chosen_of_tharzog", "goblin_bolgs_ironfang"):
            "Goblin-town capstone; borrowed-culture signature unit at the same level",
        ("gundabad_chosen_of_tharzog", "gundabad_bolgs_ironfang"):
            "Gundabad capstone; borrowed-culture signature unit at the same level",
        # The elf tier-10 capstone fan-out: one knight, three co-equal elite specialisations.
        # They are already at MaxCharacterTier, so no level could make these edges climb.
        ("lindon_knight_golden_flower", "lindon_gondolin_battlemaster"):
            "tier-10 capstone fan-out; already at MaxCharacterTier",
        ("lindon_knight_golden_flower", "lindon_warden_gondolin"):
            "tier-10 capstone fan-out; already at MaxCharacterTier",
        ("lindon_knight_golden_flower", "lindon_glorfindel_guard"):
            "tier-10 capstone fan-out; already at MaxCharacterTier",
        ("rivendell_knight_golden_flower", "rivendell_gondolin_battlemaster"):
            "tier-10 capstone fan-out; already at MaxCharacterTier",
        ("rivendell_knight_golden_flower", "rivendell_warden_gondolin"):
            "tier-10 capstone fan-out; already at MaxCharacterTier",
        ("rivendell_knight_golden_flower", "rivendell_glorfindel_guard"):
            "tier-10 capstone fan-out; already at MaxCharacterTier",
        # Villagers enter the tree at the bottom rung, which is also level 1 by design.
        ("villager_dolguldur", "dg_goblin_slave"):
            "villager entering the tree at its level-1 bottom rung",
    }

    @classmethod
    def _troop_tier(cls, level: int) -> int:
        """clamp(ceil((level - 5) / 5), 0, MaxCharacterTier), matching the engine exactly."""
        raw = -((cls._TIER_BAND_FLOOR - level) // cls._TIER_BAND)  # ceil of (level - 5) / 5
        return max(0, min(raw, cls._MAX_CHARACTER_TIER))

    def _upgrade_tier_collapse(self) -> list:
        troops, _ = self._upgrade_troop_index()
        issues = []
        for source_id in sorted(troops):
            source = troops[source_id]
            if source["level"] is None:
                continue
            for target_id in source["upgrades"]:
                target = troops.get(target_id)
                if target is None or target["level"] is None:
                    continue  # BROKEN_TROOP_REF already owns an unresolvable target.
                if (source_id, target_id) in self._LATERAL_BY_DESIGN:
                    continue
                source_tier = self._troop_tier(source["level"])
                target_tier = self._troop_tier(target["level"])
                if target_tier > source_tier:
                    continue
                issues.append(Issue(
                    severity=Severity.ERROR, code="UPGRADE_TIER_COLLAPSE",
                    file=source["file"], line=source["line"], entry_id=source_id,
                    message=(
                        f'upgrades into "{target_id}" (level {target["level"]}, tier '
                        f'{target_tier}) without leaving tier {source_tier}, so vanilla '
                        f"GetXpCostForUpgrade returns 0 for this edge. The engine then divides "
                        f"by it in CampaignUIHelper.GetTroopXPTooltip (a hover on the party "
                        f"screen used to be a CTD), promotes the stack for free in the AI "
                        f"upgrader, and clamps its roster XP to 0. Either move a level so the "
                        f"edge crosses a tier bracket (they are 5 levels wide, starting at 6), "
                        f"or add the pair to _LATERAL_BY_DESIGN with a reason if the sidestep "
                        f"is deliberate"
                    ),
                ))
        return issues

    # Upgrade edges where a child deliberately re-specialises OFF a skill its parent carried
    # for REAL, per skill. Not the ordinary inert baseline noise the ladder rule protects: the
    # parent actually carries the weapon. MIRRORED in rebalance_troops.py's
    # RESPECIALIZATION_EXEMPT_EDGES and in TroopUpgradeSkillMonotonicityTests.cs. All three
    # must agree, or the writer floors a value, this gate calls it a regression, and the clamp
    # puts it back. Adding an entry is a deliberate act, so state why.
    _RESPECIALIZATION_EXEMPT_EDGES = {
        # sagarun_crossbowman carries a real crossbow at 160. Its naffatun child throws
        # javelins and carries neither bow nor crossbow, so both are floored rather than
        # inherited (#554); Throwing takes the ranged curve in their place.
        ("sagarun_crossbowman", "sagarun_naffatun"): {"Bow", "Crossbow"},
    }

    def _skill_sets(self, issues: list):
        """Every SkillSet the engine would see (sync_lord_inline_skills.load_skill_sets over the
        install ROOT, the parent of the Modules folder, and the repo), or None when the install is
        not available and a templated edge is skipped, never faked. A registry that names the sets
        (a test) wins. A read that fails, or finds no vanilla SkillSet defined (TAOM's own always
        load, so an empty result cannot show an unread install), is one ERROR, so an unjudged edge
        is never read as clean. Called only for an edge with a templated side."""
        given = getattr(self.reg, "skill_sets", None)
        if given is not None:
            return given
        if not self.game_modules or not self.game_modules.is_dir():
            return None
        if not hasattr(self, "_skill_sets_memo"):
            try:
                import sys as _sys
                _sys.path.insert(0, str(Path(__file__).resolve().parent))
                import sync_lord_inline_skills as sl
                self._skill_sets_memo = sl.load_skill_sets(str(self.game_modules.parent), str(self.moduledata),
                                                           require_vanilla=True)
                problem = None
            except Exception as exc:   # an install the loader cannot read, or no vanilla SkillSet: say so once
                problem = f"the SkillSets could not be read ({exc})"
            if problem:
                issues.append(Issue(
                    severity=Severity.ERROR, code="UPGRADE_SKILL_REGRESSION",
                    file="troops/", line=0, entry_id="(skill sets)",
                    message=f"{problem}, so no upgrade edge with a skill_template side was judged"))
                self._skill_sets_memo = None
        return self._skill_sets_memo

    def _upgrade_skill_regressions(self) -> list:
        troops, issues = self._upgrade_troop_index()
        issues = list(issues)
        militia = self._militia_bound_ids()
        for source_id in sorted(troops):
            source = troops[source_id]
            for target_id in source["upgrades"]:
                target = troops.get(target_id)
                if target is None:
                    continue  # BROKEN_TROOP_REF already owns an unresolvable target.
                if source_id in militia and target_id in militia:
                    continue
                if source["template"] or target["template"]:
                    # Since v1.5.2 a templated character is its SkillSet with the inline rows laid
                    # over it (sync_lord_inline_skills.effective_skills, #626). Without the install
                    # the SkillSets cannot be read and the edge is skipped, never faked; the CLI
                    # says so, and a failed read is one ERROR from _skill_sets.
                    sets = self._skill_sets(issues)
                    if sets is None:
                        continue
                    import sys as _sys
                    _sys.path.insert(0, str(Path(__file__).resolve().parent))
                    import sync_lord_inline_skills as sl
                    src_skills = sl.effective_skills(source["template"], source["skills"], sets)
                    tgt_skills = sl.effective_skills(target["template"], target["skills"], sets)
                else:
                    src_skills, tgt_skills = source["skills"], target["skills"]
                exempt = self._RESPECIALIZATION_EXEMPT_EDGES.get(
                    (source_id, target_id), ())
                drops = [
                    f"{s} {src_skills.get(s, 0)}->{tgt_skills.get(s, 0)}"
                    f"{' (undeclared, reads as 0)' if s not in tgt_skills else ''}"
                    for s in self._COMBAT_SKILLS
                    if s not in exempt
                    and tgt_skills.get(s, 0) < src_skills.get(s, 0)
                ]
                if not drops:
                    continue
                repair = (
                    f". This troop's skills come from {target['template']} with its inline rows "
                    f"laid over it, so raise that SkillSet (an inline row that differs is "
                    f"SKILL_TEMPLATE_MISMATCH) rather than re-running the clamp, which refuses a "
                    f"templated character" if target["template"] else "")
                issues.append(Issue(
                    severity=Severity.ERROR, code="UPGRADE_SKILL_REGRESSION",
                    file=target["file"], line=target["line"], entry_id=target_id,
                    message=(
                        f'upgrading "{source_id}" into this troop LOWERS {", ".join(drops)}. '
                        f"An upgrade must never cost the player a stat. Re-run "
                        f"tools/rebalance_troops.py, whose clamp pass raises a target to its "
                        f"source rather than leaving the tree reading backwards{repair}"
                    ),
                ))
        return issues

    # -- UPGRADE_ARMOUR_REGRESSION ------------------------------------------ #
    # The equipment half of the ladder rule. A troop's armour in a slot is the average over its
    # battle sets of that slot's item armour (head + body + arm + leg of the item), an unfilled
    # slot counting as 0 because the engine draws each slot from an independently chosen set. A
    # promotion whose target totals less than its source over the five armour slots reads
    # backwards to the player just as a skill drop does; 62 edges shipped that way on 2026-09-04
    # (the Rhun ash capstones in light plate over heavy-plate parents, worst -66) and nothing
    # reported it. tools/fix_upgrade_armour_regressions.py is the clamp that repairs the tree.
    #
    # Item values come from the install (Armory + vanilla), so the check is skipped, never
    # faked, when the registry could not be built. Bare-chested-by-design troops are compared
    # without Body and Cape (a bare torso is the look, so a parent's chest or pauldron does not
    # read as a regression), an edge with a fixed-look troop (_FIXED_LOOK_TROOPS) at either end is
    # not compared at all (the Uruk-hai champion and berserker), and
    # militia-to-militia edges are exempt exactly as they are for skills.
    _EQUIPMENT_ELEM_RE = re.compile(r"<equipment\b[^>]*?/>")

    @staticmethod
    def _slot_armour_avg(rec, slot, armour, folders=None) -> float:
        """A troop's armour in one slot: the mean over its battle sets of the item's summed
        armour, an unfilled or unknown item counting 0. Shared by the two armour gates so they
        cannot disagree about what a troop wears. With `folders` (item id -> Armory folder) each
        item's value is first scaled to the reference cap of the line it belongs to."""
        vals = []
        for st in rec["sets"]:
            iid = st.get(slot)
            v = armour.get(iid, 0) if iid else 0
            if folders is not None and iid:
                v = scale_to_reference_cap(v, item_cap_for(iid, folders.get(iid)))
            vals.append(v)
        return sum(vals) / len(vals) if vals else 0.0

    def _upgrade_armour_regressions(self) -> list:
        armour = getattr(self.reg, "item_armour", None) or {}
        if not armour:
            return []
        troops, _ = self._upgrade_troop_index()
        militia = self._militia_bound_ids()

        def slot_avg(rec, slot):
            return self._slot_armour_avg(rec, slot, armour)

        issues = []
        for source_id in sorted(troops):
            source = troops[source_id]
            if not source["sets"]:
                continue
            for target_id in source["upgrades"]:
                target = troops.get(target_id)
                if target is None or not target["sets"]:
                    continue
                if source_id in militia and target_id in militia:
                    continue
                if source_id in self._FIXED_LOOK_TROOPS or target_id in self._FIXED_LOOK_TROOPS:
                    continue
                slots = self._ARMOUR_SLOTS
                if source_id in self._BODYLESS_BY_DESIGN or target_id in self._BODYLESS_BY_DESIGN:
                    slots = tuple(s for s in slots if s not in ("Body", "Cape"))
                pairs = [(s, slot_avg(source, s), slot_avg(target, s)) for s in slots]
                src_total = sum(p[1] for p in pairs)
                tgt_total = sum(p[2] for p in pairs)
                if tgt_total + 1e-9 >= src_total:
                    continue
                drops = ", ".join(f"{s} {a:.0f}->{b:.0f}" for s, a, b in pairs if b + 1e-9 < a)
                issues.append(Issue(
                    severity=Severity.WARNING, code="UPGRADE_ARMOUR_REGRESSION",
                    file=target["file"], line=target["line"], entry_id=target_id,
                    message=(
                        f'upgrading "{source_id}" into this troop LOWERS its armour total '
                        f"{src_total:.0f}->{tgt_total:.0f} (per-slot battle-set averages: {drops}). "
                        f"A promotion must not make the troop easier to kill. Run "
                        f"tools/fix_upgrade_armour_regressions.py, which steps the target up its "
                        f"own item family or hands it the source's item"
                    ),
                ))
        return issues

    # -- pass 4j: a kingdom's tier sitting under the field two tiers lower ----- #
    # The item curve (tools/rebalance_armor.py) has ONE row, "elite", for levels 31 to 51, so a
    # culture whose tree stops at level 31 (engine tier 6) and one that runs to level 51 (tier 10)
    # target the same item stats, and nothing along the way compared kingdoms with each other:
    # UPGRADE_ARMOUR_REGRESSION is per upgrade edge, the armour analyzer is per culture. On
    # 2026-09-12 a Dunland level-31 noble (182 armour, a lord-row helmet) out-armoured Gondor's
    # level-46 Moon Guard (180) and five of its twelve level-41 capstones (#581).
    #
    # The check is per (culture, engine tier) CELL, on medians: the cell's median total is held
    # against the median of every OTHER culture's median at tier - gap. That asks the player's
    # question ("is this kingdom's tier 9 weaker than everyone else's tier 7?") and is stable:
    # a pairwise troop check produces tens of thousands of pairs, and culture-pair medians are
    # dominated by the elves being twice everyone by design. A culture uniformly OVER the field
    # is not flagged here; tools/analyze_kingdom_armour.py shows that side. Item values come
    # from the install, so the check is skipped, never faked, without them. Villagers are not
    # a culture (characters/npcs_*.xml is left out), and the bare-chested-by-design troops are
    # left out because their totals are not comparable.
    _CROSS_CULTURE_ARMOUR_MARGIN = 20   # ~0.4 of one curve row (+46..48 on a fully slotted troop)
    _CROSS_CULTURE_ARMOUR_TIER_GAP = 2
    _CROSS_CULTURE_ARMOUR_MIN_CULTURES = 3
    # Troops whose kit is off the ladder on purpose. Adding an entry is a decision: state why.
    _ARMOUR_LADDER_EXEMPT = {
        "cave_troll": "non-humanoid; troll plate at level 51 is its own scale",
        "hill_troll": "non-humanoid, no armour by design (the troll pieces are skinned to human_skeleton)",
        "gundabad_mountain_troll": "the hill troll under the Gundabad culture (#1649): non-humanoid, no armour by design",
        "harad_elephant_rider": "bespoke mount rider at level 51 in light kit (rebalance_troops.SKIP_TROOP_IDS)",
        "harad_mumakil_rider": "bespoke mount rider at level 51 in light kit (rebalance_troops.SKIP_TROOP_IDS)",
        "gondor_ithilien_ranger": "tier-10 light ranger kit by design (docs/features/gondor-ithilien-ranger.md)",
        # Feral Orcs (#1063, Mike 2026-10-29): bandits in stolen kingdom kit. As the lowest wearers they would
        # re-tier 13 Mordor, Gundabad and Dol Guldur pieces (markets, loot, armoury levels, the next restat).
        "feral_orcs_snaga": "bandit in stolen kingdom armour; must not anchor its tier (#1063)",
        "feral_orcs_archer": "bandit in stolen kingdom armour; must not anchor its tier (#1063)",
        "feral_orcs_raider": "bandit in stolen kingdom armour; must not anchor its tier (#1063)",
        "feral_orcs_brute": "bandit in stolen kingdom armour; must not anchor its tier (#1063)",
        "feral_orcs_boss": "bandit in stolen kingdom armour; must not anchor its tier (#1063)",
        **{tid: f"fixed look ({why})" for tid, why in _FIXED_LOOK_TROOPS.items()},
    }
    # Gondor noble lines at engine tier 2 to 7 (level 11 to 36), from the "<Region> Noble" troop
    # trees of KEYforce's spec (lotraom-assets tools/gondor_armors_and_troops.md). Mike, 2026-09-25:
    # nobles wear better armour than regular troops of their level. The mesh gate and fixer allow
    # them one tier above their level's ceiling, and they anchor an item a stat band up
    # (rebalance_armor.allowed_mesh_tiers / noble_anchor_level). Unlike _ARMOUR_LADDER_EXEMPT they
    # stay judged and stay in the cross-kingdom cells. Tier 8+ nobles already sit on elite/lord.
    _NOBLE_LINE_TROOPS = (
        # Osgiliath
        "gondor_osg_veteran", "gondor_osg_skirmisher", "gondor_osg_guard", "gondor_osg_dome_guard",
        "gondor_osg_longbowman", "gondor_osg_archer", "gondor_osg_infantry",
        # Cair Andros
        "gondor_ca_noble", "gondor_ca_veteran", "gondor_ca_spearman", "gondor_ca_pikeman",
        "gondor_ca_pikewarden", "gondor_ca_infantry", "gondor_ca_guard", "gondor_ca_warden",
        # Minas Ithil
        "gondor_ith_watcher", "gondor_ith_veteran", "gondor_ith_sergeant", "gondor_ith_longbowman",
        # Minas Tirith
        "gondor_mt_trainee", "gondor_mt_veteran", "gondor_mt_sergeant", "gondor_mt_longbowman",
        # Lossarnach
        "gondor_loss_noble", "gondor_loss_noble_sergeant", "gondor_loss_noble_warden",
        "gondor_loss_noble_captain", "gondor_loss_noble_veteran",
        # Arndir (Pinnath Gelin)
        "gondor_arn_noble", "gondor_arn_noble_t4", "gondor_arn_cavalry", "gondor_arn_knight",
        "gondor_arn_vet_knight", "gondor_arn_infantry", "gondor_arn_vet_infantry",
        "gondor_arn_foot_knight",
        # Blackroot Vale
        "gondor_brv_bowman", "gondor_brv_scout", "gondor_brv_archer", "gondor_brv_vet_archer",
        "gondor_brv_ranger", "gondor_brv_shadowhunter",
        # Serelond
        "gondor_ser_pikeman", "gondor_ser_pikewarden", "gondor_ser_phalanx", "gondor_ser_maceman",
        "gondor_ser_vet_maceman", "gondor_ser_coastwarden", "gondor_ser_noble",
        "gondor_ser_veteran",
        # Lond-Galen
        "gondor_lg_noble", "gondor_lg_crossbowman", "gondor_lg_pavise_crossbowman",
        "gondor_lg_pavise_guard",
        # Dol Amroth
        "gondor_da_noble", "gondor_da_footman", "gondor_da_squire", "gondor_da_cavalry",
        "gondor_da_knight", "gondor_da_infantry", "gondor_da_vet_infantry", "gondor_da_foot_knight",
        # Linhir
        "gondor_lin_noble", "gondor_lin_footman", "gondor_lin_spearman", "gondor_lin_vet_spearman",
        "gondor_lin_high_guard",
        # Tolfalas
        "gondor_tol_arbalest", "gondor_tol_crossbowman", "gondor_tol_vet_crossbowman",
        "gondor_tol_marksman", "gondor_tol_sharpshooter",
        # Calembel (Lamedon)
        "gondor_cal_noble", "gondor_cal_swordsman", "gondor_cal_heavy_swordsman",
        "gondor_cal_sergeant",
        # Ringlo Vale (Lamedon)
        "gondor_ring_militia", "gondor_ring_spearman", "gondor_ring_warden", "gondor_ring_footman",
        "gondor_ring_guardsman",
        # Methir (Harondor)
        "gondor_met_noble", "gondor_met_glaiveman", "gondor_met_glaive_guard",
        "gondor_met_sun_warden", "gondor_met_archer", "gondor_met_vet_archer",
        "gondor_met_composite_archer",
        # Pelargir (Lebennin)
        "gondor_pel_skirmisher", "gondor_pel_veteran", "gondor_pel_infantry",
        "gondor_pel_vet_infantry",
    )
    # One (troop, item) pair each, with its reason: a troop wearing a piece off its level's band,
    # because the armour line ships no variant at that tier or by design. Over-dressed (a piece above the level:
    # fix_armour_mesh_ladder's hand decisions after the KEYforce drop, Mike 2026-09-25) or
    # under-dressed (a piece below it: Arthedain, 2026-10-07). Only that item is excused on that
    # troop: it is not judged there and does not anchor its price; every other slot stays on the ladder.
    _ARMOUR_LADDER_EXEMPT_ITEMS = {
        ("gondor_anf_cavalry", "sk_gd_anf_cav_helmet_heavy_a"): "L21 wears heavy; the line has no medium variant",
        ("gondor_anf_cavalry", "sk_gd_anf_cav_helmet_heavy_b"): "L21 wears heavy; the line has no medium variant",
        ("gondor_anf_vet_cavalry", "sk_gd_ano_pauld_cape_inf_elite_a"): "L26 wears elite; the line has no heavy variant",
        ("gondor_ano_mt_cavalry", "sk_gd_ano_cav_helmet_heavy_a"): "L21 wears heavy; the line has no medium variant",
        ("gondor_ano_peasant", "sk_gd_ano_inf_helmet_med_a"): "L6 wears medium; the line has no light variant",
        ("gondor_bel_recruit_merc", "sk_gd_ano_inf_helmet_med_a"): "L6 wears medium; the line has no light variant",
        ("gondor_lam_swordman", "sk_gd_lam_pauld_cape_heavy_a"): "L16 wears heavy; the line has no light/medium variant",
        ("gondor_lam_swordman", "sk_gd_lam_pauld_cape_heavy_b"): "L16 wears heavy; the line has no light/medium variant",
        ("gondor_loss_axe_thrower", "sk_gd_los_pauld_inf_heavy_a"): "L21 wears heavy; the line has no medium variant",
        ("gondor_loss_axebearer", "sk_gd_los_pauld_inf_heavy_a"): "L16 wears heavy; the line has no light/medium variant",
        ("gondor_loss_lumberman_merc", "sk_gd_ano_inf_helmet_med_a"): "L6 wears medium; the line has no light variant",
        ("gondor_loss_skirmisher", "sk_gd_los_pauld_inf_heavy_a"): "L16 wears heavy; the line has no light/medium variant",
        ("gondor_loss_vet_axebearer", "sk_gd_los_pauld_inf_heavy_a"): "L21 wears heavy; the line has no medium variant",
        ("gondor_pg_archer", "sk_gd_pin_arc_helmet_heavy_a"): "L21 wears heavy; the line has no medium variant",
        ("gondor_pg_archer", "sk_gd_pin_arc_helmet_heavy_b"): "L21 wears heavy; the line has no medium variant",
        ("gondor_pg_cavalry", "sk_gd_osg_pauld_cape_inf_elite_a"): "L26 wears elite; the line has no heavy variant",
        ("gondor_pg_spearman", "sk_gd_pin_spear_helmet_heavy_a"): "L21 wears heavy; the line has no medium variant",
        ("gondor_pg_spearman", "sk_gd_pin_spear_helmet_heavy_b"): "L21 wears heavy; the line has no medium variant",
        # Under-dressed: the Arnor kit has no elite chest, and the rangers are light by choice (Arthedain, 2026-10-07).
        ("arthedain_kings_guard", "sk_ar_art_chest_noble_heavy_a"): "L36 wears heavy; the Arnor kit ships no elite chest",
        ("arthedain_kings_guard", "sk_ar_art_chest_noble_heavy_b"): "L36 wears heavy; the Arnor kit ships no elite chest",
        ("arthedain_evendim_warden", "sk_ar_art_chest_noble_heavy_a"): "L36 wears heavy; the Arnor kit ships no elite chest",
        ("arthedain_evendim_warden", "sk_ar_art_chest_noble_heavy_b"): "L36 wears heavy; the Arnor kit ships no elite chest",
        ("arthedain_steel_bowman", "sk_ar_art_chest_noble_heavy_a"): "L36 wears heavy; the Arnor kit ships no elite chest",
        ("arthedain_steel_bowman", "sk_ar_art_chest_noble_heavy_b"): "L36 wears heavy; the Arnor kit ships no elite chest",
        ("arthedain_ranger_captain", "sk_ar_art_chest_noble_med_a"): "L31 wears medium; the rangers fight light by design",
        ("arthedain_ranger_captain", "sk_ar_art_chest_noble_med_b"): "L31 wears medium; the rangers fight light by design",
        # Rhudaur (#978) wears the same Arnor kit as Arthedain, so its capstone and ranger captain share the reasons.
        ("rhudaur_lord_of_the_angle", "sk_ar_art_chest_noble_heavy_a"): "L36 wears heavy; the Arnor kit ships no elite chest",
        ("rhudaur_lord_of_the_angle", "sk_ar_art_chest_noble_heavy_b"): "L36 wears heavy; the Arnor kit ships no elite chest",
        ("rhudaur_ranger_captain", "sk_ar_art_chest_noble_med_a"): "L31 wears medium; the rangers fight light by design",
        ("rhudaur_ranger_captain", "sk_ar_art_chest_noble_med_b"): "L31 wears medium; the rangers fight light by design",
    }

    def _cross_culture_armour_inversions(self) -> list:
        armour = getattr(self.reg, "item_armour", None) or {}
        if not armour:
            return []
        folders = getattr(self.reg, "item_folder", None) or {}
        troops, _ = self._upgrade_troop_index()
        cells = {}
        lowest = {}
        for tid in sorted(troops):
            rec = troops[tid]
            fname = re.split(r"[\\/]", rec["file"])[-1]
            if not fname.startswith("troops_") or not fname.endswith(".xml"):
                continue
            if rec["level"] is None or not rec["sets"]:
                continue
            if tid in self._ARMOUR_LADDER_EXEMPT or tid in self._BODYLESS_BY_DESIGN:
                continue
            culture = fname[len("troops_"):-len(".xml")]
            total = sum(self._slot_armour_avg(rec, s, armour, folders) for s in self._ARMOUR_SLOTS)
            key = (culture, self._troop_tier(rec["level"]))
            cells.setdefault(key, []).append(total)
            if key not in lowest or total < lowest[key][0]:
                lowest[key] = (total, tid, rec)
        issues = []
        for hit in cross_culture_armour_inversions(
                cells, self._CROSS_CULTURE_ARMOUR_MARGIN, self._CROSS_CULTURE_ARMOUR_TIER_GAP,
                self._CROSS_CULTURE_ARMOUR_MIN_CULTURES):
            _, low_id, low_rec = lowest[(hit["culture"], hit["tier"])]
            field = ", ".join(f"{c} {m:.0f}" for c, m in hit["field"])
            issues.append(Issue(
                severity=Severity.WARNING, code="CROSS_CULTURE_ARMOUR_INVERSION",
                file=low_rec["file"], line=low_rec["line"],
                entry_id=f'{hit["culture"]}/tier{hit["tier"]}',
                message=(
                    f'{hit["culture"]} tier {hit["tier"]} troops total median {hit["median"]:.0f} '
                    f'armour (scaled to a {REFERENCE_CAP} chest cap) over {hit["n"]} troop(s), '
                    f'{hit["shortfall"]:.0f} under the {hit["field_median"]:.0f} the other kingdoms '
                    f'field at tier {hit["field_tier"]} ({field}); weakest here: {low_id}. A player reads that '
                    f"as a top-tier troop dressed worse than everyone else's mid-tier. The repair "
                    f"is a roster or curve decision, not a script: run "
                    f"tools/analyze_kingdom_armour.py for the culture x tier picture, or add the "
                    f"troop to _ARMOUR_LADDER_EXEMPT with a reason if the kit is off the ladder "
                    f"on purpose"
                ),
            ))
        return issues

    # -- WORN_ARMOUR_CEILING / WORN_ARMOUR_FLOOR ----------------------------- #
    # What a troop's battle sets add up to per region (head, body, arm, leg), held against
    # rebalance_armor.WORN_ARMOUR_CEILING (vanilla's best troop plus 10: no spawn may reach past it)
    # and WORN_ARMOUR_FLOOR (the least head and body a medium, heavy or elite troop may wear; below it
    # a one-handed hit the model clears for plain gear can kill). The limits and the arithmetic live
    # in the curve module so the analyzer, the writer and this gate cannot disagree (#1271).
    #
    # The reach is per SLOT. Equipment.GetRandomEquipmentElements re-rolls the set index inside its
    # slot loop whenever the seed is not -1, and a troop spawn passes CharacterHelper's face seed
    # (abs(...) % 2000, never -1), so a campaign battle draws Head, Body, Cape, Gloves and Leg from
    # five independent sets (v1.5.7 TaleWorlds.Core.Equipment.cs:549-590), so a per-set reading
    # misses what real spawns reach.
    #
    # Item stats come from the install, so the pass is skipped without them and the caller says so;
    # a missing curve module is its own stated warning, because a gate that checks nothing must not
    # read as a clean run. Exempt, bodyless and creature troops follow the cross-culture gate; the
    # bodyless keep the head floor and lose only the body one.
    #
    # TRANSITIONAL: the ceiling is meant to be an ERROR, but the live Armory is unversioned, so
    # an ERROR would fail the commit hook of every contributor whose install still holds the
    # pre-#1271 item values (docs/features/armor-balance.md, "The apply sequence"). It ships as a
    # WARNING until the rewritten Armory has reached them all. The severity is WORN_ARMOUR_CEILING_SEVERITY, shared with
    # the "(tooling)" issue below; when it flips, in the SAME change, follow the steps in the
    # comment on that constant, then update the codes-doc row.
    #
    # The creature skip is the id half of analyze_kingdom_armour.classify: the analyzer also matches
    # the display name and BESPOKE_RIDERS, and a test pins that every troop it skips that way is
    # in _ARMOUR_LADDER_EXEMPT, so the gate reaches the same troops.
    _WORN_ARMOUR_CREATURE_MARKERS = ("troll", "creature")

    def _worn_armour_limits(self) -> list:
        stats = getattr(self.reg, "item_armour_stats", None) or {}
        if not stats:
            return []   # no install: skipped, and validate_moduledata.main announces it
        ra = _curve()
        if ra is None or not hasattr(ra, "worn_armour_breaches"):
            return [Issue(
                severity=WORN_ARMOUR_CEILING_SEVERITY, code="WORN_ARMOUR_CEILING", file="tools/rebalance_armor.py",
                line=0, entry_id="(tooling)",
                message=("the armour curve module (tools/rebalance_armor.py) cannot be imported, so this "
                         "pass checked nothing against WORN_ARMOUR_CEILING or WORN_ARMOUR_FLOOR. "
                         "Not checked is not clean."),
            )]
        items = {iid: {"stats": s} for iid, s in stats.items()}
        troops, _ = self._upgrade_troop_index()
        issues = []
        for tid in sorted(troops):
            rec = troops[tid]
            fname = re.split(r"[\\/]", rec["file"])[-1]
            if not fname.startswith("troops_") or not fname.endswith(".xml"):
                continue
            if rec["level"] is None or not rec["sets"]:
                continue
            if tid in self._ARMOUR_LADDER_EXEMPT or any(m in tid.lower() for m in self._WORN_ARMOUR_CREATURE_MARKERS):
                continue
            worst, best = ra.worn_armour_extremes_per_slot(rec, items)
            hit = ra.worn_armour_breaches(rec["level"], worst, best, bodyless=tid in self._BODYLESS_BY_DESIGN)
            band = ra.level_to_band(rec["level"])
            if hit["ceiling"]:
                issues.append(Issue(
                    severity=WORN_ARMOUR_CEILING_SEVERITY, code="WORN_ARMOUR_CEILING",
                    file=rec["file"], line=rec["line"], entry_id=tid,
                    message=(
                        "a spawn can wear more armour than any troop may, before item modifiers: "
                        + ", ".join(f"{r} {v} (ceiling {limit})" for r, v, limit in hit["ceiling"])
                        + ". The ceiling is vanilla's best troop plus 10, summed over the five armour "
                          "slots with each slot drawn from any battle set. Swap the piece that adds "
                          "most for one lower in its line, or reprice the item: python "
                          "tools/analyze_kingdom_armour.py lists every troop under \"Worn floor and "
                          "ceiling\""
                    ),
                ))
            if hit["floor"]:
                issues.append(Issue(
                    severity=Severity.WARNING, code="WORN_ARMOUR_FLOOR",
                    file=rec["file"], line=rec["line"], entry_id=tid,
                    message=(
                        f"a spawn can wear less than a level {rec['level']} {band} troop should: "
                        + ", ".join(f"{r} {v} (floor {f})" for r, v, f in hit["floor"])
                        + ". Under the floor a one-handed hit that the model clears for plain gear "
                          "can kill. The worst case takes each slot from the battle set that fills "
                          "it least. Fill the slot in every battle set from the troop's kingdom kit "
                          "at its band; python tools/analyze_kingdom_armour.py lists every troop "
                          "under \"Worn floor and ceiling\""
                    ),
                ))
        return issues

    # -- ENLISTMENT_KIT_RANK_REGRESSION -------------------------------------- #
    # The player draws one enlistment kit per rank and keeps them all, so each kit is held against every
    # kit the resolver issued before it (generate_enlistment_rosters.rank_chains mirrors
    # EnlistmentRosterResolver). The
    # rule is generate_enlistment_rosters.rank_regressions, which the generator's --repair-ranks
    # applies too, so the gate and the repair cannot disagree (#1290). Armour comes from the install,
    # so the pass is skipped without it, and weapons that cannot be priced are a stated warning while
    # the armour half still runs.
    def _kit_weapon_info(self):
        return kit_weapon_info(self.moduledata, self.game_modules, getattr(self.reg, "launchers", None) or {},
                               getattr(self.reg, "mount_barred_usages", None))

    @staticmethod
    def _promoted_source(culture):
        """(source culture, True when the promoter's item map rewrites this file's clone), or (None, False)."""
        import sys as _sys
        _sys.path.insert(0, str(Path(__file__).resolve().parent))
        try:
            import promote_borrowed_cultures as pbc
        except Exception:   # the promoter reads its layout file at import; any failure only loses the hint
            return None, False
        cfg = pbc.TARGETS.get(culture)
        if not cfg:
            return None, False
        return pbc.block_cfg(cfg, ENLISTMENT_KITS_REL)["src"], (
            ENLISTMENT_KITS_REL in cfg.get("item_map_files", ()) and bool(cfg.get("item_map")))

    def _enlistment_kit_rank_regressions(self, weapon_info=None) -> list:
        path = self.moduledata / ENLISTMENT_KITS_REL
        stats = getattr(self.reg, "item_armour_stats", None) or {}
        if not path.is_file() or not stats:
            return []   # no kit file, or no install: skipped, and validate_moduledata.main announces the second
        import sys as _sys
        _sys.path.insert(0, str(Path(__file__).resolve().parent))
        try:
            import generate_enlistment_rosters as ger
        except (ImportError, AssertionError) as exc:   # the generator asserts its tables at import
            return [Issue(severity=Severity.WARNING, code=ENLISTMENT_KIT_RANK_CODE, file=self._rel(path), line=0,
                          entry_id="(tooling)",
                          message=(f"tools/generate_enlistment_rosters.py cannot be imported ({exc!r}), so no kit "
                                   "was judged. Not checked is not clean."))]
        text = path.read_bytes().decode("utf-8-sig")
        try:
            kits = ger.read_kits(text)
        except ET.ParseError:
            return []   # the schema pass reports a file that does not parse
        issues = []
        if weapon_info is None:
            weapon_info, problem = self._kit_weapon_info()
            if problem:
                issues.append(Issue(
                    severity=Severity.WARNING, code=ENLISTMENT_KIT_RANK_CODE, file=self._rel(path), line=0,
                    entry_id="(weapons)",
                    message=(f"{problem}, so no kit's weapons were compared with the kits before it; "
                             "the armour totals were. Not checked is not clean."),
                ))
        unresolved = ger.unresolved_kit_items(kits, stats, weapon_info)
        if unresolved:
            issues.append(Issue(
                severity=Severity.WARNING, code=ENLISTMENT_KIT_RANK_CODE, file=self._rel(path), line=0,
                entry_id="(unresolved)",
                message=("these kit pieces have no armour values or no weapon price, so the rank rule counts "
                         f"them as nothing: {', '.join(unresolved)}"),
            ))
        promoted = ger.promoter_owned_cultures(text)
        for high, earlier, reasons in ger.enlistment_kit_findings(kits, stats, weapon_info):
            # A dropped category is no regression: the player keeps every earlier kit. The repair
            # tool's dry run lists them; only a lower armour total or a weaker weapon is a finding.
            reasons = ger.regression_reasons(reasons)
            if not reasons:
                continue
            culture = high[0]
            rid = "enlist_" + "_".join(high)
            if culture in promoted:
                repair = self._promoted_repair(ger, kits, stats, weapon_info, earlier, high)
            elif culture == "default":
                repair = ("the default kits are hand-authored: change DEFAULT_ROSTER_ITEMS in "
                          "tools/generate_enlistment_rosters.py and the roster in this file together")
            else:
                repair = (f"python tools/generate_enlistment_rosters.py --repair-ranks --culture {culture} plans "
                          "the change from the culture's troop gear, or says it found none; read it, then add --apply")
            at = text.find(f'id="{rid}"')
            issues.append(Issue(
                severity=ENLISTMENT_KIT_RANK_SEVERITY, code=ENLISTMENT_KIT_RANK_CODE, file=self._rel(path),
                line=text.count("\n", 0, at) + 1 if at >= 0 else 0, entry_id=rid,
                message=("the kit is weaker than what the player drew before it ("
                         + ", ".join("enlist_" + "_".join(c) for c in earlier) + "): "
                         + "; ".join(t for _kind, t in reasons) + f". Repair: {repair}."),
            ))
        return issues

    def _promoted_repair(self, ger, kits, stats, weapon_info, earlier, high):
        """The repair text for a promoted culture's finding: the source chain first, or the item map
        when the source chain holds and the clone differs from it only where the map rewrote it."""
        culture = high[0]
        src, mapped = self._promoted_source(culture)
        rerun = f"python tools/promote_borrowed_cultures.py --only {culture} --apply"
        if not src:
            return ("promote_borrowed_cultures.py clones this culture's kits from its source culture: repair "
                    f"the source with --repair-ranks --culture <source> --apply, then run {rerun}")
        pairs = [((src,) + c[1:] if c[0] == culture else c, c) for c in list(earlier) + [high]]
        source_clean = (all(s in kits for s, _c in pairs)
                        and not ger.regression_reasons(ger.rank_regressions(
                            [(s, kits[s]) for s, _c in pairs[:-1]], kits[pairs[-1][0]],
                            stats, weapon_info, mounted=high[1] == "cavalry")))
        if mapped and source_clean:
            changed = [f"{slot} {kits[s][slot]} -> {kits[c][slot]}"
                       for s, c in pairs
                       for slot in sorted(set(kits[s]) | set(kits[c]))
                       if kits[s].get(slot) and kits[c].get(slot) and kits[s][slot] != kits[c][slot]]
            return (f"the source kits hold the rule, so the item_map of TARGETS['{culture}'] in "
                    f"tools/promote_borrowed_cultures.py makes the difference ({'; '.join(changed)}): change the "
                    f"row that maps a piece to a weaker one, then run {rerun}")
        return (f"promote_borrowed_cultures.py clones this culture's kits from {src}: repair the source with "
                f"python tools/generate_enlistment_rosters.py --repair-ranks --culture {src} --apply, then run {rerun}")

    # -- ARMOUR_MESH_TIER_LADDER --------------------------------------------- #
    # An item id carries the tier the artist modelled (_light_ ... _lord_); the ladder
    # (rebalance_armor.MESH_TIER_LADDER, the maintainer's table 2026-09-16) says which of
    # those a troop LEVEL may wear. The stat curve prices an item by its lowest wearer, so a
    # level-11 snaga put in the six Gundabad `_lord_` chests by the 2026-05 fan-out anchored
    # the whole lord line to the light band: 20 body armour under a 25 kg plate mesh while
    # the medium line sat at 31 (#609). Over-dressed drags the mesh down for every troop
    # above it; under-dressed is cosmetic (1,283 rows pre-exist), which is why both warn.
    # Needs no install: the tier is in the id. Troop files only; hero kit is meant to be lord
    # kit, and the same exempt troops as the cross-culture gate never take part.
    def _armour_mesh_tier_ladder(self) -> list:
        ra = _curve()
        if ra is None or not hasattr(ra, "mesh_ladder_violations"):
            return []
        troops, _ = self._upgrade_troop_index()
        scoped = {}
        for tid, rec in troops.items():
            fname = re.split(r"[\\/]", rec["file"])[-1]
            if not fname.startswith("troops_") or not fname.endswith(".xml"):
                continue
            scoped[tid] = rec
        exempt = set(self._ARMOUR_LADDER_EXEMPT) | set(self._BODYLESS_BY_DESIGN)
        issues = []
        for hit in ra.mesh_ladder_violations(scoped, exempt=exempt,
                                             noble=set(self._NOBLE_LINE_TROOPS),
                                             exempt_items=set(self._ARMOUR_LADDER_EXEMPT_ITEMS)):
            over = hit["direction"] == "over"
            issues.append(Issue(
                severity=Severity.WARNING, code="ARMOUR_MESH_TIER_LADDER",
                file=hit["file"], line=hit["line"], entry_id=hit["troop"],
                message=(
                    f'{"over" if over else "under"}-dressed: level {hit["level"]} wears '
                    f'{hit["item"]} ({hit["tier"]} mesh) in {hit["sets"]} battle set(s) of slot '
                    f'{hit["slot"]}; the ladder allows {"/".join(hit["allowed"])} at that level. '
                    + ("A low wearer anchors the whole line to its band under the kingdom-cap "
                       "curve, so every higher troop in that mesh loses armour: run "
                       "tools/fix_armour_mesh_ladder.py (dry-run, then --apply), then re-derive "
                       "and restat"
                       if over else
                       "Cosmetic; the troop-level gates already price it. A roster swap up the "
                       "same line is the fix, or the ladder row if the kit is right")
                ),
            ))
        return issues

    # -- TOP_TIER_ARMOUR_WORN_LOW ------------------------------------------- #
    # The restat prices an Armory piece at its lowest battle wearer's band, so a troop of level 30 or lower
    # in a piece a tier 7 to 10 troop (rebalance_armor.TOP_TIER_LEVEL, 36) also wears drags it down for that
    # troop (the Mirkwood palace guard chest at body 8 on a level 51 guard, 2026-11-14). One warning per piece:
    # tools/generate_armour_band_clones.py gives its low wearers a band clone or its top wearers a stronger
    # piece. The scope is rebalance_armor.shared_down_pieces, the generator's own rule, over troops_*.xml
    # with the ladder's exemptions; a warning because the Armory is unversioned.
    def _top_tier_armour_worn_low(self) -> list:
        ra = _curve()
        folders = getattr(self.reg, "item_folder", None) or {}
        if ra is None or not hasattr(ra, "shared_down_pieces") or not folders:
            return []
        troops, _ = self._upgrade_troop_index()
        scoped = {tid: rec for tid, rec in troops.items()
                  if re.split(r"[\\/]", rec["file"])[-1].startswith("troops_")}

        def eligible(iid):
            return (folders.get(iid) is not None and not ra.band_clone_parts(iid)
                    and ra.mesh_tier_of(iid) != "civilian" and not ra.is_monster_kit(iid))

        issues = []
        shared = ra.shared_down_pieces(scoped, exempt=set(self._ARMOUR_LADDER_EXEMPT),
                                       noble=set(self._NOBLE_LINE_TROOPS),
                                       exempt_items=set(self._ARMOUR_LADDER_EXEMPT_ITEMS), eligible=eligible)
        for iid, rec in shared.items():
            top = scoped[rec["top"][0]]
            low = ", ".join(f'{band} {len(ids)} ({ids[0]})' for band, ids in rec["low"].items())
            issues.append(Issue(
                severity=Severity.WARNING, code="TOP_TIER_ARMOUR_WORN_LOW",
                file=top["file"], line=top["line"], entry_id=iid,
                message=(
                    f'{iid} is worn in battle by {len(rec["top"])} troop(s) of level {ra.TOP_TIER_LEVEL}+ '
                    f'({rec["top"][0]}) and by troops of level 30 or lower: {low}. The restat prices it at '
                    f'its lowest wearer\'s band, so the top-tier troop wears low armour: run '
                    f'tools/generate_armour_band_clones.py (dry run, then --apply), then re-derive and restat'
                ),
            ))
        return issues

    # -- ARMOUR_COLOUR_CLASH ------------------------------------------------- #
    # A battle set that puts two metals (gold, bronze, silver) side by side looks wrong. Families come from
    # tools/data/armour_colour_families.json (tools/scan_armour_colours.py); the clash rule is its clashes().
    # One warning per troop of troops_*.xml, at its first clashing set. A warning: the table is a measure of
    # the art.
    def _armour_colour_clashes(self) -> list:
        try:
            import scan_armour_colours as sac
            colours = sac.load_table()
        except Exception as exc:  # a broken import is stated, not hidden
            return [Issue(severity=Severity.WARNING, code="ARMOUR_COLOUR_CLASH", file="tools/scan_armour_colours.py",
                          line=0, entry_id="(table)", message=f"the colour rule did not load: {type(exc).__name__}: {exc}")]
        if not colours:
            return [Issue(severity=Severity.WARNING, code="ARMOUR_COLOUR_CLASH", file="tools/data/armour_colour_families.json",
                          line=0, entry_id="(table)",
                          message="the colour table is missing or empty, so this pass checked nothing: run "
                                  "python tools/scan_armour_colours.py --apply")]
        troops, _ = self._upgrade_troop_index()
        issues = []
        for tid, rec in sorted(troops.items()):
            if not re.split(r"[\\/]", rec["file"])[-1].startswith("troops_"):
                continue
            hits = [(i, sac.set_clashes({sl: sac.family_of(iid, colours) for sl, iid in st.items()}))
                    for i, st in enumerate(rec["sets"])]
            hits = [(i, pairs) for i, pairs in hits if pairs]
            if not hits:
                continue
            i, pairs = hits[0]
            st = rec["sets"][i]
            a, b = pairs[0]
            issues.append(Issue(
                severity=Severity.WARNING, code="ARMOUR_COLOUR_CLASH",
                file=rec["file"], line=rec["line"], entry_id=tid,
                message=(
                    f'{len(hits)} battle set(s) mix two metals (gold, bronze, silver); set {i}: '
                    f'{a} {st[a]} ({sac.family_of(st[a], colours)}) beside {b} {st[b]} ({sac.family_of(st[b], colours)}). Swap a piece '
                    f"for one in the set's colour; a piece the measure reads wrong goes in "
                    f'tools/armour_colour_overrides.json, then python tools/scan_armour_colours.py --apply'
                ),
            ))
        return issues

    # -- BAND_CLONE_SOURCE_WORN_LOW ------------------------------------------ #
    # The restat prices the source of an armour band clone at the elite band, so a set below that band that
    # still names it gets elite armour: the Mirkwood recruit enlistment kits went from 23 to 90 (review
    # 2026-11-17). Every set of ModuleData that is not a lord's or an elite-band troop's battle set takes the
    # clone of its band (generate_armour_band_clones.sources_worn_low, the generator's own rule). A warning,
    # one per set and slot.
    def _band_clone_source_worn_low(self) -> list:
        try:
            import generate_armour_band_clones as gbc
            worn = gbc.sources_worn_low(self.moduledata)
        except Exception as exc:  # the rule needs its spec; a broken import is stated, not hidden
            return [Issue(severity=Severity.WARNING, code="BAND_CLONE_SOURCE_WORN_LOW", file="tools", line=0,
                          entry_id="generate_armour_band_clones",
                          message=f"the band clone rule could not run: {exc}")]
        issues = []
        for w in worn:
            band = w.band
            issues.append(Issue(
                severity=Severity.WARNING, code="BAND_CLONE_SOURCE_WORN_LOW",
                file=self._rel(self.moduledata / w.file), line=w.line, entry_id=w.container,
                message=(
                    f'{w.container} ({"civilian" if w.civilian else "battle"} set, {w.slot}) wears {w.item}, the '
                    f'source of an armour band clone, at the {band} band. The restat prices the source at the elite '
                    f'band: run tools/generate_armour_band_clones.py --apply (it writes the {band} clone), or the '
                    f'generator that owns the file'
                ),
            ))
        return issues

    # -- LORD_ARMOUR_RANGE -------------------------------------------------- #
    # A hero wears one whole battle set (Hero.SetInitialValuesFromCharacter), so a lord's figure on
    # each part is his worst whole set, held to the culture's best elite-band troop on that part (of
    # the lord's race when the culture has one; a culture with none, Khand or the Abanissa, takes the
    # culture of its templates). Only a part more than TOLERANCE (and SHORT_MIN_POINTS) under warns.
    # His best whole set over that troop plus CEILING_MARGIN is the ceiling. Every lord a generic
    # template alone dresses wears the same sets, so the template is one row naming them; a lord with
    # a roster of his own and the fallback and ruler rosters are a row each. The rule, the reference
    # and the fixer are tools/fix_lord_kits.py (#1271); the values are the install's.
    def _lord_armour_range(self) -> list:
        stats = getattr(self.reg, "item_armour_stats", None) or {}
        if not stats:
            return []   # no install: skipped, and validate_moduledata.main announces it
        lk = _lord_kits()

        def tooling(file, message):
            return Issue(severity=Severity.WARNING, code="LORD_ARMOUR_RANGE", file=file, line=0,
                         entry_id="(tooling)", message=message)

        if lk is None:
            return [tooling("tools/fix_lord_kits.py",
                            "tools/fix_lord_kits.py cannot be imported, so this pass checked nothing "
                            "against LORD_ARMOUR_RANGE. Not checked is not clean.")]
        items = {iid: {"stats": s} for iid, s in stats.items()}
        troops, _ = self._upgrade_troop_index()
        exempt = set(self._ARMOUR_LADDER_EXEMPT) | set(self._BODYLESS_BY_DESIGN)
        reference = lk.reference_troops(troops, exempt)
        sets_dir = self.moduledata / "equipmentsets"
        templates = lk.dat.load_battle_templates(str(sets_dir))
        failures = []
        lords = lk.load_lords(self.moduledata, failures)
        issues = [tooling(self._rel(Path(path)),
                          f"this file could not be parsed ({err}), so its lords were not judged "
                          f"against LORD_ARMOUR_RANGE") for path, err in failures]
        if not lords:
            issues.append(tooling("characters/", "the pass read no lords from characters/*.xml or "
                                                 "lords.xslt, so LORD_ARMOUR_RANGE checked nothing"))
            return issues
        fallback = lk.fallback_lords(lk.load_fallback_rosters(sets_dir / "taom_lord_template_equipment.xml"), lords)
        generic = lk.load_generic_templates(sorted(sets_dir.glob("taom_equipment_sets_*.xml")))
        cultures = {rid: t["culture"] for rid, t in generic.items()}
        groups = {}
        for row in lk.judge_lords(lords + fallback, templates, reference, items, cultures):
            if not (row["short"] or row["over"]):
                continue
            if row["generic"]:
                groups.setdefault((row["generic"], row["culture"], row["judged_as"], row["race"]), []).append(row)
                continue
            judged = "" if row["judged_as"] == row["culture"] else f" (judged as {row['judged_as']}, the culture of his templates)"
            where = dict(file=self._rel(Path(row["file"])), line=row["line"], entry_id=row["lord"])
            issues += self._lord_range_issues(lk, row, where, f"a {row['culture']} lord{judged}",
                                              "a named lord's own roster is a hand decision")
        for (tmpl, culture, judged_as, _race), rows in sorted(groups.items(), key=lambda kv: str(kv[0])):
            ids = sorted(r["lord"] for r in rows)
            shown = ", ".join(ids[:6]) + (", ..." if len(ids) > 6 else "")
            judged = "" if judged_as == culture else f" (judged as {judged_as}, the culture of their templates)"
            path = generic[tmpl[0]]["file"] if tmpl[0] in generic else rows[0]["file"]
            where = dict(file=self._rel(Path(path)), line=0, entry_id=", ".join(tmpl))
            who = (f"the generic template {', '.join(tmpl)}, worn by {len(ids)} "
                   f"lord{'s' if len(ids) > 1 else ''} ({shown}) of {culture}{judged},")
            issues += self._lord_range_issues(lk, rows[0], where, who,
                                              "the template is planned by python tools/fix_lord_kits.py "
                                              "(lord pool first, then elite troop pieces)")
        return issues

    @staticmethod
    def _lord_range_issues(lk, row, where, who, fix) -> list:
        out = []
        if row["short"]:
            parts = ", ".join(f"{p} {w} < {r} ({t})" for p, (w, r, t) in row["short"].items())
            out.append(Issue(severity=Severity.WARNING, code="LORD_ARMOUR_RANGE", **where, message=(
                f"floor: {who} whose worst whole battle set is more than "
                f"{round(lk.TOLERANCE * 100)} percent and {lk.SHORT_MIN_POINTS} points under the culture's "
                f"best elite-band troop on {parts}. A hero wears one set entire; {fix}")))
        if row["over"]:
            parts = ", ".join(f"{p} {b} > {lim}" for p, (b, lim) in row["over"].items())
            out.append(Issue(severity=Severity.WARNING, code="LORD_ARMOUR_RANGE", **where, message=(
                f"ceiling: {who} whose best whole battle set passes the culture's best elite-band troop "
                f"plus {lk.CEILING_MARGIN} on {parts}. Check the piece against python "
                f"tools/fix_lord_kits.py's pool table before a restat")))
        return out

    def _mounted_dwarves(self) -> list:
        mounted_rosters = self._mounted_rosters()
        issues = []
        for path in self._xml_files():
            raw = self._read(path)
            # Mask comments but keep newlines so line attribution stays accurate.
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), raw)
            rel = self._rel(path)
            for m in self._NPC_BLOCK_RE.finditer(text):
                attrs, body = m.group(1), m.group(2) or ""
                race = self._RACE_ATTR_RE.search(attrs)
                # An absent race attribute means human (the engine default).
                if not race or race.group(1) != self._DWARF_RACE:
                    continue
                idm = re.search(r'\bid="([A-Za-z0-9_.\-]+)"', attrs)
                entry_id = idm.group(1) if idm else "(unnamed)"
                line = _lineno(text, m.start())

                # Resolve every mount this dwarf can reach BEFORE judging either
                # rule: his own inline equipment, then every standalone roster he
                # names. Both are read even when the inline half already has a
                # mount, so an allowlisted ram cannot stop the named roster from
                # being looked at.
                reachable = [(mid, "its own equipment") for mid in self._mounts_in(body)]
                for ref in self._EQSET_REF_RE.findall(body):
                    reachable += [(mid, f'roster "{ref}"')
                                  for mid in mounted_rosters.get(ref, ())]
                rides_a_dwarf_mount = any(_is_dwarf_mount(mid) for mid, _ in reachable)

                group = self._GROUP_ATTR_RE.search(attrs)
                if (group and group.group(1) in self._MOUNTED_GROUPS
                        and not rides_a_dwarf_mount):
                    issues.append(Issue(
                        severity=Severity.ERROR, code="MOUNTED_DWARF",
                        file=rel, line=line, entry_id=entry_id,
                        message=(
                            f'dwarf is default_group="{group.group(1)}" — for a troop that IS the '
                            f"battlefield formation; for a hero it drives the party-screen icon and "
                            f"tooltips while GetFormationClass reads equipment instead. Either way "
                            f"it declares a dwarf as cavalry. Use Infantry or Ranged"
                        ),
                    ))

                # One issue per character, naming the first mount the allowlist
                # does not cover. Reporting the ram as well would bury the defect.
                offender = next(((mid, src) for mid, src in reachable
                                 if not _is_dwarf_mount(mid)), None)
                if offender is not None:
                    mount, source = offender
                    issues.append(Issue(
                        severity=Severity.ERROR, code="MOUNTED_DWARF",
                        file=rel, line=line, entry_id=entry_id,
                        message=(
                            f'dwarf is given mount "{mount}" via {source} — for a hero this alone '
                            f"decides the formation (GetFormationClass ignores default_group when "
                            f"IsHero), and the dwarf skeleton's rider bone is misaligned, so he "
                            f"spawns inside the horse mesh. Clear the Horse and HorseHarness slots"
                        ),
                    ))
        return issues

    # -- CREATURE_GEAR_OBTAINABLE ------------------------------------------- #
    # Troll weapons and armour are for trolls: a player must never buy, smith or win them
    # (Mike, 2026-10-02). The engine keeps an item out of shops, workshops, loot and TAOM's
    # tournament pool only through is_merchandise="false", and out of the smithy only through
    # is_hidden="true" on its crafting pieces (the designer and the unlock roll read it). Both live
    # in the unversioned Armory, where Troll Mace I and the troll shield shipped as merchandise and
    # all 12 pieces were researchable, so a reinstall can bring them back with nothing in the repo
    # changing: this pass is the in-repo half of that fix. The gear set is every item a troll-race
    # character can reach (inline rosters and the standalone rosters it names) plus the named
    # extras no troop carries. Skipped, never faked, without the install.
    _CREATURE_GEAR_RACES = frozenset({"cave_troll", "hill_troll"})
    _CREATURE_GEAR_EXTRA = {
        "wm_cave_troll_shield_a01": "the Armory's troll shield, which no troop carries",
    }
    _CREATURE_GEAR_REPAIR = ("repair: python tools/lock_creature_gear.py --apply, after adding a new item "
                             "or piece to its lists")

    def _roster_items(self) -> dict:
        """Standalone EquipmentRoster id -> every item id it names, any slot, any set."""
        rosters = {}
        for path in self._xml_files():
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), self._read(path))
            for m in self._ROSTER_RE.finditer(text):
                rosters.setdefault(m.group(1), set()).update(self._ITEM_REF_ATTR_RE.findall(m.group(2)))
        return rosters

    def _creature_gear(self) -> dict:
        """Creature-only item id -> why it is creature-only."""
        gear = {}
        rosters = None
        for path in self._xml_files():
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), self._read(path))
            for m in self._NPC_BLOCK_RE.finditer(text):
                attrs, body = m.group(1), m.group(2) or ""
                race = self._RACE_ATTR_RE.search(attrs)
                if not race or race.group(1) not in self._CREATURE_GEAR_RACES:
                    continue
                idm = re.search(r'\bid="([A-Za-z0-9_.\-]+)"', attrs)
                why = f'worn by the {race.group(1)} "{idm.group(1) if idm else "(unnamed)"}"'
                ids = set(self._ITEM_REF_ATTR_RE.findall(body))
                refs = self._EQSET_REF_RE.findall(body)
                if refs:
                    rosters = self._roster_items() if rosters is None else rosters
                    for ref in refs:
                        ids |= rosters.get(ref, set())
                for iid in ids:
                    gear.setdefault(iid, why)
        for iid, why in self._CREATURE_GEAR_EXTRA.items():
            gear.setdefault(iid, why)
        return gear

    def _creature_gear_obtainable(self) -> list:
        trade, hidden = self.reg.item_trade, self.reg.hidden_pieces
        if not trade or not hidden:
            return []   # no install: skipped, and the caller already reports install-gated passes
        issues = []
        gear = self._creature_gear()
        if len(gear) <= len(self._CREATURE_GEAR_EXTRA):
            # A gate that silently checks nothing reads exactly like a clean run.
            return [Issue(
                severity=Severity.ERROR, code=CREATURE_GEAR_CODE, file=self._rel(self.moduledata), line=0,
                entry_id="(index)",
                message=(f"no {'/'.join(sorted(self._CREATURE_GEAR_RACES))} character was found, so no "
                         "troll gear was checked. A renamed race or a moved troop file empties this "
                         "gate; restore it or update _CREATURE_GEAR_RACES"),
            )]
        seen_pieces = set()
        for iid in sorted(gear):
            rec = trade.get(iid)
            if rec is None:
                continue   # an undefined id is BROKEN_ITEM_REF's finding
            where = self._rel(Path(rec.file))
            if rec.merchandise:
                issues.append(Issue(
                    severity=Severity.ERROR, code=CREATURE_GEAR_CODE, file=where, line=rec.line, entry_id=iid,
                    message=(f'{iid} ({gear[iid]}) is merchandise in its XML, so shops, workshops, '
                             f"loot and tournament prizes can hand it to a player. Set "
                             f'is_merchandise="false" on the item ({self._CREATURE_GEAR_REPAIR})'),
                ))
            for pid in rec.pieces:
                if pid in seen_pieces or hidden.get(pid) is True:
                    continue
                seen_pieces.add(pid)
                if pid not in hidden:
                    message = (f"crafting piece {pid} of {iid} is not defined by any CraftingPieces file, so "
                               f"nothing shows it hidden from the smithy. Define it with is_hidden=\"true\", "
                               f"or fix the weapon's <Piece> id")
                else:
                    message = (f'crafting piece {pid} of {iid} is not hidden, so smithing research can '
                               f'unlock it and a player can forge the troll weapon. Add is_hidden="true" '
                               f"to the CraftingPiece ({self._CREATURE_GEAR_REPAIR})")
                issues.append(Issue(
                    severity=Severity.ERROR, code=CREATURE_GEAR_CODE, file=where, line=rec.line, entry_id=pid,
                    message=message,
                ))
        return issues

    # -- RANGED_LADDER_INVERSION / RANGED_DAMAGE_CEILING ------------------- #
    # An archer's reach is its launcher's missile_speed, its hit almost all the launcher's
    # thrust_damage, its spread mostly the launcher's accuracy, and its skill drives the AI's aim
    # (tools/ranged_ladder.py cites the decompile). Two rules, per launcher class and per stat:
    # inside a line a lower tier never beats a higher tier; at the same tier a better-ranked
    # kingdom line is never worse. Both come from the cells in tools/ranged_ladders.json, and the
    # same pure function (ranged_ladder.inversions) drives this gate and the repair tool,
    # tools/rebalance_ranged_ladders.py, so the two cannot disagree. On 2026-09-12 the 227 ranged
    # troops carried 1,741 inverted speed pairs (#582); until #617 every tier of a line carried its
    # donor's damage and accuracy, so a T2 elf militia archer hit like a lord. A troop at a tier its
    # line lists no cell for is a finding too (the generator makes no item there), and so is a
    # launcher a lord or wanderer can carry above the spec's hero_ceiling. Launcher stats come from
    # the install, so the check is skipped, never faked, without it; a missing or self-contradicting
    # spec is itself a finding, because a gate that quietly checks nothing reads like a clean run.
    _RANGED_LADDER_EXEMPT: dict = {   # troop id -> why its launcher is off the ladder on purpose
        # Its file is on no line in tools/ranged_ladders.json, so rebalance_ranged_ladders.py leaves it alone too.
        "feral_orcs_archer": "carries a goblin or a Mordor ladder bow by design, stolen kit (Mike, 2026-10-29, #1063)",
    }

    def _ranged_ladder_inversions(self) -> list:
        launchers = getattr(self.reg, "launchers", None) or {}
        if not launchers:
            return []
        import sys as _sys
        _sys.path.insert(0, str(Path(__file__).resolve().parent))
        import ranged_ladder as rl
        code = "RANGED_LADDER_INVERSION"
        spec_rel = "tools/ranged_ladders.json"
        try:
            spec = rl.load_spec()
        except (OSError, ValueError) as exc:
            return [Issue(
                severity=Severity.WARNING, code=code, file=spec_rel, line=0, entry_id="(spec)",
                message=(f"the ladder spec cannot be read ({exc}), so no troop's reach was checked. "
                         "Restore it from git rather than deleting the check."),
            )]
        problems = rl.validate_spec(spec, launchers, cultures=rl.troop_file_cultures(self.moduledata))
        if problems:
            return [Issue(
                severity=Severity.WARNING, code=code, file=spec_rel, line=0, entry_id="(spec)",
                message="the ladder spec contradicts itself or the install, so no troop's reach was "
                        "checked: " + "; ".join(problems[:4]) + (" ..." if len(problems) > 4 else ""),
            )]
        failures: list = []
        troops = {tid: t for tid, t in rl.load_ranged_troops(self.moduledata, failures=failures).items()
                  if tid not in self._RANGED_LADDER_EXEMPT}
        issues = []
        for f in failures:
            # A file that does not parse drops every troop in it from both rules: say so, or a
            # corrupted file reads as a clean one (Codex review, 2026-09-13).
            issues.append(Issue(
                severity=Severity.WARNING, code=code, file=self._rel(Path(f.split(": ", 1)[0])), line=0,
                entry_id="(file)",
                message=f"{Path(f.split(': ', 1)[0]).name} is not well-formed XML, so none of its troops was "
                        f"checked by the ranged ladder rules (not checked is not clean): {f.split(': ', 1)[1]}",
            ))
        barred = getattr(self.reg, "mount_barred_usages", None)
        if barred:
            for c in rl.mount_conflicts(troops, launchers, barred):
                issues.append(Issue(
                    severity=Severity.WARNING, code="RANGED_MOUNT_USAGE",
                    file=self._rel(Path(troops[c.troop].file)), line=0, entry_id=c.troop,
                    message=(f'mounted troop carries "{c.launcher}" whose item_usage "{c.usage}" is flagged '
                             f"requires_no_mount (Native item_usage_sets.xml), so it spawns on the horse holding a bow "
                             f"it never draws. In tools/ranged_ladders.json give the line a \"usage\" override "
                             f"({{\"Bow\": \"bow\"}}, the Armory's own \"- Horse\" pattern) or a donor with a mounted "
                             f"usage, then regenerate and re-roster"),
                ))
        for troop in rl.unassigned(troops, launchers, spec):
            issues.append(Issue(
                severity=Severity.WARNING, code=code, file=self._rel(Path(troop.file)), line=0,
                entry_id=troop.id,
                message=(f"carries a bow or crossbow but no line in {spec_rel} claims its file "
                         f"({os.path.basename(troop.file)}), so its reach is outside every rule. "
                         "Add the file to a line, or the troop to _RANGED_LADDER_EXEMPT with a reason"),
            ))
        for troop, cls in rl.unlisted(troops, launchers, spec):
            line = rl.line_of(troop, spec)
            issues.append(Issue(
                severity=Severity.WARNING, code=code, file=self._rel(Path(troop.file)), line=0,
                entry_id=troop.id,
                message=(f"{cls}: tier {troop.tier} troop in line \"{line}\", which lists no {cls} cell at "
                         f"tier {troop.tier} (tiers {rl.tiers_for(line, cls, spec)}), so no ladder item exists "
                         f"for it. Add the tier to the line's \"tiers\" in {spec_rel}, then regenerate and re-roster"),
            ))
        # A templated troop's Bow or Crossbow is its SkillSet with the inline rows over it (#1490).
        sets = self._skill_sets(issues) if any(t.template for t in troops.values()) else None
        try:
            found = rl.inversions(troops, launchers, spec, skill_sets=sets)
        except rl.LadderError as exc:
            issues.append(Issue(
                severity=Severity.WARNING, code=code, file=spec_rel, line=0, entry_id="(skill sets)",
                message=f"{exc}; no ladder pair was checked (not checked is not clean)"))
            found = []
        for g in rl.summarize(found):
            w = g.worst
            low = troops[w.low]
            if g.kind == "tier":
                why = (f'inside line "{g.scope}" a lower tier beats a higher one on {g.stat}: '
                       f'"{w.low}" (tier {w.low_tier}, {w.low_value}) over '
                       f'"{w.high}" (tier {w.high_tier}, {w.high_value})')
            else:
                why = (f'at tier {w.low_tier} a worse-ranked line beats a better one on {g.stat}: '
                       f'"{w.low}" ({w.low_line}, {g.stat} rank {rl.rank(w.low_line, g.stat, spec)}, '
                       f'{w.low_value}) over "{w.high}" ({w.high_line}, rank '
                       f'{rl.rank(w.high_line, g.stat, spec)}, {w.high_value})')
            issues.append(Issue(
                severity=Severity.WARNING, code=code, file=self._rel(Path(low.file)), line=0,
                entry_id=w.low,
                message=(f"{g.cls}: {why}; {g.count} such pair(s) in this scope. Run python "
                         f"tools/rebalance_ranged_ladders.py (--apply after "
                         f"tools/generate_ranged_ladder_items.py --apply) to put every roster and "
                         f"skill on its cell"),
            ))
        for rec, cap, carriers in rl.ceiling_breaches(spec, launchers, rl.hero_launchers(self.moduledata, launchers)):
            issues.append(Issue(
                severity=Severity.WARNING, code="RANGED_DAMAGE_CEILING", file=spec_rel, line=0,
                entry_id=rec.id,
                message=(f"{rec.cls} \"{rec.id}\" hits for {rec.damage}, above the hero_ceiling {cap} in "
                         f"{spec_rel}, and a hero can carry it ({', '.join(carriers[:4])}"
                         f"{' ...' if len(carriers) > 4 else ''}). Restat it in the spec's donor_stats and run "
                         f"python tools/restat_ranged_donors.py --apply"),
            ))
        return issues


# --------------------------------------------------------------------------- #
# Registry builders (real data) — reuse the existing validators' proven logic  #
# --------------------------------------------------------------------------- #
_ITEM_DEF_RE = re.compile(r'<(?:Item|CraftedItem)\s+[^>]*?\bid="([^"]+)"', re.S)
_NPC_DEF_RE = re.compile(r'<NPCCharacter\b[^>]*?\bid="([^"]+)"', re.S)
_CULTURE_DEF_RE = re.compile(r'<Culture\b[^>]*?\bid="([^"]+)"', re.S)
# Party templates are defined as <MBPartyTemplate id="..."> (TAOM + vanilla
# SandBoxCore) — NOT <PartyTemplate>; the container is <partyTemplates>. Match
# both MBPartyTemplate and any legacy PartyTemplate element, never the container.
_PARTYTEMPLATE_DEF_RE = re.compile(r'<(?:MB)?PartyTemplate\b[^>]*?\bid="([^"]+)"', re.S)
# TAOM_bodyproperties.xml puts the id on its OWN line after the element name, so
# this must span newlines (re.S + \b[^>]*?) exactly like the others — an
# id-on-the-same-line pattern registers nothing and turns every lord broken.
_BODYPROP_DEF_RE = re.compile(r'<BodyProperty\b[^>]*?\bid="([^"]+)"', re.S)
# A clan is a <Faction id="...">; the container is <Factions>, which \b keeps out.
_CLAN_DEF_RE = re.compile(r'<Faction\b[^>]*?\bid="([^"]+)"', re.S)
# spclans.xslt deletes vanilla's bandit clans with an empty `<xsl:template match="Faction[@id='X']"/>`;
# the engine never loads those rows, so a ref to one is as broken as a ref to a typo.
_CLAN_STRIP_RE = re.compile(
    r"""<xsl:template\s+match="Faction\[@id='([^']+)'\]"\s*(?:/>|>\s*</xsl:template>)""", re.S)
# A roster is <EquipmentRoster id="...">; the container <EquipmentRosters> stays out, and vanilla
# writes the id on its own line after the element name, so this spans newlines.
_ROSTER_DEF_RE = re.compile(r'<EquipmentRoster\b[^>]*?\bid="([^"]+)"', re.S)
# An xslt that deletes a roster by id, as spclans.xslt does for clans: the engine never loads it.
_ROSTER_STRIP_RE = re.compile(
    r"""<xsl:template\s+match="EquipmentRoster\[@id='([^']+)'\]"\s*(?:/>|>\s*</xsl:template>)""", re.S)
_SETTLEMENT_CULTURE_RE = re.compile(r'<Settlement\b[^>]*?\bculture="Culture\.([^"]+)"', re.S)
_SETTLEMENT_ID_RE = re.compile(r'<Settlement\b[^>]*?\bid="([^"]+)"', re.S)
# An XSLT template with an empty body and an unqualified `match="Settlement"`
# deletes EVERY settlement contributed by earlier modules (TAOM_Map does exactly
# this). Detecting it is what keeps settled_cultures honest: without it the
# registry would count vanilla's 494 stripped settlements and report every
# culture as landed.
_SETTLEMENT_STRIP_RE = re.compile(
    r'<xsl:template\s+match="Settlement"\s*/>|'
    r'<xsl:template\s+match="Settlement"\s*>\s*</xsl:template>', re.S)

# Vanilla culture StringIds that exist at runtime but are produced via XSLT /
# live only in vanilla SandBoxCore (kept as a floor so refs to them never
# false-positive even if the vanilla file can't be read).
VANILLA_CULTURES = {
    "empire", "aserai", "sturgia", "vlandia", "khuzait", "battania", "neutral_culture",
    "looters", "sea_raiders", "mountain_bandits", "forest_bandits",
    "desert_bandits", "steppe_bandits",
}


# Definitions and refs inside XML comments must never enter a registry — a
# commented `<Culture id="...">` example or an `<Item id="...">` placeholder
# would otherwise be accepted as real and mask a typo'd reference
# (Codex review 2026-05-30, HIGH/MED).
_COMMENT_RE = re.compile(r"<!--.*?-->", re.S)


def _blank_comments(text: str) -> str:
    """`text` without its comments, each replaced by its own newlines so line numbers hold."""
    return _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), text)


@functools.lru_cache(maxsize=None)
def _read_stripped(xml: Path) -> str:
    """Cached: build_settled_cultures and build_settlement_economy walk the same five modules,
    so an uncached read costs two full reads plus two comment-strips of every settlements.xml
    on every validator run, and the commit hook runs the validator (efficiency agent,
    2026-08-14). A validator process reads each file at one point in time by design, so caching
    for the process lifetime changes no result. No bound: a sweep reads about 4,300 files, so
    any smaller bound drops each entry before its next read (at 64, 23,076 misses and 2 hits,
    2026-11-03). The cost is about 180 MB for the run, and nothing frees it: a long-lived process
    calls _read_stripped.cache_clear() once build_registries returns (the MCP server does), and
    reads _read_fresh for any later read."""
    return _read_fresh(xml)


def _read_fresh(xml: Path, keep_lines: bool = False) -> str:
    """One file's text with its comments removed, read now. `keep_lines` leaves each comment's
    newlines in place, so a caller that reports a line number reports the file's real one."""
    try:
        # utf-8-sig per tools/README.md "XML I/O convention" — a BOM'd definition
        # file must not leave a stray U+FEFF glued to the first captured id.
        text = xml.read_text(encoding="utf-8-sig", errors="ignore")
    except OSError:
        return ""
    return _blank_comments(text) if keep_lines else _COMMENT_RE.sub("", text)


# The first element of a document (after the declaration and comments): the kind of file it is.
_DOC_ROOT_RE = re.compile(r"<(?![?!])([A-Za-z_][\w.\-]*)")
# Item definitions come only from documents the engine loads as items. A feature config or a generated
# table that quotes ids in <Item id="..."> rows (the armour config's NamedWeapons, armour_classes.xml)
# would otherwise define its own ids, and no gate could ever fail on them (RCA 2026-09-28 row 1).
_ITEM_DOC_ROOTS = frozenset({"Items"})


_GAME_TYPES = frozenset({"Campaign", "CustomGame"})


def _row_named_files(moduledata: Path):
    """The *.xml files under `moduledata` that a Campaign or CustomGame row of the SubModule.xml
    beside its folder names (`<path>.xml`, or each *.xml in the folder `<path>` when that file is
    absent), or None when there is no readable SubModule.xml (every file counts). The engine loads
    data only through these rows (MBObjectManager.GetMergedXmlForManaged), so a config file no row
    names (armour_acquisition/armour_classes.xml, Native's mpcosmetics.xml) defines no item and a
    row for multiplayer only (mpitems.xml) defines none in a campaign (#1404).

    Same rule as audit_polearm_shield_parity.loaded_files, without its lxml dependency: this module
    is stdlib only. A malformed row (the engine throws; the gate exits 2 naming the file) is
    skipped here, so the validator never stops on input the gate already judges."""
    sub = moduledata.parent / "SubModule.xml"
    try:
        nodes = ET.parse(str(sub)).getroot().findall("Xmls/XmlNode")
    except (OSError, ET.ParseError):
        return None
    loaded = set()
    for node in nodes:
        name = node.find("XmlName")
        path = name.get("path") if name is not None else None
        if path is None:
            continue
        types = node.find("IncludedGameTypes")
        values = {c.get("value") for c in types if isinstance(c.tag, str)} if types is not None else set()
        if values and not values & _GAME_TYPES:
            continue
        file, folder = moduledata / f"{path}.xml", moduledata / path
        loaded.update({file} if file.is_file() else set(folder.glob("*.xml")) if folder.is_dir() else set())
    return frozenset(loaded)


def _scan(roots, pattern, want_files=False, doc_roots=None, row_named=False):
    """`row_named` keeps, per root, only the files its module's SubModule.xml rows name."""
    found = set()
    files = defaultdict(list)
    for root in roots:
        root = Path(root)
        if not root.exists():
            continue
        named = _row_named_files(root) if row_named else None
        for xml in root.rglob("*.xml"):
            if named is not None and xml not in named:
                continue
            text = _read_stripped(xml)
            if doc_roots is not None:
                first = _DOC_ROOT_RE.search(text)
                if first is None or first.group(1) not in doc_roots:
                    continue
            for m in pattern.finditer(text):
                found.add(m.group(1))
                if want_files:
                    files[m.group(1)].append(xml.as_posix())
    return (found, files) if want_files else found


def _scan_files(file_list, pattern):
    """Scan an explicit list of files (not a directory tree). Used for the
    culture registry, which must come ONLY from authoritative culture-definition
    files (taom_spcultures.xml + vanilla spcultures.xml), never from feature
    config files that reuse the <Culture id="..."> shape for other purposes
    (career eligibility groups, per-culture resource configs)."""
    found = set()
    for xml in file_list:
        xml = Path(xml)
        if not xml.exists():
            continue
        for m in pattern.finditer(_read_stripped(xml)):
            found.add(m.group(1))
    return found


# --------------------------------------------------------------------------- #
# Weapon-class registry (item id -> skill class)                               #
# --------------------------------------------------------------------------- #
# Vanilla items carry <Item Type="...">; TAOM/Armory weapons are
# <CraftedItem crafting_template="..."> with NO Type attribute. The entire
# install has zero Type="TwoHandedWeapon" items — every two-hander everywhere
# is a CraftedItem — so a class resolver MUST read both attributes.
_ITEM_OPEN_RE = re.compile(r"<(?:Item|CraftedItem)\b[^>]*?>", re.S)
_ATTR_ID_RE = re.compile(r'\bid="([^"]+)"')
_ATTR_TYPE_RE = re.compile(r'\bType="([^"]+)"')
_ATTR_TEMPLATE_RE = re.compile(r'\bcrafting_template="([^"]+)"')

# Measured vocabulary across all item roots (2026-07-13): Type values
# {OneHandedWeapon, Polearm, Bow, Crossbow, Thrown, SlingStones, Arrows, Bolts,
# Shield, + armor/goods types} and crafting_template values {Dagger, Mace,
# OneHandedAxe, OneHandedSword, TwoHandedAxe, TwoHandedMace, TwoHandedSword,
# Pike, TwoHandedPolearm, Javelin, ThrowingAxe, ThrowingKnife}.
WEAPON_CLASS_TO_SKILL = {
    # <Item Type="..."> (vanilla)
    "OneHandedWeapon": "OneHanded",
    "TwoHandedWeapon": "TwoHanded",   # unused in current data; kept for safety
    "Polearm": "Polearm",
    "Bow": "Bow",
    "Crossbow": "Crossbow",
    "Thrown": "Throwing",
    "SlingStones": "Throwing",
    "Arrows": "Arrows",
    "Bolts": "Bolts",
    "Shield": "Shield",
    # <CraftedItem crafting_template="..."> (TAOM / Armory / vanilla crafted)
    "Dagger": "OneHanded",
    "Mace": "OneHanded",
    "OneHandedAxe": "OneHanded",
    "OneHandedSword": "OneHanded",
    "TwoHandedAxe": "TwoHanded",
    "TwoHandedMace": "TwoHanded",
    "TwoHandedSword": "TwoHanded",
    "Pike": "Polearm",
    "TwoHandedPolearm": "Polearm",
    "Javelin": "Throwing",
    "ThrowingAxe": "Throwing",
    "ThrowingKnife": "Throwing",
}


def build_item_class_registry(moduledata, game_modules) -> dict:
    """Map item id -> skill class ('OneHanded'/'TwoHanded'/'Polearm'/'Bow'/
    'Crossbow'/'Throwing'/'Arrows'/'Bolts'/'Shield') for every weapon-classed
    item across the same item roots as build_registries. Non-weapon items
    (armor, horses, goods) are omitted."""
    moduledata = Path(moduledata)
    game_modules = Path(game_modules) if game_modules else None

    item_roots = []
    if game_modules:
        for name in ("SandBoxCore", "SandBox", "Native", "StoryMode", "CustomBattle",
                     "LOTRLOME_Armory", "ADOD_Beasts", "NavalDLC"):
            item_roots.append(game_modules / name / "ModuleData")
    item_roots.append(moduledata)

    classes = {}
    for root in item_roots:
        if not root.exists():
            continue
        for xml in root.rglob("*.xml"):
            text = _read_stripped(xml)
            for m in _ITEM_OPEN_RE.finditer(text):
                tag = m.group(0)
                mid = _ATTR_ID_RE.search(tag)
                if not mid:
                    continue
                mtype = _ATTR_TYPE_RE.search(tag)
                mtmpl = _ATTR_TEMPLATE_RE.search(tag)
                raw = (mtype and mtype.group(1)) or (mtmpl and mtmpl.group(1))
                skill = WEAPON_CLASS_TO_SKILL.get(raw) if raw else None
                if skill:
                    classes[mid.group(1)] = skill
    return classes


_ATTR_DIFFICULTY_RE = re.compile(r'\bdifficulty="(\d+)"')


def build_mount_difficulty_registry(moduledata, game_modules) -> dict:
    """Map horse item id -> its XML difficulty, over the item roots build_item_class_registry reads.
    The engine mounts an agent only when Riding >= that difficulty (Agent.CheckSkillForMounting,
    ItemObject.Difficulty), so the troop writer floors a rider's Riding at it."""
    moduledata = Path(moduledata)
    game_modules = Path(game_modules) if game_modules else None
    item_roots = []
    if game_modules:
        for name in ("SandBoxCore", "SandBox", "Native", "StoryMode", "CustomBattle",
                     "LOTRLOME_Armory", "ADOD_Beasts", "NavalDLC"):
            item_roots.append(game_modules / name / "ModuleData")
    item_roots.append(moduledata)
    mounts = {}
    for root in item_roots:
        if not root.exists():
            continue
        for xml in root.rglob("*.xml"):
            for m in _ITEM_OPEN_RE.finditer(_read_stripped(xml)):
                tag = m.group(0)
                mid, mtype = _ATTR_ID_RE.search(tag), _ATTR_TYPE_RE.search(tag)
                if mid and mtype and mtype.group(1) == "Horse":
                    diff = _ATTR_DIFFICULTY_RE.search(tag)
                    mounts[mid.group(1)] = int(diff.group(1)) if diff else 0
    return mounts


# --------------------------------------------------------------------------- #
# Harness / mount family-type registries                                       #
# --------------------------------------------------------------------------- #
# Mount-side family type comes ONLY from the monsters XML: HorseComponent.
# Deserialize (v1.4.7) never reads family_type off the <Horse> element, so the
# family_type attributes written on <Horse> in LOTRAOM_horses.xml are dead data —
# only Monster.<id> family_type (with base_monster inheritance) is authoritative.
_ITEM_OPEN_ONLY_RE = re.compile(r"<Item\b[^>]*?>")
_MONSTER_OPEN_RE = re.compile(r"<Monster\b[^>]*?>")
_ARMOR_OPEN_RE = re.compile(r"<Armor\b[^>]*?>")
_HORSE_OPEN_RE = re.compile(r"<Horse\b[^>]*?>")
_ATTR_FAMILY_TYPE_RE = re.compile(r'\bfamily_type="([^"]+)"')
_ATTR_MONSTER_RE = re.compile(r'\bmonster="(?:Monster\.)?([A-Za-z0-9_.\-]+)"')
_ATTR_BASE_MONSTER_RE = re.compile(r'\bbase_monster="(?:Monster\.)?([A-Za-z0-9_.\-]+)"')


def _as_int(text):
    try:
        return int(text)
    except (TypeError, ValueError):
        return None


def _monster_family_type(mid, decls, memo, seen=()):
    """Resolve a monster's family_type, following base_monster. Returns None when
    unknown OR when competing declarations disagree (ADOD_Beasts redeclares ids
    Native/LOTRLOME also define, and engine resolution is load-order dependent —
    guessing would emit false mismatches)."""
    if mid in memo:
        return memo[mid]
    if mid in seen or mid not in decls:
        return None
    values = set()
    for family_type, base in decls[mid]:
        if family_type is not None:
            values.add(family_type)
        elif base:
            inherited = _monster_family_type(base, decls, memo, seen + (mid,))
            if inherited is not None:
                values.add(inherited)
    result = values.pop() if len(values) == 1 else None
    memo[mid] = result
    return result


def build_harness_registries(item_roots) -> tuple:
    """(harness id -> (family_type|None, def file), mount item id -> family_type|None)

    A harness with NO family_type registers as None rather than being omitted —
    that absence is the bug being detected (v1.4.7 defaults it to 0 = human)."""
    monster_decls = defaultdict(list)
    harness, mount_monster = {}, {}
    for root in item_roots:
        root = Path(root)
        if not root.exists():
            continue
        for xml in sorted(root.rglob("*.xml")):
            text = _read_stripped(xml)
            if "<Monster" in text:
                for m in _MONSTER_OPEN_RE.finditer(text):
                    tag = m.group(0)
                    mid = _ATTR_ID_RE.search(tag)
                    if not mid:
                        continue
                    mft = _ATTR_FAMILY_TYPE_RE.search(tag)
                    mbase = _ATTR_BASE_MONSTER_RE.search(tag)
                    monster_decls[mid.group(1)].append((
                        _as_int(mft.group(1)) if mft else None,
                        mbase.group(1) if mbase else None,
                    ))
            if 'Type="HorseHarness"' not in text and 'Type="Horse"' not in text:
                continue
            # Walk <Item> opens rather than regexing <Item>...</Item> blocks: a
            # self-closing <Item ... /> would otherwise swallow a later item's body.
            opens = list(_ITEM_OPEN_ONLY_RE.finditer(text))
            for i, m in enumerate(opens):
                tag = m.group(0)
                if tag.rstrip().endswith("/>"):
                    continue
                mid, mtype = _ATTR_ID_RE.search(tag), _ATTR_TYPE_RE.search(tag)
                if not mid or not mtype or mtype.group(1) not in ("HorseHarness", "Horse"):
                    continue
                limit = opens[i + 1].start() if i + 1 < len(opens) else len(text)
                close = text.find("</Item>", m.end())
                body = text[m.end():min(limit, close if close != -1 else limit)]
                if mtype.group(1) == "HorseHarness":
                    armor = _ARMOR_OPEN_RE.search(body)
                    mft = _ATTR_FAMILY_TYPE_RE.search(armor.group(0)) if armor else None
                    harness.setdefault(mid.group(1),
                                       (_as_int(mft.group(1)) if mft else None, xml.as_posix()))
                else:
                    horse = _HORSE_OPEN_RE.search(body)
                    mmonster = _ATTR_MONSTER_RE.search(horse.group(0)) if horse else None
                    if mmonster:
                        mount_monster.setdefault(mid.group(1), mmonster.group(1))

    memo = {}
    mounts = {item_id: _monster_family_type(monster_id, monster_decls, memo)
              for item_id, monster_id in mount_monster.items()}
    return harness, mounts


def _world_settlement_values(game_modules, row_re) -> set:
    """`row_re`'s group across the settlement rows of the world the game actually builds.

    Walks the settlement-contributing modules in load order and honours an
    unconditional `<xsl:template match="Settlement"/>` strip: TAOM_Map ships one,
    so vanilla's 494 settlements are deleted and only TAOM_Map's survive."""
    if not game_modules:
        return set()
    game_modules = Path(game_modules)
    values = set()
    # Settlement-contributing modules, in SubModule load order.
    for name in ("Native", "SandBoxCore", "SandBox", "CustomBattle", "TAOM_Map"):
        moduledata_dir = game_modules / name / "ModuleData"
        if not moduledata_dir.exists():
            continue
        xslt = moduledata_dir / "settlements.xslt"
        if xslt.exists() and _SETTLEMENT_STRIP_RE.search(_read_stripped(xslt)):
            values = set()  # this module deletes everything contributed so far
        xml = moduledata_dir / "settlements.xml"
        if xml.exists():
            values |= set(row_re.findall(_read_stripped(xml)))
    return values


def build_settled_cultures(game_modules) -> set:
    """Cultures that own at least one settlement in the world the game actually builds.

    Any culture outside this set is landless, which is what makes vanilla's
    unguarded `Settlement.All.First(x => x.Culture == hero.Culture)` in
    `HeroSpawnCampaignBehavior.SpawnLordParty` throw (crash 099f650c, Patch65)."""
    return _world_settlement_values(game_modules, _SETTLEMENT_CULTURE_RE)


def build_settlement_economy(game_modules) -> list:
    """Per-settlement economy records from the world the game actually builds.

    Same load-order walk and same strip handling as build_settled_cultures — TAOM_Map's
    unconditional `<xsl:template match="Settlement"/>` deletes everything contributed before
    it, so a checker that simply unions every module's settlements.xml would score vanilla's
    494 deleted settlements and reach the wrong answer while reporting a clean run.

    Parsed with ElementTree rather than regex, deliberately (Codex review, 2026-08-14). Two
    regex failures were real and silent: a `<Settlement ... />` self-closing element has no
    closing tag, so a block pattern consumes forward and attaches the NEXT settlement's economy
    component to the wrong id; and `prosperity="4799.5"` is legal (installed `Town.Deserialize`
    uses `float.Parse`) but does not match `(\\d+)`, so such a fief would evade the floor check
    entirely. Neither shape exists in today's data, which is exactly why neither would have been
    noticed. A read-only parse has no byte-fidelity obligation, so ET costs nothing here."""
    if not game_modules:
        return []
    game_modules = Path(game_modules)
    records = []
    for name in ("Native", "SandBoxCore", "SandBox", "CustomBattle", "TAOM_Map"):
        moduledata_dir = game_modules / name / "ModuleData"
        if not moduledata_dir.exists():
            continue
        xslt = moduledata_dir / "settlements.xslt"
        if xslt.exists() and _SETTLEMENT_STRIP_RE.search(_read_stripped(xslt)):
            records = []
        xml = moduledata_dir / "settlements.xml"
        if not xml.exists():
            continue
        try:
            root = ET.parse(str(xml)).getroot()
        except ET.ParseError:
            continue  # a malformed module file is the XML validator's problem, not this pass's
        for s in root.iter("Settlement"):
            sid = s.get("id")
            culture = (s.get("culture") or "").replace("Culture.", "")
            if not sid or not culture:
                continue
            town = s.find(".//Town")
            village = s.find(".//Village")
            bound = None
            if town is not None:
                kind = "castle" if town.get("is_castle") == "true" else "town"
                raw = town.get("prosperity")
            elif village is not None:
                kind, raw = "village", village.get("hearth")
                # FORTIFICATION_WITHOUT_VILLAGE reads it: the town or castle this village follows.
                bound = (village.get("bound") or "").replace("Settlement.", "", 1) or None
            else:
                continue  # hideouts and the like carry no economy component
            if raw is None:
                continue
            try:
                value = float(raw)
            except ValueError:
                continue
            # SETTLEMENT_ASSIGNMENT_DRIFT reads it. Villages carry no owner; they follow `bound`.
            owner = (s.get("owner") or "").replace("Faction.", "", 1) or None
            village_type = None
            if village is not None:
                village_type = (village.get("village_type") or "").replace("VillageType.", "", 1) or None
            records.append({"id": sid, "culture": culture, "kind": kind, "value": value, "bound": bound,
                            "owner": owner, "village_type": village_type})
    return records


_ITEM_BLOCK_RE = re.compile(r'<Item\b([^>]*?)(?:/>|>(.*?)</Item>)', re.S)
_ARMOR_ELEM_RE = re.compile(r'<Armor\b([^>]*?)/?>')
_ARMOUR_ATTRS = ("head_armor", "body_armor", "arm_armor", "leg_armor")


# Since the kingdom-cap armour curve (#583) each kingdom's armour power is a chest cap set by the
# maintainer (rebalance_armor.KINGDOM_CAPS: Erebor and Iron Hills 52 down to Thenn 35), so raw totals
# differ across kingdoms BY DESIGN and the cross-culture check must not read that as a defect. Every
# ITEM's value is scaled to one reference cap (Gondor's, the men's baseline) before a troop is totalled
# and the medians compared: the question becomes "is this troop dressed below the power of the kit it
# wears, relative to the others", the roster question the caps leave open. Item level, not culture
# level, because items belong to a line (an Umbar noble in Black Numenorean plate wears that line's
# cap, not Umbar's; scaling him by Umbar's read as 29% more armour than he has, deep review
# 2026-09-13). Without the curve module the check runs unscaled.
# The value is Gondor's cap, rebalance_armor.KINGDOM_CAPS['gondor'], as a literal so this module stays
# stdlib-only at import; a test pins the two (2026-11-14: it read 57 after the caps fell to 46).
REFERENCE_CAP = 46


def _curve():
    try:
        import rebalance_armor as _ra  # stdlib-only sibling; guarded so the validator never needs it
        return _ra
    except Exception:
        return None


def _lord_kits():
    try:
        import fix_lord_kits as _lk  # the lord kit rule; guarded like _curve so a broken import is stated
        return _lk
    except Exception:
        return None


def item_cap_for(item_id: str, folder, curve=None):
    """The chest cap of the line an armour item belongs to (its LOTRLOME_items folder, or the
    prefix-routed sub-line), or None when the curve module or the cap is unavailable."""
    ra = _curve() if curve is None else curve
    if ra is None or not folder:
        return None
    key = ra.kingdom_key(item_id, folder)
    return ra.KINGDOM_CAPS.get(key) if key else None


def scale_to_reference_cap(total: float, cap) -> float:
    return total * REFERENCE_CAP / cap if cap else total


def _median(values) -> float:
    vals = sorted(values)
    n = len(vals)
    mid = n // 2
    return float(vals[mid]) if n % 2 else (vals[mid - 1] + vals[mid]) / 2.0


def cross_culture_armour_inversions(cells, margin, gap, min_cultures) -> list:
    """The CROSS_CULTURE_ARMOUR_INVERSION rule as a pure function, so the validator and
    tools/analyze_kingdom_armour.py (its "gate preview") run the same arithmetic.

    cells: {(culture, engine tier): [per-troop armour totals]}. For every cell (c, t) with
    t >= gap, the cell's median is held against the median of the OTHER cultures' medians at
    tier t - gap; a cell needs at least min_cultures such neighbours to be judged at all, and
    it is flagged when its median plus the margin is still under that field median. Returns
    one dict per flagged cell, sorted by culture then tier: culture, tier, median, n,
    field_tier, field_median, field ([(culture, median)] sorted by culture), shortfall.
    """
    medians = {key: _median(vals) for key, vals in cells.items() if vals}
    hits = []
    for (culture, tier) in sorted(medians):
        if tier < gap:
            continue
        field = sorted((c2, m) for (c2, t2), m in medians.items()
                       if c2 != culture and t2 == tier - gap)
        if len(field) < min_cultures:
            continue
        field_median = _median(m for _, m in field)
        m = medians[(culture, tier)]
        if m + margin >= field_median:
            continue
        hits.append({
            "culture": culture, "tier": tier, "median": m, "n": len(cells[(culture, tier)]),
            "field_tier": tier - gap, "field_median": field_median, "field": field,
            "shortfall": field_median - m,
        })
    return hits


_ITEMS_FOLDER_RE = re.compile(r"LOTRLOME_items[\\/]([^\\/]+)[\\/]")


def build_item_folders(item_roots) -> dict:
    """armour item id -> its LOTRLOME_items culture folder (None for vanilla and repo items), the
    key the kingdom-cap curve routes an item's cap by."""
    folders = {}
    for root in item_roots:
        root = Path(root)
        if not root.exists():
            continue
        for xml in root.rglob("*.xml"):
            text = _read_stripped(xml)
            if "<Armor" not in text:
                continue
            m = _ITEMS_FOLDER_RE.search(str(xml))
            folder = m.group(1) if m else None
            for im in _ITEM_BLOCK_RE.finditer(text):
                if not im.group(2) or not _ARMOR_ELEM_RE.search(im.group(2)):
                    continue
                idm = re.search(r'\bid="([^"]+)"', im.group(1))
                if idm:
                    folders[idm.group(1)] = folder
    # An armour band clone (tools/generate_armour_band_clones.py) is a repo item priced in its source's line.
    ra = _curve()
    if ra is not None and hasattr(ra, "band_clone_parts"):
        for iid in list(folders):
            parts = ra.band_clone_parts(iid)
            if parts and folders[iid] is None and folders.get(parts[0]):
                folders[iid] = folders[parts[0]]
    return folders


def _armour_totals(stats) -> dict:
    """armour item id -> head + body + arm + leg, from build_item_armour_stats.

    All four stats are summed because a chest contributes arm armour and a pauldron contributes
    body armour; the engine adds them all, so a ladder judged on the primary stat alone would
    miss exactly the cape inversions that hid the longest.
    """
    return {iid: sum(s.values()) for iid, s in stats.items()}


def build_item_armour_stats(item_roots) -> dict:
    """armour item id -> {head_armor|body_armor|arm_armor|leg_armor: n}, the stats the item
    names, over every <Item> carrying an <Armor> element. The worn armour gate needs the regions
    apart (a head ceiling and a body ceiling differ); _armour_totals sums them."""
    armour = {}
    for root in item_roots:
        root = Path(root)
        if not root.exists():
            continue
        for xml in root.rglob("*.xml"):
            text = _read_stripped(xml)
            if "<Armor" not in text:
                continue
            for m in _ITEM_BLOCK_RE.finditer(text):
                body = m.group(2)
                if not body:
                    continue
                idm = re.search(r'\bid="([^"]+)"', m.group(1))
                am = _ARMOR_ELEM_RE.search(body)
                if not idm or not am:
                    continue
                stats = {}
                for attr in _ARMOUR_ATTRS:
                    vm = re.search(r'\b%s="(-?\d+)"' % attr, am.group(1))
                    if vm:
                        stats[attr] = int(vm.group(1))
                armour[idm.group(1)] = stats
    return armour


def build_mount_barred_usages(game_modules):
    """item_usage ids flagged requires_no_mount, from the install's item_usage_sets.xml files;
    None without the install (the gate then skips the mount check and says so)."""
    import sys as _sys
    _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import ranged_ladder as rl
    return rl.mount_barred_usages(game_modules) if game_modules else None


def build_launchers(item_roots) -> dict:
    """bow/crossbow id -> ranged_ladder.Launcher over the same item roots the armour index
    reads, for RANGED_LADDER_INVERSION. Unavailable (empty) without the install."""
    import sys as _sys
    _sys.path.insert(0, str(Path(__file__).resolve().parent))
    import ranged_ladder as rl
    return rl.index_launchers(item_roots)


CREATURE_GEAR_CODE = "CREATURE_GEAR_OBTAINABLE"
ASSIGNMENT_DRIFT_CODE = "SETTLEMENT_ASSIGNMENT_DRIFT"


@dataclass(frozen=True)
class ItemTrade:
    """What decides whether an item can reach a player outside a troop: its merchandise flag and,
    for a crafted weapon, the pieces a smithy would need."""
    merchandise: bool
    pieces: tuple
    file: str
    line: int
    item_type: str = ""    # the Item's Type= (Arrows, Bolts, Bow, ...); "" for a CraftedItem


_TRADE_ITEM_RE = re.compile(r"<(Item|CraftedItem)\b([^>]*?)(?:/>|>(.*?)</\1>)", re.S)
_MERCHANDISE_ATTR_RE = re.compile(r"""\bis_merchandise\s*=\s*["']([^"']*)["']""")
_PIECE_REF_RE = re.compile(r"""<Piece\b[^>]*?\bid\s*=\s*["']([^"']+)["']""")
_CRAFTING_PIECE_RE = re.compile(r"<CraftingPiece\b([^>]*?)/?>", re.S)
_HIDDEN_ATTR_RE = re.compile(r"""\bis_hidden\s*=\s*["']([^"']*)["']""")
_ID_ATTR_RE = re.compile(r"""\bid\s*=\s*["']([^"']+)["']""")


def read_shipped_troop_ids(path) -> tuple:
    """(baseline ids in file order, {id: reason}) from tools/shipped_troop_ids.txt. One id per
    line; `#` starts a comment; after a line `[exceptions]` each row is `id | reason`. A row with
    no reason is read as an empty reason, which the gate does not honour."""
    ids, exceptions, in_exceptions = [], {}, False
    for raw in Path(path).read_text(encoding="utf-8-sig").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        if line == "[exceptions]":
            in_exceptions = True
        elif in_exceptions:
            tid, _, reason = line.partition("|")
            exceptions[tid.strip()] = reason.strip()
        else:
            ids.append(line)
    return ids, exceptions


def write_shipped_troop_ids(path, tag: str, ids, exceptions: dict) -> None:
    """Rewrite the baseline from `ids` (the release tag's troop ids). Every exception is kept: it
    records a decision, and one whose id left the baseline is inert, not wrong. LF endings, no BOM."""
    ids = sorted(set(ids))
    lines = [
        f"# Troop ids shipped in {tag}: the baseline of the TROOP_ID_REMOVED gate.",
        "# Regenerate after a release: python tools/validate_moduledata.py --regenerate-shipped-troop-ids",
        "# One id per line. [exceptions] rows are `id | reason` for a break the maintainer accepted.",
        f"# tag: {tag}",
        *ids,
        "[exceptions]",
        *[f"{tid} | {why}" for tid, why in sorted(exceptions.items())],
    ]
    Path(path).write_bytes(("\n".join(lines) + "\n").encode("utf-8"))


def build_item_trade(item_roots) -> tuple:
    """(item id -> ItemTrade, crafting piece id -> is_hidden) over the item roots, for
    CREATURE_GEAR_OBTAINABLE. The engine reads an item as merchandise unless is_merchandise is
    present and not exactly "true" (ItemObject.Deserialize, v1.5.3 ItemObject.cs:428-431), so a
    missing attribute is merchandise; is_hidden is CraftingPiece.IsHiddenOnDesigner
    (CraftingPiece.cs:201). Items come only from <Items> documents, so a feature table quoting
    <Item id> rows (armour_classes.xml) defines nothing. A later root overrides an earlier one."""
    trade, hidden = {}, {}
    for root in item_roots:
        root = Path(root)
        if not root.exists():
            continue
        for xml in root.rglob("*.xml"):
            try:
                raw = xml.read_text(encoding="utf-8-sig", errors="ignore")
            except OSError:
                continue
            # Mask comments but keep their newlines, so the line each finding names is right.
            text = _COMMENT_RE.sub(lambda m: "\n" * m.group(0).count("\n"), raw)
            first = _DOC_ROOT_RE.search(text)
            kind = first.group(1) if first else None
            if kind == "Items":
                for m in _TRADE_ITEM_RE.finditer(text):
                    idm = _ID_ATTR_RE.search(m.group(2))
                    if not idm:
                        continue
                    merch = _MERCHANDISE_ATTR_RE.search(m.group(2))
                    trade[idm.group(1)] = ItemTrade(
                        merchandise=not merch or not merch.group(1) or merch.group(1) == "true",
                        pieces=tuple(_PIECE_REF_RE.findall(m.group(3) or "")),
                        file=xml.as_posix(), line=_lineno(text, m.start()),
                        item_type=(_ATTR_TYPE_RE.search(m.group(2)) or [None, ""])[1])
            elif kind == "CraftingPieces":
                for m in _CRAFTING_PIECE_RE.finditer(text):
                    idm = _ID_ATTR_RE.search(m.group(1))
                    if idm:
                        hm = _HIDDEN_ATTR_RE.search(m.group(1))
                        hidden[idm.group(1)] = bool(hm) and hm.group(1).lower() == "true"
    return trade, hidden


def build_registries(moduledata, game_modules, armory_root=None, vanilla_modules=None) -> Registries:
    """Build cross-reference registries from the real game install + TAOM repo.

    `game_modules` is .../Mount & Blade II Bannerlord/Modules. Missing roots are
    skipped (reported by the caller, per environment-failures.md). `vanilla_modules`
    is a second Modules folder for vanilla's clans, because a release channel holds
    TAOM's modules and no SandBox; without it `game_modules` serves."""
    moduledata = Path(moduledata)
    game_modules = Path(game_modules) if game_modules else None

    item_roots, npc_roots, pt_roots = [], [moduledata], [moduledata]
    if game_modules:
        for name in ("SandBoxCore", "SandBox", "Native", "StoryMode", "CustomBattle",
                     "LOTRLOME_Armory", "ADOD_Beasts", "NavalDLC"):
            item_roots.append(game_modules / name / "ModuleData")
        for name in ("SandBoxCore", "SandBox", "Native", "StoryMode", "CustomBattle"):
            npc_roots.append(game_modules / name / "ModuleData")
            pt_roots.append(game_modules / name / "ModuleData")
    item_roots.append(moduledata)

    # Cultures come ONLY from authoritative culture-definition files, never from
    # a directory rglob — feature config files (taom_careers.xml career groups,
    # cc_body_properties.xml, *_resources_config.xml) reuse the <Culture id="...">
    # shape with kingdom ids / placeholders that would pollute the registry and
    # mask invalid culture refs (Codex review 2026-05-30, HIGH).
    # A release channel holds no SandBox, so vanilla's cultures and clans both come from `vanilla_root`.
    vanilla_root = (Path(vanilla_modules) if vanilla_modules else game_modules) if game_modules else None
    culture_files = [moduledata / "taom_spcultures.xml"]
    if game_modules:
        for name in ("SandBoxCore", "SandBox"):
            culture_files.append(vanilla_root / name / "ModuleData" / "spcultures.xml")

    # Body properties come from the *_bodyproperties.xml files only, for the same
    # reason cultures do: a directory rglob would sweep character-creation and
    # feature configs that reuse the <BodyProperty> shape for non-referenceable
    # entries, polluting the registry and masking the broken refs we want caught.
    bodyprop_files = [moduledata / "TAOM_bodyproperties.xml"]
    if game_modules:
        for name, fname in (("SandBoxCore", "sandboxcore_bodyproperties.xml"),
                            ("SandBox", "sandbox_bodyproperties.xml"),
                            ("NavalDLC", "naval_bodyproperties.xml")):
            bodyprop_files.append(game_modules / name / "ModuleData" / fname)

    # Clans come from the explicit clan files only: the repo's characters/clans.xml and vanilla
    # spclans.xml. spclans.xslt defines none, but it strips vanilla's bandit clans, and a stripped
    # row is not a clan the engine loads, so it leaves the registry.
    vanilla_factions = set()
    if game_modules:
        vanilla_factions = _scan_files([vanilla_root / "SandBox" / "ModuleData" / "spclans.xml"], _CLAN_DEF_RE)
        vanilla_factions -= set(_CLAN_STRIP_RE.findall(_read_stripped(moduledata / "spclans.xslt")))
    factions = _scan_files([moduledata / "characters" / "clans.xml"], _CLAN_DEF_RE) | vanilla_factions

    # Rosters: every module a character can name one from. The registry is TAOM-only without the
    # install, and vanilla defines rosters TAOM refs (the aserai civilian templates), so it is
    # unavailable then rather than partial.
    equipment_rosters = set()
    if game_modules:
        # No NavalDLC: SubModule.xml lists it as incompatible, so a roster only it defines is absent in game.
        roster_roots = [moduledata] + [game_modules / name / "ModuleData" for name in (
            "SandBoxCore", "SandBox", "Native", "StoryMode", "CustomBattle",
            "LOTRLOME_Armory", "TAOM_Map")]
        equipment_rosters = _scan(roster_roots, _ROSTER_DEF_RE)
        for xslt in sorted(moduledata.rglob("*.xslt")):
            equipment_rosters -= set(_ROSTER_STRIP_RE.findall(_read_stripped(xslt)))

    items, item_def_files = _scan(item_roots, _ITEM_DEF_RE, want_files=True, doc_roots=_ITEM_DOC_ROOTS,
                                 row_named=True)
    npccharacters = _scan(npc_roots, _NPC_DEF_RE)
    cultures = _scan_files(culture_files, _CULTURE_DEF_RE) | VANILLA_CULTURES
    party_templates = _scan(pt_roots, _PARTYTEMPLATE_DEF_RE)
    body_properties = _scan_files(bodyprop_files, _BODYPROP_DEF_RE)
    settled_cultures = build_settled_cultures(game_modules)
    settlements = _world_settlement_values(game_modules, _SETTLEMENT_ID_RE)
    settlement_economy = build_settlement_economy(game_modules)

    # Only flag duplicate item defs inside the LOTRLOME_Armory item folders,
    # where the multi-folder duplicate-id bug actually occurs.
    armory_marker = "LOTRLOME_items"
    armory_dups = {
        iid: [f for f in files if armory_marker in f]
        for iid, files in item_def_files.items()
    }
    armory_dups = {iid: fs for iid, fs in armory_dups.items() if len(set(fs)) > 1}

    harness_family_types, mount_family_types = build_harness_registries(item_roots)
    item_armour_stats = build_item_armour_stats(item_roots)
    item_armour = _armour_totals(item_armour_stats)
    item_folder = build_item_folders(item_roots)
    launchers = build_launchers(item_roots)
    mount_barred = build_mount_barred_usages(game_modules)
    item_trade, hidden_pieces = build_item_trade(item_roots)
    item_classes = build_item_class_registry(moduledata, game_modules)

    if game_modules is None:
        # Without the game install the item / troop / party-template registries
        # are TAOM-only and therefore INCOMPLETE — every reference to a vanilla
        # or Armory entity would false-positive. Mark them unavailable (empty)
        # so the engine's empty-registry guard skips those ref checks entirely;
        # the CLI reports the skip. Culture validity, duplicate-id, civilian-type
        # and enum checks remain reliable from TAOM data + the vanilla-culture
        # floor set, so they still run. (deep-review 2026-05-30)
        # The harness/mount family-type registries need the Armory + monsters XML
        # from the install, so they are unavailable too.
        items, npccharacters, party_templates, armory_dups = set(), set(), set(), {}
        harness_family_types, mount_family_types = {}, {}
        # Armour values are mostly Armory and vanilla; a TAOM-only table would judge every
        # edge on a handful of repo items and read the rest as bare. Unavailable, not partial.
        item_armour = {}
        item_armour_stats = {}
        item_folder = {}
        launchers = {}
        mount_barred = None
        # The troll gear and its crafting pieces live in the Armory: a repo-only table would read
        # every one of them as undefined and check nothing. Unavailable, not partial.
        item_trade, hidden_pieces = {}, {}
        # Every troop weapon is an Armory or vanilla item, so a repo-only table classes none of them.
        item_classes = {}
        # TAOM's 30 body properties are only a quarter of the 121 defined; the
        # rest are vanilla, and TAOM characters reference them freely.
        body_properties = set()
        # The same for clans: TAOM's are only part of the set (vanilla spclans.xml is the rest).
        factions = set()

    # Size floors. A registry built from an explicit file list shrinks silently when
    # a source file is renamed (a game patch, a typo'd --game-modules that still
    # points at a real directory). Full shrinkage trips the empty-registry guard and
    # SKIPS the check -- a clean-looking PASS; partial shrinkage floods false
    # positives. Neither is distinguishable from a healthy run without a floor, so
    # say so rather than letting the number speak for itself. Floors are deliberately
    # far below today's real counts (121 body properties, 38 cultures) -- this catches
    # "the file list broke", not "the data changed a bit".
    suspect = []
    if game_modules:
        # vanilla_factions has its own floor: the repo's clans alone can reach the total's, and a
        # missing spclans.xml would then pass while every ref to a vanilla clan read as broken.
        for label, value, floor in (("launchers", launchers, 30),
                                    ("item_classes", item_classes, 500),
                                    ("armour_stats", item_armour_stats, 500),
                                    ("body_properties", body_properties, 50),
                                    ("factions", factions, 100),
                                    ("vanilla_factions", vanilla_factions, 50),
                                    ("cultures", cultures, 20),
                                    ("settled_cultures", settled_cultures, 15),
                                    ("settlement_economy", settlement_economy, 400),
                                    ("settlements", settlements, 500),
                                    ("equipment_rosters", equipment_rosters, 2000)):
            if len(value) < floor:
                suspect.append(f"{label} registry has only {len(value)} entries "
                               f"(expected >={floor}) - a source path may be wrong")

    return Registries(
        items=items, item_def_files=armory_dups,
        npccharacters=npccharacters,
        cultures=cultures, party_templates=party_templates,
        harness_family_types=harness_family_types,
        mount_family_types=mount_family_types,
        body_properties=body_properties,
        settled_cultures=settled_cultures,
        settlement_economy=settlement_economy,
        suspect_registries=suspect,
        item_armour=item_armour,
        item_armour_stats=item_armour_stats,
        item_folder=item_folder,
        launchers=launchers,
        mount_barred_usages=mount_barred,
        item_trade=item_trade,
        hidden_pieces=hidden_pieces,
        factions=factions,
        equipment_rosters=equipment_rosters,
        settlements=settlements,
        item_classes=item_classes,
    )


# --------------------------------------------------------------------------- #
# Reporting                                                                    #
# --------------------------------------------------------------------------- #
def format_report(issues: list) -> str:
    if not issues:
        return "PASS: no validation issues found."
    by_code = defaultdict(int)
    lines = []
    for i in issues:
        by_code[i.code] += 1
        loc = f"{i.file}:{i.line}" if i.line else i.file
        eid = f" [{i.entry_id}]" if i.entry_id else ""
        lines.append(f"  {i.severity.value:<7} {i.code:<26} {loc}{eid}\n            {i.message}")
    n_err = sum(1 for i in issues if i.severity is Severity.ERROR)
    n_warn = sum(1 for i in issues if i.severity is Severity.WARNING)
    summary = ["", "=== SUMMARY ===", f"  {n_err} error(s), {n_warn} warning(s)"]
    for code, n in sorted(by_code.items(), key=lambda kv: -kv[1]):
        summary.append(f"    {code:<28} {n}")
    return "\n".join(lines + summary)
