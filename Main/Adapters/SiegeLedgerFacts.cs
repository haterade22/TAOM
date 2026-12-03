namespace TAOM.Adapters;

public enum SiegeFortKind
{
    Unknown,
    Town,
    Castle,
}

public enum SiegeBattleKind
{
    Other,
    Assault,
    Sally,
    Relief,
}

/// <summary>One siege moment as the war ledger writes it. Null means the engine gave nothing to read.</summary>
public sealed class SiegeLedgerFacts
{
    public string? FortId { get; set; }

    public SiegeFortKind Kind { get; set; }

    public string? Besieger { get; set; }

    public string? Holder { get; set; }

    public float? CampStrength { get; set; }

    public int? Defenders { get; set; }

    public int? GarrisonMen { get; set; }

    public int? GarrisonCap { get; set; }

    public float? Food { get; set; }

    public float? LengthDays { get; set; }

    public float? DaysStarving { get; set; }

    public SiegeBattleKind Battle { get; set; }

    /// <summary>True when the besieging side won the battle, false when the fort's side did, null with no winner.</summary>
    public bool? BesiegerWon { get; set; }

    /// <summary>The engine captures the fort after this battle (<c>FiefSiegeCaptureRules.SideThatCapturesOnVictory</c> won it).</summary>
    public bool CapturesFort { get; set; }
}
