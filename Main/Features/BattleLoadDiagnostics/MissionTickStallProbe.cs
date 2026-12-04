using System;
using System.Threading;

namespace TAOM.Features.BattleLoadDiagnostics;

/// <summary>
/// Marks one engine tick as in flight: the thread running it and when it started. Patch91 brackets
/// <c>Mission.TickAgentsAndTeamsImp</c> (the asynchronous agent tick) and
/// <c>MissionState.TickMissionAux</c> (the main thread's whole mission frame: the native
/// <c>Mission.Tick</c>, whose callbacks include <c>OnPreTick</c> and every native-raised agent callback,
/// then the managed <c>Mission.OnTick</c>) with <see cref="Enter"/> and <see cref="Exit"/>, and
/// <see cref="MissionTickStallWatchdog"/> reads them from a timer thread. The next frame's
/// <c>Mission.OnPreTick</c> spins in <c>WaitTickCompletion</c> until the agent tick finishes, so an
/// agent tick that never exits is a frozen game with nothing in the log (#634). Pure: no engine types.
/// </summary>
public sealed class MissionTickStallProbe
{
    /// <summary><c>Mission.TickAgentsAndTeamsImp</c>, on the asynchronous agent thread in single-player.</summary>
    public static readonly MissionTickStallProbe AsyncAgentTick = new("async agent tick");

    /// <summary><c>MissionState.TickMissionAux</c> while the mission is <c>Continuing</c>, on the main thread.</summary>
    public static readonly MissionTickStallProbe MissionFrame = new("mission frame");

    private Thread? _thread;
    private long _sinceUtcTicks;
    private long _lastEndedUtcTicks;
    private Func<bool>? _isContinuing;

    public MissionTickStallProbe(string name) => Name = name;

    public string Name { get; }

    public void Enter() => EnterAt(DateTime.UtcNow.Ticks);

    // The thread goes in before the timestamp, so a reader that sees the timestamp sees its thread.
    internal void EnterAt(long utcTicks)
    {
        Volatile.Write(ref _thread, Thread.CurrentThread);
        Volatile.Write(ref _sinceUtcTicks, utcTicks);
        Volatile.Write(ref _lastEndedUtcTicks, 0L);
    }

    public void Exit() => Volatile.Write(ref _sinceUtcTicks, 0L);

    /// <summary>Marks a frame that ended normally while the mission is still continuing, arming the between-frames watch.</summary>
    public void ExitNormally() => ExitNormallyAt(DateTime.UtcNow.Ticks);

    internal void ExitNormallyAt(long utcTicks)
    {
        Volatile.Write(ref _thread, Thread.CurrentThread);
        Volatile.Write(ref _lastEndedUtcTicks, utcTicks);
        Volatile.Write(ref _sinceUtcTicks, 0L);
    }

    /// <summary>Clears the between-frames watch when a mission ends, finalizes or exits abnormally.</summary>
    public void Disarm() => Volatile.Write(ref _lastEndedUtcTicks, 0L);

    public void SetContinuingCheck(Func<bool>? isContinuing) => Volatile.Write(ref _isContinuing, isContinuing);

    /// <summary>Starts a mission frame when <paramref name="continuing"/> is true, wiring <paramref name="isContinuing"/>; otherwise disarms the between-frames watch.</summary>
    public void BeginFrame(bool continuing, Func<bool>? isContinuing = null) =>
        BeginFrameAt(continuing, DateTime.UtcNow.Ticks, isContinuing);

    internal void BeginFrameAt(bool continuing, long utcTicks, Func<bool>? isContinuing = null)
    {
        if (continuing)
        {
            if (isContinuing != null)
                SetContinuingCheck(isContinuing);
            EnterAt(utcTicks);
        }
        else
        {
            Disarm();
        }
    }

    /// <summary>Finishes a mission frame: arms the between-frames watch only when the frame started and ended continuing with no exception.</summary>
    public void EndFrame(bool startedContinuing, bool threw, bool stillContinuing) =>
        EndFrameAt(startedContinuing, threw, stillContinuing, DateTime.UtcNow.Ticks);

    internal void EndFrameAt(bool startedContinuing, bool threw, bool stillContinuing, long utcTicks)
    {
        if (startedContinuing && !threw && stillContinuing)
            ExitNormallyAt(utcTicks);
        else
        {
            Exit();
            Disarm();
        }
    }

    /// <summary>True while a tick is in flight, with when it started and the thread running it.</summary>
    public bool TryRead(out long sinceUtcTicks, out Thread? thread)
    {
        sinceUtcTicks = Volatile.Read(ref _sinceUtcTicks);
        thread = Volatile.Read(ref _thread);
        return sinceUtcTicks != 0L;
    }

    /// <summary>True when no tick is in flight, the last frame ended normally, and the mission is still continuing; <paramref name="checkFalse"/> is true when the live check reported false or threw.</summary>
    internal bool TryReadIdle(out long endedUtcTicks, out Thread? thread, out bool checkFalse)
    {
        checkFalse = false;
        if (Volatile.Read(ref _sinceUtcTicks) != 0L)
        {
            endedUtcTicks = 0L;
            thread = null;
            return false;
        }
        endedUtcTicks = Volatile.Read(ref _lastEndedUtcTicks);
        if (endedUtcTicks == 0L)
        {
            thread = null;
            return false;
        }
        var check = Volatile.Read(ref _isContinuing);
        if (check != null)
        {
            try
            {
                if (!check())
                {
                    checkFalse = true;
                    endedUtcTicks = 0L;
                    thread = null;
                    return false;
                }
            }
            catch
            {
                checkFalse = true;
                endedUtcTicks = 0L;
                thread = null;
                return false;
            }
        }
        thread = Volatile.Read(ref _thread);
        return true;
    }
}
