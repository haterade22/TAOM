using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// When an AI formation sets its spears against a charge (#1652, the AI part of slice 10): every condition of the weight broken alone, and the share rule at its edges.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpearBraceRulesTests
{
    [TestMethod]
    public void Weight_EveryConditionHolds_IsTheSetWeight() =>
        Assert.AreEqual(SpearBraceRules.SetWeight, SpearBraceRules.Weight(true, true, true, true, true));

    [DataTestMethod]
    [DataRow(false, true, true, true, true, DisplayName = "the option is off")]
    [DataRow(true, false, true, true, true, DisplayName = "the player commands the formation")]
    [DataRow(true, true, false, true, true, DisplayName = "the formation is mounted")]
    [DataRow(true, true, true, false, true, DisplayName = "too few spears")]
    [DataRow(true, true, true, true, false, DisplayName = "no horse ride at it")]
    public void Weight_OneConditionBroken_IsZero(bool enabled, bool ai, bool onFoot, bool spears, bool charge) =>
        Assert.AreEqual(0f, SpearBraceRules.Weight(enabled, ai, onFoot, spears, charge));

    [TestMethod]
    public void SetWeight_BeatsARunningVanillaBehaviour() =>
        Assert.IsTrue(SpearBraceRules.SetWeight > 2f * 2f, "a running behaviour of weight 2 is multiplied by up to 2");

    [DataTestMethod]
    [DataRow(30, 100, true, DisplayName = "thirty in a hundred")]
    [DataRow(29, 100, false, DisplayName = "one under the share")]
    [DataRow(60, 60, true, DisplayName = "all spears")]
    [DataRow(8, 20, true, DisplayName = "the fewest spears")]
    [DataRow(7, 7, false, DisplayName = "under the fewest, whatever the share")]
    [DataRow(0, 50, false, DisplayName = "none")]
    [DataRow(10, 0, false, DisplayName = "an empty formation")]
    [DataRow(10, -5, false, DisplayName = "a negative count")]
    [DataRow(50, 40, false, DisplayName = "more spears than soldiers is a bad count")]
    public void IsSpearFormation_ByShareAndCount(int spears, int soldiers, bool expected) =>
        Assert.AreEqual(expected, SpearBraceRules.IsSpearFormation(spears, soldiers));

    [TestMethod]
    public void CountIsStale_AfterTheKeptSeconds_AndForATimeThatIsNotANumber()
    {
        Assert.IsFalse(SpearBraceRules.CountIsStale(14.9f, 10f));
        Assert.IsTrue(SpearBraceRules.CountIsStale(15f, 10f));
        Assert.IsTrue(SpearBraceRules.CountIsStale(10f, float.NegativeInfinity), "never counted");
        Assert.IsTrue(SpearBraceRules.CountIsStale(float.NaN, 10f));
        Assert.IsTrue(SpearBraceRules.CountIsStale(10f, float.NaN));
    }
}
