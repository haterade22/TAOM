using System.Collections.Generic;
using TAOM.Features.CombatMechanics.Domain;

namespace TAOM.Features.CombatMechanics;

// Constants sourced from the clean-room spec (the combat-mechanics spec).
// Deserialized with ObjectCreationHandling.Replace so a JSON list/dict REPLACES the compiled
// default instead of Json.NET's append-merge (which would duplicate list entries).
public class CombatMechanicsConfig
{
    public bool Enabled { get; set; } = true;
    public CrushThroughConfig CrushThrough { get; set; } = new CrushThroughConfig();
    public ChargeKnockdownConfig ChargeKnockdown { get; set; } = new ChargeKnockdownConfig();
    public ChargeDamageConfig ChargeDamage { get; set; } = new ChargeDamageConfig();
    public CreatureCombatConfig Creatures { get; set; } = new CreatureCombatConfig();
    public ShieldPenetrationConfig ShieldPenetration { get; set; } = new ShieldPenetrationConfig();
    public ShieldBashConfig ShieldBash { get; set; } = new ShieldBashConfig();
    public CleavingBlowsConfig CleavingBlows { get; set; } = new CleavingBlowsConfig();
    public TrollStrikesConfig TrollStrikes { get; set; } = new TrollStrikesConfig();

    // Keyed by race NAME (precedent: raceage/race_age_config.json). Keys are validated against
    // IRaceManager.IsValidRaceName lazily (RaceCombatModifiersResolver) because the race registry
    // is engine state unavailable at provider construction.
    // The Ctb bonuses are added to the weapon-skill gap (CrushThroughService), so they were scaled
    // by 260/390 with the skill window (#343): dwarf 15 to 10, elf and Sauron 20 to 13.
    public Dictionary<string, RaceCombatModifiers> RaceModifiers { get; set; } = new Dictionary<string, RaceCombatModifiers>
    {
        ["dwarf"] = new RaceCombatModifiers { CtbDefenseBonus = 10f, KnockdownResistanceMultiplier = 2.5f, StaggerThresholdMultiplier = 1.5f },
        ["elf"] = new RaceCombatModifiers { CtbAttackBonus = 13f, RemoveNonOverheadPenalty = true },
        // Sauron (lord_1_17) was race "elf" until #321 split him into his own race; the CTB/overhead
        // baseline mirrors elf so the split dropped nothing. On top: charge-knockdown resistance above
        // the dwarf ceiling (2.5) and the strongest swing-energy bias (orc 0.15) — the 1.40-scale
        // Dark Lord keeps elf Monster weight 80, so the resistance row is what stops horse-bowling.
        ["sauron"] = new RaceCombatModifiers { CtbAttackBonus = 13f, RemoveNonOverheadPenalty = true, KnockdownResistanceMultiplier = 3.0f, SwingEnergyBonusFactor = 0.20f },
        ["orc"] = new RaceCombatModifiers { SwingEnergyBonusFactor = 0.15f },
        // #610: uruk-hai lost their 1.25 knockdown row (vanilla parity with the other orc-kind).
        ["uruk_hai"] = new RaceCombatModifiers { SwingEnergyBonusFactor = 0.10f },
        // #610: trolls share weight 160 with uruks, so once the weight term stops protecting the
        // heavy victims (MinPenetrationFactor 1.0) the race row is what keeps a troll on its feet
        // against a horse: 4.0 puts the threshold far above any horse charge; a mumak is Branch A.
        ["cave_troll"] = new RaceCombatModifiers { KnockdownResistanceMultiplier = 4.0f, BaseHitPoints = 1000, IncomingDamageMultiplier = 0.5f },
        ["hill_troll"] = new RaceCombatModifiers { KnockdownResistanceMultiplier = 4.0f, BaseHitPoints = 1000, IncomingDamageMultiplier = 0.5f },
    };
}

public class CrushThroughConfig
{
    public bool SkillBasedEnabled { get; set; } = true;

    // Extra-CTB path only; the engine's base 58f overhead path is untouched (falls through to base).
    public float ExtraCrushThroughEnergyThreshold { get; set; } = 25f;
    // Weapon-skill gap, in troop skill points: scaled by 260/390 when the troop curve's top fell
    // to vanilla's 260 (#343), so a tier gap leaves the dead zone and reaches the full chance at
    // the same place. The window shrank from 170 points to 115, and SkillCurveExponent grew by
    // 170/115 with it, so the curve has the same shape over the new window.
    public int SkillDeadZone { get; set; } = 20;
    public int SkillTargetDelta { get; set; } = 135;
    public float MaxSkillChance { get; set; } = 0.5f;
    public float SkillCurveExponent { get; set; } = 0.01197f;
    public float EnergyRampMarginFactor { get; set; } = 0.27f;
    public float NonOverheadPenaltyFactor { get; set; } = 0.5f;

    public bool MonsterAutoCrushEnabled { get; set; } = true;
    public List<string> MonsterCrushMonsterIds { get; set; } = new List<string>
    {
        "cave_troll", "hill_troll", "taom_war_elephant", "taom_mumakil", "spider", "sauron",
    };

    public bool OrcShieldCrushEnabled { get; set; } = true;
    // nazghul: all nine of the Nine since #644 (Mike, 2026-09-23); three had it only as uruk.
    public List<string> OrcShieldCrushRaces { get; set; } = new List<string>
    {
        "orc", "goblin", "uruk", "uruk_hai", "pale_uruk", "dg_uruk", "sauron", "nazghul",
    };
}

/// <summary>
/// Per-culture cavalry charge damage (#610): a multiplier on the mount's <c>MountChargeDamage</c>
/// keyed by the rider's culture StringId (custom cultures by their own id, the six XSLT cultures
/// by their vanilla id: vlandia is Rohan, khuzait is Rhun, sturgia is Dale). Mike's table,
/// 2026-09-17; every key is pinned against the culture registry by ShippedCombatMechanicsConfigTests.
/// </summary>
public class ChargeDamageConfig
{
    public bool Enabled { get; set; } = true;

    public Dictionary<string, float> CultureMultipliers { get; set; } = new Dictionary<string, float>
    {
        ["mirkwood"] = 1.6f,
        ["lothlorien"] = 1.6f,
        ["rivendell"] = 1.6f,
        ["lindon"] = 1.6f,
        ["vlandia"] = 1.5f,
        ["southrhovanion"] = 1.5f,
        ["khuzait"] = 1.4f,
        ["gondor"] = 1.3f,
        ["arthedain"] = 1.3f,
        ["cardolan"] = 1.3f,
        ["rhudaur"] = 1.2f,
        ["sturgia"] = 1.2f,
        ["anduinvale"] = 1.2f,
        ["angaladh"] = 1.2f,
        ["dorwinion"] = 1.2f,
        ["mordor"] = 1.2f,
        ["isengard"] = 1.2f,
        ["gundabad"] = 1.2f,
        ["dolguldur"] = 1.2f,
        ["umbar"] = 1.2f,
        ["empire"] = 1.2f,
        ["aserai"] = 1.2f,
        ["battania"] = 1.2f,
        ["erebor"] = 1.0f,
        ["eredluin"] = 1.0f,
    };
}

public class ChargeKnockdownConfig
{
    public bool Enabled { get; set; } = true;
    public bool IncludeRiderWeight { get; set; } = true;

    // 6.0 = Native (horse 400 + rider 80) / human 80 — keeps an unmodified horse-vs-man charge ≈ vanilla.
    public float NeutralWeightRatio { get; set; } = 6f;

    // #610: 6.0, the horse + man vs man ratio exactly, so a full-speed contact floors a man from
    // any angle (Branch A never consults the 0.7-dot flag). Was 8 (wargs, chariots, mumakil only).
    public float AutoKnockdownWeightRatio { get; set; } = 6f;
    public float AutoKnockdownMinSpeedFactor { get; set; } = 0.4f;

    // Used when the charger's Monster has no relative_speed_limit_for_charge (engine default float.MaxValue).
    // 4.3 = Native horse.
    public float DefaultChargeSpeedReference { get; set; } = 4.3f;
    // #610: 1.0, so the weight term never scales the penetration BELOW vanilla; every victim
    // heavier than the charger gets vanilla's rule and the race rows do the resisting. Was 0.25,
    // which made a horse-vs-uruk knockdown four times harder than vanilla.
    public float MinPenetrationFactor { get; set; } = 1f;
    public float MaxPenetrationFactor { get; set; } = 2.5f;

    // Vanilla SandBox value; also exposed via the GetHorseChargePenetration() override so the
    // engine fall-through path and TAOM's Branch B use the same number.
    public float HorseChargePenetration { get; set; } = 0.4f;
}

// Hammerhand (#895): the knockdown chance of a shield bash or kick is the attacker's Athletics lead over the victim, in
// percent, clamped to [MinChancePercent, MaxChancePercent]. The factors scale it afterwards (race resistance divides it first).
public class ShieldBashConfig
{
    public bool Enabled { get; set; } = true;
    public float MinChancePercent { get; set; } = 10f;
    public float MaxChancePercent { get; set; } = 75f;

    // An empty-handed kick is the weaker blow.
    public float KickChanceFactor { get; set; } = 0.5f;

    // The player resists: an AI bash on the main agent falls this fraction as often as on anyone else.
    public float PlayerVictimChanceFactor { get; set; } = 0.5f;
}

// Cleaving Blows: a two-handed swing carries on to the next enemy. The compiled values are the revert-to target when the JSON
// fails validation, so they must match the shipped JSON, and AiEnabled must stay false here (a malformed edit must not
// switch the AI path on).
public class CleavingBlowsConfig
{
    public bool Enabled { get; set; } = true;
    public bool AiEnabled { get; set; } = false;

    // WeaponClass enum member name to the share of the momentum a hit hands on (before armour and bonuses).
    public Dictionary<string, float> WeaponClassCarry { get; set; } = new Dictionary<string, float>
    {
        ["TwoHandedAxe"] = 0.6f,
        ["TwoHandedMace"] = 0.6f,
        ["TwoHandedSword"] = 0.5f,
        ["TwoHandedPolearm"] = 0.4f,
    };

    // The classes an AI soldier may cleave with once AiEnabled is on; each needs a WeaponClassCarry row.
    public List<string> AiWeaponClasses { get; set; } = new List<string>
    {
        "TwoHandedAxe", "TwoHandedMace", "TwoHandedSword",
    };

    public float KillCarryBonus { get; set; } = 0.15f;
    public float SkillCarryBonus { get; set; } = 0.1f;
    public float MaxCarryFactor { get; set; } = 0.75f;
    public float MinRemainingMomentum { get; set; } = 0.25f;
    public int MaxTargetsPerSwing { get; set; } = 3;
    public bool IncludeMountedAttackers { get; set; } = false;
}

/// <summary>
/// Troll Strikes: a listed troll's weapon blows cannot be blocked, sweep through several enemies and send them flying
/// (docs/features/combat-mechanics.md, "Troll Strikes"). The compiled values must match the shipped JSON.
/// </summary>
public class TrollStrikesConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>Monster ids, not races.</summary>
    public List<string> MonsterIds { get; set; } = new List<string> { "cave_troll", "hill_troll" };

    /// <summary>Every block is crushed through, shields included.</summary>
    public bool Unblockable { get; set; } = true;

    /// <summary>The share of the blow that reaches the man behind a crushed shield block, and behind a crushed weapon block.</summary>
    public float ShieldCrushDamageMultiplier { get; set; } = 0.5f;
    public float WeaponCrushDamageMultiplier { get; set; } = 1f;

    /// <summary>One swing strikes up to this many enemies, the first included; each is hit with the carry factor of the one before.</summary>
    public bool SweepEnabled { get; set; } = true;
    public int MaxTargetsPerSwing { get; set; } = 5;
    public float MomentumCarryFactor { get; set; } = 0.9f;

    /// <summary>A hit throws the victim back; one of at least the minimum damage, times his race's knockdown resistance, floors him.</summary>
    public bool KnockdownEnabled { get; set; } = true;
    public int KnockdownMinDamage { get; set; } = 10;

    /// <summary>False keeps the man whose shield block was crushed on his feet.</summary>
    public bool ShieldBlockerKnockedDown { get; set; } = false;

    /// <summary>A rider is unhorsed where a man on foot would be floored.</summary>
    public bool DismountRiders { get; set; } = true;

    /// <summary>Victims a troll never throws.</summary>
    public List<string> KnockdownImmuneMonsterIds { get; set; } = new List<string>
    {
        "cave_troll", "hill_troll", "taom_war_elephant", "taom_mumakil", "spider", "sauron",
    };

    /// <summary>
    /// A troll's strike on a body deals a rolled damage between these two, whatever the armour and the engine's own number;
    /// both 0 keeps the engine's damage. The victim's own reductions still apply after it.
    /// </summary>
    public int MinDamage { get; set; } = 50;
    public int MaxDamage { get; set; } = 70;

    /// <summary>The man behind a crushed shield takes this share of the rolled damage (0.5: 25 to 35); the shield absorbs the rest.</summary>
    public float ShieldBearerDamageShare { get; set; } = 0.5f;

    /// <summary>A shield that meets a troll's strike loses at least this share of its full hit points; 0 keeps the engine's shield damage.</summary>
    public float ShieldDamageShare { get; set; } = 0.3f;

    /// <summary>
    /// A blocker whose block was crushed and whom the engine's own blow has not reached after the delay is struck by a blow
    /// TAOM registers itself, so a crushed block never saves him.
    /// </summary>
    public bool BlockFollowThrough { get; set; } = true;
    public float BlockFollowThroughDelaySeconds { get; set; } = 0.1f;

    /// <summary>
    /// The mission side plays the heavy fall, or the knock-back for a man who keeps his feet, on every man a strike throws,
    /// from the side the blow came, so the throw shows whatever native makes of the blow's flags.
    /// </summary>
    public bool ThrowAnimation { get; set; } = true;
}

public class CreatureCombatConfig
{
    public bool CleaveEnabled { get; set; } = true;
    public List<string> CleaveMonsterIds { get; set; } = new List<string>
    {
        "cave_troll", "hill_troll", "taom_mumakil", "sauron",
    };
    public float CleaveRemainingMomentumFactor { get; set; } = 0.3f;

    public bool UnstoppableEnabled { get; set; } = true;

    // Damage at or below the threshold is shrugged off (no stagger/knockback/knockdown/dismount).
    public Dictionary<string, int> UnstoppableDamageThresholds { get; set; } = new Dictionary<string, int>
    {
        ["cave_troll"] = 15,
        ["hill_troll"] = 15,
        ["taom_war_elephant"] = 25,
        ["taom_mumakil"] = 30,
        ["spider"] = 10,
    };
}

// Ships DISABLED (2026-08-17). The mechanic is intact and re-enableable per item id or class, but
// the default is vanilla parity: javelins pierce shields only via the engine's own Throwing.Impale
// grant in SandboxAgentApplyDamageModel.DecideMissileWeaponFlags.
//
// These compiled values are the revert-to target when the JSON fails validation, so they must match
// the shipped JSON. A `true` here would resurrect the mechanic from a single malformed edit.
public class ShieldPenetrationConfig
{
    public bool Enabled { get; set; } = false;

    // WeaponClass enum member names (validated via Enum.TryParse at load; unknown → skip + warn).
    public List<string> WeaponClasses { get; set; } = new List<string>();
    public List<string> ItemIds { get; set; } = new List<string>();
    public bool AddMultiplePenetration { get; set; } = false;

    // Was a workaround for a native shield-damage underestimation when penetration flags are added
    // at RUNTIME only (TW forums 470085/470117, filed ~1.2.x). Verified against 1.4.8 and the
    // premise does not hold: MissionCombatMechanicsHelper.ComputeBlowDamageOnShield selects the
    // missile shield multiplier by weapon CLASS first (ThrowingAxe → 0.3f, Javelin → 0.5f) and only
    // consults CanPenetrateShield/MultiplePenetration for classes that match neither. So for
    // Javelin — the only class this was ever pointed at — there is no flag-dependent
    // underestimation, and dividing by 0.3 was a straight 3.33x on shield damage. That number also
    // feeds the penetration gate in Mission.HandleMissileCollisionReaction
    // (damage > ShieldPenetrationOffset + ShieldPenetrationFactor * shieldArmor), so it made
    // javelins pass through shields that should have blocked them.
    //
    // The divisor is kept in the schema for a future weapon class whose flags DO drive the native
    // branch; it is inert while the toggle is false.
    public bool RuntimeShieldDamageCorrectionEnabled { get; set; } = false;
    public float RuntimeShieldDamageCorrectionDivisor { get; set; } = 0.3f;
}
