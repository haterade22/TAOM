#!/usr/bin/env python3
"""What can attackers reach in a siege scene while every door is shut, every wall stands and every ladder is down? Read-only audit (#1705).

The answer must be: nothing of the inside. The tool starts at the first path point of each siege tower and ram, walks over the faces of the
siege level, and leaves out the faces that such a scene switches off: those under the doors of gates (NavigationMeshId), those of ladders
(OnWallNavMeshId) and the way over the rubble of breachable walls (the `_overDebris` ids). A face counts as inside when its id ends in 1, as in the
engine.

Three numbers per scene:
  reachable     inside ground that an attacker can walk to. More than the foot of the rubble (up to 177 m2 in our scenes, up to 145 m2 in
                vanilla castles, 2026-12-03) is an open way in: a gate whose id is on no face, a back door, a ladder face with the id 0.
  places        archer places of the defenders (`StrategicArea` with the side Defender) that lie on a face with an outside id. A man who stands on such
                a face gets no place and no machine. Vanilla has none in the castles tried.
  outside ids   ground of the largest part that attackers cannot reach, with an id that does not end in 1. Defenders there get no archer place and no machine.

Only top-level archer places are counted. An audit, not a gate. A scene can be open by design (Osgiliath, the outer yard of Serelond). Read in scenes with upgrade levels of their own, such as
vanilla castles, all levels count at once. A navmesh that a siege tower carries is not modelled.

Usage:
    python tools/audit_siege_reach.py                     every siege scene of the live TAOM_Map
    python tools/audit_siege_reach.py <scene folder> ...  these scenes only, and every place where the way goes in
    --scenes <SceneObj>                                   every scene of another folder
Exit 0: at least one scene was computed; 2: something could not be read, or there was nothing to compute; 3: crash.
"""
from __future__ import annotations

import argparse
import math
import sys
import traceback
import xml.etree.ElementTree as ET
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import scene_bin  # noqa: E402
from audit_siege_tower_ramps import _height, _inside  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_modules  # noqa: E402

LADDER, GATE, WALL = "SiegeLadderSpawner", "CastleGate", "WallSegment"
ENGINES = ("SiegeTowerSpawner", "BatteringRamSpawner")
PLAIN = {"", "-1", "0", "1", "2"}   # ids of ordinary ground, which no script switches


@dataclass
class Reach:
    inside: float        # m2 of siege faces whose id ends in 1
    reachable: float     # of them, what an attacker can walk to
    outside_ids: float   # m2 of the largest closed part whose id does not end in 1
    closed: float        # m2 of that part
    places: int          # the defenders' archer places that lie on a face
    places_outside: int  # of them, on a face whose id does not end in 1
    ways: list           # (outer face, inner face, x, y, z) where the way goes from an outside to an inside id


def load_prefabs(modules: Path) -> dict:
    prefabs = {}
    for module in ("Native", "SandBoxCore", "SandBox", "TAOM_Map"):
        for path in sorted((modules / module / "Prefabs").glob("*.xml")):
            for node in ET.parse(path).getroot().findall("game_entity"):
                prefabs.setdefault((node.get("name") or "").casefold(), node)
    if not prefabs:
        raise OSError(f"no prefab file under {modules}")
    return prefabs


def script_values(node, kind, prefabs, depth=0):
    """The values of an entity's script, over those of its prefab; None when neither has the script."""
    base = prefabs.get(node.get("prefab").casefold()) if node.get("prefab") and depth < 8 else None
    values = script_values(base, kind, prefabs, depth + 1) if base is not None else None
    for script in node.findall(f"./scripts/script[@name='{kind}']"):
        values = {**(values or {}), **{v.get("name"): v.get("value") or "" for v in script.findall("./variables/variable")}}
    return values


def switched_off(root, prefabs) -> tuple:
    """(ids of the faces that are off while the castle is whole, first path point of each siege engine)."""
    off, starts = set(), []
    paths = {p.get("name"): p.find(".//point") for p in root.iter("path")}
    for node in root.iter("game_entity"):
        gate, ladder, wall = (script_values(node, kind, prefabs) for kind in (GATE, LADDER, WALL))
        if gate is not None:
            off.add(gate.get("NavigationMeshId", "1000"))
        if ladder is not None:
            off.add(ladder.get("OnWallNavMeshId", ""))
        if wall is not None:
            off |= {v for k, v in wall.items() if k.startswith("_overDebris")}
        for kind in ENGINES:
            engine = script_values(node, kind, prefabs)
            point = paths.get(engine.get("PathEntityName")) if engine is not None else None
            if point is not None:
                starts.append(tuple(float(x) for x in (point.get("position") or "").split(",")))
    return off - PLAIN, starts


def compute(root, mesh, prefabs) -> Reach | None:
    """None when the scene has no siege level or no siege engine with a path."""
    siege = scene_bin.level_masks(root).get("siege")
    off, starts = switched_off(root, prefabs)
    if not siege or not starts:
        return None
    live = [i for i, f in enumerate(mesh.faces) if f.flags & siege and str(f.group) not in off]
    centre, area, edges = {}, {}, defaultdict(list)
    for i in live:
        points = [mesh.vertices[v] for v in mesh.faces[i].vertices]
        centre[i] = tuple(sum(p[k] for p in points) / len(points) for k in range(3))
        area[i] = abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(points, points[1:] + points[:1]))) / 2
        for e in mesh.faces[i].edges:
            edges[e].append(i)

    def walk(todo, open_faces):
        seen = set(todo)
        todo = list(todo)
        while todo:
            for e in mesh.faces[todo.pop()].edges:
                for j in edges[e]:
                    if j in open_faces and j not in seen:
                        seen.add(j)
                        todo.append(j)
        return seen

    everything = set(live)
    seen = walk({min(live, key=lambda i: math.dist(centre[i], s)) for s in starts}, everything) if live else set()
    rest, parts = everything - seen, []
    while rest:
        parts.append(walk([next(iter(rest))], rest))
        rest -= parts[-1]
    main = max(parts, key=lambda part: sum(area[i] for i in part), default=set())
    inside = [i for i in live if mesh.faces[i].group % 10 == 1]
    ways = sorted({(i, j, *(round(x) for x in centre[j])) for j in inside if j in seen for e in mesh.faces[j].edges for i in edges[e] if mesh.faces[i].group % 10 != 1})
    grid = defaultdict(list)
    for i in live:
        points = [mesh.vertices[v] for v in mesh.faces[i].vertices]
        for x in range(math.floor(min(p[0] for p in points) / 8), math.floor(max(p[0] for p in points) / 8) + 1):
            for y in range(math.floor(min(p[1] for p in points) / 8), math.floor(max(p[1] for p in points) / 8) + 1):
                grid[x, y].append((i, points))
    places = outside = 0
    for node in root.findall("./entities/game_entity"):
        values, transform = script_values(node, "StrategicArea", prefabs), node.find("transform")
        if values is None or values.get("_side") != "Defender" or transform is None or not transform.get("position"):
            continue
        at = tuple(float(x) for x in transform.get("position").split(","))
        under = [(abs(h - at[2]), i) for i, points in grid[math.floor(at[0] / 8), math.floor(at[1] / 8)]
                 if _inside(at, points) and (h := _height(at, points)) is not None and abs(h - at[2]) < 2]
        if under:
            places += 1
            outside += mesh.faces[min(under)[1]].group % 10 != 1
    total = lambda faces: sum(area[i] for i in faces)  # noqa: E731
    return Reach(total(inside), total(i for i in inside if i in seen), total(i for i in main if mesh.faces[i].group % 10 != 1), total(main), places, outside, ways)


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("folders", nargs="*", type=Path)
    ap.add_argument("--scenes", type=Path, help="a SceneObj folder in place of the live TAOM_Map's")
    ap.add_argument("--modules", type=Path, default=game_modules(DEFAULT_GAME_ROOT), help="the game's Modules folder")
    args = ap.parse_args(argv)
    try:
        prefabs = load_prefabs(args.modules)
    except (OSError, ET.ParseError) as exc:
        print(f"ERROR: cannot read the prefabs: {exc}", file=sys.stderr)
        return 2
    folders = args.folders or sorted(p.parent for p in (args.scenes or args.modules / "TAOM_Map/SceneObj").glob("*/scene.xscene"))
    computed = problems = 0
    for folder in folders:
        name = folder.resolve().name
        try:
            if not args.folders and not (folder / "navmesh.bin").is_file():
                continue
            root = ET.parse(folder / "scene.xscene").getroot()
            reach = compute(root, scene_bin.read_navmesh((folder / "navmesh.bin").read_bytes()), prefabs)
        except (OSError, ET.ParseError, ValueError, scene_bin.SceneBinError) as exc:
            print(f"ERROR: {name}: {exc}", file=sys.stderr)
            problems += 1
            continue
        if reach is None:
            if args.folders:
                print(f"{name}: no siege level, or no siege engine with a path")
            continue
        computed += 1
        print(f"{name}: inside {reach.inside:.0f} m2, reachable {reach.reachable:.0f} m2; closed part {reach.closed:.0f} m2, outside ids {reach.outside_ids:.0f} m2; "
              f"{reach.places_outside} of {reach.places} archer places outside")
        if args.folders:
            for i, j, x, y, z in reach.ways:
                print(f"    way in: face {i} to {j} at {x}, {y}, {z}")
    print(f"{computed} scene(s) computed, {problems} problem(s).")
    return 2 if problems or not computed else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except SystemExit:
        raise
    except Exception:  # noqa: BLE001 - a crash must not read as a result
        traceback.print_exc()
        sys.exit(3)
