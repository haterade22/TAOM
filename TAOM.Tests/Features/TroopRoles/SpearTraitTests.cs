using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The two spear traits of #1652 slice 10 in the layers that handle a trait row: the attacker's <c>setSpear</c> and <c>reach</c>. The validator (ranges), the
// loader (static entries may carry them, dynamic ones may not), the merge, the builder and the resolver. TraitSetCompletenessTests checks that no layer
// forgets either; these check what each layer does with them. None of them reads the shipped file.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SpearTraitTests
{
    private const float Delta = 0.0001f;
    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesSpear_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _sut = new TroopRolesConfigProvider(pathService, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private TroopRolesConfig Load(string json)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), json);
        return _sut.GetConfig();
    }

    private TroopRolesConfig LoadFunction(string traits) => Load("{ \"functions\": { \"spear\": { " + traits + " } } }");

    private static TraitSet Set(float mounted, float chance, float maxOwn = 0.5f, float minClosing = 3f) =>
        new TraitSet { SetSpear = new SetSpearRow { MountedPercent = mounted, RearChance = chance, MaxOwnSpeed = maxOwn, MinClosingSpeed = minClosing } };

    private static TraitSet Reach(float penetration, float nonTip) =>
        new TraitSet { Reach = new ReachRow { KnockbackPenetration = penetration, NonTipPercent = nonTip } };

    // ---- setSpear: the loader ----

    [TestMethod]
    public void SetSpear_OnAFunctionRow_LoadsWithTheDefaultSpeedsWhenTheyAreNotNamed()
    {
        var config = LoadFunction("\"setSpear\": { \"mountedPercent\": 40, \"rearChance\": 0.35 }");

        Assert.AreEqual(0, config.SkippedRows);
        var row = config.Functions[TroopRoleFunction.Spear].SetSpear!;
        Assert.AreEqual(40f, row.MountedPercent, Delta);
        Assert.AreEqual(0.35f, row.RearChance, Delta);
        Assert.AreEqual(0.5f, row.MaxOwnSpeed, Delta, "still means under half a metre a second unless the row says otherwise");
        Assert.AreEqual(3f, row.MinClosingSpeed, Delta, "charging means three metres a second unless the row says otherwise");
    }

    [TestMethod]
    public void SetSpear_WithAllFourMembers_LoadsThem()
    {
        var config = LoadFunction("\"setSpear\": { \"mountedPercent\": 25, \"rearChance\": 0.2, \"maxOwnSpeed\": 1.5, \"minClosingSpeed\": 6 }");

        var row = config.Functions[TroopRoleFunction.Spear].SetSpear!;
        Assert.AreEqual(1.5f, row.MaxOwnSpeed, Delta);
        Assert.AreEqual(6f, row.MinClosingSpeed, Delta);
    }

    [DataTestMethod]
    [DataRow("1", "0", "0", "0")]
    [DataRow("300", "1", "20", "20")]
    public void SetSpear_AtTheEdgesOfItsRanges_Loads(string mounted, string chance, string maxOwn, string minClosing)
    {
        var config = LoadFunction("\"setSpear\": { \"mountedPercent\": " + mounted + ", \"rearChance\": " + chance + ", \"maxOwnSpeed\": " + maxOwn + ", \"minClosingSpeed\": " + minClosing + " }");

        Assert.AreEqual(0, config.SkippedRows);
    }

    [DataTestMethod]
    [DataRow("mountedPercent", "0.9")]
    [DataRow("mountedPercent", "0")]
    [DataRow("mountedPercent", "300.1")]
    [DataRow("mountedPercent", "-5")]
    [DataRow("mountedPercent", "NaN")]
    [DataRow("mountedPercent", "Infinity")]
    [DataRow("rearChance", "-0.1")]
    [DataRow("rearChance", "1.1")]
    [DataRow("rearChance", "NaN")]
    [DataRow("rearChance", "Infinity")]
    [DataRow("maxOwnSpeed", "-1")]
    [DataRow("maxOwnSpeed", "20.1")]
    [DataRow("maxOwnSpeed", "NaN")]
    [DataRow("maxOwnSpeed", "Infinity")]
    [DataRow("minClosingSpeed", "-1")]
    [DataRow("minClosingSpeed", "20.1")]
    [DataRow("minClosingSpeed", "NaN")]
    [DataRow("minClosingSpeed", "Infinity")]
    public void SetSpear_AMemberOutOfRangeOrNotANumber_SkipsTheRow(string member, string value)
    {
        var members = new Dictionary<string, string> { ["mountedPercent"] = "40", ["rearChance"] = "0.35", ["maxOwnSpeed"] = "0.5", ["minClosingSpeed"] = "3" };
        members[member] = value;
        var config = LoadFunction("\"setSpear\": { \"mountedPercent\": " + members["mountedPercent"] + ", \"rearChance\": " + members["rearChance"]
            + ", \"maxOwnSpeed\": " + members["maxOwnSpeed"] + ", \"minClosingSpeed\": " + members["minClosingSpeed"] + " }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Spear));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("setSpear." + member)));
    }

    [TestMethod]
    public void SetSpear_AMissingMountedPercent_SkipsTheRow_ARowOfOnlyARearChanceIsNotOne()
    {
        Assert.AreEqual(1, LoadFunction("\"setSpear\": { \"rearChance\": 0.3 }").SkippedRows);
    }

    [TestMethod]
    public void SetSpear_AMemberItDoesNotKnow_SkipsTheRow()
    {
        Assert.AreEqual(1, LoadFunction("\"setSpear\": { \"mountedPercent\": 40, \"rearChance\": 0.3, \"braced\": true }").SkippedRows);
    }

    [TestMethod]
    public void SetSpear_OnAWeightRow_ARaceRow_AndAnOverride_Loads()
    {
        var config = Load("{ \"weights\": { \"heavy\": { \"setSpear\": { \"mountedPercent\": 10, \"rearChance\": 0.1 } } },"
            + " \"races\": { \"orc\": { \"setSpear\": { \"mountedPercent\": 20, \"rearChance\": 0.2 } } },"
            + " \"overrides\": { \"some_troop\": { \"traits\": { \"setSpear\": { \"mountedPercent\": 30, \"rearChance\": 0.3 } } } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(10f, config.Weights[TroopRoleWeight.Heavy].SetSpear!.MountedPercent, Delta);
        Assert.AreEqual(20f, config.Races["orc"].SetSpear!.MountedPercent, Delta);
        Assert.AreEqual(30f, config.TraitOverrides["some_troop"].SetSpear!.MountedPercent, Delta);
    }

    [TestMethod]
    public void SetSpear_InAStaticConditionalEntry_OfAFunctionAndOfACulture_Loads()
    {
        var config = Load("{ \"functions\": { \"spear\": { \"conditional\": [ { \"when\": { \"ground\": \"plain\" }, \"traits\": { \"setSpear\": { \"mountedPercent\": 15, \"rearChance\": 0.1 } } } ] } },"
            + " \"cultures\": { \"c\": { \"conditional\": [ { \"when\": { \"light\": \"night\" }, \"functions\": [ \"spear\" ], \"traits\": { \"setSpear\": { \"mountedPercent\": 5, \"rearChance\": 0.5 } } } ] } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(15f, config.FunctionConditionals[TroopRoleFunction.Spear][0].Traits.SetSpear!.MountedPercent, Delta);
        Assert.AreEqual(0.5f, config.CultureConditionals["c"][0].Traits.SetSpear!.RearChance, Delta);
    }

    [TestMethod]
    public void SetSpear_InADynamicConditionalEntry_SkipsThatEntryWithAWarning_AndKeepsTheRow()
    {
        var config = Load("{ \"functions\": { \"spear\": { \"missileWard\": { \"chance\": 0.1 }, \"conditional\": [ { \"when\": { \"outnumbered\": 2 }, \"traits\": { \"setSpear\": { \"mountedPercent\": 15, \"rearChance\": 0.1 } } } ] } } }");

        Assert.AreEqual(1, config.SkippedRows, "a skipped entry counts as one skipped row");
        Assert.IsTrue(config.Functions.ContainsKey(TroopRoleFunction.Spear), "the row itself still loads");
        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Spear));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("SetSpear") && s.Contains("dynamic")));
    }

    // ---- reach: the loader ----

    [TestMethod]
    public void Reach_OnAFunctionRow_Loads()
    {
        var config = LoadFunction("\"reach\": { \"knockbackPenetration\": 0.08, \"nonTipPercent\": 100 }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(0.08f, config.Functions[TroopRoleFunction.Spear].Reach!.KnockbackPenetration, Delta);
        Assert.AreEqual(100f, config.Functions[TroopRoleFunction.Spear].Reach!.NonTipPercent, Delta);
    }

    [TestMethod]
    public void Reach_OneMemberAlone_Loads_TheOtherIsZero()
    {
        var config = LoadFunction("\"reach\": { \"nonTipPercent\": 50 }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(0f, config.Functions[TroopRoleFunction.Spear].Reach!.KnockbackPenetration, Delta);
    }

    [DataTestMethod]
    [DataRow("0", "0")]
    [DataRow("1", "500")]
    public void Reach_AtTheEdgesOfItsRanges_Loads(string penetration, string nonTip)
    {
        Assert.AreEqual(0, LoadFunction("\"reach\": { \"knockbackPenetration\": " + penetration + ", \"nonTipPercent\": " + nonTip + " }").SkippedRows);
    }

    [DataTestMethod]
    [DataRow("knockbackPenetration", "-0.01")]
    [DataRow("knockbackPenetration", "1.01")]
    [DataRow("knockbackPenetration", "NaN")]
    [DataRow("knockbackPenetration", "Infinity")]
    [DataRow("nonTipPercent", "-1")]
    [DataRow("nonTipPercent", "500.1")]
    [DataRow("nonTipPercent", "NaN")]
    [DataRow("nonTipPercent", "Infinity")]
    public void Reach_AMemberOutOfRangeOrNotANumber_SkipsTheRow(string member, string value)
    {
        var config = LoadFunction("\"reach\": { \"" + member + "\": " + value + " }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Spear));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("reach." + member)));
    }

    [TestMethod]
    public void Reach_AMemberItDoesNotKnow_SkipsTheRow()
    {
        Assert.AreEqual(1, LoadFunction("\"reach\": { \"knockbackPenetration\": 0.1, \"stagger\": 4 }").SkippedRows);
    }

    [TestMethod]
    public void Reach_InAStaticConditionalEntry_Loads()
    {
        var config = Load("{ \"functions\": { \"spear\": { \"conditional\": [ { \"when\": { \"siege\": true }, \"traits\": { \"reach\": { \"knockbackPenetration\": 0.2 } } } ] } } }");

        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void Reach_InADynamicConditionalEntry_SkipsThatEntryWithAWarning_AndKeepsTheRow()
    {
        var config = Load("{ \"functions\": { \"spear\": { \"missileWard\": { \"chance\": 0.1 }, \"conditional\": [ { \"when\": { \"still\": true }, \"traits\": { \"reach\": { \"knockbackPenetration\": 0.2 } } } ] } } }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsTrue(config.Functions.ContainsKey(TroopRoleFunction.Spear));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("Reach") && s.Contains("dynamic")));
    }

    [TestMethod]
    public void BothTraits_AreRefusedByTheDynamicCheck_ItIsBakedOnly()
    {
        Assert.IsNotNull(TraitValidator.DynamicProblem(Set(40f, 0.3f)));
        Assert.IsNotNull(TraitValidator.DynamicProblem(Reach(0.1f, 0f)));
    }

    // ---- the merge ----

    [TestMethod]
    public void Combine_SetSpearOfTwoRows_AddsTheScaledPercentAndChance_AndTakesTheSecondRowsSpeeds()
    {
        var merged = TraitMerge.Combine(Set(10f, 0.1f, 0.4f, 2f), 2f, Set(20f, 0.2f, 0.9f, 5f), 3f).SetSpear!;

        Assert.AreEqual(80f, merged.MountedPercent, Delta, "10 x 2 + 20 x 3");
        Assert.AreEqual(0.8f, merged.RearChance, Delta, "0.1 x 2 + 0.2 x 3");
        Assert.AreEqual(0.9f, merged.MaxOwnSpeed, Delta, "the function row is the second side: its speeds stand");
        Assert.AreEqual(5f, merged.MinClosingSpeed, Delta);
    }

    [TestMethod]
    public void Combine_SetSpearOfOneRow_KeepsItsSpeedsWhicheverSideItIsOn()
    {
        var onlyFirst = TraitMerge.Combine(Set(10f, 0.1f, 0.4f, 2f), 1f, null, 1f).SetSpear!;
        var onlySecond = TraitMerge.Combine(null, 1f, Set(10f, 0.1f, 0.4f, 2f), 1f).SetSpear!;

        Assert.AreEqual(0.4f, onlyFirst.MaxOwnSpeed, Delta);
        Assert.AreEqual(2f, onlyFirst.MinClosingSpeed, Delta);
        Assert.AreEqual(0.4f, onlySecond.MaxOwnSpeed, Delta);
        Assert.AreEqual(2f, onlySecond.MinClosingSpeed, Delta);
    }

    [TestMethod]
    public void Combine_ReachOfTwoRows_AddsTheScaledPenetrationAndPercent()
    {
        var merged = TraitMerge.Combine(Reach(0.05f, 20f), 1.5f, Reach(0.1f, 50f), 2f).Reach!;

        Assert.AreEqual(0.275f, merged.KnockbackPenetration, Delta, "0.05 x 1.5 + 0.1 x 2");
        Assert.AreEqual(130f, merged.NonTipPercent, Delta, "20 x 1.5 + 50 x 2");
    }

    [TestMethod]
    public void Replace_AnOverrideThatNamesATrait_ReplacesTheBasesWhole_AndOneThatDoesNotLeavesIt()
    {
        var replaced = TraitMerge.Replace(Set(10f, 0.1f, 0.4f, 2f), Set(50f, 0.5f, 1f, 4f)).SetSpear!;
        var kept = TraitMerge.Replace(Set(10f, 0.1f), Reach(0.1f, 0f));

        Assert.AreEqual(50f, replaced.MountedPercent, Delta);
        Assert.AreEqual(4f, replaced.MinClosingSpeed, Delta);
        Assert.AreEqual(10f, kept.SetSpear!.MountedPercent, Delta);
        Assert.AreEqual(0.1f, kept.Reach!.KnockbackPenetration, Delta);
    }

    // ---- the builder ----

    [TestMethod]
    public void Build_SetSpear_BecomesAnAttackerTrait()
    {
        var traits = TroopTraitsBuilder.Build(Set(40f, 0.35f, 0.5f, 3f), NoRaces);

        Assert.AreEqual(40f, traits.SetSpear!.MountedPercent, Delta);
        Assert.AreEqual(0.35f, traits.SetSpear.RearChance, Delta);
        Assert.AreEqual(0.5f, traits.SetSpear.MaxOwnSpeed, Delta);
        Assert.AreEqual(3f, traits.SetSpear.MinClosingSpeed, Delta);
        Assert.IsTrue(traits.HasAttackerTraits, "the damage path must be entered for a setSpear holder");
        Assert.IsFalse(traits.IsEmpty);
    }

    [TestMethod]
    public void Build_SetSpearPastItsRanges_IsHeldToThem()
    {
        var traits = TroopTraitsBuilder.Build(Set(900f, 4f, 99f, 99f), NoRaces);

        Assert.AreEqual(300f, traits.SetSpear!.MountedPercent, Delta);
        Assert.AreEqual(1f, traits.SetSpear.RearChance, Delta, "chances add and clamp to one");
        Assert.AreEqual(20f, traits.SetSpear.MaxOwnSpeed, Delta);
        Assert.AreEqual(20f, traits.SetSpear.MinClosingSpeed, Delta);
    }

    [TestMethod]
    public void Build_SetSpearWithSpeedsThatAreNotNumbers_FallsBackToTheDefaults()
    {
        var traits = TroopTraitsBuilder.Build(Set(40f, 0.3f, float.NaN, float.NaN), NoRaces);

        Assert.AreEqual(0.5f, traits.SetSpear!.MaxOwnSpeed, Delta);
        Assert.AreEqual(3f, traits.SetSpear.MinClosingSpeed, Delta);
    }

    [TestMethod]
    public void Build_SetSpearThatComesToNothing_BuildsNoTrait()
    {
        Assert.IsNull(TroopTraitsBuilder.Build(Set(0f, 0f), NoRaces).SetSpear);
        Assert.IsNull(TroopTraitsBuilder.Build(Set(float.NaN, float.NaN), NoRaces).SetSpear);
        Assert.IsNull(TroopTraitsBuilder.Build(Set(-5f, -1f), NoRaces).SetSpear);
    }

    [TestMethod]
    public void Build_SetSpearOfARearChanceAlone_StillBuilds()
    {
        var traits = TroopTraitsBuilder.Build(Set(0f, 0.4f), NoRaces);

        Assert.AreEqual(0.4f, traits.SetSpear!.RearChance, Delta);
        Assert.AreEqual(0f, traits.SetSpear.MountedPercent, Delta);
    }

    [TestMethod]
    public void Build_ReachWithANonTipPercent_EntersTheDamagePath()
    {
        var traits = TroopTraitsBuilder.Build(Reach(0.08f, 100f), NoRaces);

        Assert.AreEqual(0.08f, traits.Reach!.KnockbackPenetration, Delta);
        Assert.AreEqual(100f, traits.Reach.NonTipPercent, Delta);
        Assert.IsTrue(traits.HasAttackerTraits);
    }

    [TestMethod]
    public void Build_ReachOfAPenetrationAlone_HasATraitButNeverEntersTheDamagePath()
    {
        var traits = TroopTraitsBuilder.Build(Reach(0.08f, 0f), NoRaces);

        Assert.AreEqual(0.08f, traits.Reach!.KnockbackPenetration, Delta);
        Assert.IsFalse(traits.HasAttackerTraits, "a penetration is read by the knock-back seam, not by ScaleDamage");
        Assert.IsFalse(traits.IsEmpty, "the profile is not empty: the knock-back seam reads it");
    }

    [TestMethod]
    public void Build_ReachPastItsRanges_IsHeldToThem()
    {
        var traits = TroopTraitsBuilder.Build(Reach(7f, 9000f), NoRaces);

        Assert.AreEqual(1f, traits.Reach!.KnockbackPenetration, Delta);
        Assert.AreEqual(500f, traits.Reach.NonTipPercent, Delta);
    }

    [TestMethod]
    public void Build_ReachThatComesToNothing_BuildsNoTrait()
    {
        Assert.IsNull(TroopTraitsBuilder.Build(Reach(0f, 0f), NoRaces).Reach);
        Assert.IsNull(TroopTraitsBuilder.Build(Reach(float.NaN, float.NaN), NoRaces).Reach);
        Assert.IsNull(TroopTraitsBuilder.Build(Reach(-1f, -1f), NoRaces).Reach);
    }

    // ---- the resolver ----

    [TestMethod]
    public void Resolve_CultureScale_MultipliesThePercentsAndChancesOfAFunctionRow_NeverItsSpeeds()
    {
        var config = OneTroop("pikeman", TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Functions[TroopRoleFunction.Spear] = new TraitSet
        {
            SetSpear = new SetSpearRow { MountedPercent = 40f, RearChance = 0.2f, MaxOwnSpeed = 0.6f, MinClosingSpeed = 4f },
            Reach = new ReachRow { KnockbackPenetration = 0.05f, NonTipPercent = 40f },
        };
        config.Cultures["c"] = new CultureRow { Scale = 1.5f };

        var traits = Resolver(config).Resolve("pikeman", "c", null).Traits;

        Assert.AreEqual(60f, traits.SetSpear!.MountedPercent, Delta);
        Assert.AreEqual(0.3f, traits.SetSpear.RearChance, Delta);
        Assert.AreEqual(0.6f, traits.SetSpear.MaxOwnSpeed, Delta);
        Assert.AreEqual(4f, traits.SetSpear.MinClosingSpeed, Delta);
        Assert.AreEqual(0.075f, traits.Reach!.KnockbackPenetration, Delta);
        Assert.AreEqual(60f, traits.Reach.NonTipPercent, Delta);
    }

    [TestMethod]
    public void Resolve_AStaticEntryWhoseConditionHolds_AddsItsSpearTraitsToTheRows()
    {
        var config = OneTroop("pikeman", TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Functions[TroopRoleFunction.Spear] = Set(40f, 0.2f);
        config.FunctionConditionals[TroopRoleFunction.Spear] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Light = LightCondition.Night }, Set(10f, 0.1f, 0.9f, 5f), null),
        };
        var night = new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);

        var inTheDark = Resolver(config).Resolve("pikeman", null, null, in night).Traits.SetSpear!;
        var byDay = Resolver(config).Resolve("pikeman", null, null).Traits.SetSpear!;

        Assert.AreEqual(50f, inTheDark.MountedPercent, Delta);
        Assert.AreEqual(0.3f, inTheDark.RearChance, Delta);
        Assert.AreEqual(0.9f, inTheDark.MaxOwnSpeed, Delta, "the entry is the later layer, so its speeds stand");
        Assert.AreEqual(40f, byDay.MountedPercent, Delta, "no mission conditions, no conditional entry");
    }

    [TestMethod]
    public void Resolve_AnOverrideThatNamesReach_ReplacesTheRowsReachWhole()
    {
        var config = OneTroop("pikeman", TroopRoleWeight.Medium, TroopRoleFunction.Spear);
        config.Functions[TroopRoleFunction.Spear] = Reach(0.05f, 40f);
        config.TraitOverrides["pikeman"] = Reach(0.2f, 0f);

        var reach = Resolver(config).Resolve("pikeman", null, null).Traits.Reach!;

        Assert.AreEqual(0.2f, reach.KnockbackPenetration, Delta);
        Assert.AreEqual(0f, reach.NonTipPercent, Delta);
    }
}
