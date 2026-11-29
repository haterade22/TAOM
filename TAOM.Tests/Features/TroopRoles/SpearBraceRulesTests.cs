using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// When an AI formation sets its spears against a charge or screens its friends (#1652, the AI part of slice 10): the mode, the share rule at its edges, the two
// screen distances and the point the screen stands on.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpearBraceRulesTests
{
    [TestMethod]
    public void SetWeight_BeatsTheAllOutCharge() =>
        Assert.IsTrue(SpearBraceRules.SetWeight > 10000f * 1.25f * 2f, "TacticCharge gives BehaviorCharge a factor of 10000, a charge weighs up to 1.25 and a running behaviour is multiplied by up to 2");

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

    [DataTestMethod]
    [DataRow(60f, 40f, false, true, DisplayName = "horse near the friends, spears in reach")]
    [DataRow(100f, 80f, false, true, DisplayName = "at both limits")]
    [DataRow(101f, 40f, false, false, DisplayName = "the horse are too far from the friends")]
    [DataRow(60f, 81f, false, false, DisplayName = "the spears are too far to get there")]
    [DataRow(120f, 95f, true, true, DisplayName = "a formation that screens keeps to it a little longer")]
    [DataRow(126f, 40f, true, false, DisplayName = "and lets go past the kept limit")]
    [DataRow(float.NaN, 40f, false, false, DisplayName = "a distance that is not a number screens nobody")]
    [DataRow(60f, float.NaN, true, false, DisplayName = "nor the other one")]
    [DataRow(-1f, 40f, false, false, DisplayName = "a negative distance was not read")]
    public void ShouldScreen_ByTheTwoDistances(float horseToFriends, float spearsToFriends, bool screening, bool expected) =>
        Assert.AreEqual(expected, SpearBraceRules.ShouldScreen(horseToFriends, spearsToFriends, screening));

    [TestMethod]
    public void ModeOf_ACharge_BeatsAScreen_AndAFormationWithFewSpearsDoesNeither()
    {
        Assert.AreEqual(SpearBraceMode.Set, SpearBraceRules.ModeOf(true, true, true));
        Assert.AreEqual(SpearBraceMode.Set, SpearBraceRules.ModeOf(true, true, false));
        Assert.AreEqual(SpearBraceMode.Screen, SpearBraceRules.ModeOf(true, false, true));
        Assert.AreEqual(SpearBraceMode.None, SpearBraceRules.ModeOf(true, false, false));
        Assert.AreEqual(SpearBraceMode.None, SpearBraceRules.ModeOf(false, true, true));
    }

    [TestMethod]
    public void WeightOf_AScreenWinsOverARunningVanillaBehaviour_AndLosesToASetSpear()
    {
        Assert.AreEqual(0f, SpearBraceRules.WeightOf(SpearBraceMode.None));
        Assert.IsTrue(SpearBraceRules.WeightOf(SpearBraceMode.Screen) > 2f * 2f, "a running behaviour of weight 2 is multiplied by up to 2");
        Assert.IsTrue(SpearBraceRules.WeightOf(SpearBraceMode.Screen) < 0.1f * 10000f, "a side in the all-out charge does not screen: the weakest charge still outweighs it");
        Assert.IsTrue(SpearBraceRules.WeightOf(SpearBraceMode.Set) > SpearBraceRules.WeightOf(SpearBraceMode.Screen), "one behaviour holds both modes; the set spear is the stronger claim on the formation");
    }

    [TestMethod]
    public void TryScreenPoint_StandsBetweenTheFriendsAndTheHorse()
    {
        Assert.IsTrue(SpearBraceRules.TryScreenPoint(0f, 0f, 100f, 0f, out var x, out var y));
        Assert.AreEqual(SpearBraceRules.StandoffMetres, x, 0.001f);
        Assert.AreEqual(0f, y, 0.001f);

        Assert.IsTrue(SpearBraceRules.TryScreenPoint(10f, 10f, 10f, 30f, out x, out y), "horse nearer than twice the standoff: halfway");
        Assert.AreEqual(10f, x, 0.001f);
        Assert.AreEqual(20f, y, 0.001f);
    }

    [TestMethod]
    public void TryScreenPoint_HorseOnTheFriends_OrACoordinateThatIsNotANumber_GivesNoPoint()
    {
        Assert.IsFalse(SpearBraceRules.TryScreenPoint(5f, 5f, 5f, 5f, out var x, out var y));
        Assert.AreEqual(5f, x);
        Assert.AreEqual(5f, y);
        Assert.IsFalse(SpearBraceRules.TryScreenPoint(0f, 0f, float.NaN, 0f, out _, out _));
        Assert.IsFalse(SpearBraceRules.TryScreenPoint(float.NaN, 0f, 10f, 0f, out _, out _));
        Assert.IsFalse(SpearBraceRules.TryScreenPoint(0f, 0f, float.PositiveInfinity, 0f, out _, out _));
    }
}
