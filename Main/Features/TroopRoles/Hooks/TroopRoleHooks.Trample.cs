using TAOM.Features.FordsOfWar.Hooks;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The charge of a war beast's trample (#1649, the maintainer, 2026-11-30). Outside a Fords of War match the trample writes its damage through
/// <c>CustomAttacksUtils.TakeDamage</c> and skips the damage model, so the shared trample task (<c>ElephantLikeAttackTaskBase.Execute</c>) asks this hook
/// once a trample for a factor on its own damage. In a Fords match <c>FordsScriptedBlows</c> sends that blow through the model, where
/// <see cref="ScaleDamage"/> already gives it the rider's charge, so this hook steps aside there. Only a beast rider on an extra heavy or colossal mount (the war
/// elephant, the mumak) that has a charge gets a factor (#1671): the task also serves the war ram, the elks and the moose, whose riders are heavy at most
/// and may hold a charge of their own for their weapons, a troll is a beast with no rider, and a hero on a war beast is a commander or a captain. A banner's charge aura is not added: it is for weapon blows. The speed is the rider's, read as the
/// engine's own charge reads it (his forward speed on a mount), and only once the troop is known to have the charge. The task runs on the main thread, in
/// the mission tick. A trample that grew counts as one call and one charge blow on the damage line, when the task asks: before it knows whether a victim is in reach.
/// </summary>
public static partial class TroopRoleHooks
{
    public static float TrampleCharge(Agent? rider)
    {
        if (rider == null || !rider.IsActive())
            return 1f;
        var traits = TrampleChargeTraits(rider.Character, FordsUpgradeHooks.IsLive);
        return traits == null ? 1f : TrampleFactor(traits, SpeedOf(rider));
    }

    /// <summary>The traits of a troop whose trample takes a charge, or null: the gate is shut, a Fords match runs, the troop is no beast rider on a mount that heavy or has no charge.</summary>
    internal static TroopTraits? TrampleChargeTraits(BasicCharacterObject? character, bool fordsLive)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || fordsLive)
            return null;
        var profile = runtime.ProfileOf(character);
        return profile.Function == TroopRoleFunction.BeastRider && profile.Weight >= TroopRoleWeight.ExtraHeavy && profile.Traits.Charge != null ? profile.Traits : null;
    }

    /// <summary>The factor at this speed, with the count of a trample that grew.</summary>
    internal static float TrampleFactor(TroopTraits traits, float speed)
    {
        var runtime = Runtime;
        if (runtime == null)
            return 1f;
        var factor = runtime.Service.ChargeFactor(traits, speed);
        if (factor > 1f)
        {
            runtime.Telemetry.CountCall();
            runtime.Telemetry.CountBlow(DamageRules.Charge, changed: true);
        }

        return factor;
    }
}
