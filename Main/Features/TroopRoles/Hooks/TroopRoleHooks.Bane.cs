using TAOM.Adapters;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>The bane weapons of #1652 slice 8, as the damage hook reads them.</summary>
public static partial class TroopRoleHooks
{
    /// <summary>
    /// The percent more damage the attacker's weapon deals the victim's race, or zero. The tests run in the order that lets almost every blow leave after the
    /// first: a bool (the data has a bane rule), the victim (a mount's race is not its rider's, and a victim with no character has none), the victim's race against
    /// the mask of every race a rule names, and only then the weapon item, whose answer comes from a cache keyed by the item object. For a missile the engine hands
    /// the hook the missile's own weapon (<c>Mission.MissileHitCallback</c> passes <c>missile.Weapon</c> on to the attack information), which is the arrow, the bolt or
    /// the thrown weapon and not the bow, so a launcher's bane is written against its ammunition. A rule can name the cultures of its wielders, so the attacker's culture id (a hero's own culture, through the adapter) goes with the
    /// question; it is compared only for an item such a rule matches. No allocation, no engine call.
    /// </summary>
    private static float BaneOf(TroopRoleRuntime runtime, in AttackInformation attack)
    {
        var banes = runtime.Banes;
        if (!banes.Any || attack.IsVictimAgentMount)
            return 0f;
        var victim = attack.VictimAgentCharacter;
        if (victim == null)
            return 0f;
        var race = victim.Race;
        if (!banes.MayApply(race))
            return 0f;
        return banes.PercentFor(attack.AttackerWeapon.Item, race, WeaponBitOf(in attack), CharacterCulture.IdOf(attack.AttackerAgentCharacter));
    }
}
