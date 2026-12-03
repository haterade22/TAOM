using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TAOM.Adapters;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.ArmyTargeting.Ladder;

[TestClass]
[TestCategory("RequiresGame")]
public class FortStandingTests
{
    private BareMap _map = null!;
    private IMapReachAdapter _reach = null!;
    private FortStanding _sut = null!;
    private Kingdom _gondor = null!;
    private Settlement _fort = null!;

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _reach = Substitute.For<IMapReachAdapter>();
        _sut = new FortStanding(_reach);
        _gondor = RealmWith(1);
        _fort = Fort(ClanOf(_gondor));
    }

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    private static MBList<Town> Towns(int count)
    {
        var towns = new MBList<Town>();
        for (int i = 0; i < count; i++)
            towns.Add(Bare<Town>());
        return towns;
    }

    private static Kingdom RealmWith(int forts)
    {
        var realm = Realm();
        Set(realm, "_fiefsCache", Towns(forts));
        return realm;
    }

    private IFaction EnemyAt(float gaps, int forts = 1)
    {
        var enemy = RealmWith(forts);
        _reach.GetNormalizedDistanceToNearestFortification(_fort, enemy).Returns(gaps);
        return enemy;
    }

    private void AtWarWith(params IFaction[] enemies)
    {
        var list = new MBList<IFaction>();
        foreach (var enemy in enemies)
            list.Add(enemy);
        Set(_gondor, "_factionsAtWarWith", list);
    }

    [TestMethod]
    public void Exposure_IsTheNearestFortOfAnyRealmAtWar()
    {
        AtWarWith(EnemyAt(2.5f), EnemyAt(0.7f), EnemyAt(float.NaN), EnemyAt(1.9f));

        Assert.AreEqual(0.7f, _sut.ExposureInTownGaps(_fort, _gondor));
    }

    [TestMethod]
    public void Exposure_SkipsAFactionWithoutForts_AndAClanThatItsRealmAlreadyCovers()
    {
        var landless = EnemyAt(0.1f, forts: 0);
        var clan = ClanOf(RealmWith(3));
        Set(clan, "_fiefsCache", Towns(1));
        _reach.GetNormalizedDistanceToNearestFortification(_fort, clan).Returns(0.2f);
        AtWarWith(landless, clan, EnemyAt(1.4f));

        Assert.AreEqual(1.4f, _sut.ExposureInTownGaps(_fort, _gondor));
        _reach.DidNotReceive().GetNormalizedDistanceToNearestFortification(_fort, landless);
        _reach.DidNotReceive().GetNormalizedDistanceToNearestFortification(_fort, clan);
    }

    [TestMethod]
    public void Exposure_AnIndependentClanWithAFortCounts()
    {
        var rebels = ClanOf(null);
        Set(rebels, "_fiefsCache", Towns(1));
        _reach.GetNormalizedDistanceToNearestFortification(_fort, rebels).Returns(0.4f);
        AtWarWith(rebels);

        Assert.AreEqual(0.4f, _sut.ExposureInTownGaps(_fort, _gondor));
    }

    [TestMethod]
    public void Exposure_AtPeaceOrWithoutARealm_IsInfinite()
    {
        AtWarWith();

        Assert.AreEqual(float.PositiveInfinity, _sut.ExposureInTownGaps(_fort, _gondor));
        Assert.AreEqual(float.PositiveInfinity, _sut.ExposureInTownGaps(_fort, null));
    }

    [DataTestMethod]
    [DataRow(1, true, true)]
    [DataRow(2, true, false)]
    [DataRow(0, false, true)]
    [DataRow(1, false, false)]
    public void IsLastFort_CountsTheFortItself_OnlyWhenTheRealmHoldsIt(int forts, bool holdsIt, bool expected)
    {
        Set(_gondor, "_fiefsCache", Towns(forts));
        var fort = holdsIt ? _fort : Fort(ClanOf(RealmWith(5)));

        Assert.AreEqual(expected, _sut.IsLastFort(fort, _gondor));
        Assert.IsFalse(_sut.IsLastFort(fort, null));
    }

    [TestMethod]
    public void Geography_IsBoundToTheEnginesOwnFactor()
    {
        Assert.IsNotNull(FortStanding.EngineGeography, "DefaultSettlementValueModel.GeographicalAdvantageForFaction moved");
        Assert.AreEqual("GeographicalAdvantageForFaction", FortStanding.EngineGeography!.Method.Name);
        Assert.ThrowsException<NullReferenceException>(() => _sut.Geography(_fort, null!), "the engine's body reads the realm");
    }
}
