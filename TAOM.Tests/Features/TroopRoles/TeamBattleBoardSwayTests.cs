using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Hooks;

// What the board keeps for the sway rules (#1652 slice 6): when a team's leader fell, so a rage holds for its culture's seconds, and the
// mission time the damage threads read it against.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TeamBattleBoardSwayTests
{
    private readonly TeamBattleBoard _sut = new TeamBattleBoard();

    [TestMethod]
    public void FellAt_ATeamWhoseLeaderHasNotFallen_IsNotANumber()
    {
        Assert.IsTrue(float.IsNaN(_sut.FellAt(0)));
        Assert.IsTrue(float.IsNaN(_sut.FellAt(-1)));
        Assert.IsTrue(float.IsNaN(_sut.FellAt(TeamBattleBoard.Capacity)));
    }

    [TestMethod]
    public void RecordFall_SetsTheTime_ForThatTeamOnly()
    {
        Assert.IsTrue(_sut.RecordFall(2, 123.5f));

        Assert.AreEqual(123.5f, _sut.FellAt(2));
        Assert.IsTrue(float.IsNaN(_sut.FellAt(1)));
    }

    [TestMethod]
    public void RecordFall_TheFirstTimeWins_ASecondCallChangesNothing()
    {
        _sut.RecordFall(2, 100f);

        Assert.IsFalse(_sut.RecordFall(2, 200f));
        Assert.AreEqual(100f, _sut.FellAt(2));
    }

    [TestMethod]
    public void RecordFall_AtTimeZero_IsATimeAndNotTheAbsenceOfOne()
    {
        _sut.RecordFall(0, 0f);

        Assert.AreEqual(0f, _sut.FellAt(0));
    }

    [TestMethod]
    public void RecordFall_AnIndexTheBoardCannotHold_IsIgnored()
    {
        Assert.IsFalse(_sut.RecordFall(-1, 1f));
        Assert.IsFalse(_sut.RecordFall(TeamBattleBoard.Capacity, 1f));
    }

    [TestMethod]
    public void RecordFall_ATimeThatIsNotANumber_IsNotRecorded()
    {
        Assert.IsFalse(_sut.RecordFall(1, float.NaN));
        Assert.IsTrue(float.IsNaN(_sut.FellAt(1)));
        Assert.IsTrue(_sut.RecordFall(1, 5f), "so a good time can still be written");
    }

    [TestMethod]
    public void Now_BeforeTheFirstFrame_IsNotANumber_AndAfterSetNowIsTheTime()
    {
        Assert.IsTrue(float.IsNaN(_sut.Now));

        _sut.SetNow(42.25f);

        Assert.AreEqual(42.25f, _sut.Now);
    }

    [TestMethod]
    public void IsLeaderDead_FollowsTheAppliedMark_NotThePendingOne()
    {
        _sut.MarkLeaderDead(2);
        Assert.IsFalse(_sut.IsLeaderDead(2), "a mark waits for the next tick to apply it");

        _sut.ApplyPending();

        Assert.IsTrue(_sut.IsLeaderDead(2));
        Assert.IsFalse(_sut.IsLeaderDead(1));
        Assert.IsFalse(_sut.IsLeaderDead(-1));
        Assert.IsFalse(_sut.IsLeaderDead(TeamBattleBoard.Capacity));
    }

    [TestMethod]
    public void Clear_ForgetsTheFallsAndTheClock()
    {
        _sut.RecordFall(3, 9f);
        _sut.SetNow(10f);

        _sut.Clear();

        Assert.IsTrue(float.IsNaN(_sut.FellAt(3)));
        Assert.IsTrue(float.IsNaN(_sut.Now));
        Assert.IsTrue(_sut.RecordFall(3, 50f), "a new mission may record the same team again");
    }
}
