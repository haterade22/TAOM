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
        Assert.AreEqual(10f, SpearBraceRules.StandoffMetres);
        Assert.AreEqual(0f, y, 0.001f);

        Assert.IsTrue(SpearBraceRules.TryScreenPoint(10f, 10f, 10f, 22f, out x, out y), "horse 12 m off, nearer than twice the standoff: halfway");
        Assert.AreEqual(10f, x, 0.001f);
        Assert.AreEqual(16f, y, 0.001f);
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

    // Spacing chosen for the arithmetic, not read from the game: spear unit 0.5, interval 0.5 (a pitch of 1 m round a rank), rank distance 0.5; archer unit 0.5.
    // Thirty archers at line spacing stand five a side: a half-diagonal of (5 * 0.5 + 4 * 0.5) / 2 * 1.414213 = 3.18198 m.
    private static bool Ring(int spears, int friends, out float radius) =>
        SpearBraceRules.TryRingRadius(spears, friends, 0.5f, 0.5f, 0.5f, 0.5f, out radius);

    [TestMethod]
    public void TryRingRadius_AddsRanksOutsideTheFriendsBlock_AsTheEnginesDefensiveRingDoes()
    {
        Assert.IsTrue(Ring(40, 30, out var radius), "forty spearmen close a ring round thirty archers");
        Assert.AreEqual(4.68198f, radius, 0.001f, "rank one at 3.68 m holds 24, rank two at 4.68 m holds the other 16: BehaviorDefensiveRing.cs:46-56");

        Assert.IsTrue(Ring(24, 30, out radius), "twenty-four fill the first rank exactly");
        Assert.AreEqual(3.68198f, radius, 0.001f);
    }

    [TestMethod]
    public void TryRingRadius_TooFewToCloseTheFirstRank_OrNobodyToGuard_FormsNoRing()
    {
        Assert.IsFalse(Ring(23, 30, out _), "the first rank round thirty archers needs twenty-four");
        Assert.IsFalse(Ring(40, 0, out _), "nobody to guard");
        Assert.IsFalse(Ring(SpearBraceRules.MinSpears - 1, 1, out _), "six close a ring round one archer, but seven are no hedge");
        Assert.IsTrue(Ring(SpearBraceRules.MinSpears, 1, out _));
    }

    [TestMethod]
    public void TryRingRadius_NeverPassesTheRingTheSpearmenCanStandInOneRank()
    {
        Assert.IsTrue(Ring(SpearBraceRules.MinSpears, 1, out var radius));
        Assert.AreEqual(8f / (2f * (float)System.Math.PI), radius, 0.001f, "two ranks would reach 1.85 m; the engine clamps a circle to the count times the pitch (CircularFormation.cs:222-223)");
    }

    [TestMethod]
    public void TryRingRadius_ASpacingThatIsNotAPositiveNumber_FormsNoRing()
    {
        Assert.IsFalse(SpearBraceRules.TryRingRadius(40, 30, 0.5f, float.NaN, 0.5f, 0.5f, out _));
        Assert.IsFalse(SpearBraceRules.TryRingRadius(40, 30, 0.5f, 0.5f, -0.5f, 0.5f, out _), "a pitch of zero");
        Assert.IsFalse(SpearBraceRules.TryRingRadius(40, 30, 0.5f, 0.5f, float.NaN, 0.5f, out _));
        Assert.IsFalse(SpearBraceRules.TryRingRadius(40, 30, 0.5f, 0.5f, 0.5f, float.NaN, out _));
        Assert.IsFalse(SpearBraceRules.TryRingRadius(40, 30, float.NaN, 0.5f, 0.5f, 0.5f, out _));
        Assert.IsFalse(SpearBraceRules.TryRingRadius(40, 30, float.PositiveInfinity, 0.5f, 0.5f, 0.5f, out _));
        Assert.IsFalse(SpearBraceRules.TryRingRadius(40, 30, 0.5f, 0.5f, 0.5f, float.PositiveInfinity, out _));
    }

    [TestMethod]
    public void HoldsPost_IsTheRing_OrALineScreenNearItsPoint()
    {
        Assert.IsTrue(SpearBraceRules.HoldsPost(true, false, float.NaN), "a ring is its post wherever it stands");
        Assert.IsTrue(SpearBraceRules.HoldsPost(false, true, SpearBraceRules.AtPostMetres));
        Assert.IsFalse(SpearBraceRules.HoldsPost(false, true, SpearBraceRules.AtPostMetres + 0.1f), "a line still on its march squares up nowhere near the friends");
        Assert.IsFalse(SpearBraceRules.HoldsPost(false, false, 0f), "a formation that does not screen has no post");
        Assert.IsFalse(SpearBraceRules.HoldsPost(false, true, float.NaN));
        Assert.IsFalse(SpearBraceRules.HoldsPost(false, true, -1f));
    }

    [TestMethod]
    public void WeightOf_TheShelter_IsAScreensWeight() =>
        Assert.AreEqual(SpearBraceRules.ScreenWeight, SpearBraceRules.WeightOf(SpearBraceMode.Shelter));
}
