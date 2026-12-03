using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.ArmyTargeting;

namespace TAOM.Tests.Features.ArmyTargeting;

/// <summary>
/// The army size rule (#1688): an army, leader included, holds at most ceil(share x the realm's war parties) and at least 2; the
/// weakest for their price go first (the front of the engine's list) while the leader and the rest keep 1000 siege strength.
/// </summary>
[TestClass]
public class ArmySizeCapTests
{
    private const float Share = 0.4f;

    private static int RemoveCount(int excess, float leader, float[] members) => ArmySizeCap.RemoveCount(excess, leader, members, s => s);

    [DataTestMethod]
    [DataRow(25, 10)]
    [DataRow(24, 10)]
    [DataRow(26, 11)]
    [DataRow(30, 12)]
    [DataRow(35, 14)]
    [DataRow(10, 4)]
    [DataRow(5, 2)]
    [DataRow(4, 2)]
    [DataRow(3, 2)]
    [DataRow(1, 2)]
    [DataRow(0, 2)]
    public void MaxParties_IsTheCeilingOfTheShare_WithAFloorOfTwo(int realmParties, int expected) =>
        Assert.AreEqual(expected, ArmySizeCap.MaxParties(Share, realmParties));

    [TestMethod]
    public void MaxParties_AShareThatLandsOnAWholeNumber_IsNotRoundedUpByFloatError()
    {
        Assert.AreEqual(10, ArmySizeCap.MaxParties(0.4f, 25));
        Assert.AreEqual(7, ArmySizeCap.MaxParties(0.7f, 10));
        Assert.AreEqual(6, ArmySizeCap.MaxParties(0.6f, 10));
        Assert.AreEqual(3, ArmySizeCap.MaxParties(0.3f, 10));
    }

    [TestMethod]
    public void MaxParties_AShareOfOne_IsTheWholeRealm() => Assert.AreEqual(31, ArmySizeCap.MaxParties(1f, 31));

    [TestMethod]
    public void MaxParties_TheLowestShare_StillFloorsAtTwo() => Assert.AreEqual(2, ArmySizeCap.MaxParties(0.1f, 12));

    [TestMethod]
    public void Excess_UnderTheCap_IsZero() => Assert.AreEqual(0, ArmySizeCap.Excess(Share, 25, 5));

    [TestMethod]
    public void Excess_ExactlyAtTheCap_IsZero()
    {
        Assert.AreEqual(0, ArmySizeCap.Excess(Share, 25, 9), "the leader and nine members make ten parties");
    }

    [TestMethod]
    public void Excess_OneOverTheCap_IsOne() => Assert.AreEqual(1, ArmySizeCap.Excess(Share, 25, 10));

    [TestMethod]
    public void Excess_CountsEveryMemberAboveTheCap() => Assert.AreEqual(7, ArmySizeCap.Excess(Share, 25, 16));

    [TestMethod]
    public void Excess_ASmallRealm_KeepsTheLeaderAndOneMember()
    {
        Assert.AreEqual(2, ArmySizeCap.Excess(Share, 3, 3));
        Assert.AreEqual(0, ArmySizeCap.Excess(Share, 3, 1));
    }

    [TestMethod]
    public void Excess_NeverLeavesFewerThanOneMember()
    {
        for (int realm = 0; realm < 80; realm++)
            for (int members = 1; members < 60; members++)
                Assert.IsTrue(members - ArmySizeCap.Excess(Share, realm, members) >= 1, realm + " parties, " + members + " members");
    }

    [TestMethod]
    public void Excess_AShareOfOne_IsTheEnginesBehaviour_ForAnyList()
    {
        for (int realm = 0; realm < 80; realm++)
            for (int members = 0; members < 60; members++)
                Assert.AreEqual(0, ArmySizeCap.Excess(1f, realm, members), realm + " parties, " + members + " members");
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(1.5f)]
    public void Excess_AShareThatIsNotBelowOne_TouchesNothing(float share) => Assert.AreEqual(0, ArmySizeCap.Excess(share, 25, 20));

    [TestMethod]
    public void Excess_ANegativeMemberCount_IsZero() => Assert.AreEqual(0, ArmySizeCap.Excess(Share, 25, -1));

    [TestMethod]
    public void Excess_ANegativeRealmCount_IsReadAsAnEmptyRealm() => Assert.AreEqual(ArmySizeCap.Excess(Share, 0, 5), ArmySizeCap.Excess(Share, -3, 5));

    [TestMethod]
    public void RemoveCount_NothingInExcess_RemovesNothing() =>
        Assert.AreEqual(0, RemoveCount(0, 5000f, new[] { 1000f, 1000f }));

    [TestMethod]
    public void RemoveCount_EnoughStrengthLeft_RemovesTheWholeExcess() =>
        Assert.AreEqual(3, RemoveCount(3, 1000f, new[] { 10f, 20f, 30f, 40f, 50f }));

    [TestMethod]
    public void RemoveCount_TheStrengthFloor_StopsTheTrim()
    {
        var strengths = new[] { 300f, 300f, 300f, 300f };

        Assert.AreEqual(1, RemoveCount(3, 100f, strengths), "1300 -> 1000 keeps the floor, 1000 -> 700 would not");
    }

    [TestMethod]
    public void RemoveCount_ExactlyTheFloor_IsKept() =>
        Assert.AreEqual(1, RemoveCount(1, 0f, new[] { 200f, 1000f }));

    [TestMethod]
    public void RemoveCount_JustUnderTheFloor_IsNotRemoved() =>
        Assert.AreEqual(0, RemoveCount(1, 0f, new[] { 200f, 999.5f }));

    [TestMethod]
    public void RemoveCount_CountsFromTheFront_NotTheBack()
    {
        var strengths = new[] { 500f, 100f, 100f };

        Assert.AreEqual(0, RemoveCount(1, 500f, strengths), "dropping the first (500) leaves 700; dropping the last (100) would have left 1100");
    }

    [TestMethod]
    public void RemoveCount_TheFrontIsTheCheapStrength_SoTheTrimKeepsTheFloorLongest()
    {
        var strengths = new[] { 50f, 60f, 70f, 400f, 800f };

        Assert.AreEqual(3, RemoveCount(3, 700f, strengths));
    }

    [TestMethod]
    public void RemoveCount_NeverMoreThanTheExcess_NorThanTheList()
    {
        Assert.AreEqual(2, RemoveCount(2, 9000f, new[] { 1f, 1f, 1f, 1f }));
        Assert.AreEqual(2, RemoveCount(9, 9000f, new[] { 1f, 1f }));
    }

    [TestMethod]
    public void RemoveCount_AnEmptyList_IsZero() => Assert.AreEqual(0, RemoveCount(4, 5000f, Array.Empty<float>()));

    [TestMethod]
    public void RemoveCount_ALeaderBelowTheFloorAlone_AndNoHelp_RemovesNothing() =>
        Assert.AreEqual(0, RemoveCount(2, 300f, new[] { 100f, 100f, 100f }));

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void RemoveCount_ALeaderStrengthThatIsNotFinite_RemovesNothing(float leader) =>
        Assert.AreEqual(0, RemoveCount(2, leader, new[] { 100f, 100f, 100f }));

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void RemoveCount_AKeptMemberWhoseStrengthIsNotFinite_StopsTheTrim(float strength) =>
        Assert.AreEqual(0, RemoveCount(2, 500f, new[] { 100f, 100f, strength }));

    [TestMethod]
    public void RemoveCount_ReadsNoMoreStrengthsThanTheFloorNeeds()
    {
        int reads = 0;

        int removed = ArmySizeCap.RemoveCount(5, 400f, Enumerable.Repeat(300f, 20).ToArray(), s => { reads++; return s; });

        Assert.AreEqual(5, removed);
        Assert.AreEqual(3, reads, "the leader and two members hold the floor; the other 18 rosters are not walked");
    }

    [TestMethod]
    public void RemoveCount_AnyList_IsTheMostThatLeavesTheFloor()
    {
        var random = new Random(1688);
        for (int round = 0; round < 2000; round++)
        {
            var members = Enumerable.Range(0, random.Next(0, 12)).Select(_ => (float)random.Next(0, 600)).ToArray();
            float leader = random.Next(0, 900);
            int excess = random.Next(0, 12);
            int expected = 0;
            while (expected < Math.Min(excess, members.Length) && leader + members.Skip(expected + 1).Sum() >= ArmySizeCap.MinSiegeStrength)
                expected++;

            Assert.AreEqual(expected, RemoveCount(excess, leader, members), leader + " + " + string.Join(",", members) + " excess " + excess);
        }
    }

    [TestMethod]
    public void TheFloorAndTheMinimum_AreTheAgreedNumbers()
    {
        Assert.AreEqual(2, ArmySizeCap.MinParties);
        Assert.AreEqual(1000f, ArmySizeCap.MinSiegeStrength, 0f);
    }

    [TestMethod]
    public void Trim_ForAnyRealm_NeverAllowsAnArmyAboveTheCap_WhenStrengthIsPlentiful()
    {
        foreach (var share in new[] { 0.1f, 0.25f, 0.4f, 0.7f, 0.99f })
            for (int realm = 2; realm <= 60; realm++)
            {
                int members = Math.Max(1, (int)(realm * 0.7f));
                int excess = ArmySizeCap.Excess(share, realm, members);
                int removed = RemoveCount(excess, 100000f, Enumerable.Repeat(500f, members).ToArray());

                Assert.IsTrue(members - removed + 1 <= ArmySizeCap.MaxParties(share, realm), "share " + share + ", realm " + realm);
            }
    }
}
