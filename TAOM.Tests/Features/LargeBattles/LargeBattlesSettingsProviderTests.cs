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
    [DataRow(9000, 2000)]
    public void From_Slots_AreClampedAndRoundedToTheHundred(int value, int expected) =>
        Assert.AreEqual(expected, LargeBattlesSettingsProvider.From(new TaomSettings { LargeBattleSlots = value }).Slots);

    [TestMethod]
    public void From_TheSwitch_PassesThrough() =>
        Assert.IsTrue(LargeBattlesSettingsProvider.From(new TaomSettings { EnableLargeBattles = true }).Enabled);
}
