using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Xml.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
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
                "Dents armour: each melee or missile hit takes 5% of the man's armour for 8 s, and more hits raise it to 25%. Every attacker gains by it",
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
                "Suppressing fire: each missile that hits a man or his shield costs him up to 1.5 morale a second for 6 s, and more hits raise it to 4.5 a second. Seasoned men lose less. A shield wall shuts it out",
                "Demoralises: each melee hit costs the man up to 1 morale a second for 6 s, and more hits raise it to 4 a second. Seasoned men lose less",
            },
            Lines(Fears()));

    [TestMethod]
    public void Puncture_GetsOneLineAfterBleed_WithItsNumbers_AndRespectsTheOption()
    {
        var set = new TraitSet
        {
            Bleed = new StackRow { Step = 1f, Cap = 5f, Seconds = 6f },
            Puncture = new StackRow { Step = 0.5f, Cap = 1f, Seconds = 6f },
            Sunder = new StackRow { Step = 5f, Cap = 25f, Seconds = 8f },
        };

        CollectionAssert.AreEqual(
            new[]
            {
                "Bleeding wounds: each melee hit costs the man 1 health a second for 6 s, and more hits raise it to 5 a second",
                "Puncture: each wound by a point, a thrust, an arrow or a bolt, costs the man 0.5 health a second for 6 s, and more raise it to 1 a second",
                "Dents armour: each melee or missile hit takes 5% of the man's armour for 8 s, and more hits raise it to 25%. Every attacker gains by it",
            },
            Lines(set));
        Assert.AreEqual(0, Lines(new TraitSet { Puncture = new StackRow { Step = 0.5f, Cap = 1f, Seconds = 6f } }, new TaomSettings { EnableRoleEffects = false }).Length);
    }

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
    public void Unsteady_GetsOneLine_WithItsNumbers_AndRespectsTheOption()
    {
        var set = new TraitSet { Unsteady = new UnsteadyRow { Chance = 0.25f, Morale = 5f, FearPercent = 25f, MeleePercent = 10f, Seconds = 6f } };

        CollectionAssert.AreEqual(
            new[] { "Unsteadies: 25% of his charges and blows from the saddle shake a man on foot. He loses up to 5 morale, and for 6 s he fears 25% more and his melee blows are 10% weaker" },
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
                "Dents armour: each melee or missile hit takes 7.5% of the man's armour for 8 s, and more hits raise it to 37.5%. Every attacker gains by it",
                "Your career adds to the hits of your party's soldiers:",
                "Suppressing fire: each missile that hits a man or his shield costs him up to 0.3 morale a second for 6 s, and more hits raise it to 0.9 a second. Seasoned men lose less. A shield wall shuts it out",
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

    [TestMethod]
    public void Wheels_GetsOneLine_RespectsTheOption_AndHidesAZeroPercent()
    {
        var set = new TraitSet { Wheels = new WheelsRow { Chance = 0.52f, MinSpeed = 5f, Near = 0.7f, Far = 1.6f, Length = 0.9f, Damage = 3f, CooldownSeconds = 3f } };

        CollectionAssert.AreEqual(
            new[] { "Knockdown: wheels at speed have a 52% chance to floor a man beside the cart" },
            Lines(set, weaponClasses: 0UL));
        Assert.AreEqual(0, Lines(set, new TaomSettings { EnableRoleEffects = false }, weaponClasses: 0UL).Length);
        Assert.AreEqual(0, Lines(new TraitSet { Wheels = new WheelsRow { Chance = 0.004f, MinSpeed = 5f, Near = 0.7f, Far = 1.6f, Length = 0.9f, Damage = 3f, CooldownSeconds = 3f } }).Length);
    }

    [TestMethod]
    public void EnglishModuleStrings_MatchPunctureSunderAndSuppressLinesWordForWord()
    {
        var rows = XDocument.Load(RepoPaths.RepoPath("Main", "_Module", "ModuleData", "taom_module_strings.xml"))
            .Descendants("string")
            .ToDictionary(e => (string)e.Attribute("id")!, e => (string)e.Attribute("text")!);

        Assert.AreEqual(
            "{=taom_troop_trait_puncture}Puncture: each wound by a point, a thrust, an arrow or a bolt, costs the man {STEP} health a second for {SECONDS} s, and more raise it to {CAP} a second",
            rows["taom_troop_trait_puncture"]);
        Assert.AreEqual(
            "{=taom_troop_trait_sunder}Dents armour: each melee or missile hit takes {STEP}% of the man's armour for {SECONDS} s, and more hits raise it to {CAP}%. Every attacker gains by it",
            rows["taom_troop_trait_sunder"]);
        Assert.AreEqual(
            "{=taom_troop_trait_suppress}Suppressing fire: each missile that hits a man or his shield costs him up to {STEP} morale a second for {SECONDS} s, and more hits raise it to {CAP} a second. Seasoned men lose less. A shield wall shuts it out",
            rows["taom_troop_trait_suppress"]);
        Assert.AreEqual(
            "{=taom_troop_trait_unsteady}Unsteadies: {CHANCE}% of his charges and blows from the saddle shake a man on foot. He loses up to {MORALE} morale, and for {SECONDS} s he fears {FEAR}% more and his melee blows are {MELEE}% weaker",
            rows["taom_troop_trait_unsteady"]);
        Assert.AreEqual(
            "{=taom_troop_trait_wheels}Knockdown: wheels at speed have a {CHANCE}% chance to floor a man beside the cart",
            rows["taom_troop_trait_wheels"]);
    }

    [DataTestMethod]
    [DataRow(1f, "0.25", "0.5", DisplayName = "common marksman puncture")]
    [DataRow(1.15f, "0.29", "0.58", DisplayName = "uncommon marksman puncture")]
    [DataRow(1.3f, "0.33", "0.65", DisplayName = "rare marksman puncture")]
    [DataRow(1.5f, "0.38", "0.75", DisplayName = "legendary marksman puncture")]
    public void StepAndCap_ShowUpToTwoDecimals_WithoutTrailingZeros(float factor, string expectedStep, string expectedCap)
    {
        var set = new TraitSet { Puncture = new StackRow { Step = 0.25f * factor, Cap = 0.5f * factor, Seconds = 6f } };

        Assert.AreEqual(
            $"Puncture: each wound by a point, a thrust, an arrow or a bolt, costs the man {expectedStep} health a second for 6 s, and more raise it to {expectedCap} a second",
            Lines(set).Single());
    }
}
