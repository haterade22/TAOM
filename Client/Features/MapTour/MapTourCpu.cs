using System.Collections.Generic;
using System.Linq;

namespace TAOM.Client.Features.MapTour;

/// <summary>The processor time each thread of the process has used so far, by Windows thread id.</summary>
internal sealed class MapTourThreadTimes
{
    public MapTourThreadTimes(int mainThreadId, IReadOnlyDictionary<int, double> milliseconds, double processMilliseconds) =>
        (MainThreadId, Milliseconds, ProcessMilliseconds) = (mainThreadId, milliseconds, processMilliseconds);

    public int MainThreadId { get; }

    public IReadOnlyDictionary<int, double> Milliseconds { get; }

    public double ProcessMilliseconds { get; }
}

/// <summary>The processor time of one window in milliseconds for each frame: the main thread, the two busiest others and the process.</summary>
internal sealed class MapTourCpu
{
    private readonly IReadOnlyDictionary<int, double> _perFrame;

    private MapTourCpu(IReadOnlyDictionary<int, double> perFrame, int mainThreadId, double process)
    {
        _perFrame = perFrame;
        Process = process;
        Main = OfThread(mainThreadId);
        var others = perFrame.Where(t => t.Key != mainThreadId).OrderByDescending(t => t.Value).Take(2).ToArray();
        (SecondThreadId, Second) = others.Length > 0 ? (others[0].Key, others[0].Value) : (0, 0.0);
        (ThirdThreadId, Third) = others.Length > 1 ? (others[1].Key, others[1].Value) : (0, 0.0);
    }

    public double Main { get; }

    public int SecondThreadId { get; }

    public double Second { get; }

    public int ThirdThreadId { get; }

    public double Third { get; }

    public double Process { get; }

    /// <summary>One thread's time, 0 when it did not live in the window. Two windows are compared by the id, because ranks can change.</summary>
    internal double OfThread(int threadId) => _perFrame.TryGetValue(threadId, out var ms) ? ms : 0.0;

    /// <summary>A thread that started inside the window counts from 0, also when it took the id of one that ended. A thread that ended is ignored.</summary>
    internal static MapTourCpu Between(MapTourThreadTimes start, MapTourThreadTimes end, int frames)
    {
        var perFrame = end.Milliseconds.ToDictionary(
            t => t.Key,
            t => (start.Milliseconds.TryGetValue(t.Key, out var before) && before <= t.Value ? t.Value - before : t.Value) / frames);
        return new MapTourCpu(perFrame, end.MainThreadId, (end.ProcessMilliseconds - start.ProcessMilliseconds) / frames);
    }
}
