using System.Linq;
using DryIoc;
using NSubstitute;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Core.Infrastructure;
using TAOM.Features.CoopInterop.Missions;
using TAOM.Features.SiegeGateLink;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.SiegeGateLink;

[TestClass]
public class SiegeGateLinkWiringTests
{
    private static string Behavior =>
        RepoPaths.ReadSource("Main/Features/SiegeGateLink/SiegeGateLinkMissionBehavior.cs", stripComments: true);

    [TestMethod]
    public void AfterStart_RunsOnlyOnAnEnabledListedScene()
    {
        StringAssert.Contains(Behavior, "if (service.TryActivate(config.Enabled && config.IsSceneListed(Mission.SceneName))) _service = service;");
    }

    [TestMethod]
    public void OnMissionTick_OffTheMainThread_DoesNotTick()
    {
        StringAssert.Contains(Behavior,
            "if (_service != null && !MissionThreadGuard.NoteCall(\"SiegeGateLinkMissionBehavior.OnMissionTick\", _reportOffThread))\n            _service.Tick();");
    }

    [DataTestMethod]
    [DataRow("protected override void OnEndMission()", "mission-end")]
    [DataRow("public override void OnRemoveBehavior()", "behavior-removed")]
    public void MissionLifecycle_Teardown_ReleasesBeforeDroppingService(string method, string reason)
    {
        var source = Behavior;
        var body = source.Substring(source.IndexOf(method, System.StringComparison.Ordinal));
        body = body.Substring(0, body.IndexOf('}'));
        var release = body.IndexOf($"_service?.Stop(\"{reason}\")", System.StringComparison.Ordinal);
        Assert.IsTrue(release >= 0);
        Assert.IsTrue(release < body.IndexOf("_service = null", System.StringComparison.Ordinal));
    }

    [TestMethod]
    public void CoopRole_Session_ExcludesScriptedOrdersWithoutABattleHostProbe()
    {
        Assert.AreEqual(CoopMissionRole.Unsafe, CoopMissionRoles.Of(typeof(SiegeGateLinkMissionBehavior)));
        Assert.IsFalse(CoopMissionRolePolicy.ShouldAdd(typeof(SiegeGateLinkMissionBehavior), true));
        Assert.IsTrue(CoopMissionRolePolicy.ShouldAdd(typeof(SiegeGateLinkMissionBehavior), false));
    }

    [TestMethod]
    public void FeatureModules_SiegeGateLink_DeclaresOneMissionBehavior()
    {
        var modules = FeatureModules.All.Where(m => m.Id == "SiegeGateLink").ToArray();
        Assert.AreEqual(1, modules.Length);
        Assert.AreEqual(1, modules[0].MissionBehaviors.Count);
    }

    [TestMethod]
    [TestCategory("RequiresGame")]
    public void Module_RegistersSingletonProviderAndBuildsTheBehaviorFromTheContainer()
    {
        var module = FeatureModules.All.Single(m => m.Id == "SiegeGateLink");
        using var container = new Container();
        container.RegisterInstance(Substitute.For<IPathService>());
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IOutcomeLog>());
        module.RegisterServices(container);

        Assert.AreSame(container.Resolve<SiegeGateLinkConfigProvider>(), container.Resolve<SiegeGateLinkConfigProvider>());
        var decl = module.MissionBehaviors.Single();
        Assert.AreEqual(typeof(SiegeGateLinkMissionBehavior), decl.BehaviorType);
        Assert.IsInstanceOfType(decl.Create(null!, container), typeof(SiegeGateLinkMissionBehavior));
    }
}
