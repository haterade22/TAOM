#!/usr/bin/env python3
"""Parity cases between the target ladder of ladder_sim.py and its C# (TargetScorer and TargetLadderService).

Run:
  python tools/sim/siege_ai/ladder_parity.py --check    exit 1 when the fixture differs from a new generation
  python tools/sim/siege_ai/ladder_parity.py --write    writes the fixture

Each case is one random fort, army and siege from a fixed seed (including own sieges of another army with `camp` and
`inside` strengths), scored by the simulator with the shipped weights. The fixture holds the facts the C# reads, the
engine's answer for each strength the C# may ask with (empty when the ladder vetoes before asking), and the score
without the distance factors, which the engine multiplies later. TAOM.Tests LadderParityTests scores the same facts.
"""
import argparse
import json
import os
import random
import sys
from dataclasses import replace

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import ladder_sim as ls  # noqa: E402

FIXTURE = os.path.join(HERE, "..", "..", "..", "TAOM.Tests", "Features", "ArmyTargeting", "Ladder", "ladder_parity.json")
SEED = 1688
CASES_PER_MOVE = 30
MOVES = ("AttackTown", "AttackCastle", "RetakeTown", "RetakeCastle", "DefendTown", "DefendCastle")
GAP = 100.0


def significant(x):
    return float(f"{x:.9g}")


class Draw:
    def __init__(self, seed):
        self.rng = random.Random(seed)

    def between(self, lo, hi):
        return lo + (hi - lo) * self.rng.random()

    def chance(self, share):
        return self.rng.random() < share

    def pick(self, items):
        return items[int(self.rng.random() * len(items))]


def build_case(move, d, weak_relief=None):
    """One case. `weak_relief` is a castle defence at 0.6 to 0.95 of the camp ("key" and "last" allow it, "normal" does not) or, for "hopeless", at 0.2 to 0.45."""
    castle, defend, retake = move.endswith("Castle"), move.startswith("Defend"), move.startswith("Retake")
    holder = "us" if defend else "them"
    home = "us" if retake else d.pick((holder, "others"))
    last = weak_relief == "last" if weak_relief else d.chance(0.25)
    target = ls.Fort("target", "target", home, castle, d.pick(("crown", "key", "standard")), int(d.between(0, 4)),
                     d.between(50000.0, 900000.0), d.between(0.2, 2.5))
    if weak_relief:
        target = replace(target, kingdom=holder, tier="key" if weak_relief in ("key", "hopeless") else "standard")
    forts = {"target": target}
    points = {"target": (0.0, 0.0)}
    owner = {"target": holder}
    for i in range(3):
        for kingdom, share in (("us", 0.0 if last and (defend or retake) else 1.0), ("them", 1.0)):
            if share:
                fort = f"{kingdom}{i}"
                forts[fort] = replace(target, id=fort, kingdom=kingdom, castle=i > 0, tier="standard")
                points[fort] = (d.between(-450.0, 450.0), d.between(-450.0, 450.0))
                owner[fort] = kingdom
    world = ls.World.synthetic(forts, points, {f: () for f in forts}, [("us", "them")], GAP, owner)

    men = d.between(500.0, 4000.0)
    aggression = d.pick((1.0, 1.15, 1.6, 2.0))
    running = not defend and d.chance(0.25)
    marching = not defend and not running and d.chance(0.25)
    gaps = d.between(0.0, 4.0 if defend else 10.0)
    army = ls.Army("army", "us", men, {"target": gaps}, target="target" if running or marching else None,
                   mission=ls.BESIEGE if running or marching else None, sieging=running)
    armies, sieges, defence = [army], {}, {}
    besiegers = 0.0
    camp = 0.0
    inside = 0.0
    if defend:
        besiegers = men / d.between(*{None: (0.3, 3.0), "hopeless": (0.2, 0.45)}.get(weak_relief, (0.6, 0.95)))
        sieges["target"] = ("them", besiegers)
        for i in range(0 if weak_relief else int(d.between(0, 3))):
            armies.append(ls.Army(f"friend{i}", "us", besiegers * d.between(0.2, 1.4), {}, target="target", mission=ls.DEFEND))
    else:
        defence["target"] = men / d.between(0.9, 3.0)
        inside = defence["target"] / (1.0 + 0.33 * target.walls)
        if not running and d.chance(0.4):
            camp = inside * d.between(0.5, 6.0)
            sieges["target"] = ("us", camp)
    situation = ls.Situation(world, armies, sieges, defence, {"target": "us"} if retake else {}, {"target": 1.0},
                             config=ls.TaomConfig(commitment=1.0, aggression={"us": aggression}))

    answers = {}
    engine = ls.engine_score

    def record(mission, inputs):
        answer = engine(mission, inputs)
        answers[inputs.our_strength] = (answer, inputs)
        return answer

    ls.engine_score = record
    try:
        result = ls.score(situation, army, "target", ls.DEFEND if defend else ls.BESIEGE, "ladder")
    finally:
        ls.engine_score = engine
    if not defend and not retake and answers:
        _, inputs = next(iter(answers.values()))
        attempt = men * aggression
        answers.setdefault(attempt, (engine(ls.BESIEGE, replace(inputs, our_strength=attempt)), inputs))

    viewer = "us" if defend or retake else holder
    friends = [a.strength for a in armies[1:]]
    exposure = world.exposure("target", viewer)
    return {
        "move": move,
        "castle": castle,
        "home": target.kingdom,
        "holder": holder,
        "tier": target.tier,
        "production": significant(target.production),
        "isLastFort": all(x == "target" or o != viewer for x, o in world.owner.items()),
        "geography": significant(world.geography("target", "us")),
        "exposure": None if exposure is None else significant(exposure),
        "strength": significant(men),
        "aggression": aggression,
        "besiegers": significant(besiegers),
        "friends": significant(sum(friends)),
        "camp": significant(camp),
        "inside": significant(inside),
        "isRunningSiege": running,
        "isMarching": marching,
        "engine": [[significant(s), significant(answer)] for s, (answer, _) in sorted(answers.items())],
        "travelDays": significant(gaps * GAP / ls.UNITS_PER_DAY),
        "travelTerm": significant(max(0.1, ls.defend_travel_score(gaps * GAP))),
        "expected": significant(result.total / result.parts["distance"]) if result.total > 0.0 else 0.0,
    }


def generate():
    d = Draw(SEED)
    cases = [build_case(move, d) for move in MOVES for _ in range(CASES_PER_MOVE)]
    return cases + [build_case("DefendCastle", d, weak_relief) for weak_relief in ("key", "last", "normal", "hopeless")]


def render(cases):
    return "[\n" + ",\n".join("  " + json.dumps(c) for c in cases) + "\n]\n"


def read_fixture(path=FIXTURE):
    """The cases of the fixture, or None when it is missing or does not parse."""
    try:
        with open(path, encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError):
        return None


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    action = parser.add_mutually_exclusive_group(required=True)
    action.add_argument("--check", action="store_true")
    action.add_argument("--write", action="store_true")
    args = parser.parse_args(argv)
    cases = generate()
    if args.write:
        with open(FIXTURE, "w", encoding="utf-8", newline="\n") as f:
            f.write(render(cases))
        print(f"{len(cases)} cases written")
        return 0
    fixture = read_fixture()
    if fixture == cases:
        print(f"{len(cases)} cases, no drift")
        return 0
    state = "is unreadable" if fixture is None else "differs from the simulator"
    print(f"the fixture {state}: run ladder_parity.py --write, then LadderParityTests", file=sys.stderr)
    return 1


if __name__ == "__main__":
    sys.exit(main())
