using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.HordePlunder;
using TAOM.Features.SpecialResources;
using TAOM.Features.SpecialResources.Domain;
using TAOM.Tests.Core;

namespace TAOM.Tests.Features.HordePlunder;

/// <summary>
/// The two consumers take <see cref="HordePlunderService"/> as an optional constructor parameter, so a registration
/// that goes missing would leave them plunder-blind with no error. These tests resolve them through the production
/// registration methods and the shipped horde_plunder.json.
/// </summary>
[TestClass]
public class HordePlunderWiringTests
{
    private static Container NewContainer()
    {
        var container = new Container();
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(CultureDataFixture.ModuleDataPath());
        container.RegisterInstance(pathService);
        container.RegisterInstance(Substitute.For<IModLogger>());
        new HordePlunderModule().RegisterServices(container);
        return container;
    }

    [TestMethod]
    public void HordePlunderModule_RegistersTheService()
    {
        using var container = NewContainer();

        Assert.AreEqual(2f, container.Resolve<HordePlunderService>().ScaleLoot("gundabad", isPlayerParty: false, 1f), 1e-5f);
    }

    [TestMethod]
    public void ArmyTargetingIoC_InjectsThePlunderService()
    {
        using var container = NewContainer();
        ArmyTargetingIoC.RegisterArmyTargetingFeature(container);

        var score = container.Resolve<IArmyTargetingService>().ApplyTargetScoreModifiers(new TargetScoreContext
        {
            Mission = ArmyTargetingMission.Raider,
            FactionId = "gundabad",
            BaseScore = 2f,
            TargetSettlementId = "village_x",
        });

        Assert.AreEqual(3f, score, 1e-5f);
    }

    [TestMethod]
    public void SpecialResourcesIoC_InjectsThePlunderService()
    {
        using var container = NewContainer();
        SpecialResourcesIoC.RegisterSpecialResourcesFeature(container);
        var resource = new SpecialResource(id: "war_spoils", kingdomIds: new[] { "gundabad" }, cultureIds: new[] { "gundabad" },
            displayName: "War Spoils", iconSpriteName: "", cap: 10000f, startingAmount: 0f, dailyPerTown: 0f,
            perBattleVictoryBase: 50f, perRaid: 100f, perSiegeVictory: 250f, perPrisoner: 2f);

        Assert.AreEqual(200f, container.Resolve<ISpecialResourceService>().RaidPay(resource, "gundabad"), 1e-5f);
    }
}
