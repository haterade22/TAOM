using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

// The decisions behind a battle's static conditions (#1652, slice 1): which light an hour is, which weather a scene's densities
// make, which ground a scene name or a terrain gives. Pure numbers and names in, a condition out; the reader that takes them
// off the engine's scene is MissionConditionsReader (wiring pins in MissionConditionsWiringTests).

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class MissionConditionRulesTests
{
    private static ConditionsConfig Bands() => new ConditionsConfig();

    private static ConditionsConfig WithScenes(params (string Prefix, GroundCondition Ground)[] scenes)
    {
        var bands = new ConditionsConfig();
        foreach (var (prefix, ground) in scenes)
            bands.SceneGrounds[prefix] = ground;
        return bands;
    }

    [TestMethod]
    public void Defaults_AreTheBandsOfTheBrief()
    {
        var bands = Bands();

        Assert.AreEqual(6f, bands.DayFrom);
        Assert.AreEqual(20f, bands.NightFrom);
        Assert.AreEqual(0, bands.SceneGrounds.Count);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(3f)]
    [DataRow(5.99f)]
    public void Light_BelowDayFrom_IsNight(float hour)
    {
        Assert.AreEqual(LightCondition.Night, MissionConditionRules.LightOf(hour, Bands()));
    }

    [DataTestMethod]
    [DataRow(6f, LightCondition.Day)]
    [DataRow(12f, LightCondition.Day)]
    [DataRow(19.99f, LightCondition.Day)]
    [DataRow(20f, LightCondition.Night)]
    [DataRow(22f, LightCondition.Night)]
    [DataRow(23.99f, LightCondition.Night)]
    [DataRow(24f, LightCondition.Night)]
    public void Light_Band_DayAndNight_Boundaries(float hour, LightCondition expected)
    {
        Assert.AreEqual(expected, MissionConditionRules.LightOf(hour, Bands()));
    }

    [TestMethod]
    public void Light_UsesTheConfiguredBand()
    {
        var bands = new ConditionsConfig { DayFrom = 7f, NightFrom = 18f };

        Assert.AreEqual(LightCondition.Night, MissionConditionRules.LightOf(6.5f, bands));
        Assert.AreEqual(LightCondition.Day, MissionConditionRules.LightOf(7f, bands));
        Assert.AreEqual(LightCondition.Night, MissionConditionRules.LightOf(18f, bands));
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    [DataRow(-0.5f)]
    [DataRow(24.5f)]
    public void Light_AnHourThatIsNoHour_IsNone(float hour)
    {
        Assert.AreEqual(LightCondition.None, MissionConditionRules.LightOf(hour, Bands()));
    }

    [TestMethod]
    public void Light_CustomBattleHours_ReadAsTheNamesSuggest()
    {
        // Custom Battle's five times (BannerlordMissions.CreateAtmosphereInfoForMission): 6, 12, 15, 18 and 22.
        var read = new[] { 6f, 12f, 15f, 18f, 22f }.Select(h => MissionConditionRules.LightOf(h, Bands())).ToArray();

        CollectionAssert.AreEqual(
            new[] { LightCondition.Day, LightCondition.Day, LightCondition.Day, LightCondition.Day, LightCondition.Night }, read);
    }

    [TestMethod]
    public void Weather_RainAboveThreshold_IsRain()
    {
        var bands = new ConditionsConfig { RainFrom = 0.2f };

        Assert.AreEqual(WeatherCondition.Rain, MissionConditionRules.WeatherOf(0.2f, 0f, 0f, bands), "at the threshold counts");
        Assert.AreEqual(WeatherCondition.Rain, MissionConditionRules.WeatherOf(0.9f, 0f, 0f, bands));
        Assert.AreEqual(WeatherCondition.Clear, MissionConditionRules.WeatherOf(0.19f, 0f, 0f, bands));
    }

    [TestMethod]
    public void Weather_SnowAboveThreshold_IsSnow()
    {
        var bands = new ConditionsConfig { SnowFrom = 0.3f };

        Assert.AreEqual(WeatherCondition.Snow, MissionConditionRules.WeatherOf(0f, 0.3f, 0f, bands));
        Assert.AreEqual(WeatherCondition.Clear, MissionConditionRules.WeatherOf(0f, 0.29f, 0f, bands));
    }

    [TestMethod]
    public void Weather_FogAboveThreshold_IsFog()
    {
        var bands = new ConditionsConfig { FogFrom = 0.4f };

        Assert.AreEqual(WeatherCondition.Fog, MissionConditionRules.WeatherOf(0f, 0f, 0.4f, bands));
        Assert.AreEqual(WeatherCondition.Clear, MissionConditionRules.WeatherOf(0f, 0f, 0.39f, bands));
    }

    [TestMethod]
    public void Weather_SnowBeatsRain_WhenBothAreAboveTheirThresholds()
    {
        Assert.AreEqual(WeatherCondition.Snow, MissionConditionRules.WeatherOf(0.9f, 0.9f, 0f, Bands()),
            "a scene that snows and rains at once is a snowing scene: the rarer, more specific state wins");
    }

    [TestMethod]
    public void Weather_PrecipitationBeatsFog()
    {
        Assert.AreEqual(WeatherCondition.Rain, MissionConditionRules.WeatherOf(0.9f, 0f, 0.9f, Bands()));
        Assert.AreEqual(WeatherCondition.Snow, MissionConditionRules.WeatherOf(0f, 0.9f, 0.9f, Bands()));
    }

    [TestMethod]
    public void Weather_AllBelowTheirThresholds_IsClear()
    {
        Assert.AreEqual(WeatherCondition.Clear, MissionConditionRules.WeatherOf(0f, 0f, 0f, Bands()));
        Assert.AreEqual(WeatherCondition.Clear, MissionConditionRules.WeatherOf(-1f, -1f, -1f, Bands()), "a negative density is no weather");
    }

    [DataTestMethod]
    [DataRow(float.NaN, 0f, 0f)]
    [DataRow(0f, float.NaN, 0f)]
    [DataRow(0f, 0f, float.NaN)]
    [DataRow(0.9f, float.NaN, 0f)]
    [DataRow(float.PositiveInfinity, 0f, 0f)]
    public void Weather_ADensityThatIsNoNumber_IsNone(float rain, float snow, float fog)
    {
        Assert.AreEqual(WeatherCondition.None, MissionConditionRules.WeatherOf(rain, snow, fog, Bands()),
            "an unknown reading is no weather, not clear: a rule never fires on a guess");
    }

    [TestMethod]
    public void Ground_LongestScenePrefixWins()
    {
        var bands = WithScenes(("battle_terrain", GroundCondition.Plain), ("battle_terrain_f", GroundCondition.Forest),
            ("battle_terrain_fo", GroundCondition.Swamp));

        Assert.AreEqual(GroundCondition.Swamp, MissionConditionRules.GroundOf("battle_terrain_fo_01", false, TerrainType.Plain, bands));
        Assert.AreEqual(GroundCondition.Forest, MissionConditionRules.GroundOf("battle_terrain_f_x", false, TerrainType.Plain, bands));
        Assert.AreEqual(GroundCondition.Plain, MissionConditionRules.GroundOf("battle_terrain_029", false, TerrainType.Plain, bands));
    }

    [TestMethod]
    public void Ground_ScenePrefixIsAPrefix_NotAContains()
    {
        var bands = WithScenes(("terrain", GroundCondition.Forest));

        Assert.AreEqual(GroundCondition.None, MissionConditionRules.GroundOf("battle_terrain_029", false, TerrainType.Plain, bands));
    }

    [TestMethod]
    public void Ground_ScenePrefixIgnoresCase()
    {
        var bands = WithScenes(("Battle_Terrain_F", GroundCondition.Forest));

        Assert.AreEqual(GroundCondition.Forest, MissionConditionRules.GroundOf("battle_terrain_f_02", false, TerrainType.Plain, bands));
    }

    [TestMethod]
    public void Ground_ScenePrefixBeatsTerrain()
    {
        var bands = WithScenes(("mountain_pass", GroundCondition.Mountain));

        Assert.AreEqual(GroundCondition.Mountain, MissionConditionRules.GroundOf("mountain_pass_2", true, TerrainType.Plain, bands));
    }

    [TestMethod]
    public void Ground_NoPrefixMatch_FallsBackToAValidTerrain()
    {
        var bands = WithScenes(("mountain_pass", GroundCondition.Mountain));

        Assert.AreEqual(GroundCondition.Forest, MissionConditionRules.GroundOf("some_other_scene", true, TerrainType.Forest, bands));
    }

    [TestMethod]
    public void Ground_InvalidTerrain_IsNone()
    {
        // Mission.TerrainType answers Water for an invalid one (Mission.cs:1079-1087), which is no ground.
        Assert.AreEqual(GroundCondition.None, MissionConditionRules.GroundOf("some_scene", false, TerrainType.Water, Bands()));
        Assert.AreEqual(GroundCondition.None, MissionConditionRules.GroundOf("some_scene", false, TerrainType.Forest, Bands()),
            "an invalid terrain is not read at all, whatever value it carries");
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void Ground_NoSceneName_UsesTheTerrain(string? scene)
    {
        var bands = WithScenes(("a", GroundCondition.Forest));

        Assert.AreEqual(GroundCondition.Desert, MissionConditionRules.GroundOf(scene, true, TerrainType.Desert, bands));
        Assert.AreEqual(GroundCondition.None, MissionConditionRules.GroundOf(scene, false, TerrainType.Desert, bands));
    }

    // The documented map. Every engine terrain has a row, so a terrain the engine adds in an update fails the second test
    // until someone decides what it is.
    private static readonly (TerrainType Terrain, GroundCondition Ground)[] Map =
    {
        (TerrainType.Plain, GroundCondition.Plain),
        (TerrainType.RuralArea, GroundCondition.Plain),
        (TerrainType.Steppe, GroundCondition.Steppe),
        (TerrainType.Desert, GroundCondition.Desert),
        (TerrainType.Dune, GroundCondition.Desert),
        (TerrainType.Forest, GroundCondition.Forest),
        (TerrainType.Snow, GroundCondition.Snow),
        (TerrainType.Swamp, GroundCondition.Swamp),
        (TerrainType.Mountain, GroundCondition.Mountain),
        (TerrainType.Canyon, GroundCondition.Mountain),
        (TerrainType.Cliff, GroundCondition.Mountain),
        (TerrainType.Fording, GroundCondition.None),
        (TerrainType.Lake, GroundCondition.None),
        (TerrainType.Water, GroundCondition.None),
        (TerrainType.River, GroundCondition.None),
        (TerrainType.Bridge, GroundCondition.None),
        (TerrainType.CoastalSea, GroundCondition.None),
        (TerrainType.OpenSea, GroundCondition.None),
        (TerrainType.Beach, GroundCondition.None),
        (TerrainType.NonNavigableRiver, GroundCondition.None),
        (TerrainType.LandRestriction, GroundCondition.None),
        (TerrainType.SeaRestriction, GroundCondition.None),
        (TerrainType.UnderBridge, GroundCondition.None),
    };

    [TestMethod]
    public void Ground_EachTerrainValue_MapsToItsDocumentedGround()
    {
        foreach (var (terrain, ground) in Map)
            Assert.AreEqual(ground, MissionConditionRules.GroundOfTerrain(terrain), terrain.ToString());
    }

    [TestMethod]
    public void Ground_EveryEngineTerrainValue_HasARowInTheDocumentedMap()
    {
        var mapped = Map.Select(m => m.Terrain).ToList();

        foreach (TerrainType terrain in Enum.GetValues(typeof(TerrainType)))
            CollectionAssert.Contains(mapped, terrain, terrain + " has no documented ground");
        Assert.AreEqual(mapped.Count, mapped.Distinct().Count());
    }

    [TestMethod]
    public void Ground_ATerrainValueThatIsNotInTheEnum_IsNone()
    {
        Assert.AreEqual(GroundCondition.None, MissionConditionRules.GroundOfTerrain((TerrainType)999));
        Assert.AreEqual(GroundCondition.None, MissionConditionRules.GroundOfTerrain((TerrainType)(-1)));
    }

    [TestMethod]
    public void Names_RoundTrip_ForEveryValueTheDataFilesMayName()
    {
        foreach (var ground in new[] { GroundCondition.Plain, GroundCondition.Steppe, GroundCondition.Desert, GroundCondition.Forest,
                     GroundCondition.Snow, GroundCondition.Swamp, GroundCondition.Mountain })
        {
            Assert.IsTrue(ConditionNames.TryGround(ConditionNames.NameOf(ground), out var back));
            Assert.AreEqual(ground, back);
        }
        Assert.IsFalse(ConditionNames.TryGround("none", out _), "none is the absence of a ground, not one a row can ask for");
        Assert.IsFalse(ConditionNames.TryGround("Forest", out _), "a name is exact");
        Assert.IsFalse(ConditionNames.TryGround(null, out _));
        Assert.IsTrue(ConditionNames.TryLight("day", out var day) && day == LightCondition.Day);
        Assert.IsTrue(ConditionNames.TryLight("night", out var night) && night == LightCondition.Night);
        Assert.IsFalse(ConditionNames.TryLight("none", out _));
        Assert.IsFalse(ConditionNames.TryLight("dusk", out _));
        foreach (var weather in new[] { WeatherCondition.Clear, WeatherCondition.Rain, WeatherCondition.Snow, WeatherCondition.Fog })
        {
            Assert.IsTrue(ConditionNames.TryWeather(ConditionNames.NameOf(weather), out var back));
            Assert.AreEqual(weather, back);
        }
        Assert.IsFalse(ConditionNames.TryWeather("none", out _));
        Assert.AreEqual("none", ConditionNames.NameOf(LightCondition.None));
        Assert.AreEqual("none", ConditionNames.NameOf(WeatherCondition.None));
        Assert.AreEqual("none", ConditionNames.NameOf(GroundCondition.None));
    }

    [TestMethod]
    public void MissionConditions_NeutralIsNoneOnEveryAxis_AndNotInAMission()
    {
        var neutral = MissionConditions.Neutral;

        Assert.AreEqual(LightCondition.None, neutral.Light);
        Assert.AreEqual(WeatherCondition.None, neutral.Weather);
        Assert.AreEqual(GroundCondition.None, neutral.Ground);
        Assert.IsFalse(neutral.Siege);
        Assert.IsFalse(neutral.InMission);
        Assert.IsTrue(new MissionConditions(LightCondition.None, WeatherCondition.None, GroundCondition.None, false).InMission,
            "a mission that read nothing is still a mission: its siege flag is a fact");
    }

    [TestMethod]
    public void Read_ComposesEveryAxis_FromTheEnginesNumbers()
    {
        var bands = WithScenes(("battle_terrain_f", GroundCondition.Forest));

        var reading = MissionConditionRules.Read(hour: 22f, rain: 0.8f, snow: 0f, fog: 0f, sceneName: "battle_terrain_f_01",
            hasValidTerrain: true, terrain: TerrainType.Plain, siege: true, bands);

        Assert.AreEqual(LightCondition.Night, reading.Conditions.Light);
        Assert.AreEqual(WeatherCondition.Rain, reading.Conditions.Weather);
        Assert.AreEqual(GroundCondition.Forest, reading.Conditions.Ground);
        Assert.IsTrue(reading.Conditions.Siege);
        Assert.IsTrue(reading.Conditions.InMission, "a read mission is a mission");
        Assert.AreEqual(22f, reading.Hour);
        Assert.AreEqual("battle_terrain_f_01", reading.Scene);
    }

    [TestMethod]
    public void Read_EveryFloatThatIsNaN_GivesNoneOnItsAxis_AndTheOthersStillRead()
    {
        var reading = MissionConditionRules.Read(float.NaN, float.NaN, 0f, 0f, "x", true, TerrainType.Steppe, false, Bands());

        Assert.AreEqual(LightCondition.None, reading.Conditions.Light);
        Assert.AreEqual(WeatherCondition.None, reading.Conditions.Weather);
        Assert.AreEqual(GroundCondition.Steppe, reading.Conditions.Ground);
        Assert.IsFalse(reading.Conditions.Siege);
        Assert.IsTrue(reading.Conditions.InMission);
    }

    [TestMethod]
    public void ReadingLine_IsTheFormatTheBriefNames_WithTheDensitiesAppended()
    {
        var reading = MissionConditionRules.Read(12f, 0f, 0f, 0.05f, "battle_terrain_029", false, TerrainType.Water, false, Bands());

        Assert.AreEqual("[TroopRoles] conditions: light=day weather=clear ground=none siege=false hour=12.0 scene=battle_terrain_029 rain=0.00 snow=0.00 fog=0.05",
            reading.ToLogLine());
    }

    [TestMethod]
    public void ReadingLine_NumbersAreInvariant_ANaNPrintsAsNaN_AndANullSceneIsEmpty()
    {
        var previous = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
            var reading = MissionConditionRules.Read(float.NaN, 0.5f, 0f, 0f, null, false, TerrainType.Water, true, Bands());

            Assert.AreEqual("[TroopRoles] conditions: light=none weather=rain ground=none siege=true hour=NaN scene= rain=0.50 snow=0.00 fog=0.00", reading.ToLogLine());
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = previous;
        }
    }
}
