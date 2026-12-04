using System;
using System.Collections.Generic;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.CombatMechanics.Hooks;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The engine boundary of chariot wheel knockdowns (#1719). Ticked on the main thread from <see cref="TeamBattleTicker.Tick"/> during battle;
/// with Role Effects off or no cart on the field it returns on one flag test. Scans hostile teams' <c>ActiveAgents</c> directly with cheap flag and
/// bounding-box checks first, never using <c>Mission.GetNearbyEnemyAgents</c> or the shared proximity grid. A throw stands the wheel sweeps down for
/// the mission after one log line. Boundary code, game-tested (ADR-008): geometry, resistances and scheduling live in <see cref="WheelsKnockdownService"/> and <see cref="WheelsStore{TAgent}"/>.
/// </summary>
public sealed class WheelsRunner : IWheelsWorld<Agent>
{
    private static readonly Func<Agent, bool> HasMount = man => man.MountAgent != null;
    private static readonly Func<Agent, bool> InShieldWall = man => man.Formation is { } formation && formation.ArrangementOrder.OrderEnum == ArrangementOrder.ArrangementOrderEnum.ShieldWall;
    private static readonly Func<Agent, bool> IsDetached = man => man.IsDetachedFromFormation;
    private static readonly Func<Agent, bool> WieldsShield = CombatMechanicsHooks.WieldsShield;

    private readonly TroopRoleRuntime _runtime;
    private Mission? _mission;

    public WheelsRunner(TroopRoleRuntime runtime) => _runtime = runtime;

    public void Tick(Mission mission, float now)
    {
        if (!_runtime.EffectsLive || !_runtime.Wheels.HasCarts)
            return;
        var store = _runtime.Wheels;
        _mission = mission;
        try
        {
            store.Frame(now, this);
        }
        catch (Exception ex)
        {
            store.StandDown();
            _runtime.Logger.LogError($"[TroopRoles] the wheel knockdown runner stands down for this mission after {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
        }
        finally
        {
            _mission = null;
        }
    }

    bool IWheelsWorld<Agent>.IsDriverAlive(Agent driver) =>
        AgentSlotIdentity.IsCurrentOccupant(driver) && driver.IsActive() && !driver.IsFadingOut();

    bool IWheelsWorld<Agent>.TryReadCart(Agent driver, out float x, out float y, out float z, out float fwdX, out float fwdY)
    {
        var mount = driver.MountAgent;
        if (mount == null || !AgentSlotIdentity.IsCurrentOccupant(mount) || !mount.IsActive() || mount.IsFadingOut() || !_runtime.IsWarMachineMount(mount))
        {
            x = y = z = fwdX = fwdY = 0f;
            return false;
        }
        var pos = mount.Position;
        var fwd = mount.Frame.rotation.f;
        x = pos.x;
        y = pos.y;
        z = pos.z;
        fwdX = fwd.x;
        fwdY = fwd.y;
        return true;
    }

    /// <summary>A man's place is one read through a pointer (<c>AgentHelper.GetAgentPosition</c>); each call into native waits for the men inside the box.</summary>
    void IWheelsWorld<Agent>.GatherCandidates(Agent driver, in WheelSweepBox box, List<WheelCandidate<Agent>> into)
    {
        var mission = _mission;
        var driverTeam = driver.Team;
        if (mission == null || driverTeam == null)
            return;
        var teams = mission.Teams;
        for (var t = 0; t < teams.Count; t++)
        {
            var team = teams[t];
            if (team == null || !driverTeam.IsEnemyOf(team))
                continue;
            var agents = team.ActiveAgents;
            for (var i = 0; i < agents.Count; i++)
            {
                var man = agents[i];
                if (man == null || man.MountAgent != null)
                    continue;
                var pos = man.Position;
                if (!box.Contains(pos.x, pos.y, pos.z) || !man.IsActive())
                    continue;
                into.Add(new WheelCandidate<Agent>(man, pos.x, pos.y, pos.z));
            }
        }
    }

    bool IWheelsWorld<Agent>.TryReadVictim(Agent victim, out float health, out float woundShare, out float knockdownResistPercent,
        out float raceKnockdownMultiplier, out bool shieldedWall, out bool hasSetSpear, out bool immune)
    {
        if (!EffectVictims.CanAffect(victim) || victim.MountAgent != null || victim.IsMount || !victim.IsHuman || victim.GetCurrentActionType(0) == Agent.ActionCodeType.Fall)
        {
            health = woundShare = knockdownResistPercent = raceKnockdownMultiplier = 0f;
            shieldedWall = hasSetSpear = immune = false;
            return false;
        }
        health = victim.Health;
        woundShare = EffectVictims.WoundShareOf(victim);
        var traits = _runtime.ProfileOf(victim.Character).Traits;
        knockdownResistPercent = traits.ShockResist?.KnockdownPercent ?? 0f;
        hasSetSpear = traits.SetSpear != null;
        var personal = _runtime.PersonalKnockDownFactorOf(victim);
        raceKnockdownMultiplier = _runtime.RaceKnockDownFactorOf(victim.Character?.Race) * (personal ?? 1f);
        shieldedWall = RoleEffectRunner.BehindShieldWall(victim, shieldStoppedIt: false, HasMount, InShieldWall, IsDetached, WieldsShield);
        immune = personal == null || _runtime.IsKnockdownImmuneMonster(victim.Monster?.StringId);
        return true;
    }

    bool IWheelsWorld<Agent>.CanDeliver(Agent driver, Agent victim, out float health)
    {
        var lands = AgentSlotIdentity.IsCurrentOccupant(driver) && driver.IsActive() && !driver.IsFadingOut()
            && EffectVictims.CanAffect(victim) && victim.MountAgent == null && !victim.IsMount && victim.IsHuman
            && victim.GetCurrentActionType(0) != Agent.ActionCodeType.Fall
            && driver.Team != null && victim.Team != null && driver.Team.IsEnemyOf(victim.Team);
        health = lands ? victim.Health : 0f;
        return lands;
    }

    float IWheelsWorld<Agent>.NextRoll() => _runtime.RollOf();

    void IWheelsWorld<Agent>.DeliverBlow(Agent driver, Agent victim, int damage, float awayX, float awayY) =>
        CustomAttacksUtils.TakeDirectedDamage(victim, driver, damage, new Vec3(awayX, awayY, 0f), knockDown: true,
            damageType: DamageTypes.Blunt, chargeImpactSound: true);

    void IWheelsWorld<Agent>.CountUse(Agent driver) => _runtime.CountUse(driver, EffectMark.Knockdown);
}
