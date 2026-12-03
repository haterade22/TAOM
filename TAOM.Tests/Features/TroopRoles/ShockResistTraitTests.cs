using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

// The five resistances of #1652 slice 4 on the resist row (knockdown, knock-back, dismount, stagger, fear) in the layers that handle a trait
// row: the validator (one range, one owner for each value), the loader (a races row, a dynamic entry), the merge, the builder and the
// resolver. TraitSetCompletenessTests checks that no layer forgets a field; these check what each layer does with them.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShockResistTraitTests
{
    private const float Delta = 0.0001f;
    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private IPathService _pathService = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesShock_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        File.WriteAllText(Path.Combine(_configDir, "troop_roles_generated.json"), "{}");
        _pathService = Substitute.For<IPathService>();
        _pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private TroopRolesConfig Load(string handFile)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), handFile);
        return new TroopRolesConfigProvider(_pathService, _logger).GetConfig();
    }

    private TroopRolesConfig LoadFunction(string resistBody) =>
        Load("{ \"functions\": { \"line\": { \"resist\": { " + resistBody + " } } } }");

    private static TraitSet Shock(float knockdown = 0f, float knockback = 0f, float dismount = 0f, float stagger = 0f, float fear = 0f) =>
        new TraitSet
        {
            Resist = new ResistRow
            {
                KnockdownPercent = knockdown, KnockbackPercent = knockback, DismountPercent = dismount, StaggerPercent = stagger, FearPercent = fear,
            },
        };

    private static readonly string[] Fields = { "knockdownPercent", "knockbackPercent", "dismountPercent", "staggerPercent", "fearPercent" };

    // ---- the range: one for the five ----

    [DataTestMethod]
    [DataRow(300f)]
    [DataRow(-90f)]
    [DataRow(0f)]
    [DataRow(25f)]
    public void Shock_TheBoundsAndZero_Load(float percent)
    {
        foreach (var field in Fields)
        {
            var config = LoadFunction("\"" + field + "\": " + percent);

            Assert.AreEqual(0, config.SkippedRows, field);
            Assert.IsTrue(config.Functions.ContainsKey(TroopRoleFunction.Line), field);
        }
    }

    [DataTestMethod]
    [DataRow("300.5")]
    [DataRow("301")]
    [DataRow("-90.5")]
    [DataRow("-100")]
    [DataRow("-300")]
    [DataRow("1000")]
    public void Shock_OutOfRange_Rejected_NamingTheField(string value)
    {
        foreach (var field in Fields)
        {
            _logger.ClearReceivedCalls();

            var config = LoadFunction("\"" + field + "\": " + value);

            Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Line), field + " " + value);
            Assert.AreEqual(1, config.SkippedRows, field);
            _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("resist." + field)));
        }
    }

    [TestMethod]
    public void Shock_NotANumber_Rejected_ForEachField()
    {
        foreach (var field in Fields)
        {
            var config = LoadFunction("\"" + field + "\": NaN");

            Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Line), field);
            Assert.AreEqual(1, config.SkippedRows, field);
        }
    }

    [TestMethod]
    public void Validator_AValueThatIsNotANumber_FailsEachField_AndTheDamagePercentsStillAreChecked()
    {
        foreach (var field in typeof(ResistRow).GetProperties())
        {
            var row = new ResistRow();
            field.SetValue(row, float.NaN);

            Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Resist = row }), field.Name);
            field.SetValue(row, float.PositiveInfinity);
            Assert.IsNotNull(TraitValidator.Problem(new TraitSet { Resist = row }), field.Name);
        }
    }

    // ---- one owner for each value ----

    [DataTestMethod]
    [DataRow("knockdownPercent", "combat_mechanics_config.json")]
    [DataRow("staggerPercent", "combat_mechanics_config.json")]
    [DataRow("fearPercent", "dread_aura_config.json")]
    public void RacesRow_CarryingAValueThatARaceOwnsElsewhere_IsRejected_NamingTheFileWhereItBelongs(string field, string file)
    {
        var config = Load("{ \"races\": { \"orc\": { \"resist\": { \"" + field + "\": 20 } } } }");

        Assert.IsFalse(config.Races.ContainsKey("orc"));
        Assert.AreEqual(1, config.SkippedRows);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("resist." + field) && s.Contains(file)));
    }

    [DataTestMethod]
    [DataRow("knockbackPercent")]
    [DataRow("dismountPercent")]
    public void RacesRow_CarryingAValueWithNoRaceLevelHome_IsAccepted(string field)
    {
        var config = Load("{ \"races\": { \"orc\": { \"resist\": { \"" + field + "\": 20 } } } }");

        Assert.IsTrue(config.Races.ContainsKey("orc"));
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void RacesRow_WithZeroInTheOwnedFields_IsAccepted_BecauseItNamesNothing()
    {
        var config = Load("{ \"races\": { \"orc\": { \"resist\": { \"knockdownPercent\": 0, \"staggerPercent\": 0, \"fearPercent\": 0, \"cutPercent\": 10 } } } }");

        Assert.IsTrue(config.Races.ContainsKey("orc"));
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void RacesRow_ADamageOnlyResist_IsStillAccepted()
    {
        var config = Load("{ \"races\": { \"orc\": { \"resist\": { \"cutPercent\": 10, \"missilePercent\": -20 } } } }");

        Assert.AreEqual(10f, config.Races["orc"].Resist!.CutPercent);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void RaceConditionalEntry_CarryingAnOwnedValue_IsRejectedAlone_AndTheRaceRowStillLoads()
    {
        var config = Load("{ \"races\": { \"orc\": { \"resist\": { \"cutPercent\": 5 }, \"conditional\": [ "
            + "{ \"when\": { \"light\": \"day\" }, \"traits\": { \"resist\": { \"fearPercent\": 10 } } }, "
            + "{ \"when\": { \"light\": \"night\" }, \"traits\": { \"resist\": { \"knockbackPercent\": 10 } } } ] } } }");

        Assert.IsTrue(config.Races.ContainsKey("orc"));
        Assert.AreEqual(1, config.SkippedRows);
        Assert.AreEqual(1, config.RaceConditionals["orc"].Count);
        Assert.AreEqual(10f, config.RaceConditionals["orc"][0].Traits.Resist!.KnockbackPercent);
        _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("resist.fearPercent") && s.Contains("dread_aura_config.json")));
    }

    [TestMethod]
    public void WeightFunctionCultureConditionalAndOverrideRows_AcceptAllFiveFields()
    {
        const string resist = "\"resist\": { \"knockdownPercent\": 10, \"knockbackPercent\": 20, \"dismountPercent\": 30, \"staggerPercent\": 40, \"fearPercent\": 50 }";
        var config = Load("{ \"weights\": { \"heavy\": { " + resist + " } }, \"functions\": { \"shieldbearer\": { " + resist + " } },"
            + " \"cultures\": { \"c\": { \"conditional\": [ { \"when\": { \"light\": \"day\" }, \"traits\": { " + resist + " } } ] } },"
            + " \"overrides\": { \"t\": { \"traits\": { " + resist + " } } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(50f, config.Weights[TroopRoleWeight.Heavy].Resist!.FearPercent);
        Assert.AreEqual(40f, config.Functions[TroopRoleFunction.Shieldbearer].Resist!.StaggerPercent);
        Assert.AreEqual(30f, config.CultureConditionals["c"][0].Traits.Resist!.DismountPercent);
        Assert.AreEqual(20f, config.TraitOverrides["t"].Resist!.KnockbackPercent);
        Assert.AreEqual(10f, config.TraitOverrides["t"].Resist!.KnockdownPercent);
    }

    [TestMethod]
    public void Validator_RaceRowCheck_RejectsOnlyTheThreeOwnedFields_AndOnlyWhenAsked()
    {
        Assert.IsNotNull(TraitValidator.Problem(Shock(knockdown: 1f), raceRow: true));
        Assert.IsNotNull(TraitValidator.Problem(Shock(stagger: 1f), raceRow: true));
        Assert.IsNotNull(TraitValidator.Problem(Shock(fear: -1f), raceRow: true));
        Assert.IsNull(TraitValidator.Problem(Shock(knockback: 50f, dismount: 50f), raceRow: true));
        Assert.IsNull(TraitValidator.Problem(Shock(knockdown: 1f, stagger: 1f, fear: 1f), raceRow: false));
        Assert.IsNull(TraitValidator.Problem(Shock(knockdown: 1f, stagger: 1f, fear: 1f)));
    }

    // ---- a dynamic entry: the damage percents only ----

    [TestMethod]
    public void DynamicEntry_ResistWithANewField_IsSkippedAlone_CountedAndWarned()
    {
        foreach (var field in Fields)
        {
            _logger.ClearReceivedCalls();

            var config = Load("{ \"functions\": { \"line\": { \"conditional\": [ "
                + "{ \"when\": { \"outnumbered\": 2 }, \"traits\": { \"resist\": { \"cutPercent\": 10, \"" + field + "\": 20 } } }, "
                + "{ \"when\": { \"outnumbered\": 3 }, \"traits\": { \"resist\": { \"cutPercent\": 10 } } } ] } } }");

            Assert.IsTrue(config.Functions.ContainsKey(TroopRoleFunction.Line), field);
            Assert.AreEqual(1, config.SkippedRows, field);
            Assert.AreEqual(1, config.FunctionConditionals[TroopRoleFunction.Line].Count, field);
            Assert.AreEqual(3f, config.FunctionConditionals[TroopRoleFunction.Line][0].When.Dynamic!.OutnumberedFrom, field);
            _logger.Received().LogWarning(Arg.Is<string>(s => s.Contains("resist." + field)));
        }
    }

    [TestMethod]
    public void DynamicEntry_WithOnlyANewFieldAndHoldNerve_IsSkipped_BecauseTheFieldIsNotAskedAtEachUse()
    {
        var config = Load("{ \"functions\": { \"line\": { \"conditional\": [ "
            + "{ \"when\": { \"winning\": true }, \"traits\": { \"resist\": { \"staggerPercent\": 20 }, \"holdNerve\": true } } ] } } }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.FunctionConditionals.ContainsKey(TroopRoleFunction.Line));
    }

    [TestMethod]
    public void StaticEntry_ResistWithANewField_Loads_BecauseItIsBakedAtTheGate()
    {
        var config = Load("{ \"functions\": { \"line\": { \"conditional\": [ "
            + "{ \"when\": { \"light\": \"day\" }, \"traits\": { \"resist\": { \"knockdownPercent\": 20, \"fearPercent\": 10 } } } ] } } }");

        Assert.AreEqual(0, config.SkippedRows);
        var traits = config.FunctionConditionals[TroopRoleFunction.Line][0].Traits;
        Assert.AreEqual(20f, traits.Resist!.KnockdownPercent);
        Assert.AreEqual(10f, traits.Resist!.FearPercent);
    }

    [TestMethod]
    public void DynamicRule_ADamageResist_StillLoads()
    {
        var config = Load("{ \"functions\": { \"line\": { \"conditional\": [ "
            + "{ \"when\": { \"outnumbered\": 2 }, \"traits\": { \"resist\": { \"cutPercent\": 15, \"piercePercent\": 15, \"bluntPercent\": 15 } } } ] } } }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.IsTrue(config.FunctionConditionals[TroopRoleFunction.Line][0].When.HasDynamic);
    }

    // ---- the example row the data owner is given ----

    [TestMethod]
    public void TheExampleRows_OnAFunctionAndOnACultureEntry_Load_AndResolve()
    {
        var config = Load("{ \"functions\": { \"shieldbearer\": { \"resist\": { \"knockdownPercent\": 40, \"staggerPercent\": 25, \"fearPercent\": 30 } } },"
            + " \"cultures\": { \"c\": { \"conditional\": [ { \"when\": { \"light\": \"night\" }, \"functions\": [\"shieldbearer\"],"
            + " \"traits\": { \"resist\": { \"knockbackPercent\": 50, \"dismountPercent\": 20, \"fearPercent\": 10 } } } ] } } }");
        config.Troops["t"] = new TroopRoleRow(TroopRoleWeight.Medium, TroopRoleFunction.Shieldbearer);

        var night = new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);
        var traits = Resolver(config).Resolve("t", "c", null, night).Traits;

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(40f, traits.ShockResist!.KnockdownPercent, Delta);
        Assert.AreEqual(50f, traits.ShockResist.KnockbackPercent, Delta);
        Assert.AreEqual(20f, traits.ShockResist.DismountPercent, Delta);
        Assert.AreEqual(25f, traits.ShockResist.StaggerPercent, Delta);
        Assert.AreEqual(40f, traits.ShockResist.FearPercent, Delta, "30 from the function row and 10 from the night entry");
    }

    // ---- the merge ----

    [TestMethod]
    public void Combine_AddsEachNewFieldScaledByItsSidesFactor()
    {
        var first = Shock(knockdown: 10f, knockback: 20f, dismount: 30f, stagger: 40f, fear: 50f);
        var second = Shock(knockdown: 1f, knockback: 2f, dismount: 3f, stagger: 4f, fear: 5f);

        var merged = TraitMerge.Combine(first, 2f, second, 10f).Resist!;

        Assert.AreEqual(30f, merged.KnockdownPercent, Delta);
        Assert.AreEqual(60f, merged.KnockbackPercent, Delta);
        Assert.AreEqual(90f, merged.DismountPercent, Delta);
        Assert.AreEqual(120f, merged.StaggerPercent, Delta);
        Assert.AreEqual(150f, merged.FearPercent, Delta);
    }

    [TestMethod]
    public void Replace_AnOverridesResistReplacesTheWholeRow_ShockFieldsIncluded()
    {
        var baseSet = Shock(knockdown: 10f, fear: 10f);

        var replaced = TraitMerge.Replace(baseSet, Shock(stagger: 5f));

        Assert.AreEqual(5f, replaced.Resist!.StaggerPercent);
        Assert.AreEqual(0f, replaced.Resist.KnockdownPercent, "the override names the whole resist trait");
    }

    // ---- the builder ----

    [TestMethod]
    public void Build_NewFieldsOnly_MakeAShockTrait_AndNoDamageResist_SoTheDamagePathIsNotEntered()
    {
        var traits = TroopTraitsBuilder.Build(Shock(knockdown: 20f, fear: 10f), NoRaces);

        Assert.IsNull(traits.Resist);
        Assert.IsFalse(traits.HasVictimTraits);
        Assert.IsFalse(traits.IsEmpty);
        Assert.AreEqual(20f, traits.ShockResist!.KnockdownPercent);
        Assert.AreEqual(10f, traits.ShockResist.FearPercent);
        Assert.AreEqual(0f, traits.ShockResist.StaggerPercent);
    }

    [TestMethod]
    public void Build_DamageFieldsOnly_MakeNoShockTrait()
    {
        var traits = TroopTraitsBuilder.Build(new TraitSet { Resist = new ResistRow { CutPercent = 20f } }, NoRaces);

        Assert.IsNull(traits.ShockResist);
        Assert.AreEqual(20f, traits.Resist!.CutPercent);
        Assert.IsTrue(traits.HasVictimTraits);
    }

    [TestMethod]
    public void Build_BothKinds_MakeBothTraits()
    {
        var traits = TroopTraitsBuilder.Build(new TraitSet { Resist = new ResistRow { BluntPercent = 5f, StaggerPercent = 6f } }, NoRaces);

        Assert.AreEqual(5f, traits.Resist!.BluntPercent);
        Assert.AreEqual(6f, traits.ShockResist!.StaggerPercent);
    }

    [TestMethod]
    public void Build_AllZero_BuildsNothing()
    {
        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(Shock(), NoRaces));
    }

    [TestMethod]
    public void Build_TheSumOfRows_IsHeldToTheRange_AndANotANumberCountsAsZero()
    {
        var traits = TroopTraitsBuilder.Build(Shock(knockdown: 500f, knockback: -500f, dismount: float.NaN, stagger: float.PositiveInfinity, fear: float.NegativeInfinity), NoRaces);

        Assert.AreEqual(TraitValidator.ShockMax, traits.ShockResist!.KnockdownPercent);
        Assert.AreEqual(TraitValidator.ShockMin, traits.ShockResist.KnockbackPercent);
        Assert.AreEqual(0f, traits.ShockResist.DismountPercent);
        Assert.AreEqual(TraitValidator.ShockMax, traits.ShockResist.StaggerPercent);
        Assert.AreEqual(TraitValidator.ShockMin, traits.ShockResist.FearPercent);
    }

    // ---- the resolver ----

    [TestMethod]
    public void Resolve_AStaticEntryWithAShockField_AddsItWhenTheConditionHolds_AndNotOtherwise()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.Functions[TroopRoleFunction.Line] = Shock(knockdown: 20f);
        config.FunctionConditionals[TroopRoleFunction.Line] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Light = LightCondition.Day }, Shock(knockdown: 10f, stagger: 5f), null),
        };
        var day = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false);
        var night = new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Plain, false);

        var byDay = Resolver(config).Resolve("t", null, null, day).Traits;
        var byNight = Resolver(config).Resolve("t", null, null, night).Traits;
        var outside = Resolver(config).Resolve("t", null, null, MissionConditions.Neutral).Traits;

        Assert.AreEqual(30f, byDay.ShockResist!.KnockdownPercent, Delta);
        Assert.AreEqual(5f, byDay.ShockResist.StaggerPercent, Delta);
        Assert.AreEqual(20f, byNight.ShockResist!.KnockdownPercent, Delta);
        Assert.AreEqual(20f, outside.ShockResist!.KnockdownPercent, Delta, "the encyclopedia sees the unconditional row");
    }

    [TestMethod]
    public void Resolve_ADynamicRuleCarriesTheDamagePercentsOnly()
    {
        var config = OneTroop("t", TroopRoleWeight.Medium, TroopRoleFunction.Line);
        config.FunctionConditionals[TroopRoleFunction.Line] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Dynamic = new DynamicCondition(outnumberedFrom: 2f) },
                new TraitSet { Resist = new ResistRow { CutPercent = 10f, KnockdownPercent = 99f } }, null),
        };
        var day = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, false);

        var traits = Resolver(config).Resolve("t", null, null, day).Traits;

        Assert.AreEqual(10f, traits.DynamicRules[0].Resist!.CutPercent);
        Assert.IsNull(traits.ShockResist, "a field the loader refuses in a dynamic entry is never read from one");
    }
}
