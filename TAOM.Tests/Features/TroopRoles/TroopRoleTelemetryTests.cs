using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The counters behind the check lines (#1649): the damage hooks run off the main thread, so every count is one Interlocked
// add, and one mission's numbers never reach the next.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleTelemetryTests
{
    private readonly TroopRoleTelemetry _sut = new TroopRoleTelemetry();

    [TestMethod]
    public void CountBlow_CountsTheCall_TheChangedBlow_AndEachRuleThatChangedIt()
    {
        _sut.CountCall();
        _sut.CountBlow(DamageRules.Charge | DamageRules.Weak, changed: true);
        _sut.CountCall();
        _sut.CountBlow(DamageRules.Bonus, changed: true);
        _sut.CountCall();
        _sut.CountBlow(DamageRules.None, changed: false);

        var s = _sut.Snapshot();

        Assert.AreEqual(3, s.Calls);
        Assert.AreEqual(2, s.Scaled);
        Assert.AreEqual(1, s.Charge);
        Assert.AreEqual(1, s.Bonus);
        Assert.AreEqual(1, s.Weak);
        Assert.AreEqual(0, s.Might + s.Resist);
    }

    [TestMethod]
    public void CountBlow_CountsTheBlowsMightAndResistChanged_EachOnce_AndBothOnABlowThatHadBoth()
    {
        _sut.CountBlow(DamageRules.Might, changed: true);
        _sut.CountBlow(DamageRules.Resist, changed: true);
        _sut.CountBlow(DamageRules.Might | DamageRules.Resist | DamageRules.Charge, changed: true);
        _sut.CountBlow(DamageRules.None, changed: false);

        var s = _sut.Snapshot();

        Assert.AreEqual(2, s.Might);
        Assert.AreEqual(2, s.Resist);
        Assert.AreEqual(1, s.Charge);
        Assert.AreEqual(3, s.Scaled);
    }

    [TestMethod]
    public void CountWardRoll_CountsRolls_AndTheWardedOnes()
    {
        _sut.CountWardRoll(warded: true);
        _sut.CountWardRoll(warded: false);
        _sut.CountWardRoll(warded: false);

        var s = _sut.Snapshot();

        Assert.AreEqual(3, s.WardRolls);
        Assert.AreEqual(1, s.Warded);
    }

    [TestMethod]
    public void CountKnockdownRoll_CountsRolls_AndTheKnockdowns()
    {
        _sut.CountKnockdownRoll(knockedDown: true);
        _sut.CountKnockdownRoll(knockedDown: false);

        var s = _sut.Snapshot();

        Assert.AreEqual(2, s.KnockdownRolls);
        Assert.AreEqual(1, s.Knockdowns);
    }

    [TestMethod]
    public void CountPierced_Counts()
    {
        _sut.CountPierced();
        _sut.CountPierced();

        Assert.AreEqual(2, _sut.Snapshot().Pierced);
    }

    [TestMethod]
    public void CountPlaced_CountsPerSlot_AndIgnoresASlotOutOfRange()
    {
        _sut.CountPlaced(new object(), 0);
        _sut.CountPlaced(new object(), 2);
        _sut.CountPlaced(new object(), 2);
        _sut.CountPlaced(new object(), -1);
        _sut.CountPlaced(new object(), 999);

        var s = _sut.Snapshot();

        Assert.AreEqual(3, s.Placed);
        Assert.AreEqual(1, s.Slots[0]);
        Assert.AreEqual(0, s.Slots[1]);
        Assert.AreEqual(2, s.Slots[2]);
    }

    [TestMethod]
    public void CountPlaced_TheSameTroopAskedTwice_CountsOnce()
    {
        var troop = new object();

        _sut.CountPlaced(troop, 2);
        _sut.CountPlaced(troop, 2);
        _sut.CountRoutedBack(troop);

        var snapshot = _sut.Snapshot();
        Assert.AreEqual(1, snapshot.Placed);
        Assert.AreEqual(0, snapshot.RoutedBack);
    }

    [TestMethod]
    public void Reset_ForgetsTheTroopsItCounted()
    {
        var troop = new object();
        _sut.CountPlaced(troop, 2);

        _sut.Reset();
        _sut.CountPlaced(troop, 2);

        Assert.AreEqual(1, _sut.Snapshot().Placed);
    }

    [TestMethod]
    public void CountRoutedBack_Counts()
    {
        _sut.CountRoutedBack(new object());

        Assert.AreEqual(1, _sut.Snapshot().RoutedBack);
    }

    [TestMethod]
    public void NoteFormationGate_KeepsTheLastAnswer()
    {
        Assert.AreEqual(PlayerFormationGate.Unknown, _sut.Snapshot().FormationGate);

        _sut.NoteFormationGate(PlayerFormationGate.NotGeneral);
        _sut.NoteFormationGate(PlayerFormationGate.Open);

        Assert.AreEqual(PlayerFormationGate.Open, _sut.Snapshot().FormationGate);
    }

    [TestMethod]
    public void Counts_FromManyThreads_AreExact()
    {
        Parallel.For(0, 8, _ =>
        {
            for (var i = 0; i < 10000; i++)
            {
                _sut.CountCall();
                _sut.CountWardRoll(warded: i % 2 == 0);
                _sut.CountPlaced(new object(), 1);
            }
        });

        var s = _sut.Snapshot();

        Assert.AreEqual(80000, s.Calls);
        Assert.AreEqual(80000, s.WardRolls);
        Assert.AreEqual(40000, s.Warded);
        Assert.AreEqual(80000, s.Slots[1]);
    }

    [TestMethod]
    public void Reset_ZeroesEveryCount_SoOneMissionNeverReachesTheNext()
    {
        _sut.CountCall();
        _sut.CountBlow(DamageRules.Charge | DamageRules.Bonus | DamageRules.Weak | DamageRules.Might | DamageRules.Resist, changed: true);
        _sut.CountWardRoll(warded: true);
        _sut.CountKnockdownRoll(knockedDown: true);
        _sut.CountPierced();
        _sut.CountPlaced(new object(), 1);
        _sut.CountRoutedBack(new object());
        _sut.NoteFormationGate(PlayerFormationGate.NotBattle);

        _sut.Reset();

        var s = _sut.Snapshot();
        Assert.AreEqual(0, s.Calls + s.Scaled + s.Charge + s.Bonus + s.Weak + s.Might + s.Resist + s.WardRolls + s.Warded + s.KnockdownRolls + s.Knockdowns);
        Assert.AreEqual(0, s.Pierced + s.Placed + s.RoutedBack);
        Assert.AreEqual(0, s.Slots[1]);
        Assert.AreEqual(PlayerFormationGate.Unknown, s.FormationGate);
    }

    [TestMethod]
    public void CountKnock_CountStagger_CountFear_EachKeepItsOwnCount()
    {
        _sut.CountKnock();
        _sut.CountKnock();
        _sut.CountKnock();
        _sut.CountStaggerResist();
        _sut.CountFear();
        _sut.CountFear();

        var s = _sut.Snapshot();

        Assert.AreEqual(3, s.KnockResisted);
        Assert.AreEqual(1, s.StaggerResisted);
        Assert.AreEqual(2, s.FearResisted);
        Assert.AreEqual(0, s.Calls + s.Scaled + s.Resist + s.Dynamic);
    }

    [TestMethod]
    public void CountChargeHeld_CountsAndResets()
    {
        _sut.CountChargeHeld();
        _sut.CountChargeHeld();

        Assert.AreEqual(2, _sut.Snapshot().ChargesHeld);

        _sut.Reset();

        Assert.AreEqual(0, _sut.Snapshot().ChargesHeld);
    }

    [TestMethod]
    public void CountPoison_CountsMissilesAndBladesSeparately_AndResets()
    {
        _sut.CountPoison(blade: false);
        _sut.CountPoison(blade: false);
        _sut.CountPoison(blade: true);

        var s = _sut.Snapshot();
        Assert.AreEqual(2L, s.PoisonHits);
        Assert.AreEqual(1L, s.PoisonBlades);

        _sut.Reset();
        var after = _sut.Snapshot();
        Assert.AreEqual(0L, after.PoisonHits);
        Assert.AreEqual(0L, after.PoisonBlades);
    }

    [TestMethod]
    public void Reset_ZeroesTheResistanceCounts_SoOneMissionNeverReachesTheNext()
    {
        _sut.CountKnock();
        _sut.CountStaggerResist();
        _sut.CountFear();

        _sut.Reset();

        var s = _sut.Snapshot();
        Assert.AreEqual(0, s.KnockResisted + s.StaggerResisted + s.FearResisted);
    }

    [TestMethod]
    public void TheResistanceCounts_AreOneInterlockedAddEach_SoParallelCallsLoseNone()
    {
        System.Threading.Tasks.Parallel.For(0, 40000, i =>
        {
            _sut.CountKnock();
            if (i % 2 == 0)
                _sut.CountStaggerResist();
            if (i % 4 == 0)
                _sut.CountFear();
        });

        var s = _sut.Snapshot();

        Assert.AreEqual(40000, s.KnockResisted);
        Assert.AreEqual(20000, s.StaggerResisted);
        Assert.AreEqual(10000, s.FearResisted);
    }

    [TestMethod]
    public void Reset_ZeroesEveryNumericCountTheSnapshotExposes()
    {
        _sut.CountCall();
        _sut.CountBlow(DamageRules.Charge | DamageRules.Bonus | DamageRules.Weak | DamageRules.Might | DamageRules.Resist, changed: true);
        _sut.CountWardRoll(warded: true);
        _sut.CountKnockdownRoll(knockedDown: true);
        _sut.CountPierced();
        _sut.CountPlaced(new object(), 2);
        _sut.CountRoutedBack(new object());
        _sut.CountCrush();
        foreach (HoldMiss miss in Enum.GetValues(typeof(HoldMiss)))
            _sut.CountHoldMiss(miss);
        foreach (WallState state in Enum.GetValues(typeof(WallState)))
            _sut.CountWallMiss(state);
        foreach (RageMiss miss in Enum.GetValues(typeof(RageMiss)))
            _sut.CountRageMiss(miss);
        foreach (CareerMiss miss in Enum.GetValues(typeof(CareerMiss)))
            _sut.CountCareerMiss(miss);
        var counted = _sut.Snapshot();
        var filledByTelemetry = typeof(TroopRoleSnapshot).GetProperties().Where(p => p.PropertyType == typeof(long) && (long)p.GetValue(counted)! > 0).Select(p => p.Name).ToArray();

        _sut.Reset();

        var after = _sut.Snapshot();
        Assert.IsTrue(filledByTelemetry.Length == 31, "every counter the telemetry keeps was counted once (14, and the 17 reasons of #1737 to #1740): " + string.Join(",", filledByTelemetry));
        foreach (var property in typeof(TroopRoleSnapshot).GetProperties().Where(p => p.PropertyType == typeof(long) || p.PropertyType == typeof(double)))
            Assert.AreEqual(0d, Convert.ToDouble(property.GetValue(after)), property.Name + " survived Reset");
        CollectionAssert.AreEqual(new long[TroopRoleTelemetry.SlotCount], after.Slots);
    }

    [TestMethod]
    public void BeginMission_GivesEachMissionItsOwnKey_AndAResetKeepsTheSerial()
    {
        Assert.AreEqual("m1", _sut.BeginMission());
        Assert.AreEqual("m1", _sut.MissionKey);

        _sut.Reset();

        Assert.AreEqual("m1", _sut.MissionKey, "a reset at the mission end must not change the key the end lines are written under");
        Assert.AreEqual("m2", _sut.BeginMission());
    }

    // ---- the range probe of a longbowman (#1680): one soldier's range before and after the stat update at the gate ----

    [TestMethod]
    public void NoteRange_WithNoProbeYet_KeepsTheProbe_AndASnapshotCarriesItsFiveNumbers()
    {
        Assert.IsFalse(_sut.Snapshot().RangeProbed);
        Assert.IsTrue(_sut.WantsRangeProbe);

        _sut.NoteRange(before: 101.1f, after: 113.2f, percent: 12f, spreadSum: 0.01607f, missileSpeed: 79f);

        var s = _sut.Snapshot();
        Assert.IsTrue(s.RangeProbed);
        Assert.AreEqual(101.1f, s.RangeBefore);
        Assert.AreEqual(113.2f, s.RangeAfter);
        Assert.AreEqual(12f, s.RangePercent);
        Assert.AreEqual(0.01607f, s.RangeSpread);
        Assert.AreEqual(79f, s.RangeSpeed);
    }

    [TestMethod]
    public void NoteRange_AfterAProbeThatShowedAGain_KeepsIt_AndAsksForNoMore()
    {
        _sut.NoteRange(101.1f, 113.2f, 12f, 0.01607f, 79f);

        Assert.IsFalse(_sut.WantsRangeProbe, "one soldier whose range grew is the proof: the walk reads no further soldier");
        _sut.NoteRange(88.9f, 99.6f, 12f, 0.0182f, 75f);
        _sut.NoteRange(199.8f, 199.8f, 12f, 0.00759f, 108f);

        Assert.AreEqual(101.1f, _sut.Snapshot().RangeBefore);
    }

    // A soldier on his bow's speed floor (no gain owed) must not hide a later soldier who was owed a gain and got none:
    // the check reads the kept reading, and only the second one can make it fail.
    [TestMethod]
    public void NoteRange_AReadingThatWasOwedAGainAndGotNone_ReplacesAReadingOnTheSpeedFloor_AndIsKeptOverALaterOne()
    {
        _sut.NoteRange(199.8f, 199.8f, 12f, 0.00759f, 108f);

        _sut.NoteRange(101.1f, 101.1f, 12f, 0.01607f, 79f);
        _sut.NoteRange(194.2f, 194.2f, 12f, 0.0078f, 105f);
        _sut.NoteRange(88.9f, 88.9f, 12f, 0.0182f, 75f);

        var s = _sut.Snapshot();
        Assert.AreEqual(101.1f, s.RangeBefore);
        Assert.AreEqual(0.01607f, s.RangeSpread);
        Assert.IsTrue(_sut.WantsRangeProbe, "no gain was seen yet");
    }

    [TestMethod]
    public void NoteRange_AfterAProbeWithNoGain_KeepsLooking_AndTheFirstGainReplacesIt()
    {
        _sut.NoteRange(199.8f, 199.8f, 12f, 0.00759f, 108f);
        Assert.IsTrue(_sut.WantsRangeProbe, "a soldier on his bow's speed floor proves nothing about the others on the field");

        _sut.NoteRange(194.2f, 194.2f, 12f, 0.0078f, 105f);
        Assert.AreEqual(199.8f, _sut.Snapshot().RangeBefore, "of the soldiers with no gain the first stands");

        _sut.NoteRange(101.1f, 113.2f, 12f, 0.01607f, 79f);
        Assert.AreEqual(101.1f, _sut.Snapshot().RangeBefore);
        Assert.AreEqual(113.2f, _sut.Snapshot().RangeAfter);
        Assert.IsFalse(_sut.WantsRangeProbe);
    }

    [TestMethod]
    public void Reset_ClearsTheRangeProbe_SoOneMissionsSoldierNeverSpeaksForTheNext()
    {
        _sut.NoteRange(101.1f, 113.2f, 12f, 0.01607f, 79f);

        _sut.Reset();

        var s = _sut.Snapshot();
        Assert.IsFalse(s.RangeProbed);
        Assert.AreEqual(0f, s.RangeBefore);
        Assert.AreEqual(0f, s.RangeAfter);
        Assert.AreEqual(0f, s.RangePercent);
        Assert.AreEqual(0f, s.RangeSpread);
        Assert.AreEqual(0f, s.RangeSpeed);
        Assert.IsTrue(_sut.WantsRangeProbe);
    }
}
