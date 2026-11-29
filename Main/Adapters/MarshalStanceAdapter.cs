using System.Collections.Generic;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Adapters;

/// <summary>
/// <see cref="IMarshalStanceAdapter"/> over the current mission. Reads touch formations only: <c>Team.FormationsIncludingSpecialAndEmpty</c>,
/// <c>CountOfUnits</c>, <c>CurrentPosition</c>, <c>Depth</c> and the query system's class flags, never a nearby-agent query. Writes go through the
/// player team's master controller (<c>Team.MasterOrderController</c>), whose orders the adapter's own <c>OnOrderIssued</c> listener on the player's
/// controller never sees, so a stance's own orders do not end it. An enemy key is re-resolved on each call and nothing is held between frames.
/// </summary>
internal sealed class MarshalStanceAdapter : IMarshalStanceAdapter
{
    private const int FormationsPerTeam = 16;

    private readonly IModLogger _logger;

    public MarshalStanceAdapter(IModLogger logger) => _logger = logger;

    public StanceCompanyRead? ReadCompany(int company)
    {
        var formation = PlayerFormation(company);
        if (formation == null || formation.CountOfUnits <= 0)
            return null;
        var query = formation.QuerySystem;
        var kind = query.IsRangedFormation || query.IsRangedCavalryFormation ? StanceClass.Ranged : query.IsCavalryFormation ? StanceClass.Riders : StanceClass.Foot;
        var at = formation.CurrentPosition;
        return new StanceCompanyRead(at.x, at.y, false, kind, query.MissileRangeAdjusted, formation.CachedMedianPosition.GetGroundVec3().z);
    }

    public IReadOnlyList<EnemyRead> ReadEnemies()
    {
        var mission = Mission.Current;
        var player = mission?.PlayerTeam;
        var enemies = new List<EnemyRead>();
        if (mission == null || player == null)
            return enemies;
        foreach (var team in mission.Teams)
        {
            if (team == player || !team.IsEnemyOf(player))
                continue;
            foreach (var formation in team.FormationsIncludingSpecialAndEmpty)
            {
                var units = formation.CountOfUnits;
                if (units <= 0)
                    continue;
                var at = formation.CurrentPosition;
                enemies.Add(new EnemyRead(team.TeamIndex * FormationsPerTeam + formation.Index, at.x, at.y, formation.Depth / 2f, units));
            }
        }

        return enemies;
    }

    public bool Charge(int company, int enemyKey)
    {
        var target = EnemyFormation(enemyKey);
        return target != null && Give(company, "MarshalStanceAdapter.Charge", master => master.SetOrderWithFormation(OrderType.Charge, target));
    }

    public bool MoveTo(int company, float x, float y, float z)
    {
        var scene = Mission.Current?.Scene;
        if (scene == null)
            return false;
        var position = new WorldPosition(scene, new Vec3(x, y, MarshalRouteRules.IsFinite(z) ? z : 0f, -1f));
        return position.IsValid && Give(company, "MarshalStanceAdapter.MoveTo", master => master.SetOrderWithPosition(OrderType.Move, position));
    }

    private bool Give(int company, string site, System.Action<OrderController> order)
    {
        var master = Mission.Current?.PlayerTeam?.MasterOrderController;
        var formation = PlayerFormation(company);
        if (master == null || formation == null || formation.CountOfUnits <= 0 || formation.IsAIControlled || !master.IsFormationSelectable(formation))
            return false;
        try
        {
            master.SelectFormation(formation);
            MissionThreadGuard.NoteCall(site, _logger.LogError);
            order(master);
            return true;
        }
        finally
        {
            master.ClearSelectedFormations();
        }
    }

    private static Formation? PlayerFormation(int company)
    {
        var formations = Mission.Current?.PlayerTeam?.FormationsIncludingSpecialAndEmpty;
        return formations != null && company >= 0 && company < formations.Count ? formations[company] : null;
    }

    private static Formation? EnemyFormation(int key)
    {
        var mission = Mission.Current;
        if (mission == null || key < 0)
            return null;
        var teamIndex = key / FormationsPerTeam;
        var index = key % FormationsPerTeam;
        foreach (var team in mission.Teams)
        {
            if (team.TeamIndex != teamIndex)
                continue;
            var formations = team.FormationsIncludingSpecialAndEmpty;
            return index < formations.Count && formations[index].CountOfUnits > 0 ? formations[index] : null;
        }

        return null;
    }
}
