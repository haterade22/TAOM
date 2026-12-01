namespace TAOM.Features.SeatOfSeeing.Domain;

/// <summary>
/// The frame times of one stretch of a trial step: the count, the sum, the slowest, and how many frames fell in each whole millisecond, so that a share mark (the time 95 percent of
/// the frames stayed under) needs no list of every frame. One add is a few integer writes; the table is the only allocation, made once.
/// </summary>
internal sealed class FrameTally
{
    /// <summary>A frame longer than this is under thirty frames a second.</summary>
    internal const float SlowFrameSeconds = 1f / 30f;

    private const int TableMs = 250;

    private readonly int[] _byMs = new int[TableMs + 1];
    private double _seconds;
    private float _slowest;
    private double _slowestAt;

    internal int Frames { get; private set; }

    /// <summary>The frames longer than <see cref="SlowFrameSeconds"/>.</summary>
    internal int SlowFrames { get; private set; }

    internal float SlowestMs => _slowest * 1000f;

    /// <summary>The seconds of this tally that had passed when the slowest frame began (the first one, of two as long); not a number with no frames.</summary>
    internal float SlowestAtSeconds => Frames > 0 ? (float)_slowestAt : float.NaN;

    internal float MeanMs => Frames > 0 ? (float)(_seconds * 1000.0 / Frames) : float.NaN;

    internal float FramesPerSecond => _seconds > 0.0 ? (float)(Frames / _seconds) : float.NaN;

    /// <summary>Counts one frame of <paramref name="seconds"/> real seconds. A length that is no positive finite number is not a frame.</summary>
    internal void Add(float seconds)
    {
        if (!(seconds > 0f) || float.IsInfinity(seconds))
            return;

        Frames++;
        if (seconds > _slowest)
        {
            _slowest = seconds;
            _slowestAt = _seconds;
        }

        _seconds += seconds;
        if (seconds > SlowFrameSeconds)
            SlowFrames++;
        var ms = seconds * 1000f;
        _byMs[ms < TableMs ? (int)ms : TableMs]++;
    }

    /// <summary>
    /// The time that <paramref name="share"/> of the frames stayed under, as the upper edge of the whole millisecond that holds the frame at that share; the slowest frame when
    /// that frame is beyond the table. Not a number with no frames, or for a share that is not above 0 and at most 1.
    /// </summary>
    internal float ShareMarkMs(float share)
    {
        if (Frames == 0 || !(share > 0f && share <= 1f))
            return float.NaN;

        var wanted = (long)System.Math.Ceiling(share * (double)Frames);
        long seen = 0;
        for (var ms = 0; ms < TableMs; ms++)
        {
            seen += _byMs[ms];
            if (seen >= wanted)
                return ms + 1;
        }

        return SlowestMs;
    }
}
