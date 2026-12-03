using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting.Ladder;

namespace TAOM.Tests.Features.ArmyTargeting.Ladder;

[TestClass]
public class FortValueProviderTests
{
    private string _tempDir = null!;
    private IModLogger _logger = null!;
    private FortValueProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_FortValues_" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(_tempDir, "configs"));
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new FortValueProvider(paths, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private void Write(string json) => File.WriteAllText(Path.Combine(_tempDir, "configs", "fort_values.json"), json);

    private static void AssertUnknown(FortValue value)
    {
        Assert.IsNull(value.Home);
        Assert.AreEqual(FortTier.Standard, value.Tier);
        Assert.AreEqual(1f, value.Production, 0.0001f);
    }

    [TestMethod]
    public void Constructor_MissingFile_DoesNotWarnBeforeFirstLookup()
    {
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void Get_MissingFile_ReturnsUnknownAndWarnsOnce()
    {
        AssertUnknown(_sut.Get("town_EW1"));
        AssertUnknown(_sut.Get("town_EW2"));

        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("not found")));
    }

    [TestMethod]
    public void Get_BrokenJson_ReturnsUnknownAndWarnsOnce()
    {
        Write("{ not json");

        AssertUnknown(_sut.Get("town_EW1"));
        AssertUnknown(_sut.Get("town_EW2"));

        _logger.Received(1).LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void Get_MissingFortsObject_ReturnsUnknownAndWarnsOnce()
    {
        Write(@"{ ""generatedBy"": ""test"" }");

        AssertUnknown(_sut.Get("town_EW1"));

        _logger.Received(1).LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void Get_ValidFile_ReturnsAllThreeTiersAndProductionWithoutWarning()
    {
        Write(@"{
  ""forts"": {
    ""town_EW1"": {""home"": ""empire_w"", ""tier"": ""crown"", ""production"": 1.16},
    ""town_EW2"": {""home"": ""empire_w"", ""tier"": ""key"", ""production"": 1.0},
    ""castle_EW4"": {""home"": ""empire_w"", ""tier"": ""standard"", ""production"": 0.42}
  }
}");

        var crown = _sut.Get("town_EW1");
        var key = _sut.Get("town_EW2");
        var standard = _sut.Get("castle_EW4");

        Assert.AreEqual("empire_w", crown.Home);
        Assert.AreEqual(FortTier.Crown, crown.Tier);
        Assert.AreEqual(1.16f, crown.Production, 0.0001f);
        Assert.AreEqual(FortTier.Key, key.Tier);
        Assert.AreEqual(FortTier.Standard, standard.Tier);
        Assert.AreEqual(0.42f, standard.Production, 0.0001f);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void Get_UnknownFortId_ReturnsUnknownWithoutWarning()
    {
        Write(@"{ ""forts"": { ""town_EW1"": {""home"": ""empire_w"", ""tier"": ""crown"", ""production"": 1.16} } }");

        AssertUnknown(_sut.Get("town_missing"));
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    public void Get_NullOrEmptyFortId_ReturnsUnknownWithoutWarning(string? fortId)
    {
        AssertUnknown(_sut.Get(fortId));
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void Get_LoadedOnceLazily_IgnoresLaterDiskChanges()
    {
        Write(@"{ ""forts"": { ""town_EW1"": {""home"": ""empire_w"", ""tier"": ""crown"", ""production"": 1.2} } }");
        var first = _sut.Get("town_EW1");

        Write(@"{ ""forts"": { ""town_EW1"": {""home"": ""empire_s"", ""tier"": ""standard"", ""production"": 0.5} } }");
        var second = _sut.Get("town_EW1");

        Assert.AreEqual("empire_w", first.Home);
        Assert.AreEqual("empire_w", second.Home);
        Assert.AreEqual(FortTier.Crown, second.Tier);
    }

    [DataTestMethod]
    [DataRow("\"capital\"")]
    [DataRow("\"1\"")]
    [DataRow("\"Crown, Key\"")]
    [DataRow("\"\"")]
    [DataRow("null")]
    public void Get_InvalidTier_KeepsHomeAndProductionDefaultsTierAndWarns(string tierJson)
    {
        Write("{ \"forts\": { \"town_X\": { \"home\": \"empire_w\", \"tier\": " + tierJson + ", \"production\": 1.4 } } }");

        var value = _sut.Get("town_X");

        Assert.AreEqual("empire_w", value.Home);
        Assert.AreEqual(FortTier.Standard, value.Tier);
        Assert.AreEqual(1.4f, value.Production, 0.0001f);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("town_X") && s.Contains("1")));
    }

    [DataTestMethod]
    [DataRow("0.049")]
    [DataRow("20.01")]
    [DataRow("0")]
    [DataRow("-1")]
    [DataRow("NaN")]
    [DataRow("Infinity")]
    [DataRow("1e39")]
    [DataRow("99999999999999999999999")]
    [DataRow("\"bad\"")]
    [DataRow("null")]
    public void Get_InvalidProduction_KeepsHomeAndTierDefaultsProductionAndWarns(string prodJson)
    {
        Write("{ \"forts\": { \"town_Y\": { \"home\": \"empire_w\", \"tier\": \"crown\", \"production\": " + prodJson + " } } }");

        var value = _sut.Get("town_Y");

        Assert.AreEqual("empire_w", value.Home);
        Assert.AreEqual(FortTier.Crown, value.Tier);
        Assert.AreEqual(1f, value.Production, 0.0001f);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("town_Y") && s.Contains("1")));
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("\"home\": null, ")]
    [DataRow("\"home\": \"\", ")]
    [DataRow("\"home\": \"  \", ")]
    [DataRow("\"home\": 7, ")]
    public void Get_InvalidHome_KeepsTierAndProductionAndWarns(string homeJson)
    {
        Write("{ \"forts\": { \"town_H\": { " + homeJson + "\"tier\": \"key\", \"production\": 2.0 } } }");

        var value = _sut.Get("town_H");

        Assert.IsNull(value.Home);
        Assert.AreEqual(FortTier.Key, value.Tier);
        Assert.AreEqual(2f, value.Production, 0.0001f);
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("town_H") && s.Contains("1")));
    }

    [DataTestMethod]
    [DataRow("7")]
    [DataRow("null")]
    [DataRow("[]")]
    public void Get_RowIsNoObject_ReturnsUnknownAndWarns(string rowJson)
    {
        Write("{ \"forts\": { \"town_N\": " + rowJson + " } }");

        AssertUnknown(_sut.Get("town_N"));
        _logger.Received(1).LogWarning(Arg.Is<string>(s => s.Contains("town_N") && s.Contains("1")));
    }

    [DataTestMethod]
    [DataRow("0.05", 0.05f)]
    [DataRow("20", 20f)]
    public void Get_ProductionEdges_AreKeptWithoutWarning(string prodJson, float expected)
    {
        Write("{ \"forts\": { \"town_Z\": { \"home\": \"empire_w\", \"tier\": \"standard\", \"production\": " + prodJson + " } } }");

        var value = _sut.Get("town_Z");

        Assert.AreEqual(expected, value.Production, 0.0001f);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void Get_SevenBadRows_LogsOneWarningNamingAtMostFiveFortsAndTotal()
    {
        Write(@"{
  ""forts"": {
    ""bad_1"": {""home"": ""a"", ""tier"": ""nope"", ""production"": 1.0},
    ""bad_2"": {""home"": ""a"", ""tier"": ""nope"", ""production"": 1.0},
    ""bad_3"": {""home"": ""a"", ""tier"": ""nope"", ""production"": 1.0},
    ""bad_4"": {""home"": ""a"", ""tier"": ""nope"", ""production"": 1.0},
    ""bad_5"": {""home"": ""a"", ""tier"": ""nope"", ""production"": 1.0},
    ""bad_6"": {""home"": ""a"", ""tier"": ""nope"", ""production"": 1.0},
    ""bad_7"": {""home"": ""a"", ""tier"": ""nope"", ""production"": 1.0},
    ""good_1"": {""home"": ""b"", ""tier"": ""key"", ""production"": 1.5}
  }
}");

        var good = _sut.Get("good_1");
        var bad = _sut.Get("bad_7");

        Assert.AreEqual(FortTier.Key, good.Tier);
        Assert.AreEqual(1.5f, good.Production, 0.0001f);
        Assert.AreEqual(FortTier.Standard, bad.Tier);
        _logger.Received(1).LogWarning(Arg.Is<string>(s =>
            s.Contains("7")
            && s.Contains("bad_1")
            && s.Contains("bad_2")
            && s.Contains("bad_3")
            && s.Contains("bad_4")
            && s.Contains("bad_5")
            && !s.Contains("bad_6")
            && !s.Contains("bad_7")));
    }
}
