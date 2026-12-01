using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Hooks;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The roles step's window onto the engine (#1649): the Troop Roles counts of the mission, and the live soldiers of each side. Both are reads.</summary>
internal sealed partial class CommandTrialHost
{
    private readonly System.Diagnostics.Stopwatch _realClock = System.Diagnostics.Stopwatch.StartNew();

    public double RealSeconds => _realClock.Elapsed.TotalSeconds;

    public RolesReading ReadRoles()
    {
        var logic = _mission.GetMissionBehavior<TroopRolesMissionLogic>();
        return logic == null ? new RolesReading(false, new TroopRoleSnapshot()) : new RolesReading(logic.IsLive, logic.ReadSnapshot());
    }

    public float ReadPlayerRatio()
    {
        var runtime = TroopRoleHooks.Runtime;
        var team = _mission.PlayerTeam;
        return runtime == null || team == null ? float.NaN : runtime.Board.RatioOf(team.TeamIndex);
    }

    /// <summary>The stamina steps already count the live humans of a side with mounts left out: the same count this step needs.</summary>
    public int CountRoleSoldiers(bool enemies) => CountStaminaSoldiers(enemies);

    /// <summary>The live humans of the troop on the side of the player's enemies, counted the way <see cref="CountRoleSoldiers"/> counts a side: a mount is not a soldier.</summary>
    public int CountEnemyTroop(string troopId)
    {
        var team = _mission.PlayerTeam;
        if (team == null)
            return 0;

        var count = 0;
        foreach (var agent in _mission.AllAgents)
        {
            if (!IsLive(agent) || !agent.IsHuman || agent.IsMount || agent.Team == null)
                continue;
            if (agent.Team.IsEnemyOf(team) && agent.Character?.StringId == troopId)
                count++;
        }

        return count;
    }
}
