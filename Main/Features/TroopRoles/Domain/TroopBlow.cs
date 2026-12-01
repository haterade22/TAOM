namespace TAOM.Features.TroopRoles.Domain;

/// <summary>
/// One blow as the damage traits see it, read off the engine's attack information by TroopRoleHooks. Plain numbers
/// and flags: the service names no engine type. A weapon class is its bit, 1 &lt;&lt; (int)WeaponClass, and zero for a
/// bare hand; a race is the engine's race id, or -1 when the victim has none; a damage type is the engine's
/// <c>DamageTypes</c> number (cut 0, pierce 1, blunt 2), or -1 when the blow names none.
/// </summary>
public readonly struct TroopBlow
{
    public TroopBlow(float attackerSpeed, bool melee, bool victimMounted, bool victimIsMount, int victimRaceId, ulong weaponClassBit, bool thrust, int damageType = -1,
        bool attackerMounted = false, float victimSpeed = float.NaN, bool nonTipThrust = false, bool victimIsBeast = false)
    {
        VictimIsBeast = victimIsBeast;
        AttackerSpeed = attackerSpeed;
        Melee = melee;
        VictimMounted = victimMounted;
        VictimIsMount = victimIsMount;
        VictimRaceId = victimRaceId;
        WeaponClassBit = weaponClassBit;
        Thrust = thrust;
        DamageType = damageType;
        AttackerMounted = attackerMounted;
        VictimSpeed = victimSpeed;
        NonTipThrust = nonTipThrust;
    }

    /// <summary>The attacker's own speed in metres a second: a rider's forward speed, a man on foot's speed.</summary>
    public float AttackerSpeed { get; }

    /// <summary>Not a missile. A thrown weapon is a missile.</summary>
    public bool Melee { get; }

    /// <summary>The victim is a mount or has a mount.</summary>
    public bool VictimMounted { get; }

    public bool VictimIsMount { get; }

    public bool VictimIsBeast { get; }

    public int VictimRaceId { get; }

    public ulong WeaponClassBit { get; }

    /// <summary>A melee thrust.</summary>
    public bool Thrust { get; }

    /// <summary>The engine's damage type of the blow (<c>AttackCollisionData.DamageType</c>): 0 cut, 1 pierce, 2 blunt, -1 none.</summary>
    public int DamageType { get; }

    /// <summary>The attacker sits on a horse (#1652 slice 10): a set spear is a foot soldier's.</summary>
    public bool AttackerMounted { get; }

    /// <summary>
    /// The forward speed in metres a second of the agent hit, as the engine reads its velocity (<c>AttackInformation.VictimAgentMovementVelocity.y</c>): the rider's own
    /// field for a man on a horse, the horse's for a hit on the horse. Negative when it backs away, not a number when it was not read (#1652 slice 10).
    /// </summary>
    public float VictimSpeed { get; }

    /// <summary>The engine's own non-tip case (#1652 slice 10): a thrust that missed with the tip, hit with the weapon and was not blocked by a shield. The engine multiplies it by 0.15.</summary>
    public bool NonTipThrust { get; }
}
