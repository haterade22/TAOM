using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The longbowman's range percent (#1680) through the real resolver and the shipped data files: what each longbowman resolves to under his culture's
// tier, and that no troop of another function has the member. It reads only the repo's own files.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedLongbowRangeTests
{
    private const float Delta = 0.0001f;
    private const string NoCulture = "a_culture_with_no_row";

    private static TroopRolesConfigProvider Provider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static TroopRoleResolver Shipped() => new TroopRoleResolver(Provider(), RaceManager(("cave_troll", 11), ("hill_troll", 12)));

    private static float RangeOf(TroopRoleProfile profile) => profile.Traits.Marksman?.RangePercent ?? 0f;

    [DataTestMethod]
    [DataRow("dale_longbowman", "sturgia", 12f, DisplayName = "Dale names the longbowman legendary: 8 times 1.5")]
    [DataRow("mirkwood_sentinels", "mirkwood", 12f, DisplayName = "Mirkwood names the longbowman legendary")]
    [DataRow("gondor_mt_sharpshooter", "gondor", 10.4f, DisplayName = "Gondor names the longbowman rare: 8 times 1.3")]
    [DataRow("lorien_longbowman", "lothlorien", 10.4f, DisplayName = "Lothlorien names the longbowman rare")]
    [DataRow("black_sun_longbowman", "khuzait", 8f, DisplayName = "Rhun names no longbowman tier")]
    [DataRow("imladris_marksman", "rivendell", 8f, DisplayName = "Rivendell names no longbowman tier")]
    [DataRow("harad_serp_marksman", "aserai", 14f, DisplayName = "Harad names no longbowman tier, but the marksman is a unique troop: 8 times 1.75, and the assassin mark adds none")]
    [DataRow("dale_black_arrow_marksman", "sturgia", 14f, DisplayName = "the Black Arrow marksman of Dale, legendary by his culture, is a unique troop: 8 times 1.75")]
    [DataRow("arthedain_steel_bowman", "arthedain", 8f, DisplayName = "Arthedain names no longbowman tier, and the assassin mark adds none")]
    public void Resolve_AShippedLongbowman_HasTheRangePercentOfTheRowTimesHisCulturesLongbowmanTier(string troopId, string culture, float expected)
    {
        var profile = Shipped().Resolve(troopId, culture, HumanRaceId);

        Assert.AreEqual(TroopRoleFunction.Longbowman, profile.Function, troopId);
        Assert.AreEqual(expected, RangeOf(profile), Delta, troopId);
    }

    [TestMethod]
    public void Resolve_EveryShippedLongbowman_HasTheRowsRangePercent_AndNoTroopOfAnotherFunctionHasAny()
    {
        var shipped = Shipped();
        var config = Provider().GetConfig();
        var troops = config.Troops.Keys.ToArray();
        var longbowmen = 0;

        foreach (var troopId in troops)
        {
            var profile = shipped.Resolve(troopId, NoCulture, HumanRaceId);
            if (profile.Function == TroopRoleFunction.Longbowman)
            {
                longbowmen++;
                var factor = config.UniqueTroopIds.Contains(troopId) ? 1.75f : 1f;
                Assert.AreEqual(8f * factor, RangeOf(profile), Delta, troopId + " is a longbowman: the row's 8 with no culture factor, times the unique 1.75 for a unique troop");
            }
            else
                Assert.AreEqual(0f, RangeOf(profile), Delta, troopId + " is a " + profile.Function + ": only a longbowman has the range percent");
        }

        Assert.IsTrue(longbowmen > 0, "no shipped troop resolved as a longbowman, so the loop above proved nothing");
    }

    [DataTestMethod]
    [DataRow("dale_militia_archer", "sturgia", DisplayName = "a Dale bowman")]
    [DataRow("lorien_gl_archer", "lothlorien", DisplayName = "a Lothlorien hybrid archer")]
    [DataRow("balcoth_horse_archer", "khuzait", DisplayName = "a Rhun horse archer")]
    public void Resolve_AShippedArcherOfAnotherFunction_UnderHisOwnCulture_HasNoRangePercent(string troopId, string culture)
    {
        var profile = Shipped().Resolve(troopId, culture, HumanRaceId);

        Assert.IsTrue(profile.HasRole, troopId);
        Assert.AreNotEqual(TroopRoleFunction.Longbowman, profile.Function, troopId);
        Assert.IsNotNull(profile.Traits.Marksman, troopId + " still has his reload percent");
        Assert.AreEqual(0f, RangeOf(profile), Delta, troopId);
    }
}
