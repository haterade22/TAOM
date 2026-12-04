using System;
using System.Collections.Generic;
using System.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.GameComponents;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.MinorClanMigration;
using TAOM.Features.MinorClanMigration.Hooks;
using TAOM.Features.MinorClanMigration.Models;
using TAOM.Tests.Infrastructure;
using Arg = NSubstitute.Arg;

namespace TAOM.Tests.Features.MinorClanMigration;

/// <summary>Wiring for the minor-clan load migration and the refill model (#1749): the module line, its empty save footprint, the container graph, the handler's guard, the model's slot and value.</summary>
[TestClass]
public class MinorClanMigrationWiringTests
{
    [TestMethod]
    public void FeatureModules_ListTheModuleOnce()
        => Assert.AreEqual(1, FeatureModules.All.OfType<MinorClanMigrationModule>().Count());

    [TestMethod]
    public void TheModule_IsNotParked_OwnsNoSaveData_DeclaresOneBehaviorAndOneModel()
    {
        var module = new MinorClanMigrationModule();

        Assert.AreEqual("MinorClanMigration", module.Id);
        Assert.IsNull(module.ParkedReason);
        Assert.IsFalse(module.OwnsSaveData, "the engine saves the clan fields; the behavior persists nothing");
        Assert.AreEqual(1, module.CampaignBehaviors.Count);
        Assert.AreEqual(0, module.PatchCategories.Count);
        Assert.AreEqual(1, module.GameModels.Count);
        Assert.AreEqual(0, module.MissionBehaviors.Count);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void TheModel_IsTheCampaignMinorFactionsModel_ExtendingTheDefault()
    {
        var decl = new MinorClanMigrationModule().GameModels.Single();

        Assert.AreEqual(ModelTarget.Campaign, decl.Target, "minor clans and their heroes exist only in a campaign");
        Assert.AreEqual(typeof(MinorFactionsModel), decl.SlotType);
        Assert.AreEqual(typeof(TaomMinorFactionsModel), decl.ModelType);
        Assert.AreEqual(typeof(DefaultMinorFactionsModel), decl.ModelType.BaseType, "every answer not changed here stays vanilla's");
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void DailyMinorFactionHeroSpawnChance_IsLowered_AndTheHeroLimitStaysVanilla()
    {
        var built = new MinorClanMigrationModule().GameModels.Single().Create(null!);
        Assert.IsInstanceOfType(built, typeof(TaomMinorFactionsModel), "the declaration's factory builds the TAOM model");
        var taom = (TaomMinorFactionsModel)built;
        var vanilla = new DefaultMinorFactionsModel();

        Assert.AreEqual(0.02f, taom.DailyMinorFactionHeroSpawnChance, "an empty slot refills in about 50 days");
        Assert.IsTrue(taom.DailyMinorFactionHeroSpawnChance < vanilla.DailyMinorFactionHeroSpawnChance, "the refill is slower than vanilla's");
        Assert.AreEqual(vanilla.MinorFactionHeroLimit, taom.MinorFactionHeroLimit, "the clan still holds up to the vanilla number of lords");
    }

    [TestMethod]
    public void TheModulesServices_ResolveFromARealContainer()
    {
        using var container = new Container();
        container.RegisterInstance(Substitute.For<IModLogger>());
        new MinorClanMigrationModule().RegisterServices(container);

        Assert.IsInstanceOfType(container.Resolve<IMinorClanMigrationAdapter>(), typeof(MinorClanMigrationAdapter));
        Assert.AreSame(container.Resolve<MinorClanMigrationService>(), container.Resolve<MinorClanMigrationService>());
    }

    [TestMethod]
    public void IoC_DoesNotRegisterTheFeatureByHand()
    {
        var src = RepoPaths.ReadSource("Main/IoC.cs", stripComments: true) + RepoPaths.ReadSource("Main/SubModule.cs", stripComments: true);

        Assert.IsFalse(src.Contains("MinorClanMigration"), "the module registers and adds everything");
    }

    [TestMethod]
    public void TheBehavior_ListensOnlyToTheGameLoadedEvent()
    {
        var src = RepoPaths.ReadSource("Main/Features/MinorClanMigration/Hooks/MinorClanMigrationBehavior.cs", stripComments: true);

        Assert.IsTrue(src.Contains("CampaignEvents.OnGameLoadedEvent.AddNonSerializedListener"));
        Assert.IsFalse(src.Contains("OnNewGameCreatedEvent"), "a new campaign already carries the shipped data");
        Assert.IsFalse(src.Contains("OnSessionLaunchedEvent"));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void OnGameLoaded_AFailingMigration_IsLoggedAndNeverThrows()
    {
        var adapter = Substitute.For<IMinorClanMigrationAdapter>();
        adapter.Snapshot(Arg.Any<IReadOnlyCollection<string>>()).Throws(new InvalidOperationException("boom"));
        var logger = Substitute.For<IModLogger>();
        var sut = new MinorClanMigrationBehavior(new MinorClanMigrationService(adapter, logger), logger);

        sut.OnGameLoaded(null!);

        logger.Received(1).LogError(Arg.Is<string>(m => m.Contains("boom")));
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void OnGameLoaded_RunsTheMigration()
    {
        var adapter = Substitute.For<IMinorClanMigrationAdapter>();
        adapter.Snapshot(Arg.Any<IReadOnlyCollection<string>>()).Returns(new List<MinorClanFacts>());
        var logger = Substitute.For<IModLogger>();
        var sut = new MinorClanMigrationBehavior(new MinorClanMigrationService(adapter, logger), logger);

        sut.OnGameLoaded(null!);

        adapter.Received(1).Snapshot(Arg.Any<IReadOnlyCollection<string>>());
    }
}
