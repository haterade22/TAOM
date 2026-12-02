using System;
using System.Diagnostics;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.DreadAura.Hooks;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The engine side of the role effects (#1690, docs/features/role-effects.md). Main thread, from <see cref="TeamBattleTicker.TickHits"/> every frame while the gate is
/// live, beside the poison. A frame in which nobody was hit and nobody bleeds costs one clock write and three reads. The health goes through <c>Agent.Health</c> alone, for the
/// reasons <see cref="PoisonRunner"/> names: no blow, no reaction, no kill credit, and the store never writes below one. A victim is the occupant of his slot, a live
/// AI-controlled man this peer owns (<see cref="DreadAgentGate.CanAffect"/>: never a co-op puppet), not the player's own agent even while the AI drives him, and mortal. A throw stands the effects down for the
/// mission after one log line. Boundary code, game-tested (ADR-008): every rule is the store's.
/// </summary>
public sealed class RoleEffectRunner : IRoleEffectWorld<Agent>
{
    private readonly TroopRoleRuntime _runtime;

    public RoleEffectRunner(TroopRoleRuntime runtime) => _runtime = runtime;

    public void Tick(float now)
    {
        if (!_runtime.EffectsLive)
            return;
        var store = _runtime.Effects;
        try
        {
            if (!store.HasWork)
            {
                store.Frame(now, this);
                return;
            }
            var from = Stopwatch.GetTimestamp();
            store.Frame(now, this);
            _runtime.Telemetry.NoteEffectFrame(Stopwatch.GetTimestamp() - from);
        }
        catch (Exception ex)
        {
            _runtime.EffectsLive = false;
            store.StandDown();
            _runtime.Logger.LogError($"[TroopRoles] the role effects stand down for this mission after {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
    }

    bool IRoleEffectWorld<Agent>.CanAffect(Agent agent) =>
        AgentSlotIdentity.IsCurrentOccupant(agent) && DreadAgentGate.CanAffect(agent) && !agent.IsMainAgent && agent.CurrentMortalityState == Agent.MortalityState.Mortal;

    /// <summary>Asked of the teams, which live as long as the mission: the attacker may have left the field since his blow.</summary>
    bool IRoleEffectWorld<Agent>.AreEnemies(Agent attacker, Agent victim) =>
        attacker.Team != null && victim.Team != null && attacker.Team.IsEnemyOf(victim.Team);

    float IRoleEffectWorld<Agent>.HealthOf(Agent agent) => agent.Health;

    void IRoleEffectWorld<Agent>.SetHealth(Agent agent, float health) => agent.Health = health;
}
