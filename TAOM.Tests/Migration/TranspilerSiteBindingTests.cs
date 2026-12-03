using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Core.Diagnostics;
using TAOM.Core.Logging;
using TAOM.Features.BannerColorPersistence;
using TAOM.Features.BannerColorPersistence.Hooks;
using TAOM.Features.CastleRecruitment.Hooks;
using TAOM.Features.CharacterSelection.Patches;
using TAOM.Features.Enlistment.Hooks;
using TAOM.Features.GarrisonStrength.Hooks;
using TAOM.Features.PartyIconScale;
using TAOM.Features.PartyIconScale.Hooks;
using TAOM.Features.SiegeClock.Hooks;

namespace TAOM.Tests.Migration;

/// <summary>
/// Proves TAOM's transpilers still FIND their IL sites in the installed engine.
///
/// <para>
/// <see cref="HarmonyPatchBindingTests"/> verifies that a patch's TARGET resolves. It cannot see
/// whether the transpiler that runs against that target still matches anything inside it, and every
/// TAOM transpiler is deliberately fail-SAFE: when its anchor is missing it logs a warning and
/// returns the instruction stream unmodified. That is the right runtime behaviour (a re-apply must
/// never crash) and the worst possible test behaviour, because the feature silently stops working
/// while every existing gate stays green.
/// </para>
///
/// <para>
/// The check feeds the REAL engine IL, read with Harmony's own
/// <c>PatchProcessor.GetOriginalInstructions</c>, through the production transpiler and asserts the
/// logger received no warning. Every fail-safe path announces itself through <see cref="IModLogger"/>,
/// so "no warning" is the proof the site resolved. This complements the existing transpiler unit
/// tests, which build synthetic <see cref="CodeInstruction"/> lists and therefore validate the
/// matcher rather than the engine.
/// </para>
///
/// Added at the v1.5.0 bump, which broke exactly this class of binding without turning anything red.
/// </summary>
[TestClass]
public class TranspilerSiteBindingTests
{
    private static bool _gameLoaded;

    [ClassInitialize]
    public static void Init(TestContext _) => _gameLoaded = GameAssemblies.EnsureLoaded();

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void BannerColorTranspiler_FindsBothFactionColourSites_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");

        var target = MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch.TargetMethod();
        Assert.IsNotNull(target,
            "SandBox.View.SandBoxViewHelpers+MobilePartyVisualHelper.GetHumanAgentPartyVisual did not resolve. " +
            "Party-icon clan colours are silently disabled.");

        var il = PatchProcessor.GetOriginalInstructions((MethodBase)target!).ToList();
        var logger = Substitute.For<IModLogger>();

        var rewritten = BannerColorTranspiler.Rewrite(
            il,
            AccessTools.Method(typeof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch),
                nameof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch.ResolveColor1)),
            AccessTools.Method(typeof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch),
                nameof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch.ResolveColor2)),
            logger);

        logger.DidNotReceive().LogWarning(Arg.Any<string>());

        // Two sites, two instructions inserted each.
        Assert.AreEqual(il.Count + 4, rewritten.Count,
            "Expected exactly two colour sites to be rewritten (ldarg.2 + call per site).");
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void PartyIconScale_IconSites_StillResolve_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");

        var target = Patch53_PartyIconScale.TargetMethod();
        Assert.IsNotNull(target, "MobilePartyVisual.AddCharacterToPartyIcon did not resolve.");

        var il = PatchProcessor.GetOriginalInstructions((MethodBase)target!).ToList();
        var logger = Substitute.For<IModLogger>();
        var getScale = AccessTools.Method(typeof(PartyIconScaleConfig), nameof(PartyIconScaleConfig.GetScale));

        PartyIconScaleTranspiler.RewriteIconSites(il, getScale, logger);

        // Covers the mount site AND v1.5.0's new hardcoded human world-frame ApplyScaleLocal(0.3f).
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void PartyIconScale_RelocatedPeopleSite_StillResolves_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");

        var target = Patch53_PartyIconScaleHumanVisual.TargetMethod();
        Assert.IsNotNull(target,
            "MobilePartyVisualHelper.GetHumanAgentPartyVisual did not resolve. The leader-figure "
            + "scale slider is silently inert.");

        var il = PatchProcessor.GetOriginalInstructions((MethodBase)target!).ToList();
        var logger = Substitute.For<IModLogger>();
        var getScale = AccessTools.Method(typeof(PartyIconScaleConfig), nameof(PartyIconScaleConfig.GetScale));

        PartyIconScaleTranspiler.RewriteHumanVisualSite(il, getScale, logger);

        logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void PartyIconScale_PackAnimalSite_StillResolves_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");

        var target = Patch53_PartyIconScalePackAnimal.TargetMethod();
        Assert.IsNotNull(target, "MobilePartyVisual.AddMountToPartyIcon did not resolve.");

        var il = PatchProcessor.GetOriginalInstructions(target!).ToList();
        var logger = Substitute.For<IModLogger>();
        var getScale = AccessTools.Method(typeof(PartyIconScaleConfig), nameof(PartyIconScaleConfig.GetScale));

        var rewritten = PartyIconScaleTranspiler.RewritePackAnimalSite(il, getScale, logger);

        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        Assert.AreEqual(1, rewritten.Count(i => Equals(i.operand, getScale)));
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void CastleRecruitment_AiHourlyTickGate_StillResolves_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");

        var target = Patch42_AiHourlyTick_Transpiler.TargetMethod();
        Assert.IsNotNull(target,
            "AiVisitSettlementBehavior.AiHourlyTick did not resolve. AI lords no longer score castles for recruitment.");

        var il = PatchProcessor.GetOriginalInstructions((MethodBase)target!).ToList();
        var logger = Substitute.For<IModLogger>();

        var rewritten = CastleAiTranspiler.SwapIsCastleGate(il, logger);

        logger.DidNotReceive().LogWarning(Arg.Any<string>());

        var toggle = AccessTools.Method(typeof(CastleAiToggle), nameof(CastleAiToggle.IsExcludedFromRecruitScoring));
        Assert.AreEqual(1, rewritten.Count(ci => ci.operand is MethodInfo mi && mi == toggle),
            "Expected exactly one IsCastle gate to be swapped for CastleAiToggle.IsExcludedFromRecruitScoring.");
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void AssaultClock_SwapsBothSites_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");

        var target = BesiegerCamp_StartingAssaultOnBesiegedSettlementIsLogical_Patch.TargetMethod();
        Assert.IsNotNull(target, "BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical did not resolve. The siege clock is silently off.");

        var il = PatchProcessor.GetOriginalInstructions((MethodBase)target!).ToList();
        var logger = Substitute.For<IModLogger>();
        var saved = SelfDisables.Ledger;
        SelfDisables.Ledger = new SelfDisableLedger();
        try
        {
            var rewritten = AssaultClockTranspiler.SwapClockStart(il, logger);

            logger.DidNotReceive().LogWarning(Arg.Any<string>());
            AssertNothingReported(SelfDisables.Ledger.Take());
            var hook = AccessTools.Method(typeof(AssaultClockHook), nameof(AssaultClockHook.ClockStart));
            var getter = AccessTools.PropertyGetter(typeof(TaleWorlds.CampaignSystem.Siege.SiegeEvent), nameof(TaleWorlds.CampaignSystem.Siege.SiegeEvent.SiegeStartTime));
            Assert.AreEqual(2, rewritten.Count(ci => ci.operand is MethodInfo mi && mi == hook), "both sites call the hook");
            Assert.AreEqual(0, rewritten.Count(ci => ci.operand is MethodInfo mi && mi == getter), "no getter call is left");
            var storm = AccessTools.Method(typeof(AssaultClockHook), nameof(AssaultClockHook.StormAdvantage));
            Assert.AreEqual(1, rewritten.Count(ci => ci.operand is MethodInfo mi && mi == storm), "the one advantage call goes through the hook");
            Assert.AreEqual(0, rewritten.Count(ci => ci.operand is MethodInfo { Name: "GetSettlementAdvantage" }), "no direct advantage call is left");
            Assert.AreEqual(il.Count, rewritten.Count, "the swap adds and removes no instruction");
        }
        finally
        {
            SelfDisables.Ledger = saved;
        }
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void GarrisonKeepFactor_SwapsItsOneSite_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");

        var target = GarrisonTroopsCampaignBehavior_CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage_Patch.TargetMethod();
        Assert.IsNotNull(target, "The lords' garrison level did not resolve. Lords take the men out that the wage relief pays for.");

        var il = PatchProcessor.GetOriginalInstructions((MethodBase)target!).ToList();
        var logger = Substitute.For<IModLogger>();
        var saved = SelfDisables.Ledger;
        SelfDisables.Ledger = new SelfDisableLedger();
        try
        {
            GarrisonTroopsCampaignBehavior_CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage_Patch.Initialize(logger, 2.5f);
            var rewritten = GarrisonTroopsCampaignBehavior_CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage_Patch.Transpiler(il).ToList();

            logger.DidNotReceive().LogWarning(Arg.Any<string>());
            AssertNothingReported(SelfDisables.Ledger.Take());
            Assert.AreEqual(1, rewritten.Count(ci => ci.operand is float f && f == 2.5f));
            Assert.IsFalse(rewritten.Any(ci => ci.operand is float f && f == 1.5f), "no 1.5 is left");
            Assert.AreEqual(il.Count, rewritten.Count, "the swap adds and removes no instruction");
        }
        finally
        {
            SelfDisables.Ledger = saved;
            GarrisonTroopsCampaignBehavior_CalculateSettlementGarrisonPartySizeLimitWithFoodAndWage_Patch.Initialize(null, KeepFactorTranspiler.EngineFactor);
        }
    }

    // #1185: a transpiler that misses its anchor now names its fix in a red chat line for every player, so each
    // transpiler that reports must find its anchor in the installed engine and report nothing. These four had no
    // test on the real IL; the others above and in their feature's binding tests cover the rest.

    private static IReadOnlyList<SelfDisable> RunOnInstalledIl(System.Type patch, System.Func<List<CodeInstruction>, IEnumerable<CodeInstruction>> transpile)
    {
        var info = HarmonyMethodExtensions.GetFromType(patch).Single(m => m.methodName != null);
        var target = AccessTools.Method(info.declaringType, info.methodName, info.argumentTypes);
        Assert.IsNotNull(target, patch.Name + ": its target did not resolve");
        var saved = SelfDisables.Ledger;
        SelfDisables.Ledger = new SelfDisableLedger();
        try
        {
            transpile(PatchProcessor.GetOriginalInstructions(target).ToList()).ToList();
            return SelfDisables.Ledger.Take();
        }
        finally
        {
            SelfDisables.Ledger = saved;
        }
    }

    private static void AssertNothingReported(IReadOnlyList<SelfDisable> taken) =>
        Assert.AreEqual(0, taken.Count, "reported on v1.5.7: " + string.Join("; ", taken.Select(t => t.Id + ": " + t.Reason)));

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void SceneNotificationTranspiler_FindsItsMapFactionRead_AndReportsNothing_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");

        AssertNothingReported(RunOnInstalledIl(typeof(CampaignSceneNotificationHelper_CreateNotificationCharacter_Transpiler),
            il => CampaignSceneNotificationHelper_CreateNotificationCharacter_Transpiler.Transpiler(il)));
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void BodyGeneratorTranspiler_FindsItsAgentVisualsDataNewobj_AndReportsNothing_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");
        var transpiler = typeof(RefreshCharacterEntityAuxPatch).GetMethod("Transpiler", BindingFlags.NonPublic | BindingFlags.Static)!;

        AssertNothingReported(RunOnInstalledIl(typeof(RefreshCharacterEntityAuxPatch),
            il => (IEnumerable<CodeInstruction>)transpiler.Invoke(null, new object?[] { il, null })!));
    }

    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void OrderBannerTranspiler_FindsItsToStringCall_AndReportsNothing_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");
        var target = BehaviorComponent_OnBehaviorActivated_Transpiler.TargetMethod();
        Assert.IsNotNull(target);
        var saved = SelfDisables.Ledger;
        SelfDisables.Ledger = new SelfDisableLedger();
        try
        {
            BehaviorComponent_OnBehaviorActivated_Transpiler.Transpiler(PatchProcessor.GetOriginalInstructions(target).ToList()).ToList();
            AssertNothingReported(SelfDisables.Ledger.Take());
        }
        finally
        {
            SelfDisables.Ledger = saved;
        }
    }

    /// <summary>Off by default (banner_color_config.json): the transpiler returns before it looks for RemoveRange.</summary>
    [TestMethod]
    [TestCategory("RequiresGameIL")]
    [TestCategory("BindingVerification")]
    public void LayerLimitTranspiler_WithTheDefaultConfig_ReportsNothing_InInstalledEngine()
    {
        if (!_gameLoaded) Assert.Inconclusive("Game assemblies unavailable.");
        var provider = Substitute.For<IBannerColorConfigProvider>();
        provider.GetConfig().Returns(new BannerColorConfig());
        Banner_TryGetBannerDataFromCode_Transpiler.Initialize(provider, Substitute.For<IModLogger>());
        var saved = SelfDisables.Ledger;
        SelfDisables.Ledger = new SelfDisableLedger();
        try
        {
            var target = Banner_TryGetBannerDataFromCode_Transpiler.TargetMethod();
            Banner_TryGetBannerDataFromCode_Transpiler.Transpiler(PatchProcessor.GetOriginalInstructions(target).ToList()).ToList();
            AssertNothingReported(SelfDisables.Ledger.Take());
        }
        finally
        {
            SelfDisables.Ledger = saved;
            Banner_TryGetBannerDataFromCode_Transpiler.Initialize(null!, null!);
        }
    }
}
