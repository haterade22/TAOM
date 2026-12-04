namespace TAOM.Features.BoardIsSet.Muster;

/// <summary>Every number that turns a troop into a squad (docs/features/the-board-is-set/rules.md). The defaults are the shipped values; no file overrides them.</summary>
internal sealed record MusterRules
{
    public static readonly MusterRules Default = new();

    /// <summary>The points a side spends on its squads.</summary>
    public int Budget { get; init; } = 600;

    /// <summary>The most squads of one troop in an army.</summary>
    public int MaxOfOneTroop { get; init; } = 2;

    public int LevelsPerTier { get; init; } = 5;

    public int MaxTier { get; init; } = 10;

    public int FootFigures { get; init; } = 5;

    public int MountedFigures { get; init; } = 4;

    /// <summary>The attack dice of a giant that stands alone.</summary>
    public int GiantDice { get; init; } = 5;

    public int AttackBase { get; init; } = 3;

    public int DefenceBase { get; init; } = 12;

    public int MountedDefence { get; init; } = 0;

    public int ShieldDefence { get; init; } = 2;

    public int HpBase { get; init; } = 7;

    public int HpHeavy { get; init; } = 2;

    public int HpLight { get; init; } = -1;

    public int HpMounted { get; init; } = 6;

    /// <summary>How many times a man's hit points a giant has.</summary>
    public int GiantHpFactor { get; init; } = 6;

    public int ArmourSumPerPoint { get; init; } = 25;

    public int MaxArmour { get; init; } = 8;

    public int NerveBase { get; init; } = 8;

    public int MoveLight { get; init; } = 4;

    public int MoveMedium { get; init; } = 3;

    public int MoveHeavy { get; init; } = 3;

    public int MoveGiant { get; init; } = 3;

    public int MoveMountedLight { get; init; } = 7;

    public int MoveMountedMedium { get; init; } = 6;

    public int MoveMountedHeavy { get; init; } = 5;

    public int BowRange { get; init; } = 7;

    public int CrossbowRange { get; init; } = 7;

    public int ThrownRange { get; init; } = 3;

    /// <summary>How many seconds of the real-time battle are one round.</summary>
    public int SecondsPerRound { get; init; } = 3;

    /// <summary>The squad's hit points a round for a bleed of 1 a second.</summary>
    public int BleedPerStep { get; init; } = 3;

    public int PoisonPerStep { get; init; } = 2;

    /// <summary>The percent of armour that is one armour point of sunder.</summary>
    public int SunderPerPoint { get; init; } = 5;

    /// <summary>The percent of speed that is one hex of slow.</summary>
    public int SlowPerHex { get; init; } = 15;
}
