#!/usr/bin/env python3
"""Read-only siege scene contracts for the live TAOM_Map (issue #1687).

R1: A non-empty SiegeTowerSpawner or SiegeLadderSpawner BarrierTagToRemove must
name an entity tag in the same scene. An empty or missing value removes nothing, so
on its own it is a NOTE.
R3: A SiegeTowerSpawner with an empty BarrierTagToRemove must not land against a
barrier: a placed `_barrier*` across the line of its path end, 1 to 6 m ahead, 3 to
16 m up, the line inside its width. A tower that names a tag is not judged, because
in vanilla the barriers of the ladders beside it stand on the same line. Only top-level
entities are read, and ladders are not judged.
R4: No CastleGate tagged inner_gate or outer_gate is hidden (visible="false" on it, a
parent or its prefab). A hidden gate never opens, the AI still binds it, and its lane stays shut.
R5: The NavigationMeshId of an inner_gate or outer_gate is the group id of a face in navmesh.bin (#1705). With no
such face in the siege level, closed doors block no path. Judged in scenes with a siege level and a navmesh.bin. A gate whose opening clip is set empty is a
stand-in that gives the siege AI a gate (Osgiliath) and is not judged.
R2: CastleGate entities tagged inner_gate and outer_gate within 5.0 m horizontally
require this scene in the enabled siege_gate_link.json scene list.

Engine evidence: v1.5.7 SiegeTower.cs:599 reads FindEntitiesWithTag. See the Helm's
Deep review of 2026-12-02. One id for a wall's ground and debris fields is NOT a fault:
those faces are the breach passage, which an intact wall must switch off
(WallSegment.cs:255-266), and setting them to -1 opens a path through the wall. This
checks authored data, not navmesh connectivity or gameplay, and no rule reads the
<levels> of an entity. The ids of walls: repaint_siege_navmesh.py --check.

Usage (the same scene set as check_siege_wall_scripts.py):
    python tools/check_siege_scene_contract.py
    python tools/check_siege_scene_contract.py --scenes <SceneObj>
    python tools/check_siege_scene_contract.py <scene.xscene or its navmesh.bin> [...]

Prefabs come from Modules/*/Prefabs/*.xml. Own tags replace inherited tags;
script and variable names override inherited values; indexed children override
their prefab slot. An unresolved or conflicting prefab, or a child slot the
prefab does not have, leaves its scene unjudged when the XML at stake holds rule
data (a tower or ladder spawner, BarrierTagToRemove, CastleGate, inner_gate, outer_gate) or a tag
that one of the scene's barrier values names; otherwise it is a NOTE (a camera or
a decorative arch cannot change a verdict). A missing prefab the game cannot load
spawns nothing, so only the scene entity's own XML is weighed for it.
Nested gates with rotated parents are also unjudged: this tool does not assume
the native Euler transform order. Translated/scaled parents are supported.

Resolver NOTEs are counted per scene; --verbose prints each one.

Exit 0: pass; 1: contract faults; 2: missing, malformed or unresolved input means
not everything was judged; 3: crash (traceback on stderr). Neither 2 nor 3 is a pass.
"""
from __future__ import annotations

import argparse
import json
import math
import sys
import traceback
import xml.etree.ElementTree as ET
from dataclasses import dataclass, field
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import scene_bin  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402
from check_siege_wall_scripts import _scene_files  # noqa: E402

DEFAULT_MODULES = Path(game_dir(DEFAULT_GAME_ROOT)) / "Modules"
DEFAULT_SCENES = DEFAULT_MODULES / "TAOM_Map" / "SceneObj"
DEFAULT_GATE_LINK = Path(__file__).resolve().parents[1] / "Main/_Module/ModuleData/siege/siege_gate_link.json"
BARRIER_SCRIPTS = frozenset({"SiegeTowerSpawner", "SiegeLadderSpawner"})
RULE_MARKERS = ("BarrierTagToRemove", '"CastleGate"', "inner_gate", "outer_gate", *(f'"{name}"' for name in sorted(BARRIER_SCRIPTS)))


DEFAULT_GATE_ID = "1000"   # CastleGate.NavigationMeshId


@dataclass(frozen=True)
class Problem:
    """A resolver problem: whether its XML holds rule data, and the tags it holds."""
    message: str
    rule_data: bool
    tags: frozenset


def _weigh(entities):
    """Whether resolved entities (each with its subtree) hold rule data, and every tag they hold."""
    subtree = [e for root in entities for e, _, _ in _entities(root)]
    rule_data = any(set(e.scripts) & (BARRIER_SCRIPTS | {"CastleGate"})
                    or {"inner_gate", "outer_gate"} & set(e.tags) for e in subtree)
    return rule_data, frozenset(t for e in subtree for t in e.tags if t)


def _problem(message, *nodes):
    present = [node for node in nodes if node is not None]
    text = "".join(ET.tostring(node, encoding="unicode") for node in present)
    names = frozenset(t.get("name") for node in present for t in node.iter("tag") if t.get("name"))
    return Problem(message, any(marker in text for marker in RULE_MARKERS), names)


@dataclass
class Entity:
    name: str = "(no name)"
    tags: tuple = ()
    scripts: dict = field(default_factory=dict)
    transform: dict = field(default_factory=dict)
    children: tuple = ()
    visible: str = ""


def _prefab_contract(node):
    """Ignore mesh/material-only differences when comparing duplicate definitions.

    Keep every tag, relevant script, prefab reference and child slot. Child slots
    matter even for decoration because a scene can override them by index.
    """
    scripts = {}
    for script in node.findall("./scripts/script"):
        kind = script.get("name")
        if kind in BARRIER_SCRIPTS | {"CastleGate"}:
            scripts.setdefault(kind, {}).update((v.get("name"), v.get("value"))
                                                 for v in script.findall("./variables/variable"))
    script_values = tuple((kind, tuple(sorted(values.items(), key=lambda item: item[0] or "")))
                          for kind, values in sorted(scripts.items()))
    tags = node.find("tags")
    transform = node.find("transform")
    return (node.get("prefab"), node.get("_index_"), node.get("visible"),
            None if tags is None else tuple(t.get("name") for t in tags),
            script_values, () if transform is None else tuple(sorted(transform.attrib.items())),
            tuple(_prefab_contract(c) for c in node.findall("./children/game_entity")))


class Prefabs:
    def __init__(self, modules):
        self.definitions = {}
        self.cache = {}
        self.errors = set()   # module-wide read errors: no scene can be judged
        self.problems = []    # problems met while resolving the current scene
        if not modules.is_dir():
            self.errors.add(f"module folder not found: {modules}")
            return
        files = sorted(modules.glob("*/Prefabs/*.xml"))
        if not files:
            self.errors.add(f"no prefab XML under {modules}")
        for path in files:
            try:
                root = ET.parse(path).getroot()
                if root.tag != "prefabs":
                    raise ValueError("expected a prefabs root")
                for node in root.findall("game_entity"):
                    name = node.get("name")
                    if name:
                        self.definitions.setdefault(name.casefold(), []).append((path, node))
            except (ET.ParseError, OSError, ValueError) as exc:
                self.errors.add(f"cannot read prefab {path}: {exc}")

    def template(self, name, stack, user=None):
        key = name.casefold()
        if key in stack:
            self.problems.append(Problem(f"cyclic prefab reference: {' -> '.join((*stack, key))}", True, frozenset()))
            return Entity()
        if key in self.cache:
            return self.cache[key]
        definitions = self.definitions.get(key, [])
        if not definitions:
            self.problems.append(_problem(f"prefab not found: '{name}'", user))
            return Entity()
        first = definitions[0][1]
        if any(_prefab_contract(node) != _prefab_contract(first) for _, node in definitions[1:]):
            paths = ', '.join(str(path) for path, _ in definitions)
            text = _problem("", user, *(node for _, node in definitions))
            # Each definition resolved through its own bases: a tag or script it inherits counts too.
            outer, self.problems = self.problems, []
            resolved = [self.resolve(node, stack=(*stack, key)) for _, node in definitions]
            inner, self.problems = self.problems, outer
            held, held_tags = _weigh(resolved)
            rule_data = text.rule_data or held or any(p.rule_data for p in inner)
            names = text.tags.union(held_tags, *(p.tags for p in inner))
            self.problems.append(Problem(f"ambiguous prefab '{name}' has conflicting definitions: {paths}",
                                         bool(rule_data), frozenset(t for t in names if t)))
            return Entity()
        before = len(self.problems)
        result = self.resolve(first, stack=(*stack, key))
        if len(self.problems) == before:   # a template with a problem is re-resolved, so each scene sees it
            self.cache[key] = result
        return result

    def resolve(self, node, inherited=None, stack=()):
        base = inherited if inherited is not None else Entity()
        if node.get("prefab"):
            base = self.template(node.get("prefab"), stack, node)
        own_tags = node.find("tags")
        tags = base.tags if own_tags is None else tuple(t.get("name") for t in own_tags.findall("tag"))
        scripts = {name: dict(values) for name, values in base.scripts.items()}
        for script in node.findall("./scripts/script"):
            values = scripts.setdefault(script.get("name"), {})
            values.update((v.get("name"), v.get("value")) for v in script.findall("./variables/variable"))
        transform = dict(base.transform)
        own_transform = node.find("transform")
        if own_transform is not None:
            transform.update(own_transform.attrib)
        children = list(base.children)
        used = set()
        for child in node.findall("./children/game_entity"):
            index = child.get("_index_")
            if index is None:
                children.append(self.resolve(child, stack=stack))
                continue
            try:
                slot = int(index)
            except ValueError:
                slot = -1
            if 0 <= slot < len(base.children) and slot not in used:
                used.add(slot)
                children[slot] = self.resolve(child, base.children[slot], stack)
                continue
            own = self.resolve(child, stack=stack)
            children.append(own)
            problem = _problem(f"entity '{node.get('name') or node.get('prefab')}' child _index_={index}: "
                               "not a free slot of its prefab", child)
            # A repeated slot puts the prefab child it targets at stake too.
            at_stake = [own] + ([base.children[slot], children[slot]] if 0 <= slot < len(base.children) else [])
            held, held_tags = _weigh(at_stake)
            self.problems.append(Problem(problem.message, problem.rule_data or held, problem.tags | held_tags))
        return Entity(node.get("name") or node.get("prefab") or base.name, tags, scripts, transform, tuple(children),
                      node.get("visible") or base.visible)


def _vector(text, default):
    if text is None:
        return default
    values = tuple(float(part.strip()) for part in text.split(','))
    if len(values) != 3 or not all(math.isfinite(value) for value in values):
        raise ValueError(f"invalid finite 3-vector: {text!r}")
    return values


def _entities(node, origin=(0.0, 0.0, 0.0), scale=(1.0, 1.0, 1.0), problem=None):
    """Yield entities and world origins, carrying unsupported geometry to R2."""
    try:
        local = _vector(node.transform.get("position"), (0.0, 0.0, 0.0))
        position = tuple(origin[i] + scale[i] * local[i] for i in range(3))
        if not all(math.isfinite(value) for value in position):
            raise ValueError("nonfinite world position")
    except ValueError as exc:
        position, problem = origin, str(exc)
    yield node, position, problem
    try:
        rotation = _vector(node.transform.get("rotation_euler"), (0.0, 0.0, 0.0))
        if any(rotation) or any(key not in {"position", "rotation_euler", "scale"} for key in node.transform):
            problem = problem or f"unsupported parent rotation/transform on '{node.name}'"
        local_scale = _vector(node.transform.get("scale"), (1.0, 1.0, 1.0))
        child_scale = tuple(scale[i] * local_scale[i] for i in range(3))
        if not all(math.isfinite(value) for value in child_scale):
            raise ValueError("nonfinite world scale")
    except ValueError as exc:
        child_scale, problem = scale, str(exc)
    for child in node.children:
        yield from _entities(child, position, child_scale, problem)


def _hidden_gates(entity, hidden=False):
    hidden = hidden or entity.visible.casefold() == "false"
    if hidden and "CastleGate" in entity.scripts and {"inner_gate", "outer_gate"}.intersection(entity.tags):
        yield entity
    for child in entity.children:
        yield from _hidden_gates(child, hidden)


def _blocked_landings(root, entities):
    """R3: (tower, barrier, place) for each tower that removes no barrier and lands against one, and the errors met."""
    found, errors = [], []
    placed = list(zip(root.findall("./entities/game_entity"), entities))
    paths = {p.get("name"): [q.get("position") for q in p.iter("point")] for p in root.iter("path")}
    barriers = []
    for node, entity in placed:
        kind = (node.get("prefab") or node.get("name") or "").casefold()
        if not kind.startswith("_barrier") or "passage" in kind:
            continue
        try:
            yaw = _vector(entity.transform.get("rotation_euler"), (0.0, 0.0, 0.0))[2]
            barriers.append((entity.name, _vector(entity.transform.get("position"), (0.0, 0.0, 0.0)),
                             abs(_vector(entity.transform.get("scale"), (1.0, 1.0, 1.0))[0]) / 2, yaw))
        except ValueError as exc:
            errors.append(f"R3: cannot place barrier '{entity.name}': {exc}")
    untagged = False
    for _, entity in placed:
        values = entity.scripts.get("SiegeTowerSpawner")
        if values is None or (values.get("BarrierTagToRemove") or "").strip():
            continue
        untagged = True
        try:
            points = [_vector(text or "", None) for text in paths.get(values.get("PathEntityName"), ())][-2:]
        except ValueError as exc:
            errors.append(f"R3: cannot read path '{values.get('PathEntityName')}': {exc}")
            continue
        if len(points) < 2:
            continue
        (ax, ay, _), (bx, by, bz) = points
        length = math.hypot(bx - ax, by - ay)
        if not length:
            continue
        dx, dy = (bx - ax) / length, (by - ay) / length
        for name, (x, y, z), half, yaw in barriers:
            ahead = (x - bx) * dx + (y - by) * dy
            side = abs((y - by) * dx - (x - bx) * dy)
            faces = abs(dy * math.cos(yaw) - dx * math.sin(yaw))
            if 1 <= ahead <= 6 and side <= half and 3 <= z - bz <= 16 and faces > 0.7:
                found.append((entity.name, name, (x, y, z)))
    return found, errors if untagged else []


def _gate_link(path):
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    if not isinstance(data, dict) or type(data.get("enabled")) is not bool:
        raise ValueError("expected an object with boolean enabled")
    scenes = data.get("scenes")
    if not isinstance(scenes, list) or any(not isinstance(s, str) or not s.strip() for s in scenes):
        raise ValueError("expected scenes to be a list of nonempty scene names")
    # Exact names: SiegeGateLinkConfig.IsSceneListed compares Mission.SceneName with StringComparison.Ordinal.
    return set(scenes) if data["enabled"] else set()


def scene_faults(root, name, prefabs, linked_scenes, groups=None):
    """Faults, errors (this scene cannot be judged) and notes (problems that cannot change a verdict).
    groups: the face group ids of the siege level, or None where R5 is not judged."""
    entities = []
    prefabs.problems = []
    # Only roots here; recursion happens after sparse prefab children are merged.
    placed = [prefabs.resolve(node) for node in root.findall("./entities/game_entity")]
    for entity in placed:
        entities.extend(_entities(entity))
    tags = {tag for node, _, _ in entities for tag in node.tags if tag}
    barriers = {values.get("BarrierTagToRemove") for node, _, _ in entities
                for kind, values in node.scripts.items() if kind in BARRIER_SCRIPTS} - {None, ""}
    faults, errors, notes, inner, outer = [], [], [], [], []
    for problem in prefabs.problems:
        target = errors if problem.rule_data or problem.tags & barriers else notes
        if problem.message not in target:
            target.append(problem.message)
    unset = 0
    for node, position, problem in entities:
        for kind, values in node.scripts.items():
            if kind in BARRIER_SCRIPTS:
                barrier = values.get("BarrierTagToRemove")
                if not barrier or not barrier.strip():
                    unset += 1
                elif barrier not in tags:
                    faults.append(f"R1: {kind} '{node.name}': BarrierTagToRemove '{barrier}' has no entity tag")
        if "CastleGate" in node.scripts and {"inner_gate", "outer_gate"}.intersection(node.tags):
            if "inner_gate" in node.tags:
                inner.append((node, position, problem))
            if "outer_gate" in node.tags:
                outer.append((node, position, problem))
    for node in {id(n): n for n, _, _ in inner + outer}.values():
        values = node.scripts["CastleGate"]
        value = values.get("NavigationMeshId") or DEFAULT_GATE_ID
        if groups is not None and value not in groups and values.get("OpeningAnimationName") != "":
            faults.append(f"R5: {'inner' if 'inner_gate' in node.tags else 'outer'} gate '{node.name}' names the navmesh id {value}, and no face has it: "
                          "its closed doors block no path")
    # An unplaced gate is at stake only in a pair, on a scene that the list does not already cover.
    if inner and outer and linked_scenes is not None and name not in linked_scenes:
        errors += [f"R2: cannot locate gate '{node.name}': {problem}" for node, _, problem in inner + outer if problem]
    for inside, ipos, ibad in inner:
        for outside, opos, obad in outer:
            distance = math.hypot(ipos[0] - opos[0], ipos[1] - opos[1])
            if not ibad and not obad and distance <= 5.0 and linked_scenes is not None and name not in linked_scenes:
                faults.append(f"R2: inner gate '{inside.name}' is {distance:.2f} m horizontally from outer gate "
                              f"'{outside.name}'; scene needs an enabled entry in siege_gate_link.json")
    for entity in placed:
        faults += [f"R4: hidden gate '{q.name}' ({', '.join(sorted({'inner_gate', 'outer_gate'} & set(q.tags)))}); delete it or show it"
                   for q in _hidden_gates(entity)]
    landings, unread = _blocked_landings(root, placed)
    errors += unread
    for tower, barrier, at in landings:
        faults.append(f"R3: SiegeTowerSpawner '{tower}' names no BarrierTagToRemove and lands against '{barrier}' at "
                      f"{at[0]:.1f}, {at[1]:.1f}, {at[2]:.1f}")
    if unset:
        notes.append(f"R1: {unset} spawner(s) leave BarrierTagToRemove empty; they remove no barrier")
    return faults, errors, notes


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("files", nargs="*", type=Path, help="scene.xscene files to judge instead of the default folder")
    ap.add_argument("--scenes", type=Path, action="append", help=f"SceneObj folder; repeat for more (default: {DEFAULT_SCENES})")
    ap.add_argument("--modules", type=Path, default=DEFAULT_MODULES, help="Modules folder for prefab resolution")
    ap.add_argument("--gate-link", type=Path, default=DEFAULT_GATE_LINK, help="siege_gate_link.json configuration")
    ap.add_argument("--verbose", action="store_true", help="print every NOTE, not one count per scene")
    args = ap.parse_args(argv)
    args.files = list(dict.fromkeys(p.with_name("scene.xscene") if p.name.lower() == "navmesh.bin" and p.is_file() else p for p in args.files))
    if not args.files and not args.scenes:
        args.scenes = [DEFAULT_SCENES]
    scenes, unjudged = _scene_files(args)
    prefabs = Prefabs(args.modules)
    linked_scenes = None
    try:
        linked_scenes = _gate_link(args.gate_link)
    except (OSError, ValueError) as exc:
        print(f"ERROR: cannot read {args.gate_link}: {exc}", file=sys.stderr)
        unjudged += 1
    read = faults = 0
    for path in scenes:
        try:
            root = ET.parse(path).getroot()
            if root.tag != "scene":
                raise ValueError("expected a scene root")
            siege = scene_bin.level_masks(root).get("siege")
        except (ET.ParseError, OSError, ValueError) as exc:
            print(f"ERROR: cannot read {path.parent.name}: {exc}", file=sys.stderr)
            unjudged += 1
            continue
        read += 1
        name = path.resolve().parent.name
        groups = None
        if siege and (path.parent / "navmesh.bin").is_file():
            try:
                groups = {str(f.group) for f in scene_bin.read_navmesh((path.parent / "navmesh.bin").read_bytes()).faces if f.flags & siege}
            except (OSError, scene_bin.SceneBinError) as exc:
                print(f"ERROR: {name}: R5 is not judged: {exc}", file=sys.stderr)
                unjudged += 1
        found, errors, notes = scene_faults(root, name, prefabs, linked_scenes, groups)
        if siege and groups is None and not (path.parent / "navmesh.bin").is_file():
            notes.append("R5 is not judged: the scene has no navmesh.bin")
        faults += len(found)
        for fault in found:
            print(f"{name}: {fault}")
        for error in errors:
            print(f"ERROR: {name}: {error}", file=sys.stderr)
        if args.verbose:
            for note in notes:
                print(f"NOTE: {name}: {note}", file=sys.stderr)
        elif notes:
            print(f"NOTE: {name}: {len(notes)} note(s); --verbose lists them", file=sys.stderr)
        unjudged += len(errors)
    for error in sorted(prefabs.errors):
        print(f"ERROR: {error}", file=sys.stderr)
    unjudged += len(prefabs.errors)
    counts = f"{read} scene(s) read, {faults} fault(s)"
    if unjudged:
        print(f"No verdict: {unjudged} input(s) could not be judged; {counts}.", file=sys.stderr)
        return 2
    if faults:
        print(f"FAIL: {counts}. Give each named tower or ladder its own tagged barrier; list close gate pairs in siege_gate_link.json; remove hidden gates; give the doors of a gate a face with its id.")
        return 1
    print(f"PASS: {counts}")
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except SystemExit:
        raise
    except Exception:  # noqa: BLE001 - a crash must not read as a verdict
        traceback.print_exc()
        sys.exit(3)
