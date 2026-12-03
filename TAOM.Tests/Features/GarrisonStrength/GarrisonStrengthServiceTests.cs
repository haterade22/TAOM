using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Features.GarrisonStrength;

namespace TAOM.Tests.Features.GarrisonStrength;

[TestClass]
public class GarrisonStrengthServiceTests
{
    private const float Tol = 0.0001f;

    private GarrisonStrengthConfig _config = null!;
    private GarrisonStrengthService _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _config = new GarrisonStrengthConfig { Enabled = true };
        _sut = Build(_config);
    }

    private static GarrisonStrengthService Build(GarrisonStrengthConfig config)
    {
        var provider = Substitute.For<IGarrisonStrengthConfigProvider>();
        provider.GetConfig().Returns(config);
        return new GarrisonStrengthService(provider);
    }

    [TestMethod]
    public void Enabled_FollowsTheConfig()
    {
        Assert.IsTrue(_sut.Enabled);
        Assert.IsFalse(Build(new GarrisonStrengthConfig()).Enabled);
    }

    [DataTestMethod]
    [DataRow(FortTier.Standard, 0.3f)]
    [DataRow(FortTier.Key, 0.5f)]
    [DataRow(FortTier.Crown, 0.85f)]
    public void LimitBonus_IsTheConfigBonusOfTheRank(FortTier tier, float expected) =>
        Assert.AreEqual(expected, _sut.LimitBonus(tier), Tol);

    [TestMethod]
    public void LimitBonus_RisesWithTheRank() =>
        Assert.IsTrue(_sut.LimitBonus(FortTier.Standard) < _sut.LimitBonus(FortTier.Key) && _sut.LimitBonus(FortTier.Key) < _sut.LimitBonus(FortTier.Crown));

    [TestMethod]
    public void LimitBonus_ReadsTheConfigPerRank()
    {
        _config.LimitBonusStandard = 0.1f;
        _config.LimitBonusKey = 0.2f;
        _config.LimitBonusCrown = 0.3f;

        Assert.AreEqual(0.1f, _sut.LimitBonus(FortTier.Standard), Tol);
        Assert.AreEqual(0.2f, _sut.LimitBonus(FortTier.Key), Tol);
        Assert.AreEqual(0.3f, _sut.LimitBonus(FortTier.Crown), Tol);
    }

    [DataTestMethod]
    [DataRow(FortTier.Standard, 260f)]
    [DataRow(FortTier.Key, 300f)]
    [DataRow(FortTier.Crown, 370f)]
    [TestCategory("RequiresGame")]
    public void ApplyLimit_AddsTheRankFactor_ToTheBase(FortTier tier, float expected)
    {
        var limit = new ExplainedNumber(200f);

        _sut.ApplyLimit(tier, ref limit);

        Assert.AreEqual(expected, limit.ResultNumber, 0.01f);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ApplyLimit_ABonusOfZero_AddsNothing()
    {
        _config.LimitBonusStandard = 0f;
        var limit = new ExplainedNumber(200f);

        _sut.ApplyLimit(FortTier.Standard, ref limit);

        Assert.AreEqual(0f, limit.SumOfFactors, 0f);
    }

    [TestMethod]
    public void WageFactor_NoOtherFactor_IsTheConfigRelief() => Assert.AreEqual(-0.45f, _sut.WageFactor(0f), Tol);

    [TestMethod]
    public void WageFactor_Erebor_KeepsTheFullReliefAndTheMultiplierAtThirty()
    {
        float factor = _sut.WageFactor(-0.25f);

        Assert.AreEqual(-0.45f, factor, Tol);
        Assert.AreEqual(0.30f, 1f + -0.25f + factor, Tol);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ApplyWage_Erebor_PaysThirtyPercentOfTheBase()
    {
        var wage = new ExplainedNumber(100f);
        wage.AddFactor(-0.25f);

        _sut.ApplyWage(ref wage);

        Assert.AreEqual(-0.70f, wage.SumOfFactors, Tol);
        Assert.AreEqual(30f, wage.ResultNumber, 0.01f);
    }

    [DataTestMethod]
    [DataRow(-0.5f, -0.3f)]
    [DataRow(-0.6f, -0.2f)]
    [DataRow(-0.7f, -0.1f)]
    [DataRow(-0.8f, 0f)]
    [DataRow(-0.95f, 0f)]
    [DataRow(-1f, 0f)]
    [DataRow(-3f, 0f)]
    public void WageFactor_NeverTakesTheMultiplierBelowTheFloor(float existing, float expected) =>
        Assert.AreEqual(expected, _sut.WageFactor(existing), Tol);

    [TestMethod]
    public void WageFactor_AnySumOfFactors_LeavesAPositiveMultiplier_UnlessItWasAlreadyThere()
    {
        for (float sum = -3f; sum <= 3f; sum += 0.01f)
        {
            float after = 1f + sum + _sut.WageFactor(sum);

            if (1f + sum > 0.2f)
                Assert.IsTrue(after >= 0.2f - Tol, "sum " + sum + " gave " + after);
            else
                Assert.AreEqual(1f + sum, after, Tol, "a multiplier already at or under the floor is left alone: sum " + sum);
        }
    }

    [TestMethod]
    public void WageFactor_NeverRaisesTheMultiplier()
    {
        for (float sum = -3f; sum <= 3f; sum += 0.05f)
            Assert.IsTrue(_sut.WageFactor(sum) <= 0f, "sum " + sum);
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void WageFactor_NonFiniteSum_IsZero(float sum) => Assert.AreEqual(0f, _sut.WageFactor(sum), 0f);

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ApplyWage_AReliefOfZero_AddsNothing()
    {
        _config.WageRelief = 0f;
        var wage = new ExplainedNumber(100f);

        _sut.ApplyWage(ref wage);

        Assert.AreEqual(0f, wage.SumOfFactors, 0f);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void ApplyWage_AZeroBase_StaysZero()
    {
        var wage = new ExplainedNumber(0f);

        _sut.ApplyWage(ref wage);

        Assert.AreEqual(0f, wage.ResultNumber, 0f);
    }

    [DataTestMethod]
    [DataRow(0f, 1f)]
    [DataRow(0.2f, 1.25f)]
    [DataRow(0.45f, 1.818182f)]
    [DataRow(0.8f, 5f)]
    public void MenPerWage_IsTheMenThatTheReliefPaysWithTheWageOfOne(float relief, float expected)
    {
        _config.WageRelief = relief;

        Assert.AreEqual(expected, _sut.MenPerWage, Tol);
    }

    [TestMethod]
    public void MenPerWage_TimesTheReducedWage_IsOne_SoTheLordsKeepTheMenThatTheSameGoldPaysFor() =>
        Assert.AreEqual(1f, _sut.MenPerWage * (1f + _sut.WageFactor(0f)), Tol);

    [DataTestMethod]
    [DataRow(0, 0)]
    [DataRow(-30, -30)]
    [DataRow(2, 0)]
    [DataRow(3, 1)]
    [DataRow(99, 40)]
    [DataRow(245, 99)]
    public void TakeWish_FallsByTheEnginesOwnPower_SoTheLordTakesNoMoreForTheMenTheReliefPays(int wish, int expected) =>
        Assert.AreEqual(expected, _sut.TakeWish(wish));

    [DataTestMethod]
    [DataRow(0, 500f, true)]
    [DataRow(299, 500f, true)]
    [DataRow(300, 500f, false)]
    [DataRow(301, 500f, false)]
    [DataRow(599, 1000f, true)]
    [DataRow(600, 1000f, false)]
    [DataRow(209, 350f, true)]
    [DataRow(210, 350f, false)]
    [DataRow(1200, 1000f, false)]
    public void BelowLevyShare_AtExactlyTheShareOfTheLimit_IsFalse_BelowItIsTrue(int men, float limit, bool expected) =>
        Assert.AreEqual(expected, _sut.BelowLevyShare(men, limit));

    [TestMethod]
    public void BelowLevyShare_TheShareComesFromTheConfig_AndTheSwitchDoesNotMatter()
    {
        var full = Build(new GarrisonStrengthConfig { Enabled = false, RecruitUpToShareOfLimit = 1f });
        Assert.IsTrue(full.BelowLevyShare(499, 500f));
        Assert.IsFalse(full.BelowLevyShare(500, 500f));
        Assert.IsFalse(Build(new GarrisonStrengthConfig { RecruitUpToShareOfLimit = 0f }).BelowLevyShare(0, 500f));
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(0f)]
    [DataRow(-5f)]
    public void BelowLevyShare_ALimitThatIsNotPositiveAndFinite_IsFalse(float limit) => Assert.IsFalse(_sut.BelowLevyShare(0, limit));

    [DataTestMethod]
    [DataRow(0.1f, true)]
    [DataRow(0f, false)]
    [DataRow(-0.01f, false)]
    [DataRow(-40f, false)]
    [DataRow(float.NaN, false)]
    [DataRow(float.PositiveInfinity, false)]
    [DataRow(float.NegativeInfinity, false)]
    public void HasFoodSurplus_OnlyAFiniteChangeAboveZero(float foodChange, bool expected) =>
        Assert.AreEqual(expected, GarrisonStrengthService.HasFoodSurplus(foodChange));

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void AddLevy_IsTheConfiguredCountOfTheCastleOrTheTown_BesideTheGrowthThatIsThere()
    {
        _config.DailyRecruitsCastle = 4;
        _config.DailyRecruitsTown = 7;
        var castle = new ExplainedNumber(2f);
        var town = new ExplainedNumber(2f);

        _sut.AddLevy(false, ref castle);
        _sut.AddLevy(true, ref town);

        Assert.AreEqual(6f, castle.ResultNumber, 0f);
        Assert.AreEqual(9f, town.ResultNumber, 0f);
    }

    [DataTestMethod]
    [DataRow(FortTier.Standard, 1f, 1f)]
    [DataRow(FortTier.Key, 1f, 1.25f)]
    [DataRow(FortTier.Crown, 1f, 1.6f)]
    [DataRow(FortTier.Standard, 4f, 2f)]
    [DataRow(FortTier.Key, 4f, 2.5f)]
    [DataRow(FortTier.Crown, 4f, 3.2f)]
    [DataRow(FortTier.Standard, 9f, 3f)]
    public void RawWeight_IsTheTermToTheExponent_TimesTheRankWeight(FortTier tier, float term, float expected) =>
        Assert.AreEqual(expected, _sut.RawWeight(tier, term), Tol);

    [TestMethod]
    public void RawWeight_ExponentZero_IgnoresTheTerm()
    {
        _config.WeightExponent = 0f;

        Assert.AreEqual(1f, _sut.RawWeight(FortTier.Standard, 3f), Tol);
        Assert.AreEqual(1.6f, _sut.RawWeight(FortTier.Crown, 3f), Tol);
    }

    [TestMethod]
    public void RawWeight_ExponentOne_IsTheTermItself()
    {
        _config.WeightExponent = 1f;

        Assert.AreEqual(2.5f, _sut.RawWeight(FortTier.Standard, 2.5f), Tol);
    }

    [TestMethod]
    public void RawWeight_ReadsTheRankWeightsFromTheConfig()
    {
        _config.WeightKey = 2f;
        _config.WeightCrown = 3f;

        Assert.AreEqual(2f, _sut.RawWeight(FortTier.Key, 1f), Tol);
        Assert.AreEqual(3f, _sut.RawWeight(FortTier.Crown, 1f), Tol);
    }

    [TestMethod]
    public void RawWeight_CrownAboveKeyAboveStandard_AtEqualExposure()
    {
        float standard = _sut.RawWeight(FortTier.Standard, 2f);
        float key = _sut.RawWeight(FortTier.Key, 2f);
        float crown = _sut.RawWeight(FortTier.Crown, 2f);

        Assert.IsTrue(standard < key && key < crown, standard + " " + key + " " + crown);
    }

    [TestMethod]
    public void RawWeight_AFrontFortAboveAnInlandFort_AtEqualRank()
    {
        Assert.IsTrue(_sut.RawWeight(FortTier.Standard, 3f) > _sut.RawWeight(FortTier.Standard, 1f));
    }

    [TestMethod]
    public void RawWeight_EveryLegalConfigAndTerm_IsFiniteAndAtLeastOne()
    {
        _config.WeightExponent = 2f;
        _config.WeightCrown = 5f;

        foreach (FortTier tier in Enum.GetValues(typeof(FortTier)))
            foreach (float term in new[] { 1f, 3f, 11f })
                Assert.IsTrue(_sut.RawWeight(tier, term) >= 1f && _sut.RawWeight(tier, term) <= 605f, tier + " " + term);
    }

    [TestMethod]
    public void RawWeight_AgreesWithTheLadderOnTheTermAtTheFront()
    {
        var ladderConfig = new TAOM.Features.ArmyTargeting.ArmyTargetingConfig();
        var provider = Substitute.For<TAOM.Features.ArmyTargeting.IArmyTargetingConfigProvider>();
        provider.GetConfig().Returns(ladderConfig);
        var ladder = new TargetLadderService(provider, Substitute.For<IFortValueProvider>());

        float front = ladder.StrategicTerm(0f);
        float inland = ladder.StrategicTerm(3f);

        Assert.AreEqual(3f, front, Tol);
        Assert.AreEqual(1f, inland, Tol);
        Assert.IsTrue(_sut.RawWeight(FortTier.Standard, front) > _sut.RawWeight(FortTier.Standard, inland));
        Assert.AreEqual(1f, _sut.RawWeight(FortTier.Standard, ladder.StrategicTerm(float.NaN)), Tol, "an exposure that cannot be read counts as inland");
    }
}
