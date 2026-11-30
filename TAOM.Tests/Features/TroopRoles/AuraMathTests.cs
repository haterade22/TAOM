using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The growth of an aura (#1652 slice 7): strength(t) = min(cap, value + growthPerMinute x the minutes the source has been alive), with the time
// rounded down to whole steps so a value changes at most once a step. Pure: numbers in, a number out.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AuraMathTests
{
    private const float Delta = 0.0001f;

    private static AuraTrait Trait(float value, float growthPerMinute = 0f, float cap = 100f, float step = 30f, AuraKind kind = AuraKind.Melee) =>
        new AuraTrait(kind, 8f, value, growthPerMinute, cap, step, AuraLimits.DefaultCeiling);

    [TestMethod]
    public void Strength_Constant_WhenNoGrowth()
    {
        var trait = Trait(value: 2f);

        Assert.AreEqual(2f, AuraMath.Strength(trait, 0f), Delta);
        Assert.AreEqual(2f, AuraMath.Strength(trait, 30f), Delta);
        Assert.AreEqual(2f, AuraMath.Strength(trait, 3600f), Delta, "an hour on, still the value");
    }

    [TestMethod]
    public void Strength_GrowsPerMinute_QuantizedToStep()
    {
        var trait = Trait(value: 2f, growthPerMinute: 6f, step: 30f);

        Assert.AreEqual(2f, AuraMath.Strength(trait, 0f), Delta);
        Assert.AreEqual(2f, AuraMath.Strength(trait, 29.9f), Delta, "under the first step nothing has changed");
        Assert.AreEqual(5f, AuraMath.Strength(trait, 30f), Delta, "one step of 30 s is half a minute: 2 + 6 x 0.5");
        Assert.AreEqual(5f, AuraMath.Strength(trait, 59.9f), Delta, "it holds until the next step");
        Assert.AreEqual(8f, AuraMath.Strength(trait, 60f), Delta);
        Assert.AreEqual(11f, AuraMath.Strength(trait, 90.5f), Delta);
    }

    [TestMethod]
    public void Strength_ChangesAtMostOncePerStep()
    {
        var trait = Trait(value: 1f, growthPerMinute: 10f, step: 20f);

        var distinct = new System.Collections.Generic.HashSet<float>();
        for (var t = 0f; t < 200f; t += 0.5f)
            distinct.Add(AuraMath.Strength(trait, t));

        Assert.AreEqual(10, distinct.Count, "200 s in steps of 20 s: ten values, however often it is asked");
    }

    [TestMethod]
    public void Strength_StopsAtCap()
    {
        var trait = Trait(value: 2f, growthPerMinute: 6f, cap: 7f);

        Assert.AreEqual(5f, AuraMath.Strength(trait, 30f), Delta);
        Assert.AreEqual(7f, AuraMath.Strength(trait, 60f), Delta, "8 would be next; the cap holds it at 7");
        Assert.AreEqual(7f, AuraMath.Strength(trait, 6000f), Delta);
    }

    [TestMethod]
    public void Strength_NoCapGiven_IsHeldAtTheKindsOwnMaximum()
    {
        var trait = Trait(value: 90f, growthPerMinute: 600f, cap: AuraLimits.MaxValueOf(AuraKind.Melee));

        Assert.AreEqual(100f, AuraMath.Strength(trait, 120f), Delta, "melee never passes 100 percent, whatever the growth");
    }

    [TestMethod]
    public void Strength_NaNTime_IsBaseValue()
    {
        var trait = Trait(value: 2f, growthPerMinute: 6f);

        Assert.AreEqual(2f, AuraMath.Strength(trait, float.NaN), Delta);
        Assert.AreEqual(2f, AuraMath.Strength(trait, float.PositiveInfinity), Delta, "a time that is not finite is not trusted to grow anything");
        Assert.AreEqual(2f, AuraMath.Strength(trait, float.NegativeInfinity), Delta);
    }

    [TestMethod]
    public void Strength_NegativeTime_IsBaseValue()
    {
        Assert.AreEqual(2f, AuraMath.Strength(Trait(value: 2f, growthPerMinute: 6f), -45f), Delta, "a source cannot have been alive for less than nothing");
    }

    [TestMethod]
    public void Strength_AValueAboveItsCap_IsHeldAtTheCap()
    {
        Assert.AreEqual(4f, AuraMath.Strength(Trait(value: 6f, growthPerMinute: 6f, cap: 4f), 90f), Delta, "a trait built with a cap under its value never gives more than the cap");
    }

    [TestMethod]
    public void Strength_NotNumberGrowth_IsBaseValue()
    {
        Assert.AreEqual(2f, AuraMath.Strength(Trait(value: 2f, growthPerMinute: float.NaN), 600f), Delta);
        Assert.AreEqual(2f, AuraMath.Strength(Trait(value: 2f, growthPerMinute: -3f), 600f), Delta, "a negative growth is no growth");
    }

    [TestMethod]
    public void MaxValueOf_NamesTheSaneTopOfEachKind()
    {
        Assert.AreEqual(20f, AuraLimits.MaxValueOf(AuraKind.Morale), "morale a second");
        Assert.AreEqual(100f, AuraLimits.MaxValueOf(AuraKind.Melee), "percent more melee damage");
        Assert.AreEqual(200f, AuraLimits.MaxValueOf(AuraKind.Charge), "percent added to a charge");
        Assert.AreEqual(200f, AuraLimits.MaxValueOf(AuraKind.StaminaRegen), "percent faster recovery");
    }
}
