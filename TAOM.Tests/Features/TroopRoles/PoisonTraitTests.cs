using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The two poison fields of #1652 slice 9 in the layers that handle a trait row: the attacker's <c>poison { damagePerSecond, seconds }</c> and the victim's
// <c>resist.poisonPercent</c>. The validator (ranges), the loader (static entries may carry them, dynamic ones may not), the merge, the builder and the
// resolver. TraitSetCompletenessTests checks that no layer forgets either; these check what each layer does with them.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class PoisonTraitTests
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
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesPoison_" + Path.GetRandomFileName());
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

    private TroopRolesConfig LoadFunction(string traits) => Load("{ \"functions\": { \"bowman\": { " + traits + " } } }");

    private static TraitSet Poison(float dps, float seconds) => new TraitSet { Poison = new PoisonRow { DamagePerSecond = dps, Seconds = seconds } };

    private static TraitSet PoisonBlade(float dps, float seconds) => new TraitSet { PoisonBlade = new PoisonRow { DamagePerSecond = dps, Seconds = seconds } };

    private static TraitSet PoisonResist(float percent) => new TraitSet { Resist = new ResistRow { PoisonPercent = percent } };

    // ---- the attacker's trait ----

    [TestMethod]
    public void Poison_OnAFunctionRow_Loads()
    {
        var config = LoadFunction("\"poison\": { \"damagePerSecond\": 2.5, \"seconds\": 10 }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(2.5f, config.Functions[TroopRoleFunction.Bowman].Poison!.DamagePerSecond, Delta);
        Assert.AreEqual(10f, config.Functions[TroopRoleFunction.Bowman].Poison!.Seconds, Delta);
    }

    [TestMethod]
    public void Poison_AtTheEdgesOfItsRange_Loads()
    {
        Assert.AreEqual(0, LoadFunction("\"poison\": { \"damagePerSecond\": 0.1, \"seconds\": 1 }").SkippedRows);
        Cleanup();
        Setup();
        Assert.AreEqual(0, LoadFunction("\"poison\": { \"damagePerSecond\": 20, \"seconds\": 60 }").SkippedRows);
    }

    [DataTestMethod]
    [DataRow("0", "10")]
    [DataRow("0.09", "10")]
    [DataRow("20.1", "10")]
    [DataRow("-1", "10")]
    [DataRow("NaN", "10")]
    [DataRow("Infinity", "10")]
    [DataRow("2", "0")]
    [DataRow("2", "0.9")]
    [DataRow("2", "60.1")]
    [DataRow("2", "-5")]
    [DataRow("2", "NaN")]
    [DataRow("2", "Infinity")]
    public void Poison_OutOfRangeOrNotANumber_SkipsTheRow(string dps, string seconds)
    {
        var config = LoadFunction("\"poison\": { \"damagePerSecond\": " + dps + ", \"seconds\": " + seconds + " }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Bowman));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("poison")));
    }

    [DataTestMethod]
    [DataRow("\"poison\": { \"seconds\": 10 }")]
    [DataRow("\"poison\": { \"damagePerSecond\": 2 }")]
    [DataRow("\"poison\": { }")]
    public void Poison_AMissingField_SkipsTheRow(string traits)
    {
        Assert.AreEqual(1, LoadFunction(traits).SkippedRows);
    }

    [TestMethod]
    public void Poison_AMemberItDoesNotKnow_SkipsTheRow()
    {
        Assert.AreEqual(1, LoadFunction("\"poison\": { \"damagePerSecond\": 2, \"seconds\": 10, \"slow\": 5 }").SkippedRows);
    }

    [TestMethod]
    public void Poison_InAStaticConditionalEntry_Loads()
    {
        var config = Load("{ \"functions\": { \"bowman\": { \"conditional\": [ { \"when\": { \"light\": \"night\" }, \"traits\": { \"poison\": { \"damagePerSecond\": 3, \"seconds\": 8 } } } ] } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(3f, config.FunctionConditionals[TroopRoleFunction.Bowman][0].Traits.Poison!.DamagePerSecond, Delta);
    }

    [TestMethod]
    public void Poison_InADynamicConditionalEntry_SkipsThatEntryAndKeepsTheRow()
    {
        var config = Load("{ \"functions\": { \"bowman\": { \"missileWard\": { \"chance\": 0.1 }, \"conditional\": [ { \"when\": { \"outnumbered\": 2 }, \"traits\": { \"poison\": { \"damagePerSecond\": 3, \"seconds\": 8 } } } ] } } }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsTrue(config.Functions.ContainsKey(TroopRoleFunction.Bowman), "the row itself still loads");
        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Bowman));
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("Poison") && s.Contains("dynamic")));
    }

    [TestMethod]
    public void Poison_ItIsAnAttackerTrait_AMightRuleBesideItIsStillFineInADynamicEntry()
    {
        Assert.IsNull(TraitValidator.DynamicProblem(new TraitSet { Might = new MightRow { MissilePercent = 10f } }));
        Assert.IsNotNull(TraitValidator.DynamicProblem(Poison(2f, 10f)));
    }

    // ---- the victim's resist.poisonPercent ----

    [TestMethod]
    public void PoisonPercent_OnAFunctionRow_Loads()
    {
        var config = LoadFunction("\"resist\": { \"poisonPercent\": 40 }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(40f, config.Functions[TroopRoleFunction.Bowman].Resist!.PoisonPercent, Delta);
    }

    [DataTestMethod]
    [DataRow("-300", true)]
    [DataRow("90", true)]
    [DataRow("0", true)]
    [DataRow("91", false)]
    [DataRow("-301", false)]
    [DataRow("1000", false)]
    [DataRow("NaN", false)]
    [DataRow("Infinity", false)]
    public void PoisonPercent_TheDamagePercentRange_AppliesToItToo(string value, bool loads)
    {
        var config = LoadFunction("\"resist\": { \"poisonPercent\": " + value + " }");

        Assert.AreEqual(loads ? 0 : 1, config.SkippedRows);
    }

    [TestMethod]
    public void PoisonPercent_OnARacesRow_Loads_ItHasNoOtherHome()
    {
        var config = Load("{ \"races\": { \"troll\": { \"resist\": { \"poisonPercent\": 60 } } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(60f, config.Races["troll"].Resist!.PoisonPercent, Delta);
        Assert.IsNull(TraitValidator.Problem(PoisonResist(60f), raceRow: true));
    }

    [TestMethod]
    public void PoisonPercent_InAStaticConditionalEntry_Loads()
    {
        var config = Load("{ \"functions\": { \"bowman\": { \"conditional\": [ { \"when\": { \"siege\": true }, \"traits\": { \"resist\": { \"poisonPercent\": 25 } } } ] } } }");

        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void PoisonPercent_InADynamicConditionalEntry_SkipsThatEntry_ItIsBakedOnly()
    {
        var config = Load("{ \"functions\": { \"bowman\": { \"conditional\": [ { \"when\": { \"outnumbered\": 2 }, \"traits\": { \"resist\": { \"cutPercent\": 10, \"poisonPercent\": 25 } } } ] } } }");

        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("poisonPercent")));
    }

    // ---- merge, builder and resolver ----

    [TestMethod]
    public void Combine_PoisonOfTwoRows_AddsTheScaledRatesAndKeepsTheLongerTime()
    {
        var merged = TraitMerge.Combine(Poison(2f, 10f), 1.5f, Poison(1f, 30f), 2f).Poison!;

        Assert.AreEqual(5f, merged.DamagePerSecond, Delta, "2 x 1.5 + 1 x 2");
        Assert.AreEqual(30f, merged.Seconds, Delta, "time is never scaled");
    }

    [TestMethod]
    public void Combine_PoisonPercentOfTwoRows_AddsTheScaledPercents()
    {
        var merged = TraitMerge.Combine(PoisonResist(10f), 2f, PoisonResist(5f), 1f).Resist!;

        Assert.AreEqual(25f, merged.PoisonPercent, Delta);
    }

    [TestMethod]
    public void Replace_APoisonOverride_ReplacesTheBasesWhole()
    {
        var replaced = TraitMerge.Replace(Poison(2f, 10f), Poison(7f, 4f)).Poison!;

        Assert.AreEqual(7f, replaced.DamagePerSecond, Delta);
        Assert.AreEqual(4f, replaced.Seconds, Delta);
    }

    [TestMethod]
    public void Build_Poison_BecomesATraitThatHasNoPlaceInTheDamagePath()
    {
        var traits = TroopTraitsBuilder.Build(Poison(2f, 10f), NoRaces);

        Assert.AreEqual(2f, traits.Poison!.Step, Delta);
        Assert.AreEqual(2f, traits.Poison.Cap, Delta, "a poison never stacks: step equals cap");
        Assert.AreEqual(10f, traits.Poison.Seconds, Delta);
        Assert.IsTrue(traits.HasPoison);
        Assert.IsFalse(traits.HasAttackerTraits, "a poisoner with nothing else never enters ScaleDamage");
        Assert.IsFalse(traits.IsEmpty);
        Assert.IsFalse(traits.HasMeleeEffect, "missile poison is not a melee effect");
    }

    [TestMethod]
    public void Build_PoisonScaledPastTheTop_IsHeldToTheTopOfTheRange()
    {
        var traits = TroopTraitsBuilder.Build(Poison(25f, 90f), NoRaces);

        Assert.AreEqual(20f, traits.Poison!.Step, Delta);
        Assert.AreEqual(20f, traits.Poison.Cap, Delta);
        Assert.AreEqual(60f, traits.Poison.Seconds, Delta);
    }

    [TestMethod]
    public void Build_PoisonScaledToNothing_BuildsNoTrait()
    {
        foreach (var dps in new[] { 0f, -1f, float.NaN })
            Assert.IsNull(TroopTraitsBuilder.Build(Poison(dps, 10f), NoRaces).Poison, "dps " + dps);
    }

    [TestMethod]
    public void Build_PoisonPercent_ReachesTheTraitsAndIsAHomeOfItsOwn()
    {
        var traits = TroopTraitsBuilder.Build(PoisonResist(40f), NoRaces);

        Assert.AreEqual(40f, traits.PoisonPercent, Delta);
        Assert.IsFalse(traits.IsEmpty, "a troop with only a poison resistance has a profile");
        Assert.IsNull(traits.Resist, "the damage path is not entered for it");
        Assert.IsFalse(traits.HasVictimTraits);
    }

    [TestMethod]
    public void Build_PoisonPercentSumBeyondTheRange_IsHeldToIt()
    {
        Assert.AreEqual(90f, TroopTraitsBuilder.Build(PoisonResist(500f), NoRaces).PoisonPercent, Delta);
        Assert.AreEqual(-300f, TroopTraitsBuilder.Build(PoisonResist(-500f), NoRaces).PoisonPercent, Delta);
        Assert.AreEqual(0f, TroopTraitsBuilder.Build(PoisonResist(float.NaN), NoRaces).PoisonPercent, "not a number counts as zero");
    }

    [TestMethod]
    public void Resolve_CultureScale_MultipliesTheRateOfAFunctionRowButNotItsTime()
    {
        var config = OneTroop("archer", TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Functions[TroopRoleFunction.Bowman] = Poison(2f, 10f);
        config.Cultures["c"] = new CultureRow { Scale = 1.5f };

        var poison = Resolver(config).Resolve("archer", "c", null).Traits.Poison!;

        Assert.AreEqual(3f, poison.Step, Delta);
        Assert.AreEqual(3f, poison.Cap, Delta);
        Assert.AreEqual(10f, poison.Seconds, Delta);
    }

    [TestMethod]
    public void Resolve_AStaticEntryWhoseConditionHolds_AddsItsPoisonToTheRows()
    {
        var config = OneTroop("archer", TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        config.Functions[TroopRoleFunction.Bowman] = Poison(2f, 10f);
        config.FunctionConditionals[TroopRoleFunction.Bowman] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Light = LightCondition.Night }, Poison(1f, 20f), null),
        };
        var night = new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);

        var inTheDark = Resolver(config).Resolve("archer", null, null, in night).Traits.Poison!;
        var byDay = Resolver(config).Resolve("archer", null, null).Traits.Poison!;

        Assert.AreEqual(3f, inTheDark.Step, Delta);
        Assert.AreEqual(3f, inTheDark.Cap, Delta);
        Assert.AreEqual(20f, inTheDark.Seconds, Delta);
        Assert.AreEqual(2f, byDay.Step, Delta, "no mission conditions, no conditional entry");
    }

    // ---- poisonBlade: validation, merge, override, build, tier and HasAnyEffect ----

    [TestMethod]
    public void PoisonBlade_LoadsValidatesAndRefusesOutOfRangeOrDynamic()
    {
        var ok = LoadFunction("\"poisonBlade\": { \"damagePerSecond\": 1.5, \"seconds\": 8 }");
        Assert.AreEqual(0, ok.SkippedRows);
        Assert.AreEqual(1.5f, ok.Functions[TroopRoleFunction.Bowman].PoisonBlade!.DamagePerSecond, Delta);
        Assert.AreEqual(8f, ok.Functions[TroopRoleFunction.Bowman].PoisonBlade!.Seconds, Delta);

        Cleanup();
        Setup();
        var bad = LoadFunction("\"poisonBlade\": { \"damagePerSecond\": 0, \"seconds\": 8 }");
        Assert.AreEqual(1, bad.SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("poisonBlade")));

        Cleanup();
        Setup();
        var badTime = LoadFunction("\"poisonBlade\": { \"damagePerSecond\": 1.5, \"seconds\": 61 }");
        Assert.AreEqual(1, badTime.SkippedRows);

        Assert.IsNotNull(TraitValidator.DynamicProblem(PoisonBlade(1.5f, 8f)));
    }

    [TestMethod]
    public void PoisonBlade_CombineReplaceBuildAndTierScale_MatchPoison_AndSetHasMeleeEffect()
    {
        var merged = TraitMerge.Combine(PoisonBlade(1.5f, 8f), 1.5f, PoisonBlade(1f, 12f), 2f).PoisonBlade!;
        Assert.AreEqual(4.25f, merged.DamagePerSecond, Delta);
        Assert.AreEqual(12f, merged.Seconds, Delta);

        var replaced = TraitMerge.Replace(PoisonBlade(1.5f, 8f), PoisonBlade(3f, 5f)).PoisonBlade!;
        Assert.AreEqual(3f, replaced.DamagePerSecond, Delta);
        Assert.AreEqual(5f, replaced.Seconds, Delta);

        var built = TroopTraitsBuilder.Build(PoisonBlade(1.5f, 8f), NoRaces);
        Assert.AreEqual((1.5f, 1.5f, 8f), (built.PoisonBlade!.Step, built.PoisonBlade.Cap, built.PoisonBlade.Seconds));
        Assert.IsTrue(built.HasMeleeEffect);
        Assert.IsFalse(built.HasAttackerTraits);
        Assert.IsFalse(built.IsEmpty);

        var config = OneTroop("blade", TroopRoleWeight.Medium, TroopRoleFunction.Shock);
        config.Functions[TroopRoleFunction.Shock] = PoisonBlade(1.5f, 8f);
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        config.Cultures["c"] = new CultureRow
        {
            Specialties = new SpecialtyRow(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Shock] = TroopRoleTier.Legendary }, new Dictionary<TroopRoleWeight, TroopRoleTier>()),
        };
        var scaled = Resolver(config).Resolve("blade", "c", null).Traits.PoisonBlade!;
        Assert.AreEqual((2.25f, 2.25f, 8f), (scaled.Step, scaled.Cap, scaled.Seconds));
    }

    [TestMethod]
    public void Resolver_HasAnyEffect_IsTrueForPoisonOrPoisonBladeAlone()
    {
        var missileOnly = OneTroop("a", TroopRoleWeight.Medium, TroopRoleFunction.Bowman);
        missileOnly.Functions[TroopRoleFunction.Bowman] = Poison(1.5f, 8f);
        Assert.IsTrue(Resolver(missileOnly).HasAnyEffect);

        var bladeOnly = OneTroop("b", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        bladeOnly.Functions[TroopRoleFunction.Line] = PoisonBlade(1.5f, 8f);
        Assert.IsTrue(Resolver(bladeOnly).HasAnyEffect);

        Assert.IsFalse(Resolver(OneTroop("c", TroopRoleWeight.Medium, TroopRoleFunction.Line)).HasAnyEffect);
    }
}
