using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The two shipped files through the real resolver, with literals read from them: what a culture's row, a weight row and a
// function row come to for real troop ids. A number in the data that changes on purpose changes its literal here.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedTroopRolesResolveTests
{
    private const float Delta = 0.0001f;

    private static TroopRolesConfigProvider Provider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static TroopRoleResolver Shipped() => new TroopRoleResolver(Provider(), RaceManager(("cave_troll", 11), ("hill_troll", 12)));

    private static TroopRolesConfig ShippedConfig() => Provider().GetConfig();

    [TestMethod]
    public void GundabadGrunt_ShockInGundabad_ChargeIsScaledByTheLegendaryTier()
    {
        var profile = Shipped().Resolve("gundabad_grunt", "gundabad", HumanRaceId);
        var charge = profile.Traits.Charge!;

        Assert.AreEqual(TroopRoleTier.Legendary, profile.FunctionTier);
        Assert.AreEqual(25f * 1.5f, charge.DamagePercent, Delta, "Gundabad names shock legendary since 2026-12-03 (rare, 1.3, before: 32.5)");
        Assert.AreEqual(37.5f, charge.DamagePercent, Delta);
        Assert.AreEqual(0.15f * 1.5f, charge.KnockdownChance, Delta);
        Assert.AreEqual(0.225f, charge.KnockdownChance, Delta);
        Assert.AreEqual(2f, charge.MinSpeed, Delta, "speeds are never scaled");
        Assert.AreEqual(4.5f, charge.FullSpeed, Delta);
    }

    [TestMethod]
    public void GundabadSnowRecruit_IsAShockTroopOfTheSameCulture_AndGetsTheSameFactor()
    {
        var profile = Shipped().Resolve("gundabad_snow_recruit", "gundabad", HumanRaceId);

        Assert.AreEqual(TAOM.Features.TroopRoles.Domain.TroopRoleFunction.Shock, profile.Function);
        Assert.AreEqual(37.5f, profile.Traits.Charge!.DamagePercent, Delta);
        Assert.AreEqual(0.225f, profile.Traits.Charge.KnockdownChance, Delta);
    }

    [TestMethod]
    public void GundabadBolgsIronfang_RareEliteShieldbearer_HasTheScaledRallyAuraAndWard()
    {
        var profile = Shipped().Resolve("gundabad_bolgs_ironfang", "gundabad", HumanRaceId);

        Assert.AreEqual(TAOM.Features.TroopRoles.Domain.TroopRoleFunction.Shieldbearer, profile.Function);
        Assert.AreEqual(0.65f, profile.Traits.MissileWardChance, Delta, "the shieldbearer row's 0.4 and the elite variant's 0.1 times the rare 1.3; the medium weight row adds nothing");
        Assert.IsNotNull(profile.Traits.Rally);
        Assert.AreEqual(8f, profile.Traits.Rally!.Radius, Delta, "a radius is never scaled");
        Assert.AreEqual(1.95f, profile.Traits.Rally.MoralePerSecond, Delta);
        Assert.AreEqual(70f, profile.Traits.Rally.Ceiling, Delta);
    }

    [TestMethod]
    public void GundabadLurker_HeavyBowman_TakesTheHeavyWeightRowsWardAtTheRareTier()
    {
        var profile = Shipped().Resolve("gundabad_lurker", "gundabad", HumanRaceId);

        Assert.AreEqual(0.13f, profile.Traits.MissileWardChance, Delta, "the heavy weight row's 0.1 times the rare 1.3; the bowman row has no ward");
        Assert.AreEqual(TroopRoleTier.Rare, profile.WeightTier);
        Assert.AreEqual(TroopRoleTier.None, profile.FunctionTier, "Gundabad's bowmen are no specialty");
    }

    [TestMethod]
    public void GundabadWolfRider_RareBeastRider_ChargeRisesFromTheOldFactor()
    {
        var profile = Shipped().Resolve("gundabad_dire_wolf_rider", "gundabad", HumanRaceId);

        Assert.AreEqual(TAOM.Features.TroopRoles.Domain.TroopRoleFunction.BeastRider, profile.Function, "the dire wolf gives the function");
        Assert.AreEqual(39f, profile.Traits.Charge!.DamagePercent, Delta, "30 times the rare 1.3; the old shock_cavalry factor was 1.2");
    }

    [DataTestMethod]
    [DataRow("gundabad_scout")]
    [DataRow("gundabad_raiders_boss")]
    [DataRow("gundabad_despoiler_of_the_vale")]
    [DataRow("gundabad_scout_merc")]
    public void AGundabadWargArcher_IsABeastRider_AndKeepsTheHorseArchersReload(string id)
    {
        var profile = Shipped().Resolve(id, "gundabad", HumanRaceId);

        Assert.AreEqual(TAOM.Features.TroopRoles.Domain.TroopRoleFunction.BeastRider, profile.Function, id);
        Assert.AreEqual(10f, profile.Traits.Marksman!.ReloadPercent, Delta, id + ": the trait override gives back the 10 the horse archer row gave, unscaled");
    }

    [DataTestMethod]
    [DataRow("urukhai_pikeman")]
    [DataRow("urukhai_veteranpikeman")]
    public void Resolve_IsengardPikeman_LegendaryPikeScalesTheSetSpear(string id)
    {
        var profile = Shipped().Resolve(id, "isengard", HumanRaceId);

        Assert.AreEqual(TAOM.Features.TroopRoles.Domain.TroopRoleFunction.Pike, profile.Function, id);
        Assert.AreEqual(TroopRoleTier.Legendary, profile.FunctionTier, id);
        Assert.AreEqual(75f, profile.Traits.SetSpear!.MountedPercent, Delta, id + ": the pike row's 50 times the legendary 1.5");
        Assert.AreEqual(0.675f, profile.Traits.SetSpear.RearChance, Delta, id + ": the pike row's 0.45 times the legendary 1.5");
    }

    [TestMethod]
    public void Resolve_RohanRareHorseArcherOfMediumWeight_ScalesTheStaminaBonusByTheTier()
    {
        var profile = Shipped().Resolve("rohan_wold_horse_archer", "vlandia", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Rare, profile.FunctionTier);
        Assert.AreEqual(1.195f, profile.Traits.Stamina!.Pool, Delta, "the horse archer row's 1.15 as 1 + 0.15 x 1.3; the medium row's pool is 1");
        Assert.AreEqual(1.1865f, profile.Traits.Stamina.Regen, Delta, "1 + 0.10 x 1.3, times the medium row's 1.05");
    }

    [TestMethod]
    public void Resolve_MediumTroop_UnscaledWhereTheCultureNamesNoMediumTier_AndUncommonWhereItDoes()
    {
        var plain = Shipped().Resolve("anduinvale_axe_lord", "vlandia", HumanRaceId);
        var uncommon = Shipped().Resolve("anduinvale_axe_lord", "anduinvale", HumanRaceId);

        Assert.AreEqual(10f, plain.Traits.ShockResist!.KnockdownPercent, Delta, "Vlandia names no weight tier: the medium row, unscaled");
        Assert.AreEqual(8f, plain.Traits.ShockResist.StaggerPercent, Delta, "the medium row, unscaled");
        Assert.AreEqual(11.5f, uncommon.Traits.ShockResist!.KnockdownPercent, Delta, "Anduin Vale names medium uncommon: the medium row's 10 times 1.15");
        Assert.AreEqual(9.2f, uncommon.Traits.ShockResist.StaggerPercent, Delta, "the medium row's 8 times 1.15");
    }

    [TestMethod]
    public void RohanLancer_LegendaryShockCavalry_ChargeIsFortyFivePercent()
    {
        var profile = Shipped().Resolve("rohan_eastemnet_lance_rider", "vlandia", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Legendary, profile.FunctionTier);
        Assert.AreEqual(45f, profile.Traits.Charge!.DamagePercent, Delta, "30 times the legendary 1.5; the old factor of 1.2 is gone");
        Assert.AreEqual(5f, profile.Traits.Charge.MinSpeed, Delta, "speeds are never scaled");
    }

    [TestMethod]
    public void EreborRoyalWarden_UniqueEliteShieldbearerOfARareCulture_WardIsHeldToTheCap_AndRallyIsOnePointSevenFiveTimes()
    {
        var profile = Shipped().Resolve("erebor_noble_royal_warden", "erebor", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Unique, profile.FunctionTier, "a unique troop since 2026-12-03 (#1716); Erebor's rare was his tier before");
        Assert.AreEqual(TroopRoleTier.Uncommon, profile.WeightTier, "he is medium, and Erebor names medium uncommon (the medium row has no ward); the weight keeps the culture's tier");
        Assert.AreEqual(0.75f, profile.Traits.MissileWardChance, Delta, "(0.4 + 0.1) x the unique 1.75 is 0.875, held to the cap of 0.75 (0.65 at the rare 1.3)");
        Assert.AreEqual(2.625f, profile.Traits.Rally!.MoralePerSecond, Delta, "the elite variant's 1.5 times 1.75 (1.95 at 1.3)");
    }

    [TestMethod]
    public void EredLuinKingsGuard_UniqueShieldbearerAndLegendaryHeavy_WardIsHeldToTheCap()
    {
        var profile = Shipped().Resolve("eredluin_kings_guard", "eredluin", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Unique, profile.FunctionTier, "a unique troop since 2026-12-03 (#1716); Ered Luin's legendary was his tier before");
        Assert.AreEqual(TroopRoleTier.Legendary, profile.WeightTier);
        Assert.AreEqual(0.75f, profile.Traits.MissileWardChance, Delta, "the shieldbearer row and its elite variant (0.4 + 0.1) x the unique 1.75 and the heavy row's 0.1 x 1.5 add to 1.025, held to the cap of 0.75 (0.9 before)");
    }

    [TestMethod]
    public void DolGuldurShadowGuard_UniqueShieldbearerAndLegendaryHeavy_WardIsHeldToTheCap()
    {
        var profile = Shipped().Resolve("dg_khamul_shadow_guard", "dolguldur", HumanRaceId);

        Assert.AreEqual(TroopRoleFunction.Shieldbearer, profile.Function);
        Assert.AreEqual(TroopRoleWeight.Heavy, profile.Weight);
        Assert.AreEqual(TroopRoleTier.Unique, profile.FunctionTier, "a unique troop since 2026-12-03 (#1716); Dol Guldur's rare shieldbearer was his tier before");
        Assert.AreEqual(TroopRoleTier.Legendary, profile.WeightTier);
        Assert.AreEqual(0.75f, profile.Traits.MissileWardChance, Delta, "0.5 x 1.75 + 0.1 x 1.5 = 1.025 before the cap (0.65 + 0.15 = 0.80 at the rare 1.3)");
    }

    [TestMethod]
    public void EreborGateWarden_NewGuardOfSliceFive_IsARareShieldbearer()
    {
        var profile = Shipped().Resolve("erebor_noble_gate_warden", "erebor", HumanRaceId);

        Assert.AreEqual(TroopRoleFunction.Shieldbearer, profile.Function);
        Assert.AreEqual(TroopRoleTier.Rare, profile.FunctionTier);
    }

    [DataTestMethod]
    [DataRow("imladris_swordguard", "rivendell", TroopRoleTier.Legendary, 0.6f)]
    [DataRow("lindon_imladris_swordguard", "lindon", TroopRoleTier.Rare, 0.52f)]
    public void ElvenSwordguard_NewGuardOfSliceFive_IsAShieldbearerOfTheKingdomsTier(string troop, string culture, TroopRoleTier tier, float ward)
    {
        var profile = Shipped().Resolve(troop, culture, HumanRaceId);

        Assert.AreEqual(TroopRoleFunction.Shieldbearer, profile.Function);
        Assert.AreEqual(tier, profile.FunctionTier);
        Assert.AreEqual(ward, profile.Traits.MissileWardChance, Delta, "the shieldbearer row's 0.4 times the kingdom's tier (1.5 or 1.3), with no elite variant at tier 6; the medium weight row adds no ward");
    }

    [TestMethod]
    public void NumenoreanWarden_NewGuardOnTheAssassinList_KeepsTheMarkAndIsAShieldbearer()
    {
        var profile = Shipped().Resolve("mordor_num_warden", "mordor", HumanRaceId);

        Assert.IsTrue(profile.IsAssassin);
        Assert.AreEqual(TroopRoleFunction.Shieldbearer, profile.Function);
        Assert.AreEqual(TroopRoleTier.Uncommon, profile.FunctionTier, "Mordor's shieldbearer is an uncommon specialty");
    }

    [TestMethod]
    public void DolGuldurShadowInfantry_RareLineAndLegendaryHeavy_AddsBothScaledRows()
    {
        var profile = Shipped().Resolve("dg_khamul_shadow_infantry", "dolguldur", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Rare, profile.FunctionTier);
        Assert.AreEqual(TroopRoleTier.Legendary, profile.WeightTier);
        Assert.AreEqual(0.15f * 1.3f + 0.1f * 1.5f, profile.Traits.MissileWardChance, Delta, "the line row's 0.15 at the rare tier plus the heavy row's 0.1 at the legendary tier");
        Assert.AreEqual(30f, profile.Traits.ShockResist!.KnockdownPercent, Delta, "the heavy row's 20 times the legendary 1.5");
    }

    [TestMethod]
    public void DolGuldurReaver_ShockIsALegendarySpecialtyOfDolGuldur_ChargeIsScaledByTheLegendaryTier()
    {
        var profile = Shipped().Resolve("dg_orc_reaver", "dolguldur", HumanRaceId);

        Assert.AreEqual(TroopRoleTier.Legendary, profile.FunctionTier);
        Assert.AreEqual(37.5f, profile.Traits.Charge!.DamagePercent, Delta, "the shock row's 25 times the legendary 1.5 (no factor before 2026-12-03)");
    }

    [TestMethod]
    public void AnduinValeBearWarden_AManWhoIsAnExtraHeavyBeastByHand_ResolvesAsOneWithTheMark()
    {
        var profile = Shipped().Resolve("anduinvale_bear_warden", "anduinvale", HumanRaceId);
        var shockResist = profile.Traits.ShockResist!;

        Assert.AreEqual(TroopRoleFunction.Beast, profile.Function, "the override names beast with a weight: a man may be one");
        Assert.AreEqual(TroopRoleWeight.ExtraHeavy, profile.Weight);
        Assert.AreEqual(TroopRoleTier.Unique, profile.FunctionTier, "Anduin Vale names beast unique since 2026-12-03 (legendary before)");
        Assert.IsTrue(profile.IsAssassin);
        Assert.AreEqual(100f, shockResist.KnockdownPercent, Delta, "the extra heavy row: a charge never knocks him down");
        Assert.AreEqual(30f, shockResist.StaggerPercent, Delta, "the extra heavy row, unscaled");
        Assert.AreEqual(87.5f, shockResist.KnockbackPercent, Delta, "the beast row's 50 times the unique 1.75 (75 at the legendary 1.5)");
        Assert.AreEqual(75f, shockResist.FearPercent, Delta, "the beast row's 50 times the unique 1.75, held to the troop fear cap of 75");
        Assert.IsNull(profile.Traits.Charge, "a beast has no charge row: he does not trample");
        Assert.AreEqual(15f, profile.Traits.Might!.MeleePercent, Delta, "the mark at one: Anduin Vale names no assassin");
    }

    [TestMethod]
    public void FeralOrcs_HaveNoSpecialty()
    {
        Assert.IsTrue(Shipped().SpecialtiesOf("feral_orcs").IsEmpty, "the maintainer's Orcs are the Misty Mountain Orcs, not the feral orc bands");
    }

    [TestMethod]
    public void Khand_KeepsItsOldShockCavalryFactor_AndHasNoSpecialty()
    {
        var resolver = Shipped();

        var profile = resolver.Resolve("rohan_eastemnet_lance_rider", "battania", HumanRaceId);

        Assert.AreEqual(33f, profile.Traits.Charge!.DamagePercent, Delta, "30 times battania's own 1.1");
        Assert.AreEqual(TroopRoleTier.None, profile.FunctionTier);
        Assert.IsTrue(resolver.SpecialtiesOf("battania").IsEmpty, "Khand has no troop of its own, so no specialty would reach one");
    }

    [DataTestMethod]
    [DataRow("dunland_raiders", "empire")]
    [DataRow("rhun_raiders", "khuzait")]
    [DataRow("harad_raiders", "aserai")]
    [DataRow("gundabad_raiders", "gundabad")]
    [DataRow("umbar_corsairs", "umbar")]
    [DataRow("gondor_soldiers", "gondor")]
    [DataRow("erebor_warriors", "erebor")]
    [DataRow("mirkwood_stalkers", "mirkwood")]
    public void ABanditPairCulture_ResolvesWithTheSameSpecialtiesAsItsParent(string pair, string parent)
    {
        var resolver = Shipped();

        Assert.AreEqual(Describe(resolver.SpecialtiesOf(parent)), Describe(resolver.SpecialtiesOf(pair)));
        Assert.AreEqual(resolver.Resolve("erebor_noble_gate_warden", parent, HumanRaceId).Traits.MissileWardChance,
            resolver.Resolve("erebor_noble_gate_warden", pair, HumanRaceId).Traits.MissileWardChance, Delta);
    }

    [DataTestMethod]
    [DataRow("gundabad", "line:R shock:L berserker:L beast:R beast_rider:R shieldbearer:R medium:U heavy:R assassin:R")]
    [DataRow("gundabad_raiders", "line:R shock:L berserker:L beast:R beast_rider:R shieldbearer:R medium:U heavy:R assassin:R")]
    [DataRow("goblin", "line:L shock:R bowman:R beast_rider:U light:R")]
    [DataRow("mordor", "line:U shock:R spear:R bowman:R crossbowman:U beast:X beast_rider:R shieldbearer:U heavy:L assassin:X")]
    [DataRow("dolguldur", "line:R shock:L bowman:R beast_rider:R shieldbearer:R medium:U heavy:L assassin:L")]
    [DataRow("isengard", "line:U shock:R spear:R berserker:L crossbowman:R beast_rider:R pike:L light:U medium:U heavy:L assassin:U")]
    [DataRow("rivendell", "line:L shock:R bowman:R melee_cavalry:R shock_cavalry:R horse_archer:R outrider:R shieldbearer:L heavy:L")]
    [DataRow("lindon", "line:R shock:R spear:R shieldbearer:R medium:R heavy:L")]
    [DataRow("lothlorien", "line:R shock:R spear:R bowman:R shock_cavalry:U horse_archer:R hybrid_archer:L longbowman:R light:U medium:R heavy:L")]
    [DataRow("mirkwood", "line:U shock:U spear:U bowman:L shieldbearer:R longbowman:L medium:L heavy:U assassin:R")]
    [DataRow("mirkwood_stalkers", "line:U shock:U spear:U bowman:L shieldbearer:R longbowman:L medium:L heavy:U assassin:R")]
    [DataRow("erebor", "line:R shock:U spear:R crossbowman:R beast_rider:R shieldbearer:R charioteer:R medium:U heavy:L assassin:U")]
    [DataRow("eredluin", "line:R shock:U spear:R shieldbearer:L hybrid_archer:U heavy:L")]
    [DataRow("erebor_warriors", "line:R shock:U spear:R crossbowman:R beast_rider:R shieldbearer:R charioteer:R medium:U heavy:L assassin:U")]
    [DataRow("gondor", "shock:R spear:U crossbowman:U melee_cavalry:R shock_cavalry:L outrider:U shieldbearer:U hybrid_archer:L longbowman:R medium:U heavy:R assassin:L")]
    [DataRow("arthedain", "shock:U spear:U bowman:R shock_cavalry:U hybrid_archer:L medium:U heavy:R")]
    [DataRow("cardolan", "shock:R melee_cavalry:R pike:U medium:U heavy:U")]
    [DataRow("umbar", "line:R shock:L bowman:U crossbowman:U heavy:U")]
    [DataRow("vlandia", "spear:U melee_cavalry:L shock_cavalry:L horse_archer:R outrider:R")]
    [DataRow("sturgia", "shock:U spear:L bowman:R crossbowman:R melee_cavalry:R shock_cavalry:R outrider:U pike:L shieldbearer:U longbowman:L light:U medium:U")]
    [DataRow("dorwinion", "shock_cavalry:U")]
    [DataRow("anduinvale", "shock:R beast:X light:U medium:U heavy:R")]
    [DataRow("angaladh", "line:U shock:R spear:U bowman:R shieldbearer:R light:R medium:U")]
    [DataRow("khuzait", "line:U spear:U melee_cavalry:R shock_cavalry:L horse_archer:R outrider:U pike:U shieldbearer:U charioteer:L medium:U heavy:R")]
    [DataRow("aserai", "line:U shock:U bowman:L shock_cavalry:R beast_rider:L light:U medium:R assassin:L")]
    [DataRow("shaghana", "shock:U bowman:R shock_cavalry:U heavy:U")]
    [DataRow("empire", "shock:R berserker:R light:L medium:U heavy:U")]
    [DataRow("dunland_raiders", "shock:R berserker:R light:L medium:U heavy:U")]
    [DataRow("gondor_soldiers", "shock:R spear:U crossbowman:U melee_cavalry:R shock_cavalry:L outrider:U shieldbearer:U hybrid_archer:L longbowman:R medium:U heavy:R assassin:L")]
    [DataRow("harad_raiders", "line:U shock:U bowman:L shock_cavalry:R beast_rider:L light:U medium:R assassin:L")]
    [DataRow("rhun_raiders", "line:U spear:U melee_cavalry:R shock_cavalry:L horse_archer:R outrider:U pike:U shieldbearer:U charioteer:L medium:U heavy:R")]
    [DataRow("umbar_corsairs", "line:R shock:L bowman:U crossbowman:U heavy:U")]
    public void ShippedSpecialties_AreTheDesignsTable(string culture, string expected)
    {
        Assert.AreEqual(expected, Describe(Shipped().SpecialtiesOf(culture)), culture);
    }

    [TestMethod]
    public void ShippedSpecialties_NoOtherCultureHasOne()
    {
        var withSpecialties = new System.Collections.Generic.SortedSet<string>(System.StringComparer.Ordinal);
        var resolver = Shipped();
        foreach (var culture in ShippedConfig().Cultures.Keys)
            if (!resolver.SpecialtiesOf(culture).IsEmpty)
                withSpecialties.Add(culture);

        Assert.AreEqual("anduinvale angaladh arthedain aserai cardolan dolguldur dorwinion dunland_raiders empire erebor erebor_warriors eredluin goblin gondor gondor_soldiers gundabad gundabad_raiders harad_raiders isengard khuzait lindon lothlorien mirkwood mirkwood_stalkers mordor rhun_raiders rivendell shaghana sturgia umbar umbar_corsairs vlandia",
            string.Join(" ", withSpecialties));
    }

    [TestMethod]
    public void ShippedSpecialtyTiers_AreOnePointOneFiveOnePointThreeOnePointFiveAndOnePointSevenFive()
    {
        var tiers = ShippedConfig().SpecialtyTiers;

        Assert.AreEqual(4, tiers.Count);
        Assert.AreEqual(1.15f, tiers[TroopRoleTier.Uncommon], Delta);
        Assert.AreEqual(1.3f, tiers[TroopRoleTier.Rare], Delta);
        Assert.AreEqual(1.5f, tiers[TroopRoleTier.Legendary], Delta);
        Assert.AreEqual(1.75f, tiers[TroopRoleTier.Unique], Delta);
    }

    /// <summary>A culture's specialties as "name:tier" in enum order, functions then weights; U is uncommon, R rare, L legendary, X unique.</summary>
    private static string Describe(SpecialtyRow specialties)
    {
        var parts = new System.Collections.Generic.List<string>();
        foreach (TroopRoleFunction function in System.Enum.GetValues(typeof(TroopRoleFunction)))
            if (specialties.Functions.TryGetValue(function, out var tier))
                parts.Add(TroopRoleNames.NameOf(function) + ":" + Letter(tier));
        foreach (TroopRoleWeight weight in System.Enum.GetValues(typeof(TroopRoleWeight)))
            if (specialties.Weights.TryGetValue(weight, out var tier))
                parts.Add(weight.ToString().ToLowerInvariant() + ":" + Letter(tier));
        if (specialties.Assassin != TroopRoleTier.None)
            parts.Add("assassin:" + Letter(specialties.Assassin));
        return string.Join(" ", parts);
    }

    private static string Letter(TroopRoleTier tier) => tier == TroopRoleTier.Unique ? "X" : tier == TroopRoleTier.Legendary ? "L" : tier == TroopRoleTier.Rare ? "R" : tier == TroopRoleTier.Uncommon ? "U" : tier.ToString();

    [TestMethod]
    public void ACultureWithNoRow_LeavesTheTraitsUnscaled()
    {
        var charge = Shipped().Resolve("gundabad_grunt", "no_such_culture", HumanRaceId).Traits.Charge!;
        var noCulture = Shipped().Resolve("gundabad_grunt", null, HumanRaceId).Traits.Charge!;

        Assert.AreEqual(25f, charge.DamagePercent, Delta);
        Assert.AreEqual(0.15f, charge.KnockdownChance, Delta);
        Assert.AreEqual(25f, noCulture.DamagePercent, Delta);
    }
}
