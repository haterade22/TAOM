namespace TAOM.Core.Diagnostics;

/// <summary>
/// Reads the present fill of watched native per-frame allocator tables and guard refusals on demand for stall
/// diagnostics, keeping the stall watchdog and skeleton buffer feature decoupled (#1728).
/// </summary>
public interface IFrameTableSnapshotProvider
{
    /// <summary>One summary line of watched tables' present fill and guard refusals, or null when unavailable.</summary>
    string? ReadPresentFillSummary();
}
