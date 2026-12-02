using System;
using System.Collections.Generic;
using System.Linq;
using CultureInfo = System.Globalization.CultureInfo;
using TAOM.Adapters;
using TAOM.Core.Collections;
using TAOM.Core.Logging;
using TAOM.Core.Validation;
using TAOM.Features.SiegeGateLink.Domain;

namespace TAOM.Features.SiegeGateLink;

public sealed class SiegeGateLinkService
{
    internal const string CheckId = "taom.siege-gate-link.inner-break";
    private const float RetrySeconds = 60f;
    private const float AgentRetrySeconds = 5f;
    private const int PathTestsPerPoll = 32;
    private const int PathTestsPerAgent = 4;
    private readonly ISiegeGateLinkMissionAdapter _mission;
    private readonly IModLogger _logger;
    private readonly IOutcomeLog _outcome;
    private readonly SiegeGateLinkConfig _config;
    private readonly GateSquadProgress _progress;
    private readonly List<Member> _members = new();
    private readonly HashSet<string> _skipReasons = new();
    private readonly Dictionary<object, float> _agentRetryAt = new(ReferenceIdentity.Instance);
    private bool _active;
    private bool _handledOuterFall;
    private bool _attemptStarted;
    private int _slotCursor;
    private float? _retryAt;
    private float _nextCheck;
    private float? _outerFallTime;
    private float? _squadStart;

    public SiegeGateLinkService(ISiegeGateLinkMissionAdapter mission, IModLogger logger, IOutcomeLog outcome,
        SiegeGateLinkConfig? config = null)
    {
        _mission = mission;
        _logger = logger;
        _outcome = outcome;
        _config = config ?? new SiegeGateLinkConfig();
        _progress = new GateSquadProgress(_config.GiveUpSeconds);
    }

    public bool TryActivate(bool sceneListed) =>
        _active = sceneListed && _mission.IsSiegeBattle && !_mission.IsClientOrReplay;

    public void Tick()
    {
        if (!_active) return;
        try
        {
            var time = _mission.Time;
            if (!FiniteFloatValidator.IsFinite(time) || time < _nextCheck) return;
            _nextCheck = time + 0.5f;
            if (_mission.IsClientOrReplay)
            {
                EndSquad("authority-lost");
                return;
            }
            if (!_mission.IsDeploymentFinished) return;
            Poll(time);
        }
        catch (Exception ex)
        {
            Stop("adapter-fault");
            _logger.LogError($"[SiegeGateLink] stopped for this mission after {ex.GetType().Name}: {ex.Message}");
        }
    }

    public void Stop(string reason)
    {
        _active = false;
        EndSquad(reason);
    }

    private void Poll(float time)
    {
        var gates = _mission.ReadGates();
        if (!gates.HasOuterGate)
        {
            EndSquad("gate-missing");
            return;
        }
        if (!gates.OuterDestroyed)
        {
            EndSquad("outer-repaired");
            _handledOuterFall = false;
            _retryAt = null;
            _outerFallTime = null;
            _skipReasons.Clear();
            return;
        }
        if (_handledOuterFall) return;
        _outerFallTime ??= time;
        if (!gates.HasInnerGate)
        {
            EndSquad("gate-missing");
            Skip("inner-gate-missing");
            return;
        }
        if (gates.InnerDestroyed)
        {
            var liveMembers = _members.Count(member => member.Agent.ReadState().IsActive);
            if (_squadStart.HasValue && liveMembers > 0)
                _outcome.Pass(CheckId, _mission.SceneName,
                    $"scene={_mission.SceneName} fall_t={Seconds(_outerFallTime.Value)} break_s={Seconds(time - _squadStart.Value)} squad={liveMembers}");
            else Skip("inner-destroyed");
            EndSquad("inner-destroyed");
            _handledOuterFall = true;
            return;
        }
        if (_retryAt.HasValue && time < _retryAt.Value) return;
        _retryAt = null;
        if (gates.InnerOpen)
        {
            EndSquad("inner-open");
            Skip("inner-open");
            return;
        }
        if (!FiniteFloatValidator.IsFinite(gates.InnerHitPoints) || !(gates.InnerHitPoints > 0f))
        {
            EndSquad("invalid-hit-points");
            Skip("invalid-hit-points");
            return;
        }
        Reconcile(time, gates.InnerHitPoints);
    }

    private void Reconcile(float time, float hp)
    {
        var agents = _mission.ReadAttackers();
        var states = agents.Select(agent => agent.ReadState()).ToArray();
        var cap = SiegeGateLinkRules.Cap(states.Count(SiegeGateLinkRules.IsLiveAiMeleeInfantry),
            states.Count(state => state.IsActive && state.IsAttacker), _config.SquadMax, _config.SquadShare, _config.SmallArmyMax);
        var ranked = SiegeGateLinkRules.RankedCandidates(states);
        var slots = SiegeGateLinkRules.Slots(cap);
        var refused = false;
        for (var i = _members.Count - 1; i >= 0; i--)
        {
            var member = _members[i];
            var belongs = SiegeGateLinkRules.IsEligible(member.Agent.ReadState()) && member.Slot.Index < cap;
            if (!belongs || !member.Agent.TryAssignSlot(slots[member.Slot.Index]))
            {
                refused |= belongs;
                Release(member.Agent);
                _members.RemoveAt(i);
            }
            else _members[i] = member with { Slot = slots[member.Slot.Index] };
        }
        PromoteToFront(slots);
        Recruit(time, agents, ranked, slots);
        if (_members.Count == 0 && !refused && (ranked.Count == 0 || cap == 0))
        {
            var idle = ranked.Count == 0 ? "no-eligible-agents" : "squad-cap-zero";
            EndSquad(idle);
            Skip(idle);
            return;
        }
        if (!_attemptStarted)
        {
            _progress.Start(time, hp);
            _attemptStarted = true;
        }
        var frontManned = _members.Any(member => member.Slot.IsFront);
        if (frontManned && !_squadStart.HasValue)
        {
            _squadStart = time;
            var front = _members.Count(member => member.Slot.IsFront);
            _logger.LogInfo($"[SiegeGateLink] {_mission.SceneName}: squad formed count={_members.Count} front={front} staging={_members.Count - front}");
        }
        var atGate = _members.Any(member => member.Slot.IsFront && member.Agent.IsAtSlot);
        var reason = _progress.Observe(time, hp, frontManned, atGate);
        if (reason == null) return;
        _outcome.Fail(CheckId, _mission.SceneName, $"scene={_mission.SceneName} reason={reason} hp={hp.ToString("0.###", CultureInfo.InvariantCulture)}");
        _logger.LogWarning($"[SiegeGateLink] {_mission.SceneName}: give-up reason={reason} hp={hp.ToString("0.###", CultureInfo.InvariantCulture)}");
        EndSquad(reason);
        _retryAt = time + RetrySeconds;
    }

    private void PromoteToFront(IReadOnlyList<GateSquadSlot> slots)
    {
        foreach (var slot in slots)
        {
            if (!slot.IsFront) break;
            if (_members.Any(member => member.Slot.Index == slot.Index)) continue;
            foreach (var waiting in _members.Where(member => !member.Slot.IsFront).OrderBy(member => member.Slot.Index).ToArray())
            {
                if (!waiting.Agent.TryAssignSlot(slot)) continue;
                _members[_members.IndexOf(waiting)] = waiting with { Slot = slot };
                break;
            }
        }
    }

    private void Recruit(float time, IReadOnlyList<ISiegeGateLinkAgentAdapter> agents, IReadOnlyList<int> ranked,
        IReadOnlyList<GateSquadSlot> slots)
    {
        var budget = PathTestsPerPoll;
        foreach (var index in ranked)
        {
            if (budget <= 0) return;
            var agent = agents[index];
            if (_members.Any(member => ReferenceEquals(member.Agent.Identity, agent.Identity))) continue;
            if (_agentRetryAt.TryGetValue(agent.Identity, out var retryAt))
            {
                if (time < retryAt) continue;
                _agentRetryAt.Remove(agent.Identity);
            }
            var free = slots.Where(slot => _members.All(member => member.Slot.Index != slot.Index)).ToArray();
            if (free.Length == 0) return;
            var tests = Math.Min(Math.Min(PathTestsPerAgent, budget), free.Length);
            var first = _slotCursor % free.Length;
            var assigned = false;
            for (var i = 0; i < tests && !assigned; i++)
            {
                var slot = free[(first + i) % free.Length];
                budget--;
                assigned = TryAssign(agent, slot);
                if (assigned) _members.Add(new Member(agent, slot));
                else _slotCursor++;
            }
            if (!assigned) _agentRetryAt[agent.Identity] = time + AgentRetrySeconds;
            else _slotCursor = 0;
        }
    }

    private bool TryAssign(ISiegeGateLinkAgentAdapter agent, GateSquadSlot slot)
    {
        try { return agent.TryAssignSlot(slot); }
        catch
        {
            Release(agent);
            throw;
        }
    }

    private void EndSquad(string reason)
    {
        var hadMembers = _members.Count > 0;
        foreach (var member in _members) Release(member.Agent);
        _members.Clear();
        if (hadMembers || _squadStart.HasValue)
            _logger.LogInfo($"[SiegeGateLink] {_mission.SceneName}: squad released reason={reason}");
        _squadStart = null;
        _attemptStarted = false;
        _slotCursor = 0;
        _agentRetryAt.Clear();
        _progress.Reset();
    }

    private void Release(ISiegeGateLinkAgentAdapter agent)
    {
        try { agent.Release(); }
        catch (Exception ex)
        {
            _logger.LogError($"[SiegeGateLink] agent release failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private void Skip(string reason)
    {
        if (_skipReasons.Add(reason)) _outcome.Skip(CheckId, _mission.SceneName, $"scene={_mission.SceneName} reason={reason}");
    }

    private static string Seconds(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    private sealed record Member(ISiegeGateLinkAgentAdapter Agent, GateSquadSlot Slot);
}

