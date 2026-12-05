using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.BattleHud.UI;
using TAOM.Features.MissionPerf;
using TAOM.Features.TroopRoles.Domain;

namespace TAOM.Tests.Features.BattleHud;

/// <summary>Tests for <see cref="TargetFearState"/> (#1748).</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class TargetFearStateTests
{
    [TestMethod]
    public void Refresh_ShowsOnlySuppressOrOnlyDemoralize()
    {
        var state = new TargetFearState();
        Assert.IsFalse(state.IsVisible);
        Assert.IsFalse(state.IsSuppress);
        Assert.IsFalse(state.IsDemoralize);
        Assert.AreEqual("", state.SecondsText);

        state.Refresh(true, EffectMark.Suppress, 4f);
        Assert.IsTrue(state.IsVisible);
        Assert.IsTrue(state.IsSuppress);
        Assert.IsFalse(state.IsDemoralize);
        Assert.AreEqual("4 s", state.SecondsText);

        state.Refresh(true, EffectMark.Demoralize, 4f);
        Assert.IsTrue(state.IsVisible);
        Assert.IsFalse(state.IsSuppress);
        Assert.IsTrue(state.IsDemoralize);
        Assert.AreEqual("4 s", state.SecondsText);

        state.Refresh(false, EffectMark.Demoralize, 4f);
        Assert.IsFalse(state.IsVisible);
        Assert.IsFalse(state.IsSuppress);
        Assert.IsFalse(state.IsDemoralize);
        Assert.AreEqual("", state.SecondsText);
    }

    [DataTestMethod]
    [DataRow(5.01f, "6 s")]
    [DataRow(5.0f, "5 s")]
    [DataRow(0.001f, "1 s")]
    [DataRow(1e20f, "100000 s")]
    public void Refresh_RoundsSecondsByCeiling_AtLeastOne_AndClampsBeforeIntCast(float secondsLeft, string expectedText)
    {
        var state = new TargetFearState();

        state.Refresh(true, EffectMark.Suppress, secondsLeft);

        Assert.IsTrue(state.IsVisible);
        Assert.AreEqual(expectedText, state.SecondsText);
    }

    [TestMethod]
    public void Refresh_SameWholeSecond_ReusesSecondsTextInstanceWithoutRebuilding()
    {
        var state = new TargetFearState();
        state.Refresh(true, EffectMark.Suppress, 5.9f);
        var first = state.SecondsText;
        Assert.AreEqual("6 s", first);

        state.Refresh(true, EffectMark.Suppress, 5.01f);
        Assert.AreSame(first, state.SecondsText, "same whole second must keep the cached string reference");

        state.Refresh(true, EffectMark.Demoralize, 5.5f);
        Assert.AreSame(first, state.SecondsText, "switching mark in the same whole second keeps the cached string reference");

        state.Refresh(true, EffectMark.Demoralize, 4.9f);
        Assert.AreEqual("5 s", state.SecondsText);
        Assert.AreNotSame(first, state.SecondsText);

        Assert.IsTrue(AllocationCounter.Available, "without the counter this test proves nothing");
        var allocated = long.MaxValue;
        for (var run = 0; run < 5 && allocated != 0; run++)
        {
            var before = AllocationCounter.ReadOrZero();
            for (var f = 0; f < 200; f++)
                state.Refresh(true, EffectMark.Demoralize, 4.9f - f * 0.001f);
            allocated = Math.Min(allocated, AllocationCounter.ReadOrZero() - before);
        }
        Assert.AreEqual(0L, allocated, "refresh within the same whole second allocates nothing");
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-1f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void Refresh_InvalidSecondsLeft_HidesState(float secondsLeft)
    {
        var state = new TargetFearState();
        state.Refresh(true, EffectMark.Suppress, 5f);

        state.Refresh(true, EffectMark.Suppress, secondsLeft);

        Assert.IsFalse(state.IsVisible);
        Assert.IsFalse(state.IsSuppress);
        Assert.IsFalse(state.IsDemoralize);
        Assert.AreEqual("", state.SecondsText);
    }

    [DataTestMethod]
    [DataRow(EffectMark.Bleed)]
    [DataRow(EffectMark.Puncture)]
    [DataRow(EffectMark.Poison)]
    [DataRow(EffectMark.Sunder)]
    [DataRow(EffectMark.Stun)]
    [DataRow(EffectMark.Slow)]
    [DataRow(EffectMark.Knockdown)]
    [DataRow(EffectMark.Unsteady)]
    public void Refresh_NonFearMark_HidesState(EffectMark mark)
    {
        var state = new TargetFearState();
        state.Refresh(true, EffectMark.Demoralize, 5f);

        state.Refresh(true, mark, 5f);

        Assert.IsFalse(state.IsVisible);
        Assert.IsFalse(state.IsSuppress);
        Assert.IsFalse(state.IsDemoralize);
        Assert.AreEqual("", state.SecondsText);
    }

    [TestMethod]
    public void Reset_HidesState()
    {
        var state = new TargetFearState();
        state.Refresh(true, EffectMark.Suppress, 5f);
        Assert.IsTrue(state.IsVisible);

        state.Reset();

        Assert.IsFalse(state.IsVisible);
        Assert.IsFalse(state.IsSuppress);
        Assert.IsFalse(state.IsDemoralize);
        Assert.AreEqual("", state.SecondsText);

        state.Refresh(true, EffectMark.Demoralize, 5f);
        Assert.IsTrue(state.IsDemoralize, "the next target's drain shows");
        Assert.AreEqual("5 s", state.SecondsText, "the same whole seconds after a reset show their text");
    }
}
