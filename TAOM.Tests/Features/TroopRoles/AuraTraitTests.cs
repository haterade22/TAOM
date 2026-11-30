using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;

// The aura trait of #1652 slice 7 as a row: how a list of rows is checked, how it becomes the immutable trait, how rows merge and how the old
// rallyAura folds into the same list as a morale aura with no growth. The JSON itself is AuraConfigTests'.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class AuraTraitTests
{
    private const float Delta = 0.0001f;

    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();

    private static AuraRow Row(string kind = "melee", float radius = 8f, float value = 5f, float? growth = null, float? cap = null, float? step = null, float? ceiling = null) =>
        new AuraRow { Kind = kind, Radius = radius, Value = value, GrowthPerMinute = growth, Cap = cap, StepSeconds = step, Ceiling = ceiling };

    private static TraitSet With(params AuraRow[] rows) => new TraitSet { Auras = rows.ToList() };

    private static string? Problem(params AuraRow[] rows) => TraitValidator.Problem(With(rows));

    // ---- the check of a row ----

    [DataTestMethod]
    [DataRow("morale")]
    [DataRow("melee")]
    [DataRow("charge")]
    [DataRow("staminaRegen")]
    public void Validator_AValidRowOfEachKind_Passes(string kind)
    {
        Assert.IsNull(Problem(Row(kind, radius: 8f, value: 3f, growth: 1f, cap: 10f, step: 30f)));
    }

    [TestMethod]
    public void Validator_AMinimalRow_Passes()
    {
        Assert.IsNull(Problem(Row()), "growth, cap, step and ceiling are all optional");
    }

    [TestMethod]
    public void Validator_SeveralRowsInOneList_PassTogether()
    {
        Assert.IsNull(Problem(Row("morale", value: 1f), Row("melee", value: 5f), Row("staminaRegen", value: 10f)));
    }

    [TestMethod]
    public void Validator_AttackSpeed_IsRejectedWithItsReason()
    {
        var problem = Problem(Row("attackSpeed"));

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "attackSpeed");
        StringAssert.Contains(problem, "not built", "the message says it is a decision, not a typo");
        StringAssert.Contains(problem, "measured", "and why: the stat refresh is not measured yet");
    }

    [DataTestMethod]
    [DataRow("")]
    [DataRow("Melee")]
    [DataRow("stamina")]
    [DataRow("speed")]
    public void Validator_AnUnknownKind_NamesTheFourThatExist(string kind)
    {
        var problem = Problem(Row(kind));

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "morale, melee, charge or staminaRegen");
    }

    [TestMethod]
    public void Validator_NoKind_IsRejected()
    {
        Assert.IsNotNull(Problem(Row(kind: null!)));
    }

    [DataTestMethod]
    [DataRow(0.5f)]
    [DataRow(0f)]
    [DataRow(-3f)]
    [DataRow(15.01f)]
    [DataRow(40f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    public void Validator_ARadiusOutsideOneToFifteen_Fails(float radius)
    {
        var problem = Problem(Row(radius: radius));

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "radius");
    }

    [DataTestMethod]
    [DataRow(1f)]
    [DataRow(15f)]
    public void Validator_TheEdgesOfTheRadiusRange_Pass(float radius)
    {
        Assert.IsNull(Problem(Row(radius: radius)));
    }

    [DataTestMethod]
    [DataRow("morale", 0f)]
    [DataRow("melee", -1f)]
    [DataRow("charge", float.NaN)]
    [DataRow("staminaRegen", float.NegativeInfinity)]
    [DataRow("morale", 20.1f)]
    [DataRow("melee", 100.1f)]
    [DataRow("charge", 200.1f)]
    [DataRow("staminaRegen", 200.1f)]
    public void Validator_AValueThatIsNotAboveZeroOrBeyondItsKindsTop_Fails(string kind, float value)
    {
        var problem = Problem(Row(kind, value: value));

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "value");
    }

    [DataTestMethod]
    [DataRow("morale", 20f)]
    [DataRow("melee", 100f)]
    [DataRow("charge", 200f)]
    [DataRow("staminaRegen", 200f)]
    public void Validator_TheTopOfEachKind_Passes(string kind, float value)
    {
        Assert.IsNull(Problem(Row(kind, value: value)));
    }

    [DataTestMethod]
    [DataRow(-0.1f)]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(101f)]
    public void Validator_ABadGrowth_Fails(float growth)
    {
        var problem = Problem(Row(growth: growth));

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "growthPerMinute");
    }

    [TestMethod]
    public void Validator_AGrowthOfZero_IsLegalAndMeansNone()
    {
        Assert.IsNull(Problem(Row(growth: 0f)));
    }

    [DataTestMethod]
    [DataRow(4.9f)]
    [DataRow(0f)]
    [DataRow(-1f)]
    [DataRow(4000f)]
    [DataRow(300.1f)]
    [DataRow(float.NaN)]
    public void Validator_AStepOutsideFiveToThreeHundredSeconds_Fails(float step)
    {
        var problem = Problem(Row(step: step));

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "stepSeconds");
    }

    [DataTestMethod]
    [DataRow(5f)]
    [DataRow(300f)]
    public void Validator_TheEdgesOfTheStepRange_Pass(float step)
    {
        Assert.IsNull(Problem(Row(step: step)));
    }

    [DataTestMethod]
    [DataRow(4.9f, 5f)]
    [DataRow(0f, 5f)]
    [DataRow(101f, 50f)]
    [DataRow(float.NaN, 5f)]
    public void Validator_ACapBelowTheValueOrBeyondTheTop_Fails(float cap, float value)
    {
        var problem = Problem(Row(value: value, cap: cap));

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "cap");
    }

    [TestMethod]
    public void Validator_ACapEqualToTheValue_Passes()
    {
        Assert.IsNull(Problem(Row(value: 5f, cap: 5f)));
    }

    [DataTestMethod]
    [DataRow(0.5f)]
    [DataRow(100.5f)]
    [DataRow(float.NaN)]
    public void Validator_ABadCeilingOnAMoraleAura_Fails(float ceiling)
    {
        var problem = Problem(Row("morale", value: 1f, ceiling: ceiling));

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "ceiling");
    }

    [DataTestMethod]
    [DataRow("melee")]
    [DataRow("charge")]
    [DataRow("staminaRegen")]
    public void Validator_ACeilingOnAnyOtherKind_Fails_ItIsAMoraleThing(string kind)
    {
        var problem = Problem(Row(kind, ceiling: 70f));

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "ceiling");
        StringAssert.Contains(problem, "morale");
    }

    [TestMethod]
    public void Validator_AnEmptyList_Fails()
    {
        var problem = TraitValidator.Problem(new TraitSet { Auras = new List<AuraRow>() });

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem, "auras");
    }

    [TestMethod]
    public void Validator_ANullEntry_Fails()
    {
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Auras = new List<AuraRow> { null! } }));
    }

    [TestMethod]
    public void Validator_FourRowsPass_FiveFail()
    {
        Assert.IsNull(Problem(Row(), Row(), Row(), Row()));
        Assert.IsNotNull(Problem(Row(), Row(), Row(), Row(), Row()), "one source carries at most four rows");
    }

    [TestMethod]
    public void Validator_TheBadRowIsNamedByItsPlaceInTheList()
    {
        var problem = Problem(Row(), Row(radius: 99f));

        StringAssert.Contains(problem, "auras[1]");
    }

    [TestMethod]
    public void Validator_ABannerAuraList_IsCheckedBySameRulesUnderItsOwnName()
    {
        var problem = AuraValidator.Problem(new List<AuraRow> { Row(radius: 99f) }, "bannerAura");

        StringAssert.Contains(problem, "bannerAura[0].radius");
        Assert.IsNull(AuraValidator.Problem(new List<AuraRow> { Row() }, "bannerAura"));
    }

    // ---- the immutable trait ----

    [TestMethod]
    public void Builder_AMinimalRow_TakesTheDefaults()
    {
        var trait = TroopTraitsBuilder.Build(With(Row("melee", radius: 8f, value: 5f)), NoRaces).Auras.Single();

        Assert.AreEqual(AuraKind.Melee, trait.Kind);
        Assert.AreEqual(8f, trait.Radius, Delta);
        Assert.AreEqual(5f, trait.Value, Delta);
        Assert.AreEqual(0f, trait.GrowthPerMinute, Delta);
        Assert.AreEqual(100f, trait.Cap, Delta, "no cap given: the top of its kind");
        Assert.AreEqual(30f, trait.StepSeconds, Delta, "the step defaults to 30 s");
        Assert.AreEqual(80f, trait.Ceiling, Delta, "the morale ceiling defaults to 80");
        Assert.IsFalse(trait.IsRally);
        Assert.IsFalse(trait.Grows);
    }

    [TestMethod]
    public void Builder_EveryFieldGiven_IsKept()
    {
        var trait = TroopTraitsBuilder.Build(With(Row("morale", radius: 10f, value: 1f, growth: 0.5f, cap: 4f, step: 60f, ceiling: 90f)), NoRaces).Auras.Single();

        Assert.AreEqual(AuraKind.Morale, trait.Kind);
        Assert.AreEqual(10f, trait.Radius, Delta);
        Assert.AreEqual(0.5f, trait.GrowthPerMinute, Delta);
        Assert.AreEqual(4f, trait.Cap, Delta);
        Assert.AreEqual(60f, trait.StepSeconds, Delta);
        Assert.AreEqual(90f, trait.Ceiling, Delta);
        Assert.IsTrue(trait.Grows);
    }

    [TestMethod]
    public void Builder_AValueScaledPastItsKindsTop_IsHeldAtTheTop()
    {
        var trait = TroopTraitsBuilder.Build(With(Row("melee", value: 150f, cap: null)), NoRaces).Auras.Single();

        Assert.AreEqual(100f, trait.Value, Delta, "a culture's scale can push a row over the range the validator allows one row");
        Assert.AreEqual(100f, trait.Cap, Delta);
    }

    [TestMethod]
    public void Builder_AnAuraAlone_MakesAnActiveTrait()
    {
        var traits = TroopTraitsBuilder.Build(With(Row()), NoRaces);

        Assert.AreNotSame(TroopTraits.None, traits);
        Assert.IsTrue(traits.HasAuras);
        Assert.IsTrue(traits.HasAuraSource);
        Assert.IsFalse(traits.IsEmpty);
        Assert.IsFalse(traits.HasRally, "an aura is not a rally trait");
    }

    [TestMethod]
    public void Builder_NoAuras_HasNoAuraSource()
    {
        var traits = TroopTraitsBuilder.Build(new TraitSet { MissileWard = new ChanceRow { Chance = 0.2f } }, NoRaces);

        Assert.IsFalse(traits.HasAuras);
        Assert.IsFalse(traits.HasAuraSource);
        Assert.AreEqual(0, traits.SourceAuras.Length);
    }

    // ---- rallyAura folded into the same list ----

    [TestMethod]
    public void Rally_FoldsIntoTheSourceListAsAMoraleAuraWithNoGrowth()
    {
        var traits = TroopTraitsBuilder.Build(new TraitSet { RallyAura = new RallyAuraRow { Radius = 8f, MoralePerSecond = 1.5f, Ceiling = 70f } }, NoRaces);

        Assert.IsTrue(traits.HasRally, "the rally trait itself is unchanged");
        Assert.IsFalse(traits.HasAuras, "and it is not an aura row of the data");
        var folded = traits.SourceAuras.Single();
        Assert.AreEqual(AuraKind.Morale, folded.Kind);
        Assert.IsTrue(folded.IsRally);
        Assert.AreEqual(8f, folded.Radius, Delta);
        Assert.AreEqual(1.5f, folded.Value, Delta);
        Assert.AreEqual(70f, folded.Ceiling, Delta);
        Assert.IsFalse(folded.Grows);
    }

    [TestMethod]
    public void Rally_ARadiusPastTheQueryCap_IsCutToIt()
    {
        var folded = TroopTraitsBuilder.Build(new TraitSet { RallyAura = new RallyAuraRow { Radius = 60f, MoralePerSecond = 1f, Ceiling = 70f } }, NoRaces).SourceAuras.Single();

        Assert.AreEqual(15f, folded.Radius, Delta, "the engine's query walks every agent past 15 m");
    }

    [TestMethod]
    public void Rally_AZeroRadiusOrRate_FoldsIntoNothing_AsItPulsedNothingBefore()
    {
        var none = TroopTraitsBuilder.Build(new TraitSet { RallyAura = new RallyAuraRow { Radius = 0f, MoralePerSecond = 1f, Ceiling = 70f } }, NoRaces);
        var still = TroopTraitsBuilder.Build(new TraitSet { RallyAura = new RallyAuraRow { Radius = 8f, MoralePerSecond = 0f, Ceiling = 70f } }, NoRaces);

        Assert.AreEqual(0, none.SourceAuras.Length);
        Assert.AreEqual(0, still.SourceAuras.Length);
        Assert.IsTrue(none.HasRally && still.HasRally, "the trait is still there, as it was");
    }

    [TestMethod]
    public void Rally_AndAuras_ShareOneList_RallyFirst()
    {
        var set = new TraitSet
        {
            RallyAura = new RallyAuraRow { Radius = 8f, MoralePerSecond = 1.5f, Ceiling = 70f },
            Auras = new List<AuraRow> { Row("melee", radius: 12f, value: 5f) },
        };

        var traits = TroopTraitsBuilder.Build(set, NoRaces);

        Assert.AreEqual(2, traits.SourceAuras.Length);
        Assert.IsTrue(traits.SourceAuras[0].IsRally);
        Assert.AreEqual(AuraKind.Melee, traits.SourceAuras[1].Kind);
        Assert.AreEqual(1, traits.Auras.Length, "Auras holds the data's rows only");
    }

    // ---- merging ----

    [TestMethod]
    public void Combine_JoinsTheRowsOfBothSides()
    {
        var merged = TraitMerge.Combine(With(Row("melee", value: 4f)), 1f, With(Row("morale", value: 1f)), 1f);

        CollectionAssert.AreEqual(new[] { "melee", "morale" }, merged.Auras!.Select(a => a.Kind).ToArray());
    }

    [TestMethod]
    public void Combine_ScalesValueGrowthAndCap_ByTheSidesFactor_ButNotTheRadiusStepOrCeiling()
    {
        var merged = TraitMerge.Combine(With(Row("morale", radius: 8f, value: 2f, growth: 1f, cap: 6f, step: 40f, ceiling: 70f)), 2f, null, 1f);

        var row = merged.Auras!.Single();
        Assert.AreEqual(4f, row.Value, Delta);
        Assert.AreEqual(2f, row.GrowthPerMinute!.Value, Delta);
        Assert.AreEqual(12f, row.Cap!.Value, Delta);
        Assert.AreEqual(8f, row.Radius, Delta);
        Assert.AreEqual(40f, row.StepSeconds!.Value, Delta);
        Assert.AreEqual(70f, row.Ceiling!.Value, Delta);
    }

    [TestMethod]
    public void Combine_NeverChangesAnInputRow()
    {
        var original = Row("melee", value: 4f, growth: 2f, cap: 8f);

        TraitMerge.Combine(With(original), 3f, null, 1f);

        Assert.AreEqual(4f, original.Value, Delta);
        Assert.AreEqual(2f, original.GrowthPerMinute!.Value, Delta);
        Assert.AreEqual(8f, original.Cap!.Value, Delta);
    }

    [TestMethod]
    public void Combine_AFactorOfOne_KeepsTheOptionalFieldsNullSoNothingIsInvented()
    {
        var row = TraitMerge.Combine(With(Row("melee", value: 4f)), 1f, null, 1f).Auras!.Single();

        Assert.IsNull(row.GrowthPerMinute);
        Assert.IsNull(row.Cap);
    }

    [TestMethod]
    public void Combine_NoAurasOnEitherSide_GivesNull()
    {
        Assert.IsNull(TraitMerge.Combine(new TraitSet(), 1f, new TraitSet(), 1f).Auras);
    }

    [TestMethod]
    public void Replace_AnOverrideThatNamesAuras_ReplacesThemWhole()
    {
        var replaced = TraitMerge.Replace(With(Row("melee", value: 4f)), With(Row("morale", value: 1f)));

        Assert.AreEqual("morale", replaced.Auras!.Single().Kind);
    }

    [TestMethod]
    public void Replace_AnOverrideWithoutAuras_KeepsTheBases()
    {
        var kept = TraitMerge.Replace(With(Row("melee", value: 4f)), new TraitSet { HoldNerve = true });

        Assert.AreEqual("melee", kept.Auras!.Single().Kind);
    }
}
