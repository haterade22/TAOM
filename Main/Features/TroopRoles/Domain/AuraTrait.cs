namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// One aura of a source (#1652 slice 7), validated and immutable: what it gives, how far it reaches and how its strength grows while the source lives.
/// A rally aura of the older trait is folded into this shape (<see cref="IsRally"/>): a morale aura with no growth. Any thread may read one.
/// </summary>
public sealed class AuraTrait
{
    public AuraTrait(AuraKind kind, float radius, float value, float growthPerMinute, float cap, float stepSeconds, float ceiling, bool isRally = false)
    {
        Kind = kind;
        Radius = radius;
        Value = value;
        GrowthPerMinute = growthPerMinute;
        Cap = cap;
        StepSeconds = stepSeconds;
        Ceiling = ceiling;
        IsRally = isRally;
    }

    public AuraKind Kind { get; }

    /// <summary>Metres, at most the nearby query's cap of 15.</summary>
    public float Radius { get; }

    /// <summary>The strength at the start: morale a second, or a percent.</summary>
    public float Value { get; }

    /// <summary>Strength added for each minute the source has lived; zero for none.</summary>
    public float GrowthPerMinute { get; }

    /// <summary>The most the strength grows to.</summary>
    public float Cap { get; }

    /// <summary>The strength changes at most once in this many seconds.</summary>
    public float StepSeconds { get; }

    /// <summary>For a morale aura: no ally is raised above this morale.</summary>
    public float Ceiling { get; }

    /// <summary>True for the rally trait folded into the list: the rally check line counts it, the aura line does not.</summary>
    public bool IsRally { get; }

    public bool Grows => GrowthPerMinute > 0f;
}
