using System;
using System.Collections.Generic;
using System.Threading;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.TroopRoles;

namespace TAOM.Client.Features.SeatOfSeeing.Trial;

/// <summary>
/// The brace probe's soldiers (#1652 slice 10, docs/features/troop-roles.md): up to twelve foot soldiers from the front of the player's line, the AI input component on each while armed,
/// the engine's claim on each soldier's AI input callback, and the count of their blows on mounted enemies. A trial's test code, not a feature; <see cref="BraceProbeLogic"/> is the mission
/// behavior that holds it. Every method but <see cref="OnBlow"/> runs on the main thread in the mission tick; <see cref="OnBlow"/> is the engine's hit callback and writes only counters.
/// A held <c>Agent</c> passes the slot check before each engine call (a deleted agent's handle answers for the slot's next tenant, #592).
/// </summary>
internal sealed class BraceProbeSoldiers
{
    private readonly IModLogger _logger;
    private readonly List<Agent> _probes = new();
    private readonly List<BraceProbeInputComponent> _components = new();
    private volatile bool _armed;
    private int _mountHits;
    private int _mountBlows;

    internal BraceProbeSoldiers(IModLogger logger) => _logger = logger;

    /// <summary>The soldiers of the player's team who stand nearest the enemy riders: on foot, human, AI controlled and not the hero. Returns how many were chosen, at most <paramref name="limit"/>.</summary>
    internal int Choose(Mission mission, Team? team, int limit)
    {
        _probes.Clear();
        if (team == null || limit <= 0)
            return 0;

        var centre = EnemyRiderCentre(mission, team);
        var soldiers = new List<Agent>();
        foreach (var agent in mission.AllAgents)
        {
            if (IsLive(agent) && agent.Team == team && agent.IsHuman && !agent.IsMount && !agent.IsMainAgent && !agent.HasMount && agent.IsAIControlled)
                soldiers.Add(agent);
        }

        if (centre.HasValue)
            soldiers.Sort((a, b) => a.Position.Distance(centre.Value).CompareTo(b.Position.Distance(centre.Value)));
        for (var i = 0; i < soldiers.Count && _probes.Count < limit; i++)
            _probes.Add(soldiers[i]);
        return _probes.Count;
    }

    /// <summary>The metres from the nearest probe to the nearest enemy rider (a human on a mount); NaN when there is no probe or no rider.</summary>
    internal float NearestRider(Mission mission, Team? team)
    {
        var nearest = float.NaN;
        foreach (var rider in mission.AllAgents)
        {
            if (team == null || !IsLive(rider) || !rider.IsHuman || !rider.HasMount || rider.Team == null || !rider.Team.IsEnemyOf(team))
                continue;
            foreach (var probe in _probes)
            {
                if (IsLive(probe))
                    nearest = BraceProbeTrialRules.Lowest(nearest, probe.Position.Distance(rider.Position));
            }
        }

        return nearest;
    }

    /// <summary>
    /// The usage, passive-conditions and passive-action counts of the chosen probes before the input component is on any of them and before any claim: what the AI did alone.
    /// Read at the arming moment, in the same tick as <see cref="Arm"/> and before it.
    /// </summary>
    internal BracePre ReadBeforeArm()
    {
        int usage = 0, passive = 0, action = 0;
        foreach (var agent in _probes)
        {
            if (!IsLive(agent))
                continue;
            if (UsageIsBrace(agent))
                usage++;
            if (agent.IsPassiveUsageConditionsAreMet)
                passive++;
            if (agent.GetCurrentActionType(1) == Agent.ActionCodeType.PassiveUsage)
                action++;
        }

        return new BracePre(usage, passive, action);
    }

    /// <summary>Each mission tick while armed: tells every component whether its soldier's wielded usage is the bracing one now, so a toggle that worked is not followed by a retry that would undo it.</summary>
    internal void RefreshUsage()
    {
        foreach (var component in _components)
        {
            var agent = component.Owner;
            if (IsLive(agent))
                component.NoteUsage(UsageIsBrace(agent));
        }
    }

    /// <summary>
    /// Puts the input component on each live probe and claims its AI input callback. The usage is read before the component is on the agent, so the engine never calls it without one.
    /// A failure gives every claim back and throws. Returns how many were armed.
    /// </summary>
    internal int Arm()
    {
        Interlocked.Exchange(ref _mountHits, 0);
        Interlocked.Exchange(ref _mountBlows, 0);
        _components.Clear();
        try
        {
            foreach (var agent in _probes)
            {
                if (!IsLive(agent))
                    continue;
                var component = new BraceProbeInputComponent(agent);
                component.Arm(UsageIsBrace(agent));
                _components.Add(component);
                agent.AddComponent(component);
                AiInputCallbackClaims.Claim(agent, AiInputCallbackClaims.BraceProbe);
            }
        }
        catch
        {
            ReleaseAll();
            throw;
        }

        _armed = _components.Count > 0;
        return _components.Count;
    }

    /// <summary>One look at the probes still in the mission: the counts of this second and the blows so far.</summary>
    internal BraceLook Read()
    {
        int canBrace = 0, usage = 0, passive = 0, action = 0, lower = 0, called = 0, toggled = 0;
        var names = new List<string?>();
        for (var i = 0; i < _probes.Count; i++)
        {
            var agent = _probes[i];
            if (!IsLive(agent))
                continue;
            names.Add(UsageName(agent));
            if (agent.CanPerformBraceCached)
                canBrace++;
            if (UsageIsBrace(agent))
                usage++;
            if (agent.IsPassiveUsageConditionsAreMet)
                passive++;
            if (agent.GetCurrentActionType(1) == Agent.ActionCodeType.PassiveUsage)
                action++;
            if (agent.GetCurrentActionType(0) == Agent.ActionCodeType.PassiveUsage)
                lower++;
        }

        foreach (var component in _components)
        {
            if (component.Called)
                called++;
            toggled += component.ToggleCount;
        }

        var counts = new BraceCounts(_components.Count, canBrace, toggled, usage, passive, action, Volatile.Read(ref _mountHits));
        return new BraceLook(counts, lower, called, Volatile.Read(ref _mountBlows), BraceProbeTrialRules.DistinctNames(names));
    }

    /// <summary>Ends the hold: the components go quiet, the claims go back and the components leave the agents.</summary>
    internal void Disarm() => ReleaseAll();

    /// <summary>The engine's hit callback, from <see cref="BraceProbeLogic"/>. A probe's blow on an enemy mount or rider counts, and counts again as a mount hit when the engine says the attacker was doing a passive attack.</summary>
    internal void OnBlow(Agent affectedAgent, Agent affectorAgent)
    {
        if (!_armed || affectorAgent == null || affectedAgent == null || !IsProbe(affectorAgent) || !affectedAgent.IsEnemyOf(affectorAgent))
            return;
        if (!affectedAgent.IsMount && !affectedAgent.HasMount)
            return;
        Interlocked.Increment(ref _mountBlows);
        if (affectorAgent.IsDoingPassiveAttack)
            Interlocked.Increment(ref _mountHits);
    }

    /// <summary>At the mission's end: the claims are dropped with no engine call, because the agents are going.</summary>
    internal void Abandon()
    {
        _armed = false;
        AiInputCallbackClaims.DropOwner(AiInputCallbackClaims.BraceProbe);
        _components.Clear();
        _probes.Clear();
    }

    private void ReleaseAll()
    {
        _armed = false;
        for (var i = 0; i < _components.Count; i++)
        {
            var component = _components[i];
            var agent = component.Owner;
            component.Disarm();
            try
            {
                if (AgentSlotIdentity.IsCurrentOccupant(agent) && agent.State != AgentState.Deleted)
                {
                    AiInputCallbackClaims.Release(agent, AiInputCallbackClaims.BraceProbe);
                    agent.RemoveComponent(component);
                }
                else
                {
                    AiInputCallbackClaims.Forget(agent, AiInputCallbackClaims.BraceProbe);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError("[BraceProbe] a claim could not be given back: " + ex);
                AiInputCallbackClaims.Forget(agent, AiInputCallbackClaims.BraceProbe);
            }
        }

        _components.Clear();
    }

    private bool IsProbe(Agent agent)
    {
        foreach (var probe in _probes)
        {
            if (ReferenceEquals(probe, agent))
                return true;
        }

        return false;
    }

    private static Vec3? EnemyRiderCentre(Mission mission, Team team)
    {
        var sum = Vec3.Zero;
        var count = 0;
        foreach (var rider in mission.AllAgents)
        {
            if (IsLive(rider) && rider.IsHuman && rider.HasMount && rider.Team != null && rider.Team.IsEnemyOf(team))
            {
                sum += rider.Position;
                count++;
            }
        }

        return count > 0 ? sum * (1f / count) : null;
    }

    private static bool IsLive(Agent agent) => AgentSlotIdentity.IsCurrentOccupant(agent) && agent.IsActive();

    /// <summary>
    /// The engine's own test of a passive usage held now (MissionAgentStatusVM.IsPassiveUsageActiveWithCurrentWeapon, v1.5.7 MissionAgentStatusVM.cs:1062):
    /// the wielded weapon's current usage is a passive one. A soldier on foot with a pike holds the bracing usage or the plain one.
    /// </summary>
    private static bool UsageIsBrace(Agent agent)
    {
        var usage = UsageName(agent);
        return !string.IsNullOrEmpty(usage) && MBItem.GetItemIsPassiveUsage(usage);
    }

    /// <summary>The current item usage of the wielded weapon (<c>polearm_bracing</c> for the bracing one), or null when nothing is wielded.</summary>
    private static string? UsageName(Agent agent)
    {
        var weapon = agent.WieldedWeapon;
        return weapon.IsEmpty ? null : weapon.CurrentUsageItem?.ItemUsage;
    }
}
