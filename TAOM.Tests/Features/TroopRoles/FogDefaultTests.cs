using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

// Fog is off unless the data switches it on (#1652 slice 3, from run 20261129-015912): a clear noon battle read fog=1.00, so the engine's
// fog value is not a share of fogginess and the old default threshold of 0.1 called every battle foggy. The code default is now a threshold
// no fog value reaches; a file that names fogFrom turns fog on at that value.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class FogDefaultTests
{
    [TestMethod]
    public void Weather_NoFogFromInTheData_AFogReadingOfOne_IsClear()
    {
        var bands = new ConditionsConfig();

        Assert.AreEqual(WeatherCondition.Clear, MissionConditionRules.WeatherOf(0f, 0f, 1.0f, bands));
        Assert.AreEqual(WeatherCondition.Clear, MissionConditionRules.WeatherOf(0f, 0f, 1000000f, bands), "no value of the engine's fog reaches an unset threshold");
    }

    [TestMethod]
    public void Weather_FogFromHalf_AFogReadingOfOne_IsFog()
    {
        var bands = new ConditionsConfig { FogFrom = 0.5f };

        Assert.AreEqual(WeatherCondition.Fog, MissionConditionRules.WeatherOf(0f, 0f, 1.0f, bands));
        Assert.AreEqual(WeatherCondition.Clear, MissionConditionRules.WeatherOf(0f, 0f, 0.49f, bands));
    }

    [TestMethod]
    public void Weather_TheFogSwitchedOffByAnUnsetThreshold_DoesNotTurnTheReadingIntoNone()
    {
        Assert.AreNotEqual(WeatherCondition.None, MissionConditionRules.WeatherOf(0f, 0f, 1.0f, new ConditionsConfig()),
            "the reading is valid: it is clear weather, not an unread one");
    }

    [TestMethod]
    public void Weather_RainStillBeatsAnUnsetFog()
    {
        Assert.AreEqual(WeatherCondition.Rain, MissionConditionRules.WeatherOf(0.5f, 0f, 1.0f, new ConditionsConfig()));
    }

    [TestMethod]
    public void Read_TheClearNoonBattleOfRun_20261129_015912_IsClear_AndTheLineStillPrintsTheFogValue()
    {
        var reading = MissionConditionRules.Read(12f, 0f, 0f, 1.0f, "battle_terrain_a", false, TerrainType.Water, false, new ConditionsConfig());

        Assert.AreEqual(WeatherCondition.Clear, reading.Conditions.Weather);
        StringAssert.Contains(reading.ToLogLine(), "weather=clear");
        StringAssert.Contains(reading.ToLogLine(), "fog=1.00");
    }

    [TestMethod]
    public void TheDefault_IsPositiveInfinity()
    {
        Assert.IsTrue(float.IsPositiveInfinity(ConditionsConfig.DefaultFogFrom));
        Assert.IsTrue(float.IsPositiveInfinity(new ConditionsConfig().FogFrom));
        Assert.AreEqual(0.1f, ConditionsConfig.DefaultDensityFrom, "rain and snow keep their estimate");
        Assert.AreEqual(0.1f, new ConditionsConfig().RainFrom);
        Assert.AreEqual(0.1f, new ConditionsConfig().SnowFrom);
    }

    // ---- the loader ----

    private string _tempDir = null!;
    private string _configDir = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesFog_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        File.WriteAllText(Path.Combine(_configDir, "troop_roles_generated.json"), "{}");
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

    private TroopRolesConfig Load(string json)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), json);
        return _sut.GetConfig();
    }

    [TestMethod]
    public void Loader_NoConditionsBlock_LeavesFogOff()
    {
        Assert.IsTrue(float.IsPositiveInfinity(Load("{}").Conditions.FogFrom));
    }

    [TestMethod]
    public void Loader_AConditionsBlockWithoutFogFrom_LeavesFogOff_AndKeepsTheOtherValues()
    {
        var config = Load("{ \"conditions\": { \"rainFrom\": 0.3 } }");

        Assert.IsTrue(float.IsPositiveInfinity(config.Conditions.FogFrom));
        Assert.AreEqual(0.3f, config.Conditions.RainFrom);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void Loader_FogFromNamed_TurnsFogOnAtThatValue()
    {
        var config = Load("{ \"conditions\": { \"fogFrom\": 0.5 } }");

        Assert.AreEqual(0.5f, config.Conditions.FogFrom);
        Assert.AreEqual(WeatherCondition.Fog, MissionConditionRules.WeatherOf(0f, 0f, 1.0f, config.Conditions));
    }

    [TestMethod]
    public void Loader_TheShippedValueOf100_StaysValid_AndNoBattleReachesIt()
    {
        var config = Load("{ \"conditions\": { \"fogFrom\": 100 } }");

        Assert.AreEqual(100f, config.Conditions.FogFrom);
        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(WeatherCondition.Clear, MissionConditionRules.WeatherOf(0f, 0f, 1.0f, config.Conditions));
    }

    [TestMethod]
    public void Loader_ABadFogFrom_RevertsToOff_AndCounts()
    {
        var config = Load("{ \"conditions\": { \"fogFrom\": -2 } }");

        Assert.IsTrue(float.IsPositiveInfinity(config.Conditions.FogFrom), "a typo must not turn fog on at the old threshold");
        Assert.AreEqual(1, config.SkippedRows);
    }
}
