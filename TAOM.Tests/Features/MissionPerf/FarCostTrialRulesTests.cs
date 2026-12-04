using System;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.LightenTheHost;
using TAOM.Features.MissionPerf;

namespace TAOM.Tests.Features.MissionPerf;

/// <summary>Pure rules of the far_cost command trial step: schedule, window clock, stats, bands, targets, line and verdict.</summary>
[TestClass]
public class FarCostTrialRulesTests
{
    private static readonly FarCostOptions Baseline = new(ShadowmapType: 2, AnimationSampling: 1, CharacterDetail: 4, ClothSimulation: 1, Ragdolls: 5, ParticleDetail: 2);
    private static readonly FarCostBands SampleBands = new(12, 84, 310, 620, 825);

    [TestMethod]
    public void Schedule_IsASALAH30AH0_RepeatedFiveTimes_AndEndsWithA()
    {
        Assert.AreEqual(5, FarCostTrialRules.Rounds);
        Assert.AreEqual(41, FarCostTrialRules.TotalWindows);
        var oneRound = new[] { FarCostArm.A, FarCostArm.S, FarCostArm.A, FarCostArm.L, FarCostArm.A, FarCostArm.H30, FarCostArm.A, FarCostArm.H0 };
        CollectionAssert.AreEqual(oneRound, FarCostTrialRules.RoundArms.ToArray());
        for (var r = 0; r < 5; r++)
            CollectionAssert.AreEqual(oneRound, FarCostTrialRules.Schedule.Skip(r * 8).Take(8).ToArray(), "round " + r);
        Assert.AreEqual(FarCostArm.A, FarCostTrialRules.Schedule[40], "closing A brackets the last H0 window");
    }

    [TestMethod]
    public void TargetOptions_SetsStaticShadowsForS_LightenDefaultsForL_AndBaselineOtherwise()
    {
        Assert.AreEqual(Baseline, FarCostTrialRules.TargetOptions(FarCostArm.A, Baseline));
        Assert.AreEqual(Baseline, FarCostTrialRules.TargetOptions(FarCostArm.H30, Baseline));
        Assert.AreEqual(Baseline, FarCostTrialRules.TargetOptions(FarCostArm.H0, Baseline));

        var s = FarCostTrialRules.TargetOptions(FarCostArm.S, Baseline);
        Assert.AreEqual(1, s.ShadowmapType);
        Assert.AreEqual(Baseline.CharacterDetail, s.CharacterDetail);

        var l = FarCostTrialRules.TargetOptions(FarCostArm.L, Baseline);
        Assert.AreEqual(Baseline.ShadowmapType, l.ShadowmapType);
        Assert.AreEqual(LightenTheHostRules.TargetFromChoice(HostGraphicsOption.AnimationSampling, LightenTheHostChoices.DefaultAnimationSampling), l.AnimationSampling);
        Assert.AreEqual(LightenTheHostRules.TargetFromChoice(HostGraphicsOption.CharacterDetail, LightenTheHostChoices.DefaultCharacterDetail), l.CharacterDetail);
        Assert.AreEqual(LightenTheHostRules.TargetFromChoice(HostGraphicsOption.ClothSimulation, LightenTheHostChoices.DefaultClothSimulation), l.ClothSimulation);
        Assert.AreEqual(LightenTheHostRules.TargetFromChoice(HostGraphicsOption.Ragdolls, LightenTheHostChoices.DefaultRagdolls), l.Ragdolls);
        Assert.AreEqual(LightenTheHostRules.TargetFromChoice(HostGraphicsOption.ParticleDetail, LightenTheHostChoices.DefaultParticleDetail), l.ParticleDetail);
    }

    [TestMethod]
    public void TargetOptions_OnlyEverLowers_AndMarksNoChangeOnThisPcWhenAlreadyAtOrBelow()
    {
        var lowShadow = Baseline with { ShadowmapType = 0 };
        var staticShadow = Baseline with { ShadowmapType = 1 };
        Assert.AreEqual(lowShadow, FarCostTrialRules.TargetOptions(FarCostArm.S, lowShadow), "never raises ShadowmapType from 0 to 1");
        Assert.AreEqual(staticShadow, FarCostTrialRules.TargetOptions(FarCostArm.S, staticShadow));
        Assert.IsTrue(FarCostTrialRules.IsNoChangeOnThisPc(FarCostArm.S, lowShadow, lowShadow));
        Assert.IsTrue(FarCostTrialRules.IsNoChangeOnThisPc(FarCostArm.S, staticShadow, staticShadow));
        Assert.IsFalse(FarCostTrialRules.IsNoChangeOnThisPc(FarCostArm.S, Baseline, FarCostTrialRules.TargetOptions(FarCostArm.S, Baseline)));

        var alreadyLowLighten = new FarCostOptions(ShadowmapType: 2, AnimationSampling: 0, CharacterDetail: 0, ClothSimulation: 0, Ragdolls: 0, ParticleDetail: 0);
        var lLow = FarCostTrialRules.TargetOptions(FarCostArm.L, alreadyLowLighten);
        Assert.AreEqual(alreadyLowLighten, lLow, "never raises a Lighten the Host option above present level");
        Assert.IsTrue(FarCostTrialRules.IsNoChangeOnThisPc(FarCostArm.L, alreadyLowLighten, lLow));
        Assert.IsFalse(FarCostTrialRules.IsNoChangeOnThisPc(FarCostArm.A, alreadyLowLighten, alreadyLowLighten));
        Assert.IsFalse(FarCostTrialRules.IsNoChangeOnThisPc(FarCostArm.H30, alreadyLowLighten, alreadyLowLighten));
    }

    [TestMethod]
    public void ShouldHide_HidesStrictlyBeyondThirtyMetres_AndHidesAllWhenNegative()
    {
        Assert.IsFalse(FarCostTrialRules.ShouldHide(0f, FarCostTrialRules.HideDistanceMetres));
        Assert.IsFalse(FarCostTrialRules.ShouldHide(29.99f, FarCostTrialRules.HideDistanceMetres), "just below 30 m stays visible");
        Assert.IsFalse(FarCostTrialRules.ShouldHide(30f, FarCostTrialRules.HideDistanceMetres), "at 30 m stays visible");
        Assert.IsTrue(FarCostTrialRules.ShouldHide(30.01f, FarCostTrialRules.HideDistanceMetres), "just above 30 m is hidden");
        Assert.IsFalse(FarCostTrialRules.ShouldHide(float.NaN, FarCostTrialRules.HideDistanceMetres));
        Assert.IsFalse(FarCostTrialRules.ShouldHide(float.PositiveInfinity, FarCostTrialRules.HideDistanceMetres));

        Assert.IsTrue(FarCostTrialRules.ShouldHide(0f, FarCostTrialRules.HideAllDistance));
        Assert.IsTrue(FarCostTrialRules.ShouldHide(29.99f, FarCostTrialRules.HideAllDistance));
        Assert.IsTrue(FarCostTrialRules.ShouldHide(30f, FarCostTrialRules.HideAllDistance));
        Assert.IsTrue(FarCostTrialRules.ShouldHide(30.01f, FarCostTrialRules.HideAllDistance));
    }

    [TestMethod]
    public void HiddenBook_RecordsBeforeApply_DropsDeadAndRestored_AndKeepsFailedLiveAgents()
    {
        var book = new FarCostHiddenBook<object>();
        var partial = new object();
        var dead = new object();
        var stuck = new object();

        Assert.ThrowsException<InvalidOperationException>(() => book.Hide(partial, _ => throw new InvalidOperationException("mid-hide")));
        Assert.AreEqual(1, book.Count, "agent is recorded before its first change so partial writes still restore");

        book.Hide(dead, _ => { });
        book.Hide(stuck, _ => { });
        Assert.AreEqual(3, book.Count);

        var errors = 0;
        var restored = new System.Collections.Generic.List<object>();
        var remaining = book.RestoreAll(
            item => !ReferenceEquals(item, dead),
            item =>
            {
                if (ReferenceEquals(item, stuck))
                    throw new InvalidOperationException("restore failed");
                restored.Add(item);
            },
            (_, _) => errors++);

        Assert.AreEqual(1, remaining);
        Assert.AreEqual(1, book.Count, "live agent whose restore failed stays recorded");
        Assert.AreEqual(1, errors);
        CollectionAssert.AreEqual(new[] { partial }, restored);

        Assert.AreEqual(0, book.RestoreAll(_ => true, _ => { }));
        Assert.AreEqual(0, book.Count);
    }

    [TestMethod]
    public void HiddenBook_HideWhere_HidesRiderAndMountByRiderDistance_AndCountsRidersOnly()
    {
        var book = new FarCostHiddenBook<object>();
        var nearRider = new object();
        var nearMount = new object();
        var farRider = new object();
        var farMount = new object();
        var foot = new object();
        var riders = new[] { nearRider, farRider, foot };
        var distances = new System.Collections.Generic.Dictionary<object, float>
        {
            [nearRider] = 30f,
            [farRider] = 30.01f,
            [foot] = 35f,
        };
        var mounts = new System.Collections.Generic.Dictionary<object, object?>
        {
            [nearRider] = nearMount,
            [farRider] = farMount,
            [foot] = null,
        };

        var hidden = new System.Collections.Generic.List<object>();
        var countH30 = book.HideWhere(riders, FarCostTrialRules.HideDistanceMetres, r => distances[r], r => mounts[r], hidden.Add);

        Assert.AreEqual(2, countH30, "window count counts riders only, by rider distance");
        Assert.AreEqual(3, book.Count, "tracks the two riders plus the far rider's mount");
        CollectionAssert.AreEqual(new[] { farRider, farMount, foot }, hidden);

        Assert.AreEqual(0, book.RestoreAll(_ => true, _ => { }));
        hidden.Clear();

        var countH0 = book.HideWhere(riders, FarCostTrialRules.HideAllDistance, r => distances[r], r => mounts[r], hidden.Add);

        Assert.AreEqual(3, countH0, "H0 counts all riders only");
        Assert.AreEqual(5, book.Count, "H0 hides every rider and every live mount");
        CollectionAssert.AreEqual(new[] { nearRider, nearMount, farRider, farMount, foot }, hidden);
    }

    [TestMethod]
    public void HiddenBook_RestoreAll_ShowsMountAgainWhenRiderDiesOrDismountsWhileHidden()
    {
        var book = new FarCostHiddenBook<object>();
        var deadRider = new object();
        var deadRiderMount = new object();
        var dismountedRider = new object();
        var dismountedMount = new object();
        var mounts = new System.Collections.Generic.Dictionary<object, object?>
        {
            [deadRider] = deadRiderMount,
            [dismountedRider] = dismountedMount,
        };

        var count = book.HideWhere(new[] { deadRider, dismountedRider }, FarCostTrialRules.HideAllDistance, _ => 50f, r => mounts[r], _ => { });
        Assert.AreEqual(2, count);
        Assert.AreEqual(4, book.Count);

        mounts[dismountedRider] = null;
        var restored = new System.Collections.Generic.List<object>();
        var failMountOnce = true;
        var remaining = book.RestoreAll(
            item => !ReferenceEquals(item, deadRider),
            item =>
            {
                if (failMountOnce && ReferenceEquals(item, deadRiderMount))
                {
                    failMountOnce = false;
                    throw new InvalidOperationException("mount restore failed");
                }
                restored.Add(item);
            });

        Assert.AreEqual(1, remaining, "live mount whose restore threw stays recorded");
        CollectionAssert.AreEqual(new[] { dismountedRider, dismountedMount }, restored);

        Assert.AreEqual(0, book.RestoreAll(item => !ReferenceEquals(item, deadRider), restored.Add));
        CollectionAssert.AreEqual(new[] { dismountedRider, dismountedMount, deadRiderMount }, restored);
        Assert.AreEqual(0, book.Count);
    }

    [TestMethod]
    public void IsPictureWindow_SelectsEachArmOnceInTheFirstRoundOnly()
    {
        var picked = Enumerable.Range(0, FarCostTrialRules.TotalWindows).Where(FarCostTrialRules.IsPictureWindow).ToArray();

        CollectionAssert.AreEqual(new[] { 0, 1, 3, 5, 7 }, picked);
        foreach (var arm in new[] { FarCostArm.A, FarCostArm.S, FarCostArm.L, FarCostArm.H30, FarCostArm.H0 })
        {
            var file = FarCostTrialRules.PictureFile(arm);
            StringAssert.StartsWith(file, "hud_far_cost_");
            StringAssert.EndsWith(file, ".bmp");
        }
    }

    [TestMethod]
    public void WindowClock_DropsFirstTwoSeconds_AndMeasuresTheRemainingSix()
    {
        var window = new FarCostWindow(10.0);
        var t = 10.0;
        for (var i = 0; i < 600; i++)
        {
            t += 0.015625; // 1/64 s adds up without rounding
            var mainMs = t < 12.0 ? 99.0 : 11.0;
            var renderMs = t < 12.0 ? 88.0 : 9.0;
            if (window.Advance(t, mainMs, renderMs))
                break;
        }

        var result = window.Finish(FarCostArm.A, 1, cpuStartSeconds: 100.0, cpuEndSeconds: 112.0, Baseline, Baseline, 0, SampleBands);
        Assert.AreEqual(384, result.Frames, "6.0 s at 1/64 s per frame");
        Assert.AreEqual(15.625, result.FrameMeanMs, 1e-6);
        Assert.AreEqual(15.625, result.FrameP95Ms, 1e-6);
        Assert.AreEqual(11.0, result.MainMs, 1e-6, "warmup samples were dropped");
        Assert.AreEqual(9.0, result.RenderMs, 1e-6, "warmup samples were dropped");
        Assert.AreEqual(31.25, result.CpuMs, 1e-6, "12000 ms CPU / 384 frames");
    }

    [TestMethod]
    public void WindowClock_ComputesNearestRankP95_AndIgnoresNonFiniteOrNonPositiveBusyTimes()
    {
        var window = new FarCostWindow(0.0);
        Assert.IsFalse(window.Advance(2.0, double.NaN, double.NaN));
        var t = 2.0;
        for (var i = 0; i < 19; i++)
        {
            t += 0.3;
            Assert.IsFalse(window.Advance(t, i == 0 ? double.NaN : 10.0, i == 0 ? double.PositiveInfinity : -1.0));
        }

        t += 0.5;
        Assert.IsTrue(window.Advance(t, 0.0, 14.0));
        var result = window.Finish(FarCostArm.S, 2, 5.0, 5.4, Baseline, Baseline, 0, SampleBands);

        Assert.AreEqual(20, result.Frames);
        Assert.AreEqual(300.0, result.FrameP95Ms, 1e-6, "rank ceil(0.95*20)=19 is the 19th smallest (300 ms), 20th is 500 ms");
        Assert.AreEqual(10.0, result.MainMs, 1e-6);
        Assert.AreEqual(14.0, result.RenderMs, 1e-6);
        Assert.AreEqual(20.0, result.CpuMs, 1e-6);
    }

    [TestMethod]
    public void Bands_PartitionDistancesIntoFiveBuckets_AndIgnoreInvalidValues()
    {
        var distances = new[] { 0f, 14.99f, 15f, 29.99f, 30f, 47.99f, 48f, 65.99f, 66f, 200f, -1f, float.NaN, float.PositiveInfinity };

        var bands = FarCostBands.Count(distances);

        Assert.AreEqual(new FarCostBands(2, 2, 2, 2, 2), bands);
        Assert.AreEqual(10, bands.Total);
        Assert.AreEqual("2,2,2,2,2", bands.Format());
    }

    [TestMethod]
    public void WindowLine_CarriesEveryRequiredFieldInInvariantCulture()
    {
        var previous = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
            var result = new FarCostWindowResult(FarCostArm.H30, 6, 360, 16.666, 20.1, 11.2, 9.8, 34.5, Baseline, Baseline, 1400, SampleBands);

            var line = FarCostTrialRules.WindowLine(result);

            Assert.AreEqual(
                "[SeatTrial] far_cost_window step=far_cost arm=H30 number=6 frames=360 frame_mean_ms=16.67 frame_p95_ms=20.10 "
                + "main_ms=11.20 render_ms=9.80 cpu_ms=34.50 shadow_type=2 anim=1 char_detail=4 cloth=1 ragdolls=5 particle=2 "
                + "hidden=1400 bands=12,84,310,620,825",
                line);
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = previous;
        }
    }

    [TestMethod]
    public void WindowLine_AppendsNoChangeOnThisPcWithArmOptionsAndValues()
    {
        var sOptions = Baseline with { ShadowmapType = 1 };
        var sResult = new FarCostWindowResult(FarCostArm.S, 2, 360, 16.0, 20.0, 10.0, 8.0, 30.0, sOptions, sOptions, 0, SampleBands, NoChangeOnThisPc: true);
        StringAssert.EndsWith(FarCostTrialRules.WindowLine(sResult), " bands=12,84,310,620,825 no change on this PC (shadow_type=1)");

        var lOptions = new FarCostOptions(ShadowmapType: 2, AnimationSampling: 0, CharacterDetail: 1, ClothSimulation: 0, Ragdolls: 2, ParticleDetail: 0);
        var lResult = new FarCostWindowResult(FarCostArm.L, 4, 360, 16.0, 20.0, 10.0, 8.0, 30.0, lOptions, lOptions, 0, SampleBands, NoChangeOnThisPc: true);
        StringAssert.EndsWith(FarCostTrialRules.WindowLine(lResult), " bands=12,84,310,620,825 no change on this PC (anim=0 char_detail=1 cloth=0 ragdolls=2 particle=0)");
    }

    [TestMethod]
    public void FirstFailure_PassesWhenAllWindowsMeasuredOptionsMatchRestoredAndPicturesExist()
    {
        var results = FullValidResults();

        Assert.IsNull(FarCostTrialRules.FirstFailure(results, Baseline, Baseline, hiddenAfter: 0, picturesExist: true));
    }

    [TestMethod]
    public void FirstFailure_SlowFrameNumbersNeverFailTheStep()
    {
        var results = FullValidResults(frameMeanMs: 250.0, frameP95Ms: 900.0);

        Assert.IsNull(FarCostTrialRules.FirstFailure(results, Baseline, Baseline, hiddenAfter: 0, picturesExist: true));
    }

    [TestMethod]
    public void FirstFailure_ChecksWindowsThenOptionsThenRestoreThenPictures()
    {
        var missing = FullValidResults().Take(40).ToArray();
        Assert.AreEqual(FarCostTrialRules.FailureWindows, FarCostTrialRules.FirstFailure(missing, Baseline, Baseline, 0, true));

        var zeroFrames = FullValidResults();
        zeroFrames[3] = zeroFrames[3] with { Frames = 0 };
        Assert.AreEqual(FarCostTrialRules.FailureWindows, FarCostTrialRules.FirstFailure(zeroFrames, Baseline, Baseline, 0, true));

        var smallField = FullValidResults();
        smallField[0] = smallField[0] with { Bands = new FarCostBands(10, 40, 200, 600, 849) };
        Assert.AreEqual(FarCostTrialRules.FailureField, FarCostTrialRules.FirstFailure(smallField, Baseline, Baseline, 0, true));

        var h0Zero = FullValidResults();
        h0Zero[7] = h0Zero[7] with { Hidden = 0 };
        Assert.AreEqual(FarCostTrialRules.FailureHidden, FarCostTrialRules.FirstFailure(h0Zero, Baseline, Baseline, 0, true));

        var h30ZeroWithFar = FullValidResults();
        h30ZeroWithFar[5] = h30ZeroWithFar[5] with { Hidden = 0 };
        Assert.AreEqual(FarCostTrialRules.FailureHidden, FarCostTrialRules.FirstFailure(h30ZeroWithFar, Baseline, Baseline, 0, true));

        var h30ZeroNoneBeyond30 = FullValidResults();
        h30ZeroNoneBeyond30[5] = h30ZeroNoneBeyond30[5] with { Bands = new FarCostBands(900, 850, 0, 0, 0), Hidden = 0 };
        Assert.IsNull(FarCostTrialRules.FirstFailure(h30ZeroNoneBeyond30, Baseline, Baseline, 0, true));

        var mismatch = FullValidResults();
        mismatch[1] = mismatch[1] with { ReadBack = Baseline };
        Assert.AreEqual(FarCostTrialRules.FailureOptionsReadback, FarCostTrialRules.FirstFailure(mismatch, Baseline, Baseline, 0, true));

        var valid = FullValidResults();
        Assert.AreEqual(FarCostTrialRules.FailureNotRestored, FarCostTrialRules.FirstFailure(valid, Baseline, Baseline with { ShadowmapType = 1 }, 0, true));
        Assert.AreEqual(FarCostTrialRules.FailureNotRestored, FarCostTrialRules.FirstFailure(valid, Baseline, Baseline, 1, true));
        Assert.AreEqual(FarCostTrialRules.FailurePictures, FarCostTrialRules.FirstFailure(valid, Baseline, Baseline, 0, false));
    }

    [TestMethod]
    public void Options_IsValid_RejectsOutOfRangeOrNegativeIndices()
    {
        Assert.IsTrue(Baseline.IsValid);
        Assert.IsFalse((Baseline with { ShadowmapType = -1 }).IsValid);
        Assert.IsFalse((Baseline with { ShadowmapType = 3 }).IsValid);
        Assert.IsFalse((Baseline with { CharacterDetail = 5 }).IsValid);
        Assert.IsFalse((Baseline with { Ragdolls = -1 }).IsValid);
    }

    [TestMethod]
    public void Budget_CoversAllFortyOneWindowsAndPictureSettlesWithMargin()
    {
        var minimum = FarCostTrialRules.TotalWindows * FarCostTrialRules.WindowSeconds
            + FarCostTrialRules.PictureArmCount * FarCostTrialRules.PictureSettleSeconds;

        Assert.IsTrue(FarCostTrialRules.BudgetSeconds >= minimum + 60.0);
    }

    [TestMethod]
    public void Rows_RefusesSharingWithAnyStepOtherThanEnter()
    {
        Assert.AreEqual(0, FarCostTrialRows.Rows.Single().Requires.Count);
        Assert.IsNull(FarCostTrialRows.StepThatCannotShareAFarCostBattle(new[] { "far_cost" }));
        Assert.IsNull(FarCostTrialRows.StepThatCannotShareAFarCostBattle(new[] { "enter", "far_cost" }));
        Assert.IsNull(FarCostTrialRows.StepThatCannotShareAFarCostBattle(new[] { "enter", "fly" }));
        Assert.AreEqual("fly", FarCostTrialRows.StepThatCannotShareAFarCostBattle(new[] { "enter", "fly", "far_cost" }));
        Assert.IsTrue(FarCostTrialRows.NamedIn("enter, FAR_COST "));
        Assert.IsFalse(FarCostTrialRows.NamedIn("enter,fly"));
    }

    private static FarCostWindowResult[] FullValidResults(double frameMeanMs = 15.0, double frameP95Ms = 19.0)
    {
        return FarCostTrialRules.Schedule.Select((arm, index) =>
        {
            var target = FarCostTrialRules.TargetOptions(arm, Baseline);
            var hidden = arm == FarCostArm.H0 ? SampleBands.Total : arm == FarCostArm.H30 ? SampleBands.Beyond30 : 0;
            return new FarCostWindowResult(arm, index + 1, 300, frameMeanMs, frameP95Ms, 10.0, 8.0, 30.0, target, target, hidden, SampleBands);
        }).ToArray();
    }
}
