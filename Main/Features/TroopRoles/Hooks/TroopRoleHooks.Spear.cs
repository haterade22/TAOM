using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace TAOM.Features.TroopRoles.Hooks;

/// <summary>
/// The three knock-back and rear seams of the two spear traits (#1652 slice 10), as the two damage models ask them: <c>DecideMountRearedByBlow</c> (a rear), <c>CanWeaponKnockback</c> (the engine's
/// permission to push a man back) and <c>GetKnockBackPenetration</c> (the share of the victim's health the push does not need). Each is the engine's own answer plus one call, so a gate that is shut, a
/// troop with no trait and a blow no trait covers all leave the engine's answer as it was. The engine asks all three from the blow it is creating, on whatever thread runs the collision (not
/// determined); nothing here locks, allocates or logs, and the only writes are interlocked counts. The reach seams read no native state at all: they run for every hit on a man on foot, so they test the
/// managed arguments first and read the profile cache only for a melee polearm thrust that hit with the tip. The rear seam runs for a melee blow on a mount only, reads the cheap tests first and the native
/// speeds, the frame and the facing after them, and rolls last.
/// </summary>
public static partial class TroopRoleHooks
{
    /// <summary>
    /// DecideMountRearedByBlow of both TAOM damage models, after the engine's own rule. The engine asks it from <c>Mission.CreateMeleeBlow</c> (Mission.cs:5638) only for a victim that is a mount
    /// (<c>victimAgent.IsMount</c>), so <paramref name="victim"/> is the horse and a rider is never the victim here; a blow on a rider asks dismount instead. True when a still foot spearman's
    /// polearm thrust hit the mount with the tip, the mount can rear (the engine's own <c>AgentFlag.CanRear</c>), it runs at him fast enough, the blow meets its front and the roll is under his chance.
    /// It reads no WideGrip, no weapon length and no damage threshold. Cost, for a melee blow on a mount by a polearm thrust with a tip hit: one profile read; then, for a holder only, the horse's flags (a pointer read),
    /// three native calls (the two velocities and the horse's rotation frame), two more pointer reads (its position and heading) and one random number.
    /// </summary>
    public static bool SetSpearRears(Agent? attacker, Agent? victim, in AttackCollisionData collision, WeaponComponentData? weapon, in Blow blow)
    {
        if (attacker == null || victim == null)
            return false;
        var set = SetSpearOf(attacker.Character, weapon, in blow, in collision);
        if (set == null || attacker.HasMount || !CanRear(victim.GetAgentFlags()))
            return false;
        var thrust = new TroopBlow(attackerSpeed: attacker.MovementVelocity.Length, melee: true, victimMounted: true, victimIsMount: true, victimRaceId: -1,
            weaponClassBit: 1UL << (int)weapon!.WeaponClass, thrust: true, victimSpeed: victim.MovementVelocity.y);
        var chance = SpearRules.RearChance(set, in thrust, tipHit: true, canRear: true);
        return chance > 0f && FacesTheSpear(victim, in blow) && RearRoll(chance, MBRandom.RandomFloat);
    }

    /// <summary>
    /// CanWeaponKnockback of both TAOM damage models, after the engine's own rule. The engine (MissionCombatMechanicsHelper.cs:67) asks it for a weapon blow on a man on foot that is not shrugged off, and
    /// allows a thrust only for a <c>WideGrip</c> weapon, on the head to the shoulders and from a weapon without <c>CanKnockDown</c> (SandboxAgentApplyDamageModel.cs:557-572). True also when the attacker's
    /// profile has a reach and the blow is a melee polearm thrust that hit with the tip, on the same spots. It does not copy the engine's refusal of a weapon with <c>CanKnockDown</c>: every spear carries that flag (run 20261129-120123), so the engine never pushes a man back with one, and a reach that copied the refusal never fired.
    /// </summary>
    public static bool ReachAllowsKnockback(Agent? attacker, WeaponComponentData? weapon, in Blow blow, in AttackCollisionData collision) =>
        ReachAllowsOf(attacker?.Character, weapon, in blow, in collision);

    /// <summary>
    /// GetKnockBackPenetration of both TAOM damage models: the engine's value, plus the reach's penetration for a melee polearm thrust that hit with the tip. The engine decides the push with
    /// <c>damage &gt;= victimMaxHealth x Max(0, resistance - penetration)</c> (MissionCombatMechanicsHelper.cs:344-348), so a penetration of 0.08 lowers the damage a push needs by 8 percent of
    /// the victim's health. The engine reads it only after <see cref="ReachAllowsKnockback"/> or its own rule said yes.
    /// </summary>
    public static float ReachPenetration(Agent? attacker, WeaponComponentData? weapon, in Blow blow, in AttackCollisionData collision, float penetration) =>
        ReachPenetrationOf(attacker?.Character, weapon, in blow, in collision, penetration);

    /// <summary>
    /// The reach penetration for this blow, or zero: zero for a missile, a swing, a thrust that missed with the tip and a weapon that is not a polearm, all read from the arguments, so the profile cache
    /// is read only for the thrusts that can count.
    /// </summary>
    internal static float ReachOf(TroopRoleRuntime runtime, BasicCharacterObject? character, WeaponComponentData weapon, in Blow blow, in AttackCollisionData collision)
    {
        var weaponClassBit = 1UL << (int)weapon.WeaponClass;
        var melee = !collision.IsMissile;
        var thrust = blow.StrikeType == StrikeType.Thrust;
        if (!melee || !thrust || !collision.ThrustTipHit || !SpearRules.IsPolearm(weaponClassBit))
            return 0f;
        return SpearRules.KnockbackPenetration(runtime.ProfileOf(character).Traits.Reach, melee, thrust, collision.ThrustTipHit, weaponClassBit);
    }

    internal static bool ReachAllowsOf(BasicCharacterObject? character, WeaponComponentData? weapon, in Blow blow, in AttackCollisionData collision)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || weapon == null || !SpearRules.IsKnockBackSpot((int)collision.VictimHitBodyPart))
            return false;
        return ReachOf(runtime, character, weapon, in blow, in collision) > 0f;
    }

    /// <summary>
    /// The engine's penetration plus the reach's, counted when the reach raised it. Every ask for a troop with a reach and a polearm is counted first, before the thrust and tip tests (one more profile read,
    /// for a polearm weapon only). A value that is not a number stays one and is never counted as a raise.
    /// </summary>
    internal static float ReachPenetrationOf(BasicCharacterObject? character, WeaponComponentData? weapon, in Blow blow, in AttackCollisionData collision, float penetration)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || weapon == null)
            return penetration;
        if (SpearRules.IsPolearm(1UL << (int)weapon.WeaponClass) && runtime.ProfileOf(character).Traits.Reach != null)
            runtime.Telemetry.CountReachAsk();
        var result = SpearRules.AddPenetration(penetration, ReachOf(runtime, character, weapon, in blow, in collision));
        if (result > penetration)
            runtime.Telemetry.CountReachKnockback();
        return result;
    }

    /// <summary>
    /// Counts a melee polearm thrust by a troop with a reach on a man on foot, from the facts the damage hook already holds (the caller has tested the reach). The tip is not tested: the count says whether a thrust the
    /// reach could act on happened. A call that struck no agent (a crush-through call, #1735, <see cref="Landed"/>) is not counted. Cost: a few property reads of the attack
    /// and collision structs (each read copies the collision struct: its getters are not readonly), the one the caller took of the weapon class, and an Interlocked add
    /// when it counts; no native call.
    /// </summary>
    internal static void NoteReachThrust(TroopRoleRuntime runtime, TroopTraits attacker, in AttackInformation attack, in AttackCollisionData collision, ulong weaponClassBit)
    {
        if (attacker.Reach != null && !collision.IsMissile && Landed(in collision)
            && collision.StrikeType == (int)StrikeType.Thrust && attack.IsVictimAgentHuman && !attack.IsVictimAgentMount
            && !attack.DoesVictimHaveMountAgent && SpearRules.IsPolearm(weaponClassBit))
            runtime.Telemetry.CountReachThrust();
    }

    /// <summary>
    /// The attacker's set spear when the blow could rear a mount: a melee polearm thrust that hit with the tip, by a character whose profile has a set spear with a rear chance above zero.
    /// Null for anything else, with the gate shut included. The managed arguments are read before the profile cache.
    /// </summary>
    internal static SetSpearTrait? SetSpearOf(BasicCharacterObject? character, WeaponComponentData? weapon, in Blow blow, in AttackCollisionData collision)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live || weapon == null || collision.IsMissile || !collision.ThrustTipHit || blow.StrikeType != StrikeType.Thrust
            || !SpearRules.IsPolearm(1UL << (int)weapon.WeaponClass))
            return null;
        var set = runtime.ProfileOf(character).Traits.SetSpear;
        return set != null && set.RearChance > 0f ? set : null;
    }

    /// <summary>The engine's own flag test for a mount that rears (<c>AgentFlag.CanRear</c>, MissionCombatMechanicsHelper.cs:101) on an agent that is a mount at all (<c>Mountable</c>, Agent.IsMount).</summary>
    internal static bool CanRear(AgentFlag flags) => (flags & (AgentFlag.Mountable | AgentFlag.CanRear)) == (AgentFlag.Mountable | AgentFlag.CanRear);

    /// <summary>The roll for a rear that every condition allowed, counted whether or not it reared. False while the gate is shut.</summary>
    internal static bool RearRoll(float chance, float roll)
    {
        var runtime = Runtime;
        if (runtime == null || !runtime.Live)
            return false;
        var rears = SpearRules.Rears(chance, roll);
        runtime.Telemetry.CountRearRoll(rears);
        return rears;
    }

    /// <summary>The engine's two facing conditions of a rear, read as it reads them (MissionCombatMechanicsHelper.cs:101): the blow against the horse's front and its position ahead of the horse. One native call (the rotation frame) and two pointer reads.</summary>
    private static bool FacesTheSpear(Agent mount, in Blow blow) =>
        SpearRules.FacesTheSpear(Vec3.DotProduct(blow.Direction, mount.Frame.rotation.f), Vec2.DotProduct(blow.GlobalPosition.AsVec2 - mount.Position.AsVec2, mount.GetMovementDirection()));
}
