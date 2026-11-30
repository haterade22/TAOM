using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.Stamina;
using TAOM.Features.Stamina.Domain;
using TAOM.Features.Stamina.Hooks;

// A stamina-recovery boost from outside (#1652 slice 7, the staminaRegen aura of Troop Roles): one more factor on the regeneration of a soldier at rest,
// asked of StaminaHooks.RegenBoost, which the Troop Roles module sets so Stamina never names it. It scales recovery only: not the pool, not the cost
// of an action, not the pause after one. Stamina is off by default (EnableStamina), so with the switch off this does nothing at all.

namespace TAOM.Tests.Features.Stamina;

[TestClass]
public class StaminaRegenBoostTests
{
    private const float Delta = 0.0001f;
    private static readonly StaminaEconomy E = StaminaEconomy.Default;

    private static StaminaCell Cell(float max = 200f, float current = 100f) =>
        new StaminaCell(0f) { Max = max, Current = current };

    private static StaminaSample Idle(float boost, float now = 10f, float dt = 2f, bool blocking = false, bool running = false) =>
        new StaminaSample(now, dt, running, blocking, bowHeldSeconds: 0f, regenBoost: boost);

    [TestMethod]
    public void Step_RegenBoost_ScalesTheRecoveryOfASoldierAtRest()
    {
        var cell = Cell();

        StaminaService.Step(cell, Idle(boost: 1.5f), E);

        Assert.AreEqual(100f + 0.05f * 200f * 2f * 1.5f, cell.Current, Delta);
    }

    [TestMethod]
    public void Step_NoBoost_IsTheOldStep()
    {
        var plain = Cell();
        var one = Cell();

        StaminaService.Step(plain, new StaminaSample(10f, 2f, false, false, 0f), E);
        StaminaService.Step(one, Idle(boost: 1f), E);

        Assert.AreEqual(plain.Current, one.Current, "a sample that names no boost answers as it did");
        Assert.AreEqual(120f, plain.Current, Delta);
    }

    [TestMethod]
    public void Step_RegenBoost_MultipliesOnTopOfThePeoplesRegenFactor()
    {
        var cell = Cell();
        cell.RegenFactor = 1.2f;

        StaminaService.Step(cell, Idle(boost: 2f), E);

        Assert.AreEqual(100f + 0.05f * 200f * 1.2f * 2f * 2f, cell.Current, Delta);
    }

    [TestMethod]
    public void Step_RegenBoost_MultipliesOnTopOfTheBlockingRate()
    {
        var cell = Cell();

        StaminaService.Step(cell, Idle(boost: 2f, blocking: true), E);

        Assert.AreEqual(100f + 0.05f * 200f * 2f * E.BlockingRegen * 2f, cell.Current, Delta);
    }

    [TestMethod]
    public void Step_RegenBoost_MultipliesOnTopOfTheExhaustedRate()
    {
        var cell = Cell(current: 0f);
        cell.Publish(StaminaBand.Exhausted, 0f);

        StaminaService.Step(cell, Idle(boost: 2f), E);

        Assert.AreEqual(0.05f * 200f * 2f * E.ExhaustedRegen * 2f, cell.Current, Delta);
    }

    [TestMethod]
    public void Step_RegenBoost_DoesNothingWhileRunning_ARunningSoldierDoesNotRecover()
    {
        var plain = Cell(current: 190f);
        var boosted = Cell(current: 190f);

        StaminaService.Step(plain, Idle(boost: 1f, running: true), E);
        StaminaService.Step(boosted, Idle(boost: 3f, running: true), E);

        Assert.AreEqual(plain.Current, boosted.Current, Delta);
        Assert.IsTrue(boosted.Current < 190f, "he drained, boosted or not");
    }

    [TestMethod]
    public void Step_RegenBoost_DoesNotEndTheRegenerationPauseAfterAnAction()
    {
        var cell = Cell(current: 50f);
        StaminaService.Charge(cell, 10f, now: 10f, E);

        StaminaService.Step(cell, Idle(boost: 4f, now: 11f, dt: 1f), E);

        Assert.AreEqual(40f, cell.Current, Delta, "the pause is the soldier's own and a boost does not shorten it");
    }

    [TestMethod]
    public void Step_RegenBoost_NeverPassesThePool()
    {
        var cell = Cell(current: 199f);

        StaminaService.Step(cell, Idle(boost: 5f, dt: 4f), E);

        Assert.AreEqual(200f, cell.Current);
    }

    [TestMethod]
    public void Step_RegenBoost_ChangesNeitherThePoolNorTheCostOfAnAction()
    {
        var cell = Cell();

        StaminaService.Step(cell, Idle(boost: 3f), E);

        Assert.AreEqual(200f, cell.Max);
        Assert.AreEqual(1f, cell.CostFactor);
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(0f)]
    [DataRow(-2f)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(float.NegativeInfinity)]
    public void Step_ABoostThatIsNotAPositiveFiniteNumber_IsNoBoost(float boost)
    {
        var cell = Cell();

        StaminaService.Step(cell, Idle(boost: boost), E);

        Assert.AreEqual(120f, cell.Current, Delta);
    }

    [TestMethod]
    public void RegenBoostFactor_IsHeldToFiveTimesTheOrdinaryRate()
    {
        Assert.AreEqual(1f, StaminaService.RegenBoostFactor(1f));
        Assert.AreEqual(2.5f, StaminaService.RegenBoostFactor(2.5f));
        Assert.AreEqual(5f, StaminaService.RegenBoostFactor(5f));
        Assert.AreEqual(5f, StaminaService.RegenBoostFactor(40f), "a boost no one asked for is not a refill");
        Assert.AreEqual(1f, StaminaService.RegenBoostFactor(float.NaN));
    }

    [TestMethod]
    public void TheHook_UnsetOrAskedOfNobody_GivesOne()
    {
        var before = StaminaHooks.RegenBoost;
        try
        {
            StaminaHooks.RegenBoost = null;
            Assert.AreEqual(1f, StaminaHooks.RegenBoostOf(null));

            StaminaHooks.RegenBoost = agent => 3f;
            Assert.AreEqual(1f, StaminaHooks.RegenBoostOf(null), "no agent, no boost, whatever the hook would say");
        }
        finally
        {
            StaminaHooks.RegenBoost = before;
        }
    }
}
