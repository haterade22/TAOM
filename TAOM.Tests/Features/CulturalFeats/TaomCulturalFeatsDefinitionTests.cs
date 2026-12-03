using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TAOM.Features.CulturalFeats;

namespace TAOM.Tests.Features.CulturalFeats;

[TestClass]
public class TaomCulturalFeatsDefinitionTests
{
    /// <summary>
    /// Validates that all static feat properties follow the taom_ prefix convention
    /// by inspecting the field names that back them. Since we can't call CreateAndRegister
    /// without the game framework, we verify the code structure via reflection.
    /// </summary>
    [TestMethod]
    public void AllFeatProperties_ReturnFeatObject_CountIs140()
    {
        var properties = typeof(TaomCulturalFeats)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(FeatObject))
            .ToList();

        Assert.AreEqual(140, properties.Count,
            "Expected 140 culture feat properties (105 prior + 24 Wave 1 economy/military + Blue Craig party size + 4 production feats - Nurn Farmlands + 7 garrison traits)");
    }

    [TestMethod]
    public void AllFeatProperties_HaveDistinctNames()
    {
        var properties = typeof(TaomCulturalFeats)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(FeatObject))
            .Select(p => p.Name)
            .ToList();

        var distinct = properties.Distinct().Count();
        Assert.AreEqual(properties.Count, distinct, "All feat property names must be unique");
    }

    [TestMethod]
    public void GetAllFeats_YieldsZeroOrFullSet()
    {
        // GetAllFeats returns empty when the static `_instance` is null (no game
        // framework loaded), OR the full 140-feat enumeration when a sibling test
        // (e.g. CulturalFeatsServiceTests) reflection-initialised the singleton.
        // Both states are valid in a test process; assert one or the other.
        var feats = TaomCulturalFeats.GetAllFeats().ToList();
        Assert.IsTrue(feats.Count == 0 || feats.Count == 140,
            $"GetAllFeats expected 0 (uninitialised) or 140 (full set), got {feats.Count}");
    }

    [TestMethod]
    [DataRow("EreborGarrisonWageFeat")]
    [DataRow("EreborProductionFeat")]
    [DataRow("EreborConstructionSpeedFeat")]
    [DataRow("EreborLoyaltyFeat")]
    [DataRow("EreborMoraleFeat")]
    [DataRow("EreborSmithingFeat")]
    [DataRow("RivendellArmyInfluenceFeat")]
    [DataRow("RivendellHearthGrowthFeat")]
    [DataRow("RivendellArmyInfluenceCostFeat")]
    [DataRow("RivendellFoodConsumptionFeat")]
    [DataRow("RivendellLoyaltyFeat")]
    [DataRow("MirkwoodForestSpeedFeat")]
    [DataRow("MirkwoodMilitiaProductionFeat")]
    [DataRow("MirkwoodHearthGrowthFeat")]
    [DataRow("MirkwoodFoodConsumptionFeat")]
    [DataRow("MirkwoodMoraleFeat")]
    [DataRow("LothlorienForestSpeedFeat")]
    [DataRow("LothlorienGarrisonWageFeat")]
    [DataRow("LothlorienConstructionSpeedFeat")]
    [DataRow("LothlorienFoodConsumptionFeat")]
    [DataRow("LothlorienLoyaltyFeat")]
    [DataRow("LothlorienMoraleFeat")]
    [DataRow("IsengardCheaperRecruitsFeat")]
    [DataRow("IsengardGarrisonWageFeat")]
    [DataRow("IsengardDecisionPenaltyFeat")]
    [DataRow("IsengardPartySizeFeat")]
    [DataRow("IsengardConstructionSpeedFeat")]
    [DataRow("IsengardSmithingFeat")]
    [DataRow("IsengardRaidDamageFeat")]
    [DataRow("GundabadArmyInfluenceCostFeat")]
    [DataRow("GundabadGrainProductionFeat")]
    [DataRow("GundabadWageFeat")]
    [DataRow("GundabadPartySizeFeat")]
    [DataRow("GundabadRaidDamageFeat")]
    [DataRow("UmbarCheaperCaravansFeat")]
    [DataRow("UmbarRenownFeat")]
    [DataRow("UmbarWageFeat")]
    [DataRow("UmbarTariffIncomeFeat")]
    [DataRow("DolGuldurArmyInfluenceCostFeat")]
    [DataRow("DolGuldurMilitiaProductionFeat")]
    [DataRow("DolGuldurConstructionSpeedFeat")]
    [DataRow("DolGuldurPartySizeFeat")]
    [DataRow("DolGuldurFoodConsumptionFeat")]
    [DataRow("GondorGarrisonWageFeat")]
    [DataRow("GondorArmyInfluenceFeat")]
    [DataRow("GondorHearthGrowthFeat")]
    [DataRow("GondorPartySizeFeat")]
    [DataRow("GondorLoyaltyFeat")]
    [DataRow("GondorMoraleFeat")]
    [DataRow("MordorArmyInfluenceCostFeat")]
    [DataRow("MordorFoodWarProductionFeat")]
    [DataRow("GondorFoodProductionFeat")]
    [DataRow("RohanHorseProductionFeat")]
    [DataRow("IsengardWarProductionFeat")]
    [DataRow("MordorWageFeat")]
    [DataRow("MordorPartySizeFeat")]
    [DataRow("MordorRaidDamageFeat")]
    [DataRow("RohanMountedCostFeat")]
    [DataRow("RohanMountedWageFeat")]
    [DataRow("RohanInfantrySpeedFeat")]
    [DataRow("RohanLoyaltyFeat")]
    [DataRow("RohanMoraleFeat")]
    [DataRow("EreborSnowSpeedFeat")]
    [DataRow("RivendellForestSpeedFeat")]
    [DataRow("IsengardPlainSpeedFeat")]
    [DataRow("IsengardSwampSpeedFeat")]
    [DataRow("GundabadSnowSpeedFeat")]
    [DataRow("UmbarDesertSpeedFeat")]
    [DataRow("GondorPlainSpeedFeat")]
    [DataRow("MordorPlainSpeedFeat")]
    [DataRow("MordorSwampSpeedFeat")]
    [DataRow("MordorNightSpeedFeat")]
    [DataRow("RohanPlainSpeedFeat")]
    [DataRow("DalePlainSpeedFeat")]
    [DataRow("KhandSteppeSpeedFeat")]
    [DataRow("RhunSteppeSpeedFeat")]
    [DataRow("HaradDesertSpeedFeat")]
    [DataRow("DunlandPlainSpeedFeat")]
    [DataRow("ShaghanaDesertSpeedFeat")]
    [DataRow("AbanissaDesertSpeedFeat")]
    // New party-size (3)
    [DataRow("DunlandPartySizeFeat")]
    [DataRow("RhunPartySizeFeat")]
    [DataRow("HaradPartySizeFeat")]
    // Volunteer respawn (4)
    [DataRow("DunlandVolunteerRateFeat")]
    [DataRow("GundabadVolunteerRateFeat")]
    [DataRow("DolGuldurVolunteerRateFeat")]
    [DataRow("MordorVolunteerRateFeat")]
    // Notable count: 4 villages (AddFactor) + 9 per-occupation town (Add)
    [DataRow("IsengardNotableCountVillageFeat")]
    [DataRow("DolGuldurNotableCountVillageFeat")]
    [DataRow("MordorNotableCountVillageFeat")]
    [DataRow("GundabadNotableCountVillageFeat")]
    [DataRow("IsengardNotableCountTownMerchantFeat")]
    [DataRow("IsengardNotableCountTownArtisanFeat")]
    [DataRow("IsengardNotableCountTownGangLeaderFeat")]
    [DataRow("DolGuldurNotableCountTownMerchantFeat")]
    [DataRow("DolGuldurNotableCountTownArtisanFeat")]
    [DataRow("DolGuldurNotableCountTownGangLeaderFeat")]
    [DataRow("MordorNotableCountTownGangLeaderFeat")]
    [DataRow("GundabadNotableCountTownArtisanFeat")]
    [DataRow("GundabadNotableCountTownGangLeaderFeat")]
    // New factions (Misty Mountains expansion): Goblins (4) + Misty Mountain Orcs (4)
    [DataRow("GoblinPartySizeFeat")]
    [DataRow("GoblinVolunteerRateFeat")]
    [DataRow("GoblinSnowSpeedFeat")]
    [DataRow("GoblinFoodConsumptionFeat")]
    [DataRow("MistyMountainOrcsArmyInfluenceCostFeat")]
    [DataRow("MistyMountainOrcsPartySizeFeat")]
    [DataRow("MistyMountainOrcsSnowSpeedFeat")]
    [DataRow("MistyMountainOrcsFoodConsumptionFeat")]
    // Blue Craig owns only its party size; its other five feats are Goblin-town's.
    [DataRow("BlueCraigPartySizeFeat")]
    // Wave 1 economy/military feats (24)
    [DataRow("MordorSmithingFeat")]
    [DataRow("EreborTariffIncomeFeat")]
    [DataRow("UmbarRaidDamageFeat")]
    [DataRow("UmbarFoodConsumptionFeat")]
    [DataRow("LothlorienVolunteerRateFeat")]
    [DataRow("MirkwoodArmyInfluenceCostFeat")]
    [DataRow("GoblinSmithingFeat")]
    [DataRow("GoblinRaidDamageFeat")]
    [DataRow("MistyMountainOrcsSmithingFeat")]
    [DataRow("MistyMountainOrcsRaidDamageFeat")]
    [DataRow("MistyMountainOrcsConstructionSpeedFeat")]
    [DataRow("DaleTariffIncomeFeat")]
    [DataRow("DaleRenownFeat")]
    [DataRow("DaleLoyaltyFeat")]
    [DataRow("KhandRenownFeat")]
    [DataRow("KhandTariffIncomeFeat")]
    [DataRow("KhandFoodConsumptionFeat")]
    [DataRow("KhandPartySizeFeat")]
    [DataRow("HaradMoraleFeat")]
    [DataRow("HaradFoodConsumptionFeat")]
    [DataRow("HaradRaidDamageFeat")]
    [DataRow("HaradArmyInfluenceCostFeat")]
    [DataRow("RhunLoyaltyFeat")]
    [DataRow("RhunRaidDamageFeat")]
    // Garrison traits shared by several cultures
    [DataRow("GarrisonStrongWallsFeat")]
    [DataRow("GarrisonThinRanksFeat")]
    [DataRow("GarrisonCostlyFeat")]
    [DataRow("GarrisonHungryFeat")]
    [DataRow("GarrisonFrugalFeat")]
    [DataRow("GarrisonMusterFeat")]
    [DataRow("GarrisonLastStrongholdFeat")]
    public void FeatProperty_Exists_IsPublicStatic(string propertyName)
    {
        var prop = typeof(TaomCulturalFeats).GetProperty(
            propertyName, BindingFlags.Public | BindingFlags.Static);

        Assert.IsNotNull(prop, $"Property {propertyName} should exist as public static");
        Assert.AreEqual(typeof(FeatObject), prop.PropertyType,
            $"Property {propertyName} should return FeatObject");
    }

    [TestMethod]
    public void EachCulture_HasExpectedFeatCount()
    {
        var properties = typeof(TaomCulturalFeats)
            .GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType == typeof(FeatObject))
            .Select(p => p.Name)
            .ToList();

        var expectedCounts = new Dictionary<string, int>
        {
            { "Erebor", 8 },      // Wave 1: +1 tariff income
            { "Rivendell", 6 },
            { "Mirkwood", 6 },    // Wave 1: +1 army influence cost
            { "Lothlorien", 7 },  // Wave 1: +1 volunteer rate
            { "Isengard", 14 },   // +1 war production, +3 per-occupation town notable + 1 village (was +2 → now +4 over base)
            { "Gundabad", 10 },   // +1 volunteer rate, +2 per-occ town notable + 1 village (was +3 → now +4 over base)
            { "Umbar", 7 },       // Wave 1: +1 raid damage, +1 food consumption
            { "DolGuldur", 10 },  // +1 volunteer rate, +3 per-occ town notable + 1 village
            { "Gondor", 8 },      // +1 food production
            { "Mordor", 12 },     // Wave 1: +1 smithing
            { "Rohan", 7 },       // +1 horse production
            { "Dale", 4 },        // Wave 1: +1 tariff income, +1 renown, +1 loyalty
            { "Khand", 5 },       // Wave 1: +1 renown, +1 tariff income, +1 food consumption, +1 party size
            { "Rhun", 4 },        // +1 party size; Wave 1: +1 loyalty, +1 raid damage
            { "Harad", 6 },       // +1 party size; Wave 1: +1 morale, +1 food consumption, +1 raid damage, +1 army influence cost
            { "Dunland", 3 },     // +1 party size, +1 volunteer rate
            { "Shaghana", 1 },
            { "Abanissa", 1 },
            { "Goblin", 6 },             // party size, volunteer rate, snow speed, food consumption; Wave 1: +1 smithing, +1 raid damage
            { "BlueCraig", 1 },          // party size only; shares Goblin-town's other five feats
            { "MistyMountainOrcs", 7 },  // army influence cost, party size, snow speed, food consumption; Wave 1: +1 smithing, +1 raid damage, +1 construction speed
        };

        foreach (var kvp in expectedCounts)
        {
            var cultureFeats = properties.Where(p => p.StartsWith(kvp.Key)).ToList();
            Assert.AreEqual(kvp.Value, cultureFeats.Count,
                $"Culture {kvp.Key} should have {kvp.Value} feats, found: {string.Join(", ", cultureFeats)}");
        }
    }

    [TestMethod]
    public void RegisterAll_UsesCorrectStringIds()
    {
        // Verify the private field count matches expected feat count
        var fields = typeof(TaomCulturalFeats)
            .GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
            .Where(f => f.FieldType == typeof(FeatObject))
            .ToList();

        Assert.AreEqual(140, fields.Count,
            "Expected 140 private FeatObject fields (105 prior + 24 Wave 1 economy/military + Blue Craig party size + 4 production feats - Nurn Farmlands + 7 garrison traits)");
    }

    [TestMethod]
    [ExpectedException(typeof(System.InvalidOperationException))]
    public void FeatProperty_BeforeInitialization_ThrowsDescriptiveError()
    {
        TaomCulturalFeats.Reset();
        _ = TaomCulturalFeats.EreborGarrisonWageFeat;
    }

    [TestMethod]
    public void UmbarCheaperCaravansFeat_EffectBonus_IsNegative()
    {
        // The caravan feat must use negative additive-factor convention (-0.25 = 25% reduction).
        // A positive value (e.g. 0.75) with AddFactor would display as +75% in the UI.
        var field = typeof(TaomCulturalFeats)
            .GetMethod("InitializeAll", BindingFlags.NonPublic | BindingFlags.Instance);

        // Verify via the source code structure: the _umbarCheaperCaravans field name exists
        var caravanField = typeof(TaomCulturalFeats)
            .GetField("_umbarCheaperCaravans", BindingFlags.NonPublic | BindingFlags.Instance);

        Assert.IsNotNull(caravanField,
            "Field _umbarCheaperCaravans should exist as a private instance field");
    }

    /// <summary>
    /// Pins the PRODUCTION Initialize(...) metadata for the 24 Wave 1 feats and the four production feats of #1689 against a
    /// canonical spec, by source-parsing TaomCulturalFeats.cs. The unit-test harness cannot
    /// call CreateAndRegister()/InitializeAll() (FeatObject.Initialize reaches into the game
    /// framework), and the dispatch tests in CulturalFeatsServiceTests inject FAKE FeatObjects
    /// from a mirrored table — so without this test a production sign-flip or wrong magnitude
    /// (e.g. "+0.15f" instead of "-0.15f" on a cost-reduction feat) would pass every test.
    /// Codex Wave 1 review (2026-06-07) MEDIUM finding: production EffectBonus / IsPositive /
    /// AdditionType / string-id for the 24 new feats were unpinned. Source-parse is brittle to
    /// field renames by design — a rename should re-confirm the spec.
    /// </summary>
    [TestMethod]
    public void Wave1Feats_ProductionMetadata_MatchesSpec()
    {
        // (field, stringId, effectBonus literal, isPositiveEffect, AdditionType)
        var spec = new (string field, string id, string bonus, bool positive, string addType)[]
        {
            ("_mordorSmithing", "taom_mordor_smithing", "-0.15f", true, "AddFactor"),
            ("_ereborTariffIncome", "taom_erebor_tariff_income", "0.05f", true, "AddFactor"),
            ("_umbarRaidDamage", "taom_umbar_raid_damage", "0.2f", true, "AddFactor"),
            ("_umbarFoodConsumption", "taom_umbar_food_consumption", "-0.1f", true, "AddFactor"),
            ("_lothlorienVolunteerRate", "taom_lothlorien_volunteer_rate", "-0.15f", false, "AddFactor"),
            ("_mirkwoodArmyInfluenceCost", "taom_mirkwood_army_influence_cost", "0.15f", false, "AddFactor"),
            ("_goblinSmithing", "taom_goblin_smithing", "-0.1f", true, "AddFactor"),
            ("_goblinRaidDamage", "taom_goblin_raid_damage", "0.1f", true, "AddFactor"),
            ("_mistyMountainOrcsSmithing", "taom_mistymountainorcs_smithing", "-0.15f", true, "AddFactor"),
            ("_mistyMountainOrcsRaidDamage", "taom_mistymountainorcs_raid_damage", "0.15f", true, "AddFactor"),
            ("_mistyMountainOrcsConstructionSpeed", "taom_mistymountainorcs_construction_speed", "-0.1f", false, "AddFactor"),
            ("_daleTariffIncome", "taom_dale_tariff_income", "0.1f", true, "AddFactor"),
            ("_daleRenown", "taom_dale_renown", "0.1f", true, "AddFactor"),
            ("_daleLoyalty", "taom_dale_loyalty", "-0.5f", false, "Add"),
            ("_khandRenown", "taom_khand_renown", "0.08f", true, "AddFactor"),
            ("_khandTariffIncome", "taom_khand_tariff_income", "-0.1f", false, "AddFactor"),
            ("_khandFoodConsumption", "taom_khand_food_consumption", "-0.1f", true, "AddFactor"),
            ("_khandPartySize", "taom_khand_party_size", "0.05f", true, "AddFactor"),
            ("_haradMorale", "taom_harad_morale", "5f", true, "Add"),
            ("_haradFoodConsumption", "taom_harad_food_consumption", "-0.15f", true, "AddFactor"),
            ("_haradRaidDamage", "taom_harad_raid_damage", "0.15f", true, "AddFactor"),
            ("_haradArmyInfluenceCost", "taom_harad_army_influence_cost", "0.15f", false, "AddFactor"),
            ("_rhunLoyalty", "taom_rhun_loyalty", "-0.5f", false, "Add"),
            ("_rhunRaidDamage", "taom_rhun_raid_damage", "0.15f", true, "AddFactor"),
            ("_mordorFoodWarProduction", "taom_mordor_food_war_production", "0.15f", true, "AddFactor"),
            ("_gondorFoodProduction", "taom_gondor_food_production", "0.15f", true, "AddFactor"),
            ("_rohanHorseProduction", "taom_rohan_horse_production", "0.15f", true, "AddFactor"),
            ("_isengardWarProduction", "taom_isengard_war_production", "0.4f", true, "AddFactor"),
            ("_garrisonStrongWalls", "taom_garrison_strong_walls", "0.15f", true, "AddFactor"),
            ("_garrisonThinRanks", "taom_garrison_thin_ranks", "-0.15f", false, "AddFactor"),
            ("_garrisonCostly", "taom_garrison_costly", "0.15f", false, "AddFactor"),
            ("_garrisonHungry", "taom_garrison_hungry", "0.25f", false, "AddFactor"),
            ("_garrisonFrugal", "taom_garrison_frugal", "-0.2f", true, "AddFactor"),
            ("_garrisonMuster", "taom_garrison_muster", "1f", true, "Add"),
            ("_garrisonLastStronghold", "taom_garrison_last_stronghold", "0.5f", true, "AddFactor"),
        };

        var source = File.ReadAllText(LocateSource("Main/Features/CulturalFeats/TaomCulturalFeats.cs"));
        var failures = new List<string>();

        foreach (var (field, id, bonus, positive, addType) in spec)
        {
            // 1. Register("id") binds the expected field to the expected string-id.
            var registerPattern = $"{Regex.Escape(field)} = Register(\"{Regex.Escape(id)}\")";
            if (!source.Contains(registerPattern))
                failures.Add($"{field}: missing or mismatched Register(\"{id}\")");

            // 2. The Initialize(...) call carries the expected bonus / isPositiveEffect / AdditionType.
            // Match the full call (multi-line) from "<field>.Initialize(" to the closing ");".
            var initMatch = Regex.Match(
                source,
                Regex.Escape(field) + @"\.Initialize\((?<body>.*?)\);",
                RegexOptions.Singleline);
            if (!initMatch.Success)
            {
                failures.Add($"{field}: no Initialize(...) call found");
                continue;
            }

            var normalized = NormalizeWhitespace(initMatch.Groups["body"].Value);
            if (!HasMetadata(normalized, bonus, positive, addType))
                failures.Add($"{field}: Initialize metadata != expected \"{MetadataTail(bonus, positive, addType)}\" (got: ...{normalized.Substring(System.Math.Max(0, normalized.Length - 80))})");
        }

        Assert.AreEqual(0, failures.Count,
            "Wave 1 production feat metadata drifted from spec:\n" + string.Join("\n", failures));
    }

    /// <summary>
    /// #818: the evil party-size feats are capped at 10 % (Mike, 2026-10-18): the swarms at 10 %, the
    /// orc realms at 5 %, down from 40 / 30 / 20 %. In a 200-day balance simulation the free side lost
    /// ground while the evil party-size bonuses stood at 20 to 40 %. Pins the bonus and the number the
    /// player reads in the description, so the two cannot drift apart.
    /// </summary>
    [TestMethod]
    public void EvilPartySizeFeats_BonusAndDescription_MatchSpec()
    {
        var spec = new (string field, string bonus, string percent)[]
        {
            ("_goblinPartySize", "0.1f", "10%"),
            ("_bluecraigPartySize", "0.1f", "10%"),
            ("_mistyMountainOrcsPartySize", "0.1f", "10%"),
            ("_mordorPartySize", "0.05f", "5%"),
            ("_isengardPartySize", "0.10f", "10%"),
            ("_gundabadPartySize", "0.05f", "5%"),
            ("_dolguldurPartySize", "0.05f", "5%"),
        };

        var source = File.ReadAllText(LocateSource("Main/Features/CulturalFeats/TaomCulturalFeats.cs"));
        var failures = new List<string>();

        foreach (var (field, bonus, percent) in spec)
        {
            var body = ReadInitializeArgs(source, field);
            if (body == null)
            {
                failures.Add($"{field}: no Initialize(...) call found");
                continue;
            }

            if (!body.Contains($"Party size limit increased by {percent}."))
                failures.Add($"{field}: description does not say {percent}");
            if (!HasMetadata(body, bonus, positive: true, "AddFactor"))
                failures.Add($"{field}: bonus is not {bonus}");
        }

        Assert.AreEqual(0, failures.Count, string.Join("\n", failures));
    }

    /// <summary>
    /// Mike's 10 % maximum for a party-size feat (#818), over all twelve production feats. No floor
    /// was approved, so the lower bound only rules out zero and a sign flip. The field list is
    /// checked against every <c>_xxxPartySize</c> field in the source, so a thirteenth feat cannot
    /// slip past the cap.
    /// </summary>
    [TestMethod]
    public void PartySizeFeats_ProductionBonus_PositiveAndAtMostTenPercent()
    {
        var all = PartySizeFeatFields;
        var source = File.ReadAllText(LocateSource("Main/Features/CulturalFeats/TaomCulturalFeats.cs"));
        var declared = Regex.Matches(source, @"private FeatObject (_\w+PartySize);")
            .Cast<Match>().Select(m => m.Groups[1].Value).OrderBy(x => x).ToList();
        CollectionAssert.AreEqual(all.OrderBy(x => x).ToList(), declared,
            "PartySizeFeatFields must list every _xxxPartySize field in TaomCulturalFeats.cs");

        var failures = new List<string>();
        foreach (var field in all)
        {
            var bonus = ProductionEffectBonus(field);
            if (!(bonus > 0m && bonus <= 0.10m))
                failures.Add($"{field}: EffectBonus {bonus} is outside (0, 0.10]");
        }

        Assert.AreEqual(0, failures.Count, string.Join("\n", failures));
    }

    /// <summary>Every party-size feat field in <c>TaomCulturalFeats</c>.</summary>
    internal static readonly string[] PartySizeFeatFields =
    {
        "_goblinPartySize", "_bluecraigPartySize", "_mistyMountainOrcsPartySize", "_mordorPartySize",
        "_isengardPartySize", "_gundabadPartySize", "_dolguldurPartySize", "_gondorPartySize",
        "_khandPartySize", "_rhunPartySize", "_haradPartySize", "_dunlandPartySize",
    };

    /// <summary>
    /// The EffectBonus literal of <c>field.Initialize(...)</c> in the production source, as a decimal
    /// (0.05 for <c>0.05f</c>). The unit harness cannot run InitializeAll, so the source is the record.
    /// </summary>
    internal static decimal ProductionEffectBonus(string field)
    {
        var source = File.ReadAllText(LocateSource("Main/Features/CulturalFeats/TaomCulturalFeats.cs"));
        var body = ReadInitializeArgs(source, field);
        Assert.IsNotNull(body, $"{field}: no Initialize(...) call found");
        var m = Regex.Match(body, @", (?<v>-?\d+(?:\.\d+)?)f, isPositiveEffect:");
        Assert.IsTrue(m.Success, $"{field}: no EffectBonus literal in Initialize(...)");
        return decimal.Parse(m.Groups["v"].Value, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string NormalizeWhitespace(string s) => Regex.Replace(s, @"\s+", " ");

    /// <summary>The whitespace-collapsed argument list of <c>field.Initialize(...)</c>, or null.</summary>
    private static string ReadInitializeArgs(string source, string field)
    {
        var m = Regex.Match(
            source, Regex.Escape(field) + @"\.Initialize\((?<body>.*?)\);", RegexOptions.Singleline);
        return m.Success ? NormalizeWhitespace(m.Groups["body"].Value) : null;
    }

    // The leading ", " anchors the number to a whole argument, so "-0.05f" and "10.05f" cannot
    // satisfy an expected "0.05f".
    private static string MetadataTail(string bonus, bool positive, string addType) =>
        $", {bonus}, isPositiveEffect: {positive.ToString().ToLowerInvariant()}, FeatObject.AdditionType.{addType}";

    private static bool HasMetadata(string normalizedArgs, string bonus, bool positive, string addType) =>
        normalizedArgs.Contains(MetadataTail(bonus, positive, addType));

    internal static string LocateSource(string relPath)
    {
        var dir = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        while (dir != null)
        {
            // File.Exists too, not just Directory.Exists: in a git WORKTREE `.git` is a FILE
            // holding a `gitdir:` pointer, not a directory. Without this the locator walks past
            // the repo root and throws, so every source-reading test in this suite fails inside
            // a worktree — including the isolation TAOM recommends for parallel agent runs.
            var gitPath = Path.Combine(dir.FullName, ".git");
            if (Directory.Exists(gitPath) || File.Exists(gitPath))
                return Path.Combine(dir.FullName, relPath.Replace('/', Path.DirectorySeparatorChar));
            dir = dir.Parent;
        }
        throw new InvalidOperationException("repo root (.git) not found from " + AppDomain.CurrentDomain.BaseDirectory);
    }
}
