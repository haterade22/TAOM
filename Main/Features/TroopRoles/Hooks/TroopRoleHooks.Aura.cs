using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The hooks of the melee, charge and stamina auras (#1652 slice 7). The aura pulse writes a timed boost for each ally it reaches (<see cref="AuraBoostTable{TKey}"/>);
/// these read it back: the damage hook for the attacker of a blow, Stamina for a soldier at rest. Each is a bool test while no source of that kind exists in the
/// mission, and otherwise a few array reads with no lookup and no allocation. Any thread may call them; the one write is an interlocked count.
/// </summary>
public static partial class TroopRoleHooks
{
    /// <summary>
    /// The melee and charge boosts of the soldier who strikes: his own, or his rider's when a horse strikes (the engine pairs a mount's blow with its rider, as every
    /// trait here does). Zero for each when no aura source of that kind exists, for a blow with no attacker, and for a boost that has expired or belongs to another
    /// agent who held his index. The service decides what a boost does.
    /// </summary>
    private static void AuraBoostsOf(TroopRoleRuntime runtime, in AttackInformation attack, out float melee, out float charge)
    {
        melee = 0f;
        charge = 0f;
        var table = runtime.Boosts;
        var meleeArmed = table.IsArmed(AuraKind.Melee);
        var chargeArmed = table.IsArmed(AuraKind.Charge);
        if (!meleeArmed && !chargeArmed)
            return;
        var soldier = attack.IsAttackerAgentMount ? attack.AttackerAgent?.RiderAgent : attack.AttackerAgent;
        if (soldier == null)
            return;
        var now = runtime.Board.Now;
        if (meleeArmed)
            melee = table.Read(AuraKind.Melee, soldier.Index, soldier, now);
        if (chargeArmed)
            charge = table.Read(AuraKind.Charge, soldier.Index, soldier, now);
    }

    /// <summary>
    /// The factor on this soldier's stamina recovery now (<c>StaminaHooks.RegenBoost</c>): one while no recovery aura exists in the mission, and one for a soldier no aura
    /// reached or whose boost has expired. A factor above one is counted, once for each look at a soldier at rest that it changed. Stamina does nothing at all while its
    /// own switch is off (its default), so with the switch off this is never asked.
    /// </summary>
    public static float RegenBoostOf(Agent? agent)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || agent == null || !runtime.Boosts.IsArmed(AuraKind.StaminaRegen))
            return 1f;
        var percent = runtime.Boosts.Read(AuraKind.StaminaRegen, agent.Index, agent, runtime.Board.Now);
        var factor = runtime.Service.RegenFactor(percent);
        if (factor > 1f)
            runtime.Telemetry.CountStaminaBoost();
        return factor;
    }
}
