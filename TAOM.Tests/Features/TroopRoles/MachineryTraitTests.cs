using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Infrastructure;

// The war machine function and its two traits (#1670 slice 3): ramCharge, a percent on a mount's horse charge damage, and mountWeakness, a percent more
// damage a missile does to the mount of a troop that has it. The loader, the validator, the merge, the builder, the arithmetic, the counts and the order
// of the damage hook's branches. None of them reads the shipped file or builds an engine type.

namespace TAOM.Tests.Features.TroopRoles;

[TestClass]
public class MachineryTraitTests
{
    private const float Delta = 0.0001f;
    private static readonly IReadOnlyDictionary<string, int> NoRaces = new Dictionary<string, int>();

    private string _tempDir = null!;
    private string _configDir = null!;
    private TroopRolesConfigProvider _sut = null!;

    [TestInitialize]
    public void Setup()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "TAOM_TroopRolesMachinery_" + Path.GetRandomFileName());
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

    private TroopRolesConfig LoadMachinery(string traits)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ \"functions\": { \"machinery\": { " + traits + " } } }");
        return _sut.GetConfig();
    }

    private static TraitSet Ram(float percent) => new TraitSet { RamCharge = new RamChargeRow { DamagePercent = percent } };

    private static TraitSet Weak(float percent) => new TraitSet { MountWeakness = new MountWeaknessRow { MissilePercent = percent } };

    private static TraitSet Both(float ram, float weak) =>
        new TraitSet { RamCharge = new RamChargeRow { DamagePercent = ram }, MountWeakness = new MountWeaknessRow { MissilePercent = weak } };

    // ---- the function's name ----

    [TestMethod]
    public void Machinery_IsAFunctionNameOfTheData_BothWays()
    {
        Assert.IsTrue(TroopRoleNames.TryFunction("machinery", out var function));
        Assert.AreEqual(TroopRoleFunction.Machinery, function);
        Assert.AreEqual("machinery", TroopRoleNames.NameOf(TroopRoleFunction.Machinery));
        Assert.IsFalse(TroopRoleNames.TryFunction("Machinery", out _), "a name is exact");
    }

    [TestMethod]
    public void Charioteer_IsAFunctionNameOfTheData_BothWays_AndTheLastMemberOfTheEnum()
    {
        Assert.IsTrue(TroopRoleNames.TryFunction("charioteer", out var function));
        Assert.AreEqual(TroopRoleFunction.Charioteer, function);
        Assert.AreEqual("charioteer", TroopRoleNames.NameOf(TroopRoleFunction.Charioteer));
        Assert.AreEqual(TroopRoleFunction.Longbowman + 1, TroopRoleFunction.Charioteer, "appended after the last member, never inserted");
    }

    // ---- the loader and the validator ----

    [TestMethod]
    public void MachineryRow_LoadsBothTraits_WithNoSkip()
    {
        var config = LoadMachinery("\"ramCharge\": { \"damagePercent\": 100 }, \"mountWeakness\": { \"missilePercent\": 200 }");

        Assert.AreEqual(0, config.SkippedRows);
        var row = config.Functions[TroopRoleFunction.Machinery];
        Assert.AreEqual(100f, row.RamCharge!.DamagePercent, Delta);
        Assert.AreEqual(200f, row.MountWeakness!.MissilePercent, Delta);
    }

    [TestMethod]
    public void MachineryRow_WithAMemberTheTraitHasNot_IsSkipped()
    {
        var config = LoadMachinery("\"ramCharge\": { \"percent\": 100 }");

        Assert.AreEqual(1, config.SkippedRows);
        Assert.IsFalse(config.Functions.ContainsKey(TroopRoleFunction.Machinery));
    }

    [DataTestMethod]
    [DataRow(0f, 0f, true)]
    [DataRow(TraitValidator.RamChargeMax, 0f, true)]
    [DataRow(0f, TraitValidator.MountWeaknessMax, true)]
    [DataRow(-1f, 0f, false)]
    [DataRow(TraitValidator.RamChargeMax + 1f, 0f, false)]
    [DataRow(0f, -1f, false)]
    [DataRow(0f, TraitValidator.MountWeaknessMax + 1f, false)]
    [DataRow(float.NaN, 0f, false)]
    [DataRow(0f, float.PositiveInfinity, false)]
    public void TheValidator_HoldsEachPercentToZeroTo500_AndRefusesANumberThatIsNone(float ram, float weak, bool fine)
    {
        Assert.AreEqual(fine, TraitValidator.Problem(Both(ram, weak)) == null);
    }

    [TestMethod]
    public void TheValidator_NamesTheMemberThatIsWrong()
    {
        StringAssert.StartsWith(TraitValidator.Problem(Ram(-5f))!, "ramCharge.damagePercent must be a number from 0 to 500");
        StringAssert.StartsWith(TraitValidator.Problem(Weak(900f))!, "mountWeakness.missilePercent must be a number from 0 to 500");
    }

    [TestMethod]
    public void AnEntryWithADynamicCondition_MayNotCarryEither_BecauseNeitherIsAskedOfTheRule()
    {
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Ram(100f))!, "RamCharge cannot be in an entry with a dynamic condition");
        StringAssert.StartsWith(TraitValidator.DynamicProblem(Weak(200f))!, "MountWeakness cannot be in an entry with a dynamic condition");
    }

    // ---- the merge ----

    [TestMethod]
    public void Combine_ScalesTheRamByEachSidesFactor_AndAddsThem()
    {
        Assert.AreEqual(130f, TraitMerge.Combine(Ram(100f), 1.3f, null, 1f).RamCharge!.DamagePercent, Delta, "the machinery row at a rare culture's 1.3");
        Assert.AreEqual(150f, TraitMerge.Combine(Ram(100f), 1.3f, Ram(20f), 1f).RamCharge!.DamagePercent, Delta);
        Assert.IsNull(TraitMerge.Combine(new TraitSet(), 1f, new TraitSet(), 1f).RamCharge);
    }

    [TestMethod]
    public void Combine_NeverScalesTheMountWeakness_AndTheLargerRowStands()
    {
        Assert.AreEqual(200f, TraitMerge.Combine(Weak(200f), 1.3f, null, 1f).MountWeakness!.MissilePercent, Delta, "a rare's animals are no weaker");
        Assert.AreEqual(250f, TraitMerge.Combine(Weak(150f), 2f, Weak(250f), 0.5f).MountWeakness!.MissilePercent, Delta, "the larger, unscaled");
        Assert.AreEqual(200f, TraitMerge.Combine(Weak(200f), 1f, Weak(50f), 1f).MountWeakness!.MissilePercent, Delta, "two rows never add");
        Assert.AreEqual(80f, TraitMerge.Combine(null, 1f, Weak(80f), 1.4f).MountWeakness!.MissilePercent, Delta);
        Assert.IsNull(TraitMerge.Combine(new TraitSet(), 1f, new TraitSet(), 1f).MountWeakness);
    }

    [TestMethod]
    public void Replace_TakesTheOverridesTraitsWhole_AndKeepsTheBasesOthers()
    {
        var replaced = TraitMerge.Replace(Both(100f, 200f), Both(10f, 20f));
        Assert.AreEqual(10f, replaced.RamCharge!.DamagePercent, Delta);
        Assert.AreEqual(20f, replaced.MountWeakness!.MissilePercent, Delta);

        var kept = TraitMerge.Replace(Both(100f, 200f), Ram(0f));
        Assert.AreEqual(0f, kept.RamCharge!.DamagePercent, Delta, "an override of zero takes the ram away");
        Assert.AreEqual(200f, kept.MountWeakness!.MissilePercent, Delta);
    }

    // ---- the builder ----

    [TestMethod]
    public void TheBuilder_GivesBothPercents_BoundToTheirLimits()
    {
        var traits = TroopTraitsBuilder.Build(Both(130f, 200f), NoRaces);
        Assert.AreEqual(130f, traits.RamChargePercent, Delta);
        Assert.AreEqual(200f, traits.MountWeaknessPercent, Delta);
        Assert.IsFalse(traits.IsEmpty);

        var high = TroopTraitsBuilder.Build(Both(9000f, 9000f), NoRaces);
        Assert.AreEqual(TraitValidator.RamChargeMax, high.RamChargePercent, Delta, "the sum of rows is held to one row's limit");
        Assert.AreEqual(TraitValidator.MountWeaknessMax, high.MountWeaknessPercent, Delta);

        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(Both(float.NaN, float.NaN), NoRaces), "a percent that is no number builds as zero");
        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(Both(-50f, -50f), NoRaces), "below zero builds as zero");
        Assert.AreSame(TroopTraits.None, TroopTraitsBuilder.Build(Both(0f, 0f), NoRaces));
    }

    [TestMethod]
    public void TheBuilder_EachTraitAlone_IsAProfile_ButNeitherOpensTheWeaponDamagePath()
    {
        foreach (var set in new[] { Ram(100f), Weak(200f) })
        {
            var traits = TroopTraitsBuilder.Build(set, NoRaces);

            Assert.IsFalse(traits.IsEmpty);
            Assert.IsFalse(traits.HasAttackerTraits, "the ram is read on a horse charge's own branch, the weakness on a missile at the mount");
            Assert.IsFalse(traits.HasVictimTraits, "the weakness is the mount's, never the rider's own");
        }
    }

    // ---- the arithmetic ----

    private static TroopTraits Traits(float ram, float weak) => TroopTraitsBuilder.Build(Both(ram, weak), NoRaces);

    private static TroopBlow Blow(bool melee, bool victimIsMount) =>
        new TroopBlow(0f, melee, victimMounted: victimIsMount, victimIsMount: victimIsMount, victimRaceId: 0, weaponClassBit: 0UL, thrust: false);

    [TestMethod]
    public void RamDamage_IsTheDamageTimesOnePlusThePercent()
    {
        var service = new TroopRoleService();

        Assert.AreEqual(230f, service.RamDamage(Traits(130f, 0f), mountIsWarMachine: true, 100f), Delta);
        Assert.AreEqual(100f, service.RamDamage(Traits(0f, 200f), mountIsWarMachine: true, 100f), Delta, "no ram");
        Assert.AreEqual(100f, service.RamDamage(TroopTraits.None, mountIsWarMachine: true, 100f), Delta);
        Assert.AreEqual(0f, service.RamDamage(Traits(130f, 0f), mountIsWarMachine: true, 0f), Delta);
    }

    [TestMethod]
    public void RamDamage_OfAMountThatIsNoWarMachine_IsUnchanged_WhateverTheRidersRam()
    {
        Assert.AreEqual(100f, new TroopRoleService().RamDamage(Traits(130f, 0f), mountIsWarMachine: false, 100f), Delta,
            "a crewman who has taken a plain horse: the ram is the chariot's, not the man's");
    }

    [DataTestMethod]
    [DataRow(float.NaN)]
    [DataRow(float.PositiveInfinity)]
    [DataRow(-10f)]
    public void RamDamage_APercentThatIsNoBoost_LeavesTheDamage(float percent)
    {
        var rider = new TroopTraits { RamChargePercent = percent };

        Assert.AreEqual(100f, new TroopRoleService().RamDamage(rider, mountIsWarMachine: true, 100f), Delta);
    }

    [DataTestMethod]
    [DataRow(true, true, true, 200f)]
    [DataRow(true, false, true, 0f)]
    [DataRow(false, true, true, 0f)]
    [DataRow(false, false, true, 0f)]
    [DataRow(true, true, false, 0f)]
    public void MountWeaknessPercent_IsTheRidersPercent_ForAMissileAtAWarMachineMountOnly(bool victimIsMount, bool missile, bool warMachine, float expected)
    {
        Assert.AreEqual(expected, new TroopRoleService().MountWeaknessPercent(Traits(0f, 200f), victimIsMount, missile, warMachine), Delta);
    }

    // ---- the war machine mounts (classifier.mountRoles) ----

    private TroopRolesConfig LoadClassifier(string classifier)
    {
        File.WriteAllText(Path.Combine(_configDir, "troop_roles.json"), "{ \"classifier\": " + classifier + " }");
        return _sut.GetConfig();
    }

    [TestMethod]
    public void GetConfig_TheMountRolesOfTheClassifier_LoadTheMachineryMountsOnly()
    {
        var config = LoadClassifier("{ \"mountRoles\": { \"_note\": \"x\", \"chariot_a\": { \"function\": \"machinery\" }, "
                                    + "\"Item.chariot_b\": { \"function\": \"machinery\" }, \"mumak\": { \"weight\": \"colossal\", \"function\": \"beast\" } } }");

        CollectionAssert.AreEquivalent(new[] { "chariot_a", "chariot_b" }, new List<string>(config.WarMachineMounts),
            "a beast's mount is no war machine; the Item. prefix is dropped as the tool drops it");
        Assert.AreEqual(0, config.SkippedRows);
    }

    [TestMethod]
    public void GetConfig_ACharioteerMountRow_IsAWarMachineMountToo()
    {
        var config = LoadClassifier("{ \"mountRoles\": { \"chariot_a\": { \"function\": \"charioteer\" }, \"ram_a\": { \"function\": \"machinery\" } } }");

        CollectionAssert.AreEquivalent(new[] { "chariot_a", "ram_a" }, new List<string>(config.WarMachineMounts));
        Assert.AreEqual(0, config.SkippedRows);
    }

    [DataTestMethod]
    [DataRow("{}")]
    [DataRow("{ \"mountRoles\": null }")]
    [DataRow("{ \"lightBelow\": 0.8 }")]
    public void GetConfig_NoMountRoles_IsNoWarMachineMountAndNoSkip(string classifier)
    {
        var config = LoadClassifier(classifier);

        Assert.AreEqual(0, config.WarMachineMounts.Count);
        Assert.AreEqual(0, config.SkippedRows);
    }

    [DataTestMethod]
    [DataRow("{ \"mountRoles\": [ \"chariot_a\" ] }", 0)]
    [DataRow("[ \"mountRoles\" ]", 0)]
    [DataRow("\"mountRoles\"", 0)]
    [DataRow("{ \"mountRoles\": { \"chariot_a\": \"machinery\", \"chariot_b\": { \"function\": \"machinery\" } } }", 1)]
    [DataRow("{ \"mountRoles\": { \"chariot_a\": { \"function\": \"machinary\" }, \"chariot_b\": { \"function\": \"machinery\" } } }", 1)]
    public void GetConfig_ABadMountRolesBlockOrRow_IsSkippedWithOneCount(string classifier, int kept)
    {
        var config = LoadClassifier(classifier);

        Assert.AreEqual(kept, config.WarMachineMounts.Count);
        Assert.AreEqual(1, config.SkippedRows);
    }

    [TestMethod]
    public void IsWarMachineMount_IsTrueForAMountTheDataNamesOnly()
    {
        var config = new TroopRolesConfig();
        config.WarMachineMounts.Add("chariot_a");
        var resolver = TroopRolesTestData.Resolver(config);

        Assert.IsTrue(resolver.IsWarMachineMount("chariot_a"));
        Assert.IsFalse(resolver.IsWarMachineMount("plain_horse"));
        Assert.IsFalse(resolver.IsWarMachineMount(null));
        Assert.IsFalse(resolver.IsWarMachineMount("Chariot_A"), "an item id is exact");
    }

    [TestMethod]
    public void ScaleDamage_AMissileAtTheMount_TakesTheWeakness_AsOneMoreFactor_AndFlagsIt()
    {
        var service = new TroopRoleService();
        var blow = Blow(melee: false, victimIsMount: true);

        var scaled = service.ScaleDamage(TroopTraits.None, TroopTraits.None, in blow, 100f, out var applied, mountWeakPercent: 200f);

        Assert.AreEqual(300f, scaled, Delta);
        Assert.AreEqual(DamageRules.MountWeak, applied);
    }

    [TestMethod]
    public void ScaleDamage_TheWeakness_MultipliesTheAttackersMissileMight()
    {
        var service = new TroopRoleService();
        var archer = TroopTraitsBuilder.Build(new TraitSet { Might = new MightRow { MissilePercent = 10f } }, NoRaces);
        var blow = Blow(melee: false, victimIsMount: true);

        var scaled = service.ScaleDamage(archer, TroopTraits.None, in blow, 100f, out var applied, mountWeakPercent: 200f);

        Assert.AreEqual(330f, scaled, Delta);
        Assert.AreEqual(DamageRules.Might | DamageRules.MountWeak, applied);
    }

    [DataTestMethod]
    [DataRow(true, true, 200f)]
    [DataRow(false, false, 200f)]
    [DataRow(false, true, 0f)]
    [DataRow(false, true, -50f)]
    [DataRow(false, true, float.NaN)]
    [DataRow(false, true, float.PositiveInfinity)]
    public void ScaleDamage_TheWeakness_DoesNothing_OnAMeleeBlowOrTheRider_OrAsAPercentThatIsNoBoost(bool melee, bool victimIsMount, float percent)
    {
        var blow = Blow(melee, victimIsMount);

        var scaled = new TroopRoleService().ScaleDamage(TroopTraits.None, TroopTraits.None, in blow, 100f, out var applied, mountWeakPercent: percent);

        Assert.AreEqual(100f, scaled, Delta);
        Assert.AreEqual(DamageRules.None, applied);
    }

    [TestMethod]
    public void ScaleDamage_WithDynamicInputs_TakesTheWeaknessToo()
    {
        var blow = Blow(melee: false, victimIsMount: true);

        var scaled = new TroopRoleService().ScaleDamage(TroopTraits.None, TroopTraits.None, in blow, default, default, 100f, out var applied, mountWeakPercent: 200f);

        Assert.AreEqual(300f, scaled, Delta);
        Assert.AreEqual(DamageRules.MountWeak, applied);
    }

    // ---- the counts ----

    [TestMethod]
    public void CountBlow_TheRamAndTheWeakness_HaveCountsOfTheirOwn_AndNeverCountAsACharge()
    {
        var telemetry = new TroopRoleTelemetry();

        telemetry.CountBlow(DamageRules.Ram, changed: true);
        telemetry.CountBlow(DamageRules.MountWeak, changed: true);
        telemetry.CountBlow(DamageRules.MountWeak, changed: false);
        var counts = telemetry.Snapshot();

        Assert.AreEqual(1, counts.Ram);
        Assert.AreEqual(2, counts.MountWeak);
        Assert.AreEqual(0, counts.Charge);
        Assert.AreEqual(2, counts.Scaled);

        telemetry.Reset();
        Assert.AreEqual(0, telemetry.Snapshot().Ram);
        Assert.AreEqual(0, telemetry.Snapshot().MountWeak);
    }

    // ---- the order of the damage hook's branches ----

    private static string HookSource() => RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.cs", stripComments: true);

    private static string Body(string source, string signature)
    {
        var start = source.IndexOf(signature, System.StringComparison.Ordinal);
        Assert.IsTrue(start >= 0, signature);
        return source.Substring(start);
    }

    [TestMethod]
    public void ScaleDamage_TheRamBranch_StandsAfterTheCallCount_AndBeforeTheDecline()
    {
        var body = Body(HookSource(), "public static float ScaleDamage(in AttackInformation attack");

        var count = body.IndexOf("runtime.Telemetry.CountCall();", System.StringComparison.Ordinal);
        var ram = body.IndexOf("if (collision.IsHorseCharge)", System.StringComparison.Ordinal);
        var declined = body.IndexOf("Declined(in collision)", System.StringComparison.Ordinal);
        Assert.IsTrue(count > 0 && ram > count, "a ram blow counts as a call on the damage line");
        Assert.IsTrue(declined > ram, "the decline holds the horse charge, so the ram must be asked first");
        StringAssert.Contains(body.Substring(ram, declined - ram), "return RamCharge(runtime, in attack, in collision, damage);");
    }

    [TestMethod]
    public void TheMountTest_ReadsTheChargingMountAndTheMountHit_NeverTheRider()
    {
        var ram = Body(RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleHooks.Machinery.cs", stripComments: true), "internal static float RamCharge(");
        var scale = Body(HookSource(), "public static float ScaleDamage(in AttackInformation attack");

        StringAssert.Contains(ram, "runtime.IsWarMachineMount(attack.AttackerAgent)", "on a horse charge the attacker agent is the mount (AttackInformation.cs:163, 334)");
        StringAssert.Contains(scale, "runtime.IsWarMachineMount(attack.VictimAgent)", "on a blow at a mount the victim agent is the mount (AttackInformation.cs:164, 260)");
    }

    [TestMethod]
    public void TheMountItem_IsReadFromTheMountAgentsHorseSlot()
    {
        var runtime = RepoPaths.ReadSource("Main/Features/TroopRoles/Hooks/TroopRoleRuntime.cs", stripComments: true);

        StringAssert.Contains(runtime, "SpawnEquipment?[EquipmentIndex.Horse].Item?.StringId",
            "Mission.SpawnAgent and SpawnMonster give a mount agent a spawn equipment whose Horse slot (ArmorItemEndSlot, 10) is its own item (Mission.cs:4319-4325, 4445-4450)");
    }

    [TestMethod]
    public void Declined_StillHoldsTheHorseCharge_SoTheKnockdownAndTheWardStillStepAside()
    {
        var body = Body(HookSource(), "private static bool Declined(in AttackCollisionData collision)");
        var end = body.IndexOf(';');

        StringAssert.Contains(body.Substring(0, end), "collision.IsHorseCharge");
        StringAssert.Contains(body.Substring(0, end), "collision.AttackBlockedWithShield");
        StringAssert.Contains(body.Substring(0, end), "collision.IsFallDamage");
    }

    [TestMethod]
    public void ScaleDamage_ReadsTheMountsRider_BeforeTheEarlyReturn_SoAWeaknessAloneEntersTheArithmetic()
    {
        var body = Body(HookSource(), "public static float ScaleDamage(in AttackInformation attack");

        var rider = body.IndexOf("runtime.ProfileOf(attack.VictimRiderAgentCharacter)", System.StringComparison.Ordinal);
        var early = body.IndexOf("if (!attacker.HasAttackerTraits", System.StringComparison.Ordinal);
        Assert.IsTrue(rider > 0 && rider < early);
        StringAssert.Contains(body.Substring(early, body.IndexOf("return ApplyUnsteadyDamage(", early, System.StringComparison.Ordinal) - early), "mountWeak == 0f");
    }
}
