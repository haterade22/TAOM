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

    private static TraitSet Puncture(float step, float cap, float seconds) => new TraitSet { Puncture = Stack(step, cap, seconds) };

    private static TraitSet Sunder(float step, float cap, float seconds) => new TraitSet { Sunder = Stack(step, cap, seconds) };

    private static TraitSet Suppress(float step, float cap, float seconds) => new TraitSet { Suppress = Stack(step, cap, seconds) };

    private static TraitSet Demoralize(float step, float cap, float seconds) => new TraitSet { Demoralize = Stack(step, cap, seconds) };

    private static TraitSet Slow(float step, float cap, float seconds) => new TraitSet { Slow = Stack(step, cap, seconds) };

    private static TraitSet Stun(float chance, params string[] classes) => new TraitSet { Stun = new StunRow { Chance = chance, WeaponClasses = new List<string>(classes) } };

    private static TraitSet Unsteady(float chance, float morale, float fearPercent, float meleePercent, float seconds) =>
        new TraitSet { Unsteady = new UnsteadyRow { Chance = chance, Morale = morale, FearPercent = fearPercent, MeleePercent = meleePercent, Seconds = seconds } };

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

    [TestMethod]
    public void GetConfig_TheTwoMoraleRows_LoadWithNoSkip()
    {
        var config = LoadShock("\"suppress\": { \"step\": 1.5, \"cap\": 4.5, \"seconds\": 6 }, \"demoralize\": { \"step\": 1, \"cap\": 4, \"seconds\": 6 }");

        Assert.AreEqual(0, config.SkippedRows);
        var row = config.Functions[TroopRoleFunction.Shock];
        Assert.AreEqual((1.5f, 4.5f, 6f), (row.Suppress!.Step, row.Suppress.Cap, row.Suppress.Seconds));
        Assert.AreEqual((1f, 4f, 6f), (row.Demoralize!.Step, row.Demoralize.Cap, row.Demoralize.Seconds));
    }

    [TestMethod]
    public void GetConfig_ASlowRow_LoadsWithNoSkip()
    {
        var config = LoadShock("\"slow\": { \"step\": 30, \"cap\": 45, \"seconds\": 5 }");

        Assert.AreEqual(0, config.SkippedRows);
        var row = config.Functions[TroopRoleFunction.Shock].Slow!;
        Assert.AreEqual((30f, 45f, 5f), (row.Step, row.Cap, row.Seconds));
    }

    [TestMethod]
    public void GetConfig_APunctureRow_LoadsWithNoSkip()
    {
        var config = LoadShock("\"puncture\": { \"step\": 0.5, \"cap\": 1, \"seconds\": 6 }");

        Assert.AreEqual(0, config.SkippedRows);
        var row = config.Functions[TroopRoleFunction.Shock].Puncture!;
        Assert.AreEqual((0.5f, 1f, 6f), (row.Step, row.Cap, row.Seconds));
    }

    [TestMethod]
    public void GetConfig_AnUnsteadyRow_LoadsWithNoSkip()
    {
        var config = LoadShock("\"unsteady\": { \"chance\": 0.25, \"morale\": 5, \"fearPercent\": 25, \"meleePercent\": 10, \"seconds\": 6 }");

        Assert.AreEqual(0, config.SkippedRows);
        var row = config.Functions[TroopRoleFunction.Shock].Unsteady!;
        Assert.AreEqual((0.25f, 5f, 25f, 10f, 6f), (row.Chance, row.Morale, row.FearPercent, row.MeleePercent, row.Seconds));
    }

    [DataTestMethod]
    [DataRow("\"bleed\": { \"damagePerSecond\": 1, \"seconds\": 6 }")]
    [DataRow("\"sunder\": { \"step\": 5, \"cap\": 25 }")]
    [DataRow("\"stun\": { \"chance\": 0.05 }")]
    [DataRow("\"stun\": { \"chance\": 0.05, \"weaponClasses\": [\"Hammer\"] }")]
    [DataRow("\"unsteady\": { \"chance\": 0.25, \"morale\": 5, \"fearPercent\": 25, \"meleePercent\": 10 }")]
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
    public void Problem_APunctureRow_UsesTheBleedLimits_AndNamesTheMember()
    {
        Assert.IsNull(TraitValidator.Problem(Puncture(EffectLimits.BleedStepMax, EffectLimits.BleedCapMax, EffectLimits.MaxSeconds)));
        StringAssert.StartsWith(TraitValidator.Problem(Puncture(EffectLimits.BleedStepMax + 1f, EffectLimits.BleedCapMax, 6f))!, "puncture.step must be a number from 0 to 5");
        StringAssert.StartsWith(TraitValidator.Problem(Puncture(1f, EffectLimits.BleedCapMax + 1f, 6f))!, "puncture.cap must be a number from 0 to 15");
        StringAssert.StartsWith(TraitValidator.Problem(Puncture(2f, 1f, 6f))!, "puncture.cap must not be below puncture.step");
        StringAssert.StartsWith(TraitValidator.Problem(Puncture(0f, 1f, 6f))!, "puncture.step must be above 0");
        Assert.IsNotNull(TraitValidator.Problem(Puncture(float.NaN, 1f, 6f)));
    }

    [TestMethod]
    public void Problem_ASunderRow_HasItsOwnLimits_AndNamesTheMember()
    {
        Assert.IsNull(TraitValidator.Problem(Sunder(EffectLimits.SunderStepMax, EffectLimits.SunderCapMax, 8f)), "percents, far above a bleed's limits");
        StringAssert.StartsWith(TraitValidator.Problem(Sunder(5f, 51f, 8f))!, "sunder.cap must be a number from 0 to 50");
        StringAssert.StartsWith(TraitValidator.Problem(Sunder(20f, 10f, 8f))!, "sunder.cap must not be below sunder.step");
        StringAssert.StartsWith(TraitValidator.Problem(Sunder(0f, 10f, 8f))!, "sunder.step must be above 0");
    }

    [TestMethod]
    public void Problem_TheMoraleRows_HaveTheirOwnLimits_AndNameTheMember()
    {
        Assert.IsNull(TraitValidator.Problem(Suppress(EffectLimits.MoraleStepMax, EffectLimits.MoraleCapMax, 6f)));
        Assert.IsNull(TraitValidator.Problem(Demoralize(EffectLimits.MoraleStepMax, EffectLimits.MoraleCapMax, 6f)));
        StringAssert.StartsWith(TraitValidator.Problem(Suppress(1.5f, EffectLimits.MoraleCapMax + 1f, 6f))!, "suppress.cap must be a number from 0 to 20");
        StringAssert.StartsWith(TraitValidator.Problem(Demoralize(EffectLimits.MoraleStepMax + 1f, 20f, 6f))!, "demoralize.step must be a number from 0 to 10");
        StringAssert.StartsWith(TraitValidator.Problem(Demoralize(5f, 4f, 6f))!, "demoralize.cap must not be below demoralize.step");
        StringAssert.StartsWith(TraitValidator.Problem(Suppress(0f, 4f, 6f))!, "suppress.step must be above 0");
    }

    [TestMethod]
    public void Problem_ASlowRow_TakesAtMostHalfOfTheSpeed()
    {
        Assert.IsNull(TraitValidator.Problem(Slow(EffectLimits.SlowStepMax, EffectLimits.SlowCapMax, 5f)));
        StringAssert.StartsWith(TraitValidator.Problem(Slow(30f, EffectLimits.SlowCapMax + 1f, 5f))!, "slow.cap must be a number from 0 to 50");
        StringAssert.StartsWith(TraitValidator.Problem(Slow(EffectLimits.SlowStepMax + 1f, 50f, 5f))!, "slow.step must be a number from 0 to 50");
        StringAssert.StartsWith(TraitValidator.Problem(Slow(30f, 20f, 5f))!, "slow.cap must not be below slow.step");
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

    [DataTestMethod]
    [DataRow(0.25f, 5f, 25f, 10f, 6f, true)]
    [DataRow(1f, EffectLimits.UnsteadyMoraleMax, EffectLimits.UnsteadyFearPercentMax, EffectLimits.UnsteadyMeleePercentMax, EffectLimits.UnsteadyMaxSeconds, true)]
    [DataRow(0.05f, 0f, 0f, 0f, EffectLimits.MinSeconds, true)]
    [DataRow(0f, 5f, 25f, 10f, 6f, false)]
    [DataRow(-0.1f, 5f, 25f, 10f, 6f, false)]
    [DataRow(1.1f, 5f, 25f, 10f, 6f, false)]
    [DataRow(0.25f, -1f, 25f, 10f, 6f, false)]
    [DataRow(0.25f, EffectLimits.UnsteadyMoraleMax + 1f, 25f, 10f, 6f, false)]
    [DataRow(0.25f, 5f, EffectLimits.UnsteadyFearPercentMax + 1f, 10f, 6f, false)]
    [DataRow(0.25f, 5f, 25f, EffectLimits.UnsteadyMeleePercentMax + 1f, 6f, false)]
    [DataRow(0.25f, 5f, 25f, 10f, 0.5f, false)]
    [DataRow(0.25f, 5f, 25f, 10f, EffectLimits.UnsteadyMaxSeconds + 1f, false)]
    [DataRow(float.NaN, 5f, 25f, 10f, 6f, false)]
    [DataRow(0.25f, float.NaN, 25f, 10f, 6f, false)]
    [DataRow(0.25f, 5f, float.PositiveInfinity, 10f, 6f, false)]
    [DataRow(0.25f, 5f, 25f, float.NaN, 6f, false)]
    public void Problem_AnUnsteadyRow_IsHeldToItsLimits(float chance, float morale, float fear, float melee, float seconds, bool fine) =>
        Assert.AreEqual(fine, TraitValidator.Problem(Unsteady(chance, morale, fear, melee, seconds)) == null);

    [TestMethod]
    public void DynamicProblem_AnEntryWithAnEffect_IsRefused()
    {
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Bleed(1f, 5f, 6f))!, "Bleed cannot be");
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Puncture(0.5f, 1f, 6f))!, "Puncture cannot be");
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Sunder(5f, 25f, 8f))!, "Sunder cannot be");
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Stun(0.05f, "Mace"))!, "Stun cannot be");
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Suppress(1.5f, 4.5f, 6f))!, "Suppress cannot be");
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Demoralize(1f, 4f, 6f))!, "Demoralize cannot be");
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Slow(30f, 45f, 5f))!, "Slow cannot be");
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Unsteady(0.25f, 5f, 25f, 10f, 6f))!, "Unsteady cannot be");
    }

    [TestMethod]
    public void Combine_AStack_AddsStepAndCapScaledByEachSide_AndTakesTheLongerTimeUnscaled()
    {
        foreach (var pick in new Func<TraitSet, StackRow?>[] { set => set.Bleed, set => set.Puncture, set => set.Sunder, set => set.Suppress, set => set.Demoralize, set => set.Slow })
        {
            var first = new TraitSet { Bleed = Stack(1f, 5f, 6f), Puncture = Stack(1f, 5f, 6f), Sunder = Stack(1f, 5f, 6f), Suppress = Stack(1f, 5f, 6f), Demoralize = Stack(1f, 5f, 6f), Slow = Stack(1f, 5f, 6f) };
            var second = new TraitSet { Bleed = Stack(2f, 10f, 4f), Puncture = Stack(2f, 10f, 4f), Sunder = Stack(2f, 10f, 4f), Suppress = Stack(2f, 10f, 4f), Demoralize = Stack(2f, 10f, 4f), Slow = Stack(2f, 10f, 4f) };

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
    public void Combine_AnUnsteadyRow_ScalesFourStrengths_AndNeverSeconds()
    {
        var first = Unsteady(0.2f, 5f, 25f, 10f, 6f);
        var second = Unsteady(0.1f, 2f, 10f, 4f, 4f);

        var merged = TraitMerge.Combine(first, 1.5f, second, 2f).Unsteady!;

        Assert.AreEqual(0.5f, merged.Chance, Delta);
        Assert.AreEqual(11.5f, merged.Morale, Delta);
        Assert.AreEqual(57.5f, merged.FearPercent, Delta);
        Assert.AreEqual(23f, merged.MeleePercent, Delta);
        Assert.AreEqual(6f, merged.Seconds, Delta);
        var single = TraitMerge.Combine(first, 1.5f, null, 1f).Unsteady!;
        Assert.AreEqual((0.3f, 7.5f, 37.5f, 15f, 6f), (single.Chance, single.Morale, single.FearPercent, single.MeleePercent, single.Seconds));
        Assert.IsNull(TraitMerge.Combine(new TraitSet(), 1f, new TraitSet(), 1f).Unsteady);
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
    public void Replace_AnOverridesMoraleRow_ReplacesTheBasesWhole_AndLeavesTheOther()
    {
        var baseSet = new TraitSet { Suppress = Stack(1.5f, 4.5f, 6f), Demoralize = Stack(1f, 4f, 6f) };

        var merged = TraitMerge.Replace(baseSet, Demoralize(2f, 3f, 4f));

        Assert.AreSame(baseSet.Suppress, merged.Suppress);
        Assert.AreEqual((2f, 3f, 4f), (merged.Demoralize!.Step, merged.Demoralize.Cap, merged.Demoralize.Seconds));
    }

    [TestMethod]
    public void Replace_AnOverridesSlow_ReplacesTheBasesWhole_AndABaseSlowStaysWithoutOne()
    {
        var baseSet = new TraitSet { Bleed = Stack(0.5f, 1f, 6f), Slow = Stack(30f, 45f, 5f) };

        var merged = TraitMerge.Replace(baseSet, Slow(10f, 20f, 3f));

        Assert.AreSame(baseSet.Bleed, merged.Bleed);
        Assert.AreEqual((10f, 20f, 3f), (merged.Slow!.Step, merged.Slow.Cap, merged.Slow.Seconds));
        Assert.AreSame(baseSet.Slow, TraitMerge.Replace(baseSet, Bleed(2f, 3f, 4f)).Slow);
    }

    [TestMethod]
    public void Replace_AnOverridesPuncture_ReplacesTheBasesWhole_AndABasePunctureStaysWithoutOne()
    {
        var baseSet = new TraitSet { Puncture = Stack(0.5f, 1f, 6f), Slow = Stack(30f, 45f, 5f) };

        var merged = TraitMerge.Replace(baseSet, Puncture(1f, 2f, 4f));

        Assert.AreEqual((1f, 2f, 4f), (merged.Puncture!.Step, merged.Puncture.Cap, merged.Puncture.Seconds));
        Assert.AreSame(baseSet.Slow, merged.Slow);
        Assert.AreSame(baseSet.Puncture, TraitMerge.Replace(baseSet, Slow(10f, 20f, 3f)).Puncture);
    }

    [TestMethod]
    public void Replace_AnOverridesUnsteady_ReplacesTheBasesWhole_AndABaseUnsteadyStaysWithoutOne()
    {
        var baseSet = new TraitSet { Unsteady = Unsteady(0.25f, 5f, 25f, 10f, 6f).Unsteady, Slow = Stack(30f, 45f, 5f) };

        var merged = TraitMerge.Replace(baseSet, Unsteady(0.1f, 3f, 15f, 5f, 4f));

        Assert.AreEqual((0.1f, 3f, 15f, 5f, 4f), (merged.Unsteady!.Chance, merged.Unsteady.Morale, merged.Unsteady.FearPercent, merged.Unsteady.MeleePercent, merged.Unsteady.Seconds));
        Assert.AreSame(baseSet.Slow, merged.Slow);
        Assert.AreSame(baseSet.Unsteady, TraitMerge.Replace(baseSet, Slow(10f, 20f, 3f)).Unsteady);
    }

    [TestMethod]
    public void Build_ASlow_IsHeldToHalfOfTheSpeed()
    {
        var slow = TroopTraitsBuilder.Build(Slow(45f, 67.5f, 5f), NoRaces).Slow!;

        Assert.AreEqual((45f, 50f, 5f), (slow.Step, slow.Cap, slow.Seconds), "a legendary pikeman's row is 30 and 45 times 1.5");
        Assert.AreEqual(EffectLimits.SlowStepMax, TroopTraitsBuilder.Build(Slow(60f, 60f, 5f), NoRaces).Slow!.Step, "one hit takes no more than that either");
    }

    [TestMethod]
    public void Build_AStack_IsHeldToItsOwnLimits()
    {
        var traits = TroopTraitsBuilder.Build(new TraitSet { Bleed = Stack(99f, 99f, 99f), Puncture = Stack(99f, 99f, 99f), Sunder = Stack(99f, 99f, 0f) }, NoRaces);

        Assert.AreEqual(EffectLimits.BleedStepMax, traits.Bleed!.Step, Delta);
        Assert.AreEqual(EffectLimits.BleedCapMax, traits.Bleed.Cap, Delta);
        Assert.AreEqual(EffectLimits.MaxSeconds, traits.Bleed.Seconds, Delta);
        Assert.AreEqual(EffectLimits.BleedStepMax, traits.Puncture!.Step, Delta);
        Assert.AreEqual(EffectLimits.BleedCapMax, traits.Puncture.Cap, Delta);
        Assert.AreEqual(EffectLimits.MaxSeconds, traits.Puncture.Seconds, Delta);
        Assert.AreEqual(EffectLimits.SunderStepMax, traits.Sunder!.Step, Delta);
        Assert.AreEqual(EffectLimits.SunderCapMax, traits.Sunder.Cap, Delta);
        Assert.AreEqual(EffectLimits.MinSeconds, traits.Sunder.Seconds, Delta);
    }

    [TestMethod]
    public void Build_AMoraleStack_IsHeldToTheMoraleLimits()
    {
        var traits = TroopTraitsBuilder.Build(new TraitSet { Suppress = Stack(99f, 99f, 6f), Demoralize = Stack(99f, 99f, 6f) }, NoRaces);

        foreach (var stack in new[] { traits.Suppress!, traits.Demoralize! })
            Assert.AreEqual((EffectLimits.MoraleStepMax, EffectLimits.MoraleCapMax), (stack.Step, stack.Cap));
    }

    [TestMethod]
    public void Build_AnEffectThatComesToNothing_BuildsNoTrait()
    {
        foreach (var set in new[] { Bleed(0f, 5f, 6f), Bleed(1f, 0f, 6f), Bleed(float.NaN, 5f, 6f), Bleed(-1f, 5f, 6f), Puncture(0f, 1f, 6f), Puncture(float.NaN, 1f, 6f), Sunder(5f, float.NaN, 8f), Stun(0f, "Mace"), Stun(float.NaN, "Mace"), Stun(0.05f), Stun(0.05f, "Hammer"), Unsteady(0f, 5f, 25f, 10f, 6f), Unsteady(float.NaN, 5f, 25f, 10f, 6f) })
            Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(set, NoRaces));
        Assert.AreEqual(EffectLimits.MinSeconds, TroopTraitsBuilder.Build(Bleed(1f, 5f, float.NaN), NoRaces).Bleed!.Seconds, Delta, "a time that is no number is the shortest");
        Assert.AreEqual(EffectLimits.MinSeconds, TroopTraitsBuilder.Build(Unsteady(0.25f, 5f, 25f, 10f, float.NaN), NoRaces).Unsteady!.Seconds, Delta);
    }

    [TestMethod]
    public void Build_AnUnsteadyRow_IsHeldToItsPostMergeLimits()
    {
        var capped = TroopTraitsBuilder.Build(Unsteady(0.9f, 20f, 99f, 50f, 30f), NoRaces).Unsteady!;

        Assert.AreEqual(0.5f, capped.Chance, Delta);
        Assert.AreEqual(10f, capped.Morale, Delta);
        Assert.AreEqual(50f, capped.FearPercent, Delta);
        Assert.AreEqual(20f, capped.MeleePercent, Delta);
        Assert.AreEqual(15f, capped.Seconds, Delta);
        Assert.AreEqual(1f, TroopTraitsBuilder.Build(Unsteady(0.2f, 5f, 25f, 10f, 0.2f), NoRaces).Unsteady!.Seconds, Delta);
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
        foreach (var set in new[] { Bleed(1f, 5f, 6f), Puncture(0.5f, 1f, 6f), Sunder(5f, 25f, 8f), Stun(0.05f, "Mace"), Suppress(1.5f, 4.5f, 6f), Demoralize(1f, 4f, 6f), Slow(30f, 45f, 5f), Unsteady(0.25f, 5f, 25f, 10f, 6f) })
        {
            var traits = TroopTraitsBuilder.Build(set, NoRaces);

            Assert.IsFalse(traits.IsEmpty);
            Assert.IsFalse(traits.HasAttackerTraits, "a man with only an effect adds nothing to the damage hook");
            Assert.IsFalse(traits.HasVictimTraits);
            Assert.AreEqual(set.Stun == null && set.Suppress == null, traits.HasMeleeEffect, "a stun is asked at the knockdown, and a suppressing missile is no melee hit");
        }
    }
}
