using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The role effects of #1690 through the real resolver and the shipped data files: the base numbers, the numbers a culture's tier makes of them, and that no
// other role has one. It reads only the repo's own files.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedRoleEffectsTests
{
    private const float Delta = 0.0001f;
    private const string NoCulture = "a_culture_with_no_row";

    private static readonly TroopRoleFunction[] Archers =
        { TroopRoleFunction.Bowman, TroopRoleFunction.Longbowman, TroopRoleFunction.Crossbowman, TroopRoleFunction.HorseArcher, TroopRoleFunction.HybridArcher };

    private static TroopRolesConfigProvider Provider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static readonly (string Name, int Id)[] OrcRaces = { ("orc", 21), ("goblin", 22), ("uruk", 23), ("uruk_hai", 24), ("pale_uruk", 25), ("dg_uruk", 26) };

    /// <summary>The two troops of the race whose name is also a function's: the code may name no race, so they carry the race row's values as overrides.</summary>
    private static readonly string[] TroopsOfTheBerserkerRace = { "urukhai_berserker", "urukhai_nazg_hai" };

    /// <summary>The three dwarven arbalests whose function is hybrid_archer and who carry the crossbowman's puncture and sunder as overrides.</summary>
    private static readonly string[] IronpassArbalests = { "ironpass_arbalest", "ironpass_veteran_arbalest", "ironpass_sharpshooter" };

    private static TroopRoleResolver Shipped() => new TroopRoleResolver(Provider(), RaceManager(OrcRaces.Concat(new[] { ("cave_troll", 11), ("hill_troll", 12) }).ToArray()));

    [TestMethod]
    public void ABerserker_OfACultureWithNoTier_LeavesASmallBleed()
    {
        var bleed = Shipped().Resolve("isengard_orc_berserker", NoCulture, HumanRaceId).Traits.Bleed!;

        Assert.AreEqual((1f, 5f, 6f), (bleed.Step, bleed.Cap, bleed.Seconds));
    }

    [TestMethod]
    public void ABerserker_OfIsengard_BleedsHalfAgainAsMuch_ForTheSameTime()
    {
        var bleed = Shipped().Resolve("isengard_orc_berserker", "isengard", HumanRaceId).Traits.Bleed!;

        Assert.AreEqual(1.5f, bleed.Step, Delta, "Isengard names the berserker legendary: times 1.5");
        Assert.AreEqual(7.5f, bleed.Cap, Delta);
        Assert.AreEqual(6f, bleed.Seconds, Delta);
    }

    [TestMethod]
    public void ASpearmanAndAPikeman_Puncture_AndCarryNoPlainBleed()
    {
        var shipped = Shipped();

        var spearTraits = shipped.Resolve("mordor_orc_impaler", NoCulture, HumanRaceId).Traits;
        Assert.IsNull(spearTraits.Bleed, "mordor_orc_impaler: spear moved from bleed to puncture");
        Assert.AreEqual((0.5f, 1f, 6f), (spearTraits.Puncture!.Step, spearTraits.Puncture.Cap, spearTraits.Puncture.Seconds));

        var pikeTraits = shipped.Resolve("urukhai_pikeman", NoCulture, HumanRaceId).Traits;
        Assert.IsNull(pikeTraits.Bleed, "urukhai_pikeman: pike moved from bleed to puncture");
        Assert.AreEqual((0.75f, 1.5f, 6f), (pikeTraits.Puncture!.Step, pikeTraits.Puncture.Cap, pikeTraits.Puncture.Seconds), "pike punctures harder than spear");

        var mordor = shipped.Resolve("mordor_orc_impaler", "mordor", HumanRaceId).Traits.Puncture!;
        Assert.AreEqual(0.65f, mordor.Step, Delta, "Mordor names the spear rare: times 1.3");
        Assert.AreEqual(1.3f, mordor.Cap, Delta);
        Assert.AreEqual(6f, mordor.Seconds, Delta);

        var isengard = shipped.Resolve("urukhai_pikeman", "isengard", HumanRaceId).Traits.Puncture!;
        Assert.AreEqual(1.125f, isengard.Step, Delta, "Isengard names the pike legendary: 0.75 times 1.5");
        Assert.AreEqual(2.25f, isengard.Cap, Delta);
        Assert.AreEqual(6f, isengard.Seconds, Delta);
    }

    [TestMethod]
    public void ACrossbowman_PuncturesAndDents_AndTheThreeIronpassTroops_DoBothUnscaled()
    {
        var shipped = Shipped();

        var plain = shipped.Resolve("urukhai_crossbowman", NoCulture, HumanRaceId).Traits;
        Assert.AreEqual((0.5f, 1f, 6f), (plain.Puncture!.Step, plain.Puncture.Cap, plain.Puncture.Seconds));
        Assert.AreEqual((4f, 12f, 8f), (plain.Sunder!.Step, plain.Sunder.Cap, plain.Sunder.Seconds));

        var isengard = shipped.Resolve("urukhai_crossbowman", "isengard", HumanRaceId).Traits;
        Assert.AreEqual(0.65f, isengard.Puncture!.Step, Delta, "Isengard names the crossbowman rare: times 1.3");
        Assert.AreEqual(1.3f, isengard.Puncture.Cap, Delta);
        Assert.AreEqual(5.2f, isengard.Sunder!.Step, Delta, "4 times 1.3");
        Assert.AreEqual(15.6f, isengard.Sunder.Cap, Delta, "12 times 1.3");
        Assert.AreEqual(8f, isengard.Sunder.Seconds, Delta);

        var gondor = shipped.Resolve("gondor_tol_crossbowman", "gondor", HumanRaceId).Traits;
        Assert.AreEqual(0.575f, gondor.Puncture!.Step, Delta, "Gondor names the crossbowman uncommon: times 1.15");
        Assert.AreEqual(1.15f, gondor.Puncture.Cap, Delta);
        Assert.AreEqual(4.6f, gondor.Sunder!.Step, Delta, "4 times 1.15");
        Assert.AreEqual(13.8f, gondor.Sunder.Cap, Delta, "12 times 1.15");
        Assert.AreEqual(8f, gondor.Sunder.Seconds, Delta);

        foreach (var troopId in IronpassArbalests)
            foreach (var culture in new[] { NoCulture, "erebor" })
            {
                var profile = shipped.Resolve(troopId, culture, HumanRaceId);
                Assert.AreEqual(TroopRoleFunction.HybridArcher, profile.Function, troopId);
                Assert.IsNull(profile.Traits.Bleed, troopId);
                var sunder = profile.Traits.Sunder!;
                Assert.AreEqual((4f, 12f, 8f), (sunder.Step, sunder.Cap, sunder.Seconds), troopId + " (" + culture + "): he shoots a crossbow, and the hybrid archer's row has no dent");
                var puncture = profile.Traits.Puncture!;
                Assert.AreEqual((0.5f, 1f, 6f), (puncture.Step, puncture.Cap, puncture.Seconds), troopId + " (" + culture + "): override is never scaled");
            }
    }

    [TestMethod]
    public void AMarksman_HasAWeakPuncture_ScaledByHisCulturesTier()
    {
        var shipped = Shipped();

        var plain = shipped.Resolve("dale_longbowman", NoCulture, HumanRaceId).Traits.Puncture!;
        Assert.AreEqual((0.25f, 0.5f, 6f), (plain.Step, plain.Cap, plain.Seconds));

        var dale = shipped.Resolve("dale_longbowman", "sturgia", HumanRaceId).Traits.Puncture!;
        Assert.AreEqual(0.375f, dale.Step, Delta, "Dale names longbowman legendary: 0.25 times 1.5");
        Assert.AreEqual(0.75f, dale.Cap, Delta);
        Assert.AreEqual(6f, dale.Seconds, Delta);

        var gondor = shipped.Resolve("gondor_mt_sharpshooter", "gondor", HumanRaceId).Traits.Puncture!;
        Assert.AreEqual(0.325f, gondor.Step, Delta, "Gondor names longbowman rare: 0.25 times 1.3");
        Assert.AreEqual(0.65f, gondor.Cap, Delta);
        Assert.AreEqual(6f, gondor.Seconds, Delta);
    }

    [TestMethod]
    public void ASpearmanAndAPikeman_SlowAMount_AndASkirmisherSlowsItLess()
    {
        var shipped = Shipped();

        foreach (var troopId in new[] { "mordor_orc_impaler", "urukhai_pikeman" })
        {
            var slow = shipped.Resolve(troopId, NoCulture, HumanRaceId).Traits.Slow!;
            Assert.AreEqual((30f, 45f, 5f), (slow.Step, slow.Cap, slow.Seconds), troopId + ": 30 percent is the least that a rider who passes shows (the slow probe, 2026-12-02)");
        }

        var isengard = shipped.Resolve("urukhai_pikeman", "isengard", HumanRaceId).Traits.Slow!;
        Assert.AreEqual((45f, EffectLimits.SlowCapMax, 5f), (isengard.Step, isengard.Cap, isengard.Seconds), "legendary: times 1.5, and no mount loses more than half");

        var mordor = shipped.Resolve("mordor_orc_impaler", "mordor", HumanRaceId).Traits.Slow!;
        Assert.AreEqual((39f, EffectLimits.SlowCapMax, 5f), (mordor.Step, mordor.Cap, mordor.Seconds), "rare: times 1.3; tools/ingame_checks/1690.toml names these numbers for his page");

        var config = Provider().GetConfig();
        foreach (var function in new[] { TroopRoleFunction.Skirmisher, TroopRoleFunction.MountedSkirmisher })
        {
            var harried = config.Functions[function].Slow!;
            Assert.AreEqual((30f, 30f, 4f), (harried.Step, harried.Cap, harried.Seconds), function + ": one hit is all of it");
        }
    }

    [TestMethod]
    public void AShockInfantryman_DentsArmour_AndStunsWithAMace()
    {
        var traits = Shipped().Resolve("dg_uruk_warrior", NoCulture, HumanRaceId).Traits;

        Assert.AreEqual((5f, 25f, 8f), (traits.Sunder!.Step, traits.Sunder.Cap, traits.Sunder.Seconds));
        Assert.AreEqual(0.05f, traits.Stun!.Chance, Delta);
        Assert.AreEqual((1UL << (int)WeaponClass.Mace) | (1UL << (int)WeaponClass.TwoHandedMace), traits.Stun.WeaponClassMask);
    }

    [TestMethod]
    public void AnArcher_SuppressesTheManHeHits()
    {
        var suppress = Shipped().Resolve("anduinvale_woodman_archer", NoCulture, HumanRaceId).Traits.Suppress!;

        Assert.AreEqual((1.5f, 4.5f, 6f), (suppress.Step, suppress.Cap, suppress.Seconds));
    }

    [TestMethod]
    public void EveryOrcRace_Demoralizes_WhateverTheRole_AndNoOtherRaceDoes()
    {
        var shipped = Shipped();

        foreach (var (name, id) in OrcRaces)
        {
            foreach (var profile in new[] { shipped.Resolve("isengard_orc_berserker", "isengard", id), shipped.Resolve("no_such_troop", NoCulture, id), shipped.ResolveHero("a_lord", NoCulture, id, isCommander: true) })
                Assert.AreEqual((1f, 4f, 6f), (profile.Traits.Demoralize!.Step, profile.Traits.Demoralize.Cap, profile.Traits.Demoralize.Seconds), name + ": a race row is never scaled");
        }
        foreach (var id in new[] { HumanRaceId, 11, 12 })
            Assert.IsNull(shipped.Resolve("isengard_orc_berserker", NoCulture, id).Traits.Demoralize, "race " + id + ": men have none, and a troll has his roar");
        CollectionAssert.AreEquivalent(OrcRaces.Select(race => race.Name).ToArray(), Provider().GetConfig().Races.Where(row => row.Value.Demoralize != null).Select(row => row.Key).ToArray());
    }

    [TestMethod]
    public void TheTroopsOfTheBerserkerRace_AreTheOnesTheOverridesName()
    {
        var ofTheRace = Directory.GetFiles(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "troops"), "troops_*.xml")
            .SelectMany(file => XDocument.Load(file).Descendants("NPCCharacter"))
            .Where(troop => (string?)troop.Attribute("race") == "berserker")
            .Select(troop => (string?)troop.Attribute("id"))
            .ToArray();

        CollectionAssert.AreEquivalent(TroopsOfTheBerserkerRace, ofTheRace, "a new troop of the race needs its own override row, or he does not demoralize");
    }

    private static readonly TroopRoleFunction[] HeavyUnsteady = { TroopRoleFunction.ShockCavalry, TroopRoleFunction.Charioteer };
    private static readonly TroopRoleFunction[] MediumUnsteady = { TroopRoleFunction.MeleeCavalry, TroopRoleFunction.BeastRider };
    private static readonly TroopRoleFunction[] LightUnsteady = { TroopRoleFunction.Outrider, TroopRoleFunction.HorseArcher, TroopRoleFunction.MountedSkirmisher };

    [TestMethod]
    public void TheSevenMountedFunctions_Unsteady_AndTheTierScalesFourNumbersNeverSeconds()
    {
        var config = Provider().GetConfig();
        foreach (var function in HeavyUnsteady)
        {
            var row = config.Functions[function].Unsteady!;
            Assert.AreEqual((0.25f, 5f, 25f, 10f, 6f), (row.Chance, row.Morale, row.FearPercent, row.MeleePercent, row.Seconds), function.ToString());
        }
        foreach (var function in MediumUnsteady)
        {
            var row = config.Functions[function].Unsteady!;
            Assert.AreEqual((0.20f, 5f, 25f, 10f, 6f), (row.Chance, row.Morale, row.FearPercent, row.MeleePercent, row.Seconds), function.ToString());
        }
        foreach (var function in LightUnsteady)
        {
            var row = config.Functions[function].Unsteady!;
            Assert.AreEqual((0.10f, 5f, 25f, 10f, 6f), (row.Chance, row.Morale, row.FearPercent, row.MeleePercent, row.Seconds), function.ToString());
        }

        var shipped = Shipped();
        var plain = shipped.Resolve("rohan_eastemnet_lance_rider", NoCulture, HumanRaceId).Traits.Unsteady!;
        Assert.AreEqual((0.25f, 5f, 25f, 10f, 6f), (plain.Chance, plain.Morale, plain.FearPercent, plain.MeleePercent, plain.Seconds));

        var rohan = shipped.Resolve("rohan_eastemnet_lance_rider", "vlandia", HumanRaceId).Traits.Unsteady!;
        Assert.AreEqual(0.375f, rohan.Chance, Delta, "legendary shock_cavalry: times 1.5");
        Assert.AreEqual(7.5f, rohan.Morale, Delta);
        Assert.AreEqual(37.5f, rohan.FearPercent, Delta);
        Assert.AreEqual(15f, rohan.MeleePercent, Delta);
        Assert.AreEqual(6f, rohan.Seconds, Delta, "seconds are never scaled");

        var horseArcher = shipped.Resolve("rohan_wold_horse_archer", "vlandia", HumanRaceId).Traits.Unsteady!;
        Assert.AreEqual(0.13f, horseArcher.Chance, Delta, "rare horse_archer: times 1.3");
        Assert.AreEqual(6.5f, horseArcher.Morale, Delta);
        Assert.AreEqual(6f, horseArcher.Seconds, Delta);
    }

    [TestMethod]
    public void CharioteersAndMachinery_CarryWheels_AndOnlyChanceScalesWithTheTier()
    {
        var shipped = Shipped();
        var config = Provider().GetConfig();
        foreach (var function in new[] { TroopRoleFunction.Machinery, TroopRoleFunction.Charioteer })
        {
            var row = config.Functions[function].Wheels!;
            Assert.AreEqual((0.4f, 5f, 0.7f, 1.6f, 0.9f, 3f, 3f), (row.Chance, row.MinSpeed, row.Near, row.Far, row.Length, row.Damage, row.CooldownSeconds), function.ToString());
        }

        var plain = shipped.Resolve("ironpass_ram_chariot", NoCulture, HumanRaceId).Traits.Wheels!;
        Assert.AreEqual((0.4f, 5f, 0.7f, 1.6f, 0.9f, 3f, 3f), (plain.Chance, plain.MinSpeed, plain.Near, plain.Far, plain.Length, plain.Damage, plain.CooldownSeconds));

        var erebor = shipped.Resolve("ironpass_ram_chariot", "erebor", HumanRaceId).Traits.Wheels!;
        Assert.AreEqual(0.52f, erebor.Chance, Delta, "Erebor names charioteer rare: times 1.3");
        Assert.AreEqual((5f, 0.7f, 1.6f, 0.9f, 3f, 3f), (erebor.MinSpeed, erebor.Near, erebor.Far, erebor.Length, erebor.Damage, erebor.CooldownSeconds));

        var rhun = shipped.Resolve("wainrider_raider_chariot", "khuzait", HumanRaceId).Traits.Wheels!;
        Assert.AreEqual(0.6f, rhun.Chance, Delta, "Rhun names charioteer legendary: times 1.5");
        Assert.AreEqual((5f, 0.7f, 1.6f, 0.9f, 3f, 3f), (rhun.MinSpeed, rhun.Near, rhun.Far, rhun.Length, rhun.Damage, rhun.CooldownSeconds));

        var unique = shipped.Resolve("wainrider_warlord_chariot", "khuzait", HumanRaceId).Traits.Wheels!;
        Assert.AreEqual(0.7f, unique.Chance, Delta, "Unique charioteer: times 1.75, below the 0.75 cap");
        Assert.AreEqual((5f, 0.7f, 1.6f, 0.9f, 3f, 3f), (unique.MinSpeed, unique.Near, unique.Far, unique.Length, unique.Damage, unique.CooldownSeconds));
    }

    [TestMethod]
    public void EveryShippedTroop_HasTheEffectsOfItsFunction_AndOnlyThose()
    {
        var shipped = Shipped();
        Assert.IsTrue(shipped.HasAnyEffect);
        int berserkers = 0, shock = 0, archers = 0, spears = 0, crossbowmen = 0, marksmen = 0, ironpass = 0, harriers = 0, charioteers = 0;

        foreach (var troopId in Provider().GetConfig().Troops.Keys.ToArray())
        {
            var profile = shipped.Resolve(troopId, NoCulture, HumanRaceId);
            berserkers += profile.Function == TroopRoleFunction.Berserker ? 1 : 0;
            shock += profile.Function == TroopRoleFunction.Shock ? 1 : 0;
            var spear = profile.Function is TroopRoleFunction.Spear or TroopRoleFunction.Pike;
            spears += spear ? 1 : 0;
            var crossbow = profile.Function == TroopRoleFunction.Crossbowman;
            crossbowmen += crossbow ? 1 : 0;
            var marksman = profile.Function == TroopRoleFunction.Longbowman;
            marksmen += marksman ? 1 : 0;
            var arbalest = IronpassArbalests.Contains(troopId);
            ironpass += arbalest ? 1 : 0;
            Assert.AreEqual(profile.Function == TroopRoleFunction.Berserker, profile.Traits.Bleed != null, troopId + " bleed");
            Assert.AreEqual(spear || crossbow || arbalest || marksman, profile.Traits.Puncture != null, troopId + " puncture");
            var harrier = profile.Function is TroopRoleFunction.Skirmisher or TroopRoleFunction.MountedSkirmisher;
            harriers += harrier ? 1 : 0;
            Assert.AreEqual(spear || harrier, profile.Traits.Slow != null, troopId + " slow");
            Assert.AreEqual(profile.Function == TroopRoleFunction.Shock || crossbow || arbalest, profile.Traits.Sunder != null, troopId + " sunder");
            Assert.AreEqual(profile.Function == TroopRoleFunction.Shock, profile.Traits.Stun != null, troopId + " stun");
            charioteers += profile.Function == TroopRoleFunction.Charioteer ? 1 : 0;
            Assert.AreEqual(profile.Function == TroopRoleFunction.Charioteer, profile.Traits.Wheels != null, troopId + " wheels");
            // A warg archer is a beast rider by his mount, and carries an archer's two rows himself.
            var shoots = Archers.Contains(profile.Function) || (profile.Function == TroopRoleFunction.BeastRider && profile.Traits.Marksman != null);
            archers += shoots ? 1 : 0;
            Assert.AreEqual(shoots, profile.Traits.Suppress != null, troopId + " suppress");
            if (shoots)
            {
                var factor = Provider().GetConfig().UniqueTroopIds.Contains(troopId) ? 1.75f : 1f;
                Assert.AreEqual((1.5f * factor, 4.5f * factor, 6f), (profile.Traits.Suppress!.Step, profile.Traits.Suppress.Cap, profile.Traits.Suppress.Seconds),
                    troopId + " suppresses as every archer, a unique troop (#1716) at the unique 1.75: 2.625 and 7.875");
            }
            var unsteady = HeavyUnsteady.Contains(profile.Function) || MediumUnsteady.Contains(profile.Function) || LightUnsteady.Contains(profile.Function);
            Assert.AreEqual(unsteady, profile.Traits.Unsteady != null, troopId + " unsteady");
            var demoralize = profile.Traits.Demoralize;
            if (TroopsOfTheBerserkerRace.Contains(troopId))
                Assert.AreEqual((1f, 4f, 6f), (demoralize!.Step, demoralize.Cap, demoralize.Seconds), troopId + " carries his race's values");
            else
                Assert.IsNull(demoralize, troopId + " demoralizes by his race alone");
        }

        Assert.IsTrue(berserkers > 0 && shock > 0 && archers > 0 && spears > 0 && crossbowmen > 0 && marksmen > 0 && ironpass == 3 && harriers > 0 && charioteers == 9, "the data has troops of the roles");
    }

    private static readonly string[] ShippedVenomBlade =
    {
        "dg_goblin_slave", "dg_goblin_crawler", "dg_goblin_harrier", "dg_goblin_skirmisher", "dg_goblin_impaler",
        "dg_orc_recruit", "dg_orc_gnasher", "dg_orc_warrior",
        "dg_uruk_foul", "dg_uruk_warrior", "dg_uruk_black_slayer", "dg_uruk_veteran_warrior", "dg_uruk_swordsman",
        "dg_khamul_veiled_reaper", "dg_khamul_shadow_reaper",
        "dolguldur_militia_spearman", "dolguldur_militia_veteran_spearman",
        "gundabad_snow_recruit", "gundabad_snow_savage", "gundabad_snow_warrior", "gundabad_snow_marauder",
        "gundabad_snow_spearman", "gundabad_snow_reaver",
        "goblin_spider_rider", "goblin_spider_lord", "taom_spider_creature", "taom_spider_rider_brown", "taom_spider_rider_pale",
    };

    /// <summary>Dol Guldur's foot whose battle sets hold a mace, all of them or four of five: a blunt blow never poisons.</summary>
    private static readonly string[] DolGuldurMaces =
    {
        "dg_orc_reaver", "dg_uruk_fell_fang", "dg_uruk_fell_infantry", "dg_uruk_black_guard",
        "dg_khamul_shadow_initiate", "dg_khamul_shadow_disciple", "dg_khamul_shadow_infantry", "dg_khamul_shadow_warden",
        "dg_khamul_veiled_guard", "dg_khamul_shadow_guard",
    };

    private static readonly string[] ShippedVenomArrow =
    {
        "dg_uruk_skirmisher", "dg_uruk_bowman", "dg_uruk_fell_archer", "dg_uruk_black_sharpshooter",
        "dolguldur_militia_archer", "dolguldur_militia_veteran_archer",
        "dg_khamul_shadow_archer", "dg_khamul_shadow_marksman", "dg_khamul_veiled_marksman", "dg_khamul_shadow_bowman",
        "harad_serp_bowman", "harad_serp_archer", "harad_serp_marksman",
        "harad_redserp_bowman", "harad_redserp_archer", "harad_redserp_marksman",
    };

    private static readonly string[] BroodSpiders =
        { "taom_spider_brood_forest", "taom_spider_brood_brown", "taom_spider_brood_pale" };

    private static readonly string[] ElephantRiders =
        { "harad_elephant_rider", "harad_mumakil_rider", "fow_harad_elephant_rider", "fow_harad_mumakil_rider" };

    private static readonly TroopRoleFunction[] DolGuldurFootMelee =
        { TroopRoleFunction.Line, TroopRoleFunction.Shock, TroopRoleFunction.Spear, TroopRoleFunction.Pike, TroopRoleFunction.Berserker, TroopRoleFunction.Shieldbearer };

    private static Dictionary<string, string> CharacterCultures()
    {
        var cultures = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(RepoPaths.RepoPath("Main", "_Module", "ModuleData"), "*.xml", SearchOption.AllDirectories))
        {
            if (file.Replace('\\', '/').Contains("/Languages/"))
                continue;
            XDocument doc;
            try { doc = XDocument.Load(file); }
            catch (System.Xml.XmlException) { continue; }
            foreach (var npc in doc.Descendants("NPCCharacter"))
            {
                if ((string?)npc.Attribute("id") is { } id && (string?)npc.Attribute("culture") is { } raw && !cultures.ContainsKey(id))
                    cultures[id] = raw.StartsWith("Culture.", StringComparison.Ordinal) ? raw.Substring("Culture.".Length) : raw;
            }
        }
        return cultures;
    }

    [TestMethod]
    public void ShippedPoisonVariants_MatchTheExactLists_CoverEveryDolGuldurFootMeleeWithAnEdge_BroodSpiders_NoWoodElf_AndElephantRiders()
    {
        var config = Provider().GetConfig();
        var shipped = Shipped();
        var cultures = CharacterCultures();

        var actualBlades = config.Troops.Where(p => p.Value.Variants.Contains("venom_blade")).Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();
        var actualArrows = config.Troops.Where(p => p.Value.Variants.Contains("venom_arrow")).Select(p => p.Key).OrderBy(k => k, StringComparer.Ordinal).ToArray();

        CollectionAssert.AreEqual(ShippedVenomBlade.OrderBy(k => k, StringComparer.Ordinal).ToArray(), actualBlades, "venom_blade exact 28 troops");
        CollectionAssert.AreEqual(ShippedVenomArrow.OrderBy(k => k, StringComparer.Ordinal).ToArray(), actualArrows, "venom_arrow exact 16 troops");

        foreach (var id in ShippedVenomBlade)
        {
            Assert.IsTrue(config.Troops.ContainsKey(id), id + " exists in generated troops");
            var blade = shipped.Resolve(id, NoCulture, HumanRaceId).Traits.PoisonBlade!;
            Assert.AreEqual((1.5f, 1.5f, 8f), (blade.Step, blade.Cap, blade.Seconds), id);
        }

        foreach (var id in ShippedVenomArrow)
        {
            Assert.IsTrue(config.Troops.ContainsKey(id), id + " exists in generated troops");
            var arrow = shipped.Resolve(id, NoCulture, HumanRaceId).Traits.Poison!;
            Assert.AreEqual((1.5f, 1.5f, 8f), (arrow.Step, arrow.Cap, arrow.Seconds), id);
        }

        foreach (var id in BroodSpiders)
        {
            var blade = shipped.Resolve(id, NoCulture, HumanRaceId).Traits.PoisonBlade!;
            Assert.AreEqual((1.5f, 1.5f, 8f), (blade.Step, blade.Cap, blade.Seconds), id);
        }

        var dgFoot = config.Troops
            .Where(p => cultures.TryGetValue(p.Key, out var c) && c == "dolguldur" && DolGuldurFootMelee.Contains(p.Value.Function))
            .Select(p => p.Key)
            .ToList();
        Assert.IsTrue(dgFoot.Count > 0, "found Dol Guldur foot melee troops");
        foreach (var id in dgFoot)
            Assert.AreEqual(!DolGuldurMaces.Contains(id), config.Troops[id].Variants.Contains("venom_blade"), id + " is a Dol Guldur melee foot soldier: an edge is poisoned, a mace is not");
        CollectionAssert.IsSubsetOf(DolGuldurMaces, dgFoot, "every mace troop of the list is still Dol Guldur's melee foot");

        var elvenCultures = new HashSet<string>(StringComparer.Ordinal) { "mirkwood", "mirkwood_stalkers", "lothlorien", "rivendell", "lindon" };
        foreach (var pair in config.Troops)
        {
            if (!cultures.TryGetValue(pair.Key, out var c) || !elvenCultures.Contains(c))
                continue;
            Assert.IsFalse(pair.Value.Variants.Contains("venom_blade"), pair.Key + " is an elf and must not have venom_blade");
            Assert.IsFalse(pair.Value.Variants.Contains("venom_arrow"), pair.Key + " is an elf and must not have venom_arrow");
        }

        foreach (var id in ElephantRiders)
        {
            Assert.IsTrue(config.Troops.ContainsKey(id), id + " exists");
            Assert.IsTrue(config.Troops[id].Variants.Contains("unshaken"), id + " gets the shared unshaken veteran variant");
        }
    }
}
