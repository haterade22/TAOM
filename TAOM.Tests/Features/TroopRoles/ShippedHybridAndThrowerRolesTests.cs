using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The Hybrid Archer, Skirmisher, Mounted Skirmisher and Charioteer rows of #1681 through the real resolver and the shipped data files. A number in the data that
// changes on purpose changes its literal here.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedHybridAndThrowerRolesTests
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

    /// <summary>The profiles of a function with no culture, those of the troops that the uniqueTroops block does not list (#1716) or, with <paramref name="unique"/>, only those it lists: a listed troop has the unique factor whatever his culture.</summary>
    private static TroopRoleProfile[] Unmarked(TroopRoleFunction function, bool includeMarked = false, bool unique = false)
    {
        var shipped = Shipped();
        var config = Provider().GetConfig();
        var profiles = config.Troops.Keys.Where(id => config.UniqueTroopIds.Contains(id) == unique).Select(id => shipped.Resolve(id, NoCulture, HumanRaceId))
            .Where(p => p.Function == function && (includeMarked || !p.IsAssassin)).ToArray();
        Assert.IsTrue(profiles.Length > 0, "no shipped troop resolved as " + function + ", so the loop proved nothing");
        return profiles;
    }

    [TestMethod]
    public void Resolve_EveryUnmarkedHybridArcher_WithNoCultureTier_HasReload4_ArmourPiercing003_AndMelee10()
    {
        foreach (var profile in Unmarked(TroopRoleFunction.HybridArcher))
        {
            Assert.AreEqual(4f, profile.Traits.Marksman!.ReloadPercent, Delta);
            Assert.AreEqual(0.03f, profile.Traits.ArmorPiercingShare, Delta);
            Assert.AreEqual(10f, profile.Traits.Might!.MeleePercent, Delta);
            Assert.AreEqual(0f, profile.Traits.Might.MissilePercent, Delta, "the maintainer asked for melee offence only");
        }
    }

    [TestMethod]
    public void Resolve_AnUnmarkedUniqueHybridArcher_HasTheRowTimesTheUniqueFactor_WhateverHisCulture()
    {
        foreach (var profile in Unmarked(TroopRoleFunction.HybridArcher, unique: true))
        {
            Assert.AreEqual(4f * 1.75f, profile.Traits.Marksman!.ReloadPercent, Delta, "4 times the unique 1.75");
            Assert.AreEqual(0.03f * 1.75f, profile.Traits.ArmorPiercingShare, Delta, "0.03 times 1.75");
            Assert.AreEqual(10f * 1.75f, profile.Traits.Might!.MeleePercent, Delta, "10 times 1.75");
            Assert.AreEqual(0f, profile.Traits.Might.MissilePercent, Delta);
        }
    }

    [TestMethod]
    public void Resolve_ALothlorienHybridArcher_UnderHisLegendaryTier_HasReload6_ArmourPiercing0045_AndMelee15()
    {
        var profile = Shipped().Resolve("lorien_gl_archer", "lothlorien", HumanRaceId);

        Assert.AreEqual(TroopRoleFunction.HybridArcher, profile.Function);
        Assert.AreEqual(TroopRoleTier.Legendary, profile.FunctionTier);
        Assert.AreEqual(6f, profile.Traits.Marksman!.ReloadPercent, Delta, "4 times 1.5");
        Assert.AreEqual(0.045f, profile.Traits.ArmorPiercingShare, Delta, "0.03 times 1.5");
        Assert.AreEqual(15f, profile.Traits.Might!.MeleePercent, Delta, "10 times 1.5");
    }

    [DataTestMethod]
    [DataRow(TroopRoleFunction.Bowman, 12f, 0.05f, DisplayName = "the Archer reloads faster")]
    [DataRow(TroopRoleFunction.Longbowman, 4f, 0.12f, DisplayName = "the Marksman takes his time and pierces deeper")]
    public void Resolve_EveryUnmarkedArcherOrLongbowman_HasHisOwnReloadAndPiercing_AndNoMight(TroopRoleFunction function, float reload, float piercing)
    {
        foreach (var profile in Unmarked(function))
        {
            Assert.AreEqual(reload, profile.Traits.Marksman!.ReloadPercent, Delta);
            Assert.AreEqual(piercing, profile.Traits.ArmorPiercingShare, Delta);
            Assert.IsNull(profile.Traits.Might);
        }
    }

    [TestMethod]
    public void Resolve_AnUnmarkedUniqueLongbowman_HasTheRowTimesTheUniqueFactor_AndNoMight()
    {
        foreach (var profile in Unmarked(TroopRoleFunction.Longbowman, unique: true))
        {
            Assert.AreEqual(4f * 1.75f, profile.Traits.Marksman!.ReloadPercent, Delta, "4 times the unique 1.75");
            Assert.AreEqual(0.12f * 1.75f, profile.Traits.ArmorPiercingShare, Delta);
            Assert.IsNull(profile.Traits.Might);
        }
    }

    [DataTestMethod]
    [DataRow(TroopRoleFunction.Skirmisher, DisplayName = "the foot Skirmisher")]
    [DataRow(TroopRoleFunction.MountedSkirmisher, DisplayName = "the Mounted Skirmisher")]
    public void Resolve_EveryUnmarkedSkirmisher_HasMissileMight10_AndKeepsHisStamina(TroopRoleFunction function)
    {
        foreach (var profile in Unmarked(function))
        {
            Assert.AreEqual(10f, profile.Traits.Might!.MissilePercent, Delta);
            Assert.AreEqual(0f, profile.Traits.Might.MeleePercent, Delta);
        }

        var row = Provider().GetConfig().Functions[function];
        Assert.AreEqual(1.1f, row.Stamina!.Pool, Delta, "the row keeps its stamina; a troop's weight row adds its own on top");
        Assert.AreEqual(1.1f, row.Stamina.Regen, Delta);
    }

    [TestMethod]
    public void Resolve_EveryCharioteer_HasMissileMight5_AndNoReloadRow()
    {
        foreach (var profile in Unmarked(TroopRoleFunction.Charioteer, includeMarked: true))
        {
            Assert.AreEqual(5f, profile.Traits.Might!.MissilePercent, Delta, "the row's 5 with no culture factor; all nine chariots are on the assassin list, whose ranged row a war machine does not take");
            Assert.IsNull(profile.Traits.Marksman, "the maintainer corrected reload speed to thrown damage");
        }
        foreach (var profile in Unmarked(TroopRoleFunction.Charioteer, includeMarked: true, unique: true))
        {
            Assert.AreEqual(5f * 1.75f, profile.Traits.Might!.MissilePercent, Delta, "the two unique chariots (Khamul's black chariot and the warlord chariot): 5 times 1.75");
            Assert.IsNull(profile.Traits.Marksman);
        }
    }
}
