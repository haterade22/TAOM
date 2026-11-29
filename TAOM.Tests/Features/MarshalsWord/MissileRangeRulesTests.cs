using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>The pure rules of the range arc: which company has one, how far it reaches over the ground, and how its dashes are laid (docs/features/range-arc.md).</summary>
[TestClass]
public class MissileRangeRulesTests
{
    private static readonly Func<float, float, float, float> Flat = (_, _, _) => 0f;

    private static RangeFront FacingNorth(float z = 0f) => new(1, new RoutePoint(0f, 0f, z), 0f, 1f);

    private static float Distance(RoutePoint p) => (float)Math.Sqrt(p.X * p.X + p.Y * p.Y);

    // ---- Which company has an arc ----

    [TestMethod]
    public void IsRangedCompany_HalfOrMoreArmed_IsRanged()
    {
        Assert.IsTrue(MissileRangeRules.IsRangedCompany(units: 10, armed: 5));
        Assert.IsTrue(MissileRangeRules.IsRangedCompany(units: 10, armed: 10));
    }

    [TestMethod]
    public void IsRangedCompany_FewerThanHalfOrNoneArmed_IsNot()
    {
        Assert.IsFalse(MissileRangeRules.IsRangedCompany(units: 10, armed: 4));
        Assert.IsFalse(MissileRangeRules.IsRangedCompany(units: 0, armed: 0));
        Assert.IsFalse(MissileRangeRules.IsRangedCompany(units: 3, armed: 0));
    }

    // ---- The range with height ----

    [TestMethod]
    public void HeightRange_LevelGround_IsTheFlatRange()
    {
        Assert.AreEqual(120f, MissileRangeRules.HeightRange(120f, 0f), 1e-3f);
    }

    [TestMethod]
    public void HeightRange_IsTheVacuumArcFromAHeight()
    {
        // v = 30 m/s, g = 9.806: R0 = v^2/g; from 10 m up the 45 degree bound is (v/g) * sqrt(v^2 + 2 g h).
        const double v = 30d;
        const double g = 9.806d;
        var flat = (float)(v * v / g);
        var expected = (float)(v / g * Math.Sqrt(v * v + 2d * g * 10d));

        Assert.AreEqual(expected, MissileRangeRules.HeightRange(flat, 10f), 1e-2f);
    }

    [TestMethod]
    public void HeightRange_FromHighGround_IsLonger_AndUphill_IsShorter()
    {
        Assert.IsTrue(MissileRangeRules.HeightRange(100f, 10f) > 100f);
        Assert.IsTrue(MissileRangeRules.HeightRange(100f, -10f) < 100f);
    }

    [TestMethod]
    public void HeightRange_ATargetTooHighToReach_IsZero()
    {
        Assert.AreEqual(0f, MissileRangeRules.HeightRange(100f, -60f));
    }

    [TestMethod]
    public void HeightRange_NoFlatRangeOrANumberThatIsNot_IsZero()
    {
        Assert.AreEqual(0f, MissileRangeRules.HeightRange(0f, 10f));
        Assert.AreEqual(0f, MissileRangeRules.HeightRange(float.NaN, 0f));
        Assert.AreEqual(0f, MissileRangeRules.HeightRange(100f, float.NaN));
        Assert.AreEqual(0f, MissileRangeRules.HeightRange(float.PositiveInfinity, 0f));
    }

    // ---- The front arc ----

    [TestMethod]
    public void FrontArc_OnLevelGround_LiesAtTheFlatRange()
    {
        var arc = MissileRangeRules.FrontArc(FacingNorth(), 100f, Flat);

        Assert.AreEqual(MissileRangeRules.ArcPoints, arc.Count);
        Assert.IsTrue(arc.All(p => Math.Abs(Distance(p) - 100f) < 1e-2f));
    }

    [TestMethod]
    public void FrontArc_Spans120DegreesCentredOnTheFacing()
    {
        var arc = MissileRangeRules.FrontArc(FacingNorth(), 100f, Flat);

        var first = Math.Atan2(arc[0].X, arc[0].Y) * 180d / Math.PI;
        var last = Math.Atan2(arc[arc.Count - 1].X, arc[arc.Count - 1].Y) * 180d / Math.PI;
        var middle = arc[arc.Count / 2];
        Assert.AreEqual(120d, Math.Abs(first - last), 1e-2d, "the arc spans 120 degrees");
        Assert.AreEqual(60d, Math.Abs(first), 1e-2d, "and is centred on the facing");
        Assert.AreEqual(0f, middle.X, 1e-3f, "the middle point lies straight ahead");
        Assert.AreEqual(100f, middle.Y, 1e-3f);
    }

    [TestMethod]
    public void FrontArc_FollowsTheFacingItIsGiven()
    {
        var east = new RangeFront(1, new RoutePoint(10f, 20f, 0f), 2f, 0f);

        var middle = MissileRangeRules.FrontArc(east, 50f, Flat)[MissileRangeRules.ArcPoints / 2];

        Assert.AreEqual(60f, middle.X, 1e-3f, "an unnormalized facing east puts the middle 50 m east of the centre");
        Assert.AreEqual(20f, middle.Y, 1e-3f);
    }

    [TestMethod]
    public void FrontArc_DownASlope_StretchesToWhereTheArcMeetsTheGround()
    {
        // Ground falls 0.1 m per metre north: the arc meets it where d^2 = R0^2 + 2 (0.1 d) R0, d = R0 (0.1 + sqrt(1.01)).
        Func<float, float, float, float> downhill = (_, y, _) => -0.1f * y;

        var middle = MissileRangeRules.FrontArc(FacingNorth(), 100f, downhill)[MissileRangeRules.ArcPoints / 2];

        var expected = 100d * (0.1d + Math.Sqrt(1.01d));
        Assert.AreEqual(expected, middle.Y, 0.5d);
        Assert.AreEqual(-0.1f * middle.Y, middle.Z, 0.1f, "the point lies on the ground");
    }

    [TestMethod]
    public void FrontArc_UpASlope_Shrinks()
    {
        Func<float, float, float, float> uphill = (_, y, _) => 0.1f * y;

        var middle = MissileRangeRules.FrontArc(FacingNorth(), 100f, uphill)[MissileRangeRules.ArcPoints / 2];

        var expected = 100d * (-0.1d + Math.Sqrt(1.01d));
        Assert.AreEqual(expected, middle.Y, 0.5d);
    }

    [TestMethod]
    public void FrontArc_ShootersHeight_IsTheGroundUnderTheCentre()
    {
        // The company stands on a 10 m plateau and the plain around it is at 0: the arc reaches as from 10 m up.
        Func<float, float, float, float> plateau = (x, y, _) => x * x + y * y < 400f ? 10f : 0f;

        var middle = MissileRangeRules.FrontArc(FacingNorth(z: 3f), 100f, plateau)[MissileRangeRules.ArcPoints / 2];

        Assert.AreEqual(MissileRangeRules.HeightRange(100f, 10f), middle.Y, 1e-2f);
    }

    [TestMethod]
    public void FrontArc_AStretchItCannotReach_BreaksTheArc()
    {
        // A cliff 80 m high east of x = 0: the eastern half cannot be reached.
        Func<float, float, float, float> cliff = (x, _, _) => x > 1f ? 80f : 0f;

        var arc = MissileRangeRules.FrontArc(FacingNorth(), 100f, cliff);

        Assert.IsTrue(arc.Where(p => !p.IsFinite).Any(), "an unreachable point is a break");
        Assert.IsTrue(arc.Where(p => p.IsFinite).All(p => p.X <= 1f + 1e-3f), "only the western half is drawn");
    }

    [TestMethod]
    public void FrontArc_NoFacingNoRangeOrABadCentre_IsEmpty()
    {
        Assert.AreEqual(0, MissileRangeRules.FrontArc(new RangeFront(1, new RoutePoint(0f, 0f, 0f), 0f, 0f), 100f, Flat).Count);
        Assert.AreEqual(0, MissileRangeRules.FrontArc(FacingNorth(), 0f, Flat).Count);
        Assert.AreEqual(0, MissileRangeRules.FrontArc(FacingNorth(), MissileRangeRules.MinRangeMetres - 0.1f, Flat).Count);
        Assert.AreEqual(0, MissileRangeRules.FrontArc(RangeFront.None(1), 100f, Flat).Count);
    }

    [TestMethod]
    public void FrontArc_AProbeThatIsNotANumber_ReadsAsTheCentresHeight()
    {
        Func<float, float, float, float> broken = (x, y, z) => x * x + y * y < 1f ? 0f : float.NaN;

        var arc = MissileRangeRules.FrontArc(FacingNorth(), 100f, broken);

        Assert.IsTrue(arc.All(p => p.IsFinite && Math.Abs(Distance(p) - 100f) < 1e-2f));
    }

    // ---- The dashes ----

    [TestMethod]
    public void Dashes_ALine_IsCutIntoDashesAndGapsOfTheSetLengths()
    {
        var line = new[] { new RoutePoint(0f, 0f, 0f), new RoutePoint(20f, 0f, 0f) };
        var dashes = new List<RangeDash>();

        MissileRangeRules.Dashes(line, Flat, 100, dashes);

        var period = MissileRangeRules.DashMetres + MissileRangeRules.GapMetres;
        Assert.AreEqual((int)Math.Ceiling(20f / period), dashes.Count);
        for (var i = 0; i < dashes.Count; i++)
        {
            Assert.AreEqual(i * period, dashes[i].From.X, 1e-3f);
            Assert.AreEqual(Math.Min(20f, i * period + MissileRangeRules.DashMetres), dashes[i].To.X, 1e-3f);
        }
    }

    [TestMethod]
    public void Dashes_EachEnd_LiesOnTheProbedGround()
    {
        var line = new[] { new RoutePoint(0f, 0f, 0f), new RoutePoint(20f, 0f, 0f) };
        var dashes = new List<RangeDash>();
        Func<float, float, float, float> ground = (x, _, _) => x * 0.5f;

        MissileRangeRules.Dashes(line, ground, 100, dashes);

        Assert.IsTrue(dashes.All(d => Math.Abs(d.From.Z - d.From.X * 0.5f) < 1e-4f && Math.Abs(d.To.Z - d.To.X * 0.5f) < 1e-4f));
    }

    [TestMethod]
    public void Dashes_KeepTheirRhythmAcrossACorner()
    {
        var corner = new[] { new RoutePoint(0f, 0f, 0f), new RoutePoint(3f, 0f, 0f), new RoutePoint(3f, 10f, 0f) };
        var dashes = new List<RangeDash>();

        MissileRangeRules.Dashes(corner, Flat, 100, dashes);

        var drawn = dashes.Sum(d => (float)Math.Sqrt((d.To.X - d.From.X) * (d.To.X - d.From.X) + (d.To.Y - d.From.Y) * (d.To.Y - d.From.Y)));
        Assert.AreEqual(MissileRangeRules.DashMetres * 3f + 1f, drawn, 1e-3f, "13 m of line: dashes at 0, 4, 8 and 12 m, the last cut to 1 m");
    }

    [TestMethod]
    public void Dashes_ABreak_DrawsNothingAcrossIt()
    {
        var broken = new[] { new RoutePoint(0f, 0f, 0f), new RoutePoint(10f, 0f, 0f), new RoutePoint(float.NaN, float.NaN, float.NaN), new RoutePoint(50f, 0f, 0f), new RoutePoint(60f, 0f, 0f) };
        var dashes = new List<RangeDash>();

        MissileRangeRules.Dashes(broken, Flat, 100, dashes);

        Assert.IsFalse(dashes.Any(d => d.To.X > 10f + 1e-3f && d.From.X < 50f - 1e-3f), "no dash spans the break");
        Assert.IsTrue(dashes.Any(d => Math.Abs(d.From.X - 50f) < 1e-3f), "the rhythm starts again after it");
    }

    [TestMethod]
    public void Dashes_StopAtTheBudget()
    {
        var line = new[] { new RoutePoint(0f, 0f, 0f), new RoutePoint(1000f, 0f, 0f) };
        var dashes = new List<RangeDash> { default, default };

        var added = MissileRangeRules.Dashes(line, Flat, 10, dashes);

        Assert.AreEqual(8, added);
        Assert.AreEqual(10, dashes.Count);
    }

    // ---- When an arc is laid again ----

    [TestMethod]
    public void NeedsNewArc_SmallChanges_KeepTheOldArc()
    {
        var before = new ArcKey(0f, 0f, 0f, 100f);

        Assert.IsFalse(MissileRangeRules.NeedsNewArc(before, new ArcKey(0.5f, 0.5f, 0.01f, 100.2f)));
    }

    [TestMethod]
    public void NeedsNewArc_AMoveATurnOrANewRange_LaysItAgain()
    {
        var before = new ArcKey(0f, 0f, 0f, 100f);

        Assert.IsTrue(MissileRangeRules.NeedsNewArc(before, new ArcKey(MissileRangeRules.MoveMetres + 0.1f, 0f, 0f, 100f)));
        Assert.IsTrue(MissileRangeRules.NeedsNewArc(before, new ArcKey(0f, 0f, MissileRangeRules.TurnRadians + 0.01f, 100f)));
        Assert.IsTrue(MissileRangeRules.NeedsNewArc(before, new ArcKey(0f, 0f, 0f, 100f + MissileRangeRules.RangeMetres + 0.1f)));
    }

    [TestMethod]
    public void NeedsNewArc_ATurnAcrossTheHalfTurn_IsMeasuredTheShortWay()
    {
        var before = new ArcKey(0f, 0f, (float)Math.PI - 0.01f, 100f);

        Assert.IsFalse(MissileRangeRules.NeedsNewArc(before, new ArcKey(0f, 0f, -(float)Math.PI + 0.01f, 100f)));
    }

    [TestMethod]
    public void TheColour_IsTaomGold()
    {
        Assert.AreEqual(0xFFD6B266u, MissileRangeRules.GoldColor);
    }
}
