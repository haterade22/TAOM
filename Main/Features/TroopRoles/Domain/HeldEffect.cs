namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The lasting effects a person can have. The effect bar sorts its rows by this order, whatever order they are read in.</summary>
public enum HeldEffectKind
{
    Bleed,
    Poison,
    Sunder,
    Slow,
}

/// <summary>One lasting effect a person has now: its strength (health a second, or percent of the armour or of the mount's speed) and the seconds it still runs.</summary>
public readonly struct HeldEffect
{
    /// <summary>The places an array needs to hold every kind once.</summary>
    public const int Kinds = 4;

    public HeldEffect(HeldEffectKind kind, float strength, float secondsLeft)
    {
        Kind = kind;
        Strength = strength;
        SecondsLeft = secondsLeft;
    }

    public HeldEffectKind Kind { get; }

    public float Strength { get; }

    public float SecondsLeft { get; }
}
