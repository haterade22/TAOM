using System;
using TAOM.Adapters;
using TAOM.Features.AdvancedCombat;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.Warg.BehaviorTreeElements;

/// <summary>
/// The question both bite decorators ask in every frame of every ridden warg: is any enemy on foot where a bite would likely land?
/// It looks in the same 10 m of cells the decorators always looked in, because the grid's cells are up to two seconds old and an enemy
/// who crossed a cell border since the last rebuild is only in the cells a wide box covers. What it saves is the work inside those cells:
/// an agent of the warg's side, a mount or a rider costs no position read, an enemy past the bite's reach costs no adapter lookup, and
/// the scan stops at the first bite that is likely to land (#1717).
/// </summary>
internal static class WargBiteScan
{
    /// <summary>The range the decorators scanned before: the cells it covers, and the farthest an enemy can be.</summary>
    internal const float ScanRange = 10f;

    // A float margin so that rounding never turns away an enemy IsAttackLikelyToHit would accept.
    private const float ReachMargin = 0.01f;
    private const float ConeDegrees = 30f;

    private readonly struct BiteScan
    {
        public BiteScan(Agent warg, IMissionAdapterFactory adapterFactory, BattleSideEnum side, float reachSquared)
        {
            Warg = warg;
            AdapterFactory = adapterFactory;
            Side = side;
            ReachSquared = reachSquared;
        }

        public Agent Warg { get; }
        public IMissionAdapterFactory AdapterFactory { get; }
        public BattleSideEnum Side { get; }
        public float ReachSquared { get; }
    }

    // The tests run in the order of their cost: references, the managed team, the native state and flags, the position, and only for an
    // enemy in reach the adapters and the cone.
    private static readonly Func<Agent, BiteScan, bool> CouldBite = static (agent, scan) =>
    {
        Agent warg = scan.Warg;
        if (agent == warg || agent == warg.RiderAgent || agent.IsMount)
            return false;
        // An agent with no team counts as another side, as it did in the scans this replaces.
        if (agent.Team?.Side == scan.Side || !agent.IsActive())
            return false;
        // The first test of AgentAdapter.IsAttackLikelyToHit, on the same two positions.
        if (!((agent.Position - warg.Position).LengthSquared <= scan.ReachSquared))
            return false;
        return scan.AdapterFactory.GetAgentAdapter(agent).IsAttackLikelyToHit(scan.AdapterFactory.GetAgentAdapter(warg), ConeDegrees, WargConfig.WargAttackRange);
    };

    /// <summary>
    /// The square of the farthest an enemy can be and still be a likely bite. <c>AgentAdapter.IsAttackLikelyToHit</c> answers false when the
    /// distance exceeds the attack distance plus the attacker's forward speed (never below zero), so an enemy past that distance is no
    /// likely bite whatever the cone says. A speed that is no number, or a reach past <see cref="ScanRange"/>, gives the scan range.
    /// </summary>
    internal static float ReachSquared(float forwardSpeed)
    {
        float reach = WargConfig.WargAttackRange + Math.Max(forwardSpeed, 0f) + ReachMargin;
        return reach < ScanRange ? reach * reach : ScanRange * ScanRange;
    }

    /// <summary>True when an enemy on foot within <see cref="ScanRange"/> of <paramref name="warg"/> is likely to be hit by its bite. A warg with no team bites no one.</summary>
    internal static bool AnyLikelyBite(Agent warg, IMissionAdapterFactory adapterFactory)
    {
        // A mount has no Team, and the rider can leave while the rage selector waits on the decorator.
        Team team = warg.RiderAgent?.Team ?? warg.Team;
        if (team == null)
            return false;
        return AnyLikelyBiteFrom(warg, team.Side, warg.MovementVelocity.Y, adapterFactory);
    }

    /// <summary>The scan itself, from the two facts <see cref="AnyLikelyBite"/> reads off the engine: the side the warg fights for and its forward speed. Tests call it with both.</summary>
    internal static bool AnyLikelyBiteFrom(Agent warg, BattleSideEnum side, float forwardSpeed, IMissionAdapterFactory adapterFactory)
    {
        var scan = new BiteScan(warg, adapterFactory, side, ReachSquared(forwardSpeed));
        return SpatialGrid.Instance.AnyAgentInRadius(warg.Position, ScanRange, CouldBite, scan);
    }
}
