using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The per-use test of a dynamic rule (#1652 slice 3): each key true and false, several keys that must all hold, and a value that
// is not a number or a team that was not read never satisfying a rule. Pure: the inputs are plain values the hook read.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class DynamicConditionTests
{
    private static TeamReading Team(float ratio = 1f, bool winning = false, bool leaderDead = false) =>
        new TeamReading(true, ratio, 0f, 0f, winning, leaderDead);

    private static FormationReading Body(int count = 10, bool shieldWall = false) => new FormationReading(true, shieldWall, count);

    private static DynamicInputs Inputs(TeamReading? team = null, FormationReading? formation = null, float speed = 3f, float health = 1f) =>
        new DynamicInputs(team ?? Team(), formation ?? Body(), speed, health);

    [TestMethod]
    public void Outnumbered_RatioAtOrAboveTheThreshold_Holds()
    {
        var sut = new DynamicCondition(outnumberedFrom: 2f);

        Assert.IsTrue(sut.Holds(Inputs(Team(ratio: 2f))), "the threshold itself counts");
        Assert.IsTrue(sut.Holds(Inputs(Team(ratio: 5.5f))));
        Assert.IsFalse(sut.Holds(Inputs(Team(ratio: 1.99f))));
        Assert.IsFalse(sut.Holds(Inputs(Team(ratio: 0f))));
    }

    [TestMethod]
    public void Outnumbered_NaNRatio_FailsTheRule()
    {
        var sut = new DynamicCondition(outnumberedFrom: 2f);

        Assert.IsFalse(sut.Holds(Inputs(Team(ratio: float.NaN))), "a team with no soldiers has no ratio, so it is not outnumbered");
        Assert.IsFalse(sut.Holds(Inputs(TeamReading.Unknown)));
    }

    [TestMethod]
    public void Winning_TrueAndFalse_FollowTheBoardFlag()
    {
        var wantsTrue = new DynamicCondition(winning: true);
        var wantsFalse = new DynamicCondition(winning: false);

        Assert.IsTrue(wantsTrue.Holds(Inputs(Team(winning: true))));
        Assert.IsFalse(wantsTrue.Holds(Inputs(Team(winning: false))));
        Assert.IsTrue(wantsFalse.Holds(Inputs(Team(winning: false))));
        Assert.IsFalse(wantsFalse.Holds(Inputs(Team(winning: true))));
    }

    [TestMethod]
    public void LeaderDead_TrueAndFalse_FollowTheBoardFlag()
    {
        var wantsTrue = new DynamicCondition(leaderDead: true);
        var wantsFalse = new DynamicCondition(leaderDead: false);

        Assert.IsTrue(wantsTrue.Holds(Inputs(Team(leaderDead: true))));
        Assert.IsFalse(wantsTrue.Holds(Inputs(Team(leaderDead: false))));
        Assert.IsTrue(wantsFalse.Holds(Inputs(Team(leaderDead: false))));
        Assert.IsFalse(wantsFalse.Holds(Inputs(Team(leaderDead: true))));
    }

    [TestMethod]
    public void WinningFalseAndLeaderDeadFalse_OnATeamThatWasNotRead_DoNotHold()
    {
        Assert.IsFalse(new DynamicCondition(winning: false).Holds(Inputs(TeamReading.Unknown)), "not winning is a fact only for a team the board has read");
        Assert.IsFalse(new DynamicCondition(leaderDead: false).Holds(Inputs(TeamReading.Unknown)));
        Assert.IsFalse(new DynamicCondition(winning: true).Holds(Inputs(TeamReading.Unknown)));
        Assert.IsFalse(new DynamicCondition(leaderDead: true).Holds(Inputs(TeamReading.Unknown)));
    }

    [TestMethod]
    public void Still_SpeedUnderHalfAMetreASecond_Holds()
    {
        var sut = new DynamicCondition(still: true);

        Assert.IsTrue(sut.Holds(Inputs(speed: 0f)));
        Assert.IsTrue(sut.Holds(Inputs(speed: 0.49f)));
        Assert.IsFalse(sut.Holds(Inputs(speed: 0.5f)), "under 0.5, not at it");
        Assert.IsFalse(sut.Holds(Inputs(speed: 4f)));
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(-0.1f)]
    public void Still_ASpeedThatIsNoUsableNumber_FailsTheRule(float speed)
    {
        Assert.IsFalse(new DynamicCondition(still: true).Holds(Inputs(speed: speed)), "a speed that was not read is not standing still");
    }

    [TestMethod]
    public void ShieldWall_OnlyWhenTheFormationIsInTheShieldWall()
    {
        var sut = new DynamicCondition(shieldWall: true);

        Assert.IsTrue(sut.Holds(Inputs(formation: Body(shieldWall: true))));
        Assert.IsFalse(sut.Holds(Inputs(formation: Body(shieldWall: false))));
        Assert.IsFalse(sut.Holds(Inputs(formation: new FormationReading(false, true, 10))), "a troop with no formation is in no shield wall");
    }

    [TestMethod]
    public void InBody_AtLeastNUnits_Holds()
    {
        var sut = new DynamicCondition(inBody: 5);

        Assert.IsTrue(sut.Holds(Inputs(formation: Body(count: 5))));
        Assert.IsTrue(sut.Holds(Inputs(formation: Body(count: 60))));
        Assert.IsFalse(sut.Holds(Inputs(formation: Body(count: 4))));
        Assert.IsFalse(sut.Holds(Inputs(formation: new FormationReading(false, false, 60))), "a troop with no formation is in no body");
    }

    [TestMethod]
    public void HealthBelow_RateUnderTheFraction_Holds()
    {
        var sut = new DynamicCondition(healthBelow: 0.5f);

        Assert.IsTrue(sut.Holds(Inputs(health: 0.1f)));
        Assert.IsTrue(sut.Holds(Inputs(health: 0.49f)));
        Assert.IsFalse(sut.Holds(Inputs(health: 0.5f)), "below, not at");
        Assert.IsFalse(sut.Holds(Inputs(health: 1f)));
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(-0.2f)]
    public void HealthBelow_ARateThatIsNoUsableNumber_FailsTheRule(float health)
    {
        Assert.IsFalse(new DynamicCondition(healthBelow: 0.5f).Holds(Inputs(health: health)),
            "a health limit of zero gives NaN or infinity: the troop is not wounded, he is unread");
    }

    [TestMethod]
    public void SeveralKeys_AllMustHold()
    {
        var sut = new DynamicCondition(outnumberedFrom: 2f, shieldWall: true, healthBelow: 0.5f);
        var holding = Inputs(Team(ratio: 3f), Body(shieldWall: true), health: 0.4f);

        Assert.IsTrue(sut.Holds(holding));
        Assert.IsFalse(sut.Holds(Inputs(Team(ratio: 1f), Body(shieldWall: true), health: 0.4f)), "not outnumbered");
        Assert.IsFalse(sut.Holds(Inputs(Team(ratio: 3f), Body(shieldWall: false), health: 0.4f)), "no shield wall");
        Assert.IsFalse(sut.Holds(Inputs(Team(ratio: 3f), Body(shieldWall: true), health: 0.9f)), "not wounded");
    }

    [TestMethod]
    public void Needs_NamesTheInputsEachKeyReads()
    {
        Assert.AreEqual(DynamicNeeds.Team, new DynamicCondition(outnumberedFrom: 2f).Needs);
        Assert.AreEqual(DynamicNeeds.Team, new DynamicCondition(winning: true).Needs);
        Assert.AreEqual(DynamicNeeds.Team, new DynamicCondition(leaderDead: false).Needs);
        Assert.AreEqual(DynamicNeeds.Speed, new DynamicCondition(still: true).Needs);
        Assert.AreEqual(DynamicNeeds.Formation, new DynamicCondition(shieldWall: true).Needs);
        Assert.AreEqual(DynamicNeeds.Formation, new DynamicCondition(inBody: 3).Needs);
        Assert.AreEqual(DynamicNeeds.Health, new DynamicCondition(healthBelow: 0.5f).Needs);
        Assert.AreEqual(DynamicNeeds.Team | DynamicNeeds.Health, new DynamicCondition(winning: true, healthBelow: 0.5f).Needs);
        Assert.AreEqual(DynamicNeeds.None, new DynamicCondition().Needs);
    }

    [TestMethod]
    public void Braced_HoldsOnlyInAFormationThatStandsInTheSquare()
    {
        var sut = new DynamicCondition(braced: true);

        Assert.IsTrue(sut.Holds(Inputs(formation: new FormationReading(true, false, 30, square: true))));
        Assert.IsFalse(sut.Holds(Inputs(formation: new FormationReading(true, true, 30))), "a shield wall is not the square");
        Assert.IsFalse(sut.Holds(Inputs(formation: new FormationReading(false, false, 30, square: true))), "a troop with no formation is braced in none");
        Assert.AreEqual(DynamicNeeds.Formation, sut.Needs);
    }
}
