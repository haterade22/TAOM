using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Siege;
using TAOM.Features.SiegeClock;
using TAOM.Features.SiegeClock.Hooks;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.SiegeClock;

[TestClass]
[TestCategory("RequiresGame")]
public class SiegeClockPatchTests
{
    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => GameAssemblies.EnsureLoaded();

    [TestMethod]
    public void AssaultTarget_Resolves_AndIsAPrivateBoolWithNoParameters()
    {
        var target = BesiegerCamp_StartingAssaultOnBesiegedSettlementIsLogical_Patch.TargetMethod() as MethodInfo;

        Assert.IsNotNull(target, "BesiegerCamp.StartingAssaultOnBesiegedSettlementIsLogical did not resolve");
        Assert.IsTrue(target!.IsPrivate);
        Assert.IsFalse(target.IsStatic);
        Assert.AreEqual(typeof(bool), target.ReturnType);
        Assert.AreEqual(0, target.GetParameters().Length);
    }

    [TestMethod]
    public void AssaultTarget_HasOneCaller_IsReadyToBesiege()
    {
        var target = (MethodInfo)BesiegerCamp_StartingAssaultOnBesiegedSettlementIsLogical_Patch.TargetMethod();

        var callers = IlCallScanner.FindCallers(typeof(BesiegerCamp).Assembly, m => IlCallScanner.SameMethod(m, target), out var unreadable, out var scanned);

        Assert.AreEqual(0, unreadable.Count, string.Join("; ", unreadable));
        Assert.IsTrue(scanned > 1000, "the scan walked the engine assembly");
        Assert.AreEqual(1, callers.Count, string.Join("; ", callers));
        StringAssert.Contains(callers[0], "get_IsReadyToBesiege");
    }

    [TestMethod]
    public void CoopPatch_AppliesOnlyWithCoopsTypeLoaded() =>
        Assert.AreEqual(CoopSiegeAssaultReadiness_Evaluate_Patch.TargetMethod() != null, CoopSiegeAssaultReadiness_Evaluate_Patch.Prepare());

    [TestMethod]
    public void StarvingPostfix_ParameterNamesMatchTheTarget()
    {
        var target = AccessTools.Method(typeof(Helpers.SettlementHelper), nameof(Helpers.SettlementHelper.IsGarrisonStarving));
        var postfix = typeof(SettlementHelper_IsGarrisonStarving_Patch).GetMethod(nameof(SettlementHelper_IsGarrisonStarving_Patch.Postfix))!;

        Assert.IsNotNull(target);
        var names = postfix.GetParameters().Select(p => p.Name).ToArray();
        CollectionAssert.AreEqual(new[] { "settlement", "__result" }, names);
        Assert.AreEqual(target.GetParameters()[0].Name, names[0]);
        Assert.AreEqual(typeof(bool), target.ReturnType);
    }

    [TestMethod]
    public void StarvingPostfix_CallsTheService()
    {
        var postfix = typeof(SettlementHelper_IsGarrisonStarving_Patch).GetMethod(nameof(SettlementHelper_IsGarrisonStarving_Patch.Postfix))!;

        var calls = IlCallScanner.ExtractCalledMethods(postfix, postfix.GetMethodBody()!.GetILAsByteArray());

        Assert.IsTrue(calls.Any(c => c.DeclaringType == typeof(SiegeClockService) && c.Name == nameof(SiegeClockService.IsStarvingOnRation)));
    }

    [TestMethod]
    public void ClockStart_CallsTheService()
    {
        var adjust = typeof(AssaultClockHook).GetMethod("Adjust", BindingFlags.NonPublic | BindingFlags.Static)!;

        var calls = IlCallScanner.ExtractCalledMethods(adjust, adjust.GetMethodBody()!.GetILAsByteArray());

        Assert.IsTrue(calls.Any(c => c.DeclaringType == typeof(SiegeClockService) && c.Name == nameof(SiegeClockService.ClockHours)));
    }

    [TestMethod]
    public void ClockStart_HasTheStackShapeOfTheGetter()
    {
        var hook = typeof(AssaultClockHook).GetMethod(nameof(AssaultClockHook.ClockStart))!;
        var getter = typeof(SiegeEvent).GetProperty(nameof(SiegeEvent.SiegeStartTime))!.GetGetMethod()!;

        Assert.IsTrue(hook.IsStatic);
        Assert.AreEqual(getter.ReturnType, hook.ReturnType);
        CollectionAssert.AreEqual(new[] { typeof(SiegeEvent) }, hook.GetParameters().Select(p => p.ParameterType).ToArray());
        Assert.AreEqual(typeof(CampaignTime), hook.ReturnType);
    }

    [TestMethod]
    public void ClockStart_MovesTheStartBackFromNow()
    {
        var adjust = typeof(AssaultClockHook).GetMethod("Adjust", BindingFlags.NonPublic | BindingFlags.Static)!;

        var calls = IlCallScanner.ExtractCalledMethods(adjust, adjust.GetMethodBody()!.GetILAsByteArray());

        Assert.IsTrue(calls.Any(c => c.DeclaringType == typeof(CampaignTime) && c.Name == nameof(CampaignTime.HoursFromNow)));
    }
}
