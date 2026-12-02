using System;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.SiegeGateLink.Domain;

namespace TAOM.Tests.Features.SiegeGateLink;

[TestClass]
public class SiegeGateLinkRulesTests
{
    private static readonly GateSquadAgentState Eligible = new(
        true, true, true, true, true, false, false, false, false, false, true, 1f);

    [DataTestMethod]
    [DataRow(0, 500, true)]
    [DataRow(500, 500, true)]
    [DataRow(1, 500, false)]
    [DataRow(122, 500, false)]
    [DataRow(222, 500, false)]
    [DataRow(1000053, 500, false)]
    [DataRow(-1, -1, false)]
    [DataRow(0, -1, true)]
    public void IsOnApproach_OnlyTheFieldAndTheOuterGateFaces(int faceId, int outerGateFaceId, bool expected) =>
        Assert.AreEqual(expected, SiegeGateLinkRules.IsOnApproach(faceId, outerGateFaceId));

    [TestMethod]
    public void IsEligible_LiveAiMeleeInfantry_ReturnsTrue() =>
        Assert.IsTrue(SiegeGateLinkRules.IsEligible(Eligible));

    [DataTestMethod]
    [DataRow("inactive")]
    [DataRow("defender")]
    [DataRow("player-agent")]
    [DataRow("player-formation")]
    [DataRow("non-infantry")]
    [DataRow("ranged")]
    [DataRow("mounted")]
    [DataRow("detached")]
    [DataRow("fleeing")]
    [DataRow("owned-creature")]
    public void IsEligible_ExcludedAgent_ReturnsFalse(string exclusion) =>
        Assert.IsFalse(SiegeGateLinkRules.IsEligible(Excluded(exclusion)));

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    [DataRow(-1f)]
    public void IsEligible_InvalidDistance_ReturnsFalse(float distance) =>
        Assert.IsFalse(SiegeGateLinkRules.IsEligible(Eligible with { DistanceSquared = distance }));

    [DataTestMethod]
    [DataRow("inactive")]
    [DataRow("defender")]
    [DataRow("player-agent")]
    [DataRow("player-formation")]
    [DataRow("non-infantry")]
    [DataRow("ranged")]
    [DataRow("mounted")]
    public void IsLiveAiMeleeInfantry_NonMeleeAttacker_ReturnsFalse(string exclusion) =>
        Assert.IsFalse(SiegeGateLinkRules.IsLiveAiMeleeInfantry(Excluded(exclusion)));

    [DataTestMethod]
    [DataRow("detached")]
    [DataRow("fleeing")]
    [DataRow("owned-creature")]
    public void IsLiveAiMeleeInfantry_UnavailableSquadMember_StillCountsInDenominator(string exclusion) =>
        Assert.IsTrue(SiegeGateLinkRules.IsLiveAiMeleeInfantry(Excluded(exclusion)));

    [DataTestMethod]
    [DataRow(200, 300, 24, 0.35, 12, 24)]
    [DataRow(23, 200, 24, 0.35, 12, 8)]
    [DataRow(20, 200, 24, 0.35, 12, 7)]
    [DataRow(100, 100, 24, 0.35, 12, 12)]
    [DataRow(100, 101, 24, 0.35, 12, 24)]
    [DataRow(20, 90, 24, 0.35, 12, 7)]
    [DataRow(2, 20, 24, 0.35, 12, 0)]
    [DataRow(0, 200, 24, 0.35, 12, 0)]
    [DataRow(100, 0, 24, 0.35, 12, 0)]
    [DataRow(100, 200, 0, 0.35, 12, 0)]
    [DataRow(100, 100, 24, 0.35, 0, 0)]
    [DataRow(100, 200, 9, 0.35, 12, 9)]
    public void Cap_ArmyComposition_RespectsShareAndLimits(
        int melee, int attackers, int maximum, double share, int smallMaximum, int expected) =>
        Assert.AreEqual(expected, SiegeGateLinkRules.Cap(melee, attackers, maximum, share, smallMaximum));

    [DataTestMethod]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    [DataRow(-0.1)]
    [DataRow(0.0)]
    [DataRow(1.1)]
    public void Cap_InvalidShare_ReturnsZero(double share) =>
        Assert.AreEqual(0, SiegeGateLinkRules.Cap(100, 200, 24, share, 12));

    [TestMethod]
    public void RankedCandidates_MixedDistancesAndIneligibleAgents_ReturnsNearestEligibleIndexes()
    {
        var agents = new[]
        {
            Eligible with { DistanceSquared = 25 },
            Eligible with { DistanceSquared = 1, IsDetached = true },
            Eligible with { DistanceSquared = 4 },
            Eligible with { DistanceSquared = 9 },
            Eligible with { DistanceSquared = 4 },
        };
        CollectionAssert.AreEqual(new[] { 2, 4, 3, 0 }, SiegeGateLinkRules.RankedCandidates(agents).ToArray());
    }

    [TestMethod]
    public void RankedCandidates_AllIneligible_ReturnsEmpty() =>
        Assert.AreEqual(0, SiegeGateLinkRules.RankedCandidates(new[] { Excluded("inactive") }).Count);

    [DataTestMethod]
    [DataRow(1, 0f)]
    [DataRow(2, -0.4f)]
    [DataRow(3, -0.8f)]
    public void Slots_FrontRank_IsCenteredAtInnerGate(int count, float leftmost)
    {
        var slots = SiegeGateLinkRules.Slots(count);
        Assert.AreEqual(count, slots.Count);
        for (int index = 0; index < count; index++)
        {
            Assert.AreEqual(index, slots[index].Index);
            Assert.IsTrue(slots[index].IsFront);
            Assert.AreEqual(leftmost + index * 0.8f, slots[index].Lateral, 0.001f);
            Assert.AreEqual(1.1f, slots[index].Forward, 0.001f);
        }
    }

    [TestMethod]
    public void Slots_ExcessMembers_StagesThreeAcrossOutsideOuterGate()
    {
        var slots = SiegeGateLinkRules.Slots(9);
        Assert.AreEqual(3, slots.Count(slot => slot.IsFront));
        for (int index = 3; index < 9; index++)
        {
            Assert.IsFalse(slots[index].IsFront);
            Assert.AreEqual(index, slots[index].Index);
            Assert.AreEqual(-0.8f + ((index - 3) % 3) * 0.8f, slots[index].Lateral, 0.001f);
            Assert.AreEqual(index < 6 ? 1.2f : 2f, slots[index].Forward, 0.001f);
        }
    }

    [TestMethod]
    public void Slots_PartialStagingRank_IsCentered()
    {
        var slots = SiegeGateLinkRules.Slots(5);
        Assert.AreEqual(-0.4f, slots[3].Lateral, 0.001f);
        Assert.AreEqual(0.4f, slots[4].Lateral, 0.001f);
    }

    [TestMethod]
    public void Slots_NoMembers_ReturnsEmpty() => Assert.AreEqual(0, SiegeGateLinkRules.Slots(0).Count);

    private static GateSquadAgentState Excluded(string exclusion) => exclusion switch
    {
        "inactive" => Eligible with { IsActive = false },
        "defender" => Eligible with { IsAttacker = false },
        "player-agent" => Eligible with { IsAIControlled = false },
        "player-formation" => Eligible with { IsFormationAIControlled = false },
        "non-infantry" => Eligible with { IsInfantry = false },
        "ranged" => Eligible with { IsRanged = true },
        "mounted" => Eligible with { IsMounted = true },
        "detached" => Eligible with { IsDetached = true },
        "fleeing" => Eligible with { IsFleeing = true },
        "owned-creature" => Eligible with { IsOwnedCreature = true },
        _ => throw new ArgumentException(exclusion),
    };
}
