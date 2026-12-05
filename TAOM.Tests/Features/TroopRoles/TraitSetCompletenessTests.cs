using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// A trait added to TraitSet must reach every layer that handles a set: the merge, the override, the validator and the
// builder. These tests fill each trait by reflection, so a new property that one of those files forgets fails here.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TraitSetCompletenessTests
{
    private static readonly IReadOnlyDictionary<string, int> RaceIds = new Dictionary<string, int> { ["troll"] = 7 };

    private static PropertyInfo[] Traits() => typeof(TraitSet).GetProperties(BindingFlags.Public | BindingFlags.Instance);

    /// <summary>
    /// A valid, non-zero row of any type a trait may have; a type it does not know fails loudly, so a new trait type gets a rule here. A trait that is
    /// a bool (holdNerve, #1652 slice 3) is a <c>bool?</c> on the row, so a row that does not name it is null, and it is filled with true: the same
    /// "dropped" check then fails when a layer loses it. An aura row (#1652 slice 7) has a kind name and optional numbers: the kind is "morale", which every
    /// optional field is valid for, and the optional numbers are 5.
    /// </summary>
    private static object Fill(Type type)
    {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
        {
            var list = (IList)Activator.CreateInstance(type)!;
            var item = type.GetGenericArguments()[0];
            list.Add(item == typeof(string) ? "OneHandedSword" : Fill(item));
            return list;
        }
        if (type == typeof(Dictionary<string, float>))
            return new Dictionary<string, float> { ["troll"] = 5f };
        if (type == typeof(bool?))
            return true;
        if (type == typeof(string))
            return "morale";
        if (type == typeof(float?))
            return 5f;
        if (type == typeof(ChargeDefenceRow))
            return new ChargeDefenceRow { ArcDegrees = 120f, MaxChargerWeight = 550f };
        if (type == typeof(FrenzyRow))
            return new FrenzyRow { BelowHealthPercent = 50f };
        if (type == typeof(HeartenRow))
            return new HeartenRow { Chance = 0.08f, IntervalSeconds = 30f, Reach = "formation", OneShare = 0.6f, TwoShare = 0.3f, AllShare = 0.1f };
        var row = Activator.CreateInstance(type)!;
        var floats = type.GetProperties().Where(p => p.PropertyType == typeof(float)).ToArray();
        for (var i = 0; i < floats.Length; i++)
            floats[i].SetValue(row, 1f + i);
        foreach (var property in type.GetProperties().Where(p => p.PropertyType != typeof(float) && p.PropertyType != typeof(bool)))
            property.SetValue(row, Fill(property.PropertyType));
        return row;
    }

    private static TraitSet Only(params PropertyInfo[] properties)
    {
        var set = new TraitSet();
        foreach (var property in properties)
            property.SetValue(set, Fill(property.PropertyType));
        return set;
    }

    private static void AssertEveryTraitIsThere(TraitSet set, string layer)
    {
        foreach (var property in Traits())
            Assert.IsNotNull(property.GetValue(set), layer + " dropped " + property.Name);
    }

    [TestMethod]
    public void TheFullSet_FillsEveryTrait()
    {
        Assert.IsTrue(Traits().Length > 0);
        AssertEveryTraitIsThere(Only(Traits()), "the test's own fill");
    }

    [TestMethod]
    public void Replace_KeepsEveryTraitTheOverrideNames()
    {
        AssertEveryTraitIsThere(TraitMerge.Replace(new TraitSet(), Only(Traits())), "Replace");
    }

    [TestMethod]
    public void Combine_KeepsEveryTrait_FromEitherSide()
    {
        var full = Only(Traits());

        AssertEveryTraitIsThere(TraitMerge.Combine(full, 1f, null, 1f), "Combine (first side)");
        AssertEveryTraitIsThere(TraitMerge.Combine(null, 1f, full, 1f), "Combine (second side)");
    }

    [TestMethod]
    public void TheValidator_AcceptsTheFullSet_AndEachTraitAlone()
    {
        Assert.IsNull(TraitValidator.Problem(Only(Traits())));
        foreach (var property in Traits())
            Assert.IsNull(TraitValidator.Problem(Only(property)), property.Name);
    }

    [TestMethod]
    public void TheBuilder_TurnsEachTraitAloneIntoAnActiveTrait()
    {
        foreach (var property in Traits())
        {
            var traits = TroopTraitsBuilder.Build(Only(property), RaceIds);

            Assert.AreNotSame(TroopTraits.None, traits, property.Name + " built nothing");
            Assert.IsFalse(traits.IsEmpty, property.Name);
            Assert.IsTrue(traits.HasAttackerTraits || traits.HasVictimTraits || traits.HasRally || traits.HasAuras || traits.HasStamina || traits.HoldsNerve || traits.HasPoison || traits.Marksman != null
                || traits.RamChargePercent > 0f || traits.MountWeaknessPercent > 0f || traits.ShieldBreakPercent > 0f || traits.HasMeleeEffect || traits.Stun != null || traits.Suppress != null || traits.Wheels != null || traits.ChargeDefence != null || traits.TerrorPercent > 0f || traits.Fearless || traits.Reckless != null
                || traits.HoldsBlock || traits.Frenzy != null || traits.Hearten != null, property.Name);
        }
    }

    // ---- the fields of the resist row (#1652 slice 4) ----
    // The tests above see a trait as present or absent, so a field added to the resist row and forgotten by one layer passes them: the row is
    // still there. These go one level down, one field at a time.

    private static PropertyInfo[] ResistFields() => typeof(ResistRow).GetProperties(BindingFlags.Public | BindingFlags.Instance);

    private static TraitSet ResistWith(PropertyInfo field, float value)
    {
        var row = new ResistRow();
        field.SetValue(row, value);
        return new TraitSet { Resist = row };
    }

    [TestMethod]
    public void TheResistRow_HasTenFields_AllFloats()
    {
        Assert.AreEqual(10, ResistFields().Length, "four damage percents, the five of slice 4 and the poison percent of slice 9: a new field needs a layer-by-layer check");
        Assert.IsTrue(ResistFields().All(f => f.PropertyType == typeof(float)));
    }

    [TestMethod]
    public void Combine_CarriesEveryFieldOfTheResistRow_ScaledByItsSidesFactor()
    {
        foreach (var field in ResistFields())
        {
            var merged = TraitMerge.Combine(ResistWith(field, 3f), 2f, ResistWith(field, 5f), 10f).Resist!;

            foreach (var other in ResistFields())
                Assert.AreEqual(other.Name == field.Name ? 56f : 0f, (float)other.GetValue(merged)!, 0.0001f, "Combine, field " + field.Name + ", read at " + other.Name);
        }
    }

    [TestMethod]
    public void TheBuilder_GivesEveryFieldOfTheResistRow_ToExactlyOneTrait()
    {
        foreach (var field in ResistFields())
        {
            var traits = TroopTraitsBuilder.Build(ResistWith(field, 7f), RaceIds);

            var homes = new object?[] { traits.Resist, traits.ShockResist, traits }
                .Where(trait => trait != null && trait.GetType().GetProperty(field.Name) != null)
                .ToList();
            Assert.AreEqual(1, homes.Count, field.Name + " has no home, or two, among the traits the builder makes");
            Assert.AreEqual(7f, (float)homes[0]!.GetType().GetProperty(field.Name)!.GetValue(homes[0])!, 0.0001f, field.Name);
        }
    }

    [TestMethod]
    public void TheValidator_ChecksEveryFieldOfTheResistRow_ForNotANumberAndForTheRange()
    {
        foreach (var field in ResistFields())
        {
            Assert.IsNull(TraitValidator.Problem(ResistWith(field, 10f)), field.Name);
            Assert.IsNotNull(TraitValidator.Problem(ResistWith(field, float.NaN)), field.Name + " accepted NaN");
            Assert.IsNotNull(TraitValidator.Problem(ResistWith(field, 1000f)), field.Name + " accepted 1000");
            Assert.IsNotNull(TraitValidator.Problem(ResistWith(field, -1000f)), field.Name + " accepted -1000");
        }
    }

    // ---- the fields of the two spear rows (#1652 slice 10) ----
    // The same one-level-down check as the resist row's: a field added to a spear row and forgotten by one layer leaves the row present, so the tests above pass.
    // The generic fill gives a row's floats 1, 2, 3 and 4 in declaration order, which is why SetSpearRow declares its chance (at most one) first.

    private static PropertyInfo[] SetSpearFields() => typeof(SetSpearRow).GetProperties(BindingFlags.Public | BindingFlags.Instance);

    private static PropertyInfo[] ReachFields() => typeof(ReachRow).GetProperties(BindingFlags.Public | BindingFlags.Instance);

    private static SetSpearRow ValidSetSpear() => new SetSpearRow { MountedPercent = 10f, RearChance = 0.2f, MaxOwnSpeed = 0.7f, MinClosingSpeed = 4f };

    private static ReachRow ValidReach() => new ReachRow { KnockbackPenetration = 0.2f, NonTipPercent = 30f };

    [TestMethod]
    public void TheSpearRows_HaveTheirFields_AllFloats()
    {
        Assert.AreEqual(4, SetSpearFields().Length, "mountedPercent, rearChance, maxOwnSpeed, minClosingSpeed: a new field needs a layer-by-layer check");
        Assert.AreEqual(2, ReachFields().Length, "knockbackPenetration, nonTipPercent: a new field needs a layer-by-layer check");
        Assert.IsTrue(SetSpearFields().Concat(ReachFields()).All(f => f.PropertyType == typeof(float)));
    }

    [TestMethod]
    public void Combine_CarriesEveryFieldOfTheSpearRows_AddedOrTakenFromTheSecondSide()
    {
        var first = new SetSpearRow { MountedPercent = 3f, RearChance = 0.1f, MaxOwnSpeed = 0.4f, MinClosingSpeed = 2f };
        var second = new SetSpearRow { MountedPercent = 5f, RearChance = 0.2f, MaxOwnSpeed = 0.9f, MinClosingSpeed = 6f };

        var merged = TraitMerge.Combine(new TraitSet { SetSpear = first }, 2f, new TraitSet { SetSpear = second }, 10f).SetSpear!;

        Assert.AreEqual(56f, merged.MountedPercent, 0.0001f, "added, each scaled by its side");
        Assert.AreEqual(2.2f, merged.RearChance, 0.0001f, "added, each scaled by its side; the builder clamps the chance");
        Assert.AreEqual(0.9f, merged.MaxOwnSpeed, 0.0001f, "never scaled, the second side's");
        Assert.AreEqual(6f, merged.MinClosingSpeed, 0.0001f, "never scaled, the second side's");

        var reach = TraitMerge.Combine(new TraitSet { Reach = new ReachRow { KnockbackPenetration = 3f, NonTipPercent = 3f } }, 2f,
            new TraitSet { Reach = new ReachRow { KnockbackPenetration = 5f, NonTipPercent = 5f } }, 10f).Reach!;
        Assert.AreEqual(56f, reach.KnockbackPenetration, 0.0001f);
        Assert.AreEqual(56f, reach.NonTipPercent, 0.0001f);
    }

    [TestMethod]
    public void TheBuilder_GivesEveryFieldOfTheSpearRows_ToTheTrait()
    {
        foreach (var field in SetSpearFields())
        {
            var row = ValidSetSpear();
            var value = field.Name == nameof(SetSpearRow.RearChance) ? 0.6f : 7f;
            field.SetValue(row, value);

            var built = TroopTraitsBuilder.Build(new TraitSet { SetSpear = row }, RaceIds).SetSpear!;

            Assert.AreEqual(value, (float)typeof(SetSpearTrait).GetProperty(field.Name)!.GetValue(built)!, 0.0001f, "SetSpearRow." + field.Name + " is not read by the builder");
        }

        foreach (var field in ReachFields())
        {
            var row = ValidReach();
            var value = field.Name == nameof(ReachRow.KnockbackPenetration) ? 0.6f : 70f;
            field.SetValue(row, value);

            var built = TroopTraitsBuilder.Build(new TraitSet { Reach = row }, RaceIds).Reach!;

            Assert.AreEqual(value, (float)typeof(ReachTrait).GetProperty(field.Name)!.GetValue(built)!, 0.0001f, "ReachRow." + field.Name + " is not read by the builder");
        }
    }

    [TestMethod]
    public void TheValidator_ChecksEveryFieldOfTheSpearRows_ForNotANumberAndForTheRange()
    {
        Assert.IsNull(TraitValidator.Problem(new TraitSet { SetSpear = ValidSetSpear() }));
        Assert.IsNull(TraitValidator.Problem(new TraitSet { Reach = ValidReach() }));
        foreach (var field in SetSpearFields())
            foreach (var bad in new[] { float.NaN, float.PositiveInfinity, -1f, 1000f })
            {
                var row = ValidSetSpear();
                field.SetValue(row, bad);

                Assert.IsNotNull(TraitValidator.Problem(new TraitSet { SetSpear = row }), "setSpear." + field.Name + " accepted " + bad);
            }

        foreach (var field in ReachFields())
            foreach (var bad in new[] { float.NaN, float.PositiveInfinity, -1f, 1000f })
            {
                var row = ValidReach();
                field.SetValue(row, bad);

                Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Reach = row }), "reach." + field.Name + " accepted " + bad);
            }
    }

    [TestMethod]
    public void TheDynamicCheck_RefusesEverySpearTrait_ItNeedsNoLineOfItsOwn()
    {
        Assert.IsNotNull(TraitValidator.DynamicProblem(new TraitSet { SetSpear = ValidSetSpear() }));
        Assert.IsNotNull(TraitValidator.DynamicProblem(new TraitSet { Reach = ValidReach() }));
    }

    [TestMethod]
    public void TheBuilder_ReturnsNone_ForAnEmptySet()
    {
        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(new TraitSet(), RaceIds));
        Assert.IsTrue(TroopTraits.None.IsEmpty);
    }
}
