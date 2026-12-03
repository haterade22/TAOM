using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.Core;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The troop page's lines for the role effects of #1690. These build TextObjects, so they are tagged RequiresGame (tests.md "Test categories").

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
[TestCategory("RequiresGame")]
public class TroopRoleDescriberEffectTests
{
    private static string[] Lines(TraitSet set, TaomSettings? settings = null, ulong weaponClasses = ulong.MaxValue)
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Functions[TroopRoleFunction.Shock] = set;
        var describer = new TroopRoleDescriber(Resolver(config), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()));
        return describer.TraitLines(new TroopRoleSubject("t", "c", HumanRaceId, isHero: false, weaponClasses)).Select(l => l.ToString()).ToArray();
    }

    private static TraitSet Effects() => new TraitSet
    {
        Bleed = new StackRow { Step = 1.5f, Cap = 7.5f, Seconds = 6f },
        Sunder = new StackRow { Step = 5f, Cap = 25f, Seconds = 8f },
        Stun = new StunRow { Chance = 0.05f, WeaponClasses = new List<string> { "Mace" } },
    };

    [TestMethod]
    public void EachEffect_GetsOneLine_WithItsNumbers()
    {
        CollectionAssert.AreEqual(
            new[]
            {
                "Bleeding wounds: each melee hit costs the man 1.5 health a second for 6 s, and more hits raise it to 7.5 a second",
                "Dents armour: each melee hit takes 5% of the man's armour for 8 s, and more hits raise it to 25%. Every attacker gains by it",
                "Stun: a 5% chance that a hard hit with a mace or a hammer knocks a man down",
            },
            Lines(Effects()));
    }

    private static TraitSet Fears() => new TraitSet
    {
        Suppress = new StackRow { Step = 1.5f, Cap = 4.5f, Seconds = 6f },
        Demoralize = new StackRow { Step = 1f, Cap = 4f, Seconds = 6f },
    };

    [TestMethod]
    public void TheTwoMoraleEffects_GetOneLineEach_WithTheirNumbers() =>
        CollectionAssert.AreEqual(
            new[]
            {
                "Suppressing fire: each missile that hits a man or his shield costs him up to 1.5 morale a second for 6 s, and more hits raise it to 4.5 a second. Seasoned men lose less",
                "Demoralises: each melee hit costs the man up to 1 morale a second for 6 s, and more hits raise it to 4 a second. Seasoned men lose less",
            },
            Lines(Fears()));

    [TestMethod]
    public void TheSlow_GetsOneLine_WithItsNumbers_AndSaysWhenItShows()
    {
        var set = new TraitSet { Slow = new StackRow { Step = 30f, Cap = 45f, Seconds = 5f } };

        CollectionAssert.AreEqual(
            new[] { "Slows mounts: each hit that wounds a rider or his mount takes 30% of the mount's speed for 5 s, up to 45% in all. It shows when riders pass through or ride away" },
            Lines(set));
        Assert.AreEqual(0, Lines(set, new TaomSettings { EnableRoleEffects = false }).Length);
    }

    [TestMethod]
    public void SuppressingFire_ShowsOnlyForATroopWhoShootsOrThrows()
    {
        StringAssert.StartsWith(Lines(Fears(), weaponClasses: 1UL << (int)WeaponClass.OneHandedSword).Single(), "Demoralises");
        Assert.AreEqual(2, Lines(Fears(), weaponClasses: 1UL << (int)WeaponClass.Bow).Length);
        Assert.AreEqual(0, Lines(Fears(), new TaomSettings { EnableRoleEffects = false }).Length);
    }

    [TestMethod]
    public void TheStun_ShowsOnlyForATroopWhoseKitHasOneOfItsWeapons()
    {
        var swords = Lines(Effects(), weaponClasses: 1UL << (int)WeaponClass.OneHandedSword);
        Assert.AreEqual(2, swords.Length, "the bleed and the dent come from any melee weapon");
        Assert.IsFalse(swords.Any(line => line.StartsWith("Stun")));

        Assert.AreEqual(3, Lines(Effects(), weaponClasses: 1UL << (int)WeaponClass.OneHandedSword | 1UL << (int)WeaponClass.Mace).Length);
        Assert.AreEqual(2, Lines(Effects(), weaponClasses: 0UL).Length);
    }

    [TestMethod]
    public void PoisonedMissiles_ShowOnlyForATroopWhoShootsOrThrows_AndTheMissileWard_OnlyForOneWithAShield()
    {
        var set = new TraitSet { Poison = new PoisonRow { DamagePerSecond = 1.5f, Seconds = 8f }, MissileWard = new ChanceRow { Chance = 0.2f } };
        string[] With(params WeaponClass[] classes) => Lines(set, weaponClasses: classes.Aggregate(0UL, (mask, weaponClass) => mask | 1UL << (int)weaponClass));

        Assert.AreEqual(0, With(WeaponClass.TwoHandedAxe).Length);
        foreach (var missile in new[] { WeaponClass.Bow, WeaponClass.Crossbow, WeaponClass.Sling, WeaponClass.Stone, WeaponClass.ThrowingAxe, WeaponClass.ThrowingKnife, WeaponClass.Javelin })
            StringAssert.StartsWith(With(WeaponClass.OneHandedSword, missile).Single(), "Poisoned missiles", missile.ToString());
        foreach (var shield in new[] { WeaponClass.SmallShield, WeaponClass.LargeShield })
            StringAssert.StartsWith(With(WeaponClass.OneHandedSword, shield).Single(), "Missile ward", shield.ToString());
    }

    [TestMethod]
    public void WithTheOptionOff_ThePageDoesNotPromiseThem() =>
        Assert.AreEqual(0, Lines(Effects(), new TaomSettings { EnableRoleEffects = false }).Length);

    [TestMethod]
    public void TheNumbersAreWrittenWithAPoint_WhateverTheCulture()
    {
        var before = Thread.CurrentThread.CurrentCulture;
        try
        {
            Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");

            StringAssert.Contains(Lines(Effects())[0], "costs the man 1.5 health");
        }
        finally
        {
            Thread.CurrentThread.CurrentCulture = before;
        }
    }

    private static TroopRoleDescriber CareerDescriber(TaomSettings? settings = null) =>
        new TroopRoleDescriber(Resolver(OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Shock)), new TroopRoleService(), new TroopRoleSettingsProvider(settings ?? new TaomSettings()));

    private static TroopTraits HeroShare() => new TroopTraits { Sunder = new StackTrait(7.5f, 37.5f, 8f) };

    private static TroopTraits TroopsShare() => new TroopTraits { Demoralize = new StackTrait(0.5f, 2f, 6f), Suppress = new StackTrait(0.3f, 0.9f, 6f) };

    [TestMethod]
    public void CareerLines_NameTheHeroThenTheSoldiers()
    {
        var lines = CareerDescriber().CareerLines(HeroShare(), TroopsShare());

        CollectionAssert.AreEqual(
            new[]
            {
                "Your career adds to your own hits:",
                "Dents armour: each melee hit takes 7.5% of the man's armour for 8 s, and more hits raise it to 37.5%. Every attacker gains by it",
                "Your career adds to the hits of your party's soldiers:",
                "Suppressing fire: each missile that hits a man or his shield costs him up to 0.3 morale a second for 6 s, and more hits raise it to 0.9 a second. Seasoned men lose less",
                "Demoralises: each melee hit costs the man up to 0.5 morale a second for 6 s, and more hits raise it to 2 a second. Seasoned men lose less",
            },
            lines.ToList());
    }

    [TestMethod]
    public void CareerLines_AGroupWithNoShare_HasNoHeading()
    {
        var describer = CareerDescriber();

        Assert.AreEqual(0, describer.CareerLines(null, null).Count);
        Assert.AreEqual("Your career adds to your own hits:", describer.CareerLines(HeroShare(), null)[0]);
        Assert.AreEqual(2, describer.CareerLines(HeroShare(), null).Count);
        Assert.AreEqual("Your career adds to the hits of your party's soldiers:", describer.CareerLines(null, TroopsShare())[0]);
    }

    [TestMethod]
    public void CareerLines_AreEmptyWithEitherOptionOff()
    {
        Assert.AreEqual(0, CareerDescriber(new TaomSettings { EnableRoleEffects = false }).CareerLines(HeroShare(), TroopsShare()).Count);
        Assert.AreEqual(0, CareerDescriber(new TaomSettings { EnableTroopRoles = false }).CareerLines(HeroShare(), TroopsShare()).Count);
    }

    [TestMethod]
    public void AStunChanceThatRoundsToNothing_GivesNoLine() =>
        Assert.AreEqual(0, Lines(new TraitSet { Stun = new StunRow { Chance = 0.004f, WeaponClasses = new List<string> { "Mace" } } }).Length);
}
