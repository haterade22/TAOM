using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.CustomBattles.Muster;

namespace TAOM.Tests.Features.CustomBattles;

[TestClass]
public class HornSetRuleTests
{
    [TestMethod]
    public void AWalkingAgent_MustWait() =>
        Assert.IsFalse(HornSetRule.CanSwitchSetNow(speedSq: 2.25f));

    [TestMethod]
    public void AStandingAgent_TakesTheSet() =>
        Assert.IsTrue(HornSetRule.CanSwitchSetNow(speedSq: 0f));

    [TestMethod]
    public void TheBoundaryIsStandingBelow_NotAtOrAbove()
    {
        Assert.IsTrue(HornSetRule.CanSwitchSetNow(HornSetRule.StandingSpeedSq - 0.001f));
        Assert.IsFalse(HornSetRule.CanSwitchSetNow(HornSetRule.StandingSpeedSq));
    }

    [TestMethod]
    public void ABlowerPlayingAHorn_MustWait()
    {
        Assert.IsFalse(HornSetRule.CanSwitchSetNow(speedSq: 0f, blowingUntil: 12.5f));
        Assert.IsFalse(HornSetRule.CanSwitchSetNow(speedSq: 0f, blowingUntil: 0f));
        Assert.IsTrue(HornSetRule.CanSwitchSetNow(speedSq: 0f, blowingUntil: -1f));
    }
}
