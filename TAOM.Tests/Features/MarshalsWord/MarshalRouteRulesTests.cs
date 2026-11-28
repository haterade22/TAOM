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
    public void Heading_IsTheAngleOfTheLeg_AndZeroForNone()
    {
        Assert.AreEqual(0.0, MarshalRouteRules.Heading(1f, 0f), 1e-6);
        Assert.AreEqual(Math.PI / 2, MarshalRouteRules.Heading(0f, 3f), 1e-6);
        Assert.AreEqual(0.0, MarshalRouteRules.Heading(0f, 0f));
        Assert.AreEqual(0.0, MarshalRouteRules.Heading(float.NaN, 1f));
    }

    private static RouteLeg Leg(float length, LegKind kind = LegKind.Walk) => new(kind, 0f, 0f, 0f, length, 0f, 0f);

    [TestMethod]
    public void Dashes_SitHalfASpacingIn_ThenEverySpacing()
    {
        var marks = MarshalRouteRules.Dashes(new[] { Leg(10f) }, 3f, 160);

        CollectionAssert.AreEqual(new[] { 1.5f, 4.5f, 7.5f }, marks.Select(m => m.X).ToArray());
        Assert.IsTrue(marks.All(m => m.Heading == 0f && m.Kind == LegKind.Walk));
    }

    [TestMethod]
    public void Dashes_ALegShorterThanTheSpacing_GetsOneArrowAtItsMiddle()
    {
        var marks = MarshalRouteRules.Dashes(new[] { Leg(2f) }, 3f, 160);

        Assert.AreEqual(1, marks.Count);
        Assert.AreEqual(1f, marks[0].X);
    }

    [TestMethod]
    public void Dashes_KeepTheLegHeadingAndKind()
    {
        var leg = new RouteLeg(LegKind.Attack, 0f, 0f, 0f, 0f, 10f, 0f);

        var marks = MarshalRouteRules.Dashes(new[] { leg }, 3f, 160);

        Assert.AreEqual((float)(Math.PI / 2), marks[0].Heading, 1e-5f);
        Assert.AreEqual(LegKind.Attack, marks[0].Kind);
        Assert.AreEqual(1.5f, marks[0].Y, 1e-5f);
    }

    [TestMethod]
    public void Dashes_TheBudgetIsShared_AndEveryLegKeepsAnArrow()
    {
        var legs = new[] { Leg(3000f), Leg(5f, LegKind.Queued), Leg(5f, LegKind.Attack) };

        var marks = MarshalRouteRules.Dashes(legs, 3f, 10);

        Assert.AreEqual(10, marks.Count);
        Assert.IsTrue(marks.Any(m => m.Kind == LegKind.Queued));
        Assert.IsTrue(marks.Any(m => m.Kind == LegKind.Attack));
    }

    [TestMethod]
    public void Dashes_MoreLegsThanTheBudget_StopsAtTheBudget()
    {
        var legs = Enumerable.Range(0, 5).Select(_ => Leg(10f)).ToArray();

        Assert.AreEqual(3, MarshalRouteRules.Dashes(legs, 3f, 3).Count);
    }

    [TestMethod]
    public void Dashes_ACutLeg_SpreadsItsArrowsAlongTheWholeLeg()
    {
        var marks = MarshalRouteRules.Dashes(new[] { Leg(100f) }, 3f, 4);

        CollectionAssert.AreEqual(new[] { 12.5f, 37.5f, 62.5f, 87.5f }, marks.Select(m => m.X).ToArray());
    }

    [TestMethod]
    public void Dashes_NoLegs_NoArrows()
    {
        Assert.AreEqual(0, MarshalRouteRules.Dashes(new List<RouteLeg>(), 3f, 160).Count);
    }
}
