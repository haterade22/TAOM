using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The stat hook of the marksman trait (#1649), the post-pass both TAOM agent stat models run before the race ability's and stamina's. It scales values
/// the engine writes afresh on every <c>UpdateAgentStats</c>, so a multiply never compounds: <c>ReloadSpeed</c> (v1.5.7 Custom Battle
/// <c>UpdateHumanStats</c> :218, Sandbox :691), <c>WeaponInaccuracy</c> (<c>SetAllWeaponInaccuracy</c>, called from both at :222 and :695), and in
/// <c>SetAiRelatedProperties</c> (called from both) <c>AiShooterError</c> (:198) and the two errors an AI shooter's skill sets,
/// <c>AiRangerVerticalErrorMultiplier</c> and <c>AiRangerHorizontalErrorMultiplier</c> (:222-223). The two penalties for a shot while moving or unsteady,
/// <c>WeaponMaxMovementAccuracyPenalty</c> and <c>WeaponMaxUnsteadyAccuracyPenalty</c>, the engine writes only while the weapon in the main hand is a ranged
/// one (Custom Battle :229-273, Sandbox :698-745), so this scales them under the same test (<see cref="RangedInHand"/>, the engine's own two lines) and
/// leaves a stale value alone with a melee weapon out. How the native side joins these values into one shot's spread was not decompiled. A mount has no
/// character and takes no role. The engine marks the stat update callback as not callable from several threads, and its managed callers are on the main
/// thread; the hook is safe off it all the same.
/// </summary>
public static partial class TroopRoleHooks
{
    public static void ApplyStats(Agent? agent, AgentDrivenProperties properties)
    {
        if (agent == null || !agent.IsHuman)
            return;
        var runtime = Runtime;
        var marksman = runtime == null || !runtime.Live ? null : runtime.ProfileOf(agent.Character).Traits.Marksman;
        if (marksman != null)
            Scale(runtime!, marksman, properties, RangedInHand(agent));
    }

    /// <summary>The same answer for a character and a built set of properties, which a test can make: true when the troop has the trait and the gate is open.</summary>
    internal static bool MarksmanOf(BasicCharacterObject? character, AgentDrivenProperties properties, bool rangedInHand)
    {
        var runtime = Runtime;
        var marksman = runtime == null || !runtime.Live ? null : runtime.ProfileOf(character).Traits.Marksman;
        if (marksman == null)
            return false;
        Scale(runtime!, marksman, properties, rangedInHand);
        return true;
    }

    private static void Scale(TroopRoleRuntime runtime, MarksmanTrait marksman, AgentDrivenProperties p, bool rangedInHand)
    {
        p.ReloadSpeed = MarksmanMath.Reload(p.ReloadSpeed, marksman.ReloadPercent);
        p.WeaponInaccuracy = MarksmanMath.Spread(p.WeaponInaccuracy, marksman.AccuracyPercent);
        p.AiShooterError = MarksmanMath.Spread(p.AiShooterError, marksman.AccuracyPercent);
        p.AiRangerVerticalErrorMultiplier = MarksmanMath.Spread(p.AiRangerVerticalErrorMultiplier, marksman.AccuracyPercent);
        p.AiRangerHorizontalErrorMultiplier = MarksmanMath.Spread(p.AiRangerHorizontalErrorMultiplier, marksman.AccuracyPercent);
        if (rangedInHand)
        {
            p.WeaponMaxMovementAccuracyPenalty = MarksmanMath.Spread(p.WeaponMaxMovementAccuracyPenalty, marksman.AccuracyPercent);
            p.WeaponMaxUnsteadyAccuracyPenalty = MarksmanMath.Spread(p.WeaponMaxUnsteadyAccuracyPenalty, marksman.AccuracyPercent);
        }

        runtime.Telemetry.CountMarksman();
    }

    /// <summary>The engine's own test for the two movement penalties: the current usage of the weapon in the main hand is a ranged one.</summary>
    private static bool RangedInHand(Agent agent)
    {
        var index = agent.GetPrimaryWieldedItemIndex();
        var usage = index != EquipmentIndex.None ? agent.Equipment[index].CurrentUsageItem : null;
        return usage != null && usage.IsRangedWeapon;
    }

    /// <summary>
    /// When the gate opens at a mission's first tick: a soldier who was built before it got the engine's own values, because the hook above answers only
    /// while the gate is open. This asks the engine for one more stat update of each live human with the trait, on the main thread, once a mission.
    /// </summary>
    internal static void RefreshMarksmen(System.Collections.Generic.IReadOnlyList<Agent> agents)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live)
            return;
        for (var i = 0; i < agents.Count; i++)
        {
            var agent = agents[i];
            if (agent != null && agent.IsHuman && agent.IsActive() && runtime.ProfileOf(agent.Character).Traits.Marksman != null)
                agent.UpdateAgentProperties();
        }
    }
}
