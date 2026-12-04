using System;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// The arithmetic of morale sway (#1652 slices 5 and 6, docs/features/troop-roles.md): the per-death loss and gain, the numbers factor, the drift and how
/// it is applied, the chieftain's shake and the rage window. Numbers in, a number out; it names no engine type, so any thread may call it and every rule
/// has a plain test. Each guard is a positive requirement, so a value that is not a number never passes as one and the morale is left as it was.
/// </summary>
public static class SwayMath
{
    /// <summary>The least the numbers factor may be: a side far ahead still loses half what the engine says.</summary>
    public const float MinNumbersFactor = 0.5f;

    /// <summary>The most the numbers factor may be: a side far behind loses twice what the engine says.</summary>
    public const float MaxNumbersFactor = 2f;

    /// <summary>The drift never takes a soldier's morale below this: far above the panic line (0.01), so the drift alone never routs anyone.</summary>
    public const float DriftFloor = 5f;

    /// <summary>
    /// The default top of the drift: the engine's own top for a morale. <c>CommonAIComponent.Morale</c> clamps every write to 0..100
    /// (<c>_morale = MBMath.ClampFloat(value, 0f, 100f)</c>, CommonAIComponent.cs:39-47), so no higher number could be kept anyway.
    /// </summary>
    public const float DefaultDriftCeiling = 100f;

    /// <summary>The lowest ceiling the data may name (<c>board.driftCeiling</c>): half the engine's range, well above <see cref="DriftFloor"/>.</summary>
    public const float MinDriftCeiling = 50f;

    /// <summary>The most seconds one drift visit may carry: a stalled frame or a pass the budget delayed gives this much, not the whole gap.</summary>
    public const float MaxElapsedSeconds = 4f;

    /// <summary>The chieftain's shake never takes a soldier's morale below this: the event alone routs nobody, the engine's own contagion carries it on.</summary>
    public const float ShakeFloor = 1f;

    /// <summary>
    /// The factor a side's numbers put on its per-death loss: the board's ratio (enemy soldiers over own) to the power of half the culture's weight,
    /// held to <see cref="MinNumbersFactor"/> to <see cref="MaxNumbersFactor"/>. Outnumbering the enemy (a ratio under one) gives a factor under one.
    /// One for a weight that is not above zero and for a ratio that is not a finite number of zero or more.
    /// </summary>
    public static float NumbersFactor(float ratio, float numbers)
    {
        if (!(numbers > 0f) || !(ratio >= 0f) || float.IsInfinity(ratio) || float.IsInfinity(numbers))
            return 1f;
        var factor = (float)Math.Pow(ratio, numbers * 0.5f);
        if (!(factor > MinNumbersFactor))
            return MinNumbersFactor;
        return factor < MaxNumbersFactor ? factor : MaxNumbersFactor;
    }

    /// <summary>
    /// The morale the dying soldier's friends lose, from the engine's own loss: times the dying soldier's culture's casualty multiplier and the numbers
    /// factor of his side. The engine's loss is returned as it was for no trait and for a loss that is not above zero.
    /// </summary>
    public static float Loss(float engineLoss, SwayTrait? trait, float ratio)
    {
        if (trait == null || !(engineLoss > 0f))
            return engineLoss;
        return engineLoss * trait.CasualtyLoss * NumbersFactor(ratio, trait.Numbers);
    }

    /// <summary>
    /// Raises the dying side's morale loss when the killer has terror (#1720): multiplied by one plus percent over 100 (100 doubles it),
    /// multiplying with whatever sway already did to the loss. Returns the loss unchanged when it or the percent is not a finite number above zero.
    /// </summary>
    public static float WithTerror(float loss, float terrorPercent)
    {
        if (!(loss > 0f) || !(terrorPercent > 0f) || float.IsInfinity(loss) || float.IsInfinity(terrorPercent))
            return loss;
        return loss * (1f + terrorPercent / 100f);
    }

    /// <summary>The morale the killer and his side gain, from the engine's own gain: times the killer's culture's kill multiplier.</summary>
    public static float Gain(float engineGain, SwayTrait? trait)
    {
        if (trait == null || !(engineGain > 0f))
            return engineGain;
        return engineGain * trait.KillGain;
    }

    /// <summary>
    /// The drift of a soldier's morale in points a second, from his team's row of the board: the weight of the casualty balance times the gap in removed
    /// shares (enemy minus own), plus the weight of the numbers times one half of log2 of own over enemy soldiers held to -1 to 1, the sum held to
    /// -1 to 1. A term whose inputs are not numbers is left out; a team the board has not read drifts nowhere.
    /// </summary>
    public static float Drift(SwayTrait trait, in TeamReading team)
    {
        if (!team.Known)
            return 0f;
        var drift = 0f;
        if (trait.Winning > 0f && IsFinite(team.OwnRemovedShare) && IsFinite(team.EnemyRemovedShare))
            drift += trait.Winning * (team.EnemyRemovedShare - team.OwnRemovedShare);
        if (trait.Numbers > 0f && team.Ratio >= 0f && !float.IsInfinity(team.Ratio))
            drift += trait.Numbers * Clamp((float)(-Math.Log(team.Ratio, 2d)), -1f, 1f) * 0.5f;
        return IsFinite(drift) ? Clamp(drift, -1f, 1f) : 0f;
    }

    /// <summary>
    /// The morale after a drift has run for the seconds since the soldier's last visit (at most <see cref="MaxElapsedSeconds"/>). A rise stops at the
    /// <paramref name="ceiling"/> (<c>board.driftCeiling</c>, no longer the soldier's own initial morale: with that cap a side that was winning could only
    /// restore what it had lost) and never lowers a morale above it; a fall stops at <see cref="DriftFloor"/> and never raises a morale under it. The
    /// morale is returned as it was when any input is not a usable number, when the ceiling is not above the floor, or when the morale is not a morale
    /// (the engine's -1 for no component).
    /// </summary>
    public static float Apply(float morale, float ceiling, float drift, float elapsedSeconds)
    {
        if (!(morale >= 0f) || !(ceiling > DriftFloor) || !(elapsedSeconds > 0f) || !IsFinite(drift) || drift == 0f)
            return morale;
        var change = drift * Math.Min(elapsedSeconds, MaxElapsedSeconds);
        if (change > 0f)
            return morale >= ceiling ? morale : Math.Min(ceiling, morale + change);
        return morale <= DriftFloor ? morale : Math.Max(DriftFloor, morale + change);
    }

    /// <summary>
    /// The morale after the chieftain's fall: down by the culture's leader loss times the soldier's fear factor, never below <see cref="ShakeFloor"/>
    /// and never raised to it. The morale is returned as it was for a loss or a factor that is not above zero.
    /// </summary>
    public static float Shake(float morale, float leaderLoss, float fearFactor)
    {
        if (!(morale > ShakeFloor) || !(leaderLoss > 0f) || !(fearFactor > 0f))
            return morale;
        var loss = leaderLoss * fearFactor;
        return IsFinite(loss) ? Math.Max(ShakeFloor, morale - loss) : morale;
    }

    /// <summary>
    /// The melee damage percent a culture's rage adds while it holds: from the instant the team's leader fell (<paramref name="fellAt"/>, not a number
    /// while he stands) for the culture's own seconds, then nothing. Zero for no trait, a trait with no rage and any time that is not a number.
    /// </summary>
    public static float RageMeleePercent(SwayTrait? trait, float fellAt, float now)
    {
        if (trait == null || !trait.HasRage || !IsFinite(fellAt) || !IsFinite(now))
            return 0f;
        var since = now - fellAt;
        return since >= 0f && since < trait.RageSeconds ? trait.RageMeleePercent : 0f;
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private static float Clamp(float value, float min, float max) => value < min ? min : value > max ? max : value;
}
