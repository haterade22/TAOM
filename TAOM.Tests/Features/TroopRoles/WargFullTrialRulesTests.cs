using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>The pass rule, the window line and the facts line of the warg battle (#1717): a measurement, so only what the watch saw can fail it.</summary>
[TestClass]
public class WargFullTrialRulesTests
{
    private static FrameTally Frames(int count, float seconds)
    {
        var tally = new FrameTally();
        for (var i = 0; i < count; i++)
            tally.Add(seconds);
        return tally;
    }

    private static WargFullWatch Watch(FrameTally? frames = null, int soldiers = 1700, int wargsPeak = 178, long started = 400, long landed = 250, float contactAt = 7f) =>
        new(frames ?? Frames(3000, 0.02f), soldiers, 1500f, 180, wargsPeak, 120, started, landed, contactAt, 22);

    private static readonly RolesFight Fight = new(120f, false, 881, 700, 881, 400, 1);

    [TestMethod]
    public void Passes_WhenTheWatchHadFrames_TheField_TheWargs_AndTheirBites()
    {
        Assert.IsNull(WargFullTrialRules.FirstUnmet(Watch()));
        Assert.IsTrue(WargFullTrialRules.Passes(Watch()));
    }

    [TestMethod]
    public void FirstUnmet_NamesTheFirstRequirementThatFailed_InTheOrderOfTheRule()
    {
        Assert.AreEqual("frames", WargFullTrialRules.FirstUnmet(Watch(frames: new FrameTally(), soldiers: 0, wargsPeak: 0, started: 0)));
        Assert.AreEqual("field", WargFullTrialRules.FirstUnmet(Watch(soldiers: WargFullTrialRules.MinFieldSoldiers - 1, wargsPeak: 0, started: 0)));
        Assert.AreEqual("wargs", WargFullTrialRules.FirstUnmet(Watch(wargsPeak: WargFullTrialRules.MinWargs - 1, started: 0)));
        Assert.AreEqual("contact", WargFullTrialRules.FirstUnmet(Watch(started: 0)));
    }

    [TestMethod]
    public void FirstUnmet_AtTheLimits_Passes()
    {
        Assert.IsNull(WargFullTrialRules.FirstUnmet(Watch(soldiers: WargFullTrialRules.MinFieldSoldiers, wargsPeak: WargFullTrialRules.MinWargs, started: 1)));
    }

    [TestMethod]
    public void NoFrameTime_FailsTheStep()
    {
        Assert.IsTrue(WargFullTrialRules.Passes(Watch(frames: Frames(100, 2f))), "a measurement: a slow frame is the result, not a failure");
    }

    [TestMethod]
    public void WindowLine_CarriesTheFrameTimesTheWargsAndTheBitesOfTheWindow()
    {
        var line = WargFullTrialRules.WindowLine(3, 15.04f, Frames(290, 0.0172f), 171, 1651, 214, 190);

        Assert.AreEqual("[SeatTrial] warg_window n=3 at=15.0 frames=290 frame_mean_ms=17.2 frame_p95_ms=18.0 wargs_live=171 soldiers=1651 bites_started=214 bites_landed=190", line);
    }

    [TestMethod]
    public void WindowLine_OfAWindowWithNoFrames_SaysNanAndNotAZero()
    {
        StringAssert.Contains(WargFullTrialRules.WindowLine(1, 5f, new FrameTally(), 180, 1761, 0, 0), "frames=0 frame_mean_ms=nan frame_p95_ms=nan ");
    }

    [TestMethod]
    public void WindowLine_IsNoStepLine_SoTheRunnerCountsNoVerdictFromIt()
    {
        var line = WargFullTrialRules.WindowLine(1, 5f, Frames(10, 0.02f), 180, 1761, 5, 4);
        Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(line, @"\[SeatTrial\] step=(\w+) result=(PASS|FAIL)\b"));
        Assert.IsFalse(line.Contains("result=FAIL"));
    }

    [TestMethod]
    public void Facts_OfAPassingWatch_HaveNoWhy_AndCarryEveryNumber()
    {
        var facts = WargFullTrialRules.Facts(Watch(), Fight);

        Assert.IsFalse(facts.StartsWith("why="));
        foreach (var key in new[]
        {
            "frames=3000 ", "fps=", "frame_mean_ms=20.0 ", "frame_p50_ms=", "frame_p95_ms=", "frame_p99_ms=", "frame_slowest_ms=", "frames_over_33ms=0 ", "soldiers_peak=1700 ", "soldiers_mean=1500.0 ",
            "wargs_start=180 ", "wargs_peak=178 ", "wargs_end=120 ", "bites_started=400 ", "bites_landed=250 ", "contact_at=7.0 ", "windows=22 ", "watched=120.0 ", "ended=budget ",
            "allies_start=881 ", "allies_left=700 ", "enemies_start=881 ", "enemies_left=400 ", "pictures=1",
        })
        {
            StringAssert.Contains(facts, key);
        }
    }

    [TestMethod]
    public void Facts_OfAWatchWithNoBite_StartWithTheReason_AndSayNanForTheContact()
    {
        var facts = WargFullTrialRules.Facts(Watch(started: 0, landed: 0, contactAt: float.NaN), Fight);

        Assert.IsTrue(facts.StartsWith("why=contact frames="), facts);
        StringAssert.Contains(facts, "contact_at=nan ");
    }

    [TestMethod]
    public void Facts_OfAWatchThatEndedByLoss_SayLoss()
    {
        StringAssert.Contains(WargFullTrialRules.Facts(Watch(), Fight with { ByLoss = true }), "ended=loss ");
    }
}
