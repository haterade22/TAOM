#!/usr/bin/env python3
"""Does every place on the campaign map show and besiege as the engine expects? (TAOM_Map `Main_map`)

The engine finds the parts of a town, castle or village on the map by tags and upgrade levels below the
entity that carries the settlement's id (v1.5.7 `SettlementVisual`, `MapScene.GetSiegeCampFrames`,
`BesiegerCamp`, `SiegeEvent`). Nothing reports a part that is missing: a siege reads an empty slot or the
map shows two states of one place together. Until 2026-12-02 TAOM_Map showed the burnt copy of 803 villages
on top of the normal one, and some castles had no camp area that a party can reach.

A town or castle is at fault when, for a wall level 1, 2 or 3, it has not exactly 4 `map_defensive_engine` places and
2 `map_breachable_wall` parts, first an even and then an odd one of the whole list (`RefreshWallState` takes the wall
section by that index); when it has not exactly 4 `map_siege_engine`, 1 `map_siege_ram` and 2 `map_siege_tower` places
(the engine indexes arrays of 4 and 3 with them, with no guard); when no camp area lies on ground that a party can stand
on; when it has not exactly one `main_map_city_gate`, on such ground; when a wall piece that draws a model has not the tag
of its state, or a wall lacks one of the two states; when a banner hangs under a group whose levels name no wall level
(`SettlementVisual.OnStartup` then throws); or when a marker of a siege shows in peace.
A village is at fault when one of its six states (hearth level 1 to 3, in peace and burnt) shows no village
model or more than one.
A place that is neither at the top level nor directly below a `campaign_icon_capsule...` entity is missing: the engine looks nowhere else
(`GetCampaignEntityWithName`).
The scene is at fault when its own level list lacks a level (the engine then asks for nothing and both states show), when
a wall level has another mask than the engine's constant, without one `border_min` and one `border_max` at the top level, or
without a `SettlementPositionScript`. A second script is a note: one is enough.

An entity with no `<levels>` counts for every level, as in the base game's own castles.

TAOM_Map is live and unversioned, so a reinstall of an older package brings the old map back without a sign.

Usage:
  python tools/check_map_places.py                      # the live TAOM_Map Main_map
  python tools/check_map_places.py <scene.xscene> --navmesh <navmesh.bin> --settlements <settlements.xml>

Exit 0 clean, 1 a place or the scene is at fault, 2 NOT RUN (a file is missing or does not parse, or the package `lz4` for navmesh.bin is not
installed). Never read 2 as a pass.
"""
from __future__ import annotations

import argparse
import collections
import re
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

import scene_bin  # noqa: E402
from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402
from scene_map import IDENTITY, _floats, _matmul, _rotation  # noqa: E402

# The face groups a land party can stand on: DefaultPartyNavigationModel.IsTerrainTypeValidForDefault (a group is a TerrainType).
LAND = frozenset({1, 2, 3, 4, 5, 6, 15, 16, 17, 20})
WALL_LEVELS = ("level_1", "level_2", "level_3")
WALL_MASKS = {"level_1": "2", "level_2": "4", "level_3": "8"}     # GameEntity.UpgradeLevelMask
STATES = ("civilian", "siege", "looted")                          # the engine asks for their mask by name
CAPSULE = "campaign_icon_capsule"
BROKEN_MODEL = re.compile("broken|destroyed|collapsed")
EDITOR_ONLY = "visible_only_when_editing"
CAMP_SHARE = 0.25          # of the 64 sample points of a camp area; our own limit, the engine tries 20 random points
SAMPLES = 8


def kids(entity):
    children = entity.find("children")
    return children.findall("game_entity") if children is not None else []


def tags(entity) -> list[str]:
    return [t.get("name", "") for t in entity.findall("tags/tag")]


def levels(entity) -> frozenset[str]:
    return frozenset(x.get("name", "") for x in entity.findall("levels/level"))


def models(entity) -> list[str]:
    return [c.get("name", "") for c in entity.findall("components/meta_mesh_component")]


class Part:
    """One entity of a place: its element, the one above it, the levels of itself and of every group above it inside the place, and its frame."""
    __slots__ = ("el", "parent", "gates", "axes", "origin")

    def __init__(self, el, parent, gates, axes, origin):
        self.el, self.parent, self.gates, self.axes, self.origin = el, parent, gates, axes, origin

    def shows(self, state: frozenset[str]) -> bool:
        """The engine hides an entity whose levels do not hold the whole state, and with it what stands below."""
        return all(not g or state <= g for g in self.gates)

    def on_level(self, level: str) -> bool:
        """The engine filters walls and defender places by the entity's OWN levels only."""
        own = self.gates[-1]
        return not own or level in own


def frame(el, axes, origin):
    t = el.find("transform")
    get = (lambda k: t.get(k)) if t is not None else (lambda k: None)
    p, s = _floats(get("position"), (0.0, 0.0, 0.0)), _floats(get("scale"), (1.0, 1.0, 1.0))
    r = _matmul(axes, _rotation(_floats(get("rotation_euler"), (0.0, 0.0, 0.0))))
    world = tuple(origin[i] + sum(axes[i][k] * p[k] for k in range(3)) for i in range(3))
    return tuple(tuple(r[i][j] * s[j] for j in range(3)) for i in range(3)), world


def places(root, wanted) -> dict[str, list[Part]]:
    """Settlement id -> every part below the first entity of that name, where the engine looks for it."""
    out: dict[str, list[Part]] = {}

    def below(el, axes, origin, gates, into):
        for k in kids(el):
            a, o = frame(k, axes, origin)
            g = gates + (levels(k),)
            into.append(Part(k, el, g, a, o))
            below(k, a, o, g, into)

    for top in root.findall("entities/game_entity"):
        a, o = frame(top, IDENTITY, (0.0, 0.0, 0.0))
        inside = top.get("name", "").startswith(CAPSULE)
        for el, (axes, origin) in ([(k, frame(k, a, o)) for k in kids(top)] if inside else [(top, (a, o))]):
            name = el.get("name", "")
            if name in wanted and name not in out:
                out[name] = []
                below(el, axes, origin, (), out[name])
    return out


class Ground:
    """The face group of the navmesh under a point of the map."""

    def __init__(self, nav: scene_bin.Navmesh, cell: float = 8.0):
        self.nav, self.cell = nav, cell
        self.grid: dict[tuple[int, int], list[int]] = collections.defaultdict(list)
        for i, f in enumerate(nav.faces):
            xs = [nav.vertices[v][0] for v in f.vertices]
            ys = [nav.vertices[v][1] for v in f.vertices]
            for x in range(int(min(xs) // cell), int(max(xs) // cell) + 1):
                for y in range(int(min(ys) // cell), int(max(ys) // cell) + 1):
                    self.grid[x, y].append(i)

    def is_land(self, x: float, y: float) -> bool:
        for i in self.grid.get((int(x // self.cell), int(y // self.cell)), ()):
            p = [self.nav.vertices[v] for v in self.nav.faces[i].vertices]
            n = len(p)
            side = [(p[(k + 1) % n][0] - p[k][0]) * (y - p[k][1]) - (p[(k + 1) % n][1] - p[k][1]) * (x - p[k][0]) for k in range(n)]
            if min(side) >= -1e-6 or max(side) <= 1e-6:
                return self.nav.faces[i].group in LAND
        return False

    def share(self, part: Part) -> float:
        """How much of a camp area is land. The area is the unit square of the entity's frame."""
        hit = 0
        for a in range(SAMPLES):
            for b in range(SAMPLES):
                u, v = (a + 0.5) / SAMPLES, (b + 0.5) / SAMPLES
                hit += self.is_land(*(part.origin[i] + part.axes[i][0] * u + part.axes[i][1] * v for i in (0, 1)))
        return hit / SAMPLES ** 2


def fort_faults(parts: list[Part], ground: Ground) -> list[str]:
    def tagged(tag):
        return [p for p in parts if tag in tags(p.el)]

    # the engine asks Contains("map_defensive_engine") and Contains("map_siege_engine"): their tags end in a number
    def numbered(tag):
        return [p for p in parts if any(tag in t for t in tags(p.el))]

    out = []
    defenders, walls, ranged = numbered("map_defensive_engine"), tagged("map_breachable_wall"), numbered("map_siege_engine")
    for level in WALL_LEVELS:
        n = sum(p.on_level(level) for p in defenders)
        if n != 4:
            out.append(f"{level}: {n} of 4 defender places")
        sections = [i % 2 for i, wall in enumerate(walls) if wall.on_level(level)]
        if len(sections) != 2:
            out.append(f"{level}: {len(sections)} of 2 breach walls")
        elif sections != [0, 1]:
            out.append(f"{level}: its two breach walls stand in the wrong order of the list")
    for wall in walls:
        drawn = [(models(piece)[0], tags(piece)) for piece in kids(wall.el) if models(piece)]
        wrong = [f"the wall piece {m} has no tag {want}" for m, has in drawn
                 for want in ["map_broken_wall" if BROKEN_MODEL.search(m) else "map_solid_wall"] if want not in has]
        here = {tag for piece in kids(wall.el) for tag in tags(piece)}
        lacks = [tag for tag in ("map_solid_wall", "map_broken_wall") if tag not in here]
        out += wrong if wrong or not drawn else [f"a breach wall has no {tag}" for tag in lacks]
    rams, towers = tagged("map_siege_ram"), tagged("map_siege_tower")
    if len(rams) != 1 or len(towers) != 2:
        out.append(f"{len(rams)} ram and {len(towers)} tower places, the game needs 1 and 2")
    if len(ranged) != 4:
        out.append(f"{len(ranged)} of 4 places for the attackers' ranged engines")
    for banner in tagged("map_banner_placeholder"):
        above = levels(banner.parent)
        if above and not above & {"base", *WALL_LEVELS}:
            out.append(f"a banner hangs under a group with no wall level ({', '.join(sorted(above))}): the campaign load throws")
    camps = tagged("map_camp_area_1")
    if not camps:
        out.append("no map_camp_area_1")
    elif max(ground.share(p) for p in camps) < CAMP_SHARE and max([ground.share(p) for p in tagged("map_camp_area_2")] or [0.0]) < CAMP_SHARE:
        out.append("no camp area on ground that a party can stand on")
    gates = tagged("main_map_city_gate")
    if len(gates) != 1:
        out.append(f"{len(gates)} gates (main_map_city_gate)")
    elif not ground.is_land(*gates[0].origin[:2]):
        out.append("the gate is not on ground that a party can stand on")
    loose = sum(1 for p in ranged + rams + towers + defenders
                if models(p.el) and any(p.shows(frozenset({lv, "civilian"})) for lv in WALL_LEVELS)
                and not any(v.get("name") == EDITOR_ONLY for v in p.el.findall("visibility_masks/visibility_mask")))
    if loose:
        out.append(f"{loose} siege markers show in peace")
    return out


def village_faults(parts: list[Part]) -> list[str]:
    out = []
    for season in ("civilian", "looted"):
        for level in WALL_LEVELS:
            state = frozenset({level, season})
            shown = [m for p in parts if p.shows(state) for m in models(p.el) if "village" in m]
            if len(shown) != 1:
                out.append(f"{level} {'in peace' if season == 'civilian' else 'burnt'}: {len(shown)} village models"
                           + (f" ({', '.join(shown[:3])})" if shown else ""))
    return out


def scene_faults(root) -> tuple[list[str], list[str]]:
    top = [e.get("name", "") for e in root.findall("entities/game_entity")]
    faults = [f"{top.count(n)} top-level {n}, the engine and the co-op server read one" for n in ("border_min", "border_max") if top.count(n) != 1]
    masks = {x.get("name"): x.get("mask") for x in root.findall("levels/level")}
    faults += [f"the scene's level list has no {n}" for n in STATES if n not in masks]
    faults += [f"{n} has the mask {masks.get(n)} in the scene's level list, the engine asks for {m}" for n, m in WALL_MASKS.items() if masks.get(n) != m]
    n = len(root.findall(".//scripts/script[@name='SettlementPositionScript']"))
    if not n:
        faults.append("no SettlementPositionScript: nothing reads the distance cache")
    return faults, [f"{n} SettlementPositionScript entities, one is enough"] if n > 1 else []


def read_settlements(path: Path) -> dict[str, str]:
    """Settlement id -> "fort" or "village". Hideouts and the retirement place have no such parts."""
    out = {}
    for s in ET.parse(path).getroot().iter("Settlement"):
        if s.find("Components/Town") is not None:
            out[s.get("id", "")] = "fort"
        elif s.find("Components/Village") is not None:
            out[s.get("id", "")] = "village"
    return out


def judge(root, settlements: dict[str, str], ground: Ground) -> tuple[dict[str, list[str]], list[str]]:
    """({place or "scene": faults}, notes)"""
    found = places(root, settlements)
    scene, notes = scene_faults(root)
    faults = {"scene": scene} if scene else {}
    for sid, kind in sorted(settlements.items()):
        if sid not in found:
            faults[sid] = ["no entity with this id in the scene"]
            continue
        bad = fort_faults(found[sid], ground) if kind == "fort" else village_faults(found[sid])
        if bad:
            faults[sid] = bad
    return faults, notes


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("scene", nargs="?", help="a Main_map scene.xscene (default: the live TAOM_Map)")
    ap.add_argument("--navmesh", help="its navmesh.bin (default: beside the scene)")
    ap.add_argument("--settlements", help="its settlements.xml (default: the live TAOM_Map)")
    ap.add_argument("--game-dir", help="install root (default: BANNERLORD_GAME_DIR)")
    ap.add_argument("--all", action="store_true", help="print every place at fault, not the first 40")
    args = ap.parse_args(argv)

    module = Path(args.game_dir or game_dir(DEFAULT_GAME_ROOT)) / "Modules" / "TAOM_Map"
    scene = Path(args.scene) if args.scene else module / "SceneObj" / "Main_map" / "scene.xscene"
    navmesh = Path(args.navmesh) if args.navmesh else scene.parent / "navmesh.bin"
    table = Path(args.settlements) if args.settlements else module / "ModuleData" / "settlements.xml"
    try:
        root = ET.parse(scene).getroot()
        settlements = read_settlements(table)
        if not settlements:
            raise ValueError(f"no town, castle or village in {table}")
        faults, notes = judge(root, settlements, Ground(scene_bin.read_navmesh(navmesh.read_bytes())))
    except (OSError, ImportError, ValueError, ET.ParseError, scene_bin.SceneBinError) as error:
        print(f"ERROR: NOT RUN: {error}")
        return 2
    for note in notes:
        print("note:", note)
    shown = list(faults.items()) if args.all else list(faults.items())[:40]
    for sid, bad in shown:
        print(f"FAULT {sid}: " + "; ".join(bad))
    if len(shown) < len(faults):
        print(f"... and {len(faults) - len(shown)} more (--all prints them)")
    kinds = collections.Counter(settlements.values())
    print(f"{kinds['fort']} towns and castles, {kinds['village']} villages read; {len(faults)} with a fault")
    return 1 if faults else 0


if __name__ == "__main__":
    sys.exit(main())
