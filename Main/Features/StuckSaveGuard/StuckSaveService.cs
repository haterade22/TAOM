using System;
using TAOM.Adapters;
using TAOM.Core.Logging;

namespace TAOM.Features.StuckSaveGuard;

/// <summary>
/// Ends a save that can no longer finish (#1695, docs/features/stuck-save-guard.md). The campaign map accepts no click
/// and runs no time while a save is pending, so such a save locks the map for the session.
/// </summary>
public sealed class StuckSaveService
{
    internal const string CheckId = "taom.stuck-save.ended";

    private const string NoExceptionSeen =
        "no exception reached the save step; look for \"Unable to create save game data\" in the engine's rgl_log";

    private const string WriteCancelled = "the file write was cancelled";

    private readonly IOutcomeLog _outcomes;
    private readonly IModLogger _logger;

    public StuckSaveService(IOutcomeLog outcomes, IModLogger logger)
    {
        _outcomes = outcomes;
        _logger = logger;
    }

    /// <summary>True when the save was ended.</summary>
    public bool EndIfStuck(IPendingSaveAdapter save, Exception? exception)
    {
        var state = save.ReadState();
        if (state != PendingSaveState.NoWrite && state != PendingSaveState.WriteFaulted)
            return false;

        var cause = (exception ?? save.ReadWriteFault())?.ToString()
            ?? (state == PendingSaveState.WriteFaulted ? WriteCancelled : NoExceptionSeen);
        _logger.LogError($"[StuckSave] a save cannot finish ({state}); ending it as failed so the map works again. Cause: {cause}");
        save.EndAsFailed();
        _outcomes.Pass(CheckId, state.ToString(), $"state={state}");
        return true;
    }
}
