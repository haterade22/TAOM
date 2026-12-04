// Adapted from yotthani's VanillaTuning (MIT, (c) 2026 yotthani), frame-buffer-guard and frame-buffer-watch.
namespace TAOM.Features.SkeletonBuffer;

/// <summary>Layout of one double-buffered native frame-allocator table.</summary>
internal sealed class FrameTableSpec
{
    internal FrameTableSpec(string name, long offset, long stride, int capacity)
    {
        Name = name;
        Offset = offset;
        Stride = stride;
        Capacity = capacity;
    }

    internal string Name { get; }
    internal long Offset { get; }
    internal long Stride { get; }
    internal int Capacity { get; }
}

/// <summary>
/// One mission's reading of the per-frame skeleton buffer: the peak fill, what the battle looked like at the peak, and the
/// one-time warning level. Pure; the service feeds it readings.
/// </summary>
internal sealed class SkeletonBufferWatchState
{
    /// <summary>Entries in one buffer: 32 blocks of 2,048 four-byte entries.</summary>
    internal const int Capacity = 65536;

    /// <summary>Entries in one buffer of the second pool: 32 blocks of 8,192 entries, with no bound against 32 (v1.5.4).</summary>
    internal const int Pool2Capacity = 262144;

    /// <summary>What one skeleton reserves (measured by yotthani on v1.5.4).</summary>
    internal const int EntriesPerSkeleton = 28;

    /// <summary>The five additional frame-allocator tables verified on v1.5.7 (#1728).</summary>
    internal static readonly FrameTableSpec[] ExtraTables =
    {
        new("mesh records A", 0x23C8, 0x248, 262144),
        new("mesh records B", 0x2860, 0x248, 262144),
        new("skinning jobs", 0xD6B8, 0x908, 131072),
        new("render items", 0x46A0, 0x4808, 1048576),
        new("flagged lists", 0xB8, 0x488, 262144),
    };

    private bool _warned;
    private int _pool1Threshold;
    private int _pool2Threshold;
    private bool _pool1RefusalLogged;
    private bool _pool2RefusalLogged;
    private readonly bool[] _extraHasSamples = new bool[ExtraTables.Length];
    private readonly int[] _extraPeaks = new int[ExtraTables.Length];
    private readonly int[] _extraThresholds = new int[ExtraTables.Length];

    internal bool HasSamples { get; private set; }

    internal int PeakFill { get; private set; }

    internal int PeakAgents { get; private set; }

    internal double PeakSeconds { get; private set; }

    internal double PeakPercent => PeakFill * 100.0 / Capacity;

    /// <summary>True when pool 1's peak reached 90 percent of its capacity (the level the on-screen warning and the mission-end WARNING key on).</summary>
    internal bool Pool1OverNinety => (long)PeakFill * 10 >= (long)Capacity * 9;

    internal bool Pool2HasSamples { get; private set; }

    /// <summary>The second pool's peak fill (the larger of its two buffers); its own peak, kept apart from <see cref="PeakFill"/>.</summary>
    internal int Pool2PeakFill { get; private set; }

    internal double Pool2PeakPercent => Pool2PeakFill * 100.0 / Pool2Capacity;

    /// <summary>True when the second pool's peak reached 90 percent of its capacity (a log note; a WARNING-level mission-end line only while pool 2 is unguarded; no on-screen warning).</summary>
    internal bool Pool2OverNinety => (long)Pool2PeakFill * 10 >= (long)Pool2Capacity * 9;

    internal int PeakSkeletons => PeakFill / EntriesPerSkeleton;

    internal bool AnyExtraHasSamples
    {
        get
        {
            for (var i = 0; i < _extraHasSamples.Length; i++)
                if (_extraHasSamples[i]) return true;
            return false;
        }
    }

    internal bool AnyExtraOverNinety
    {
        get
        {
            for (var i = 0; i < _extraHasSamples.Length; i++)
                if (_extraHasSamples[i] && (long)_extraPeaks[i] * 10 >= (long)ExtraTables[i].Capacity * 9) return true;
            return false;
        }
    }

    internal bool ExtraHasSamples(int index) => _extraHasSamples[index];

    internal int ExtraPeakFill(int index) => _extraPeaks[index];

    internal double ExtraPeakPercent(int index) => _extraPeaks[index] * 100.0 / ExtraTables[index].Capacity;

    internal bool IsNewPeak(int fill) => !HasSamples || fill > PeakFill;

    internal void RecordPeak(int fill, double seconds, int agents)
    {
        HasSamples = true;
        PeakFill = fill;
        PeakSeconds = seconds;
        PeakAgents = agents;
    }

    /// <summary>Records the second pool's <paramref name="fill"/>; only its peak is kept.</summary>
    internal void ObservePool2(int fill)
    {
        if (Pool2HasSamples && fill <= Pool2PeakFill) return;
        Pool2HasSamples = true;
        Pool2PeakFill = fill;
    }

    internal int ObservePool1Threshold(int fill) => HighestNewThreshold(fill, Capacity, ref _pool1Threshold);

    internal int ObservePool2Threshold(int fill) => HighestNewThreshold(fill, Pool2Capacity, ref _pool2Threshold);

    /// <summary>Records one reading of <see cref="ExtraTables"/>[<paramref name="index"/>] and returns any newly crossed 75/90/100 % threshold.</summary>
    internal int ObserveExtra(int index, int fill)
    {
        if (!_extraHasSamples[index] || fill > _extraPeaks[index])
        {
            _extraHasSamples[index] = true;
            _extraPeaks[index] = fill;
        }
        return HighestNewThreshold(fill, ExtraTables[index].Capacity, ref _extraThresholds[index]);
    }

    internal bool HasLoggedFirstRefusal(int pool) => pool == 1 ? _pool1RefusalLogged : _pool2RefusalLogged;

    internal bool TakeFirstRefusal(int pool)
    {
        if (pool == 1)
        {
            if (_pool1RefusalLogged) return false;
            _pool1RefusalLogged = true;
            return true;
        }
        if (_pool2RefusalLogged) return false;
        _pool2RefusalLogged = true;
        return true;
    }

    private static int HighestNewThreshold(int fill, int capacity, ref int highestLogged)
    {
        var reached = 0;
        if (fill >= capacity)
            reached = 100;
        else if ((long)fill * 100 >= (long)capacity * 90)
            reached = 90;
        else if ((long)fill * 100 >= (long)capacity * 75)
            reached = 75;

        if (reached <= highestLogged)
            return 0;
        highestLogged = reached;
        return reached;
    }

    /// <summary>
    /// True once per mission, when the peak reaches 90 percent of the buffer and nothing guards it. A guarded call does not
    /// spend the warning.
    /// </summary>
    internal bool TakeWarning(bool guarded)
    {
        if (guarded || _warned || !Pool1OverNinety) return false;
        _warned = true;
        return true;
    }
}
