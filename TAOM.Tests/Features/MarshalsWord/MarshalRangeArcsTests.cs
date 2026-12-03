using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.MarshalsWord;
using TAOM.Features.MarshalsWord.Domain;
using TAOM.Tests.Features.SeatOfSeeing;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>The range arcs of the selected companies: which ones get an arc, where it lies, how often it is read and laid (docs/features/range-arc.md).</summary>
[TestClass]
public class MarshalRangeArcsTests
{
    private FakeMarshalOrders _orders = null!;
    private FakeMarshalScreen _screen = null!;
    private RecordingOutcomeLog _log = null!;
    private MarshalRangeArcs _arcs = null!;

    [TestInitialize]
    public void Setup()
    {
        _orders = new FakeMarshalOrders();
        _screen = new FakeMarshalScreen();
        _log = new RecordingOutcomeLog();
        _arcs = new MarshalRangeArcs(_orders, _screen, _log, "7");
    }

    private void Archers(int company = 1, float x = 0f, float range = 100f, int units = 10, int armed = 10, float facingX = 0f, float facingY = 1f)
    {
        _orders.Fronts[company] = new RangeFront(company, new RoutePoint(x, 0f, 0f), facingX, facingY);
        _orders.Censuses[company] = new RangeCensus(units, armed, 31.3f, range, range + 5f, range - 5f, range);
    }

    /// <summary>One mission tick's census read, then one screen tick's refresh at the same real time.</summary>
    private void Show(float now, IReadOnlyList<int> selected)
    {
        _arcs.ReadCensus(now, selected);
        _arcs.Refresh(now, selected);
    }

    private static float Distance(RoutePoint p, float cx = 0f) => (float)Math.Sqrt((p.X - cx) * (p.X - cx) + p.Y * p.Y);

    [TestMethod]
    public void Refresh_ASelectedRangedCompany_GetsADashedArcAtItsRange_InFront()
    {
        Archers();

        Show(1f, new[] { 1 });

        var dashes = _screen.ShownDashes.Last();
        Assert.IsTrue(dashes.Count > 20, "a 120 degree arc at 100 m is about 210 m of line, cut into 4 m periods");
        Assert.IsTrue(dashes.All(d => Math.Abs(Distance(d.From) - 100f) < 0.2f && Math.Abs(Distance(d.To) - 100f) < 0.2f), "every dash lies on the range");
        Assert.IsTrue(dashes.All(d => d.From.Y > 0f && d.To.Y > 0f), "and in front of the company, which faces +y");
    }

    [TestMethod]
    public void Refresh_ACompanyWithFewerThanHalfArmed_GetsNoArc()
    {
        Archers(units: 10, armed: 4);

        Show(1f, new[] { 1 });

        Assert.AreEqual(0, _screen.ShownDashes.Last().Count);
    }

    [TestMethod]
    public void Refresh_ARangeTooShort_GetsNoArc()
    {
        Archers(range: MissileRangeRules.MinRangeMetres - 1f);

        Show(1f, new[] { 1 });

        Assert.AreEqual(0, _screen.ShownDashes.Last().Count);
    }

    [TestMethod]
    public void Refresh_ACompanyThatCannotBeRead_GetsNoArc()
    {
        Show(1f, new[] { 1 });

        Assert.AreEqual(0, _screen.ShownDashes.Last().Count);
    }

    [TestMethod]
    public void Refresh_FromHighGround_StretchesTheArc()
    {
        Archers();
        _screen.Ground = (x, y, _) => x * x + y * y < 400f ? 10f : 0f;

        Show(1f, new[] { 1 });

        var expected = MissileRangeRules.HeightRange(100f, 10f);
        Assert.IsTrue(_screen.ShownDashes.Last().All(d => Math.Abs(Distance(d.From) - expected) < 0.2f), "the arc is laid through the screen's ground probe");
    }

    [TestMethod]
    public void Refresh_CountsTheSoldiers_OnlyEveryCensusPeriod()
    {
        Archers();

        Show(1f, new[] { 1 });
        Show(1.25f, new[] { 1 });
        Show(1f + MissileRangeRules.CensusSeconds - 0.01f, new[] { 1 });
        Assert.AreEqual(1, _orders.CensusReads.Count);

        Show(1f + MissileRangeRules.CensusSeconds, new[] { 1 });
        Assert.AreEqual(2, _orders.CensusReads.Count);
    }

    [TestMethod]
    public void Refresh_ACompanyStandingStill_IsNotLaidOrShownAgain()
    {
        Archers();
        Show(1f, new[] { 1 });
        var probes = _screen.GroundProbes;

        Show(2f, new[] { 1 });
        Show(3.5f, new[] { 1 });

        Assert.AreEqual(1, _screen.ShownDashes.Count);
        Assert.AreEqual(probes, _screen.GroundProbes, "no probe while nothing moved");
    }

    [TestMethod]
    public void Refresh_ACompanyThatMoved_IsLaidAgain_ButNotFasterThanTheLayPeriod()
    {
        Archers();
        Show(1f, new[] { 1 });

        Archers(x: 5f);
        Show(1f + MissileRangeRules.LaySeconds - 0.01f, new[] { 1 });
        Assert.AreEqual(1, _screen.ShownDashes.Count, "too soon");

        Show(1f + MissileRangeRules.LaySeconds, new[] { 1 });
        Assert.AreEqual(2, _screen.ShownDashes.Count);
        Assert.IsTrue(_screen.ShownDashes.Last().All(d => Math.Abs(Distance(d.From, 5f) - 100f) < 0.2f), "around the new centre");
    }

    [TestMethod]
    public void Refresh_ACompanyThatTurned_IsLaidAgain()
    {
        Archers();
        Show(1f, new[] { 1 });

        Archers(facingX: 1f, facingY: 0f);
        Show(2f, new[] { 1 });

        Assert.AreEqual(2, _screen.ShownDashes.Count);
        Assert.IsTrue(_screen.ShownDashes.Last().All(d => d.From.X > 0f), "the arc now faces +x");
    }

    [TestMethod]
    public void Refresh_ACompanyNoLongerSelected_LosesItsArc()
    {
        Archers(1);
        Archers(2, x: 500f);
        Show(1f, new[] { 1, 2 });
        var both = _screen.ShownDashes.Last().Count;

        Show(1.25f, new[] { 2 });

        var left = _screen.ShownDashes.Last();
        Assert.IsTrue(left.Count > 0 && left.Count < both);
        Assert.IsTrue(left.All(d => d.From.X > 300f), "only company 2's arc stays");
    }

    [TestMethod]
    public void Refresh_ManyCompanies_ShareTheDashBudget_EachWithItsWholeArc()
    {
        for (var company = 0; company < 8; company++)
            Archers(company, x: company * 10000f, range: 400f);

        Show(1f, Enumerable.Range(0, 8).ToArray());

        AssertWholeArcs(_screen.ShownDashes.Last(), 8, 400f);
    }

    [TestMethod]
    public void Refresh_NeverWalksTheSoldiers_ThatIsTheMissionTicksJob()
    {
        Archers();

        _arcs.Refresh(1f, new[] { 1 });
        _arcs.Refresh(5f, new[] { 1 });

        Assert.AreEqual(0, _orders.CensusReads.Count, "the screen tick may run while the agent tick changes the unit lists");
        Assert.AreEqual(0, _screen.ShownDashes.Last().Count, "no census yet, so no arc yet");
    }

    [TestMethod]
    public void ReadCensus_ReadsEachSelectedCompanyOnlyEveryCensusPeriod()
    {
        Archers();

        _arcs.ReadCensus(1f, new[] { 1 });
        _arcs.ReadCensus(1.5f, new[] { 1 });
        Assert.AreEqual(1, _orders.CensusReads.Count);

        _arcs.ReadCensus(1f + MissileRangeRules.CensusSeconds, new[] { 1 });
        Assert.AreEqual(2, _orders.CensusReads.Count);
    }

    [TestMethod]
    public void ReadCensus_AThrowingRead_IsSwallowed_TheCompanyShowsNoArc_AndTheOthersStillDo()
    {
        Archers(1);
        Archers(2, x: 500f);
        _orders.CensusThrows.Add(1);

        Show(1f, new[] { 1, 2 });

        Assert.IsTrue(_screen.ShownDashes.Last().Count > 0);
        Assert.IsTrue(_screen.ShownDashes.Last().All(d => d.From.X > 300f), "only company 2 has an arc");
        Assert.AreEqual(1, _log.Lines.Count(l => l.Result == "swallowed" && l.Id == "MarshalsWord.RangeCensus"), "the read is logged once, not thrown on");

        _orders.CensusThrows.Clear();
        Show(3.5f, new[] { 1, 2 });
        Assert.IsTrue(_screen.ShownDashes.Last().Any(d => d.From.X < 300f), "the feature was not switched off: the next census lays company 1's arc");

        _orders.CensusThrows.Add(1);
        Show(6f, new[] { 1, 2 });
        Assert.IsTrue(_screen.ShownDashes.Last().Count > 0);
        Assert.IsTrue(_screen.ShownDashes.Last().All(d => d.From.X > 300f), "a failed read takes away the arc that already showed");
    }

    [DataTestMethod]
    [DataRow(1, 500f)]
    [DataRow(2, 500f)]
    [DataRow(4, 500f)]
    [DataRow(8, 500f)]
    [DataRow(1, 882f)]
    [DataRow(2, 882f)]
    [DataRow(4, 882f)]
    [DataRow(8, 882f)]
    public void Refresh_EveryRangedCompany_GetsItsWholeArc_WithinItsShareOfTheBudget(int companies, float range)
    {
        for (var company = 0; company < companies; company++)
            Archers(company, x: company * 10000f, range: range);

        Show(1f, Enumerable.Range(0, companies).ToArray());

        AssertWholeArcs(_screen.ShownDashes.Last(), companies, range);
    }

    [TestMethod]
    public void Refresh_ManyLongArcs_LengthenTheDashAndTheGapToFitTheShare()
    {
        for (var company = 0; company < 8; company++)
            Archers(company, x: company * 10000f, range: 882f);

        Show(1f, Enumerable.Range(0, 8).ToArray());

        var dash = _screen.ShownDashes.Last().First();
        var length = Math.Sqrt((dash.To.X - dash.From.X) * (dash.To.X - dash.From.X) + (dash.To.Y - dash.From.Y) * (dash.To.Y - dash.From.Y));
        Assert.IsTrue(length > MissileRangeRules.DashMetres * 3f, "a plain split would keep the 2 m dash and cut the arc; the dash grows instead");
    }

    [DataTestMethod]
    [DataRow(2)]
    [DataRow(4)]
    [DataRow(8)]
    public void Refresh_AStretchedArc_SpendsNoDashOnARoundingResidue(int companies)
    {
        for (var company = 0; company < companies; company++)
            Archers(company, x: company * 10000f, range: 882f);

        Show(1f, Enumerable.Range(0, companies).ToArray());

        var shortest = _screen.ShownDashes.Last().Min(d => Math.Sqrt((d.To.X - d.From.X) * (d.To.X - d.From.X) + (d.To.Y - d.From.Y) * (d.To.Y - d.From.Y)));
        Assert.IsTrue(shortest > 0.0015d, "a dash of " + shortest + " m takes a place of the share and nobody sees it");
    }

    [TestMethod]
    public void Refresh_ACompanyJoiningTheShare_LaysTheOthersAgain_AndALeavingOneGivesItBack()
    {
        for (var company = 0; company < 4; company++)
            Archers(company, x: company * 10000f, range: 882f);
        Show(1f, new[] { 0, 1 });
        AssertWholeArcs(_screen.ShownDashes.Last(), 2, 882f);
        var twoCount = _screen.ShownDashes.Last().Count(d => d.From.X < 5000f);

        Show(1.25f, new[] { 0, 1, 2, 3 });
        AssertWholeArcs(_screen.ShownDashes.Last(), 4, 882f);
        var fourCount = _screen.ShownDashes.Last().Count(d => d.From.X < 5000f);

        Show(1.5f, new[] { 0, 1 });
        AssertWholeArcs(_screen.ShownDashes.Last(), 2, 882f);
        Assert.IsTrue(fourCount < twoCount, "four share the budget with fewer dashes each");
        Assert.AreEqual(twoCount, _screen.ShownDashes.Last().Count(d => d.From.X < 5000f), "the first two get their old share back");
    }

    private static void AssertWholeArcs(IReadOnlyList<RangeDash> shown, int companies, float range)
    {
        Assert.IsTrue(shown.Count <= MissileRangeRules.DashBudget);
        for (var company = 0; company < companies; company++)
        {
            var centre = company * 10000f;
            var own = shown.Where(d => Math.Abs(d.From.X - centre) < range * 1.2f).ToList();
            Assert.IsTrue(own.Count > 0, "company " + company + " has an arc");
            Assert.IsTrue(own.Count <= MissileRangeRules.DashBudget / companies, "company " + company + " stays within its share: " + own.Count);
            const double tolerance = 2.5d;
            var first = Math.Atan2(own.First().From.X - centre, own.First().From.Y) * 180d / Math.PI;
            var last = Math.Atan2(own.Last().To.X - centre, own.Last().To.Y) * 180d / Math.PI;
            Assert.IsTrue(first < -60d + tolerance, "company " + company + " arc starts at its edge: " + first);
            Assert.IsTrue(last > 60d - tolerance, "company " + company + " arc reaches its other edge, not cut: " + last);
        }
    }

    [TestMethod]
    public void Hide_HidesOnce_AndTheNextShowCountsAfresh()
    {
        Archers();
        Show(1f, new[] { 1 });

        _arcs.Hide();
        _arcs.Hide();
        Show(1.25f, new[] { 1 });

        CollectionAssert.AreEqual(new[] { "hide" }, _screen.DashCalls);
        Assert.AreEqual(2, _orders.CensusReads.Count, "a hidden arc is read again when it shows");
        Assert.AreEqual(2, _screen.ShownDashes.Count);
    }

    [TestMethod]
    public void TheFirstArc_WritesOnePassLine_WithTheEngineRanges()
    {
        Archers();

        Show(1f, new[] { 1 });
        Archers(x: 50f);
        Show(2f, new[] { 1 });

        Assert.AreEqual(1, _log.Lines.Count(l => l.Result == "pass" && l.Id == MarshalChecks.RangeArcId));
        var detail = _log.Lines.Single(l => l.Id == MarshalChecks.RangeArcId).Detail;
        StringAssert.StartsWith(detail, "mission=7 company=1 armed=10/10 speed=31.3 flat=100.0 arc_up10=");
        StringAssert.Contains(detail, " engine_up10=105.0 ");
        StringAssert.Contains(detail, " engine_down10=95.0 ");
        StringAssert.Contains(detail, " formation_max=100.0 dashes=");
    }
}
