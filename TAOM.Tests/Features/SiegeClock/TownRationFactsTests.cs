using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Settlements.Buildings;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Library;
using TAOM.Features.CulturalFeats;
using TAOM.Features.CultureConversion;
using TAOM.Features.SiegeClock;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.SiegeClock;

[TestClass]
[TestCategory("RequiresGame")]
public class TownRationFactsTests
{
    [TestMethod]
    public void From_ACastleOrATownInPeace_GetsNoRation()
    {
        var feats = Substitute.For<ICulturalFeatsService>();
        var stronghold = new HomelandStronghold(feats, Substitute.For<ICultureConversionStore>());
        var castle = Fort(ClanOf(Realm()), castle: true);
        castle.SiegeEvent = Bare<SiegeEvent>();

        Assert.IsFalse(TownRationFacts.From(castle.Town, 45, stronghold).Applies, "a besieged castle");
        Assert.IsFalse(TownRationFacts.From(Fort(ClanOf(Realm())).Town, 45, stronghold).Applies, "a town in peace");
        Assert.IsFalse(TownRationFacts.From(null, 45, stronghold).Applies);
    }

    [DataTestMethod]
    [DataRow(true, 0.5f)]
    [DataRow(false, 0.5f)]
    [DataRow(false, 0f)]
    public void From_ABesiegedTownOrAHomelandCastle_CarriesTheCut(bool castle, float bonus)
    {
        using var map = new BareMap();
        Set(Campaign.Current, "DefaultPerks", Bare<DefaultPerks>());
        var feats = Substitute.For<ICulturalFeatsService>();
        feats.StrongholdBonus(Arg.Any<ICultureFeatAdapter?>()).Returns(bonus);
        var culture = Bare<CultureObject>();
        var clan = ClanOf(null);
        Set(clan, "Culture", culture);
        var fort = Fort(clan, castle);
        fort.Culture = culture;
        fort.StringId = "fort_x";
        fort.SiegeEvent = Bare<SiegeEvent>();
        Set(fort.Town, "Buildings", new MBList<Building>());
        Set(fort.Town, "_prosperity", 900f);

        var facts = TownRationFacts.From(fort.Town, 45, new HomelandStronghold(feats, Substitute.For<ICultureConversionStore>()));

        Assert.IsTrue(facts.Applies);
        Assert.AreEqual((castle, bonus, 900f, 45, 1f, 1f),
            (facts.Castle, facts.HomelandCut, facts.Prosperity, facts.ProsperityDivisor, facts.PopulationFactor, facts.ConsumptionFactor));
    }
}
