using System;
using BehaviorTrees;
using BehaviorTrees.Nodes;
using BehaviorTreeWrapper.BlackBoardClasses;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.TroopRoles.Hooks;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.ElephantLike.BehaviorTreeElements;

/// <summary>
/// Shared template for elephant-like attacks: plays the derived class's attack animation on channel 0, stamps the
/// derived class's cooldown, and deals radial knockdown damage (`CustomAttacksUtils.TakeDamage`, the rider's blow) to
/// every live enemy within the profile's <see cref="ElephantLikeCombatProfile.TrampleRadius"/>, or to ONE of them
/// when the profile sets <see cref="ElephantLikeCombatProfile.SingleTarget"/> (the war ram, the great elk, the Animalia
/// elk and moose). Damage amount from the pure <see cref="IElephantLikeAttackService.ComputeInflictedDamage"/>
/// (ADOD_Beasts's formula, shield-block-aware). Boundary code, mirroring the warg's <c>WargAttackTask</c>.
/// </summary>
public abstract class ElephantLikeAttackTaskBase : BTTask, IBTBannerlordBase, IBTElephantLikeBlackboard
{
    private readonly MBList<Agent> _scratch = new();
    private IElephantLikeAttackService _service;
    private float _roleCharge = 1f;

    /// <summary>The creature's boundary tuning (ranges, clips, service resolver).</summary>
    protected readonly ElephantLikeCombatProfile Profile;

    private BTBlackboardValue<Agent> _agent;
    private BTBlackboardValue<DateTime?> _trampleLastFired;
    private BTBlackboardValue<DateTime?> _sideAttackLastFired;
    private BTBlackboardValue<float> _targetBearing;
    public BTBlackboardValue<Agent> Agent { get => _agent; set => _agent = value; }
    public BTBlackboardValue<DateTime?> TrampleLastFired { get => _trampleLastFired; set => _trampleLastFired = value; }
    public BTBlackboardValue<DateTime?> SideAttackLastFired { get => _sideAttackLastFired; set => _sideAttackLastFired = value; }
    public BTBlackboardValue<float> TargetBearing { get => _targetBearing; set => _targetBearing = value; }

    protected ElephantLikeAttackTaskBase(ElephantLikeCombatProfile profile) => Profile = profile;

    /// <summary>The attack animation to play this firing (side attacks pick by <see cref="TargetBearing"/>).</summary>
    protected abstract ActionIndexCache GetAttackAction();

    /// <summary>Stamp this attack kind's cooldown (write DateTime.UtcNow into the matching blackboard value).</summary>
    protected abstract void StampCooldown(DateTime now);

    /// <summary>Which attack this task is — selects the damage band in <see cref="IElephantLikeAttackService.ComputeInflictedDamage"/>.</summary>
    protected abstract ElephantLikeAttackKind AttackKind { get; }

    public override BTTaskStatus Execute()
    {
        Agent creature = Agent.GetValue();
        if (creature == null || !creature.IsActive()) return BTTaskStatus.FinishedWithFalse;
        Agent rider = creature.RiderAgent;
        if (rider == null) return BTTaskStatus.FinishedWithFalse;

        creature.SetActionChannel(0, GetAttackAction());
        StampCooldown(DateTime.UtcNow);

        _service ??= Profile.ResolveService();
        _roleCharge = AttackKind == ElephantLikeAttackKind.Trample ? TroopRoleHooks.TrampleCharge(rider) : 1f;
        Mission.Current.GetNearbyAgents(creature.Position.AsVec2, Profile.TrampleRadius * Profile.ReachScaleOf(creature), _scratch);
        Agent single = null;
        var pick = new SingleVictimPick();
        Vec3 lookDir = creature.LookDirection;
        foreach (Agent a in _scratch)
        {
            if (a == null || a == creature || !a.IsActive() || !a.IsEnemyOf(rider)) continue;
            if (!Profile.SingleTarget)
            {
                // Roll per victim so each enemy caught in the radius takes an independent hit within the kind's band.
                Hit(a, creature, rider);
                continue;
            }
            // One victim (the war ram's head-butt, #618): the enemy faced most squarely, nearer on a tie. A ridden
            // mount is never it: the native enemy check may answer for a horse through its rider, and the horse sits
            // lower and on the rider's line, so it would out-face him. The rider is in the scan himself.
            if (a.IsMount && a.RiderAgent != null) continue;
            Vec3 offset = a.Position - creature.Position;
            float distance = offset.Length;
            float dot = distance > 1e-4f ? Vec3.DotProduct(offset.NormalizedCopy(), lookDir) : 1f;
            if (pick.Offer(dot, distance)) single = a;
        }
        if (single != null) Hit(single, creature, rider);
        return BTTaskStatus.FinishedWithTrue;
    }

    // One blow of the profile's type, owned by the rider: the warg's rule (WargAttackService), so the engine hands the
    // hit and the kill to the rider, the player included (Mike, 2026-09-23). The creature owns it only if the rider has
    // gone, as on the warg. The engine would then pick a human owner's punch sound, so the blow keeps the creature's
    // charge impact (chargeImpactSound, Mike the same day).
    private void Hit(Agent victim, Agent creature, Agent rider)
    {
        // ADOD_Beasts parity: only a SHIELD block reduces the damage; weapon parries take full damage. The shield must
        // face the creature: one raised toward another enemy does not cover a charge from behind.
        bool blocking = CustomAttacksUtils.ShieldBlocks(victim, creature.Position);
        float riderMultiplier = Profile.RiderMultiplier?.Invoke(rider) ?? 1f;
        if (!blocking)
            riderMultiplier *= _roleCharge;
        int damage = _service.ComputeInflictedDamage(AttackKind, blocking, MBRandom.RandomFloat, riderMultiplier);
        Agent owner = rider.IsActive() ? rider : creature;
        CustomAttacksUtils.TakeDamage(victim, owner, damage, Profile.TrampleBlowMagnitude, knockDown: !blocking, damageType: Profile.DamageType,
            chargeImpactSound: true);
    }
}

/// <summary>
/// The trample (double-sweep thrash) — the priority attack, each tree sets its cooldown. Alternates randomly between the two
/// near-identical thrash clips (attack_3/attack_4) for variety; ADOD_Beasts never played attack_4 at all.
/// </summary>
public class ElephantLikeTrampleTask : ElephantLikeAttackTaskBase
{
    public ElephantLikeTrampleTask(ElephantLikeCombatProfile profile) : base(profile) { }

    // NondeterministicRandomFloat, not RandomFloat: this picks an animation clip and nothing else.
    // MBRandom's default stream is Game.Current.RandomGenerator — state on the saved Game root — so
    // a purely visual draw taken from it offsets every subsequent campaign roll. The damage roll in
    // the base task stays on the normal stream; only the clip choice moves.
    protected override ActionIndexCache GetAttackAction()
        => MBRandom.NondeterministicRandomFloat < 0.5f ? Profile.Trample : Profile.TrampleAlt;

    protected override void StampCooldown(DateTime now) => TrampleLastFired.SetValue(now);

    protected override ElephantLikeAttackKind AttackKind => ElephantLikeAttackKind.Trample;
}

/// <summary>
/// Left/right tusk swing — fired while the trample recharges, 4s cooldown. Picks the swing matching the best
/// enemy's bearing (written by <see cref="ElephantLikeEngageDecorator"/>): positive = LEFT, negative = RIGHT.
/// </summary>
public class ElephantLikeSideAttackTask : ElephantLikeAttackTaskBase
{
    public ElephantLikeSideAttackTask(ElephantLikeCombatProfile profile) : base(profile) { }

    protected override ActionIndexCache GetAttackAction()
        => TargetBearing.GetValue() >= 0f ? Profile.SwingLeft : Profile.SwingRight;

    protected override void StampCooldown(DateTime now) => SideAttackLastFired.SetValue(now);

    protected override ElephantLikeAttackKind AttackKind => ElephantLikeAttackKind.SideAttack;
}
