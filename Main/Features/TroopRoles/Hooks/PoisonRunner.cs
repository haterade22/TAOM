using System;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.DreadAura.Hooks;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The engine side of the poison (#1652 slice 9, docs/features/troop-roles.md "Bane weapons and poisoned missiles"). Main thread, from
/// <see cref="TeamBattleTicker.TickHits"/> every frame while the gate is live, whatever the mission's mode, before the agent tick of the frame (<c>OnMissionTick</c> never overlaps
/// it). A frame with nothing to do costs two reads; with hits waiting it moves them into the store, and once a second it ticks the store over at most 128
/// victims. The health goes through <c>Agent.Health</c> and nothing else: the setter (<c>Agent.cs:1501</c>) rounds the value up, stores it, tells the clients in
/// a networked mission and raises <c>OnAgentHealthChanged</c>; it registers no blow, so there is no hit reaction, no sound, no knock and no kill credit, and
/// <see cref="PoisonStore{TAgent}"/> never writes below one health, so poison never kills. The victim must pass <see cref="DreadAgentGate.CanAffect"/> (a live
/// AI-controlled human with a morale component, which in co-op is also the test that this peer owns him: a puppet is not AI-controlled), not be the
/// player's own agent even while the AI drives him, and be the occupant of his slot, so a deleted agent's index never reaches a new agent. A throw stands the poison down for the mission after one log line.
/// Boundary code, game-tested (ADR-008): every rule is the store's.
/// </summary>
public sealed class PoisonRunner : IPoisonWorld<Agent>
{
    /// <summary>Seconds between the health ticks.</summary>
    public const float IntervalSeconds = 1f;

    private readonly TroopRoleRuntime _runtime;
    private float _next;
    private bool _disabled;

    public PoisonRunner(TroopRoleRuntime runtime) => _runtime = runtime;

    public void Tick(float now)
    {
        var store = _runtime.Poison;
        if (_disabled || !store.HasWork)
            return;
        try
        {
            store.Drain(now);
            if (now < _next)
                return;
            _next = now + IntervalSeconds;
            store.Tick(now, this);
        }
        catch (Exception ex)
        {
            _disabled = true;
            _runtime.Poison.StandDown();
            _runtime.Logger.LogError($"[TroopRoles] the poison stands down for this mission after {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    bool IPoisonWorld<Agent>.IsLive(Agent agent) =>
        AgentSlotIdentity.IsCurrentOccupant(agent) && DreadAgentGate.CanAffect(agent) && !agent.IsMainAgent && agent.CurrentMortalityState == Agent.MortalityState.Mortal;

    float IPoisonWorld<Agent>.HealthOf(Agent agent) => agent.Health;

    float IPoisonWorld<Agent>.ResistPercentOf(Agent agent) => _runtime.ProfileOf(agent.Character).Traits.PoisonPercent;

    void IPoisonWorld<Agent>.SetHealth(Agent agent, float health) => agent.Health = health;
}
