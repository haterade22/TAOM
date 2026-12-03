using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedConditionalRowsResolveTests
{
    private const string NoCulture = "a_culture_with_no_row";

    [DataTestMethod]
    [DataRow("dale_bowman", "sturgia", GroundCondition.Plain, LightCondition.Day, DisplayName = "Dale longbowman on the plain")]
    [DataRow("imladris_marksman", "rivendell", GroundCondition.Plain, LightCondition.Night, DisplayName = "Rivendell longbowman at night")]
    [DataRow("mirkwood_sentinels", "mirkwood", GroundCondition.Plain, LightCondition.Night, DisplayName = "Mirkwood longbowman at night")]
    [DataRow("lorien_gl_archer", "lothlorien", GroundCondition.Plain, LightCondition.Night, DisplayName = "Lothlorien hybrid archer at night")]
    [DataRow("arthedain_ranger", "arthedain", GroundCondition.Forest, LightCondition.Day, DisplayName = "Arthedain hybrid archer in the forest")]
    [DataRow("mirkwood_stalkers_boss", "mirkwood_stalkers", GroundCondition.Plain, LightCondition.Night, DisplayName = "Mirkwood stalkers' boss at night, by his parent's row")]
    public void Resolve_AnArcherOfASpecialisedFunction_KeepsItsCulturesMissileRow(string troopId, string culture, GroundCondition ground, LightCondition light)
    {
        var there = Shipped().Resolve(troopId, culture, HumanRaceId, new MissionConditions(light, WeatherCondition.Clear, ground, false));
        var elsewhere = Shipped().Resolve(troopId, culture, HumanRaceId, new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Swamp, false));

        Assert.IsTrue(there.HasRole, troopId);
        Assert.IsTrue((there.Traits.Might?.MissilePercent ?? 0f) > (elsewhere.Traits.Might?.MissilePercent ?? 0f),
            $"{troopId} is a {there.Function}: the conditional row of {culture} must name that function, or the troop loses the bonus its archers have");
    }

    [DataTestMethod]
    [DataRow("far_rhun_cataphract", "khuzait", GroundCondition.Steppe, DisplayName = "Rhun heavy shock cavalry on the steppe")]
    [DataRow("kharaghul_rider", "khuzait", GroundCondition.Steppe, DisplayName = "Rhun outrider on the steppe")]
    [DataRow("rohan_westemnet_elite_rider", "vlandia", GroundCondition.Plain, DisplayName = "Rohan outrider on the plain")]
    [DataRow("cardolan_knight", "cardolan", GroundCondition.Plain, DisplayName = "Cardolan melee cavalry on the plain")]
    public void Resolve_ARiderOfASpecialisedFunction_KeepsItsCulturesMeleeRow(string troopId, string culture, GroundCondition ground)
    {
        var there = Shipped().Resolve(troopId, culture, HumanRaceId, new MissionConditions(LightCondition.Day, WeatherCondition.Clear, ground, false));
        var elsewhere = Shipped().Resolve(troopId, culture, HumanRaceId, new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Swamp, false));

        Assert.IsTrue(there.HasRole, troopId);
        Assert.IsTrue((there.Traits.Might?.MeleePercent ?? 0f) > (elsewhere.Traits.Might?.MeleePercent ?? 0f),
            $"{troopId} is a {there.Function}: the conditional row of {culture} must name that function, or the troop loses the bonus its riders have");
    }

    [DataTestMethod]
    [DataRow("gondor_ser_pikeman", "gondor", DisplayName = "Gondor pike in the shield wall")]
    [DataRow("gondor_mt_veteran", "gondor", DisplayName = "Gondor shieldbearer in the shield wall")]
    [DataRow("isengard_orc_marauder", "isengard", DisplayName = "Isengard shieldbearer in the shield wall")]
    [DataRow("erebor_noble_shield_guard", "erebor", DisplayName = "Erebor shieldbearer outnumbered")]
    [DataRow("eredluin_hall_warden", "eredluin", DisplayName = "Ered Luin shieldbearer outnumbered")]
    public void Resolve_AFootTroopOfASpecialisedFunction_KeepsItsCulturesDynamicRow(string troopId, string culture)
    {
        Assert.AreEqual(DynamicResistRules(troopId, NoCulture) + 1, DynamicResistRules(troopId, culture),
            $"{troopId}: the shield wall or last stand row of {culture} must name its function");
    }

    [DataTestMethod]
    [DataRow("gondor_loss_axebearer", "gondor", TroopRoleFunction.Shock, DisplayName = "Gondor shock troop, once line")]
    [DataRow("gondor_pel_skirmisher", "gondor", TroopRoleFunction.Skirmisher, DisplayName = "Gondor skirmisher, once line")]
    [DataRow("eredluin_axeman", "eredluin", TroopRoleFunction.Shock, DisplayName = "Ered Luin shock troop, once line")]
    public void Resolve_ATroopMovedToAnotherKindOfRole_IsOutsideTheRowOfTheShieldLine(string troopId, string culture, TroopRoleFunction function)
    {
        var profile = Shipped().Resolve(troopId, culture, HumanRaceId, Mission());

        Assert.AreEqual(function, profile.Function);
        Assert.AreEqual(DynamicResistRules(troopId, NoCulture), DynamicResistRules(troopId, culture),
            "the row is for line, guard, spear, pike and shieldbearer troops; the maintainer accepted this on 2026-12-01");
    }

    [TestMethod]
    public void Resolve_EveryShieldbearer_TakesLessFromMissilesInTheShieldWall_AndOnlyThere()
    {
        var resolver = Shipped();
        var troops = ShippedConfig().Troops.Where(troop => troop.Value.Function == TroopRoleFunction.Shieldbearer).Select(troop => troop.Key).ToList();
        Assert.IsTrue(troops.Count > 0, "the data has shieldbearers");

        foreach (var troopId in troops)
        {
            var rule = resolver.Resolve(troopId, NoCulture, HumanRaceId, Mission()).Traits.DynamicRules.Single(r => r.Resist != null && r.Resist.MissilePercent != 0f);
            Assert.AreEqual(25f, rule.Resist!.MissilePercent, troopId);
            Assert.IsTrue(WallAlone(rule.Condition), troopId + ": the troop page names the shield wall alone");
        }
    }

    [TestMethod]
    public void AWallRowOfAFunction_AsksForTheWallAlone_SoThePageLineIsTrueInEveryBattle()
    {
        var resolver = Shipped();
        var rows = ShippedConfig().FunctionConditionals;

        foreach (var function in rows.Keys)
        {
            var walls = rows[function].Where(row => row.When.Dynamic is { ShieldWall: true }).ToList();
            foreach (var row in walls)
                Assert.IsTrue(WallAlone(row.When.Dynamic!) && row.When.Light == null && row.When.Weather == null && row.When.Grounds == null && row.When.Siege == null && row.Functions == null,
                    function + ": the line of the troop page (ShieldWallMissilePercent) names no second condition");
            Assert.AreEqual(function == TroopRoleFunction.Shieldbearer ? 25f : 0f, resolver.ShieldWallMissilePercent(function), function + ": what the troop page says");
        }
        Assert.AreEqual(0f, resolver.ShieldWallMissilePercent(TroopRoleFunction.Line), "a function with no conditional row");
    }

    private static bool WallAlone(DynamicCondition when) =>
        when.ShieldWall && !when.Braced && !when.Still && when.InBody == 0 && when.Winning == null && when.LeaderDead == null && float.IsNaN(when.OutnumberedFrom) && float.IsNaN(when.HealthBelow);

    private static int DynamicResistRules(string troopId, string culture) =>
        Shipped().Resolve(troopId, culture, HumanRaceId, Mission()).Traits.DynamicRules.Count(rule => rule.Resist != null);

    private static MissionConditions Mission() => new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Swamp, false);

    private static TroopRolesConfig ShippedConfig() => ShippedProvider().GetConfig();

    private static TroopRoleResolver Shipped() => new TroopRoleResolver(ShippedProvider(), RaceManager(("cave_troll", 11), ("hill_troll", 12)));

    private static TroopRolesConfigProvider ShippedProvider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }
}
