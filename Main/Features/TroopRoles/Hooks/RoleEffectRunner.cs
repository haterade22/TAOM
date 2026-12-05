using System;
using System.Diagnostics;
using TAOM.Adapters;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The engine side of the role effects (#1690, docs/features/role-effects.md). Main thread, from <see cref="TeamBattleTicker.TickHits"/> every frame while the gate is
/// live. A frame in which nobody was hit, bleeds, is poisoned, is shaken or rides a slowed mount costs one clock write and a few reads. The health goes through <c>Agent.Health</c> alone:
/// no blow, no reaction, no kill credit, and the store never writes below one. A victim passes
/// <see cref="EffectVictims.CanAffect"/>: this peer's own player, or a live man the AI drives here. The player has no morale to lose, also while the AI drives him. A throw stands the effects down for the
/// mission after one log line. Boundary code, game-tested (ADR-008): every rule is the store's.
/// </summary>
public sealed class RoleEffectRunner : IRoleEffectWorld<Agent>
{
    internal static readonly Func<Agent, bool> HasMount = man => man.MountAgent != null;
    private static readonly Func<Agent, bool> InShieldWall = man => man.Formation is { } formation && formation.ArrangementOrder.OrderEnum == ArrangementOrder.ArrangementOrderEnum.ShieldWall;
    internal static readonly Func<Agent, bool> IsDetached = man => man.IsDetachedFromFormation;
    internal static readonly Func<Agent, bool> WieldsShield = CombatMechanicsHooks.WieldsShield;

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

    bool IRoleEffectWorld<Agent>.CanAffect(Agent agent) => EffectVictims.CanAffect(agent);

    /// <summary>Asked of the teams, which live as long as the mission: the attacker may have left the field since his blow.</summary>
    bool IRoleEffectWorld<Agent>.AreEnemies(Agent attacker, Agent victim) =>
        attacker.Team != null && victim.Team != null && attacker.Team.IsEnemyOf(victim.Team);

    bool IRoleEffectWorld<Agent>.IsPlayer(Agent agent) => agent.IsMainAgent;

    bool IRoleEffectWorld<Agent>.CanUnsteady(Agent agent) =>
        agent.MountAgent == null && agent.RiderAgent == null && agent.Character != null && _runtime.ProfileOf(agent.Character).Function != TroopRoleFunction.Beast;

    float IRoleEffectWorld<Agent>.HealthOf(Agent agent) => agent.Health;

    void IRoleEffectWorld<Agent>.SetHealth(Agent agent, float health) => agent.Health = health;

    float IRoleEffectWorld<Agent>.WoundShareOf(Agent agent) => EffectVictims.WoundShareOf(agent);

    float IRoleEffectWorld<Agent>.PoisonPercentOf(Agent agent) => _runtime.ProfileOf(agent.Character).Traits.PoisonPercent;

    float IRoleEffectWorld<Agent>.MoraleOf(Agent agent) => MoraleOf(agent);

    internal static float MoraleOf(Agent agent)
    {
        if (TroopRoleHooks.IsFearless(agent))
            return -1f;
        var ai = agent.CommonAIComponent;
        return agent.IsMainAgent || ai == null || ai.IsPanicked || ai.IsRetreating ? -1f : ai.Morale;
    }

    /// <summary>
    /// The fear, less by his rank where the engine's model will not count it (<see cref="TroopRoleService.RankFactor"/>), through the scale every fear of TAOM
    /// has (<see cref="MoraleShock.LossOf"/>: the engine's morale model, the leader's career, <c>CareerTroopHooks.VictimFearFactor</c> for his role and Unsteadied state, and his race).
    /// </summary>
    float IRoleEffectWorld<Agent>.MoraleLossOf(Agent agent, float fear) =>
        _runtime.MoraleLossOf(agent, fear * _runtime.Service.RankFactor(agent.Character?.GetMoraleResistance() ?? 1f, TroopTier.Of(agent.Character)));

    void IRoleEffectWorld<Agent>.LowerMorale(Agent agent, float by) => agent.ChangeMorale(-by);

    /// <summary>True when the man stands on foot in an attached Shield Wall formation and either a shield stopped this missile or he holds a shield now. Cheap facts first.</summary>
    /// <remarks>A missile the wall let through is counted by why for the walls line (#1719); the store counts a shut-out one.</remarks>
    bool IRoleEffectWorld<Agent>.BehindShieldWall(Agent man, bool shieldStoppedIt)
    {
        var state = WallStateOf(man, shieldStoppedIt, HasMount, InShieldWall, IsDetached, WieldsShield);
        _runtime.Telemetry.CountWallMiss(state);
        return state == WallState.Walled;
    }

    internal static bool BehindShieldWall<T>(T man, bool shieldStoppedIt, Func<T, bool> mounted, Func<T, bool> inShieldWall, Func<T, bool> detached, Func<T, bool> wieldsShield) =>
        WallStateOf(man, shieldStoppedIt, mounted, inShieldWall, detached, wieldsShield) == WallState.Walled;

    /// <summary>The first of the four conditions of <see cref="BehindShieldWall{T}"/> that fails, or <see cref="WallState.Walled"/>. Cheap facts first, each asked only when the ones before it hold.</summary>
    internal static WallState WallStateOf<T>(T man, bool shieldStoppedIt, Func<T, bool> mounted, Func<T, bool> inShieldWall, Func<T, bool> detached, Func<T, bool> wieldsShield) =>
        mounted(man) ? WallState.Mounted
        : !inShieldWall(man) ? WallState.Open
        : detached(man) ? WallState.Detached
        : shieldStoppedIt || wieldsShield(man) ? WallState.Walled
        : WallState.NoShield;

    /// <summary>Asked after <see cref="IRoleEffectWorld{TAgent}.CanAffect"/> of the rider, so it is never a puppet's mount. A chariot, an elephant and a mumak are too heavy.</summary>
    bool IRoleEffectWorld<Agent>.CanSlow(Agent mount) => Present(mount) && mount.Monster.Weight <= EffectLimits.SlowedMountMaxWeight;

    bool IRoleEffectWorld<Agent>.CanRebuild(Agent mount) => Present(mount);

    void IRoleEffectWorld<Agent>.RebuildSpeed(Agent mount) => mount.UpdateAgentProperties();

    void IRoleEffectWorld<Agent>.CountUse(Agent attacker, EffectMark mark) => _runtime.CountUse(attacker, mark);

    void IRoleEffectWorld<Agent>.EffectStarted(Agent attacker, EffectMark mark)
    {
        if (attacker.IsMainAgent)
            _runtime.EffectFeed.Started(mark);
    }

    private static bool Present(Agent mount) => AgentSlotIdentity.IsCurrentOccupant(mount) && mount.IsActive();
}
