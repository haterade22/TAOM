using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

internal partial interface ICommandTrialHost
{
    /// <summary>
    /// Orders every company of the player's team that has soldiers to hold where it stands, in a line, facing the enemy (#1652 slice 10): no charge. The first call also adds the probe's mission logic.
    /// A write to formations: call it after the in-mission-tick marker.
    /// </summary>
    void BraceHoldLine();

    /// <summary>The soldiers of the player's team nearest the enemy riders, on foot, human and AI controlled, at most <paramref name="limit"/> of them; returns how many. It reads agents: call it after the in-mission-tick marker.</summary>
    int BraceChooseProbes(int limit);

    /// <summary>The metres from the nearest probe to the nearest enemy rider; NaN when there is none. It reads agents: call it after the in-mission-tick marker.</summary>
    float BraceNearestRider();

    /// <summary>The counts of the chosen soldiers before any component or claim is on them: what the AI did alone. It reads agents: call it after the in-mission-tick marker, before <see cref="BraceArm"/>.</summary>
    BracePre BraceReadBeforeArm();

    /// <summary>
    /// Puts the AI input component on each chosen soldier and claims his AI input callback. Returns how many were armed; zero when none could be (the claims are then back). A write to agents:
    /// call it after the in-mission-tick marker.
    /// </summary>
    int BraceArm();

    /// <summary>One look at the armed probes: the counts of this second and the blows so far. It reads agents: call it after the in-mission-tick marker.</summary>
    BraceLook BraceRead();

    /// <summary>Ends the hold: the components go quiet, every claim goes back and the components leave the agents. A write to agents: call it after the in-mission-tick marker.</summary>
    void BraceDisarm();

    /// <summary>Asks the mission tick to give every claim back, for a failed step or an aborted script. It writes nothing to the engine, so the screen tick may call it.</summary>
    void BraceReleaseLater();
}
