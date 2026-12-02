using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.Core;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;

// The bleed, sunder and stun rows (#1690), layer by layer: the loader, the validator, the merge and the builder. TraitSetCompletenessTests sees only that a row is
// there, so a field that one layer forgets is caught here.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class EffectTraitTests
{
    private const float Delta = 0.0001f;
    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();
    private static readonly ulong Maces = (1UL << (int)WeaponClass.Mace) | (1UL << (int)WeaponClass.TwoHandedMace);

    private string _tempDir = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesEffects_" + Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(_tempDir, "troop_roles"));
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
        File.WriteAllText(Path.Combine(_tempDir, "troop_roles", "troop_roles.json"), "{ \"functions\": { \"shock\": { " + traits + " } } }");
        return _sut.GetConfig();
    }

    private static StackRow Stack(float step, float cap, float seconds) => new StackRow { Step = step, Cap = cap, Seconds = seconds };

    private static TraitSet Bleed(float step, float cap, float seconds) => new TraitSet { Bleed = Stack(step, cap, seconds) };

    private static TraitSet Sunder(float step, float cap, float seconds) => new TraitSet { Sunder = Stack(step, cap, seconds) };

    private static TraitSet Stun(float chance, params string[] classes) => new TraitSet { Stun = new StunRow { Chance = chance, WeaponClasses = new List<string>(classes) } };

    [TestMethod]
    public void GetConfig_TheThreeRows_LoadWithNoSkip()
    {
        var config = LoadShock("\"bleed\": { \"step\": 1, \"cap\": 5, \"seconds\": 6 }, \"sunder\": { \"step\": 5, \"cap\": 25, \"seconds\": 8 }, \"stun\": { \"chance\": 0.05, \"weaponClasses\": [\"Mace\", \"TwoHandedMace\"] }");

        Assert.AreEqual(0, config.SkippedRows);
        var row = config.Functions[TroopRoleFunction.Shock];
        Assert.AreEqual(1f, row.Bleed!.Step, Delta);
        Assert.AreEqual(5f, row.Bleed.Cap, Delta);
        Assert.AreEqual(6f, row.Bleed.Seconds, Delta);
        Assert.AreEqual(25f, row.Sunder!.Cap, Delta);
        Assert.AreEqual(0.05f, row.Stun!.Chance, Delta);
        CollectionAssert.AreEqual(new[] { "Mace", "TwoHandedMace" }, row.Stun.WeaponClasses);
    }

    [DataTestMethod]
    [DataRow("\"bleed\": { \"damagePerSecond\": 1, \"seconds\": 6 }")]
    [DataRow("\"sunder\": { \"step\": 5, \"cap\": 25 }")]
    [DataRow("\"stun\": { \"chance\": 0.05 }")]
    [DataRow("\"stun\": { \"chance\": 0.05, \"weaponClasses\": [\"Hammer\"] }")]
    public void GetConfig_ARowWithAWrongOrMissingMember_IsSkipped(string traits)
    {
        var config = LoadShock(traits);

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Shock));
    }

    [DataTestMethod]
    [DataRow(1f, 5f, 6f, true)]
    [DataRow(EffectLimits.BleedStepMax, EffectLimits.BleedCapMax, EffectLimits.MaxSeconds, true)]
    [DataRow(5f, 5f, EffectLimits.MinSeconds, true)]
    [DataRow(0f, 5f, 6f, false)]
    [DataRow(5f, 4f, 6f, false)]
    [DataRow(EffectLimits.BleedStepMax + 1f, EffectLimits.BleedCapMax, 6f, false)]
    [DataRow(1f, EffectLimits.BleedCapMax + 1f, 6f, false)]
    [DataRow(1f, 5f, 0.5f, false)]
    [DataRow(1f, 5f, EffectLimits.MaxSeconds + 1f, false)]
    [DataRow(float.NaN, 5f, 6f, false)]
    [DataRow(1f, float.NaN, 6f, false)]
    [DataRow(1f, 5f, float.NaN, false)]
    [DataRow(1f, float.PositiveInfinity, 6f, false)]
    [DataRow(-1f, 5f, 6f, false)]
    public void Problem_ABleedRow_IsHeldToItsLimits(float step, float cap, float seconds, bool fine) =>
        Assert.AreEqual(fine, TraitValidator.Problem(Bleed(step, cap, seconds)) == null);

    [TestMethod]
    public void Problem_ASunderRow_HasItsOwnLimits_AndNamesTheMember()
    {
        Assert.IsNull(TraitValidator.Problem(Sunder(EffectLimits.SunderStepMax, EffectLimits.SunderCapMax, 8f)), "percents, far above a bleed's limits");
        StringAssert.StartsWith(TraitValidator.Problem(Sunder(5f, 51f, 8f))!, "sunder.cap must be a number from 0 to 50");
        StringAssert.StartsWith(TraitValidator.Problem(Sunder(20f, 10f, 8f))!, "sunder.cap must not be below sunder.step");
        StringAssert.StartsWith(TraitValidator.Problem(Sunder(0f, 10f, 8f))!, "sunder.step must be above 0");
    }

    [TestMethod]
    public void Problem_AStunRow_NeedsAChanceAndARealWeaponClass()
    {
        Assert.IsNull(TraitValidator.Problem(Stun(0.05f, "Mace")));
        foreach (var bad in new[] { 0f, -0.1f, 1.1f, float.NaN })
            Assert.IsNotNull(TraitValidator.Problem(Stun(bad, "Mace")), "chance " + bad);
        Assert.AreEqual("stun needs at least one weapon class", TraitValidator.Problem(Stun(0.05f)));
        Assert.AreEqual("stun names Hammer, which is not a weapon class", TraitValidator.Problem(Stun(0.05f, "Mace", "Hammer")));
    }

    [TestMethod]
    public void DynamicProblem_AnEntryWithAnEffect_IsRefused()
    {
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Bleed(1f, 5f, 6f))!, "Bleed cannot be");
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Sunder(5f, 25f, 8f))!, "Sunder cannot be");
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Stun(0.05f, "Mace"))!, "Stun cannot be");
    }

    [TestMethod]
    public void Combine_AStack_AddsStepAndCapScaledByEachSide_AndTakesTheLongerTimeUnscaled()
    {
        foreach (var pick in new Func<TraitSet, StackRow?>[] { set => set.Bleed, set => set.Sunder })
        {
            var first = new TraitSet { Bleed = Stack(1f, 5f, 6f), Sunder = Stack(1f, 5f, 6f) };
            var second = new TraitSet { Bleed = Stack(2f, 10f, 4f), Sunder = Stack(2f, 10f, 4f) };

            var merged = pick(TraitMerge.Combine(first, 1.5f, second, 2f))!;

            Assert.AreEqual(5.5f, merged.Step, Delta);
            Assert.AreEqual(27.5f, merged.Cap, Delta);
            Assert.AreEqual(6f, merged.Seconds, Delta);
            Assert.AreEqual(1.5f, pick(TraitMerge.Combine(first, 1.5f, null, 1f))!.Step, Delta, "one side alone");
            Assert.IsNull(pick(TraitMerge.Combine(new TraitSet(), 1f, new TraitSet(), 1f)));
        }
    }

    [TestMethod]
    public void Combine_AStun_AddsTheScaledChances_AndKeepsTheClassesOfBothSides()
    {
        var merged = TraitMerge.Combine(Stun(0.04f, "Mace"), 1.5f, Stun(0.02f, "TwoHandedMace"), 2f).Stun!;

        Assert.AreEqual(0.1f, merged.Chance, Delta);
        CollectionAssert.AreEqual(new[] { "Mace", "TwoHandedMace" }, merged.WeaponClasses);
        Assert.IsNull(TraitMerge.Combine(new TraitSet(), 1f, new TraitSet(), 1f).Stun);
    }

    [TestMethod]
    public void Replace_AnOverridesEffect_ReplacesTheBasesWhole_AndLeavesTheOthers()
    {
        var baseSet = new TraitSet { Bleed = Stack(1f, 5f, 6f), Sunder = Stack(5f, 25f, 8f), Stun = Stun(0.05f, "Mace").Stun };

        var merged = TraitMerge.Replace(baseSet, Bleed(2f, 3f, 4f));

        Assert.AreEqual(2f, merged.Bleed!.Step, Delta);
        Assert.AreEqual(3f, merged.Bleed.Cap, Delta);
        Assert.AreSame(baseSet.Sunder, merged.Sunder);
        Assert.AreSame(baseSet.Stun, merged.Stun);
    }

    [TestMethod]
    public void Build_AStack_IsHeldToItsOwnLimits()
    {
        var traits = TroopTraitsBuilder.Build(new TraitSet { Bleed = Stack(99f, 99f, 99f), Sunder = Stack(99f, 99f, 0f) }, NoRaces);

        Assert.AreEqual(EffectLimits.BleedStepMax, traits.Bleed!.Step, Delta);
        Assert.AreEqual(EffectLimits.BleedCapMax, traits.Bleed.Cap, Delta);
        Assert.AreEqual(EffectLimits.MaxSeconds, traits.Bleed.Seconds, Delta);
        Assert.AreEqual(EffectLimits.SunderStepMax, traits.Sunder!.Step, Delta);
        Assert.AreEqual(EffectLimits.SunderCapMax, traits.Sunder.Cap, Delta);
        Assert.AreEqual(EffectLimits.MinSeconds, traits.Sunder.Seconds, Delta);
    }

    [TestMethod]
    public void Build_AnEffectThatComesToNothing_BuildsNoTrait()
    {
        foreach (var set in new[] { Bleed(0f, 5f, 6f), Bleed(1f, 0f, 6f), Bleed(float.NaN, 5f, 6f), Bleed(-1f, 5f, 6f), Sunder(5f, float.NaN, 8f), Stun(0f, "Mace"), Stun(float.NaN, "Mace"), Stun(0.05f), Stun(0.05f, "Hammer") })
            Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(set, NoRaces));
        Assert.AreEqual(EffectLimits.MinSeconds, TroopTraitsBuilder.Build(Bleed(1f, 5f, float.NaN), NoRaces).Bleed!.Seconds, Delta, "a time that is no number is the shortest");
    }

    [TestMethod]
    public void Build_AStun_HoldsTheSumOfItsRowsToOneBlowInFour()
    {
        var traits = TroopTraitsBuilder.Build(Stun(0.9f, "Mace", "TwoHandedMace"), NoRaces);

        Assert.AreEqual(EffectLimits.StunChanceMax, traits.Stun!.Chance, Delta);
        Assert.AreEqual(Maces, traits.Stun.WeaponClassMask);
    }

    [TestMethod]
    public void Build_AnEffectAlone_IsAProfileThatOpensNeitherDamagePath()
    {
        foreach (var set in new[] { Bleed(1f, 5f, 6f), Sunder(5f, 25f, 8f), Stun(0.05f, "Mace") })
        {
            var traits = TroopTraitsBuilder.Build(set, NoRaces);

            Assert.IsFalse(traits.IsEmpty);
            Assert.IsFalse(traits.HasAttackerTraits, "a man with only an effect adds nothing to the damage hook");
            Assert.IsFalse(traits.HasVictimTraits);
            Assert.AreEqual(set.Stun == null, traits.HasMeleeEffect);
        }
    }
}
