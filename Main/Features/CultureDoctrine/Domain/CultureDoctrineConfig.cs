using System.Collections.Generic;

namespace TAOM.Features.CultureDoctrine.Domain;

/// <summary>
/// Deserialization target for <c>culture_doctrine/culture_doctrines.json</c>. Deserialized with
/// <c>ObjectCreationHandling.Replace</c> so a JSON list or dictionary replaces the compiled value
/// instead of Json.NET's append-merge. Every row is validated by
/// <see cref="CultureDoctrineConfigProvider"/> before it becomes a <see cref="Doctrine"/>.
///
/// Keys of <see cref="Doctrines"/> are culture StringIds, and TAOM re-skins six vanilla cultures
/// without changing their ids: Rohirrim are <c>vlandia</c>, Dunlendings <c>empire</c>, Haradrim
/// <c>aserai</c>, Rhun <c>khuzait</c>, Dale <c>sturgia</c>, Khand <c>battania</c>. A doctrine
/// keyed on the LOTR name applies to nobody. The <c>default</c> key is the fallback for every
/// culture without a row.
/// </summary>
public class CultureDoctrineConfig
{
    public bool Enabled { get; set; } = true;

    /// <summary>Absent means <see cref="EngagementTunables.Default"/>.</summary>
    public EngagementConfig? Engagement { get; set; }

    /// <summary>Absent means <see cref="HorseStandTunables.Default"/>.</summary>
    public HorseStandConfig? HorseStand { get; set; }

    public Dictionary<string, DoctrineConfig> Doctrines { get; set; } = new Dictionary<string, DoctrineConfig>();
}

/// <summary>The distances of <see cref="EngagementTunables"/>, one block for every culture.</summary>
public class EngagementConfig
{
    public float CavalryMattersMetres { get; set; } = EngagementTunables.Default.CavalryMattersMetres;
    public float HighGroundMaxMetres { get; set; } = EngagementTunables.Default.HighGroundMaxMetres;
    public float HoldWhenEnemyWithinMetres { get; set; } = EngagementTunables.Default.HoldWhenEnemyWithinMetres;
}

/// <summary>The numbers of <see cref="HorseStandTunables"/>, one block for every culture.</summary>
public class HorseStandConfig
{
    public float EnemyCavalryShare { get; set; } = HorseStandTunables.Default.EnemyCavalryShare;
    public float OutnumberedRatio { get; set; } = HorseStandTunables.Default.OutnumberedRatio;
    public float PolearmFavor { get; set; } = HorseStandTunables.Default.PolearmFavor;
}

/// <summary>A culture's own <c>horseStand</c> block: its presence opts the culture in.</summary>
public class HorseStandCultureConfig
{
    /// <summary>The culture's cavalry get off their mounts to join the wall. Leave false for a
    /// culture whose riders sit on creatures or war rams.</summary>
    public bool Dismount { get; set; }
}

public class DoctrineConfig
{
    public List<TacticEntryConfig> Tactics { get; set; } = new List<TacticEntryConfig>();

    /// <summary>Absent means vanilla: everyone can rout, bravery 0.</summary>
    public MoraleConfig? Morale { get; set; }

    /// <summary>Absent means vanilla: every multiplier 1.</summary>
    public AggressionConfig? Aggression { get; set; }

    /// <summary>Troop StringId to formation class name (<c>Infantry</c>, <c>Ranged</c>,
    /// <c>Cavalry</c>, <c>HorseArcher</c>, <c>Skirmisher</c>, <c>HeavyInfantry</c>,
    /// <c>LightCavalry</c>, <c>HeavyCavalry</c>). Absent means the engine's own class.</summary>
    public Dictionary<string, string>? Formations { get; set; }

    /// <summary>Troop role function name to formation class name, read after <see cref="Formations"/>.
    /// Absent means no troop is routed by its function.</summary>
    public Dictionary<string, string>? RoleFormations { get; set; }

    /// <summary>Absent means this culture never stands against horse.</summary>
    public HorseStandCultureConfig? HorseStand { get; set; }
}

public class MoraleConfig
{
    /// <summary>The culture's soldiers never flee from a broken morale bar.</summary>
    public bool NeverRout { get; set; }

    /// <summary>Added to every soldier's initial morale, -30 to 30.</summary>
    public float Bravery { get; set; }

    /// <summary>A soldier of this tier or higher never routs, whatever <see cref="NeverRout"/> says of the
    /// ones below. A whole number from 0 to 10; absent means no floor. Read as a double so that a bad value
    /// (6.5, NaN) is rejected by the provider with a warning and does not fail the whole file.</summary>
    public double? NeverRoutFromTier { get; set; }

    /// <summary>Tier number as a string key, to a number from -30 to 30 added to <see cref="Bravery"/> for a soldier
    /// of that tier. The total stays in -30 to 30. A tier with no key adds 0.</summary>
    public Dictionary<string, float>? BraveryByTier { get; set; }
}

public class AggressionConfig
{
    /// <summary>Multipliers on the engine's AI decision values, 0.25 to 4 each.</summary>
    public float Attack { get; set; } = 1f;
    public float Shield { get; set; } = 1f;
    public float ShooterError { get; set; } = 1f;
    public float ChargeDistance { get; set; } = 1f;
}

public class TacticEntryConfig
{
    /// <summary>A <see cref="DoctrineTactic"/> name, case-insensitive, without the engine's
    /// <c>Tactic</c> prefix: <c>Charge</c>, <c>FrontalCavalryCharge</c>, <c>ShieldWall</c>.</summary>
    public string? Id { get; set; }

    /// <summary>Factor on the tactic's own weight, 0 to 5. 0 keeps the row but never picks it.</summary>
    public float Multiplier { get; set; } = 1f;

    /// <summary>Commander Tactics skill the side needs for this row, 0 to 300. Vanilla's own gates
    /// are 20 and 50.</summary>
    public int MinTactics { get; set; }

    /// <summary><c>any</c> (default), <c>attacker</c> or <c>defender</c>.</summary>
    public string? Side { get; set; }
}
