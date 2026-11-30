using System.Collections.Generic;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks.Behaviors;

/// <summary>
/// Gives every formation of every team the <see cref="BehaviorSetSpears"/> and <see cref="BehaviorShelterInRing"/> behaviours, once each. A formation keeps one <c>FormationAI</c> and one behaviour list for
/// its whole life (<c>Formation.cs:2874</c>, <c>FormationAI.cs:41</c>; only <c>Mission.ResetMission</c>, which multiplayer rounds call, builds a new one), empty formations included, so a formation that fills later already has it. Called from the
/// mission tick on the main thread: the engine waits for the async AI tick at the start of a frame (<c>Mission.OnPreTick</c>, <c>WaitTickCompletion</c>) and starts
/// the next one after the mission behaviours have ticked, so no AI tick walks a behaviour list while this adds to it.
/// </summary>
internal static class SpearBraceInstaller
{
    /// <summary>
    /// Adds the behaviours where they are missing. Returns how many formations got the spear behaviour. The spear behaviour goes in first: when every
    /// behaviour of a formation weighs nothing, the engine runs the first one in the list with a weight factor (<c>FormationAI.cs:172-201</c>), and a
    /// spear behaviour at no weight gives no arrangement order, where the shelter's activation would square the formation up.
    /// </summary>
    public static int Ensure(IReadOnlyList<Team> teams)
    {
        var added = 0;
        for (var t = 0; t < teams.Count; t++)
        {
            var formations = teams[t].FormationsIncludingSpecialAndEmpty;
            for (var i = 0; i < formations.Count; i++)
            {
                var ai = formations[i].AI;
                if (ai == null)
                    continue;
                if (ai.GetBehavior<BehaviorSetSpears>() == null)
                {
                    ai.AddAiBehavior(new BehaviorSetSpears(formations[i]));
                    added++;
                }
                if (ai.GetBehavior<BehaviorShelterInRing>() == null)
                    ai.AddAiBehavior(new BehaviorShelterInRing(formations[i]));
            }
        }
        return added;
    }
}
