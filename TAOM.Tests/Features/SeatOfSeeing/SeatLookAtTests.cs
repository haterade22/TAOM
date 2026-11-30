using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Client.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Tests.Features.SeatOfSeeing;

/// <summary>The look-at point: the flight that puts a point on the ground in view, the glide to it, and the mailbox the strip writes it to.</summary>
[TestClass]
public class SeatLookAtTests
{
    private const float Eps = 0.01f;

    [TestCleanup]
    public void Cleanup() => SeatPresence.Set(false);

    [TestMethod]
    public void LookAtFlight_KeepsHeightYawAndPitch_AndBacksOffAlongTheLook()
    {
        var flight = new SeatFlight(0f, 0f, 20f, 0f, 0.6f);

        var result = SeatCameraMath.LookAtFlight(flight, 100f, 200f);

        Assert.AreEqual(20f, result.Height, Eps);
        Assert.AreEqual(0f, result.Yaw, Eps);
        Assert.AreEqual(0.6f, result.Pitch, Eps);
        Assert.AreEqual(100f, result.X, Eps);
        Assert.AreEqual(200f - 20f / (float)Math.Tan(0.6f), result.Y, Eps);
    }

    [TestMethod]
    public void LookAtFlight_AYawedView_BacksOffAlongItsForwardDirection()
    {
        var flight = new SeatFlight(0f, 0f, 20f, (float)(Math.PI / 2), 0.6f);

        var result = SeatCameraMath.LookAtFlight(flight, 100f, 200f);

        Assert.AreEqual(100f + 20f / (float)Math.Tan(0.6f), result.X, Eps);
        Assert.AreEqual(200f, result.Y, Eps);
    }

    [DataTestMethod]
    [DataRow(0.1f)]
    [DataRow(0f)]
    [DataRow(-0.3f)]
    public void LookAtFlight_AShallowOrUpwardLook_CapsTheBackOffAtFourHeights(float pitch)
    {
        var flight = new SeatFlight(0f, 0f, 20f, 0f, pitch);

        var result = SeatCameraMath.LookAtFlight(flight, 0f, 500f);

        Assert.AreEqual(500f - 80f, result.Y, Eps);
    }

    [TestMethod]
    public void LookAtFlight_ATargetThatIsNotARealNumber_ChangesNothing()
    {
        var flight = new SeatFlight(5f, 6f, 20f, 0.2f, 0.6f);

        Assert.AreEqual(flight, SeatCameraMath.LookAtFlight(flight, float.NaN, 1f));
        Assert.AreEqual(flight, SeatCameraMath.LookAtFlight(flight, 1f, float.PositiveInfinity));
    }

    [TestMethod]
    public void Step_BlendsFromTheStartToTheGoalOverHalfASecond()
    {
        var from = new SeatPose(0f, 0f, 20f, 0f, 0.6f);
        var goal = new SeatPose(10f, 20f, 30f, 0f, 0.6f);

        Assert.AreEqual(from, SeatFlyTo.Step(from, goal, 0f));
        Assert.AreEqual(5f, SeatFlyTo.Step(from, goal, SeatFlyTo.Seconds / 2f).X, Eps);
        Assert.AreEqual(goal, SeatFlyTo.Step(from, goal, SeatFlyTo.Seconds));
        Assert.AreEqual(goal, SeatFlyTo.Step(from, goal, 9f));
    }

    [TestMethod]
    public void Seconds_IsShorterThanTheEntryBlend() => Assert.IsTrue(SeatFlyTo.Seconds < SeatCameraMath.EntryBlendSeconds);

    [TestMethod]
    public void RequestLookAt_WhileSeated_IsTakenOnceThenGone()
    {
        SeatPresence.Set(true);

        SeatPresence.RequestLookAt(12f, 34f);

        Assert.IsTrue(SeatPresence.TakeLookAt(out var x, out var y));
        Assert.AreEqual(12f, x, Eps);
        Assert.AreEqual(34f, y, Eps);
        Assert.IsFalse(SeatPresence.TakeLookAt(out _, out _));
    }

    [TestMethod]
    public void RequestLookAt_WhileNotSeated_IsIgnored()
    {
        SeatPresence.Set(false);

        SeatPresence.RequestLookAt(1f, 2f);

        Assert.IsFalse(SeatPresence.TakeLookAt(out _, out _));
    }

    [TestMethod]
    public void Leaving_ClearsTheLookAtTheReserveAndThePointerFlag()
    {
        SeatPresence.Set(true);
        SeatPresence.RequestLookAt(1f, 2f);
        SeatPresence.SetCardsBottomReserve(170f);
        SeatPresence.SetPointerOverCard(true);

        SeatPresence.Set(false);

        Assert.IsFalse(SeatPresence.TakeLookAt(out _, out _));
        Assert.AreEqual(0f, SeatPresence.CardsBottomReserve);
        Assert.IsFalse(SeatPresence.PointerOverCard);
    }

    [TestMethod]
    public void SetCardsBottomReserve_ANegativeOrUnrealNumber_ReadsAsZero()
    {
        SeatPresence.SetCardsBottomReserve(-5f);
        Assert.AreEqual(0f, SeatPresence.CardsBottomReserve);

        SeatPresence.SetCardsBottomReserve(float.NaN);
        Assert.AreEqual(0f, SeatPresence.CardsBottomReserve);

        SeatPresence.SetCardsBottomReserve(170f);
        Assert.AreEqual(170f, SeatPresence.CardsBottomReserve);
    }
}
