using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.WarChronicle.Ledger;

namespace TAOM.Tests.Features.WarChronicle.Ledger;

/// <summary>
/// The pairing rule behind <c>out=</c>: a siege is <c>taken</c> only when a map event of the siege ended with a
/// capturing win before the siege ended (the engine ends the siege inside the capture, before the owner changes),
/// and every other end is <c>lifted</c>.
/// </summary>
[TestClass]
public class SiegeLedgerServiceTests
{
    private readonly List<string> _lines = new List<string>();
    private SiegeLedgerService _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _lines.Clear();
        var snapshots = Substitute.For<IKingdomWarSnapshotAdapter>();
        snapshots.GetCampaignId().Returns("c1");
        snapshots.SetElapsedDay(30);
        var logger = Substitute.For<IModLogger>();
        logger.When(l => l.LogInfo(Arg.Any<string>())).Do(c => _lines.Add(c.Arg<string>()));
        _sut = new SiegeLedgerService(snapshots, logger);
    }

    private static SiegeLedgerFacts Fort(string id = "town_EW1")
    {
        var facts = SiegeLedgerFormatterTests.Full();
        facts.FortId = id;
        return facts;
    }

    private static SiegeLedgerFacts Battle(SiegeBattleKind kind, bool? besiegerWon, bool captures, string id = "town_EW1")
    {
        var facts = Fort(id);
        facts.Battle = kind;
        facts.BesiegerWon = besiegerWon;
        facts.CapturesFort = captures;
        return facts;
    }

    [TestMethod]
    public void LogStarted_WritesOneStartLineWithTheCampaignAndDay()
    {
        _sut.LogStarted(Fort());

        Assert.AreEqual(1, _lines.Count);
        StringAssert.StartsWith(_lines[0], "[WarLedger] v=1 t=siege cid=c1 day=30 ev=start f=town_EW1 ");
    }

    [TestMethod]
    public void LogStorm_WritesOneStormLine_AndNullWritesNothing()
    {
        _sut.LogStorm(null);
        _sut.LogStorm(Fort());

        Assert.AreEqual(1, _lines.Count);
        StringAssert.StartsWith(_lines[0], "[WarLedger] v=1 t=siege cid=c1 day=30 ev=storm f=town_EW1 ");
    }

    [TestMethod]
    public void LogArmyEnded_WritesOneArmyLine_AndNullWritesNothing()
    {
        _sut.LogArmyEnded(null);
        _sut.LogArmyEnded(SiegeLedgerFormatterTests.Army());

        Assert.AreEqual(1, _lines.Count);
        StringAssert.StartsWith(_lines[0], "[WarLedger] v=1 t=army cid=c1 day=30 ev=end k=empire_s ");
    }

    [TestMethod]
    public void LogStorm_DoesNotChangeTheTakenOrLiftedVerdict()
    {
        _sut.LogStorm(Battle(SiegeBattleKind.Assault, true, captures: true));
        _sut.LogEnded(Fort());

        StringAssert.Contains(_lines.Last(), " out=lifted ");
    }

    [TestMethod]
    public void LogEnded_AfterACapturingWin_IsTaken()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Assault, true, captures: true));
        _sut.LogEnded(Fort());

        StringAssert.Contains(_lines[1], " ev=end ");
        StringAssert.Contains(_lines[1], " out=taken ");
    }

    [TestMethod]
    public void LogEnded_WithNoBattleAtAll_IsLifted()
    {
        // Besieger army destroyed, peace, the besiegers leaving: the engine ends the siege with no map event of it.
        _sut.LogEnded(Fort());

        StringAssert.Contains(_lines[0], " out=lifted ");
    }

    [TestMethod]
    public void LogEnded_AfterTheGarrisonWonAnAssault_IsLifted()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Assault, false, captures: false));
        _sut.LogEnded(Fort());

        StringAssert.Contains(_lines[1], " out=lifted ");
    }

    [TestMethod]
    public void LogEnded_AfterAReliefArmyWon_IsLifted()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Relief, false, captures: false));
        _sut.LogEnded(Fort());

        StringAssert.Contains(_lines[1], " out=lifted ");
    }

    [TestMethod]
    public void LogEnded_AfterTheBesiegersBeatASallyingGarrison_IsTaken()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Sally, true, captures: true));
        _sut.LogEnded(Fort());

        StringAssert.Contains(_lines[1], " out=taken ");
    }

    [TestMethod]
    public void LogEnded_ACaptureOfAnotherFort_DoesNotMakeThisOneTaken()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Assault, true, captures: true, id: "castle_X"));
        _sut.LogEnded(Fort("town_EW1"));

        StringAssert.Contains(_lines[1], " out=lifted ");
    }

    [TestMethod]
    public void LogEnded_ConsumesTheCapture_SoTheNextSiegeOfTheFortStartsClean()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Assault, true, captures: true));
        _sut.LogEnded(Fort());
        _sut.LogEnded(Fort());

        StringAssert.Contains(_lines[2], " out=lifted ");
    }

    [TestMethod]
    public void LogStarted_DropsACaptureThatNoSiegeEndConsumed()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Assault, true, captures: true));
        _sut.LogStarted(Fort());
        _sut.LogEnded(Fort());

        StringAssert.Contains(_lines[2], " out=lifted ");
    }

    [TestMethod]
    public void ResetForNewSession_DropsAPendingCapture()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Assault, true, captures: true));
        _sut.ResetForNewSession();
        _sut.LogEnded(Fort());

        StringAssert.Contains(_lines[1], " out=lifted ");
    }

    [TestMethod]
    public void LogBattle_Assault_WritesTheTypeAndWinner()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Assault, false, captures: false));

        Assert.AreEqual(1, _lines.Count);
        StringAssert.Contains(_lines[0], " type=assault win=def ");
    }

    [TestMethod]
    public void LogBattle_OtherKindOrNoWinner_WritesNoLine()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Other, true, captures: false));
        _sut.LogBattle(Battle(SiegeBattleKind.Assault, null, captures: false));

        Assert.AreEqual(0, _lines.Count);
    }

    [TestMethod]
    public void LogBattle_ACapturingBattleOfAKindWithNoLine_StillMarksTheFortTaken()
    {
        _sut.LogBattle(Battle(SiegeBattleKind.Other, true, captures: true));
        _sut.LogEnded(Fort());

        Assert.AreEqual(1, _lines.Count);
        StringAssert.Contains(_lines[0], " out=taken ");
    }

    [TestMethod]
    public void NullFacts_WriteNothingAndDoNotThrow()
    {
        _sut.LogStarted(null);
        _sut.LogBattle(null);
        _sut.LogEnded(null);

        Assert.AreEqual(0, _lines.Count);
    }

    [TestMethod]
    public void AFortWithNoId_IsNeverTaken_AndWritesNa()
    {
        var noId = Battle(SiegeBattleKind.Assault, true, captures: true);
        noId.FortId = null;
        _sut.LogBattle(noId);
        _sut.LogEnded(noId);

        StringAssert.Contains(_lines[1], " f=na ");
        StringAssert.Contains(_lines[1], " out=lifted ");
    }
}
