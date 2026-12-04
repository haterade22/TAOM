using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Tests.Features.BoardIsSet.Play;

/// <summary>Hex-to-ground geometry: neighbour spacing, direction angles, hit testing, board centre and local offsets.</summary>
[TestClass]
public class BoardGeometryTests
{
    private static readonly float[] SampleAxes = { 0f, (float)(Math.PI / 6.0), 1.15f, -(float)(Math.PI * 0.75) };

    [TestMethod]
    public void CentreOf_EveryDirectionAndRowParityAcrossAxes_NeighboursLieOneHexWidthApart()
    {
        const float hexWidth = 4f;
        var origin = new GroundPoint(120f, -45f);
        var samples = new[] { new Hex(5, 4), new Hex(5, 5) };

        foreach (var axis in SampleAxes)
        {
            var geometry = new BoardGeometry(16, 9, origin, axis, hexWidth);
            foreach (var hex in samples)
                for (var direction = 0; direction < Hex.Directions; direction++)
                {
                    var from = geometry.CentreOf(hex);
                    var to = geometry.CentreOf(hex.Neighbour(direction));
                    var distance = (float)Math.Sqrt(from.DistanceSquaredTo(to));

                    Assert.AreEqual(hexWidth, distance, 1e-3f, $"axis={axis} hex={hex} dir={direction}");
                }
        }
    }

    [TestMethod]
    public void AngleOf_EveryDirectionAndRowParityAcrossAxes_PointsAtNeighbour()
    {
        const float hexWidth = 4f;
        var origin = new GroundPoint(-30f, 75f);
        var samples = new[] { new Hex(6, 4), new Hex(6, 5) };

        foreach (var axis in SampleAxes)
        {
            var geometry = new BoardGeometry(16, 9, origin, axis, hexWidth);
            foreach (var hex in samples)
                for (var direction = 0; direction < Hex.Directions; direction++)
                {
                    var from = geometry.CentreOf(hex);
                    var to = geometry.CentreOf(hex.Neighbour(direction));
                    var angle = geometry.AngleOf(direction);
                    var expectedX = from.X + (float)Math.Cos(angle) * hexWidth;
                    var expectedY = from.Y + (float)Math.Sin(angle) * hexWidth;

                    Assert.AreEqual(expectedX, to.X, 1e-3f, $"X mismatch for axis={axis} hex={hex} dir={direction}");
                    Assert.AreEqual(expectedY, to.Y, 1e-3f, $"Y mismatch for axis={axis} hex={hex} dir={direction}");
                }
        }
    }

    [TestMethod]
    public void HexAt_CentreOfEveryHexOnBoard_ReturnsSameHexAcrossAxes()
    {
        var origin = new GroundPoint(40f, 15f);

        foreach (var axis in SampleAxes)
        {
            var geometry = new BoardGeometry(16, 9, origin, axis, 4f);
            for (var row = 0; row < geometry.Height; row++)
                for (var column = 0; column < geometry.Width; column++)
                {
                    var hex = new Hex(column, row);
                    Assert.AreEqual(hex, geometry.HexAt(geometry.CentreOf(hex)), $"axis={axis} hex={hex}");
                }
        }
    }

    [TestMethod]
    public void HexAt_PointsNearEveryCornerOfHex_ReturnsSameHex()
    {
        var geometry = new BoardGeometry(16, 9, new GroundPoint(10f, -20f), 0.7f, 4f);
        var samples = new[]
        {
            new Hex(0, 0),
            new Hex(15, 0),
            new Hex(0, 8),
            new Hex(15, 8),
            new Hex(7, 4),
            new Hex(7, 5),
        };

        foreach (var hex in samples)
            for (var corner = 0; corner < Hex.Directions; corner++)
            {
                var nearCorner = geometry.CornerOf(hex, corner, 0.92f);
                Assert.AreEqual(hex, geometry.HexAt(nearCorner), $"hex={hex} corner={corner}");
            }
    }

    [TestMethod]
    public void HexAt_PointsOffBoard_ReturnsNull()
    {
        foreach (var axis in SampleAxes)
        {
            var geometry = new BoardGeometry(16, 9, new GroundPoint(25f, 35f), axis, 4f);
            var offHexes = new[]
            {
                new Hex(-1, 0),
                new Hex(16, 0),
                new Hex(5, -1),
                new Hex(5, 9),
                new Hex(-1, 5),
                new Hex(16, 5),
            };

            foreach (var off in offHexes)
                Assert.IsNull(geometry.HexAt(geometry.CentreOf(off)), $"axis={axis} off={off}");
        }
    }

    [TestMethod]
    public void Centre_RotatedAndOffsetBoard_IsMiddleOfBoard()
    {
        var centre = new GroundPoint(85f, -60f);
        foreach (var axis in SampleAxes)
        {
            var geometry = new BoardGeometry(16, 9, centre, axis, 4f);
            var cos = (float)Math.Cos(axis);
            var sin = (float)Math.Sin(axis);
            var minAlong = float.MaxValue;
            var maxAlong = float.MinValue;
            var minAcross = float.MaxValue;
            var maxAcross = float.MinValue;

            for (var row = 0; row < geometry.Height; row++)
                for (var column = 0; column < geometry.Width; column++)
                {
                    var p = geometry.CentreOf(new Hex(column, row));
                    var along = (p.X - centre.X) * cos + (p.Y - centre.Y) * sin;
                    var across = -(p.X - centre.X) * sin + (p.Y - centre.Y) * cos;
                    minAlong = Math.Min(minAlong, along);
                    maxAlong = Math.Max(maxAlong, along);
                    minAcross = Math.Min(minAcross, across);
                    maxAcross = Math.Max(maxAcross, across);
                }

            Assert.AreEqual(0f, (minAlong + maxAlong) / 2f, 1e-3f, $"Along midpoint failed for axis={axis}");
            Assert.AreEqual(0f, (minAcross + maxAcross) / 2f, 1e-3f, $"Across midpoint failed for axis={axis}");
            Assert.IsNotNull(geometry.HexAt(centre));
        }
    }

    [TestMethod]
    public void Beside_ForwardAndRightOffsets_FollowFacingAndRightHandSide()
    {
        const float hexWidth = 4f;
        var hex = new Hex(7, 4);

        foreach (var axis in SampleAxes)
        {
            var geometry = new BoardGeometry(16, 9, new GroundPoint(12f, 18f), axis, hexWidth);
            var centre = geometry.CentreOf(hex);

            for (var facing = 0; facing < Hex.Directions; facing++)
            {
                var forwardPoint = geometry.Beside(hex, facing, hexWidth, 0f);
                var neighbour = geometry.CentreOf(hex.Neighbour(facing));
                Assert.AreEqual(neighbour.X, forwardPoint.X, 1e-3f);
                Assert.AreEqual(neighbour.Y, forwardPoint.Y, 1e-3f);

                var rightPoint = geometry.Beside(hex, facing, 0f, 1f);
                var fx = (forwardPoint.X - centre.X) / hexWidth;
                var fy = (forwardPoint.Y - centre.Y) / hexWidth;
                var rx = rightPoint.X - centre.X;
                var ry = rightPoint.Y - centre.Y;

                Assert.AreEqual(1f, (float)Math.Sqrt(rx * rx + ry * ry), 1e-3f);
                Assert.AreEqual(0f, fx * rx + fy * ry, 1e-3f);
                Assert.AreEqual(-1f, fx * ry - fy * rx, 1e-3f);

                var combined = geometry.Beside(hex, facing, 1.5f, -0.75f);
                Assert.AreEqual(centre.X + fx * 1.5f - rx * 0.75f, combined.X, 1e-3f);
                Assert.AreEqual(centre.Y + fy * 1.5f - ry * 0.75f, combined.Y, 1e-3f);
            }
        }
    }

    [TestMethod]
    public void SideAt_APointTowardsEachNeighbour_IsThatSideAndTheMiddleIsNone()
    {
        foreach (var axis in new[] { 0f, 1.1f, -2.4f })
        {
            var board = new BoardGeometry(16, 9, new GroundPoint(30f, -12f), axis, 4f);
            foreach (var hex in new[] { new Hex(5, 4), new Hex(6, 3), new Hex(0, 0) })
            {
                var centre = board.CentreOf(hex);
                for (var side = 0; side < Hex.Directions; side++)
                {
                    var beside = board.CentreOf(hex.Neighbour(side));
                    var near = new GroundPoint(centre.X + (beside.X - centre.X) * 0.4f, centre.Y + (beside.Y - centre.Y) * 0.4f);
                    Assert.AreEqual(side, board.SideAt(hex, near), $"axis {axis}, {hex}, side {side}");
                }

                Assert.IsNull(board.SideAt(hex, new GroundPoint(centre.X + 0.3f, centre.Y - 0.2f)));
            }
        }
    }
}
