using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>The roles_slow probe's window onto the engine (#1690): the riders it groups, the MountSpeed write and its refresh, the limiter flag and the readings. Keyed by the agent object, never by its index.</summary>
internal sealed partial class CommandTrialHost
{
    private readonly List<(Agent Rider, Agent Mount)> _slowPairs = new();
    private readonly Dictionary<Agent, Vec3> _slowStart = new();
    private readonly HashSet<Agent> _slowWritten = new();
    private readonly Dictionary<Agent, float> _slowSpeedHeld = new();

    public int SlowEnrol()
    {
        _slowPairs.Clear();
        _slowStart.Clear();
        _slowWritten.Clear();
        _slowSpeedHeld.Clear();
        var team = _mission.PlayerTeam;
        if (team == null)
            return 0;

        foreach (var rider in team.ActiveAgents.Where(agent => agent.IsHuman && !agent.IsMainAgent && IsLive(agent)).OrderBy(agent => agent.Index))
        {
            var mount = rider.MountAgent;
            if (mount?.AgentDrivenProperties == null || !IsLive(mount) || mount.RiderAgent != rider || _slowPairs.Count >= SlowTrialRules.Percents.Count * SlowTrialRules.GroupSize)
                continue;
            _slowPairs.Add((rider, mount));
            _slowSpeedHeld[mount] = mount.AgentDrivenProperties.MountSpeed;
        }

        return _slowPairs.Count;
    }

    public void SlowMark()
    {
        foreach (var (_, mount) in _slowPairs)
        {
            if (IsLive(mount))
                _slowStart[mount] = mount.Position;
        }
    }

    public SlowReading ReadSlow(int group)
    {
        var enemies = SlowEnemyPositions();
        int alive = 0, lost = 0;
        double ceiling = 0, speed = 0, top = 0, moved = 0, nearest = double.PositiveInfinity;
        for (var i = 0; i < _slowPairs.Count; i++)
        {
            var (rider, mount) = _slowPairs[i];
            if (SlowTrialRules.GroupOf(i) != group || !IsLive(rider) || !IsLive(mount) || mount.RiderAgent != rider)
                continue;
            alive++;
            lost += mount.AgentDrivenProperties.MountSpeed == _slowSpeedHeld[mount] ? 0 : 1;
            ceiling += mount.GetMaximumForwardUnlimitedSpeed();
            var forward = mount.MovementVelocity.y;
            speed += forward;
            top = alive == 1 ? forward : Math.Max(top, forward);
            moved += _slowStart.TryGetValue(mount, out var start) ? mount.Position.Distance(start) : double.NaN;
            var at = rider.Position;
            foreach (var enemy in enemies)
                nearest = Math.Min(nearest, at.Distance(enemy));
        }

        return alive == 0
            ? new SlowReading(0, double.NaN, double.NaN, double.NaN, double.NaN, nearest, 0)
            : new SlowReading(alive, ceiling / alive, speed / alive, top, moved / alive, nearest, lost);
    }

    public int SlowWrite(int group, int percent)
    {
        NoteWrite("CommandTrialHost.SlowWrite");
        var written = 0;
        for (var i = 0; percent > 0 && i < _slowPairs.Count; i++)
        {
            var mount = _slowPairs[i].Mount;
            var properties = mount.AgentDrivenProperties;
            if (SlowTrialRules.GroupOf(i) != group || properties == null || !IsLive(mount) || !_slowWritten.Add(mount))
                continue;
            properties.MountSpeed *= SlowTrialRules.Factor(percent);
            _slowSpeedHeld[mount] = properties.MountSpeed;
            mount.UpdateCustomDrivenProperties();
            written++;
        }

        return written;
    }

    /// <summary>A static flag, not an agent, formation or mission flag: the probe's restore runs from a finally block, where no in-mission-tick marker can stand.</summary>
    public void SlowLimiter(bool on) => HumanAIComponent.FormationSpeedAdjustmentEnabled = on;

    public IReadOnlyList<double> SlowRefreshTimes()
    {
        NoteWrite("CommandTrialHost.SlowRefreshTimes");
        var micros = new List<double>();
        foreach (var (_, mount) in _slowPairs)
        {
            if (!IsLive(mount))
                continue;
            var from = Stopwatch.GetTimestamp();
            mount.UpdateAgentProperties();
            micros.Add((Stopwatch.GetTimestamp() - from) * 1e6 / Stopwatch.Frequency);
        }

        return micros;
    }

    private List<Vec3> SlowEnemyPositions()
    {
        var team = _mission.PlayerTeam;
        var at = new List<Vec3>();
        if (team == null)
            return at;
        foreach (var agent in _mission.AllAgents)
        {
            if (IsLive(agent) && agent.IsHuman && agent.Team != null && agent.Team.IsEnemyOf(team))
                at.Add(agent.Position);
        }

        return at;
    }
}
