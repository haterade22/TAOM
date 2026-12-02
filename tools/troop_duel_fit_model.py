"""The calculator side of the duel fit (#1678): one constants set for one call, the fighters of each results set, the twins of
the record measures and the map from two kill times to a kill share margin.

`constants(NAME=value, ...)` sets names on troop_duel_constants and restores them in a finally block. Fighters are built again
inside the block on every call, so a constant that is baked into a fighter at build time is covered without the fit knowing
which one is. Single process, single thread: the override is global state.

A provider gives `fighters(set name) -> {troop id: Fighter}` under the constants in force when it is called. GameProvider reads
the troop data, the install and one role folder per results set; StaticProvider wraps a function, for tests.
"""
from __future__ import annotations

import contextlib
import math
import random
from pathlib import Path

import troop_duel_constants as C
import troop_duel_data as D
import troop_duel_engine as E
import troop_duel_fight as F
import troop_duel_roles as TR

NOT_SETTABLE = {"THROWN_STACK": "it is written into the items when the world is loaded"}
MACHINE_FUNCTIONS = ("machinery", "charioteer")
SHOOTER_LAUNCHERS = ("Bow", "Crossbow")
FOOT_MELEE, SHOOTS = "foot melee", "a side shoots"


@contextlib.contextmanager
def constants(**values):
    """The calculator under these constants for the length of the block; every name is restored on the way out."""
    known = {name for name, _, _ in C.ASSUMPTIONS}
    for name in values:
        if name not in known:
            raise KeyError(f"{name} is not a constant of troop_duel_constants.ASSUMPTIONS")
        if name in NOT_SETTABLE:
            raise ValueError(f"{name} cannot be set for one call: {NOT_SETTABLE[name]}")
    old = {name: getattr(C, name) for name in values}
    try:
        for name, value in values.items():
            setattr(C, name, value)
        yield
    finally:
        for name, value in old.items():
            setattr(C, name, value)


def leaked() -> list:
    """The ASSUMPTIONS names whose module attribute is not the listed value: an override that was not restored."""
    return [name for name, value, _ in C.ASSUMPTIONS if getattr(C, name) != value]


class StaticProvider:
    """Fighters from a function of the set name, called again on every request (so it sees the constants in force)."""

    def __init__(self, build):
        self._build = build

    def fighters(self, name: str) -> dict:
        return self._build(name)

    def missing(self, name: str, ids) -> list:
        return sorted(set(ids) - set(self._build(name)))

    def meta(self, name: str, troop_id: str, culture):
        return None


class GameProvider:
    """Fighters as troop_duel.build_entries makes them: one world and one troop table from the troop data tree, one role set
    per results set, the war machine mounts set from that role set before its fighters are built."""

    def __init__(self, troop_data, game_modules, mode: E.Mode, role_folders: dict, ids_by_set: dict):
        self.mode = mode
        self.roles = {name: TR.load_roles(folder) for name, folder in role_folders.items()}
        self.ids = {name: sorted(ids) for name, ids in ids_by_set.items()}
        self.world = D.load_world(Path(game_modules), Path(troop_data))
        self.troops = D.load_troops(Path(troop_data), sorted({i for ids in ids_by_set.values() for i in ids}))

    def missing(self, name: str, ids) -> list:
        return sorted(i for i in ids if i not in self.troops or i not in self.roles[name].troops)

    def fighters(self, name: str) -> dict:
        roles = self.roles[name]
        self.world.war_machine_mounts = roles.war_machine_mounts
        out = {}
        for tid in self.ids[name]:
            troop = self.troops[tid]
            out[tid] = D.build_fighter(self.world, troop, TR.resolve(roles, tid, troop.culture, troop.race), self.mode)
        return out

    def meta(self, name: str, troop_id: str, culture):
        """What run_troop_duels.troop_meta wrote, from this set's role folder (the race row left out, as there)."""
        r = TR.resolve(self.roles[name], troop_id, culture, None)
        if r is None:
            return None
        return {"weight": r.weight, "function": r.function, "function_tier": r.function_tier, "weight_tier": r.weight_tier,
                "tier": r.top_tier, "assassin": r.assassin, "assassin_tier": r.assassin_tier, "traits": sorted(r.traits)}


def shield_share(f: E.Fighter) -> float:
    return sum(lo.share for lo in f.loadouts if lo.shield_hp > 0)


def describe(f: E.Fighter) -> dict:
    """The class of a troop from its fighter: machine, rider, shooter (half its loadout share or more with a bow or a
    crossbow) or foot, with its shield class. A thrower (a missile troop by the calculator's rule, with thrown weapons)
    counts as foot."""
    bows = sum(lo.share for lo in f.loadouts if lo.missile and lo.missile.launcher in SHOOTER_LAUNCHERS)
    share = shield_share(f)
    if f.function in MACHINE_FUNCTIONS:
        kind = "machine"
    elif f.mounted_share >= 0.5:
        kind = "rider"
    elif bows >= 0.5:
        kind = "shooter"
    else:
        kind = "foot"
    return {"kind": kind, "thrower": kind == "foot" and F.is_ranged(f),
            "shield": "shield" if share >= 0.999 else "noshield" if share <= 0.001 else "partial",
            "ward": (f.traits.get("missileWard") or {}).get("chance", 0.0) > 0}


def matchup(a: dict, b: dict) -> tuple:
    """(kind of matchup, family for the outcome map or None) of two described troops."""
    kinds = (a["kind"], b["kind"])
    if "machine" in kinds:
        return "machines", None
    if "rider" in kinds:
        return "riders", None

    def foot(d):
        return "no-shield foot" if d["shield"] == "noshield" else "shield foot"
    if kinds == ("shooter", "shooter"):
        return "shooters v shooters", SHOOTS
    if "shooter" in kinds:
        return "shooters v " + foot(b if a["kind"] == "shooter" else a), SHOOTS
    names = sorted(("no shield" if d["shield"] == "noshield" else "shield") for d in (a, b))
    return " v ".join(reversed(names)) if names[0] != names[1] else f"{names[0]} v {names[0]}", FOOT_MELEE


def held_times(a: E.Fighter, b: E.Fighter, mode: E.Mode) -> tuple:
    """(A's kill time, B's kill time), each held between 1e-6 s and the cap: the report's own rule for its log2 margin
    (troop_duel_report.round_robin)."""
    return tuple(max(1e-6, min(C.DUEL_TIME_CAP, F.expected_kill_time(x, y, mode))) for x, y in ((a, b), (b, a)))


class Twins:
    """The calculator's numbers for the sides and units of the battles, under any constants set, cached by that set."""

    def __init__(self, provider, mode: E.Mode, side_keys, unit_keys):
        self.provider, self.mode = provider, mode
        self.side_keys = sorted(set(side_keys))     # (set, attacker, victim)
        self.unit_keys = sorted(set(unit_keys))     # (set, a, b)
        self._exchanges, self._margins = {}, {}

    def _sets(self, keys):
        return sorted({k[0] for k in keys})

    def exchanges(self, keys=None, **values) -> dict:
        """(set, attacker, victim) -> F.Exchange under these constants, for the given side keys (all by default)."""
        keys = self.side_keys if keys is None else sorted(keys)
        cache = self._exchanges.setdefault(tuple(sorted(values.items())), {})
        todo = [k for k in keys if k not in cache]
        if todo:
            with constants(**values):
                for name in self._sets(todo):
                    fighters = self.provider.fighters(name)
                    for key in todo:
                        if key[0] == name:
                            cache[key] = F.exchange(fighters[key[1]], fighters[key[2]], self.mode)
        return {k: cache[k] for k in keys}

    def margins(self, **values) -> dict:
        """(set, a, b) -> (log2 of B's kill time over A's with each held to the cap, both at the cap) under these constants."""
        key = tuple(sorted(values.items()))
        if key not in self._margins:
            out = {}
            with constants(**values):
                cap = C.DUEL_TIME_CAP
                for name in self._sets(self.unit_keys):
                    fighters = self.provider.fighters(name)
                    for unit in self.unit_keys:
                        if unit[0] == name:
                            a_time, b_time = held_times(fighters[unit[1]], fighters[unit[2]], self.mode)
                            both = a_time >= cap and b_time >= cap
                            out[unit] = (0.0 if both else math.log2(b_time / a_time), both)
            self._margins[key] = out
        return self._margins[key]

    def described(self) -> dict:
        """(set, troop id) -> describe(fighter) under the default constants."""
        out = {}
        for name in self._sets(self.unit_keys):
            for tid, fighter in self.provider.fighters(name).items():
                out[(name, tid)] = describe(fighter)
        return out


def blocked_twin(x: F.Exchange, parry: float) -> float:
    """The blocked share of a kill's blows: the shield's blocks, and the parry share of the blows at no shield."""
    return (x.blocked + parry * x.bare) / x.blows if x.blows > 0 else 0.0


def shot_twin(x: F.Exchange) -> float:
    """Missile hits on men per shot: the hit chance, less the shots a shield in the hand stops and the ward ignores."""
    held = x.missile_shield_in_hand
    return x.hit * (1.0 - held + held * (1.0 - x.missile_block) * (1.0 - x.missile_ward))


def cut_damage(flesh: float, health: float, kills: float, hits: float) -> float:
    """Damage per landed blow when the killing blow takes only the health that was left: with n = ceil(health / flesh) blows a
    kill, (kills x health + (hits - kills x n) x flesh) / hits, held between health / n and flesh."""
    if flesh <= 0 or hits <= 0 or health <= 0:
        return flesh
    n = math.ceil(health / flesh - 1e-9)
    value = (kills * health + (hits - kills * n) * flesh) / hits
    return min(flesh, max(health / n, value))


def predicted_margin(slope: float, log2_margin: float, count_a: int, count_b: int, lam: float = 1.0) -> float:
    """The kill share margin the map gives: tanh(slope x (log2 margin + lam x log2(count_a / count_b)))."""
    return math.tanh(slope * (log2_margin + lam * math.log2(count_a / count_b)))


def synthesise(provider, mode: E.Mode, pairs, truth: dict, *, parry: float = 0.0, slope: float = 0.5, lam: float = 1.0,
               repeats: int = 2, noise: dict | None = None, pair_spread: dict | None = None, seed: int = 0,
               set_name: str = "synth", count: int = 30, blows: float = 400.0, shots: float = 400.0) -> list:
    """Records as the duel runner writes them, made by the calculator under `truth` constants: the generator of the recovery
    tests. `noise` gives a one-battle SD by measure: relative for "damage", "blocked", "shots" and "animal", in kill share for
    "margin". `pair_spread` gives a relative SD by measure that one side of a pair keeps over its repeats (a troop's own
    departure from the model). Both multiplicative draws have mean 1, so `truth` is the population mean the fit estimates.
    A pair is (a, b) or (a, count_a, b, count_b)."""
    noise, pair_spread, rng = noise or {}, pair_spread or {}, random.Random(seed)

    def jitter(name, own):
        return own * mean_one(noise[name]) if noise.get(name) else own

    def mean_one(sd):
        # exp(N(-sd^2/2, sd)) has mean 1: the fit takes a plain mean over pairs, so truth must be the noise's mean
        return math.exp(rng.gauss(-sd * sd / 2.0, sd))

    records = []
    with constants(**truth):
        fighters = provider.fighters(set_name)
        for pair in pairs:
            a, count_a, b, count_b = (pair[0], count, pair[1], count) if len(pair) == 2 else pair
            fa, fb = fighters[a], fighters[b]
            a_time, b_time = held_times(fa, fb, mode)
            log2 = math.log2(b_time / a_time)
            own = {(p, name): mean_one(sd) for p in "ab" for name, sd in sorted(pair_spread.items())}
            for repeat in range(1, repeats + 1):
                facts = {"a": a, "b": b, "ended": "wipe", "mission_s": 60.0, "real_s": 60.0}
                for p, att, vic, n in (("a", fa, fb, count_a), ("b", fb, fa, count_b)):
                    x = F.exchange(att, vic, mode)
                    facts.update({f"{p}_count": n, f"{p}_start": n, f"{p}_hp_start": att.health * n})
                    if describe(att)["kind"] == "shooter" and x.missile > 0:
                        hits = shots * min(1.0, jitter("shots", shot_twin(x) * own.get((p, "shots"), 1.0)))
                        row = {"shots": shots, "mhits": hits, "hits": hits, "blocked": 0.0, "mount_hits": 0.0,
                               "dmg": hits * x.missile_flesh}
                    else:
                        share = min(0.99, jitter("blocked", blocked_twin(x, parry) * own.get((p, "blocked"), 1.0)))
                        through = blows * (1.0 - share)
                        animal = through * min(0.99, jitter("animal", x.animal_share * own.get((p, "animal"), 1.0)))
                        row = {"shots": 0.0, "mhits": 0.0, "hits": through - animal, "blocked": blows * share,
                               "mount_hits": animal,
                               "dmg": (through - animal) * jitter("damage", x.flesh * own.get((p, "damage"), 1.0))}
                    facts.update({f"{p}_{k}": v for k, v in row.items()})
                margin = predicted_margin(slope, log2, count_a, count_b, lam) + rng.gauss(0.0, noise.get("margin", 0.0))
                margin = max(-1.0, min(1.0, margin))
                facts["a_kills"], facts["b_kills"] = count_b * (1.0 + margin) / 2.0, count_a * (1.0 - margin) / 2.0
                facts["winner"] = "a" if margin > 0 else "b" if margin < 0 else "draw"
                side = "player" if repeat % 2 else "enemy"
                facts["a_side"] = side
                records.append({"key": f"{a}|{count_a}|{b}|{count_b}|r{repeat}", "a": a, "b": b, "count_a": count_a,
                                "count_b": count_b, "repeat": repeat, "a_side": side, "status": "ok", "build": "synthetic",
                                "facts": facts, "meta": {}})
    return records
