namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The ranges of the role effect rows (#1690). The validator holds one row to them, but for the stun's chance, and the builder holds the sum of rows.</summary>
public static class EffectLimits
{
    /// <summary>Health a second one hit may add, and the most a man may lose a second: a soldier has about a hundred.</summary>
    public const float BleedStepMax = 5f;

    public const float BleedCapMax = 15f;

    /// <summary>Percent of armour one hit may take, and the most a man may lose: half of it.</summary>
    public const float SunderStepMax = 25f;

    public const float SunderCapMax = 50f;

    /// <summary>Morale a second one hit may add, and the most a man may lose a second, before his rank lessens it: a soldier starts a battle with 15 to 100.</summary>
    public const float MoraleStepMax = 10f;

    public const float MoraleCapMax = 20f;

    /// <summary>No effect takes a man under this much morale, the dread aura's own floor: the engine routs him under 0.01, so an effect shakes him and the deaths around him rout him.</summary>
    public const float MoraleFloor = 10f;

    /// <summary>Percent of its speed one hit may take from a mount, and the most a mount may lose: half of it.</summary>
    public const float SlowStepMax = 50f;

    public const float SlowCapMax = 50f;

    /// <summary>The heaviest mount a slow acts on, in the engine's monster weight: a horse has 400, the heaviest warg 650, a chariot 2000, an elephant and a mumak 9999.</summary>
    public const int SlowedMountMaxWeight = 1000;

    public const float MinSeconds = 1f;

    public const float MaxSeconds = 30f;

    /// <summary>One blow in four, for the sum of a troop's rows (one row may name up to 1): a stun takes a man out of the fight for a moment, so it stays rare.</summary>
    public const float StunChanceMax = 0.25f;

    /// <summary>The highest chance a chariot's wheels may have after scaling (#1719): three men in four.</summary>
    public const float WheelsChanceMax = 0.75f;

    /// <summary>Vertical tolerance of a chariot's wheel sweep, in metres above or below the cart.</summary>
    public const float WheelsVerticalTolerance = 1.5f;

    public const float WheelsSpeedMax = 20f;

    /// <summary>Metres a second above which a cart did not drive its way: the deployment, a script or a new mount set it down there.</summary>
    public const float WheelsWayMax = 30f;

    public const float WheelsNearMax = 5f;

    public const float WheelsFarMax = 10f;

    public const float WheelsLengthMax = 10f;

    public const float WheelsDamageMax = 50f;

    /// <summary>Limits after the merge for a rider's unsteady trait (#1719).</summary>
    public const float UnsteadyChanceMax = 0.5f;

    public const float UnsteadyMoraleMax = 10f;

    public const float UnsteadyFearPercentMax = 50f;

    public const float UnsteadyMeleePercentMax = 20f;

    public const float UnsteadyMaxSeconds = 15f;

    /// <summary>Calm seconds after Unsteadied ends during which nobody can unsteady the man again.</summary>
    public const float UnsteadyCalmSeconds = 4f;

    /// <summary>Front-arc and combined-weight limits for a shield wall holding against a horse charge.</summary>
    public const float ChargeDefenceArcMin = 30f;

    public const float ChargeDefenceArcMax = 180f;

    public const float ChargeDefenceWeightMin = 100f;

    public const float ChargeDefenceWeightMax = 2000f;

    /// <summary>Limits after the merge for a beast's reckless trait.</summary>
    public const float RecklessChanceMax = 0.5f;

    public const float RecklessKillMoraleMax = 20f;

    public const float RecklessDamagePercentMax = 10f;

    public const float RecklessSwingPercentMax = 10f;

    public const float RecklessKillSecondsMax = 10f;

    public const float RecklessMaxSecondsMax = 60f;

    public const float RecklessCalmSecondsMax = 120f;

    /// <summary>Limits for a leader's hearten trait (#1760).</summary>
    public const float HeartenChanceMax = 0.5f;

    public const float HeartenMinIntervalSeconds = 1f;

    public const float HeartenMaxIntervalSeconds = 120f;
}

/// <summary>What kind of hit entered the effect inbox: a melee blow, a missile that wounded, or a missile a shield stopped.</summary>
public enum EffectHitKind : byte
{
    Melee,
    Missile,
    MissileOnShield,
}

/// <summary>
/// An effect that grows with every hit (#1690): a hit adds <see cref="Step"/> to the victim's stack up to <see cref="Cap"/> and keeps it for <see cref="Seconds"/>
/// (<see cref="EffectStackTable{TAgent}"/>). For a bleed or a puncture the two are health a second, for a sunder percent of armour, for a suppress and a demoralize morale a second, for a slow percent of a mount's speed. Built once with the profile; immutable.
/// </summary>
public sealed class StackTrait
{
    public StackTrait(float step, float cap, float seconds)
    {
        Step = step;
        Cap = cap;
        Seconds = seconds;
    }

    public float Step { get; }

    public float Cap { get; }

    public float Seconds { get; }
}

/// <summary>The chance that a blow with one of these weapon classes knocks a man on foot down (#1690). A class is the bit 1 &lt;&lt; (int)WeaponClass of the mask.</summary>
public sealed class StunTrait
{
    public StunTrait(float chance, ulong weaponClassMask)
    {
        Chance = chance;
        WeaponClassMask = weaponClassMask;
    }

    public float Chance { get; }

    public ulong WeaponClassMask { get; }
}

/// <summary>
/// A rider's trait that shakes a man on foot on a wounding horse charge or melee blow from the saddle (#1719): instant morale loss once, then extra fear and weaker melee blows for <see cref="Seconds"/>.
/// </summary>
public sealed class UnsteadyTrait
{
    public UnsteadyTrait(float chance, float morale, float fearPercent, float meleePercent, float seconds)
    {
        Chance = chance;
        Morale = morale;
        FearPercent = fearPercent;
        MeleePercent = meleePercent;
        Seconds = seconds;
    }

    public float Chance { get; }

    public float Morale { get; }

    public float FearPercent { get; }

    public float MeleePercent { get; }

    public float Seconds { get; }
}

/// <summary>
/// The wheels of a war machine (#1719): while the cart drives forward at <see cref="MinSpeed"/> or faster, enemies on foot in the strip from <see cref="Near"/> to <see cref="Far"/>
/// metres beside the way it made, up to <see cref="Length"/> metres before and behind the axle, risk a blunt blow of <see cref="Damage"/> and a knockdown, at most once per <see cref="CooldownSeconds"/> per cart.
/// </summary>
public sealed class WheelsTrait
{
    public WheelsTrait(float chance, float minSpeed, float near, float far, float length, float damage, float cooldownSeconds)
    {
        Chance = chance;
        MinSpeed = minSpeed;
        Near = near;
        Far = far;
        Length = length;
        Damage = damage;
        CooldownSeconds = cooldownSeconds;
    }

    public float Chance { get; }

    public float MinSpeed { get; }

    public float Near { get; }

    public float Far { get; }

    public float Length { get; }

    public float Damage { get; }

    public float CooldownSeconds { get; }
}

/// <summary>A shield wall's defence against a frontal horse charge: neither field is a strength and neither scales.</summary>
public sealed class ChargeDefenceTrait
{
    public ChargeDefenceTrait(float arcDegrees, float maxChargerWeight)
    {
        ArcDegrees = arcDegrees;
        MaxChargerWeight = maxChargerWeight;
    }

    public float ArcDegrees { get; }

    public float MaxChargerWeight { get; }
}

/// <summary>
/// A beast's reckless rage: each enemy human kill raises morale by <see cref="KillMorale"/> and rolls to ignore orders, hit harder by <see cref="DamagePercent"/> and swing faster by <see cref="SwingPercent"/>
/// for <see cref="Seconds"/>, extended by <see cref="KillSeconds"/> per kill up to <see cref="MaxSeconds"/> from start, followed by <see cref="CalmSeconds"/> before another rage can start.
/// </summary>
public sealed class RecklessTrait
{
    public RecklessTrait(float killMorale, float chance, float seconds, float killSeconds, float maxSeconds, float calmSeconds, float damagePercent, float swingPercent)
    {
        KillMorale = killMorale;
        Chance = chance;
        Seconds = seconds;
        KillSeconds = killSeconds;
        MaxSeconds = maxSeconds;
        CalmSeconds = calmSeconds;
        DamagePercent = damagePercent;
        SwingPercent = swingPercent;
    }

    public float KillMorale { get; }

    public float Chance { get; }

    public float Seconds { get; }

    public float KillSeconds { get; }

    public float MaxSeconds { get; }

    public float CalmSeconds { get; }

    public float DamagePercent { get; }

    public float SwingPercent { get; }
}
