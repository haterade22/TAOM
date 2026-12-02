using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;
using static TAOM.Tests.Features.TroopRoles.TroopRolesTestData;

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class ShieldBreakTraitTests
{
    private const float Delta = 0.0001f;
    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();

    private string _tempDir = null!;
    private string _configDir = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesShieldBreak_" + Path.GetRandomFileName());
        _configDir = Path.Combine(_tempDir, "troop_roles");
        Directory.CreateDirectory(_configDir);
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(_tempDir);
        _sut = new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>());
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    private TroopRolesConfig LoadShock(string traits)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ \"functions\": { \"shock\": { " + traits + " } } }");
        return _sut.GetConfig();
    }

    private static TraitSet Break(float percent) => new TraitSet { ShieldBreak = new ShieldBreakRow { DamagePercent = percent } };

    [TestMethod]
    public void GetConfig_AShieldBreakRow_LoadsWithNoSkip()
    {
        var config = LoadShock("\"shieldBreak\": { \"damagePercent\": 40 }");

        Assert.AreEqual(0, config.SkippedRows);
        Assert.AreEqual(40f, config.Functions[TroopRoleFunction.Shock].ShieldBreak!.DamagePercent, Delta);
    }

    [TestMethod]
    public void GetConfig_AShieldBreakRowWithAMemberTheTraitHasNot_IsSkipped()
    {
        var config = LoadShock("\"shieldBreak\": { \"percent\": 40 }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Shock));
    }

    [DataTestMethod]
    [DataRow(0f, true)]
    [DataRow(TraitValidator.ShieldBreakMax, true)]
    [DataRow(-1f, false)]
    [DataRow(TraitValidator.ShieldBreakMax + 1f, false)]
    [DataRow(float.NaN, false)]
    [DataRow(float.PositiveInfinity, false)]
    public void Problem_AShieldBreakPercent_IsHeldToZeroToItsMax(float percent, bool fine)
    {
        Assert.AreEqual(fine, TraitValidator.Problem(Break(percent)) == null);
    }

    [TestMethod]
    public void Problem_AShieldBreakPercentOutOfRange_NamesTheMember()
    {
        StringAssert.StartsWith(TraitValidator.Problem(Break(-5f))!, "shieldBreak.damagePercent must be a number from 0 to 200");
    }

    [TestMethod]
    public void DynamicProblem_AnEntryWithShieldBreak_IsRefused_BecauseTheRuleIsNeverAskedForIt()
    {
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Break(40f))!, "ShieldBreak cannot be in an entry with a dynamic condition");
    }

    [TestMethod]
    public void Combine_ShieldBreak_IsScaledByEachSidesFactorAndAdded()
    {
        Assert.AreEqual(60f, TraitMerge.Combine(Break(40f), 1.5f, null, 1f).ShieldBreak!.DamagePercent, Delta, "the shock row at a legendary culture's 1.5");
        Assert.AreEqual(62f, TraitMerge.Combine(Break(40f), 1.3f, Break(10f), 1f).ShieldBreak!.DamagePercent, Delta);
        Assert.IsNull(TraitMerge.Combine(new TraitSet(), 1f, new TraitSet(), 1f).ShieldBreak);
    }

    [TestMethod]
    public void Replace_AnOverridesShieldBreak_ReplacesTheBasesWhole()
    {
        Assert.AreEqual(10f, TraitMerge.Replace(Break(40f), Break(10f)).ShieldBreak!.DamagePercent, Delta);
        Assert.AreEqual(0f, TraitMerge.Replace(Break(40f), Break(0f)).ShieldBreak!.DamagePercent, Delta, "an override of zero takes the trait away");
        Assert.AreEqual(40f, TraitMerge.Replace(Break(40f), new TraitSet()).ShieldBreak!.DamagePercent, Delta);
    }

    [TestMethod]
    public void Build_AShieldBreakPercent_IsBoundToItsLimit()
    {
        Assert.AreEqual(60f, TroopTraitsBuilder.Build(Break(60f), NoRaces).ShieldBreakPercent, Delta);
        Assert.AreEqual(TraitValidator.ShieldBreakMax, TroopTraitsBuilder.Build(Break(9000f), NoRaces).ShieldBreakPercent, Delta, "the sum of rows is held to one row's limit");
        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(Break(float.NaN), NoRaces), "a percent that is no number builds as zero");
        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(Break(-50f), NoRaces));
        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(Break(0f), NoRaces));
    }

    [TestMethod]
    public void Build_ShieldBreakAlone_IsAProfileThatOpensNeitherWeaponDamagePath()
    {
        var traits = TroopTraitsBuilder.Build(Break(40f), NoRaces);

        Assert.IsFalse(traits.IsEmpty);
        Assert.IsFalse(traits.HasAttackerTraits, "the trait is read where the engine asks for shield damage, not on a blow that wounds");
        Assert.IsFalse(traits.HasVictimTraits);
    }

    [TestMethod]
    public void ShieldDamage_AMeleeBlow_IsTheDamageTimesOnePlusThePercent()
    {
        var service = new TroopRoleService();
        var shock = TroopTraitsBuilder.Build(Break(40f), NoRaces);

        Assert.AreEqual(140f, service.ShieldDamage(shock, melee: true, 100f), Delta);
        Assert.AreEqual(0f, service.ShieldDamage(shock, melee: true, 0f), Delta);
        Assert.AreEqual(100f, service.ShieldDamage(TroopTraits.None, melee: true, 100f), Delta);
    }

    [TestMethod]
    public void ShieldDamage_AMissile_IsUnchanged()
    {
        Assert.AreEqual(100f, new TroopRoleService().ShieldDamage(TroopTraitsBuilder.Build(Break(40f), NoRaces), melee: false, 100f), Delta);
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(-10f)]
    [DataRow(0f)]
    public void ShieldDamage_APercentThatIsNoBoost_LeavesTheDamage(float percent)
    {
        var attacker = new TroopTraits { ShieldBreakPercent = percent };

        Assert.AreEqual(100f, new TroopRoleService().ShieldDamage(attacker, melee: true, 100f), Delta);
    }

    [DataTestMethod]
    [DataRow(0f)]
    [DataRow(-5f)]
    [DataRow(float.NaN)]
    public void ShieldDamage_ADamageThatIsNotAboveZero_IsReturnedAsItCame(float damage)
    {
        var result = new TroopRoleService().ShieldDamage(TroopTraitsBuilder.Build(Break(40f), NoRaces), melee: true, damage);

        Assert.IsTrue(float.IsNaN(damage) ? float.IsNaN(result) : result == damage, result.ToString());
    }

    [DataTestMethod]
    [DataRow("taom_troll_bandit_cave", "cave_troll", 11)]
    [DataRow("fow_cave_troll", "cave_troll", 11)]
    [DataRow("fow_hill_troll", "hill_troll", 12)]
    public void Resolve_AShippedTroll_HasNoShieldBreak_InOrOutOfABattle(string troopId, string race, int raceId)
    {
        var shipped = Shipped();
        var battle = new MissionConditions(LightCondition.Night, WeatherCondition.Clear, GroundCondition.Forest, false);

        foreach (var culture in new[] { NoCulture, "mordor", "isengard", "gundabad" })
        {
            Assert.AreEqual(0f, shipped.Resolve(troopId, culture, raceId).Traits.ShieldBreakPercent, Delta, $"{troopId} ({race}) of {culture}");
            Assert.AreEqual(0f, shipped.Resolve(troopId, culture, raceId, battle).Traits.ShieldBreakPercent, Delta,
                $"{troopId} ({race}) of {culture} in a battle: Troll Strikes keeps its own shield rule, and a row that reached a troll would multiply it");
        }
    }

    [TestMethod]
    public void Resolve_AShippedShockTroopAndAShippedBerserker_HaveTheShieldBreakOfTheirRow()
    {
        var shipped = Shipped();

        Assert.AreEqual(40f, shipped.Resolve("gundabad_grunt", NoCulture, HumanRaceId).Traits.ShieldBreakPercent, Delta, "the shock row, no culture factor");
        Assert.AreEqual(40f, shipped.Resolve("gundabad_berserker", NoCulture, HumanRaceId).Traits.ShieldBreakPercent, Delta, "the berserker row, no culture factor");
        Assert.AreEqual(60f, shipped.Resolve("isengard_orc_berserker", "isengard", HumanRaceId).Traits.ShieldBreakPercent, Delta, "Isengard names the berserker legendary: 40 times 1.5");
    }

    [TestMethod]
    public void Resolve_AShippedTroopOfAnotherFunction_HasNoShieldBreak()
    {
        Assert.AreEqual(0f, Shipped().Resolve("gundabad_bolgs_ironfang", "gundabad", HumanRaceId).Traits.ShieldBreakPercent, Delta, "a guard");
        Assert.AreEqual(0f, Shipped().Resolve("dale_bowman", "sturgia", HumanRaceId).Traits.ShieldBreakPercent, Delta, "a longbowman");
    }

    [TestMethod]
    public void BothDamageModels_PassTheShieldDamageThroughTheRoleHookAfterTheTrollRule()
    {
        foreach (var path in new[] { "Main/Features/CombatMechanics/Models/TaomCombatMechanicsModel.cs", "Main/Features/CombatMechanics/Models/TaomCustomBattleDamageModel.cs" })
        {
            var source = RepoPaths.ReadSource(path, stripComments: true);
            StringAssert.Contains(source,
                "=> TroopRoleHooks.ShieldDamage(in attackInformation, _combat.ShieldDamage(in attackInformation, base.CalculateShieldDamage(in attackInformation, baseDamage)));", path);
        }
    }

    private const string NoCulture = "a_culture_with_no_row";

    private static TroopRoleResolver Shipped()
    {
        var pathService = Substitute.For<IPathService>();
        pathService.ModuleDataPath.Returns(RepoPaths.RepoPath("Main", "_Module", "ModuleData"));
        return new TroopRoleResolver(new TroopRolesConfigProvider(pathService, Substitute.For<IModLogger>()), RaceManager(("cave_troll", 11), ("hill_troll", 12)));
    }
}
