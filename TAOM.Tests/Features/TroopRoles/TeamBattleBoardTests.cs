using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Features.TroopRoles.Hooks;

// The board's store (#1652 slice 3): what the 2 Hz ticker publishes for each team and what any thread reads. An index the engine
// could not send is ignored, a leader's death takes effect through the pending path only, and the board is empty after Clear.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TeamBattleBoardTests
{
    private const float Delta = 0.0001f;

    private readonly TeamBattleBoard _sut = new TeamBattleBoard();

    [TestMethod]
    public void Read_ATeamNeverPublished_IsNotKnown()
    {
        var reading = _sut.Read(2);

        Assert.IsFalse(reading.Known);
        Assert.IsTrue(float.IsNaN(reading.Ratio), "no ratio is not a ratio of zero: a rule never fires on an unread team");
        Assert.IsFalse(reading.Winning);
        Assert.IsFalse(reading.LeaderDead);
    }

    [TestMethod]
    public void RatioOf_APublishedTeam_IsItsRatio_AndAnyOtherIndexIsNotANumber()
    {
        _sut.Publish(1, 2.95f, 0f, 0f, winning: false);

        Assert.AreEqual(2.95f, _sut.RatioOf(1), Delta);
        Assert.IsTrue(float.IsNaN(_sut.RatioOf(0)), "a team never published");
        Assert.IsTrue(float.IsNaN(_sut.RatioOf(-1)), "no team");
        Assert.IsTrue(float.IsNaN(_sut.RatioOf(TeamBattleBoard.Capacity)), "an index the board cannot hold");
    }

    [TestMethod]
    public void RatioOf_ATeamWithNoSoldiers_IsNotANumber_AsPublished()
    {
        _sut.Publish(3, float.NaN, 0f, 0f, winning: false);

        Assert.IsTrue(float.IsNaN(_sut.RatioOf(3)));
    }

    [TestMethod]
    public void RatioOf_ReadsOnly_AndWritesNothing()
    {
        _sut.Publish(1, 2.5f, 0f, 0f, winning: false);

        _sut.RatioOf(1);
        _sut.RatioOf(7);

        Assert.AreEqual(0, _sut.Ticks);
        Assert.AreEqual(1, _sut.TeamsSeen);
        Assert.IsFalse(_sut.Read(7).Known);
    }

    [TestMethod]
    public void Publish_ThenRead_ReturnsTheNumbers()
    {
        Assert.IsTrue(_sut.Publish(1, 2.5f, 0.2f, 0.6f, winning: true));

        var reading = _sut.Read(1);

        Assert.IsTrue(reading.Known);
        Assert.AreEqual(2.5f, reading.Ratio, Delta);
        Assert.AreEqual(0.2f, reading.OwnRemovedShare, Delta);
        Assert.AreEqual(0.6f, reading.EnemyRemovedShare, Delta);
        Assert.IsTrue(reading.Winning);
        Assert.IsFalse(_sut.Read(0).Known, "another team's row is untouched");
    }

    [TestMethod]
    public void Publish_SharesOutsideZeroToOne_AreClamped()
    {
        _sut.Publish(0, 1f, -3f, 7f, winning: false);

        Assert.AreEqual(0f, _sut.Read(0).OwnRemovedShare);
        Assert.AreEqual(1f, _sut.Read(0).EnemyRemovedShare);
    }

    [DataTestMethod]
    [DataRow(-1)]
    [DataRow(-100)]
    [DataRow(TeamBattleBoard.Capacity)]
    [DataRow(int.MaxValue)]
    public void Publish_AnIndexOutOfRange_IsIgnored(int index)
    {
        Assert.IsFalse(_sut.Publish(index, 9f, 0.5f, 0.5f, winning: true));

        Assert.IsFalse(_sut.Read(index).Known, "the read of an index out of range is an unknown team, not an exception");
        Assert.AreEqual(0, _sut.TeamsSeen);
        Assert.AreEqual(0f, _sut.MaxRatio);
    }

    [TestMethod]
    public void Publish_TheLastIndexInRange_IsKept()
    {
        Assert.IsTrue(_sut.Publish(TeamBattleBoard.Capacity - 1, 1.5f, 0f, 0f, winning: false));

        Assert.IsTrue(_sut.Read(TeamBattleBoard.Capacity - 1).Known);
    }

    [TestMethod]
    public void Publish_CountsEachTeamOnce_AndKeepsTheLargestRatio()
    {
        _sut.Publish(0, 2f, 0f, 0f, false);
        _sut.Publish(0, 3.5f, 0f, 0f, false);
        _sut.Publish(1, 0.5f, 0f, 0f, false);
        _sut.Publish(2, float.NaN, 0f, 0f, false);

        Assert.AreEqual(3, _sut.TeamsSeen);
        Assert.AreEqual(3.5f, _sut.MaxRatio, Delta, "a ratio that is no number never counts as the largest");
    }

    [TestMethod]
    public void Publish_ARatioThatFalls_KeepsTheEarlierMaximum()
    {
        _sut.Publish(0, 4f, 0f, 0f, false);
        _sut.Publish(0, 1f, 0f, 0f, false);

        Assert.AreEqual(4f, _sut.MaxRatio, Delta);
        Assert.AreEqual(1f, _sut.Read(0).Ratio, Delta, "the row itself is the latest");
    }

    [TestMethod]
    public void EndTick_CountsTicks()
    {
        _sut.EndTick();
        _sut.EndTick();

        Assert.AreEqual(2, _sut.Ticks);
    }

    [TestMethod]
    public void LeaderDead_MarkedOnly_IsNotSetUntilThePendingIsApplied()
    {
        _sut.Publish(1, 1f, 0f, 0f, false);

        _sut.MarkLeaderDead(1);

        Assert.IsFalse(_sut.Read(1).LeaderDead, "the callback that marks runs off the main thread: the flag moves on the next tick only");
        Assert.AreEqual(0, _sut.LeaderDeaths);
    }

    [TestMethod]
    public void ApplyPending_SetsTheFlag_AndCountsTheDeathOnce()
    {
        _sut.Publish(1, 1f, 0f, 0f, false);
        _sut.MarkLeaderDead(1);
        _sut.MarkLeaderDead(1);

        Assert.AreEqual(1, _sut.ApplyPending());
        Assert.AreEqual(0, _sut.ApplyPending(), "a mark is applied once");

        Assert.IsTrue(_sut.Read(1).LeaderDead);
        Assert.AreEqual(1, _sut.LeaderDeaths);
        Assert.IsFalse(_sut.Read(0).LeaderDead);
    }

    [TestMethod]
    public void ApplyPending_ATeamNotYetPublished_StillRecordsTheDeath()
    {
        _sut.MarkLeaderDead(3);
        _sut.ApplyPending();

        Assert.IsTrue(_sut.Read(3).LeaderDead, "a general can fall before the first tick that publishes his team");
    }

    [TestMethod]
    public void Publish_AfterALeaderFell_KeepsTheFlag()
    {
        _sut.Publish(1, 1f, 0f, 0f, false);
        _sut.MarkLeaderDead(1);
        _sut.ApplyPending();

        _sut.Publish(1, 1f, 0f, 0f, false);

        Assert.IsTrue(_sut.Read(1).LeaderDead, "only the pending path writes the flag, and nothing takes it back");
    }

    [DataTestMethod]
    [DataRow(-1)]
    [DataRow(TeamBattleBoard.Capacity)]
    public void MarkLeaderDead_AnIndexOutOfRange_IsIgnored(int index)
    {
        _sut.MarkLeaderDead(index);

        Assert.AreEqual(0, _sut.ApplyPending());
        Assert.AreEqual(0, _sut.LeaderDeaths);
    }

    [TestMethod]
    public void Clear_EmptiesTheBoardAndTheCounts()
    {
        _sut.Publish(0, 2f, 0.1f, 0.2f, winning: true);
        _sut.MarkLeaderDead(0);
        _sut.ApplyPending();
        _sut.EndTick();

        _sut.Clear();

        Assert.IsFalse(_sut.Read(0).Known);
        Assert.IsFalse(_sut.Read(0).LeaderDead);
        Assert.AreEqual(0, _sut.Ticks);
        Assert.AreEqual(0, _sut.TeamsSeen);
        Assert.AreEqual(0, _sut.LeaderDeaths);
        Assert.AreEqual(0f, _sut.MaxRatio);
    }

    [TestMethod]
    public void Clear_DropsAPendingMark()
    {
        _sut.MarkLeaderDead(2);

        _sut.Clear();

        Assert.AreEqual(0, _sut.ApplyPending(), "a mark from the mission that ended must not reach the next one");
        Assert.IsFalse(_sut.Read(2).LeaderDead);
    }
}
