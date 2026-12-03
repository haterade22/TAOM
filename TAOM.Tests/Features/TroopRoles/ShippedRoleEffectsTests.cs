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
    public void ASpearman_LeavesASlightBleed_AndSoDoesAPikeman()
    {
        var shipped = Shipped();

        foreach (var troopId in new[] { "mordor_orc_impaler", "urukhai_pikeman" })
        {
            var bleed = shipped.Resolve(troopId, NoCulture, HumanRaceId).Traits.Bleed!;
            Assert.AreEqual((0.5f, 1f, 6f), (bleed.Step, bleed.Cap, bleed.Seconds), troopId + ": half of a berserker's step and a fifth of his cap");
        }

        var isengard = shipped.Resolve("urukhai_pikeman", "isengard", HumanRaceId).Traits.Bleed!;
        Assert.AreEqual((0.75f, 1.5f, 6f), (isengard.Step, isengard.Cap, isengard.Seconds), "Isengard names the pike legendary: times 1.5");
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

    [TestMethod]
    public void EveryShippedTroop_HasTheEffectsOfItsFunction_AndOnlyThose()
    {
        var shipped = Shipped();
        Assert.IsTrue(shipped.HasAnyEffect);
        int berserkers = 0, shock = 0, archers = 0, spears = 0, harriers = 0;

        foreach (var troopId in Provider().GetConfig().Troops.Keys.ToArray())
        {
            var profile = shipped.Resolve(troopId, NoCulture, HumanRaceId);
            berserkers += profile.Function == TroopRoleFunction.Berserker ? 1 : 0;
            shock += profile.Function == TroopRoleFunction.Shock ? 1 : 0;
            var spear = profile.Function is TroopRoleFunction.Spear or TroopRoleFunction.Pike;
            spears += spear ? 1 : 0;
            Assert.AreEqual(spear || profile.Function == TroopRoleFunction.Berserker, profile.Traits.Bleed != null, troopId + " bleed");
            var harrier = profile.Function is TroopRoleFunction.Skirmisher or TroopRoleFunction.MountedSkirmisher;
            harriers += harrier ? 1 : 0;
            Assert.AreEqual(spear || harrier, profile.Traits.Slow != null, troopId + " slow");
            Assert.AreEqual(profile.Function == TroopRoleFunction.Shock, profile.Traits.Sunder != null, troopId + " sunder");
            Assert.AreEqual(profile.Function == TroopRoleFunction.Shock, profile.Traits.Stun != null, troopId + " stun");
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
            var demoralize = profile.Traits.Demoralize;
            if (TroopsOfTheBerserkerRace.Contains(troopId))
                Assert.AreEqual((1f, 4f, 6f), (demoralize!.Step, demoralize.Cap, demoralize.Seconds), troopId + " carries his race's values");
            else
                Assert.IsNull(demoralize, troopId + " demoralizes by his race alone");
        }

        Assert.IsTrue(berserkers > 0 && shock > 0 && archers > 0 && spears > 0 && harriers > 0, "the data has troops of the roles");
    }
}
