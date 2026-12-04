using System.Collections;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class SteadfastVeteransTests
{
    private const float Delta = 0.0001f;

    private string _tempDir = null!;
    private string _configDir = null!;
    private IModLogger _logger = null!;
    private TroopRolesConfigProvider _provider = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_Steadfast_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_tempDir);
        _logger = Substitute.For<IModLogger>();
        _provider = new TroopRolesConfigProvider(pathService, _logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private void Write(string file, string json) => File.WriteAllText(Path.Combine(_configDir, file), json);

    [TestMethod]
    public void ConfigProvider_LoadsEveryFunctionVariants_AndRejectsThemOnBeast()
    {
        Write("troop_roles.json",
            "{ \"functions\": { \"shieldbearer\": { \"variants\": { \"elite\": { \"resist\": { \"fearPercent\": 25 } } } }, \"beast\": {} }, "
            + "\"everyFunction\": { \"variants\": { \"steadfast\": { \"resist\": { \"fearPercent\": 25 } }, \"unshaken\": { \"resist\": { \"fearPercent\": 50 } } } } }");
        Write("troop_roles_generated.json",
            "{ \"troops\": { \"t\": { \"weight\": \"heavy\", \"function\": \"shieldbearer\", \"variants\": [\"elite\", \"steadfast\"] }, "
            + "\"b\": { \"weight\": \"extra_heavy\", \"function\": \"beast\", \"variants\": [\"unshaken\"] } } }");

        var config = _provider.GetConfig();

        Assert.AreEqual(1, config.SkippedRows, "beast naming a shared variant is skipped");
        Assert.AreEqual(25f, config.SharedVariants["steadfast"].Resist!.FearPercent, Delta);
        Assert.AreEqual(50f, config.SharedVariants["unshaken"].Resist!.FearPercent, Delta);
        CollectionAssert.AreEqual(new[] { "elite", "steadfast" }, (ICollection)config.Troops["t"].Variants);
        Assert.AreEqual(0, config.Troops["b"].Variants.Count);
    }

    [TestMethod]
    public void ConfigProvider_SharedVariantWithTheNameOfAFunctionsVariant_IsSkippedOnce()
    {
        Write("troop_roles.json",
            "{ \"functions\": { \"shieldbearer\": { \"variants\": { \"elite\": { \"resist\": { \"fearPercent\": 25 } } } } }, "
            + "\"everyFunction\": { \"variants\": { \"elite\": { \"resist\": { \"fearPercent\": 50 } }, \"steadfast\": { \"resist\": { \"fearPercent\": 10 } } } } }");
        Write("troop_roles_generated.json", "{ \"troops\": { \"t\": { \"weight\": \"heavy\", \"function\": \"shieldbearer\", \"variants\": [\"elite\"] } } }");

        var config = _provider.GetConfig();

        Assert.AreEqual(1, config.SkippedRows);
        Assert.AreEqual(1, config.SharedVariants.Count, "a name in both tables would give the troop both rows");
        Assert.IsTrue(config.SharedVariants.ContainsKey("steadfast"));
        CollectionAssert.AreEqual(new[] { "elite" }, (ICollection)config.Troops["t"].Variants);
    }

    [TestMethod]
    public void Resolve_SteadfastAddsToEliteAtFactorOne_UntouchedByCultureScaleOrTier()
    {
        var config = new TroopRolesConfig();
        config.Troops["t"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer, new[] { "elite", "steadfast" });
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet();
        config.FunctionVariants[TroopRoleFunction.Shieldbearer] = new Dictionary<string, TraitSet>
        {
            ["elite"] = new TraitSet { Resist = new ResistRow { FearPercent = 25f } },
        };
        config.SharedVariants["steadfast"] = new TraitSet { Resist = new ResistRow { FearPercent = 25f } };
        config.SpecialtyTiers[TroopRoleTier.Legendary] = 1.5f;
        var culture = new CultureRow { Scale = 1.2f, Specialties = new SpecialtyRow(new Dictionary<TroopRoleFunction, TroopRoleTier> { [TroopRoleFunction.Shieldbearer] = TroopRoleTier.Legendary }, new Dictionary<TroopRoleWeight, TroopRoleTier>()) };
        config.Cultures["c"] = culture;

        var plain = Resolver(config).Resolve("t", null, HumanRaceId).Traits.ShockResist!;
        var scaled = Resolver(config).Resolve("t", "c", HumanRaceId).Traits.ShockResist!;

        Assert.AreEqual(50f, plain.FearPercent, Delta, "25 elite + 25 steadfast");
        Assert.AreEqual(70f, scaled.FearPercent, Delta, "25 x 1.2 x 1.5 = 45 plus 25 unscaled steadfast");
    }

    [TestMethod]
    public void Resolve_RoleVariantConditionalAndSharedVariantTogether_AreCappedAtSeventyFive()
    {
        var config = new TroopRolesConfig();
        config.Troops["t"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer, new[] { "elite", "unshaken" });
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet { Resist = new ResistRow { FearPercent = 10f } };
        config.FunctionVariants[TroopRoleFunction.Shieldbearer] = new Dictionary<string, TraitSet>
        {
            ["elite"] = new TraitSet { Resist = new ResistRow { FearPercent = 25f } },
        };
        config.SharedVariants["unshaken"] = new TraitSet { Resist = new ResistRow { FearPercent = 50f } };
        config.FunctionConditionals[TroopRoleFunction.Shieldbearer] = new List<ConditionalRow>
        {
            new ConditionalRow(new ConditionWhen { Light = LightCondition.Day }, new TraitSet { Resist = new ResistRow { FearPercent = 15f } }, null),
        };

        var conditions = new MissionConditions(LightCondition.Day, WeatherCondition.Clear, GroundCondition.Plain, siege: false);
        var traits = Resolver(config).Resolve("t", null, HumanRaceId, in conditions).Traits;

        Assert.AreEqual(TraitValidator.FearResistMax, traits.ShockResist!.FearPercent, Delta);
        Assert.AreEqual(75f, traits.ShockResist.FearPercent, Delta);
    }

    [TestMethod]
    public void Resolve_BeastAndHero_TakeNoSharedVariant()
    {
        var config = new TroopRolesConfig();
        config.Troops["b"] = new TroopRoleRow(TroopRoleWeight.ExtraHeavy, TroopRoleFunction.Beast, new[] { "unshaken" });
        config.Functions[TroopRoleFunction.Beast] = new TraitSet { Resist = new ResistRow { FearPercent = 50f } };
        config.Functions[TroopRoleFunction.Commander] = new TraitSet();
        config.SharedVariants["unshaken"] = new TraitSet { Resist = new ResistRow { FearPercent = 50f } };

        var beast = Resolver(config).Resolve("b", null, HumanRaceId).Traits;
        var hero = Resolver(config).ResolveHero("h", null, HumanRaceId, isCommander: true).Traits;

        Assert.AreEqual(50f, beast.ShockResist!.FearPercent, Delta);
        Assert.IsNull(hero.ShockResist);
    }

    [TestMethod]
    public void Resolve_TroopOverrideNamingResist_ReplacesWholeResistRowAndDropsSharedShare()
    {
        var config = new TroopRolesConfig();
        config.Troops["t"] = new TroopRoleRow(TroopRoleWeight.Heavy, TroopRoleFunction.Shieldbearer, new[] { "unshaken" });
        config.Functions[TroopRoleFunction.Shieldbearer] = new TraitSet { Resist = new ResistRow { KnockdownPercent = 30f } };
        config.SharedVariants["unshaken"] = new TraitSet { Resist = new ResistRow { FearPercent = 50f } };
        config.TraitOverrides["t"] = new TraitSet { Resist = new ResistRow { CutPercent = 15f } };

        var traits = Resolver(config).Resolve("t", null, HumanRaceId).Traits;

        Assert.AreEqual(15f, traits.Resist!.CutPercent, Delta);
        Assert.IsNull(traits.ShockResist, "TraitMerge.Replace replaces the whole resist row");
    }

    [TestMethod]
    public void Builder_LowersOnlyFearCapToSeventyFive_WhileOtherShockFieldsKeepThreeHundred()
    {
        var built = TroopTraitsBuilder.Build(new TraitSet
        {
            Resist = new ResistRow { KnockdownPercent = 250f, KnockbackPercent = 250f, DismountPercent = 250f, StaggerPercent = 250f, FearPercent = 250f },
        }, new Dictionary<string, int>());

        Assert.AreEqual(250f, built.ShockResist!.KnockdownPercent, Delta);
        Assert.AreEqual(250f, built.ShockResist.KnockbackPercent, Delta);
        Assert.AreEqual(250f, built.ShockResist.DismountPercent, Delta);
        Assert.AreEqual(250f, built.ShockResist.StaggerPercent, Delta);
        Assert.AreEqual(75f, built.ShockResist.FearPercent, Delta);
        Assert.AreEqual(0f, new TroopRoleService().FearFactor(100f), Delta, "service FearFactor itself stays uncapped below 100");
    }
}
