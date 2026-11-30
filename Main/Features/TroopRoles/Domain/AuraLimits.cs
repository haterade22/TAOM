namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The ranges of an aura row (#1652 slice 7): what the loader accepts, and what a built trait is held to after a culture's scale.</summary>
public static class AuraLimits
{
    public const float MinRadius = 1f;

    /// <summary>
    /// Past 15 m the engine's nearby-agent query stops using its proximity grid and walks every agent in the mission
    /// (docs/reviews/lessons/adapters-taleworlds-api.md, "Before stating an engine call has no limit"). The rally aura's cap is the same number.
    /// </summary>
    public const float MaxRadius = 15f;

    public const float MinStepSeconds = 5f;

    public const float MaxStepSeconds = 300f;

    public const float DefaultStepSeconds = 30f;

    /// <summary>The ceiling of a morale aura that names none.</summary>
    public const float DefaultCeiling = 80f;

    public const float MinCeiling = 1f;

    /// <summary>The engine clamps every morale write to 0..100 (<c>CommonAIComponent.Morale</c>, CommonAIComponent.cs:39-47).</summary>
    public const float MaxCeiling = 100f;

    /// <summary>One list names at most this many aura rows: a source is a few auras, and the pulse's scratch space is a fixed size.</summary>
    public const int MaxRowsPerList = 4;

    /// <summary>The pulse reads at most this many rows of one source (own rows plus a banner's), so a long merge of rows cannot lengthen a frame.</summary>
    public const int MaxRowsPerPulse = 16;

    /// <summary>
    /// The sane top of a strength, by kind: morale a second, and percent for the rest. A row's value, growth and cap stay inside it, and a strength
    /// that grows is held to it when no cap is given.
    /// </summary>
    public static float MaxValueOf(AuraKind kind)
    {
        switch (kind)
        {
            case AuraKind.Melee:
                return 100f;
            case AuraKind.Charge:
            case AuraKind.StaminaRegen:
                return 200f;
            default:
                return 20f;
        }
    }
}
