using System;
using TAOM.Features.RaceAbilities.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.RaceAbilities.Hooks;

/// <summary>
/// What the shared models ask of live hero auras (#1127) and timed hero-ability buffs (#1359), one call per seam
/// so each model body stays a one-line delegate (gamemodels.md rule 4). Six models carry it: the campaign
/// <c>TaomAgentStatCalculateModel</c>, <c>TaomCombatMechanicsModel</c> and <c>TaomBattleMoraleModel</c>, and their
/// Custom Battle twins
/// <c>TaomCustomBattleAgentStatCalculateModel</c>, <c>TaomCustomBattleDamageModel</c> and
/// <c>TaomCustomBattleMoraleModel</c>. The engine calls these from any thread. Until RaceAbilitiesModule sets
/// <see cref="Runtime"/>, and with neither source live, every call hands its input back. <see cref="EffectsOf"/>
/// merges the aura a soldier stands in and his hero-ability buff (<see cref="RaceAbilityEffectsMerge"/>).
/// </summary>
public static class RaceAbilityHooks
{
    internal static RaceAbilityRuntime? Runtime { get; set; }

    // The hero aura a soldier carries now, set by HeroAurasModule. Any thread.
    internal static Func<Agent, RaceAbilityEffects?>? AuraEffects { get; set; }

    // The timed hero-ability buff a soldier carries now, set by HeroAbilitiesModule (#1359). Any thread.
    internal static Func<Agent, RaceAbilityEffects?>? BuffEffects { get; set; }

    // A soldier's live hero aura merged with his hero-ability buff.
    private static RaceAbilityEffects? EffectsOf(Agent? agent)
    {
        if (agent == null)
            return null;
        return RaceAbilityEffectsMerge.Combine(AuraEffects?.Invoke(agent), BuffEffects?.Invoke(agent));
    }

    // What the models see for this agent now (his hero aura and his hero-ability buff), for a check that
    // a refresh took effect. Null with no runtime or nothing live.
    internal static RaceAbilityEffects? MergedEffectsOf(Agent agent)
    {
        return Runtime == null ? null : EffectsOf(agent);
    }

    // A soldier's own stats, or for a horse its rider's mount effects (a mount's own Character is null, #611).
    public static void ApplyStats(Agent agent, AgentDrivenProperties properties)
    {
        if (Runtime == null)
            return;
        var effects = EffectsOf(agent.IsMount ? agent.RiderAgent : agent);
        if (effects == null)
            return;
        if (agent.IsMount)
            RaceAbilityStatApplier.ApplyMount(properties, effects);
        else
            RaceAbilityStatApplier.Apply(properties, effects);
    }

    public static float KnockDownResistance(Agent agent, float resistance)
    {
        var runtime = Runtime;
        var effects = runtime == null ? null : EffectsOf(agent);
        return effects == null ? resistance : runtime!.Service.ScaleResistance(resistance, effects.KnockdownResistancePercent);
    }

    public static float KnockBackResistance(Agent agent, float resistance)
    {
        var runtime = Runtime;
        var effects = runtime == null ? null : EffectsOf(agent);
        return effects == null ? resistance : runtime!.Service.ScaleResistance(resistance, effects.KnockbackResistancePercent);
    }

    public static float DismountResistance(Agent agent, float resistance)
    {
        var runtime = Runtime;
        var effects = runtime == null ? null : EffectsOf(agent);
        return effects == null ? resistance : runtime!.Service.ScaleResistance(resistance, effects.DismountResistancePercent);
    }

    public static bool ShrugsOff(Agent victim)
    {
        return Runtime != null && EffectsOf(victim)?.ShrugOffBlows == true;
    }

    // Non-counting shrug-off query used by Hammerhand (#895), SignatureInstantKill and TroopRolesModule.
    public static bool IsShruggingOff(Agent victim)
    {
        return Runtime != null && EffectsOf(victim)?.ShrugOffBlows == true;
    }

    // Long Defeat's affix read-back wants a soldier whose stats no hero aura or hero-ability buff is moving.
    public static bool HasLiveEffects(Agent agent)
    {
        return Runtime != null && EffectsOf(agent) != null;
    }

    // Morale models: while a morale floor is live the soldier cannot panic at all.
    public static bool HoldsNerve(Agent agent)
    {
        var runtime = Runtime;
        return runtime != null && runtime.Service.HoldsNerve(EffectsOf(agent));
    }

    // A rider's strike is his own; the service decides which hits a percentage reaches.
    public static float AmplifyDamage(in AttackInformation attack, in AttackCollisionData collision, float damage)
    {
        var runtime = Runtime;
        if (runtime == null)
            return damage;
        var effects = EffectsOf(attack.IsAttackerAgentMount ? attack.AttackerAgent?.RiderAgent : attack.AttackerAgent);
        return effects == null ? damage : runtime.Service.AmplifyHit(damage, effects, collision.IsMissile, collision.IsHorseCharge, collision.IsFallDamage);
    }

    public static float ReduceDamage(in AttackInformation attack, in AttackCollisionData collision, float damage)
    {
        var runtime = Runtime;
        if (runtime == null)
            return damage;
        var effects = EffectsOf(attack.VictimAgent);
        return effects == null ? damage : runtime.Service.Reduce(damage, effects, attack.IsVictimAgentMount, collision.IsFallDamage, collision.IsMissile);
    }
}
