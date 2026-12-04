using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TAOM.Features.SiegeClock;
using TAOM.Features.SiegeClock.Hooks;
using TAOM.Tests.Infrastructure;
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
    public void StormAdvantage_HasTheStackShapeOfTheModelsMethod()
    {
        var hook = typeof(AssaultClockHook).GetMethod(nameof(AssaultClockHook.StormAdvantage))!;
        var model = typeof(CombatSimulationModel).GetMethod(nameof(CombatSimulationModel.GetSettlementAdvantage))!;

        Assert.IsTrue(hook.IsStatic);
        Assert.AreEqual(model.ReturnType, hook.ReturnType);
        CollectionAssert.AreEqual(new[] { typeof(CombatSimulationModel), typeof(Settlement) }, hook.GetParameters().Select(p => p.ParameterType).ToArray());
        CollectionAssert.AreEqual(new[] { typeof(Settlement) }, model.GetParameters().Select(p => p.ParameterType).ToArray());
    }

    [TestMethod]
    public void StormAdvantage_ReadsTheAgeOfTheSiegeAndTheKindOfTheFort()
    {
        using var map = new BareMap();
        var provider = Substitute.For<ISiegeClockConfigProvider>();
        provider.GetConfig().Returns(new SiegeClockConfig { StormCaution = 2f, StormCautionDaysCastle = 20, StormCautionDaysTown = 40 });
        var model = Substitute.For<CombatSimulationModel>();
        model.GetSettlementAdvantage(Arg.Any<Settlement>()).Returns(3f);
        BareMap.SetHour(100);
        var start = CampaignTime.Now;
        BareMap.SetHour(100 + 10 * 24);
        AssaultClockHook.Initialize(new SiegeClockService(provider));
        try
        {
            foreach (var (castle, expected) in new[] { (true, 5.19615f), (false, 6.83852f) })
            {
                var fort = BareMap.Fort(BareMap.ClanOf(null), castle);
                var siege = BareMap.Bare<SiegeEvent>();
                BareMap.Set(siege, "SiegeStartTime", start);
                BareMap.Set(fort, "SiegeEvent", siege);

                Assert.AreEqual(expected, AssaultClockHook.StormAdvantage(model, fort), 0.001f, castle ? "castle, day 10 of 20" : "town, day 10 of 40");
            }
        }
        finally
        {
            AssaultClockHook.Initialize(null!);
        }
    }

    [TestMethod]
    public void StormAdvantage_PassesTheStarvingStateOfTheFort()
    {
        using var map = new BareMap();
        var provider = Substitute.For<ISiegeClockConfigProvider>();
        provider.GetConfig().Returns(new SiegeClockConfig { StarveClock = true, StormCaution = 2f, StormCautionDaysCastle = 20, StormEarliestDayCastle = 10 });
        var model = Substitute.For<CombatSimulationModel>();
        model.GetSettlementAdvantage(Arg.Any<Settlement>()).Returns(3f);
        BareMap.SetHour(100);
        var start = CampaignTime.Now;
        BareMap.SetHour(100 + 9 * 24);
        var fort = BareMap.Fort(BareMap.ClanOf(null), castle: true);
        var siege = BareMap.Bare<SiegeEvent>();
        BareMap.Set(siege, "SiegeStartTime", start);
        BareMap.Set(fort, "SiegeEvent", siege);
        AssaultClockHook.Initialize(new SiegeClockService(provider));
        try
        {
            BareMap.Set(fort.Party, "_remainingFoodPercentage", 0);
            Assert.AreEqual(SiegeClockService.TooEarlyAdvantage, AssaultClockHook.StormAdvantage(model, fort), 1f, "fed castle on day 9 is held");

            BareMap.Set(fort.Party, "_remainingFoodPercentage", -1);
            Assert.AreEqual(5.48957f, AssaultClockHook.StormAdvantage(model, fort), 0.001f, "starving castle on day 9 gets 3^(2 - 9/20)");

            BareMap.Set(fort, "Party", null);
            Assert.AreEqual(5.48957f, AssaultClockHook.StormAdvantage(model, fort), 0.001f, "no party, so the clock is not held either: a hold would start the storm");
        }
        finally
        {
            AssaultClockHook.Initialize(null!);
        }
    }

    [TestMethod]
    public void StormAdvantage_AsksTheModelOnce_AndRaisesItsAnswer()
    {
        var model = Substitute.For<CombatSimulationModel>();
        var fort = BareMap.Fort(BareMap.ClanOf(null));
        model.GetSettlementAdvantage(fort).Returns(3.19f);
        var provider = Substitute.For<ISiegeClockConfigProvider>();
        provider.GetConfig().Returns(new SiegeClockConfig { StormCaution = 2f });
        AssaultClockHook.Initialize(new SiegeClockService(provider));
        try
        {
            Assert.AreEqual(3.19f * 3.19f, AssaultClockHook.StormAdvantage(model, fort), 0.001f);
            model.Received(1).GetSettlementAdvantage(fort);
        }
        finally
        {
            AssaultClockHook.Initialize(null!);
        }

        Assert.AreEqual(3.19f, AssaultClockHook.StormAdvantage(model, fort), 0.001f, "without the service the engine's value stays");
    }

    [TestMethod]
    public void ClockStart_MovesTheStartBackFromNow()
    {
        var adjust = typeof(AssaultClockHook).GetMethod("Adjust", BindingFlags.NonPublic | BindingFlags.Static)!;

        var calls = IlCallScanner.ExtractCalledMethods(adjust, adjust.GetMethodBody()!.GetILAsByteArray());

        Assert.IsTrue(calls.Any(c => c.DeclaringType == typeof(CampaignTime) && c.Name == nameof(CampaignTime.HoursFromNow)));
    }
}
