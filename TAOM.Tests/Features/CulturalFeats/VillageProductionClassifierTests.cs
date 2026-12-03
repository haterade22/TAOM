using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.CulturalFeats;

namespace TAOM.Tests.Features.CulturalFeats;

[TestClass]
public class VillageProductionClassifierTests
{
    [TestMethod]
    [DataRow("horse")]
    [DataRow("war_horse")]
    [DataRow("noble_horse")]
    [DataRow("sumpter_horse")]
    public void Classify_HorseCategories_AreHorses(string categoryId)
    {
        Assert.AreEqual(VillageProductionItemClass.Horses, VillageProductionClassifier.Classify(categoryId, bonusToFoodStores: false));
    }

    [TestMethod]
    [DataRow("iron")]
    [DataRow("hardwood")]
    public void Classify_IronAndHardwood_AreWarGoods(string categoryId)
    {
        Assert.AreEqual(VillageProductionItemClass.WarGoods, VillageProductionClassifier.Classify(categoryId, bonusToFoodStores: false));
    }

    [TestMethod]
    [DataRow("grain")]
    [DataRow("fish")]
    [DataRow("cheese")]
    public void Classify_FoodStoresProperty_IsFood(string categoryId)
    {
        Assert.AreEqual(VillageProductionItemClass.Food, VillageProductionClassifier.Classify(categoryId, bonusToFoodStores: true));
    }

    [TestMethod]
    [DataRow("cow")]
    [DataRow("sheep")]
    [DataRow("hog")]
    public void Classify_Livestock_IsNotFood(string categoryId)
    {
        Assert.AreEqual(VillageProductionItemClass.Other, VillageProductionClassifier.Classify(categoryId, bonusToFoodStores: false));
    }

    [TestMethod]
    [DataRow("clay")]
    [DataRow("silver")]
    [DataRow("wool")]
    [DataRow("flax")]
    [DataRow("salt")]
    public void Classify_OtherGoods_AreOther(string categoryId)
    {
        Assert.AreEqual(VillageProductionItemClass.Other, VillageProductionClassifier.Classify(categoryId, bonusToFoodStores: false));
    }

    [TestMethod]
    public void Classify_NullCategory_IsOther()
    {
        Assert.AreEqual(VillageProductionItemClass.Other, VillageProductionClassifier.Classify(null, bonusToFoodStores: false));
    }
}
