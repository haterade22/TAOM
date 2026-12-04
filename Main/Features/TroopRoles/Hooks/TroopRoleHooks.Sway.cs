using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The hooks of morale sway (#1652 slices 5 and 6). <see cref="IncapacitatedMorale"/> is what the two TAOM morale models ask on every death of a soldier
/// the engine counts (<c>AgentMoraleInteractionLogic.OnAgentRemoved</c>, a killed or unconscious human): the engine's loss and gain, scaled by the dying
/// soldier's culture and by the killer's, and the loss raised by the killer's terror (#1720). The gate is the Troop Roles switch and the mission's gate only; the Culture Doctrine's switches play no part.
/// The rage is read by the damage hook for an attacker whose culture rages. Any thread may call them; each costs one static read and one volatile flag
/// while the gate is shut, and allocates nothing. The one write is an interlocked count.
/// </summary>
public static partial class TroopRoleHooks
{
    /// <summary>
    /// <c>CalculateMaxMoraleChangeDueToAgentIncapacitated</c> of both TAOM morale models, after the engine's own answer: the loss (the morale the dying
    /// soldier's friends lose) times his culture's casualty multiplier, the numbers factor of his team and the killer's terror (#1720), the gain (what the killer's side gains) times the
    /// killer's culture's kill multiplier. Nobody is terrified by a man who dies by his own hand or fall. The engine's own answer throws for a null killer before this runs; the null test here covers a caller without it. A mount's kill is its rider's: the engine gives the
    /// gain to the rider (<c>AgentMoraleInteractionLogic.cs:49-52</c>), so the rider's culture scales it, as every other trait pairs a mount with its rider.
    /// </summary>
    public static (float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) IncapacitatedMorale(
        (float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) engine, Agent? affected, Agent? affector) =>
        IncapacitatedOf(engine, affected?.Character, affected?.Team?.TeamIndex ?? -1, affector != null && affector.IsMount ? affector.RiderAgent?.Character : affector?.Character, ReferenceEquals(affected, affector));

    internal static (float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) IncapacitatedOf(
        (float affectedSideMaxMoraleLoss, float affectorSideMaxMoraleGain) engine, BasicCharacterObject? dying, int dyingTeamIndex, BasicCharacterObject? killer, bool byHimself = false)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live)
            return engine;
        var dyingSway = dying == null ? null : runtime.ProfileOf(dying).Sway;
        var killerProfile = killer == null ? TroopRoleProfile.None : runtime.ProfileOf(killer);
        var killerSway = killerProfile.Sway;
        var terror = byHimself ? 0f : killerProfile.Traits.TerrorPercent;
        var scalesLoss = dyingSway != null && dyingSway.ScalesLoss;
        var scalesGain = killerSway != null && killerSway.ScalesGain;
        if (!scalesLoss && !scalesGain && !(terror > 0f))
            return engine;
        var ratio = scalesLoss && dyingSway!.Numbers > 0f ? runtime.Board.RatioOf(dyingTeamIndex) : float.NaN;
        var swayedLoss = SwayMath.Loss(engine.affectedSideMaxMoraleLoss, dyingSway, ratio);
        var loss = terror > 0f ? SwayMath.WithTerror(swayedLoss, terror) : swayedLoss;
        var gain = SwayMath.Gain(engine.affectorSideMaxMoraleGain, killerSway);
        var swayChanged = Differs(swayedLoss, engine.affectedSideMaxMoraleLoss) || Differs(gain, engine.affectorSideMaxMoraleGain);
        var terrorChanged = Differs(loss, swayedLoss);
        if (!swayChanged && !terrorChanged)
            return engine;
        if (swayChanged)
            runtime.Telemetry.CountSwayDeath();
        if (terrorChanged)
            runtime.Telemetry.CountTerrorDeath();
        return (loss, gain);
    }

    /// <summary>
    /// The melee percent the attacker's culture's rage adds to this blow: nothing for a missile and for a culture that does not rage (the one flag test a
    /// blow of any other soldier pays, after the reference test that most profiles fail first), else the team's clock read in <see cref="RagePercentOf"/>.
    /// A mount's blow reads its rider's formation's team, as the dynamic inputs do.
    /// </summary>
    private static float RageOf(TroopRoleRuntime runtime, SwayTrait? sway, in AttackInformation attack, in AttackCollisionData collision)
    {
        if (sway == null || !sway.HasRage || collision.IsMissile)
            return 0f;
        var team = attack.IsAttackerAgentMount ? attack.AttackerFormation?.Team : attack.AttackerAgent?.Team;
        return RagePercentOf(runtime, sway, team?.TeamIndex ?? -1);
    }

    /// <summary>The rage a team's soldiers of this culture have now: two volatile reads of the board and arithmetic. Not for the mission: the clock is the board's.</summary>
    internal static float RagePercentOf(TroopRoleRuntime runtime, SwayTrait sway, int teamIndex) =>
        SwayMath.RageMeleePercent(sway, runtime.Board.FellAt(teamIndex), runtime.Board.Now);

    private static bool Differs(float a, float b) => a > b || a < b;
}
