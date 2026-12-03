using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.ArmyTargeting.Ladder;
using TAOM.Features.GarrisonStrength;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.GarrisonStrength;

/// <summary>The weight a fort gets from its realm's table, on bare engine objects (the realm, its clan and its forts) with the standing and the fort table faked.</summary>
[TestClass]
[TestCategory("RequiresGame")]
public class GarrisonWeightsTests
{
    private const float Tol = 0.0002f;
    private const string RealmId = "gondor";

    private BareMap _map = null!;
    private Kingdom _realm = null!;
    private Clan _clan = null!;
    private IFortStanding _standing = null!;
    private Dictionary<string, FortValue> _fortTable = null!;
    private Dictionary<string, float> _exposure = null!;
    private bool _exposureThrows;
    private GarrisonWeightTable _table = null!;
    private GarrisonWeights _sut = null!;
    private readonly List<Town> _fiefs = new();

    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => GameAssemblies.EnsureLoaded();

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _realm = Realm();
        Set(_realm, "StringId", RealmId);
        _clan = ClanOf(_realm);
        _fiefs.Clear();
        _fortTable = new Dictionary<string, FortValue>();
        _exposure = new Dictionary<string, float>();
        _exposureThrows = false;

        _standing = Substitute.For<IFortStanding>();
        _standing.ExposureInTownGaps(Arg.Any<Settlement>(), Arg.Is<IFaction?>(viewer => viewer == _realm)).Returns(ci => _exposureThrows ? throw new InvalidOperationException("planted") : _exposure[ci.Arg<Settlement>().StringId]);

        var targeting = Substitute.For<IArmyTargetingConfigProvider>();
        targeting.GetConfig().Returns(new ArmyTargetingConfig());
        var forts = Substitute.For<IFortValueProvider>();
        forts.Get(Arg.Any<string?>()).Returns(ci => ci.Arg<string?>() != null && _fortTable.TryGetValue(ci.Arg<string?>()!, out var v) ? v : FortValue.Unknown);
        var ladder = new TargetLadderService(targeting, forts);

        var provider = Substitute.For<IGarrisonStrengthConfigProvider>();
        provider.GetConfig().Returns(new GarrisonStrengthConfig { Enabled = true });
        var service = new GarrisonStrengthService(provider);
        _table = new GarrisonWeightTable();
        _sut = new GarrisonWeights(service, _table, new GarrisonRankReader(ladder), ladder, _standing);
    }

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    private Settlement AddFort(string id, float exposure, FortTier tier = FortTier.Standard)
    {
        var fort = Fort(_clan, castle: true);
        Set(fort, "StringId", id);
        _exposure[id] = exposure;
        _fortTable[id] = new FortValue(RealmId, tier, 1f);
        _fiefs.Add(fort.Town);
        Set(_realm, "_fiefsCache", new MBList<Town>(_fiefs));
        return fort;
    }

    [TestMethod]
    public void Scale_AFrontFort_WeighsMoreThanAnInlandFort_AndTheRealmMeanIsOne()
    {
        var front = AddFort("front", 0f);
        var inland = AddFort("inland", 3f);

        float f = _sut.Scale(front, 1f);
        float i = _sut.Scale(inland, 1f);

        Assert.IsTrue(f > i, f + " vs " + i);
        Assert.AreEqual(2f, f + i, Tol);
        Assert.AreEqual((float)(Math.Sqrt(3.0) / ((Math.Sqrt(3.0) + 1.0) / 2.0)), f, Tol);
    }

    [TestMethod]
    public void Scale_MultipliesTheEnginesValueByTheWeight()
    {
        var front = AddFort("front", 0f);
        var inland = AddFort("inland", 3f);

        Assert.AreEqual(_sut.Scale(front, 1f) * 0.75f, _sut.Scale(front, 0.75f), Tol);
        Assert.AreEqual(_sut.Scale(inland, 1f) * 0.5f, _sut.Scale(inland, 0.5f), Tol);
    }

    [TestMethod]
    public void Scale_CrownAboveKeyAboveStandard_AtEqualExposure()
    {
        var standard = AddFort("standard", 3f);
        var key = AddFort("key", 3f, FortTier.Key);
        var crown = AddFort("crown", 3f, FortTier.Crown);

        float s = _sut.Scale(standard, 1f);
        float k = _sut.Scale(key, 1f);
        float c = _sut.Scale(crown, 1f);

        Assert.IsTrue(s < k && k < c, s + " " + k + " " + c);
        Assert.AreEqual(3f, s + k + c, Tol);
    }

    [TestMethod]
    public void Scale_ACapturedCrown_IsAStandardFortForTheHolder()
    {
        var crown = AddFort("crown", 3f);
        _fortTable["crown"] = new FortValue("rohan", FortTier.Crown, 1f);
        var standard = AddFort("standard", 3f);

        Assert.AreEqual(_sut.Scale(standard, 1f), _sut.Scale(crown, 1f), Tol);
    }

    [TestMethod]
    public void Scale_TheTableIsBuiltOncePerDay_NotPerCall()
    {
        var front = AddFort("front", 0f);
        AddFort("inland", 3f);

        for (int i = 0; i < 5; i++)
            _sut.Scale(front, 1f);

        _standing.Received(2).ExposureInTownGaps(Arg.Any<Settlement>(), Arg.Any<IFaction?>());
    }

    [TestMethod]
    public void Scale_AfterTheOwnerEvent_TheRealmsTableIsRebuilt()
    {
        var front = AddFort("front", 0f);
        AddFort("inland", 3f);
        var lifecycle = new GarrisonStrengthLifecycleBehavior(_table);
        _sut.Scale(front, 1f);

        lifecycle.OnSettlementOwnerChanged(null!, false, null!, null!, null!, default);
        _sut.Scale(front, 1f);

        _standing.Received(4).ExposureInTownGaps(Arg.Any<Settlement>(), Arg.Any<IFaction?>());
    }

    [TestMethod]
    public void Scale_AFortMissingFromItsRealmsTable_GivesTheValue()
    {
        AddFort("front", 0f);
        _sut.Scale(AddFort("inland", 3f), 1f);
        var late = Fort(_clan, castle: true);
        Set(late, "StringId", "late");

        Assert.AreEqual(0.6f, _sut.Scale(late, 0.6f), 0f);
    }

    [TestMethod]
    public void Scale_ARealmWithNoId_GivesTheValue()
    {
        var clan = ClanOf(null);
        var orphan = Fort(clan, castle: true);
        Set(orphan, "StringId", "orphan");

        Assert.AreEqual(0.8f, _sut.Scale(orphan, 0.8f), 0f);
    }

    [TestMethod]
    public void Scale_NoFort_GivesTheValue() => Assert.AreEqual(0.7f, _sut.Scale(null, 0.7f), 0f);

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void Scale_ANonFiniteValue_IsHandedBackAsItIs(float value)
    {
        var front = AddFort("front", 0f);

        Assert.AreEqual(value, _sut.Scale(front, value));
    }

    [TestMethod]
    public void Scale_ANaNExposure_ReadsAsInland()
    {
        var unknown = AddFort("unknown", float.NaN);
        var inland = AddFort("inland", 3f);

        Assert.AreEqual(_sut.Scale(inland, 1f), _sut.Scale(unknown, 1f), Tol);
    }

    [TestMethod]
    public void Scale_AnErrorWhileBuilding_GivesTheValue_AndIsNotRetriedAllDay()
    {
        var front = AddFort("front", 0f);
        _exposureThrows = true;

        Assert.AreEqual(0.9f, _sut.Scale(front, 0.9f), 0f);
        Assert.AreEqual(0.9f, _sut.Scale(front, 0.9f), 0f);
        _standing.Received(1).ExposureInTownGaps(Arg.Any<Settlement>(), Arg.Any<IFaction?>());
    }

    [TestMethod]
    public void Scale_ARealmOfOneFort_GetsTheValueUnchanged()
    {
        var only = AddFort("only", 0f, FortTier.Crown);

        Assert.AreEqual(0.55f, _sut.Scale(only, 0.55f), Tol);
    }
}
