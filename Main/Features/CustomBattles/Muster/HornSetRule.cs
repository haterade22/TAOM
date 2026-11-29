namespace TAOM.Features.CustomBattles.Muster;

/// <summary>
/// When a horn blower may take his horn action set. Switching the set on an agent that is walking crashed the
/// engine, so the switch waits until he stands. Before the deployment ends every unit is held in place, so the
/// switch is always safe then. Pure, no engine types.
/// </summary>
internal static class HornSetRule
{
    /// <summary>The engine's own "standing" bound for the locomotion velocity (Agent.cs uses 0.25 for its stand check).</summary>
    internal const float StandingSpeedSq = 0.25f;

    internal static bool CanSwitchSetNow(bool deploymentFinished, float speedSq) =>
        !deploymentFinished || speedSq < StandingSpeedSq;
}
