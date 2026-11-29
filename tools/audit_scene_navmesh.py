#!/usr/bin/env python3
"""What does each scene's navmesh look like without opening the Modding Kit?

Two reports per scene, both read from the files alone:

  1. ISLANDS. A navmesh island is a group of faces that shares no edge with the rest. Agents cannot
     path between islands, so a small island on open ground is a spot where an agent that lands on it
     (a spawn, a knock-back, a mount) stands still or is teleported. Every island under `--small`
     faces is listed with its face count, area, centre and face groups. The largest island is the
     scene's main mesh and is never listed.

  2. SCRIPT IDS. Scene scripts hold navmesh face group ids in variables (`OnWallNavMeshId` on a
     siege ladder, `NavigationMeshIdToDisableOnOpen` on a gate, the `..NavmeshID` set of a wall
     segment) and switch those face groups on and off during a mission. A small island whose groups
     a script names is usually meant (a wall top that a ladder reaches); one that no script names is
     the candidate to look at. An id a script names that NO face carries is listed too: the script
     would switch nothing. A `NavMeshPrefabName` on the same entity can bring its faces in at run
     time, so that line is a pointer for review, not a fault.

Islands are counted with every face group walkable. What a mission's start state disables is not
modelled, and what the engine does with a script id that has no face is not verified. This is an
audit: it never fails on what it finds. Read-only.

The idea of listing navmesh islands comes from Urien586/bannerlord-scene-viewer (MIT, #1643); the
reader is tools/scene_bin.py and the script cross-check is TAOM's.

Usage:
    python tools/audit_scene_navmesh.py                       # TAOM and TAOM_Map under the install
    python tools/audit_scene_navmesh.py --modules TAOM_Map Native --summary
    python tools/audit_scene_navmesh.py --scenes E:/LOTRAOM_Releases/<channel>/Modules/TAOM_Map/SceneObj
    python tools/audit_scene_navmesh.py <scene folder or navmesh.bin> [...] [--small 50]

Exit code: 0 every navmesh found was read, 2 NOT RUN in part or in full (no install, no scene with a
navmesh, a path that does not exist, or a file that does not parse; each prints an `ERROR:` line and
the other scenes are still read), 3 the tool crashed. Never read 2 or 3 as a clean audit.
"""
from __future__ import annotations

import argparse
import re
import sys
import traceback
from dataclasses import dataclass, field
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import scene_bin as sb  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402

DEFAULT_MODULES = ("TAOM", "TAOM_Map")
DEFAULT_SMALL = 50   # TAOM_Map 2026-11-28: of 455 secondary islands 423 are under 50 faces, the rest 60 or more
NAVMESH_NAME = re.compile(r"nav(?:igation)?mesh", re.IGNORECASE)
NAVMESH_VARIABLE = re.compile(rb'<variable name="([^"]*nav(?:igation)?mesh[^"]*)" value="(-?\d+)"', re.IGNORECASE)


@dataclass
class SceneReport:
    name: str
    faces: int
    islands: list[sb.Island]
    small: list[sb.Island]
    small_unscripted: list[sb.Island]
    ids_without_faces: dict[int, set[str]]
    scripts_read: bool
    scripted: dict[int, set[str]] = field(default_factory=dict)


def scripted_ids(xscene: bytes) -> dict[int, set[str]]:
    """Face group id -> the script variable names that hold it. Only positive ids: -1 and 0 mean unset."""
    out: dict[int, set[str]] = {}
    for name, value in NAVMESH_VARIABLE.findall(xscene):
        if int(value) > 0:
            out.setdefault(int(value), set()).add(name.decode("utf-8", "replace"))
    return out


def audit_scene(scene_dir: Path, small: int = DEFAULT_SMALL) -> SceneReport:
    scene_dir = Path(scene_dir)
    nav = sb.read_navmesh((scene_dir / "navmesh.bin").read_bytes())
    islands = sb.navmesh_islands(nav)
    xscene = scene_dir / "scene.xscene"
    scripted = scripted_ids(xscene.read_bytes()) if xscene.is_file() else {}
    present = {f.group for f in nav.faces}
    little = [i for i in islands[1:] if len(i.faces) < small]
    return SceneReport(scene_dir.name, len(nav.faces), islands, little,
                       [i for i in little if not set(i.groups) & set(scripted)],
                       {k: v for k, v in sorted(scripted.items()) if k not in present},
                       xscene.is_file(), scripted)


def _plural(n: int, word: str) -> str:
    return f"{n} {word}" + ("" if n == 1 else "s")


def format_report(r: SceneReport, small: int, summary: bool) -> list[str]:
    lines = [f"{r.name}: {_plural(r.faces, 'face')}, {_plural(len(r.islands), 'island')}, "
             f"{len(r.small)} under {small} faces ({len(r.small_unscripted)} with no scripted group)"
             + ("" if r.scripts_read else " [no scene.xscene: script ids not read]")]
    if not summary:
        for island in r.small:
            groups = ", ".join(f"group {g}" + (f" x{n}" if n > 1 else "") + (" (scripted)" if g in r.scripted else "")
                               for g, n in sorted(island.groups.items()))
            x, y, z = island.centre
            lines.append(f"  island: {_plural(len(island.faces), 'face')}, {island.area:.1f} m2, "
                         f"centre ({x:.1f}, {y:.1f}, {z:.1f}), {groups}")
    if r.ids_without_faces:
        lines.append("  script ids no face carries: "
                     + "; ".join(f"{i} ({', '.join(sorted(names))})" for i, names in r.ids_without_faces.items()))
    return lines


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("paths", nargs="*", help="scene folders or navmesh.bin files (default: the modules' scenes)")
    ap.add_argument("--modules", nargs="+", default=list(DEFAULT_MODULES))
    ap.add_argument("--scenes", help="a SceneObj folder to walk instead of the install's modules")
    ap.add_argument("--game-dir", default=None, help="install root (default: BANNERLORD_GAME_DIR)")
    ap.add_argument("--small", type=int, default=DEFAULT_SMALL, help=f"list islands under this many faces (default {DEFAULT_SMALL})")
    ap.add_argument("--summary", action="store_true", help="one line per scene, no island lines")
    args = ap.parse_args(argv)

    try:
        errors = 0
        if args.paths:
            scenes = []
            for raw in args.paths:
                p = Path(raw)
                p = p.parent if p.name.lower() == "navmesh.bin" else p
                if not (p / "navmesh.bin").is_file():
                    print(f"ERROR: no navmesh.bin at {raw}", file=sys.stderr)
                    errors += 1
                else:
                    scenes.append(p)
        else:
            if args.scenes:
                roots = [Path(args.scenes)]
            else:
                game = Path(args.game_dir) if args.game_dir else Path(game_dir(DEFAULT_GAME_ROOT))
                roots = [game / "Modules" / m / "SceneObj" for m in args.modules]
            scenes = sorted(p.parent for root in roots for p in root.glob("*/navmesh.bin"))
            if not scenes:
                print("ERROR: no scene with a navmesh.bin under " + ", ".join(str(r) for r in roots), file=sys.stderr)
                return 2

        totals = [0, 0, 0]
        for scene in scenes:
            try:
                report = audit_scene(scene, args.small)
            except (sb.SceneBinError, OSError) as exc:
                print(f"ERROR: {scene.name}: {exc}", file=sys.stderr)
                errors += 1
                continue
            print("\n".join(format_report(report, args.small, args.summary)))
            totals[0] += 1
            totals[1] += len(report.small_unscripted)
            totals[2] += len(report.ids_without_faces)
        print(f"\n{_plural(totals[0], 'scene')} read, {totals[1]} small island(s) with no scripted group, "
              f"{totals[2]} script id(s) no face carries" + (f", {errors} NOT READ" if errors else ""))
        return 2 if errors else 0
    except Exception:
        traceback.print_exc()
        return 3


if __name__ == "__main__":
    sys.exit(main())
