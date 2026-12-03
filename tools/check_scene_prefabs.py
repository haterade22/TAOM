#!/usr/bin/env python3
"""Does every prefab that a map scene places have a definition that players load?

A prefab name that no module defines loads as an empty entity, and the player sees no error. On 2026-12-02
the scenes of TAOM_Map placed 39 such names in 128 places: the platform under two siege ladders at Dol
Amroth, the torches of the Dwarf town, the statues of a tavern (#1699). Some files never came with the
scene, and some went to Prefabs_Unused before a newer scene used them (#359).

A name counts as defined when a top-level <game_entity> of <module>/Prefabs/*.xml has it, in one of the
modules that TAOM and TAOM_Map need (LOADED below). Prefabs_Unused does not count, nor do modules that a
player can leave out (StoryMode) or must not load (NavalDLC). Names are compared letter for letter; whether
the engine ignores the case is not verified. Not judged: whether the meshes of a prefab exist
(check_prefab_meshes.py), a prefab named inside another prefab's file (TAOM_Map had none on 2026-12-02),
and the prefabs that C# code places by name.

Usage:
    python tools/check_scene_prefabs.py                       every scene of the live TAOM_Map
    python tools/check_scene_prefabs.py <scene.xscene> [...]  these scenes only
    python tools/check_scene_prefabs.py --modules E:/LOTRAOM_Releases/<channel>/Modules --modules "<game>/Modules"
A module, and the scenes when neither a file nor --scenes is given, come from the first --modules folder that
holds them, so a channel is judged on its own prefabs. A --modules folder with no module is an error.

Read-only. Exit 0: every name is defined; 1: a name is missing; 2: a file or folder could not be read, so
not everything was judged; 3: crash. Never read 2 or 3 as a pass.
"""
from __future__ import annotations

import argparse
import sys
import traceback
import xml.etree.ElementTree as ET
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from _gamedir import DEFAULT_GAME_ROOT, game_modules  # noqa: E402
from check_siege_wall_scripts import _scene_files  # noqa: E402

REQUIRED = ("Native", "TAOM_Map")
LOADED = (*REQUIRED, "SandBox", "SandBoxCore", "CustomBattle", "LOTRLOME_Armory", "TAOM")


def _root(path: Path, tag: str):
    root = ET.parse(path).getroot()
    if root.tag != tag:
        raise ValueError(f"expected a <{tag}> root, found <{root.tag}>")
    return root


def _home(roots: list, module: str):
    return next((root / module for root in roots if (root / module).is_dir()), None)


def defined_names(roots: list, extra: list) -> tuple:
    """(every prefab name that LOADED and the extra modules define, problems met while reading them)."""
    names = set()
    problems = [f"no module of TAOM in {root}" for root in roots if not any((root / module).is_dir() for module in LOADED)]
    for module in (*LOADED, *extra):
        folder = _home(roots, module)
        files = sorted(folder.glob("Prefabs/*.xml")) if folder else []
        if not files and module in (*REQUIRED, *extra):
            problems.append(f"no prefab file under {module}")
        for path in files:
            try:
                names.update(node.get("name") for node in _root(path, "prefabs").findall("game_entity"))
            except (ET.ParseError, OSError, ValueError) as exc:
                problems.append(f"cannot read {module}/Prefabs/{path.name}: {exc}")
    return names, problems


def missing_prefabs(root, names: set) -> tuple:
    """(number of prefab placements, {missing name: [position of each placement]})."""
    placed, missing = 0, {}
    for node in root.iter("game_entity"):
        prefab = node.get("prefab")
        if not prefab:
            continue
        placed += 1
        if prefab not in names:
            transform = node.find("transform")
            missing.setdefault(prefab, []).append((None if transform is None else transform.get("position")) or "no position")
    return placed, missing


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("files", nargs="*", type=Path, help="scene.xscene files to judge, in place of the default folder")
    ap.add_argument("--scenes", type=Path, action="append", help="a SceneObj folder; repeat for more (default: that of TAOM_Map)")
    ap.add_argument("--modules", type=Path, action="append", help="a Modules folder; repeat for more, the first that holds a module wins")
    ap.add_argument("--with", dest="extra", action="append", default=[], metavar="MODULE", help="also count the prefabs of this module")
    args = ap.parse_args(argv)

    roots = args.modules or [game_modules(DEFAULT_GAME_ROOT)]
    names, problems = defined_names(roots, args.extra)
    if problems:
        for problem in problems:
            print(f"ERROR: {problem}", file=sys.stderr)
        return 2
    if not args.files and not args.scenes:
        args.scenes = [_home(roots, "TAOM_Map") / "SceneObj"]
    scenes, unjudged = _scene_files(args)
    read = placed = dead = 0
    lost = set()
    for path in scenes:
        scene = path.resolve().parent.name
        try:
            root = _root(path, "scene")
        except (ET.ParseError, OSError, ValueError) as exc:
            print(f"ERROR: cannot read {scene}: {exc}", file=sys.stderr)
            unjudged += 1
            continue
        count, missing = missing_prefabs(root, names)
        read, placed, dead = read + 1, placed + count, dead + sum(map(len, missing.values()))
        lost |= missing.keys()
        for prefab, places in sorted(missing.items()):
            print(f"{scene}: no module defines prefab '{prefab}' ({len(places)} placement(s), first at {places[0]})")
    counts = f"{read} scene(s), {placed} placement(s), {len(lost)} missing prefab name(s) in {dead} placement(s)" + (": " + ", ".join(sorted(lost)) if lost else "")
    if unjudged:
        print(f"No verdict: {unjudged} folder(s) or scene file(s) could not be read; {counts}", file=sys.stderr)
        return 2
    print(f"{'FAIL' if lost else 'PASS'}: {counts}")
    return 1 if lost else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except SystemExit:
        raise
    except Exception:  # noqa: BLE001 - a crash must not read as a verdict
        traceback.print_exc()
        sys.exit(3)
