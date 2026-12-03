using TAOM.Adapters;
using TAOM.Features.AdvancedCombat;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.Warg.BehaviorTreeElements;

/// <summary>
/// The question both bite decorators ask in every frame of every ridden warg: is any enemy that is no mount where a bite would likely land?
/// It looks in the same 10 m of cells the decorators always looked in, because the grid's cells are up to two seconds old and an enemy
/// who crossed a cell border since the last rebuild is only in the cells a wide box covers. What it saves is the work inside those cells:
/// an agent of the warg's side, a mount or a rider costs no position read, an enemy past the bite's reach costs no adapter lookup, and
/// the scan stops at the first bite that is likely to land (#1717).
/// </summary>
internal static class WargBiteScan
{
    /// <summary>The range the decorators scanned before: the cells it covers, and the farthest an enemy can be.</summary>
    internal const float ScanRange = 10f;

    /// <summary>A float margin so that rounding never turns away an enemy <c>IsAttackLikelyToHit</c> would accept.</summary>
    private const float ReachMargin = 0.01f;
    private const float ConeDegrees = 30f;

    private struct BiteScan
    {
        public BiteScan(Agent warg, Agent? rider, Vec3 wargPosition, IMissionAdapterFactory adapterFactory, BattleSideEnum side, float reachSquared)
        {
            Warg = warg;
            Rider = rider;
            WargPosition = wargPosition;
            AdapterFactory = adapterFactory;
            Side = side;
            ReachSquared = reachSquared;
            WargAdapter = null;
        }

        public Agent Warg { get; }
        public Agent? Rider { get; }
        public Vec3 WargPosition { get; }
        public IMissionAdapterFactory AdapterFactory { get; }
        public BattleSideEnum Side { get; }
        public float ReachSquared { get; }
        public IAgentAdapter? WargAdapter;
    }

    /// <summary>
    /// Runs in cost order: references, the managed team (no team counts as another side, as in the scans this replaces),
    /// the native flags and state (<c>IsMount</c>, <c>IsActive</c>), the position against <see cref="AgentAdapter.AttackReach"/>,
    /// and only for an enemy in reach the adapters (the warg's looked up once) and the cone.
    /// </summary>
    private static readonly SpatialGrid.ScanTest<Agent, BiteScan> CouldBite = static (Agent agent, ref BiteScan scan) =>
    {
        if (agent == scan.Warg || agent == scan.Rider)
            return false;
        if (agent.Team?.Side == scan.Side)
            return false;
        if (agent.IsMount || !agent.IsActive())
            return false;
        if (!((agent.Position - scan.WargPosition).LengthSquared <= scan.ReachSquared))
            return false;
        IAgentAdapter wargAdapter = scan.WargAdapter ??= scan.AdapterFactory.GetAgentAdapter(scan.Warg);
        return scan.AdapterFactory.GetAgentAdapter(agent).IsAttackLikelyToHit(wargAdapter, ConeDegrees, WargConfig.WargAttackRange);
    };

    /// <summary>
    /// The square of the farthest an enemy can be and still be a likely bite. <c>AgentAdapter.IsAttackLikelyToHit</c> shares
    /// <see cref="AgentAdapter.AttackReach"/> before its cone check, so an enemy past that distance is no likely bite whatever
    /// the cone says. A speed that is no number, or a reach past <see cref="ScanRange"/>, gives the scan range.
    /// </summary>
    internal static float ReachSquared(float forwardSpeed)
    {
        float reach = AgentAdapter.AttackReach(WargConfig.WargAttackRange, forwardSpeed) + ReachMargin;
        return reach < ScanRange ? reach * reach : ScanRange * ScanRange;
    }

    /// <summary>
    /// True when an enemy that is no mount within <see cref="ScanRange"/> of <paramref name="warg"/> is likely to be hit by its bite.
    /// A mount has no <c>Team</c>, and its rider can leave while the rage selector waits on the decorator; a warg with no team bites no one.
    /// </summary>
    internal static bool AnyLikelyBite(Agent warg, IMissionAdapterFactory adapterFactory)
    {
        Agent? rider = warg.RiderAgent;
        Team? team = rider?.Team ?? warg.Team;
        if (team == null)
            return false;
        return Scan(warg, rider, team, warg.MovementVelocity.Y, adapterFactory);
    }

    /// <summary>The scan itself, from the warg's team and the forward speed <see cref="AnyLikelyBite"/> reads off the engine. Tests call it with both.</summary>
    internal static bool AnyLikelyBiteFrom(Agent warg, Team team, float forwardSpeed, IMissionAdapterFactory adapterFactory) =>
        Scan(warg, warg.RiderAgent, team, forwardSpeed, adapterFactory);

    private static bool Scan(Agent warg, Agent? rider, Team team, float forwardSpeed, IMissionAdapterFactory adapterFactory)
    {
        Vec3 wargPosition = warg.Position;
        var scan = new BiteScan(warg, rider, wargPosition, adapterFactory, team.Side, ReachSquared(forwardSpeed));
        uint wantedTeams = SpatialGrid.TeamsOtherThan(team, includeNoTeam: true);
        return SpatialGrid.Instance.AnyAgentInRadius(wargPosition, ScanRange, CouldBite, ref scan, wantedTeams);
    }
}
