using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.LargeBattles;

namespace TAOM.Tests.Features.LargeBattles;

[TestClass]
public class LargeBattlesSettingsProviderTests
{
    [TestMethod]
    public void From_NoSettingsYet_IsOffAtTwoThousand()
    {
        var s = LargeBattlesSettingsProvider.From(null);
        Assert.IsFalse(s.Enabled);
        Assert.AreEqual(2000, s.Slots);
    }

    [TestMethod]
    public void From_TheMcmDefaults_MatchTheNoSettingsFallback()
    {
        var fallback = LargeBattlesSettingsProvider.From(null);
        var defaults = LargeBattlesSettingsProvider.From(new TaomSettings());
        Assert.AreEqual(fallback.Enabled, defaults.Enabled);
        Assert.AreEqual(fallback.Slots, defaults.Slots);
    }

    [DataTestMethod]
    [DataRow(0, 1100)]
    [DataRow(1100, 1100)]
    [DataRow(1349, 1300)]
    [DataRow(1350, 1400)]
    [DataRow(2000, 2000)]
    [DataRow(9000, 9000)]
    [DataRow(19949, 19900)]
    [DataRow(19950, 20000)]
    [DataRow(20000, 20000)]
    [DataRow(30000, 20000)]
    [DataRow(int.MaxValue, 20000)]
    public void From_Slots_AreClampedAndRoundedToTheHundred(int value, int expected) =>
        Assert.AreEqual(expected, LargeBattlesSettingsProvider.From(new TaomSettings { LargeBattleSlots = value }).Slots);

    [TestMethod]
    public void TheSliderTop_FitsTheLargestEngineAgentLimitLessTheReserve() =>
        Assert.IsTrue(LargeBattlesSettingsProvider.MaxSlots <= 20400 - TAOM.Features.LargeBattles.Domain.LargeBattleBudget.ReserveSlots
            && LargeBattlesSettingsProvider.MaxSlots >= 20000);

    [TestMethod]
    public void From_TheSwitch_PassesThrough() =>
        Assert.IsTrue(LargeBattlesSettingsProvider.From(new TaomSettings { EnableLargeBattles = true }).Enabled);

    // The thousand-soldier steps of the command trial (#1649) need the whole field at the start, whatever is saved.
    [TestMethod]
    public void TrialOn_GivesTheDefaultSlotsSwitchedOn_WhateverIsSaved_AndGivesTheSavedValueBack()
    {
        var sut = new LargeBattlesSettingsProvider(new TaomSettings { EnableLargeBattles = false, LargeBattleSlots = 1100 });
        Assert.IsFalse(sut.Get().Enabled);
        try
        {
            LargeBattlesSettingsProvider.TrialOn = true;

            Assert.IsTrue(sut.Get().Enabled);
            Assert.AreEqual(LargeBattlesSettingsProvider.DefaultSlots, sut.Get().Slots);
        }
        finally
        {
            LargeBattlesSettingsProvider.TrialOn = false;
        }

        Assert.IsFalse(sut.Get().Enabled);
        Assert.AreEqual(1100, sut.Get().Slots);
    }

    [TestMethod]
    public void TrialSlots_OverridesTheSlotCountWhileTrialOn_ClampsAndRounds_AndRestoresWhenCleared()
    {
        var sut = new LargeBattlesSettingsProvider(new TaomSettings { EnableLargeBattles = false, LargeBattleSlots = 1100 });
        try
        {
            LargeBattlesSettingsProvider.TrialOn = true;
            LargeBattlesSettingsProvider.TrialSlots = 3400;
            Assert.IsTrue(sut.Get().Enabled);
            Assert.AreEqual(3400, sut.Get().Slots);

            LargeBattlesSettingsProvider.TrialSlots = 3449;
            Assert.AreEqual(3400, sut.Get().Slots);

            LargeBattlesSettingsProvider.TrialSlots = 30000;
            Assert.AreEqual(LargeBattlesSettingsProvider.MaxSlots, sut.Get().Slots);

            LargeBattlesSettingsProvider.TrialSlots = null;
            Assert.AreEqual(LargeBattlesSettingsProvider.DefaultSlots, sut.Get().Slots);
        }
        finally
        {
            LargeBattlesSettingsProvider.TrialSlots = null;
            LargeBattlesSettingsProvider.TrialOn = false;
        }

        Assert.IsFalse(sut.Get().Enabled);
        Assert.AreEqual(1100, sut.Get().Slots);
    }
}
