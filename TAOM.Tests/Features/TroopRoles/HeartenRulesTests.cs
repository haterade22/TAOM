using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// Hearten (#1760): pure roll math, config validation, merge scaling and clamping, and shipped commander/captain resolution.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class HeartenRulesTests
{
    private const float Delta = 0.0001f;

    private static HeartenTrait Sample(float chance = 0.08f, HeartenReach reach = HeartenReach.Formation) =>
        new HeartenTrait(chance, 30f, reach, 0.6f, 0.3f, 0.1f);

    private static HeartenRow ValidRow(float chance = 0.08f, float interval = 30f, string reach = "formation", float one = 0.6f, float two = 0.3f, float all = 0.1f) =>
        new HeartenRow { Chance = chance, IntervalSeconds = interval, Reach = reach, OneShare = one, TwoShare = two, AllShare = all };

    [TestMethod]
    public void HeartenRules_Triggers_RespectsChanceAndRejectsNonFiniteOrZero()
    {
        var trait = Sample(chance: 0.05f);

        Assert.IsTrue(HeartenRules.Triggers(trait, 0f));
        Assert.IsTrue(HeartenRules.Triggers(trait, 0.0499f));
        Assert.IsFalse(HeartenRules.Triggers(trait, 0.05f));
        Assert.IsFalse(HeartenRules.Triggers(trait, 0.5f));
        Assert.IsFalse(HeartenRules.Triggers(trait, float.NaN));
        Assert.IsFalse(HeartenRules.Triggers(trait, float.PositiveInfinity));
        Assert.IsFalse(HeartenRules.Triggers(trait, -0.01f));
        Assert.IsFalse(HeartenRules.Triggers(trait, 1f));
        Assert.IsFalse(HeartenRules.Triggers(null, 0f));
        Assert.IsFalse(HeartenRules.Triggers(Sample(chance: 0f), 0f));
        Assert.IsFalse(HeartenRules.Triggers(Sample(chance: float.NaN), 0f));
    }

    [TestMethod]
    public void HeartenRules_RemoveCount_SplitsSixtyThirtyTen()
    {
        var trait = Sample();

        Assert.AreEqual(1, HeartenRules.RemoveCount(trait, 0.00f));
        Assert.AreEqual(1, HeartenRules.RemoveCount(trait, 0.59f));
        Assert.AreEqual(2, HeartenRules.RemoveCount(trait, 0.60f));
        Assert.AreEqual(2, HeartenRules.RemoveCount(trait, 0.89f));
        Assert.AreEqual(int.MaxValue, HeartenRules.RemoveCount(trait, 0.90f));
        Assert.AreEqual(int.MaxValue, HeartenRules.RemoveCount(trait, 0.99f));
        Assert.AreEqual(0, HeartenRules.RemoveCount(trait, float.NaN));
        Assert.AreEqual(0, HeartenRules.RemoveCount(trait, -0.1f));
        Assert.AreEqual(0, HeartenRules.RemoveCount(trait, 1f));

        var allOnly = TroopTraitsBuilder.BuildHearten(ValidRow(one: 0f, two: 0f, all: 0.9995f))!;
        Assert.AreEqual(int.MaxValue, HeartenRules.RemoveCount(allOnly, 0.0001f), "a row of all only never clears one");
        Assert.AreEqual(0, HeartenRules.RemoveCount(null, 0.1f));
    }

    [TestMethod]
    public void TraitValidator_Hearten_RejectsBadChanceIntervalReachOrShareSum()
    {
        Assert.IsNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow() }));
        Assert.IsNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(reach: "side") }));

        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(chance: 0f) }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(chance: -0.05f) }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(chance: 1.1f) }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(chance: float.NaN) }));

        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(interval: 0.5f) }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(interval: 121f) }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(interval: float.NaN) }));

        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(reach: "") }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(reach: "army") }));

        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(one: 0.5f, two: 0.3f, all: 0.1f) }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(one: 0.7f, two: 0.3f, all: 0.1f) }));
        Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Hearten = ValidRow(one: -0.1f, two: 0.6f, all: 0.5f) }));
    }

    [TestMethod]
    public void TraitValidator_DynamicProblem_RejectsHearten()
    {
        var problem = TraitValidator.DynamicProblem(new TraitSet { Hearten = ValidRow() });

        Assert.IsNotNull(problem);
        StringAssert.Contains(problem!, nameof(TraitSet.Hearten));
    }

    [TestMethod]
    public void TraitMerge_AndBuilder_ScaleOnlyChanceAndClampToHeartenChanceMax()
    {
        var config = new TroopRolesConfig();
        config.Functions[TroopRoleFunction.Captain] = new TraitSet { Hearten = ValidRow(chance: 0.08f, interval: 30f, reach: "formation") };
        config.Cultures["c"] = new CultureRow { Scale = 2f };
        config.Cultures["huge"] = new CultureRow { Scale = 20f };

        var scaled = Resolver(config).ResolveHero("h", "c", HumanRaceId, isCommander: false).Traits.Hearten!;
        Assert.AreEqual(0.16f, scaled.Chance, Delta, "culture scale multiplies chance");
        Assert.AreEqual(30f, scaled.IntervalSeconds, Delta, "interval never scales");
        Assert.AreEqual(HeartenReach.Formation, scaled.Reach);
        Assert.AreEqual((0.6f, 0.3f, 0.1f), (scaled.OneShare, scaled.TwoShare, scaled.AllShare));

        var clamped = Resolver(config).ResolveHero("h", "huge", HumanRaceId, isCommander: false).Traits.Hearten!;
        Assert.AreEqual(EffectLimits.HeartenChanceMax, clamped.Chance, Delta, "chance clamped to HeartenChanceMax = 0.5");
        Assert.AreEqual(0.5f, EffectLimits.HeartenChanceMax, Delta);
    }

    [TestMethod]
    public void BuildHearten_RejectsNaNNegativeOrInfiniteShares_InsteadOfClampingThem()
    {
        Assert.IsNotNull(TroopTraitsBuilder.BuildHearten(ValidRow()));
        Assert.IsNull(TroopTraitsBuilder.BuildHearten(ValidRow(one: float.NaN, two: 0.5f, all: 0.5f)));
        Assert.IsNull(TroopTraitsBuilder.BuildHearten(ValidRow(one: -1f, two: 1.5f, all: 0.5f)));
        Assert.IsNull(TroopTraitsBuilder.BuildHearten(ValidRow(one: float.PositiveInfinity, two: 0f, all: 0f)));
    }

    [TestMethod]
    public void HasAnyEffect_IsTrueWhenOnlyHeartenIsConfigured()
    {
        var config = new TroopRolesConfig();
        config.Functions[TroopRoleFunction.Commander] = new TraitSet { Hearten = ValidRow(reach: "side") };

        Assert.IsTrue(Resolver(config).HasAnyEffect);
    }

    [TestMethod]
    public void ShippedHeroes_CommanderAndCaptain_ResolveExpectedHeartenTraits()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        var logger = Substitute.For<IModLogger>();
        var provider = new TroopRolesConfigProvider(pathService, logger);
        var config = provider.GetConfig();

        Assert.AreEqual(0, config.SkippedRows);
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        logger.DidNotReceive().LogError(Arg.Any<string>());

        var resolver = new TroopRoleResolver(provider, RaceManager());
        var commander = resolver.ResolveHero("hero_cmd", "gondor", HumanRaceId, isCommander: true).Traits.Hearten!;
        var captain = resolver.ResolveHero("hero_cpt", "gondor", HumanRaceId, isCommander: false).Traits.Hearten!;

        Assert.AreEqual(0.05f, commander.Chance, Delta);
        Assert.AreEqual(30f, commander.IntervalSeconds, Delta);
        Assert.AreEqual(HeartenReach.Side, commander.Reach);
        Assert.AreEqual(0.6f, commander.OneShare, Delta);
        Assert.AreEqual(0.3f, commander.TwoShare, Delta);
        Assert.AreEqual(0.1f, commander.AllShare, Delta);

        Assert.AreEqual(0.08f, captain.Chance, Delta);
        Assert.AreEqual(30f, captain.IntervalSeconds, Delta);
        Assert.AreEqual(HeartenReach.Formation, captain.Reach);
        Assert.AreEqual(0.6f, captain.OneShare, Delta);
        Assert.AreEqual(0.3f, captain.TwoShare, Delta);
        Assert.AreEqual(0.1f, captain.AllShare, Delta);
    }
}
