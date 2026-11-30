using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The numbers of the team battle board (#1652 slice 3): a numbers ratio, the share of a side removed so far, and who is winning.
// All pure: counts in, a number or a verdict out. What the ticker reads off the engine's teams is TeamBattleWiringTests' pin.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TeamBattleMathTests
{
    private const float Delta = 0.0001f;
    private const int Defender = 0;
    private const int Attacker = 1;

    /// <summary>A team's side and its live soldiers, and who is hostile to whom (a flat n by n table).</summary>
    private static (int[] Sides, int[] Active, bool[] Hostile) Field(params (int Side, int Active)[] teams)
    {
        var n = teams.Length;
        var sides = new int[n];
        var active = new int[n];
        var hostile = new bool[n * n];
        for (var i = 0; i < n; i++)
        {
            sides[i] = teams[i].Side;
            active[i] = teams[i].Active;
        }

        for (var i = 0; i < n; i++)
            for (var j = 0; j < n; j++)
                hostile[i * n + j] = i != j && sides[i] != sides[j];
        return (sides, active, hostile);
    }

    private static float RatioOf(int team, (int[] Sides, int[] Active, bool[] Hostile) field, int defenderReserve = 0, int attackerReserve = 0)
    {
        TeamBattleMath.Strengths(team, field.Sides.Length, field.Sides, field.Active, field.Hostile, new[] { defenderReserve, attackerReserve }, out var own, out var enemy);
        return TeamBattleMath.Ratio(enemy, own);
    }

    [TestMethod]
    public void Ratio_EnemyOverOwn_AlliesCountAsOwn()
    {
        var field = Field((Defender, 100), (Defender, 50), (Attacker, 300));

        Assert.AreEqual(2f, RatioOf(0, field), Delta, "300 enemies against 100 own plus 50 of an allied army");
        Assert.AreEqual(2f, RatioOf(1, field), Delta, "the ally reads the same army");
        Assert.AreEqual(0.5f, RatioOf(2, field), Delta, "150 enemies against 300");
    }

    [TestMethod]
    public void Ratio_EnemyOverOwn_TwoEnemyArmiesAddUp()
    {
        var field = Field((Defender, 100), (Attacker, 100), (Attacker, 100));

        Assert.AreEqual(2f, RatioOf(0, field), Delta);
    }

    [TestMethod]
    public void Ratio_NoEnemy_IsZero()
    {
        Assert.AreEqual(0f, TeamBattleMath.Ratio(0f, 100f));
        Assert.AreEqual(0f, RatioOf(0, Field((Defender, 100), (Attacker, 0))));
    }

    [TestMethod]
    public void Ratio_NoOwnSoldiers_IsNotUsed()
    {
        Assert.IsTrue(float.IsNaN(TeamBattleMath.Ratio(50f, 0f)), "the row of a team with nobody left has no ratio, so no rule reads it");
        Assert.IsTrue(float.IsNaN(RatioOf(0, Field((Defender, 0), (Attacker, 50)))));
    }

    [DataTestMethod]
    [DataRow(float.NaN, 10f)]
    [DataRow(10f, float.NaN)]
    [DataRow(-1f, 10f)]
    [DataRow(10f, -1f)]
    [DataRow(float.PositiveInfinity, 10f)]
    [DataRow(10f, float.PositiveInfinity)]
    public void Ratio_NaNOrNegativeCount_Guarded(float enemy, float own)
    {
        Assert.IsTrue(float.IsNaN(TeamBattleMath.Ratio(enemy, own)), "a count that is not a number or is below zero gives no ratio, never a wrong one");
    }

    [TestMethod]
    public void Ratio_AReserveStillToSpawn_CountsForItsSide()
    {
        var field = Field((Defender, 100), (Attacker, 100));

        Assert.AreEqual(1f, RatioOf(0, field), Delta);
        Assert.AreEqual(1f, RatioOf(0, field, defenderReserve: 200, attackerReserve: 200), Delta, "equal reserves leave an even battle even");
        Assert.AreEqual(0.5f, RatioOf(0, field, defenderReserve: 100, attackerReserve: 0), Delta,
            "100 on the field and 100 to come against 100 on the field: the side with a reserve is not outnumbered by its own unspawned men");
    }

    [TestMethod]
    public void Ratio_AReserve_IsCountedOncePerSide_NotOncePerTeam()
    {
        var field = Field((Defender, 100), (Defender, 100), (Attacker, 100));

        Assert.AreEqual(2f, RatioOf(2, field), Delta, "two allied teams of 100 against one of 100");
        Assert.AreEqual(3f, RatioOf(2, field, defenderReserve: 100), Delta, "the defenders' reserve of 100 adds once (a count per team would give 4)");
    }

    [TestMethod]
    public void Strengths_ASideOutsideTheTwoBattleSides_HasNoReserve()
    {
        var sides = new[] { -1, Attacker };
        var active = new[] { 40, 40 };
        var hostile = new[] { false, true, true, false };

        TeamBattleMath.Strengths(0, 2, sides, active, hostile, new[] { 500, 500 }, out var own, out var enemy);

        Assert.AreEqual(40f, own, "a team with no battle side has no reserve of its own");
        Assert.AreEqual(540f, enemy, "the other team's side keeps its reserve");
    }

    [TestMethod]
    public void Strengths_ATeamIndexOutOfTheTable_GivesNoStrength()
    {
        var field = Field((Defender, 100), (Attacker, 100));

        TeamBattleMath.Strengths(5, 2, field.Sides, field.Active, field.Hostile, new[] { 0, 0 }, out var own, out var enemy);

        Assert.AreEqual(0f, own);
        Assert.AreEqual(0f, enemy);
    }

    [TestMethod]
    public void Winning_NeedsTheMargin()
    {
        Assert.IsTrue(TeamBattleMath.Winning(0.25f, 0.5f, 0.25f), "the gap is exactly the margin");
        Assert.IsTrue(TeamBattleMath.Winning(0.1f, 0.5f, 0.25f));
        Assert.IsFalse(TeamBattleMath.Winning(0.3f, 0.5f, 0.25f), "a gap under the margin is not winning");
        Assert.IsFalse(TeamBattleMath.Winning(0f, 0f, 0.25f), "an even start is not winning");
        Assert.IsFalse(TeamBattleMath.Winning(0.5f, 0.25f, 0.25f), "losing is not winning");
    }

    [DataTestMethod]
    [DataRow(float.NaN, 0.5f, 0.1f)]
    [DataRow(0.1f, float.NaN, 0.1f)]
    [DataRow(0.1f, 0.5f, float.NaN)]
    [DataRow(0.1f, 0.5f, 0f)]
    [DataRow(0.1f, 0.5f, -0.1f)]
    public void Winning_AValueThatIsNoUsableNumber_IsNotWinning(float own, float enemy, float margin)
    {
        Assert.IsFalse(TeamBattleMath.Winning(own, enemy, margin), "a margin of zero or less would call an even battle won");
    }

    [DataTestMethod]
    [DataRow(-0.2f, 0f)]
    [DataRow(0f, 0f)]
    [DataRow(0.4f, 0.4f)]
    [DataRow(1f, 1f)]
    [DataRow(1.7f, 1f)]
    [DataRow(float.NaN, 0f)]
    [DataRow(float.PositiveInfinity, 1f)]
    [DataRow(float.NegativeInfinity, 0f)]
    public void Shares_Clamped01(float share, float expected)
    {
        Assert.AreEqual(expected, TeamBattleMath.Share(share), Delta);
    }
}
