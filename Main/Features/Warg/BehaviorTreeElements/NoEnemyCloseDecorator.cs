using BehaviorTrees;
using BehaviorTreeWrapper.BlackBoardClasses;
using TAOM.Features.AdvancedCombat;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.Warg.BehaviorTreeElements;

public class NoEnemyCloseDecorator : BTReturnFalseDecorator, IBTBannerlordBase
{
    private const float EnemyRange = 60f;

    private readonly struct WargSide
    {
        public WargSide(Agent warg, Agent rider, Team team)
        {
            Warg = warg;
            Rider = rider;
            Team = team;
        }

        public Agent Warg { get; }
        public Agent Rider { get; }
        public Team Team { get; }
    }

    /// <summary>
    /// Compares <c>Team</c> references, not <c>Side</c>: an allied team counts as an enemy here, as it always has.
    /// </summary>
    private static readonly SpatialGrid.ScanTest<Agent, WargSide> IsOtherTeam = static (Agent agent, ref WargSide side) =>
        agent != side.Warg && agent != side.Rider && agent.Team != null && agent.Team != side.Team && agent.IsActive();

    BTBlackboardValue<Agent> _agent;
    public BTBlackboardValue<Agent> Agent { get => _agent; set => _agent = value; }

    /// <summary>
    /// Runs on every tick of every ridden warg's tree, so it skips the cells of its own team, stops at the first enemy and allocates nothing.
    /// </summary>
    public override bool Evaluate()
    {
        Agent agent = Agent.GetValue();
        Agent rider = agent.RiderAgent;
        Team wargTeam = rider?.Team ?? agent.Team;
        uint wantedTeams = SpatialGrid.TeamsOtherThan(wargTeam, includeNoTeam: false);
        var side = new WargSide(agent, rider, wargTeam);
        return !SpatialGrid.Instance.AnyAgentInRadius(agent.Position, EnemyRange, IsOtherTeam, ref side, wantedTeams);
    }
}
