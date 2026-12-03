using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TAOM.Core.Diagnostics;
using TAOM.Features.BannerColorPersistence;
using TAOM.Features.BannerColorPersistence.Hooks;
using TAOM.Features.CastleRecruitment.Hooks;
using TAOM.Features.CharacterSelection.Patches;
using TAOM.Features.CreatureBandits.Diagnostics;
using TAOM.Features.CreatureBandits.Hooks;
using TAOM.Features.Enlistment.Hooks;
using TAOM.Features.GarrisonStrength.Hooks;
using TAOM.Features.MarriageAlignment.Hooks;
using TAOM.Features.MarshalsWord.Hooks;
using TAOM.Features.MissionStartGuard.Hooks;
using TAOM.Features.SiegeClock.Hooks;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Core.Diagnostics;

/// <summary>
/// Issue #1185: each transpiler that returns the method unchanged when its anchor is gone reports the fix as
/// off. Harmony counts such a transpiler as applied, so this report is the only sign the player gets. Every
/// test feeds a stream with no anchor, checks the stream comes back untouched and reads the one ledger entry.
/// Removing the report call from a site fails its test.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class SelfDisableTranspilerSiteTests
{
    private SelfDisableLedger _saved = null!;

    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => GameAssemblies.EnsureLoaded();

    [TestInitialize]
    public void SwapInAFreshLedger()
    {
        _saved = SelfDisables.Ledger;
        SelfDisables.Ledger = new SelfDisableLedger();
    }

    [TestCleanup]
    public void PutTheOldLedgerBack() => SelfDisables.Ledger = _saved;

    private static List<CodeInstruction> Ret() => new() { new CodeInstruction(OpCodes.Ret) };

    private static void AssertUnchangedAndReported(IEnumerable<CodeInstruction> result, string id)
    {
        CollectionAssert.AreEqual(new[] { OpCodes.Ret }, result.Select(c => c.opcode).ToArray(), "the stream comes back unchanged");
        var taken = SelfDisables.Ledger.Take();
        Assert.AreEqual(1, taken.Count, "exactly one report");
        Assert.AreEqual(id, taken[0].Id);
        Assert.IsTrue(taken[0].Reason.Length > 0, "the report carries a reason");
    }

    [TestMethod]
    public void CastleAiSwap_NoIsCastle_ReportsPatch42() =>
        AssertUnchangedAndReported(CastleAiTranspiler.SwapIsCastleGate(Ret(), null), "Patch42_CastleRecruitment");

    [TestMethod]
    public void CastleAiSwap_IsCastleWithoutTheAnchor_ReportsPatch42()
    {
        var getter = AccessTools.PropertyGetter(typeof(Settlement), nameof(Settlement.IsCastle));
        var stream = new List<CodeInstruction> { new(OpCodes.Callvirt, getter), new(OpCodes.Ret) };

        var result = CastleAiTranspiler.SwapIsCastleGate(stream, null);

        CollectionAssert.AreEqual(new[] { OpCodes.Callvirt, OpCodes.Ret }, result.Select(c => c.opcode).ToArray());
        Assert.AreSame(getter, result[0].operand, "the gate is not swapped");
        var taken = SelfDisables.Ledger.Take();
        Assert.AreEqual(1, taken.Count);
        Assert.AreEqual("Patch42_CastleRecruitment", taken[0].Id);
    }

    private static CodeInstruction StartGetter() =>
        new(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(TaleWorlds.CampaignSystem.Siege.SiegeEvent), nameof(TaleWorlds.CampaignSystem.Siege.SiegeEvent.SiegeStartTime)));

    private static CodeInstruction ElapsedGetter() =>
        new(OpCodes.Call, AccessTools.PropertyGetter(typeof(CampaignTime), nameof(CampaignTime.ElapsedHoursUntilNow)));

    private static CodeInstruction AdvantageCall() =>
        new(OpCodes.Callvirt, AccessTools.Method(typeof(TaleWorlds.CampaignSystem.ComponentInterfaces.CombatSimulationModel), "GetSettlementAdvantage"));

    private static List<CodeInstruction> AssaultShape(bool factor = true, bool rate = true, bool elapsed = true, int advantages = 1)
    {
        var list = new List<CodeInstruction>();
        for (int i = 0; i < advantages; i++)
            list.Add(AdvantageCall());
        if (factor) list.Add(new CodeInstruction(OpCodes.Ldc_R4, 0.8f));
        list.Add(new CodeInstruction(OpCodes.Ldarg_0));
        list.Add(StartGetter());
        if (elapsed) list.Add(ElapsedGetter());
        list.Add(new CodeInstruction(OpCodes.Nop));
        list.Add(StartGetter());
        if (elapsed) list.Add(ElapsedGetter());
        if (rate) list.Add(new CodeInstruction(OpCodes.Ldc_R4, 0.02f));
        list.Add(new CodeInstruction(OpCodes.Ret));
        return list;
    }

    private static void AssertAssaultBailed(List<CodeInstruction> stream)
    {
        var before = stream.Select(c => c.operand).ToList();

        var result = AssaultClockTranspiler.SwapClockStart(stream, null);

        CollectionAssert.AreEqual(before, result.Select(c => c.operand).ToList(), "no operand changes");
        var taken = SelfDisables.Ledger.Take();
        Assert.AreEqual(1, taken.Count, "exactly one report");
        Assert.AreEqual("Patch182_SiegeClock", taken[0].Id);
        Assert.IsTrue(taken[0].Reason.Length > 0);
    }

    private static CodeInstruction RoundCall() =>
        new(OpCodes.Call, AccessTools.Method(typeof(TaleWorlds.Library.MathF), nameof(TaleWorlds.Library.MathF.Round), new[] { typeof(float) }));

    private static List<CodeInstruction> KeepShape(int factors = 1, bool round = true)
    {
        var list = new List<CodeInstruction>();
        for (int i = 0; i < factors; i++)
            list.Add(new CodeInstruction(OpCodes.Ldc_R4, 1.5f));
        list.Add(new CodeInstruction(OpCodes.Mul));
        if (round) list.Add(RoundCall());
        list.Add(new CodeInstruction(OpCodes.Ret));
        return list;
    }

    [TestMethod]
    public void KeepFactor_WellFormedShape_SwapsTheFactorAndReportsNothing()
    {
        var result = KeepFactorTranspiler.Swap(KeepShape(), 2.5f, null);

        Assert.AreEqual(OpCodes.Ldc_R4, result[0].opcode);
        Assert.AreEqual(2.5f, result[0].operand);
        Assert.AreEqual(KeepShape().Count, result.Count);
        Assert.AreEqual(0, SelfDisables.Ledger.Take().Count);
    }

    [DataTestMethod]
    [DataRow(0, true)]
    [DataRow(2, true)]
    [DataRow(1, false)]
    public void KeepFactor_AnyOtherShape_ReportsThePatchAndSwapsNothing(int factors, bool round)
    {
        var stream = KeepShape(factors, round);
        var before = stream.Select(c => c.operand).ToList();

        var result = KeepFactorTranspiler.Swap(stream, 2.5f, null);

        CollectionAssert.AreEqual(before, result.Select(c => c.operand).ToList(), "no operand changes");
        var taken = SelfDisables.Ledger.Take();
        Assert.AreEqual(1, taken.Count, "exactly one report");
        Assert.AreEqual("Patch188_GarrisonStrength", taken[0].Id);
        Assert.IsTrue(taken[0].Reason.Length > 0);
    }

    [TestMethod]
    public void AssaultClock_WellFormedShape_SwapsBothAndReportsNothing()
    {
        var result = AssaultClockTranspiler.SwapClockStart(AssaultShape(), null);

        var hook = AccessTools.Method(typeof(AssaultClockHook), nameof(AssaultClockHook.ClockStart));
        Assert.AreEqual(2, result.Count(c => c.operand is System.Reflection.MethodInfo mi && mi == hook));
        var storm = AccessTools.Method(typeof(AssaultClockHook), nameof(AssaultClockHook.StormAdvantage));
        Assert.AreEqual(OpCodes.Call, result[0].opcode);
        Assert.AreEqual(storm, result[0].operand);
        Assert.AreEqual(0, SelfDisables.Ledger.Take().Count);
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(2)]
    public void AssaultClock_AnyOtherNumberOfAdvantageCalls_ReportsPatch182AndSwapsNothing(int advantages)
    {
        var stream = AssaultShape(advantages: advantages);

        AssertAssaultBailed(stream);

        Assert.AreEqual(2 + advantages, stream.Count(c => c.opcode == OpCodes.Callvirt), "the clock is not swapped without the storm rule");
    }

    [TestMethod]
    public void AssaultClock_NoSite_ReportsPatch182() => AssertAssaultBailed(Ret());

    [TestMethod]
    public void AssaultClock_OneSite_ReportsPatch182AndSwapsNothing()
    {
        var stream = new List<CodeInstruction> { AdvantageCall(), new(OpCodes.Ldc_R4, 0.8f), StartGetter(), ElapsedGetter(), new(OpCodes.Ret) };

        AssertAssaultBailed(stream);

        Assert.AreEqual(OpCodes.Callvirt, stream[2].opcode, "the site is not swapped");
    }

    [TestMethod]
    public void AssaultClock_MissingFactorAnchor_ReportsPatch182AndSwapsNothing()
    {
        var stream = AssaultShape(factor: false);

        AssertAssaultBailed(stream);

        Assert.AreEqual(3, stream.Count(c => c.opcode == OpCodes.Callvirt), "no site is swapped");
    }

    [TestMethod]
    public void AssaultClock_MissingRateAnchor_ReportsPatch182AndSwapsNothing()
    {
        var stream = AssaultShape(rate: false);

        AssertAssaultBailed(stream);

        Assert.AreEqual(3, stream.Count(c => c.opcode == OpCodes.Callvirt));
    }

    [TestMethod]
    public void AssaultClock_SiteWithoutTheElapsedRead_ReportsPatch182AndSwapsNothing()
    {
        var stream = AssaultShape(elapsed: false);

        AssertAssaultBailed(stream);

        Assert.AreEqual(3, stream.Count(c => c.opcode == OpCodes.Callvirt));
    }

    [TestMethod]
    public void CoopAssaultClock_OneSiteWithTheElapsedRead_SwapsItAndReportsNothing()
    {
        var stream = new List<CodeInstruction> { new(OpCodes.Ldloc_0), AdvantageCall(), StartGetter(), ElapsedGetter(), new(OpCodes.Ret) };

        var result = AssaultClockTranspiler.SwapCoopClockStart(stream, null);

        Assert.AreEqual(OpCodes.Call, result[1].opcode);
        Assert.AreEqual(AccessTools.Method(typeof(AssaultClockHook), nameof(AssaultClockHook.StormAdvantage)), result[1].operand);
        Assert.AreEqual(OpCodes.Call, result[2].opcode);
        Assert.AreEqual(AccessTools.Method(typeof(AssaultClockHook), nameof(AssaultClockHook.ClockStart)), result[2].operand);
        Assert.AreEqual(0, SelfDisables.Ledger.Take().Count);
    }

    [DataTestMethod]
    [DataRow(0, true, 1)]
    [DataRow(2, true, 1)]
    [DataRow(1, false, 1)]
    [DataRow(1, true, 0)]
    [DataRow(1, true, 2)]
    public void CoopAssaultClock_AnotherShape_ReportsPatch184AndSwapsNothing(int sites, bool elapsed, int advantages)
    {
        var stream = new List<CodeInstruction>();
        for (int i = 0; i < advantages; i++)
            stream.Add(AdvantageCall());
        for (int i = 0; i < sites; i++)
        {
            stream.Add(StartGetter());
            if (elapsed) stream.Add(ElapsedGetter());
        }
        stream.Add(new CodeInstruction(OpCodes.Ret));
        var before = stream.Select(c => c.operand).ToList();

        var result = AssaultClockTranspiler.SwapCoopClockStart(stream, null);

        CollectionAssert.AreEqual(before, result.Select(c => c.operand).ToList(), "no operand changes");
        var taken = SelfDisables.Ledger.Take();
        Assert.AreEqual(1, taken.Count, "exactly one report");
        Assert.AreEqual("Patch184_CoopSiegeClock", taken[0].Id);
    }

    [TestMethod]
    public void BannerColorRewrite_NullResolvers_ReportsThePartyIcon() =>
        AssertUnchangedAndReported(BannerColorTranspiler.Rewrite(Ret(), null, null, null), "Patch23_BannerColorPersistence.PartyIcon");

    [TestMethod]
    public void BannerColorRewrite_NoColourSites_ReportsThePartyIcon()
    {
        var resolve1 = typeof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch).GetMethod(nameof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch.ResolveColor1))!;
        var resolve2 = typeof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch).GetMethod(nameof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch.ResolveColor2))!;

        var result = BannerColorTranspiler.Rewrite(Ret(), resolve1, resolve2, null);

        CollectionAssert.AreEqual(new[] { OpCodes.Ret }, result.Select(c => c.opcode).ToArray());
        var taken = SelfDisables.Ledger.Take();
        Assert.AreEqual(1, taken.Count, "both missing sites share one id, so one entry");
        Assert.AreEqual("Patch23_BannerColorPersistence.PartyIcon", taken[0].Id);
    }

    // The two colour sites report under one id, so each miss needs its own stream: with both sites gone, the
    // report of either site alone keeps the test above green.
    [TestMethod]
    public void BannerColorRewrite_OnlyThePrimaryColourSiteMissing_ReportsThePrimarySite()
    {
        var (resolve1, resolve2) = ColourResolvers();
        var color2 = AccessTools.PropertyGetter(typeof(IFaction), nameof(IFaction.Color2));
        var stream = new List<CodeInstruction> { new(OpCodes.Callvirt, color2), new(OpCodes.Ret) };

        var result = BannerColorTranspiler.Rewrite(stream, resolve1, resolve2, null);

        CollectionAssert.AreEqual(new[] { OpCodes.Callvirt, OpCodes.Ldarg_2, OpCodes.Call, OpCodes.Ret },
            result.Select(c => c.opcode).ToArray(), "the secondary site is still patched");
        var taken = SelfDisables.Ledger.Take();
        Assert.AreEqual(1, taken.Count);
        Assert.AreEqual("Patch23_BannerColorPersistence.PartyIcon", taken[0].Id);
        StringAssert.Contains(taken[0].Reason, "primary colour site");
    }

    [TestMethod]
    public void BannerColorRewrite_OnlyTheSecondaryColourSiteMissing_ReportsTheSecondarySite()
    {
        var (resolve1, resolve2) = ColourResolvers();
        var color = AccessTools.PropertyGetter(typeof(IFaction), nameof(IFaction.Color));
        var stream = new List<CodeInstruction> { new(OpCodes.Callvirt, color), new(OpCodes.Ret) };

        var result = BannerColorTranspiler.Rewrite(stream, resolve1, resolve2, null);

        CollectionAssert.AreEqual(new[] { OpCodes.Callvirt, OpCodes.Ldarg_2, OpCodes.Call, OpCodes.Ret },
            result.Select(c => c.opcode).ToArray(), "the primary site is still patched");
        var taken = SelfDisables.Ledger.Take();
        Assert.AreEqual(1, taken.Count);
        Assert.AreEqual("Patch23_BannerColorPersistence.PartyIcon", taken[0].Id);
        StringAssert.Contains(taken[0].Reason, "secondary colour site");
    }

    [TestMethod]
    public void BannerColorRewrite_BothColourSitesPresent_ReportsNothing()
    {
        var (resolve1, resolve2) = ColourResolvers();
        var stream = new List<CodeInstruction>
        {
            new(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(IFaction), nameof(IFaction.Color))),
            new(OpCodes.Callvirt, AccessTools.PropertyGetter(typeof(IFaction), nameof(IFaction.Color2))),
            new(OpCodes.Ret),
        };

        BannerColorTranspiler.Rewrite(stream, resolve1, resolve2, null);

        Assert.IsFalse(SelfDisables.Ledger.HasPending);
    }

    private static (MethodInfo, MethodInfo) ColourResolvers() => (
        typeof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch).GetMethod(nameof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch.ResolveColor1))!,
        typeof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch).GetMethod(nameof(MobilePartyVisualHelper_GetHumanAgentPartyVisual_Patch.ResolveColor2))!);

    [TestMethod]
    public void SceneNotificationTranspiler_NoMapFactionRead_ReportsTheSceneNotification() =>
        AssertUnchangedAndReported(
            CampaignSceneNotificationHelper_CreateNotificationCharacter_Transpiler.Transpiler(Ret()).ToList(),
            "Patch23_BannerColorPersistence.SceneNotification");

    [TestMethod]
    public void RefreshCharacterEntityAux_NoAgentVisualsDataNewobj_ReportsLateTranspiler()
    {
        var transpiler = typeof(RefreshCharacterEntityAuxPatch).GetMethod("Transpiler", BindingFlags.NonPublic | BindingFlags.Static)!;

        var result = (IEnumerable<CodeInstruction>)transpiler.Invoke(null, new object?[] { Ret(), null })!;

        AssertUnchangedAndReported(result.ToList(), "Late_Transpiler");
    }

    [TestMethod]
    public void CreatureWeaponState_NoMonsterFlagsRead_ReportsTheWeaponState()
    {
        var savedSites = CreatureBanditDiag.CreationHookSites;
        try
        {
            AssertUnchangedAndReported(Patch93_CreatureBanditWeaponState.Transpiler(Ret()).ToList(), "Patch93_CreatureBandits.WeaponState");
        }
        finally
        {
            CreatureBanditDiag.CreationHookSites = savedSites;
        }
    }

    [TestMethod]
    public void OrderBannerTranspiler_NoToStringCall_ReportsTheOrderBanner() =>
        AssertUnchangedAndReported(
            BehaviorComponent_OnBehaviorActivated_Transpiler.Transpiler(Ret()).ToList(),
            "Patch66_Enlistment.OrderBanner");

    [TestMethod]
    public void MarriageClanDraw_NoClanAllCall_ReportsPatch81()
    {
        var transpiler = typeof(Patch81_MarriageClanDraw).GetMethod("Transpiler", BindingFlags.NonPublic | BindingFlags.Static)!;

        var result = (IEnumerable<CodeInstruction>)transpiler.Invoke(null, new object[] { Ret() })!;

        AssertUnchangedAndReported(result.ToList(), "Patch81_MarriageAlignment");
    }

    [TestMethod]
    public void SpacingTranspiler_NoHasAnyMountedUnitCall_ReportsTheSpacingRepair() =>
        AssertUnchangedAndReported(MarshalSpacingPatch.Transpiler(Ret(), null!).ToList(), "Patch141_MarshalsWord.SpacingRepair");

    [TestMethod]
    public void MissionStartGuardTranspiler_NoStartCalls_ReportsPatch103()
    {
        var savedSwapped = MissionStartGuardSwaps.LastSwapped;
        try
        {
            AssertUnchangedAndReported(Mission_AfterStart_MissionStartGuard_Patch.Transpiler(Ret()).ToList(), "Patch103_MissionStartGuard");
        }
        finally
        {
            MissionStartGuardSwaps.LastSwapped = savedSwapped;
        }
    }

    [TestMethod]
    public void LayerLimitTranspiler_FlagOnAndNoRemoveRange_ReportsPatch15()
    {
        var provider = Substitute.For<IBannerColorConfigProvider>();
        provider.GetConfig().Returns(new BannerColorConfig { EnableLayerLimitTranspiler = true });
        Banner_TryGetBannerDataFromCode_Transpiler.Initialize(provider, Substitute.For<TAOM.Core.Logging.IModLogger>());
        try
        {
            var result = Banner_TryGetBannerDataFromCode_Transpiler.Transpiler(Ret()).ToList();

            CollectionAssert.AreEqual(new[] { OpCodes.Ret }, result.Select(c => c.opcode).ToArray());
            var taken = SelfDisables.Ledger.Take();
            Assert.AreEqual(1, taken.Count);
            Assert.AreEqual("Patch15_BannerLayerLimit", taken[0].Id);
            Assert.AreEqual("RemoveRange not found", taken[0].Reason);
        }
        finally
        {
            Banner_TryGetBannerDataFromCode_Transpiler.Initialize(null!, null!);
        }
    }

    [TestMethod]
    public void LayerLimitTranspiler_FlagOnAndRemoveRangeWithoutItsGuard_ReportsPatch15()
    {
        var provider = Substitute.For<IBannerColorConfigProvider>();
        provider.GetConfig().Returns(new BannerColorConfig { EnableLayerLimitTranspiler = true });
        Banner_TryGetBannerDataFromCode_Transpiler.Initialize(provider, Substitute.For<TAOM.Core.Logging.IModLogger>());
        try
        {
            var removeRange = typeof(List<BannerData>).GetMethod(nameof(List<BannerData>.RemoveRange))!;
            var stream = new List<CodeInstruction> { new(OpCodes.Callvirt, removeRange), new(OpCodes.Ret) };

            var result = Banner_TryGetBannerDataFromCode_Transpiler.Transpiler(stream).ToList();

            CollectionAssert.AreEqual(new[] { OpCodes.Callvirt, OpCodes.Ret }, result.Select(c => c.opcode).ToArray(),
                "the stream comes back unchanged");
            var taken = SelfDisables.Ledger.Take();
            Assert.AreEqual(1, taken.Count);
            Assert.AreEqual("Patch15_BannerLayerLimit", taken[0].Id);
            Assert.AreEqual("Ble_S guard not found", taken[0].Reason);
        }
        finally
        {
            Banner_TryGetBannerDataFromCode_Transpiler.Initialize(null!, null!);
        }
    }
}
