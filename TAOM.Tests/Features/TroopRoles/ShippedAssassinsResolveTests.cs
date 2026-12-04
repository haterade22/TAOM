using System;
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

// The shipped assassin mark (#1670 slice 2, design v2 slice 2 and corrections 3 and 4) through the real provider and resolver (RCA finding 5): one troop
// of each kind, the list exactly as the design gives it, and the row. A number in the data that changes on purpose changes its literal here.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedAssassinsResolveTests
{
    private const float Delta = 0.0001f;

    /// <summary>The maintainer's list of the worksheet of 2026-12-01 (the third file, with the main session's adjustments), written out: 84 troops. The design's 74, less isengard_orc_berserker, plus anduinvale_bear_warden, five Arthedain rangers, two Ithilien rangers, two Harad Serpent archers and mirkwood_palaceguard.</summary>
    private static readonly string[] DesignList =
    {
        "gondor_da_swan_knight", "gondor_mt_fountain_guard", "gondor_mt_trainee", "gondor_mt_veteran", "gondor_mt_longbowman", "gondor_mt_sergeant", "gondor_mt_captain",
        "gondor_mt_sharpshooter", "gondor_ithilien_ranger", "gondor_ith_moon_guard", "gondor_ith_sharpshooter", "gondor_brv_bowman", "gondor_brv_scout", "gondor_brv_archer", "gondor_brv_vet_archer", "gondor_brv_ranger",
        "gondor_brv_shadowhunter", "gondor_brv_shadowbow",
        "wainrider_raider_chariot", "wainrider_war_chariot", "wainrider_sun_chariot", "wainrider_swift_chariot", "wainrider_warlord_chariot", "rhun_khamul_black_chariot",
        "ironpass_ram_chariot", "ironpass_war_chariot", "ironpass_steel_chariot",
        "harad_serp_guard", "harad_serp_archer", "harad_serp_marksman", "harad_elephant_rider", "harad_mumakil_rider", "fow_harad_elephant_rider", "fow_harad_mumakil_rider",
        "mordor_num_archer", "mordor_num_cavalry", "mordor_num_infantry", "mordor_num_initiate", "mordor_num_knight", "mordor_num_marksman", "mordor_num_shadowbow",
        "mordor_num_temple_guard", "mordor_num_temple_knight", "mordor_num_vet_archer", "mordor_num_vet_cavalry", "mordor_num_vet_infantry", "mordor_num_warden",
        "urukhai_berserker", "urukhai_nazg_hai", "urukhai_veterancrossbowman", "isengard_orc_warg_scout_v2", "isengard_orc_warg_rider_v2",
        "isengard_orc_warg_raider_v2", "isengard_orc_warg_ravager_v2", "orc_warg_scout", "orc_warg_overseer", "orc_warg_enforcer", "orc_warg_lieutenant",
        "gundabad_tracker", "gundabad_berserker", "gundabad_veteran_berserker", "gundabad_lurker", "gundabad_snow_wolf_rider",
        "mirkwood_militia_archer", "mirkwood_militia_veteran_archer", "mirkwood_sentinels", "mirkwood_borderwardens", "mirkwood_thingolheir", "mirkwood_stalkers_boss", "mirkwood_palaceguard",
        "dg_khamul_veiled_guard", "dg_khamul_veiled_knight", "dg_khamul_veiled_marksman", "dg_khamul_veiled_reaper", "dg_khamul_shadow_bowman", "dg_khamul_shadow_guard",
        "dg_khamul_shadow_knight", "dg_khamul_shadow_reaper",
        "arthedain_ranger", "arthedain_ranger_captain", "arthedain_ranger_of_the_north", "arthedain_steel_bowman", "arthedain_veteran_ranger",
        "anduinvale_bear_warden",
    };

    private static TroopRolesConfigProvider Provider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static TroopRoleResolver Shipped() => new TroopRoleResolver(Provider(), RaceManager(("cave_troll", 11), ("hill_troll", 12)));

    [TestMethod]
    public void ShippedAssassins_AreTheWorksheetsList_ExactlyAndLoadWithNoSkip()
    {
        var config = Provider().GetConfig();

        Assert.AreEqual(84, DesignList.Length, "the worksheet's list: the design's 74, less one, plus eleven");
        Assert.AreEqual(DesignList.Length, DesignList.Distinct().Count());
        CollectionAssert.AreEquivalent(DesignList, config.Assassins.ToArray());
        Assert.AreEqual(0, config.SkippedRows, "the shipped hand file loads with no skipped row");
    }

    [TestMethod]
    public void ShippedAssassinsRow_IsMeleeMightFifteenAndPiercingFifteenHundredths_AndNothingElse()
    {
        var row = Provider().GetConfig().AssassinTraits!;

        Assert.AreEqual(15f, row.Might!.MeleePercent, Delta);
        Assert.AreEqual(0f, row.Might.MissilePercent, Delta, "the missile part is the ranged row's (review L7-1)");
        Assert.AreEqual(0.15f, row.ArmorPiercing!.Share, Delta);
        CollectionAssert.AreEqual(new[] { "ArmorPiercing", "Might" }, Named(row),
            "no charge (its knockdown joins the shared verdict chain, RCA finding 2), no poison, no resist, no marksman");
    }

    [TestMethod]
    public void ShippedAssassinsRangedRow_IsMissileMightFifteenAndReloadTen_AndNothingElse()
    {
        var row = Provider().GetConfig().AssassinRangedTraits!;

        Assert.AreEqual(0f, row.Might!.MeleePercent, Delta);
        Assert.AreEqual(15f, row.Might.MissilePercent, Delta);
        Assert.AreEqual(10f, row.Marksman!.ReloadPercent, Delta);
        Assert.AreEqual(0f, row.Marksman.AccuracyPercent, Delta);
        CollectionAssert.AreEqual(new[] { "Marksman", "Might" }, Named(row));
    }

    private static string[] Named(TraitSet row) =>
        typeof(TraitSet).GetProperties().Where(p => p.GetValue(row) != null).Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();

    [TestMethod]
    public void EveryShippedAssassin_ResolvesMarked_AndKeepsTheRoleOfItsGeneratedRow()
    {
        var config = Provider().GetConfig();
        var resolver = Shipped();

        foreach (var id in DesignList)
        {
            var profile = resolver.Resolve(id, null, HumanRaceId);
            Assert.IsTrue(profile.IsAssassin, id);
            Assert.IsTrue(profile.HasRole, id);
            Assert.AreEqual(config.Troops[id].Function, profile.Function, id);
        }
    }

    [TestMethod]
    public void GondorIthilienRanger_UniqueHybridArcherOfALegendaryAssassinCulture_TakesTheMarkAtOnePointSevenFive()
    {
        var profile = Shipped().Resolve("gondor_ithilien_ranger", "gondor", HumanRaceId);
        var traits = profile.Traits;

        Assert.IsTrue(profile.IsAssassin);
        Assert.AreEqual(TroopRoleFunction.HybridArcher, profile.Function);
        Assert.AreEqual(TroopRoleTier.Unique, profile.FunctionTier, "a unique troop since 2026-12-03 (#1716); Gondor's legendary was the tier before");
        Assert.AreEqual(TroopRoleTier.Unique, profile.AssassinTier);
        Assert.AreEqual(43.75f, traits.Might!.MeleePercent, Delta, "the hybrid archer's 10 and the mark's 15, both times the unique 1.75 (37.5 at 1.5)");
        Assert.AreEqual(26.25f, traits.Might.MissilePercent, Delta, "the mark's 15 times 1.75; the hybrid archer row has no missile might (22.5 at 1.5)");
        Assert.AreEqual(0.315f, traits.ArmorPiercingShare, Delta, "the hybrid archer's 0.03 and the mark's 0.15, both times 1.75 (0.27 at 1.5)");
        Assert.AreEqual(24.5f, traits.Marksman!.ReloadPercent, Delta, "the hybrid archer's 4 and the mark's 10, both times 1.75 (21 at 1.5)");
        Assert.IsNull(traits.Charge);
        Assert.AreEqual(1.15f, traits.Stamina!.Pool, Delta, "his light weight row, unscaled");
    }

    [TestMethod]
    public void UrukHaiBerserker_IsengardNamesAssassinUncommon_ButHeIsUnique_TheMarkAddsAtOnePointSevenFive_BesideHisBerserkerRow()
    {
        var profile = Shipped().Resolve("urukhai_berserker", "isengard", HumanRaceId);
        var traits = profile.Traits;

        Assert.IsTrue(profile.IsAssassin);
        Assert.AreEqual(TroopRoleFunction.Berserker, profile.Function, "the mark is no function: he stays a berserker");
        Assert.AreEqual(TroopRoleTier.Unique, profile.FunctionTier, "a unique troop since 2026-12-03 (#1716); Isengard's legendary was the tier before");
        Assert.AreEqual(TroopRoleTier.Unique, profile.AssassinTier, "the higher of Isengard's uncommon mark and unique");
        Assert.AreEqual(26.25f, traits.Might!.MeleePercent, Delta, "the mark's 15 times the unique 1.75 (17.25 at Isengard's uncommon 1.15)");
        Assert.AreEqual(0f, traits.Might.MissilePercent, Delta, "a berserker shoots nothing, so the ranged row is not his");
        Assert.AreEqual(0.25f * 1.75f + 0.15f * 1.75f, traits.ArmorPiercingShare, Delta, "the berserker row's 0.25 and the mark's 0.15, both at the unique 1.75 (0.5475 before)");
        Assert.IsNull(traits.Marksman, "no reload line and no stat pass for a man with no bow");
        Assert.AreEqual(70f, traits.Charge!.DamagePercent, Delta, "the berserker charge of 40 at the unique 1.75 (60 at legendary)");
        Assert.AreEqual(0.525f, traits.Charge.KnockdownChance, Delta, "0.3 times 1.75");
    }

    [TestMethod]
    public void HaradElephantRider_ABeastRiderOfALegendaryAssassinCulture_KeepsHisChargeOverride_AndTakesTheMarkAtOnePointFive()
    {
        var profile = Shipped().Resolve("harad_elephant_rider", "aserai", HumanRaceId);
        var traits = profile.Traits;

        Assert.IsTrue(profile.IsAssassin);
        Assert.AreEqual(TroopRoleFunction.BeastRider, profile.Function, "the mount gives the function, a beast is a troll");
        Assert.AreEqual(30f, traits.Charge!.DamagePercent, Delta, "the override's charge survives: the mark names no charge, and the override is last");
        Assert.AreEqual(0f, traits.Charge.KnockdownChance, Delta, "no knockdown roll on a war beast (RCA finding 2)");
        Assert.AreEqual(2f, traits.Charge.MinSpeed, Delta);
        Assert.AreEqual(4.5f, traits.Charge.FullSpeed, Delta);
        Assert.AreEqual(22.5f, traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(0.225f, traits.ArmorPiercingShare, Delta);
        Assert.IsNull(traits.Marksman, "a beast is no ranged function");
        Assert.AreEqual(0f, traits.ShockResist!.KnockbackPercent, Delta, "the beast row's knock-back resistance is gone: a beast rider's row has fear only");
        Assert.AreEqual(75f, traits.ShockResist.FearPercent, Delta, "the beast rider row's 50 at Harad's legendary 1.5");
    }

    [TestMethod]
    public void WainriderWarChariot_KhuzaitNamesNoAssassin_TheMarkAddsAtOne_AndTheChargeIsHisLegendaryCharioteers()
    {
        var profile = Shipped().Resolve("wainrider_war_chariot", "khuzait", HumanRaceId);
        var traits = profile.Traits;

        Assert.IsTrue(profile.IsAssassin);
        Assert.AreEqual(TroopRoleFunction.Charioteer, profile.Function, "the chariots of Rhun are charioteers since #1671 slice 2");
        Assert.AreEqual(150f, traits.RamChargePercent, Delta, "the charioteer row's ram of 100 at Rhun's legendary 1.5; the mark adds none");
        Assert.AreEqual(200f, traits.MountWeaknessPercent, Delta);
        Assert.AreEqual(15f, traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(7.5f, traits.Might.MissilePercent, Delta, "the charioteer row's 5 (#1681) at Rhun's legendary 1.5; the mark's ranged row is not his, a war machine is no ranged function");
        Assert.AreEqual(0.15f, traits.ArmorPiercingShare, Delta);
        Assert.IsNull(traits.Marksman);
        Assert.AreEqual(45f, traits.Charge!.DamagePercent, Delta, "the charioteer row's 30 at Rhun's legendary 1.5; the mark adds none");
        Assert.AreEqual(0f, traits.Charge.KnockdownChance, Delta);
    }

    [TestMethod]
    public void DolGuldurShadowBowman_UniqueAssassin_TakesTheMarkAtOnePointSevenFive()
    {
        var traits = Shipped().Resolve("dg_khamul_shadow_bowman", "dolguldur", HumanRaceId).Traits;

        Assert.AreEqual(26.25f, traits.Might!.MeleePercent, Delta, "15 times the unique 1.75: he is a unique troop since 2026-12-03 (22.5 at the legendary 1.5, design correction 3)");
        Assert.AreEqual(0.05f * 1.75f + 0.15f * 1.75f, traits.ArmorPiercingShare, Delta, "his bowman row and the mark, both at the unique 1.75 (a rare bowman and a legendary mark before: 0.29)");
    }

    [TestMethod]
    public void EveryShippedAssassin_TakesTheMissilePart_ExactlyWhenHisFunctionShoots()
    {
        var config = Provider().GetConfig();
        var resolver = Shipped();
        var shooters = new[] { TroopRoleFunction.Bowman, TroopRoleFunction.Crossbowman, TroopRoleFunction.HorseArcher, TroopRoleFunction.Skirmisher, TroopRoleFunction.HybridArcher, TroopRoleFunction.Longbowman, TroopRoleFunction.MountedSkirmisher };
        var ranged = 0;

        foreach (var id in DesignList)
        {
            var traits = resolver.Resolve(id, null, HumanRaceId).Traits;
            var shoots = shooters.Contains(config.Troops[id].Function);
            ranged += shoots ? 1 : 0;
            var charioteer = config.Troops[id].Function == TroopRoleFunction.Charioteer;
            Assert.AreEqual(shoots || charioteer, traits.Might!.MissilePercent > 0f, id + ": the mark's ranged row for a shooter, and the charioteer row's own missile might (#1681)");
            Assert.AreEqual(shoots, traits.Marksman != null, id);
        }
        Assert.AreEqual(33, ranged, "33 shooters in the shipped list (bowmen, longbowmen, hybrid archers and one crossbowman); the other 51 take the melee part alone");
    }

    [DataTestMethod]
    [DataRow("cave_troll", "mordor")]
    [DataRow("hill_troll", "mordor")]
    [DataRow("gundabad_mountain_troll", "gundabad")]
    [DataRow("harad_redserp_guard", "shaghana")]
    [DataRow("isengard_orc_berserker", "isengard")]
    public void ATroopOffTheList_IsNotMarked(string troopId, string culture)
    {
        var profile = Shipped().Resolve(troopId, culture, HumanRaceId);

        Assert.IsFalse(profile.IsAssassin, troopId);
        Assert.IsTrue(profile.HasRole, troopId + " is a real troop");
    }
}
