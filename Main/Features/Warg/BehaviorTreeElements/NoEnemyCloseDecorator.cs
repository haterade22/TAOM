using System;
using BehaviorTrees;
using BehaviorTreeWrapper.BlackBoardClasses;
using TAOM.Features.AdvancedCombat;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.Warg.BehaviorTreeElements;

public class NoEnemyCloseDecorator : BTReturnFalseDecorator, IBTBannerlordBase
{
    private const float EnemyRange = 60f;

    // The three facts the test needs about the warg, passed by value so a scan allocates nothing.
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

    // An agent that is neither the warg nor its rider, has a team other than the warg's, and is active. A rule on the Team object, not
    // on the side: an allied team counts as an enemy here, as it always has.
    private static readonly Func<Agent, WargSide, bool> IsOtherTeam = static (agent, side) =>
        agent != side.Warg && agent != side.Rider && agent.Team != null && agent.Team != side.Team && agent.IsActive();

    BTBlackboardValue<Agent> _agent;
    public BTBlackboardValue<Agent> Agent { get => _agent; set => _agent = value; }

    // This runs on every tick of every ridden warg's tree. AnyAgentInRadius stops at the first enemy and builds no list.
    public override bool Evaluate()
    {
        Agent agent = Agent.GetValue();
        Agent rider = agent.RiderAgent;
        Team wargTeam = rider?.Team ?? agent.Team;
        return !SpatialGrid.Instance.AnyAgentInRadius(agent.Position, EnemyRange, IsOtherTeam, new WargSide(agent, rider, wargTeam));
    }
}
