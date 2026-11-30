using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.WeaponChoice;

namespace TAOM.Tests.Features.WeaponChoice;

/// <summary>
/// Which slot a foot soldier draws when cavalry rides at his formation, when a
/// formation's charge state starts and ends, and which soldiers may get the order (#1666).
/// </summary>
[TestClass]
public class PolearmReadinessTests
{
    private const CarriedKind Sword = CarriedKind.OtherMelee;
    private const CarriedKind Spear = CarriedKind.Polearm;
    private const CarriedKind Pike = CarriedKind.PolearmNoShield;
    private const CarriedKind None = CarriedKind.None;
    private const CarriedKind Bow = CarriedKind.Launcher;
    private const CarriedKind Shield = CarriedKind.Other;

    [TestMethod]
    public void PickSlot_SwordInHandSpearOnBack_IsTheSpearSlot()
        => Assert.AreEqual(1, PolearmReadiness.PickSlot(0, holdsShield: false, Sword, Spear, None, None));

    [TestMethod]
    public void PickSlot_SpearInALaterSlot_IsThatSlot()
        => Assert.AreEqual(3, PolearmReadiness.PickSlot(1, holdsShield: false, Shield, Sword, None, Spear));

    [TestMethod]
    public void PickSlot_PolearmAlreadyInHand_IsNoSlot()
        => Assert.AreEqual(PolearmReadiness.NoSlot, PolearmReadiness.PickSlot(1, false, Sword, Spear, None, None));

    [TestMethod]
    public void PickSlot_NoShieldPolearmAlreadyInHand_IsNoSlot()
        => Assert.AreEqual(PolearmReadiness.NoSlot, PolearmReadiness.PickSlot(1, false, Sword, Pike, Spear, None));

    [TestMethod]
    public void PickSlot_NoPolearmCarried_IsNoSlot()
        => Assert.AreEqual(PolearmReadiness.NoSlot, PolearmReadiness.PickSlot(0, false, Sword, Sword, Bow, None));

    [TestMethod]
    public void PickSlot_BowInHand_IsNoSlot()
        => Assert.AreEqual(PolearmReadiness.NoSlot, PolearmReadiness.PickSlot(0, false, Bow, Spear, None, None));

    [TestMethod]
    public void PickSlot_EmptyHand_IsNoSlot()
        => Assert.AreEqual(PolearmReadiness.NoSlot, PolearmReadiness.PickSlot(PolearmReadiness.NoSlot, false, Sword, Spear, None, None));

    [TestMethod]
    public void PickSlot_MainHandIndexOutsideTheFourSlots_IsNoSlot()
    {
        // The extra slot (a carried banner) is index 4: its bearer keeps the banner.
        Assert.AreEqual(PolearmReadiness.NoSlot, PolearmReadiness.PickSlot(4, false, Sword, Spear, None, None));
        Assert.AreEqual(PolearmReadiness.NoSlot, PolearmReadiness.PickSlot(-7, false, Sword, Spear, None, None));
    }

    [TestMethod]
    public void PickSlot_ShieldHeldAndOnlyANoShieldPolearm_IsNoSlot()
        => Assert.AreEqual(PolearmReadiness.NoSlot, PolearmReadiness.PickSlot(0, holdsShield: true, Sword, Pike, None, None));

    [TestMethod]
    public void PickSlot_ShieldHeld_TakesTheOneHandPolearmAndSkipsTheNoShieldOne()
        => Assert.AreEqual(2, PolearmReadiness.PickSlot(0, holdsShield: true, Sword, Pike, Spear, None));

    [TestMethod]
    public void PickSlot_NoShield_TakesANoShieldPolearm()
        => Assert.AreEqual(1, PolearmReadiness.PickSlot(0, holdsShield: false, Sword, Pike, None, None));

    [TestMethod]
    public void PickSlot_NoShieldAndBothKinds_PrefersTheNoShieldPolearm()
        => Assert.AreEqual(2, PolearmReadiness.PickSlot(0, holdsShield: false, Sword, Spear, Pike, None));

    [TestMethod]
    public void Step_ThreatStarts_IsOnsetOnce()
    {
        var watch = default(ChargeWatch);
        Assert.AreEqual(ChargeChange.Onset, PolearmReadiness.Step(ref watch, threatened: true, dt: 0.5f, holdSeconds: 3f));
        Assert.AreEqual(ChargeChange.None, PolearmReadiness.Step(ref watch, true, 0.5f, 3f));
        Assert.IsTrue(watch.Charged);
    }

    [TestMethod]
    public void Step_NoThreat_IsNone()
    {
        var watch = default(ChargeWatch);
        for (var i = 0; i < 20; i++)
            Assert.AreEqual(ChargeChange.None, PolearmReadiness.Step(ref watch, false, 0.5f, 3f));
    }

    [TestMethod]
    public void Step_ThreatGoneForTheHoldTime_IsReleaseOnce()
    {
        var watch = default(ChargeWatch);
        PolearmReadiness.Step(ref watch, true, 0.5f, 3f);
        for (var i = 0; i < 5; i++)           // 2.5 s quiet: still charged
            Assert.AreEqual(ChargeChange.None, PolearmReadiness.Step(ref watch, false, 0.5f, 3f));
        Assert.AreEqual(ChargeChange.Release, PolearmReadiness.Step(ref watch, false, 0.5f, 3f));
        Assert.IsFalse(watch.Charged);
        Assert.AreEqual(ChargeChange.None, PolearmReadiness.Step(ref watch, false, 0.5f, 3f));
    }

    [TestMethod]
    public void Step_ThreatReturnsInsideTheHold_GivesNoSecondOnsetAndRestartsTheQuietClock()
    {
        var watch = default(ChargeWatch);
        PolearmReadiness.Step(ref watch, true, 0.5f, 3f);
        for (var i = 0; i < 4; i++)
            PolearmReadiness.Step(ref watch, false, 0.5f, 3f);
        Assert.AreEqual(ChargeChange.None, PolearmReadiness.Step(ref watch, true, 0.5f, 3f));
        for (var i = 0; i < 5; i++)
            Assert.AreEqual(ChargeChange.None, PolearmReadiness.Step(ref watch, false, 0.5f, 3f));
        Assert.AreEqual(ChargeChange.Release, PolearmReadiness.Step(ref watch, false, 0.5f, 3f));
    }

    [TestMethod]
    public void Step_ThreatAfterARelease_IsANewOnset()
    {
        var watch = default(ChargeWatch);
        PolearmReadiness.Step(ref watch, true, 0.5f, 0.5f);
        Assert.AreEqual(ChargeChange.Release, PolearmReadiness.Step(ref watch, false, 0.5f, 0.5f));
        Assert.AreEqual(ChargeChange.Onset, PolearmReadiness.Step(ref watch, true, 0.5f, 0.5f));
    }

    [TestMethod]
    public void Step_ZeroHold_ReleasesOnTheFirstQuietTick()
    {
        var watch = default(ChargeWatch);
        PolearmReadiness.Step(ref watch, true, 0.5f, 0f);
        Assert.AreEqual(ChargeChange.Release, PolearmReadiness.Step(ref watch, false, 0.5f, 0f));
    }

    [DataTestMethod]
    [DataRow(float.NaN, 3f)]
    [DataRow(-1f, 3f)]
    [DataRow(float.PositiveInfinity, 3f)]
    [DataRow(0.5f, float.NaN)]
    [DataRow(0.5f, float.PositiveInfinity)]
    [DataRow(0.5f, -1f)]
    public void Step_BadTimeStepOrHold_KeepsTheStateAndNeverReleases(float dt, float hold)
    {
        var watch = default(ChargeWatch);
        PolearmReadiness.Step(ref watch, true, 0.5f, 3f);
        for (var i = 0; i < 50; i++)
            Assert.AreEqual(ChargeChange.None, PolearmReadiness.Step(ref watch, false, dt, hold));
        Assert.IsTrue(watch.Charged);
    }

    private static bool May(bool live = true, bool human = true, bool ai = true, bool mounted = false,
        bool fleeing = false, bool detached = false, bool usingObject = false, bool mayWield = true, bool banner = false,
        bool armIdle = true)
        => PolearmReadiness.MayOrder(live, human, ai, mounted, fleeing, detached, usingObject, mayWield, banner, armIdle);

    [TestMethod]
    public void MayOrder_AFootSoldierOfOursStandingReady_IsTrue() => Assert.IsTrue(May());

    [TestMethod]
    public void MayOrder_DeadOrDeletedSoldier_IsFalse() => Assert.IsFalse(May(live: false));

    [TestMethod]
    public void MayOrder_Mount_IsFalse() => Assert.IsFalse(May(human: false));

    [TestMethod]
    public void MayOrder_PlayerControlledSoldier_IsFalse() => Assert.IsFalse(May(ai: false));

    [TestMethod]
    public void MayOrder_Rider_IsFalse() => Assert.IsFalse(May(mounted: true));

    [TestMethod]
    public void MayOrder_FleeingSoldier_IsFalse() => Assert.IsFalse(May(fleeing: true));

    [TestMethod]
    public void MayOrder_DetachedSoldier_IsFalse() => Assert.IsFalse(May(detached: true));

    [TestMethod]
    public void MayOrder_SoldierAtAMachineOrLadder_IsFalse() => Assert.IsFalse(May(usingObject: true));

    [TestMethod]
    public void MayOrder_SoldierWhoMayNotWieldOrAttack_IsFalse() => Assert.IsFalse(May(mayWield: false));

    [TestMethod]
    public void MayOrder_BannerCarrier_IsFalse() => Assert.IsFalse(May(banner: true));

    [TestMethod]
    public void MayOrder_SoldierInAnAttackOrBlock_IsFalse() => Assert.IsFalse(May(armIdle: false));
}
