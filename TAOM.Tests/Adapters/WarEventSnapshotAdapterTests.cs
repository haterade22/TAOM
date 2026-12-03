using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.Core;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Adapters;

[TestClass]
[DoNotParallelize]
[TestCategory("RequiresGame")]
public class WarEventSnapshotAdapterTests
{
    private BareMap _map = null!;
    private WarEventSnapshotAdapter _adapter = null!;

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _adapter = new WarEventSnapshotAdapter(
            Substitute.For<IPlayerContextAdapter>(),
            Substitute.For<IModLogger>(),
            Substitute.For<IPlayerControlQuery>());
    }

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    [DataTestMethod]
    [DataRow("assault", MapEvent.BattleTypes.Siege, false)]
    [DataRow("assault", MapEvent.BattleTypes.SiegeOutside, true)]
    [DataRow("sally", MapEvent.BattleTypes.SallyOut, false)]
    [DataRow("relief", MapEvent.BattleTypes.SiegeOutside, true)]
    [DataRow("relief", MapEvent.BattleTypes.SallyOut, true)]
    [DataRow("relief", MapEvent.BattleTypes.Siege, true)]
    [DataRow("field", MapEvent.BattleTypes.FieldBattle, true)]
    [DataRow("raid", MapEvent.BattleTypes.Raid, true)]
    public void FromMapEvent_IsValidBattleType_CountsReliefBattlesWhateverLiveTypeReads(
        string component, MapEvent.BattleTypes type, bool expectedValid)
    {
        var battle = Battle(component, type, BattleState.AttackerVictory);
        Assert.AreEqual(type, battle.EventType, "the bare battle does not have the type of this row");

        var snapshot = _adapter.FromMapEvent(battle);

        Assert.IsNotNull(snapshot);
        Assert.AreEqual(expectedValid, snapshot!.IsValidBattleType);
    }
}
