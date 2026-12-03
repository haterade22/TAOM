"""Loaders for the troop duel calculator (#1670): troops, items, monsters, and the Fighter each becomes.

Reused: rebalance_troops.troop_battle_rows (a troop's battle sets as the deserializer builds them),
melee_catalogue and taom_schema.price_placeholders (crafted melee weapons through the modules' XSLT),
taom_schema.build_item_armour_stats (armour by region), ranged_ladder.default_item_roots (the item
roots). New here: one reader of every non-crafted <Item> for shields, horses, harness, launchers,
ammunition, thrown weapons and plain melee weapons, and a reader of the race Monsters.

Kits: the engine draws each slot from an independently chosen battle set (.claude/rules/troops.md),
so armour is the mean of each slot over the sets, summed by region (Equipment.Get*ArmorSum), and the
weapon slots are enumerated as combinations (LOADOUT_ENUM_CAP, MAX_LOADOUTS).
"""
from __future__ import annotations

import itertools
import json
import re
import xml.etree.ElementTree as ET
from collections import Counter
from dataclasses import dataclass, field, replace
from pathlib import Path

import melee_damage as md
import ranged_ladder as rl
import rebalance_troops as rb
import taom_schema as ts
import troop_duel_constants as C
import troop_duel_engine as E

WEAPON_SLOTS = ("Item0", "Item1", "Item2", "Item3")
ARMOUR_SLOTS = ("Head", "Body", "Leg", "Gloves", "Cape")
REGION_ATTRS = {"head": "head_armor", "body": "body_armor", "arm": "arm_armor", "leg": "leg_armor"}
MELEE_CLASSES = {"OneHandedSword": "OneHanded", "OneHandedAxe": "OneHanded", "Mace": "OneHanded",
                 "Dagger": "OneHanded", "Pick": "OneHanded", "TwoHandedSword": "TwoHanded",
                 "TwoHandedAxe": "TwoHanded", "TwoHandedMace": "TwoHanded", "OneHandedPolearm": "Polearm",
                 "TwoHandedPolearm": "Polearm", "LowGripPolearm": "Polearm"}
THROWN_CLASSES = {"Javelin", "ThrowingAxe", "ThrowingKnife", "Stone"}
TWO_HANDED_SWINGS = {"TwoHandedSword", "TwoHandedAxe", "TwoHandedMace", "TwoHandedPolearm"}
# WeaponComponentData.SetDamageFactors for a non-crafted melee weapon: blunt 1, cut 0.5, pierce 0.4, x0.8.
PLAIN_FACTOR = {"Blunt": 0.8, "Cut": 0.4, "Pierce": 0.32}
_ITEM_HINT = re.compile(rb"<Item\b")


@dataclass(frozen=True)
class ItemRec:
    id: str
    type: str
    weight: float
    weapons: tuple = ()     # each a dict of the <Weapon> attributes plus "flags"
    horse: dict | None = None
    armor: dict | None = None


@dataclass
class TroopRec:
    id: str
    name: str
    culture: str
    level: int
    race: str
    group: str
    skills: dict
    rows: list


@dataclass
class World:
    """Everything a Fighter is built from, loaded once."""
    items: dict
    armour: dict
    priced: dict
    monsters: dict
    race_rows: dict
    charge_factors: dict
    stun: tuple
    usage_flags: dict = field(default_factory=dict)
    unpriced: Counter = field(default_factory=Counter)
    # The item ids of the war machines' mounts (troop_duel_roles.RolesData.war_machine_mounts); troop_duel.run sets them.
    war_machine_mounts: frozenset = frozenset()


def _num(raw, default=0.0) -> float:
    try:
        return float(raw)
    except (TypeError, ValueError):
        return default


def load_items(roots) -> dict:
    """id -> ItemRec for every <Item> (not CraftedItem) under the roots; the first definition wins."""
    out: dict = {}
    for root in roots:
        root = Path(root)
        if not root.exists():
            continue
        for path in sorted(root.rglob("*.xml")):
            raw = path.read_bytes()
            if not _ITEM_HINT.search(raw):
                continue
            try:
                tree = ET.fromstring(raw)
            except ET.ParseError:
                continue
            for node in tree.iter("Item"):
                iid = node.get("id")
                if not iid or iid in out:
                    continue
                weapons, horse, armor = [], None, None
                for w in node.iter("Weapon"):
                    attrs = dict(w.attrib)
                    flags = w.find("WeaponFlags")
                    attrs["flags"] = frozenset(k for k, v in (flags.attrib.items() if flags is not None else ())
                                               if v.lower() != "false")
                    weapons.append(attrs)
                h = node.find("./ItemComponent/Horse")
                if h is not None:
                    horse = dict(h.attrib)
                a = node.find("./ItemComponent/Armor")
                if a is not None:
                    armor = dict(a.attrib)
                out[iid] = ItemRec(iid, node.get("Type", ""), _num(node.get("weight")), tuple(weapons), horse, armor)
    return out


def load_monsters(game_modules) -> dict:
    """monster id -> (hit_points, absorbed_damage_ratio) from every Modules/*/ModuleData monster file. The first definition of
    an id wins; a base_monster is resolved after every file is read, so a base defined in a later file counts. A loop of bases
    reads as no base (0 hit points, ratio 1)."""
    rows: dict = {}
    base = Path(game_modules)
    paths = sorted(base.glob("*/ModuleData/monsters.xml")) + sorted(base.glob("*/ModuleData/Monsters/**/*.xml"))
    for path in paths:
        try:
            root = ET.parse(path).getroot()
        except (ET.ParseError, OSError):
            continue
        for m in root.iter("Monster"):
            mid = m.get("id")
            if mid and mid not in rows:
                rows[mid] = m
    out: dict = {}

    def resolve(mid, seen):
        if mid in out:
            return out[mid]
        m = rows.get(mid)
        if m is None or mid in seen:
            return (0.0, 1.0)
        parent = resolve((m.get("base_monster") or "").replace("Monster.", ""), seen | {mid})
        out[mid] = (_num(m.get("hit_points"), parent[0]), _num(m.get("absorbed_damage_ratio"), parent[1]))
        return out[mid]

    for mid in rows:
        resolve(mid, frozenset())
    return out


def load_combat_config(moduledata) -> tuple[dict, dict]:
    """(race rows, charge factors by culture) from combat_mechanics/combat_mechanics_config.json."""
    path = Path(moduledata) / "combat_mechanics" / "combat_mechanics_config.json"
    if not path.is_file():
        return {}, {}
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    charge = data.get("chargeDamage") or {}
    factors = dict(charge.get("cultureMultipliers") or {}) if charge.get("enabled", True) else {}
    return dict(data.get("raceModifiers") or {}), factors


def load_troops(moduledata, ids) -> dict:
    """id -> TroopRec for the given ids: troops/ first, then every other character file."""
    md_dir = Path(moduledata)
    want, out = set(ids), {}
    paths = sorted((md_dir / "troops").glob("*.xml"))
    rest = [p for p in sorted(md_dir.rglob("*.xml")) if p.parent.name != "troops" and "Languages" not in p.parts]
    for path in paths + rest:
        if not want - set(out):
            break
        if path in rest and b"NPCCharacter" not in path.read_bytes():
            continue
        try:
            root = ET.parse(path).getroot()
        except ET.ParseError:
            continue
        for npc in root.iter("NPCCharacter"):
            tid = npc.get("id")
            if tid not in want or tid in out:
                continue
            rows, _ = rb.troop_battle_rows(npc)
            skills = {s.get("id", ""): int(_num(s.get("value"))) for s in npc.findall("./skills/skill")}
            out[tid] = TroopRec(tid, rl.display_name(npc.get("name")), (npc.get("culture") or "").replace("Culture.", ""),
                                int(_num(npc.get("level"), 1)), npc.get("race") or "human",
                                npc.get("default_group") or "Infantry", skills, [row for _, row in rows])
    return out


def region_armour(rows, armour: dict) -> dict:
    """Head, body, arm and leg armour: each armour slot's mean over the battle sets, summed by region."""
    out = {r: 0.0 for r in REGION_ATTRS}
    if not rows:
        return out
    for slot in ARMOUR_SLOTS:
        for region, attr in REGION_ATTRS.items():
            out[region] += sum((armour.get(row.get(slot) or "") or {}).get(attr, 0) for row in rows) / len(rows)
    return out


def slot_options(rows, slots) -> list:
    """For each slot, Counter of item id (or "") over the battle sets."""
    return [Counter(row.get(s) or "" for row in rows) for s in slots]


def weapon_combos(rows) -> list:
    """[(share, {slot: item})] over independent weapon slots, or the sets as written past the cap."""
    opts = slot_options(rows, WEAPON_SLOTS)
    size = 1
    for c in opts:
        size *= len(c)
    n = len(rows)
    if size > C.LOADOUT_ENUM_CAP:
        return [(1.0 / n, {s: row.get(s) or "" for s in WEAPON_SLOTS}) for row in rows]
    out = []
    for combo in itertools.product(*[sorted(c.items()) for c in opts]):
        share = 1.0
        for _, count in combo:
            share *= count / n
        out.append((share, {s: item for s, (item, _) in zip(WEAPON_SLOTS, combo)}))
    return out


def _skill_class(cls: str) -> str:
    return MELEE_CLASSES.get(cls) or ts.WEAPON_CLASS_TO_SKILL.get(cls, "")


def _swing_share(cls: str) -> float:
    return C.TWO_HANDED_SWING_SHARE if cls in TWO_HANDED_SWINGS else 1.0


def as_the_ai_strikes(strikes) -> list:
    """The strikes of one weapon the AI makes when it stands and fights: no thrust of a grip that has a swing. Measured on recorded
    battles (#1678): the damage of a landed blow is the swing's, also where the thrust is faster."""
    swings = {(s.weapon_class, s.shield_ok) for s in strikes if s.kind == "swing"}
    return [s for s in strikes if s.kind != "thrust" or (s.weapon_class, s.shield_ok) not in swings]


def crafted_strikes(priced, skills, mode, stun, shield: bool, extra: float = 0.0) -> list:
    """Each mode's cycle without the attacker's stun and the AI's pause; the Strike carries both."""
    p = priced.with_shield() if shield else priced
    out = []
    for kind, usage in (("swing", p.swing_usage), ("thrust", p.thrust_usage)):
        if usage is None:
            continue
        s, cls = usage.stats, usage.class_template or priced.item.template
        sk = _skill_class(cls) or _skill_class(priced.item.template)
        mult = E.skill_damage_multiplier(sk, skills.get(sk, 0))
        speed = E.swing_speed_multiplier(mode, sk, skills.get(sk, 0))
        if kind == "swing" and s.raw_swing_speed > 0:
            mag = E.mission_swing_magnitude(s.swing_speed, s.reach, s.weight, s.inertia, s.center_of_mass, extra)
            out.append(E.Strike("swing", s.swing_type or "Cut", min(E.MAX_MAGNITUDE, mag * mult * s.swing_factor) * _swing_share(cls),
                                md.swing_cycle_time(s.raw_swing_speed, 0.0) / speed, cls,
                                "BonusAgainstShield" in s.flags, shield_ok=usage.shield_ok, stun=stun[0],
                                pause=C.MELEE_PAUSE_SECONDS))
        elif kind == "thrust" and s.raw_thrust_speed > 0:
            mag = E.mission_thrust_magnitude(s.thrust_speed, s.weight, extra)
            out.append(E.Strike("thrust", s.thrust_type or "Pierce", min(E.MAX_MAGNITUDE, mag * mult * s.thrust_factor),
                                md.thrust_cycle_time(s.raw_thrust_speed, 0.0) / speed, cls,
                                "BonusAgainstShield" in s.flags, shield_ok=usage.shield_ok, stun=stun[1],
                                pause=C.MELEE_PAUSE_SECONDS))
    return out


def _plain_shield_ok(w: dict, usage_flags: dict) -> bool:
    """A <Weapon> a shield allows: its usage set is not requires_no_shield; with no usage set, a one-handed class."""
    usage = w.get("item_usage", "")
    if usage:
        return "requires_no_shield" not in usage_flags.get(usage, frozenset())
    return MELEE_CLASSES[w.get("weapon_class", "")] != "TwoHanded" and w.get("weapon_class") != "TwoHandedPolearm"


def plain_strikes(item: ItemRec, skills, mode, stun, shield: bool, usage_flags: dict, extra: float = 0.0) -> list:
    """A non-crafted melee weapon: the engine's physics with inertia 0.05 x weight, the centre of mass
    at half the length and the damage factor of its swing type (WeaponComponentData.cs:367, 466-499).
    With a shield, the first <Weapon> a shield allows; when none does, the first one, tagged not shield_ok
    (the bearer puts the shield away to use it). The cycle leaves out the stun and the AI's pause; the Strike carries both."""
    melee = [w for w in item.weapons if w.get("weapon_class", "") in MELEE_CLASSES]
    if not melee:
        return []
    w = next((x for x in melee if _plain_shield_ok(x, usage_flags)), melee[0]) if shield else melee[0]
    ok = _plain_shield_ok(w, usage_flags)
    out = []
    cls = w.get("weapon_class", "")
    length = _num(w.get("weapon_length")) * 0.01
    sk = MELEE_CLASSES[cls]
    mult = E.skill_damage_multiplier(sk, skills.get(sk, 0))
    speed = E.swing_speed_multiplier(mode, sk, skills.get(sk, 0))
    swing_type = w.get("swing_damage_type", "Blunt")
    factor = PLAIN_FACTOR.get(swing_type, 0.8)
    flags = w.get("flags", frozenset())
    if _num(w.get("swing_damage")) > 0 and _num(w.get("speed_rating")) > 0:
        mag = E.mission_swing_magnitude(_num(w.get("speed_rating")), length, item.weight, 0.05 * item.weight,
                                        length * 0.5, extra)
        out.append(E.Strike("swing", swing_type, min(E.MAX_MAGNITUDE, mag * mult * factor) * _swing_share(cls),
                            md.swing_cycle_time(_num(w.get("speed_rating")) / md.SWING_SPEED_CONST, 0.0) / speed,
                            cls, "BonusAgainstShield" in flags, shield_ok=ok, stun=stun[0], pause=C.MELEE_PAUSE_SECONDS))
    if _num(w.get("thrust_damage")) > 0 and _num(w.get("thrust_speed")) > 0:
        mag = E.mission_thrust_magnitude(_num(w.get("thrust_speed")), item.weight, extra)
        out.append(E.Strike("thrust", w.get("thrust_damage_type", "Pierce"), min(E.MAX_MAGNITUDE, mag * mult * factor),
                            md.thrust_cycle_time(_num(w.get("thrust_speed")) / md.THRUST_SPEED_CONST, 0.0) / speed,
                            cls, "BonusAgainstShield" in flags, shield_ok=ok, stun=stun[1], pause=C.MELEE_PAUSE_SECONDS))
    return out


def _missile(world: World, combo: dict, skills, traits, mode):
    """The loadout's launcher with its ammunition, or a thrown weapon: the first thrown item's class, with the stacks of
    every item of that class. A launcher with no ammunition is passed over."""
    items = [world.items.get(i) for i in combo.values() if i]
    marks = traits.get("marksman") or {}
    for it in items:
        if it is None or not it.weapons or it.weapons[0].get("weapon_class") not in ("Bow", "Crossbow"):
            continue
        w = it.weapons[0]
        launcher = w["weapon_class"]
        ammo_cls = "Arrow" if launcher == "Bow" else "Bolt"
        ammo = [a for a in items if a and a.weapons and a.weapons[0].get("weapon_class") == ammo_cls]
        if not ammo:
            continue
        aw = ammo[0].weapons[0]
        skill = skills.get(launcher, 0)
        mult = E.skill_damage_multiplier(launcher, skill)
        total = (_num(w.get("thrust_damage")) + _num(aw.get("thrust_damage"))) * mult
        shot = C.BOW_SHOT_SECONDS if launcher == "Bow" else C.CROSSBOW_SHOT_SECONDS
        rate = E.reload_factor(mode, launcher, skill, marks.get("reloadPercent", 0.0)) / (0.93 * E.BIPEDAL_RELOAD)
        cycle = shot * C.SPEED_RATING_REF / max(1.0, _num(w.get("speed_rating"), C.SPEED_RATING_REF)) / rate
        flags = aw.get("flags", frozenset())
        strike = E.Strike("missile", aw.get("thrust_damage_type", "Pierce"), min(E.MAX_MAGNITUDE, total), cycle,
                          ammo_cls, False, "CanPenetrateShield" in flags and "MultiplePenetration" in flags,
                          pause=C.BOW_PAUSE_SECONDS if launcher == "Bow" else C.CROSSBOW_PAUSE_SECONDS)
        shots = int(sum(_num(a.weapons[0].get("stack_amount")) for a in ammo))
        spread = E.missile_spread(_num(w.get("accuracy"), 100), launcher, skill, marks.get("accuracyPercent", 0.0))
        return E.Missile(strike, shots, spread, launcher, _num(w.get("missile_speed")))
    for it in items:
        if it is None or not it.weapons or it.weapons[0].get("weapon_class") not in THROWN_CLASSES:
            continue
        w = it.weapons[0]
        skill = skills.get("Throwing", 0)
        total = _num(w.get("thrust_damage")) * E.skill_damage_multiplier("Throwing", skill)
        cycle = C.THROW_SECONDS * C.SPEED_RATING_REF / max(1.0, _num(w.get("speed_rating"), C.SPEED_RATING_REF))
        strike = E.Strike("missile", w.get("thrust_damage_type", "Pierce"), min(E.MAX_MAGNITUDE, total), cycle,
                          w["weapon_class"], pause=C.THROW_PAUSE_SECONDS)
        spread = E.missile_spread(_num(w.get("accuracy"), 100), "Thrown", skill, marks.get("accuracyPercent", 0.0))
        shots = sum(int(_num(x.weapons[0].get("stack_amount"), 1)) for x in items
                    if x is not None and x.weapons and x.weapons[0].get("weapon_class") == w["weapon_class"])
        return E.Missile(strike, shots, spread, "Thrown", _num(w.get("missile_speed")))
    return None


def _in_the_saddle(strikes, penalty: float) -> list:
    """The strikes a rider makes, each cycle over one less the mounted speed penalty; a couched lance is passive and keeps
    its cycle, and the AI's pause is no part of a swing."""
    if penalty <= 0:
        return list(strikes)
    return [s if s.kind == "couch" else replace(s, cycle=s.cycle / (1.0 - penalty)) for s in strikes]


def _saddle_missile(missile, penalty: float, inaccuracy: float):
    """The missile shot from the saddle: the reload over one less the speed penalty, the spread times the inaccuracy factor."""
    if missile is None:
        return None
    if penalty <= 0 and inaccuracy == 1.0:
        return missile
    return replace(missile, strike=replace(missile.strike, cycle=missile.strike.cycle / (1.0 - penalty)),
                   spread=missile.spread * inaccuracy)


def build_loadouts(world: World, troop: TroopRec, traits: dict, mode, mount_speed: float) -> tuple:
    """The MAX_LOADOUTS most likely weapon loadouts. A rider's saddle and contact blows and his saddle missile take the
    mounted penalties of his Riding skill (E.mounted_speed_penalty, E.mounted_inaccuracy_factor). On foot and in the saddle a
    weapon gives the strikes as_the_ai_strikes leaves; the contact blow of a charge keeps all. A troop with no battle set has
    one empty loadout."""
    riding = troop.skills.get("Riding", 0)
    penalty = E.mounted_speed_penalty(riding)
    inaccuracy = E.mounted_inaccuracy_factor(mode, riding)
    merged: dict = {}
    for share, combo in weapon_combos(troop.rows):
        shield = next((world.items[i] for i in combo.values() if i in world.items and world.items[i].type == "Shield"), None)
        foot, saddle, contact = [], [], []
        for slot in WEAPON_SLOTS:
            iid = combo[slot]
            if not iid:
                continue
            if iid in world.priced:
                p = world.priced[iid]
                foot += as_the_ai_strikes(crafted_strikes(p, troop.skills, mode, world.stun, shield is not None))
                if mount_speed > 0:
                    saddle += as_the_ai_strikes(crafted_strikes(p, troop.skills, mode, world.stun, shield is not None,
                                                                C.MOUNTED_MELEE_SPEED))
                    contact += crafted_strikes(p, troop.skills, mode, world.stun, shield is not None, mount_speed)
                    if any("couch" in u.features for u in p.usages):
                        contact += _couch(p, troop.skills, mount_speed, world.stun)
            elif iid in world.items:
                it = world.items[iid]
                foot += as_the_ai_strikes(plain_strikes(it, troop.skills, mode, world.stun, shield is not None, world.usage_flags))
                if mount_speed > 0:
                    saddle += as_the_ai_strikes(plain_strikes(it, troop.skills, mode, world.stun, shield is not None,
                                                              world.usage_flags, C.MOUNTED_MELEE_SPEED))
                    contact += plain_strikes(it, troop.skills, mode, world.stun, shield is not None, world.usage_flags,
                                             mount_speed)
            else:
                world.unpriced[iid] += 1
        missile = _missile(world, combo, troop.skills, traits, mode)
        sw = shield.weapons[0] if shield and shield.weapons else {}
        key = (tuple(foot), tuple(_in_the_saddle(saddle, penalty)), tuple(_in_the_saddle(contact, penalty)), missile,
               _num(sw.get("hit_points")), _num(sw.get("body_armor")),
               _saddle_missile(missile, penalty, inaccuracy) if mount_speed > 0 else None)
        merged[key] = merged.get(key, 0.0) + share
    top = sorted(merged.items(), key=lambda kv: -kv[1])[:C.MAX_LOADOUTS]
    if not top:
        return (E.Loadout(1.0),)
    total = sum(s for _, s in top) or 1.0
    return tuple(E.Loadout(s / total, *k[:6], saddle_missile=k[6]) for k, s in top)


def _couch(p, skills, speed, stun) -> list:
    usage = next(u for u in p.usages if "couch" in u.features)
    s = usage.stats
    mult = E.skill_damage_multiplier("Polearm", skills.get("Polearm", 0))
    mag = E.couch_magnitude(s.weight, speed) * mult * s.thrust_factor
    if mag <= 0:
        return []
    return [E.Strike("couch", s.thrust_type or "Pierce", min(E.MAX_MAGNITUDE, mag), md.thrust_cycle_time(s.raw_thrust_speed, 0.0),
                     usage.class_template or p.item.template, shield_ok=usage.shield_ok, stun=stun[1],
                     pause=C.MELEE_PAUSE_SECONDS)]


def build_mount(world: World, troop: TroopRec) -> tuple:
    """(Mount or None, share of draws that are mounted): the mean over the Horse and HorseHarness options, and the share of
    the mounted draws on a war machine's mount (world.war_machine_mounts)."""
    rows = troop.rows
    if not rows:
        return None, 0.0
    horses = [world.items.get(r.get("Horse") or "") for r in rows]
    mounted = [h for h in horses if h is not None and h.horse is not None]
    if not mounted:
        return None, 0.0
    harness = [world.items.get(r.get("HorseHarness") or "") for r in rows]
    harn = [h.armor or {} if h else {} for h in harness]
    h_arm = sum(_num(a.get("body_armor")) for a in harn) / len(harn)
    h_speed = sum(_num(a.get("speed_bonus")) for a in harn) / len(harn)
    h_charge = sum(_num(a.get("charge_bonus")) for a in harn) / len(harn)
    hp = sum(world.monsters.get((h.horse.get("monster") or "").replace("Monster.", ""), (200.0, 1.0))[0]
             + _num(h.horse.get("extra_health")) for h in mounted) / len(mounted)
    speed = sum(_num(h.horse.get("speed")) for h in mounted) / len(mounted)
    charge = sum(_num(h.horse.get("charge_damage")) for h in mounted) / len(mounted)
    war = sum(1 for h in mounted if h.id in world.war_machine_mounts) / len(mounted)
    mount = E.Mount(hp, h_arm, C.MOUNT_SPEED_PER_POINT * (2.0 + speed + h_speed), charge + h_charge,
                    float(world.charge_factors.get(troop.culture, 1.0)), war)
    return mount, len(mounted) / len(rows)


def health_of(world: World, troop: TroopRec, mode) -> float:
    """Custom Battle: the race Monster's hit_points (BasicCharacterObject.cs:252-255). Campaign: 100, or the
    race's baseHitPoints (TaomCharacterStatsModel; RaceCombatModifiersResolver.BaseHitPointsBonus)."""
    if mode.custom:
        return world.monsters.get(troop.race, (100.0, 1.0))[0] or 100.0
    base = _num((world.race_rows.get(troop.race) or {}).get("baseHitPoints"))
    return base if base > 0 else 100.0


def build_fighter(world: World, troop: TroopRec, resolved, mode) -> E.Fighter:
    mount, share = build_mount(world, troop)
    loadouts = build_loadouts(world, troop, resolved.traits, mode, mount.speed if mount else 0.0)
    race_row = world.race_rows.get(troop.race) or {}
    return E.Fighter(troop.id, resolved.function, health_of(world, troop, mode), region_armour(troop.rows, world.armour),
                     loadouts, resolved.traits, troop.race, world.monsters.get(troop.race, (100.0, 1.0))[1] or 1.0,
                     _num(race_row.get("incomingDamageMultiplier"), 1.0), mount, share, resolved.function == "beast")


def thrown_items(cat) -> dict:
    """id -> ItemRec for each crafted thrown weapon, priced as Crafting.CalculateMissileDamage does
    (Crafting.cs:383-400): a javelin 9 x its thrown thrust, a throwing knife 3.3 x, a throwing axe 2 x its
    swing; accuracy 92, 95, 93 and missile speed 3.6, 3.9, 3.2 x the thrust speed (:155-179, :449-462).
    The stack is THROWN_STACK: the blade's stack_amount is not read."""
    import melee_catalogue as mc
    out = {}
    for iid, item in cat.items.items():
        if item.template not in mc.THROWN_TEMPLATES:
            continue
        template = cat.templates.get(item.template)
        desc = next((d for d in mc.matching_descriptions(cat, item)
                     if d.weapon_class in ("Javelin", "ThrowingAxe", "ThrowingKnife")), None)
        if template is None or desc is None:
            continue
        try:
            s = md.compute(mc.elements_for(cat, item), template.build_order, mc.weapon_flags(cat, item, desc))
        except md.MeleeDamageError:
            continue
        thrown = md.strike_magnitude_thrust(s.raw_thrust_speed, s.weight, 0.0, is_thrown=True) * s.thrust_factor
        cls = desc.weapon_class
        damage = {"Javelin": thrown * 9.0, "ThrowingKnife": thrown * 3.3}.get(cls, s.swing_damage * 2.0)
        weapon = {"weapon_class": cls, "thrust_damage": str(damage),
                  "thrust_damage_type": s.swing_type if cls == "ThrowingAxe" else s.thrust_type or "Pierce",
                  "accuracy": {"Javelin": "92", "ThrowingAxe": "93"}.get(cls, "95"),
                  "missile_speed": str(s.raw_thrust_speed * {"Javelin": 3.6, "ThrowingAxe": 3.2}.get(cls, 3.9)),
                  "stack_amount": str(C.THROWN_STACK), "speed_rating": str(s.thrust_speed), "flags": frozenset()}
        out[iid] = ItemRec(iid, "Thrown", s.weight, (weapon,))
    return out


def load_world(game_modules, moduledata) -> World:
    import melee_catalogue as mc
    modules = Path(game_modules)
    roots = rl.default_item_roots(modules, moduledata)
    cat = mc.load(modules)
    priced, _ = mc.price_all(cat)
    ph, _ = ts.price_placeholders(cat, Path(moduledata) / ts.PLACEHOLDER_DIR)
    priced.update(ph)
    races, charge = load_combat_config(moduledata)
    items = load_items(roots)
    for iid, rec in thrown_items(cat).items():
        items.setdefault(iid, rec)
    return World(items=items, armour=ts.build_item_armour_stats(roots), priced=priced,
                 monsters=load_monsters(modules), race_rows=races, charge_factors=charge,
                 stun=mc.load_combat_parameters(modules), usage_flags=mc.load_usage_flags(modules))
