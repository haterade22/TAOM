using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The drift's upper bound (#1652, the ceiling change to slice 5): board.driftCeiling in troop_roles.json, a number from 50 to 100 that defaults
// to 100, the engine's own top for a morale. The JSON is built here in a temp folder, so nothing depends on the shipped file.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class DriftCeilingConfigTests
{
    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_DriftCeiling_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        File.WriteAllText(Path.Combine(_configDir, "troop_roles_generated.json"), "{}");
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new TroopRolesConfigProvider(pathService, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private void Write(string json) => File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), json);

    [TestMethod]
    public void DriftCeiling_NoBlock_IsTheEnginesTop()
    {
        Write("{}");

        Assert.AreEqual(100f, _sut.GetConfig().Board.DriftCeiling);
        Assert.AreEqual(0, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void DriftCeiling_NoMemberInTheBlock_IsTheEnginesTop()
    {
        Write("{ \"board\": { \"winningMargin\": 0.2 } }");

        Assert.AreEqual(100f, _sut.GetConfig().Board.DriftCeiling);
        Assert.AreEqual(0.2f, _sut.GetConfig().Board.WinningMargin, "the margin still loads beside it");
    }

    [DataTestMethod]
    [DataRow("50", 50f)]
    [DataRow("85.5", 85.5f)]
    [DataRow("100", 100f)]
    public void DriftCeiling_AValueInRange_Loads(string value, float expected)
    {
        Write("{ \"board\": { \"driftCeiling\": " + value + " } }");

        Assert.AreEqual(expected, _sut.GetConfig().Board.DriftCeiling);
        Assert.AreEqual(0, _sut.GetConfig().SkippedRows);
    }

    [TestMethod]
    public void DriftCeiling_LoadsBesideTheMargin_EachKeepingItsOwn()
    {
        Write("{ \"board\": { \"winningMargin\": 0.3, \"driftCeiling\": 90 } }");

        Assert.AreEqual(90f, _sut.GetConfig().Board.DriftCeiling);
        Assert.AreEqual(0.3f, _sut.GetConfig().Board.WinningMargin);
    }

    [DataTestMethod]
    [DataRow("49.9")]
    [DataRow("0")]
    [DataRow("-5")]
    [DataRow("100.1")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    [DataRow("\"high\"")]
    public void DriftCeiling_ABadValue_RevertsToTheDefaultAndCountsOnce(string value)
    {
        Write("{ \"board\": { \"driftCeiling\": " + value + " } }");

        Assert.AreEqual(100f, _sut.GetConfig().Board.DriftCeiling);
        Assert.AreEqual(1, _sut.GetConfig().SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("driftCeiling")));
    }

    [TestMethod]
    public void DriftCeiling_ABadValueDoesNotSpoilAGoodMargin()
    {
        Write("{ \"board\": { \"winningMargin\": 0.25, \"driftCeiling\": 10 } }");

        Assert.AreEqual(100f, _sut.GetConfig().Board.DriftCeiling);
        Assert.AreEqual(0.25f, _sut.GetConfig().Board.WinningMargin);
    }

    [TestMethod]
    public void TheResolver_GivesTheCeilingTheRunnerReads()
    {
        var config = new TroopRolesConfig();
        config.Board.DriftCeiling = 70f;

        Assert.AreEqual(70f, Resolver(config).DriftCeiling);
    }
}
