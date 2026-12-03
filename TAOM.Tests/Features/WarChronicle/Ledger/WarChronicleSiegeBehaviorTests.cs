using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.WarChronicle;
using TAOM.Features.WarChronicle.Ledger;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.WarChronicle.Ledger;

/// <summary>
/// The siege lines follow the ledger's authority rule (<c>WarChronicleBehavior.HandleKingdomDestroyed</c>): only the
/// authority writes. The behavior is built inline per campaign like its siblings, because its constructor resets the
/// pending-capture state of <see cref="SiegeLedgerService"/>.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class WarChronicleSiegeBehaviorTests
{
    private readonly List<string> _lines = new List<string>();
    private readonly List<string> _warnings = new List<string>();
    private SiegeLedgerService _ledger = null!;
    private ICoopSessionProvider _coop = null!;
    private WarChronicleSiegeBehavior _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _lines.Clear();
        _warnings.Clear();
        var snapshots = Substitute.For<IKingdomWarSnapshotAdapter>();
        snapshots.GetCampaignId().Returns("c1");
        snapshots.SetElapsedDay(5);
        var logger = Substitute.For<IModLogger>();
        logger.When(l => l.LogInfo(Arg.Any<string>())).Do(c => _lines.Add(c.Arg<string>()));
        logger.When(l => l.LogWarning(Arg.Any<string>())).Do(c => _warnings.Add(c.Arg<string>()));
        _ledger = new SiegeLedgerService(snapshots, logger);
        _coop = Substitute.For<ICoopSessionProvider>();
        _coop.IsAuthority.Returns(true);
        _sut = new WarChronicleSiegeBehavior(_ledger, _coop, logger);
    }

    private static SiegeLedgerFacts Battle()
    {
        var battle = SiegeLedgerFormatterTests.Full();
        battle.Battle = SiegeBattleKind.Assault;
        battle.BesiegerWon = true;
        battle.CapturesFort = true;
        return battle;
    }

    [TestMethod]
    public void Run_OnTheAuthority_WritesStartBattleAndEnd_InThatOrder()
    {
        _sut.Run("start", SiegeLedgerFormatterTests.Full, _ledger.LogStarted);
        _sut.Run("battle", Battle, _ledger.LogBattle);
        _sut.Run("end", SiegeLedgerFormatterTests.Full, _ledger.LogEnded);

        Assert.AreEqual(3, _lines.Count);
        StringAssert.Contains(_lines[0], " ev=start ");
        StringAssert.Contains(_lines[1], " ev=battle ");
        StringAssert.Contains(_lines[2], " ev=end ");
        StringAssert.Contains(_lines[2], " out=taken ");
    }

    [TestMethod]
    public void Run_StormAndArmy_OnTheAuthority_WriteTheirLines()
    {
        _sut.Run("storm", SiegeLedgerFormatterTests.Full, _ledger.LogStorm);
        _sut.Run("army", SiegeLedgerFormatterTests.Army, _ledger.LogArmyEnded);

        Assert.AreEqual(2, _lines.Count);
        StringAssert.Contains(_lines[0], " t=siege ");
        StringAssert.Contains(_lines[0], " ev=storm ");
        StringAssert.Contains(_lines[1], " t=army ");
    }

    [TestMethod]
    public void Run_ArmyOnANonAuthority_ReadsNothing_AndAThrowingReadIsAWarning()
    {
        var reads = 0;
        _coop.IsAuthority.Returns(false);
        _sut.Run("army", () => { reads++; return SiegeLedgerFormatterTests.Army(); }, _ledger.LogArmyEnded);
        _coop.IsAuthority.Returns(true);
        _sut.Run("army", () => { throw new InvalidOperationException("boom"); }, _ledger.LogArmyEnded);

        Assert.AreEqual(0, reads);
        Assert.AreEqual(0, _lines.Count);
        Assert.AreEqual(1, _warnings.Count);
        StringAssert.Contains(_warnings[0], "army");
    }

    [TestMethod]
    public void Run_OnANonAuthority_WritesNothingAndReadsNothing()
    {
        _coop.IsAuthority.Returns(false);
        var reads = 0;

        _sut.Run("start", () => { reads++; return SiegeLedgerFormatterTests.Full(); }, _ledger.LogStarted);

        Assert.AreEqual(0, _lines.Count);
        Assert.AreEqual(0, reads);
    }

    [TestMethod]
    public void Run_WhenTheEngineReadThrows_IsAWarning_NeverAnExceptionInTheCampaignEvent()
    {
        _sut.Run("start", () => throw new InvalidOperationException("boom"), _ledger.LogStarted);

        Assert.AreEqual(0, _lines.Count);
        Assert.AreEqual(1, _warnings.Count);
        StringAssert.Contains(_warnings[0], "InvalidOperationException");
    }

    [TestMethod]
    public void TheBehavior_SavesNothing()
    {
        var store = Substitute.For<TaleWorlds.CampaignSystem.IDataStore>();

        _sut.SyncData(store);

        Assert.AreEqual(0, store.ReceivedCalls().Count());
    }

    [TestMethod]
    public void TheBehavior_ReadsTheCaptureFromMapEventEnded_NotFromSiegeCompleted()
    {
        var src = RepoPaths.ReadSource("Main/Features/WarChronicle/Ledger/WarChronicleSiegeBehavior.cs", stripComments: true);

        Assert.IsFalse(src.Contains("SiegeCompletedEvent"),
            "KingdomManager's SiegeCompleted listener is newer than a behavior's and ends the siege before this one runs: "
            + "the capture is read from MapEventEnded, which fires before it.");
        Assert.IsTrue(src.Contains("MapEventEnded"));
    }

    [TestMethod]
    public void Module_BuildsTheSiegeBehaviorInlineAsADeclarationFactory_ExactlyOnce()
    {
        var module = RepoPaths.ReadSource("Main/Features/WarChronicle/WarChronicleModule.cs", stripComments: true);
        var inline = new Regex(@"CampaignBehaviorDecl\.Of\(\s*\w+\s*=>\s*new\s+(Ledger\.)?WarChronicleSiegeBehavior\(");
        var any = new Regex(@"new\s+(Ledger\.)?WarChronicleSiegeBehavior\(");

        Assert.AreEqual(1, inline.Matches(module).Count);
        Assert.AreEqual(1, any.Matches(module).Count);

        var offenders = RepoPaths.CSharpFiles()
            .Where(p => !p.EndsWith("WarChronicleModule.cs", StringComparison.OrdinalIgnoreCase)
                        && !p.EndsWith("WarChronicleSiegeBehavior.cs", StringComparison.OrdinalIgnoreCase))
            .Where(p => RepoPaths.MentionsOutsideComments(p, "WarChronicleSiegeBehavior", wholeWord: true))
            .ToList();
        Assert.AreEqual(0, offenders.Count, string.Join(", ", offenders));
    }

    [TestMethod]
    public void ANewCampaignsBehavior_ForgetsACaptureThatTheLastCampaignLeftPending()
    {
        _sut.Run("battle", Battle, _ledger.LogBattle);
        var next = new WarChronicleSiegeBehavior(_ledger, _coop, Substitute.For<IModLogger>());

        next.Run("end", SiegeLedgerFormatterTests.Full, _ledger.LogEnded);

        StringAssert.Contains(_lines.Last(), " out=lifted ");
    }

    [TestMethod]
    public void MapEventStarted_ReachesTheStormReader_AndArmyDispersedTheArmyReader()
    {
        var src = RepoPaths.ReadSource("Main/Features/WarChronicle/Ledger/WarChronicleSiegeBehavior.cs", stripComments: true);

        StringAssert.Contains(src, "CampaignEvents.MapEventStarted.AddNonSerializedListener(this, OnMapEventStarted);");
        StringAssert.Matches(src, new Regex(
            @"void OnMapEventStarted\(MapEvent \w+, PartyBase \w+, PartyBase \w+\) =>\s*Run\(""storm"", \(\) => SiegeLedgerReader\.ReadStorm\(\w+\), _ledger\.LogStorm\);"));
        StringAssert.Contains(src, "CampaignEvents.ArmyDispersed.AddNonSerializedListener(this, OnArmyDispersed);");
        StringAssert.Matches(src, new Regex(
            @"void OnArmyDispersed\(Army \w+, Army\.ArmyDispersionReason \w+, bool \w+\) =>\s*Run\(""army"", \(\) => ArmyLedgerReader\.ReadDispersed\(\w+, \w+\), _ledger\.LogArmyEnded\);"));
    }

    [DataTestMethod]
    [DataRow("OnSiegeEventStartedEvent", "OnSiegeStarted", "ReadStarted", "LogStarted")]
    [DataRow("OnSiegeEventEndedEvent", "OnSiegeEnded", "ReadEnded", "LogEnded")]
    [DataRow("MapEventEnded", "OnMapEventEnded", "ReadBattle", "LogBattle")]
    public void EachEngineEvent_ReachesItsOwnReaderAndLine(string engineEvent, string handler, string read, string write)
    {
        var src = RepoPaths.ReadSource("Main/Features/WarChronicle/Ledger/WarChronicleSiegeBehavior.cs", stripComments: true);

        StringAssert.Contains(src, $"CampaignEvents.{engineEvent}.AddNonSerializedListener(this, {handler});");
        StringAssert.Matches(src, new Regex(
            $@"void {handler}\(\w+ \w+\) =>\s*Run\(""\w+"", \(\) => SiegeLedgerReader\.{read}\(\w+\), _ledger\.{write}\);"));
    }
}
