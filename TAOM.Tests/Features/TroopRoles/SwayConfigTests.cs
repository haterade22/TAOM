using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The "sway" block of a culture row in troop_roles.json (#1652 slices 5 and 6). Every field is optional, a culture without the block loads as
// before, and a bad field skips the whole block with one warning and one count while the culture row itself still loads. Leader loss and
// leader rage exclude each other.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SwayConfigTests
{
    private const float Delta = 0.0001f;

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_Sway_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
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

    private TroopRolesConfig Load(string cultureBody)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ \"cultures\": { \"orcs\": " + cultureBody + " } }");
        return _sut.GetConfig();
    }

    private void AssertSkippedOnce(TroopRolesConfig config, string namesInTheWarning)
    {
        Assert.AreEqual(1, config.SkippedRows, "one skipped row");
        Assert.AreEqual(0, config.Sways.Count, "the block is not kept");
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains(namesInTheWarning)));
    }

    [TestMethod]
    public void Sway_NoRow_EverythingAsToday()
    {
        var config = Load("{ \"scale\": 1.2 }");

        Assert.AreEqual(0, config.Sways.Count);
        Assert.IsFalse(config.HasAnySway);
        Assert.IsFalse(config.HasAnyLeaderLoss);
        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1.2f, config.Cultures["orcs"].Scale, Delta, "the culture row loads as before");
        Assert.IsFalse(config.HasAnyRows, "a data file with no sway row and no troop gives no rows, as before");
    }

    [TestMethod]
    public void Sway_NoFile_HasNoSway()
    {
        var config = _sut.GetConfig();

        Assert.IsFalse(config.HasAnySway);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void Sway_AllFieldsButTheRage_Load()
    {
        var config = Load("{ \"sway\": { \"casualtyLoss\": 0.3, \"killGain\": 1.5, \"numbers\": 1.25, \"winning\": 2, \"leaderLoss\": 20 } }");

        var sway = config.Sways["orcs"];
        Assert.AreEqual(0.3f, sway.CasualtyLoss, Delta);
        Assert.AreEqual(1.5f, sway.KillGain, Delta);
        Assert.AreEqual(1.25f, sway.Numbers, Delta);
        Assert.AreEqual(2f, sway.Winning, Delta);
        Assert.AreEqual(20f, sway.LeaderLoss, Delta);
        Assert.IsFalse(sway.HasRage);
        Assert.IsTrue(config.HasAnySway);
        Assert.IsTrue(config.HasAnyLeaderLoss);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void Sway_TheRage_Loads()
    {
        var config = Load("{ \"sway\": { \"leaderRage\": { \"seconds\": 60, \"meleePercent\": 25 } } }");

        var sway = config.Sways["orcs"];
        Assert.IsTrue(sway.HasRage);
        Assert.AreEqual(60f, sway.RageSeconds, Delta);
        Assert.AreEqual(25f, sway.RageMeleePercent, Delta);
        Assert.IsFalse(sway.HasLeaderLoss);
        Assert.IsFalse(config.HasAnyLeaderLoss, "a rage is no leader loss: the chieftain pass is not run for it");
    }

    [TestMethod]
    public void Sway_AMissingField_TakesItsNeutralValue()
    {
        var config = Load("{ \"sway\": { \"numbers\": 1 } }");

        var sway = config.Sways["orcs"];
        Assert.AreEqual(1f, sway.CasualtyLoss, "a missing multiplier is one");
        Assert.AreEqual(1f, sway.KillGain);
        Assert.AreEqual(0f, sway.Winning, "a missing weight is none");
        Assert.AreEqual(0f, sway.LeaderLoss);
        Assert.IsFalse(sway.HasRage);
    }

    [TestMethod]
    public void Sway_AnEmptyBlock_LoadsAsARowThatChangesNothing()
    {
        var config = Load("{ \"sway\": {} }");

        var sway = config.Sways["orcs"];
        Assert.IsFalse(sway.ScalesLoss || sway.ScalesGain || sway.DriftsMorale || sway.HasLeaderLoss || sway.HasRage);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void Sway_ARowAlone_CountsAsRows_SoTheFeatureCanOpen()
    {
        var config = Load("{ \"sway\": { \"numbers\": 1 } }");

        Assert.IsTrue(config.HasAnyRows);
    }

    [DataTestMethod]
    [DataRow("casualtyLoss", "-0.1")]
    [DataRow("casualtyLoss", "3.1")]
    [DataRow("killGain", "-1")]
    [DataRow("killGain", "3.01")]
    [DataRow("numbers", "-0.5")]
    [DataRow("numbers", "3.5")]
    [DataRow("winning", "-0.01")]
    [DataRow("winning", "4")]
    [DataRow("leaderLoss", "-1")]
    [DataRow("leaderLoss", "100.5")]
    public void Sway_OutOfRange_SkipsRowAndCounts(string field, string value)
    {
        var config = Load("{ \"scale\": 1.1, \"sway\": { \"" + field + "\": " + value + " } }");

        AssertSkippedOnce(config, "sway");
        Assert.AreEqual(1.1f, config.Cultures["orcs"].Scale, Delta, "the culture row still loads");
    }

    [DataTestMethod]
    [DataRow("seconds", "0.5")]
    [DataRow("seconds", "300.5")]
    [DataRow("meleePercent", "0.5")]
    [DataRow("meleePercent", "100.5")]
    public void Sway_RageOutOfRange_SkipsRowAndCounts(string field, string value)
    {
        var rage = field == "seconds" ? "{ \"seconds\": " + value + ", \"meleePercent\": 20 }" : "{ \"seconds\": 30, \"meleePercent\": " + value + " }";

        var config = Load("{ \"sway\": { \"leaderRage\": " + rage + " } }");

        AssertSkippedOnce(config, "leaderRage");
    }

    [DataTestMethod]
    [DataRow("1")]
    [DataRow("300")]
    public void Sway_RageSecondsAtTheEdges_Load(string seconds)
    {
        var config = Load("{ \"sway\": { \"leaderRage\": { \"seconds\": " + seconds + ", \"meleePercent\": 100 } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.IsTrue(config.Sways["orcs"].HasRage);
    }

    [DataTestMethod]
    [DataRow("casualtyLoss", 0)]
    [DataRow("casualtyLoss", 3)]
    [DataRow("killGain", 0)]
    [DataRow("killGain", 3)]
    [DataRow("numbers", 0)]
    [DataRow("numbers", 3)]
    [DataRow("winning", 0)]
    [DataRow("winning", 3)]
    [DataRow("leaderLoss", 0)]
    [DataRow("leaderLoss", 100)]
    public void Sway_TheEdgesOfEachRange_Load(string field, int value)
    {
        var config = Load("{ \"sway\": { \"" + field + "\": " + value + " } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1, config.Sways.Count);
    }

    [TestMethod]
    public void Sway_LeaderLossAndRageTogether_Rejected()
    {
        var config = Load("{ \"sway\": { \"leaderLoss\": 10, \"leaderRage\": { \"seconds\": 30, \"meleePercent\": 20 } } }");

        AssertSkippedOnce(config, "leaderLoss");
    }

    [TestMethod]
    public void Sway_ALeaderLossOfZeroBesideARage_StillRejected()
    {
        var config = Load("{ \"sway\": { \"leaderLoss\": 0, \"leaderRage\": { \"seconds\": 30, \"meleePercent\": 20 } } }");

        AssertSkippedOnce(config, "leaderLoss");
    }

    [DataTestMethod]
    [DataRow("casualtyLoss")]
    [DataRow("killGain")]
    [DataRow("numbers")]
    [DataRow("winning")]
    [DataRow("leaderLoss")]
    public void Sway_NaN_Rejected(string field)
    {
        var config = Load("{ \"sway\": { \"" + field + "\": NaN } }");

        AssertSkippedOnce(config, "sway");
    }

    [DataTestMethod]
    [DataRow("Infinity")]
    [DataRow("-Infinity")]
    public void Sway_Infinity_Rejected(string value)
    {
        var config = Load("{ \"sway\": { \"numbers\": " + value + " } }");

        AssertSkippedOnce(config, "sway");
    }

    [DataTestMethod]
    [DataRow("seconds")]
    [DataRow("meleePercent")]
    public void Sway_RageNaN_Rejected(string field)
    {
        var rage = field == "seconds" ? "{ \"seconds\": NaN, \"meleePercent\": 20 }" : "{ \"seconds\": 30, \"meleePercent\": NaN }";

        var config = Load("{ \"sway\": { \"leaderRage\": " + rage + " } }");

        AssertSkippedOnce(config, "leaderRage");
    }

    [TestMethod]
    public void Sway_AnUnknownMember_SkipsTheBlock_SoATypoIsNotHalfApplied()
    {
        var config = Load("{ \"sway\": { \"numbers\": 1, \"casualtyLos\": 0.5 } }");

        AssertSkippedOnce(config, "sway");
    }

    [TestMethod]
    public void Sway_NotAnObject_SkipsTheBlock()
    {
        var config = Load("{ \"sway\": 5 }");

        AssertSkippedOnce(config, "sway");
    }

    [TestMethod]
    public void Sway_NullBlock_IsNoRow()
    {
        var config = Load("{ \"sway\": null }");

        Assert.AreEqual(0, config.Sways.Count);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void Sway_RageWithOneFieldOnly_Rejected()
    {
        var config = Load("{ \"sway\": { \"leaderRage\": { \"seconds\": 30 } } }");

        AssertSkippedOnce(config, "leaderRage");
    }

    [TestMethod]
    public void Sway_RageWithAnUnknownMember_Rejected()
    {
        var config = Load("{ \"sway\": { \"leaderRage\": { \"seconds\": 30, \"meleePercent\": 20, \"missilePercent\": 5 } } }");

        AssertSkippedOnce(config, "missilePercent");
    }

    [TestMethod]
    public void Sway_OnACultureRowThatIsItselfSkipped_CountsOnce()
    {
        var config = Load("{ \"scale\": -1, \"sway\": { \"numbers\": 1 } }");

        Assert.AreEqual(1, config.SkippedRows, "the bad scale is the one skipped row");
        Assert.IsFalse(config.Cultures.ContainsKey("orcs"));
        Assert.AreEqual(0, config.Sways.Count, "a skipped row takes its sway with it");
    }

    [TestMethod]
    public void Sway_BesideConditionalEntries_BothLoad()
    {
        var config = Load("{ \"sway\": { \"numbers\": 1 }, \"conditional\": [ { \"when\": { \"light\": \"night\" }, \"traits\": { \"might\": { \"meleePercent\": 10 } } } ] }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(1, config.Sways.Count);
        Assert.AreEqual(1, config.CultureConditionals["orcs"].Count);
    }

    [TestMethod]
    public void Sway_TheTwoExampleBlocksOfTheDoc_Load()
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"),
            "{ \"cultures\": {"
            + " \"fearful\": { \"sway\": { \"casualtyLoss\": 0.4, \"killGain\": 1.0, \"numbers\": 1.0, \"winning\": 1.0, \"leaderLoss\": 25 } },"
            + " \"raging\": { \"sway\": { \"casualtyLoss\": 0.7, \"killGain\": 1.5, \"numbers\": 0.5, \"winning\": 0.5, \"leaderRage\": { \"seconds\": 60, \"meleePercent\": 25 } } } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(0, config.SkippedRows);
        Assert.IsTrue(config.Sways["fearful"].HasLeaderLoss && !config.Sways["fearful"].HasRage);
        Assert.IsTrue(config.Sways["raging"].HasRage && !config.Sways["raging"].HasLeaderLoss);
        Assert.IsTrue(config.Sways["fearful"].DriftsMorale && config.Sways["raging"].DriftsMorale);
    }

    [TestMethod]
    public void Sway_TwoCultures_OneBad_TheOtherLoads()
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"),
            "{ \"cultures\": { \"a\": { \"sway\": { \"numbers\": 9 } }, \"b\": { \"sway\": { \"numbers\": 1 } } } }");

        var config = _sut.GetConfig();

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Sways.ContainsKey("a"));
        Assert.IsTrue(config.Sways.ContainsKey("b"));
    }
}
