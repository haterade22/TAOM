using System;
using System.Collections.Generic;
using System.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Domain;
using TAOM.Core.Infrastructure;
using TAOM.Core.Logging;
using TAOM.Features.BoardIsSet;
using TAOM.Features.BoardIsSet.Autorun;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Hooks;
using TAOM.Features.CoopInterop;
using TAOM.Features.TroopRoles;
using TAOM.Features.TroopRoles.Domain;
using TAOM.Tests.Migration;
using Arg = NSubstitute.Arg;

namespace TAOM.Tests.Features.BoardIsSet.Mode;

/// <summary>Wiring guard for BoardIsSetModule: feature list registration, singleton graph, core null defaults and main-menu hook.</summary>
[TestClass]
public class BoardIsSetModuleTests
{
    [ClassInitialize]
    public static void Init(TestContext _) => GameAssemblies.EnsureLoaded();

    [TestMethod]
    public void Module_InFeatureModules_ListedOnceWithExpectedMetadata()
    {
        Assert.AreEqual(1, FeatureModules.All.OfType<BoardIsSetModule>().Count());
        var module = new BoardIsSetModule();
        Assert.AreEqual("BoardIsSet", module.Id);
        Assert.IsNull(module.ParkedReason);
        Assert.IsFalse(module.OwnsSaveData);
    }

    [TestMethod]
    public void Module_Declarations_HasNoPatchesBehaviorsOrModels()
    {
        var module = new BoardIsSetModule();

        Assert.AreEqual(0, module.PatchCategories.Count);
        Assert.AreEqual(0, module.MissionBehaviors.Count);
        Assert.AreEqual(0, module.CampaignBehaviors.Count);
        Assert.AreEqual(0, module.GameModels.Count);
    }

    [TestMethod]
    public void RegisterServices_AllBoardServices_ResolveAsSingletons()
    {
        var container = Registered();

        AssertSingleton<BoardCatalog>(container);
        AssertSingleton<BoardSession>(container);
        AssertSingleton<BoardRunReport>(container);
        AssertSingleton<IBoardTroopAdapter>(container);
        AssertSingleton<BoardRosterService>(container);
        AssertSingleton<IBoardMenuAdapter>(container);
        AssertSingleton<IBoardGameManagerFactory>(container);
        AssertSingleton<BoardMissionLauncher>(container);
        AssertSingleton<BoardSetupPrompt>(container);
        AssertSingleton<BoardAgain>(container);
        AssertSingleton<BoardMenuEntry>(container);
        AssertSingleton<BoardAutorunPlan>(container);
        AssertSingleton<IBoardAutorunHost>(container);
        AssertSingleton<BoardAutorunDriver>(container);
    }

    [TestMethod]
    public void RegisterServices_CoreFactoryAndAutorunHost_DefaultToNullAndCanBeReplaced()
    {
        var container = Registered();

        var factory = container.Resolve<IBoardGameManagerFactory>();
        Assert.IsInstanceOfType(factory, typeof(NullBoardGameManagerFactory));
        Assert.IsFalse(factory.Start(new BoardMatchSetup("field", "gondor", "mordor", BoardAiLevel.Captain, 1u)));

        var host = container.Resolve<IBoardAutorunHost>();
        Assert.IsInstanceOfType(host, typeof(NullBoardAutorunHost));
        Assert.IsFalse(host.AtMainMenu);
        Assert.IsFalse(host.Start(new BoardMatchSetup("field", "gondor", "mordor", BoardAiLevel.Captain, 1u)));

        var clientFactory = Substitute.For<IBoardGameManagerFactory>();
        var clientHost = Substitute.For<IBoardAutorunHost>();
        container.RegisterInstance(clientFactory, ifAlreadyRegistered: IfAlreadyRegistered.Replace);
        container.RegisterInstance(clientHost, ifAlreadyRegistered: IfAlreadyRegistered.Replace);

        Assert.AreSame(clientFactory, container.Resolve<IBoardGameManagerFactory>());
        Assert.AreSame(clientHost, container.Resolve<IBoardAutorunHost>());
    }

    [TestMethod]
    public void OnPhase_MainMenu_InstallsMenuOptionOnceAcrossRepeats()
    {
        var container = Registered();
        var menu = new FakeMenu();
        container.RegisterInstance<IBoardMenuAdapter>(menu, ifAlreadyRegistered: IfAlreadyRegistered.Replace);
        MainMenuStep.ResetForTests();
        var module = new BoardIsSetModule();

        module.OnPhase(ApplyPhase.MainMenu, container);
        module.OnPhase(ApplyPhase.MainMenu, container);

        Assert.AreEqual(1, menu.AddCalls);
        Assert.IsTrue(menu.HasOption(BoardMenuEntry.OptionId));
    }

    [TestMethod]
    public void OnPhase_OtherPhases_InstallsNothing()
    {
        var container = Registered();
        var menu = new FakeMenu();
        container.RegisterInstance<IBoardMenuAdapter>(menu, ifAlreadyRegistered: IfAlreadyRegistered.Replace);
        var module = new BoardIsSetModule();

        foreach (var phase in new[] { ApplyPhase.ProcessLoad, ApplyPhase.GameInit, ApplyPhase.FirstMission })
            module.OnPhase(phase, container);

        Assert.AreEqual(0, menu.AddCalls);
    }

    [TestMethod]
    public void OnPhase_MainMenuWhenMenuThrows_CatchesAndLogsWarning()
    {
        var logger = Substitute.For<IModLogger>();
        var container = Registered(logger);
        var menu = Substitute.For<IBoardMenuAdapter>();
        menu.HasOption(Arg.Any<string>()).Returns(_ => throw new InvalidOperationException("no module"));
        container.RegisterInstance(menu, ifAlreadyRegistered: IfAlreadyRegistered.Replace);
        MainMenuStep.ResetForTests();

        new BoardIsSetModule().OnPhase(ApplyPhase.MainMenu, container);

        logger.Received(1).LogWarning(Arg.Is<string>(line => line.Contains("board is set menu option")));
    }

    private static Container Registered(IModLogger? logger = null)
    {
        var container = new Container();
        container.RegisterInstance(Substitute.For<IPathService>());
        container.RegisterInstance(logger ?? Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IOutcomeLog>());
        container.RegisterInstance(Substitute.For<IDedicatedServerProvider>());
        var configProvider = Substitute.For<ITroopRolesConfigProvider>();
        configProvider.GetConfig().Returns(new TroopRolesConfig());
        var resolver = new TroopRoleResolver(configProvider, Substitute.For<IRaceManager>());
        container.RegisterInstance(resolver);
        container.RegisterInstance(new TroopRoleDescriber(resolver, new TroopRoleService(), new TroopRoleSettingsProvider()));
        new BoardIsSetModule().RegisterServices(container);
        return container;
    }

    private static void AssertSingleton<T>(IResolver container) where T : class
    {
        var first = container.Resolve<T>();
        Assert.IsNotNull(first);
        Assert.AreSame(first, container.Resolve<T>(), typeof(T).Name + " must be a singleton");
    }

    private sealed class FakeMenu : IBoardMenuAdapter
    {
        private readonly HashSet<string> _options = new(StringComparer.Ordinal);

        public int AddCalls { get; private set; }

        public bool HasOption(string id) => _options.Contains(id);

        public void AddOption(string id, string label, string hint, int orderIndex, Func<bool> isHidden, Action onChosen)
        {
            AddCalls++;
            _options.Add(id);
        }

        public void Choose(string title, string description, IReadOnlyList<BoardChoice> choices, Action<string> onPicked)
        {
        }

        public void Notify(string message)
        {
        }

        public void EndGame()
        {
        }
    }
}
