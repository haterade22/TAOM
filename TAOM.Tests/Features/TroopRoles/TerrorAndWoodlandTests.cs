using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features;
using TAOM.Features.CombatMechanics;
using TAOM.Features.CoopInterop;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TerrorAndWoodlandTests
{
    private const float Delta = 0.0001f;

    private static TroopRolesConfigProvider ShippedProvider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static TroopRoleResolver ShippedResolver() =>
        new TroopRoleResolver(ShippedProvider(), RaceManager(("cave_troll", 11), ("hill_troll", 12), ("goblin", 13)));

    private static TroopRolesConfig LoadHandJson(string json, out IModLogger logger)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "TAOM_Part1_" + Path.GetRandomFileName());
        var configDir = Path.Combine(tempDir, "troop_roles");
        Directory.CreateDirectory(configDir);
        try
        {
            File.WriteAllText(Path.Combine(configDir, "troop_roles.json"), json);
            File.WriteAllText(Path.Combine(configDir, "troop_roles_generated.json"), "{}");
            var pathService = Substitute.For<IPathService>();
            pathService.ModuleDataPath.Returns(tempDir);
            logger = Substitute.For<IModLogger>();
            return new TroopRolesConfigProvider(pathService, logger).GetConfig();
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    // ---- A. Terror ----

    [DataTestMethod]
    [DataRow(0.5f)]
    [DataRow(100f)]
    [DataRow(200f)]
    public void TerrorValidator_AcceptsAboveZeroUpToTwoHundred(float percent)
    {
        Assert.IsNull(TraitValidator.Problem(new TraitSet { Terror = new TerrorRow { Percent = percent } }));
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-10f)]
    [DataRow(200.1f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void TerrorValidator_RefusesZeroNegativeAboveLimitAndNonFinite(float percent)
    {
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Terror = new TerrorRow { Percent = percent } }));
    }

    [TestMethod]
    public void Terror_IsRefusedInDynamicCondition_ScaledInCombine_ReplacedInOverride_AndCappedAtTwoHundred()
    {
        var set = new TraitSet { Terror = new TerrorRow { Percent = 100f } };

        Assert.IsNotNull(TraitValidator.DynamicProblem(set));
        Assert.AreEqual(175f, TraitMerge.Combine(null, 1f, set, 1.75f).Terror!.Percent, Delta);
        Assert.AreEqual(250f, TraitMerge.Combine(set, 1f, set, 1.5f).Terror!.Percent, Delta);
        Assert.AreEqual(50f, TraitMerge.Replace(set, new TraitSet { Terror = new TerrorRow { Percent = 50f } }).Terror!.Percent, Delta);
        Assert.AreEqual(200f, TroopTraitsBuilder.Build(new TraitSet { Terror = new TerrorRow { Percent = 250f } }, new Dictionary<string, int>()).TerrorPercent, Delta);
        Assert.AreEqual(200f, TraitValidator.TerrorMax, Delta);
    }

    [TestMethod]
    public void SwayMath_WithTerror_DoublesAtOneHundred_MultipliesWithSway_AndIgnoresBadInputs()
    {
        Assert.AreEqual(8f, SwayMath.WithTerror(4f, 100f), Delta);
        Assert.AreEqual(11f, SwayMath.WithTerror(4f, 175f), Delta);
        var swayed = SwayMath.Loss(4f, new SwayTrait(0.5f, 1f, 0f, 0f, 0f, 0f, 0f), float.NaN);
        Assert.AreEqual(5.5f, SwayMath.WithTerror(swayed, 175f), Delta, "4 x 0.5 x 2.75");
        Assert.AreEqual(0f, SwayMath.WithTerror(0f, 100f), Delta);
        Assert.AreEqual(4f, SwayMath.WithTerror(4f, 0f), Delta);
        Assert.AreEqual(4f, SwayMath.WithTerror(4f, float.NaN), Delta);
        Assert.AreEqual(4f, SwayMath.WithTerror(4f, float.PositiveInfinity), Delta);
    }

    [TestMethod]
    public void TerrorCheck_IdIsValid_PassesWithCount_AndSkipsWhenZero()
    {
        Assert.AreEqual("taom.troop-roles.terror", TroopRoleChecks.TerrorId);
        Assert.IsTrue(OutcomeLog.IsValidId(TroopRoleChecks.TerrorId));
        var log = Substitute.For<IOutcomeLog>();

        TroopRoleChecks.Terror(log, "m1", 3);
        TroopRoleChecks.Terror(log, "m2", 0);

        log.Received(1).Pass(TroopRoleChecks.TerrorId, "m1", "deaths=3");
        log.Received(1).Skip(TroopRoleChecks.TerrorId, "m2", "reason=none");
    }

    [TestMethod]
    public void Telemetry_CountTerrorDeath_IncrementsAndResets()
    {
        var telemetry = new TroopRoleTelemetry();
        telemetry.CountTerrorDeath();
        telemetry.CountTerrorDeath();
        Assert.AreEqual(2, telemetry.Snapshot().TerrorDeaths);

        telemetry.Reset();
        Assert.AreEqual(0, telemetry.Snapshot().TerrorDeaths);
    }

    [DataTestMethod]
    [DataRow("cave_troll", "mordor", 11, 175f)]
    [DataRow("hill_troll", "mordor", 12, 175f)]
    [DataRow("anduinvale_bear_warden", "anduinvale", HumanRaceId, 40f)]
    [DataRow("gundabad_mountain_troll", "gundabad", 12, 130f)]
    [DataRow("taom_troll_bandit_cave", "wild_trolls", 11, 100f)]
    [DataRow("taom_spider_brood_forest", "mirkwood_spiders", HumanRaceId, 100f)]
    public void ShippedBeasts_ResolveScaledTerrorPercent(string troopId, string culture, int raceId, float expected)
    {
        var profile = ShippedResolver().Resolve(troopId, culture, raceId);

        Assert.AreEqual(TroopRoleFunction.Beast, profile.Function, troopId);
        Assert.AreEqual(expected, profile.Traits.TerrorPercent, Delta, troopId);
    }

    // ---- B. Captains ----

    [DataTestMethod]
    [DataRow("rohan_edoras_golden_hall_supreme_rider", "vlandia", TroopRoleFunction.ShockCavalry)]
    [DataRow("lorien_gl_mallorn_defender", "lothlorien", TroopRoleFunction.Spear)]
    [DataRow("harad_serp_guard", "aserai", TroopRoleFunction.Spear)]
    [DataRow("harad_redserp_guard", "shaghana", TroopRoleFunction.Spear)]
    [DataRow("dale_black_arrow_marksman", "sturgia", TroopRoleFunction.Longbowman)]
    [DataRow("arthedain_ranger_captain", "arthedain", TroopRoleFunction.HybridArcher)]
    [DataRow("umbar_elite_root0000", "umbar", TroopRoleFunction.Spear)]
    public void ShippedCaptains_KeepTheirFunction_AndGetTheUnscaledGeneralRally(string troopId, string culture, TroopRoleFunction expectedFunction)
    {
        var profile = ShippedResolver().Resolve(troopId, culture, HumanRaceId);

        Assert.AreEqual(expectedFunction, profile.Function, troopId);
        Assert.IsNotNull(profile.Traits.Rally, troopId);
        Assert.AreEqual(8f, profile.Traits.Rally!.Radius, Delta, troopId);
        Assert.AreEqual(2.0f, profile.Traits.Rally.MoralePerSecond, Delta, troopId);
        Assert.AreEqual(80f, profile.Traits.Rally.Ceiling, Delta, troopId);
        Assert.IsTrue(profile.Traits.HasAuraSource, troopId + ": the aura pulse registers him by this flag");
    }

    // ---- C. Woodland fighters ----

    [TestMethod]
    public void ConditionWhenAny_LoadsStaticBranches_MatchesEither_AndNeverStacksTwice()
    {
        var config = LoadHandJson(
            "{ \"cultures\": { \"c\": { \"conditional\": [ { \"when\": { \"any\": [ { \"ground\": \"forest\" }, { \"light\": \"night\" } ] }, \"traits\": { \"resist\": { \"missilePercent\": 20 } } } ] } } }",
            out _);

        Assert.AreEqual(0, config.SkippedRows);
        config.Troops["t"] = new TroopRoleRow(TroopRoleWeight.Light, TroopRoleFunction.Bowman);
        var resolver = Resolver(config);

        Assert.AreEqual(20f, resolver.Resolve("t", "c", HumanRaceId, new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Forest, false)).Traits.Resist!.MissilePercent, Delta, "forest day");
        Assert.AreEqual(20f, resolver.Resolve("t", "c", HumanRaceId, new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false)).Traits.Resist!.MissilePercent, Delta, "plain night");
        Assert.AreEqual(20f, resolver.Resolve("t", "c", HumanRaceId, new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Forest, false)).Traits.Resist!.MissilePercent, Delta, "forest night: once, never 40");
        Assert.IsNull(resolver.Resolve("t", "c", HumanRaceId, new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false)).Traits.Resist, "plain day");
        Assert.IsNull(resolver.Resolve("t", "c", HumanRaceId, MissionConditions.Neutral).Traits.Resist, "neutral");
    }

    [DataTestMethod]
    [DataRow("{ \"any\": [] }")]
    [DataRow("{ \"any\": [ { \"ground\": \"forest\" } ] }")]
    [DataRow("{ \"any\": \"forest\" }")]
    [DataRow("{ \"any\": [ { \"ground\": \"forest\" }, { \"light\": \"night\" } ], \"siege\": false }")]
    [DataRow("{ \"any\": [ { \"ground\": \"forest\" }, { \"any\": [ { \"light\": \"night\" }, { \"siege\": false } ] } ] }")]
    [DataRow("{ \"any\": [ { \"ground\": \"forest\" }, { \"shieldWall\": true } ] }")]
    [DataRow("{ \"any\": [ { \"ground\": \"forest\" }, \"night\" ] }")]
    public void ConditionWhenAny_MalformedOrDynamic_SkipsEntry(string whenJson)
    {
        var config = LoadHandJson(
            "{ \"cultures\": { \"c\": { \"conditional\": [ { \"when\": " + whenJson + ", \"traits\": { \"resist\": { \"missilePercent\": 20 } } } ] } } }",
            out _);

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.CultureConditionals.ContainsKey("c"));
    }

    [TestMethod]
    public void CultureConditionalTroopsFilter_ReachesListedTroopsOnly_AndRejectsNonCultureOrBadLists()
    {
        var good = LoadHandJson(
            "{ \"cultures\": { \"c\": { \"conditional\": [ { \"when\": { \"ground\": \"forest\" }, \"troops\": [ \"r1\", \"r2\" ], \"traits\": { \"resist\": { \"missilePercent\": 20 } } } ] } } }",
            out _);
        Assert.AreEqual(0, good.SkippedRows);
        good.Troops["r1"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        good.Troops["other"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        var resolver = Resolver(good);
        var forest = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Forest, false);

        Assert.AreEqual(20f, resolver.Resolve("r1", "c", HumanRaceId, forest).Traits.Resist!.MissilePercent, Delta);
        Assert.IsNull(resolver.Resolve("other", "c", HumanRaceId, forest).Traits.Resist);

        var onFunction = LoadHandJson(
            "{ \"functions\": { \"bowman\": { \"conditional\": [ { \"when\": { \"ground\": \"forest\" }, \"troops\": [ \"r1\" ], \"traits\": { \"resist\": { \"missilePercent\": 20 } } } ] } } }",
            out _);
        Assert.AreEqual(1, onFunction.SkippedRows);

        foreach (var bad in new[] { "[]", "\"r1\"", "[ \"\" ]", "[ 3 ]" })
        {
            var badConfig = LoadHandJson(
                "{ \"cultures\": { \"c\": { \"conditional\": [ { \"when\": { \"ground\": \"forest\" }, \"troops\": " + bad + ", \"traits\": { \"resist\": { \"missilePercent\": 20 } } } ] } } }",
                out _);
            Assert.AreEqual(1, badConfig.SkippedRows, bad);
        }
    }

    [TestMethod]
    public void CultureConditionalTroopsFilter_NeverReachesAHero_AlsoWithAnIdOfTheList()
    {
        var config = LoadHandJson(
            "{ \"cultures\": { \"c\": { \"conditional\": [ { \"when\": { \"ground\": \"forest\" }, \"troops\": [ \"r1\" ], \"traits\": { \"resist\": { \"missilePercent\": 20 } } } ] } } }",
            out _);
        var resolver = Resolver(config);
        var forest = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Forest, false);

        Assert.IsNull(resolver.ResolveHero("r1", "c", HumanRaceId, isCommander: true, forest).Traits.Resist);
        Assert.IsNull(resolver.ResolveHero("r1", "c", HumanRaceId, isCommander: false, forest).Traits.Resist);
        var describer = new TroopRoleDescriber(resolver, new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()));
        Assert.IsFalse(describer.TraitLines(new TroopRoleSubject("r1", "c", HumanRaceId, isHero: true)).Any(l => l.GetID().StartsWith("taom_troop_trait_woodland", System.StringComparison.Ordinal)));
    }

    [DataTestMethod]
    [DataRow("{ \"ground\": \"forest\" }", 20f, 0f)]
    [DataRow("{ \"any\": [ { \"ground\": \"forest\" }, { \"light\": \"night\" } ] }", 0f, 20f)]
    [DataRow("{ \"any\": [ { \"light\": \"night\" }, { \"ground\": \"forest\" } ] }", 0f, 20f)]
    [DataRow("{ \"ground\": \"forest\", \"light\": \"night\" }", 0f, 0f)]
    [DataRow("{ \"ground\": \"forest\", \"siege\": false }", 0f, 0f)]
    [DataRow("{ \"ground\": \"forest\", \"weather\": \"rain\" }", 0f, 0f)]
    [DataRow("{ \"ground\": [ \"forest\", \"mountain\" ] }", 0f, 0f)]
    [DataRow("{ \"ground\": \"forest\", \"shieldWall\": true }", 0f, 0f)]
    [DataRow("{ \"light\": \"night\" }", 0f, 0f)]
    [DataRow("{ \"any\": [ { \"ground\": \"forest\" }, { \"ground\": \"mountain\" } ] }", 0f, 0f)]
    [DataRow("{ \"any\": [ { \"ground\": \"forest\" }, { \"light\": \"night\" }, { \"siege\": true } ] }", 0f, 0f)]
    public void WoodlandMissileResist_PromisesOnlyAForestOrAForestOrTheNight(string whenJson, float forest, float forestOrNight)
    {
        var config = LoadHandJson(
            "{ \"cultures\": { \"c\": { \"conditional\": [ { \"when\": " + whenJson + ", \"traits\": { \"resist\": { \"missilePercent\": 20 } } } ] } } }",
            out _);

        Assert.AreEqual(0, config.SkippedRows, "the row itself is good");
        Assert.AreEqual((forest, forestOrNight), Resolver(config).WoodlandMissileResist("t", "c", TroopRoleFunction.Bowman));
    }

    [TestMethod]
    public void ThePage_AForestRowAndAForestOrNightRow_EachHaveTheirOwnLine()
    {
        var config = LoadHandJson(
            "{ \"cultures\": { \"c\": { \"conditional\": [ { \"when\": { \"ground\": \"forest\" }, \"traits\": { \"resist\": { \"missilePercent\": 15 } } }, "
            + "{ \"when\": { \"any\": [ { \"ground\": \"forest\" }, { \"light\": \"night\" } ] }, \"traits\": { \"resist\": { \"missilePercent\": 20 } } } ] } } }",
            out _);
        config.Troops["t"] = new TroopRoleRow(TroopRoleWeight.Light, TroopRoleFunction.Bowman);
        var describer = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(new TaomSettings()));

        var lines = describer.TraitLines(new TroopRoleSubject("t", "c", HumanRaceId, isHero: false)).Select(l => l.ToString()).ToArray();

        CollectionAssert.Contains(lines, "Woodland cover: 15% less damage from missiles in a forest", string.Join(" | ", lines));
        CollectionAssert.Contains(lines, "Woodland cover: 20% less damage from missiles in a forest or at night", string.Join(" | ", lines));
    }

    [DataTestMethod]
    [DataRow("mirkwood_militia_archer", "mirkwood", true)]
    [DataRow("mirkwood_sentinels", "mirkwood", true)]
    [DataRow("mirkwood_stalkers_boss", "mirkwood_stalkers", true)]
    [DataRow("mirkwood_swordsman", "mirkwood", false)]
    [DataRow("gondor_brv_ranger", "gondor", true)]
    [DataRow("gondor_ithilien_ranger", "gondor", true)]
    [DataRow("gondor_brv_archer", "gondor", false)]
    [DataRow("arthedain_ranger_of_the_north", "arthedain", true)]
    [DataRow("arthedain_ranger", "arthedain", true)]
    [DataRow("arthedain_veteran_ranger", "arthedain", true)]
    [DataRow("arthedain_ranger_captain", "arthedain", true)]
    [DataRow("arthedain_militia_archer", "arthedain", false)]
    public void ShippedWoodlandFighters_TakeTwentyPercentLessFromMissilesInForestOnly(string troopId, string culture, bool getsCover)
    {
        var resolver = ShippedResolver();
        var forestDay = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Forest, false);
        var plainDay = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false);
        var plainNight = new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);

        Assert.AreEqual(getsCover ? 20f : 0f, resolver.Resolve(troopId, culture, HumanRaceId, forestDay).Traits.Resist?.MissilePercent ?? 0f, Delta, troopId + " in forest");
        Assert.AreEqual(0f, resolver.Resolve(troopId, culture, HumanRaceId, plainDay).Traits.Resist?.MissilePercent ?? 0f, Delta, troopId + " on plain");
        Assert.AreEqual(0f, resolver.Resolve(troopId, culture, HumanRaceId, plainNight).Traits.Resist?.MissilePercent ?? 0f, Delta, troopId + " at night on plain");
    }

    [DataTestMethod]
    [DataRow("goblin_archer", true)]
    [DataRow("goblin_lurker", true)]
    [DataRow("goblin_fighter", false)]
    public void ShippedGoblinArchers_TakeTwentyInForestOrAtNight_NeverFortyInBoth(string troopId, bool getsCover)
    {
        var resolver = ShippedResolver();
        var forestDay = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Forest, false);
        var plainNight = new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);
        var forestNight = new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Forest, false);
        var plainDay = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false);
        var expected = getsCover ? 20f : 0f;

        Assert.AreEqual(expected, resolver.Resolve(troopId, "goblin", 13, forestDay).Traits.Resist?.MissilePercent ?? 0f, Delta, troopId + " forest day");
        Assert.AreEqual(expected, resolver.Resolve(troopId, "goblin", 13, plainNight).Traits.Resist?.MissilePercent ?? 0f, Delta, troopId + " plain night");
        Assert.AreEqual(expected, resolver.Resolve(troopId, "goblin", 13, forestNight).Traits.Resist?.MissilePercent ?? 0f, Delta, troopId + " forest night");
        Assert.AreEqual(0f, resolver.Resolve(troopId, "goblin", 13, plainDay).Traits.Resist?.MissilePercent ?? 0f, Delta, troopId + " plain day");
    }

    [TestMethod]
    public void EnglishModuleStrings_RegisterAllFourNewTraitKeys()
    {
        var rows = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "taom_module_strings.xml"))
            .Descendants("string")
            .ToDictionary(e => (string)e.Attribute("id")!, e => (string)e.Attribute("text")!);

        Assert.AreEqual("{=taom_troop_trait_terror}Terror: a kill shakes the dead man's comrades {PERCENT}% more", rows["taom_troop_trait_terror"]);
        Assert.AreEqual("{=taom_troop_trait_thick_skin}Thick skin: weapons and missiles do {PERCENT}% less damage", rows["taom_troop_trait_thick_skin"]);
        Assert.AreEqual("{=taom_troop_trait_woodland_forest}Woodland cover: {PERCENT}% less damage from missiles in a forest", rows["taom_troop_trait_woodland_forest"]);
        Assert.AreEqual("{=taom_troop_trait_woodland_forest_night}Woodland cover: {PERCENT}% less damage from missiles in a forest or at night", rows["taom_troop_trait_woodland_forest_night"]);
    }
}

[TestClass]
[TestCategory("RequiresGame")]
public class TerrorHooksAndDescriberTests
{
    private const float Delta = 0.0001f;

    private TroopRoleRuntime? _previous;

    [TestInitialize]
    public void Remember() => _previous = TroopRoleHooks.Runtime;

    [TestCleanup]
    public void Restore() => TroopRoleHooks.Runtime = _previous;

    private static BasicCharacterObject Character(string id, string culture) =>
        new BasicCharacterObject { StringId = id, Race = HumanRaceId, Culture = new BasicCultureObject { StringId = culture } };

    private static TroopRoleRuntime TerrorRuntime(bool live = true, bool effectsLive = false)
    {
        var config = OneTroop("beast_t", TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast);
        config.Functions[TroopRoleFunction.Beast] = new TraitSet { Terror = new TerrorRow { Percent = 100f } };
        config.Sways["orcish"] = new SwayTrait(casualtyLoss: 0.5f, killGain: 1f, numbers: 0f, winning: 0f, leaderLoss: 0f, rageSeconds: 0f, rageMeleePercent: 0f);
        var runtime = new TroopRoleRuntime(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(), Substitute.For<IModLogger>(), new TroopRoleTelemetry());
        runtime.Live = live;
        runtime.EffectsLive = effectsLive;
        return runtime;
    }

    [TestMethod]
    public void IncapacitatedOf_TerrorDoublesLoss_MultipliesWithDyingSway_IgnoresEffectsSwitch_AndCountsSeparately()
    {
        var runtime = TerrorRuntime(live: true, effectsLive: false);
        TroopRoleHooks.Runtime = runtime;

        var plainVictim = TroopRoleHooks.IncapacitatedOf((4f, 3f), Character("victim", "plain"), 1, Character("beast_t", "plain"));
        Assert.AreEqual(8f, plainVictim.affectedSideMaxMoraleLoss, Delta);
        Assert.AreEqual(3f, plainVictim.affectorSideMaxMoraleGain, Delta);
        Assert.AreEqual(1, runtime.Telemetry.Snapshot().TerrorDeaths);
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().SwayDeaths, "terror alone does not count as a sway death");

        var swayedVictim = TroopRoleHooks.IncapacitatedOf((4f, 3f), Character("victim", "orcish"), 1, Character("beast_t", "plain"));
        Assert.AreEqual(4f, swayedVictim.affectedSideMaxMoraleLoss, Delta, "4 x 0.5 sway x 2 terror");
        Assert.AreEqual(2, runtime.Telemetry.Snapshot().TerrorDeaths);
        Assert.AreEqual(1, runtime.Telemetry.Snapshot().SwayDeaths);

        var zeroLoss = TroopRoleHooks.IncapacitatedOf((0f, 3f), Character("victim", "plain"), 1, Character("beast_t", "plain"));
        Assert.AreEqual((0f, 3f), zeroLoss);
        Assert.AreEqual(2, runtime.Telemetry.Snapshot().TerrorDeaths, "zero loss counts nothing");
    }

    [TestMethod]
    public void IncapacitatedOf_ABeastThatDiesByItsOwnFall_TerrifiesNobody()
    {
        var runtime = TerrorRuntime();
        TroopRoleHooks.Runtime = runtime;
        var troll = Character("beast_t", "plain");

        Assert.AreEqual((4f, 3f), TroopRoleHooks.IncapacitatedOf((4f, 3f), troll, 1, troll, byHimself: true));
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().TerrorDeaths);
        Assert.AreEqual(8f, TroopRoleHooks.IncapacitatedOf((4f, 3f), troll, 1, troll).affectedSideMaxMoraleLoss, Delta, "another troll of the same kind is an enemy as any other");
    }

    [TestMethod]
    public void IncapacitatedOf_GateShut_DoesNothingForTerror()
    {
        var runtime = TerrorRuntime(live: false, effectsLive: false);
        TroopRoleHooks.Runtime = runtime;

        Assert.AreEqual((4f, 3f), TroopRoleHooks.IncapacitatedOf((4f, 3f), Character("victim", "plain"), 1, Character("beast_t", "plain")));
        Assert.AreEqual(0, runtime.Telemetry.Snapshot().TerrorDeaths);
    }

    [TestMethod]
    public void Describer_TerrorLine_HasExactKeyAndText_NoMark_AndIgnoresRoleEffectsSwitch()
    {
        var config = OneTroop("t", TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast);
        config.Functions[TroopRoleFunction.Beast] = new TraitSet { Terror = new TerrorRow { Percent = 175f } };
        var describer = new TroopRoleDescriber(Resolver(config), new TroopRoleService(),
            new TroopRoleSettingsProvider(new TaomSettings { EnableRoleEffects = false }));
        var subject = new TroopRoleSubject("t", "c", HumanRaceId, isHero: false);

        var lines = describer.TraitLines(subject);

        Assert.AreEqual(1, lines.Count);
        Assert.AreEqual("taom_troop_trait_terror", lines[0].GetID());
        Assert.AreEqual("Terror: a kill shakes the dead man's comrades 175% more", lines[0].ToString());
        Assert.AreEqual(0, describer.Marks(subject).Count, "terror carries no effect mark");
    }

    [TestMethod]
    public void Describer_ThickSkin_ReadsIncomingDamageMultiplierFromRaceResolver()
    {
        var raceModifiers = Substitute.For<IRaceCombatModifiersResolver>();
        raceModifiers.IncomingDamageMultiplier(TrollRaceId).Returns(0.5f);
        raceModifiers.IncomingDamageMultiplier(HumanRaceId).Returns(1f);
        var config = OneTroop("t", TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast);
        var describer = new TroopRoleDescriber(Resolver(config), new TroopRoleService(),
            new TroopRoleSettingsProvider(new TaomSettings()), Substitute.For<ITroopNameAdapter>(), raceModifiers);

        var trollLines = describer.TraitLines(new TroopRoleSubject("t", "c", TrollRaceId, isHero: false));
        var humanLines = describer.TraitLines(new TroopRoleSubject("t", "c", HumanRaceId, isHero: false));

        Assert.AreEqual(1, trollLines.Count);
        Assert.AreEqual("taom_troop_trait_thick_skin", trollLines[0].GetID());
        Assert.AreEqual("Thick skin: weapons and missiles do 50% less damage", trollLines[0].ToString());
        Assert.AreEqual(0, humanLines.Count);

        var offDescriber = new TroopRoleDescriber(Resolver(config), new TroopRoleService(),
            new TroopRoleSettingsProvider(new TaomSettings { EnableTroopRoles = false }), Substitute.For<ITroopNameAdapter>(), raceModifiers);
        Assert.AreEqual(0, offDescriber.TraitLines(new TroopRoleSubject("t", "c", TrollRaceId, isHero: false)).Count);
    }

    [TestMethod]
    public void ModuleContainer_WiresRaceModifiersIntoDescriberWhenRegistered()
    {
        using var container = new Container();
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var races = RaceManager(("cave_troll", TrollRaceId), ("hill_troll", 12));
        var modifiers = Substitute.For<IRaceCombatModifiersResolver>();
        modifiers.IncomingDamageMultiplier(TrollRaceId).Returns(0.5f);
        container.RegisterInstance(pathService);
        container.RegisterInstance(races);
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<ICoopSessionProvider>());
        container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());
        container.RegisterInstance(modifiers);
        new TroopRolesModule().RegisterServices(container);

        var lines = container.Resolve<TroopRoleDescriber>().TraitLines(new TroopRoleSubject("cave_troll", "mordor", TrollRaceId, isHero: false))
            .Select(l => l.ToString()).ToArray();

        CollectionAssert.Contains(lines, "Thick skin: weapons and missiles do 50% less damage", string.Join(" | ", lines));
        CollectionAssert.Contains(lines, "Terror: a kill shakes the dead man's comrades 175% more", string.Join(" | ", lines));
    }

    [TestMethod]
    public void ShippedDescriber_ShowsRallyOnCaptains_AndWoodlandLinesOnWoodlandTroops()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var provider = new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
        var describer = new TroopRoleDescriber(new TroopRoleResolver(provider, RaceManager(("goblin", 13))), new TroopRoleService(),
            new TroopRoleSettingsProvider(new TaomSettings()));

        foreach (var (id, culture) in new[]
        {
            ("rohan_edoras_golden_hall_supreme_rider", "vlandia"),
            ("lorien_gl_mallorn_defender", "lothlorien"),
            ("harad_serp_guard", "aserai"),
            ("harad_redserp_guard", "shaghana"),
            ("dale_black_arrow_marksman", "sturgia"),
            ("arthedain_ranger_captain", "arthedain"),
            ("umbar_elite_root0000", "umbar"),
        })
        {
            var lines = describer.TraitLines(new TroopRoleSubject(id, culture, HumanRaceId, isHero: false)).Select(l => l.ToString()).ToArray();
            CollectionAssert.Contains(lines, "Rally: allies within 8 m regain morale, up to a morale of 80", id + ": " + string.Join(" | ", lines));
        }

        foreach (var (id, culture) in new[]
        {
            ("mirkwood_sentinels", "mirkwood"),
            ("gondor_brv_ranger", "gondor"),
            ("gondor_ithilien_ranger", "gondor"),
            ("arthedain_ranger", "arthedain"),
        })
        {
            var lines = describer.TraitLines(new TroopRoleSubject(id, culture, HumanRaceId, isHero: false)).Select(l => l.ToString()).ToArray();
            CollectionAssert.Contains(lines, "Woodland cover: 20% less damage from missiles in a forest", id + ": " + string.Join(" | ", lines));
        }

        var goblinLines = describer.TraitLines(new TroopRoleSubject("goblin_archer", "goblin", 13, isHero: false)).Select(l => l.ToString()).ToArray();
        CollectionAssert.Contains(goblinLines, "Woodland cover: 20% less damage from missiles in a forest or at night", string.Join(" | ", goblinLines));

        var nonRangerLines = describer.TraitLines(new TroopRoleSubject("gondor_brv_archer", "gondor", HumanRaceId, isHero: false)).Select(l => l.ToString()).ToArray();
        Assert.IsFalse(nonRangerLines.Any(l => l.Contains("in a forest")), string.Join(" | ", nonRangerLines));
    }
}
