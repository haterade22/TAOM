using System;
using System.Linq;
using DryIoc;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.SaveSystem;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.CoopInterop;
using TAOM.Features.SaveLoadDiagnostics;
using TAOM.Features.SaveLoadDiagnostics.Hooks;
using TAOM.Features.SaveSlimming;
using TAOM.Features.SaveSlimming.Hooks;
using TAOM.Tests.Infrastructure;
using Arg = NSubstitute.Arg;

namespace TAOM.Tests.Features.SaveSlimming;

[TestClass]
[DoNotParallelize]
[TestCategory("RequiresGame")]
public class SaveSlimmingWiringTests
{
    private IStanceStoreAdapter _stances = null!;
    private ISaveProbeAdapter _saves = null!;
    private IModLogger _logger = null!;
    private SaveSlimmingService _slimming = null!;
    private SaveProbeService _probe = null!;
    private SaveSlimmingBehavior _behavior = null!;

    [TestInitialize]
    public void Setup()
    {
        _stances = Substitute.For<IStanceStoreAdapter>();
        _stances.Problem.Returns((string?)null);
        _stances.ReadWarState().Returns(new WarStateSum());
        _saves = Substitute.For<ISaveProbeAdapter>();
        _saves.IsMapStateActive.Returns(true);
        _saves.SaveNames().Returns(Array.Empty<string>());
        _saves.LoadedSaveEntry(Arg.Any<string>()).Returns((string?)null);
        _logger = Substitute.For<IModLogger>();
        _slimming = new SaveSlimmingService(_stances, Substitute.For<ICoopPresenceProvider>(), Substitute.For<IOutcomeLog>(), _logger);
        _probe = new SaveProbeService(_saves, _slimming, Substitute.For<ISaveLoadDiagnosticsService>(), Substitute.For<IOutcomeLog>(), _logger);
        _behavior = new SaveSlimmingBehavior(_slimming, _probe, _saves, _logger);
    }

    [TestCleanup]
    public void Cleanup() => Patch190_SaveSlimming.Initialize(null, null);

    [TestMethod]
    public void Prefix_FilteredSave_StoresTheWarStateBeforeTheLinksAreSwapped()
    {
        var links = new FilteredStances(this, "original", "copy", 1, 2);
        _stances.Filter(Arg.Any<Func<IStanceView, bool>>()).Returns(links);
        _slimming.FilterEverySave = true;
        Patch190_SaveSlimming.Initialize(_slimming, _logger);
        var metaData = new MetaData();

        Patch190_SaveSlimming.Prefix(metaData, "save1", out var state);

        Assert.IsNotNull(state);
        Assert.AreEqual(new WarStateSum().ToString(), metaData["TAOM_WarState"]);
        Assert.AreEqual("yes", metaData[SaveSlimmingService.FilteredKey]);
        Assert.IsNull(metaData[SaveSlimmingService.ProbeKey]);
        Received.InOrder(() =>
        {
            _stances.ReadWarState();
            _stances.Install(links);
        });
    }

    [TestMethod]
    public void Prefix_TheFilterIsOff_LeavesTheMetadataAlone()
    {
        Patch190_SaveSlimming.Initialize(_slimming, _logger);
        var metaData = new MetaData();

        Patch190_SaveSlimming.Prefix(metaData, "save1", out var state);

        Assert.IsNull(state);
        Assert.AreEqual(0, metaData.Count);
    }

    [TestMethod]
    public void Prefix_ProbeSaveUnfiltered_MarksProbeAndRecordsFilteredNo()
    {
        _slimming.MarkProbe("taom_probe_full");
        _slimming.Request("taom_probe_full", false);
        Patch190_SaveSlimming.Initialize(_slimming, _logger);
        var metaData = new MetaData();

        Patch190_SaveSlimming.Prefix(metaData, "taom_probe_full", out var state);

        Assert.IsNull(state);
        Assert.AreEqual("yes", metaData[SaveSlimmingService.ProbeKey]);
        Assert.AreEqual("no", metaData[SaveSlimmingService.FilteredKey]);
        Assert.AreEqual(new WarStateSum().ToString(), metaData[SaveSlimmingService.WarStateKey]);
    }

    [TestMethod]
    public void OnSessionLaunched_TheLoadedSaveHoldsAWarState_IsChecked()
    {
        _saves.LoadedSaveEntry("TAOM_WarState").Returns("pairs=1 wars=0 sum=0");
        _saves.LoadedSaveEntry("TAOM_SaveFiltered").Returns("yes");
        _saves.ActiveSaveSlot.Returns("taom_probe_slim");

        _behavior.OnSessionLaunched();

        _stances.Received(1).ReadWarState();
        _logger.Received(1).LogInfo(Arg.Is<string>(m => m.Contains("filtered=yes") && m.Contains("name='taom_probe_slim'")));
    }

    [TestMethod]
    public void OnSessionLaunched_AnOrdinarySaveOrANewCampaign_AsksNothing()
    {
        _behavior.OnSessionLaunched();

        _stances.DidNotReceive().ReadWarState();
    }

    [TestMethod]
    public void OnSessionLaunched_TheFileCannotBeRead_DoesNotStopTheLoad()
    {
        _saves.LoadedSaveEntry(Arg.Any<string>()).Returns(_ => throw new InvalidOperationException("locked"));

        _behavior.OnSessionLaunched();

        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("locked")));
    }

    [TestMethod]
    public void OnDay_AndOnSaveOver_CatchAndLogExceptions()
    {
        _saves.IsMapStateActive.Returns(_ => throw new InvalidOperationException("day boom"));
        _behavior.OnDay();
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("day boom")));

        _saves.SaveEntry(Arg.Any<string>(), Arg.Any<string>()).Returns(_ => throw new InvalidOperationException("over boom"));
        _behavior.OnSaveOver(true, "save001");
        _logger.Received(1).LogWarning(Arg.Is<string>(m => m.Contains("over boom")));
    }

    [TestMethod]
    public void Behavior_SubscribesToAllThreeCampaignEvents()
    {
        var src = RepoPaths.ReadSource("Main/Features/SaveSlimming/SaveSlimmingBehavior.cs", stripComments: true);

        StringAssert.Contains(src, "CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, _ => OnSessionLaunched());");
        StringAssert.Contains(src, "CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDay);");
        StringAssert.Contains(src, "CampaignEvents.OnSaveOverEvent.AddNonSerializedListener(this, OnSaveOver);");
    }

    [TestMethod]
    public void ReadWarState_WaitsForAsyncTasksBeforeQueryingFactions()
    {
        var src = RepoPaths.ReadSource("Main/Adapters/StanceStoreAdapter.cs", stripComments: true);
        var bodyStart = src.IndexOf("public WarStateSum ReadWarState()", StringComparison.Ordinal);
        Assert.IsTrue(bodyStart >= 0);
        var waitAt = src.IndexOf("WaitAsyncTasks();", bodyStart, StringComparison.Ordinal);
        var queryAt = src.IndexOf("IsAtWarAgainstFaction(", bodyStart, StringComparison.Ordinal);

        Assert.IsTrue(waitAt > bodyStart && waitAt < queryAt, "ReadWarState must wait for async tasks before calling IsAtWarAgainstFaction");
    }

    [TestMethod]
    public void NextCampaignBehavior_ClearsAnArmedProbe()
    {
        _saves.CampaignDay.Returns(1.0);
        _probe.Arm(SaveProbePlan.Parse(new[] { "3", "slim" }, out _)!);

        var next = new SaveSlimmingBehavior(_slimming, _probe, _saves, _logger);
        _saves.CampaignDay.Returns(3.0);
        next.OnDay();

        _saves.DidNotReceiveWithAnyArgs().SaveAs(default!);
        Assert.IsNull(_slimming.Begin("taom_probe"));
    }

    [TestMethod]
    public void BothModules_AreListedOnce_AndResolveFromTheContainer()
    {
        var slimming = FeatureModules.All.OfType<SaveSlimmingModule>().Single();
        var diagnostics = FeatureModules.All.OfType<SaveLoadDiagnosticsModule>().Single();
        Assert.AreEqual((Patch190_SaveSlimming.Category, ApplyPhase.GameInit), (slimming.PatchCategories.Single().Category, slimming.PatchCategories.Single().Phase));
        Assert.AreEqual((SaveContext_Save_Patch.Category, ApplyPhase.GameInit), (diagnostics.PatchCategories.Single().Category, diagnostics.PatchCategories.Single().Phase));
        Assert.IsFalse(slimming.OwnsSaveData, "a fault here must not fail a campaign start");

        using var container = new Container();
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IOutcomeLog>());
        container.RegisterInstance(Substitute.For<ICoopPresenceProvider>());
        container.RegisterInstance(Substitute.For<ISaveLoadDiagnosticsService>());
        slimming.RegisterServices(container);
        try
        {
            slimming.InitializeStatics(container);
            diagnostics.InitializeStatics(container);
            Assert.IsInstanceOfType(slimming.CampaignBehaviors.Single().Create(container), typeof(SaveSlimmingBehavior));
        }
        finally
        {
            Patch190_SaveSlimming.Initialize(null, null);
            SaveContext_Save_Patch.Initialize(null);
        }
    }

    [TestMethod]
    public void WarStateSum_OrderOfPairsAndSides_DoesNotMatter()
    {
        var one = new WarStateSum();
        one.Add("k:a", "c:b", true);
        one.Add("k:a", "c:c", true);
        one.Add("c:b", "c:c", false);
        var other = new WarStateSum();
        other.Add("c:c", "c:b", false);
        other.Add("c:c", "k:a", true);
        other.Add("c:b", "k:a", true);

        Assert.AreEqual(one.ToString(), other.ToString());
        StringAssert.StartsWith(one.ToString(), "pairs=3 wars=2 sum=");
    }

    [TestMethod]
    public void WarStateSum_AnotherWarOfTheSameCount_IsAnotherText()
    {
        var one = new WarStateSum();
        one.Add("k:a", "k:b", true);
        one.Add("k:a", "k:c", false);
        var other = new WarStateSum();
        other.Add("k:a", "k:b", false);
        other.Add("k:a", "k:c", true);

        Assert.AreNotEqual(one.ToString(), other.ToString());
    }
}
