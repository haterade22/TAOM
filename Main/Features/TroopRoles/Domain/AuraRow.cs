namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// One aura of the data (#1652 slice 7), as the JSON names it: <c>{ "kind", "radius", "value", "growthPerMinute", "cap", "stepSeconds", "ceiling" }</c>.
/// The first three are required, the rest optional (a null member is "not given"). <see cref="AuraValidator"/> checks a row, <see cref="AuraBuilder"/>
/// turns it into an <see cref="AuraTrait"/>. A row is never changed once read: <see cref="Scaled"/> makes another.
/// </summary>
public sealed class AuraRow
{
    /// <summary>morale, melee, charge or staminaRegen.</summary>
    public string? Kind { get; set; }

    /// <summary>Metres, 1 to 15: the engine's nearby-agent query stops using its proximity grid past 15.</summary>
    public float Radius { get; set; }

    /// <summary>Morale a second (morale), percent more melee damage (melee), percent added to a charge (charge), percent faster recovery (staminaRegen).</summary>
    public float Value { get; set; }

    /// <summary>Strength added each minute the source has been a source; none when missing or zero.</summary>
    public float? GrowthPerMinute { get; set; }

    /// <summary>The most the strength grows to; the top of the kind when missing.</summary>
    public float? Cap { get; set; }

    /// <summary>The strength changes at most once in this many seconds; 30 when missing.</summary>
    public float? StepSeconds { get; set; }

    /// <summary>Morale auras only: no ally is raised above this morale; 80 when missing.</summary>
    public float? Ceiling { get; set; }

    /// <summary>The same row with its value, growth and cap times <paramref name="factor"/>: what a culture's scale does to a strength. The radius, step and ceiling are not strengths and stay. A factor of one returns this row.</summary>
    public AuraRow Scaled(float factor) =>
        factor == 1f
            ? this
            : new AuraRow
            {
                Kind = Kind,
                Radius = Radius,
                Value = Value * factor,
                GrowthPerMinute = GrowthPerMinute * factor,
                Cap = Cap * factor,
                StepSeconds = StepSeconds,
                Ceiling = Ceiling,
            };
}
