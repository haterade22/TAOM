using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.CustomBattles.Muster;

namespace TAOM.Tests.Features.CustomBattles;

[TestClass]
public class HornSetRuleTests
{
    [TestMethod]
    public void DuringDeployment_TheSetCanBeGivenEvenWhenTheAgentMoves() =>
        Assert.IsTrue(HornSetRule.CanSwitchSetNow(deploymentFinished: false, speedSq: 9f));

    [TestMethod]
    public void AfterDeployment_AWalkingAgentMustWait() =>
        Assert.IsFalse(HornSetRule.CanSwitchSetNow(deploymentFinished: true, speedSq: 2.25f));

    [TestMethod]
    public void AfterDeployment_AStandingAgentTakesTheSet() =>
        Assert.IsTrue(HornSetRule.CanSwitchSetNow(deploymentFinished: true, speedSq: 0f));

    [TestMethod]
    public void TheBoundaryIsStandingBelow_NotAtOrAbove()
    {
        Assert.IsTrue(HornSetRule.CanSwitchSetNow(true, HornSetRule.StandingSpeedSq - 0.001f));
        Assert.IsFalse(HornSetRule.CanSwitchSetNow(true, HornSetRule.StandingSpeedSq));
    }
}
