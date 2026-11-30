using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The pure rules of the Seat's time buttons (docs/features/seat-time-buttons.md).</summary>
[TestClass]
public class SeatTimeButtonRulesTests
{
    private static TimeButtonFacts Facts() => new(SettingOn: true, Seated: true, Allowed: true, BattleMode: true, HideBattleUi: false, UiHidden: false,
        CursorShown: true, Paused: false, Index: SeatTimeLadder.Normal, Ceiling: SeatTimeLadder.Fastest);

    [TestMethod]
    public void Visible_EveryConditionMet_IsTrue() => Assert.IsTrue(SeatTimeButtonRules.Visible(Facts()));

    [TestMethod]
    public void Visible_AnyConditionMissing_IsFalse()
    {
        Assert.IsFalse(SeatTimeButtonRules.Visible(Facts() with { SettingOn = false }), "setting");
        Assert.IsFalse(SeatTimeButtonRules.Visible(Facts() with { Seated = false }), "seated");
        Assert.IsFalse(SeatTimeButtonRules.Visible(Facts() with { Allowed = false }), "allowed");
        Assert.IsFalse(SeatTimeButtonRules.Visible(Facts() with { BattleMode = false }), "deployment");
        Assert.IsFalse(SeatTimeButtonRules.Visible(Facts() with { HideBattleUi = true }), "battle interface off");
        Assert.IsFalse(SeatTimeButtonRules.Visible(Facts() with { UiHidden = true }), "hide key");
    }

    [TestMethod]
    public void Clickable_NeedsTheCursor()
    {
        Assert.IsTrue(SeatTimeButtonRules.Clickable(Facts()));
        Assert.IsFalse(SeatTimeButtonRules.Clickable(Facts() with { CursorShown = false }));
        Assert.IsFalse(SeatTimeButtonRules.Clickable(Facts() with { Seated = false }));
    }

    [TestMethod]
    public void SlowerEnabled_IsFalseOnlyAtTheLowestLevel()
    {
        Assert.IsFalse(SeatTimeButtonRules.SlowerEnabled(0));
        Assert.IsTrue(SeatTimeButtonRules.SlowerEnabled(1));
        Assert.IsTrue(SeatTimeButtonRules.SlowerEnabled(SeatTimeLadder.Fastest));
    }

    [TestMethod]
    public void FasterEnabled_IsFalseAtTheCeiling()
    {
        Assert.IsTrue(SeatTimeButtonRules.FasterEnabled(SeatTimeLadder.Normal, SeatTimeLadder.Fastest));
        Assert.IsFalse(SeatTimeButtonRules.FasterEnabled(SeatTimeLadder.Fastest, SeatTimeLadder.Fastest));
        Assert.IsFalse(SeatTimeButtonRules.FasterEnabled(SeatTimeLadder.Normal, SeatTimeLadder.Normal), "another view owns the clock");
        Assert.IsFalse(SeatTimeButtonRules.FasterEnabled(SeatTimeLadder.FourTimes, SeatTimeLadder.FourTimes), "the hero is alive and the Seat is down");
    }

    [TestMethod]
    public void Buttons_StayEnabledWhilePaused()
    {
        var paused = Facts() with { Paused = true, Index = 3 };

        Assert.IsTrue(SeatTimeButtonRules.SlowerEnabled(paused.Index));
        Assert.IsTrue(SeatTimeButtonRules.FasterEnabled(paused.Index, paused.Ceiling));
    }

    [TestMethod]
    public void Label_Paused_NamesNoLevel()
    {
        var label = SeatTimeButtonRules.Label(2, paused: true);

        Assert.IsTrue(label.Paused);
        Assert.AreEqual("", label.Level);
    }

    [TestMethod]
    [DataRow(0, "0.25")]
    [DataRow(1, "0.5")]
    [DataRow(2, "1")]
    [DataRow(5, "10")]
    public void Label_Running_NamesTheLevel(int index, string level)
    {
        var label = SeatTimeButtonRules.Label(index, paused: false);

        Assert.IsFalse(label.Paused);
        Assert.AreEqual(level, label.Level);
    }

    [TestMethod]
    public void StripTop_ClearsThePowerBar_AndSitsBelowTheLongDefeatHudWhileTheClockIsOwned()
    {
        Assert.IsTrue(SeatTimeButtonRules.StripTop(clockOwned: false) >= 22, "the vanilla power bar is 15 tall at the top centre");
        Assert.IsTrue(SeatTimeButtonRules.StripTop(clockOwned: true) >= 4 + 40, "the Long Defeat HUD is about 40 tall at margin 4");
    }

    [TestMethod]
    public void LevelShown_IsFalseOnlyWhileTheClockIsOwnedElsewhere()
    {
        Assert.IsTrue(SeatTimeButtonRules.LevelShown(clockOwned: false));
        Assert.IsFalse(SeatTimeButtonRules.LevelShown(clockOwned: true));
    }
}
