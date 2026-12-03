using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.Core;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.SpecialResources;
using TAOM.Features.TroopWeight;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Adapters;

[TestClass]
[DoNotParallelize]
[TestCategory("RequiresGame")]
public class SpecialResourceEventAdapterTests
{
    private BareMap _map = null!;
    private SpecialResourceEventAdapter _adapter = null!;

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _map.StageMainHero();
        _adapter = new SpecialResourceEventAdapter(
            Substitute.For<IPlayerControlQuery>(),
            Substitute.For<ICoopSessionProvider>(),
            Substitute.For<ITroopWeightService>(),
            Substitute.For<ISpecialResourceConfigProvider>(),
            Substitute.For<IModLogger>());
    }

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    [DataTestMethod]
    [DataRow("assault", MapEvent.BattleTypes.Siege, true)]
    [DataRow("assault", MapEvent.BattleTypes.SiegeOutside, true)]
    [DataRow("sally", MapEvent.BattleTypes.SallyOut, false)]
    [DataRow("relief", MapEvent.BattleTypes.SiegeOutside, true)]
    [DataRow("relief", MapEvent.BattleTypes.SallyOut, true)]
    [DataRow("relief", MapEvent.BattleTypes.Siege, true)]
    [DataRow("field", MapEvent.BattleTypes.FieldBattle, false)]
    public void SnapshotVictory_IsSiege_FollowsComponent_WhateverLiveTypeReads(
        string component, MapEvent.BattleTypes type, bool expectedIsSiege)
    {
        var player = Lord(ClanOf(null));
        Set(Campaign.Current, "MainParty", player);
        var battle = PutInBattle(player, null, component, type, BattleState.AttackerVictory);
        Assert.AreEqual(type, battle.EventType, "the bare battle does not have the type of this row");

        var snapshot = _adapter.SnapshotVictory(battle);

        Assert.IsNotNull(snapshot);
        Assert.AreEqual(expectedIsSiege, snapshot!.IsSiege);
    }
}
