using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The marksman trait (#1649): a ranged troop's reload speed and missile spread. The loader, the validator, the merge, the builder and the arithmetic.
// None of them reads the shipped file.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class MarksmanTraitTests
{
    private const float Delta = 0.0001f;
    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();

    private string _tempDir = null!;
    private string _configDir = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesMarksman_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_tempDir);
        _sut = new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private TroopRolesConfig LoadFunction(string traits)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ \"functions\": { \"bowman\": { " + traits + " } } }");
        return _sut.GetConfig();
    }

    private static TraitSet Set(float reload, float accuracy) =>
        new TraitSet { Marksman = new MarksmanRow { ReloadPercent = reload, AccuracyPercent = accuracy } };

    private static TraitSet Range(float range, float reload = 0f) =>
        new TraitSet { Marksman = new MarksmanRow { ReloadPercent = reload, RangePercent = range } };

    // ---- the loader and the validator ----

    [TestMethod]
    public void Marksman_OnAFunctionRow_LoadsTheRangePercent()
    {
        var config = LoadFunction("\"marksman\": { \"reloadPercent\": 8, \"rangePercent\": 8 }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(8f, config.Functions[TroopRoleFunction.Bowman].Marksman!.RangePercent, Delta);
    }

    [DataTestMethod]
    [DataRow(MarksmanMath.RangeMin, true)]
    [DataRow(MarksmanMath.RangeMax, true)]
    [DataRow(MarksmanMath.RangeMin - 1f, false)]
    [DataRow(MarksmanMath.RangeMax + 1f, false)]
    [DataRow(float.NaN, false)]
    [DataRow(float.PositiveInfinity, false)]
    public void TheValidator_HoldsTheRangePercentToItsLimits_AndNeverBelowZero_BecauseItIsABonus(float range, bool fine)
    {
        var problem = TraitValidator.Problem(Range(range));

        Assert.AreEqual(fine, problem == null, problem);
        if (!fine)
            StringAssert.StartsWith(problem!, "marksman.rangePercent must be a number from 0 to 50");
    }

    [TestMethod]
    public void Marksman_OnAFunctionRow_LoadsBothPercents_AndAMissingOneIsZero()
    {
        var config = LoadFunction("\"marksman\": { \"reloadPercent\": 8 }");

        Assert.AreEqual(0, config.SkippedRows);
        var row = config.Functions[TroopRoleFunction.Bowman].Marksman!;
        Assert.AreEqual(8f, row.ReloadPercent, Delta);
        Assert.AreEqual(0f, row.AccuracyPercent, Delta);
        Assert.AreEqual(0f, row.RangePercent, Delta);
    }

    [TestMethod]
    public void Marksman_OnAFunctionRow_LoadsTheAccuracyPercentAndANegativeReload()
    {
        var both = LoadFunction("\"marksman\": { \"reloadPercent\": -5, \"accuracyPercent\": 15 }").Functions[TroopRoleFunction.Bowman].Marksman!;
        Assert.AreEqual(-5f, both.ReloadPercent, Delta);
        Assert.AreEqual(15f, both.AccuracyPercent, Delta);
    }

    [DataTestMethod]
    [DataRow(MarksmanMath.ReloadMin, 0f, true)]
    [DataRow(MarksmanMath.ReloadMax, 0f, true)]
    [DataRow(MarksmanMath.ReloadMin - 1f, 0f, false)]
    [DataRow(MarksmanMath.ReloadMax + 1f, 0f, false)]
    [DataRow(0f, MarksmanMath.AccuracyMin, true)]
    [DataRow(0f, MarksmanMath.AccuracyMax, true)]
    [DataRow(0f, MarksmanMath.AccuracyMin - 1f, false)]
    [DataRow(0f, MarksmanMath.AccuracyMax + 1f, false)]
    [DataRow(float.NaN, 0f, false)]
    [DataRow(0f, float.PositiveInfinity, false)]
    public void TheValidator_HoldsEachPercentToItsLimits_AndRefusesANumberThatIsNone(float reload, float accuracy, bool fine)
    {
        Assert.AreEqual(fine, TraitValidator.Problem(Set(reload, accuracy)) == null);
    }

    [TestMethod]
    public void AnEntryWithADynamicCondition_MayNotCarryIt_BecauseTheStatIsNotAskedAtEachUse()
    {
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Set(8f, 0f))!, "Marksman cannot be in an entry with a dynamic condition");
    }

    // ---- the merge ----

    [TestMethod]
    public void Combine_AddsThePercentsOfBothRows_EachScaledByItsFactor()
    {
        var merged = TraitMerge.Combine(Set(10f, 20f), 1.5f, Set(4f, 0f), 1f).Marksman!;

        Assert.AreEqual(19f, merged.ReloadPercent, Delta);
        Assert.AreEqual(30f, merged.AccuracyPercent, Delta);
    }

    [TestMethod]
    public void Combine_WithNoRowOnEitherSide_HasNone_AndReplaceTakesTheOverridesWhole()
    {
        Assert.IsNull(TraitMerge.Combine(new TraitSet(), 1f, new TraitSet(), 1f).Marksman);
        Assert.AreEqual(8f, TraitMerge.Combine(Set(8f, 0f), 1f, null, 1f).Marksman!.ReloadPercent, Delta);
        var replaced = TraitMerge.Replace(Set(8f, 15f), Set(3f, 0f)).Marksman!;
        Assert.AreEqual(3f, replaced.ReloadPercent, Delta);
        Assert.AreEqual(0f, replaced.AccuracyPercent, Delta);
        Assert.AreEqual(8f, TraitMerge.Replace(Set(8f, 15f), new TraitSet()).Marksman!.ReloadPercent, Delta);
    }

    // A member-level test on purpose: TraitSetCompletenessTests proves only that the row survives a merge, so a member left out of MarksmanOf would pass it.
    [TestMethod]
    public void Combine_AddsTheRangePercentOfBothRows_EachScaledByItsFactor()
    {
        Assert.AreEqual(12f, TraitMerge.Combine(Range(8f), 1.5f, null, 1f).Marksman!.RangePercent, Delta, "a legendary longbowman");
        Assert.AreEqual(14.4f, TraitMerge.Combine(Range(8f), 1.3f, Range(4f), 1f).Marksman!.RangePercent, Delta);
        Assert.AreEqual(0f, TraitMerge.Combine(Set(8f, 0f), 1.5f, null, 1f).Marksman!.RangePercent, Delta, "a row with none");
    }

    [TestMethod]
    public void Replace_AnOverrideMarksmanRowWithoutARangePercent_DropsTheBasesRange()
    {
        var replaced = TraitMerge.Replace(Range(8f, reload: 8f), Set(10f, 0f)).Marksman!;

        Assert.AreEqual(10f, replaced.ReloadPercent, Delta);
        Assert.AreEqual(0f, replaced.RangePercent, Delta, "an override that names marksman replaces the row whole");
        Assert.AreEqual(8f, TraitMerge.Replace(Range(8f), new TraitSet()).Marksman!.RangePercent, Delta);
    }

    // ---- the builder ----

    [TestMethod]
    public void TheBuilder_BoundsTheRangePercent_AndBuildsATraitForARowThatHasOnlyIt()
    {
        var only = TroopTraitsBuilder.Build(Range(8f), NoRaces);
        Assert.AreEqual(8f, only.Marksman!.RangePercent, Delta);
        Assert.AreEqual(0f, only.Marksman.ReloadPercent, Delta);
        Assert.IsFalse(only.IsEmpty);

        Assert.AreEqual(MarksmanMath.RangeMax, TroopTraitsBuilder.Build(Range(60f), NoRaces).Marksman!.RangePercent, Delta, "50 at a legendary tier is 75: held to the limit");
        Assert.AreEqual(0f, TroopTraitsBuilder.Build(Range(-5f, reload: 8f), NoRaces).Marksman!.RangePercent, Delta, "a bonus is never below zero");
        Assert.AreEqual(0f, TroopTraitsBuilder.Build(Range(float.NaN, reload: 8f), NoRaces).Marksman!.RangePercent, Delta);
        Assert.IsNull(TroopTraitsBuilder.Build(Range(float.NaN), NoRaces).Marksman, "a percent that is no number builds as zero");
        Assert.IsNull(TroopTraitsBuilder.Build(Range(-5f), NoRaces).Marksman);
        Assert.IsNull(TroopTraitsBuilder.Build(Range(0f), NoRaces).Marksman, "a row of three zeros");
    }

    [TestMethod]
    public void TheBuilder_GivesTheTrait_BoundToTheLimits_AndNoneForARowOfZeros()
    {
        var traits = TroopTraitsBuilder.Build(Set(8f, 15f), NoRaces);
        Assert.AreEqual(8f, traits.Marksman!.ReloadPercent, Delta);
        Assert.AreEqual(15f, traits.Marksman.AccuracyPercent, Delta);
        Assert.IsFalse(traits.IsEmpty, "a troop whose only trait is this one still has a profile");

        var bound = TroopTraitsBuilder.Build(Set(900f, 900f), NoRaces).Marksman!;
        Assert.AreEqual(MarksmanMath.ReloadMax, bound.ReloadPercent, Delta);
        Assert.AreEqual(MarksmanMath.AccuracyMax, bound.AccuracyPercent, Delta);

        var low = TroopTraitsBuilder.Build(Set(-900f, -900f), NoRaces).Marksman!;
        Assert.AreEqual(MarksmanMath.ReloadMin, low.ReloadPercent, Delta);
        Assert.AreEqual(MarksmanMath.AccuracyMin, low.AccuracyPercent, Delta);
        Assert.IsNull(TroopTraitsBuilder.Build(Set(float.NaN, float.NaN), NoRaces).Marksman, "a percent that is no number builds as zero");
        Assert.IsNull(TroopTraitsBuilder.Build(Set(0f, 0f), NoRaces).Marksman);
        Assert.IsNull(TroopTraitsBuilder.Build(new TraitSet(), NoRaces).Marksman);
    }

    // ---- the arithmetic ----

    [TestMethod]
    public void Reload_IsTheEnginesSpeedTimesOnePlusThePercent()
    {
        Assert.AreEqual(1.08f, MarksmanMath.Reload(1f, 8f), Delta);
        Assert.AreEqual(0.465f, MarksmanMath.Reload(0.93f, -50f), Delta);
        Assert.AreEqual(0.93f, MarksmanMath.Reload(0.93f, 0f), Delta);
    }

    [TestMethod]
    public void Spread_IsTheEnginesValueTimesOneLessThePercent_AndNeverBelowZero()
    {
        Assert.AreEqual(0.0085f, MarksmanMath.Spread(0.01f, 15f), Delta);
        Assert.AreEqual(0.02f, MarksmanMath.Spread(0.01f, -100f), Delta);
        Assert.AreEqual(0f, MarksmanMath.Spread(0.01f, 250f), Delta);
        Assert.AreEqual(0.01f, MarksmanMath.Spread(0.01f, 0f), Delta);
    }

    [DataTestMethod]
    [DataRow(float.NaN, 8f)]
    [DataRow(1f, float.NaN)]
    [DataRow(float.PositiveInfinity, 8f)]
    [DataRow(1f, float.PositiveInfinity)]
    public void AValueOrAPercentThatIsNoNumber_LeavesTheEnginesValueAsItIs(float value, float percent)
    {
        Assert.AreEqual(value, MarksmanMath.Reload(value, percent));
        Assert.AreEqual(value, MarksmanMath.Spread(value, percent));
    }

    [DataTestMethod]
    [DataRow(0.01f, 0.008f, 8f)]
    [DataRow(0.01f, 0.008f, 12f)]
    [DataRow(0.0103f, 0.008f, 10.4f)]
    [DataRow(0f, 0.008f, 12f)]
    public void RangeShift_IsTheShareOfTheAiErrorThatBringsTheSumTheRangeReadsToTheSumOverOnePlusThePercent(float inaccuracy, float aiError, float percent)
    {
        var shift = MarksmanMath.RangeShift(inaccuracy, aiError, percent);

        Assert.IsTrue(shift > 0f && shift < aiError, "shift " + shift);
        Assert.AreEqual((inaccuracy + aiError) / (1f + percent / 100f), inaccuracy + (aiError - shift), 1e-7f,
            "the engine's range is one fixed width over the tangent of half this sum, so the range grows by the percent");
    }

    [TestMethod]
    public void RangeShift_IsNeverMoreThanTheAiError_SoAWideBowGainsOnlyWhatThatErrorHolds()
    {
        Assert.AreEqual(0.004f, MarksmanMath.RangeShift(0.05f, 0.004f, 12f), "0.054 times 0.107 is 0.0058, above the 0.004 there is to move");
        Assert.AreEqual(0.008f, MarksmanMath.RangeShift(0.03f, 0.008f, 50f));
    }

    [DataTestMethod]
    [DataRow(0.01f, 0.008f, 0f, DisplayName = "no percent")]
    [DataRow(0.01f, 0.008f, -8f, DisplayName = "a percent below zero: the member is a bonus only")]
    [DataRow(0.01f, 0.008f, -200f, DisplayName = "a percent under minus 100, where the formula alone would give a share above zero")]
    [DataRow(0.01f, 0.008f, float.NaN, DisplayName = "a percent that is no number")]
    [DataRow(0.01f, 0.008f, float.PositiveInfinity, DisplayName = "an infinite percent, where the formula alone would move the whole error")]
    [DataRow(0.01f, 0.008f, float.NegativeInfinity, DisplayName = "a negative infinite percent")]
    [DataRow(0.01f, 0f, 12f, DisplayName = "no AI error to move")]
    [DataRow(0.01f, -0.002f, 12f, DisplayName = "an AI error below zero")]
    [DataRow(0.01f, float.NaN, 12f, DisplayName = "an AI error that is no number")]
    [DataRow(0.01f, float.PositiveInfinity, 12f, DisplayName = "an infinite AI error")]
    [DataRow(float.NaN, 0.008f, 12f, DisplayName = "a spread that is no number")]
    [DataRow(float.PositiveInfinity, 0.008f, 12f, DisplayName = "an infinite spread")]
    [DataRow(-0.05f, 0.008f, 12f, DisplayName = "a spread so far below zero that the sum is too")]
    public void RangeShift_IsZero_WhenThereIsNothingItMayMove(float inaccuracy, float aiError, float percent)
    {
        Assert.AreEqual(0f, MarksmanMath.RangeShift(inaccuracy, aiError, percent));
    }

    [TestMethod]
    public void ReachFactor_IsOnePlusThePercent_WhileTheSpreadSetsTheRange()
    {
        Assert.AreEqual(1.12f, MarksmanMath.ReachFactor(0.018f, 12f, 79f), 1e-6f, "0.018 times 79 is 1.42, above 1.12: the whole percent");
    }

    [TestMethod]
    public void ReachFactor_IsTheSumTimesTheSpeed_WhenThePercentWouldPassTheBowsSpeedFloor()
    {
        Assert.AreEqual(1.0625f, MarksmanMath.ReachFactor(0.01328125f, 12f, 80f), 1e-6f, "0.01328125 times 80 is 1.0625, under 1.12: the floor stops the gain there");
    }

    [DataTestMethod]
    [DataRow(0.008f, 12f, 108f, DisplayName = "0.008 times 108 is 0.86: the bow's speed sets the range")]
    [DataRow(0.015625f, 12f, 64f, DisplayName = "exactly one: the engine takes the floor at equality")]
    [DataRow(0.018f, 0f, 79f, DisplayName = "no percent")]
    [DataRow(0.018f, -8f, 79f, DisplayName = "a percent below zero")]
    [DataRow(0.018f, 12f, 0f, DisplayName = "no speed")]
    [DataRow(float.NaN, 12f, 79f, DisplayName = "a sum that is no number")]
    [DataRow(0.018f, float.NaN, 79f, DisplayName = "a percent that is no number")]
    [DataRow(0.018f, 12f, float.NaN, DisplayName = "a speed that is no number")]
    [DataRow(float.PositiveInfinity, 12f, 79f, DisplayName = "an infinite sum")]
    [DataRow(0.018f, 12f, float.PositiveInfinity, DisplayName = "an infinite speed")]
    public void ReachFactor_IsOne_WhenNoGainCanBeExpected(float spreadSumBefore, float percent, float missileSpeed)
    {
        Assert.AreEqual(1f, MarksmanMath.ReachFactor(spreadSumBefore, percent, missileSpeed));
    }

    [TestMethod]
    public void Gained_IsTrueOnlyForARangeThatGrewByMoreThanATenthOfAPercent()
    {
        Assert.IsTrue(MarksmanMath.Gained(101.1f, 113.2f));
        Assert.IsFalse(MarksmanMath.Gained(101.1f, 101.1f));
        Assert.IsFalse(MarksmanMath.Gained(101.1f, 101.15f), "under the step");
        Assert.IsFalse(MarksmanMath.Gained(113.2f, 101.1f));
        Assert.IsFalse(MarksmanMath.Gained(0f, 113.2f), "the engine gives a soldier with no missile weapon in hand a range of 0");
        Assert.IsFalse(MarksmanMath.Gained(float.NaN, 113.2f));
        Assert.IsFalse(MarksmanMath.Gained(101.1f, float.NaN));
        Assert.IsFalse(MarksmanMath.Gained(101.1f, float.PositiveInfinity));
    }
}
