using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;

// Hearten scheduler (#1760): full-interval wait from battle start with slot stagger, O(1) between-roll skip,
// single roll after a stall, dead-leader pruning and Clear.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class HeartenSchedulerTests
{
    private const float Delta = 0.0001f;

    private readonly HeartenScheduler<object> _sut = new HeartenScheduler<object>();
    private readonly List<object> _due = new List<object>();

    [TestMethod]
    public void UpdateInterval_TakesEffectFromTheNextRoll_AndIgnoresAnUnknownLeaderOrABadInterval()
    {
        var leader = new object();
        Assert.IsTrue(_sut.Add(leader, 0f, 30f));
        _sut.UpdateInterval(new object(), 5f);
        _sut.UpdateInterval(leader, float.NaN);
        _sut.UpdateInterval(leader, 0f);
        _sut.UpdateInterval(leader, 10f);
        _sut.Restart(0f);

        Assert.IsFalse(_sut.IsDue(9.9f));
        _sut.SelectDue(10f, _due);
        CollectionAssert.AreEqual(new[] { leader }, _due, "Restart waits the new interval");
        _sut.SelectDue(19.9f, _due);
        Assert.AreEqual(0, _due.Count);
        _sut.SelectDue(20f, _due);
        CollectionAssert.AreEqual(new[] { leader }, _due, "and the next roll comes one new interval later");
    }

    [TestMethod]
    public void Scheduler_BetweenRolls_ReturnsNothingUntilIntervalElapses()
    {
        var leader = new object();
        Assert.IsTrue(_sut.Add(leader, now: 0f, intervalSeconds: 30f));

        Assert.IsFalse(_sut.IsDue(29.9f));
        _sut.SelectDue(29.9f, _due);
        Assert.AreEqual(0, _due.Count);

        Assert.IsTrue(_sut.IsDue(30f));
        _sut.SelectDue(30f, _due);
        Assert.AreEqual(1, _due.Count);
        Assert.AreSame(leader, _due[0]);

        Assert.IsFalse(_sut.IsDue(59.9f));
        _sut.SelectDue(59.9f, _due);
        Assert.AreEqual(0, _due.Count);

        // A long stall (120 s) fires once and schedules the next roll at 120 + 30 = 150, never catching up multiple rolls.
        _sut.SelectDue(120f, _due);
        Assert.AreEqual(1, _due.Count);
        Assert.IsFalse(_sut.IsDue(149.9f));
        Assert.IsTrue(_sut.IsDue(150f));
    }

    [TestMethod]
    public void Scheduler_RestartOnBattleStart_DelaysDeploymentLeadersFullInterval()
    {
        var first = new object();
        var second = new object();
        var third = new object();
        _sut.Add(first, now: 0f, intervalSeconds: 30f);
        _sut.Add(second, now: 0f, intervalSeconds: 30f);
        _sut.Add(third, now: 0f, intervalSeconds: 30f);

        _sut.Restart(now: 45f);

        Assert.IsFalse(_sut.IsDue(74.9f));
        _sut.SelectDue(74.9f, _due);
        Assert.AreEqual(0, _due.Count, "no deployment leader rolls before battleStart + 30");

        _sut.SelectDue(75.0f, _due);
        Assert.AreEqual(1, _due.Count);
        Assert.AreSame(first, _due[0], "slot 0 rolls at 45 + 30 + 0.00");

        _sut.SelectDue(75.24f, _due);
        Assert.AreEqual(0, _due.Count);
        _sut.SelectDue(75.25f, _due);
        Assert.AreEqual(1, _due.Count);
        Assert.AreSame(second, _due[0], "slot 1 rolls at 45 + 30 + 0.25");

        _sut.SelectDue(75.50f, _due);
        Assert.AreEqual(1, _due.Count);
        Assert.AreSame(third, _due[0], "slot 2 rolls at 45 + 30 + 0.50");
    }

    [TestMethod]
    public void Scheduler_RemoveWhere_DropsDeadLeaders_AndKeepsLivingOnes()
    {
        var dead = new object();
        var alive = new object();
        _sut.Add(dead, now: 0f, intervalSeconds: 30f);
        _sut.Add(alive, now: 0f, intervalSeconds: 30f);

        Assert.AreEqual(1, _sut.RemoveWhere(s => ReferenceEquals(s, dead)));
        Assert.AreEqual(1, _sut.Count);
        Assert.AreEqual(30.25f, _sut.SoonestDue, Delta);

        _sut.SelectDue(31f, _due);
        Assert.AreEqual(1, _due.Count);
        Assert.AreSame(alive, _due[0]);

        _sut.Clear();
        Assert.AreEqual(0, _sut.Count);
        Assert.IsFalse(_sut.IsDue(1000f));
        _sut.SelectDue(1000f, _due);
        Assert.AreEqual(0, _due.Count);
    }

    [TestMethod]
    public void Scheduler_RejectsNullDuplicatesAndNonFiniteInputs()
    {
        var leader = new object();
        Assert.IsFalse(_sut.Add(null!, 0f, 30f));
        Assert.IsFalse(_sut.Add(leader, 0f, 0f));
        Assert.IsFalse(_sut.Add(leader, float.NaN, 30f));
        Assert.IsTrue(_sut.Add(leader, 0f, 30f));
        Assert.IsFalse(_sut.Add(leader, 0f, 30f));
        Assert.IsFalse(_sut.IsDue(float.NaN));
        _sut.SelectDue(float.NaN, _due);
        Assert.AreEqual(0, _due.Count);
    }
}
