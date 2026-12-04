using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.SiegeClock;

namespace TAOM.Tests.Features.SiegeClock;

[TestClass]
public class SiegeClockConfigProviderTests
{
    private string _tempDir = null!;
    private IModLogger _logger = null!;
    private SiegeClockConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_SiegeClock_" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(_tempDir, "configs"));
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new SiegeClockConfigProvider(paths, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private void Write(string json) => File.WriteAllText(Path.Combine(_tempDir, "configs", "siege_clock.json"), json);

    private static void AssertVanilla(SiegeClockConfig c)
    {
        Assert.IsFalse(c.StarveClock);
        Assert.AreEqual(1f, c.TownSiegeRation, 0.0001f);
        Assert.AreEqual(0, c.TownFoodStockBonus);
        Assert.AreEqual(0f, c.BesiegerSiegeForage, 0.0001f);
        Assert.AreEqual(1f, c.StormCaution, 0.0001f);
        Assert.AreEqual(0, c.StormEarliestDayCastle);
        Assert.AreEqual(1f, c.AiWallHitFactor, 0.0001f);
    }

    [TestMethod]
    public void GetConfig_FileMissing_ReturnsVanillaDefaults_AndWarns()
    {
        AssertVanilla(_sut.GetConfig());
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("not found")));
    }

    [TestMethod]
    public void GetConfig_BrokenJson_ReturnsVanillaDefaults_AndLogsAnError()
    {
        Write("{ not json");

        AssertVanilla(_sut.GetConfig());
        _logger.Received().LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_ValidFile_LoadsEveryKey()
    {
        Write(@"{ ""starveClock"": true, ""townSiegeRation"": 0.4, ""townFoodStockBonus"": 700, ""besiegerSiegeForage"": 0.3, ""stormCaution"": 1.5, ""stormCautionDaysCastle"": 15, ""stormCautionDaysTown"": 33, ""stormEarliestDayCastle"": 10, ""aiWallHitFactor"": 0.2 }");

        var c = _sut.GetConfig();

        Assert.IsTrue(c.StarveClock);
        Assert.AreEqual(0.4f, c.TownSiegeRation, 0.0001f);
        Assert.AreEqual(700, c.TownFoodStockBonus);
        Assert.AreEqual(0.3f, c.BesiegerSiegeForage, 0.0001f);
        Assert.AreEqual(1.5f, c.StormCaution, 0.0001f);
        Assert.AreEqual(15, c.StormCautionDaysCastle);
        Assert.AreEqual(33, c.StormCautionDaysTown);
        Assert.AreEqual(10, c.StormEarliestDayCastle);
        Assert.AreEqual(0.2f, c.AiWallHitFactor, 0.0001f);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    [DataRow("-0.1")]
    [DataRow("1.1")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    public void GetConfig_RationOutOfRangeOrNotFinite_RevertsToOne(string value)
    {
        Write("{ \"townSiegeRation\": " + value + " }");

        Assert.AreEqual(1f, _sut.GetConfig().TownSiegeRation, 0.0001f);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("townSiegeRation")));
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(100001)]
    public void GetConfig_StockBonusOutOfRange_RevertsToZero(int value)
    {
        Write("{ \"townFoodStockBonus\": " + value + " }");

        Assert.AreEqual(0, _sut.GetConfig().TownFoodStockBonus);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("townFoodStockBonus")));
    }

    [TestMethod]
    [DataRow("-0.1")]
    [DataRow("0.96")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    public void GetConfig_ForageOutOfRangeOrNotFinite_RevertsToZero(string value)
    {
        Write("{ \"besiegerSiegeForage\": " + value + " }");

        Assert.AreEqual(0f, _sut.GetConfig().BesiegerSiegeForage, 0.0001f);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("besiegerSiegeForage")));
    }

    [TestMethod]
    [DataRow("0.99")]
    [DataRow("3.01")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    public void GetConfig_StormCautionOutOfRangeOrNotFinite_RevertsToOne(string value)
    {
        Write("{ \"stormCaution\": " + value + " }");

        Assert.AreEqual(1f, _sut.GetConfig().StormCaution, 0.0001f);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("stormCaution")));
    }

    [TestMethod]
    [DataRow("stormCautionDaysCastle", -1)]
    [DataRow("stormCautionDaysCastle", 366)]
    [DataRow("stormCautionDaysTown", -1)]
    [DataRow("stormCautionDaysTown", 366)]
    public void GetConfig_CautionDaysOutOfRange_RevertToTheShippedDays_SoTheCautionStillFalls(string key, int value)
    {
        Write("{ \"stormCaution\": 3, \"" + key + "\": " + value + " }");

        var c = _sut.GetConfig();
        Assert.AreEqual(3f, c.StormCaution, 0.0001f);
        Assert.AreEqual(21, c.StormCautionDaysCastle);
        Assert.AreEqual(42, c.StormCautionDaysTown);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(key)));
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(61)]
    public void GetConfig_StormEarliestDayCastleOutOfRange_RevertsToZero(int value)
    {
        Write("{ \"stormEarliestDayCastle\": " + value + " }");

        Assert.AreEqual(0, _sut.GetConfig().StormEarliestDayCastle);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("stormEarliestDayCastle")));
    }

    [TestMethod]
    [DataRow("-0.1")]
    [DataRow("1.1")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    public void GetConfig_WallHitFactorOutOfRangeOrNotFinite_RevertsToOne(string value)
    {
        Write("{ \"aiWallHitFactor\": " + value + " }");

        Assert.AreEqual(1f, _sut.GetConfig().AiWallHitFactor, 0.0001f);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("aiWallHitFactor")));
    }

    [TestMethod]
    [DataRow("0", "0", "0", "1", "0", "0", "0")]
    [DataRow("1", "100000", "0.95", "3", "365", "60", "1")]
    public void GetConfig_RangeEdges_AreKept(string ration, string bonus, string forage, string caution, string cautionDays, string earliestCastle, string wallHits)
    {
        Write("{ \"townSiegeRation\": " + ration + ", \"townFoodStockBonus\": " + bonus + ", \"besiegerSiegeForage\": " + forage
            + ", \"stormCaution\": " + caution + ", \"stormCautionDaysCastle\": " + cautionDays + ", \"stormCautionDaysTown\": " + cautionDays + ", \"stormEarliestDayCastle\": " + earliestCastle + ", \"aiWallHitFactor\": " + wallHits + " }");

        var c = _sut.GetConfig();

        Assert.AreEqual(float.Parse(ration, System.Globalization.CultureInfo.InvariantCulture), c.TownSiegeRation, 0.0001f);
        Assert.AreEqual(int.Parse(bonus), c.TownFoodStockBonus);
        Assert.AreEqual(float.Parse(forage, System.Globalization.CultureInfo.InvariantCulture), c.BesiegerSiegeForage, 0.0001f);
        Assert.AreEqual(float.Parse(caution, System.Globalization.CultureInfo.InvariantCulture), c.StormCaution, 0.0001f);
        Assert.AreEqual(int.Parse(cautionDays), c.StormCautionDaysCastle);
        Assert.AreEqual(int.Parse(cautionDays), c.StormCautionDaysTown);
        Assert.AreEqual(int.Parse(earliestCastle), c.StormEarliestDayCastle);
        Assert.AreEqual(float.Parse(wallHits, System.Globalization.CultureInfo.InvariantCulture), c.AiWallHitFactor, 0.0001f);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_OneBadKey_KeepsTheGoodOnes_AndWarnsOnceInSummary()
    {
        Write(@"{ ""starveClock"": true, ""townSiegeRation"": 7, ""townFoodStockBonus"": 900, ""besiegerSiegeForage"": 0.55 }");

        var c = _sut.GetConfig();

        Assert.IsTrue(c.StarveClock);
        Assert.AreEqual(1f, c.TownSiegeRation, 0.0001f);
        Assert.AreEqual(900, c.TownFoodStockBonus);
        Assert.AreEqual(0.55f, c.BesiegerSiegeForage, 0.0001f);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("invalid values")));
    }
}
