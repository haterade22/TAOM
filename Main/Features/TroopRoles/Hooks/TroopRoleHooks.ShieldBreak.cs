using System;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

public static partial class TroopRoleHooks
{
    /// <summary>
    /// CalculateShieldDamage (#1675): a melee blow of a troop with a shield break does more damage to the shield that blocked it. The engine asks only for a blow
    /// a shield blocked (MissionCombatMechanicsHelper.ComputeBlowDamageOnShield, its one managed caller), with the damage it worked out, its own doubling for a
    /// weapon with BonusAgainstShield included, and after the runtime flag correction and Troll Strikes' rule. After this the engine casts the number to int and
    /// runs the blocked blow through CalculateDamage, where the campaign's own perks for a blocked blow multiply it again; TAOM's damage traits decline it there.
    /// A mount's charge, a missile and a thrown weapon keep the damage they had. One profile read from the mission's cache for each blocked blow; a profile with
    /// no shield break returns after one float test.
    /// </summary>
    public static float ShieldDamage(in AttackInformation attack, float damage) => ShieldDamage(in attack, attack.AttackerWeapon.CurrentUsageItem, damage);

    /// <summary>The rule itself, with the attacker's weapon usage handed in so a test can give it a missile. A damage that is not a positive, finite number is returned as it came.</summary>
    internal static float ShieldDamage(in AttackInformation attack, WeaponComponentData? usage, float damage)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || attack.IsAttackerAgentMount || !(damage > 0f) || float.IsInfinity(damage))
            return damage;
        var attacker = runtime.ProfileOf(attack.AttackerAgentCharacter).Traits;
        if (!(attacker.ShieldBreakPercent > 0f))
            return damage;
        var result = runtime.Service.ShieldDamage(attacker, IsMeleeUsage(usage), damage);
        if (Math.Floor(result) > Math.Floor(damage))
            runtime.Telemetry.CountShieldBreak();
        return result;
    }

    /// <summary>True for a bare hand and for a weapon usage that is neither a missile nor a launcher: the test Troll Strikes uses for its shield rule.</summary>
    internal static bool IsMeleeUsage(WeaponComponentData? usage) => usage == null || !(usage.IsConsumable || usage.IsRangedWeapon);
}
