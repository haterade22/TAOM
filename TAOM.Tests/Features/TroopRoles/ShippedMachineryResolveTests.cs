using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using TaleWorlds.Core;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The shipped war machines (#1670 slice 3, split in #1671 slice 2) through the real provider and resolver: the six chariot troops of Rhun and the three of the
// Iron Hills are charioteers and no troop is machinery, each with its kit's weight or the weight of its override, the cultures that field them name the function a specialty, and the assassin mark of slice 2 still resolves on all nine. A number in the data that
// changes on purpose changes its literal here.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedMachineryResolveTests
{
    private const float Delta = 0.0001f;

    /// <summary>The nine chariot troops and their cultures, from their troop files (troops_rhun_new.xml, troops_erebor.xml); the weights are the maintainer's, set by hand in the worksheet of 2026-12-01.</summary>
    private static readonly (string Id, string Culture, TroopRoleWeight Weight, TroopRoleFunction Function, float MountWeakness)[] Chariots =
    {
        ("wainrider_raider_chariot", "khuzait", TroopRoleWeight.Light, TroopRoleFunction.Charioteer, 200f),
        ("wainrider_war_chariot", "khuzait", TroopRoleWeight.Light, TroopRoleFunction.Charioteer, 200f),
        ("wainrider_sun_chariot", "khuzait", TroopRoleWeight.Medium, TroopRoleFunction.Charioteer, 200f),
        ("wainrider_swift_chariot", "khuzait", TroopRoleWeight.Medium, TroopRoleFunction.Charioteer, 200f),
        ("wainrider_warlord_chariot", "khuzait", TroopRoleWeight.Heavy, TroopRoleFunction.Charioteer, 200f),
        ("rhun_khamul_black_chariot", "khuzait", TroopRoleWeight.Heavy, TroopRoleFunction.Charioteer, 200f),
        ("ironpass_ram_chariot", "erebor", TroopRoleWeight.Heavy, TroopRoleFunction.Charioteer, 200f),
        ("ironpass_war_chariot", "erebor", TroopRoleWeight.Heavy, TroopRoleFunction.Charioteer, 200f),
        ("ironpass_steel_chariot", "erebor", TroopRoleWeight.Heavy, TroopRoleFunction.Charioteer, 200f),
    };

    private static TroopRolesConfigProvider Provider()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    private static TroopRoleResolver Shipped() => new TroopRoleResolver(Provider(), RaceManager(("cave_troll", 11), ("hill_troll", 12)));

    [TestMethod]
    public void ShippedRows_TheNineChariots_AreTheOnlyWarMachines_AllNineAreCharioteersAndNoTroopIsMachinery_WithTheMaintainersWeight()
    {
        var config = Provider().GetConfig();

        var machines = config.Troops.Where(pair => pair.Value.Function == TroopRoleFunction.Machinery || pair.Value.Function == TroopRoleFunction.Charioteer)
            .Select(pair => pair.Key).ToArray();
        CollectionAssert.AreEquivalent(Chariots.Select(c => c.Id).ToArray(), machines);
        Assert.AreEqual(9, config.Troops.Count(pair => pair.Value.Function == TroopRoleFunction.Charioteer));
        Assert.AreEqual(0, config.Troops.Count(pair => pair.Value.Function == TroopRoleFunction.Machinery), "Machinery waits for machine crews: no troop holds it");
        foreach (var (id, _, weight, function, _) in Chariots)
        {
            Assert.AreEqual(weight, config.Troops[id].Weight, id);
            Assert.AreEqual(function, config.Troops[id].Function, id);
        }
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void ShippedRows_EveryChariot_IsALegendaryWarMachine_WithTheRamTheChargeAndTheWeakness()
    {
        var resolver = Shipped();
        foreach (var (id, culture, weight, function, mountWeakness) in Chariots)
        {
            var profile = resolver.Resolve(id, culture, HumanRaceId);
            var traits = profile.Traits;

            Assert.AreEqual(function, profile.Function, id);
            Assert.AreEqual(weight, profile.Weight, id);
            Assert.AreEqual(TroopRoleTier.Legendary, profile.FunctionTier, id);
            Assert.AreEqual(150f, traits.RamChargePercent, Delta, id + ": the row's 100 at the legendary 1.5");
            Assert.AreEqual(45f, traits.Charge!.DamagePercent, Delta, id + ": the row's 30 at the legendary 1.5");
            Assert.AreEqual(0f, traits.Charge.KnockdownChance, Delta, id);
            Assert.AreEqual(mountWeakness, traits.MountWeaknessPercent, Delta, id + ": never scaled; the Rhun chariots and the Iron Hills ram chariots share the 200 of the charioteer row");
            Assert.AreEqual(0f, traits.Resist?.MissilePercent ?? 0f, Delta, id + ": the weakness is the horses', the crewman takes a missile as before");
        }
    }

    [TestMethod]
    public void ShippedRows_TheAssassinMark_StillResolvesOnEveryChariot()
    {
        var resolver = Shipped();
        foreach (var (id, culture, _, _, _) in Chariots)
        {
            var profile = resolver.Resolve(id, culture, HumanRaceId);

            Assert.IsTrue(profile.IsAssassin, id);
            Assert.IsTrue(profile.Traits.Might!.MeleePercent > 0f, id + ": the mark's might");
            Assert.IsTrue(profile.Traits.ArmorPiercingShare > 0f, id + ": the mark's piercing");
        }
    }

    [TestMethod]
    public void ShippedCultures_TheFourThatFieldOrMayFieldChariots_NameTheirWarMachineFunctionASpecialty()
    {
        var config = Provider().GetConfig();

        foreach (var culture in new[] { "khuzait", "rhun_raiders", "erebor", "erebor_warriors" })
        {
            Assert.AreEqual(TroopRoleTier.Legendary, config.Cultures[culture].Specialties.Functions[TroopRoleFunction.Charioteer], culture);
            Assert.IsFalse(config.Cultures[culture].Specialties.Functions.ContainsKey(TroopRoleFunction.Machinery), culture + " names no role that has no troop");
        }
    }

    [TestMethod]
    public void ShippedFormations_AWarMachineAndACharioteer_ShareTheHeavyCavalryFieldSlotAndTheHeavyInfantrySiegeSlot()
    {
        var formations = Provider().GetConfig().PlayerFormations;

        Assert.AreEqual(formations.Field[TroopRoleFunction.Machinery], formations.Field[TroopRoleFunction.Charioteer]);
        Assert.AreEqual(formations.Siege[TroopRoleFunction.Machinery], formations.Siege[TroopRoleFunction.Charioteer]);

        Assert.AreEqual(FormationClass.HeavyCavalry, formations.Field[TroopRoleFunction.Machinery]);
        Assert.AreEqual(FormationClass.HeavyInfantry, formations.Siege[TroopRoleFunction.Machinery]);
        Assert.AreEqual(FormationClass.Cavalry, formations.Field[TroopRoleFunction.ShockCavalry], "Shock Cavalry left the Heavy Cavalry card for the Cavalry card");
        Assert.AreEqual(formations.Siege[TroopRoleFunction.ShockCavalry], formations.Siege[TroopRoleFunction.Machinery]);
    }

    [DataTestMethod]
    [DataRow(GroundCondition.Steppe)]
    [DataRow(GroundCondition.Plain)]
    public void ShippedConditions_RhunsOpenGroundMight_ReachesItsChariots(GroundCondition ground)
    {
        var resolver = Shipped();
        var open = new MissionConditions(LightCondition.None, WeatherCondition.None, ground, false);
        var forest = new MissionConditions(LightCondition.None, WeatherCondition.None, GroundCondition.Forest, false);

        var onOpenGround = resolver.Resolve("wainrider_raider_chariot", "khuzait", HumanRaceId, in open).Traits.Might!.MeleePercent;
        var inTheForest = resolver.Resolve("wainrider_raider_chariot", "khuzait", HumanRaceId, in forest).Traits.Might!.MeleePercent;

        Assert.IsTrue(onOpenGround > inTheForest, "steppe or plain: " + onOpenGround + ", forest: " + inTheForest);
    }
}
