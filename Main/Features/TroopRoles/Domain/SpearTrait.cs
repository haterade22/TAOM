using System;
using TaleWorlds.Core;

namespace TAOM.Features.TroopRoles.Domain;

/// <summary>The ranges and defaults of the two spear rows (#1652 slice 10). A chance and a penetration are shares of one; the percents and speeds are as the data names them.</summary>
public static class SpearLimits
{
    public const float MountedMin = 1f;

    public const float MountedMax = 300f;

    public const float ChanceMax = 1f;

    public const float SpeedMax = 20f;

    public const float PenetrationMax = 1f;

    public const float NonTipMax = 500f;

    /// <summary>He is still under half a metre a second, the speed under which the dynamic <c>still</c> key holds too.</summary>
    public const float DefaultMaxOwnSpeed = 0.5f;

    /// <summary>The target is charging at three metres a second or more, the speed at which a charge impact starts to count in the shipped rows.</summary>
    public const float DefaultMinClosingSpeed = 3f;
}

/// <summary>The attacker's set spear (#1652 slice 10), built once with the profile; immutable.</summary>
public sealed class SetSpearTrait
{
    public SetSpearTrait(float mountedPercent, float rearChance, float maxOwnSpeed, float minClosingSpeed)
    {
        MountedPercent = mountedPercent;
        RearChance = rearChance;
        MaxOwnSpeed = maxOwnSpeed;
        MinClosingSpeed = minClosingSpeed;
    }

    public float MountedPercent { get; }

    public float RearChance { get; }

    public float MaxOwnSpeed { get; }

    public float MinClosingSpeed { get; }
}

/// <summary>The attacker's reach (#1652 slice 10), built once with the profile; immutable.</summary>
public sealed class ReachTrait
{
    public ReachTrait(float knockbackPenetration, float nonTipPercent)
    {
        KnockbackPenetration = knockbackPenetration;
        NonTipPercent = nonTipPercent;
    }

    public float KnockbackPenetration { get; }

    public float NonTipPercent { get; }
}

/// <summary>
/// The pure decisions of the two spear traits (#1652 slice 10): plain numbers and flags in, a number or a verdict out, so any thread may call them. Every test of a float is
/// a positive requirement, so a speed, a chance, a roll or a dot product that is not a number never satisfies one.
/// </summary>
public static class SpearRules
{
    /// <summary>The engine's own limit on how squarely the blow must meet the horse: <c>Vec3.DotProduct(blow.Direction, victimAgent.Frame.rotation.f) &lt; -0.35f</c> (MissionCombatMechanicsHelper.cs:101).</summary>
    public const float FacingLimit = -0.35f;

    private static readonly ulong PolearmMask = Bit(WeaponClass.OneHandedPolearm) | Bit(WeaponClass.TwoHandedPolearm) | Bit(WeaponClass.LowGripPolearm);

    /// <summary>True for the one-handed, two-handed and low-grip polearm classes, as the bit <c>1 &lt;&lt; (int)WeaponClass</c>; false for no weapon and for any other class.</summary>
    public static bool IsPolearm(ulong weaponClassBit) => (weaponClassBit & PolearmMask) != 0UL;

    /// <summary>
    /// The factor a set spear puts on a blow's damage: one plus its percent when every condition holds, else one. It stands beside the bonus against riders by
    /// multiplication, never by addition.
    /// </summary>
    public static float DamageFactor(SetSpearTrait? set, in TroopBlow blow) =>
        set != null && set.MountedPercent > 0f && Holds(set, in blow) ? 1f + set.MountedPercent / 100f : 1f;

    /// <summary>
    /// The factor a reach puts on a polearm thrust the engine multiplied by its non-tip factor (0.15): one plus its percent, so 100 turns 0.15 into 0.30. One for any other blow. The engine's own
    /// factor is already in the damage this multiplies (it is applied to the blow's magnitude before armour, MissionCombatMechanicsHelper.cs:691-695), so this is a factor on the damage after armour, not on the magnitude.
    /// </summary>
    public static float NonTipFactor(ReachTrait? reach, in TroopBlow blow) =>
        reach != null && reach.NonTipPercent > 0f && blow.Melee && blow.Thrust && blow.NonTipThrust && IsPolearm(blow.WeaponClassBit) ? 1f + reach.NonTipPercent / 100f : 1f;

    /// <summary>
    /// The chance a set spear's thrust rears the mount it hit: the row's chance (at most one) when every condition of a set spear holds, the victim is the mount itself, the thrust hit with the
    /// tip and the mount can rear (the engine's own flag); zero otherwise. It reads no WideGrip, no weapon length and no damage threshold, which are the three tests it replaces.
    /// </summary>
    public static float RearChance(SetSpearTrait? set, in TroopBlow blow, bool tipHit, bool canRear) =>
        set != null && tipHit && canRear && blow.VictimIsMount && set.RearChance > 0f && Holds(set, in blow) ? Math.Min(1f, set.RearChance) : 0f;

    /// <summary>True when the roll is under the chance. A chance or a roll that is not a number, and a chance of zero or less, never rears.</summary>
    public static bool Rears(float chance, float roll) => chance > 0f && roll < chance;

    /// <summary>
    /// The engine's two geometric conditions of a rear, as the hook reads them: the blow runs against the horse's front (<paramref name="bladeDot"/> under <see cref="FacingLimit"/>) and its position is ahead of the
    /// horse along its heading (<paramref name="aheadDot"/> above zero). A thrust into a horse's flank or rump does not make it rear.
    /// </summary>
    public static bool FacesTheSpear(float bladeDot, float aheadDot) => bladeDot < FacingLimit && aheadDot > 0f;

    /// <summary>The knock-back penetration a reach adds to the engine's own: the trait's, for a melee polearm thrust that hit with the tip; zero for anything else.</summary>
    public static float KnockbackPenetration(ReachTrait? reach, bool melee, bool thrust, bool tipHit, ulong weaponClassBit) =>
        reach != null && reach.KnockbackPenetration > 0f && melee && thrust && tipHit && IsPolearm(weaponClassBit) ? reach.KnockbackPenetration : 0f;

    /// <summary>The engine's penetration plus the reach's. A reach that is zero or not a number leaves the engine's value as it is, and an engine value that is not a number stays one.</summary>
    public static float AddPenetration(float enginePenetration, float reachPenetration) => reachPenetration > 0f ? enginePenetration + reachPenetration : enginePenetration;

    /// <summary>The body parts the engine lets a weapon knock a man back from: head, neck, chest, abdomen and the two shoulders, <c>MBMath.IsBetween((int)VictimHitBodyPart, 0, 6)</c> (SandboxAgentApplyDamageModel.cs:559).</summary>
    public static bool IsKnockBackSpot(int bodyPart) => bodyPart >= 0 && bodyPart < 6;

    /// <summary>
    /// The conditions of a set spear apart from the mount's own: a melee polearm thrust by a man on foot who is still (at or under the row's own speed), at a rider or mount whose forward speed is at or
    /// over the row's closing speed.
    /// </summary>
    private static bool Holds(SetSpearTrait set, in TroopBlow blow) =>
        blow.Melee && blow.Thrust && IsPolearm(blow.WeaponClassBit) && !blow.AttackerMounted && blow.VictimMounted
        && blow.AttackerSpeed >= 0f && blow.AttackerSpeed <= set.MaxOwnSpeed && blow.VictimSpeed >= set.MinClosingSpeed;

    private static ulong Bit(WeaponClass weaponClass) => 1UL << (int)weaponClass;
}
