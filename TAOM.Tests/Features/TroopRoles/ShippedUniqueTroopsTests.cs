using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The unique tier in the shipped data (#1716, the maintainer's list of 2026-12-03): the uniqueTroops block through the real provider and resolver, the whole roles
// that are unique (Mordor's beasts and assassins, the Anduin Vale's beasts), and a sibling of a listed troop that keeps its culture's tier. A number in the data that
// changes on purpose changes its literal here.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedUniqueTroopsTests
{
    private const float Delta = 0.0001f;

    /// <summary>The maintainer's list: a culture and its unique troops, 36 troops in 16 cultures.</summary>
    private static readonly (string Culture, string[] Troops)[] Listed =
    {
        ("rivendell", new[] { "rivendell_knight_golden_flower", "rivendell_warden_gondolin" }),
        ("lothlorien", new[] { "lorien_gl_bowmaster" }),
        ("mirkwood", new[] { "mirkwood_thingolheir", "mirkwood_palaceguard" }),
        ("erebor", new[] { "erebor_noble_royal_warden" }),
        ("eredluin", new[] { "eredluin_kings_guard" }),
        ("gondor", new[] { "gondor_ithilien_ranger", "gondor_da_swan_knight", "gondor_da_swan_guard", "gondor_mt_fountain_guard", "gondor_mt_captain", "gondor_ith_moon_guard" }),
        ("sturgia", new[] { "dale_black_arrow_marksman" }),
        ("vlandia", new[] { "rohan_edoras_golden_hall_supreme_rider", "rohan_westemnet_kings_own_rider" }),
        ("arthedain", new[] { "arthedain_ranger_captain" }),
        ("khuzait", new[] { "rhun_khamul_black_chariot", "wainrider_warlord_chariot" }),
        ("aserai", new[] { "harad_serp_guard", "harad_serp_marksman", "harad_serp_lancer" }),
        ("umbar", new[] { "umbar_elite_root0000" }),
        ("mordor", new[] { "mordor_num_temple_guard", "mordor_num_temple_knight", "mordor_num_shadowbow" }),
        ("isengard", new[] { "urukhai_berserker" }),
        ("dolguldur", new[] { "dg_khamul_shadow_reaper", "dg_khamul_shadow_guard", "dg_khamul_shadow_knight", "dg_khamul_shadow_bowman", "dg_khamul_veiled_reaper",
            "dg_khamul_veiled_guard", "dg_khamul_veiled_knight", "dg_khamul_veiled_marksman" }),
        ("gundabad", new[] { "gundabad_veteran_berserker" }),
    };

    private static TroopRolesConfigProvider Provider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static TroopRoleResolver Shipped() => new TroopRoleResolver(Provider(), RaceManager(("cave_troll", 11), ("hill_troll", 12)));

    [TestMethod]
    public void Shipped_TheUniqueFactorIs1Point75_AndNothingWasSkippedLoadingTheBlock()
    {
        var config = Provider().GetConfig();

        Assert.AreEqual(1.75f, config.SpecialtyTiers[TroopRoleTier.Unique], Delta);
        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(36, config.UniqueTroopIds.Count);
        Assert.AreEqual(16, config.UniqueTroops.Count);
    }

    [TestMethod]
    public void Shipped_EveryListedTroop_ResolvesWithTheUniqueFunctionTier_UnderItsOwnCulture()
    {
        var config = Provider().GetConfig();
        var resolver = Shipped();

        foreach (var (culture, troops) in Listed)
        {
            CollectionAssert.AreEqual(troops, config.UniqueTroops[culture], culture);
            foreach (var troop in troops)
            {
                Assert.IsTrue(config.Troops.ContainsKey(troop), troop + " has a generated role");
                var profile = resolver.Resolve(troop, culture, HumanRaceId);
                Assert.AreEqual(TroopRoleTier.Unique, profile.FunctionTier, troop);
                if (profile.IsAssassin)
                    Assert.AreEqual(TroopRoleTier.Unique, profile.AssassinTier, troop + ": the mark of a listed assassin");
            }
        }
    }

    [TestMethod]
    public void Shipped_AListedTroop_ScalesByTheUniqueFactor_AndItsSiblingKeepsTheCulturesTier()
    {
        var resolver = Shipped();

        var listed = resolver.Resolve("dg_khamul_shadow_reaper", "dolguldur", HumanRaceId);
        var sibling = resolver.Resolve("dg_orc_reaver", "dolguldur", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Unique, listed.FunctionTier);
        Assert.AreEqual(25f * 1.75f, listed.Traits.Charge!.DamagePercent, Delta, "the shock row's 25 at the unique 1.75");
        Assert.AreEqual(TroopRoleTier.Legendary, sibling.FunctionTier);
        Assert.AreEqual(25f * 1.5f, sibling.Traits.Charge!.DamagePercent, Delta, "a Dol Guldur shock troop who is not listed keeps the culture's legendary");
    }

    [TestMethod]
    public void Shipped_TheRhunWarlordChariot_HasTheUniqueRam_AndTheSunChariotTheLegendaryOne()
    {
        var resolver = Shipped();

        var warlord = resolver.Resolve("wainrider_warlord_chariot", "khuzait", HumanRaceId);
        var sun = resolver.Resolve("wainrider_sun_chariot", "khuzait", HumanRaceId);

        Assert.AreEqual(100f * 1.75f, warlord.Traits.RamChargePercent, Delta);
        Assert.AreEqual(30f * 1.75f, warlord.Traits.Charge!.DamagePercent, Delta);
        Assert.AreEqual(200f, warlord.Traits.MountWeaknessPercent, Delta, "never scaled");
        Assert.AreEqual(100f * 1.5f, sun.Traits.RamChargePercent, Delta);
        Assert.AreEqual(TroopRoleTier.Legendary, sun.FunctionTier);
    }

    [TestMethod]
    public void Shipped_AWholeRoleMadeUnique_MordorsBeastsAndAssassinsAndTheAnduinValesBeasts()
    {
        var resolver = Shipped();
        var mordor = resolver.SpecialtiesOf("mordor");
        var vale = resolver.SpecialtiesOf("anduinvale");

        Assert.AreEqual(TroopRoleTier.Unique, mordor.Functions[TroopRoleFunction.Beast]);
        Assert.AreEqual(TroopRoleTier.Unique, mordor.Assassin);
        Assert.AreEqual(TroopRoleTier.Unique, vale.Functions[TroopRoleFunction.Beast]);
        Assert.AreEqual(TroopRoleTier.Legendary, mordor.Weights[TroopRoleWeight.Heavy], "the rest of the row is as it was");
        Assert.AreEqual(TroopRoleTier.Unique, resolver.Resolve("cave_troll", "mordor", 11).FunctionTier);
        Assert.AreEqual(TroopRoleTier.Unique, resolver.Resolve("anduinvale_bear_warden", "anduinvale", HumanRaceId).FunctionTier);
        var marked = resolver.Resolve("mordor_num_archer", "mordor", HumanRaceId);
        Assert.IsTrue(marked.IsAssassin);
        Assert.AreEqual(TroopRoleTier.Unique, marked.AssassinTier);
    }

    [TestMethod]
    public void Shipped_OnlyMordorAndTheAnduinValeNameTheUniqueTierForARole()
    {
        var config = Provider().GetConfig();

        var unique = config.Cultures.Where(c => c.Value.Specialties.Functions.Values.Contains(TroopRoleTier.Unique)
                                                || c.Value.Specialties.Weights.Values.Contains(TroopRoleTier.Unique)
                                                || c.Value.Specialties.Assassin == TroopRoleTier.Unique).Select(c => c.Key).OrderBy(k => k).ToList();

        CollectionAssert.AreEqual(new[] { "anduinvale", "mordor" }, unique);
    }
}
