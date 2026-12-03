using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;

// The arithmetic of the dynamic rules (#1652 slice 3). The rule's percents join the baked ones of the same side before the same clamp
// and the same "never below zero" step slice 1 uses. A rule that does not hold, or whose input is not a number, adds nothing.
// Last Stand (holdNerve) is here too: the unconditional trait always holds, a dynamic one only while its condition does.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class DynamicServiceTests
{
    private const float Delta = 0.0001f;

    private readonly TroopRoleService _sut = new TroopRoleService();

    private static DynamicInputs Winning(bool winning = true, float ratio = 1f, float speed = 3f, float health = 1f) =>
        new DynamicInputs(new TeamReading(true, ratio, 0f, 0f, winning, false), default, speed, health);

    private static DynamicRule WinningRule(MightTrait? might = null, ResistTrait? resist = null, bool nerve = false) =>
        new DynamicRule(new DynamicCondition(winning: true), might, resist, nerve);

    private static TroopTraits Of(params DynamicRule[] rules) => new TroopTraits { DynamicRules = rules };

    private static TroopBlow Melee(int damageType = (int)DamageTypes.Cut, bool victimIsMount = false) =>
        new TroopBlow(0f, melee: true, victimMounted: false, victimIsMount: victimIsMount, victimRaceId: 0, weaponClassBit: 0, thrust: false, damageType: damageType);

    private static TroopBlow Missile(int damageType = (int)DamageTypes.Pierce) =>
        new TroopBlow(0f, melee: false, victimMounted: false, victimIsMount: false, victimRaceId: 0, weaponClassBit: 0, thrust: false, damageType: damageType);

    private float Scale(TroopTraits attacker, TroopTraits victim, TroopBlow blow, DynamicInputs attackerIn, DynamicInputs victimIn, out DamageRules applied, float damage = 100f) =>
        _sut.ScaleDamage(attacker, victim, in blow, in attackerIn, in victimIn, damage, out applied);

    private float Scale(TroopTraits attacker, TroopTraits victim, TroopBlow blow, DynamicInputs attackerIn, DynamicInputs victimIn, float damage = 100f) =>
        Scale(attacker, victim, blow, attackerIn, victimIn, out _, damage);

    private static DynamicInputs InFormation(bool shieldWall) => new DynamicInputs(default, new FormationReading(true, shieldWall, 50), 3f, 1f);

    private static DynamicRule WallRule(ResistTrait resist) => new DynamicRule(new DynamicCondition(shieldWall: true), null, resist, false);

    [TestMethod]
    public void AWallRule_LowersAMissile_AndLeavesAMeleeBlow()
    {
        var victim = Of(WallRule(new ResistTrait(0f, 0f, 0f, 25f)));

        Assert.AreEqual(75f, Scale(TroopTraits.None, victim, Missile(), default, InFormation(shieldWall: true)), Delta);
        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Melee(), default, InFormation(shieldWall: true)), Delta);
    }

    [TestMethod]
    public void AWallRule_OutsideTheWall_OrWithNoFormation_DoesNothing()
    {
        var victim = Of(WallRule(new ResistTrait(0f, 0f, 0f, 25f)));

        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Missile(), default, InFormation(shieldWall: false)), Delta);
        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Missile(), default, default), Delta);
    }

    [TestMethod]
    public void AWallRule_AndACulturesWallRow_MultiplyAsTypeAndMissile()
    {
        var victim = Of(WallRule(new ResistTrait(0f, 0f, 0f, 25f)), WallRule(new ResistTrait(8f, 8f, 8f, 0f)));

        Assert.AreEqual(100f * 0.92f * 0.75f, Scale(TroopTraits.None, victim, Missile(), default, InFormation(shieldWall: true)), Delta);
    }

    [TestMethod]
    public void Dynamic_Might_AddsOnAttackerSide()
    {
        var attacker = Of(WinningRule(might: new MightTrait(20f, 0f)));

        Assert.AreEqual(120f, Scale(attacker, TroopTraits.None, Melee(), Winning(), default), Delta);
    }

    [TestMethod]
    public void Dynamic_Might_OnTheVictimsProfile_DoesNothing()
    {
        var victim = Of(WinningRule(might: new MightTrait(50f, 50f)));

        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Melee(), default, Winning()), Delta, "might is the attacker's trait");
    }

    [TestMethod]
    public void Dynamic_Resist_AddsOnVictimSide()
    {
        var victim = Of(WinningRule(resist: new ResistTrait(20f, 0f, 0f, 0f)));

        Assert.AreEqual(80f, Scale(TroopTraits.None, victim, Melee(), default, Winning()), Delta);
    }

    [TestMethod]
    public void Dynamic_Resist_OnTheAttackersProfile_DoesNothing()
    {
        var attacker = Of(WinningRule(resist: new ResistTrait(50f, 50f, 50f, 50f)));

        Assert.AreEqual(100f, Scale(attacker, TroopTraits.None, Melee(), Winning(), default), Delta);
    }

    [TestMethod]
    public void Dynamic_NotHolding_AddsNothing()
    {
        var attacker = Of(WinningRule(might: new MightTrait(20f, 0f)));
        var victim = Of(WinningRule(resist: new ResistTrait(20f, 0f, 0f, 0f)));

        var damage = Scale(attacker, victim, Melee(), Winning(winning: false), Winning(winning: false), out var applied);

        Assert.AreEqual(100f, damage, Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    [DataTestMethod]
    [DataRow("outnumbered")]
    [DataRow("still")]
    [DataRow("healthBelow")]
    public void Dynamic_NaNInput_FailsTheRule(string key)
    {
        var condition = key == "outnumbered" ? new DynamicCondition(outnumberedFrom: 0.5f)
            : key == "still" ? new DynamicCondition(still: true)
            : new DynamicCondition(healthBelow: 0.9f);
        var attacker = Of(new DynamicRule(condition, new MightTrait(20f, 20f), null, false));
        var live = Winning(ratio: 1f, speed: 0f, health: 0.1f);
        var unread = Winning(ratio: float.NaN, speed: float.NaN, health: float.NaN);

        Assert.AreEqual(120f, Scale(attacker, TroopTraits.None, Melee(), live, default), Delta, "with a usable input the rule holds");
        var damage = Scale(attacker, TroopTraits.None, Melee(), unread, default, out var applied);

        Assert.AreEqual(100f, damage, Delta, "a NaN input never satisfies a rule");
        Assert.AreEqual(DamageRules.None, applied);
    }

    [TestMethod]
    public void Dynamic_ARuleWhoseOnlyInputIsNaN_ChangesNoBlow()
    {
        var attacker = Of(new DynamicRule(new DynamicCondition(outnumberedFrom: 0.5f), new MightTrait(20f, 20f), null, false));

        var damage = Scale(attacker, TroopTraits.None, Melee(), Winning(ratio: float.NaN), default, out var applied);

        Assert.AreEqual(100f, damage, Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    [TestMethod]
    public void Dynamic_PercentsAddToTheBakedOnesOfTheSameSide()
    {
        var attacker = new TroopTraits { Might = new MightTrait(10f, 0f), DynamicRules = new[] { WinningRule(might: new MightTrait(15f, 0f)) } };

        Assert.AreEqual(125f, Scale(attacker, TroopTraits.None, Melee(), Winning(), default), Delta, "10 + 15 percent in one factor, not 1.1 times 1.15");
    }

    [TestMethod]
    public void Dynamic_TwoHoldingRules_Add()
    {
        var attacker = Of(WinningRule(might: new MightTrait(10f, 0f)), WinningRule(might: new MightTrait(5f, 0f)));

        Assert.AreEqual(115f, Scale(attacker, TroopTraits.None, Melee(), Winning(), default), Delta);
    }

    [TestMethod]
    public void Dynamic_OneOfTwoRulesHolding_CountsThatOneOnly()
    {
        var attacker = Of(
            new DynamicRule(new DynamicCondition(winning: true), new MightTrait(10f, 0f), null, false),
            new DynamicRule(new DynamicCondition(winning: false), new MightTrait(40f, 0f), null, false));

        Assert.AreEqual(110f, Scale(attacker, TroopTraits.None, Melee(), Winning(winning: true), default), Delta);
        Assert.AreEqual(140f, Scale(attacker, TroopTraits.None, Melee(), Winning(winning: false), default), Delta);
    }

    [TestMethod]
    public void Dynamic_MightSum_StaysInsideTheRowRange()
    {
        var attacker = new TroopTraits { Might = new MightTrait(250f, 0f), DynamicRules = new[] { WinningRule(might: new MightTrait(100f, 0f)) } };

        Assert.AreEqual(400f, Scale(attacker, TroopTraits.None, Melee(), Winning(), default), Delta, "350 is held to 300: four times the damage");
    }

    [TestMethod]
    public void Dynamic_MightBelowTheRange_IsHeldToMinusNinety_AndNeverBelowZero()
    {
        var attacker = new TroopTraits { Might = new MightTrait(-80f, 0f), DynamicRules = new[] { WinningRule(might: new MightTrait(-50f, 0f)) } };

        var damage = Scale(attacker, TroopTraits.None, Melee(), Winning(), default);

        Assert.AreEqual(10f, damage, Delta, "-130 is held to -90");
        Assert.IsTrue(damage >= 0f);
    }

    [TestMethod]
    public void Dynamic_ResistSum_StaysInsideTheRowRange()
    {
        var victim = new TroopTraits { Resist = new ResistTrait(80f, 0f, 0f, 0f), DynamicRules = new[] { WinningRule(resist: new ResistTrait(50f, 0f, 0f, 0f)) } };

        Assert.AreEqual(10f, Scale(TroopTraits.None, victim, Melee(), default, Winning()), Delta, "130 percent resist is held to 90");
    }

    [TestMethod]
    public void Dynamic_ResistBelowTheRange_IsHeldToMinusThreeHundred()
    {
        var victim = new TroopTraits { Resist = new ResistTrait(-250f, 0f, 0f, 0f), DynamicRules = new[] { WinningRule(resist: new ResistTrait(-100f, 0f, 0f, 0f)) } };

        Assert.AreEqual(400f, Scale(TroopTraits.None, victim, Melee(), default, Winning()), Delta);
    }

    [TestMethod]
    public void Dynamic_Missile_UsesTheMissileMightAndBothResists()
    {
        var attacker = Of(WinningRule(might: new MightTrait(0f, 30f)));
        var victim = Of(WinningRule(resist: new ResistTrait(0f, 10f, 0f, 20f)));

        Assert.AreEqual(100f, Scale(attacker, TroopTraits.None, Melee(), Winning(), default), Delta, "a melee blow reads the melee percent");
        Assert.AreEqual(130f, Scale(attacker, TroopTraits.None, Missile(), Winning(), default), Delta);
        Assert.AreEqual(100f * 0.9f * 0.8f, Scale(TroopTraits.None, victim, Missile(), default, Winning()), Delta, "the type percent and then the missile percent");
        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Melee(), default, Winning()), Delta, "a melee cut meets neither");
    }

    [TestMethod]
    public void Dynamic_Resist_AMountVictim_TakesNone()
    {
        var victim = Of(WinningRule(resist: new ResistTrait(50f, 50f, 50f, 50f)));

        Assert.AreEqual(100f, Scale(TroopTraits.None, victim, Melee(victimIsMount: true), default, Winning()), Delta);
    }

    [TestMethod]
    public void Dynamic_Flag_IsSetOnlyWhenARuleChangedTheFactor()
    {
        var withRule = new TroopTraits { Might = new MightTrait(10f, 0f), DynamicRules = new[] { WinningRule(might: new MightTrait(15f, 0f)) } };

        Scale(withRule, TroopTraits.None, Melee(), Winning(), default, out var holding);
        Scale(withRule, TroopTraits.None, Melee(), Winning(winning: false), default, out var notHolding);
        Scale(withRule, TroopTraits.None, Missile(), Winning(), default, out var wrongKind);

        Assert.AreEqual(DamageRules.Might | DamageRules.Dynamic, holding);
        Assert.AreEqual(DamageRules.Might, notHolding, "the baked percent still counts as might");
        Assert.AreEqual(DamageRules.None, wrongKind, "the rule has no missile percent and the profile none either");
    }

    [TestMethod]
    public void Dynamic_Flag_IsNotSet_WhenTheClampLeavesTheFactorUnchanged()
    {
        var attacker = new TroopTraits { Might = new MightTrait(300f, 0f), DynamicRules = new[] { WinningRule(might: new MightTrait(50f, 0f)) } };

        Scale(attacker, TroopTraits.None, Melee(), Winning(), default, out var applied);

        Assert.AreEqual(DamageRules.Might, applied, "300 already sits at the top of the range, so the rule changed nothing");
    }

    [TestMethod]
    public void Dynamic_ARuleOnOneSideDoesNotTouchTheOther()
    {
        var attacker = Of(WinningRule(might: new MightTrait(20f, 0f)));
        var victim = Of(WinningRule(resist: new ResistTrait(50f, 0f, 0f, 0f)));

        var damage = Scale(attacker, victim, Melee(), Winning(), Winning(winning: false), out var applied);

        Assert.AreEqual(120f, damage, Delta, "the victim's rule is asked of the victim's inputs, which do not hold");
        Assert.AreEqual(DamageRules.Might | DamageRules.Dynamic, applied);
    }

    [TestMethod]
    public void ScaleDamage_WithoutDynamicRules_IsTheSameAsTheOldOverload()
    {
        var attacker = new TroopTraits { Might = new MightTrait(10f, 0f) };
        var victim = new TroopTraits { Resist = new ResistTrait(0f, 0f, 0f, 0f) };
        var blow = Melee();
        var inputs = Winning();

        var viaDynamic = _sut.ScaleDamage(attacker, victim, in blow, in inputs, in inputs, 100f, out var a);
        var plain = _sut.ScaleDamage(attacker, victim, in blow, 100f, out var b);

        Assert.AreEqual(plain, viaDynamic, Delta);
        Assert.AreEqual(b, a);
    }

    [TestMethod]
    public void HoldsNerve_UnconditionalTrait_AlwaysHolds()
    {
        var traits = new TroopTraits { HoldsNerve = true };

        Assert.IsTrue(_sut.HoldsNerve(traits, default));
        Assert.IsTrue(_sut.HoldsNerve(traits, Winning(winning: false, ratio: float.NaN)));
    }

    [TestMethod]
    public void HoldsNerve_DynamicTrait_HoldsOnlyWhileOutnumbered()
    {
        var traits = Of(new DynamicRule(new DynamicCondition(outnumberedFrom: 2f), null, null, true));

        Assert.IsTrue(_sut.HoldsNerve(traits, Winning(ratio: 2.5f)));
        Assert.IsTrue(_sut.HoldsNerve(traits, Winning(ratio: 2f)));
        Assert.IsFalse(_sut.HoldsNerve(traits, Winning(ratio: 1.5f)));
        Assert.IsFalse(_sut.HoldsNerve(traits, Winning(ratio: float.NaN)), "a team with no ratio is not outnumbered");
        Assert.IsFalse(_sut.HoldsNerve(traits, default), "an unread team is not outnumbered");
    }

    [TestMethod]
    public void HoldsNerve_ATroopWithNoRule_AnswersFalse()
    {
        Assert.IsFalse(_sut.HoldsNerve(TroopTraits.None, Winning()));
        Assert.IsFalse(_sut.HoldsNerve(new TroopTraits { Might = new MightTrait(10f, 0f) }, Winning()));
    }

    [TestMethod]
    public void HoldsNerve_ARuleThatHoldsButCarriesNoNerve_AnswersFalse()
    {
        var traits = Of(WinningRule(might: new MightTrait(10f, 0f)));

        Assert.IsFalse(_sut.HoldsNerve(traits, Winning()));
    }

    [TestMethod]
    public void HoldsNerve_SeveralRules_OneHoldingIsEnough()
    {
        var traits = Of(
            new DynamicRule(new DynamicCondition(outnumberedFrom: 5f), null, null, true),
            new DynamicRule(new DynamicCondition(winning: true), null, null, true));

        Assert.IsTrue(_sut.HoldsNerve(traits, Winning(winning: true, ratio: 1f)));
        Assert.IsFalse(_sut.HoldsNerve(traits, Winning(winning: false, ratio: 1f)));
    }
}
