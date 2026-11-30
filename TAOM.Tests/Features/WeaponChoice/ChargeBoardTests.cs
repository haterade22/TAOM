using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.WeaponChoice;

namespace TAOM.Tests.Features.WeaponChoice;

/// <summary>
/// Which formations enemy cavalry rides at now, written by the mission tick and read by the stat
/// pass on any thread (#1666). A flag belongs to one mission: another mission never reads it.
/// </summary>
[TestClass]
public class ChargeBoardTests
{
    private readonly object _mission = new();
    private readonly ChargeBoard _board = new();

    [TestMethod]
    public void IsCharged_NothingPublished_IsFalse()
        => Assert.IsFalse(_board.IsCharged(_mission, 0, 0));

    [TestMethod]
    public void IsCharged_FlagSet_IsTrueForThatFormationOnly()
    {
        _board.Set(_mission, teamIndex: 1, formationIndex: 2, charged: true);

        Assert.IsTrue(_board.IsCharged(_mission, 1, 2));
        Assert.IsFalse(_board.IsCharged(_mission, 1, 3));
        Assert.IsFalse(_board.IsCharged(_mission, 2, 2));
    }

    [TestMethod]
    public void Set_ASecondFormation_KeepsTheFirstAndClearingOneKeepsTheOther()
    {
        _board.Set(_mission, 1, 2, true);
        _board.Set(_mission, 0, 5, true);

        Assert.IsTrue(_board.IsCharged(_mission, 1, 2));
        Assert.IsTrue(_board.IsCharged(_mission, 0, 5));

        _board.Set(_mission, 1, 2, false);

        Assert.IsFalse(_board.IsCharged(_mission, 1, 2));
        Assert.IsTrue(_board.IsCharged(_mission, 0, 5));
    }

    [TestMethod]
    public void IsCharged_FlagCleared_IsFalseAgain()
    {
        _board.Set(_mission, 1, 2, true);
        _board.Set(_mission, 1, 2, false);

        Assert.IsFalse(_board.IsCharged(_mission, 1, 2));
    }

    [TestMethod]
    public void IsCharged_AnotherMission_IsFalse()
    {
        _board.Set(_mission, 1, 2, true);

        Assert.IsFalse(_board.IsCharged(new object(), 1, 2));
    }

    [TestMethod]
    public void Set_ForANewMission_DropsTheOldMissionsFlags()
    {
        var next = new object();
        _board.Set(_mission, 1, 2, true);
        _board.Set(next, 0, 0, true);

        Assert.IsFalse(_board.IsCharged(_mission, 1, 2));
        Assert.IsFalse(_board.IsCharged(next, 1, 2));
        Assert.IsTrue(_board.IsCharged(next, 0, 0));
    }

    [TestMethod]
    public void Clear_DropsEveryFlag()
    {
        _board.Set(_mission, 1, 2, true);
        _board.Clear();

        Assert.IsFalse(_board.IsCharged(_mission, 1, 2));
    }

    [TestMethod]
    public void Set_ReportsWhetherTheFlagChanged()
    {
        Assert.IsTrue(_board.Set(_mission, 1, 2, true));
        Assert.IsFalse(_board.Set(_mission, 1, 2, true));
        Assert.IsTrue(_board.Set(_mission, 1, 2, false));
        Assert.IsFalse(_board.Set(_mission, 1, 2, false));
    }

    [DataTestMethod]
    [DataRow(-1, 0)]
    [DataRow(0, -1)]
    [DataRow(ChargeBoard.MaxTeams, 0)]
    [DataRow(0, ChargeBoard.MaxFormations)]
    public void IndexOutsideTheBoard_IsNeverChargedAndNeverThrows(int team, int formation)
    {
        Assert.IsFalse(_board.Set(_mission, team, formation, true));
        Assert.IsFalse(_board.IsCharged(_mission, team, formation));
    }

    [TestMethod]
    public void IsCharged_NullMission_IsFalse()
    {
        _board.Set(_mission, 1, 2, true);

        Assert.IsFalse(_board.IsCharged(null, 1, 2));
    }
}
