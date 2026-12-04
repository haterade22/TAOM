using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

public static partial class TroopRoleHooks
{
    /// <summary>
    /// DecideCrushedThrough (#1727): turns a true verdict into false when the defender is a man on foot whose <c>holdBlock</c> trait acts (a
    /// conditional row does not act for a man detached from his company) and the attacker is a man, no troll and no listed monster. Every other verdict comes back unchanged. Lock-free and zero allocation.
    /// </summary>
    public static bool HoldBlock(Agent? attacker, Agent? defender, bool verdict)
    {
        var runtime = Runtime;
        if (!verdict || runtime == null || !runtime.Live || attacker == null || defender == null)
            return verdict;
        runtime.Telemetry.CountCrush();
        var traits = runtime.ProfileOf(defender.Character).Traits;
        if (!traits.CanHoldBlock)
            return true;
        if (!traits.HoldsBlock && defender.IsDetachedFromFormation)
        {
            runtime.Telemetry.CountHoldMiss(HoldMiss.Detached);
            return true;
        }
        var inputs = traits.HoldsBlock ? default : NerveInputs(runtime, traits, defender);
        return !HoldsAgainst(runtime, traits, in inputs, defender.IsHuman && !defender.HasMount, attacker.IsHuman, attacker.Monster?.StringId);
    }

    /// <summary>The rule of <see cref="HoldBlock"/> on the values read from the two agents, with the count of the held blocks and of the swings that went through, by why.</summary>
    internal static bool HoldsAgainst(TroopRoleRuntime runtime, TroopTraits defender, in DynamicInputs inputs, bool defenderOnFoot, bool attackerIsHuman, string? attackerMonsterId)
    {
        HoldMiss? miss = !defenderOnFoot ? HoldMiss.Mounted
            : !attackerIsHuman || runtime.IsMonsterCrushAttacker(attackerMonsterId) ? HoldMiss.Beast
            : !runtime.Service.HoldsBlock(defender, in inputs) ? HoldMiss.NoWall
            : null;
        if (miss is { } why)
        {
            runtime.Telemetry.CountHoldMiss(why);
            return false;
        }
        runtime.Telemetry.CountBlockHeld();
        return true;
    }

    /// <summary>
    /// DecideCrushedThrough (#1727): true when the attacker is a man with <c>frenzy</c> whose health is strictly under that share of his health
    /// limit, and the blow is a swing, no couched one; otherwise null, and the next rule decides. Lock-free and zero allocation.
    /// </summary>
    public static bool? FrenzyCrush(Agent? attacker, StrikeType strikeType, bool isPassiveUsageHit)
    {
        var runtime = Runtime;
        if (strikeType != StrikeType.Swing || isPassiveUsageHit || runtime == null || !runtime.Live || attacker == null || !attacker.IsHuman)
            return null;
        var traits = runtime.ProfileOf(attacker.Character).Traits;
        return traits.Frenzy == null ? null : FrenzyCrushFor(runtime, traits, attacker.Health, attacker.HealthLimit);
    }

    /// <summary>The rule of <see cref="FrenzyCrush"/> on the attacker's health, with the count of the swings it marked.</summary>
    internal static bool? FrenzyCrushFor(TroopRoleRuntime runtime, TroopTraits attacker, float health, float healthLimit)
    {
        if (!runtime.Service.FrenzyCrushes(attacker, health, healthLimit))
            return null;
        runtime.Telemetry.CountFrenzySwing();
        return true;
    }
}
