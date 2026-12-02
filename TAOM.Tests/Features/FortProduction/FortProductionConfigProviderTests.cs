using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.FortProduction;

namespace TAOM.Tests.Features.FortProduction;

[TestClass]
public class FortProductionConfigProviderTests
{
    private string _tempDir = null!;
    private IModLogger _logger = null!;
    private FortProductionConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_FortProduction_" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(_tempDir, "configs"));
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new FortProductionConfigProvider(paths, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private void Write(string json) => File.WriteAllText(Path.Combine(_tempDir, "configs", "fort_production.json"), json);

    [TestMethod]
    public void GetConfig_ValidJson_ParsesAllFields()
    {
        Write(@"{ ""enabled"": false, ""castleVillageBonus"": 0.5, ""castleMinGarrisonMen"": 80 }");

        var c = _sut.GetConfig();

        Assert.IsFalse(c.Enabled);
        Assert.AreEqual(0.5f, c.CastleVillageBonus, 0.0001f);
        Assert.AreEqual(80, c.CastleMinGarrisonMen);
        _logger.Received().LogInfo(Arg.Is<string>(s => s.Contains("Loaded")));
    }

    [TestMethod]
    public void GetConfig_MissingFile_ReturnsDecidedDefaultsAndWarns()
    {
        var c = _sut.GetConfig();

        Assert.IsTrue(c.Enabled);
        Assert.AreEqual(0.25f, c.CastleVillageBonus, 0.0001f);
        Assert.AreEqual(50, c.CastleMinGarrisonMen);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("not found")));
    }

    [TestMethod]
    public void GetConfig_MalformedJson_ReturnsDefaultsAndLogsError()
    {
        Write("{ not json");

        var c = _sut.GetConfig();

        Assert.AreEqual(0.25f, c.CastleVillageBonus, 0.0001f);
        _logger.Received().LogError(Arg.Any<string>());
    }

    [TestMethod]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    [DataRow("-0.1")]
    [DataRow("2.5")]
    public void GetConfig_BonusOutOfRange_RevertsWithWarning(string value)
    {
        Write("{ \"castleVillageBonus\": " + value + " }");

        var c = _sut.GetConfig();

        Assert.AreEqual(0.25f, c.CastleVillageBonus, 0.0001f);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("castleVillageBonus")));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("invalid values")));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(2)]
    public void GetConfig_BonusInRangeEdges_Kept(int bonus)
    {
        Write("{ \"castleVillageBonus\": " + bonus + " }");

        Assert.AreEqual((float)bonus, _sut.GetConfig().CastleVillageBonus, 0.0001f);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(5001)]
    public void GetConfig_MinGarrisonOutOfRange_RevertsWithWarning(int men)
    {
        Write("{ \"castleMinGarrisonMen\": " + men + " }");

        var c = _sut.GetConfig();

        Assert.AreEqual(50, c.CastleMinGarrisonMen);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("castleMinGarrisonMen")));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("invalid values")));
    }

    [TestMethod]
    public void ShippedConfig_SurvivesItsOwnValidatorUnchanged()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TAOM.sln")))
            dir = dir.Parent;
        var shipped = Path.Combine(dir!.FullName, "Main", "_Module", "ModuleData", "configs", "fort_production.json");
        Assert.IsTrue(File.Exists(shipped), shipped);
        File.Copy(shipped, Path.Combine(_tempDir, "configs", "fort_production.json"));

        var c = _sut.GetConfig();

        Assert.IsTrue(c.Enabled);
        Assert.AreEqual(0.25f, c.CastleVillageBonus, 0.0001f);
        Assert.AreEqual(50, c.CastleMinGarrisonMen);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }
}
