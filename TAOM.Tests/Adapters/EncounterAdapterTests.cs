using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Adapters;

[TestClass]
[DoNotParallelize]
[TestCategory("RequiresGame")]
public class EncounterAdapterTests
{
    private BareMap _map = null!;
    private EncounterAdapter _adapter = null!;

    [TestInitialize]
    public void Setup()
    {
        _map = new BareMap();
        _adapter = new EncounterAdapter(Substitute.For<IModLogger>());
    }

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    [DataTestMethod]
    [DataRow("assault", MapEvent.BattleTypes.Siege, true)]
    [DataRow("assault", MapEvent.BattleTypes.SiegeOutside, false)]
    [DataRow("sally", MapEvent.BattleTypes.SallyOut, true)]
    [DataRow("relief", MapEvent.BattleTypes.SiegeOutside, false)]
    [DataRow("relief", MapEvent.BattleTypes.SallyOut, false)]
    [DataRow("field", MapEvent.BattleTypes.FieldBattle, false)]
    public void GetSitOutSnapshot_IsSiege_IsTheWallAssaultAndTheSallyOutOnly(
        string component, MapEvent.BattleTypes type, bool expectedIsSiege)
    {
        var player = Lord(ClanOf(null));
        Set(Campaign.Current, "MainParty", player);
        var battle = PutInBattle(player, null, component, type);
        Assert.AreEqual(type, battle.EventType, "the bare battle does not have the type of this row");

        var snapshot = _adapter.GetSitOutSnapshot();

        Assert.AreEqual<bool?>(expectedIsSiege, snapshot.IsSiege);
    }
}
