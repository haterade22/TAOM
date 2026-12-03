using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.MountAndBlade;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.CoopInterop.Hooks;
using TAOM.Features.CoopInterop.Missions;
using TAOM.Features.SiegeClock.Hooks;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.CoopInterop.Missions;

/// <summary>
/// Binding gate for the members <see cref="CoopMissionAuthority"/> and <see cref="CoopSessionProvider"/> bind by
/// name (#967, C7). Both classes fail open by design, so a BannerlordCoop rename would otherwise make every
/// ownership answer fall back to engine controllers with only a log line. This loads the installed Coop DLLs and
/// checks the shapes, then runs the real bind against them and expects no warning. It also pins the server method
/// Patch144 (<see cref="CoopUpgradeChargePatch"/>, #967 C2) postfixes, whose parameters the postfix reads by position.
/// </summary>
[TestClass]
[TestCategory("LiveInstall")]
public class CoopMissionBindingTests
{
    private static string? _skipReason;
    private static InstalledCoop? _coop;

    [ClassInitialize]
    public static void Init(TestContext _) => _coop = InstalledCoop.Load(out _skipReason);

    [ClassCleanup]
    public static void Cleanup() => _coop?.Dispose();

    private static Type? Find(string fullName) =>
        _coop?.Assemblies.Select(a => a.GetType(fullName, throwOnError: false)).FirstOrDefault(t => t != null);

    private static Type Require(string fullName)
    {
        var type = Find(fullName);
        Assert.IsNotNull(type, fullName + " is gone from the installed BannerlordCoop; update the binding.");
        return type!;
    }

    [TestInitialize]
    public void SkipWithoutCoop()
    {
        if (_skipReason != null) Assert.Inconclusive(_skipReason);
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void ContainerProvider_HasTheGenericTryResolveAndTheTryGetContainer()
    {
        var provider = Require("GameInterface.ContainerProvider");

        var resolve = provider.GetMethod("TryResolve", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(resolve, "ContainerProvider.TryResolve<T>(out T)");
        Assert.IsTrue(resolve!.IsGenericMethodDefinition);
        Assert.AreEqual(typeof(bool), resolve.ReturnType);
        var parameters = resolve.GetParameters();
        Assert.AreEqual(1, parameters.Length);
        Assert.IsTrue(parameters[0].IsOut, "TryResolve takes its result as an out parameter");

        var container = provider.GetMethod("TryGetContainer", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(container, "ContainerProvider.TryGetContainer(out ILifetimeScope)");
        Assert.AreEqual(typeof(bool), container!.ReturnType);
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void ModInformation_HasTheStaticIsServerProperty()
    {
        var info = Require("Common.ModInformation");

        var isServer = info.GetProperty("IsServer", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(isServer, "ModInformation.IsServer");
        Assert.AreEqual(typeof(bool), isServer!.PropertyType);
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void NetworkAgentRegistry_HasTheAgentOverloadsTheProbeUses()
    {
        var registry = Require("Missions.INetworkAgentRegistry");

        var tryGet = registry.GetMethods().SingleOrDefault(m =>
            m.Name == "TryGetAgentInfo" && m.ReturnType == typeof(bool)
            && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(Agent)
            && m.GetParameters()[1].IsOut);
        Assert.IsNotNull(tryGet, "INetworkAgentRegistry.TryGetAgentInfo(Agent, out CoopAgentInfo) -> bool");

        var isLocal = registry.GetMethod("IsLocallyControlled", new[] { typeof(Agent) });
        Assert.IsNotNull(isLocal, "INetworkAgentRegistry.IsLocallyControlled(Agent)");
        Assert.AreEqual(typeof(bool), isLocal!.ReturnType);
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void CoopMissionController_IsAMissionBehavior()
    {
        var controller = Require("Missions.CoopMissionController");

        Assert.IsTrue(typeof(MissionBehavior).IsAssignableFrom(controller),
            "an unmanaged mission is told apart by this behavior type");
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void PlayerManager_HasTheRegistryProbeTheControlQueryCompiles()
    {
        var manager = Require("GameInterface.Services.Players.PlayerManager");

        var probe = manager.GetMethod("TryGetControlledObjectInfo", BindingFlags.Public | BindingFlags.Static);
        Assert.IsNotNull(probe, "PlayerManager.TryGetControlledObjectInfo(object, out ControlledObjectInfo)");
        Assert.AreEqual(typeof(bool), probe!.ReturnType);
        var parameters = probe.GetParameters();
        Assert.AreEqual(2, parameters.Length);
        Assert.AreEqual(typeof(object), parameters[0].ParameterType);
        Assert.IsTrue(parameters[1].ParameterType.IsByRef, "the second parameter is the out ControlledObjectInfo");

        var logger = Substitute.For<IModLogger>();
        var session = Substitute.For<ICoopSessionProvider>();
        session.IsSessionActive.Returns(true);
        var query = new CoopPlayerControlQuery(session, logger, Find);

        Assert.IsTrue(query.CompiledProbeBound, "the real registry method binds and compiles");
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void PartyDoneLogicHandler_ApplyUpgradedTroopHistory_TakesTheTypesPatch144ReadsByPosition()
    {
        var handler = Require("GameInterface.Services.Party.Handlers.PartyDoneLogicHandler");

        var target = handler.GetMethod("ApplyUpgradedTroopHistory", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(target, "PartyDoneLogicHandler.ApplyUpgradedTroopHistory(Hero, List<Tuple<CharacterObject, CharacterObject, int>>)");
        Assert.AreEqual(typeof(void), target!.ReturnType);

        // The postfix reads __0 and __1 by position, so a reordered or retyped parameter would hand it the wrong value.
        var postfix = typeof(CoopUpgradeChargePatch).GetMethod(nameof(CoopUpgradeChargePatch.Postfix))!;
        CollectionAssert.AreEqual(
            postfix.GetParameters().Select(p => p.ParameterType).ToArray(),
            target.GetParameters().Select(p => p.ParameterType).ToArray());

        Assert.AreEqual(target, CoopUpgradeChargePatch.TargetMethod(), "the patch's own reflection finds the same method");
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void AiSiegeAssaultReadiness_Evaluate_TakesTheSiegeClock()
    {
        var readiness = Require("GameInterface.Services.SiegeEvents.AiSiegeAssaultReadiness");
        var target = CoopSiegeAssaultReadiness_Evaluate_Patch.TargetMethod();
        Assert.IsNotNull(target, "AiSiegeAssaultReadiness.Evaluate(BesiegerCamp); without it the siege clock is off in co-op");
        Assert.AreEqual(readiness, target!.DeclaringType);

        var logger = Substitute.For<IModLogger>();
        var il = PatchProcessor.GetOriginalInstructions(target).ToList();
        var swapped = AssaultClockTranspiler.SwapCoopClockStart(il, logger);

        logger.DidNotReceive().LogWarning(Arg.Any<string>());
        var hook = AccessTools.Method(typeof(AssaultClockHook), nameof(AssaultClockHook.ClockStart));
        Assert.AreEqual(1, swapped.Count(c => c.operand is MethodInfo mi && mi == hook), "Coop's one read of the siege start calls the hook");
        var storm = AccessTools.Method(typeof(AssaultClockHook), nameof(AssaultClockHook.StormAdvantage));
        Assert.AreEqual(1, swapped.Count(c => c.operand is MethodInfo mi && mi == storm), "Coop's one read of the fort's advantage calls the hook");
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void BesiegerCampAssaultPatch_StillSendsVanillasDecisionThroughTheReadinessClass()
    {
        var patch = Require("GameInterface.Services.BesiegerCamps.Patches.BesiegerCampAssaultPatches");
        var readiness = Require("GameInterface.Services.SiegeEvents.AiSiegeAssaultReadiness");
        var evaluate = CoopSiegeAssaultReadiness_Evaluate_Patch.TargetMethod();

        var prefix = patch.GetMethod("StartingAssaultIsLogicalPrefix", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.IsNotNull(prefix);
        Assert.IsTrue(PatchProcessor.GetOriginalInstructions(prefix).Any(c => c.operand is MethodInfo { Name: "ShouldStartAssault" }),
            "Coop's prefix asks ShouldStartAssault");
        var decide = readiness.GetMethod("ShouldStartAssault", new[] { typeof(TaleWorlds.CampaignSystem.Siege.BesiegerCamp) });
        Assert.IsNotNull(decide, "AiSiegeAssaultReadiness.ShouldStartAssault(BesiegerCamp)");
        Assert.IsTrue(PatchProcessor.GetOriginalInstructions(decide).Any(c => c.operand is MethodInfo mi && mi == evaluate),
            "Coop's decision reads the patched overload");
    }

    [TestMethod]
    [TestCategory("BindingVerification")]
    public void RealBind_OfTheAuthorityAndTheSessionProvider_WarnsNothing()
    {
        var logger = Substitute.For<IModLogger>();
        var session = Substitute.For<ICoopSessionProvider>();
        session.IsSessionActive.Returns(true);
        var authority = new CoopMissionAuthority(session, logger, Find);

        // The bind runs on the first mission link; an empty mission is enough to force it.
        authority.LinkFor(new object(), _ => Array.Empty<object>());

        var provider = new CoopSessionProvider(logger, Find);
        provider.EnsureBound();

        Assert.IsTrue(provider.RoleProbeAvailable, "ContainerProvider.TryGetContainer and ModInformation.IsServer bind");
        Assert.IsTrue(provider.CompiledProbesBound);
        logger.DidNotReceive().LogWarning(Arg.Any<string>());
    }
}
