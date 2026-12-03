using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TAOM.Adapters;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Adapters;

[TestClass]
[TestCategory("RequiresGame")]
public class MapReachAdapterTests
{
    private BareMap _map = null!;
    private MapDistanceModel _distances = null!;
    private Kingdom _mordor = null!;
    private Clan _owner = null!;

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _distances = Substitute.For<MapDistanceModel>();
        var models = Bare<GameModels>();
        Set(models, "MapDistanceModel", _distances);
        Set(Campaign.Current, "_gameModels", models);
        Set(Campaign.Current, "_averageDistanceBetweenClosestTwoTowns",
            new Dictionary<MobileParty.NavigationType, float> { [MobileParty.NavigationType.All] = 50f });
        _mordor = Realm();
        _mordor.StringId = "empire_s";
        _owner = ClanOf(_mordor);
    }

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    private Settlement FortAt(string id, Settlement? target = null, float distance = 0f)
    {
        var fort = Fort(_owner);
        fort.StringId = id;
        if (target != null)
        {
            _distances.GetDistance(target, fort, false, false, MobileParty.NavigationType.All, out Arg.Any<float>()).Returns(distance);
        }

        return fort;
    }

    private void Holds(params Settlement[] forts)
    {
        var towns = new MBList<Town>();
        foreach (var fort in forts)
            towns.Add(fort.Town);
        Set(_mordor, "_fiefsCache", towns);
    }

    [TestMethod]
    public void ATargetTheFactionHolds_IsMeasuredToItsNextFort_NotToItself()
    {
        var target = FortAt("town_EW1");
        Holds(target, FortAt("town_ES1", target, 150f), FortAt("town_ES2", target, 75f));

        Assert.AreEqual(1.5f, new MapReachAdapter().GetNormalizedDistanceToNearestFortification(target, _mordor), 0.0001f);
    }

    [TestMethod]
    public void ATargetThatIsTheFactionsOnlyFort_HasNoMeasure()
    {
        var target = FortAt("town_EW1");
        Holds(target);

        Assert.IsTrue(float.IsNaN(new MapReachAdapter().GetNormalizedDistanceToNearestFortification(target, _mordor)));
    }
}
