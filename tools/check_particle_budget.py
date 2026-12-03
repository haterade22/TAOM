#!/usr/bin/env python3
"""How many particles does each scene of ours keep alive, by the values that the files set? A gate on the steady state.

An emitter in its steady state keeps `emission_rate x particle_life` particles alive. The engine simulates and sorts each one on the
processor, seen or not. `lotr_falling_ashes` at the Black Gate let each flake live 100 seconds, most of it under the ground: 100,000 live
particles, and a frame of 12.3 ms where a life of 30 seconds gives 9.8 ms (2026-12-02, #738). Nothing reports such an effect, and
`TAOM_Map` has no version control, so the old value comes back with a reinstall.

Counted: each emitter whose rate AND life are set in a scene of ours, or in a prefab that the scene names. Those two numbers are exact.
Not counted: an emitter that takes one of them from its effect. The effects of the game are in binary packages, and the XML copies under
`ModuleData` are old (`waterfall_foam_circular` has one emitter there and eight in the package), so a number from them would be a guess.
The report says how many places use such an emitter. The spread of a value (`bias`) is left out, and a hidden entity counts.
An entity that was once a prefab and was opened (`old_prefab_name`) holds its own parts, so only those count.

Usage:
  python tools/check_particle_budget.py                 # every scene of TAOM_Map, TAOM and LOTRLOME_Armory in the install
  python tools/check_particle_budget.py --top 10        # and print the ten largest

Exit 0 clean, 1 a scene is over the budget, 2 NOT RUN (no prefab or no scene of TAOM_Map found, or a file does not parse).
Never read 2 as a pass.
"""
from __future__ import annotations

import argparse
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))

from _gamedir import DEFAULT_GAME_ROOT, game_dir  # noqa: E402

BUDGET = 50_000     # the largest scene holds 45,816 (Minas Morgul, 2026-12-03); 1,000 particles cost about 0.036 ms a frame at the Black Gate
OURS = ("TAOM_Map", "TAOM", "LOTRLOME_Armory")
MODULES = ("Native", "SandBoxCore", "SandBox", "StoryMode", "CustomBattle", "Multiplayer", *OURS)      # a later prefab of the same name wins


class Count:
    """Live particles, and how many emitters have no number of their own."""

    def __init__(self):
        self.open = 0

    def entity(self, entity) -> float:
        """The live particles of the emitters that this entity itself carries."""
        total = 0.0
        for emitter in entity.iterfind("components/particle_system_instanced_component//emitter"):
            values = {p.get("name"): p.get("base") for p in emitter.iterfind("parameters/parameter")}
            rate, life = values.get("emission_rate"), values.get("particle_life")
            if rate is None or life is None:
                self.open += 1
            else:
                total += float(rate) * float(life)
        return total


def read_prefabs(modules: Path) -> dict[str, float]:
    """Prefab name in lower case -> live particles of everything below it, the prefabs it names included."""
    count, own = Count(), {}
    for module in MODULES:
        for f in sorted((modules / module / "Prefabs").glob("*.xml")):
            for top in ET.parse(f).getroot().findall("game_entity"):
                parts = list(top.iter("game_entity"))
                own[top.get("name", "").lower()] = sum(map(count.entity, parts)), [e.get("prefab").lower() for e in parts if e.get("prefab")]

    def total(name: str, above: tuple[str, ...]) -> float:
        particles, named = own.get(name, (0.0, ()))
        return particles + sum(total(n, (*above, name)) for n in named if n not in (*above, name))

    return {name: total(name, ()) for name in own}


def read_scenes(modules: Path, count: Count, prefabs: dict[str, float]) -> dict[str, float]:
    out = {}
    for module in OURS:
        for f in sorted((modules / module / "SceneObj").glob("*/scene.xscene")):
            entities = ET.parse(f).getroot().iter("game_entity")
            out[f"{module}/{f.parent.name}"] = sum(count.entity(e) + prefabs.get((e.get("prefab") or "").lower(), 0.0) for e in entities)
    return out


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--game-dir", help="install root (default: BANNERLORD_GAME_DIR)")
    ap.add_argument("--top", type=int, default=3, help="how many of the largest scenes to print")
    args = ap.parse_args(argv)
    modules = Path(args.game_dir or game_dir(DEFAULT_GAME_ROOT)) / "Modules"

    count = Count()
    try:
        scenes = read_scenes(modules, count, read_prefabs(modules))
    except (OSError, ValueError, ET.ParseError) as error:
        print(f"ERROR: NOT RUN: {error}")
        return 2
    missing = [what for what, files in (("prefab", "Prefabs/*.xml"), ("scene", "SceneObj/*/scene.xscene")) if not any((modules / "TAOM_Map").glob(files))]
    if missing:
        print(f"ERROR: NOT RUN: TAOM_Map has no {' and no '.join(missing)} under {modules}")
        return 2

    ranked = sorted(scenes.items(), key=lambda x: -x[1])
    over = [(s, n) for s, n in ranked if not n <= BUDGET]
    for scene, n in over:
        print(f"FAULT {scene}: {n:,.0f} live particles, the budget is {BUDGET:,}. Shorten particle_life or lower emission_rate of its largest emitter")
    for scene, n in ranked[:args.top]:
        print(f"   {n:9,.0f}  {scene}")
    print(f"{len(scenes)} scenes read, {len(over)} over the budget; {count.open} emitters in them take their rate or life from a package and are not counted")
    return 1 if over else 0


if __name__ == "__main__":
    sys.exit(main())
