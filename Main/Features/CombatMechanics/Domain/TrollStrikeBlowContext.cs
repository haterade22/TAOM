namespace TAOM.Features.CombatMechanics.Domain;

/// <summary>What the Troll Strikes knock-back, knockdown and dismount rules read of one blow; built by CombatMechanicsHooks (ADR-007).</summary>
public readonly struct TrollStrikeBlowContext
{
    /// <summary>Monster.StringId of each side, or null with none.</summary>
    public readonly string? AttackerMonsterId;
    public readonly string? VictimMonsterId;

    /// <summary>Null when the character is unavailable; race id 0 is a real race.</summary>
    public readonly int? VictimRaceId;

    public readonly bool IsMissile;
    public readonly bool IsHorseCharge;

    /// <summary>A bash or kick.</summary>
    public readonly bool IsAlternativeAttack;

    /// <summary>The blow carries the engine's ShrugOff flag, which Mission.CreateMeleeBlow sets before it asks for a knock-back.</summary>
    public readonly bool VictimShruggedOff;

    /// <summary>The blow carries the engine's CrushThrough flag: it landed through a block (Mission.cs:5604).</summary>
    public readonly bool IsCrushThrough;

    /// <summary>The victim would block with a shield, so with <see cref="IsCrushThrough"/> the crushed block was a shield block.</summary>
    public readonly bool VictimWieldsShield;

    /// <summary>The blow's damage after the damage model.</summary>
    public readonly int InflictedDamage;

    /// <summary>The victim keeps at least 1 health, the engine's own precondition for a dismount (MissionCombatMechanicsHelper.cs:31).</summary>
    public readonly bool VictimSurvives;

    /// <summary>Both agents' own objects, or null: with both, the service's own record says whose shield block the swing crushed.</summary>
    public readonly object? AttackerIdentity;
    public readonly object? VictimIdentity;

    /// <summary>The weapon's travel across the ground at the hit (Blow.SwingDirection), so a thrown man falls the way the swing went; 0, 0 when unknown.</summary>
    public readonly float SwingX;
    public readonly float SwingY;

    /// <summary>The collision ended on a raised shield (a block that held, or the frame a shield block was crushed): the damage is the shield's and no body was struck.</summary>
    public readonly bool StoppedByShield;

    public TrollStrikeBlowContext(
        string? attackerMonsterId,
        string? victimMonsterId,
        int? victimRaceId,
        bool isMissile,
        bool isHorseCharge,
        bool isAlternativeAttack,
        bool victimShruggedOff,
        bool isCrushThrough,
        bool victimWieldsShield,
        int inflictedDamage,
        bool victimSurvives,
        object? attackerIdentity = null,
        object? victimIdentity = null,
        float swingX = 0f,
        float swingY = 0f,
        bool stoppedByShield = false)
    {
        AttackerMonsterId = attackerMonsterId;
        VictimMonsterId = victimMonsterId;
        VictimRaceId = victimRaceId;
        IsMissile = isMissile;
        IsHorseCharge = isHorseCharge;
        IsAlternativeAttack = isAlternativeAttack;
        VictimShruggedOff = victimShruggedOff;
        IsCrushThrough = isCrushThrough;
        VictimWieldsShield = victimWieldsShield;
        InflictedDamage = inflictedDamage;
        VictimSurvives = victimSurvives;
        AttackerIdentity = attackerIdentity;
        VictimIdentity = victimIdentity;
        SwingX = swingX;
        SwingY = swingY;
        StoppedByShield = stoppedByShield;
    }
}
