namespace TAOM.Features.CustomBattles.Muster;

/// <summary>
/// When a horn blower may take his horn action set. Switching the set on an agent that is walking crashed the
/// engine, so the switch waits until he stands. Pure, no engine types.
/// </summary>
internal static class HornSetRule
{
    /// <summary>The bound Agent.cs:3233 uses for near-still before mounting (locomotion velocity, squared).</summary>
    internal const float StandingSpeedSq = 0.25f;

    internal static bool CanSwitchSetNow(float speedSq, float blowingUntil = -1f) => blowingUntil < 0f && speedSq < StandingSpeedSq;
}
