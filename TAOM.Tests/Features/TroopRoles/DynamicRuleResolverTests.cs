using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// Dynamic entries through the resolver (#1652 slice 3): an entry with a dynamic key is not baked. Its static keys are checked once
// when the profile is resolved (a miss drops the rule), its dynamic keys travel with the profile as a DynamicRule. An entry with only
// static keys is baked as in slice 1. HasDynamic is true only when a rule is there. The ids are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class DynamicRuleResolverTests
{
    private const float Delta = 0.0001f;

    private static MissionConditions Night() => new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);

    private static MissionConditions Day() => new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false);

    private static TraitSet Might(float melee, float missile = 0f) => new TraitSet { Might = new MightRow { MeleePercent = melee, MissilePercent = missile } };

    private static TraitSet Nerve() => new TraitSet { HoldNerve = true };

    private static ConditionalRow Dynamic(TraitSet traits, float outnumbered = 2f, LightCondition? light = null, params TroopRoleFunction[] functions) =>
        new ConditionalRow(new ConditionWhen { Light = light, Dynamic = new DynamicCondition(outnumberedFrom: outnumbered) }, traits, functions.Length == 0 ? null : functions);

    private static ConditionalRow Static(LightCondition light, TraitSet traits) => new ConditionalRow(new ConditionWhen { Light = light }, traits, null);

    private static void Add<TKey>(Dictionary<TKey, List<ConditionalRow>> rows, TKey key, params ConditionalRow[] entries)
        where TKey : notnull =>
        rows[key] = new List<ConditionalRow>(entries);

    private static TroopRolesConfig Line() => OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);

    [TestMethod]
    public void Resolve_ADynamicEntry_BecomesARuleAndIsNotBaked()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, Dynamic(Might(15f)));

        var traits = Resolver(config).Resolve("t", null, null, Night()).Traits;

        Assert.IsTrue(traits.HasDynamic);
        Assert.AreEqual(1, traits.DynamicRules.Length);
        Assert.AreEqual(15f, traits.DynamicRules[0].Might!.MeleePercent, Delta);
        Assert.IsNull(traits.Might, "the percent is asked at each blow, not added to the profile");
    }

    [TestMethod]
    public void Resolve_AStaticOnlyEntry_IsBakedAsBefore_AndHasNoDynamic()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, Static(LightCondition.Night, Might(10f)));

        var traits = Resolver(config).Resolve("t", null, null, Night()).Traits;

        Assert.IsFalse(traits.HasDynamic);
        Assert.AreEqual(0, traits.DynamicRules.Length);
        Assert.AreEqual(10f, traits.Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void Resolve_NoConditionalAtAll_HasNoDynamic()
    {
        Assert.IsFalse(Resolver(Line()).Resolve("t", null, null, Night()).Traits.HasDynamic);
        Assert.IsFalse(TroopTraits.None.HasDynamic);
    }

    [TestMethod]
    public void Resolve_AStaticKeyThatMisses_DropsTheRuleAtResolveTime()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, Dynamic(Might(15f), light: LightCondition.Night));

        Assert.IsTrue(Resolver(config).Resolve("t", null, null, Night()).Traits.HasDynamic, "night: the static key holds, the rule is kept");
        var day = Resolver(config).Resolve("t", null, null, Day()).Traits;

        Assert.IsFalse(day.HasDynamic, "day: the rule is dropped once, not asked at every blow");
        Assert.AreEqual(0, day.DynamicRules.Length);
    }

    [TestMethod]
    public void Resolve_NeutralConditions_AddNoDynamicRule()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, Dynamic(Might(15f)));

        var profile = Resolver(config).Resolve("t", null, null, MissionConditions.Neutral);

        Assert.IsFalse(profile.Traits.HasDynamic, "the encyclopedia resolves outside a battle and shows no conditional row");
    }

    [TestMethod]
    public void Resolve_RulesFromEveryLayer_KeepTheOrderWeightFunctionCultureRace()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shock);
        config.Races["orc"] = new TraitSet();
        config.Cultures["c"] = new CultureRow();
        Add(config.WeightConditionals, TroopRoleWeight.Heavy, Dynamic(Might(1f)));
        Add(config.FunctionConditionals, TroopRoleFunction.Shock, Dynamic(Might(2f)));
        Add(config.CultureConditionals, "c", Dynamic(Might(3f)));
        Add(config.RaceConditionals, "orc", Dynamic(Might(4f)));

        var rules = Resolver(config, ("orc", 5)).Resolve("t", "c", 5, Night()).Traits.DynamicRules;

        Assert.AreEqual(4, rules.Length);
        for (var i = 0; i < 4; i++)
            Assert.AreEqual(i + 1f, rules[i].Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void Resolve_ACultureEntryLimitedToFunctions_AppliesToThoseOnly()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shock);
        config.Cultures["c"] = new CultureRow();
        Add(config.CultureConditionals, "c", Dynamic(Might(3f), functions: TroopRoleFunction.Shieldbearer));

        Assert.IsFalse(Resolver(config).Resolve("t", "c", null, Night()).Traits.HasDynamic);

        var shield = OneTroop("g", TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        shield.Cultures["c"] = new CultureRow();
        Add(shield.CultureConditionals, "c", Dynamic(Might(3f), functions: TroopRoleFunction.Shieldbearer));
        Assert.IsTrue(Resolver(shield).Resolve("g", "c", null, Night()).Traits.HasDynamic);
    }

    [TestMethod]
    public void Resolve_TheCulturesScale_NeverReachesADynamicRule()
    {
        var config = Line();
        config.Cultures["c"] = new CultureRow { Scale = 2f };
        Add(config.CultureConditionals, "c", Dynamic(Might(10f)));

        var rules = Resolver(config).Resolve("t", "c", null, Night()).Traits.DynamicRules;

        Assert.AreEqual(10f, rules[0].Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void Resolve_ADynamicRuleBeyondTheMightRange_IsHeldToIt()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, Dynamic(Might(9000f)));

        Assert.AreEqual(TraitValidator.MightMax, Resolver(config).Resolve("t", null, null, Night()).Traits.DynamicRules[0].Might!.MeleePercent);
    }

    [TestMethod]
    public void Resolve_ADynamicResistRule_CarriesItsResist()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line,
            Dynamic(new TraitSet { Resist = new ResistRow { CutPercent = 20f, MissilePercent = -10f } }));

        var rule = Resolver(config).Resolve("t", null, null, Night()).Traits.DynamicRules[0];

        Assert.AreEqual(20f, rule.Resist!.CutPercent, Delta);
        Assert.AreEqual(-10f, rule.Resist.MissilePercent, Delta);
        Assert.IsFalse(rule.HoldNerve);
    }

    [TestMethod]
    public void Resolve_AProfileWithOnlyADynamicRule_IsNotNone()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, Dynamic(Nerve()));

        var traits = Resolver(config).Resolve("t", null, null, Night()).Traits;

        Assert.AreNotSame(TroopTraits.None, traits, "a rule that lives on the profile keeps the profile");
        Assert.IsTrue(traits.HasDynamic);
        Assert.IsFalse(traits.HoldsNerve, "the nerve is held only while the entry's conditions hold");
        Assert.IsTrue(traits.DynamicRules[0].HoldNerve);
    }

    [TestMethod]
    public void Resolve_UnconditionalHoldNerve_IsOnTheProfile_AndNotDynamic()
    {
        var config = Line();
        config.Functions[TroopRoleFunction.Line] = Nerve();

        var traits = Resolver(config).Resolve("t", null, null, Night()).Traits;

        Assert.IsTrue(traits.HoldsNerve);
        Assert.IsFalse(traits.HasDynamic);
        Assert.IsFalse(traits.IsEmpty);
    }

    [TestMethod]
    public void Resolve_AStaticEntryWithHoldNerve_IsBaked()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, Static(LightCondition.Night, Nerve()));

        Assert.IsTrue(Resolver(config).Resolve("t", null, null, Night()).Traits.HoldsNerve);
        Assert.IsFalse(Resolver(config).Resolve("t", null, null, Day()).Traits.HoldsNerve);
    }

    [TestMethod]
    public void Resolve_HoldNerve_AnOverrideCanTurnItOff()
    {
        var config = Line();
        config.Functions[TroopRoleFunction.Line] = Nerve();
        config.TraitOverrides["t"] = new TraitSet { HoldNerve = false };

        Assert.IsFalse(Resolver(config).Resolve("t", null, null, Night()).Traits.HoldsNerve);
    }

    [TestMethod]
    public void Resolve_HoldNerve_AddsAcrossRowsAsAnOr()
    {
        var config = Line();
        config.Weights[TroopRoleWeight.Heavy] = new TraitSet { HoldNerve = false };
        config.Functions[TroopRoleFunction.Line] = Nerve();

        Assert.IsTrue(Resolver(config).Resolve("t", null, null, Night()).Traits.HoldsNerve);
    }

    [TestMethod]
    public void Resolve_AHero_TakesADynamicRuleFromHisFunctionRow()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Commander, Dynamic(Nerve()));

        var commander = Resolver(config).ResolveHero("h", null, null, isCommander: true, Night());
        var captain = Resolver(config).ResolveHero("h", null, null, isCommander: false, Night());

        Assert.IsTrue(commander.Traits.HasDynamic);
        Assert.IsFalse(captain.Traits.HasDynamic);
    }

    [TestMethod]
    public void Traits_HasAttackerAndVictimTraits_IncludeTheMightAndResistOfARule()
    {
        var might = new TroopTraits { DynamicRules = new[] { new DynamicRule(new DynamicCondition(winning: true), new MightTrait(10f, 0f), null, false) } };
        var resist = new TroopTraits { DynamicRules = new[] { new DynamicRule(new DynamicCondition(winning: true), null, new ResistTrait(10f, 0f, 0f, 0f), false) } };
        var nerve = new TroopTraits { DynamicRules = new[] { new DynamicRule(new DynamicCondition(winning: true), null, null, true) } };

        Assert.IsTrue(might.HasAttackerTraits);
        Assert.IsFalse(might.HasVictimTraits);
        Assert.IsTrue(resist.HasVictimTraits);
        Assert.IsFalse(resist.HasAttackerTraits);
        Assert.IsFalse(nerve.HasAttackerTraits || nerve.HasVictimTraits, "a nerve rule changes no blow");
        Assert.IsTrue(nerve.HasDynamic);
    }
}
