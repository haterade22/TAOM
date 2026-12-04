"""The game's trait merge, ported to Python for the troop duel calculator (#1670).

A troop's traits are its weight row plus its function row, each scaled by its culture (the
culture's scale times the factor for that row), plus its shared veteran row at factor one (#1720), plus
the assassin row for a listed troop, plus its race row, with its own override last, and then the bounds of TroopTraitsBuilder.Build. This is
TroopRoleResolver.Resolve, AddMark and RoleTraits (Main/Features/TroopRoles/TroopRoleResolver.cs)
and TraitMerge.Combine and Replace (Main/Features/TroopRoles/Domain/TraitMerge.cs). The factor for
a row is the tier factor of specialtyTiers when the culture's "specialties" names the role, else the
culture's old "functions" or "weights" factor, else 1 (DESIGN_V2 slice 1). The assassin row (slice
2) takes the culture's tier factor for "assassin" when its specialties name it, else 1; its
"rangedTraits" row is added the same way for a function that shoots (SHOOTING_FUNCTIONS). A troop
listed under "uniqueTroops" (#1716) takes the "unique" tier factor for its function and its assassin
mark while its weight keeps the culture's tier, when "unique" loads in specialtyTiers. The data of
slices 1 to 3 (specialtyTiers, specialties, assassins, the machinery traits ramCharge and
mountWeakness, and the war machine mounts of classifier.mountRoles) is read when it is there, and
its absence changes nothing.

NOT applied: conditional rows (ground, light, weather, siege, shield wall, outnumbered and the
dynamic rules). Outside a mission the game applies none either (MissionConditions.Neutral). The
report says so. Parity: tools/tests/test_troop_duel.py pins this port against the literals of
TAOM.Tests/Features/TroopRoles/ShippedTroopRolesResolveTests.cs.
"""
from __future__ import annotations

import json
import math
from dataclasses import dataclass, field
from functools import cached_property
from pathlib import Path

ROLES_DIR = "troop_roles"
HAND_FILE = "troop_roles.json"
GENERATED_FILE = "troop_roles_generated.json"
ASSASSIN = "assassin"
TIER_ORDER = ("uncommon", "rare", "legendary", "unique")
UNIQUE = "unique"
UNIQUE_TROOPS = "uniqueTroops"
# TroopRoleResolver.Shoots: only a listed troop of these functions takes the assassins' rangedTraits row.
SHOOTING_FUNCTIONS = ("bowman", "crossbowman", "horse_archer", "skirmisher", "hybrid_archer", "longbowman",
                      "mounted_skirmisher")
WAR_MACHINE_FUNCTIONS = ("machinery", "charioteer")
ITEM_PREFIX = "Item."

# The bounds TroopTraitsBuilder.Build holds a merged value to: TraitValidator (MightMin/Max, ResistMin/Max, ShockMin/Max,
# RamChargeMax, MountWeaknessMax) and MarksmanMath (ReloadMin/Max, AccuracyMin/Max, RangeMin/Max).
_MIGHT = (-90.0, 300.0)
_RESIST = (-300.0, 90.0)
_SHOCK = (-90.0, 300.0)
BOUNDS = {
    "might": {"meleePercent": _MIGHT, "missilePercent": _MIGHT},
    "resist": {"cutPercent": _RESIST, "piercePercent": _RESIST, "bluntPercent": _RESIST, "missilePercent": _RESIST,
               "poisonPercent": _RESIST, "knockdownPercent": _SHOCK, "knockbackPercent": _SHOCK, "dismountPercent": _SHOCK,
               "staggerPercent": _SHOCK, "fearPercent": (-90.0, 75.0)},
    "marksman": {"reloadPercent": (-50.0, 100.0), "accuracyPercent": (-100.0, 90.0), "rangePercent": (0.0, 50.0)},
    "ramCharge": {"damagePercent": (0.0, 500.0)},
    "mountWeakness": {"missilePercent": (0.0, 500.0)},
    "shieldBreak": {"damagePercent": (0.0, 200.0)},
    "terror": {"percent": (0.0, 200.0)},
    "missileWard": {"chance": (0.0, 0.75)},
    # EffectLimits (#1690, #1719); the builder holds the step and the cap apart, so a cap may end under its step and no trait check is made here.
    "bleed": {"step": (0.0, 5.0), "cap": (0.0, 15.0), "seconds": (1.0, 30.0)},
    "puncture": {"step": (0.0, 5.0), "cap": (0.0, 15.0), "seconds": (1.0, 30.0)},
    "sunder": {"step": (0.0, 25.0), "cap": (0.0, 50.0), "seconds": (1.0, 30.0)},
    "stun": {"chance": (0.0, 0.25)},
    "poison": {"damagePerSecond": (0.0, 20.0), "seconds": (1.0, 60.0)},
    "poisonBlade": {"damagePerSecond": (0.0, 20.0), "seconds": (1.0, 60.0)},
    "frenzy": {"belowHealthPercent": (10.0, 90.0)},
}

# The strength values each trait's rows add, each scaled by its side's factor (TraitMerge.cs).
_SCALED_SUMS = {
    "missileWard": ("chance",),
    "armorPiercing": ("share",),
    "might": ("meleePercent", "missilePercent"),
    "resist": ("cutPercent", "piercePercent", "bluntPercent", "missilePercent", "knockdownPercent",
               "knockbackPercent", "dismountPercent", "staggerPercent", "fearPercent", "poisonPercent"),
    "reach": ("knockbackPenetration", "nonTipPercent"),
    "marksman": ("reloadPercent", "accuracyPercent", "rangePercent"),
    "ramCharge": ("damagePercent",),
    "shieldBreak": ("damagePercent",),
    "terror": ("percent",),
}
_AURA_SCALED = ("value", "growthPerMinute", "cap")


@dataclass
class RolesData:
    """The two roles files: the hand-kept tables and the generated troop roles."""
    hand: dict
    troops: dict  # troop id -> {"weight", "function"}

    @property
    def tiers(self) -> dict:
        """SpecialtyConfigReader.ReadTiers: finite numbers from 1.0 to 3.0 only (a bool is not a number)."""
        raw = self.hand.get("specialtyTiers")
        if not isinstance(raw, dict):
            return {}
        return {k: float(v) for k, v in raw.items()
                if not k.startswith("_") and not isinstance(v, bool) and isinstance(v, (int, float))
                and math.isfinite(v) and 1.0 <= v <= 3.0}

    @cached_property
    def unique_troops(self) -> frozenset:
        """UniqueTroopsConfigReader: the ids named under uniqueTroops, read only when the unique tier loads (no factor, no block). A bad row is skipped."""
        block = self.hand.get(UNIQUE_TROOPS)
        if not isinstance(block, dict) or UNIQUE not in self.tiers:
            return frozenset()
        return frozenset(t for culture, ids in block.items() if not culture.startswith("_") and isinstance(ids, list)
                         for t in ids if isinstance(t, str) and t.strip())

    @property
    def assassins(self) -> set:
        block = self.hand.get("assassins") or {}
        return set(block.get("troops") or [])

    def culture(self, culture_id) -> dict:
        return (self.hand.get("cultures") or {}).get(culture_id or "", {}) or {}

    def specialties(self, culture_id) -> dict:
        return dict(self.culture(culture_id).get("specialties") or {})

    @property
    def war_machine_mounts(self) -> frozenset:
        """WarMachineMountReader: the item ids of classifier.mountRoles whose function is machinery or charioteer, without the Item. prefix.
        Keys that start with an underscore are notes; a row that is not an object is skipped."""
        rows = (self.hand.get("classifier") or {}).get("mountRoles")
        if not isinstance(rows, dict):
            return frozenset()
        return frozenset(key[len(ITEM_PREFIX):] if key.startswith(ITEM_PREFIX) else key for key, row in rows.items()
                         if not key.startswith("_") and isinstance(row, dict) and row.get("function") in WAR_MACHINE_FUNCTIONS)


@dataclass
class Resolved:
    """A troop's merged traits and the tiers that reached it."""
    weight: str
    function: str
    traits: dict
    function_tier: str = ""
    weight_tier: str = ""
    assassin: bool = False
    assassin_tier: str = ""
    notes: list = field(default_factory=list)

    @property
    def top_tier(self) -> str:
        tiers = [t for t in (self.function_tier, self.weight_tier) if t in TIER_ORDER]
        return max(tiers, key=TIER_ORDER.index) if tiers else ""


def load_roles(moduledata) -> RolesData:
    folder = Path(moduledata) / ROLES_DIR
    hand = json.loads((folder / HAND_FILE).read_text(encoding="utf-8-sig"))
    generated = json.loads((folder / GENERATED_FILE).read_text(encoding="utf-8-sig"))
    return RolesData(hand=hand, troops=dict(generated.get("troops") or {}))


def _row(table: dict | None, key) -> dict | None:
    """A trait row without its conditional entries and notes: those are never baked in here."""
    if not table or key is None or key not in table:
        return None
    row = table[key] or {}
    return {k: v for k, v in row.items() if k != "conditional" and not k.startswith("_")}


def _scaled(value, factor) -> float:
    return float(value or 0.0) * factor


def _stamina_scaled(value, factor) -> float:
    """TraitMerge.StaminaScaled: a value above 1 becomes 1 + (value - 1) x factor; 1 or below is taken as it is."""
    v = float(value if value is not None else 1.0)
    return 1.0 + (v - 1.0) * factor if v > 1.0 else v


def combine(first: dict | None, first_factor: float, second: dict | None, second_factor: float) -> dict:
    """TraitMerge.Combine: a trait is present when either side has it."""
    a, b = first or {}, second or {}
    out: dict = {}
    for name, keys in _SCALED_SUMS.items():
        if name in a or name in b:
            out[name] = {k: _scaled((a.get(name) or {}).get(k), first_factor)
                         + _scaled((b.get(name) or {}).get(k), second_factor) for k in keys}
    if "chargeImpact" in a or "chargeImpact" in b:
        ca, cb = a.get("chargeImpact"), b.get("chargeImpact")
        speeds = cb if cb is not None else ca
        out["chargeImpact"] = {
            "minSpeed": float(speeds.get("minSpeed", 0.0)), "fullSpeed": float(speeds.get("fullSpeed", 0.0)),
            "damagePercent": _scaled((ca or {}).get("damagePercent"), first_factor)
            + _scaled((cb or {}).get("damagePercent"), second_factor),
            "knockdownChance": _scaled((ca or {}).get("knockdownChance"), first_factor)
            + _scaled((cb or {}).get("knockdownChance"), second_factor)}
    if "bonusVs" in a or "bonusVs" in b:
        ba, bb = a.get("bonusVs") or {}, b.get("bonusVs") or {}
        races: dict = {}
        for row, factor in ((ba, first_factor), (bb, second_factor)):
            for race, pct in (row.get("races") or {}).items():
                races[race] = races.get(race, 0.0) + float(pct) * factor
        out["bonusVs"] = {"mountedPercent": _scaled(ba.get("mountedPercent"), first_factor)
                          + _scaled(bb.get("mountedPercent"), second_factor),
                          "beastPercent": _scaled(ba.get("beastPercent"), first_factor)
                          + _scaled(bb.get("beastPercent"), second_factor), "races": races}
    if "weakTo" in a or "weakTo" in b:
        out["weakTo"] = list(a.get("weakTo") or []) + list(b.get("weakTo") or [])
    if "rallyAura" in a or "rallyAura" in b:
        ra, rb = a.get("rallyAura"), b.get("rallyAura")
        use_first = rb is None or (ra is not None and ra.get("moralePerSecond", 0) > rb.get("moralePerSecond", 0))
        win, factor = (ra, first_factor) if use_first else (rb, second_factor)
        out["rallyAura"] = {"radius": win.get("radius", 0.0), "ceiling": win.get("ceiling", 0.0),
                            "moralePerSecond": _scaled(win.get("moralePerSecond"), factor)}
    if "stamina" in a or "stamina" in b:
        sa, sb = a.get("stamina") or {}, b.get("stamina") or {}
        out["stamina"] = {"pool": _stamina_scaled(sa.get("pool"), first_factor) * _stamina_scaled(sb.get("pool"), second_factor),
                          "regen": _stamina_scaled(sa.get("regen"), first_factor) * _stamina_scaled(sb.get("regen"), second_factor)}
    if "holdNerve" in a or "holdNerve" in b:
        out["holdNerve"] = a.get("holdNerve") is True or b.get("holdNerve") is True
    if "holdBlock" in a or "holdBlock" in b:
        out["holdBlock"] = a.get("holdBlock") is True or b.get("holdBlock") is True
    if "frenzy" in a or "frenzy" in b:
        fa, fb = a.get("frenzy"), b.get("frenzy")
        win = fb if fb is not None else fa
        out["frenzy"] = {"belowHealthPercent": float(win.get("belowHealthPercent", 0.0))}
    if "auras" in a or "auras" in b:
        out["auras"] = [dict(r, **{k: _scaled(r.get(k), f) for k in _AURA_SCALED if k in r})
                        for rows, f in ((a.get("auras") or [], first_factor), (b.get("auras") or [], second_factor))
                        for r in rows]
    for name in ("poison", "poisonBlade"):
        if name in a or name in b:
            pa, pb = a.get(name) or {}, b.get(name) or {}
            out[name] = {"damagePerSecond": _scaled(pa.get("damagePerSecond"), first_factor)
                         + _scaled(pb.get("damagePerSecond"), second_factor),
                         "seconds": max(float(pa.get("seconds", 0.0)), float(pb.get("seconds", 0.0)))}
    for name in ("bleed", "puncture", "sunder"):   # TraitMerge.StackOf (#1690, #1719)
        if name in a or name in b:
            xa, xb = a.get(name) or {}, b.get(name) or {}
            out[name] = {"step": _scaled(xa.get("step"), first_factor) + _scaled(xb.get("step"), second_factor),
                         "cap": _scaled(xa.get("cap"), first_factor) + _scaled(xb.get("cap"), second_factor),
                         "seconds": max(float(xa.get("seconds", 0.0)), float(xb.get("seconds", 0.0)))}
    if "stun" in a or "stun" in b:     # TraitMerge.StunOf (#1690)
        xa, xb = a.get("stun") or {}, b.get("stun") or {}
        out["stun"] = {"chance": _scaled(xa.get("chance"), first_factor) + _scaled(xb.get("chance"), second_factor),
                       "weaponClasses": list(dict.fromkeys([*(xa.get("weaponClasses") or []), *(xb.get("weaponClasses") or [])]))}
    if "setSpear" in a or "setSpear" in b:
        sa, sb = a.get("setSpear"), b.get("setSpear")
        speeds = sb if sb is not None else sa
        out["setSpear"] = {"mountedPercent": _scaled((sa or {}).get("mountedPercent"), first_factor)
                           + _scaled((sb or {}).get("mountedPercent"), second_factor),
                           "rearChance": _scaled((sa or {}).get("rearChance"), first_factor)
                           + _scaled((sb or {}).get("rearChance"), second_factor),
                           "maxOwnSpeed": speeds.get("maxOwnSpeed"), "minClosingSpeed": speeds.get("minClosingSpeed")}
    if "mountWeakness" in a or "mountWeakness" in b:
        # DESIGN_V2 slice 3: never scaled by a culture factor; the larger row wins.
        out["mountWeakness"] = {"missilePercent": max(float((a.get("mountWeakness") or {}).get("missilePercent", 0.0)),
                                                      float((b.get("mountWeakness") or {}).get("missilePercent", 0.0)))}
    return out


def replace(base: dict, overrides: dict | None) -> dict:
    """TraitMerge.Replace: a trait the override names replaces the base's whole."""
    if not overrides:
        return base
    out = dict(base)
    for name, value in overrides.items():
        if not name.startswith("_") and name != "conditional":
            out[name] = value
    return out


def _factor(roles: RolesData, culture: dict, specialties: dict, table: str, role: str | None, forced=None, unique: bool = False):
    """(factor, tier) for one row: the unique tier's factor for a listed troop's function (the highest tier, so the higher of it and
    the culture's), else the tier's factor when specialties names the role, else the old
    factor under functions or weights, else 1. `forced` (role -> factor) replaces all of that: the
    report's "what a factor changes" columns."""
    if role is None:
        return 1.0, ""
    if forced is not None and role in forced:
        return float(forced[role]), ""
    if unique and table == "functions":
        return roles.tiers[UNIQUE], UNIQUE
    tier = specialties.get(role)
    if tier:
        return roles.tiers.get(tier, 1.0), tier
    return float((culture.get(table) or {}).get(role, 1.0)), ""


def resolve(roles: RolesData, troop_id: str, culture_id: str | None, race: str | None,
            specialties: bool = True, assassins: bool = True, forced: dict | None = None) -> Resolved | None:
    """The traits a troop fights with outside any condition. None when it has no generated role.
    With specialties=False the tiers are ignored (the culture's old factors stand); with
    assassins=False the assassin row is left out: the "without" columns of the report."""
    role = roles.troops.get(troop_id)
    if role is None:
        return None
    hand = roles.hand
    weight, function = role.get("weight"), role.get("function")
    culture = roles.culture(culture_id)
    named = roles.specialties(culture_id) if specialties else {}
    scale = float(culture.get("scale", 1.0)) if culture else 1.0
    weight_factor, weight_tier = _factor(roles, culture, named, "weights", weight, forced)
    unique = specialties and troop_id in roles.unique_troops
    function_factor, function_tier = _factor(roles, culture, named, "functions", function, forced, unique)
    function_row = _row(hand.get("functions"), function)
    variants = ((hand.get("functions") or {}).get(function) or {}).get("variants") or {}
    for name in role.get("variants") or []:
        if name in variants:
            # A variant is added to the function row at factor one, before the culture's factor (TroopRoleResolver.RoleTraits).
            function_row = combine(function_row, 1.0, variants[name], 1.0)
    traits = combine(_row(hand.get("weights"), weight), scale * weight_factor,
                     function_row, scale * function_factor)
    shared = ((hand.get("everyFunction") or {}).get("variants") or {}) if function != "beast" else {}
    for name in role.get("variants") or []:
        if name in shared:
            traits = combine(traits, 1.0, shared[name], 1.0)
    out = Resolved(weight=weight, function=function, traits=traits, function_tier=function_tier,
                   weight_tier=weight_tier)
    if assassins and troop_id in roles.assassins:
        block = hand.get("assassins") or {}
        tier = UNIQUE if unique else named.get(ASSASSIN, "")
        factor = roles.tiers.get(tier, 1.0) if tier else 1.0
        out.traits = combine(out.traits, 1.0, _row({"a": block.get("traits") or {}}, "a"), factor)
        if function in SHOOTING_FUNCTIONS and block.get("rangedTraits"):
            out.traits = combine(out.traits, 1.0, _row({"a": block["rangedTraits"]}, "a"), factor)
        out.assassin, out.assassin_tier = True, tier
    out.traits = combine(out.traits, 1.0, _row(hand.get("races"), race), 1.0)
    override = (hand.get("overrides") or {}).get(troop_id) or {}
    out.traits = bounded(replace(out.traits, override.get("traits")))
    return out


def bounded(traits: dict) -> dict:
    """The traits with each value BOUNDS names held inside its bounds, as TroopTraitsBuilder.Build holds it. A row the traits do
    not have stays absent; a value outside the bounds becomes the bound, a float."""
    out = dict(traits)
    for name, keys in BOUNDS.items():
        row = out.get(name)
        if not isinstance(row, dict):
            continue
        fixed = dict(row)
        for key, (low, high) in keys.items():
            value = fixed.get(key)
            if isinstance(value, (int, float)) and not low <= value <= high:
                fixed[key] = float(min(high, max(low, value)))
        out[name] = fixed
    return out
