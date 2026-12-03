#!/usr/bin/env python3
"""Can soldiers enter each siege tower at its final place? Read-only audit of the live scenes (#1687).

A tower carries its own navmesh. Its entry ramp is joined to the scene's navmesh only where a corner of the
ramp's outer edge stands less than 2 m below and less than 1 m above a face of the scene (TaleWorlds.Native.dll
v1.5.7, the attachment update at RVA 0x4111A0). When no corner does, no man can enter: they gather at the foot
of the tower, and its lane never opens (Helm's Deep, the left tower, run of 2026-12-02).

The tower's final pose is computed as the engine does (SiegeWeaponMovementComponent.cs:234-240, :491-549): the
last point of the path named by PathEntityName, blended by the point's colour x with the plane through the ground
under its four wheels. Colour x = 1 means ground only, 0 means the path's own height and angle.

An audit, not a gate: the ground is read from terrain.bin, and a mesh (a causeway, a paved street) is not seen. Where
the path ends more than 1 m above the terrain and the tower joins only from the path's height, the verdict is MESH?:
the tower works if a mesh with a body carries it there, and not if that mesh is gone. A tower that joins from the terrain reads
joins, also where a mesh would lift it out of reach. Of 444 towers in SandBoxCore 18
read MESH? and 4 NO JOIN (2026-12-02). Read each NO JOIN and MESH? as a place to look at, and do not edit a scene on
it alone. Only top-level spawners are read, and every siege face counts as open. A tower on several wall levels must
join on each of them.

Usage:
    python tools/audit_siege_tower_ramps.py                     every siege scene of the live TAOM_Map
    python tools/audit_siege_tower_ramps.py <scene folder> ...  these scenes only
    python tools/audit_siege_tower_ramps.py --scenes <SceneObj>  every scene of another folder, such as a release channel
    --all prints every tower, not only those that do not join.

Exit 0: every tower of a siege scene was computed; 2: something could not be read or computed (ERROR: lines), or no
tower was computed at all; 3: crash. A scene with towers and no `siege` level is named as SKIPPED.
"""
from __future__ import annotations

import argparse
import math
import re
import sys
import traceback
import xml.etree.ElementTree as ET
from collections import Counter
from dataclasses import dataclass
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import scene_bin  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_modules  # noqa: E402

AXLE = 2.45                  # SiegeWeaponMovementComponent.AxleLength
MESH_LIFT = 1.0              # a path that ends higher over the terrain than this is taken to end on a mesh
BELOW, ABOVE = -2.0, 1.0     # the native limits on ramp corner height minus face height
ENTRY_GROUP = 2              # the prefab face group that the engine attaches with isConnected: true
PREFABS = "Native/Prefabs/props_siege_siegetowers.xml"


@dataclass(frozen=True)
class Tower:
    wheels: tuple            # (forward, up) of each ground probe in the tower's frame, before the axle
    corners: tuple           # the ends of the joined edge of each entry face


def _add(a, b, k=1.0):
    return tuple(x + k * y for x, y in zip(a, b))


def _dot(a, b):
    return sum(x * y for x, y in zip(a, b))


def _cross(a, b):
    return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def _unit(a):
    length = math.sqrt(_dot(a, a))
    if length < 1e-9:
        raise ValueError("a direction of no length")
    return tuple(x / length for x in a)


def entry_corners(mesh) -> tuple:
    """Both ends of the edge that the engine joins to the scene, for each entry face (RVA 0x40FC20): the side opposite the
    shared one of a quad with one shared side, else the longest open side."""
    uses = Counter(frozenset(pair) for face in mesh.faces for pair in _sides(face.vertices))
    corners = []
    for face in mesh.faces:
        if face.group != ENTRY_GROUP:
            continue
        sides = _sides(face.vertices)
        shared = [i for i, pair in enumerate(sides) if uses[frozenset(pair)] == 2]
        open_sides = [pair for pair in sides if uses[frozenset(pair)] == 1]
        if len(sides) == 4 and len(shared) == 1:
            open_sides = [sides[(shared[0] + 2) % 4]]
        if open_sides:
            a, b = max(open_sides, key=lambda pair: math.dist(mesh.vertices[pair[0]], mesh.vertices[pair[1]]))
            corners += [tuple(mesh.vertices[a]), tuple(mesh.vertices[b])]
    return tuple(corners)


def _sides(vertices):
    return [(v, vertices[(i + 1) % len(vertices)]) for i, v in enumerate(vertices)]


def read_towers(modules: Path) -> dict:
    """Tower prefab name -> Tower, for each vanilla siege tower with wheels and a navmesh prefab."""
    towers = {}
    for node in ET.parse(modules / PREFABS).getroot().findall("game_entity"):
        script = node.find("./scripts/script[@name='SiegeTower']")
        if script is None:
            continue
        values = {v.get("name"): v.get("value") for v in script.iter("variable")}
        wheels = []
        for child in node.iter("game_entity"):
            if any(t.get("name") == "wheel" for t in child.findall("tags/tag")):
                transform = child.find("transform")
                _, forward, up = _floats(None if transform is None else transform.get("position"), 3)
                wheels.append((forward, up + float(values.get("WheelDiameter") or 1.3) / 2 + 0.5))
        path = modules / "Native/NavMeshPrefabs" / f"{values.get('NavMeshPrefabName')}.bin"
        if wheels and path.is_file():
            towers[node.get("name")] = Tower(tuple(wheels), entry_corners(scene_bin.read_navmesh_prefab(path.read_bytes())))
    return towers


def _floats(text, count):
    values = tuple(float(x) for x in (text or "").split(","))
    if len(values) != count or not all(map(math.isfinite, values)):
        raise ValueError(f"expected {count} finite numbers: {text!r}")
    return values


def path_frame(position, quaternion):
    """(origin, side, forward, up) of the last path point, turned half round as PathTracker does."""
    x, y, z, w = _unit(quaternion)
    side = (1 - 2 * (y * y + z * z), 2 * (x * y + z * w), 2 * (x * z - y * w))
    forward = (2 * (x * y - z * w), 1 - 2 * (x * x + z * z), 2 * (y * z + x * w))
    up = (2 * (x * z + y * w), 2 * (y * z - x * w), 1 - 2 * (x * x + y * y))
    return position, _add((0, 0, 0), side, -1), _add((0, 0, 0), forward, -1), up


def ground_frame(frame, wheels, height_at):
    """The frame on the plane through the ground under the wheels, or None when the ground is not known there."""
    origin, side, forward, up = frame
    points = []
    for along, high in wheels:
        for out in (AXLE, -AXLE):
            p = _add(_add(_add(origin, forward, along), side, out), up, high)
            z = height_at(p[0], p[1])
            if z is None:
                return None
            points.append((p[0], p[1], float(z)))
    centre = tuple(sum(p[i] for p in points) / len(points) for i in range(3))
    rel = [_add(p, centre, -1) for p in points]
    xx, xy, yy = (sum(p[i] * p[j] for p in rel) for i, j in ((0, 0), (0, 1), (1, 1)))
    xz, yz = (sum(p[i] * p[2] for p in rel) for i in (0, 1))
    det = xx * yy - xy * xy
    if abs(det) < 1e-9:
        raise ValueError("the wheels stand in one line")
    new_up = _unit(((yz * xy - xz * yy) / det, (xy * xz - xx * yz) / det, 1.0))
    new_forward = _unit(_add(forward, new_up, -_dot(forward, new_up)))
    return centre, _unit(_cross(new_forward, new_up)), new_forward, new_up


def blend(path, ground, share):
    """MatrixFrame.Lerp between the path's frame and the ground's, by the point's colour x."""
    origin, _, forward, up = (_add(a, _add(b, a, -1), share) for a, b in zip(path, ground))
    forward = _unit(forward)
    side = _unit(_cross(forward, up))
    return origin, side, forward, _cross(side, forward)


def _inside(p, poly):
    hit = False
    for (x1, y1, _), (x2, y2, _) in zip(poly, poly[1:] + poly[:1]):
        if (y1 > p[1]) != (y2 > p[1]) and p[0] < (x2 - x1) * (p[1] - y1) / (y2 - y1) + x1:
            hit = not hit
    return hit


def _height(p, poly):
    a = poly[0]
    if len(poly) == 4 and (poly[2][0] - a[0]) * (p[1] - a[1]) - (poly[2][1] - a[1]) * (p[0] - a[0]) >= 0:
        poly = [a, poly[2], poly[3]]   # the engine splits a quad along 0-2 (RVA 0x3FCEC0)
    for b, c in zip(poly[1:], poly[2:]):
        det = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(det) > 1e-6:
            u = ((p[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (p[1] - a[1])) / det
            v = ((b[0] - a[0]) * (p[1] - a[1]) - (p[0] - a[0]) * (b[1] - a[1])) / det
            return a[2] + u * (b[2] - a[2]) + v * (c[2] - a[2])
    return None


def corner_gaps(frame, corners, polys):
    """Per corner: its height minus that of a scene face over or under it, one in the join range first, else the nearest; None with no face."""
    origin, side, forward, up = frame
    gaps = []
    for x, y, z in corners:
        p = _add(_add(_add(origin, side, x), forward, y), up, z)
        heights = [h for poly in polys if _inside(p, poly) and (h := _height(p, poly)) is not None]
        gaps.append(min((p[2] - h for h in heights), key=lambda gap: (not BELOW < gap < ABOVE, abs(gap)), default=None))
    return gaps


def joins(gaps) -> bool:
    return any(gap is not None and BELOW < gap < ABOVE for gap in gaps)


def scene_towers(folder: Path, towers: dict):
    """(spawner, side, gaps or None, problem, lift) for each siege tower of a scene; None when it has towers and no siege level.

    lift is the height of the path's end over the terrain where the tower joins only from that height, else None."""
    root = ET.parse(folder / "scene.xscene").getroot()
    levels = [level.get("name") for level in root.findall("./levels/level")]
    spawners = [e for e in root.findall("./entities/game_entity")
                if (e.get("prefab") or "").startswith("siege_tower_") and e.get("prefab").endswith("_spawner")]
    if not spawners:
        return []
    if "siege" not in levels:
        return None
    rows = []
    mesh = scene_bin.read_navmesh((folder / "navmesh.bin").read_bytes())
    ground = scene_bin.HeightField(scene_bin.read_terrain((folder / "terrain.bin").read_bytes()), scene_bin.terrain_info(folder))
    siege = 1 << levels.index("siege")
    faces = [(f.flags, [tuple(mesh.vertices[i]) for i in f.vertices]) for f in mesh.faces if f.flags & siege]
    paths = {p.get("name"): list(p.iter("point")) for p in root.iter("path")}
    for spawner in spawners:
        prefab = spawner.get("prefab")
        own = {level.get("name") for level in spawner.findall("levels/level")}
        if own and "siege" not in own:
            continue
        values = {v.get("name"): v.get("value") for v in spawner.findall("./scripts/script[@name='SiegeTowerSpawner']/variables/variable")}
        side = values.get("SideTag") or "?"
        tower, points = towers.get(prefab[:-len("_spawner")]), paths.get(values.get("PathEntityName"))
        if tower is None or not tower.corners or not points:
            rows.append((prefab, side, None, "no known tower prefab" if tower is None else "no path" if not points else "no entry face", None))
            continue
        try:
            last = points[-1]
            path = path_frame(_floats(last.get("position"), 3), _floats(last.get("rotation") or "0, 0, 0, 1", 4))
            share = min(1.0, max(0.0, _floats((last.get("color") or "1").split(",")[0], 1)[0]))
            frame, lift = path, 0.0
            if share > 0:
                on_ground = ground_frame(path, tower.wheels, ground.at)
                if on_ground is None:
                    raise ValueError("no terrain under the wheels")
                frame, lift = blend(path, on_ground, share), path[0][2] - on_ground[0][2]
        except ValueError as exc:
            rows.append((prefab, side, None, str(exc), None))
            continue
        walls = [1 << levels.index(name) for name in sorted(own) if re.fullmatch(r"level_\d", name) and name in levels]
        floors = [[poly for flags, poly in faces if flags & wall] for wall in walls or [siege]]
        gaps, on_mesh = (min((corner_gaps(at, tower.corners, floor) for floor in floors), key=joins) for at in (frame, path))
        if lift > MESH_LIFT and not joins(gaps) and joins(on_mesh):
            rows.append((prefab, side, on_mesh, None, lift))
        else:
            rows.append((prefab, side, gaps, None, None))
    return rows


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("folders", nargs="*", type=Path, help="scene folders (default: every scene of TAOM_Map)")
    ap.add_argument("--scenes", type=Path, help="a SceneObj folder in place of TAOM_Map's")
    ap.add_argument("--modules", type=Path, default=game_modules(DEFAULT_GAME_ROOT), help="the game's Modules folder")
    ap.add_argument("--all", action="store_true", help="print every tower")
    args = ap.parse_args(argv)
    problems = count = apart = lifted = skipped = 0
    try:
        towers = read_towers(args.modules)
    except (OSError, ET.ParseError, ValueError, scene_bin.SceneBinError) as exc:
        print(f"ERROR: cannot read the vanilla towers: {exc}", file=sys.stderr)
        return 2
    folders = args.folders or sorted(p.parent for p in (args.scenes or args.modules / "TAOM_Map/SceneObj").glob("*/scene.xscene"))
    if not folders:
        print("ERROR: no scene found", file=sys.stderr)
        return 2
    for folder in folders:
        name = folder.resolve().name
        try:
            rows = scene_towers(folder, towers)
        except (OSError, ET.ParseError, ValueError, scene_bin.SceneBinError) as exc:
            print(f"ERROR: {name}: {exc}", file=sys.stderr)
            problems += 1
            continue
        if rows is None:
            print(f"SKIPPED {name}: it has siege towers and no siege level")
            skipped += 1
            continue
        for prefab, side, gaps, problem, lift in rows:
            if problem:
                print(f"ERROR: {name}: {prefab} {side}: {problem}", file=sys.stderr)
                problems += 1
                continue
            count += 1
            apart += not joins(gaps)
            lifted += lift is not None
            verdict = "MESH?  " if lift is not None else "joins  " if joins(gaps) else "NO JOIN"
            if args.all or verdict != "joins  ":
                text = ", ".join("no face" if g is None else f"{g:+.2f} m" for g in gaps)
                note = "" if lift is None else f" if a mesh carries it: the path ends {lift:.2f} m above the terrain"
                print(f"{verdict} {name}: {prefab} {side}: ramp corners {text}{note}")
    print(f"{count} tower(s) computed, {apart} without a join, {lifted} that need a mesh under them, {problems} problem(s), "
          f"{skipped} scene(s) skipped.")
    return 2 if problems or not count else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except SystemExit:
        raise
    except Exception:  # noqa: BLE001 - a crash must not read as a result
        traceback.print_exc()
        sys.exit(3)
