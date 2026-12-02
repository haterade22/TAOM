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

// The role effects of #1690 through the real resolver and the shipped data files: the base numbers, the numbers a culture's tier makes of them, and that no
// other role has one. It reads only the repo's own files.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShippedRoleEffectsTests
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
    public void AShockInfantryman_DentsArmour_AndStunsWithAMace()
    {
        var traits = Shipped().Resolve("dg_uruk_warrior", NoCulture, HumanRaceId).Traits;

        Assert.AreEqual((5f, 25f, 8f), (traits.Sunder!.Step, traits.Sunder.Cap, traits.Sunder.Seconds));
        Assert.AreEqual(0.05f, traits.Stun!.Chance, Delta);
        Assert.AreEqual((1UL << (int)WeaponClass.Mace) | (1UL << (int)WeaponClass.TwoHandedMace), traits.Stun.WeaponClassMask);
    }

    [TestMethod]
    public void EveryShippedTroop_HasTheEffectsOfItsFunction_AndOnlyThose()
    {
        var shipped = Shipped();
        Assert.IsTrue(shipped.HasAnyEffect);
        int berserkers = 0, shock = 0;

        foreach (var troopId in Provider().GetConfig().Troops.Keys.ToArray())
        {
            var profile = shipped.Resolve(troopId, NoCulture, HumanRaceId);
            berserkers += profile.Function == TroopRoleFunction.Berserker ? 1 : 0;
            shock += profile.Function == TroopRoleFunction.Shock ? 1 : 0;
            Assert.AreEqual(profile.Function == TroopRoleFunction.Berserker, profile.Traits.Bleed != null, troopId + " bleed");
            Assert.AreEqual(profile.Function == TroopRoleFunction.Shock, profile.Traits.Sunder != null, troopId + " sunder");
            Assert.AreEqual(profile.Function == TroopRoleFunction.Shock, profile.Traits.Stun != null, troopId + " stun");
        }

        Assert.IsTrue(berserkers > 0 && shock > 0, "the data has troops of both roles");
    }
}
