namespace TAOM.Adapters;

public enum NativeBarrierResult
{
    /// <summary>A window that reached the write: all verified.</summary>
    Written,
    RolledBack,
    RolledForward,
    Poisoned,

    /// <summary>A window that stopped before the first write.</summary>
    Busy,
    ThreadError,
    TooManyThreads,
    TimedOut,
    PreflightChanged,
    NotPrepared,

    /// <summary>Another thread's allocation ended the no-garbage-collection region before the window opened.</summary>
    GcRegionEnded,

    /// <summary>A managed or native debugger was attached when the window opened; nothing was suspended or written.</summary>
    DebuggerAttached,
}

/// <summary>
/// What one window of the thread barrier found. Integers only: it is filled while other threads are held, where nothing
/// may allocate or log, and read after they run again.
/// </summary>
public readonly struct NativeBarrierOutcome
{
    public NativeBarrierOutcome(NativeBarrierResult result, int threadsHeld = 0, int passes = 0, int busyThreadId = 0,
        int busyRva = 0, bool busyOnStack = false, int firstFailedRva = -1, int regionsWritten = 0, long elapsedTicks = 0)
    {
        Result = result;
        ThreadsHeld = threadsHeld;
        Passes = passes;
        BusyThreadId = busyThreadId;
        BusyRva = busyRva;
        BusyOnStack = busyOnStack;
        FirstFailedRva = firstFailedRva;
        RegionsWritten = regionsWritten;
        ElapsedTicks = elapsedTicks;
    }

    public NativeBarrierResult Result { get; }

    /// <summary>Threads other than the caller that were suspended, at the most any pass held.</summary>
    public int ThreadsHeld { get; }

    public int Passes { get; }

    /// <summary>For <see cref="NativeBarrierResult.Busy"/>: the thread, the RVA it was at or returns into, and whether that came from its stack rather than its instruction pointer.</summary>
    public int BusyThreadId { get; }

    public int BusyRva { get; }
    public bool BusyOnStack { get; }

    /// <summary>The RVA of the first region whose preflight, write or verification failed; -1 when none did.</summary>
    public int FirstFailedRva { get; }

    public int RegionsWritten { get; }

    /// <summary>Stopwatch ticks of the whole window, from before the first suspend to after the last resume.</summary>
    public long ElapsedTicks { get; }
}
