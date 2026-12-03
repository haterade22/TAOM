using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.CampaignSystem.Siege;
using TAOM.Features.SiegeClock;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.SiegeClock;

[TestClass]
[TestCategory("RequiresGame")]
public class TownRationFactsTests
{
    [TestMethod]
    public void From_ACastleOrATownInPeace_GetsNoRation()
    {
        var castle = Fort(ClanOf(Realm()), castle: true);
        castle.SiegeEvent = Bare<SiegeEvent>();

        Assert.IsFalse(TownRationFacts.From(castle.Town, 45).Applies, "a besieged castle");
        Assert.IsFalse(TownRationFacts.From(Fort(ClanOf(Realm())).Town, 45).Applies, "a town in peace");
        Assert.IsFalse(TownRationFacts.From(null, 45).Applies);
    }
}
