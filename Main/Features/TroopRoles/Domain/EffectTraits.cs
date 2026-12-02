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

    public const float MinSeconds = 1f;

    public const float MaxSeconds = 30f;

    /// <summary>One blow in four, for the sum of a troop's rows (one row may name up to 1): a stun takes a man out of the fight for a moment, so it stays rare.</summary>
    public const float StunChanceMax = 0.25f;
}

/// <summary>
/// An effect that grows with every hit (#1690): a hit adds <see cref="Step"/> to the victim's stack up to <see cref="Cap"/> and keeps it for <see cref="Seconds"/>
/// (<see cref="EffectStackTable{TAgent}"/>). For a bleed the two are health a second, for a sunder percent of armour. Built once with the profile; immutable.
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
