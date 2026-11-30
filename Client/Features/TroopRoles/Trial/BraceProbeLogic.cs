using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The mission behavior that holds the brace probe's soldiers (#1652 slice 10, docs/features/troop-roles.md). The command trial's host adds it to the mission with the first hold order, and it
/// does nothing until the step arms the probes. It gives the engine's hit callback and its mission tick to <see cref="BraceProbeSoldiers"/>, and is the one place that gives every claim back
/// from the main thread when a failed step or an aborted script asks (<see cref="RequestRelease"/> only sets a flag, so the screen tick may call it) and when the mission ends.
/// </summary>
internal sealed class BraceProbeLogic : MissionLogic
{
    private volatile bool _releaseRequested;

    internal BraceProbeLogic(IModLogger logger) => Soldiers = new BraceProbeSoldiers(logger);

    internal BraceProbeSoldiers Soldiers { get; }

    /// <summary>Asks the next mission tick to give every claim back. Writes nothing to the engine.</summary>
    internal void RequestRelease() => _releaseRequested = true;

    public override void OnMissionTick(float dt)
    {
        if (_releaseRequested)
        {
            _releaseRequested = false;
            Soldiers.Disarm();
        }

        Soldiers.RefreshUsage();
    }

    public override void OnAgentHit(Agent affectedAgent, Agent affectorAgent, in MissionWeapon affectorWeapon, in Blow blow, in AttackCollisionData attackCollisionData) =>
        Soldiers.OnBlow(affectedAgent, affectorAgent);

    protected override void OnEndMission() => Soldiers.Abandon();
}
