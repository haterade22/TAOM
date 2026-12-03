#!/usr/bin/env python3
"""Give the walls and gates of the siege scenes the navmesh ids that the engine expects (#1705).

The engine counts a man as inside the castle when the group id of his navmesh face ends in 1 (`id % 10 == 1`, 15 places in
v1.5.7). A defender on another face gets no archer place, no machine and no slot at the inner gate, and an attacker on an inside face
cannot panic. The scripts of walls and gates also switch faces on and off by id, so an id that no face has does nothing.
docs/reference/engine/castle-gates.md holds the engine lines.

Rules, worked out from each scene:
  TOP    the walkway on a breachable wall has an id that does not end in 1: it becomes 251 (left, middle) or 351 (right), the usual
         ids of vanilla, on the faces and in the wall's scripts. In vanilla every such id ends in 1.
  SPLIT  the left and the right wall name the same ids, so the state of one wall switches the faces of the other. The faces go to the
         nearer wall: ids 3xx become 2xx for the left wall, and the one id 100 becomes 200 for the right wall.
RECIPES below holds the scenes that needed a look at their own faces: a gate whose doors have no face of their own, a script that names the
wrong id, an outer yard that counts as outside, and the breaches of Edoras. Each names the old value of everything it changes, so it refuses a
scene that has changed since. A recipe is done, and does nothing, when its scripts have the new values and each of its new ids is on a face.

A scene is REFUSED, and nothing in it is written, when the result is not certain. Both files of a scene are read back before they are
written: the navmesh may differ in the planned ids and in the levels of the planned faces only, and the scene file in the planned script values
and gate scripts only.

Usage:
    python tools/repaint_siege_navmesh.py                     dry run over the live TAOM_Map
    python tools/repaint_siege_navmesh.py <scene folder> ...  these scenes only
    --apply --backup <folder>                                 write; the old files of each changed scene go to the folder first
    --check                                                   a gate: exit 1 also when a scene is to be repaired
A scene can be named by its folder or by its scene.xscene or navmesh.bin. Exit 0: none was refused; 1: a scene was refused; 2: bad input, a
folder of scenes with none to judge, or the game or the Kit runs; 3: crash. A scene with walls or gates and no navmesh.bin gets a NOTE.
"""
from __future__ import annotations

import argparse
import dataclasses
import math
import os
import re
import shutil
import sys
import traceback
import xml.etree.ElementTree as ET
from collections import defaultdict
from dataclasses import dataclass, field
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import scene_bin  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_modules, game_or_kit_running  # noqa: E402

TOP = "_onSolidWallGenericNavmeshID"
TOP_ID = {"left": 251, "middle": 251, "right": 351}
MAX_REACH = 20.0   # metres from the wall's origin to the centre of a face on its top or in its breach
_ENTITY = re.compile(rb"<!--.*?-->|<game_entity\b[^>]*?/>|<game_entity\b[^>]*>|</game_entity>", re.S)
_SCRIPT = re.compile(rb'<script name="(\w+)">.*?</script>', re.S)
_VALUE = re.compile(rb'(<variable name="(\w+)" value=")(-?\d*)(")')

_EDORAS_WALL = {"_properGroundOutsideNavmeshID": "391", "_properGroundInsideNavmeshID": "331", "_underDebrisOutsideNavmeshID": "371",
                "_underDebrisInsideNavmeshID": "341", "_overDebrisOutsideNavmeshID": "381", "_overDebrisInsideNavmeshID": "391",
                "_underDebrisGenericNavmeshID": "361", "_overDebrisGenericNavmeshID": "328", TOP: "351"}


def _edoras_wall(over: str, top: str) -> dict:
    return {("WallSegment", k): (v, {"_overDebrisGenericNavmeshID": over, TOP: top}.get(k, "-1")) for k, v in _EDORAS_WALL.items()}


def _gate(own: str, on_open: str) -> bytes:
    return (f'<scripts><script name="CastleGate"><variables><variable name="NavigationMeshId" value="{own}"/>'
            f'<variable name="NavigationMeshIdToDisableOnOpen" value="{on_open}"/></variables></script>').encode()


# scene -> faces: [(old id, new id, face indexes)]; tops: (old id, [(x, y, reach, new id)]), the rest of that id becomes 1;
#          siege: (old id, new id) of every face that is in the siege level and not in the civilian one; drop: faces to take out of the siege level;
#          fill: (start face, old id, new id, ids that stop it): every siege face with the old id that joins the start without crossing a stop;
#          scripts: {position of the top-level entity: {(script, value name): (old, new)}};
#          gates: {position of a top-level gate that has no CastleGate script of its own: the script to put in}
RECIPES = {
    # The inner gate of 2026-12-02 (#1687) had no ids. One face lies under its doors.
    "wip_taom_gondor_town_calembel_forceatmo": {
        "faces": [(1, 521, (7968,))],
        "scripts": {"957.214, 938.798, 0.000": {("CastleGate", "NavigationMeshId"): ("-1", "521")}}},
    # Takes 1000 from its prefab, and no face had it.
    "wip_taom_gondor_castle_001": {"faces": [(1, 1000, (730, 735))]},
    "taom_dwarven_moria_e_forceatmo": {"faces": [(0, 1, (1891, 2501, 2502, 2503, 2504, 2505, 2506))]},
    # The top of the right wall had its id in the peace level only.
    "taom_gondor_town_pelargir_forceatmo": {
        "faces": [(1, 351, (1579, 5794, 8318, 14018, 14408, 31685, 31687, 31688, 31689, 31690, 32224, 32225, 32226)),
                  (2000, 351, (16836, 18179, 21933, 22394, 24918, 29985, 30618, 31008, 31366)), (0, 1, (32014, 32017, 32033, 32034, 32049))],
        "scripts": {"right": {("WallSegment", TOP): ("2000", "351")}}},
    # The four steep faces of the ladders had 0, so the way up was always open. The yard between the two gates, with the wall walk, had 0 too.
    "Lotraom_comprehend_generic_gondor_castle_001": {
        "faces": [(0, 333, (817,)), (0, 444, (830,)), (0, 555, (507,)), (0, 666, (501,))], "fill": (502, 0, 1, (333, 444, 555, 666, 533, 462))},
    "taom_gondor_castle_001_forceatmo": {
        "faces": [(1, 521, (3843,))],
        "scripts": {"527.124, 403.030, 229.170": {("CastleGate", "NavigationMeshId"): ("-1", "521")}}},
    # The inner gate takes 462 from its prefab, and no face had it. The breach ids lay on the ground before the gate and not at the walls.
    "taom_dwarven_moria_w_forceatmo": {"faces": [(1, 462, (1731,)), (100, 0, (438,)), (200, 0, (439,)), (0, 1, (539, 1182, 1183, 1184, 1185, 1186, 1187, 1188, 1189, 1190, 1191, 1192, 1193))]},
    # The faces under the doors have 301 and 401.
    "taom_isengard_town_orthanc_forceatmo": {
        "scripts": {"746.270, 1326.595, 0.000": {("CastleGate", "NavigationMeshId"): ("315", "301")},
                    "751.805, 1321.611, 0.000": {("CastleGate", "NavigationMeshId"): ("415", "401")}}},
    # Both gates took 462 from their prefab, and no face had it. The way over each breach is one strip of faces that joins the ground at
    # both ends, so it needs one id that is on when the wall is down. All other ground there is always on. The roads inside had 2. Face 2073 lies
    # in the back gatehouse, whose door is a closed prop: with the two gates shut, it was the only way in.
    "taom_rohan_edoras_town_forceatmo": {
        "faces": [
            (245, 521, (1842, 1843, 1844, 1845, 1852, 5390, 5391, 5392, 5393, 5400)), (0, 502, (1855, 1858, 1859, 1860, 1861)),
            (342, 261, (3504, 7052)), (361, 261, (3505, 3506, 3507, 7053, 7054, 7055)), (381, 261, (3508, 7056)),
            (391, 361, (956, 960, 4504, 4508)), (381, 361, (957, 4505)), (331, 361, (958, 4506)), (361, 361, (959, 4507)),
            (328, 0, (3502, 7050)), (341, 0, (1803, 3510, 3511, 3512, 5351, 7058, 7059, 7060)), (371, 0, (962, 963, 3503, 4510, 4511, 7051)),
            (328, 1, (961, 4509)), (341, 1, (964, 965, 2219, 2220, 2221, 2226, 4512, 4513, 5767, 5768, 5769, 5774)), (391, 1, (2225, 5773))],
        "tops": (351, [(491.6, 502.5, 15.0, 351), (672.8, 315.9, 15.0, 251)]), "siege": (2, 1), "drop": (2073,),
        "scripts": {"left": _edoras_wall("261", "251"), "right": _edoras_wall("361", "351")},
        "gates": {"625.543, 379.764, 2.680": _gate("521", "-1"), "632.296, 380.699, 2.680": _gate("502", "220")}},
}


class Refused(Exception):
    pass


@dataclass
class Wall:
    """A top-level wall: its place among the top-level entities, its side, its position and the ids its script names."""
    index: int
    side: str
    at: tuple
    ids: dict


@dataclass
class Plan:
    faces: dict = field(default_factory=dict)      # face index -> new id
    flags: dict = field(default_factory=dict)      # face index -> new level mask
    scripts: dict = field(default_factory=dict)    # top-level entity index -> {(script, value name, old): new}
    gates: dict = field(default_factory=dict)      # top-level entity index -> the CastleGate script to put in
    notes: list = field(default_factory=list)


def _values(script) -> dict:
    return {v.get("name") or "": v.get("value") or "" for v in script.findall("./variables/variable")}


def read_walls(root) -> tuple:
    """(walls with a side, {id: scripts that name it anywhere else})."""
    walls, others = [], defaultdict(set)
    for index, top in enumerate(root.findall("./entities/game_entity")):
        own = next((_values(s) for s in top.findall("./scripts/script[@name='WallSegment']")), None)
        is_wall = own is not None and own.get("SideTag") in TOP_ID
        if is_wall:
            t = top.find("transform")
            at = tuple(float(x) for x in ("" if t is None else t.get("position") or "").split(",") if x.strip())
            if len(at) != 3 or not all(map(math.isfinite, at)):
                raise Refused(f"the {own['SideTag']} wall has no place")
            walls.append(Wall(index, own["SideTag"], at, {k: int(v) for k, v in own.items() if k.endswith("NavmeshID") and v.isdigit()}))
        for entity in top.iter("game_entity"):
            for script in entity.findall("./scripts/script"):
                if is_wall and script.get("name") == "WallSegment":
                    continue
                for name, value in _values(script).items():
                    if "nav" in name.lower() and value.isdigit():
                        others[int(value)].add(f"{script.get('name')}.{name}")
    return walls, others


def _centres(mesh) -> dict:
    faces = defaultdict(list)
    for i, f in enumerate(mesh.faces):
        faces[f.group].append((i, tuple(sum(mesh.vertices[v][k] for v in f.vertices) / len(f.vertices) for k in (0, 1))))
    return faces


def _neighbours(mesh, flag) -> dict:
    """Face index -> the faces that share an edge with it, in one level."""
    edges, out = defaultdict(list), defaultdict(set)
    for i, f in enumerate(mesh.faces):
        if f.flags & flag:
            for e in f.edges:
                edges[e].append(i)
    for faces in edges.values():
        for i in faces:
            out[i].update(j for j in faces if j != i)
    return out


def make_plan(root, mesh, recipe=None) -> Plan:
    plan = Plan()
    siege = scene_bin.level_masks(root).get("siege")
    if not siege:
        return plan
    joins = _neighbours(mesh, siege)
    if recipe:
        _follow(recipe, root, mesh, plan, joins)
    all_walls, others = read_walls(root)
    faces = _centres(mesh)
    # A wall whose ids lie on no face near it is a stand-in for a scene with no breach.
    walls = [w for w in all_walls if w.index not in plan.scripts
             and any(math.dist(c, w.at[:2]) <= MAX_REACH for i in w.ids.values() for _, c in faces.get(i, ()))]
    named = set(others) | {i for w in all_walls for i in w.ids.values()}
    for wall in (w for w in all_walls if w not in walls):
        lost = sorted({g for g, at in faces.items() if g > 2 and g not in named and any(math.dist(c, wall.at[:2]) <= MAX_REACH for _, c in at)})
        if lost and wall.index not in plan.scripts:
            raise Refused(f"faces near the {wall.side} wall have {', '.join(map(str, lost))}, and no script names it")

    def repaint(wall, old, new, own):
        named = others.get(old, set()) | others.get(new, set()) | {f"the {w.side} wall" for w in all_walls if new in w.ids.values()}
        if named:
            raise Refused(f"{', '.join(sorted(named))} also names {old} or {new}")
        if faces.get(new) or new in plan.faces.values():
            raise Refused(f"faces already have {new}")
        for index, centre in own:
            if math.dist(centre, wall.at[:2]) > MAX_REACH:
                raise Refused(f"a face with {old} lies {math.dist(centre, wall.at[:2]):.0f} m from the {wall.side} wall")
        plan.faces.update((index, new) for index, _ in own)
        for name, value in wall.ids.items():
            if value == old:
                plan.scripts.setdefault(wall.index, {})["WallSegment", name, str(old)] = str(new)

    for wall in walls:
        ids = set(wall.ids.values())
        if wall.ids.get(TOP) == 0:
            raise Refused(f"the {wall.side} wall names 0, the id of ordinary ground, for its top")
        if wall.ids.get(TOP) and not any(mesh.faces[i].flags & siege for i, _ in faces.get(wall.ids[TOP], ())):
            raise Refused(f"the {wall.side} wall names {wall.ids[TOP]} for its top, and no face of the siege level has it")
        rivals = [w for w in all_walls if w is not wall and w.index not in plan.scripts and any(faces.get(i) for i in set(w.ids.values()) & ids)]
        for old in sorted(ids) if not rivals else ():
            far = max((math.dist(c, wall.at[:2]) for i, c in faces.get(old, ()) if i not in plan.faces and mesh.faces[i].flags & siege), default=0)
            if far > MAX_REACH:
                raise Refused(f"a face with {old} lies {far:.0f} m from the {wall.side} wall")
        if not rivals:
            old = wall.ids.get(TOP)
            if old and old % 10 != 1:
                beside = {plan.faces.get(j, mesh.faces[j].group) for i, _ in faces[old] for j in joins[i]} - {old}
                if not any(g % 10 == 1 for g in beside):
                    raise Refused(f"no face beside the top of the {wall.side} wall counts as inside, so its id alone is no repair")
                if sum(v == old for v in wall.ids.values()) > 1:
                    raise Refused(f"the {wall.side} wall uses {old} for its top and for its breach")
                repaint(wall, old, TOP_ID[wall.side], faces[old])
                plan.notes.append(f"TOP   {wall.side} wall: {old} -> {TOP_ID[wall.side]} on {len(faces[old])} face(s)")
            continue
        if len(rivals) > 1 or rivals[0].ids != wall.ids or {wall.side, rivals[0].side} != {"left", "right"}:
            raise Refused("walls share some of their ids, in a way that this tool does not know")
        if ids != {100} and any(not 300 < i < 400 for i in ids):
            raise Refused(f"two walls share {sorted(ids)}, which this tool does not know how to split")
        if wall.side != ("right" if ids == {100} else "left"):
            continue
        for old in sorted(ids):
            new = 200 if old == 100 else old - 100
            own = [x for x in faces[old] if math.dist(x[1], wall.at[:2]) < math.dist(x[1], rivals[0].at[:2])]
            rest = [x for x in faces[old] if x not in own]
            if not own or not rest:
                raise Refused(f"only one of the two walls has a face with {old}")
            far = max(math.dist(c, rivals[0].at[:2]) for _, c in rest)
            if far > MAX_REACH:
                raise Refused(f"a face with {old} lies {far:.0f} m from the {rivals[0].side} wall")
            repaint(wall, old, new, own)
            plan.notes.append(f"SPLIT {wall.side} wall: {old} -> {new} on {len(own)} of {len(faces[old])} face(s)")
    return plan


def _follow(recipe, root, mesh, plan, joins):
    """Put a recipe in the plan. Everything it names must still have the old value."""
    entities = root.findall("./entities/game_entity")

    def find(key):
        hits = [i for i, e in enumerate(entities) if (e.find("transform") is not None and e.find("transform").get("position") == key)
                or any(_values(s).get("SideTag") == key for s in e.findall("./scripts/script[@name='WallSegment']"))]
        if len(hits) != 1:
            raise Refused(f"recipe: {len(hits)} top-level entities match {key!r}")
        return hits[0]

    def own(key):
        return {s.get("name"): _values(s) for s in entities[find(key)].findall("./scripts/script")}

    levels = scene_bin.level_masks(root)
    siege, peace = levels.get("siege", 0), levels.get("civilian", 0)
    used = {f.group for f in mesh.faces if f.flags & siege}
    signs = [new in used for _, new, _ in recipe.get("faces", ()) if new > 1]
    signs += [own(key).get(s, {}).get(name) == new for key, c in recipe.get("scripts", {}).items() for (s, name), (_, new) in c.items()]
    signs += [own(key).get("CastleGate", {}).items() >= _values(ET.fromstring(script + b"</scripts>")[0]).items() for key, script in recipe.get("gates", {}).items()]
    if all(signs or [i < len(mesh.faces) and mesh.faces[i].group == new for _, new, indexes in recipe.get("faces", ()) for i in indexes]):
        return
    used = {f.group for f in mesh.faces}
    freed = {old for old, _, _ in recipe.get("faces", ())} | {recipe["tops"][0] if "tops" in recipe else None}
    for old, new, indexes in recipe.get("faces", ()):
        for index in indexes:
            if index >= len(mesh.faces) or mesh.faces[index].group != old:
                raise Refused(f"recipe: face {index} does not have the id {old} any more")
            plan.faces[index] = new
        if new > 1 and new in used and new not in freed:
            raise Refused(f"recipe: faces already have {new}")
    if "tops" in recipe:
        old, places = recipe["tops"]
        for index, centre in _centres(mesh)[old]:
            plan.faces[index] = next((new for x, y, reach, new in places if math.dist(centre, (x, y)) <= reach), 1)

    if "siege" in recipe:
        old, new = recipe["siege"]
        plan.faces.update((i, new) for i, f in enumerate(mesh.faces) if f.group == old and i not in plan.faces and f.flags & siege and not f.flags & peace)
    for index in recipe.get("drop", ()):
        if index >= len(mesh.faces) or not mesh.faces[index].flags & siege:
            raise Refused(f"recipe: face {index} is not in the siege level")
        plan.flags[index] = mesh.faces[index].flags & ~siege
    if "fill" in recipe:
        start, old, new, stops = recipe["fill"]
        if start >= len(mesh.faces) or mesh.faces[start].group != old:
            raise Refused(f"recipe: face {start} does not have the id {old} any more")
        seen, todo = {start}, [start]
        while todo:
            for j in joins[todo.pop()]:
                if j not in seen and plan.faces.get(j, mesh.faces[j].group) not in stops:
                    seen.add(j)
                    todo.append(j)
        plan.faces.update((i, new) for i in seen if mesh.faces[i].group == old and i not in plan.faces)
    for key, changes in recipe.get("scripts", {}).items():
        for (script, name), (old, new) in changes.items():
            if own(key).get(script, {}).get(name) != old:
                raise Refused(f"recipe: {key} {name} is {own(key).get(script, {}).get(name)!r}, not {old!r}")
            plan.scripts.setdefault(find(key), {})[script, name, old] = new
    for key, script in recipe.get("gates", {}).items():
        index = find(key)
        if entities[index].find("./scripts/script[@name='CastleGate']") is not None or entities[index].find("./scripts/script") is None:
            raise Refused(f"recipe: the gate at {key} has another form now")
        plan.gates[index] = script
    plan.faces = {i: n for i, n in plan.faces.items() if mesh.faces[i].group != n}
    plan.notes.append(f"RECIPE: {len(plan.faces) + len(plan.flags)} face(s), {sum(map(len, plan.scripts.values()))} script value(s), {len(plan.gates)} gate script(s)")


def rewrite_scene(data: bytes, plan: Plan) -> bytes:
    """The scene file with the named values in the scripts of the named top-level entities changed, and every other byte as it was."""
    out, at, depth, index, begin = [], 0, 0, -1, 0
    for m in _ENTITY.finditer(data, data.index(b"<entities")):
        text = m.group()
        if text.startswith(b"<!--"):
            continue
        if text.startswith(b"</"):
            depth -= 1
            if depth == 0 and (index in plan.scripts or index in plan.gates):
                entity = _edit(data[begin:m.end()], plan.scripts.get(index, {}))
                if index in plan.gates:
                    entity = entity.replace(b"<scripts>", plan.gates[index], 1)
                out += [data[at:begin], entity]
                at = m.end()
        elif depth == 0:
            index += 1
            begin = m.start()
            depth += not text.endswith(b"/>")
        else:
            depth += not text.endswith(b"/>")
    return b"".join(out) + data[at:]


def _edit(entity: bytes, changes: dict) -> bytes:
    def script(m):
        def value(v):
            new = changes.get((m.group(1).decode(), v.group(2).decode(), v.group(3).decode()))
            return v.group() if new is None else v.group(1) + new.encode() + v.group(4)
        return _VALUE.sub(value, m.group())
    return _SCRIPT.sub(script, entity)


def repair(folder: Path, recipes=None) -> tuple:
    """(plan, new navmesh.bin, new scene.xscene) of a scene, checked by reading the result back."""
    recipe = (RECIPES if recipes is None else recipes).get(folder.resolve().name)
    scene, nav = (folder / "scene.xscene").read_bytes(), (folder / "navmesh.bin").read_bytes()
    root, mesh = ET.fromstring(scene.decode("utf-8-sig")), scene_bin.read_navmesh(nav)
    plan = make_plan(root, mesh, recipe)
    if not plan.notes:
        return plan, nav, scene
    new_nav, new_scene = scene_bin.regroup(nav, plan.faces, plan.flags), rewrite_scene(scene, plan)
    _compare(root, ET.fromstring(new_scene.decode("utf-8-sig")), plan)
    made = scene_bin.read_navmesh(new_nav)
    if (made.vertices, made.edge_count) != (mesh.vertices, mesh.edge_count) or made.faces != [
            dataclasses.replace(f, group=plan.faces.get(i, f.group), flags=plan.flags.get(i, f.flags)) for i, f in enumerate(mesh.faces)]:
        raise Refused("the new navmesh.bin does not read back as planned")
    again = make_plan(ET.fromstring(new_scene.decode("utf-8-sig")), scene_bin.read_navmesh(new_nav), recipe)
    if again.notes:
        raise Refused("a second run would change the scene again")
    return plan, new_nav, new_scene


def _compare(root, after, plan):
    """Refuse unless the new scene differs from the old one in the planned values of the planned entities only, in every script that held them."""
    old_top, new_top = root.findall("./entities/game_entity"), after.findall("./entities/game_entity")
    for index, script in plan.gates.items():   # take the new scripts out again, so that the rest can be compared node by node
        scripts = new_top[index].find("./scripts") if index < len(new_top) else None
        if scripts is None or not len(scripts) or ET.canonicalize(ET.tostring(scripts[0], encoding="unicode"), strip_text=True) != ET.canonicalize(script.decode()[len("<scripts>"):]):
            raise Refused("a gate script did not go in as planned")
        scripts.remove(scripts[0])
    if [n.tag for n in root.iter()] != [n.tag for n in after.iter()]:
        raise Refused("the new scene.xscene has other nodes")
    changed = sum(a.attrib != b.attrib for a, b in zip(root.iter(), after.iter()))
    planned = 0
    for index, values in plan.scripts.items():
        for kind in {script for script, _, _ in values}:
            for a, b in zip(old_top[index].iter("script"), new_top[index].iter("script")):
                if a.get("name") == kind:
                    for x, y in zip(a.iter("variable"), b.iter("variable")):
                        new = values.get((kind, x.get("name"), x.get("value")), x.get("value"))
                        if y.get("value") != new:
                            raise Refused(f"{x.get('name')} reads back as {y.get('value')!r}, not {new!r}")
                        planned += new != x.get("value")
    if changed != planned or (plan.scripts and not planned):
        raise Refused(f"{changed} value(s) of scene.xscene changed and {planned} were planned")


def write(folder: Path, files: dict, backup: Path) -> None:
    """Copy the old files to the backup folder, then put the new ones in place together. When one cannot go in, the old ones come back."""
    backup.mkdir(parents=True)
    for name in files:
        shutil.copy2(folder / name, backup / f"{name}.bak")
    fresh, done = {folder / name: folder / f"{name}.new" for name in files}, []
    try:
        for new, data in zip(fresh.values(), files.values()):
            new.write_bytes(data)
        for path, new in fresh.items():
            os.replace(new, path)
            done.append(path)
    except OSError:
        for new in fresh.values():
            new.unlink(missing_ok=True)
        for path in done:
            shutil.copy2(backup / f"{path.name}.bak", path)
        raise


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("folders", nargs="*", type=Path)
    ap.add_argument("--scenes", type=Path, help="a SceneObj folder in place of the live TAOM_Map's")
    ap.add_argument("--apply", action="store_true")
    ap.add_argument("--check", action="store_true", help="exit 1 when a scene is to be repaired")
    ap.add_argument("--backup", type=Path, help="where the old files go; needed with --apply")
    args = ap.parse_args(argv)
    if args.apply and (args.check or args.backup is None or game_or_kit_running()):
        print("ERROR: --apply needs --backup <folder>, goes without --check, and neither the game nor the Modding Kit may run", file=sys.stderr)
        return 2
    base = args.scenes or game_modules(DEFAULT_GAME_ROOT) / "TAOM_Map/SceneObj"
    folders = sorted({p.parent if p.name.lower() in ("scene.xscene", "navmesh.bin") else p for p in args.folders} or {p.parent for p in base.glob("*/scene.xscene")})
    absent = [f for f in folders if not (f / "scene.xscene").is_file() or args.folders and not (f / "navmesh.bin").is_file()]
    for folder in absent:
        print(f"ERROR: {folder} is no scene with scene.xscene and navmesh.bin", file=sys.stderr)
    if absent:
        return 2
    judged = done = refused = 0
    for folder in folders:
        name = folder.resolve().name
        try:
            if name not in RECIPES and not re.search(rb"WallSegment|CastleGate", (folder / "scene.xscene").read_bytes()):
                continue
            if not (folder / "navmesh.bin").is_file():
                print(f"NOTE {name}: it has walls or gates and no navmesh.bin, so it is not judged")
                continue
            judged += 1
            plan, nav, scene = repair(folder)
            if plan.notes and args.apply:
                write(folder, {"navmesh.bin": nav, "scene.xscene": scene}, args.backup / name)
        except (Refused, ET.ParseError, ValueError, OSError, scene_bin.SceneBinError) as exc:
            print(f"REFUSED {name}: {exc}")
            refused += 1
            continue
        if plan.notes:
            done += 1
            print(f"{name}\n   " + "\n   ".join(plan.notes))
    print(f"{judged} scene(s) judged, {done} {'repaired' if args.apply else 'to repair (dry run)'}, {refused} refused.")
    if not judged and not args.folders:
        print("ERROR: no scene with walls or gates to judge", file=sys.stderr)
        return 2
    return 1 if refused or args.check and done else 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except SystemExit:
        raise
    except Exception:  # noqa: BLE001 - a crash must not read as a result
        traceback.print_exc()
        sys.exit(3)
