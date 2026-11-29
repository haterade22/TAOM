using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The counts and the check line of morale sway (#1652 slices 5 and 6). The hooks run on any thread, so each count is one Interlocked add; the
// line is plain numbers in, so its pass shape and both skip shapes are pinned with a fake outcome log. The manifest the main session writes
// reads these exact detail strings.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SwayChecksTests
{
    private const string Key = "m5";

    private IOutcomeLog _log = null!;

    [TestInitialize]
    public void Setup() => _log = Substitute.For<IOutcomeLog>();

    private static TroopRoleSnapshot Swayed() => new TroopRoleSnapshot
    {
        SwayConfigured = true,
        SwayDeaths = 31,
        DriftVisits = 240,
        DriftSum = -12.46,
        LeaderPasses = 1,
        Shaken = 87,
        RageBlows = 19,
        DriftSlowestMs = 0.1234,
        DriftTotalMs = 4.56,
    };

    [TestMethod]
    public void Id_IsAValidOutcomeId()
    {
        Assert.AreEqual("taom.troop-roles.sway", TroopRoleChecks.SwayId);
        Assert.IsTrue(OutcomeLog.IsValidId(TroopRoleChecks.SwayId), "an invalid id is counted as an error and writes no line");
    }

    [TestMethod]
    public void Sway_DeathsAndDrift_PassWithEveryCountAndTheTiming()
    {
        TroopRoleChecks.Sway(_log, Key, Swayed());

        _log.Received(1).Pass(TroopRoleChecks.SwayId, Key,
            "deaths=31 drift_visits=240 drift_sum=-12.5 leader_passes=1 shaken=87 rage_blows=19 drift_slowest_ms=0.123 drift_total_ms=4.6");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Sway_DeathsAlone_Pass()
    {
        TroopRoleChecks.Sway(_log, Key, new TroopRoleSnapshot { SwayConfigured = true, SwayDeaths = 2 });

        _log.Received(1).Pass(TroopRoleChecks.SwayId, Key, "deaths=2 drift_visits=0 drift_sum=0.0 leader_passes=0 shaken=0 rage_blows=0 drift_slowest_ms=0.000 drift_total_ms=0.0");
    }

    [TestMethod]
    public void Sway_DriftAlone_Pass()
    {
        TroopRoleChecks.Sway(_log, Key, new TroopRoleSnapshot { SwayConfigured = true, DriftVisits = 5, DriftSum = 1.26 });

        _log.Received(1).Pass(TroopRoleChecks.SwayId, Key, Arg.Is<string>(s => s.StartsWith("deaths=0 drift_visits=5 drift_sum=1.3 ")));
    }

    [TestMethod]
    public void Sway_ALeaderPassOrARageWithNoDeathsOrDrift_StillPasses()
    {
        TroopRoleChecks.Sway(_log, Key, new TroopRoleSnapshot { SwayConfigured = true, LeaderPasses = 1, Shaken = 4 });
        TroopRoleChecks.Sway(_log, "m6", new TroopRoleSnapshot { SwayConfigured = true, RageBlows = 3 });

        _log.Received(1).Pass(TroopRoleChecks.SwayId, Key, Arg.Any<string>());
        _log.Received(1).Pass(TroopRoleChecks.SwayId, "m6", Arg.Any<string>());
    }

    [TestMethod]
    public void Sway_NoCultureInTheDataHasARow_SkipsWithNoSway()
    {
        TroopRoleChecks.Sway(_log, Key, new TroopRoleSnapshot());

        _log.Received(1).Skip(TroopRoleChecks.SwayId, Key, "reason=no-sway");
        Assert.AreEqual(1, _log.ReceivedCalls().Count());
    }

    [TestMethod]
    public void Sway_RowsInTheDataButNothingChanged_SkipsWithNone()
    {
        TroopRoleChecks.Sway(_log, Key, new TroopRoleSnapshot { SwayConfigured = true });

        _log.Received(1).Skip(TroopRoleChecks.SwayId, Key, "reason=none");
    }

    [TestMethod]
    public void Sway_ATinyNegativeSum_ShowsAsZero_NotAsMinusZero()
    {
        TroopRoleChecks.Sway(_log, Key, new TroopRoleSnapshot { SwayConfigured = true, DriftVisits = 1, DriftSum = -0.04 });

        _log.Received(1).Pass(TroopRoleChecks.SwayId, Key, Arg.Is<string>(s => s.Contains("drift_sum=0.0 ")));
    }

    [TestMethod]
    public void Sway_TheNumbersAreWrittenWithAPointWhateverTheCulture()
    {
        var before = System.Threading.Thread.CurrentThread.CurrentCulture;
        System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        try
        {
            TroopRoleChecks.Sway(_log, Key, Swayed());
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = before;
        }

        _log.Received(1).Pass(TroopRoleChecks.SwayId, Key, Arg.Is<string>(s => s.Contains("drift_sum=-12.5 ") && s.Contains("drift_slowest_ms=0.123 ")));
    }

    [TestMethod]
    public void AtMissionEnd_WritesTheSwayLine_AfterTheResistLine_AndBeforeTheAuraLine()
    {
        TroopRoleChecks.AtMissionEnd(_log, Key, live: true, Swayed(), i => "S" + i);

        _log.Received(1).Pass(TroopRoleChecks.SwayId, Key, Arg.Any<string>());
        var ids = _log.ReceivedCalls().Select(c => (string)c.GetArguments()[0]!).ToList();
        Assert.AreEqual(TroopRoleChecks.ResistId, ids[ids.Count - 5]);
        Assert.AreEqual(TroopRoleChecks.SwayId, ids[ids.Count - 4]);
        Assert.AreEqual(TroopRoleChecks.AuraId, ids[ids.Count - 3]);
        Assert.AreEqual(TroopRoleChecks.PoisonId, ids[ids.Count - 2]);
        Assert.AreEqual(TroopRoleChecks.SpearId, ids[ids.Count - 1]);
    }

    [TestMethod]
    public void AtMissionEnd_ShutGate_WritesNoSwayLine()
    {
        TroopRoleChecks.AtMissionEnd(_log, Key, live: false, Swayed(), i => "S" + i);

        Assert.AreEqual(0, _log.ReceivedCalls().Count());
    }
}

[TestClass]
public class SwayTelemetryTests
{
    private readonly TroopRoleTelemetry _sut = new TroopRoleTelemetry();

    [TestMethod]
    public void Snapshot_Fresh_HasNoSwayCounts()
    {
        var s = _sut.Snapshot();

        Assert.AreEqual(0, s.SwayDeaths + s.DriftVisits + s.LeaderPasses + s.Shaken + s.RageBlows);
        Assert.AreEqual(0d, s.DriftSum);
        Assert.AreEqual(0d, s.DriftSlowestMs + s.DriftTotalMs);
    }

    [TestMethod]
    public void CountSwayDeath_LeaderPass_Shaken_EachCountOne()
    {
        _sut.CountSwayDeath();
        _sut.CountSwayDeath();
        _sut.CountLeaderPass();
        _sut.CountShaken();
        _sut.CountShaken();
        _sut.CountShaken();

        var s = _sut.Snapshot();

        Assert.AreEqual(2, s.SwayDeaths);
        Assert.AreEqual(1, s.LeaderPasses);
        Assert.AreEqual(3, s.Shaken);
    }

    [TestMethod]
    public void CountDriftVisit_CountsTheSoldier_AndAddsTheSignedChange()
    {
        _sut.CountDriftVisit(1.5f);
        _sut.CountDriftVisit(-0.75f);
        _sut.CountDriftVisit(-2f);

        var s = _sut.Snapshot();

        Assert.AreEqual(3, s.DriftVisits);
        Assert.AreEqual(-1.25, s.DriftSum, 0.002);
    }

    [TestMethod]
    public void CountDriftVisit_AChangeThatIsNotANumber_CountsNothing()
    {
        _sut.CountDriftVisit(float.NaN);
        _sut.CountDriftVisit(float.PositiveInfinity);

        Assert.AreEqual(0, _sut.Snapshot().DriftVisits);
        Assert.AreEqual(0d, _sut.Snapshot().DriftSum);
    }

    [TestMethod]
    public void CountBlow_ARageBlow_CountsRageBlows_AndTheBlowAsScaled()
    {
        _sut.CountBlow(DamageRules.Rage, changed: true);
        _sut.CountBlow(DamageRules.Rage | DamageRules.Might, changed: true);
        _sut.CountBlow(DamageRules.Might, changed: true);

        var s = _sut.Snapshot();

        Assert.AreEqual(2, s.RageBlows);
        Assert.AreEqual(2, s.Might, "the might rule is counted by its own flag, beside the rage");
        Assert.AreEqual(3, s.Scaled);
    }

    [TestMethod]
    public void NoteSwayFrame_KeepsTheSlowestAndTheTotal_InMilliseconds()
    {
        var perMs = System.Diagnostics.Stopwatch.Frequency / 1000.0;
        _sut.NoteSwayFrame((long)(perMs * 0.5));
        _sut.NoteSwayFrame((long)(perMs * 2.0));
        _sut.NoteSwayFrame((long)(perMs * 1.0));

        var s = _sut.Snapshot();

        Assert.AreEqual(2.0, s.DriftSlowestMs, 0.01);
        Assert.AreEqual(3.5, s.DriftTotalMs, 0.01);
    }

    [TestMethod]
    public void Reset_ClearsEverySwayCount()
    {
        _sut.CountSwayDeath();
        _sut.CountLeaderPass();
        _sut.CountShaken();
        _sut.CountDriftVisit(2f);
        _sut.CountBlow(DamageRules.Rage, changed: true);
        _sut.NoteSwayFrame(1000);

        _sut.Reset();

        var s = _sut.Snapshot();
        Assert.AreEqual(0, s.SwayDeaths + s.DriftVisits + s.LeaderPasses + s.Shaken + s.RageBlows);
        Assert.AreEqual(0d, s.DriftSum + s.DriftSlowestMs + s.DriftTotalMs);
    }

    [TestMethod]
    public void Counts_FromManyThreads_AreExact()
    {
        Parallel.For(0, 8, _ =>
        {
            for (var i = 0; i < 1000; i++)
            {
                _sut.CountSwayDeath();
                _sut.CountShaken();
                _sut.CountDriftVisit(0.5f);
            }
        });

        var s = _sut.Snapshot();

        Assert.AreEqual(8000, s.SwayDeaths);
        Assert.AreEqual(8000, s.Shaken);
        Assert.AreEqual(8000, s.DriftVisits);
        Assert.AreEqual(4000d, s.DriftSum, 0.5);
    }
}
