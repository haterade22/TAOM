using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.MapTour;

namespace TAOM.Tests.Features.MapTour;

[TestClass]
public class MapTourMachineTests
{
    private const double FrameSeconds = 0.01;

    private FakeMapTourHost _host = null!;

    [TestInitialize]
    public void Init() => _host = new FakeMapTourHost();

    private static MapTourPlan Plan(int stops = 1, params float[] heights) =>
        new(Enumerable.Range(1, stops).Select(i => new MapTourStop("s" + i, 100f * i, 200f)).ToArray(),
            heights.Length == 0 ? new[] { 15f } : heights, 1.0, 0.5);

    private void Frames(MapTourMachine tour, int count, double seconds = FrameSeconds)
    {
        for (var i = 0; i < count && tour.EndReason == null; i++)
        {
            _host.Frame();
            tour.Tick(seconds);
        }
    }

    private MapTourMachine RunToEnd(MapTourPlan plan)
    {
        var tour = new MapTourMachine(plan, _host);
        Frames(tour, 200_000);
        return tour;
    }

    private void FramesUntil(MapTourMachine tour, Func<bool> reached)
    {
        for (var i = 0; i < 100_000 && !reached(); i++)
            Frames(tour, 1);
        Assert.IsTrue(reached(), "the tour never came there");
    }

    private List<string> Halves() => _host.Lines.Where(l => l.StartsWith("[MapTour] stop=", StringComparison.Ordinal)).ToList();

    private string Cost() => _host.Lines.Single(l => l.StartsWith("[MapTour] cost ", StringComparison.Ordinal));

    private static string Token(string line, string key) => Regex.Match(line, @"(?<=\s" + key + @"=)\S+").Value;

    private string[] LastCalls(int count) => _host.Calls.Skip(_host.Calls.Count - count).ToArray();

    [TestMethod]
    public void Tick_OneStop_RunsTheStepsInOrder()
    {
        var tour = RunToEnd(Plan());

        Assert.AreEqual("done", tour.EndReason);
        CollectionAssert.AreEqual(
            new[] { "hold time", "jump 100 200", "zoom 15", "hold camera", "hide", "show", "show", "release camera", "release time" },
            _host.Calls);
        Assert.IsFalse(_host.Hidden);
    }

    [TestMethod]
    public void Tick_StopsAndHeights_AreVisitedInThePlansOrder()
    {
        RunToEnd(Plan(2, 15f, 120f));

        CollectionAssert.AreEqual(
            new[] { "jump 100 200", "zoom 15", "jump 100 200", "zoom 120", "jump 200 200", "zoom 15", "jump 200 200", "zoom 120" },
            _host.Calls.Where(c => c.StartsWith("jump", StringComparison.Ordinal) || c.StartsWith("zoom", StringComparison.Ordinal)).ToArray());
        Assert.AreEqual(8, Halves().Count);
    }

    [TestMethod]
    public void Tick_TheFirstHalf_AlternatesFromStopToStopAtEachHeight()
    {
        RunToEnd(Plan(3, 15f, 120f));

        var first = Halves().Where((_, i) => i % 2 == 0).Select(l => Token(l, "models")).ToArray();

        CollectionAssert.AreEqual(new[] { "shown", "hidden", "hidden", "shown", "shown", "hidden" }, first);
    }

    [TestMethod]
    public void Tick_EachPair_HasOneShownAndOneHiddenHalf()
    {
        RunToEnd(Plan(2, 15f, 120f));

        foreach (var pair in Halves().GroupBy(l => Token(l, "stop") + " " + Token(l, "height")))
            CollectionAssert.AreEquivalent(new[] { "shown", "hidden" }, pair.Select(l => Token(l, "models")).ToArray());
    }

    [TestMethod]
    public void Tick_TheZoomWaitsForTheFrameAfterTheJump()
    {
        var tour = new MapTourMachine(Plan(), _host);

        Frames(tour, 1);
        Assert.AreEqual("jump 100 200", _host.Calls.Last());

        Frames(tour, 1);
        Assert.AreEqual("zoom 15", _host.Calls.Last());
    }

    [TestMethod]
    public void Tick_TheJumpComesLate_ZoomsOnlyWhenTheCameraIsThere()
    {
        _host.JumpReads = 5;
        var tour = new MapTourMachine(Plan(), _host);

        Frames(tour, 6);
        Assert.AreEqual("jump 100 200", _host.Calls.Last());

        Frames(tour, 1);
        Assert.AreEqual("zoom 15", _host.Calls.Last());
    }

    [TestMethod]
    public void Tick_TheJumpNeverComes_Ends()
    {
        _host.JumpReads = int.MaxValue;

        Assert.AreEqual("camera_not_still", RunToEnd(Plan()).EndReason);
        Assert.IsFalse(_host.Calls.Contains("zoom 15"));
    }

    [TestMethod]
    public void Tick_TheGroundRaisesTheCamera_LogsItAndMeasures()
    {
        _host.TiltRaise = 20f;

        var tour = RunToEnd(Plan());

        Assert.AreEqual("done", tour.EndReason);
        Assert.AreEqual("[MapTour] raised stop=s1 height=15.0 tilt=46.5 expected=26.5", _host.Lines.Single(l => l.Contains(" raised ")));
        CollectionAssert.AreEqual(new[] { "46.5", "46.5" }, Halves().Select(l => Token(l, "tilt")).ToArray());
    }

    [TestMethod]
    public void Tick_TheCameraHasItsOwnTilt_LogsNoRaise()
    {
        RunToEnd(Plan(2, 15f, 120f));

        Assert.IsFalse(_host.Lines.Any(l => l.Contains(" raised ")));
        CollectionAssert.AreEqual(new[] { "26.5", "26.5", "71.6", "71.6" }, Halves().Take(4).Select(l => Token(l, "tilt")).ToArray());
    }

    [TestMethod]
    public void Tick_TheModelsAreShownWhileTheCameraMoves()
    {
        _host.CameraTicks = 50;
        var tour = new MapTourMachine(Plan(3), _host);

        for (var moves = 1; moves <= 3; moves++)
        {
            FramesUntil(tour, () => _host.Calls.Count(c => c.StartsWith("jump", StringComparison.Ordinal)) == moves);
            Assert.IsFalse(_host.Hidden, "stop " + moves);
        }
    }

    [TestMethod]
    public void Tick_AHalf_IsMeasuredInTheStateItNames()
    {
        RunToEnd(Plan(2));

        Assert.AreEqual(4, Halves().Count);
        foreach (var line in Halves())
            Assert.AreEqual(Token(line, "models") == "hidden" ? "3.000" : "4.000", Token(line, "main_cpu_ms"), line);
    }

    [TestMethod]
    public void Tick_AHalfLine_HoldsTheNumbersOfItsWindow()
    {
        RunToEnd(Plan());

        var line = Halves()[0];
        StringAssert.StartsWith(line, "[MapTour] stop=s1 x=100.0 y=200.0 height=15.0 tilt=26.5 models=shown frames=");
        Assert.AreEqual("10.000", Token(line, "mean_ms"));
        Assert.AreEqual("10.000", Token(line, "p50_ms"));
        Assert.AreEqual("10.000", Token(line, "p95_ms"));
        Assert.AreEqual("10.000", Token(line, "p99_ms"));
        Assert.AreEqual("10.000", Token(line, "max_ms"));
        Assert.AreEqual("0", Token(line, "over_33"));
        Assert.AreEqual("6.000", Token(line, "second_cpu_ms"));
        Assert.AreEqual("1.000", Token(line, "third_cpu_ms"));
        Assert.AreEqual("11.000", Token(line, "process_cpu_ms"));
        Assert.AreEqual("12", Token(line, "settlements"));
        Assert.IsTrue(int.Parse(Token(line, "frames"), CultureInfo.InvariantCulture) is >= 98 and <= 100, line);
    }

    [TestMethod]
    public void Tick_OnACommaDecimalCulture_WritesDots()
    {
        var before = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            RunToEnd(Plan());
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }

        Assert.IsFalse(_host.Lines.Any(l => l.Contains(",")), string.Join("\n", _host.Lines));
    }

    [TestMethod]
    public void Tick_TheFrameThatReadTheClocks_IsNotAFrameOfTheWindow()
    {
        var tour = new MapTourMachine(Plan(), _host);
        FramesUntil(tour, () => tour.Measuring);

        Frames(tour, 1, 0.4);
        FramesUntil(tour, () => Halves().Count == 1);

        Assert.AreEqual("10.000", Token(Halves()[0], "max_ms"));
    }

    [TestMethod]
    public void Tick_OneFrameLongerThanTheWindow_StillMeasuresAFrame()
    {
        var tour = new MapTourMachine(Plan(), _host);
        FramesUntil(tour, () => tour.Measuring);

        Frames(tour, 1, 5.0);
        Frames(tour, 1);

        Assert.AreEqual("1", Token(Halves()[0], "frames"));
    }

    [TestMethod]
    public void End_WritesTheCostOfEachPairAndThenTheEndLine()
    {
        RunToEnd(Plan(2));

        Assert.AreEqual("[MapTour] start stops=2 heights=1 seconds=1", _host.Lines[0]);
        var costs = _host.Lines.Where(l => l.StartsWith("[MapTour] cost ", StringComparison.Ordinal)).ToArray();
        Assert.AreEqual(2, costs.Length);
        Assert.AreEqual("[MapTour] cost stop=s1 height=15.0 mean_ms=+0.000 main_cpu_ms=+1.000 second_cpu_ms=+1.500", costs[0]);
        Assert.AreEqual("[MapTour] cost stop=s2 height=15.0 mean_ms=+0.000 main_cpu_ms=+1.000 second_cpu_ms=+1.500", costs[1]);
        Assert.AreEqual("[MapTour] end reason=done", _host.Lines.Last());
    }

    [TestMethod]
    public void End_ModelsThatSaveTime_GiveANegativeCost()
    {
        _host.HiddenMainMs = 4.25;

        RunToEnd(Plan());

        Assert.AreEqual("-0.250", Token(Cost(), "main_cpu_ms"));
    }

    [TestMethod]
    public void End_WhenTheThreadsChangeRank_ComparesTheSameThread()
    {
        _host.HiddenRenderMs = 0.5;

        RunToEnd(Plan());

        Assert.AreEqual("+5.500", Token(Cost(), "second_cpu_ms"));
    }

    [TestMethod]
    public void End_WhileTheModelsAreHidden_BringsThemBack()
    {
        var tour = new MapTourMachine(Plan(), _host);
        FramesUntil(tour, () => _host.Hidden);

        tour.End(MapTourMachine.Cancelled);

        Assert.IsFalse(_host.Hidden);
        CollectionAssert.AreEqual(new[] { "show", "release camera", "release time" }, LastCalls(3));
        Assert.AreEqual("[MapTour] end reason=cancelled", _host.Lines.Last());
    }

    [TestMethod]
    public void End_Twice_KeepsTheFirstReasonAndDoesNothingMore()
    {
        var tour = RunToEnd(Plan());
        var calls = _host.Calls.Count;

        tour.End(MapTourMachine.Cancelled);
        tour.Tick(FrameSeconds);

        Assert.AreEqual("done", tour.EndReason);
        Assert.AreEqual(calls, _host.Calls.Count);
        Assert.AreEqual(1, _host.Lines.Count(l => l.Contains(" end ")));
    }

    [TestMethod]
    public void Tick_AHostThatThrows_EndsTheTourAndGivesEverythingBack()
    {
        _host.HideThrows = true;

        var tour = RunToEnd(Plan());

        Assert.AreEqual("error", tour.EndReason);
        Assert.IsTrue(_host.Lines.Any(l => l.Contains("InvalidOperationException")));
        CollectionAssert.AreEqual(new[] { "show", "release camera", "release time" }, LastCalls(3));
    }

    [TestMethod]
    public void End_OneStepThatThrows_DoesNotStopTheOthers()
    {
        var tour = new MapTourMachine(Plan(), _host);
        FramesUntil(tour, () => _host.Hidden);
        _host.ShowThrows = _host.ReleaseCameraThrows = true;

        tour.End(MapTourMachine.Cancelled);

        Assert.AreEqual("release time", _host.Calls.Last());
        Assert.AreEqual("[MapTour] end reason=cancelled", _host.Lines.Last());
    }

    [TestMethod]
    public void Tick_AMenuOpens_EndsWithItsName()
    {
        var tour = new MapTourMachine(Plan(), _host);
        FramesUntil(tour, () => _host.Hidden);
        _host.InterruptionValue = "menu";

        Frames(tour, 1);

        Assert.AreEqual("menu", tour.EndReason);
        Assert.IsFalse(_host.Hidden);
    }

    [TestMethod]
    public void Tick_TheCameraNeverStands_Ends()
    {
        _host.CameraNeverStill = true;

        Assert.AreEqual("camera_not_still", RunToEnd(Plan()).EndReason);
        Assert.AreEqual(0, Halves().Count);
    }

    [TestMethod]
    public void Tick_TheCameraStandsAtAnotherPlace_Ends()
    {
        _host.CameraDrift = 3f;

        Assert.AreEqual("camera_not_still", RunToEnd(Plan()).EndReason);
    }

    [TestMethod]
    public void Tick_TheCameraMovesInsideAWindow_EndsWithoutThatHalf()
    {
        var tour = new MapTourMachine(Plan(), _host);
        FramesUntil(tour, () => tour.Measuring);
        _host.CameraDrift = 0.2f;

        Frames(tour, 1000);

        Assert.AreEqual("camera_moved", tour.EndReason);
        Assert.AreEqual(0, Halves().Count);
    }

    [TestMethod]
    public void Tick_TheCameraMovesBetweenTheTwoWindows_EndsBeforeTheCost()
    {
        var tour = new MapTourMachine(Plan(), _host);
        FramesUntil(tour, () => Halves().Count == 1);
        _host.CameraDrift = 0.2f;

        Frames(tour, 1000);

        Assert.AreEqual("camera_moved", tour.EndReason);
        Assert.AreEqual(1, Halves().Count);
    }

    [TestMethod]
    public void Tick_AHalfLine_CountsTheModelsItHidAndTheOnesThatCameBack()
    {
        _host.ShownAgain = 2;

        RunToEnd(Plan());

        Assert.AreEqual("0", Token(Halves()[0], "hidden_models"));
        Assert.AreEqual("40", Token(Halves()[1], "hidden_models"));

        Assert.AreEqual("0", Token(Halves()[0], "shown_again"));
        Assert.AreEqual("2", Token(Halves()[1], "shown_again"));
    }

    [DataTestMethod]
    [DataRow(100f, 190f, 15f, true)]
    [DataRow(100.2f, 190f, 15f, true)]
    [DataRow(100.3f, 190f, 15f, false)]
    [DataRow(100f, 183f, 15f, true)]
    [DataRow(100f, 182f, 15f, false)]
    [DataRow(100f, 200.2f, 15f, true)]
    [DataRow(100f, 201f, 15f, false)]
    [DataRow(100f, 190f, 15.02f, false)]
    [DataRow(float.NaN, 190f, 15f, false)]
    [DataRow(100f, float.NaN, 15f, false)]
    [DataRow(100f, 190f, float.NaN, false)]
    public void PoseLooksAt_OnlyTheStopAtItsHeight(float x, float y, float distance, bool expected)
    {
        Assert.AreEqual(expected, new MapTourCameraPose(x, y, 60f, distance, 26.5f).LooksAt(100f, 200f, 15f));
    }

    [DataTestMethod]
    [DataRow(2.5f, 21.1f)]
    [DataRow(15f, 26.5f)]
    [DataRow(120f, 71.6f)]
    [DataRow(646f, 89.1f)]
    public void PoseTiltAt_IsTheEnginesOwnTiltForTheDistance(float distance, float degrees)
    {
        Assert.AreEqual(degrees, MapTourCameraPose.TiltAt(distance), 0.05f);
    }
}
