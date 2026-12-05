using System;
using TAOM.Features.AdvancedCombat;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The role effects of #1690 (docs/features/role-effects.md) as the engine reaches them: a melee hit that leaves a bleed, a puncture, a dent or a drain on the morale, a missile that leaves the last three, either that slows a mount,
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
    private static void NoteMeleeHit(TroopRoleRuntime runtime, Agent victim, Agent attacker, bool isBlocked, bool isSiegeEngineHit, in AttackCollisionData collision, float damagedHp, DamageTypes dealt)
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
        var puncture = rider == null && traits.Puncture != null && dealt == DamageTypes.Pierce;
        var bleed = puncture ? traits.Puncture : traits.Bleed;
        var poison = rider == null && dealt != DamageTypes.Blunt ? traits.PoisonBlade : null;
        var unsteady = rider == null && attacker.MountAgent != null ? RollUnsteady(runtime, victim, traits.Unsteady) : null;
        var posted = rider == null
            ? Post(runtime, attacker, victim, bleed, traits.Sunder, traits.Demoralize, traits.Slow, victim.MountAgent, EffectHitKind.Melee, unsteady, puncture, poison)
            : Post(runtime, attacker, rider, null, null, null, traits.Slow, victim);
        if (posted && rider == null)
        {
            if (puncture)
                runtime.Telemetry.CountPuncture(missile: false);
            if (poison != null)
                runtime.Telemetry.CountPoison(blade: true);
            if (share is { HasMeleeEffect: true })
                runtime.Telemetry.CountCareerHit();
        }
    }

    /// <summary>A horse charge of a ridden mount that wounded a man on foot who lives on: resolves the rider (the attacker may be the mount) and posts only a won unsteady roll. No shield stops a charge: native writes both of its block flags as false.</summary>
    private static void ShakeByCharge(TroopRoleRuntime runtime, Agent victim, Agent attacker, float damagedHp)
    {
        if (!(damagedHp > 0f) || !(victim.Health >= 1f) || CustomAttacksUtils.IsRegisteringSyntheticBlow)
            return;
        var rider = attacker.RiderAgent ?? (attacker.MountAgent != null ? attacker : null);
        if (rider == null)
            return;
        var unsteady = RollUnsteady(runtime, victim, runtime.ProfileOf(rider.Character).Traits.Unsteady);
        if (unsteady != null)
            Post(runtime, rider, victim, null, null, null, null, null, EffectHitKind.Melee, unsteady);
    }

    /// <summary>Checks that the victim is an eligible man on foot and free (lock-free), then draws one roll from the private locked generator.</summary>
    private static UnsteadyTrait? RollUnsteady(TroopRoleRuntime runtime, Agent victim, UnsteadyTrait? trait)
    {
        if (trait == null || victim.RiderAgent != null || victim.MountAgent != null || victim.Character == null
            || runtime.ProfileOf(victim.Character).Function == TroopRoleFunction.Beast)
            return null;
        if (!runtime.Effects.CanBeUnsteadied(victim.Index, victim))
            return null;
        var won = runtime.UnsteadyRollOf() < trait.Chance;
        runtime.Telemetry.CountChargedRoll(won);
        return won ? trait : null;
    }

    /// <summary>The melee damage percent lost by an Unsteadied attacker on a plain melee blow; zero for missiles, kicks, bashes and mounts.</summary>
    private static float UnsteadyMeleeOf(TroopRoleRuntime runtime, in AttackInformation attack, in AttackCollisionData collision) =>
        !runtime.EffectsLive || collision.IsMissile || collision.IsAlternativeAttack || attack.IsAttackerAgentMount || attack.AttackerAgent == null
            ? 0f
            : runtime.Effects.UnsteadyMeleeOf(attack.AttackerAgent.Index, attack.AttackerAgent);

    /// <summary>The Unsteadied loss on a melee call; the weaker blow is counted only when the call <paramref name="landed"/> (#1735, <see cref="Landed"/>).</summary>
    private static float ApplyUnsteadyDamage(TroopRoleRuntime runtime, float damage, float unsteadyPercent, bool landed)
    {
        if (!(unsteadyPercent > 0f))
            return damage;
        var weaker = runtime.Service.UnsteadyMeleeDamage(damage, unsteadyPercent);
        if (landed && weaker < damage)
            runtime.Telemetry.CountChargedWeaker();
        return weaker;
    }

    private static bool Post(TroopRoleRuntime runtime, Agent attacker, Agent man, StackTrait? bleed, StackTrait? sunder, StackTrait? morale, StackTrait? slow, Agent? mount, EffectHitKind kind = EffectHitKind.Melee, UnsteadyTrait? unsteady = null, bool isPuncture = false, StackTrait? poison = null) =>
        runtime.Effects.Post(attacker, man, man.Index, bleed, sunder, morale, slow, mount, mount?.Index ?? -1, kind, unsteady, isPuncture, poison);

    /// <summary>
    /// The missile half: an arrow, a bolt or a thrown weapon of a role that suppresses is posted when it wounded a man who lives on, and when a shield stopped it. For the second,
    /// native calls <c>Mission.OnAgentHitBlocked</c> after the missile callback (collision type 3, a wielded shield with hit points: TaleWorlds.Native.dll v1.5.7, 0x651B40 and
    /// 0x5F62E0), and that raises this hit with no damage. A siege engine's missile and a blow TAOM wrote itself leave nothing. A missile that wounds a man himself also punctures
    /// (a piercing one), dents his armour (#1719), and poisons him when the shooter carries poisoned missiles. A missile that wounds a rider or his mount can slow the mount too (#1690 slice 3); a shield keeps it from all four. Managed fields alone, as above.
    /// </summary>
    private static void NoteMissileHit(TroopRoleRuntime runtime, Agent victim, Agent attacker, bool isBlocked, bool isSiegeEngineHit, in AttackCollisionData collision, float damagedHp, DamageTypes dealt)
    {
        var onShield = collision.AttackBlockedWithShield;
        var wounded = !isBlocked && !onShield && damagedHp > 0f && victim.Health >= 1f;
        if (isSiegeEngineHit || CustomAttacksUtils.IsRegisteringSyntheticBlow || !(onShield || wounded))
            return;
        var traits = runtime.EffectTraitsOf(attacker, out var share);
        if (traits.Suppress == null && traits.Slow == null && traits.Puncture == null && traits.Sunder == null && traits.Poison == null)
            return;
        var rider = victim.RiderAgent;
        if (rider == null && victim.Character == null)
            return;
        var suppress = rider == null ? traits.Suppress : null;
        var puncture = rider == null && wounded && dealt == DamageTypes.Pierce ? traits.Puncture : null;
        var sunder = rider == null && wounded ? traits.Sunder : null;
        var poison = rider == null && wounded ? traits.Poison : null;
        var kind = onShield ? EffectHitKind.MissileOnShield : EffectHitKind.Missile;
        if (Post(runtime, attacker, rider ?? victim, puncture, sunder, suppress, onShield ? null : traits.Slow, rider == null ? victim.MountAgent : victim, kind, isPuncture: puncture != null, poison: poison))
        {
            if (suppress != null)
                runtime.Telemetry.CountSuppressed(onShield);
            if (puncture != null)
                runtime.Telemetry.CountPuncture(missile: true);
            if (sunder != null)
                runtime.Telemetry.CountSunderBolt();
            if (poison != null)
                runtime.Telemetry.CountPoison(blade: false);
            if ((suppress != null && share?.Suppress != null) || (puncture != null && share?.Bleed != null) || (sunder != null && share?.Sunder != null))
                runtime.Telemetry.CountCareerHit();
        }
    }

    /// <summary>
    /// A spider's bite (<c>SpiderAttackService.HandleSpiderTargetHit</c>): posts the biter's <c>PoisonBlade</c> alone once the synthetic blow has landed,
    /// when effects are live, the target is a man (<c>Character</c> not null, not a mount) with at least one health left, and the fallback did not make the target its own damager.
    /// </summary>
    public static void NoteBite(Agent? victim, Agent? attacker)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || !runtime.EffectsLive || victim == null || attacker == null || ReferenceEquals(victim, attacker))
            return;
        if (victim.RiderAgent != null || victim.Character == null || !(victim.Health >= 1f))
            return;
        var poison = runtime.ProfileOf(attacker.Character).Traits.PoisonBlade;
        if (poison != null && Post(runtime, attacker, victim, null, null, null, null, null, poison: poison))
            runtime.Telemetry.CountPoison(blade: true);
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
    /// is slowed as any other. With the effects off, or no mount slowed, it costs a few flag tests.
    /// </summary>
    internal static void SlowMount(Agent mount, AgentDrivenProperties properties)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.EffectsLive)
            return;
        var lost = runtime.Effects.SlowOf(mount.Index, mount);
        if (lost > 0f)
            properties.MountSpeed = runtime.Service.SlowedSpeed(properties.MountSpeed, lost);
    }

    /// <summary>
    /// The lasting effects on this peer's own player, for the effect bar: how many places of <paramref name="into"/> (<see cref="HeldEffect.Kinds"/> long) are filled, zero with no battle, no player in it,
    /// nothing on him, or while nobody pays a wound (<see cref="EffectVictims.CanAffect"/>: a cutscene, a conversation, a man who cannot die). The strengths are what he takes: after the game's damage setting and his resistance to poison. Main thread, no allocation.
    /// </summary>
    public static int EffectsOnPlayer(HeldEffect[] into)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || !runtime.EffectsLive || Agent.Main is not { } player || !EffectVictims.CanAffect(player))
            return 0;
        var share = EffectVictims.WoundShareOf(player);
        var poisonShare = share * PoisonRules.ResistFactor(runtime.ProfileOf(player.Character).Traits.PoisonPercent);
        var mount = player.MountAgent;
        return runtime.Effects.Held(player, player.Index, mount, mount?.Index ?? -1, share, poisonShare, into);
    }

    /// <summary>
    /// The lasting effects on <paramref name="agent"/> and his mount, for the crosshair plate: how many places of <paramref name="into"/> (<see cref="HeldEffect.Kinds"/> long) are filled,
    /// zero when effects are not live, the agent is absent, cannot be affected (<see cref="EffectVictims.CanAffect"/>: also a dead man or a recycled slot) or is not human. Main thread, no allocation.
    /// </summary>
    public static int EffectsOn(Agent? agent, HeldEffect[] into)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || !runtime.EffectsLive || agent == null
            || into == null || into.Length < HeldEffect.Kinds || !EffectVictims.CanAffect(agent) || !agent.IsHuman)
            return 0;
        var mount = agent.MountAgent;
        return runtime.Effects.Held(agent, agent.Index, mount, mount?.Index ?? -1, 1f, 1f, into);
    }

    /// <summary>
    /// The morale drain active on <paramref name="agent"/>, for the crosshair plate: false when effects are not live, the agent is absent, has no fear stack,
    /// cannot be affected (<see cref="EffectVictims.CanAffect"/>), is not human, or runs or has no morale (<see cref="RoleEffectRunner.MoraleOf"/>). Checks the store before any engine call. Main thread, no allocation.
    /// </summary>
    public static bool FearOn(Agent? agent, out EffectMark mark, out float secondsLeft)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || !runtime.EffectsLive || agent == null
            || !runtime.Effects.HasFear(agent, agent.Index) || !EffectVictims.CanAffect(agent) || !agent.IsHuman)
        {
            mark = default;
            secondsLeft = 0f;
            return false;
        }
        return runtime.Effects.TryHeldFear(agent, agent.Index, RoleEffectRunner.MoraleOf(agent), out mark, out secondsLeft);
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
        var profile = runtime.ProfileOf(attackerAgent.Character);
        var stun = profile.Traits.Stun;
        if (stun == null || (stun.WeaponClassMask & (1UL << (int)weapon.WeaponClass)) == 0)
            return null;
        var won = runtime.RollOf() < stun.Chance;
        var stunned = won && runtime.Service.StunLands(blow.InflictedDamage, victimAgent.HealthLimit,
            runtime.KnockDownResistanceOf(victimAgent, blow.StrikeType) * runtime.RaceKnockDownFactorOf(victimAgent.Character?.Race));
        runtime.Telemetry.CountStunRoll(won, stunned);
        if (stunned && profile.HasRole && attackerAgent.Team is { } team)
            runtime.Uses.Add((int)team.Side, profile.Function, EffectMark.Stun);
        return stunned ? true : (bool?)null;
    }

    private static readonly Func<Agent, BasicCharacterObject?> AgentCharacter = a => a.Character;
    private static readonly Func<Agent, bool> InWallOrSquare = man => man.Formation is { } formation && HoldsAgainstHorses(formation.ArrangementOrder.OrderEnum);
    private static readonly Func<Agent, (float X, float Y)> AgentLook = a => { var look = a.LookDirection; return (look.x, look.y); };
    private static readonly Func<Agent, (float X, float Y)> AgentPosition = a => { var pos = a.Position; return (pos.x, pos.y); };

    /// <summary>
    /// Branch A horse-charge gate: true when role effects are live, the victim's profile carries <see cref="ChargeDefenceTrait"/>,
    /// the combined charger and rider weight is at most its ceiling, the victim stands behind his shield in a Shield Wall or a Square
    /// (<see cref="RoleEffectRunner.BehindShieldWall{T}"/>) and the charger stands inside the front arc. Lock-free and allocation-free.
    /// </summary>
    public static bool HoldsAgainstCharge(Agent? charger, Agent? victim, int combinedWeight) =>
        HoldsAgainstChargeFor(
            Runtime,
            charger,
            victim,
            combinedWeight,
            AgentCharacter,
            RoleEffectRunner.HasMount,
            InWallOrSquare,
            RoleEffectRunner.IsDetached,
            RoleEffectRunner.WieldsShield,
            AgentLook,
            AgentPosition);

    /// <summary>The two orders in which a shieldbearer holds against a horse: the Shield Wall, and the Square that the doctrine's AI forms when cavalry comes (<c>BraceDecision</c>).</summary>
    internal static bool HoldsAgainstHorses(ArrangementOrder.ArrangementOrderEnum order) =>
        order == ArrangementOrder.ArrangementOrderEnum.ShieldWall || order == ArrangementOrder.ArrangementOrderEnum.Square;

    internal static bool HoldsAgainstChargeFor<T>(
        TroopRoleRuntime? runtime,
        T? charger,
        T? victim,
        int combinedWeight,
        Func<T, BasicCharacterObject?> characterOf,
        Func<T, bool> mounted,
        Func<T, bool> inShieldWall,
        Func<T, bool> detached,
        Func<T, bool> wieldsShield,
        Func<T, (float X, float Y)> lookOf,
        Func<T, (float X, float Y)> positionOf)
        where T : class
    {
        if (runtime == null || !runtime.EffectsLive || charger == null || victim == null)
            return false;
        var defence = runtime.ProfileOf(characterOf(victim)).Traits.ChargeDefence;
        if (defence == null || combinedWeight < 0 || combinedWeight > defence.MaxChargerWeight)
            return false;
        if (!RoleEffectRunner.BehindShieldWall(victim, shieldStoppedIt: false, mounted, inShieldWall, detached, wieldsShield))
            return false;
        var look = lookOf(victim);
        var victimPos = positionOf(victim);
        var chargerPos = positionOf(charger);
        if (!ChargeDefenceRules.Holds(defence, combinedWeight, look.X, look.Y, victimPos.X, victimPos.Y, chargerPos.X, chargerPos.Y))
            return false;
        runtime.Telemetry.CountChargeHeld();
        return true;
    }

    /// <summary>
    /// The horse-charge arm of <see cref="NoteScoreHit"/> (#1719): a man struck or floored by a war machine's own animals enters that cart's wheel cooldown so the wheels behind them
    /// do not roll him again. Managed fields alone, with no engine call; a battle with no cart returns on one flag test.
    /// </summary>
    private static void NoteChargeHit(TroopRoleRuntime runtime, Agent victim, Agent mount)
    {
        if (!runtime.Wheels.HasCarts || CustomAttacksUtils.IsRegisteringSyntheticBlow)
            return;
        var driver = mount.RiderAgent;
        if (driver == null || victim.RiderAgent != null || victim.Character == null || runtime.ProfileOf(driver.Character).Traits.Wheels == null)
            return;
        runtime.Wheels.PostChargeHit(driver, victim);
    }
}
