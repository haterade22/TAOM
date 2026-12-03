using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;
using TAOM.Features.TroopRoles;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// The pass rule and the line of the thousand-soldier steps (#1649). Each step is a measurement of the frame time: it passes when the roles were in the state its name says, the
/// frames were counted and the field held the soldiers. No frame time fails it: the numbers are for a person to compare.
/// </summary>
[TestClass]
public class ThousandTrialRulesTests
{
    private static RolesReading Live(long calls = 900) => new(true, new TroopRoleSnapshot { Calls = calls, Seconds = 120, RallyTotalMs = 80.5, RallySlowestMs = 0.9, DriftTotalMs = 12.25, DriftSlowestMs = 1.5 });

    private static RolesReading NotLive() => new(false, new TroopRoleSnapshot());

    private static FrameTally Frames(int count = 3000, float frame = 0.025f)
    {
        var tally = new FrameTally();
        for (var i = 0; i < count; i++)
            tally.Add(frame);
        return tally;
    }

    private static ThousandWatch Watch(FrameTally? frames = null, int peak = 1001, float mean = 800f) => new(frames ?? Frames(), peak, mean);

    private static readonly RolesFight Fight = new(120f, false, 501, 300, 500, 250, 1);

    // ---- the pass rule ----

    [TestMethod]
    public void TheRolesStep_PassesWhenTheRolesWereLive_BlowsLanded_FramesWereCounted_AndTheFieldWasFull()
    {
        Assert.IsNull(ThousandTrialRules.FirstUnmet(Live(), off: false, Watch()));
        Assert.IsTrue(ThousandTrialRules.Passes(Live(), off: false, Watch()));
    }

    [TestMethod]
    public void TheControl_PassesWhenTheRolesWereNotLive_AndNeedsNoBlowCount()
    {
        Assert.IsNull(ThousandTrialRules.FirstUnmet(NotLive(), off: true, Watch()));
    }

    [TestMethod]
    public void TheRolesStep_FailsWhenTheRolesWereNotLive_OrNoBlowReachedTheHook()
    {
        Assert.AreEqual("live", ThousandTrialRules.FirstUnmet(NotLive(), off: false, Watch()));
        Assert.AreEqual("calls", ThousandTrialRules.FirstUnmet(Live(calls: 0), off: false, Watch()));
        Assert.AreEqual("calls", ThousandTrialRules.FirstUnmet(Live(calls: -3), off: false, Watch()));
    }

    [TestMethod]
    public void TheLargeBattle_NeedsItsOwnField_AndSaysSoInItsLine()
    {
        const int field = ThousandTrialRules.MinFullFieldSoldiers;

        Assert.AreEqual("field", ThousandTrialRules.FirstUnmet(Live(), off: false, Watch(peak: field - 1), field));
        Assert.IsTrue(ThousandTrialRules.Passes(Live(), off: false, Watch(peak: field), field));
        StringAssert.StartsWith(ThousandTrialRules.Facts(Live(), off: false, Watch(peak: field - 1), Fight, field), "why=field ");
    }

    [TestMethod]
    public void TheControl_FailsWhenTheRolesWereLive_BecauseItWouldMeasureTheSameThingTwice()
    {
        Assert.AreEqual("roles_on", ThousandTrialRules.FirstUnmet(Live(), off: true, Watch()));
    }

    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void EitherStep_FailsWithoutFrames_OrWithAFieldThatNeverHeldTheSoldiers(bool off)
    {
        var reading = off ? NotLive() : Live();

        Assert.AreEqual("frames", ThousandTrialRules.FirstUnmet(reading, off, Watch(frames: new FrameTally())));
        Assert.AreEqual("field", ThousandTrialRules.FirstUnmet(reading, off, Watch(peak: ThousandTrialRules.MinFieldSoldiers - 1)));
        Assert.IsNull(ThousandTrialRules.FirstUnmet(reading, off, Watch(peak: ThousandTrialRules.MinFieldSoldiers)));
    }

    [TestMethod]
    public void ASlowFrameTime_FailsNothing()
    {
        Assert.IsNull(ThousandTrialRules.FirstUnmet(Live(), off: false, Watch(frames: Frames(200, 0.5f))));
    }

    // ---- the times ----

    [TestMethod]
    public void TheWatch_EndsAtItsLimit_OrWhenASideHasLostItsShare()
    {
        Assert.IsFalse(ThousandTrialRules.WatchIsOver(ThousandTrialRules.WatchLimitSeconds - 1f, 0.2f, 0.2f));
        Assert.IsTrue(ThousandTrialRules.WatchIsOver(ThousandTrialRules.WatchLimitSeconds, 0f, 0f));
        Assert.IsTrue(ThousandTrialRules.WatchIsOver(10f, ThousandTrialRules.LossLimit, 0f));
        Assert.IsTrue(ThousandTrialRules.WatchIsOver(10f, 0f, ThousandTrialRules.LossLimit));
        Assert.IsTrue(ThousandTrialRules.WatchIsOver(float.NaN, 0f, 0f));
        Assert.IsFalse(ThousandTrialRules.WatchIsOver(10f, float.NaN, float.NaN));
    }

    [TestMethod]
    public void TheBudget_CoversTheWaitTheSettlingTheWatchAndTheVerdict()
    {
        Assert.IsTrue(ThousandTrialRules.BudgetSeconds >= ThousandTrialRules.BattleWaitSeconds + ThousandTrialRules.DeploySeconds + ThousandTrialRules.PictureLeadSeconds + ThousandTrialRules.WatchLimitSeconds + 10f);
    }

    // ---- the line ----

    [TestMethod]
    public void TheLine_OfTheRolesStep_CarriesTheFrameFactsTheFieldAndTheRolesWork()
    {
        var facts = ThousandTrialRules.Facts(Live(), off: false, Watch(), Fight);

        StringAssert.Matches(facts, new Regex(@"^roles=on live=true calls=900 frames=3000 fps=40\.0 frame_mean_ms=25\.0 frame_p50_ms=2[56]\.0 frame_p95_ms=2[56]\.0 frame_p99_ms=2[56]\.0 frame_slowest_ms=25\.0 frame_slowest_at=0\.0 frames_over_33ms=0 "
            + @"soldiers_peak=1001 soldiers_mean=800\.0 rally_total_ms=80\.5 rally_slowest_ms=0\.9 drift_total_ms=12\.3 drift_slowest_ms=1\.5 effects=off effect_hits=0 effects_total_ms=0\.0 "
            + @"watched=120\.0 ended=budget allies_start=501 allies_left=300 enemies_start=500 enemies_left=250 pictures=1$"));
    }

    [TestMethod]
    public void TheLine_SaysWhetherTheEffectsWereOn_SoAControlThatWasNoneIsSeen()
    {
        var reading = Live();
        reading.Snapshot.EffectsOn = true;
        reading.Snapshot.EffectHits = 1574;
        reading.Snapshot.EffectTotalMs = 201.9;

        StringAssert.Contains(ThousandTrialRules.Facts(reading, off: false, Watch(), Fight), " effects=on effect_hits=1574 effects_total_ms=201.9 ");
    }

    [TestMethod]
    public void TheLine_OfTheControl_SaysTheRolesWereOff()
    {
        var facts = ThousandTrialRules.Facts(NotLive(), off: true, Watch(), Fight);

        StringAssert.StartsWith(facts, "roles=off live=false calls=0 frames=3000 ");
    }

    [TestMethod]
    public void AFailedLine_NamesTheFirstUnmetFactFirst_AndKeepsEveryNumber()
    {
        var facts = ThousandTrialRules.Facts(Live(), off: false, Watch(peak: 400), Fight);

        StringAssert.StartsWith(facts, "why=field roles=on ");
        StringAssert.Contains(facts, "soldiers_peak=400 ");
        StringAssert.Contains(facts, "frame_mean_ms=25.0 ");
    }
}
