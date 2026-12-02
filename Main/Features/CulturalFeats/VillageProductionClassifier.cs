using TaleWorlds.Core;

namespace TAOM.Features.CulturalFeats;

public static class VillageProductionClassifier
{
    public static VillageProductionItemClass Classify(ItemObject? item)
    {
        var category = item?.ItemCategory;
        return Classify(category?.StringId, category?.Properties == ItemCategory.Property.BonusToFoodStores);
    }

    public static VillageProductionItemClass Classify(string? categoryId, bool bonusToFoodStores)
    {
        switch (categoryId)
        {
            case "horse":
            case "war_horse":
            case "noble_horse":
            case "sumpter_horse":
                return VillageProductionItemClass.Horses;
            case "iron":
            case "hardwood":
                return VillageProductionItemClass.WarGoods;
        }

        return bonusToFoodStores ? VillageProductionItemClass.Food : VillageProductionItemClass.Other;
    }
}
