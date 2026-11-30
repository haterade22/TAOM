using System;
using System.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.BattleCorpses;
using TAOM.Features.CoopInterop;
using TAOM.Features.LightenTheHost;
using TAOM.Features.LightenTheHost.Hooks;
using TAOM.Tests.Infrastructure;

namespace TAOM.Tests.Features.LightenTheHost;

/// <summary>
/// Wiring guard for Lighten the Host. The module list adds the mission behavior and runs the
/// start-up restore; drop either link and a big battle is never lightened, or a crash mid-battle
/// leaves the player's options low.
/// </summary>
[TestClass]
public class LightenTheHostWiringTests
{
    [TestMethod]
    public void FeatureModules_ListTheModuleOnce_BeforeBattleCorpses()
    {
        var all = FeatureModules.All;
        Assert.AreEqual(1, all.OfType<LightenTheHostModule>().Count());

        var mine = Array.FindIndex(all, m => m is LightenTheHostModule);
        var corpses = Array.FindIndex(all, m => m is BattleCorpsesModule);
        Assert.IsTrue(mine < corpses,
            "the crash restore must run on the main menu before the ragdoll advisor reads Number of Ragdolls");
    }

    [TestMethod]
    public void Module_DeclaresTheMissionBehavior()
    {
        var decls = new LightenTheHostModule().MissionBehaviors;

        Assert.AreEqual(1, decls.Count);
        Assert.AreEqual(typeof(LightenTheHostMissionBehavior), decls[0].BehaviorType);
    }

    [TestMethod]
    public void Module_RegistersEverythingTheBehaviorNeeds()
    {
        var container = new Container();
        container.RegisterInstance(Substitute.For<IModLogger>());
        new LightenTheHostModule().RegisterServices(container);

        Assert.IsInstanceOfType(container.Resolve<IHostGraphicsOptionsAdapter>(), typeof(HostGraphicsOptionsAdapter));
        Assert.IsInstanceOfType(container.Resolve<ILightenTheHostStore>(), typeof(LightenTheHostFileStore));
        Assert.IsInstanceOfType(container.Resolve<ILightenTheHostSettingsProvider>(), typeof(LightenTheHostSettingsProvider));
        Assert.AreSame(container.Resolve<LightenTheHostRestorer>(), container.Resolve<LightenTheHostRestorer>());
    }

    [TestMethod]
    public void MainMenuPhase_RunsTheStartUpRestore()
    {
        var store = Substitute.For<ILightenTheHostStore>();
        store.Load().Returns("CharacterDetail 4 1");
        var options = Substitute.For<IHostGraphicsOptionsAdapter>();
        options.Read(HostGraphicsOption.CharacterDetail).Returns(1);
        var container = new Container();
        var logger = Substitute.For<IModLogger>();
        container.RegisterInstance(logger);
        container.RegisterInstance(new LightenTheHostRestorer(options, store, logger));

        new LightenTheHostModule().OnPhase(ApplyPhase.GameInit, container);
        store.DidNotReceive().Load();

        new LightenTheHostModule().OnPhase(ApplyPhase.MainMenu, container);
        options.Received(1).Write(NSubstitute.Arg.Is<System.Collections.Generic.IReadOnlyList<HostGraphicsSetting>>(
            l => l.Single() == new HostGraphicsSetting(HostGraphicsOption.CharacterDetail, 4)), true);
    }

    [TestMethod]
    public void Behavior_RestoresOnBothTeardownPaths_AndNotesTheNativeWrite()
    {
        var src = RepoPaths.ReadSource("Main/Features/LightenTheHost/Hooks/LightenTheHostMissionBehavior.cs", stripComments: true);

        StringAssert.Contains(src, "protected override void OnEndMission()");
        StringAssert.Contains(src, "public override void OnRemoveBehavior()");
        StringAssert.Contains(src, "MissionThreadGuard.NoteCall(");
        StringAssert.Contains(src, "_session.Evaluate(mission.Agents.Count)");
    }

    [TestMethod]
    public void Gate_StandsDownInCoopDedicatedServerAndMultiplayer()
    {
        var coop = Substitute.For<ICoopSessionProvider>();
        var dedicated = Substitute.For<IDedicatedServerProvider>();
        coop.IsAuthority.Returns(true);

        Assert.IsTrue(LightenTheHostMissionGate.IsSinglePlayer(false, coop, dedicated));
        Assert.IsFalse(LightenTheHostMissionGate.IsSinglePlayer(true, coop, dedicated));

        coop.IsSessionActive.Returns(true);
        Assert.IsFalse(LightenTheHostMissionGate.IsSinglePlayer(false, coop, dedicated));

        coop.IsSessionActive.Returns(false);
        coop.ShouldDeferToHost.Returns(true);
        Assert.IsFalse(LightenTheHostMissionGate.IsSinglePlayer(false, coop, dedicated));

        coop.ShouldDeferToHost.Returns(false);
        dedicated.IsDedicatedServer.Returns(true);
        Assert.IsFalse(LightenTheHostMissionGate.IsSinglePlayer(false, coop, dedicated));

        StringAssert.Contains(
            RepoPaths.ReadSource("Main/Features/LightenTheHost/Hooks/LightenTheHostMissionGate.cs", stripComments: true),
            "CoopSessionPolicy.IsSinglePlayerAuthority(");
        StringAssert.Contains(
            RepoPaths.ReadSource("docs/features/coop-interop.md", stripComments: false),
            "| `LightenTheHostMissionBehavior` | Local |");
    }
}
