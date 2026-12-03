using System.Collections.Generic;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

internal partial interface ICommandTrialHost
{
    /// <summary>
    /// The roles_slow probe (#1690): takes the player's live mounted soldiers in agent order, without the hero, at most sixty, as the riders whose group is <see cref="SlowTrialRules.GroupOf"/> of their place, and forgets any earlier slow.
    /// Returns how many it holds. It stores a table and writes no agent: call it after the in-mission-tick marker.
    /// </summary>
    int SlowEnrol();

    /// <summary>Stores where each enrolled mount stands, the start of the metres that <see cref="ReadSlow"/> gives. It stores a table and writes no agent.</summary>
    void SlowMark();

    /// <summary>
    /// What the enrolled riders of <paramref name="group"/> do now: those alive and mounted, the mean ceiling, the mounts that lost the MountSpeed written to them (a banner that falls rebuilds the stats of its formation's mounts), the speed of the mounts, the metres moved since <see cref="SlowMark"/> and the nearest enemy.
    /// It reads agents: call it after the in-mission-tick marker.
    /// </summary>
    SlowReading ReadSlow(int group);

    /// <summary>
    /// Multiplies the MountSpeed of each mount of <paramref name="group"/> by <see cref="SlowTrialRules.Factor"/> of <paramref name="percent"/> and pushes it to the engine (<c>UpdateCustomDrivenProperties</c>). A mount is written once for the whole run:
    /// a second call for it changes nothing, because a second write would multiply again. Returns how many mounts it wrote. It writes agents: call it right after the in-mission-tick marker.
    /// </summary>
    int SlowWrite(int group, int percent);

    /// <summary>Sets <c>HumanAIComponent.FormationSpeedAdjustmentEnabled</c>, the engine's limiter of a rider's speed to his formation's. The probe turns it off for one charge and the braking and puts it back itself; a run that ends inside them gets it back from <see cref="CommandTrialRun.Close"/>.</summary>
    void SlowLimiter(bool on);

    /// <summary>The microseconds that <c>UpdateAgentProperties</c> takes for each enrolled live mount, once each. It rebuilds the mount's stats, so it also ends every slow written: call it last, right after the in-mission-tick marker.</summary>
    IReadOnlyList<double> SlowRefreshTimes();
}
