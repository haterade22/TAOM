using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.MarshalsWord.Domain;

namespace TAOM.Tests.Features.MarshalsWord;

/// <summary>The pure rules of the order arrows: which legs a company's road has, and where the arrows sit along them.</summary>
[TestClass]
public class MarshalRouteRulesTests
{
    private static readonly RoutePoint[] NoQueue = Array.Empty<RoutePoint>();

    private static RouteRead Read(bool walking = false, bool target = false, float px = 0f, float py = 0f) =>
        new(1, new RoutePoint(px, py, 0f), walking, new RoutePoint(50f, 0f, 0f), target, new RoutePoint(0f, 80f, 0f));

    [TestMethod]
    public void Legs_ACompanyThatIsOnlyThePlayersOwnLord_HasNone_ThoughItWalksAimsAndHasQueuedPoints()
    {
        var alone = new RouteRead(1, new RoutePoint(0f, 0f, 0f), true, new RoutePoint(50f, 0f, 0f), true, new RoutePoint(0f, 80f, 0f), playerAlone: true);

        Assert.AreEqual(0, MarshalRouteRules.Legs(alone, new[] { new RoutePoint(50f, 30f, 0f) }).Count);
    }

    [DataTestMethod]
    [DataRow(1, true, true, "the player's lord alone")]
    [DataRow(2, true, false, "the player stands in a company with a soldier: it is a real company")]
    [DataRow(40, true, false, "a full company the player stands in")]
    [DataRow(1, false, false, "one soldier who is not the player")]
    [DataRow(0, true, false, "no units: no road anyway, through the missing position")]
    public void PlayerAlone_IsTrueOnlyForACompanyWhoseOneUnitIsTheMainAgent(int units, bool holdsMainAgent, bool expected, string why) =>
        Assert.AreEqual(expected, MarshalRouteRules.PlayerAlone(units, holdsMainAgent), why);

    [TestMethod]
    public void Legs_ACompanyThePlayerStandsInWithOthers_KeepsItsRoad()
    {
        var shared = new RouteRead(1, new RoutePoint(0f, 0f, 0f), true, new RoutePoint(50f, 0f, 0f), false, default, playerAlone: MarshalRouteRules.PlayerAlone(12, true));

        Assert.AreEqual(1, MarshalRouteRules.Legs(shared, NoQueue).Count);
    }

    [TestMethod]
    public void Legs_AStandingCompanyWithNothingQueued_HasNone()
    {
        Assert.AreEqual(0, MarshalRouteRules.Legs(Read(), NoQueue).Count);
    }

    [TestMethod]
    public void Legs_AWalkingCompany_HasOneWalkLegToItsOrderPoint()
    {
        var legs = MarshalRouteRules.Legs(Read(walking: true), NoQueue);

        Assert.AreEqual(1, legs.Count);
        Assert.AreEqual(LegKind.Walk, legs[0].Kind);
        Assert.AreEqual(50f, legs[0].ToX);
    }

    [TestMethod]
    public void Legs_QueuedPoints_FollowInOrder_FromTheOrderPointWhenWalking()
    {
        var legs = MarshalRouteRules.Legs(Read(walking: true), new[] { new RoutePoint(50f, 30f, 0f), new RoutePoint(80f, 30f, 0f) });

        Assert.AreEqual(3, legs.Count);
        Assert.AreEqual(LegKind.Queued, legs[1].Kind);
        Assert.AreEqual(50f, legs[1].FromX);
        Assert.AreEqual(30f, legs[1].ToY);
        Assert.AreEqual(30f, legs[2].FromY);
        Assert.AreEqual(80f, legs[2].ToX);
    }

    [TestMethod]
    public void Legs_QueuedPoints_StartAtTheCompany_WhenItIsNotWalking()
    {
        var legs = MarshalRouteRules.Legs(Read(px: 5f, py: 6f), new[] { new RoutePoint(40f, 6f, 0f) });

        Assert.AreEqual(1, legs.Count);
        Assert.AreEqual(5f, legs[0].FromX);
        Assert.AreEqual(6f, legs[0].FromY);
    }

    [TestMethod]
    public void Legs_APointUnderTheMinimumFromThePointBefore_IsSkipped()
    {
        var legs = MarshalRouteRules.Legs(Read(walking: true), new[] { new RoutePoint(51f, 0f, 0f), new RoutePoint(70f, 0f, 0f) });

        Assert.AreEqual(2, legs.Count);
        Assert.AreEqual(50f, legs[1].FromX, "the skipped point does not become the start of the next leg");
        Assert.AreEqual(70f, legs[1].ToX);
    }

    [TestMethod]
    public void Legs_ATarget_AddsARedLegFromTheCompanyToIt()
    {
        var legs = MarshalRouteRules.Legs(Read(target: true), NoQueue);

        Assert.AreEqual(1, legs.Count);
        Assert.AreEqual(LegKind.Attack, legs[0].Kind);
        Assert.AreEqual(0f, legs[0].FromX);
        Assert.AreEqual(80f, legs[0].ToY);
    }

    [TestMethod]
    public void Legs_ANonFinitePoint_DropsThatLeg_AndTheNextStartsFromTheLastGoodPoint()
    {
        var legs = MarshalRouteRules.Legs(Read(walking: true), new[] { new RoutePoint(float.NaN, 0f, 0f), new RoutePoint(float.PositiveInfinity, 0f, 0f), new RoutePoint(90f, 0f, 0f) });

        Assert.AreEqual(2, legs.Count);
        Assert.AreEqual(50f, legs[1].FromX);
        Assert.AreEqual(90f, legs[1].ToX);
    }

    [TestMethod]
    public void Legs_ANonFiniteCompanyPosition_GivesNoLegs()
    {
        var read = new RouteRead(1, new RoutePoint(float.NaN, 0f, 0f), true, new RoutePoint(50f, 0f, 0f), true, new RoutePoint(0f, 80f, 0f));

        Assert.AreEqual(0, MarshalRouteRules.Legs(read, new[] { new RoutePoint(60f, 0f, 0f) }).Count);
    }

    [TestMethod]
    public void Legs_ANonFiniteOrderPoint_DropsTheWalkLeg()
    {
        var read = new RouteRead(1, new RoutePoint(0f, 0f, 0f), true, new RoutePoint(float.NaN, 0f, 0f), false, default);

        Assert.AreEqual(0, MarshalRouteRules.Legs(read, NoQueue).Count);
    }

    [TestMethod]
    public void Yaw_TurnsTheMeshForwardAxisOntoTheLeg_AsVanillaTurnsItsOrderArrow()
    {
        // Mat3.RotateAboutUp(a) from the identity leaves f = (-sin a, cos a) (v1.5.7 Mat3.cs:79-86); the mesh points along f.
        foreach (var (dx, dy) in new[] { (1f, 0f), (0f, 1f), (-1f, 0f), (0f, -2f), (3f, 4f), (-5f, 12f) })
        {
            var yaw = MarshalRouteRules.Yaw(dx, dy);
            var length = Math.Sqrt(dx * dx + dy * dy);

            Assert.AreEqual(dx / length, -Math.Sin(yaw), 1e-5, $"forward x for ({dx}, {dy})");
            Assert.AreEqual(dy / length, Math.Cos(yaw), 1e-5, $"forward y for ({dx}, {dy})");
        }
    }

    [TestMethod]
    public void Yaw_IsZeroForNoLengthOrNoNumber()
    {
        Assert.AreEqual(0f, MarshalRouteRules.Yaw(0f, 0f));
        Assert.AreEqual(0f, MarshalRouteRules.Yaw(float.NaN, 1f));
        Assert.AreEqual(0f, MarshalRouteRules.Yaw(1f, float.PositiveInfinity));
    }

    private static RouteLeg Leg(float length, LegKind kind = LegKind.Walk) => new(kind, 0f, 0f, 0f, length, 0f, 0f);

    private static IReadOnlyList<ArrowPiece> Pieces(IReadOnlyList<RouteLeg> legs, int budget = 160) =>
        MarshalRouteRules.Pieces(legs, 5f, 4f, budget);

    [TestMethod]
    public void Pieces_ALeg_HasOneHeadThatEndsOnTheLegEnd()
    {
        var pieces = Pieces(new[] { Leg(20f) });

        var heads = pieces.Where(p => p.IsHead).ToList();
        Assert.AreEqual(1, heads.Count);
        Assert.AreEqual(16f, heads[0].FromX, 1e-5f);
        Assert.AreEqual(20f, heads[0].ToX, 1e-5f);
        Assert.AreEqual(4f, heads[0].Length, 1e-5f);
    }

    [TestMethod]
    public void Pieces_TheShaft_RunsUnbrokenFromTheLegStartToTheHead_InSegmentsNoLongerThanTheSegmentLength()
    {
        var shaft = Pieces(new[] { Leg(20f) }).Where(p => !p.IsHead).OrderBy(p => p.FromX).ToList();

        Assert.AreEqual(4, shaft.Count, "16 m of shaft in 5 m segments");
        Assert.AreEqual(0f, shaft[0].FromX, 1e-5f);
        for (var i = 1; i < shaft.Count; i++)
            Assert.AreEqual(shaft[i - 1].ToX, shaft[i].FromX, 1e-5f);
        Assert.AreEqual(16f, shaft[shaft.Count - 1].ToX, 1e-5f);
        Assert.IsTrue(shaft.All(p => p.Length <= 5f + 1e-5f && p.Length > 0f));
    }

    [TestMethod]
    public void Pieces_TheShaftSegments_StepBackFromTheHead_SoAWalkingCompanyMovesOnlyTheLastOne()
    {
        var before = Pieces(new[] { Leg(20f) }).Where(p => !p.IsHead).ToList();
        var after = Pieces(new[] { new RouteLeg(LegKind.Walk, 0.5f, 0f, 0f, 20f, 0f, 0f) }).Where(p => !p.IsHead).ToList();

        Assert.AreEqual(before.Count, after.Count);
        for (var i = 0; i < before.Count - 1; i++)
        {
            Assert.AreEqual(before[i].FromX, after[i].FromX, 1e-5f, $"segment {i} keeps its start");
            Assert.AreEqual(before[i].ToX, after[i].ToX, 1e-5f, $"segment {i} keeps its end");
        }

        Assert.AreEqual(0.5f, after[after.Count - 1].FromX, 1e-5f, "the segment at the company moves with it");
    }

    [TestMethod]
    public void Pieces_ALegShorterThanTheHead_IsAHeadAlone_FromStartToEnd()
    {
        var pieces = Pieces(new[] { Leg(3f) });

        Assert.AreEqual(1, pieces.Count);
        Assert.IsTrue(pieces[0].IsHead);
        Assert.AreEqual(0f, pieces[0].FromX);
        Assert.AreEqual(3f, pieces[0].ToX, 1e-5f);
    }

    [TestMethod]
    public void Pieces_KeepTheLegKind_DirectionAndHeight()
    {
        var leg = new RouteLeg(LegKind.Attack, 0f, 0f, 0f, 0f, 10f, 10f);

        var pieces = Pieces(new[] { leg });

        Assert.IsTrue(pieces.All(p => p.Kind == LegKind.Attack));
        Assert.IsTrue(pieces.All(p => p.FromX == 0f && p.ToX == 0f && p.ToY > p.FromY));
        var head = pieces.Single(p => p.IsHead);
        Assert.AreEqual(6f, head.FromY, 1e-5f);
        Assert.AreEqual(6f, head.FromZ, 1e-5f, "the height runs along the leg");
        Assert.AreEqual(10f, head.ToZ, 1e-5f);
    }

    [TestMethod]
    public void Pieces_ALegWithNoLength_HasNone()
    {
        Assert.AreEqual(0, Pieces(new[] { Leg(0f) }).Count);
    }

    [TestMethod]
    public void Pieces_TheBudgetIsShared_AndEveryLegKeepsItsHead()
    {
        var legs = new[] { Leg(3000f), Leg(20f, LegKind.Queued), Leg(20f, LegKind.Attack) };

        var pieces = Pieces(legs, 10);

        Assert.AreEqual(10, pieces.Count);
        Assert.AreEqual(3, pieces.Count(p => p.IsHead));
        Assert.IsTrue(pieces.Any(p => p.IsHead && p.Kind == LegKind.Queued));
        Assert.IsTrue(pieces.Any(p => p.IsHead && p.Kind == LegKind.Attack));
    }

    [TestMethod]
    public void Pieces_MoreLegsThanTheBudget_StopsAtTheBudget_WithHeads()
    {
        var legs = Enumerable.Range(0, 5).Select(_ => Leg(10f)).ToArray();

        var pieces = Pieces(legs, 3);

        Assert.AreEqual(3, pieces.Count);
        Assert.IsTrue(pieces.All(p => p.IsHead));
    }

    [TestMethod]
    public void Pieces_ACutLeg_SpreadsItsShaftEvenlyOverTheWholeShaft()
    {
        var shaft = Pieces(new[] { Leg(104f) }, 5).Where(p => !p.IsHead).OrderBy(p => p.FromX).ToList();

        Assert.AreEqual(4, shaft.Count);
        CollectionAssert.AreEqual(new[] { 0f, 25f, 50f, 75f }, shaft.Select(p => p.FromX).ToArray());
        Assert.AreEqual(100f, shaft[3].ToX, 1e-4f);
    }

    [TestMethod]
    public void Pieces_NoLegs_NoPieces()
    {
        Assert.AreEqual(0, Pieces(new List<RouteLeg>()).Count);
    }
}
