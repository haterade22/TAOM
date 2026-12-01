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

    // ---- the loader and the validator ----

    [TestMethod]
    public void Marksman_OnAFunctionRow_LoadsBothPercents_AndAMissingOneIsZero()
    {
        var config = LoadFunction("\"marksman\": { \"reloadPercent\": 8 }");

        Assert.AreEqual(0, config.SkippedRows);
        var row = config.Functions[TroopRoleFunction.Bowman].Marksman!;
        Assert.AreEqual(8f, row.ReloadPercent, Delta);
        Assert.AreEqual(0f, row.AccuracyPercent, Delta);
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

    // ---- the builder ----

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
}
