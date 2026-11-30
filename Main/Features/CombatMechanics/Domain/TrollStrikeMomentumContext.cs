namespace TAOM.Features.CombatMechanics.Domain;

/// <summary>What the Troll Strikes momentum rule reads of one CalculateRemainingMomentum call; built by CombatMechanicsHooks (ADR-007).</summary>
public readonly struct TrollStrikeMomentumContext
{
    /// <summary>The attacker's own object, the key of the per-swing chain; an agent index is reused by the next spawn.</summary>
    public readonly object? AttackerIdentity;

    /// <summary>Monster.StringId of the attacker, or null with none.</summary>
    public readonly string? AttackerMonsterId;

    /// <summary>The engine's crush-through call: the block was crushed and the blow on the body is still to come.</summary>
    public readonly bool IsCrushThrough;

    /// <summary>
    /// Crush-through call only: the defender blocks with a shield, by the engine's own pick, the off-hand item, else the
    /// main-hand one (MissionCombatMechanicsHelper.GetDefendCollisionResults, :240-246).
    /// </summary>
    public readonly bool DefendItemIsShield;

    public readonly bool IsColliderAgent;

    /// <summary>A bash or kick.</summary>
    public readonly bool IsAlternativeAttack;

    /// <summary>The hit stopped on a raised shield: a block that held.</summary>
    public readonly bool BlockedByShield;

    /// <summary>The blow's damage after the damage model; 0 on the crush-through call, which carries a default Blow (Mission.cs:5381).</summary>
    public readonly int InflictedDamage;

    /// <summary>The struck agent's own object, or null with none: who a crushed block belongs to, and whom a later blow reached.</summary>
    public readonly object? VictimIdentity;

    /// <summary>Mission time in seconds, for the crushed-block follow-through.</summary>
    public readonly float Now;

    public TrollStrikeMomentumContext(
        object? attackerIdentity,
        string? attackerMonsterId,
        bool isCrushThrough,
        bool defendItemIsShield,
        bool isColliderAgent,
        bool isAlternativeAttack,
        bool blockedByShield,
        int inflictedDamage,
        object? victimIdentity = null,
        float now = 0f)
    {
        AttackerIdentity = attackerIdentity;
        AttackerMonsterId = attackerMonsterId;
        IsCrushThrough = isCrushThrough;
        DefendItemIsShield = defendItemIsShield;
        IsColliderAgent = isColliderAgent;
        IsAlternativeAttack = isAlternativeAttack;
        BlockedByShield = blockedByShield;
        InflictedDamage = inflictedDamage;
        VictimIdentity = victimIdentity;
        Now = now;
    }
}
