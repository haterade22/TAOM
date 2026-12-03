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
public class AiBesiegerTests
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

    private bool IsAiBesieger() => AiBesieger.Is(_lord, _players);

    [TestMethod]
    public void Is_AnAiLordInACamp() => Assert.IsTrue(IsAiBesieger());

    [TestMethod]
    public void Is_NotANullPartyOrAPartyWithNoCamp()
    {
        Assert.IsFalse(AiBesieger.Is(null, _players));

        Set(_lord, "_besiegerCamp", null);

        Assert.IsFalse(IsAiBesieger());
    }

    [TestMethod]
    public void Is_NotAPartyThatIsNoLordParty()
    {
        Set(_lord, "IsLordParty", false);

        Assert.IsFalse(IsAiBesieger());
    }

    [TestMethod]
    public void Is_NotAPartyWithNoLeader()
    {
        Lead(_lord, null);

        Assert.IsFalse(IsAiBesieger());
    }

    [DataTestMethod]
    [DataRow(PlayerControl.Player)]
    [DataRow(PlayerControl.Unknown)]
    public void Is_NotAPlayersPartyAndNotAPlayersClan(PlayerControl control)
    {
        _players.OfParty(_lord).Returns(control);
        Assert.IsFalse(IsAiBesieger(), "the party");

        _players.OfParty(_lord).Returns(PlayerControl.NotPlayer);
        _players.OfClan(_lord.ActualClan).Returns(control);
        Assert.IsFalse(IsAiBesieger(), "the clan");
    }
}
