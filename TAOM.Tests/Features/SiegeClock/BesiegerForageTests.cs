using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Siege;
using TAOM.Features.CoopInterop;
using TAOM.Features.SiegeClock;
using static TAOM.Tests.Infrastructure.BareMap;

namespace TAOM.Tests.Features.SiegeClock;

[TestClass]
[TestCategory("RequiresGame")]
public class BesiegerForageTests
{
    private IPlayerControlQuery _players = null!;
    private MobileParty _lord = null!;

    [TestInitialize]
    public void Setup()
    {
        _players = Substitute.For<IPlayerControlQuery>();
        _players.OfParty(Arg.Any<MobileParty>()).Returns(PlayerControl.NotPlayer);
        _players.OfClan(Arg.Any<Clan>()).Returns(PlayerControl.NotPlayer);
        _lord = Lord(ClanOf(Realm()));
        Set(_lord, "_besiegerCamp", Bare<BesiegerCamp>());
        Set(_lord, "IsLordParty", true);
        Lead(_lord, Bare<Hero>());
    }

    private static void Lead(MobileParty party, Hero? leader)
    {
        var component = Bare<LordPartyComponent>();
        Set(component, "_leader", leader);
        Set(party, "_partyComponent", component);
    }

    private bool Applies() => BesiegerForage.Applies(_lord, _players);

    [TestMethod]
    public void Applies_AnAiLordInACamp_Forages() => Assert.IsTrue(Applies());

    [TestMethod]
    public void Applies_NoPartyOrNoCamp_DoesNotForage()
    {
        Assert.IsFalse(BesiegerForage.Applies(null, _players));

        Set(_lord, "_besiegerCamp", null);

        Assert.IsFalse(Applies());
    }

    [TestMethod]
    public void Applies_NoLordParty_DoesNotForage()
    {
        Set(_lord, "IsLordParty", false);

        Assert.IsFalse(Applies());
    }

    [TestMethod]
    public void Applies_NoLeader_DoesNotForage()
    {
        Lead(_lord, null);

        Assert.IsFalse(Applies());
    }

    [DataTestMethod]
    [DataRow(PlayerControl.Player)]
    [DataRow(PlayerControl.Unknown)]
    public void Applies_AnythingButAnAiPartyAndAnAiClan_DoesNotForage(PlayerControl control)
    {
        _players.OfParty(_lord).Returns(control);
        Assert.IsFalse(Applies(), "the party");

        _players.OfParty(_lord).Returns(PlayerControl.NotPlayer);
        _players.OfClan(_lord.ActualClan).Returns(control);
        Assert.IsFalse(Applies(), "the clan");
    }
}
