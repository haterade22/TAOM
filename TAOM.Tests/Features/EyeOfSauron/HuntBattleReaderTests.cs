using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.Core;
using TAOM.Features.EyeOfSauron;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.EyeOfSauron;

[TestClass]
[DoNotParallelize]
[TestCategory("RequiresGame")]
public class HuntBattleReaderTests
{
    private BareMap _map = null!;

    [TestInitialize]
    public void Setup() => _map = new BareMap();

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    [DataTestMethod]
    [DataRow("assault", MapEvent.BattleTypes.Siege, DeedKind.Assault)]
    [DataRow("assault", MapEvent.BattleTypes.SiegeOutside, DeedKind.Assault)]
    [DataRow("sally", MapEvent.BattleTypes.SallyOut, DeedKind.SallyOrOutside)]
    [DataRow("relief", MapEvent.BattleTypes.SiegeOutside, DeedKind.SallyOrOutside)]
    [DataRow("relief", MapEvent.BattleTypes.SallyOut, DeedKind.SallyOrOutside)]
    [DataRow("relief", MapEvent.BattleTypes.Siege, DeedKind.SallyOrOutside)]
    [DataRow("field", MapEvent.BattleTypes.FieldBattle, DeedKind.Field)]
    public void Summarize_Kind_FollowsComponent_WhateverLiveTypeReads(
        string component, MapEvent.BattleTypes type, DeedKind expectedKind)
    {
        var battle = Battle(component, type, BattleState.AttackerVictory);
        Assert.AreEqual(type, battle.EventType, "the bare battle does not have the type of this row");

        var summary = HuntBattleReader.Summarize(battle, hunterPartyId: null);

        Assert.AreEqual(expectedKind, summary.Kind);
    }
}
