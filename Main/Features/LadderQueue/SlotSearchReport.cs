using System.Globalization;
using TAOM.Core.Logging;

namespace TAOM.Features.LadderQueue;

/// <summary>
/// Writes a line when a slot search would have been slow in the engine alone, so a player's log shows how deep the queues
/// get (#1693). Searches run many times a second on worker threads, so a second line needs a search ten times worse.
/// </summary>
public sealed class SlotSearchReport
{
    /// <summary>About 20 ms of scoring in the engine (docs/features/ladder-queue.md, "Measurements").</summary>
    public const double FirstReportCalls = 250_000d;

    private readonly IModLogger _logger;
    private readonly object _lock = new();
    private double _next = FirstReportCalls;

    public SlotSearchReport(IModLogger logger) => _logger = logger;

    public void Note(double engineCalls, int slotsScored)
    {
        if (!(engineCalls >= FirstReportCalls) || double.IsInfinity(engineCalls))
            return;

        lock (_lock)
        {
            if (!(engineCalls >= _next))
                return;
            _next = engineCalls * 10d;
        }

        _logger.LogInfo("[LadderQueue] slow slot search avoided: engine_calls="
            + engineCalls.ToString("F0", CultureInfo.InvariantCulture) + " slots_scored=" + slotsScored);
    }
}
