using System.Globalization;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.GarrisonStrength;

namespace TAOM.Tests.Features.GarrisonStrength;

[TestClass]
public class GarrisonStrengthConfigProviderTests
{
    private string _tempDir = null!;
    private IModLogger _logger = null!;
    private GarrisonStrengthConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_GarrisonStrength_" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(_tempDir, "configs"));
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new GarrisonStrengthConfigProvider(paths, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private void Write(string json) => File.WriteAllText(Path.Combine(_tempDir, "configs", "garrison_strength.json"), json);

    private static string Num(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static float FloatOf(GarrisonStrengthConfig c, string key) => key switch
    {
        "limitBonusStandard" => c.LimitBonusStandard,
        "limitBonusKey" => c.LimitBonusKey,
        "limitBonusCrown" => c.LimitBonusCrown,
        "wageRelief" => c.WageRelief,
        "recruitUpToShareOfLimit" => c.RecruitUpToShareOfLimit,
        "weightExponent" => c.WeightExponent,
        "weightKey" => c.WeightKey,
        "weightCrown" => c.WeightCrown,
        _ => throw new System.ArgumentException(key),
    };

    private static void AssertCompiledDefaults(GarrisonStrengthConfig c)
    {
        Assert.IsFalse(c.Enabled);
        Assert.AreEqual(0.3f, c.LimitBonusStandard, 0f);
        Assert.AreEqual(0.5f, c.LimitBonusKey, 0f);
        Assert.AreEqual(0.85f, c.LimitBonusCrown, 0f);
        Assert.AreEqual(0.45f, c.WageRelief, 0f);
        Assert.AreEqual(1, c.DailyRecruitsCastle);
        Assert.AreEqual(2, c.DailyRecruitsTown);
        Assert.AreEqual(0.6f, c.RecruitUpToShareOfLimit, 0f);
        Assert.AreEqual(0.5f, c.WeightExponent, 0f);
        Assert.AreEqual(1.25f, c.WeightKey, 0f);
        Assert.AreEqual(1.6f, c.WeightCrown, 0f);
    }

    [TestMethod]
    public void CompiledDefaults_AreTheAgreedNumbers_WithTheFeatureOff() => AssertCompiledDefaults(new GarrisonStrengthConfig());

    [TestMethod]
    public void GetConfig_FileMissing_ReturnsCompiledDefaults_AndWarns()
    {
        AssertCompiledDefaults(_sut.GetConfig());
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("not found")));
    }

    [TestMethod]
    public void GetConfig_BrokenJson_ReturnsCompiledDefaults_AndLogsAnError()
    {
        Write("{ not json");

        AssertCompiledDefaults(_sut.GetConfig());
        _logger.Received().LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_EmptyObject_KeepsEveryDefault_WithoutAWarning()
    {
        Write("{}");

        AssertCompiledDefaults(_sut.GetConfig());
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow("enabled", "\"maybe\"")]
    [DataRow("limitBonusStandard", "\"lots\"")]
    [DataRow("limitBonusKey", "[1]")]
    [DataRow("limitBonusCrown", "{}")]
    [DataRow("wageRelief", "\"abc\"")]
    [DataRow("dailyRecruitsCastle", "\"many\"")]
    [DataRow("dailyRecruitsTown", "[2]")]
    [DataRow("recruitUpToShareOfLimit", "\"half\"")]
    [DataRow("weightExponent", "\"x\"")]
    [DataRow("weightKey", "{}")]
    [DataRow("weightCrown", "[]")]
    public void GetConfig_WrongType_ReturnsCompiledDefaults_AndLogsAnError(string key, string value)
    {
        Write("{ \"enabled\": true, \"" + key + "\": " + value + " }");

        AssertCompiledDefaults(_sut.GetConfig());
        _logger.Received().LogError(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_AFractionalRecruitCount_NeverLeavesTheRange()
    {
        Write("{ \"enabled\": true, \"dailyRecruitsTown\": 1.5 }");

        var c = _sut.GetConfig();

        Assert.IsTrue(c.DailyRecruitsTown >= 0 && c.DailyRecruitsTown <= 20, "got " + c.DailyRecruitsTown);
    }

    [TestMethod]
    public void GetConfig_ValidFile_LoadsEveryKey_WithoutAWarning()
    {
        Write(@"{ ""enabled"": true, ""limitBonusStandard"": 0.1, ""limitBonusKey"": 0.2, ""limitBonusCrown"": 0.3,
            ""wageRelief"": 0.4, ""dailyRecruitsCastle"": 3, ""dailyRecruitsTown"": 5, ""recruitUpToShareOfLimit"": 0.7,
            ""weightExponent"": 1.5, ""weightKey"": 2, ""weightCrown"": 3 }");

        var c = _sut.GetConfig();

        Assert.IsTrue(c.Enabled);
        Assert.AreEqual(0.1f, c.LimitBonusStandard, 0.0001f);
        Assert.AreEqual(0.2f, c.LimitBonusKey, 0.0001f);
        Assert.AreEqual(0.3f, c.LimitBonusCrown, 0.0001f);
        Assert.AreEqual(0.4f, c.WageRelief, 0.0001f);
        Assert.AreEqual(3, c.DailyRecruitsCastle);
        Assert.AreEqual(5, c.DailyRecruitsTown);
        Assert.AreEqual(0.7f, c.RecruitUpToShareOfLimit, 0.0001f);
        Assert.AreEqual(1.5f, c.WeightExponent, 0.0001f);
        Assert.AreEqual(2f, c.WeightKey, 0.0001f);
        Assert.AreEqual(3f, c.WeightCrown, 0.0001f);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow("limitBonusStandard", "-0.01", 0.3f)]
    [DataRow("limitBonusStandard", "3.01", 0.3f)]
    [DataRow("limitBonusKey", "-0.01", 0.5f)]
    [DataRow("limitBonusCrown", "3.01", 0.85f)]
    [DataRow("wageRelief", "-0.01", 0.45f)]
    [DataRow("wageRelief", "0.81", 0.45f)]
    [DataRow("recruitUpToShareOfLimit", "-0.01", 0.6f)]
    [DataRow("recruitUpToShareOfLimit", "1.01", 0.6f)]
    [DataRow("weightExponent", "-0.01", 0.5f)]
    [DataRow("weightExponent", "2.01", 0.5f)]
    [DataRow("weightKey", "0.99", 1.25f)]
    [DataRow("weightKey", "5.01", 1.25f)]
    [DataRow("weightCrown", "0.99", 1.6f)]
    [DataRow("weightCrown", "5.01", 1.6f)]
    [DataRow("limitBonusStandard", "NaN", 0.3f)]
    [DataRow("limitBonusKey", "NaN", 0.5f)]
    [DataRow("limitBonusCrown", "NaN", 0.85f)]
    [DataRow("wageRelief", "NaN", 0.45f)]
    [DataRow("recruitUpToShareOfLimit", "NaN", 0.6f)]
    [DataRow("weightExponent", "NaN", 0.5f)]
    [DataRow("weightKey", "NaN", 1.25f)]
    [DataRow("weightCrown", "NaN", 1.6f)]
    [DataRow("limitBonusStandard", "Infinity", 0.3f)]
    [DataRow("limitBonusKey", "Infinity", 0.5f)]
    [DataRow("limitBonusCrown", "-Infinity", 0.85f)]
    [DataRow("wageRelief", "Infinity", 0.45f)]
    [DataRow("recruitUpToShareOfLimit", "-Infinity", 0.6f)]
    [DataRow("weightExponent", "Infinity", 0.5f)]
    [DataRow("weightKey", "-Infinity", 1.25f)]
    [DataRow("weightCrown", "Infinity", 1.6f)]
    public void GetConfig_AFloatOutOfRangeOrNotFinite_RevertsThatKeyAlone_AndWarnsTwice(string key, string value, float expected)
    {
        Write("{ \"enabled\": true, \"" + key + "\": " + value + " }");

        var c = _sut.GetConfig();

        Assert.IsTrue(c.Enabled, "one bad key does not switch the feature off");
        Assert.AreEqual(expected, FloatOf(c, key), 0f);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains(key)));
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("invalid values")));
    }

    [DataTestMethod]
    [DataRow("dailyRecruitsCastle", -1, 1)]
    [DataRow("dailyRecruitsCastle", 21, 1)]
    [DataRow("dailyRecruitsTown", -1, 2)]
    [DataRow("dailyRecruitsTown", 21, 2)]
    [DataRow("dailyRecruitsTown", int.MaxValue, 2)]
    public void GetConfig_ARecruitCountOutOfRange_RevertsThatKeyAlone_AndWarnsTwice(string key, int value, int expected)
    {
        Write("{ \"enabled\": true, \"" + key + "\": " + value + " }");

        var c = _sut.GetConfig();

        Assert.IsTrue(c.Enabled);
        Assert.AreEqual(expected, key == "dailyRecruitsCastle" ? c.DailyRecruitsCastle : c.DailyRecruitsTown);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains(key)));
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("invalid values")));
    }

    [DataTestMethod]
    [DataRow("limitBonusStandard", 0f)]
    [DataRow("limitBonusCrown", 3f)]
    [DataRow("wageRelief", 0f)]
    [DataRow("wageRelief", 0.8f)]
    [DataRow("recruitUpToShareOfLimit", 0f)]
    [DataRow("recruitUpToShareOfLimit", 1f)]
    [DataRow("weightExponent", 0f)]
    [DataRow("weightExponent", 2f)]
    [DataRow("weightKey", 1f)]
    [DataRow("weightCrown", 5f)]
    public void GetConfig_ARangeEdge_IsKept_WithoutAWarning(string key, float value)
    {
        Write("{ \"" + key + "\": " + Num(value) + " }");

        Assert.AreEqual(value, FloatOf(_sut.GetConfig(), key), 0f);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow(0, 0)]
    [DataRow(20, 20)]
    public void GetConfig_TheRecruitEdges_AreKept_WithoutAWarning(int castle, int town)
    {
        Write("{ \"dailyRecruitsCastle\": " + castle + ", \"dailyRecruitsTown\": " + town + " }");

        var c = _sut.GetConfig();

        Assert.AreEqual(castle, c.DailyRecruitsCastle);
        Assert.AreEqual(town, c.DailyRecruitsTown);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_TheKeyEdgeOfThePairs_AreKept_WhenTheCrownIsAsHigh()
    {
        Write(@"{ ""limitBonusStandard"": 3, ""limitBonusKey"": 3, ""limitBonusCrown"": 3, ""weightKey"": 5, ""weightCrown"": 5 }");

        var c = _sut.GetConfig();

        Assert.AreEqual(3f, c.LimitBonusStandard, 0f);
        Assert.AreEqual(3f, c.LimitBonusKey, 0f);
        Assert.AreEqual(3f, c.LimitBonusCrown, 0f);
        Assert.AreEqual(5f, c.WeightKey, 0f);
        Assert.AreEqual(5f, c.WeightCrown, 0f);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_AllBonusesZero_AreKept_WithoutAWarning()
    {
        Write(@"{ ""limitBonusStandard"": 0, ""limitBonusKey"": 0, ""limitBonusCrown"": 0 }");

        var c = _sut.GetConfig();

        Assert.AreEqual(0f, c.LimitBonusStandard + c.LimitBonusKey + c.LimitBonusCrown, 0f);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow("0.1", "0.9", "0.4")]
    [DataRow("0.6", "0.5", "0.85")]
    [DataRow("2", "0.5", "0.85")]
    public void GetConfig_ABonusThatFallsWithTheRank_RevertsTheThree_ToDefaults(string standard, string key, string crown)
    {
        Write(@"{ ""enabled"": true, ""limitBonusStandard"": " + standard + @", ""limitBonusKey"": " + key + @", ""limitBonusCrown"": " + crown + " }");

        var c = _sut.GetConfig();

        Assert.AreEqual(0.5f, c.LimitBonusKey, 0f);
        Assert.AreEqual(0.85f, c.LimitBonusCrown, 0f);
        Assert.AreEqual(0.3f, c.LimitBonusStandard, 0f);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("limitBonusStandard") && s.Contains("limitBonusKey") && s.Contains("limitBonusCrown")));
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("invalid values")));
    }

    [TestMethod]
    public void GetConfig_KeyWeightAboveCrownWeight_RevertsTheWholePair_ToDefaults()
    {
        Write(@"{ ""enabled"": true, ""weightExponent"": 1, ""weightKey"": 3, ""weightCrown"": 2 }");

        var c = _sut.GetConfig();

        Assert.AreEqual(1.25f, c.WeightKey, 0f);
        Assert.AreEqual(1.6f, c.WeightCrown, 0f);
        Assert.AreEqual(1f, c.WeightExponent, 0f, "the pair rule leaves the exponent alone");
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("weightKey") && s.Contains("weightCrown")));
    }

    [TestMethod]
    public void GetConfig_KeyEqualToCrown_IsAllowed()
    {
        Write(@"{ ""limitBonusKey"": 0.7, ""limitBonusCrown"": 0.7, ""weightKey"": 1.5, ""weightCrown"": 1.5 }");

        var c = _sut.GetConfig();

        Assert.AreEqual(0.7f, c.LimitBonusKey, 0.0001f);
        Assert.AreEqual(1.5f, c.WeightKey, 0.0001f);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void GetConfig_ABadCrown_IsRevertedFirst_SoAGoodKeyAboveTheDefaultCrownRevertsThePair()
    {
        Write(@"{ ""limitBonusKey"": 0.9, ""limitBonusCrown"": 99 }");

        var c = _sut.GetConfig();

        Assert.AreEqual(0.5f, c.LimitBonusKey, 0f);
        Assert.AreEqual(0.85f, c.LimitBonusCrown, 0f);
    }

    [TestMethod]
    public void GetConfig_OneBadKey_KeepsTheGoodOnes_AndWarnsOnceInSummary()
    {
        Write(@"{ ""enabled"": true, ""limitBonusStandard"": 0.1, ""wageRelief"": 7, ""dailyRecruitsCastle"": 4, ""weightKey"": 1.5 }");

        var c = _sut.GetConfig();

        Assert.IsTrue(c.Enabled);
        Assert.AreEqual(0.1f, c.LimitBonusStandard, 0.0001f);
        Assert.AreEqual(0.45f, c.WageRelief, 0f);
        Assert.AreEqual(4, c.DailyRecruitsCastle);
        Assert.AreEqual(1.5f, c.WeightKey, 0.0001f);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("invalid values")));
    }
}
