using System;
using System.Collections.Generic;
using TAOM.Core.Collections;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Engine boundary for Hearten (#1760): registers leaders whose profile carries <see cref="HeartenTrait"/>, skips frames
/// between rolls on one float compare, rolls once per due living leader, draws the 1 / 2 / all count once per winning
/// pulse, walks the leader's formation (and each formation he captains) or side with bounds-checked <c>ActiveAgents</c> reads (including the leader
/// himself), cleanses each locally owned soldier passing <see cref="EffectVictims.CanAffect"/>, and fires one
/// <c>Heartened</c> feed line per winning player-side pulse that cleansed at least one man. Main thread only.
/// </summary>
public sealed class HeartenRunner
{
    private readonly TroopRoleRuntime _runtime;
    private readonly HeartenScheduler<Agent> _scheduler = new HeartenScheduler<Agent>();
    private readonly List<Agent> _due = new List<Agent>(64);
    private readonly HashSet<Agent> _sourcesSeen = new HashSet<Agent>(ReferenceIdentity.Instance);
    private readonly Func<Agent, bool> _isGone;
    private readonly Random _random = new Random();
    private readonly Func<float> _roll;
    private readonly Func<int, int> _nextInt;
    private float _battleStart = float.NaN;
    private bool _disabled;

    public HeartenRunner(TroopRoleRuntime runtime)
    {
        _runtime = runtime;
        _isGone = IsGone;
        _roll = () => _random.Next(1 << 24) * (1f / (1 << 24));
        _nextInt = max => _random.Next(max);
    }

    public int Sources { get; private set; }

    public long Rolls { get; private set; }

    public long Wins { get; private set; }

    public long Cleansed { get; private set; }

    public long EffectsRemoved { get; private set; }

    public bool StoodDown => _disabled;

    public void TryRegister(Agent? agent, float now)
    {
        if (_disabled || agent == null || !agent.IsHuman || agent.IsMount)
            return;
        try
        {
            var hearten = _runtime.ProfileOf(agent.Character).Traits.Hearten;
            if (hearten == null)
                return;
            if (_scheduler.Add(agent, now, hearten.IntervalSeconds))
            {
                if (_sourcesSeen.Add(agent))
                    Sources++;
            }
            else
            {
                _scheduler.UpdateInterval(agent, hearten.IntervalSeconds);
            }
        }
        catch (Exception ex)
        {
            StandDown(ex);
        }
    }

    public void Tick(Mission mission, float now)
    {
        if (_disabled || !_runtime.EffectsLive)
            return;
        if (float.IsNaN(_battleStart))
        {
            _battleStart = now;
            _scheduler.Restart(now);
        }
        if (!_scheduler.IsDue(now))
            return;
        try
        {
            _scheduler.SelectDue(now, _due);
            if (_due.Count == 0)
                return;
            var removedAny = false;
            for (var i = 0; i < _due.Count; i++)
            {
                var leader = _due[i];
                if (IsGone(leader))
                {
                    removedAny = true;
                    continue;
                }
                if (!(leader.CommonAIComponent?.IsPanicked ?? false))
                    RollLeader(mission, leader);
            }
            if (removedAny)
                _scheduler.RemoveWhere(_isGone);
        }
        catch (Exception ex)
        {
            StandDown(ex);
        }
    }

    public void Clear()
    {
        _scheduler.Clear();
        _due.Clear();
        _sourcesSeen.Clear();
        _battleStart = float.NaN;
    }

    private void RollLeader(Mission mission, Agent leader)
    {
        var team = leader.Team;
        if (team == null)
            return;
        var trait = _runtime.ProfileOf(leader.Character).Traits.Hearten;
        if (trait == null)
            return;
        var formation = leader.Formation;
        if (trait.Reach == HeartenReach.Formation && formation == null)
            return;
        Rolls++;
        if (!HeartenRules.Triggers(trait, _roll()))
            return;
        Wins++;
        var maxToRemove = HeartenRules.RemoveCount(trait, _roll());
        if (maxToRemove <= 0)
            return;
        var cleansedMen = trait.Reach == HeartenReach.Side
            ? CleanseSide(mission, team.Side, maxToRemove)
            : CleanseTeam(team, formation, leader, maxToRemove);
        if (cleansedMen > 0 && IsOnPlayerSide(mission, team))
            _runtime.EffectFeed.Heartened();
    }

    private int CleanseSide(Mission mission, BattleSideEnum side, int maxToRemove)
    {
        var cleansedMen = 0;
        var teams = mission.Teams;
        for (var t = 0; t < teams.Count; t++)
        {
            var team = teams[t];
            if (team == null || team.Side != side)
                continue;
            cleansedMen += CleanseTeam(team, null, null, maxToRemove);
        }
        return cleansedMen;
    }

    private int CleanseTeam(Team team, Formation? requiredFormation, Agent? captain, int maxToRemove)
    {
        var agents = team.ActiveAgents;
        var count = agents.Count;
        var cleansedMen = 0;
        var effects = _runtime.Effects;
        for (var i = 0; i < count; i++)
        {
            var man = SoldierAt(agents, i);
            if (man == null)
                continue;
            if (requiredFormation != null && !InReach(man.Formation, requiredFormation, captain))
                continue;
            if (!EffectVictims.CanAffect(man))
                continue;
            var mount = man.MountAgent;
            var removed = effects.Cleanse(man, man.Index, mount, mount?.Index ?? -1, maxToRemove, _nextInt);
            if (removed > 0)
            {
                cleansedMen++;
                Cleansed++;
                EffectsRemoved += removed;
            }
        }
        return cleansedMen;
    }

    private static bool InReach(Formation? formation, Formation required, Agent? captain) =>
        ReferenceEquals(formation, required) || (formation != null && captain != null && ReferenceEquals(formation.Captain, captain));

    private static bool IsOnPlayerSide(Mission mission, Team team) =>
        mission.PlayerTeam is { } playerTeam && team.Side == playerTeam.Side;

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

    private static bool IsGone(Agent agent) =>
        agent == null || !AgentSlotIdentity.IsCurrentOccupant(agent) || !agent.IsActive();

    private void StandDown(Exception ex)
    {
        _disabled = true;
        Clear();
        _runtime.Logger.LogError($"[TroopRoles] hearten stands down for this mission after {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
    }
}
