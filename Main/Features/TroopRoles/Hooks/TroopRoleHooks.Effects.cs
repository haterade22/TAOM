using TAOM.Features.AdvancedCombat;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The role effects of #1690 (docs/features/role-effects.md) as the engine reaches them: a melee hit that leaves a bleed, a dent or a drain on the morale, an arrow that leaves such a drain, either that slows a mount,
/// the armour a dented man has left, the speed a slowed mount has left, and a blunt weapon's chance to knock a man down. With the Role Effects option off, or no effect in the data, each costs one or two flag tests.
/// </summary>
public static partial class TroopRoleHooks
{
    /// <summary>
    /// The melee half of <see cref="NoteScoreHit"/>: one hit that took health and left the man alive is posted into the effect inbox when the attacker's role leaves something. A
    /// blocked blow, a siege engine's, a kick or a bash, a horse charge, a fall and a blow TAOM wrote itself leave nothing. The engine chooses the thread, so this reads managed
    /// fields alone, with no engine call: whether the victim is a man this peer may change, and an enemy, is asked on the main thread (<see cref="RoleEffectRunner"/>).
    /// A hit on a ridden mount is posted for its rider and can leave the slow alone; the engine keeps rider and mount in managed fields of both. One on an animal that nobody rides is not posted: it has no character.
    /// </summary>
    private static void NoteMeleeHit(TroopRoleRuntime runtime, Agent victim, Agent attacker, bool isBlocked, bool isSiegeEngineHit, in AttackCollisionData collision, float damagedHp)
    {
        if (isBlocked || isSiegeEngineHit || !(damagedHp > 0f) || !(victim.Health >= 1f) || collision.IsAlternativeAttack || Declined(in collision)
            || CustomAttacksUtils.IsRegisteringSyntheticBlow)
            return;
        var traits = runtime.EffectTraitsOf(attacker, out var share);
        if (!traits.HasMeleeEffect)
            return;
        var rider = victim.RiderAgent;
        if (rider == null && victim.Character == null)
            return;
        var posted = rider == null
            ? Post(runtime, attacker, victim, traits.Bleed, traits.Sunder, traits.Demoralize, traits.Slow, victim.MountAgent)
            : Post(runtime, attacker, rider, null, null, null, traits.Slow, victim);
        if (posted && rider == null && share is { HasMeleeEffect: true })
            runtime.Telemetry.CountCareerHit();
    }

    private static bool Post(TroopRoleRuntime runtime, Agent attacker, Agent man, StackTrait? bleed, StackTrait? sunder, StackTrait? morale, StackTrait? slow, Agent? mount) =>
        runtime.Effects.Post(attacker, man, man.Index, bleed, sunder, morale, slow, mount, mount?.Index ?? -1);

    /// <summary>
    /// The missile half: an arrow, a bolt or a thrown weapon of a role that suppresses is posted when it wounded a man who lives on, and when a shield stopped it. For the second,
    /// native calls <c>Mission.OnAgentHitBlocked</c> after the missile callback (collision type 3, a wielded shield with hit points: TaleWorlds.Native.dll v1.5.7, 0x651B40 and
    /// 0x5F62E0), and that raises this hit with no damage. A siege engine's missile and a blow TAOM wrote itself leave nothing. A missile that wounds a rider or his mount can slow the mount too
    /// (#1690 slice 3); a shield keeps it from that. Managed fields alone, as above.
    /// </summary>
    private static void NoteMissileHit(TroopRoleRuntime runtime, Agent victim, Agent attacker, bool isSiegeEngineHit, in AttackCollisionData collision, float damagedHp)
    {
        var onShield = collision.AttackBlockedWithShield;
        if (isSiegeEngineHit || CustomAttacksUtils.IsRegisteringSyntheticBlow || !(onShield || (damagedHp > 0f && victim.Health >= 1f)))
            return;
        var traits = runtime.EffectTraitsOf(attacker, out var share);
        if (traits.Suppress == null && traits.Slow == null)
            return;
        var rider = victim.RiderAgent;
        if (rider == null && victim.Character == null)
            return;
        var suppress = rider == null ? traits.Suppress : null;
        if (Post(runtime, attacker, rider ?? victim, null, null, suppress, onShield ? null : traits.Slow, rider == null ? victim.MountAgent : victim) && suppress != null)
        {
            runtime.Telemetry.CountSuppressed(onShield);
            if (share?.Suppress != null)
                runtime.Telemetry.CountCareerHit();
        }
    }

    /// <summary>
    /// CalculateAdjustedArmorForBlow, after the attacker's piercing share: the armour the man hit has left once his dents are taken off it, whoever strikes him. With the
    /// effects off it costs one flag test, until the mission's first dent one more, and after it a few array reads without a lock. A mount and a man with no dent keep their armour.
    /// </summary>
    public static float SunderArmor(Agent? victim, float armor)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.EffectsLive || victim == null)
            return armor;
        var left = runtime.Service.SunderArmor(armor, runtime.Effects.SunderOf(victim.Index, victim));
        if (left < armor)
            runtime.Telemetry.CountSundered();
        return left;
    }

    /// <summary>
    /// UpdateAgentStats of both stat models, for an agent who is no man: the speed the engine has just written afresh for a mount, less what its slow takes (#1690 slice 3), so the multiply never compounds.
    /// The slow is on <c>MountSpeed</c> alone: the native ceiling of a mount is that value times the slope and the direction (0x666ED0, v1.5.7), and the two speed multipliers act on men. The player's mount
    /// keeps its speed, also one that was slowed before he took it. With the effects off, or no mount slowed, it costs a few flag tests.
    /// </summary>
    internal static void SlowMount(Agent mount, AgentDrivenProperties properties)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.EffectsLive)
            return;
        var lost = runtime.Effects.SlowOf(mount.Index, mount);
        if (lost > 0f && mount.RiderAgent?.IsMainAgent != true)
            properties.MountSpeed = runtime.Service.SlowedSpeed(properties.MountSpeed, lost);
    }

    /// <summary>DecideAgentKnockedDownByBlow, the one line of both damage models: the role's charge (<see cref="ChargeKnockdown"/>) first, then its stun.</summary>
    public static bool? Knockdown(Agent? attackerAgent, Agent? victimAgent, in AttackCollisionData collision, WeaponComponentData? weapon, in Blow blow) =>
        ChargeKnockdown(attackerAgent, victimAgent, in collision, in blow) ?? StunKnockdown(attackerAgent, victimAgent, in collision, weapon, in blow);

    /// <summary>
    /// The second half of <see cref="Knockdown"/>: true, or no opinion. The same blows are declined, and a kick, a shield bash and a blow that kills too. A soldier
    /// whose role stuns and who struck with one of the role's weapons draws one roll; only a roll that wins asks the engine's stat model for the victim's knockdown resistance, which holds
    /// his ability's, his role's and his leader's share, and multiplies it by his race's, so a dwarf or a troll is not floored by a scratch (<see cref="TroopRoleService.StunLands"/>).
    /// The player may be knocked down, as he may by a charge and by the engine's own rule.
    /// </summary>
    public static bool? StunKnockdown(Agent? attackerAgent, Agent? victimAgent, in AttackCollisionData collision, WeaponComponentData? weapon, in Blow blow)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.EffectsLive || attackerAgent == null || victimAgent == null || weapon == null || collision.IsMissile || collision.IsAlternativeAttack
            || Declined(in collision) || (blow.BlowFlag & BlowFlags.ShrugOff) != 0 || blow.InflictedDamage <= 0 || !(victimAgent.Health - blow.InflictedDamage >= 1f))
            return null;
        var stun = runtime.ProfileOf(attackerAgent.Character).Traits.Stun;
        if (stun == null || (stun.WeaponClassMask & (1UL << (int)weapon.WeaponClass)) == 0)
            return null;
        var won = runtime.RollOf() < stun.Chance;
        var stunned = won && runtime.Service.StunLands(blow.InflictedDamage, victimAgent.HealthLimit,
            runtime.KnockDownResistanceOf(victimAgent, blow.StrikeType) * runtime.RaceKnockDownFactorOf(victimAgent.Character?.Race));
        runtime.Telemetry.CountStunRoll(won, stunned);
        return stunned ? true : (bool?)null;
    }
}
