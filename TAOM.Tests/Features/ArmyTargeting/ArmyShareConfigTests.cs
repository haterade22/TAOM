using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.ArmyTargeting;

/// <summary>
/// <c>ArmyShareOfWarParties</c> in army_targeting.json (#1688): finite and from 0.1 to 1 inclusive, 1 is the engine's own list. A
/// rejected value reverts to 0.4 alone, with a warning and the summary warning, and leaves its sibling fields alone.
/// </summary>
[TestClass]
public class ArmyShareConfigTests
{
    private IModLogger _logger = null!;
    private ArmyTargetingConfigProvider _sut = null!;

    [TestInitialize]
    public void SetUp()
    {
        _logger = Substitute.For<IModLogger>();
        _sut = new ArmyTargetingConfigProvider(Substitute.For<IPathService>(), _logger);
    }

    [TestMethod]
    public void TheDefault_IsFortyPercent() => Assert.AreEqual(0.4f, new ArmyTargetingConfig().ArmyShareOfWarParties, 0f);

    [TestMethod]
    public void TheLowestShare_IsATenth() => Assert.AreEqual(0.1f, ArmyTargetingConfig.MinArmyShareOfWarParties, 0f);

    [DataTestMethod]
    [DataRow(0.1f)]
    [DataRow(0.4f)]
    [DataRow(0.7f)]
    [DataRow(1f)]
    public void Validate_AShareInRange_IsKept_WithNoWarning(float share)
    {
        var result = _sut.Validate(new ArmyTargetingConfig { ArmyShareOfWarParties = share });

        Assert.AreEqual(share, result.ArmyShareOfWarParties, 0f);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    [DataRow(0f)]
    [DataRow(0.0999f)]
    [DataRow(-0.4f)]
    [DataRow(1.0001f)]
    [DataRow(2f)]
    public void Validate_AShareOutOfRange_RevertsToTheDefault_WithWarnings(float bad)
    {
        var result = _sut.Validate(new ArmyTargetingConfig { ArmyShareOfWarParties = bad });

        Assert.AreEqual(0.4f, result.ArmyShareOfWarParties, 0f);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("ArmyShareOfWarParties")));
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("contained invalid values")));
    }

    [TestMethod]
    public void Validate_ABadShare_LeavesTheSiblingFieldsAlone()
    {
        var result = _sut.Validate(new ArmyTargetingConfig { ArmyShareOfWarParties = float.NaN, PrimaryTheaterWeight = 1.4f, RulerCallCostFactor = 0.75f });

        Assert.AreEqual(1.4f, result.PrimaryTheaterWeight, 0f);
        Assert.AreEqual(0.75f, result.RulerCallCostFactor, 0f);
    }

    [TestMethod]
    public void Validate_ABadSibling_LeavesTheShareAlone()
    {
        var result = _sut.Validate(new ArmyTargetingConfig { ArmyShareOfWarParties = 0.55f, RulerCallCostFactor = float.NaN });

        Assert.AreEqual(0.55f, result.ArmyShareOfWarParties, 0f);
    }

    [TestMethod]
    public void TheShippedFile_CarriesTheShare_AndLoadsItWithNoWarning()
    {
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var logger = Substitute.For<IModLogger>();

        var config = new ArmyTargetingConfigProvider(paths, logger).GetConfig();

        StringAssert.Contains(File.ReadAllText(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "configs", "army_targeting.json")), "\"ArmyShareOfWarParties\": 0.4");
        Assert.AreEqual(0.4f, config.ArmyShareOfWarParties, 0f);
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        logger.DidNotReceive().LogError(Arg.Any<string>());
    }
}
