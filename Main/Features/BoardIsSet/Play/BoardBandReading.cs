using System;
using System.Collections.Generic;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Play;

/// <summary>One side's numbers for the top band: points, projected end-of-round gain, win check and remaining army worth.</summary>
internal sealed record BoardBandSideReading(int Points, int Gain, bool Wins, int WorthPercent, bool NearBreak);

/// <summary>
/// Pure snapshot of everything the top band computes from the match and its rules. Worth percent uses integer ceiling so
/// showing <see cref="ArmyBreakPercent"/> or less matches <see cref="BoardMatch"/>'s break test exactly.
/// </summary>
internal sealed record BoardBandReading(
    int Round,
    int RoundLimit,
    int FirstScoringRound,
    int PointsToWin,
    int ArmyBreakPercent,
    bool Scoring,
    bool FinalRound,
    BoardBandSideReading West,
    BoardBandSideReading East,
    IReadOnlyList<StoneHold> Stones)
{
    internal const int NearBreakMargin = 10;

    /// <summary>True in the last two rounds, when the clock rule text lights up.</summary>
    public bool IsLate => Round >= RoundLimit - 1;

    /// <summary>
    /// The band as the field has shown it: worth and stone holds read <paramref name="shown"/>, so a wound, a fall, a walk or a shove reaches the band when the
    /// field shows it, as on the plates and the cards, and not when the rules settle the order.
    /// </summary>
    public static BoardBandReading Of(BoardMatch match, BoardShown shown)
    {
        Func<Piece, bool> onBoard = shown.IsOnBoard;
        Func<Piece, int> hpOf = shown.HpOf;
        Func<Piece, Hex> hexOf = shown.HexOf;
        var stones = new StoneHold[match.Stones.Count];
        for (var i = 0; i < match.Stones.Count; i++)
            stones[i] = match.HoldOf(match.Stones[i], onBoard, hexOf);

        return From(
            match.Rules,
            match.Round,
            match.PointsOf(BoardSide.West),
            match.PointsOf(BoardSide.East),
            match.Worth(BoardSide.West, onBoard, hpOf),
            match.Worth(BoardSide.East, onBoard, hpOf),
            match.StartWorthOf(BoardSide.West),
            match.StartWorthOf(BoardSide.East),
            stones,
            match.IsOver);
    }

    public static BoardBandReading From(
        BoardRules rules,
        int round,
        int westPoints,
        int eastPoints,
        int westWorth,
        int eastWorth,
        int westStart,
        int eastStart,
        IReadOnlyList<StoneHold> stones,
        bool over = false)
    {
        var scoring = round >= rules.FirstScoringRound;
        var projecting = scoring && !over;
        var finalRound = round >= rules.RoundLimit;
        var westHeld = 0;
        var eastHeld = 0;
        for (var i = 0; i < stones.Count; i++)
        {
            if (stones[i] == StoneHold.West)
                westHeld++;
            else if (stones[i] == StoneHold.East)
                eastHeld++;
        }

        var westGain = projecting ? westHeld : 0;
        var eastGain = projecting ? eastHeld : 0;
        var westEnd = westPoints + westGain;
        var eastEnd = eastPoints + eastGain;
        var westWins = projecting && westEnd >= rules.PointsToWin && westEnd > eastEnd;
        var eastWins = projecting && eastEnd >= rules.PointsToWin && eastEnd > westEnd;

        return new BoardBandReading(
            round,
            rules.RoundLimit,
            rules.FirstScoringRound,
            rules.PointsToWin,
            rules.ArmyBreakPercent,
            scoring,
            finalRound,
            new BoardBandSideReading(westPoints, westGain, westWins, WorthPercent(westWorth, westStart), IsNearBreak(westWorth, westStart, rules.ArmyBreakPercent)),
            new BoardBandSideReading(eastPoints, eastGain, eastWins, WorthPercent(eastWorth, eastStart), IsNearBreak(eastWorth, eastStart, rules.ArmyBreakPercent)),
            stones);
    }

    private static int WorthPercent(int worth, int start) =>
        start <= 0 || worth <= 0 ? 0 : Math.Min(100, (int)(((long)worth * 100L + start - 1) / start));

    private static bool IsNearBreak(int worth, int start, int breakPercent) =>
        (long)worth * 100L <= (long)start * (breakPercent + NearBreakMargin);
}
