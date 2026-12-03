using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using DryIoc;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using NSubstitute;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.SaveSystem;
using TaleWorlds.SaveSystem.Save;
using TAOM.Adapters;
using TAOM.Composition;
using TAOM.Core.Logging;
using TAOM.Features.StuckSaveGuard;
using TAOM.Features.StuckSaveGuard.Hooks;
using TAOM.Tests.Migration;
using Arg = NSubstitute.Arg;

namespace TAOM.Tests.Features.StuckSaveGuard;

/// <summary>
/// #1695 against the installed engine. With no campaign in the test host, the real <c>SaveHandler.SaveTick</c> throws at
/// its <c>OnBeforeSave</c> call, after it moved to AwaitingCompletion: the defect's own shape.
/// </summary>
[TestClass]
[DoNotParallelize]
[TestCategory("RequiresGame")]
public class StuckSavePatchTests
{
    private const string HarmonyId = "taom.tests.stuck-save";
    private static readonly FieldInfo CurrentGame = AccessTools.Field(typeof(Game), "_current");
    private Harmony _harmony = null!;
    private IModLogger _patchLogger = null!;
    private IModLogger _serviceLogger = null!;
    private object? _gameBefore;

    [TestInitialize]
    public void Setup()
    {
        if (!GameAssemblies.EnsureLoaded())
            Assert.Inconclusive("Game assemblies not loaded: " + string.Join("; ", GameAssemblies.Diagnostics));
        _harmony = new Harmony(HarmonyId);
        _gameBefore = CurrentGame.GetValue(null);
        CurrentGame.SetValue(null, null);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _harmony?.UnpatchAll(HarmonyId);
        Patch186_StuckSave.Initialize(null, null);
        CurrentGame.SetValue(null, _gameBefore);
    }

    [TestMethod]
    public void SaveTick_ThrowsBeforeTheWrite_Unpatched_StaysSavingForever()
    {
        var handler = SavingHandler();

        Assert.IsNotNull(Tick(handler), "the premise: the engine's save step throws here");
        for (int i = 0; i < 5; i++) Tick(handler);

        Assert.IsTrue(handler.IsSaving, "the engine defect is gone: retire Patch186");
    }

    [TestMethod]
    public void SaveTick_ThrowsBeforeTheWrite_Patched_EndsTheSaveAndKeepsTheException()
    {
        ApplyPatch();
        var handler = SavingHandler();

        var thrown = Tick(handler);

        Assert.IsInstanceOfType(thrown, typeof(NullReferenceException), "the crash report must still see the original exception");
        Assert.IsFalse(handler.IsSaving);
        Assert.AreEqual("PreSave", StepOf(handler));
    }

    [TestMethod]
    public void SaveTick_AnotherSaveIsQueued_Patched_OnlyTheFailedOneIsDropped()
    {
        ApplyPatch();
        var handler = SavingHandler();
        handler.SaveAs("second");

        Tick(handler);

        Assert.IsTrue(handler.IsSaving, "the second request must still run");
        Assert.AreEqual("PreSave", StepOf(handler));

        Step.SetValue(handler, Enum.Parse(Step.FieldType, "Saving"));
        Tick(handler);
        Assert.IsFalse(handler.IsSaving, "exactly one request was left");
    }

    [TestMethod]
    public void SaveTick_TheWriteFaulted_Patched_ClearsTheWriteAndEndsTheSave()
    {
        ApplyPatch();
        var source = new TaskCompletionSource<SaveResultWithMessage>();
        source.SetException(new InvalidOperationException("serializer"));
        var game = GameWriting(source.Task);
        var handler = SavingHandler("AwaitingCompletion");

        Assert.IsNull(Tick(handler));

        Assert.IsNull(ActiveWrite.GetValue(game), "Game.OnTick would throw on it every frame");
        Assert.IsFalse(handler.IsSaving);
        _serviceLogger.Received(1).LogError(Arg.Is<string>(m => m.Contains("serializer")));
        _patchLogger.Received(1).LogError(Arg.Is<string>(m => m.Contains("ending the failed save threw")));
    }

    [TestMethod]
    public void SaveTick_PatchedWithNoService_LeavesTheEngineAlone()
    {
        _harmony.CreateClassProcessor(typeof(Patch186_StuckSave)).Patch();
        var handler = SavingHandler();

        Assert.IsInstanceOfType(Tick(handler), typeof(NullReferenceException));
        Assert.IsTrue(handler.IsSaving);
    }

    [TestMethod]
    public void Finalizer_RunsFirst_SoPatchShieldCannotHideTheException()
    {
        ApplyPatch();

        var finalizer = Harmony.GetPatchInfo(AccessTools.Method(typeof(SaveHandler), "SaveTick")).Finalizers.Single(f => f.owner == HarmonyId);

        Assert.AreEqual(Priority.First, finalizer.priority);
    }

    [TestMethod]
    public void SaveTick_TheWriteRuns_Patched_KeepsTheSave()
    {
        ApplyPatch();
        var game = GameWriting(new TaskCompletionSource<SaveResultWithMessage>().Task);
        var handler = SavingHandler("AwaitingCompletion");

        Assert.IsNull(Tick(handler));

        Assert.IsNotNull(ActiveWrite.GetValue(game));
        Assert.IsTrue(handler.IsSaving);
    }

    [TestMethod]
    public void Module_IsListedOnce_DeclaresTheCategoryAtGameInit_AndWiresThePatch()
    {
        var module = FeatureModules.All.OfType<StuckSaveModule>().Single();
        var category = module.PatchCategories.Single();
        Assert.AreEqual("Patch186_StuckSave", category.Category);
        Assert.AreEqual(ApplyPhase.GameInit, category.Phase);

        using var container = new Container();
        container.RegisterInstance(Substitute.For<IModLogger>());
        container.RegisterInstance(Substitute.For<IOutcomeLog>());
        module.RegisterServices(container);
        module.InitializeStatics(container);
        _harmony.CreateClassProcessor(typeof(Patch186_StuckSave)).Patch();
        var handler = SavingHandler();

        Tick(handler);

        Assert.IsFalse(handler.IsSaving);
    }

    [TestMethod]
    public void SaveTick_PreSaveStepThrows_Patched_KeepsTheRequest()
    {
        // OnSaveStarted throws here too, but the engine's next ticks still reach the write.
        ApplyPatch();
        var handler = new SaveHandler();
        handler.SaveAs("first");

        Assert.IsNotNull(Tick(handler));

        Assert.IsTrue(handler.IsSaving);
    }

    [TestMethod]
    public void ReadWrite_NoActiveWrite_IsNoWrite() =>
        Assert.AreEqual(PendingSaveState.NoWrite, PendingSaveAdapter.ReadWrite(null));

    [TestMethod]
    public void ReadWrite_AnotherType_IsUnknown() =>
        Assert.AreEqual(PendingSaveState.Unknown, PendingSaveAdapter.ReadWrite("a later engine's type"));

    [TestMethod]
    public void ReadWrite_CancelledTask_IsWriteFaulted()
    {
        var source = new TaskCompletionSource<SaveResultWithMessage>();
        var write = Write(source.Task);
        source.SetCanceled();

        Assert.AreEqual(PendingSaveState.WriteFaulted, PendingSaveAdapter.ReadWrite(write));
    }

    [TestMethod]
    public void ReadWrite_RunningOrFinishedTask_IsWriting()
    {
        var source = new TaskCompletionSource<SaveResultWithMessage>();
        var write = Write(source.Task);
        Assert.AreEqual(PendingSaveState.Writing, PendingSaveAdapter.ReadWrite(write));

        // Finished but not yet collected by Game.OnTick: the normal end of every save.
        source.SetResult(new SaveResultWithMessage(SaveResult.Success, ""));
        Assert.AreEqual(PendingSaveState.Writing, PendingSaveAdapter.ReadWrite(write));
    }

    [TestMethod]
    public void ReadWrite_FaultedTask_IsWriteFaulted()
    {
        var source = new TaskCompletionSource<SaveResultWithMessage>();
        var write = Write(source.Task);
        source.SetException(new InvalidOperationException("disk"));

        Assert.AreEqual(PendingSaveState.WriteFaulted, PendingSaveAdapter.ReadWrite(write));
    }

    private void ApplyPatch()
    {
        _patchLogger = Substitute.For<IModLogger>();
        _serviceLogger = Substitute.For<IModLogger>();
        Patch186_StuckSave.Initialize(new StuckSaveService(Substitute.For<IOutcomeLog>(), _serviceLogger), _patchLogger);
        _harmony.CreateClassProcessor(typeof(Patch186_StuckSave)).Patch();
    }

    private static FieldInfo Step => AccessTools.Field(typeof(SaveHandler), "_saveStep");

    private static string StepOf(SaveHandler handler) => Step.GetValue(handler)!.ToString()!;

    private static FieldInfo ActiveWrite => AccessTools.Field(typeof(Game), "_currentActiveSaveData");

    private static Game GameWriting(Task<SaveResultWithMessage> task)
    {
        var game = (Game)FormatterServices.GetUninitializedObject(typeof(Game));
        ActiveWrite.SetValue(game, Write(task));
        CurrentGame.SetValue(null, game);
        return game;
    }

    private static SaveHandler SavingHandler(string step = "Saving")
    {
        var handler = new SaveHandler();
        handler.SaveAs("first");
        Step.SetValue(handler, Enum.Parse(Step.FieldType, step));
        return handler;
    }

    private static Exception? Tick(SaveHandler handler)
    {
        try
        {
            AccessTools.Method(typeof(SaveHandler), "SaveTick").Invoke(handler, null);
            return null;
        }
        catch (TargetInvocationException ex)
        {
            return ex.InnerException;
        }
    }

    private static Tuple<SaveOutput, Action<SaveResult>> Write(Task<SaveResultWithMessage> task)
    {
        var output = (SaveOutput)AccessTools.Method(typeof(SaveOutput), "CreateContinuing").Invoke(null, new object[] { task })!;
        return Tuple.Create<SaveOutput, Action<SaveResult>>(output, _ => { });
    }
}
