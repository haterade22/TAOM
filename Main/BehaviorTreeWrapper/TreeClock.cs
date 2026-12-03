using TaleWorlds.MountAndBlade;

namespace BehaviorTreeWrapper;

/// <summary>
/// The one clock the creature trees' timers read: mission time, so a wait follows a pause, slow motion and fast
/// forward as the blows do.
/// </summary>
public static class TreeClock
{
    /// <summary>Set by tests only; they must put it back.</summary>
    internal static System.Func<float>? Source;

    public static float Now => Source?.Invoke() ?? Mission.Current?.CurrentTime ?? 0f;
}
