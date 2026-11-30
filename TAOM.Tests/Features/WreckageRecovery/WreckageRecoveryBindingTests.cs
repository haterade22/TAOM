using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using DryIoc;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.BattleWreckages;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.Localization;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.AlignmentDesertion;
using TAOM.Features.WreckageRecovery;
using TAOM.Features.WreckageRecovery.Hooks;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.WreckageRecovery;

/// <summary>
/// Pins the vanilla seams Wreckage Recovery (Patch178, #1644) rides against the installed engine: the private members
/// <see cref="WreckageRecoveryAccess"/> binds, the parameter name Harmony binds by, the one anchor each transpiler
/// needs, and the category's patch count on a real apply.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class WreckageRecoveryBindingTests
{
    private static bool _gameLoaded;
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    private static void RequireGame()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));
    }

    private static MethodInfo Method(string name)
    {
        RequireGame();
        var method = typeof(BattleWreckageCampaignBehavior).GetMethod(name, Any);
        Assert.IsNotNull(method, name + " did not resolve");
        return method!;
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void PrivateMembers_KeepTheShapesTheAccessBinds()
    {
        RequireGame();
        var type = typeof(BattleWreckageCampaignBehavior);
        Assert.AreEqual(typeof(BattleWreckage), type.GetField("_encounteredBattleWreckage", Any)?.FieldType);
        Assert.AreEqual(typeof(int), type.GetField("_recoverTroopCountsToAdd", Any)?.FieldType);
        Assert.AreEqual(typeof(CampaignTime), type.GetField("_requiredInvestigationDuration", Any)?.FieldType);
        Assert.AreEqual(typeof(int), Method("GetRecoverTroopsTierLimit").ReturnType);
        CollectionAssert.AreEqual(new[] { typeof(int) }, Method("GetEffectiveTroopCountToRecover").GetParameters().Select(p => p.ParameterType).ToArray());
        CollectionAssert.AreEqual(new[] { typeof(TroopRoster) }, Method("AddLootedTroop").GetParameters().Select(p => p.ParameterType).ToArray());
        CollectionAssert.AreEqual(new[] { typeof(TextObject) }, Method("AddConsequenceExplanation").GetParameters().Select(p => p.ParameterType).ToArray());
        // Touching the class runs its static initializer, which builds every delegate above.
        Assert.IsNotNull(WreckageRecoveryAccess.EffectiveCount);
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void RecoverTroopsCondition_TakesOneParameterNamedWreckage_AsThePostfixBindsIt()
    {
        var parameters = Method("RecoverTroopsCondition").GetParameters();

        Assert.AreEqual(1, parameters.Length);
        Assert.AreEqual("wreckage", parameters[0].Name);
        Assert.AreEqual(typeof(BattleWreckage), parameters[0].ParameterType);
        Assert.AreEqual("wreckage", typeof(Patch178_RecoverCondition).GetMethod("Postfix")!.GetParameters()[1].Name);
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void RollCap_InsertsTheCapAfterTheOneRoll_AndASecondPassChangesNothing()
    {
        var original = PatchProcessor.GetOriginalInstructions(Method("CalculateAndShowRecoverTroopsDecision")).ToList();
        Assert.AreEqual(1, original.Count(i => i.Calls(Patch178_RecoverRollCap.Roll!)));

        var once = Patch178_RecoverRollCap.Transpiler(original).ToList();
        var at = once.FindIndex(i => i.Calls(Patch178_RecoverRollCap.Roll!));
        Assert.AreEqual(OpCodes.Ldarg_0, once[at + 1].opcode);
        Assert.IsTrue(once[at + 2].Calls(Patch178_RecoverRollCap.Cap!));

        var twice = Patch178_RecoverRollCap.Transpiler(once).ToList();
        Assert.AreEqual(once.Count, twice.Count);
        Assert.AreEqual(1, twice.Count(i => i.Calls(Patch178_RecoverRollCap.Cap!)));
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void Surgeon_SwapsTheOneHighestSkillCall_ForTheSameShapedSurgeonCall()
    {
        var original = PatchProcessor.GetOriginalInstructions(Method("GetEffectiveTroopCountToRecover")).ToList();
        Assert.AreEqual(1, original.Count(i => i.Calls(Patch178_RecoverSurgeon.HighestSkill!)));
        CollectionAssert.AreEqual(
            Patch178_RecoverSurgeon.HighestSkill!.GetParameters().Select(p => p.ParameterType).ToArray(),
            Patch178_RecoverSurgeon.Surgeon!.GetParameters().Select(p => p.ParameterType).ToArray());
        Assert.AreEqual(Patch178_RecoverSurgeon.HighestSkill!.ReturnType, Patch178_RecoverSurgeon.Surgeon!.ReturnType);

        var swapped = Patch178_RecoverSurgeon.Transpiler(original).ToList();

        Assert.AreEqual(original.Count, swapped.Count);
        Assert.AreEqual(0, swapped.Count(i => i.Calls(Patch178_RecoverSurgeon.HighestSkill!)));
        Assert.AreEqual(1, swapped.Count(i => i.Calls(Patch178_RecoverSurgeon.Surgeon!)));

        var twice = Patch178_RecoverSurgeon.Transpiler(swapped).ToList();
        Assert.AreEqual(1, twice.Count(i => i.Calls(Patch178_RecoverSurgeon.Surgeon!)));
    }

    private static List<CodeInstruction> Body(MethodInfo anchor, int anchors)
    {
        var body = new List<CodeInstruction> { new(OpCodes.Nop) };
        for (var i = 0; i < anchors; i++)
            body.Add(new CodeInstruction(OpCodes.Call, anchor));
        body.Add(new CodeInstruction(OpCodes.Ret));
        return body;
    }

    private static void AssertUnchanged(List<CodeInstruction> before, List<CodeInstruction> after)
    {
        Assert.AreEqual(before.Count, after.Count);
        for (var i = 0; i < before.Count; i++)
        {
            Assert.AreEqual(before[i].opcode, after[i].opcode, "opcode " + i);
            Assert.AreSame(before[i].operand, after[i].operand, "operand " + i);
        }
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(2)]
    public void RollCap_WithoutExactlyOneRoll_ReturnsTheBodyUnchanged(int anchors)
    {
        RequireGame();
        var body = Body(Patch178_RecoverRollCap.Roll!, anchors);
        var copy = body.Select(i => new CodeInstruction(i)).ToList();

        AssertUnchanged(copy, Patch178_RecoverRollCap.Transpiler(body).ToList());
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(2)]
    public void Surgeon_WithoutExactlyOneHighestSkillCall_ReturnsTheBodyUnchanged(int anchors)
    {
        RequireGame();
        var body = Body(Patch178_RecoverSurgeon.HighestSkill!, anchors);
        var copy = body.Select(i => new CodeInstruction(i)).ToList();

        AssertUnchanged(copy, Patch178_RecoverSurgeon.Transpiler(body).ToList());
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void PatchCategory_AppliedToTheInstalledEngine_AttachesEachPatchOnce_AndTheJitAccepts()
    {
        const string id = "taom.tests.wreckagerecovery.jit";
        var harmony = new Harmony(id);
        try
        {
            PatchCategoryIndex.Build(typeof(WreckageRecoveryModule).Assembly).Apply(harmony, WreckageRecoveryModule.PatchCategory);

            void Expect(string method, int prefixes, int postfixes, int transpilers)
            {
                var info = Harmony.GetPatchInfo(Method(method));
                Assert.IsNotNull(info, method + " was not patched");
                Assert.AreEqual(prefixes, info!.Prefixes.Count(p => p.owner == id), method + " prefixes");
                Assert.AreEqual(postfixes, info.Postfixes.Count(p => p.owner == id), method + " postfixes");
                Assert.AreEqual(transpilers, info.Transpilers.Count(p => p.owner == id), method + " transpilers");
                RuntimeHelpers.PrepareMethod(Method(method).MethodHandle);
            }

            Expect("RecoverTroopsCondition", 0, 1, 0);
            Expect("ApplyRecoverTroopsReward", 1, 0, 0);
            Expect("game_menu_recover_troops_decision_init", 0, 1, 0);
            Expect("CalculateAndShowRecoverTroopsDecision", 0, 0, 1);
            Expect("GetEffectiveTroopCountToRecover", 0, 0, 1);
        }
        finally
        {
            harmony.UnpatchAll(id);
        }
    }
}

/// <summary>Wiring guard for Wreckage Recovery (Patch178).</summary>
[TestClass]
public class WreckageRecoveryWiringTests
{
    [TestMethod]
    public void FeatureModules_ListTheModuleOnce()
        => Assert.AreEqual(1, FeatureModules.All.OfType<WreckageRecoveryModule>().Count());

    [TestMethod]
    public void TheModule_AppliesPatch178AtGameInit_AndOwnsNoSaveData()
    {
        var module = new WreckageRecoveryModule();
        var decls = module.PatchCategories.ToList();

        Assert.AreEqual("WreckageRecovery", module.Id);
        Assert.IsNull(module.ParkedReason);
        Assert.IsFalse(module.OwnsSaveData);
        Assert.AreEqual(1, decls.Count);
        Assert.AreEqual("Patch178_WreckageRecovery", decls[0].Category);
        Assert.AreEqual(ApplyPhase.GameInit, decls[0].Phase);
    }

    [TestMethod]
    [TestCategory("RequiresGame")] // WreckageRecoveryAccess's static initializer binds private engine members.
    public void InitializeStatics_HandsTheAccessTheRecruitGuard()
    {
        var guardField = typeof(WreckageRecoveryAccess).GetField("_guard", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(guardField, "the _guard static was renamed");
        var guard = Substitute.For<IDesertionRecruitGuard>();
        try
        {
            using var container = new Container();
            container.RegisterInstance(guard);
            container.RegisterInstance(Substitute.For<IModLogger>());

            new WreckageRecoveryModule().InitializeStatics(container);

            Assert.AreSame(guard, guardField!.GetValue(null));
            Assert.IsTrue(WreckageRecoveryAccess.IsReady);
        }
        finally
        {
            WreckageRecoveryAccess.Initialize(null!, null!);
        }
    }
}

/// <summary>
/// The Patch178 boundary without a campaign (#1644 review): a behavior built with no constructor has no battle site, so
/// the pool is empty; a null behavior makes the field read throw, which must keep vanilla's value.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class WreckageRecoveryBoundaryTests
{
    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    [TestInitialize]
    public void Ready()
    {
        if (!_gameLoaded)
            Assert.Inconclusive("Game assemblies not loaded.");
        WreckageRecoveryAccess.Initialize(Substitute.For<IDesertionRecruitGuard>(), Substitute.For<IModLogger>());
    }

    [TestCleanup]
    public void Clear() => WreckageRecoveryAccess.Initialize(null!, null!);

    private static BattleWreckageCampaignBehavior NoSite()
        => (BattleWreckageCampaignBehavior)FormatterServices.GetUninitializedObject(typeof(BattleWreckageCampaignBehavior));

    [TestMethod]
    public void ConditionPostfix_WithNoRecoverableWounded_TurnsVanillasTrueIntoFalse()
    {
        var result = true;

        Patch178_RecoverCondition.Postfix(NoSite(), null!, ref result);

        Assert.IsFalse(result);
    }

    [TestMethod]
    public void CapRolled_WithNoBattleSite_CapsTheRollToZero()
        => Assert.AreEqual(0, WreckageRecoveryAccess.CapRolled(5, NoSite()));

    [TestMethod]
    public void CapRolled_WhenTheReadThrows_KeepsVanillasRoll()
        => Assert.AreEqual(5, WreckageRecoveryAccess.CapRolled(5, null!));

    [TestMethod]
    public void Surgeon_OfANullParty_IsNull_WhereVanillasHelperWouldThrow()
        => Assert.IsNull(WreckageRecoveryAccess.Surgeon(null, null!));
}
