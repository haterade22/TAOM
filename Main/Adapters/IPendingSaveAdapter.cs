using System;

namespace TAOM.Adapters;

/// <summary>What the save at the head of the engine's queue is waiting for.</summary>
public enum PendingSaveState
{
    /// <summary>No save, or a step the engine's next tick still advances.</summary>
    NotAwaiting,

    /// <summary>The file write runs, or it finished and <c>Game.OnTick</c> collects it.</summary>
    Writing,

    /// <summary>The engine waits for a write that never started.</summary>
    NoWrite,

    /// <summary>The write task faulted or was cancelled: reading its result throws on every frame.</summary>
    WriteFaulted,

    /// <summary>An engine member is missing or changed its type, so nothing is known.</summary>
    Unknown,
}

/// <summary>The engine's current save request, as <c>StuckSaveService</c> needs it.</summary>
public interface IPendingSaveAdapter
{
    PendingSaveState ReadState();

    /// <summary>The exception of a faulted write, else null. Read it before <see cref="EndAsFailed"/>.</summary>
    Exception? ReadWriteFault();

    /// <summary>Ends the request through the engine's own completion, with a failed result.</summary>
    void EndAsFailed();
}
