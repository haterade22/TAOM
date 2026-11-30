using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.WeaponChoice;

namespace TAOM.Tests.Features.WeaponChoice;

/// <summary>
/// The polearm favour of a foot soldier who carries a polearm and a one or two handed weapon
/// (#1666). The engine multiplies it into the polearm's score with no clamp (native chooser,
/// RVA 0x69D9D0 in the v1.5.7 client), so the rule keeps it inside a safe range itself.
/// </summary>
[TestClass]
public class WeaponFavorRulesTests
{
    private static readonly WeaponChoiceTuning Tuning = new(skillFavor: 1.3f, siegePolearmFavor: 0.5f, chargePolearmFavor: 3f);

    private static float Favor(BattleKind kind, bool dual = true, bool charged = false, int polearm = 100, int melee = 100,
        float current = 1f, bool situation = true, bool charge = true, WeaponChoiceTuning? tuning = null)
        => WeaponFavorRules.PolearmFavor(current, kind, dual, charged, polearm, melee, tuning ?? Tuning, situation, charge);

    [TestMethod]
    public void PolearmFavor_NotADualCarrier_IsUnchanged()
    {
        Assert.AreEqual(1f, Favor(BattleKind.Field, dual: false, charged: true, polearm: 300, melee: 10));
        Assert.AreEqual(1f, Favor(BattleKind.Siege, dual: false));
    }

    [TestMethod]
    public void PolearmFavor_MissionThatIsNoBattle_IsUnchanged()
        => Assert.AreEqual(1f, Favor(BattleKind.None, charged: true, polearm: 300, melee: 10));

    [TestMethod]
    public void PolearmFavor_FieldAndBetterWithThePolearm_IsTheSkillFavour()
        => Assert.AreEqual(1.3f, Favor(BattleKind.Field, polearm: 150, melee: 100));

    [TestMethod]
    public void PolearmFavor_FieldAndBetterWithTheSidearm_IsOneOverTheSkillFavour()
        => Assert.AreEqual(1f / 1.3f, Favor(BattleKind.Field, polearm: 100, melee: 150), 1e-6f);

    [TestMethod]
    public void PolearmFavor_FieldAndEqualSkills_IsUnchanged()
        => Assert.AreEqual(1f, Favor(BattleKind.Field, polearm: 120, melee: 120));

    [TestMethod]
    public void PolearmFavor_Charged_IsTheChargeFavourWhateverTheSkills()
    {
        Assert.AreEqual(3f, Favor(BattleKind.Field, charged: true, polearm: 10, melee: 300));
        Assert.AreEqual(3f, Favor(BattleKind.Field, charged: true, polearm: 300, melee: 10));
    }

    [TestMethod]
    public void PolearmFavor_ChargedWithTheChargeSwitchOff_FollowsTheSkillRule()
        => Assert.AreEqual(1f / 1.3f, Favor(BattleKind.Field, charged: true, polearm: 10, melee: 300, charge: false), 1e-6f);

    [TestMethod]
    public void PolearmFavor_ChargedWithTheSituationSwitchOff_IsStillTheChargeFavour()
        => Assert.AreEqual(3f, Favor(BattleKind.Field, charged: true, situation: false));

    [TestMethod]
    public void PolearmFavor_FieldWithTheSituationSwitchOff_IsUnchanged()
        => Assert.AreEqual(1f, Favor(BattleKind.Field, polearm: 300, melee: 10, situation: false));

    [TestMethod]
    public void PolearmFavor_Siege_IsTheSiegeFavourWhateverTheSkills()
    {
        Assert.AreEqual(0.5f, Favor(BattleKind.Siege, polearm: 300, melee: 10));
        Assert.AreEqual(0.5f, Favor(BattleKind.Siege, polearm: 10, melee: 300));
    }

    [TestMethod]
    public void PolearmFavor_SiegeIgnoresACharge()
        => Assert.AreEqual(0.5f, Favor(BattleKind.Siege, charged: true));

    [TestMethod]
    public void PolearmFavor_SiegeWithTheSituationSwitchOff_IsUnchanged()
        => Assert.AreEqual(1f, Favor(BattleKind.Siege, situation: false));

    // The standing wall of a Dismount order (StandWeaponFavor) wrote a favour above 1 before this rule runs.
    [TestMethod]
    public void PolearmFavor_AnEarlierFavourAboveOne_IsNeverLowered()
    {
        Assert.AreEqual(2f, Favor(BattleKind.Field, polearm: 10, melee: 300, current: 2f));
        Assert.AreEqual(2f, Favor(BattleKind.Field, polearm: 300, melee: 10, current: 2f));
        Assert.AreEqual(2f, Favor(BattleKind.Siege, current: 2f));
    }

    [TestMethod]
    public void PolearmFavor_AnEarlierFavourAboveOne_IsRaisedToAHigherChargeFavour()
    {
        Assert.AreEqual(3f, Favor(BattleKind.Field, charged: true, current: 2f));
        Assert.AreEqual(4f, Favor(BattleKind.Field, charged: true, current: 4f));
    }

    [TestMethod]
    public void PolearmFavor_NaNCurrent_IsReturnedUntouched()
        => Assert.IsTrue(float.IsNaN(Favor(BattleKind.Field, charged: true, current: float.NaN)));

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(0.9f)]       // below 1: a charge favour never lowers the polearm
    [DataRow(4.5f)]       // above the ceiling
    public void PolearmFavor_BadChargeFavour_HasNoEffect(float bad)
        => Assert.AreEqual(1f, Favor(BattleKind.Field, charged: true, situation: false,
            tuning: new WeaponChoiceTuning(1.3f, 0.5f, bad)));

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.NegativeInfinity)]
    [DataRow(0f)]         // zero would let the engine sheathe the weapon when the sidearm scores nothing
    [DataRow(0.05f)]      // below the floor
    [DataRow(1.2f)]       // above 1: the siege favour never raises the polearm
    public void PolearmFavor_BadSiegeFavour_HasNoEffect(float bad)
        => Assert.AreEqual(1f, Favor(BattleKind.Siege, tuning: new WeaponChoiceTuning(1.3f, bad, 3f)));

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(0.5f)]
    [DataRow(3.5f)]
    public void PolearmFavor_BadSkillFavour_HasNoEffect(float bad)
    {
        var tuning = new WeaponChoiceTuning(bad, 0.5f, 3f);
        Assert.AreEqual(1f, Favor(BattleKind.Field, polearm: 300, melee: 10, tuning: tuning));
        Assert.AreEqual(1f, Favor(BattleKind.Field, polearm: 10, melee: 300, tuning: tuning));
    }

    [TestMethod]
    public void PolearmFavor_ChargeFavourBelowTheSkillFavour_NeverLowersAPolearmSkilledSoldier()
    {
        var tuning = new WeaponChoiceTuning(skillFavor: 2f, siegePolearmFavor: 0.5f, chargePolearmFavor: 1f);

        Assert.AreEqual(2f, Favor(BattleKind.Field, charged: true, polearm: 150, melee: 100, tuning: tuning));
    }

    [TestMethod]
    public void PolearmFavor_ChargedAndBetterWithTheSidearm_IsTheChargeFavourNotTheLoweredOne()
    {
        var tuning = new WeaponChoiceTuning(skillFavor: 2f, siegePolearmFavor: 0.5f, chargePolearmFavor: 1f);

        Assert.AreEqual(1f, Favor(BattleKind.Field, charged: true, polearm: 100, melee: 150, tuning: tuning));
    }

    [TestMethod]
    public void IsDualCarrier_PolearmAndSidearm_IsTrue()
    {
        Assert.IsTrue(WeaponFavorRules.IsDualCarrier(CarriedKind.OtherMelee, CarriedKind.Polearm, CarriedKind.Other, CarriedKind.None));
        Assert.IsTrue(WeaponFavorRules.IsDualCarrier(CarriedKind.PolearmNoShield, CarriedKind.None, CarriedKind.None, CarriedKind.OtherMelee));
    }

    [TestMethod]
    public void IsDualCarrier_OnlyOneOfTheTwo_IsFalse()
    {
        Assert.IsFalse(WeaponFavorRules.IsDualCarrier(CarriedKind.Polearm, CarriedKind.PolearmNoShield, CarriedKind.Other, CarriedKind.None));
        Assert.IsFalse(WeaponFavorRules.IsDualCarrier(CarriedKind.OtherMelee, CarriedKind.OtherMelee, CarriedKind.Other, CarriedKind.None));
        Assert.IsFalse(WeaponFavorRules.IsDualCarrier(CarriedKind.None, CarriedKind.None, CarriedKind.None, CarriedKind.None));
    }

    [TestMethod]
    public void IsDualCarrier_ABowOrCrossbowInAnySlot_IsFalse()
    {
        // An archer keeps the engine's own choice between his bow, his spear and his sword.
        Assert.IsFalse(WeaponFavorRules.IsDualCarrier(CarriedKind.Launcher, CarriedKind.Other, CarriedKind.Polearm, CarriedKind.OtherMelee));
        Assert.IsFalse(WeaponFavorRules.IsDualCarrier(CarriedKind.OtherMelee, CarriedKind.Polearm, CarriedKind.None, CarriedKind.Launcher));
    }

    [TestMethod]
    public void IsDualCarrier_AThrownWeaponOrShieldBesideTheTwo_IsStillTrue()
        => Assert.IsTrue(WeaponFavorRules.IsDualCarrier(CarriedKind.OtherMelee, CarriedKind.Polearm, CarriedKind.Other, CarriedKind.Other));

    [TestMethod]
    public void PolearmFavor_BoundaryValues_AreAccepted()
    {
        var tuning = new WeaponChoiceTuning(WeaponFavorRules.MaxSkillFavor, WeaponFavorRules.MinFavor, WeaponFavorRules.MaxFavor);
        Assert.AreEqual(WeaponFavorRules.MaxSkillFavor, Favor(BattleKind.Field, polearm: 2, melee: 1, tuning: tuning));
        Assert.AreEqual(WeaponFavorRules.MinFavor, Favor(BattleKind.Siege, tuning: tuning));
        Assert.AreEqual(WeaponFavorRules.MaxFavor, Favor(BattleKind.Field, charged: true, tuning: tuning));
    }
}
