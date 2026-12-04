using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// How a victim's poison resistance scales the rate (#1652 slice 9). Hit-acceptance cases moved to RoleEffectHooksTests when poison joined the role effects.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class PoisonRulesTests
{
    private const float Delta = 0.0001f;

    [TestMethod]
    public void ResistFactor_ZeroIsFullRate_PositiveLowers_AndAboveHundredFloorsAtZero()
    {
        Assert.AreEqual(1f, PoisonRules.ResistFactor(0f), Delta);
        Assert.AreEqual(0.5f, PoisonRules.ResistFactor(50f), Delta);
        Assert.AreEqual(0f, PoisonRules.ResistFactor(100f), Delta);
        Assert.AreEqual(0f, PoisonRules.ResistFactor(150f), Delta);
    }

    [TestMethod]
    public void ResistFactor_WeaknessRaisesTheRate_HeldToFourTimes()
    {
        Assert.AreEqual(1.6f, PoisonRules.ResistFactor(-60f), Delta);
        Assert.AreEqual(4f, PoisonRules.ResistFactor(-300f), Delta);
        Assert.AreEqual(4f, PoisonRules.ResistFactor(-500f), Delta);
    }

    [TestMethod]
    public void ResistFactor_NotANumber_CountsAsNoResistance()
    {
        Assert.AreEqual(1f, PoisonRules.ResistFactor(float.NaN), Delta);
    }

    [TestMethod]
    public void PoisonLimits_KeepTheConfiguredRange()
    {
        Assert.AreEqual((0.1f, 20f, 1f, 60f), (PoisonLimits.MinDamagePerSecond, PoisonLimits.MaxDamagePerSecond, PoisonLimits.MinSeconds, PoisonLimits.MaxSeconds));
    }
}
