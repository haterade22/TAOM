using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TAOM.Features.SiegeClock;

namespace TAOM.Tests.Features.SiegeClock;

[TestClass]
public class SiegeClockServiceTests
{
    private const float Nan = float.NaN;

    private static SiegeClockService Make(bool clock = true, float ration = 0.25f, int bonus = 900, float forage = 0.55f)
    {
        var provider = Substitute.For<ISiegeClockConfigProvider>();
        provider.GetConfig().Returns(new SiegeClockConfig
        {
            StarveClock = clock,
            TownSiegeRation = ration,
            TownFoodStockBonus = bonus,
            BesiegerSiegeForage = forage,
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
