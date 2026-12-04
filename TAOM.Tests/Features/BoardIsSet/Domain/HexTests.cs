using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Domain;

/// <summary>Hex coordinates: distance, neighbours for both row parities, direction to far hexes, turn count and axial round trip.</summary>
[TestClass]
public class HexTests
{
    [TestMethod]
    public void DistanceTo_SameHex_IsZero()
    {
        var hex = new Hex(4, 3);

        var distance = hex.DistanceTo(hex);

        Assert.AreEqual(0, distance);
    }

    [TestMethod]
    public void DistanceTo_AllSixNeighbours_IsOneForBothRowParities()
    {
        var origins = new[] { new Hex(4, 2), new Hex(4, 3) };

        foreach (var origin in origins)
        {
            for (var direction = 0; direction < Hex.Directions; direction++)
            {
                var neighbour = origin.Neighbour(direction);
                Assert.AreEqual(1, origin.DistanceTo(neighbour));
                Assert.IsTrue(origin.IsBeside(neighbour));
            }
        }
    }

    [TestMethod]
    public void DistanceTo_DistantHexes_IsSymmetricAndMatchesHexSteps()
    {
        var a = new Hex(1, 2);
        var b = new Hex(6, 5);
        var c = new Hex(9, 1);

        var ab = a.DistanceTo(b);
        var ba = b.DistanceTo(a);
        var ac = a.DistanceTo(c);
        var bc = b.DistanceTo(c);

        Assert.AreEqual(7, ab);
        Assert.AreEqual(ab, ba);
        Assert.IsTrue(ac <= ab + bc);
    }

    [TestMethod]
    public void Neighbour_EvenRow_MatchesAllSixDirections()
    {
        var origin = new Hex(4, 2);
        var expected = new[]
        {
            new Hex(5, 2),
            new Hex(4, 1),
            new Hex(3, 1),
            new Hex(3, 2),
            new Hex(3, 3),
            new Hex(4, 3),
        };

        for (var direction = 0; direction < Hex.Directions; direction++)
            Assert.AreEqual(expected[direction], origin.Neighbour(direction));
    }

    [TestMethod]
    public void Neighbour_OddRow_MatchesAllSixDirections()
    {
        var origin = new Hex(4, 3);
        var expected = new[]
        {
            new Hex(5, 3),
            new Hex(5, 2),
            new Hex(4, 2),
            new Hex(3, 3),
            new Hex(4, 4),
            new Hex(5, 4),
        };

        for (var direction = 0; direction < Hex.Directions; direction++)
            Assert.AreEqual(expected[direction], origin.Neighbour(direction));
    }

    [TestMethod]
    public void Neighbour_OutOfRangeDirection_WrapsAroundSix()
    {
        var origin = new Hex(4, 3);

        var minusOne = origin.Neighbour(-1);
        var plusSix = origin.Neighbour(6);
        var plusSeven = origin.Neighbour(7);

        Assert.AreEqual(origin.Neighbour(5), minusOne);
        Assert.AreEqual(origin.Neighbour(0), plusSix);
        Assert.AreEqual(origin.Neighbour(1), plusSeven);
    }

    [TestMethod]
    public void Neighbour_StepThenOppositeDirection_ReturnsToOrigin()
    {
        var origins = new[] { new Hex(4, 2), new Hex(4, 3) };

        foreach (var origin in origins)
        {
            for (var direction = 0; direction < Hex.Directions; direction++)
                Assert.AreEqual(origin, origin.Neighbour(direction).Neighbour(direction + 3));
        }
    }

    [TestMethod]
    public void DirectionTo_SameHex_ReturnsZero()
    {
        var hex = new Hex(5, 4);

        var direction = hex.DirectionTo(hex);

        Assert.AreEqual(0, direction);
    }

    [TestMethod]
    public void DirectionTo_FarHexAlongEachRay_ReturnsRayDirection()
    {
        var origin = new Hex(7, 4);

        for (var direction = 0; direction < Hex.Directions; direction++)
        {
            var far = origin;
            for (var step = 0; step < 5; step++)
                far = far.Neighbour(direction);

            Assert.AreEqual(direction, origin.DirectionTo(far));
        }
    }

    [TestMethod]
    public void DirectionTo_FarHexBetweenTwoRays_PicksCloserAndBreaksTieToLowerNumber()
    {
        var origin = new Hex(4, 0);
        var dueSouth = new Hex(4, 10);
        var slightlySouthEast = new Hex(5, 10);

        var tieDirection = origin.DirectionTo(dueSouth);
        var eastBiasedDirection = origin.DirectionTo(slightlySouthEast);

        Assert.AreEqual(4, tieDirection);
        Assert.AreEqual(5, eastBiasedDirection);
    }

    [TestMethod]
    public void Turn_SameAndOppositeDirections_ReturnsZeroAndThree()
    {
        for (var direction = 0; direction < Hex.Directions; direction++)
        {
            Assert.AreEqual(0, Hex.Turn(direction, direction));
            Assert.AreEqual(3, Hex.Turn(direction, direction + 3));
        }
    }

    [TestMethod]
    public void Turn_AcrossZeroBoundaryAndNegativeInputs_ReturnsShortestArc()
    {
        Assert.AreEqual(1, Hex.Turn(0, 5));
        Assert.AreEqual(1, Hex.Turn(5, 0));
        Assert.AreEqual(2, Hex.Turn(1, 5));
        Assert.AreEqual(1, Hex.Turn(-1, 0));
        Assert.AreEqual(2, Hex.Turn(0, 8));
    }

    [TestMethod]
    public void FromAxial_RoundTrip_PreservesEveryHexIncludingNegativeRows()
    {
        for (var row = -5; row <= 12; row++)
        {
            for (var column = -5; column <= 16; column++)
            {
                var hex = new Hex(column, row);

                var roundTripped = Hex.FromAxial(hex.Q, hex.Row);

                Assert.AreEqual(hex, roundTripped);
            }
        }
    }
}
