using System;
using System.Diagnostics;
using TAOM.Features.DreadAura.Hooks;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The engine side of morale sway (#1652 slices 5 and 6, docs/features/troop-roles.md): the slow drift of morale by the state of the battle, and the
/// one pass over a team whose general has fallen. Main thread, from <see cref="TeamBattleTicker.Tick"/> on every frame of the battle while the gate is
/// live. Which soldiers a frame touches is <see cref="SwayWalker"/>'s (at most 64, over all teams together, each soldier about once in two seconds); what a
/// visit does is <see cref="SwayMath"/>'s. A soldier is looked up by his index in his team's active agents in the frame he is named in, checked against the
/// count read in that frame, and let go: nothing here holds an agent across frames, because the engine hands a deleted agent's index to the next one built.
/// The write goes through <see cref="DreadAgentGate.CanAffect"/> (a live AI-controlled human with a morale component, which in co-op is also the test that this
/// peer owns him), never for a soldier who is routing. The drift is signed and written directly: it needs no morale model, which would divide by the soldier's
/// morale resistance and cannot tell a loss from a gain (docs/features/dread-aura.md). With no sway row in the data a frame costs one bool test. A throw
/// stands the sway down for the mission after one log line. Boundary code, game-tested (ADR-008).
/// </summary>
public sealed class SwayRunner
{
    private readonly TroopRoleRuntime _runtime;
    private readonly SwayWalker _walker = new SwayWalker();
    private readonly SwayVisit[] _visits = new SwayVisit[SwayWalker.MaxVisitsPerFrame];
    private int[] _counts = new int[8];
    private bool _looked;
    private bool _anySway;
    private bool _anyLeaderLoss;
    private float _ceiling = SwayMath.DefaultDriftCeiling;
    private bool _disabled;

    public SwayRunner(TroopRoleRuntime runtime) => _runtime = runtime;

    /// <summary>One frame. Does nothing while the data has no sway row or after a throw.</summary>
    public void Tick(Mission mission, float now)
    {
        if (_disabled)
            return;
        if (!_looked)
        {
            _looked = true;
            _anySway = _runtime.Resolver.HasAnySway;
            _anyLeaderLoss = _runtime.Resolver.HasAnyLeaderLoss;
            _ceiling = _runtime.Resolver.DriftCeiling;
        }
        if (!_anySway)
            return;
        try
        {
            Run(mission, now);
        }
        catch (Exception ex)
        {
            _disabled = true;
            _runtime.Board.Clear();
            _runtime.Logger.LogError($"[TroopRoles] the morale sway stands down for this mission after {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    private void Run(Mission mission, float now)
    {
        _runtime.Board.SetNow(now);
        var teams = mission.Teams;
        var count = teams.Count;
        if (count > _counts.Length)
            _counts = new int[count];
        for (var i = 0; i < count; i++)
        {
            var team = teams[i];
            _counts[i] = team.ActiveAgents.Count;
            NoteLeader(team.TeamIndex, i, now);
        }

        var n = _walker.Plan(now, count, _counts, _visits);
        if (n == 0)
            return;
        var started = Stopwatch.GetTimestamp();
        for (var v = 0; v < n; v++)
            Visit(teams[_visits[v].Team], in _visits[v]);
        _runtime.Telemetry.NoteSwayFrame(Stopwatch.GetTimestamp() - started);
    }

    /// <summary>
    /// A team whose general the board has applied as fallen: the rage clock starts, once, and, when the data names a leader loss for any culture, the one
    /// chieftain pass over his own team is queued. The team's position in the mission's list names it to the walker; the board's index names it to the board.
    /// </summary>
    private void NoteLeader(int teamIndex, int slot, float now)
    {
        if (!_runtime.Board.IsLeaderDead(teamIndex) || !_runtime.Board.RecordFall(teamIndex, now))
            return;
        if (_anyLeaderLoss && _walker.StartLeaderPass(slot))
            _runtime.Telemetry.CountLeaderPass();
    }

    /// <summary>One soldier of one team, by index. A soldier who left the list since the walker counted it is skipped.</summary>
    private void Visit(Team team, in SwayVisit visit)
    {
        var agent = SoldierAt(team.ActiveAgents, visit.Index);
        if (!DreadAgentGate.CanAffect(agent))
            return;
        var ai = agent.CommonAIComponent;
        if (ai.IsPanicked || ai.IsRetreating)
            return;
        if (TroopRoleHooks.IsFearless(agent))
            return;
        var profile = _runtime.ProfileOf(agent.Character);
        if (profile.Sway == null)
            return;
        if (visit.Kind == SwayVisitKind.Leader)
            Shake(agent, ai, profile);
        else
            Drift(agent, ai, profile.Sway, team.TeamIndex, visit.Elapsed);
    }

    /// <summary>
    /// The soldier at an index of a team's list, or null. The engine can remove a soldier from this list off the main thread (<c>Mission.OnAgentRemoved</c>,
    /// <c>Team.cs:669</c>, #634), so the list can shrink between the count and the read: the read is then out of range, and the visit is skipped, where a throw
    /// would stand the sway down for the whole mission. The gate that follows takes a null and a soldier who has just left.
    /// </summary>
    private static Agent? SoldierAt(MBReadOnlyList<Agent> list, int index)
    {
        if ((uint)index >= (uint)list.Count)
            return null;
        try
        {
            return list[index];
        }
        catch (ArgumentOutOfRangeException)
        {
            return null; // swallow-ok: the list shrank on another thread between the count and the read; the soldier is skipped
        }
    }

    /// <summary>The drift: his culture's weights against his team's row of the board, applied for the seconds since his team's last pass, between the floor and the data's ceiling.</summary>
    private void Drift(Agent agent, CommonAIComponent ai, SwayTrait sway, int teamIndex, float elapsed)
    {
        if (!sway.DriftsMorale)
            return;
        var reading = _runtime.Board.Read(teamIndex);
        var morale = ai.Morale;
        var next = SwayMath.Apply(morale, _ceiling, SwayMath.Drift(sway, in reading), elapsed);
        if (!(next > morale || next < morale))
            return;
        agent.ChangeMorale(next - morale);
        _runtime.Telemetry.CountDriftVisit(next - morale);
    }

    /// <summary>The chieftain pass: his culture's leader loss times his fear factor (the one the dread aura reads, not counted as a dread target), never below one.</summary>
    private void Shake(Agent agent, CommonAIComponent ai, TroopRoleProfile profile)
    {
        var sway = profile.Sway!;
        if (!sway.HasLeaderLoss)
            return;
        var fear = _runtime.Service.FearFactor(profile.Traits.ShockResist?.FearPercent ?? 0f);
        var morale = ai.Morale;
        var next = SwayMath.Shake(morale, sway.LeaderLoss, fear);
        if (!(next < morale))
            return;
        agent.ChangeMorale(next - morale);
        _runtime.Telemetry.CountShaken();
    }
}
