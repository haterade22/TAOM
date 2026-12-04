using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.ArmyTargeting.Ladder;

[TestClass]
public class LadderConfigValidationTests
{
    private IModLogger _logger = null!;
    private ArmyTargetingConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _logger = Substitute.For<IModLogger>();
        _sut = new ArmyTargetingConfigProvider(Substitute.For<IPathService>(), _logger);
    }

    private static ArmyTargetingConfig WithLadder(Action<LadderConfig> edit)
    {
        var config = new ArmyTargetingConfig();
        edit(config.Ladder);
        return config;
    }

    private void AssertWarnedAndSummarized(string keyName)
    {
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s != null && s.Contains(keyName)));
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s != null && s.Contains("contained invalid values")));
    }

    [TestMethod]
    public void Defaults_CompiledValues_MatchSpecification()
    {
        var d = new LadderConfig();

        Assert.IsFalse(d.Enabled);
        Assert.AreEqual(0.25f, d.OverallScale);
        Assert.AreEqual(0.3f, d.ProductionExponent);
        Assert.AreEqual(2.0f, d.ExposureWeight);
        Assert.AreEqual(3.0f, d.ExposureRangeInTownGaps);
        Assert.AreEqual(8.0f, d.CrownMultiplier);
        Assert.AreEqual(2.5f, d.KeyMultiplier);
        Assert.AreEqual(4.5f, d.AttackTown);
        Assert.AreEqual(1.5f, d.AttackCastle);
        Assert.AreEqual(2.25f, d.StarveTown);
        Assert.AreEqual(2.0f, d.WeakCampFactor);
        Assert.AreEqual(0.35f, d.HomeSiegeWeakScale);
        Assert.AreEqual(2.5f, d.HomeSiegeWeakFullDays);
        Assert.AreEqual(5.0f, d.HomeSiegeWeakFadeDays);
        Assert.AreEqual(2.5f, d.RetakeTown);
        Assert.AreEqual(2.25f, d.RetakeCastle);
        Assert.AreEqual(3.5f, d.DefendTown);
        Assert.AreEqual(2.5f, d.DefendCastle);
        Assert.AreEqual(0.5f, d.VillageDefence);
        Assert.AreEqual(0.04f, d.CoveredReliefMultiplier);
        Assert.AreEqual(1.5f, d.AttackOdds);
        Assert.AreEqual(1.2f, d.RetakeOdds);
        Assert.AreEqual(1.0f, d.StarveTownOdds);
        Assert.AreEqual(0.5f, d.ReliefMinOdds);
        Assert.AreEqual(1.0f, d.CastleReliefMinOdds);
        Assert.AreEqual(1.25f, d.CoverOdds);
        Assert.AreEqual(2.0f, d.CastleJoinOdds);
        Assert.AreEqual(1.1f, d.DefenderOddsCap);
    }

    [TestMethod]
    public void Validate_ValidLadder_ChangesNothingAndWarnsNothing()
    {
        var result = _sut.Validate(new ArmyTargetingConfig());

        Assert.AreEqual(0.25f, result.Ladder.OverallScale);
        Assert.AreEqual(4.5f, result.Ladder.AttackTown);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void Validate_NullLadder_BecomesDefaultsWithoutWarning()
    {
        var config = new ArmyTargetingConfig { Ladder = null! };

        var result = _sut.Validate(config);

        Assert.IsNotNull(result.Ladder);
        Assert.IsFalse(result.Ladder.Enabled);
        Assert.AreEqual(0.25f, result.Ladder.OverallScale);
        Assert.AreEqual(8.0f, result.Ladder.CrownMultiplier);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    private static readonly (string Name, float Min, float Max)[] Ranges =
    {
        ("OverallScale", 0.01f, 10f),
        ("ProductionExponent", 0f, 2f),
        ("ExposureWeight", 0f, 10f),
        ("ExposureRangeInTownGaps", 0.1f, 10f),
        ("CrownMultiplier", 1f, 50f),
        ("KeyMultiplier", 1f, 50f),
        ("AttackTown", 0.01f, 50f),
        ("AttackCastle", 0.01f, 50f),
        ("StarveTown", 0.01f, 50f),
        ("WeakCampFactor", 0.1f, 2f),
        ("HomeSiegeWeakScale", 0.05f, 1f),
        ("HomeSiegeWeakFullDays", 0f, 8f),
        ("HomeSiegeWeakFadeDays", 0f, 8.02f),
        ("RetakeTown", 0.01f, 50f),
        ("RetakeCastle", 0.01f, 50f),
        ("DefendTown", 0.01f, 50f),
        ("DefendCastle", 0.01f, 50f),
        ("VillageDefence", 0.01f, 10f),
        ("CoveredReliefMultiplier", 0.001f, 1f),
        ("AttackOdds", 1f, 2f),
        ("RetakeOdds", 1f, 2f),
        ("StarveTownOdds", 0.75f, 2f),
        ("ReliefMinOdds", 0f, 1f),
        ("CastleReliefMinOdds", 0f, 2f),
        ("CoverOdds", 1f, 3f),
        ("CastleJoinOdds", 1f, 6f),
        ("DefenderOddsCap", 1f, 10f),
    };

    private static IEnumerable<object[]> GoodValues() => Ranges.SelectMany(r => new[]
    {
        new object[] { r.Name, r.Name == "HomeSiegeWeakFadeDays" ? 0.01f : r.Min },
        new object[] { r.Name, r.Max },
    });

    private static IEnumerable<object[]> BadValues() => Ranges.SelectMany(r => new[]
    {
        new object[] { r.Name, r.Min - 0.0005f },
        new object[] { r.Name, r.Max + 0.01f },
        new object[] { r.Name, float.NaN },
        new object[] { r.Name, float.PositiveInfinity },
            new object[] { r.Name, float.NegativeInfinity },
    });

    private static PropertyInfo Weight(string name) => typeof(LadderConfig).GetProperty(name)!;

    private static ArmyTargetingConfig WithWeight(string name, float value) => WithLadder(l =>
    {
        if (name == "CrownMultiplier" && value >= 1f)
            l.KeyMultiplier = 1f;
        if (name == "KeyMultiplier")
            l.CrownMultiplier = 50f;
        if (name == "HomeSiegeWeakFullDays")
            l.HomeSiegeWeakFadeDays = 8.02f;
        if (name == "HomeSiegeWeakFadeDays")
            l.HomeSiegeWeakFullDays = 0f;
        Weight(name).SetValue(l, value);
    });

    [TestMethod]
    public void EveryWeight_HasARange()
    {
        CollectionAssert.AreEquivalent(
            typeof(LadderConfig).GetProperties().Where(p => p.PropertyType == typeof(float)).Select(p => p.Name).ToList(),
            Ranges.Select(r => r.Name).ToList());
    }

    [DataTestMethod]
    [DynamicData(nameof(GoodValues), DynamicDataSourceType.Method)]
    public void Validate_ValueAtTheEdge_IsKeptWithoutWarning(string name, float value)
    {
        var result = _sut.Validate(WithWeight(name, value));

        Assert.AreEqual(value, Weight(name).GetValue(result.Ladder));
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DynamicData(nameof(BadValues), DynamicDataSourceType.Method)]
    public void Validate_ValueOutsideItsRange_RevertsToTheDefaultAndWarns(string name, float value)
    {
        var result = _sut.Validate(WithWeight(name, value));

        Assert.AreEqual(Weight(name).GetValue(new LadderConfig()), Weight(name).GetValue(result.Ladder));
        AssertWarnedAndSummarized("Ladder " + name);
    }

    [TestMethod]
    public void Validate_KeyMultiplierAboveCrownMultiplier_RevertsBothToDefaults()
    {
        var result = _sut.Validate(WithLadder(l => { l.CrownMultiplier = 4f; l.KeyMultiplier = 5f; }));

        Assert.AreEqual(8.0f, result.Ladder.CrownMultiplier);
        Assert.AreEqual(2.5f, result.Ladder.KeyMultiplier);
        AssertWarnedAndSummarized("KeyMultiplier");
    }

    [DataTestMethod]
    [DataRow(4f, 4f)]
    [DataRow(5f, 3f)]
    [DataRow(0f, 0f)]
    public void Validate_HomeSiegeWeakFadeDaysNotAboveFullDays_RevertsBothToDefaults(float fullDays, float fadeDays)
    {
        var result = _sut.Validate(WithLadder(l => { l.HomeSiegeWeakFullDays = fullDays; l.HomeSiegeWeakFadeDays = fadeDays; }));

        Assert.AreEqual(2.5f, result.Ladder.HomeSiegeWeakFullDays);
        Assert.AreEqual(5.0f, result.Ladder.HomeSiegeWeakFadeDays);
        AssertWarnedAndSummarized("HomeSiegeWeakFadeDays");
    }

    [TestMethod]
    public void Validate_OneBadKey_KeepsGoodKeysAndWarnsOnceForKeyAndSummary()
    {
        var result = _sut.Validate(WithLadder(l => { l.AttackTown = 99f; l.DefendTown = 6f; }));

        Assert.AreEqual(4.5f, result.Ladder.AttackTown);
        Assert.AreEqual(6f, result.Ladder.DefendTown);
        AssertWarnedAndSummarized("AttackTown");
    }

    [TestMethod]
    public void GetConfig_ShippedArmyTargetingJson_LoadsEnabledLadderWithDefaultsAndNoWarnings()
    {
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var logger = Substitute.For<IModLogger>();
        var provider = new ArmyTargetingConfigProvider(paths, logger);

        var ladder = provider.GetConfig().Ladder;
        var defaults = new LadderConfig();

        Assert.IsTrue(ladder.Enabled);
        foreach (var (name, _, _) in Ranges)
            Assert.AreEqual(Weight(name).GetValue(defaults), Weight(name).GetValue(ladder), name);
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        logger.DidNotReceive().LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void ShippedLadder_NamesEveryPropertyOfTheConfig()
    {
        var shipped = JObject.Parse(File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "configs", "army_targeting.json")));

        CollectionAssert.AreEquivalent(
            typeof(LadderConfig).GetProperties().Select(p => p.Name).ToList(),
            ((JObject)shipped["Ladder"]!).Properties().Select(p => p.Name).ToList());
    }
}
