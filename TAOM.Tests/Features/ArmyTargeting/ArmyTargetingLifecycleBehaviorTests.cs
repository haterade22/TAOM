using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem.MapEvents;
using TAOM.Adapters;
using TAOM.Features.ArmyTargeting;
using TAOM.Features.CoopInterop;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.ArmyTargeting;

[TestClass]
[TestCategory("RequiresGame")]
public class ArmyTargetingLifecycleBehaviorTests
{
    private BareMap _map = null!;
    private IMapReachAdapter _reach = null!;
    private ISiegeSituation _sieges = null!;
    private ITargetScoreContextFactory _factory = null!;
    private ICoopSessionProvider _session = null!;

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _reach = Substitute.For<IMapReachAdapter>();
        _sieges = Substitute.For<ISiegeSituation>();
        _factory = Substitute.For<ITargetScoreContextFactory>();
        _session = Substitute.For<ICoopSessionProvider>();
        _session.IsAuthority.Returns(true);
    }

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    private ArmyTargetingLifecycleBehavior Make() => new(_reach, _sieges, _factory, _session);

    [TestMethod]
    public void Constructor_DropsWhatTheLastCampaignLeft()
    {
        Make();

        _reach.Received(1).Reset();
        _factory.Received(1).Reset();
    }

    [TestMethod]
    public void OnMapEventEnded_ABattleAtAFort_RepairsItsLastAttacker()
    {
        var fort = Fort(ClanOf(Realm()));
        var lord = Lord(ClanOf(Realm()));
        PutInBattle(lord, fort, MapEvent.BattleTypes.SallyOut);

        Make().OnMapEventEnded(lord.MapEvent);

        _sieges.Received(1).RestoreLastAttacker(fort);
    }

    [TestMethod]
    public void OnMapEventEnded_OnACoopClient_LeavesTheWorldToTheServer()
    {
        _session.IsAuthority.Returns(false);
        var lord = Lord(ClanOf(Realm()));
        PutInBattle(lord, Fort(ClanOf(Realm())), MapEvent.BattleTypes.SallyOut);

        Make().OnMapEventEnded(lord.MapEvent);

        Assert.AreEqual(0, System.Linq.Enumerable.Count(_sieges.ReceivedCalls()));
    }

    [TestMethod]
    public void OnMapEventEnded_NoEventOrNoComponent_DoesNothing()
    {
        Make().OnMapEventEnded(null!);
        Make().OnMapEventEnded(Bare<MapEvent>());

        Assert.AreEqual(0, System.Linq.Enumerable.Count(_sieges.ReceivedCalls()));
    }

    [TestMethod]
    public void RegisterEvents_ListensToTheEndOfEveryBattle()
        => StringAssert.Contains(
            RepoPaths.ReadSource("Main/Features/ArmyTargeting/ArmyTargetingLifecycleBehavior.cs", stripComments: true),
            "CampaignEvents.MapEventEnded.AddNonSerializedListener(this, OnMapEventEnded);");
}
