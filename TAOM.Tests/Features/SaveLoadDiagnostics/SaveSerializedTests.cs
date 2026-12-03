using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Definition;
using TaleWorlds.SaveSystem.Save;
using TAOM.Core.Logging;
using TAOM.Features.SaveLoadDiagnostics;
using TAOM.Features.SaveLoadDiagnostics.Domain;
using TAOM.Features.SaveLoadDiagnostics.Hooks;
using TAOM.Tests.Migration;

namespace TAOM.Tests.Features.SaveLoadDiagnostics;

[TestClass]
[DoNotParallelize]
[TestCategory("RequiresGame")]
public class SaveSerializedTests
{
    private const string HarmonyId = "taom.tests.save-serialized";

    private List<string> _lines = null!;
    private SaveLoadDiagnosticsService _service = null!;

    [TestInitialize]
    public void Setup()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));
        _lines = new List<string>();
        var logger = Substitute.For<IModLogger>();
        logger.When(l => l.LogInfo(Arg.Any<string>())).Do(c => _lines.Add(c.Arg<string>()));
        _service = new SaveLoadDiagnosticsService(logger);
    }

    [TestCleanup]
    public void Cleanup()
    {
        new Harmony(HarmonyId).UnpatchAll(HarmonyId);
        SaveContext_Save_Patch.Initialize(null);
    }

    [TestMethod]
    public void LogSaveSerialized_OneLineWithTimeSizesCountsAndMemory()
    {
        _service.BeginSaveAttempt("save7");

        _service.LogSaveSerialized(
            new SaveSerializedFacts(true, 2301.4, 9228557, 54000000, 66720000, 1230000, 176795, 123763, "h=1 obj=2 ctr=3 str=4", ""), "gc=1/2/3 heapMB=900");

        var line = _lines.Single(l => l.Contains("phase=SaveSerialized"));
        StringAssert.Contains(line, "name='save7' ok=true serializeMs=2301 totalMB=131.18 headerMB=9.23 objectMB=54.00 containerMB=66.72 stringMB=1.23 "
            + "objects=176795 containers=123763 engine='h=1 obj=2 ctr=3 str=4' heapBeforeMB=");
        StringAssert.Matches(line, new System.Text.RegularExpressions.Regex(@"gcDuring=\d+/\d+/\d+ gc=1/2/3 heapMB=900$"));
        Assert.AreEqual("save7", _service.LastSerialized!.Value.Name);
        Assert.AreEqual(176795, _service.LastSerialized.Value.Facts.Objects);
    }

    [TestMethod]
    public void LogSaveSerialized_AFailedSave_KeepsTheEnginesReasonOnOneLine()
    {
        _service.LogSaveSerialized(new SaveSerializedFacts(false, 5, 0, 0, 0, 0, 0, 0, "", "SaveContext Error\nCould not find type"), "");

        StringAssert.Contains(_lines.Single(), "ok=false");
        StringAssert.Contains(_lines.Single(), "error='SaveContext Error Could not find type'");
    }

    [TestMethod]
    public void LogSaveSerialized_WithNullBlocks_ReportsTheirCount()
    {
        _service.LogSaveSerialized(new SaveSerializedFacts(false, 5, 0, 10, 7, 0, 2, 2, "", "worker failed", 2), "gc=1/2/3 heapMB=900");

        var line = _lines.Single();
        StringAssert.Contains(line, "nullBlocks=2");
        StringAssert.Contains(line, "error='worker failed'");
    }

    [TestMethod]
    public void BeginSaveAttempt_ForgetsTheSaveBefore()
    {
        _service.BeginSaveAttempt("one");
        _service.LogSaveSerialized(new SaveSerializedFacts(true, 1, 1, 1, 1, 1, 1, 1, "", ""), "");

        _service.BeginSaveAttempt("two");

        Assert.IsNull(_service.LastSerialized);
    }

    [TestMethod]
    public void Read_CountsTheBytesOfEverySection()
    {
        var data = new GameData(new byte[5], new byte[2], new[] { new byte[10], new byte[20] }, new[] { new byte[7] });
        var metaData = new MetaData { ["SavePredictedSizes"] = "h=5 obj=30 ctr=7 str=2" };

        var facts = SaveContext_Save_Patch.Read(data, metaData, 3, true, null);

        Assert.AreEqual(new SaveSerializedFacts(true, 3, 5, 30, 7, 2, 2, 1, "h=5 obj=30 ctr=7 str=2", ""), facts);
    }

    [TestMethod]
    public void Read_CountsNullBlocksAndSumsTheRest()
    {
        var data = new GameData(new byte[5], new byte[2], new byte[][] { new byte[10], null!, new byte[20] }, new byte[][] { null!, new byte[7] });
        var metaData = new MetaData { ["SavePredictedSizes"] = "h=5 obj=30 ctr=7 str=2" };

        var facts = SaveContext_Save_Patch.Read(data, metaData, 3, false, "worker failed");

        Assert.AreEqual(new SaveSerializedFacts(false, 3, 5, 30, 7, 2, 3, 2, "h=5 obj=30 ctr=7 str=2", "worker failed", 2), facts);
    }

    [TestMethod]
    public void Patch_AFailedSaveOfTheRealEngine_IsLoggedWithItsReason()
    {
        SaveContext_Save_Patch.Initialize(_service);
        new Harmony(HarmonyId).CreateClassProcessor(typeof(SaveContext_Save_Patch)).Patch();
        _service.BeginSaveAttempt("save7");

        var saved = new SaveContext(new DefinitionContext()).Save(new Uri("http://localhost"), new MetaData(), out var error);

        Assert.IsFalse(saved, "the premise: the engine cannot save a type nobody defined");
        StringAssert.Contains(error, "SaveContext Error");
        StringAssert.Contains(_lines.Single(l => l.Contains("phase=SaveSerialized")), "ok=false");
        StringAssert.Contains(_lines.Last(), "error='SaveContext Error");
    }
}
