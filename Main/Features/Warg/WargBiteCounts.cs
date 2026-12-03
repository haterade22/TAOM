using System.Threading;

namespace TAOM.Features.Warg;

/// <summary>
/// How many bites the warg code has started and landed since the process began (#1717). The command trial's warg battle reads them once a second
/// and takes differences, so no reset is needed, and the number of bites in a window tells the trial whether two runs fought alike. One
/// interlocked increment per bite, never per frame. Nothing else reads them.
/// </summary>
internal static class WargBiteCounts
{
    private static long _started;
    private static long _landed;

    /// <summary>Bites the tree started: <c>WargAttackService.WargAttack</c> reached its action.</summary>
    internal static long Started => Interlocked.Read(ref _started);

    /// <summary>Bites that reached a target the bite may hit: <c>WargAttackService.HandleWargTargetHit</c> passed its guards and worked out the damage.</summary>
    internal static long Landed => Interlocked.Read(ref _landed);

    internal static void CountStarted() => Interlocked.Increment(ref _started);

    internal static void CountLanded() => Interlocked.Increment(ref _landed);
}
