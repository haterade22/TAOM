using System;
using System.Collections.Generic;
using TAOM.Features.AdvancedCombat;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.WeaponChoice.Hooks;

/// <summary>
/// The work a charge state change leaves for the frames after it (#1666): each soldier gets one
/// stat update, which reads the new favour from the board, and at an onset the soldiers who
/// qualify get one wield order. Spread over frames, at most <see cref="PerFrameBudget"/> soldiers a
/// frame, so a 150-man line never pays in one tick. The order skips the engine's 8 to 20 s hold
/// after a weapon class change; the raised favour is what makes the engine's own chooser keep the
/// polearm at its next run (native, RVA 0x69D9D0 and 0x69EEA0 in the v1.5.7 client).
///
/// An order is given, and a sample is counted, only while the soldier's formation is still under
/// the charge: a charge that ended in the meantime has put the favour back, and a soldier who then
/// returns to his sidearm is right to.
///
/// Main thread only (the mission tick). A queued <see cref="Agent"/> is a handle that can outlive
/// its soldier, so every one is checked with <see cref="AgentSlotIdentity.IsCurrentOccupant"/>
/// before any engine call. One instance per mission.
/// </summary>
internal sealed class ChargeOrders
{
    public const int PerFrameBudget = 16;

    /// <summary>How long after an order the soldier is looked at again for the check line.</summary>
    public const float SampleSeconds = 5f;

    private const AgentFlag MayWieldAndAttack = AgentFlag.CanWieldWeapon | AgentFlag.CanAttack;

    private readonly Queue<KeyValuePair<Agent, bool>> _pending = new();
    private readonly Queue<KeyValuePair<Agent, float>> _samples = new();
    private readonly Func<Agent, bool> _stillCharged;
    private readonly Action<string> _warn;

    public ChargeOrders(Func<Agent, bool> stillCharged, Action<string> warn)
    {
        _stillCharged = stillCharged;
        _warn = warn;
    }

    public long Orders { get; private set; }
    public long Sampled { get; private set; }
    public long Held { get; private set; }
    public int PendingCount => _pending.Count;

    public void Enqueue(Agent agent, bool order) => _pending.Enqueue(new KeyValuePair<Agent, bool>(agent, order));

    public void Drain(float now, bool ordersAllowed)
    {
        for (var done = 0; done < PerFrameBudget && _pending.Count > 0; done++)
        {
            var next = _pending.Dequeue();
            var agent = next.Key;
            if (!IsLive(agent))
                continue;
            agent.UpdateAgentProperties();
            if (next.Value && ordersAllowed && _stillCharged(agent) && TryOrder(agent))
            {
                Orders++;
                _samples.Enqueue(new KeyValuePair<Agent, float>(agent, now + SampleSeconds));
            }
        }
        while (_samples.Count > 0 && _samples.Peek().Value <= now)
        {
            var agent = _samples.Dequeue().Key;
            if (!IsLive(agent) || !_stillCharged(agent))
                continue;
            Sampled++;
            var held = agent.WieldedWeapon;
            var kind = WeaponSlots.KindOf(in held);
            if (kind == CarriedKind.Polearm || kind == CarriedKind.PolearmNoShield)
                Held++;
        }
    }

    public void Clear()
    {
        _pending.Clear();
        _samples.Clear();
    }

    private bool TryOrder(Agent agent)
    {
        var equipment = agent.Equipment;
        if (equipment == null)
            return false;
        var flags = agent.GetAgentFlags();
        if (!PolearmReadiness.MayOrder(
                live: true,
                human: agent.IsHuman,
                aiControlled: agent.IsAIControlled,
                mounted: agent.HasMount,
                fleeing: agent.IsRunningAway || agent.IsRetreating(),
                detached: agent.IsDetachedFromFormation,
                usingObject: agent.IsUsingGameObject,
                mayWieldAndAttack: (flags & MayWieldAndAttack) == MayWieldAndAttack,
                carriesBanner: !equipment[EquipmentIndex.ExtraWeaponSlot].IsEmpty,
                armIdle: IsArmFree(agent.GetCurrentActionType(1))))
            return false;
        var slot0 = WeaponSlots.KindAt(equipment, 0);
        var slot1 = WeaponSlots.KindAt(equipment, 1);
        var slot2 = WeaponSlots.KindAt(equipment, 2);
        var slot3 = WeaponSlots.KindAt(equipment, 3);
        if (!WeaponFavorRules.IsDualCarrier(slot0, slot1, slot2, slot3))
            return false;
        var slot = PolearmReadiness.PickSlot((int)agent.GetPrimaryWieldedItemIndex(), WeaponSlots.CarriesShield(equipment),
            slot0, slot1, slot2, slot3);
        if (slot == PolearmReadiness.NoSlot)
            return false;
        MissionThreadGuard.NoteCall("WeaponChoice.ChargeOrders.TryOrder", _warn);
        agent.TryToWieldWeaponInSlot((EquipmentIndex)slot, Agent.WeaponWieldActionType.WithAnimation, isWieldedOnSpawn: false);
        return true;
    }

    /// <summary>
    /// The upper body at rest: the three codes an agent reports when it neither attacks, blocks,
    /// reloads, kicks, swaps a weapon nor takes a blow. Whether a resting soldier reports Other,
    /// Idle or Guard is action-set data, so all three count (Native action_types.xml types its
    /// idle and guard actions with the last two).
    /// </summary>
    private static bool IsArmFree(Agent.ActionCodeType action)
        => action == Agent.ActionCodeType.Other || action == Agent.ActionCodeType.Idle || action == Agent.ActionCodeType.Guard;

    private static bool IsLive(Agent agent) => AgentSlotIdentity.IsCurrentOccupant(agent) && agent.IsActive();
}
