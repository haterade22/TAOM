namespace TAOM.Features.CombatMechanics.Domain;

/// <summary>What the Troll Strikes damage rule reads of one hit on a body; built by CombatMechanicsHooks (ADR-007).</summary>
public readonly struct TrollStrikeDamageContext
{
    /// <summary>Both agents' own objects; an agent index is reused by the next spawn.</summary>
    public readonly object? AttackerIdentity;
    public readonly object? VictimIdentity;

    /// <summary>Monster.StringId of the attacker, or null with none.</summary>
    public readonly string? AttackerMonsterId;

    /// <summary>A uniform roll in [0, 1), taken at the boundary so the rule stays deterministic.</summary>
    public readonly float Roll;

    /// <summary>The engine's combat difficulty factor for this pair (AttackInformation.CombatDifficultyMultiplier), which the fixed damage would otherwise drop.</summary>
    public readonly float DifficultyMultiplier;

    /// <summary>Mission time in seconds.</summary>
    public readonly float Now;

    public TrollStrikeDamageContext(object? attackerIdentity, object? victimIdentity, string? attackerMonsterId, float roll, float difficultyMultiplier, float now)
    {
        AttackerIdentity = attackerIdentity;
        VictimIdentity = victimIdentity;
        AttackerMonsterId = attackerMonsterId;
        Roll = roll;
        DifficultyMultiplier = difficultyMultiplier;
        Now = now;
    }
}

/// <summary>A man a troll's blow throws: the mission side plays the fall (<see cref="Floored"/>) or the knock-back on him.</summary>
public readonly struct TrollThrowRequest
{
    public readonly object Attacker;
    public readonly object Victim;
    public readonly bool Floored;

    /// <summary>The weapon's travel across the ground at the hit; 0, 0 when unknown.</summary>
    public readonly float SwingX;
    public readonly float SwingY;

    public TrollThrowRequest(object attacker, object victim, bool floored, float swingX, float swingY)
    {
        Attacker = attacker;
        Victim = victim;
        Floored = floored;
        SwingX = swingX;
        SwingY = swingY;
    }
}

/// <summary>A blocker whose block a troll crushed and whom no blow has reached: the mission side registers the blow.</summary>
public readonly struct TrollFollowThrough
{
    public readonly object Attacker;
    public readonly object Victim;

    /// <summary>The crushed block was a shield block.</summary>
    public readonly bool Shield;

    public TrollFollowThrough(object attacker, object victim, bool shield)
    {
        Attacker = attacker;
        Victim = victim;
        Shield = shield;
    }
}
