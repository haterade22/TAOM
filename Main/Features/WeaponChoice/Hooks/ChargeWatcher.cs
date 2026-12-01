using System;
using System.Collections.Generic;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.WeaponChoice.Hooks;

/// <summary>
/// The charge state of every foot formation of one mission (#1666): it asks
/// <see cref="ChargeScan"/> about each formation, steps its state with
/// <see cref="PolearmReadiness.Step"/>, publishes a change on the <see cref="ChargeBoard"/> and
/// hands the soldiers to <see cref="ChargeOrders"/>.
///
/// It remembers which soldiers it gave the raised favour to. The engine recomputes a soldier's
/// stats only on a few events (a mount, an order's defensiveness or arrangement, a captain or
/// banner change, ammunition), and a wield or a change of formation is not one of them, so a soldier who left a charged formation would keep the raised
/// favour for the rest of the battle if the release refreshed the formation's present members
/// alone. The release refreshes both: the soldiers remembered and the present members. A soldier
/// who joins a charged formation (a reinforcement spawn, a transfer) gets the raised favour at his
/// own stat update, so each scan of a formation still under the charge remembers its present
/// members too.
///
/// Main thread only. One instance per mission.
/// </summary>
internal sealed class ChargeWatcher
{
    /// <summary>A charge state ends when no threat was seen for this long: horse that wheel come again.</summary>
    public const float HoldSeconds = 3f;

    private readonly ChargeBoard _board;
    private readonly ChargeOrders _orders;
    private readonly Dictionary<Formation, ChargeWatch> _watches = new();
    private readonly Dictionary<Formation, HashSet<Agent>> _raised = new();
    private readonly List<Formation> _charged = new();
    private readonly Action<Agent> _raise;
    private readonly Action<Agent> _remember;
    private HashSet<Agent>? _current;

    public ChargeWatcher(ChargeBoard board, ChargeOrders orders)
    {
        _board = board;
        _orders = orders;
        _raise = agent =>
        {
            _current!.Add(agent);
            _orders.Enqueue(agent, order: true);
        };
        _remember = agent => _current!.Add(agent);
    }

    public long Onsets { get; private set; }

    public bool IsStillCharged(Agent agent)
    {
        var formation = agent.Formation;
        var team = formation?.Team;
        return formation != null && team != null && _board.IsCharged(agent.Mission, team.TeamIndex, formation.Index);
    }

    /// <summary>
    /// With <paramref name="watching"/> false (the switch went off, the mission left battle mode)
    /// every formation reads "no threat", so each charge state runs out through its hold and
    /// releases in the ordinary way.
    /// </summary>
    public void Scan(Mission mission, float step, bool watching)
    {
        var teams = mission.Teams;
        for (var t = 0; t < teams.Count; t++)
        {
            var team = teams[t];
            var formations = team.FormationsIncludingSpecialAndEmpty;
            for (var i = 0; i < formations.Count; i++)
            {
                var formation = formations[i];
                var threatened = watching && ChargeScan.IsWatched(formation) && ChargeScan.IsCharged(formation);
                if (!threatened && !_watches.ContainsKey(formation))
                    continue;
                _watches.TryGetValue(formation, out var watch);
                var change = PolearmReadiness.Step(ref watch, threatened, step, HoldSeconds);
                if (change == ChargeChange.Release)
                    Release(mission, formation);
                else
                    _watches[formation] = watch;
                if (change == ChargeChange.Onset)
                    Raise(mission, formation);
                else if (watch.Charged)
                    Remember(formation);
            }
        }
    }

    /// <summary>Ends every charge state now and queues its soldiers for the stat update that reads the ordinary favour.</summary>
    public void ReleaseAll(Mission mission)
    {
        _charged.Clear();
        _charged.AddRange(_watches.Keys);
        for (var i = 0; i < _charged.Count; i++)
            Release(mission, _charged[i]);
        _charged.Clear();
        _board.Clear();
    }

    public void Clear()
    {
        _watches.Clear();
        _raised.Clear();
    }

    private void Raise(Mission mission, Formation formation)
    {
        Onsets++;
        _board.Set(mission, formation.Team.TeamIndex, formation.Index, charged: true);
        _current = RaisedOf(formation);
        formation.ApplyActionOnEachUnit(_raise);
        _current = null;
    }

    private void Remember(Formation formation)
    {
        _current = RaisedOf(formation);
        formation.ApplyActionOnEachUnit(_remember);
        _current = null;
    }

    private HashSet<Agent> RaisedOf(Formation formation)
    {
        if (!_raised.TryGetValue(formation, out var raised))
            _raised[formation] = raised = new HashSet<Agent>();
        return raised;
    }

    private void Release(Mission mission, Formation formation)
    {
        _watches.Remove(formation);
        _board.Set(mission, formation.Team.TeamIndex, formation.Index, charged: false);
        if (!_raised.TryGetValue(formation, out var raised))
            raised = new HashSet<Agent>();
        _raised.Remove(formation);
        _current = raised;
        formation.ApplyActionOnEachUnit(_remember);
        _current = null;
        foreach (var agent in raised)
            _orders.Enqueue(agent, order: false);
    }
}
