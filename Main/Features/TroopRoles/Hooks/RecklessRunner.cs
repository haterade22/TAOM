using System;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.CreatureSiegeRole.Domain;
using TAOM.Features.DreadAura.Hooks;
using TAOM.Features.FordsOfWar;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// Engine boundary for <see cref="RecklessStore{TAgent}"/>. Main thread, driven from <see cref="TeamBattleTicker.TickHits"/> every frame while the mission is live.
/// A throw stands the reckless rule down for the mission after one error log line and restores <c>AgentFlag.CanBeInGroup</c> and driven stats on every living occupant.
/// Boundary code, game-tested (ADR-008): every rule is the store's.
/// </summary>
public sealed class RecklessRunner : IRecklessWorld<Agent>
{
    private readonly TroopRoleRuntime _runtime;

    public RecklessRunner(TroopRoleRuntime runtime) => _runtime = runtime;

    public void Tick(float now)
    {
        var store = _runtime.Reckless;
        if (!_runtime.EffectsLive)
        {
            if (store.ActiveCount > 0)
                store.ReleaseAll(this, LogRestoreError);
            return;
        }
        if (store.StoodDown || !store.HasWork)
            return;
        try
        {
            store.Frame(now, this);
        }
        catch (Exception ex)
        {
            store.StandDown(this, LogRestoreError);
            _runtime.Logger.LogError($"[TroopRoles] the reckless rule stands down for this mission after {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    /// <summary>Restores flags and stats on any beast still reckless when the mission tears down.</summary>
    public void Clear() => _runtime.Reckless.ReleaseAll(this, LogRestoreError);

    bool IRecklessWorld<Agent>.CanAffect(Agent agent) =>
        DreadAgentGate.CanAffect(agent) && !agent.IsMainAgent && agent.MountAgent == null && agent.RiderAgent == null && AgentSlotIdentity.IsCurrentOccupant(agent)
        && !(agent.CommonAIComponent?.IsRetreating ?? false);

    bool IRecklessWorld<Agent>.IsLiveOccupant(Agent agent) =>
        AgentSlotIdentity.IsCurrentOccupant(agent) && agent.IsActive();

    bool IRecklessWorld<Agent>.AreEnemies(Agent killer, Agent victim) =>
        killer.Team != null && victim.Team != null && killer.Team.IsEnemyOf(victim.Team);

    float IRecklessWorld<Agent>.MoraleOf(Agent agent) => agent.CommonAIComponent?.Morale ?? 0f;

    void IRecklessWorld<Agent>.AddMorale(Agent agent, float amount) => agent.ChangeMorale(amount);

    bool IRecklessWorld<Agent>.CanBeInGroup(Agent agent) => (agent.GetAgentFlags() & AgentFlag.CanBeInGroup) != AgentFlag.None;

    void IRecklessWorld<Agent>.SetCanBeInGroup(Agent agent, bool value)
    {
        var flags = agent.GetAgentFlags();
        agent.SetAgentFlags(value ? flags | AgentFlag.CanBeInGroup : flags & ~AgentFlag.CanBeInGroup);
    }

    void IRecklessWorld<Agent>.UpdateStats(Agent agent) => agent.UpdateAgentProperties();

    bool IRecklessWorld<Agent>.KeepOrders => CreatureSiegeSnapshot.Current != null;

    bool IRecklessWorld<Agent>.IsOnPlayerTeam(Agent agent) => agent.Team != null && agent.Team.IsPlayerTeam;

    void IRecklessWorld<Agent>.Announce(Agent agent)
    {
        if (FordsOfWarMission.IsActive(Mission.Current))
            return;
        var name = agent.Name;
        if (string.IsNullOrEmpty(name))
            name = agent.Character?.Name?.ToString() ?? "";
        var line = new TextObject("{=taom_effect_msg_reckless}{TROOP} is reckless: he obeys no order until his rage ends")
            .SetTextVariable("TROOP", name);
        InformationManager.DisplayMessage(new InformationMessage(line.ToString(), Colors.Yellow));
    }

    private void LogRestoreError(Exception ex) =>
        _runtime.Logger.LogError($"[TroopRoles] failed to restore a reckless troop: {ex.GetType().Name}: {ex.Message}");
}
