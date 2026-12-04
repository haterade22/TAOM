using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Play;

/// <summary>What the forecast says about the ground: the points of both hexes, and a charge that the ground stops.</summary>
[TestClass]
public class BoardForecastTests
{
    private static readonly Hex Start = new(3, 4);
    private static readonly Hex From = new(7, 4);

    [TestMethod]
    public void Of_OnGroundThatHelps_NamesThePointsOfBothHexes()
    {
        var forecast = Charge(HexKind.Grass, HexKind.Grass, Effects(new GroundEffect { MeleeAttack = 4, MeleeDefence = -4 }));

        Assert.AreEqual((4, -4), (forecast.OwnGround, forecast.TheirGround));
        Assert.IsTrue(forecast.Terms.Charged);
        Assert.IsFalse(forecast.ChargeStopped);
    }

    [TestMethod]
    public void Of_AChargeIntoGroundThatStopsIt_SaysSoAndCountsTheAnswer()
    {
        var forecast = Charge(HexKind.Open, HexKind.Grass, Effects(new GroundEffect { StopsCharge = true }));

        Assert.IsFalse(forecast.Terms.Charged);
        Assert.IsTrue(forecast.ChargeStopped);
        Assert.IsNotNull(forecast.Answer);
    }

    /// <summary>The watched run looks for a stopped charge with the test alone, and must find what the forecast would say.</summary>
    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ChargeStops_SaysWhatTheForecastSays(bool stops)
    {
        var match = ChargeMatch(HexKind.Open, HexKind.Grass, Effects(stops ? new GroundEffect { StopsCharge = true } : new GroundEffect { MeleeAttack = 4 }));

        var alone = BoardForecast.ChargeStops(match, match.Find(1)!, match.Find(2)!, From);

        Assert.AreEqual(stops, alone);
        Assert.AreEqual(BoardForecast.Of(match, match.Find(1)!, match.Find(2)!, From, 1).ChargeStopped, alone);
    }

    private static BoardForecast Charge(HexKind under, HexKind target, GroundEffect[] ground)
    {
        var match = ChargeMatch(under, target, ground);
        return BoardForecast.Of(match, match.Find(1)!, match.Find(2)!, From, 1);
    }

    private static BoardMatch ChargeMatch(HexKind under, HexKind target, GroundEffect[] ground)
    {
        var rider = BoardTestData.Stats() with { ChargePercent = 30, Move = 6, Mounted = true, Ground = ground };
        return BoardTestData.Match(new[]
        {
            BoardTestData.Piece(1, BoardSide.West, Start, rider),
            BoardTestData.Piece(2, BoardSide.East, new Hex(8, 4), BoardTestData.Stats() with { Ground = ground }),
        }, new BoardGrid(16, 9, new Dictionary<Hex, HexKind> { [From] = under, [new Hex(8, 4)] = target }));
    }

    private static GroundEffect[] Effects(GroundEffect grass) =>
        new[] { GroundEffect.None, GroundEffect.None, GroundEffect.None, grass, GroundEffect.None, GroundEffect.None, GroundEffect.None };
}
