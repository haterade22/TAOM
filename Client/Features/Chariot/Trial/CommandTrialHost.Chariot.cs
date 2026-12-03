using System.Collections.Generic;
using TaleWorlds.MountAndBlade;
using TAOM.Features.Chariot;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The chariot step's window onto the engine: the riders of the chariot troop, what their mounts' skeletons are called, and the speed of the chariot mounts.
/// The step names no mount item: a rider is known by his troop, and a mount is a chariot mount by the name of its skeleton (<see cref="ChariotTrialRules.IsChariotSkeleton"/>).
/// </summary>
internal sealed partial class CommandTrialHost
{
    /// <summary>Keyed by the agent object, never by its index: the engine gives a deleted agent's index to the next agent it builds.</summary>
    private readonly HashSet<Agent> _chariotRiders = new();

    /// <summary>
    /// The speed of a mount is the length of <c>Agent.MovementVelocity</c>, as the spider step reads it. The comparison lets a NaN through, so a speed that is no
    /// number reaches the pass rule and fails it. The identity is read from the kept rider's mount when it lives, else from the first rider's mount, on any skeleton.
    /// </summary>
    public ChariotReading ReadChariots()
    {
        var team = _mission.PlayerTeam;
        if (team == null)
            return new ChariotReading(0, 0, 0f, ChariotMountIdentity.None);

        foreach (var agent in team.ActiveAgents)
        {
            if (agent.IsHuman && IsChariotRider(agent))
                _chariotRiders.Add(agent);
        }

        var alive = 0;
        var mounted = 0;
        var top = 0f;
        Agent? shown = null;
        foreach (var rider in _chariotRiders)
        {
            if (!IsLive(rider))
                continue;
            alive++;
            var mount = LiveMountOf(rider);
            if (mount == null)
                continue;
            if (shown == null || rider == _chosenAgent)
                shown = mount;
            if (!ChariotTrialRules.IsChariotSkeleton(SkeletonOf(mount)))
                continue;
            mounted++;
            var speed = mount.MovementVelocity.Length;
            if (speed > top || float.IsNaN(speed))
                top = speed;
        }

        return new ChariotReading(alive, mounted, top, shown == null ? ChariotMountIdentity.None : IdentityOf(shown));
    }

    public bool ChooseChariotRider()
    {
        _chosenAgent = null;
        _chosenFormation = null;
        _adapter.TrialKeepTarget = null;
        var team = _mission.PlayerTeam;
        if (team == null)
            return false;

        foreach (var agent in team.ActiveAgents)
        {
            if (!agent.IsHuman || !IsChariotRider(agent))
                continue;
            var mount = LiveMountOf(agent);
            if (mount == null || !ChariotTrialRules.IsChariotSkeleton(SkeletonOf(mount)))
                continue;

            _chosenAgent = agent;
            _adapter.TrialKeepTarget = agent;
            return true;
        }

        return false;
    }

    public float ViewPitch() => _adapter.TryReadCamera(out var camera, out _) ? camera.Pitch : float.NaN;

    /// <summary>A live soldier of the chariot troop. <c>IsLive</c> guards the Agent before each native read.</summary>
    private static bool IsChariotRider(Agent agent) => IsLive(agent) && agent.Character?.StringId == ChariotTrialRows.TroopId;

    private static Agent? LiveMountOf(Agent rider)
    {
        if (!IsLive(rider))
            return null;
        var mount = rider.MountAgent;
        return mount != null && IsLive(mount) ? mount : null;
    }

    /// <summary>The skeleton name of the mount's action set, null for an action set that is not valid.</summary>
    private static string? SkeletonOf(Agent mount) => mount.ActionSet.IsValid ? mount.ActionSet.GetSkeletonName() : null;

    /// <summary>
    /// What the engine says about a living mount: the action set's skeleton name, the Monster id, the name and bone count of the skeleton its visuals hold
    /// (they prove that the rig was built; whether the engine builds it from the action set's skeleton is not proved, so an equal name is no second proof) and the agent scale.
    /// </summary>
    private static ChariotMountIdentity IdentityOf(Agent mount)
    {
        var skeleton = mount.AgentVisuals?.GetSkeleton();
        var built = skeleton != null && skeleton.IsValid;
        return new ChariotMountIdentity(SkeletonOf(mount) ?? "", mount.Monster?.StringId ?? "", built ? skeleton!.GetName() ?? "" : "", built ? skeleton!.GetBoneCount() : -1, mount.AgentScale);
    }
}
