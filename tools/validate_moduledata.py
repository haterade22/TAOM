#!/usr/bin/env python3
"""Schema-driven validator for TAOM ModuleData — one reusable pass that
consolidates the recurring per-task validators (validate_all_troop_refs.py,
audit_item_refs.py, the equipmentType civilian PowerShell snippet, the
duplicate-id-across-Armory-folders checks) into a single cross-reference +
schema engine.

A schema/validation/cross-ref
architecture, ported to Python. The declarative schemas under tools/schemas/
are the source of truth; this CLI just wires registries to the engine and
prints a severity-classified report. See tools/taom_schema.py for the engine
and docs/features/moduledata-validation.md for the full design.

Every code and its repair: docs/reference/moduledata-validator-codes.md.

Usage:
  python tools/validate_moduledata.py [--json report.json] [--warnings-as-errors]
  python tools/validate_moduledata.py --game-modules "E:/.../Modules"

Exit code: 1 if any ERROR (or any WARNING with --warnings-as-errors), 2 for bad input (no
install), 3 when the validator itself crashed (the traceback is on stderr), else 0.
"""
import argparse
import functools
import json
import os
import re
import sys
import traceback
import xml.etree.ElementTree as ET
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

# A crash here happens before entry() can catch it, and Python would exit 1, the "ERROR findings"
# code. Run as a script, it exits 3 like any other crash (see entry()); imported, it raises as usual.
try:
    import taom_schema as ts
    # Aliased: main() binds a local `game_modules`, which would shadow the import.
    from _gamedir import game_modules as resolve_game_modules
    from remap_stale_scene_names import REMAP as SCENE_REMAP

    REPO_ROOT = Path(__file__).resolve().parent.parent
    MODULEDATA = REPO_ROOT / "Main" / "_Module" / "ModuleData"
    SCHEMA_DIR = Path(__file__).resolve().parent / "schemas"
    SHIPPED_TROOP_IDS = Path(__file__).resolve().parent / "shipped_troop_ids.txt"

    # The commit hook runs this with no --game-modules, so the default is what it
    # gets. A wrong one left BROKEN_ITEM_REF and BROKEN_TROOP_REF unable to fire
    # while the hook still saw PASS (#404).
    DEFAULT_GAME_MODULES = resolve_game_modules(
        r"E:\Steam\steamapps\common\Mount & Blade II Bannerlord"
    )
except Exception:  # noqa: BLE001 - a crash is reported, never mistaken for a finding
    if __name__ != "__main__":
        raise
    traceback.print_exc()
    print("ERROR: tools/validate_moduledata.py crashed while loading (traceback above); no verdict was "
          "reached, exit 3.", file=sys.stderr)
    sys.exit(3)


# TAOM's data lives in three modules and two of them are outside this repo and
# outside git: LOTRLOME_Armory (TAOM authors item XML straight into it, see
# docs/features/troop-tree-revamp.md) and TAOM_Map. Sweeping only Main/_Module/ModuleData missed 28 of
# the 33 dangling refs the engine reported on 2026-08-02, which is why the Armory
# was added; TAOM_Map went unswept on the same reasoning nobody re-applied to it
# (#462). Cross-references ONLY -- TAOM's schema contracts describe TAOM's own
# files and must not report defects against a foreign module.
#
# TAOM_Map matters more than its file count suggests: its settlements.xml is the
# SOLE source of `settled_cultures`, so an unchecked bad `Culture.` id there
# corrupts the LANDLESS_CULTURE verdict (the #374 daily-clan-tick CTD guard) with
# no diagnostic at all. Neither module is in git, so the pre-commit hook cannot
# gate either one; this sweep is the only check they get.
_EXTRA_REF_MODULES = ("LOTRLOME_Armory", "TAOM_Map")


def build_extra_ref_roots(game_modules) -> list:
    """ModuleData roots outside this repo that are swept for dangling refs.

    Returns [] when there is no game install, so a missing install degrades to a
    TAOM-only sweep rather than raising. A root that is listed but absent is
    reported via `Validator.missing_ref_roots`, never silently dropped.
    """
    game_modules = Path(game_modules)
    if not game_modules.exists():
        return []
    return [game_modules / name / "ModuleData" for name in _EXTRA_REF_MODULES]


GENERATOR_CODE = "GENERATOR_RETIRED_ITEM_REF"


def generator_item_ref_issues(items: set) -> list:
    """WARNING per generator under tools/ that would write an item id `items` lacks.

    The XML this validator sweeps is the OUTPUT of those scripts; a retired id
    sitting in one of their tables is invisible to every other pass until
    somebody re-runs the script and a troop spawns naked (or a battle hangs on a
    missing collision body, #352). On 2026-09-13 seven generators held 67 such
    ids between them. The generator list, the run/import modes and the table
    walk live in check_generator_item_refs.py; this only turns its findings into
    issues. Callers skip it without the install: the registry is TAOM-only
    then, and every Armory id would read as retired.

    A generator that cannot be read at all is reported under the same code, so
    a broken script never passes as a clean one."""
    import check_generator_item_refs as cg
    issues = []
    for spec in cg.GENERATORS:
        try:
            refs = cg.collect(spec)
        except Exception as exc:  # noqa: BLE001 - any failure is a finding, never a pass
            issues.append(ts.Issue(
                severity=ts.Severity.WARNING, code=GENERATOR_CODE, file=spec.path, line=0,
                entry_id="", message=f"generator could not be checked ({exc}); its item "
                                     f"ids were NOT verified this run"))
            continue
        missing = sorted(r for r in refs if r not in items)
        if missing:
            shown = ", ".join(missing[:8]) + (f", +{len(missing) - 8} more" if len(missing) > 8 else "")
            issues.append(ts.Issue(
                severity=ts.Severity.WARNING, code=GENERATOR_CODE, file=spec.path, line=0,
                entry_id="",
                message=f"{len(missing)} of {len(refs)} item ids this generator writes resolve to "
                        f"no item in the live install ({shown}). A re-run would leave those "
                        f"slots empty. Replace them with ids the Armory defines; "
                        f"python tools/check_generator_item_refs.py lists them all"))
    return issues


ARMOUR_CLASS_CODE = "ARMOUR_CLASS_TABLE_DRIFT"


def armour_class_table_issues(game_modules: Path, moduledata: Path = None, skips: list = None) -> list:
    """WARNING when the armour acquisition class table no longer matches the live Armory, or
    could not be verified against it this run.

    The game reads Main/_Module/ModuleData/armour_acquisition/armour_classes.xml to decide which
    pieces markets and loot may hand out and what the armoury upgrades each piece into
    (docs/features/armour-acquisition.md). The table is generated from the unversioned Armory, so
    an art drop that adds, renames or retires pieces leaves it stale with nothing else noticing: a
    new piece falls back to its engine tier, and an upgrade link can name a retired id. Skipped,
    and announced (never silently passed), when `game_modules` has no LOTRLOME_Armory at
    all: on stderr, or appended to `skips` when the caller passes one (run_all_passes does, so the
    MCP client gets a PARTIAL_RUN notice). Reported as UNVERIFIED, never passed, when the generator raises, finds no armour, or
    reads a DIFFERENT Armory than the one under `game_modules`: generate_armour_classes.generate()
    reads rebalance_armor.ARMORY_DIR, which honours only $BANNERLORD_GAME_DIR and ignores
    --game-modules / $BANNERLORD_GAME_MODULES (tools/_gamedir.py), so a caller checking one
    install while the generator reads another must not have that mismatch read as a clean pass."""
    game_modules = Path(game_modules)
    armory_root = game_modules / "LOTRLOME_Armory"
    table = "Main/_Module/ModuleData/armour_acquisition/armour_classes.xml"
    if not armory_root.exists():
        text = f"{ARMOUR_CLASS_CODE} SKIPPED: no LOTRLOME_Armory under {game_modules}"
        if skips is not None:
            skips.append(text)
        else:
            print(f"WARNING: {text}", file=sys.stderr)
        return []

    def unverified(why: str) -> list:
        return [ts.Issue(severity=ts.Severity.WARNING, code=ARMOUR_CLASS_CODE, file=table, line=0,
                         entry_id="", message=f"the class table was NOT verified this run: {why}")]

    # The generator compares against, and reads rosters from, the repo's own module. A run
    # pointed at another ModuleData says nothing about that tree, so it is not a pass.
    if moduledata is not None and (os.path.normcase(os.path.abspath(str(moduledata)))
                                   != os.path.normcase(os.path.abspath(str(MODULEDATA)))):
        return unverified(f"the class table and rosters checked are the repo's {MODULEDATA}, "
                          f"not {moduledata}")

    try:
        import generate_armour_classes as gac
        import rebalance_armor as ra
        rows = gac.generate()
        if rows is None:
            return unverified(f"the generator found no armour under {ra.ARMORY_DIR}")
        expected_root = os.path.normcase(os.path.abspath(
            str(armory_root / "ModuleData" / "LOTRLOME_items")))
        actual_root = os.path.normcase(os.path.abspath(ra.ARMORY_DIR))
        if actual_root != expected_root:
            return unverified(f"the generator reads {ra.ARMORY_DIR}, not the Armory under "
                              f"{game_modules}; set $BANNERLORD_GAME_DIR to match --game-modules")
        drift = gac.drift_summary(gac.read_committed(), rows)
    except Exception as exc:  # noqa: BLE001 - any failure is a finding, never a pass
        return unverified(f"{type(exc).__name__}: {exc}")
    if drift is None:
        return []
    return [ts.Issue(
        severity=ts.Severity.WARNING, code=ARMOUR_CLASS_CODE, file=table, line=0, entry_id="",
        message=f"stale against the live Armory: {drift}. A piece missing from the table falls "
                f"back to its engine tier in game. Re-run python tools/generate_armour_classes.py --apply")]


ARMOUR_REF_CODE = "ARMOUR_ACQUISITION_REF"

# The items the engine registers in code, not XML (DefaultItems.RegisterAll; same 16 ids in v1.5.3,
# v1.5.5 and v1.5.6, re-read 2026-10-27), so no module's
# XML defines them: the metals the armoury charges are among them.
ENGINE_REGISTERED_ITEMS = frozenset({
    "grain", "felt", "planks", "meat", "hides", "tools", "iron", "hardwood", "charcoal",
    "ironIngot1", "ironIngot2", "ironIngot3", "ironIngot4", "ironIngot5", "ironIngot6", "trash"})


def armour_acquisition_ref_issues(registries, moduledata: Path) -> list:
    """ERROR per item id or culture id the armour acquisition data names that nothing defines.

    Each fails silently in game (docs/features/armour-acquisition.md): a LotrIssue row whose
    `cultures` token names no culture never fires, a `reward_item` that resolves to nothing hands
    out no chest (LotrIssueRewardAdapter returns quietly), a named weapon that resolves to nothing
    stays on sale, and an `armour_from` culture that does not exist gives a culture no armour. The
    lord's gear ladder (#693) fails the same way: a rung whose quest is defined nowhere never starts,
    a lord's material or a weapon pick that resolves to nothing is never handed out.
    Checked: every LotrIssue row's cultures, reward_item and item_source="item:X"; the armour
    config's NamedWeapons, upgrade Material ids, <LordsLadder> rung quests (against
    taom_career_quests.xml), <LordsMaterials>, <LadderWeapons> and <LadderPieces> items and cultures; the culture
    marketplace config's <Culture id>, armour_from, <Routing> item ids and cultures (#639) and <Stock> rows (a `from` culture that exists, a
    `match` that compiles and finds at least one id: an empty row silently drops a culture's market
    stock, #755). A file that does not parse is reported, never
    passed. Callers skip the pass without the install: the registry is TAOM-only then, and every
    Armory id would read as unknown."""
    items = set(registries.items) | ENGINE_REGISTERED_ITEMS
    cultures = set(registries.cultures)
    issues = []

    def report(rel, entry_id, message):
        issues.append(ts.Issue(severity=ts.Severity.ERROR, code=ARMOUR_REF_CODE,
                               file=f"Main/_Module/ModuleData/{rel}", line=0, entry_id=entry_id,
                               message=message))

    def check(rel, entry_id, kind, value, known):
        if value and value not in known:
            report(rel, entry_id, f"{kind} '{value}' is defined nowhere")

    def load(rel):
        path = Path(moduledata) / rel
        if not path.exists():
            return None
        try:
            return ET.parse(path).getroot()
        except (ET.ParseError, LookupError, OSError) as exc:
            # LookupError: an unknown encoding in the declaration; a crash here would read as a failed gate with no finding.
            report(rel, "", f"does not parse ({exc}); its references were NOT checked")
            return None

    rel = "lotr_issues/taom_lotr_issues.xml"
    root = load(rel)
    for row in (root.iter("LotrIssue") if root is not None else ()):
        rid = row.get("id", "")
        for token in (row.get("cultures") or "").split(","):
            check(rel, rid, "culture", token.strip(), cultures)
        check(rel, rid, "reward_item", (row.get("reward_item") or "").strip(), items)
        source = (row.get("item_source") or "").strip()
        if source.startswith("item:"):
            check(rel, rid, "item_source item", source[len("item:"):].strip(), items)

    rel = "armour_acquisition/armour_acquisition_config.xml"
    root = load(rel)
    if root is not None:
        for named in root.iter("NamedWeapons"):
            for item in named.iter("Item"):
                check(rel, "NamedWeapons", "named weapon", (item.get("id") or "").strip(), items)
        for upgrades in root.iter("Upgrades"):
            for material in upgrades.iter("Material"):
                check(rel, "Upgrades", "upgrade material", (material.get("item") or "").strip(), items)
        for lords in root.iter("LordsMaterials"):
            for material in lords.iter("Material"):
                check(rel, "LordsMaterials", "lord's material culture", (material.get("culture") or "").strip(), cultures)
                check(rel, "LordsMaterials", "lord's material", (material.get("item") or "").strip(), items)
        for weapons in root.iter("LadderWeapons"):
            for weapon in weapons.iter("Weapon"):
                check(rel, "LadderWeapons", "ladder weapon culture", (weapon.get("culture") or "").strip(), cultures)
                check(rel, "LadderWeapons", "ladder weapon", (weapon.get("item") or "").strip(), items)
        for pieces in root.iter("LadderPieces"):
            for piece in pieces.iter("Piece"):
                check(rel, "LadderPieces", "ladder piece culture", (piece.get("culture") or "").strip(), cultures)
                check(rel, "LadderPieces", "ladder piece", (piece.get("item") or "").strip(), items)
        steps = [step for ladder in root.iter("LordsLadder") for step in ladder.iter("Step")]
        quests_rel = "career_system/taom_career_quests.xml"
        quests_exist = (Path(moduledata) / quests_rel).exists()
        quest_root = load(quests_rel) if steps else None
        # A quest file that exists but did not parse is already reported; its rungs are not checked against nothing.
        if steps and (quest_root is not None or not quests_exist):
            # Root-level quests only: the game reads root.Elements("CareerQuest") (CareerQuestConfigProvider).
            quest_ids = {q.get("id", "") for q in quest_root.findall("CareerQuest")} if quest_root is not None else set()
            for step in steps:
                check(rel, "LordsLadder", "ladder rung quest", (step.get("quest") or "").strip(), quest_ids)

    rel = "culture_marketplace/culture_marketplace_config.xml"
    root = load(rel)
    for culture in (root.iter("Culture") if root is not None else ()):
        cid = (culture.get("id") or "").strip()
        check(rel, cid, "culture", cid, cultures)
        check(rel, cid, "armour_from culture", (culture.get("armour_from") or "").strip(), cultures)
        for stock in culture.iter("Stock"):
            check(rel, cid, "<Stock> from culture", (stock.get("from") or "").strip(), cultures)
            pattern = stock.get("match")
            if not pattern:
                continue
            try:
                compiled = re.compile(pattern)
            except re.error as exc:
                report(rel, cid, f"<Stock> match '{pattern}' does not compile ({exc})")
                continue
            if not any(compiled.search(item) for item in items):
                report(rel, cid, f"<Stock> match '{pattern}' finds no item id (an Armory rename empties the row)")
    # <Routing> rows name items by bare id and cultures by a comma list; a typo in either never matches,
    # so min_stock never injects and a player who needs a remount finds none (#639).
    # The game reads only the first direct <Routing> child of the root and its direct <Item> rows, and
    # keys the id untrimmed (CultureMarketplaceConfigProvider); a row with no id or no culture is skipped.
    routed = root.find("Routing") if root is not None else None
    for row in (routed.findall("Item") if routed is not None else ()):
        raw_id = row.get("id") or ""
        rid = raw_id.strip()
        tokens = [t.strip() for t in (row.get("cultures") or "").split(",")]
        if not raw_id:
            report(rel, rid, "<Routing> item has no id; the game skips it")
            continue
        if raw_id != rid:
            report(rel, rid, "<Routing> item id has spaces; the game does not trim it")
        check(rel, rid, "<Routing> item", rid, items)
        if not any(tokens):
            report(rel, rid, "<Routing> item names no cultures; the game skips it")
        for token in tokens:
            check(rel, rid, "<Routing> culture", token, cultures)
    return issues


BODY_CODE = "MISSING_COLLISION_BODY"
MESH_CODE = "MISSING_VISUAL_MESH"


def _loaded_tpacs(game_modules: Path, moduledata: Path = None, skips: list = None) -> list:
    """The packs of every module the client loads for item art (validate_mesh_refs.DEFAULT_TPAC_MODULES),
    each tree as validate_mesh_refs.module_tpacs chooses it. TAOM is read from the repo module this run
    validates (`moduledata.parent`) when `moduledata` is given, as slot_rejection_issues does."""
    import validate_mesh_refs as vmr
    out = []
    for name in vmr.DEFAULT_TPAC_MODULES:
        folder = Path(moduledata).parent if name == "TAOM" and moduledata is not None else Path(game_modules) / name
        out.extend(vmr.module_tpacs(folder, name, skips))
    return out


def _item_refs(game_modules: Path, moduledata: Path) -> list:
    """Every mesh, body and prefab ref in the Armory's ModuleData and this repo's."""
    import validate_mesh_refs as vmr
    refs = vmr.extract_refs(game_modules / "LOTRLOME_Armory" / "ModuleData")
    if moduledata.exists():
        refs += vmr.extract_refs(moduledata)
    return refs


def missing_collision_body_issues(game_modules: Path, moduledata: Path, item_refs=_item_refs,
                                  skips: list = None) -> list:
    """ERROR per collision-body ref no loaded tpac ships, WARNING per visual mesh.

    A body the engine cannot resolve is not a warning class: `PreloadHelper.
    WaitForMeshesToBeLoaded` (TaleWorlds.MountAndBlade.View) counts every
    registered body name that `PhysicsShape.GetFromResource` returns null for,
    on every pass of a do/while with no exit, so one bad `body_name` on any item
    a mission preloads (every participant's kit, the player's first) spins the
    game thread forever. Two body_name typos did it in #352; the 2026-09-11 art
    drop that renamed the elven bows did it again in #599, and the elf start
    hung for two days because the only gate for it was a separate command
    nobody ran after the sync. This pass makes it part of the validator the
    commit hook runs (wired into main() by #622; the MCP tool runs it too since
    #623, through run_all_passes).

    validate_mesh_refs.py owns the ref extraction and the tpac TOC scan (Tier B
    visual meshes, Tier C PhysicsShapes); this only turns its findings into
    issues, over the Armory's WHOLE ModuleData plus this repo's (the #352 scope
    lesson: crafting pieces live one level above LOTRLOME_items/). Its
    KNOWN_DEAD_MESH allowlist and UNVERIFIED downgrades stay in that tool.

    Skipped, never faked, without the install; and a run that found no packs to
    scan is reported as a finding, because "every body missing" filtered to
    nothing would read exactly like a clean run."""
    import validate_mesh_refs as vmr
    tpacs = _loaded_tpacs(game_modules, moduledata, skips)
    if not tpacs:
        return [ts.Issue(
            severity=ts.Severity.ERROR, code=BODY_CODE, file="", line=0, entry_id="",
            message=f"no *.tpac found under {' / '.join(vmr.DEFAULT_TPAC_MODULES)} in {game_modules}; "
                    f"collision bodies were NOT verified this run")]
    try:
        refs = item_refs(game_modules, moduledata)
        present = vmr.build_present_set(tpacs)
        # A parsed pack's TOC already lists its bodies (#352), so only a pack that failed to
        # parse can hide one. Byte-scanning all of them took 110-119 s (4,611 packs, 22.6 GiB),
        # past the commit hook's 45 s bound, in exactly the #599 case this gate exists for.
        unparsed = [Path(p) for p, _ in present.unparsed]
        findings = vmr.classify(refs, present, None, scan_bodies=True, body_tpac_paths=unparsed)
    except Exception as exc:  # noqa: BLE001 - a scan that raised has verified nothing; say so
        return [ts.Issue(
            severity=ts.Severity.ERROR, code=BODY_CODE, file="", line=0, entry_id="",
            message=f"collision bodies were NOT verified this run: the scan raised "
                    f"{type(exc).__name__}: {exc}")]
    issues = []
    for i in findings:
        if i.code == "MISSING_BODY":
            issues.append(ts.Issue(
                severity=ts.Severity.ERROR, code=BODY_CODE, file=i.file, line=i.line, entry_id=i.entry_id,
                message=f"{i.message}. Every mission that preloads a carrier of this item spins "
                        f"forever in PreloadHelper.WaitForMeshesToBeLoaded (#352, #599). Repoint the "
                        f"ref to the art that ships; python tools/audit_armory_refs.py names the troops"))
        elif i.code == "MISSING_MESH":
            issues.append(ts.Issue(
                severity=ts.Severity.WARNING, code=MESH_CODE, file=i.file, line=i.line, entry_id=i.entry_id,
                message=f"{i.message}. The item renders invisible; repoint the mesh to the art that ships"))
    return issues


BORROWED_BODY_CODE = "COLLISION_BODY_BORROWED"
_SHIELD_ATTRS = {"shield_body_name"}
# Body sharing that is design, not a borrow. Each entry: (borrower kit regex, owner kit regex,
# reason). A kit is the first two tokens of a name after its sm_/wm_/bo_/bo_cap_ prefix.
_SHARED_BODY_BY_DESIGN = (
    (re.compile(r"^(?:rh_drag|dg_khml|rh_loke)$"), re.compile(r"^(?:rh_drag|dg_khml|rh_loke)$"),
     "Dragon and Khamul are re-textured Loke geometry; the three Rhun kits share bodies "
     "(Mike, 2026-09-21)"),
)
_ART_PREFIX_RE = re.compile(r"^(?:bo_cap_|bo_)?(?:sm_|wm_)?")


def _kit(name: str) -> str:
    """The kit a mesh or body belongs to: its first two name tokens after the art prefixes.
    `sm_rh_drag_sword_blade_a` -> `rh_drag`, `bo_wm_elven_bow_a03` -> `elven_bow`,
    `wm_rivendell_sword_a01_silver_blade` -> `rivendell_sword`."""
    return "_".join(_ART_PREFIX_RE.sub("", name).split("_")[:2])


def _twin_owner(body: str, meshes: set):
    """The mesh this body is the twin of, by the `bo_<mesh>` / `bo_cap_<mesh>` convention, or
    None when no shipped mesh matches (a body under a variant name is nobody's twin)."""
    for prefix in ("bo_cap_", "bo_"):
        if body.startswith(prefix) and body[len(prefix):] in meshes:
            return body[len(prefix):]
    return None


def borrowed_body_issues(game_modules: Path, moduledata: Path, item_refs=_item_refs) -> list:
    """ERROR per weapon or crafting piece whose collision body is another kit's twin (#633).

    The convention (docs/ai-includes/weapon-creation-workflow.md, Step D) is that a weapon body
    is `bo_` + the exact mesh id, authored in the mesh's own FBX. That doc also sanctions
    borrowing a same-shaped body from elsewhere as a placeholder until the artist delivers.
    Three Rhun longbow meshes shipped on that placeholder for good, all carrying the elven bow's
    `bo_wm_elven_bow_a03`, and no gate noticed because the borrowed name resolves: every "does it
    resolve" check answers yes for a name that ships anywhere. This asks the other question: is
    the body this mesh's own?

    A borrow is a body that is provably ANOTHER mesh's twin: `bo_<M2>` or `bo_cap_<M2>` for a
    shipped mesh M2 that is not this item's mesh. A body under a variant name
    (`bo_uruk_halberd_blade_a1` for `sm_uruk_halberd_blade_a1`) is nobody's twin and passes.
    Sharing a body WITHIN a kit is design, not a borrow: the ruby and topaz Aranruth blades, the
    silver and black Rivendell swords, the `_a2` Erebor axe on `_a`'s body, all share one
    geometry, so a borrow from the same kit passes, and `_SHARED_BODY_BY_DESIGN` names the
    cross-kit shares that are authorised (Dragon and Khamul are re-textured Loke). Vanilla bodies
    are exempt (Native is always resident, and vanilla art is never a placeholder for ours);
    shields are exempt (they carry `bo_cap_*` in `body_name` and share capsules by convention,
    docs/modding/items-shields.md); a body no pack ships is left to MISSING_COLLISION_BODY.

    Measured 2026-09-21 on the live install after the #633 repair: 0 items, 58 crafting pieces
    borrow, 38 of them the Rhun family and 20 within one kit, so 0 findings. The nine #633 items
    (three donors, six generated clones) fire under this rule. Why the player's build hung is a
    separate, open question: the cooked release on this machine ships the borrowed body in its
    pack0, so the borrow resolved there too, and the mechanism this gate was first written on (a
    body cooked into a different AssetPackage than its mesh) is false: the cook puts every body in
    pack0/pack1 and every mesh elsewhere, for the working items as much as the broken ones.

    Skipped, never faked, without the install. Reuses validate_mesh_refs.py for the ref
    extraction and the TOC scan, like missing_collision_body_issues."""
    import validate_mesh_refs as vmr
    tpacs = vmr.module_tpacs(Path(game_modules) / "LOTRLOME_Armory", "LOTRLOME_Armory")
    if not tpacs:
        return [ts.Issue(
            severity=ts.Severity.ERROR, code=BORROWED_BODY_CODE, file="", line=0, entry_id="",
            message=f"no LOTRLOME_Armory *.tpac found under {game_modules}; collision-body "
                    f"ownership was NOT verified this run")]
    try:
        present = vmr.build_present_set(tpacs)
        meshes = {n.lower() for n in present.metameshes}
        bodies = {n.lower() for n in present.physicsshapes}
        refs = item_refs(game_modules, moduledata)
    except Exception as exc:  # noqa: BLE001 - a scan that raised has verified nothing; say so
        return [ts.Issue(
            severity=ts.Severity.ERROR, code=BORROWED_BODY_CODE, file="", line=0, entry_id="",
            message=f"collision-body ownership was NOT verified this run: the scan raised "
                    f"{type(exc).__name__}: {exc}")]

    primary: dict = {}
    shields: set = set()
    for r in refs:
        key = (r.file, r.item_id)
        if r.kind == "visual_mesh" and r.attr == "mesh":
            primary[key] = r.name.lower()
        if r.attr in _SHIELD_ATTRS:
            shields.add(key)

    issues = []
    for r in refs:
        # holster_body_name is a third body the engine polls; it is not paired with a mesh
        # today (no ref of it borrows, measured 2026-09-21) and stays MISSING_COLLISION_BODY's.
        if r.attr != "body_name":
            continue
        key = (r.file, r.item_id)
        if key in shields:
            continue
        body = r.name.lower()
        # Not an Armory body: vanilla (always resident, never our placeholder) or missing.
        if body not in bodies:
            continue
        mesh = primary.get(key)
        if not mesh or body in (f"bo_{mesh}", f"bo_cap_{mesh}"):
            continue
        owner = _twin_owner(body, meshes)
        if owner is None or owner == mesh or _kit(owner) == _kit(mesh):
            continue
        if any(b.match(_kit(mesh)) and o.match(_kit(owner)) for b, o, _ in _SHARED_BODY_BY_DESIGN):
            continue
        issues.append(ts.Issue(
            severity=ts.Severity.ERROR, code=BORROWED_BODY_CODE, file=r.file, line=r.line,
            entry_id=r.item_id,
            message=f"collision body {r.name!r} is {owner!r}'s twin, borrowed onto mesh {mesh!r} "
                    f"from another kit. It loads, as that other weapon's hull, and it is tied to "
                    f"art that can be renamed or retired without this item (#599, #633). Author "
                    f"bo_{mesh} into the mesh's own FBX (tools/blender/add_collision_body.py, "
                    f"then a Modding Kit import), or add the pair to _SHARED_BODY_BY_DESIGN "
                    f"with a reason"))
    return issues



TEMPLATE_CODE = "SKILL_TEMPLATE_MISMATCH"


def skill_template_mismatch_issues(game_dir: Path, moduledata: Path) -> list:
    """ERROR per character whose inline <skills> rows differ from its skill_template (#626).

    Since v1.5.2 BasicCharacterObject.Deserialize copies the template into a fresh
    MBCharacterSkills and lays the inline rows over it, so a differing row silently changes the
    character while every tool that reads the SkillSet sees the template's number (64 lords in
    characters/lords.xml and 19 in lords.xslt had drifted when the bump landed, 331032a1). v1.4.8
    discarded the inline block whenever a skill_template attribute was present, which is what the
    old SKILL_TEMPLATE_SHADOWS_SKILLS enforced by refusing any character that declared both. The
    rule now: both may be declared, and they must agree; the SkillSet is the source of truth. A
    template with inline rows that names no SkillSet is an error too (the engine creates an empty
    placeholder, so the rows are the character's only skills).

    Detection is tools/sync_lord_inline_skills.py's sync_file in report mode (vanilla SkillSets
    first, then TAOM's, merged the way MBObjectManager merges a duplicate id; comments blanked),
    over every XML and XSLT file in the repo module's ModuleData, so the fixer and the gate cannot
    disagree. Finding no templated character at all is an error, as LordInlineSkillParityTests
    asserts. Callers skip it without the install: the spc_* rookie templates live in SandBox."""
    import sync_lord_inline_skills as sl

    def issue(file, line, entry_id, message):
        return ts.Issue(severity=ts.Severity.ERROR, code=TEMPLATE_CODE, file=file, line=line,
                        entry_id=entry_id, message=message)

    try:
        sets = sl.load_skill_sets(str(game_dir), str(moduledata))
    except Exception as exc:  # noqa: BLE001 - any failure is a finding, never a pass or a traceback
        return [issue("", 0, "", f"the SkillSet files could not be read ({exc}); templates were NOT "
                                 f"checked this run")]
    if not sets:
        return [issue("", 0, "", f"found no SkillSet definitions under {game_dir} or {moduledata}, "
                                 f"so no template was compared; a gate that compared nothing is not a pass")]
    issues = []
    checked = 0
    for path in sl.data_files(str(moduledata)):
        rel = Path(path).relative_to(moduledata).as_posix()
        try:
            scan = sl.sync_file(path, sets)
        except UnicodeDecodeError as exc:
            issues.append(issue(rel, 0, "", f"not valid UTF-8 ({exc.reason} at byte {exc.start}), so its "
                                            f"characters were NOT checked against their skill_template"))
            continue
        except Exception as exc:  # noqa: BLE001 - any failure is a finding, never a pass or a traceback
            issues.append(issue(rel, 0, "", f"could not be scanned ({exc}); its characters were NOT "
                                            f"checked against their skill_template this run"))
            continue
        checked += scan.checked
        by_char: dict = {}
        for d in scan.drifts:
            by_char.setdefault((d.char_id, d.line), []).append(d.describe())
        for (char_id, line), drifts in by_char.items():
            issues.append(issue(rel, line, char_id,
                                f"inline <skills> rows disagree with the skill_template: {'; '.join(drifts)}. "
                                f"The engine (1.5.2+) applies the inline value over the template, so the "
                                f"character plays with it while the SkillSet and every tool reading it say "
                                f"otherwise. The SkillSet is the source of truth: python "
                                f"tools/sync_lord_inline_skills.py --apply"))
        for char_id, line, template in scan.unresolved:
            issues.append(issue(rel, line, char_id,
                                f'skill_template="{template}" names no SkillSet in the install or the repo, '
                                f"so the engine creates an empty placeholder and the inline rows are the "
                                f"character's only skills. Fix the id or add the SkillSet; the sync tool "
                                f"leaves this case alone"))
    if not checked:
        issues.append(issue("", 0, "", f"no templated character with inline <skills> rows was found under "
                                       f"{moduledata}, so nothing was compared; a gate that compared nothing "
                                       f"is not a pass"))
    return issues


SCHEMA_CODE = "SCHEMA_INVALID"


def schema_invalid_issues(module_dir: Path, game_schemas: Path) -> list:
    """ERROR per engine-XSD violation in a file the module registers, and per registration
    that loads nothing; ONE warning when the layer could not be checked.

    Every other pass here reads refs and TAOM's own JSON schemas, never the XSD the
    engine loads a file with, so a clan with no `initial_home_settlement` passed them all
    (`clan_umbar_3`, 2026-06-22). The engine validates, but only logs a failure and loads
    the file anyway. validate_xml_schemas.py owns the engine's file resolution and schema
    choice; this only turns its report into issues. Scope is the module given (the repo's
    Main/_Module), like the other schema passes: the live modules are unversioned and
    their known findings are not this repo's to fix.

    Skipped, never faked: without lxml, the engine's XmlSchemas folder or a SubModule.xml
    the pass reports that the layer was NOT verified, because silence here would read
    exactly like a clean run."""
    import validate_xml_schemas as vx
    module_dir = Path(module_dir)
    submodule = module_dir / "SubModule.xml"
    if not vx.HAVE_LXML:
        unverified = "lxml is not installed"
    elif game_schemas is None:
        unverified = "no game install was given"
    elif not Path(game_schemas).is_dir():
        unverified = f"the engine schema folder {game_schemas} was not found"
    elif not submodule.is_file():
        unverified = f"there is no {submodule}"
    else:
        unverified = None
    if unverified:
        return [ts.Issue(
            severity=ts.Severity.WARNING, code=SCHEMA_CODE, file="", line=0, entry_id="",
            message=f"{unverified}, so the engine-XSD layer (tools/validate_xml_schemas.py) "
                    f"was NOT verified this run")]
    try:
        report = vx.run([module_dir], Path(game_schemas))
    except ET.ParseError as exc:
        return [ts.Issue(
            severity=ts.Severity.ERROR, code=SCHEMA_CODE, file="SubModule.xml", line=exc.position[0],
            entry_id="", message=f"SubModule.xml is not well-formed ({exc}); the engine throws on "
                                 f"it at startup")]

    moduledata = module_dir / "ModuleData"
    issues = []
    for rec in report["failed"]:
        path = Path(rec["file"])
        rel = path.relative_to(moduledata).as_posix() if moduledata in path.parents else str(path)
        # The rerun hint must work from the repo root, where the hook and a person run it.
        hint = path.relative_to(REPO_ROOT).as_posix() if REPO_ROOT in path.parents else path.as_posix()
        for error in rec["errors"]:
            m = re.match(r"L(\d+): (.*)", error, flags=re.S)
            line, text = (int(m.group(1)), m.group(2)) if m else (0, error)
            issues.append(ts.Issue(
                severity=ts.Severity.ERROR, code=SCHEMA_CODE, file=rel, line=line, entry_id=rec["id"],
                message=f"{text} (engine schema {Path(rec['schema']).name}; the engine only logs "
                        f"this and loads the file anyway). python tools/validate_xml_schemas.py {hint}"))
    for text in report["missing"]:
        issues.append(ts.Issue(
            severity=ts.Severity.ERROR, code=SCHEMA_CODE, file="SubModule.xml", line=0, entry_id="",
            message=text))
    return issues


SLOT_CODE = "ITEM_SLOT_REJECTED"
_SLOT_MODULES = ("Native", "SandBoxCore", "SandBox", "LOTRLOME_Armory", "TAOM")


def slot_rejection_issues(game_modules, moduledata) -> list:
    """ERROR per troop equipment row whose item type the engine will not put in that slot (#729).

    `Equipment.DeserializeNode` assigns an item only when `IsItemFitsToSlot` passes; otherwise it
    asserts and the slot stays empty, so a BodyArmor written to `slot="Cape"` never reaches the
    troop. No XSD catches it (`slot` is a plain string) and no ref is broken. The rule, the load
    order and the roster and troop-level override handling are audit_battle_equipment_memory's;
    this only turns its refusals into issues. Civilian sets count: the engine refuses those rows too.

    The modules load in the audit's order, with TAOM taken from the repo (`moduledata.parent`),
    not the installed copy. A module that cannot be read is one WARNING, never a silent pass,
    because an item no loaded module defines is skipped and would hide its refusals."""
    import audit_battle_equipment_memory as abem
    game_modules = Path(game_modules)
    folders = [(name, moduledata.parent if name == "TAOM" else game_modules / name)
               for name in _SLOT_MODULES]
    defs = abem.load_definitions(folders)
    issues = []
    missing = [name for name, folder in folders if not Path(folder).is_dir()]
    if missing:
        issues.append(ts.Issue(
            severity=ts.Severity.WARNING, code=SLOT_CODE, file="", line=0, entry_id="",
            message=f"slot fit was NOT verified against {', '.join(missing)}: module folder not "
                    f"found under {game_modules}; items only that module defines are skipped"))
    for char in defs.characters.values():
        for slot, item_id in abem.slot_rejections(char, defs, include_civilian=True):
            kind = abem.item_type(defs.items[item_id])
            fix = abem.ARMOUR_ITEM_SLOTS.get(kind)
            if fix:
                target = f"{fix} slot"
            elif defs.items[item_id].extra_slot_only:
                target = f"the {abem.EXTRA_SLOT} slot"
            else:
                target = f"a weapon slot ({abem.WEAPON_SLOTS[0]} to {abem.WEAPON_SLOTS[-1]})"
            rel = char.file.split("/", 1)
            path = (f"Main/_Module/ModuleData/{rel[1]}" if char.module == "TAOM" and len(rel) == 2
                    else char.file)
            issues.append(ts.Issue(
                severity=ts.Severity.ERROR, code=SLOT_CODE, file=path, line=0, entry_id=char.id,
                message=f"the engine refuses a {kind} item ({item_id}) in slot {slot} and leaves the "
                        f"slot empty, so {char.id} never wears it; move it to the {target}"))
    return issues


PRISON_CODE = "PRISON_SCENE_NOT_STEALTH"
# The entity tags 1.5.x's prison break reads from the dungeon scene: the guards' patrol points
# (StealthPatrolPointMissionLogic) and the escape reinforcement spawns (PrisonBreakMissionController).
# Every vanilla `*_dungeon_stealth` scene carries both; the older `*_dungeon_a/_b` scenes carry neither.
_PRISON_SCENE_TAGS = ("stealth_agent", "prison_break_reinforcement_point")


def _scene_files(game_modules: Path, only_modules=None) -> dict:
    """Lower-cased scene name -> its scene.xscene, across every module's SceneObj folder, or across
    only the modules named in `only_modules`."""
    out = {}
    for scene_obj in sorted(Path(game_modules).glob("*/SceneObj")):
        if only_modules is not None and scene_obj.parent.name not in only_modules:
            continue
        for folder in scene_obj.iterdir():
            xscene = folder / "scene.xscene"
            if xscene.is_file():
                out.setdefault(folder.name.lower(), xscene)
    return out


def prison_scene_issues(game_modules, scene_files=_scene_files) -> list:
    """ERROR per settlement in the live TAOM_Map whose prison scene lacks the prison break tags.

    A prison break loads the settlement's `prison` Location scene and spawns its guards on the
    scene's `stealth_agent` patrol points and its reinforcements on `prison_break_reinforcement_point`.
    A pre-1.5 dungeon scene has neither, so the guards have no stealth spawn points and the prison
    break is expected to fail (not verified in game). Orthanc and Orthanc Gate shipped
    `empire_dungeon_a` while the other 278 prisons used `*_dungeon_stealth` (2026-11-13). TAOM_Map is
    unversioned, so this is the in-repo gate. A scene no module ships is a WARNING (not checked
    here; tools/audit_scene_names.py owns that). A live file that does not parse, or that holds no
    prison Location rows, is an ERROR: a gate that checked nothing must not read as a pass."""
    live = Path(game_modules) / "TAOM_Map" / "ModuleData" / "settlements.xml"
    rel = "TAOM_Map/ModuleData/settlements.xml"
    if not live.is_file():
        return [ts.Issue(severity=ts.Severity.WARNING, code=PRISON_CODE, file=rel, line=0, entry_id="",
                         message=f"prison scenes were NOT checked: {live} not found")]
    try:
        root = ET.fromstring(live.read_bytes())
    except ET.ParseError as exc:
        return [ts.Issue(severity=ts.Severity.ERROR, code=PRISON_CODE, file=rel, line=0, entry_id="",
                         message=f"{live} does not parse ({exc}); prison scenes NOT checked")]
    scenes = scene_files(game_modules)
    tags_cache = {}
    issues = []
    prisons = 0
    for settlement in root.iter("Settlement"):
        sid = settlement.get("id", "")
        for loc in settlement.iter("Location"):
            if loc.get("id") != "prison":
                continue
            prisons += 1
            names = [loc.get(a) for a in ("scene_name", "scene_name_1", "scene_name_2", "scene_name_3")]
            for name in dict.fromkeys(n for n in names if n):
                xscene = scenes.get(name.lower())
                if xscene is None:
                    issues.append(ts.Issue(
                        severity=ts.Severity.WARNING, code=PRISON_CODE, file=rel, line=0, entry_id=sid,
                        message=f"prison scene {name} is in no module's SceneObj, so its prison break "
                                f"tags were not checked"))
                    continue
                if name.lower() not in tags_cache:
                    text = xscene.read_text(encoding="utf-8", errors="replace")
                    tags_cache[name.lower()] = [t for t in _PRISON_SCENE_TAGS if t not in text]
                missing = tags_cache[name.lower()]
                if missing:
                    if name.lower() in {k.lower() for k in SCENE_REMAP}:
                        repair = ("run python tools/remap_stale_scene_names.py --dry-run, then with "
                                  "--apply (a backup is made)")
                    else:
                        repair = "point the prison at a *_dungeon_stealth scene"
                    issues.append(ts.Issue(
                        severity=ts.Severity.ERROR, code=PRISON_CODE, file=rel, line=0, entry_id=sid,
                        message=f"prison scene {name} has no {' or '.join(missing)} entities, so its "
                                f"guards have no stealth spawn points and a prison break here is "
                                f"expected to fail (not verified in game); {repair}"))
    if not prisons:
        issues.append(ts.Issue(severity=ts.Severity.ERROR, code=PRISON_CODE, file=rel, line=0, entry_id="",
                               message=f"no prison Location rows in {live}, nothing checked"))
    return issues


def regenerate_shipped_troop_ids(tag: str = "") -> int:
    """Rewrite tools/shipped_troop_ids.txt from a release tag's troop files, read with `git show`
    so today's tree never leaks in. No tag means the newest tag reachable from HEAD. The
    [exceptions] section is kept as it stands."""
    import subprocess

    def git(*args):
        return subprocess.run(["git", "-C", str(REPO_ROOT), *args], capture_output=True, check=True).stdout

    tag = tag or git("describe", "--tags", "--abbrev=0").decode("utf-8").strip()
    folder = "Main/_Module/ModuleData/troops/"
    names = [n for n in git("ls-tree", "--name-only", tag, folder).decode("utf-8").split()
             if re.search(r"/troops_[^/]*\.xml$", n)]
    ids = set()
    for name in names:
        text = re.sub(r"<!--.*?-->", "", git("show", f"{tag}:{name}").decode("utf-8-sig", "ignore"), flags=re.S)
        ids |= set(re.findall(r'''<NPCCharacter\b[^>]*?\bid\s*=\s*["']([^"']+)["']''', text))
    if not ids:
        print(f"ERROR: no troop ids found in {tag}:{folder}", file=sys.stderr)
        return 2
    exceptions = ts.read_shipped_troop_ids(SHIPPED_TROOP_IDS)[1] if SHIPPED_TROOP_IDS.is_file() else {}
    ts.write_shipped_troop_ids(SHIPPED_TROOP_IDS, tag, ids, exceptions)
    print(f"Wrote {len(ids)} troop ids from {tag} ({len(names)} files) to {SHIPPED_TROOP_IDS}")
    return 0


PARTIAL_RUN_CODE = "PARTIAL_RUN"


@dataclass
class PassRun:
    """One validator run. `issues`: the findings, sorted, filtered by `codes`. `notices`: what this
    run did NOT check (no install, a live module missing, a registry that looks too small), one
    WARNING each under PARTIAL_RUN_CODE; the CLI prints them to stderr and the MCP tool, which has
    no stderr, returns them as issues. `swept_roots`: the live ModuleData roots the ref sweep read."""
    issues: list
    notices: list
    swept_roots: list


def run_all_passes(moduledata, game_modules, schemas, registries, codes=None) -> PassRun:
    """Every validator pass, composed once (#623). main() and taom_query.ModuleDataQuery.validate (the
    MCP tool) both call this, so the two cannot drift apart again: until #623 the MCP ran the schema
    engine alone. `game_modules` None, or a folder that does not exist, means no install: each
    install-backed pass is skipped with a notice, never silently."""
    moduledata = Path(moduledata)
    game_modules = Path(game_modules) if game_modules is not None else None
    have_install = game_modules is not None and game_modules.exists()
    notices = []
    skips = []   # a pass's own "skipped" lines; each becomes a notice below

    def notice(text):
        notices.append(ts.Issue(severity=ts.Severity.WARNING, code=PARTIAL_RUN_CODE, file="", line=0,
                                entry_id="", message=text))

    if not have_install:
        # Per environment-failures.md: report, don't guess. The item/culture
        # registry will be TAOM-only, so external refs will look broken.
        notice(f"Bannerlord Modules folder not found: {game_modules}\n"
               f"         item / troop / party-template / body-property / faction / settlement / roster ref checks\n"
               f"         (BROKEN_ITEM_REF, BROKEN_TROOP_REF, BROKEN_PARTY_TEMPLATE_REF,\n"
               f"         BROKEN_BODY_PROPERTY_REF, BROKEN_FACTION_REF, BROKEN_SETTLEMENT_REF,\n"
               f"         BROKEN_ROSTER_REF) and the troop weapon purpose checks (TROOP_SKILL_KIT_MISMATCH,\n"
               f"         TROOP_ITEM_ZERO_NOT_MAIN, TROOP_WEAPON_IN_EXTRA_SLOT, TROOP_MAIN_WEAPON_NOT_ITEM0, which read weapon classes\n"
               f"         and couchable weapons from the install) will be\n"
               f"         SKIPPED (need the game install for a complete registry). Culture-validity, duplicate-id,\n"
               f"         civilian-type and enum checks still run. Set $BANNERLORD_GAME_DIR or\n"
               f"         pass --game-modules <path> to enable the skipped checks.\n"
               f"         This run will exit 2 (bad input), not 0 — a degraded sweep must not\n"
               f"         report PASS as though it had checked everything.")
    extra_roots = build_extra_ref_roots(game_modules) if game_modules is not None else []
    # The baseline describes the repo's own troops; a --moduledata elsewhere has no shipped ids to lose.
    shipped_ids = SHIPPED_TROOP_IDS if moduledata.resolve() == MODULEDATA.resolve() else None
    validator = ts.Validator(moduledata, schemas, registries, extra_ref_roots=extra_roots,
                             game_modules=game_modules, shipped_troop_ids_file=shipped_ids)
    # Never let a vanished root pass as a clean run. Silence here would revert the
    # sweep to TAOM-only and still print PASS -- the exact state that hid 28 of the
    # 33 dangling refs the engine reported on 2026-08-02.
    for root in validator.missing_ref_roots:
        notice(f"extra ref root NOT FOUND, sweep SKIPPED for {root.parent.name}: {root}\n"
               f"         Cross-references in that module were NOT checked this run.")
    for warning in registries.suspect_registries:
        notice(warning)

    issues = validator.run()
    # The engine's XmlSchemas folder sits beside Modules in the install root.
    issues += schema_invalid_issues(
        moduledata.parent, game_modules.parent / "XmlSchemas" if game_modules is not None else None)
    if have_install:
        issues += generator_item_ref_issues(registries.items)
        # A filtered run discards these issues right below (codes), so a run that filters
        # them out must not pay to generate them: about 0.86s of every commit hook invocation.
        if not codes or ARMOUR_CLASS_CODE in codes:
            issues += armour_class_table_issues(game_modules, moduledata, skips)
        issues += armour_acquisition_ref_issues(registries, moduledata)
        # Until #622 nothing called this pass, so MISSING_COLLISION_BODY never fired and the
        # commit hook's --code line for it blocked nothing.
        # Both read the same refs, and the walk takes about 5 s. Only this run shares it: neither pass
        # changes the list, and a failed walk is not kept, so each pass still reports its own failure.
        item_refs = functools.lru_cache(maxsize=None)(_item_refs)
        issues += missing_collision_body_issues(game_modules, moduledata, item_refs, skips)
        issues += borrowed_body_issues(game_modules, moduledata, item_refs)
        issues += slot_rejection_issues(game_modules, moduledata)
        # The install root: the vanilla SkillSets the spc_* templates name live in SandBox.
        issues += skill_template_mismatch_issues(game_modules.parent, moduledata)
        issues += prison_scene_issues(game_modules)
    else:
        for text in (
                f"{GENERATOR_CODE} SKIPPED: the tools/ generators' item ids can only be\n"
                f"         checked against the live install.",
                f"{BODY_CODE} SKIPPED: collision bodies can only be checked against the\n"
                f"         live install's tpacs.",
                f"{SLOT_CODE} SKIPPED: slot fit needs the vanilla and Armory items, which\n"
                f"         only the live install has.",
                f"{TEMPLATE_CODE} SKIPPED: the vanilla SkillSets a template can name live\n"
                f"         in the install.",
                f"UPGRADE_SKILL_REGRESSION SKIPPED for upgrade edges with a skill_template\n"
                f"         side: their SkillSets live in the install.",
                f"{PRISON_CODE} SKIPPED: the prison scenes and the TAOM_Map settlements\n"
                f"         live in the install.",
                f"{ARMOUR_CLASS_CODE} SKIPPED: the armour class table can only be checked\n"
                f"         against the live Armory.",
                f"{ARMOUR_REF_CODE} SKIPPED: the armour acquisition ids and cultures can only\n"
                f"         be checked against the live install's registry.",
                f"MELEE_LADDER_INVERSION SKIPPED: weapon damage is simulated from the\n"
                f"         Armory's crafting pieces, which only the live install has.",
                f"WORN_ARMOUR_CEILING SKIPPED (and WORN_ARMOUR_FLOOR, LORD_ARMOUR_RANGE): the\n"
                f"         armour stats of a troop's or a lord's kit come from the Armory and vanilla\n"
                f"         items, which only the live install has.",
                f"{ts.ENLISTMENT_KIT_RANK_CODE} SKIPPED: the enlistment kits are judged on the\n"
                f"         Armory's armour and weapon values, which only the live install has."):
            notice(text)
    for text in dict.fromkeys(skips):
        notice(text)
    issues.sort(key=lambda i: i.sort_key())
    if codes:
        wanted = set(codes)
        issues = [i for i in issues if i.code in wanted]
    return PassRun(issues=issues, notices=notices, swept_roots=list(validator.extra_ref_roots))


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__,
                                 formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--game-modules", default=str(DEFAULT_GAME_MODULES),
                    help="Path to the Bannerlord Modules folder (for the item/culture/troop registry)")
    ap.add_argument("--moduledata", default=str(MODULEDATA),
                    help="Path to TAOM Main/_Module/ModuleData")
    ap.add_argument("--json", dest="json_out", default=None,
                    help="Write the full issue list to this JSON file")
    ap.add_argument("--warnings-as-errors", action="store_true",
                    help="Exit non-zero if any WARNING is found, not just ERROR")
    ap.add_argument("--code", action="append", default=None,
                    help="Only report this issue code (repeatable)")
    ap.add_argument("--regenerate-shipped-troop-ids", nargs="?", const="", metavar="TAG", default=None,
                    help="Rewrite tools/shipped_troop_ids.txt (the TROOP_ID_REMOVED baseline) from a "
                         "release tag's troop files (default: the newest tag reachable from HEAD), then exit")
    args = ap.parse_args()

    if args.regenerate_shipped_troop_ids is not None:
        return regenerate_shipped_troop_ids(args.regenerate_shipped_troop_ids)

    moduledata = Path(args.moduledata)
    game_modules = Path(args.game_modules)

    if not moduledata.exists():
        print(f"ERROR: ModuleData not found: {moduledata}", file=sys.stderr)
        return 2

    schemas = ts.load_schemas(SCHEMA_DIR)
    print(f"Loaded {len(schemas)} schemas:", file=sys.stderr)
    for s in schemas:
        print(f"  - {s.name}: {s.description}", file=sys.stderr)

    registries = ts.build_registries(moduledata, game_modules if game_modules.exists() else None)
    print(f"Registry: {len(registries.items):,} items, "
          f"{len(registries.npccharacters):,} NPCCharacters, "
          f"{len(registries.cultures)} cultures, "
          f"{len(registries.party_templates):,} party templates, "
          f"{len(registries.body_properties)} body properties, "
          f"{len(registries.factions)} clans", file=sys.stderr)

    run = run_all_passes(moduledata, game_modules, schemas, registries, codes=args.code)
    for root in run.swept_roots:
        print(f"Also sweeping refs in: {root}", file=sys.stderr)
    for n in run.notices:
        print(f"WARNING: {n.message}", file=sys.stderr)
    issues = run.issues

    print(ts.format_report(issues))

    if args.json_out:
        payload = [{
            "severity": i.severity.value, "code": i.code, "file": i.file,
            "line": i.line, "entry_id": i.entry_id, "message": i.message,
        } for i in issues]
        Path(args.json_out).write_text(json.dumps(payload, indent=2), encoding="utf-8")
        print(f"\nWrote {len(payload)} issues to {args.json_out}", file=sys.stderr)

    n_err = sum(1 for i in issues if i.severity is ts.Severity.ERROR)
    n_warn = sum(1 for i in issues if i.severity is ts.Severity.WARNING)
    if n_err or (args.warnings_as_errors and n_warn):
        return 1
    if not game_modules.exists():
        # PASS from a registry with no items and no NPCCharacters means the two
        # ref sweeps never ran, and the commit hook cannot tell that apart from
        # a real pass. 2 is bad-input, which the hook already fails open on, so
        # nothing starts blocking that did not block before.
        return 2
    return 0


def entry() -> int:
    """main() with a crash turned into exit 3. Python exits 1 for an uncaught exception, the code
    that means "ERROR findings", so the commit hook would block a commit over a validator bug and
    show the author a bare status. 3 is its own code: the traceback goes to stderr and the hook
    fails open on it. argparse's SystemExit passes through."""
    try:
        return main()
    except Exception:  # noqa: BLE001 - any crash is reported, never mistaken for a finding
        traceback.print_exc()
        print("ERROR: tools/validate_moduledata.py crashed (traceback above); no verdict was reached, "
              "exit 3.", file=sys.stderr)
        return 3


if __name__ == "__main__":
    sys.exit(entry())
