using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Adapters;

/// <summary>The engine's rewrite of the live battle type that the readers of #1701 work around, run on the engine's own code.</summary>
[TestClass]
[DoNotParallelize]
[TestCategory("RequiresGame")]
public class SiegeBattleTypeRewriteTests
{
    private BareMap _map = null!;

    [TestInitialize]
    public void Setup() => _map = new BareMap();

    [TestCleanup]
    public void Cleanup() => _map.Dispose();

    [TestMethod]
    public void Assault_ReadsSiegeOutside_WhenAReliefPartyJoinsTheDefenders()
    {
        var assault = BattleComponent("assault", MapEvent.BattleTypes.Siege);

        assault.OnAddInvolvedParty(Joined(Lord(ClanOf(null))), BattleSideEnum.Defender);

        Assert.AreEqual(MapEvent.BattleTypes.SiegeOutside, assault.GetBattleType());
    }

    [TestMethod]
    public void ReliefBattle_ReadsSallyOut_WhenTheGarrisonJoinsTheAttackers()
    {
        var relief = BattleComponent("relief", MapEvent.BattleTypes.SiegeOutside);
        var owner = ClanOf(null);
        var garrison = Lord(owner, Fort(owner));
        Set(garrison, "IsGarrison", true);

        relief.OnAddInvolvedParty(Joined(garrison), BattleSideEnum.Attacker);

        Assert.AreEqual(MapEvent.BattleTypes.SallyOut, relief.GetBattleType());
    }

    private static MapEventParty Joined(MobileParty party)
    {
        var joined = Bare<MapEventParty>();
        Set(joined, "Party", party.Party);
        return joined;
    }
}
