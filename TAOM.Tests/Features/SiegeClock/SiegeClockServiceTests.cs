using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TAOM.Features.SiegeClock;

namespace TAOM.Tests.Features.SiegeClock;

[TestClass]
public class SiegeClockServiceTests
{
    private const float Nan = float.NaN;

    private static SiegeClockService Make(bool clock = true, float ration = 0.25f, int bonus = 900, float forage = 0.55f,
        float caution = 1.25f, float wallHits = 0.12f, int castleDays = 0, int townDays = 0, int earliestCastle = 0)
    {
        var provider = Substitute.For<ISiegeClockConfigProvider>();
        provider.GetConfig().Returns(new SiegeClockConfig
        {
            StarveClock = clock,
            TownSiegeRation = ration,
            TownFoodStockBonus = bonus,
            BesiegerSiegeForage = forage,
            StormCaution = caution,
            StormCautionDaysCastle = castleDays,
            StormCautionDaysTown = townDays,
            StormEarliestDayCastle = earliestCastle,
            AiWallHitFactor = wallHits,
        });
        return new SiegeClockService(provider);
    }

    [TestMethod]
    public void ClockHours_SwitchOff_ReturnsTheSiegeHours()
    {
        Assert.AreEqual(300f, Make(clock: false).ClockHours(300f, false, 0f), 0.0001f);
        Assert.AreEqual(300f, Make(clock: false).ClockHours(300f, true, 24f), 0.0001f);
    }

    [TestMethod]
    public void ClockHours_FedFort_ReturnsZero()
    {
        Assert.AreEqual(0f, Make().ClockHours(900f, false, 0f), 0.0001f);
    }

    [TestMethod]
    public void ClockHours_Starving_ReturnsTheStarvingHours()
    {
        Assert.AreEqual(48f, Make().ClockHours(900f, true, 48f), 0.0001f);
    }

    [TestMethod]
    public void ClockHours_StarvedBeforeTheSiege_NeverPassesTheSiegeHours()
    {
        Assert.AreEqual(100f, Make().ClockHours(100f, true, 500f), 0.0001f);
    }

    [TestMethod]
    [DataRow(Nan, true, 48f)]
    [DataRow(float.PositiveInfinity, true, 48f)]
    [DataRow(300f, true, Nan)]
    [DataRow(300f, true, float.PositiveInfinity)]
    [DataRow(300f, true, -1f)]
    public void ClockHours_NotFiniteOrNegativeInput_ReturnsTheSiegeHours(float siege, bool starving, float starvingHours)
    {
        float result = Make().ClockHours(siege, starving, starvingHours);

        if (float.IsNaN(siege))
            Assert.IsTrue(float.IsNaN(result));
        else
            Assert.AreEqual(siege, result);
    }

    [DataTestMethod]
    [DataRow(1f, 3.19f, 3.19f)]
    [DataRow(1.25f, 3.19f, 4.2632f)]
    [DataRow(2f, 3.19f, 10.1761f)]
    [DataRow(1.25f, 1f, 1f)]
    public void StormAdvantage_IsTheAdvantageToThePowerOfTheCaution(float caution, float advantage, float expected)
    {
        Assert.AreEqual(expected, Make(caution: caution).StormAdvantage(advantage, 0f, castle: true, fortStarving: false), 0.001f);
        Assert.AreEqual(expected, Make(caution: caution).StormAdvantage(advantage, 500f, castle: false, fortStarving: false), 0.001f, "0 days: the caution does not fall");
    }

    [DataTestMethod]
    [DataRow(true, 0f, 9f)]
    [DataRow(true, 10f, 5.19615f)]
    [DataRow(true, 20f, 3f)]
    [DataRow(true, 90f, 3f)]
    [DataRow(false, 0f, 9f)]
    [DataRow(false, 10f, 6.83852f)]
    [DataRow(false, 20f, 5.19615f)]
    [DataRow(false, 40f, 3f)]
    [DataRow(false, -3f, 9f)]
    [DataRow(true, Nan, 9f)]
    public void StormAdvantage_TheCautionFallsToOneOverTheDaysOfTheFortsKind(bool castle, float siegeDays, float expected) =>
        Assert.AreEqual(expected, Make(caution: 2f, castleDays: 20, townDays: 40).StormAdvantage(3f, siegeDays, castle, fortStarving: false), 0.001f);

    [TestMethod]
    public void StormAdvantage_AFortWeakerThanAnOpenField_IsNotMadeWeaker() =>
        Assert.AreEqual(0.5f, Make(caution: 2f).StormAdvantage(0.5f, 0f, castle: true, fortStarving: false), 0.0001f);

    [TestMethod]
    public void StormAdvantage_NotFinite_IsTheEnginesValue()
    {
        Assert.IsTrue(float.IsNaN(Make().StormAdvantage(Nan, 0f, castle: true, fortStarving: false)));
        Assert.AreEqual(float.PositiveInfinity, Make().StormAdvantage(float.PositiveInfinity, 0f, castle: true, fortStarving: false));
        Assert.AreEqual(float.MaxValue, Make(caution: 3f).StormAdvantage(float.MaxValue, 0f, castle: true, fortStarving: false), "a power past the largest float gives the engine's value");
    }

    [DataTestMethod]
    [DataRow(0f, SiegeClockService.TooEarlyAdvantage, "day 0")]
    [DataRow(9.99f, SiegeClockService.TooEarlyAdvantage, "before day 10")]
    [DataRow(10f, 5.196152f, "on day 10: 3^1.5")]
    [DataRow(15f, 3.948222f, "after day 10: 3^1.25")]
    [DataRow(Nan, 9f, "NaN days gives no hold")]
    public void StormAdvantage_FedCastleBeforeEarliestDay_ReturnsTooEarlyAdvantage(float siegeDays, float expected, string note)
    {
        var sut = Make(clock: true, caution: 2f, castleDays: 20, earliestCastle: 10);

        Assert.AreEqual(expected, sut.StormAdvantage(3f, siegeDays, castle: true, fortStarving: false), 0.001f, note);
    }

    [TestMethod]
    public void StormAdvantage_EarliestDayDoesNotHoldATownAStarvingCastleStarveClockOffOrZero()
    {
        var sut = Make(clock: true, caution: 1f, earliestCastle: 10);

        Assert.AreEqual(3f, sut.StormAdvantage(3f, 5f, castle: false, fortStarving: false), 0.001f, "a town");
        Assert.AreEqual(3f, sut.StormAdvantage(3f, 5f, castle: true, fortStarving: true), 0.001f, "a starving castle");
        Assert.AreEqual(3f, Make(clock: false, caution: 1f, earliestCastle: 10).StormAdvantage(3f, 5f, castle: true, fortStarving: false), 0.001f, "starve clock off");
        Assert.AreEqual(3f, Make(clock: true, caution: 1f, earliestCastle: 0).StormAdvantage(3f, 5f, castle: true, fortStarving: false), 0.001f, "0 is off");
        Assert.AreEqual(3f, Make(clock: true, caution: 1f, earliestCastle: 0).StormAdvantage(3f, -1f, castle: true, fortStarving: false), 0.001f, "0 is off even for negative days");
    }

    [DataTestMethod]
    [DataRow(0.8, DisplayName = "with a ram and a tower")]
    [DataRow(1.0, DisplayName = "without one of them")]
    [DataRow(1.25, DisplayName = "without both")]
    public void StormAdvantage_BeforeTheEarliestDay_NoCampPassesTheEnginesTest(double exponent)
    {
        float advantage = Make(clock: true, caution: 1f, earliestCastle: 10).StormAdvantage(1f, 5f, castle: true, fortStarving: false);

        Assert.IsTrue(1e6 / (1.0 * Math.Pow(advantage, exponent)) < 0.01, "a camp of a million times the strength inside");
    }

    [TestMethod]
    public void StormAdvantage_AdvantageBelowOne_IsStillHeldBeforeTheEarliestDay()
    {
        var sut = Make(clock: true, caution: 2f, earliestCastle: 10);

        Assert.AreEqual(SiegeClockService.TooEarlyAdvantage, sut.StormAdvantage(0.5f, 5f, castle: true, fortStarving: false), 1f);
    }

    [TestMethod]
    public void WallHitChance_AShotOfAnAiCampAtAWall_HitsTheShare_AndAnyOtherKeepsTheEnginesChance()
    {
        Assert.AreEqual(0.58f * 0.12f, Make().WallHitChance(0.58f, true), 0.00001f);
        Assert.AreEqual(0.58f, Make().WallHitChance(0.58f, false), 0.00001f);
        Assert.AreEqual(0.58f, Make(wallHits: 1f).WallHitChance(0.58f, true), 0.00001f);
        Assert.AreEqual(0f, Make(wallHits: 0f).WallHitChance(0.58f, true), 0.00001f);
    }

    [TestMethod]
    public void RationRefund_BesiegedTown_ReturnsTheWaivedShareWithBothFactors()
    {
        var facts = new TownRationFacts(true, 4500f, 45, 0.95f, 0.80f);

        float expected = (1f - 0.25f) * 4500f / 45f * 0.95f * 0.80f;

        Assert.AreEqual(expected, Make().RationRefund(facts), 0.0001f);
        Assert.AreEqual(57f, expected, 0.0001f);
    }

    [TestMethod]
    public void RationRefund_CastleOrNoSiege_IsZero()
    {
        Assert.AreEqual(0f, Make().RationRefund(default), 0.0001f);
        Assert.AreEqual(0f, Make().RationRefund(new TownRationFacts(false, 4500f, 45, 1f, 1f)), 0.0001f);
    }

    [DataTestMethod]
    [DataRow(false, 0f, 75f)]
    [DataRow(false, 0.5f, 87.5f)]
    [DataRow(true, 0f, 0f)]
    [DataRow(true, 0.5f, 50f)]
    public void RationRefund_TheHomelandCutTakesItsShareOfWhatThePeopleStillEat(bool castle, float cut, float expected) =>
        Assert.AreEqual(expected, Make().RationRefund(new TownRationFacts(true, 4500f, 45, 1f, 1f, castle, cut)), 0.0001f);

    [TestMethod]
    public void RationRefund_TheHomelandCutHoldsWithTheTownRationOff() =>
        Assert.AreEqual(50f, Make(ration: 1f).RationRefund(new TownRationFacts(true, 4500f, 45, 1f, 1f, false, 0.5f)), 0.0001f);

    [TestMethod]
    public void IsStarvingOnRation_AHomelandFort_HasTheLimitOfItsSmallerMeal()
    {
        var castle = new TownRationFacts(true, 900f, 45, 1f, 1f, true, 0.5f);

        Assert.IsFalse(Make().IsStarvingOnRation(-10f, castle), "half of 20 is the people's meal, the garrison eats nothing");
        Assert.IsTrue(Make().IsStarvingOnRation(-11f, castle), "the garrison lacks one food a day");
        Assert.IsFalse(Make().IsStarvingOnRation(-11f, new TownRationFacts(true, 900f, 45, 1f, 1f, true, 0f)), "no cut: the engine's own rule decides");
    }

    [TestMethod]
    public void RationRefund_RationOne_IsZero()
    {
        Assert.AreEqual(0f, Make(ration: 1f).RationRefund(new TownRationFacts(true, 4500f, 45, 1f, 1f)), 0.0001f);
    }

    [TestMethod]
    [DataRow(4500f, 0, 1f, 1f)]
    [DataRow(4500f, -1, 1f, 1f)]
    [DataRow(Nan, 45, 1f, 1f)]
    [DataRow(4500f, 45, Nan, 1f)]
    [DataRow(4500f, 45, 1f, float.PositiveInfinity)]
    public void RationRefund_BadDivisorOrNotFiniteInput_IsZero(float prosperity, int divisor, float population, float consumption)
    {
        Assert.AreEqual(0f, Make().RationRefund(new TownRationFacts(true, prosperity, divisor, population, consumption)), 0.0001f);
    }

    [DataTestMethod]
    [DataRow(Nan)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void AHomelandCutThatIsNotFinite_GivesNoRefund_AndLeavesTheStarvingTestToTheEngine(float cut)
    {
        var facts = new TownRationFacts(true, 4500f, 45, 1f, 1f, false, cut);

        Assert.AreEqual(0f, Make().RationRefund(facts), 0.0001f);
        Assert.IsFalse(Make().IsStarvingOnRation(-500f, facts));
    }

    private static TownRationFacts Besieged(float prosperity, int divisor, float population = 1f, float consumption = 1f) =>
        new TownRationFacts(true, prosperity, divisor, population, consumption);

    [TestMethod]
    public void IsStarvingOnRation_AFedTownWithReducedConsumption_TakesTheSameFactorsAsItsMeal()
    {
        var facts = Besieged(4500f, 45, 0.95f, 0.80f);
        float meal = 0.25f * 4500f / 45f * 0.95f * 0.80f;

        Assert.AreEqual(19f, meal, 0.0001f);
        Assert.IsFalse(Make().IsStarvingOnRation(-meal, facts), "the people eat exactly their ration");
        Assert.IsTrue(Make().IsStarvingOnRation(-meal - 1f, facts), "the garrison lacks one food a day");
        Assert.IsFalse(Make().IsStarvingOnRation(-meal - 1f, Besieged(4500f, 45)), "without the factors the limit is 25");
    }

    [TestMethod]
    public void IsStarvingOnRation_NoBesiegedTown_IsFalse()
        => Assert.IsFalse(Make().IsStarvingOnRation(-500f, new TownRationFacts(false, 4500f, 45, 1f, 1f)));

    [TestMethod]
    public void IsStarvingOnRation_FoodChangeBelowTheRationedTerm_IsTrue()
    {
        Assert.IsTrue(Make().IsStarvingOnRation(-41.2f, Besieged(4210f, 45)));
    }

    [TestMethod]
    public void IsStarvingOnRation_AtOrAboveTheTerm_IsFalse()
    {
        float term = 0.25f * 4500f / 45f;

        Assert.IsFalse(Make().IsStarvingOnRation(-term, Besieged(4500f, 45)), "the edge is strict, as in the engine");
        Assert.IsFalse(Make().IsStarvingOnRation(-term + 1f, Besieged(4500f, 45)));
        Assert.IsTrue(Make().IsStarvingOnRation(-term - 1f, Besieged(4500f, 45)));
    }

    [TestMethod]
    public void IsStarvingOnRation_RationOneOrNotFinite_IsFalse()
    {
        Assert.IsFalse(Make(ration: 1f).IsStarvingOnRation(-500f, Besieged(4500f, 45)));
        Assert.IsFalse(Make().IsStarvingOnRation(Nan, Besieged(4500f, 45)));
        Assert.IsFalse(Make().IsStarvingOnRation(-500f, Besieged(Nan, 45)));
        Assert.IsFalse(Make().IsStarvingOnRation(-500f, Besieged(4500f, 0)));
        Assert.IsFalse(Make().IsStarvingOnRation(-500f, Besieged(4500f, 45, Nan)));
        Assert.IsFalse(Make().IsStarvingOnRation(-500f, Besieged(4500f, 45, 1f, float.NegativeInfinity)));
    }

    [TestMethod]
    public void StoreLimits_CastleTotalIsUnchanged_TownTotalGainsTheBonus()
    {
        var sut = Make(bonus: 900);

        Assert.AreEqual(1200, sut.TownStoreBase(300), "a town gets 300 + 900");
        Assert.AreEqual(-750, sut.CastleStoreBonus(150));
        Assert.AreEqual(450, sut.TownStoreBase(300) + sut.CastleStoreBonus(150), "a castle keeps 300 + 150");
    }

    [TestMethod]
    public void StoreLimits_BonusZero_ChangesNothing()
    {
        var sut = Make(bonus: 0);

        Assert.AreEqual(300, sut.TownStoreBase(300));
        Assert.AreEqual(150, sut.CastleStoreBonus(150));
    }

    [TestMethod]
    [DataRow(0f)]
    [DataRow(0.2f)]
    [DataRow(-0.15f)]
    [DataRow(-0.9f)]
    public void ForageFactor_ScalesTheFrameThatIsThere(float sum)
    {
        var sut = Make(forage: 0.55f);

        float factor = sut.ForageFactor(true, sum);

        float frame = 1f + sum;
        Assert.AreEqual(frame * 0.45f, frame + factor, 0.0001f);
    }

    [TestMethod]
    public void ForageFactor_NotForagingOrZeroConfigOrNotFinite_IsZero()
    {
        Assert.AreEqual(0f, Make().ForageFactor(false, 0f));
        Assert.AreEqual(0f, Make(forage: 0f).ForageFactor(true, 0f));
        Assert.AreEqual(0f, Make().ForageFactor(true, Nan));
        Assert.AreEqual(0f, Make().ForageFactor(true, -1f));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ApplyForage_AfterARelief_MultipliesTheReducedFrame()
    {
        var sut = Make(forage: 0.55f);
        var number = new ExplainedNumber(-100f);
        number.AddFactor(-0.9f);

        sut.ApplyForage(true, ref number);

        Assert.AreEqual(-100f * 0.10f * 0.45f, number.ResultNumber, 0.001f);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ApplyForage_NotForaging_LeavesTheNumber()
    {
        var number = new ExplainedNumber(-100f);

        Make().ApplyForage(false, ref number);

        Assert.AreEqual(-100f, number.ResultNumber, 0.001f);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ApplyRation_BesiegedTown_AddsTheRefund()
    {
        var number = new ExplainedNumber(-100f);

        Make().ApplyRation(new TownRationFacts(true, 4500f, 45, 1f, 1f), ref number);

        Assert.AreEqual(-100f + 75f, number.ResultNumber, 0.001f);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ApplyRation_NoSiege_LeavesTheNumber()
    {
        var number = new ExplainedNumber(-100f);

        Make().ApplyRation(default, ref number);

        Assert.AreEqual(-100f, number.ResultNumber, 0.001f);
    }

    [TestMethod]
    public void IsStarvingOnRation_FreeGarrisonRoundingOnly_IsFalse()
    {
        var sut = Make();
        int roundedBelow = 0;
        for (int prosperity = 1000; prosperity <= 9000; prosperity++)
        {
            float foodChange = -(prosperity / 45f) + sut.RationRefund(new TownRationFacts(true, prosperity, 45, 1f, 1f));
            float limit = 0.25f * prosperity / 45f;
            if (foodChange < -limit)
                roundedBelow++;
            Assert.IsFalse(sut.IsStarvingOnRation(foodChange, Besieged(prosperity, 45)), $"prosperity {prosperity}: equal by algebra, rounding only");
        }

        Assert.IsTrue(roundedBelow > 0, "the set must hold values where float32 rounding puts the food change under the limit");
    }

    [TestMethod]
    public void IsStarvingOnRation_BelowTheLimitByMoreThanTheMargin_IsTrue()
    {
        float limit = 0.25f * 4500f / 45f;

        Assert.IsTrue(Make().IsStarvingOnRation(-limit - 0.05f, Besieged(4500f, 45)));
        Assert.IsFalse(Make().IsStarvingOnRation(-limit - 0.005f, Besieged(4500f, 45)));
    }
}
