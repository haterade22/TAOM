using System.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Composition;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.SiegeClock;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.SiegeClock;

[TestClass]
public class SiegeClockModelWiringTests
{
    [TestMethod]
    public void SubModule_PassesTheSiegeClockToBothFoodModels()
    {
        var subModule = RepoPaths.ReadSource("Main/SubModule.cs", stripComments: true);

        StringAssert.Contains(subModule, "new TaomFoodConsumptionModel(culturalFeats, aiPartySize, careerPassives, IoC.Resolve<Features.SiegeClock.SiegeClockService>(), IoC.Resolve<Features.CoopInterop.IPlayerControlQuery>())");
        StringAssert.Contains(subModule, "new TaomSettlementFoodModel(IoC.Resolve<ISettlementFoodService>(), IoC.Resolve<ISettlementFoodConfigProvider>(), IoC.Resolve<IBattleBalanceConfigProvider>(), IoC.Resolve<Features.SiegeClock.SiegeClockService>(), IoC.Resolve<TAOM.Features.CulturalFeats.HomelandStronghold>())");
    }

    [TestMethod]
    public void SubModule_PassesTheSiegeClockToTheSiegeEventModel() =>
        StringAssert.Contains(RepoPaths.ReadSource("Main/SubModule.cs", stripComments: true),
            "new TaomSiegeEventModel(IoC.Resolve<ISiegeEngineAvailabilityService>(), IoC.Resolve<Features.SiegeClock.SiegeClockService>(), IoC.Resolve<Features.CoopInterop.IPlayerControlQuery>())");

    [TestMethod]
    public void SettlementFoodModel_UsesTheServiceForBothLimitsAndTheRefund()
    {
        var food = RepoPaths.ReadSource("Main/Features/SettlementFood/Models/TaomSettlementFoodModel.cs", stripComments: true);

        StringAssert.Contains(food, "_siegeClock.TownStoreBase(Enabled ? _config.FoodStocksUpperLimit : 300)");
        StringAssert.Contains(food, "_siegeClock.CastleStoreBonus(Enabled ? _config.CastleFoodStockUpperLimitBonus : 150)");
        StringAssert.Contains(food, "_siegeClock.ApplyRation(TownRationFacts.From(town, NumberOfProsperityToEatOneFood, _stronghold), ref result);");
        Assert.IsTrue(food.IndexOf("_siegeClock.ApplyRation(", System.StringComparison.Ordinal) < food.IndexOf("_service.ApplyFoodAdjustment(", System.StringComparison.Ordinal),
            "the ration refund comes before the food adjustment");
    }

    [TestMethod]
    public void FoodConsumptionModel_AppliesTheForageAfterTheAiRelief()
    {
        var model = RepoPaths.ReadSource("Main/Features/CulturalFeats/Models/TaomFoodConsumptionModel.cs", stripComments: true);

        StringAssert.Contains(model, "_siegeClock.ApplyForage(AiBesieger.Is(party, _players), ref result);");
        Assert.IsTrue(model.IndexOf("_aiPartySize.ApplyAiFoodRelief(", System.StringComparison.Ordinal) < model.IndexOf("_siegeClock.ApplyForage(", System.StringComparison.Ordinal),
            "the forage multiplies the frame the AI relief left");
        Assert.IsFalse(model.Contains("ApplyRelief("), "a second relief call clamps the frame back up");
    }

    [TestMethod]
    public void FeatureModules_ListTheModuleOnce()
        => Assert.AreEqual(1, FeatureModules.All.OfType<SiegeClockModule>().Count());

    [TestMethod]
    public void Module_IsNamedSiegeClock_NotParked_AppliesBothCategoriesAtGameInit_AndOwnsNoSaveData()
    {
        var module = new SiegeClockModule();

        Assert.AreEqual("SiegeClock", module.Id);
        Assert.IsNull(module.ParkedReason);
        Assert.IsFalse(module.OwnsSaveData);
        var decls = module.PatchCategories.ToList();
        CollectionAssert.AreEqual(new[] { "Patch182_SiegeClock", "Patch184_CoopSiegeClock" }, decls.Select(d => d.Category).ToArray());
        Assert.IsTrue(decls.All(d => d.Phase == ApplyPhase.GameInit));
        Assert.AreEqual(0, module.CampaignBehaviors.Count);
        Assert.AreEqual(0, module.GameModels.Count);
    }

    [TestMethod]
    public void Module_RegistersTheServiceGraph()
    {
        var container = new DryIoc.Container();
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        container.RegisterInstance(paths);
        container.RegisterInstance(Substitute.For<IModLogger>());

        new SiegeClockModule().RegisterServices(container);

        Assert.IsNotNull(container.Resolve<SiegeClockService>());
        Assert.AreSame(container.Resolve<SiegeClockService>(), container.Resolve<SiegeClockService>(), "singleton");
        Assert.IsNotNull(container.Resolve<ISiegeClockConfigProvider>());
    }

    [TestMethod]
    public void TheFeature_PersistsNothing()
    {
        var files = RepoPaths.CSharpFiles("Main/Features/SiegeClock").ToList();

        Assert.IsTrue(files.Count > 5);
        foreach (var file in files)
            Assert.IsFalse(RepoPaths.MentionsOutsideComments(file, "SyncData"), file);
    }
}
