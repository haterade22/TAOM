using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The conditional rows through the resolver (#1652, slice 1): after the race row and before the troop's override, every
// conditional entry whose `when` matches the mission's conditions is added, from the weight, function, culture and race
// rows in that order, with the ordinary merge rule and without the culture's scale. The ids here are invented.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class TroopRoleConditionalResolverTests
{
    private const float Delta = 0.0001f;
    private const int OrcRaceId = 5;

    private static MissionConditions Night() => new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);

    private static MissionConditions Day() => new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false);

    private static TraitSet Might(float melee, float missile = 0f) => new TraitSet { Might = new MightRow { MeleePercent = melee, MissilePercent = missile } };

    private static ConditionalRow At(LightCondition light, TraitSet traits, params TroopRoleFunction[] functions) =>
        new ConditionalRow(new ConditionWhen { Light = light }, traits, functions.Length == 0 ? null : functions);

    private static void Add<TKey>(Dictionary<TKey, List<ConditionalRow>> rows, TKey key, params ConditionalRow[] entries)
        where TKey : notnull =>
        rows[key] = new List<ConditionalRow>(entries);

    private static TroopRolesConfig Line() => OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);

    [TestMethod]
    public void Resolve_WhenMatches_AddsTraits()
    {
        var config = Line();
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);
        Add(config.FunctionConditionals, TroopRoleFunction.Line, At(LightCondition.Night, Might(-20f)));

        var traits = Resolver(config).Resolve("t", null, null, Night()).Traits;

        Assert.AreEqual(-20f, traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(0.15f, traits.MissileWardChance, Delta, "the unconditional row stays");
    }

    [TestMethod]
    public void Resolve_WhenMisses_AddsNothing()
    {
        var config = Line();
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);
        Add(config.FunctionConditionals, TroopRoleFunction.Line, At(LightCondition.Night, Might(-20f)));

        var traits = Resolver(config).Resolve("t", null, null, Day()).Traits;

        Assert.IsNull(traits.Might);
        Assert.AreEqual(0.15f, traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_TwoMatchingRows_PercentsAdd()
    {
        var config = Line();
        Add(config.WeightConditionals, TroopRoleWeight.Heavy, At(LightCondition.Night, Might(10f, 1f)));
        Add(config.FunctionConditionals, TroopRoleFunction.Line, At(LightCondition.Night, Might(15f, 2f)), At(LightCondition.Night, Might(-5f)));

        var might = Resolver(config).Resolve("t", null, null, Night()).Traits.Might!;

        Assert.AreEqual(20f, might.MeleePercent, Delta, "10 + 15 - 5");
        Assert.AreEqual(3f, might.MissilePercent, Delta);
    }

    [TestMethod]
    public void Resolve_ConditionalAddsToTheUnconditionalRowOfTheSameTrait()
    {
        var config = Line();
        config.Functions[TroopRoleFunction.Line] = Might(30f);
        Add(config.FunctionConditionals, TroopRoleFunction.Line, At(LightCondition.Night, Might(-50f)));

        Assert.AreEqual(-20f, Resolver(config).Resolve("t", null, null, Night()).Traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(30f, Resolver(config).Resolve("t", null, null, Day()).Traits.Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void Resolve_ConditionalOrder_IsWeightFunctionCultureRace_ThenTheBaseSpeedsGiveWay()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shock);
        config.Races["orc"] = new TraitSet();
        config.Cultures["c"] = new CultureRow();
        Add(config.WeightConditionals, TroopRoleWeight.Heavy, At(LightCondition.Night, Charge(10f, 0f, 1f, 2f)));
        Add(config.FunctionConditionals, TroopRoleFunction.Shock, At(LightCondition.Night, Charge(20f, 0f, 3f, 6f)));
        Add(config.CultureConditionals, "c", At(LightCondition.Night, Charge(30f, 0f, 4f, 8f)));
        Add(config.RaceConditionals, "orc", At(LightCondition.Night, Charge(40f, 0f, 5f, 10f)));

        var charge = Resolver(config, ("orc", OrcRaceId)).Resolve("t", "c", OrcRaceId, Night()).Traits.Charge!;

        Assert.AreEqual(100f, charge.DamagePercent, Delta, "all four rows add");
        Assert.AreEqual(5f, charge.MinSpeed, Delta, "a charge row's speeds are the later row's: the race row's came last");
        Assert.AreEqual(10f, charge.FullSpeed, Delta);

        var withoutRace = Resolver(config, ("orc", OrcRaceId)).Resolve("t", "c", null, Night()).Traits.Charge!;
        Assert.AreEqual(60f, withoutRace.DamagePercent, Delta);
        Assert.AreEqual(4f, withoutRace.MinSpeed, Delta, "without the race row the culture's came last");
    }

    [TestMethod]
    public void Resolve_CultureConditional_OnlyForNamedFunctions()
    {
        var config = Line();
        config.Troops["s"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Troops["b"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Berserker);
        config.Cultures["c"] = new CultureRow();
        Add(config.CultureConditionals, "c", At(LightCondition.Night, Might(25f), TroopRoleFunction.Shock, TroopRoleFunction.Berserker));
        var resolver = Resolver(config);

        Assert.AreEqual(25f, resolver.Resolve("s", "c", null, Night()).Traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(25f, resolver.Resolve("b", "c", null, Night()).Traits.Might!.MeleePercent, Delta);
        Assert.IsNull(resolver.Resolve("t", "c", null, Night()).Traits.Might, "a line troop of the same culture is not named");
        Assert.IsNull(resolver.Resolve("s", "other", null, Night()).Traits.Might, "another culture has no such row");
    }

    [TestMethod]
    public void Resolve_CultureConditional_WithNoFunctionList_AppliesToEveryFunction()
    {
        var config = Line();
        config.Troops["s"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Cultures["c"] = new CultureRow();
        Add(config.CultureConditionals, "c", At(LightCondition.Night, Might(7f)));
        var resolver = Resolver(config);

        Assert.AreEqual(7f, resolver.Resolve("t", "c", null, Night()).Traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(7f, resolver.Resolve("s", "c", null, Night()).Traits.Might!.MeleePercent, Delta);
    }

    [TestMethod]
    public void Resolve_CultureScale_DoesNotScaleConditionalTraits()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer);
        config.Functions[TroopRoleFunction.Shieldbearer] = Might(10f);
        config.Cultures["c"] = new CultureRow { Scale = 2f };
        config.Cultures["c"].Functions[TroopRoleFunction.Shieldbearer] = 1.5f;
        Add(config.FunctionConditionals, TroopRoleFunction.Shieldbearer, At(LightCondition.Night, Might(10f)));
        Add(config.CultureConditionals, "c", At(LightCondition.Night, Might(10f)));

        var night = Resolver(config).Resolve("t", "c", null, Night()).Traits.Might!;
        var day = Resolver(config).Resolve("t", "c", null, Day()).Traits.Might!;

        Assert.AreEqual(2f * 1.5f * 10f + 10f + 10f, night.MeleePercent, Delta, "the unconditional row scales (30), the two conditional entries add 10 each");
        Assert.AreEqual(30f, day.MeleePercent, Delta);
    }

    [TestMethod]
    public void Resolve_Override_StillReplacesLast()
    {
        var config = Line();
        config.Functions[TroopRoleFunction.Line] = Ward(0.15f);
        Add(config.FunctionConditionals, TroopRoleFunction.Line, At(LightCondition.Night, Might(-20f)));
        config.TraitOverrides["t"] = Might(50f);

        var traits = Resolver(config).Resolve("t", null, null, Night()).Traits;

        Assert.AreEqual(50f, traits.Might!.MeleePercent, Delta, "the override names might, so it replaces the conditional sum whole");
        Assert.AreEqual(0.15f, traits.MissileWardChance, Delta, "a trait the override does not name stays");
    }

    [TestMethod]
    public void Resolve_Override_OfAnotherTrait_LeavesTheConditionalSum()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, At(LightCondition.Night, Might(-20f)));
        config.TraitOverrides["t"] = Ward(0.5f);

        var traits = Resolver(config).Resolve("t", null, null, Night()).Traits;

        Assert.AreEqual(-20f, traits.Might!.MeleePercent, Delta);
        Assert.AreEqual(0.5f, traits.MissileWardChance, Delta);
    }

    [TestMethod]
    public void Resolve_NeutralConditions_IgnoresEveryConditionalRow()
    {
        var config = OneTroop("t", TroopRoleWeight.Heavy, TroopRoleFunction.Line);
        config.Races["orc"] = new TraitSet();
        config.Cultures["c"] = new CultureRow();
        var whens = new[]
        {
            new ConditionWhen { Light = LightCondition.Night },
            new ConditionWhen { Weather = WeatherCondition.Clear },
            new ConditionWhen { Grounds = new[] { GroundCondition.Plain } },
            new ConditionWhen { Siege = false },
            new ConditionWhen { Siege = true },
        };
        config.WeightConditionals[TroopRoleWeight.Heavy] = new List<ConditionalRow>();
        config.FunctionConditionals[TroopRoleFunction.Line] = new List<ConditionalRow>();
        config.CultureConditionals["c"] = new List<ConditionalRow>();
        config.RaceConditionals["orc"] = new List<ConditionalRow>();
        foreach (var when in whens)
        {
            config.WeightConditionals[TroopRoleWeight.Heavy].Add(new ConditionalRow(when, Might(1f), null));
            config.FunctionConditionals[TroopRoleFunction.Line].Add(new ConditionalRow(when, Might(1f), null));
            config.CultureConditionals["c"].Add(new ConditionalRow(when, Might(1f), null));
            config.RaceConditionals["orc"].Add(new ConditionalRow(when, Might(1f), null));
        }
        var resolver = Resolver(config, ("orc", OrcRaceId));

        Assert.IsNull(resolver.Resolve("t", "c", OrcRaceId, MissionConditions.Neutral).Traits.Might);
        Assert.IsNull(resolver.Resolve("t", "c", OrcRaceId).Traits.Might, "no conditions given is the neutral ones");
        Assert.IsNull(resolver.ResolveHero("h", "c", OrcRaceId, isCommander: false).Traits.Might);
        Assert.IsNotNull(resolver.Resolve("t", "c", OrcRaceId, new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false)).Traits.Might,
            "the same rows do fire in a mission");
    }

    [TestMethod]
    public void Resolve_Hero_GetsRaceAndFunctionConditionals()
    {
        var config = new TroopRolesConfig();
        config.Races["orc"] = new TraitSet();
        config.Cultures["c"] = new CultureRow();
        Add(config.FunctionConditionals, TroopRoleFunction.Commander, At(LightCondition.Night, Might(10f)));
        Add(config.FunctionConditionals, TroopRoleFunction.Captain, At(LightCondition.Night, Might(1f)));
        Add(config.WeightConditionals, TroopRoleWeight.Medium, At(LightCondition.Night, Might(1000f)));
        Add(config.RaceConditionals, "orc", At(LightCondition.Night, Might(5f)));
        Add(config.CultureConditionals, "c", At(LightCondition.Night, Might(3f), TroopRoleFunction.Commander));
        var resolver = Resolver(config, ("orc", OrcRaceId));

        var commander = resolver.ResolveHero("h", "c", OrcRaceId, isCommander: true, Night());
        var captain = resolver.ResolveHero("h", "c", OrcRaceId, isCommander: false, Night());

        Assert.AreEqual(10f + 5f + 3f, commander.Traits.Might!.MeleePercent, Delta, "function, culture (it names the commander) and race; no weight row");
        Assert.AreEqual(1f + 5f, captain.Traits.Might!.MeleePercent, Delta, "the culture entry names the commander only");
        Assert.IsNull(resolver.ResolveHero("h", "c", OrcRaceId, isCommander: true, Day()).Traits.Might);
    }

    [TestMethod]
    public void Resolve_RaceConditional_UsesTheRaceId_ForATroopWithNoRole()
    {
        var config = new TroopRolesConfig();
        config.Races["orc"] = new TraitSet();
        Add(config.RaceConditionals, "orc", At(LightCondition.Day, Might(-30f)));
        var resolver = Resolver(config, ("orc", OrcRaceId));

        var orc = resolver.Resolve("grunt", null, OrcRaceId, Day());

        Assert.IsFalse(orc.HasRole, "a race row gives traits and no role");
        Assert.AreEqual(-30f, orc.Traits.Might!.MeleePercent, Delta);
        Assert.IsNull(resolver.Resolve("grunt", null, OrcRaceId, Night()).Traits.Might);
        Assert.AreSame(TroopRoleProfile.None, resolver.Resolve("grunt", null, 99, Day()), "another race has no row at all");
    }

    [TestMethod]
    public void Resolve_ConditionalBonusAgainstARace_TurnsTheRaceNameIntoAnId()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, At(LightCondition.Night,
            new TraitSet { BonusVs = new BonusVsRow { Races = new Dictionary<string, float> { ["troll"] = 20f } } }));

        var bonus = Resolver(config, ("troll", TrollRaceId)).Resolve("t", null, null, Night()).Traits.BonusVs!;

        Assert.AreEqual(20f, bonus.RacePercents[TrollRaceId], Delta, "the race ids are built from conditional rows too");
    }

    [TestMethod]
    public void Resolve_ConditionalOnAWeight_DoesNotReachAHeroNorARolelessTroop()
    {
        var config = new TroopRolesConfig();
        config.Races["orc"] = new TraitSet();
        Add(config.WeightConditionals, TroopRoleWeight.Heavy, At(LightCondition.Night, Might(9f)));
        Add(config.FunctionConditionals, TroopRoleFunction.Line, At(LightCondition.Night, Might(9f)));
        var resolver = Resolver(config, ("orc", OrcRaceId));

        Assert.IsNull(resolver.Resolve("grunt", null, OrcRaceId, Night()).Traits.Might);
    }

    [TestMethod]
    public void Resolve_ATroopWithNoRowAtAll_IsNone_EvenWhenItsCultureHasAConditional()
    {
        var config = new TroopRolesConfig();
        config.Cultures["c"] = new CultureRow();
        Add(config.CultureConditionals, "c", At(LightCondition.Night, Might(9f)));

        Assert.AreSame(TroopRoleProfile.None, Resolver(config).Resolve("t", "c", null, Night()));
    }

    [TestMethod]
    public void Resolve_TheSameResolverAtDayAndAtNight_KeepsEachAnswerApart_AndNeverChangesTheConfig()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, At(LightCondition.Night, Might(-20f)));
        var resolver = Resolver(config);

        var night = resolver.Resolve("t", null, null, Night());
        var day = resolver.Resolve("t", null, null, Day());
        var nightAgain = resolver.Resolve("t", null, null, Night());

        Assert.AreEqual(-20f, night.Traits.Might!.MeleePercent, Delta);
        Assert.IsNull(day.Traits.Might);
        Assert.AreEqual(-20f, nightAgain.Traits.Might!.MeleePercent, Delta, "no sum leaked into the stored row");
        Assert.AreEqual(-20f, config.FunctionConditionals[TroopRoleFunction.Line][0].Traits.Might!.MeleePercent);
    }

    [TestMethod]
    public void Resolve_AMatchingEntryWithOnlyAZeroTrait_BuildsNoTrait()
    {
        var config = Line();
        Add(config.FunctionConditionals, TroopRoleFunction.Line, At(LightCondition.Night, Might(0f)));

        Assert.IsNull(Resolver(config).Resolve("t", null, null, Night()).Traits.Might);
    }
}
