using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The pure rules of the career innate (#1690 slice 5): which theme a hero and his soldiers take, and the sum of a soldier's own effects and the share.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class CareerEffectRulesTests
{
    private const float Delta = 0.0001f;

    private static CareerTheme Theme(string name) => new CareerTheme(name, new TroopTraits { Bleed = new StackTrait(1, 2, 6) }, new TroopTraits { Bleed = new StackTrait(0.2f, 1, 6) });

    [TestMethod]
    public void HeroTheme_TheCareersOwnRow_BeatsTheArchetypes()
    {
        var config = new CareerEffectsConfig();
        var own = Theme("own");
        var byType = Theme("type");
        config.HeroByCareer["c"] = own;
        config.ByArchetype["Infantry"] = byType;

        Assert.AreSame(own, config.HeroTheme("c", "Infantry"));
        Assert.AreSame(byType, config.HeroTheme("other", "Infantry"));
        Assert.IsNull(config.HeroTheme("other", "Ranged"));
        Assert.IsNull(config.HeroTheme("other", null));
    }

    [TestMethod]
    public void TroopsTheme_TakesTheFirstCultureWithARow_ElseTheArchetype()
    {
        var config = new CareerEffectsConfig();
        var shadow = Theme("shadow");
        var byType = Theme("type");
        var other = Theme("other");
        config.TroopsByCulture["shadow"] = shadow;
        config.TroopsByCulture["other"] = other;
        config.ByArchetype["Infantry"] = byType;

        Assert.AreSame(shadow, config.TroopsTheme("Infantry", new[] { "x", "shadow" }), "the second culture has the row: Mordor and Gondor turned round");
        Assert.AreSame(shadow, config.TroopsTheme("Infantry", new[] { "shadow", "other" }), "two cultures with a row: the first one wins");
        Assert.AreSame(other, config.TroopsTheme("Infantry", new[] { "other", "shadow" }));
        Assert.AreSame(byType, config.TroopsTheme("Infantry", new[] { "x", "y" }));
        Assert.AreSame(byType, config.TroopsTheme("Infantry", null));
    }

    [TestMethod]
    public void Themes_NoArchetypeAndNoRow_GiveNothing()
    {
        var config = new CareerEffectsConfig();

        Assert.IsNull(config.HeroTheme("c", null));
        Assert.IsNull(config.TroopsTheme(null, new[] { "x" }));
        Assert.IsNull(config.TroopsTheme("Infantry", new[] { "x" }));
        Assert.IsFalse(config.HasRows);
    }

    [TestMethod]
    public void Add_SumsStepAndCap_AndKeepsTheLongerSeconds()
    {
        var own = new TroopTraits { Sunder = new StackTrait(5, 25, 8) };
        var share = new TroopTraits { Sunder = new StackTrait(1, 5, 6) };

        var sum = CareerEffectRules.Add(own, share).Sunder!;

        Assert.AreEqual(6f, sum.Step, Delta);
        Assert.AreEqual(30f, sum.Cap, Delta);
        Assert.AreEqual(8f, sum.Seconds, Delta);
    }

    [TestMethod]
    public void Add_HoldsTheLimits()
    {
        var own = new TroopTraits { Sunder = new StackTrait(24, 48, 8), Bleed = new StackTrait(4.9f, 14.9f, 6) };
        var share = new TroopTraits { Sunder = new StackTrait(5, 5, 8), Bleed = new StackTrait(1, 1, 6) };

        var sum = CareerEffectRules.Add(own, share);

        Assert.AreEqual(EffectLimits.SunderCapMax, sum.Sunder!.Cap, Delta, "48 and 5 give 50");
        Assert.AreEqual(25f, sum.Sunder.Step, Delta);
        Assert.AreEqual(EffectLimits.BleedStepMax, sum.Bleed!.Step, Delta);
        Assert.AreEqual(EffectLimits.BleedCapMax, sum.Bleed.Cap, Delta);
    }

    [TestMethod]
    public void Add_ToAManWithNoEffect_IsTheShareItself()
    {
        var share = new TroopTraits { Suppress = new StackTrait(0.3f, 0.9f, 6) };

        Assert.AreSame(share, CareerEffectRules.Add(TroopTraits.None, share));
        Assert.AreSame(share, CareerEffectRules.Add(new TroopTraits { Might = new MightTrait(5, 5) }, share), "a might is no effect, so the man has none");
    }

    [TestMethod]
    public void Add_AnEffectTheShareLacks_StaysAsItWas()
    {
        var own = new TroopTraits { Bleed = new StackTrait(1, 5, 6) };
        var share = new TroopTraits { Sunder = new StackTrait(1, 5, 8) };

        var sum = CareerEffectRules.Add(own, share);

        Assert.AreSame(own.Bleed, sum.Bleed);
        Assert.AreSame(share.Sunder, sum.Sunder);
        Assert.IsNull(sum.Suppress);
    }

    [TestMethod]
    public void Add_CarriesNothingButEffects()
    {
        var own = new TroopTraits { Bleed = new StackTrait(1, 5, 6), Might = new MightTrait(10, 10), ArmorPiercingShare = 0.3f };
        var share = new TroopTraits { Bleed = new StackTrait(0.2f, 1, 6) };

        var sum = CareerEffectRules.Add(own, share);

        Assert.IsNull(sum.Might, "a might in the own traits is gone: nothing but the hit hook reads the sum");
        Assert.AreEqual(0f, sum.ArmorPiercingShare, Delta);
    }

    [TestMethod]
    public void Add_PunctureAndWoundsShare_SumsPunctureWithShareBleed_AndKeepsShareOnBleed()
    {
        var own = new TroopTraits { Puncture = new StackTrait(0.5f, 1f, 6f) };
        var share = new TroopTraits { Bleed = new StackTrait(0.2f, 1f, 8f) };

        var sum = CareerEffectRules.Add(own, share);

        Assert.AreEqual((0.7f, 2f, 8f), (sum.Puncture!.Step, sum.Puncture.Cap, sum.Puncture.Seconds));
        Assert.AreSame(share.Bleed, sum.Bleed, "an edge still leaves the wounds share alone");
    }

    [TestMethod]
    public void Add_WithoutOwnPuncture_LeavesNoPuncture_EvenWithWoundsShare()
    {
        var own = new TroopTraits { Sunder = new StackTrait(5f, 25f, 8f) };
        var share = new TroopTraits { Bleed = new StackTrait(0.2f, 1f, 6f) };

        var sum = CareerEffectRules.Add(own, share);

        Assert.IsNull(sum.Puncture);
        Assert.AreSame(share.Bleed, sum.Bleed);

        var ownPunctureOnly = new TroopTraits { Puncture = new StackTrait(4.9f, 14.9f, 6f) };
        var capped = CareerEffectRules.Add(ownPunctureOnly, new TroopTraits { Bleed = new StackTrait(1f, 1f, 6f) });
        Assert.AreEqual(EffectLimits.BleedStepMax, capped.Puncture!.Step, Delta);
        Assert.AreEqual(EffectLimits.BleedCapMax, capped.Puncture.Cap, Delta);
    }

    [TestMethod]
    public void Add_CarriesOwnUnsteadyOnALedRider()
    {
        var unsteady = new UnsteadyTrait(0.25f, 5f, 25f, 10f, 6f);
        var share = new TroopTraits { Sunder = new StackTrait(1f, 5f, 8f) };

        var sum = CareerEffectRules.Add(new TroopTraits { Unsteady = unsteady }, share);

        Assert.AreSame(unsteady, sum.Unsteady);
        Assert.AreSame(share.Sunder, sum.Sunder);
    }

    [TestMethod]
    public void Add_CarriesOwnPoisonAndPoisonBlade_WhenALedManHasNoOtherEffect()
    {
        var missilePoison = new StackTrait(1.5f, 1.5f, 8f);
        var bladePoison = new StackTrait(2f, 2f, 10f);
        var share = new TroopTraits { Demoralize = new StackTrait(0.5f, 2f, 6f) };

        var archerSum = CareerEffectRules.Add(new TroopTraits { Poison = missilePoison }, share);
        var bladeSum = CareerEffectRules.Add(new TroopTraits { PoisonBlade = bladePoison }, share);
        var bothSum = CareerEffectRules.Add(new TroopTraits { Poison = missilePoison, PoisonBlade = bladePoison }, share);

        Assert.AreSame(missilePoison, archerSum.Poison);
        Assert.AreSame(share.Demoralize, archerSum.Demoralize);
        Assert.AreSame(bladePoison, bladeSum.PoisonBlade);
        Assert.AreSame(share.Demoralize, bladeSum.Demoralize);
        Assert.AreSame(missilePoison, bothSum.Poison);
        Assert.AreSame(bladePoison, bothSum.PoisonBlade);
        Assert.AreSame(share.Demoralize, bothSum.Demoralize);
    }

    [TestMethod]
    public void Add_CarriesEveryStackEffectOfTheTraits()
    {
        var names = typeof(TroopTraits).GetProperties().Where(p => p.PropertyType == typeof(StackTrait)).Select(p => p.Name).ToList();
        Assert.IsTrue(names.Count >= 4, "bleed, sunder, suppress and demoralize at least");
        foreach (var name in names)
        {
            var other = name == "Bleed" ? "Sunder" : "Bleed";
            var property = typeof(TroopTraits).GetProperty(name)!;

            if (name is nameof(TroopTraits.Puncture) or nameof(TroopTraits.Poison) or nameof(TroopTraits.PoisonBlade))
                Assert.IsNull(property.GetValue(CareerEffectRules.Add(With(other), With(name))),
                    name + " is refused in a career row: only a soldier with his own carries it in the sum");
            else
                Assert.IsNotNull(property.GetValue(CareerEffectRules.Add(With(other), With(name))),
                    name + " set on the share only must reach the sum: a new stack effect of TroopTraits goes into CareerEffectRules.Add");
            Assert.IsNotNull(property.GetValue(CareerEffectRules.Add(With(name), With(other))),
                name + " set on the own traits only must reach the sum: a new stack effect of TroopTraits goes into CareerEffectRules.Add and into HasMeleeEffect or the short cut");
        }
    }

    private static TroopTraits With(string property)
    {
        var traits = new TroopTraits();
        typeof(TroopTraits).GetProperty(property)!.SetValue(traits, new StackTrait(1, 2, 6));
        return traits;
    }
}
