using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.MountAndBlade;

namespace TAOM.Tests.Infrastructure;

/// <summary>
/// An <see cref="AttackCollisionData"/> carrying the members a damage-model test needs. Outside a collision only the engine's
/// 37-argument debug factory (<c>GetAttackCollisionDataForDebugPurpose</c>) builds one; writing just the members a test sets
/// keeps each test's intent visible. <c>ChargeVelocity</c> and <c>AffectorWeaponSlotOrMissileIndex</c> are get-only auto-properties and
/// <c>IsColliderAgent</c> and <c>IsAlternativeAttack</c> read the private <c>_isColliderAgent</c> and <c>_isAlternativeAttack</c> (v1.5.4 <c>AttackCollisionData.cs:20,82,108,138</c>; the latter the same shape),
/// so those fields are written through a boxed copy, and a renamed field fails here, loudly; <c>InflictedDamage</c> is a
/// public field. Reading the result runs engine getters, so a caller is <c>RequiresGame</c>.
/// </summary>
internal static class CollisionDataFixture
{
    public static AttackCollisionData With(float chargeVelocity = 0f, int inflictedDamage = 0, int weaponSlot = 0, bool isColliderAgent = false, bool isAlternativeAttack = false, float fallSpeed = 0f, bool isMissile = false, bool attackBlockedWithShield = false,
        int strikeType = 0, bool thrustTipHit = false, BoneBodyPartType bodyPart = BoneBodyPartType.Head, sbyte attackBoneIndex = 0, int damageType = 0,
        CombatCollisionResult collisionResult = CombatCollisionResult.None)
    {
        object boxed = default(AttackCollisionData);
        // v1.5.7 AttackCollisionData.cs:49, 106: CollisionResult reads _collisionResult.
        SetField(boxed, "_collisionResult", (int)collisionResult);
        // v1.5.7 AttackCollisionData.cs:38, 110, 116, 118: ThrustTipHit reads _thrustTipHit, the other three are get-only auto-properties.
        SetField(boxed, BackingField(nameof(AttackCollisionData.StrikeType)), strikeType);
        SetField(boxed, BackingField(nameof(AttackCollisionData.DamageType)), damageType);
        SetField(boxed, "_thrustTipHit", thrustTipHit);
        SetField(boxed, BackingField(nameof(AttackCollisionData.VictimHitBodyPart)), bodyPart);
        SetField(boxed, BackingField(nameof(AttackCollisionData.AttackBoneIndex)), attackBoneIndex);
        SetField(boxed, BackingField(nameof(AttackCollisionData.ChargeVelocity)), chargeVelocity);
        SetField(boxed, BackingField(nameof(AttackCollisionData.AffectorWeaponSlotOrMissileIndex)), weaponSlot);
        SetField(boxed, BackingField(nameof(AttackCollisionData.FallSpeed)), fallSpeed);
        SetField(boxed, "_isColliderAgent", isColliderAgent);
        SetField(boxed, "_isAlternativeAttack", isAlternativeAttack);
        // v1.5.7 AttackCollisionData.cs:11, 26: IsMissile and AttackBlockedWithShield read these.
        SetField(boxed, "_isMissile", isMissile);
        SetField(boxed, "_attackBlockedWithShield", attackBlockedWithShield);
        var data = (AttackCollisionData)boxed;
        data.InflictedDamage = inflictedDamage;
        return data;
    }

    private static string BackingField(string property) => $"<{property}>k__BackingField";

    private static void SetField(object boxed, string name, object value)
    {
        var field = typeof(AttackCollisionData).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field, $"AttackCollisionData has no field {name}; build this fixture another way");
        field!.SetValue(boxed, value);
    }
}
