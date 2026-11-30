using System.Collections.Generic;
using TAOM.Features.AdvancedCombat;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TrollSkills.Hooks;

/// <summary>
/// Plays the throw on a man a troll's strike threw: the heavy fall of the side the blow came from, or the knock-back for a
/// man who keeps his feet. The first in-game test showed the blows' knock flags alone throwing nobody a strike hit, so the
/// reaction is played directly, the way the warg and the spider project their victims (AgentAdapter.ProjectAgent, the same
/// SetActionChannel arguments). Only a living man on foot whose action set has the clip is touched. Main thread only.
/// </summary>
internal static class TrollThrow
{
    private static readonly Dictionary<string, ActionIndexCache> Actions = new Dictionary<string, ActionIndexCache>();

    internal static bool Play(Agent victim, Vec3 blowOrigin, bool floored)
    {
        bool standing = victim.IsActive() && victim.Health > 0f && victim.IsHuman && !victim.HasMount && AgentSlotIdentity.IsCurrentOccupant(victim);
        if (!standing)
            return false;

        var side = SideOf(CustomAttacksUtils.GetDirectionOfBlow(victim, blowOrigin));
        string name = floored ? TrollThrowClips.Fall(side, victim.GetIsLeftStance()) : TrollThrowClips.KnockBack(side);
        ActionIndexCache action = Resolve(name);
        if (action == ActionIndexCache.act_none || !MBActionSet.CheckActionAnimationClipExists(victim.ActionSet, action))
            return false;

        return victim.SetActionChannel(0, action, true, 0UL, 0f, 1f, -0.2f, 0.4f, 0f, false, -0.2f, 0, true);
    }

    private static ActionIndexCache Resolve(string name)
    {
        if (!Actions.TryGetValue(name, out var action))
        {
            action = ActionIndexCache.Create(name);
            Actions[name] = action;
        }

        return action;
    }

    private static TrollThrowSide SideOf(BlowDirection direction) => direction switch
    {
        BlowDirection.Back => TrollThrowSide.Back,
        BlowDirection.Left => TrollThrowSide.Left,
        BlowDirection.Right => TrollThrowSide.Right,
        _ => TrollThrowSide.Front,
    };
}
