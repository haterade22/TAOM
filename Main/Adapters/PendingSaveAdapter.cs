using System;
using System.Reflection;
using System.Threading.Tasks;
using HarmonyLib;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.SaveSystem.Save;

namespace TAOM.Adapters;

/// <summary>
/// Engine side of Patch186 (#1695). The members are private, so they are reached by name (gated by
/// ReflectionSiteBindingTests); a missing or changed one reads as <see cref="PendingSaveState.Unknown"/> and no save is touched.
/// </summary>
internal sealed class PendingSaveAdapter : IPendingSaveAdapter
{
    private static readonly FieldInfo? SaveStep = AccessTools.Field(typeof(SaveHandler), "_saveStep");
    private static readonly MethodInfo? OnSaveCompleted = AccessTools.Method(typeof(SaveHandler), "OnSaveCompleted", new[] { typeof((SaveResult, string)) });
    private static readonly FieldInfo? ActiveWrite = AccessTools.Field(typeof(Game), "_currentActiveSaveData");
    private static readonly FieldInfo? WriteTask = AccessTools.Field(typeof(SaveOutput), "_continuingTask");

    private readonly SaveHandler _handler;

    public PendingSaveAdapter(SaveHandler handler) => _handler = handler;

    public PendingSaveState ReadState()
    {
        if (SaveStep == null || OnSaveCompleted == null || ActiveWrite == null || WriteTask == null)
            return PendingSaveState.Unknown;
        if (!_handler.IsSaving || SaveStep.GetValue(_handler)?.ToString() != "AwaitingCompletion")
            return PendingSaveState.NotAwaiting;
        return ReadWrite(ReadActiveWrite());
    }

    public Exception? ReadWriteFault() =>
        ReadActiveWrite() is Tuple<SaveOutput, Action<SaveResult>> write ? TaskOf(write)?.Exception : null;

    internal static PendingSaveState ReadWrite(object? active)
    {
        if (active == null)
            return PendingSaveState.NoWrite;
        if (active is not Tuple<SaveOutput, Action<SaveResult>> write)
            return PendingSaveState.Unknown;

        var task = TaskOf(write);
        return task != null && (task.IsFaulted || task.IsCanceled) ? PendingSaveState.WriteFaulted : PendingSaveState.Writing;
    }

    public void EndAsFailed()
    {
        var game = Game.Current;
        if (game != null)
            ActiveWrite!.SetValue(game, null);
        OnSaveCompleted!.Invoke(_handler, new object[] { (SaveResult.GeneralFailure, string.Empty) });
    }

    private static object? ReadActiveWrite()
    {
        var game = Game.Current;
        return game == null ? null : ActiveWrite?.GetValue(game);
    }

    private static Task? TaskOf(Tuple<SaveOutput, Action<SaveResult>> write) =>
        write.Item1 == null ? null : WriteTask?.GetValue(write.Item1) as Task;
}
