namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>Every number of the match rules (docs/features/the-board-is-set/rules.md). The defaults are the shipped values; no file overrides them.</summary>
internal sealed record BoardRules
{
    public static readonly BoardRules Default = new();

    public int BoardWidth { get; init; } = 16;

    public int BoardHeight { get; init; } = 9;

    /// <summary>The end columns a side deploys in.</summary>
    public int DeployColumns { get; init; } = 2;

    public int SquadsPerSide { get; init; } = 6;

    public int RoundLimit { get; init; } = 10;

    public int Actions { get; init; } = 3;

    /// <summary>The percent of a full move the side that begins may walk in its very first turn: the price of the first turn.</summary>
    public int FirstTurnMovePercent { get; init; } = 50;

    /// <summary>The first round whose end gives points for the stones a side holds.</summary>
    public int FirstScoringRound { get; init; } = 3;

    /// <summary>The points that end the match.</summary>
    public int PointsToWin { get; init; } = 10;

    /// <summary>At the end of a round, an army that is worth this percent of its start or less gives up the field, unless the other is as badly off.</summary>
    public int ArmyBreakPercent { get; init; } = 20;

    public int GuardDefence { get; init; } = 3;

    /// <summary>Attack from outside the three directions the target looks at.</summary>
    public int FlankAttack { get; init; } = 3;

    /// <summary>Defence of the battle line beside a friendly foot squad.</summary>
    public int LineDefence { get; init; } = 1;

    /// <summary>The distance up to which a missile flies true; each hex farther takes one from the attack.</summary>
    public int TrueAimRange { get; init; } = 2;

    /// <summary>Attack a squad loses while its nerve is at half or less.</summary>
    public int ShakenAttack { get; init; } = 2;

    /// <summary>A melee blow that misses by less than this is parried; a wider one misses.</summary>
    public int ParryMargin { get; init; } = 6;

    /// <summary>How far from where its turn began a squad must stand to charge.</summary>
    public int ChargeHexes { get; init; } = 3;

    /// <summary>The percent of damage one point of armour takes.</summary>
    public int ArmourPercent { get; init; } = 5;

    public int ArmourPercentMax { get; init; } = 50;

    /// <summary>The dice a squad's shields stop from a shield breaker before they are gone.</summary>
    public int ShieldBreakWear { get; init; } = 5;

    /// <summary>The nerve a squad loses for each of its own that falls.</summary>
    public int FigureNerveLoss { get; init; } = 1;

    public int FallNerveRadius { get; init; } = 2;

    /// <summary>The nerve a squad loses when a friendly squad near it falls or runs.</summary>
    public int FallNerveLoss { get; init; } = 2;

    /// <summary>The nerve a squad gets back when it destroys an enemy squad.</summary>
    public int VictoryNerve { get; init; } = 2;

    public int RallyNerve { get; init; } = 1;

    /// <summary>Suppress and demoralize never take a squad's nerve under this: fear alone empties no field.</summary>
    public int NerveFloorOfFear { get; init; } = 2;

    /// <summary>Calls a side gets at the start of its turn.</summary>
    public int CallsPerTurn { get; init; } = 2;

    /// <summary>Attack lost on a watch strike by a squad without set spears.</summary>
    public int WatchAttack { get; init; } = 2;

    /// <summary>Wounding dice needed across a volley's strikes to pin the target.</summary>
    public int VolleyHits { get; init; } = 2;

    /// <summary>Nerve a volley takes from a pinned squad, never under the fear floor.</summary>
    public int VolleyNerve { get; init; } = 2;

    /// <summary>Most steps a skirmish retreat move may take.</summary>
    public int SkirmishSteps { get; init; } = 3;
}
