using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TaleWorlds.MountAndBlade;

namespace TAOM.Tests.Features.TroopRoles;

/// <summary>
/// What the brace probe's AI input component does to one soldier's input (#1652 slice 10): it asks for the alternative usage once, and holds the soldier still while it is armed.
/// The masks are the engine's values, pinned against the enums so an engine update that moves a bit fails here.
/// </summary>
[TestClass]
public class BraceProbeInputRulesTests
{
    private const uint Forward = (uint)Agent.MovementControlFlag.Forward;
    private const uint Action = (uint)Agent.MovementControlFlag.Action;

    [TestMethod]
    public void TheConstants_AreTheEnginesValues()
    {
        Assert.AreEqual((uint)Agent.EventControlFlag.ToggleAlternativeWeapon, BraceProbeInputRules.ToggleEvent);
        Assert.AreEqual((uint)Agent.MovementControlFlag.MoveMask, BraceProbeInputRules.MoveMask);
        Assert.AreEqual((uint)Agent.MovementControlFlag.AttackMask, BraceProbeInputRules.AttackMask);
        Assert.AreEqual((uint)Agent.MovementControlFlag.DefendMask, BraceProbeInputRules.DefendMask);
        Assert.AreEqual((uint)Agent.MovementControlFlag.DefendBlock, BraceProbeInputRules.DefendBlock);
    }

    [TestMethod]
    public void Apply_FirstCallWhileUsageIsNotBrace_AddsTheToggleAndReportsIt()
    {
        var result = BraceProbeInputRules.Apply((uint)Agent.EventControlFlag.Crouch, Forward, toggleCount: 0, millisecondsSinceToggle: 0, usageIsBrace: false);

        Assert.AreEqual((uint)Agent.EventControlFlag.Crouch | BraceProbeInputRules.ToggleEvent, result.Events, "the AI's own event flags stay");
        Assert.IsTrue(result.Toggled);
    }

    [TestMethod]
    public void Apply_AllThreeTogglesSpent_AddsNothing()
    {
        var result = BraceProbeInputRules.Apply(0u, 0u, toggleCount: 3, millisecondsSinceToggle: 5000, usageIsBrace: false);

        Assert.AreEqual(0u, result.Events);
        Assert.IsFalse(result.Toggled);
    }

    [TestMethod]
    public void Apply_UsageAlreadyBrace_AddsNoToggle_SoItDoesNotSwitchTheBraceOff()
    {
        var result = BraceProbeInputRules.Apply(0u, 0u, toggleCount: 0, millisecondsSinceToggle: 0, usageIsBrace: true);

        Assert.AreEqual(0u, result.Events);
        Assert.IsFalse(result.Toggled);
    }

    [TestMethod]
    public void Apply_StripsTheMoveTheAttackAndTheDefendBits_AndKeepsTheRest()
    {
        var all = Forward | (uint)Agent.MovementControlFlag.StrafeLeft | (uint)Agent.MovementControlFlag.TurnRight | (uint)Agent.MovementControlFlag.AttackUp
            | (uint)Agent.MovementControlFlag.DefendLeft | (uint)Agent.MovementControlFlag.DefendAuto | (uint)Agent.MovementControlFlag.DefendBlock | Action;

        var result = BraceProbeInputRules.Apply(0u, all, toggleCount: 3, millisecondsSinceToggle: 0, usageIsBrace: false);

        Assert.AreEqual(Action, result.Movement, "only the action bit is not movement, attack or defend");
    }

    [TestMethod]
    public void Apply_EveryDirectionOfMoveAttackAndDefend_LeavesNone()
    {
        var result = BraceProbeInputRules.Apply(0u, BraceProbeInputRules.MoveMask | BraceProbeInputRules.AttackMask | BraceProbeInputRules.DefendMask | BraceProbeInputRules.DefendBlock, 3, 0, false);

        Assert.AreEqual(0u, result.Movement);
    }

    [TestMethod]
    public void Apply_NoInputAtAll_ChangesNothingButTheToggle()
    {
        var result = BraceProbeInputRules.Apply(0u, 0u, toggleCount: 0, millisecondsSinceToggle: 0, usageIsBrace: false);

        Assert.AreEqual(0u, result.Movement);
        Assert.AreEqual(BraceProbeInputRules.ToggleEvent, result.Events);
    }

    // ---- the retry: at most three toggles a soldier, one second apart ----

    [TestMethod]
    public void TheLimits_AreThreeTogglesOneSecondApart()
    {
        Assert.AreEqual(3, BraceProbeInputRules.MaxToggles);
        Assert.AreEqual(1000, BraceProbeInputRules.RetryMilliseconds);
    }

    [TestMethod]
    public void ShouldToggle_TheFirstOneIsDueAtOnce_WhateverTheClockSays()
    {
        Assert.IsTrue(BraceProbeInputRules.ShouldToggle(0, 0, usageIsBrace: false));
        Assert.IsTrue(BraceProbeInputRules.ShouldToggle(0, int.MaxValue, usageIsBrace: false));
    }

    [DataTestMethod]
    [DataRow(1, 999, false)]
    [DataRow(1, 1000, true)]
    [DataRow(1, 4000, true)]
    [DataRow(2, 999, false)]
    [DataRow(2, 1000, true)]
    [DataRow(3, 1000, false)]
    [DataRow(3, 60000, false)]
    [DataRow(4, 60000, false)]
    public void ShouldToggle_ARetryNeedsOneSecondSinceTheLastToggle_AndStopsAtThree(int sent, int sinceMs, bool expected)
    {
        Assert.AreEqual(expected, BraceProbeInputRules.ShouldToggle(sent, sinceMs, usageIsBrace: false));
    }

    [DataTestMethod]
    [DataRow(0, 0)]
    [DataRow(1, 1000)]
    [DataRow(2, 9000)]
    public void ShouldToggle_ABracingUsage_NeverToggles_BecauseTheToggleWouldSwitchItOff(int sent, int sinceMs)
    {
        Assert.IsFalse(BraceProbeInputRules.ShouldToggle(sent, sinceMs, usageIsBrace: true));
    }

    [TestMethod]
    public void Apply_ARetryAfterOneSecondWithTheUsageStillNotBrace_AddsTheToggleAgain()
    {
        var result = BraceProbeInputRules.Apply(0u, Forward, toggleCount: 1, millisecondsSinceToggle: 1000, usageIsBrace: false);

        Assert.AreEqual(BraceProbeInputRules.ToggleEvent, result.Events);
        Assert.IsTrue(result.Toggled);
    }

    [TestMethod]
    public void Apply_BeforeTheSecondIsUp_OrOnceTheUsageChanged_AddsNoRetry()
    {
        Assert.IsFalse(BraceProbeInputRules.Apply(0u, 0u, toggleCount: 1, millisecondsSinceToggle: 500, usageIsBrace: false).Toggled);
        Assert.IsFalse(BraceProbeInputRules.Apply(0u, 0u, toggleCount: 1, millisecondsSinceToggle: 5000, usageIsBrace: true).Toggled);
    }
}
