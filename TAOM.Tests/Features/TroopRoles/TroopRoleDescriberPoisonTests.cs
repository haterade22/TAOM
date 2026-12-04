using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.Core;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The encyclopedia lines for the poison of #1652 slice 9: one for an attacker whose missiles poison, one for a victim who resists poison or is weak to it,
// never a conditional row. These build TextObjects, so they are tagged RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberPoisonTests
{
    private static TroopRoleSubject Troop(string id, ulong weapons = ulong.MaxValue) =>
        new TroopRoleSubject(id, "c", HumanRaceId, isHero: false, weapons);

    private static TroopRoleDescriber NewDescriber(TroopRolesConfig config, TaomSettings? settings = null) =>
        new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()));

    private static string[] Lines(TraitSet set, TaomSettings? settings = null, ulong weapons = ulong.MaxValue, params ConditionalRow[] conditional)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Functions[TroopRoleFunction.Bowman] = set;
        if (conditional.Length > 0)
            config.FunctionConditionals[TroopRoleFunction.Bowman] = new List<ConditionalRow>(conditional);
        return NewDescriber(config, settings).TraitLines(Troop("t", weapons)).Select(l => l.ToString()).ToArray();
    }

    private static TraitSet Poison(float dps, float seconds) => new TraitSet { Poison = new PoisonRow { DamagePerSecond = dps, Seconds = seconds } };

    private static TraitSet PoisonBlade(float dps, float seconds) => new TraitSet { PoisonBlade = new PoisonRow { DamagePerSecond = dps, Seconds = seconds } };

    private static TraitSet Resist(float percent) => new TraitSet { Resist = new ResistRow { PoisonPercent = percent } };

    [TestMethod]
    public void APoisoner_GetsOneLine_WithTheRateAndTheSeconds()
    {
        Assert.AreEqual("Poisoned missiles: 2.5 damage a second for 10 s", Lines(Poison(2.5f, 10f)).Single());
    }

    [TestMethod]
    public void ARateThatIsWhole_IsShownWithoutADecimal()
    {
        Assert.AreEqual("Poisoned missiles: 3 damage a second for 8 s", Lines(Poison(3f, 8f)).Single());
    }

    [TestMethod]
    public void TheNumbersAreWrittenWithAPoint_WhateverTheCulture()
    {
        var before = System.Threading.Thread.CurrentThread.CurrentCulture;
        try
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");

            Assert.AreEqual("Poisoned missiles: 2.5 damage a second for 10 s", Lines(Poison(2.5f, 10f)).Single());
        }
        finally
        {
            System.Threading.Thread.CurrentThread.CurrentCulture = before;
        }
    }

    [TestMethod]
    public void AVictimWhoResistsPoison_GetsALineWithThePercent()
    {
        Assert.AreEqual("Resists poison: 40% less damage", Lines(Resist(40f)).Single());
    }

    [TestMethod]
    public void AVictimWeakToPoison_ReadsAsTakingMore_WithTheAbsoluteValue()
    {
        Assert.AreEqual("Weak to poison: takes 60% more damage", Lines(Resist(-60f)).Single());
    }

    [TestMethod]
    public void APercentThatRoundsToNothing_GivesNoLine()
    {
        Assert.AreEqual(0, Lines(Resist(0.4f)).Length);
    }

    [TestMethod]
    public void AConditionalEntrysPoison_IsNeverShown()
    {
        var entry = new ConditionalRow(new ConditionWhen { Siege = true }, Poison(5f, 20f), null);

        Assert.AreEqual(0, Lines(new TraitSet(), conditional: new[] { entry }).Length, "the page resolves with neutral conditions, so no conditional row matches");
    }

    [TestMethod]
    public void APoisonBlade_GetsTheStrikesLine_EvenWithoutAMissileWeapon()
    {
        var sword = 1UL << (int)WeaponClass.OneHandedSword;

        Assert.AreEqual("Poisoned strikes: 1.5 damage a second for 8 s", Lines(PoisonBlade(1.5f, 8f), weapons: sword).Single());
    }

    [TestMethod]
    public void BothPoisonBladeAndPoisonMissiles_ShowBothLines_AndTheMarkUsesStrikes()
    {
        var set = new TraitSet
        {
            Poison = new PoisonRow { DamagePerSecond = 2f, Seconds = 10f },
            PoisonBlade = new PoisonRow { DamagePerSecond = 1.5f, Seconds = 8f },
        };
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Functions[TroopRoleFunction.Bowman] = set;
        var describer = NewDescriber(config);
        var bowAndSword = (1UL << (int)WeaponClass.Bow) | (1UL << (int)WeaponClass.OneHandedSword);

        var lines = describer.TraitLines(Troop("t", bowAndSword)).Select(l => l.ToString()).ToArray();
        CollectionAssert.AreEqual(new[] { "Poisoned strikes: 1.5 damage a second for 8 s", "Poisoned missiles: 2 damage a second for 10 s" }, lines);
        var mark = describer.Marks(Troop("t", bowAndSword)).Single();
        Assert.AreEqual((EffectMark.Poison, "Poisoned strikes: 1.5 damage a second for 8 s"), (mark.Key, mark.Value.ToString()));
    }

    [TestMethod]
    public void WithRoleEffectsOff_NeitherPoisonLineIsShown_WhileResistanceStays()
    {
        var off = new TaomSettings { EnableRoleEffects = false };

        Assert.AreEqual(0, Lines(Poison(1.5f, 8f), off).Length);
        Assert.AreEqual(0, Lines(PoisonBlade(1.5f, 8f), off).Length);
        Assert.AreEqual("Resists poison: 40% less damage", Lines(Resist(40f), off).Single());
    }
}
