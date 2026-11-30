namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// A culture's morale sway (#1652 slices 5 and 6, the <c>sway</c> block of a culture row in troop_roles.json), validated and immutable. The first two
/// values scale the engine's per-death morale (a multiplier, one for no change); <see cref="Numbers"/> and <see cref="Winning"/> are the weights of
/// the slow drift; a culture shaken by its leader's fall has <see cref="LeaderLoss"/>, one that is enraged has a rage (the two exclude each other,
/// which the loader enforces). A weight of zero means that rule is off. Any thread may read one.
/// </summary>
public sealed class SwayTrait
{
    public SwayTrait(float casualtyLoss, float killGain, float numbers, float winning, float leaderLoss, float rageSeconds, float rageMeleePercent)
    {
        CasualtyLoss = casualtyLoss;
        KillGain = killGain;
        Numbers = numbers;
        Winning = winning;
        LeaderLoss = leaderLoss;
        RageSeconds = rageSeconds;
        RageMeleePercent = rageMeleePercent;
    }

    /// <summary>Multiplies the morale the dying soldier's friends lose. Below one the culture cares less; zero cares nothing.</summary>
    public float CasualtyLoss { get; }

    /// <summary>Multiplies the morale the killer and his side gain.</summary>
    public float KillGain { get; }

    /// <summary>The weight of the numbers: on the per-death loss (the side that outnumbers its enemy loses less) and on the drift.</summary>
    public float Numbers { get; }

    /// <summary>The weight of the casualty balance in the drift: a side that has lost less of its strength than the enemy has drifts up.</summary>
    public float Winning { get; }

    /// <summary>The morale each soldier loses when his team's general falls, before his fear factor. Zero is none.</summary>
    public float LeaderLoss { get; }

    /// <summary>How long the rage lasts after the team's general falls. Zero is no rage.</summary>
    public float RageSeconds { get; }

    /// <summary>The melee damage percent the rage adds to the soldier's might while it lasts.</summary>
    public float RageMeleePercent { get; }

    public bool HasLeaderLoss => LeaderLoss > 0f;

    public bool HasRage => RageSeconds > 0f && RageMeleePercent > 0f;

    /// <summary>The drift moves this culture's morale: a weight above zero for the numbers or the casualty balance.</summary>
    public bool DriftsMorale => Numbers > 0f || Winning > 0f;

    /// <summary>The per-death loss is not the engine's own for this culture.</summary>
    public bool ScalesLoss => CasualtyLoss != 1f || Numbers > 0f;

    /// <summary>The per-death gain is not the engine's own for this culture.</summary>
    public bool ScalesGain => KillGain != 1f;
}
