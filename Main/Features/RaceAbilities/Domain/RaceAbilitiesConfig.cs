using System.Collections.Generic;
using Newtonsoft.Json;

namespace TAOM.Features.RaceAbilities.Domain;

/// <summary>Trigger list carrier passed to <see cref="RaceAbilityService.FiringTrigger"/> and <see cref="RaceAbilityService.PlanScan"/>.</summary>
public class RaceAbilityProfile
{
    public string AbilityId { get; set; } = "";

    public List<RaceAbilityTrigger> Requires { get; set; } = new List<RaceAbilityTrigger>();

    public List<RaceAbilityTrigger> AnyOf { get; set; } = new List<RaceAbilityTrigger>();
}

/// <summary>One trigger clause authored in hero_abilities.json and validated by <see cref="RaceAbilityTriggerCheck"/>.</summary>
public class RaceAbilityTrigger
{
    public string Kind { get; set; } = "";

    public float Range { get; set; }

    public float Fraction { get; set; }

    public int Count { get; set; }

    [JsonIgnore]
    public RaceAbilityTriggerKind ParsedKind { get; set; }
}

/// <summary>Trigger kinds accepted by hero ability kits.</summary>
public enum RaceAbilityTriggerKind
{
    Always,
    EnemyWithin,
    EnemiesWithin,
    HealthBelow,
    TookDamage,
    WoundedEnemyWithin,
    CavalryClosing,
    RangedTargetWithin,
    MoraleBelow,
    NoEnemyWithin,
    Mounted,
}

/// <summary>
/// Shared stat, combat and morale effect channels used by Hero Auras, Hero Abilities and the Long Defeat.
/// Percentages are whole numbers (20 = +20%, -60 = -60%); every stat field is one the engine rewrites from scratch
/// on each <c>UpdateAgentStats</c> in both the campaign and Custom Battle models, so multiplying never compounds.
/// </summary>
public class RaceAbilityEffects
{
    public float MoveSpeedPercent { get; set; }

    public float AccelerationPercent { get; set; }

    public float SwingSpeedPercent { get; set; }

    public float DrawSpeedPercent { get; set; }

    public float ReloadSpeedPercent { get; set; }

    public float MissileSpeedPercent { get; set; }

    public float MountSpeedPercent { get; set; }

    public float MeleeDamagePercent { get; set; }

    public float RangedDamagePercent { get; set; }

    public float DamageReductionPercent { get; set; }

    public float MissileDamageReductionPercent { get; set; }

    public float KnockdownResistancePercent { get; set; }

    public float KnockbackResistancePercent { get; set; }

    public float DismountResistancePercent { get; set; }

    public float BlockAbilityPercent { get; set; }

    public float ParryAbilityPercent { get; set; }

    public float AttackEagernessPercent { get; set; }

    public float AimErrorPercent { get; set; }

    public bool ShrugOffBlows { get; set; }

    public float MoraleFloor { get; set; }
}
