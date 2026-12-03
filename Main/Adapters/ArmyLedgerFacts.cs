namespace TAOM.Adapters;

/// <summary>One army that broke up, as the war ledger writes it. Null means the engine gave nothing to read.</summary>
public sealed class ArmyLedgerFacts
{
    public string? Kingdom { get; set; }

    public string? Reason { get; set; }

    public int? Parties { get; set; }

    public float? Cohesion { get; set; }

    public float? LeaderClanInfluence { get; set; }

    public string? FortId { get; set; }

    public float? SiegeDays { get; set; }
}
