using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TAOM.Client.Features.MapTour;

/// <summary>
/// Reads the processor time of every thread of this process from Windows. <c>ProcessThread.TotalProcessorTime</c> throws for a thread that
/// ends between the list and the read; these calls only say no, and that thread is left out.
/// </summary>
internal static class ThreadClock
{
    private const uint QueryLimitedInformation = 0x0800;
    private const double TicksPerMillisecond = 10_000.0;

    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll")] private static extern IntPtr OpenThread(uint access, bool inherit, uint threadId);
    [DllImport("kernel32.dll")] private static extern bool GetThreadTimes(IntPtr thread, out long created, out long ended, out long kernel, out long user);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

    /// <summary>The calling thread is the main thread of the answer, and its time is read last, so the reading itself stays out of the window that starts with it.</summary>
    internal static MapTourThreadTimes Read()
    {
        var main = (int)GetCurrentThreadId();
        var times = new Dictionary<int, double>();
        using var process = Process.GetCurrentProcess();
        foreach (ProcessThread thread in process.Threads)
            Add(times, thread.Id);

        Add(times, main);
        return new MapTourThreadTimes(main, times, process.TotalProcessorTime.TotalMilliseconds);
    }

    private static void Add(Dictionary<int, double> times, int threadId)
    {
        var handle = OpenThread(QueryLimitedInformation, false, (uint)threadId);
        if (handle == IntPtr.Zero)
            return;

        if (GetThreadTimes(handle, out _, out _, out var kernel, out var user))
            times[threadId] = (kernel + user) / TicksPerMillisecond;
        CloseHandle(handle);
    }
}
