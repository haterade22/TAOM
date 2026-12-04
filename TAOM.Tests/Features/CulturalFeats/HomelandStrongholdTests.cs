using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TAOM.Core.Logging;
using TAOM.Features.CulturalFeats;
using TAOM.Features.CultureConversion;
using TAOM.Features.CultureConversion.Domain;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.CulturalFeats;

[TestClass]
[TestCategory("RequiresGame")]
public class HomelandStrongholdTests
{
    private readonly ICulturalFeatsService _feats = Substitute.For<ICulturalFeatsService>();
    private readonly ICultureConversionStore _conversions = Substitute.For<ICultureConversionStore>();
    private readonly CultureObject _elves = Bare<CultureObject>();
    private readonly CultureObject _orcs = Bare<CultureObject>();

    private HomelandStronghold Make()
    {
        _feats.StrongholdBonus(Arg.Any<ICultureFeatAdapter?>()).Returns(0f);
        _feats.StrongholdBonus(Arg.Is<ICultureFeatAdapter?>(c => c != null)).Returns(0.5f);
        return new HomelandStronghold(_feats, _conversions);
    }

    private static Settlement FortOf(CultureObject? owner, CultureObject? land, string id = "town_x", bool castle = false)
    {
        var clan = ClanOf(null);
        Set(clan, "Culture", owner);
        var fort = Fort(clan, castle);
        fort.Culture = land;
        fort.StringId = id;
        return fort;
    }

    [TestMethod]
    public void BonusOf_ATownOrACastleInTheOwnersHomeland_IsTheTraitsBonus()
    {
        var sut = Make();

        Assert.AreEqual(0.5f, sut.BonusOf(FortOf(_elves, _elves)));
        Assert.AreEqual(0.5f, sut.BonusOf(FortOf(_elves, _elves, castle: true)));
    }

    [TestMethod]
    public void BonusOf_AConqueredFort_IsZero_AlsoAfterItTookTheOwnersCulture()
    {
        var sut = Make();
        _conversions.IsConverted("town_taken").Returns(true);

        Assert.AreEqual(0f, sut.BonusOf(FortOf(_elves, _orcs)), "taken, the culture of the land is still the old one");
        Assert.AreEqual(0f, sut.BonusOf(FortOf(_elves, _elves, "town_taken")), "taken and converted: the original culture is another one");
    }

    [TestMethod]
    public void BonusOf_NoFortOrNoOwnerOrNoCulture_IsZero()
    {
        var sut = Make();

        Assert.AreEqual(0f, sut.BonusOf(null));
        Assert.AreEqual(0f, sut.BonusOf(Bare<Settlement>()));
        Assert.AreEqual(0f, sut.BonusOf(FortOf(null, null)), "two missing cultures are not the same homeland");
    }

    [TestMethod]
    public void Raise_ABesiegedFortOfTheHomeland_HasHalfMoreAdvantage_AndEveryOtherKeepsTheEngines()
    {
        var sut = Make();
        var besieged = FortOf(_elves, _elves);
        besieged.SiegeEvent = Bare<SiegeEvent>();
        var taken = FortOf(_elves, _orcs);
        taken.SiegeEvent = Bare<SiegeEvent>();
        var village = Bare<Settlement>();
        village.SiegeEvent = Bare<SiegeEvent>();

        Assert.AreEqual(6f, sut.Raise(4f, besieged), 0.0001f);
        Assert.AreEqual(1.8f, sut.Raise(1.2f, besieged), 0.0001f);
        Assert.AreEqual(4f, sut.Raise(4f, FortOf(_elves, _elves)), "in peace");
        Assert.AreEqual(4f, sut.Raise(4f, taken), "a conquest");
        Assert.AreEqual(1f, sut.Raise(1f, village), "no fort");
    }

    [TestMethod]
    public void BonusOf_AFortThatIsTakenBack_HasTheBonusAgain_WhenItsRecordLeavesTheStore()
    {
        _feats.StrongholdBonus(Arg.Any<ICultureFeatAdapter?>()).Returns(0.5f);
        var store = new CultureConversionStore(Substitute.For<IModLogger>());
        var sut = new HomelandStronghold(_feats, store);
        var fort = FortOf(_elves, _elves, "town_home");

        store.Put(new SettlementConversionRecord("town_home", "elves", pendingStartDays: 3, pendingTargetCultureId: "orcs"));
        Assert.AreEqual(0.5f, sut.BonusOf(fort), "taken back before the conversion was applied");

        store.Put(new SettlementConversionRecord("town_home", "elves", appliedCultureId: "orcs"));
        Assert.AreEqual(0f, sut.BonusOf(fort), "converted");

        store.Remove("town_home");
        Assert.AreEqual(0.5f, sut.BonusOf(fort), "converted back");
    }

    [TestMethod]
    public void BonusOf_ReusesOneCultureAdapterPerCulture()
    {
        var seen = new List<ICultureFeatAdapter?>();
        _feats.StrongholdBonus(Arg.Do<ICultureFeatAdapter?>(a => seen.Add(a))).Returns(0.5f);
        var sut = new HomelandStronghold(_feats, _conversions);

        sut.BonusOf(FortOf(_elves, _elves, "town_a"));
        sut.BonusOf(FortOf(_elves, _elves, "town_b"));
        sut.BonusOf(FortOf(_orcs, _orcs, "town_c"));

        Assert.AreEqual(3, seen.Count);
        Assert.IsNotNull(seen[0]);
        Assert.AreSame(seen[0], seen[1]);
        Assert.AreNotSame(seen[0], seen[2]);
    }
}
