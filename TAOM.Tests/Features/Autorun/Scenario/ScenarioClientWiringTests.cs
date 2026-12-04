using System.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TAOM.Client;
using TAOM.Client.Features.Autorun;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.Autorun.Scenario;
using TAOM.Tests.Infrastructure;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.Autorun.Scenario;

/// <summary>
/// Wiring of the campaign scenario autorun's client half (#1075, ADR-013): the Client host replaces core's null host, and the client's
/// application tick builds the driver only through the start helper and ticks it. The host is never constructed here: it subscribes to
/// engine events, so the composition check resolves the registration's implementation type only.
/// </summary>
[TestClass]
[TestCategory("RequiresGame")]
public class ScenarioClientWiringTests
{
    [ClassInitialize]
    public static void Init(Microsoft.VisualStudio.TestTools.UnitTesting.TestContext _) => GameAssemblies.EnsureLoaded();

    [TestCleanup]
    public void Cleanup() => ClientComposition.Current = null;

    [TestMethod]
    public void Apply_OverCoresNullHost_RegistersTheClientHost()
    {
        var container = new Container();
        container.Register<ICampaignAutorunHost, NullCampaignAutorunHost>(Reuse.Singleton);
        container.RegisterInstance(Substitute.For<IModLogger>());
        ClientComposition.Current = new TaomClientComposition();

        ClientComposition.Apply(container);

        var registration = container.GetServiceRegistrations()
            .Single(r => r.ServiceType == typeof(ICampaignAutorunHost));
        Assert.AreEqual(typeof(CampaignAutorunHost), registration.Factory.ImplementationType);
    }

    [TestMethod]
    public void ClientSubModuleSource_BuildsTheDriverThroughTheStartHelper_AndTicksIt()
    {
        var src = RepoPaths.ReadSource("Client/ClientSubModule.cs", stripComments: true);

        StringAssert.Contains(src,
            "_scenarioAutorun = ScenarioAutorunStart.Driver(IoC.Resolve<ScenarioPlan>(), IoC.Resolve<ScenarioAutorunDriver>, IoC.Resolve<IModLogger>());");
        StringAssert.Contains(src, "_scenarioAutorun?.Tick(dt);");
    }

    [TestMethod]
    public void ClientSubModuleSource_RestoresTheFocusSettingAtEveryGameEnd()
    {
        var src = RepoPaths.ReadSource("Client/ClientSubModule.cs", stripComments: true);

        StringAssert.Contains(src, "public override void OnGameEnd(Game game)");
        StringAssert.Contains(src, "_scenarioAutorun?.GameEnded();");
    }

    [TestMethod]
    public void HostSource_TakesItsPlanByConstructor_AndResolvesNothingItself()
    {
        var src = RepoPaths.ReadSource("Client/Features/Autorun/CampaignAutorunHost.cs", stripComments: true);

        Assert.IsFalse(src.Contains("IoC."), "the host takes its plan by constructor");
        StringAssert.Contains(src, "public CampaignAutorunHost(ScenarioPlan plan, MapTourControl mapTour, ISaveLoadDiagnosticsService saveLoadDiagnostics)");
    }

    // #1368: the driver opens the dev menu through its own Open (the same refusals), then picks an option on the path a person's click
    // takes (GameMenuItemVM.ExecuteAction -> MenuContext.InvokeConsequence), which runs no condition itself, so the host checks it first.
    [TestMethod]
    public void HostSource_ChoosesAStoryOptionAsAClickDoes()
    {
        var src = RepoPaths.ReadSource("Client/Features/Autorun/CampaignAutorunHost.cs", stripComments: true);

        StringAssert.Contains(src, "GetCampaignBehavior<StoryDevMenuBehavior>()");
        StringAssert.Contains(src, ".Open(missionId, true, verdict => _storyVerdict = verdict)");
        StringAssert.Contains(src, "MenuRepeatObjects.Count > 0");
        StringAssert.Contains(src, ".GetMenuOptionConditionsHold(");
        StringAssert.Contains(src, ".InvokeConsequence(index)");
        StringAssert.Contains(src, "Choose(StoryDevMenuBehavior.MenuId, StoryDevMenuBehavior.OpenOptionId)");
        StringAssert.Contains(src, "Choose(StoryDevMenuBehavior.MenuId, StoryDevMenuBehavior.BackOptionId)");
        Assert.IsFalse(src.Contains("StoryMissionLauncher"), "the mission opens from the menu option, never from the launcher directly");
        Assert.IsFalse(src.Contains("RunConsequence"), "the click's path, never the option's consequence run directly");
    }

    // #1105 slices 3 to 5: the offer popup's accept button is the two steps SingleQueryPopUpVM.ExecuteAffirmativeAction runs, in its order: the
    // inquiry's affirmative action, then the close (InformationManager.HideInquiry runs the query manager's own CloseQuery).
    [TestMethod]
    public void HostSource_AcceptsTheOfferPopupAsItsAffirmativeButtonDoes()
    {
        var src = RepoPaths.ReadSource("Client/Features/Autorun/CampaignAutorunHost.cs", stripComments: true);

        var action = src.IndexOf("data.AffirmativeAction?.Invoke();", System.StringComparison.Ordinal);
        var close = src.IndexOf("InformationManager.HideInquiry();", action, System.StringComparison.Ordinal);
        Assert.IsTrue(action > 0 && close > action, "the affirmative action runs first, then the close");
        StringAssert.Contains(src, "GetCampaignBehavior<StoryOfferBehavior>()");
        StringAssert.Contains(src, "BotPlaysNextMission = botPlays");
        StringAssert.Contains(src, "InformationManager.OnShowInquiry += (data, _, _) =>");
        StringAssert.Contains(src, "Choose(StoryOfferBehavior.MenuId, id)");
    }

    // A second ShowInquiry in the same campaign tick is queued by the engine but still fires OnShowInquiry, so the accept never reads the newest one.
    [TestMethod]
    public void HostSource_AcceptsOnlyTheInquiryTheOffersPendingOfferRaised()
    {
        var src = RepoPaths.ReadSource("Client/Features/Autorun/CampaignAutorunHost.cs", stripComments: true);

        StringAssert.Contains(src, "StoryOfferPopup.Line(offer.Window.Title, offer.Window).ToString()");
        StringAssert.Contains(src, "_offerInquiry = data;");
        var from = src.IndexOf("public bool AcceptOfferPopup", System.StringComparison.Ordinal);
        var accept = src.Substring(from, src.IndexOf("public bool OfferMenuShown", from, System.StringComparison.Ordinal) - from);
        Assert.IsFalse(accept.Contains("_lastInquiry"), "the accept presses the offer's own inquiry, never the newest one shown");
        StringAssert.Contains(accept, "_offerInquiry");
    }

    [TestMethod]
    public void HostSource_MapsMissionStateToMission()
    {
        var src = RepoPaths.ReadSource("Client/Features/Autorun/CampaignAutorunHost.cs", stripComments: true);

        StringAssert.Contains(src, "MissionState => AutorunScreen.Mission,");
    }

    [TestMethod]
    public void HostSource_AnEventWindowWaitingCountsAsOpen()
    {
        var src = RepoPaths.ReadSource("Client/Features/Autorun/CampaignAutorunHost.cs", stripComments: true);

        StringAssert.Contains(src, "public bool EventWindowOpenOrWaiting => EventWindows.IsOpen;");
    }

    [TestMethod]
    public void HostSource_LoadsDirectlyWithoutTryLoadSave_AndRestoresLatestSaveGameName()
    {
        var src = RepoPaths.ReadSource("Client/Features/Autorun/CampaignAutorunHost.cs", stripComments: true);

        StringAssert.Contains(src, "MBSaveLoad.GetSaveFileWithName(saveName)");
        StringAssert.Contains(src, "MBSaveLoad.LoadSaveGameData(saveName)");
        var begin = src.IndexOf("_saveLoadDiagnostics.BeginLoadAttempt(saveName);", System.StringComparison.Ordinal);
        var load = src.IndexOf("MBSaveLoad.LoadSaveGameData(saveName)", System.StringComparison.Ordinal);
        Assert.IsTrue(begin > 0 && load > begin, "BeginLoadAttempt runs before LoadSaveGameData so [SaveLoad] lines have a running clock and LoadRequested");
        StringAssert.Contains(src, "new SandBoxGameManager(loadResult)");
        Assert.IsFalse(src.Contains("TryLoadSave"), "TryLoadSave opens a blocking module-mismatch inquiry");
        StringAssert.Contains(src, "_latestSaveBefore ??= BannerlordConfig.LatestSaveGameName ?? string.Empty;");
        var from = src.IndexOf("public void RestoreFocusSetting()", System.StringComparison.Ordinal);
        var end = src.IndexOf("public void EndCampaign()", from, System.StringComparison.Ordinal);
        var restore = src.Substring(from, end - from);
        StringAssert.Contains(restore, "BannerlordConfig.LatestSaveGameName = _latestSaveBefore;");
        StringAssert.Contains(restore, "_latestSaveBefore = null;");
        var suppressStart = src.IndexOf("private void SuppressConfigWrites()", System.StringComparison.Ordinal);
        var newStart = suppressStart >= 0 ? src.IndexOf("public bool StartNewCampaign()", suppressStart, System.StringComparison.Ordinal) : -1;
        var loadStart = newStart >= 0 ? src.IndexOf("public bool LoadCampaign(", newStart, System.StringComparison.Ordinal) : -1;
        var loadEnd = loadStart >= 0 ? src.IndexOf("private static string FormatSaveVersion(", loadStart, System.StringComparison.Ordinal) : -1;
        Assert.IsTrue(suppressStart > 0 && newStart > suppressStart && loadStart > newStart && loadEnd > loadStart);
        var suppress = src.Substring(suppressStart, newStart - suppressStart);
        var startNew = src.Substring(newStart, loadStart - newStart);
        var loadBody = src.Substring(loadStart, loadEnd - loadStart);
        Assert.IsTrue(startNew.IndexOf("SuppressConfigWrites();", System.StringComparison.Ordinal) > 0 && startNew.IndexOf("SuppressConfigWrites();", System.StringComparison.Ordinal) < startNew.IndexOf("MBGameManager.StartNewGame(", System.StringComparison.Ordinal));
        Assert.IsTrue(loadBody.IndexOf("SuppressConfigWrites();", System.StringComparison.Ordinal) > 0 && loadBody.IndexOf("SuppressConfigWrites();", System.StringComparison.Ordinal) < loadBody.IndexOf("MBSaveLoad.LoadSaveGameData(saveName)", System.StringComparison.Ordinal));
        StringAssert.Contains(suppress, "_completedKingBefore ??= BannerlordConfig.CompletedKingPlaythrough;");
        StringAssert.Contains(suppress, "_completedVassalBefore ??= BannerlordConfig.CompletedVassalPlaythrough;");
        StringAssert.Contains(suppress, "_completedMercenaryBefore ??= BannerlordConfig.CompletedMercenaryPlaythrough;");
        StringAssert.Contains(suppress, "BannerlordConfig.CompletedKingPlaythrough = true;");
        StringAssert.Contains(suppress, "BannerlordConfig.CompletedVassalPlaythrough = true;");
        StringAssert.Contains(suppress, "BannerlordConfig.CompletedMercenaryPlaythrough = true;");
        StringAssert.Contains(restore, "BannerlordConfig.CompletedKingPlaythrough = kingBefore;");
        StringAssert.Contains(restore, "_completedKingBefore = null;");
        StringAssert.Contains(restore, "BannerlordConfig.CompletedVassalPlaythrough = vassalBefore;");
        StringAssert.Contains(restore, "_completedVassalBefore = null;");
        StringAssert.Contains(restore, "BannerlordConfig.CompletedMercenaryPlaythrough = mercenaryBefore;");
        StringAssert.Contains(restore, "_completedMercenaryBefore = null;");
    }

    [TestMethod]
    public void HostSource_KeepFastForward_ChecksNonWaitMenuBeforeWritingTimeControlMode()
    {
        var src = RepoPaths.ReadSource("Client/Features/Autorun/CampaignAutorunHost.cs", stripComments: true);
        var from = src.IndexOf("public bool KeepFastForward(", System.StringComparison.Ordinal);
        var end = src.IndexOf("public bool TimeLocked", from, System.StringComparison.Ordinal);
        var body = src.Substring(from, end - from);

        var menu = body.IndexOf("AtMenu", System.StringComparison.Ordinal);
        var wait = menu >= 0 ? body.IndexOf("IsWaitActive", menu, System.StringComparison.Ordinal) : -1;
        var earlyReturn = wait >= 0 ? body.IndexOf("return reset;", wait, System.StringComparison.Ordinal) : -1;
        var write = body.IndexOf("campaign.TimeControlMode = CampaignTimeControlMode.UnstoppableFastForward;", System.StringComparison.Ordinal);
        Assert.IsTrue(menu > 0 && wait > menu && earlyReturn > wait && write > earlyReturn, "non-wait menu check must exit before writing TimeControlMode");
    }

    [TestMethod]
    public void HostSource_PrepareMap_TurnsIronmanModeOffAndReportsIt()
    {
        var src = RepoPaths.ReadSource("Client/Features/Autorun/CampaignAutorunHost.cs", stripComments: true);
        var from = src.IndexOf("public string PrepareMap()", System.StringComparison.Ordinal);
        var end = src.IndexOf("public bool KeepFastForward(", from, System.StringComparison.Ordinal);
        var body = src.Substring(from, end - from);

        StringAssert.Contains(body, "CampaignOptions.IsIronmanMode = false;");
        StringAssert.Contains(body, "ironman=off");
    }

    [TestMethod]
    public void HostSource_ActiveStateName_ReadsActiveStatesTypeName()
    {
        var src = RepoPaths.ReadSource("Client/Features/Autorun/CampaignAutorunHost.cs", stripComments: true);

        StringAssert.Contains(src, "public string? ActiveStateName => GameStateManager.Current?.ActiveState?.GetType().Name;");
    }
}
