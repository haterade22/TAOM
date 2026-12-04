using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;
using TAOM.Tests.Features.BoardIsSet.Domain;

namespace TAOM.Tests.Features.BoardIsSet.Play;

/// <summary>Soldier placement within a four-metre hex for single, foot, mounted and larger squads.</summary>
[TestClass]
public class SquadSlotsTests
{
    private const float HexWidth = 4f;
    private const float Inradius = HexWidth / 2f;

    [TestMethod]
    public void Of_SingleSoldierSquad_StandsAtHexCentreInsideHex()
    {
        var footSingle = BoardTestData.Stats() with { Figures = 1, Mounted = false };
        var giantSingle = BoardTestData.Stats() with { Figures = 1, Mounted = false, Beast = true, DicePerFigure = 5 };

        foreach (var stats in new[] { footSingle, giantSingle })
        {
            var slot = SquadSlots.Of(stats, 0);
            Assert.AreEqual(0f, slot.Forward, 1e-4f);
            Assert.AreEqual(0f, slot.Right, 1e-4f);
            AssertAllDistinctAndInsideHex(stats);
        }
    }

    [TestMethod]
    public void Of_FootSquad_GivesDistinctPlacesInsideFourMetreHex()
    {
        for (var figures = 2; figures <= 5; figures++)
        {
            var stats = BoardTestData.Stats() with { Figures = figures, Mounted = false };
            AssertAllDistinctAndInsideHex(stats);
        }
    }

    [TestMethod]
    public void Of_MountedSquad_GivesDistinctPlacesInsideFourMetreHex()
    {
        for (var figures = 2; figures <= 4; figures++)
        {
            var stats = BoardTestData.Stats() with { Figures = figures, Mounted = true };
            AssertAllDistinctAndInsideHex(stats);
        }
    }

    [TestMethod]
    public void Of_LargerFootSquads_GiveDistinctPlacesInsideFourMetreHex()
    {
        foreach (var figures in new[] { 6, 7, 9, 12 })
        {
            var stats = BoardTestData.Stats() with { Figures = figures, Mounted = false };
            AssertAllDistinctAndInsideHex(stats);
        }
    }

    private static void AssertAllDistinctAndInsideHex(PieceStats stats)
    {
        var geometry = new BoardGeometry(16, 9, new GroundPoint(0f, 0f), 0.4f, HexWidth);
        var hex = new Hex(7, 4);
        var slots = new List<(float Forward, float Right)>(stats.Figures);

        for (var i = 0; i < stats.Figures; i++)
        {
            var slot = SquadSlots.Of(stats, i);
            var radius = (float)Math.Sqrt(slot.Forward * slot.Forward + slot.Right * slot.Right);
            Assert.IsTrue(radius < Inradius, $"Figure {i} of {stats.Figures} (mounted={stats.Mounted}) reached radius {radius:F3}m.");

            for (var facing = 0; facing < Hex.Directions; facing++)
            {
                var point = geometry.Beside(hex, facing, slot.Forward, slot.Right);
                Assert.AreEqual(hex, geometry.HexAt(point), $"Figure {i} left its hex at facing {facing}.");
            }

            foreach (var earlier in slots)
            {
                var df = slot.Forward - earlier.Forward;
                var dr = slot.Right - earlier.Right;
                Assert.IsTrue(df * df + dr * dr > 0.01f, $"Two figures of {stats.Figures} (mounted={stats.Mounted}) share place {slot}.");
            }

            slots.Add(slot);
        }
    }
}
