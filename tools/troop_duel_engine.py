"""The arithmetic of one blow, one defence and one duel, for the troop duel calculator (#1670).

Engine sources are v1.5.7 (pwsh tools/taom-src.ps1 path <Type>); MCMH is
TaleWorlds.MountAndBlade.MissionCombatMechanicsHelper. Pure: no file is read here.

One melee blow, in the engine's order:
  1. Speed: the item's swing speed stat / 4.5454545 x sqrt(progress), or the thrust stat / 11.764706
     (MCMH.cs:573-583). The attacker's own speed adds 0.7 of itself to a swing, 0.5 to a thrust.
  2. Magnitude: the in-mission sampler, five points from min(0.93, ip) to min(0.93, ip + 0.4/length),
     the best of the five (MCMH.cs:585-597; not the tooltip helper, which breaks at 1.0), averaged
     over troop_duel_constants.IMPACT_POINTS. A thrust is CombatStatCalculator's linear energy.
  3. x the skill multiplier (GetWeaponDamageMultiplier), x the weapon's damage factor
     (ConvertBaseAttackMagnitude, MCMH.cs:400-403), held to 0..500 (MCMH.cs:624).
  4. Armour by the region struck, less the attacker's armorPiercing share (CalculateAdjustedArmorForBlow,
     TroopRoleService.PierceArmor), into ComputeRawDamage with the victim's absorbed_damage_ratio
     (DefaultStrikeMagnitudeModel.cs:33-56), x the bone multiplier, ceiling, held to 0..2000 (MCMH.cs:505-520).
  5. The role factors in the order of TroopRoleService.Scale; the race damage-taken row; rounded.
"""
from __future__ import annotations

import math
from dataclasses import dataclass, field

import melee_damage as md
import troop_duel_constants as C

REGIONS = ("head", "body", "arm", "leg")
SKILL_DAMAGE = {"OneHanded": 0.0015, "TwoHanded": 0.0016, "Polearm": 0.0007, "Bow": 0.0011, "Throwing": 0.0006}
# Campaign swing speed per skill point (DefaultSkillEffects via SandboxAgentStatCalculateModel.cs:1209-1242).
CAMPAIGN_SWING_PER_POINT = {"OneHanded": 0.0007, "TwoHanded": 0.0006, "Polearm": 0.0006}
SHIELD_CORRECT_SIDE = 0.70     # managed_core_parameters.xml ShieldCorrectSideBlockDamageMultiplier
BIPEDAL_RELOAD = 0.95          # managed_core_parameters.xml BipedalRangedReloadSpeedMultiplier
MAX_MAGNITUDE = 500.0
MAX_DAMAGE = 2000


@dataclass(frozen=True)
class Mode:
    """A Custom Battle or a campaign battle: what differs between the two (research, checker claims 3-5, 11)."""
    name: str
    charge_per_point: float   # MountChargeDamage = charge x this (Custom 0.01, campaign 0.004)
    shield_damage: float      # CustomAgentApplyDamageModel.cs:296 x1.25; campaign x1

    @property
    def custom(self) -> bool:
        return self.name == "custom"


MODES = {"custom": Mode("custom", 0.01, 1.25), "campaign": Mode("campaign", 0.004, 1.0)}


def compute_raw_damage(damage_type: str, magnitude: float, armour: float, absorbed: float = 1.0) -> float:
    """ComputeRawDamage (DefaultStrikeMagnitudeModel.cs:33-56): melee_damage.armour_reduction times the
    victim's absorbed damage ratio."""
    return md.armour_reduction(damage_type, magnitude, armour) * absorbed


def bone_multiplier(region: str, damage_type: str, human: bool = True, missile: bool = False) -> float:
    """GetDamageMultiplierForBodyPart (SandboxAgentApplyDamageModel.cs:784-838; Custom identical)."""
    if region == "head":
        if damage_type == "Pierce":
            return 1.2 if not human else 2.0 if missile else 1.25
        return 1.2
    if region == "leg":
        return 0.8
    return 1.0 if human else 0.8


def skill_damage_multiplier(skill_class: str, skill: int) -> float:
    """1 + k x skill (DefaultSkillEffects.cs:243-251; Custom :67-96). Crossbow has no branch."""
    return max(0.0, 1.0 + SKILL_DAMAGE.get(skill_class, 0.0) * skill)


def swing_speed_multiplier(mode: Mode, skill_class: str, skill: int) -> float:
    """SwingSpeedMultiplier: Custom 0.93 + 0.0007 x skill for every weapon; the campaign 0.93 plus the
    weapon's own skill effect. The calculator divides the attack cycle by it (native timing: an index)."""
    per = 0.0007 if mode.custom else CAMPAIGN_SWING_PER_POINT.get(skill_class, 0.0)
    return 0.93 + per * skill


def mounted_speed_penalty(riding: int) -> float:
    """The share a rider loses of his swing, thrust and ranged ready speed and of his reload speed: 0.3 - 0.003 x Riding, never
    below 0. Custom: SetMountedWeaponPenaltiesOnAgent (CustomBattleAgentStatCalculateModel.cs:416-428). Campaign: the same
    number through the MountedWeaponSpeedPenalty skill effect (SandboxAgentStatCalculateModel.cs:1250-1268; DefaultSkillEffects
    -0.3 + 0.003 a point, at most 0). Both multiply each speed by one less this; the aim wait time (x one plus this) is not
    modelled, as no aim time is."""
    return max(0.0, 0.3 - 0.003 * riding)


def mounted_inaccuracy_factor(mode: Mode, riding: int) -> float:
    """The factor on a rider's weapon inaccuracy: one plus (15 - 0.15 x Riding) in Custom (CustomBattleAgentStatCalculateModel.cs:
    430-436), one plus (5 - 0.05 x Riding) in the campaign (SandboxAgentStatCalculateModel.cs:1269-1274); one from Riding 100."""
    base, per = (15.0, 0.15) if mode.custom else (5.0, 0.05)
    return 1.0 + max(0.0, base - per * riding)


def ram_factor(traits: dict, mount: Mount | None, shield_up: bool) -> float:
    """TroopRoleService.RamDamage: one plus the rider's ram percent, only for a war machine's mount (Mount.war_machine, the share
    of draws on one), and only for a charge not blocked with a shield (TroopRoleHooks.RamCharge): a raised shield blocks
    SHIELD_BLOCK_SHARE of charges, which take no ram."""
    percent = (traits.get("ramCharge") or {}).get("damagePercent", 0.0)
    if not percent > 0 or mount is None:
        return 1.0
    unblocked = 1.0 - C.SHIELD_BLOCK_SHARE if shield_up else 1.0
    return 1.0 + percent / 100.0 * mount.war_machine * unblocked


def shield_break_factor(traits: dict, missile: bool) -> float:
    """TroopRoleService.ShieldDamage (#1675): one plus the attacker's shield break percent, for a melee blow that a shield
    blocks. A missile takes none (TroopRoleHooks.IsMeleeUsage)."""
    percent = (traits.get("shieldBreak") or {}).get("damagePercent", 0.0)
    return 1.0 + percent / 100.0 if percent > 0 and not missile else 1.0


def reload_factor(mode: Mode, launcher: str, skill: int, reload_percent: float = 0.0) -> float:
    """ReloadSpeed: Custom 0.93 + 0.0007 x the launcher's skill; the campaign 0.93, plus 0.0007 x Crossbow
    for a crossbow; x0.95 on foot (BipedalRangedReloadSpeedMultiplier); x the marksman reload percent."""
    base = 0.93 + (0.0007 * skill if mode.custom or launcher == "Crossbow" else 0.0)
    return base * BIPEDAL_RELOAD * (1.0 + reload_percent / 100.0)


def mission_swing_magnitude(speed_stat: float, length: float, weight: float, inertia: float, com: float,
                            extra_speed: float = 0.0, progress: float | None = None, points=None) -> float:
    """CalculateBaseMeleeBlowMagnitude for a swing (MCMH.cs:582-598), averaged over the impact points. With no progress or
    points given, PROGRESS_EFFECT and IMPACT_POINTS are read when the call is made, so the fit can set them (#1678)."""
    if length <= 0 or speed_stat <= 0:
        return 0.0
    progress = C.PROGRESS_EFFECT if progress is None else progress
    points = C.IMPACT_POINTS if points is None else points
    swing = speed_stat / md.SWING_SPEED_CONST * math.sqrt(progress)
    window = max(0.0, min(0.4 / length, 1.0))
    extra = extra_speed * 0.7
    total = 0.0
    for ip in points:
        lo, hi = min(0.93, ip), min(0.93, ip + window)
        total += max(md.strike_magnitude_swing(swing, lo + i / 4.0 * (hi - lo), weight, length, inertia, com, extra)
                     for i in range(5))
    return total / len(points)


def mission_thrust_magnitude(speed_stat: float, weight: float, extra_speed: float = 0.0,
                             progress: float | None = None) -> float:
    """The thrust branch (MCMH.cs:576-580): the stat / 11.764706, half the attacker's speed added."""
    if speed_stat <= 0:
        return 0.0
    progress = C.PROGRESS_EFFECT if progress is None else progress
    return md.strike_magnitude_thrust(speed_stat / md.THRUST_SPEED_CONST * math.sqrt(progress), weight, extra_speed * 0.5)


def couch_magnitude(weight: float, speed: float) -> float:
    """CombatStatCalculator.CalculateStrikeMagnitudeForPassiveUsage (:53-62): zero under 10."""
    heavy = 20.0 / (speed ** 0.1 if speed > 0 else 1.0) + weight
    mag = md.strike_magnitude_thrust(0.0, heavy, speed * 0.83)
    return 0.0 if mag < 10.0 else mag


def horse_charge_magnitude(speed: float, charge_damage: float, mode: Mode, culture_factor: float = 1.0,
                           dot: float | None = None) -> float:
    """ComputeBlowMagnitudeFromHorseCharge (MCMH.cs:688-697): (v x dot)^2 x dot x MountChargeDamage, where
    MountChargeDamage is charge x 0.01 (Custom) or 0.004 (campaign), times TAOM's culture factor."""
    dot = C.CHARGE_DOT if dot is None else dot
    v = speed * dot
    return v * v * dot * charge_damage * mode.charge_per_point * culture_factor


def missile_speed_share(distance: float) -> float:
    """(v_hit / v_launch)^2 at a distance, under exp(-k x d) drag (MISSILE_DRAG_PER_M)."""
    return math.exp(-2.0 * C.MISSILE_DRAG_PER_M * max(0.0, distance))


def missile_spread(accuracy: float, launcher: str, skill: int, accuracy_percent: float = 0.0) -> float:
    """GetWeaponInaccuracy: (100 - accuracy) x (1 - k x skill) x 0.001, k 0.0009 for a bow, 0.0005 for a
    crossbow (ranged_ladder.py:24-27); the marksman accuracy percent takes its share off."""
    k = 0.0005 if launcher == "Crossbow" else 0.0009
    spread = max(0.0, 100.0 - accuracy) * max(0.0, 1.0 - k * skill) * 0.001
    return spread * max(0.0, 1.0 - accuracy_percent / 100.0)


def hit_chance(spread: float, distance: float) -> float:
    """Share of shots that land: AI_AIM_SHARE, times the share of the spread cone a man fills."""
    cone = spread * distance
    return C.AI_AIM_SHARE * (1.0 if cone <= C.TARGET_RADIUS_M else C.TARGET_RADIUS_M / cone)


@dataclass(frozen=True)
class Strike:
    """One way of hitting: a melee mode, a couched lance, or a missile. magnitude is specialMagnitude."""
    kind: str
    damage_type: str
    magnitude: float
    cycle: float
    weapon_class: str = ""
    against_shield: bool = False   # BonusAgainstShield
    penetrates: bool = False       # an arrow with CanPenetrateShield and MultiplePenetration
    shield_ok: bool = True         # False for a mode whose usage set is requires_no_shield: the shield goes away
    # The attacker's stun when this blow is blocked (StunPeriodAttackerSwing or Thrust). The engine reads it
    # only in GetDefendCollisionResults (MCMH.cs:248), so the cycle leaves it out and a blocked blow adds it.
    stun: float = 0.0
    pause: float = 0.0             # seconds the AI waits before the blow or the shot (MELEE_PAUSE_SECONDS and its siblings)

    @property
    def interval(self) -> float:
        """Seconds from one blow or shot to the next."""
        return self.cycle + self.pause

    @property
    def missile(self) -> bool:
        return self.kind == "missile"

    @property
    def thrust(self) -> bool:
        return self.kind in ("thrust", "couch")


@dataclass(frozen=True)
class Missile:
    strike: Strike          # magnitude at launch, before the distance
    shots: int
    spread: float
    launcher: str           # Bow | Crossbow | Thrown
    launch_speed: float

    @property
    def two_handed(self) -> bool:
        """A bow or a crossbow takes both hands; a thrown weapon takes one."""
        return self.launcher in ("Bow", "Crossbow")


@dataclass(frozen=True)
class Loadout:
    share: float
    foot: tuple = ()        # melee Strikes on foot
    saddle: tuple = ()      # melee Strikes from the saddle (MOUNTED_MELEE_SPEED)
    contact: tuple = ()     # the blow at the charge (couch, or a blow at the mount's speed)
    missile: Missile | None = None
    shield_hp: float = 0.0
    shield_armour: float = 0.0
    # A bow or a crossbow takes both hands: while this loadout shoots, its shield is on the back.
    stows_shield_to_shoot: bool = False
    # The missile shot from the saddle: the rider's reload and spread penalties (mounted_speed_penalty,
    # mounted_inaccuracy_factor) on `missile`. None for a troop that never rides.
    saddle_missile: Missile | None = None


@dataclass(frozen=True)
class Mount:
    hp: float
    armour: float
    speed: float            # m/s
    charge: float           # charge_damage + the harness charge_bonus
    culture_factor: float = 1.0
    # The share of the mounted draws whose mount item is a war machine's (troop_duel_roles.RolesData.war_machine_mounts): the ram and
    # the mount weakness act only on those (TroopRoleService.RamDamage, MountWeaknessPercent).
    war_machine: float = 0.0


@dataclass
class Fighter:
    id: str
    function: str
    health: float
    armour: dict
    loadouts: tuple
    traits: dict = field(default_factory=dict)
    race: str = "human"
    absorbed: float = 1.0
    incoming: float = 1.0
    mount: Mount | None = None
    mounted_share: float = 0.0
    beast: bool = False


def charge_scale(charge: dict, speed: float) -> float:
    lo, hi = charge.get("minSpeed", 0.0), charge.get("fullSpeed", 0.0)
    if not speed > lo:
        return 0.0
    return 1.0 if speed >= hi or hi <= lo else (speed - lo) / (hi - lo)


def _type_percent(resist: dict, damage_type: str) -> float:
    return {"Cut": resist.get("cutPercent", 0.0), "Pierce": resist.get("piercePercent", 0.0),
            "Blunt": resist.get("bluntPercent", 0.0)}.get(damage_type, 0.0)


def _less_by(percent: float) -> float:
    return 1.0 if percent == 0 else max(0.0, 1.0 - percent / 100.0)


def role_factor(attacker: dict, victim: dict, strike: Strike, *, speed: float = 0.0, victim_mounted: bool = False,
                victim_beast: bool = False, victim_race: str = "human", on_mount: bool = False) -> float:
    """TroopRoleService.Scale (TroopRoleService.cs:41-80) for one blow with no aura, rage, bane or dynamic rule:
    damage x charge x (1 + bonus/100) x (1 + weak/100) x might x resist; zero for a negative result only when
    might or resist moved (the conditional clamp, :79). Returned as the factor; scale_damage applies it."""
    melee = not strike.missile
    charge = attacker.get("chargeImpact")
    charge_f = 1.0 + charge["damagePercent"] / 100.0 * charge_scale(charge, speed) if charge and melee else 1.0
    bonus_row = attacker.get("bonusVs") or {}
    bonus = bonus_row.get("mountedPercent", 0.0) if victim_mounted else 0.0
    if victim_beast and bonus_row.get("beastPercent", 0.0) > bonus:
        bonus = bonus_row["beastPercent"]
    if not on_mount:
        bonus += (bonus_row.get("races") or {}).get(victim_race, 0.0)
    weak = 0.0
    if not on_mount:
        for rule in victim.get("weakTo") or []:
            if strike.weapon_class in (rule.get("weaponClasses") or []) and (not rule.get("thrustOnly") or strike.thrust):
                weak += float(rule.get("percent", 0.0))
    might_row = attacker.get("might") or {}
    pct = might_row.get("meleePercent", 0.0) if melee else might_row.get("missilePercent", 0.0)
    might = 1.0 if pct == 0 else max(0.0, 1.0 + pct / 100.0)
    resist = 1.0
    if not on_mount and victim.get("resist"):
        row = victim["resist"]
        resist = _less_by(_type_percent(row, strike.damage_type))
        if not melee:
            resist *= _less_by(row.get("missilePercent", 0.0))
    factor = charge_f * (1.0 + bonus / 100.0) * (1.0 + weak / 100.0) * might * resist
    return factor, (might != 1.0 or resist != 1.0)


def scale_damage(damage: float, factor_and_flag) -> float:
    factor, clamps = factor_and_flag
    scaled = damage * factor
    return 0.0 if scaled < 0 and clamps else scaled


def region_damage(strike: Strike, magnitude: float, attacker: Fighter, victim: Fighter, *, speed: float = 0.0,
                  attacker_traits: dict | None = None, victim_mounted: bool = False, scaled: bool = True,
                  dent: float = 0.0) -> list:
    """Damage of one blow that reaches the victim's body, at each region in the order of HIT_WEIGHTS. scaled=False skips
    the role factors of both sides: the game declines them for a horse charge (TroopRoleHooks.Declined). dent is the percent of
    his armour that earlier blows took (#1690), off what the piercing share leaves (TroopRoleHooks.SunderArmor)."""
    traits = attacker.traits if attacker_traits is None else attacker_traits
    pierce = min(1.0, (traits.get("armorPiercing") or {}).get("share", 0.0))
    factor = (role_factor(traits, victim.traits, strike, speed=speed, victim_mounted=victim_mounted,
                          victim_beast=victim.beast, victim_race=victim.race) if scaled else (1.0, False))
    keep = (1.0 - pierce) * (1.0 - dent / 100.0)
    out = []
    for region, _ in C.HIT_WEIGHTS:
        armour = victim.armour.get(region, 0.0) * keep
        raw = compute_raw_damage(strike.damage_type, magnitude, armour, victim.absorbed)
        dealt = min(MAX_DAMAGE, max(0, math.ceil(raw * bone_multiplier(region, strike.damage_type, True, strike.missile) - 1e-9)))
        out.append(round(scale_damage(dealt, factor) * victim.incoming))
    return out


def flesh_damage(strike: Strike, magnitude: float, attacker: Fighter, victim: Fighter, **how) -> float:
    """Expected damage of one blow that reaches the victim's body: region_damage over HIT_WEIGHTS."""
    return sum(weight * dealt for (_, weight), dealt in zip(C.HIT_WEIGHTS, region_damage(strike, magnitude, attacker, victim, **how)))


def mount_damage(strike: Strike, magnitude: float, attacker: Fighter, victim: Fighter, speed: float = 0.0) -> float:
    """One blow on the victim's animal: its harness armour everywhere, the non-human bone table, no victim
    trait (a mount is never the troop), the attacker's might, charge and mounted bonus; mountWeakness on a missile
    at a war machine's mount (the Mount.war_machine share)."""
    mount = victim.mount
    pierce = min(1.0, (attacker.traits.get("armorPiercing") or {}).get("share", 0.0))
    factor = role_factor(attacker.traits, {}, strike, speed=speed, victim_mounted=True, victim_beast=victim.beast,
                         on_mount=True)
    weak = ((victim.traits.get("mountWeakness") or {}).get("missilePercent", 0.0) * mount.war_machine
            if strike.missile else 0.0)
    total = 0.0
    for region, weight in C.HIT_WEIGHTS:
        raw = compute_raw_damage(strike.damage_type, magnitude, mount.armour * (1.0 - pierce), 1.0)
        dealt = min(MAX_DAMAGE, max(0, math.ceil(raw * bone_multiplier(region, strike.damage_type, False, strike.missile) - 1e-9)))
        total += weight * round(scale_damage(dealt, factor) * (1.0 + weak / 100.0))
    return total


def shield_damage(strike: Strike, magnitude: float, shield_armour: float, mode: Mode, factor: float = 1.0) -> float:
    """ComputeBlowDamageOnShield (MCMH.cs:525-571), every block on the correct side, then Custom's x1.25 and the
    role's shield break factor (shield_break_factor), which the model chain applies before the engine takes the whole
    part once (MCMH.cs:568-569)."""
    dmg = compute_raw_damage(strike.damage_type, magnitude, shield_armour, 1.0)
    if strike.missile:
        dmg *= {"Javelin": 0.5, "ThrowingAxe": 0.3}.get(strike.weapon_class, 0.5 if strike.penetrates else 0.15)
    else:
        dmg *= 0.5 if strike.damage_type == "Pierce" else 0.7
    if strike.against_shield:
        dmg *= 2.0
    return float(int(dmg * SHIELD_CORRECT_SIDE * mode.shield_damage * factor)) if dmg > 0 else 0.0
