using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.SiegeGateLink;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.SiegeGateLink;

[TestClass]
public class SiegeGateLinkConfigProviderTests
{
    private string _fixtureDir = null!;
    private string _configPath = null!;
    private IModLogger _logger = null!;
    private SiegeGateLinkConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _fixtureDir = RepoPaths.RepoPath(".tmp", "siege-gate-link-tests", Guid.NewGuid().ToString("N"));
        var siegeDir = Path.Combine(_fixtureDir, "siege");
        Directory.CreateDirectory(siegeDir);
        _configPath = Path.Combine(siegeDir, "siege_gate_link.json");
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(_fixtureDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new SiegeGateLinkConfigProvider(paths, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_fixtureDir))
            Directory.Delete(_fixtureDir, true);
    }

    [TestMethod]
    public void Config_CompiledDefault_IsDisabledWithNoScenes()
    {
        var config = new SiegeGateLinkConfig();

        Assert.IsFalse(config.Enabled);
        Assert.AreEqual(0, config.Scenes.Length);
        Assert.IsFalse(config.IsSceneListed("taom_rohan_castle_helms_deep_forceatmo"));
        AssertSquadSettings(config, 12, 0.35d, 6, 30d);
    }

    [TestMethod]
    public void Config_MissingSquadSettings_UsesDefaultsWithoutWarning()
    {
        File.WriteAllText(_configPath, "{\"enabled\":true,\"scenes\":[\"scene\"]}");

        AssertSquadSettings(_sut.Config, 12, 0.35d, 6, 30d);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow(1, 0.01d, 1, 0.01d)]
    [DataRow(48, 0.8d, 20, 600d)]
    [DataRow(int.MaxValue, 1d, int.MaxValue, double.MaxValue)]
    public void Config_ValidSquadSettings_PreservesValuesWithoutWarning(
        int squadMax, double squadShare, int smallArmyMax, double giveUpSeconds)
    {
        var json = ValidSquadSettings();
        json["squadMax"] = squadMax;
        json["squadShare"] = squadShare;
        json["smallArmyMax"] = smallArmyMax;
        json["giveUpSeconds"] = giveUpSeconds;
        File.WriteAllText(_configPath, json.ToString());

        AssertSquadSettings(_sut.Config, squadMax, squadShare, smallArmyMax, giveUpSeconds);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow("squadMax", "0")]
    [DataRow("squadMax", "-1")]
    [DataRow("squadMax", "1.5")]
    [DataRow("squadMax", "2147483648")]
    [DataRow("squadMax", "99999999999999999999999999999999")]
    [DataRow("squadMax", "\"12\"")]
    [DataRow("squadMax", "true")]
    [DataRow("squadMax", "null")]
    [DataRow("squadMax", "[]")]
    [DataRow("squadMax", "{}")]
    [DataRow("smallArmyMax", "0")]
    [DataRow("smallArmyMax", "-1")]
    [DataRow("smallArmyMax", "1.5")]
    [DataRow("smallArmyMax", "2147483648")]
    [DataRow("smallArmyMax", "99999999999999999999999999999999")]
    [DataRow("smallArmyMax", "\"6\"")]
    [DataRow("smallArmyMax", "true")]
    [DataRow("smallArmyMax", "null")]
    [DataRow("smallArmyMax", "[]")]
    [DataRow("smallArmyMax", "{}")]
    [DataRow("squadShare", "0")]
    [DataRow("squadShare", "-0.1")]
    [DataRow("squadShare", "1.01")]
    [DataRow("squadShare", "NaN")]
    [DataRow("squadShare", "Infinity")]
    [DataRow("squadShare", "-Infinity")]
    [DataRow("squadShare", "\"0.5\"")]
    [DataRow("squadShare", "true")]
    [DataRow("squadShare", "null")]
    [DataRow("squadShare", "[]")]
    [DataRow("squadShare", "{}")]
    [DataRow("giveUpSeconds", "0")]
    [DataRow("giveUpSeconds", "-1")]
    [DataRow("giveUpSeconds", "NaN")]
    [DataRow("giveUpSeconds", "Infinity")]
    [DataRow("giveUpSeconds", "-Infinity")]
    [DataRow("giveUpSeconds", "\"30\"")]
    [DataRow("giveUpSeconds", "true")]
    [DataRow("giveUpSeconds", "null")]
    [DataRow("giveUpSeconds", "[]")]
    [DataRow("giveUpSeconds", "{}")]
    public void Config_OneInvalidSquadSetting_RevertsOnlyThatKeyAndWarnsOnce(string key, string literal)
    {
        var json = ValidSquadSettings();
        json.Remove(key);
        File.WriteAllText(_configPath, json.ToString().TrimEnd('}') + ",\"" + key + "\":" + literal + "}");

        Assert.IsTrue(_sut.Config.Enabled);
        CollectionAssert.AreEqual(new[] { "scene" }, _sut.Config.Scenes);
        AssertSquadSettings(_sut.Config,
            key == "squadMax" ? 12 : 18,
            key == "squadShare" ? 0.35d : 0.5d,
            key == "smallArmyMax" ? 6 : 8,
            key == "giveUpSeconds" ? 30d : 45d);
        Assert.AreSame(_sut.Config, _sut.Config);
        _logger.Received(2).LogWarning(Arg.Any<string>());
        _logger.Received(1).LogWarning(Arg.Is<string>(message => message.Contains(key)));
        _logger.Received(1).LogWarning(Arg.Is<string>(message => message.Contains("1 setting(s)")));
    }

    [TestMethod]
    public void Config_AllSquadSettingsInvalid_WarnsOncePerKeyAndPreservesScene()
    {
        File.WriteAllText(_configPath,
            "{\"enabled\":true,\"scenes\":[\"scene\"],\"squadMax\":0,\"squadShare\":2," +
            "\"smallArmyMax\":-1,\"giveUpSeconds\":0}");

        Assert.IsTrue(_sut.Config.Enabled);
        Assert.IsTrue(_sut.Config.IsSceneListed("scene"));
        AssertSquadSettings(_sut.Config, 12, 0.35d, 6, 30d);
        _logger.Received(5).LogWarning(Arg.Any<string>());
        _logger.Received(1).LogWarning(Arg.Is<string>(message => message.Contains("4 setting(s)")));
    }

    [TestMethod]
    public void Config_SmallArmyMaxAboveSquadMax_IsCutToSquadMaxWithAWarning()
    {
        var json = ValidSquadSettings();
        json["squadMax"] = 5;
        json["smallArmyMax"] = 9;
        File.WriteAllText(_configPath, json.ToString());

        Assert.AreEqual(5, _sut.Config.SquadMax);
        Assert.AreEqual(5, _sut.Config.SmallArmyMax);
        _logger.Received(1).LogWarning(Arg.Is<string>(message => message.Contains("smallArmyMax")));
    }

    private static JObject ValidSquadSettings() => new JObject
    {
        ["enabled"] = true,
        ["scenes"] = new JArray("scene"),
        ["squadMax"] = 18,
        ["squadShare"] = 0.5d,
        ["smallArmyMax"] = 8,
        ["giveUpSeconds"] = 45d
    };

    private static void AssertSquadSettings(SiegeGateLinkConfig config,
        int squadMax, double squadShare, int smallArmyMax, double giveUpSeconds)
    {
        Assert.AreEqual(squadMax, config.SquadMax);
        Assert.AreEqual(squadShare, config.SquadShare);
        Assert.AreEqual(smallArmyMax, config.SmallArmyMax);
        Assert.AreEqual(giveUpSeconds, config.GiveUpSeconds);
    }

    [TestMethod]
    public void Config_MissingFile_IsDisabledAndWarnsOnce()
    {
        AssertDisabledWithOneWarning("not found");
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("{ not json")]
    [DataRow("{\"enabled\":true,\"scenes\":[")]
    public void Config_BadJson_IsDisabledAndWarnsOnce(string json)
    {
        File.WriteAllText(_configPath, json);

        AssertDisabledWithOneWarning("could not be read");
    }

    [DataTestMethod]
    [DataRow("[]")]
    [DataRow("true")]
    [DataRow("1")]
    [DataRow("null")]
    [DataRow("\"scene\"")]
    public void Config_RootNotAnObject_IsDisabledAndWarnsOnce(string json)
    {
        File.WriteAllText(_configPath, json);

        AssertDisabledWithOneWarning("object");
    }

    [DataTestMethod]
    [DataRow("{}", "enabled")]
    [DataRow("{\"Enabled\":true,\"scenes\":[\"scene\"]}", "enabled")]
    [DataRow("{\"scenes\":[\"scene\"]}", "enabled")]
    [DataRow("{\"enabled\":true}", "scenes")]
    [DataRow("{\"enabled\":true,\"Scenes\":[\"scene\"]}", "scenes")]
    public void Config_RequiredFieldMissing_IsDisabledAndWarnsOnce(string json, string key)
    {
        File.WriteAllText(_configPath, json);

        AssertDisabledWithOneWarning(key);
    }

    [DataTestMethod]
    [DataRow("\"true\"")]
    [DataRow("1")]
    [DataRow("0")]
    [DataRow("null")]
    [DataRow("[]")]
    [DataRow("{}")]
    public void Config_EnabledNotBoolean_IsDisabledAndWarnsOnce(string literal)
    {
        File.WriteAllText(_configPath, "{\"enabled\":" + literal + ",\"scenes\":[\"scene\"]}");

        AssertDisabledWithOneWarning("enabled");
    }

    [DataTestMethod]
    [DataRow("\"scene\"")]
    [DataRow("1")]
    [DataRow("true")]
    [DataRow("null")]
    [DataRow("{}")]
    public void Config_ScenesNotArray_IsDisabledAndWarnsOnce(string literal)
    {
        File.WriteAllText(_configPath, "{\"enabled\":true,\"scenes\":" + literal + "}");

        AssertDisabledWithOneWarning("scenes");
    }

    [DataTestMethod]
    [DataRow("null")]
    [DataRow("1")]
    [DataRow("true")]
    [DataRow("[]")]
    [DataRow("{}")]
    public void Config_SceneEntryNotString_IsDisabledAndWarnsOnce(string literal)
    {
        File.WriteAllText(_configPath, "{\"enabled\":true,\"scenes\":[\"valid\"," + literal + "]}");

        AssertDisabledWithOneWarning("scenes[1]");
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow(" ")]
    [DataRow("\t\r\n")]
    public void Config_SceneEntryBlank_IsDisabledAndWarnsOnce(string scene)
    {
        File.WriteAllText(_configPath, new JObject
        {
            ["enabled"] = true,
            ["scenes"] = new JArray("valid", scene)
        }.ToString());

        AssertDisabledWithOneWarning("scenes[1]");
    }

    [DataTestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Config_ValidFile_PreservesEnabledAndScenesWithoutWarning(bool enabled)
    {
        File.WriteAllText(_configPath, new JObject
        {
            ["enabled"] = enabled,
            ["scenes"] = new JArray("scene_a", "scene_b")
        }.ToString());

        Assert.AreEqual(enabled, _sut.Config.Enabled);
        CollectionAssert.AreEqual(new[] { "scene_a", "scene_b" }, _sut.Config.Scenes);
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    public void Config_EmptySceneList_IsAcceptedAndMatchesNothing()
    {
        File.WriteAllText(_configPath, "{\"enabled\":true,\"scenes\":[]}");

        Assert.IsTrue(_sut.Config.Enabled);
        Assert.AreEqual(0, _sut.Config.Scenes.Length);
        Assert.IsFalse(_sut.Config.IsSceneListed("scene"));
        _logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [DataTestMethod]
    [DataRow("scene_a", true)]
    [DataRow("scene_b", true)]
    [DataRow("SCENE_A", false)]
    [DataRow("scene", false)]
    [DataRow("scene_a ", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void IsSceneListed_SceneName_RequiresAnExactOrdinalMatch(string? scene, bool expected)
    {
        File.WriteAllText(_configPath, "{\"enabled\":true,\"scenes\":[\"scene_a\",\"scene_b\"]}");

        Assert.AreEqual(expected, _sut.Config.IsSceneListed(scene));
    }

    [TestMethod]
    public void Config_FileEditedAfterFirstRead_KeepsTheLoadedConfig()
    {
        File.WriteAllText(_configPath, "{\"enabled\":true,\"scenes\":[\"scene\"]}");
        var original = _sut.Config;

        File.WriteAllText(_configPath, "{\"enabled\":false,\"scenes\":[]}");

        Assert.AreSame(original, _sut.Config);
        Assert.IsTrue(_sut.Config.Enabled);
        Assert.IsTrue(_sut.Config.IsSceneListed("scene"));
        _logger.Received(1).LogInfo(Arg.Any<string>());
    }

    private void AssertDisabledWithOneWarning(string reason)
    {
        Assert.IsFalse(_sut.Config.Enabled);
        Assert.AreEqual(0, _sut.Config.Scenes.Length);
        Assert.IsFalse(_sut.Config.IsSceneListed("valid"));
        _logger.Received(1).LogWarning(Arg.Any<string>());
        _logger.Received(1).LogWarning(Arg.Is<string>(message =>
            message.Contains(reason) && message.Contains("disabled")));
    }

    [TestMethod]
    public void ShippedConfig_Enabled_PreservesSceneListAndShipsSquadDefaults()
    {
        var path = RepoPaths.RepoPath("Main", "_Module", "ModuleData", "siege", "siege_gate_link.json");
        Assert.IsTrue(File.Exists(path), "The siege gate link config must ship with the module.");
        var json = JObject.Parse(File.ReadAllText(path));

        Assert.AreEqual(JTokenType.Boolean, json["enabled"]?.Type);
        Assert.AreEqual(true, json["enabled"]?.Value<bool>());
        Assert.AreEqual(JTokenType.Array, json["scenes"]?.Type);
        CollectionAssert.AreEqual(new[]
            {
                "taom_rohan_castle_helms_deep_forceatmo",
                "taom_gondor_town_lossarnach_forceatmo",
                "taom_gondor_town_osgiliath_e_forceatmo",
                "taom_gondor_town_osgiliath_w_forceatmo",
                "taom_gondor_town_pelargir_forceatmo",
                "temp_mission_scene",
                "wip_taom_gondor_town_calembel_forceatmo"
            },
            json["scenes"]!.ToObject<string[]>());
        Assert.AreEqual(12, json["squadMax"]?.Value<int>());
        Assert.AreEqual(0.35d, json["squadShare"]?.Value<double>());
        Assert.AreEqual(6, json["smallArmyMax"]?.Value<int>());
        Assert.AreEqual(30d, json["giveUpSeconds"]?.Value<double>());
    }
}
