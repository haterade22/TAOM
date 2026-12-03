using System;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.CulturalFeats;
using TAOM.Features.FortProduction;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.FortProduction;

[TestClass]
public class FortProductionWiringTests
{
    private static Village VillageBoundTo(bool castle, int garrisonMen, bool underSiege)
    {
        var roster = Bare<TroopRoster>();
        Set(roster, "_totalRegulars", garrisonMen);
        var party = Bare<PartyBase>();
        Set(party, "MemberRoster", roster);
        var garrison = Bare<MobileParty>();
        Set(garrison, "Party", party);
        var component = Bare<GarrisonPartyComponent>();
        Set(component, "MobileParty", garrison);
        var town = Bare<Town>();
        Set(town, "_isCastle", castle);
        town.GarrisonPartyComponent = component;
        var settlement = Bare<Settlement>();
        settlement.Town = town;
        if (underSiege)
            settlement.SiegeEvent = Bare<TaleWorlds.CampaignSystem.Siege.SiegeEvent>();
        var village = Bare<Village>();
        Set(village, "_bound", settlement);
        return village;
    }

    private static ItemObject ItemOf(string categoryId, ItemCategory.Property property)
    {
        var category = Bare<ItemCategory>();
        category.StringId = categoryId;
        Set(category, "Properties", property);
        var item = Bare<ItemObject>();
        Set(item, "ItemCategory", category);
        return item;
    }

    [DataTestMethod]
    [TestCategory("RequiresGame")]
    [DataRow(true, 80, false)]
    [DataRow(false, 80, false)]
    [DataRow(true, 0, true)]
    public void BoundFort_ReadsCastleGarrisonAndSiegeFromTheEngineObjects(bool castle, int garrisonMen, bool underSiege)
    {
        var fort = BoundFortFacts.From(VillageBoundTo(castle, garrisonMen, underSiege));

        Assert.AreEqual(castle, fort.IsCastle);
        Assert.AreEqual(garrisonMen, fort.GarrisonMen);
        Assert.AreEqual(underSiege, fort.UnderSiege);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void BoundFort_NoVillageOrNoBound_IsNoCastle()
    {
        Assert.IsFalse(BoundFortFacts.From(null).IsCastle);
        Assert.IsFalse(BoundFortFacts.From(Bare<Village>()).IsCastle);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Classify_AnItem_ReadsItsCategoryIdAndItsFoodStoresProperty()
    {
        Assert.AreEqual(VillageProductionItemClass.Food, VillageProductionClassifier.Classify(ItemOf("cheese", ItemCategory.Property.BonusToFoodStores)));
        Assert.AreEqual(VillageProductionItemClass.Other, VillageProductionClassifier.Classify(ItemOf("cheese", ItemCategory.Property.BonusToProsperity)));
        Assert.AreEqual(VillageProductionItemClass.WarGoods, VillageProductionClassifier.Classify(ItemOf("iron", ItemCategory.Property.None)));
        Assert.AreEqual(VillageProductionItemClass.Other, VillageProductionClassifier.Classify(null));
    }

    [TestMethod]
    public void Model_AppliesTheCastleBonusAfterTheBaseAndTheFeats()
    {
        var model = RepoPaths.ReadSource("Main/Features/CulturalFeats/Models/TaomVillageProductionModel.cs", stripComments: true);

        var baseCall = model.IndexOf("base.CalculateDailyProductionAmount(village, item)", StringComparison.Ordinal);
        var feats = model.IndexOf("_feats.ApplyVillageProductionFeats(", StringComparison.Ordinal);
        var castle = model.IndexOf("_fortProduction.ApplyCastleVillageBonus(BoundFortFacts.From(village), ref result);", StringComparison.Ordinal);

        Assert.IsTrue(baseCall >= 0, "the model no longer starts from the engine's production number");
        Assert.IsTrue(feats > baseCall, "the feats no longer follow the base number");
        Assert.IsTrue(castle > feats, "the castle bonus call is gone or runs before the feats");
        StringAssert.Contains(System.Text.RegularExpressions.Regex.Replace(model, @"\s+", " "),
            "_feats.ApplyVillageProductionFeats( CultureFeatAdapter.FromOrNull(village.Settlement?.OwnerClan?.Culture), VillageProductionClassifier.Classify(item), isGrain: item.ItemCategory == DefaultItemCategories.Grain, ref result);");
    }

    [TestMethod]
    public void SubModule_PassesTheFortProductionServiceToTheModel()
    {
        var subModule = RepoPaths.ReadSource("Main/SubModule.cs", stripComments: true);

        StringAssert.Contains(subModule, "new TaomVillageProductionModel(culturalFeats, IoC.Resolve<TAOM.Features.FortProduction.FortProductionService>())");
    }

    [TestMethod]
    public void IoC_CallsTheFortProductionRegistration()
    {
        var ioc = RepoPaths.ReadSource("Main/IoC.cs", stripComments: true);

        StringAssert.Contains(ioc, "FortProductionIoC.RegisterFortProductionFeature(container);");
    }

    [TestMethod]
    public void Registration_ResolvesTheServiceAsASingletonOverTheConfigProvider()
    {
        var container = new Container();
        var paths = Substitute.For<IPathService>();
        paths.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        container.RegisterInstance(paths);
        container.RegisterInstance(Substitute.For<IModLogger>());

        FortProductionIoC.RegisterFortProductionFeature(container);

        Assert.AreSame(container.Resolve<FortProductionService>(), container.Resolve<FortProductionService>());
        Assert.IsInstanceOfType(container.Resolve<IFortProductionConfigProvider>(), typeof(FortProductionConfigProvider));
    }
}
