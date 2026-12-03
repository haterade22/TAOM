namespace TAOM.Adapters;

/// <summary>
/// The breaker marker of the native agent capacity patch (ADR-007): a small file written before the thread barrier opens
/// and removed after it. If the process freezes or dies inside the barrier, the marker survives, so the next launch skips
/// the patch once instead of repeating a hang the player could never get past.
/// </summary>
public interface IAgentCapacityMarkerAdapter
{
    /// <summary>The marker's text, or null when there is none. A marker that exists but cannot be read counts as present.</summary>
    string? Read();

    /// <summary>Writes the marker through to disk. False on any failure (the caller then refuses to open the barrier).</summary>
    bool Write(string text);

    /// <summary>Removes the marker; never throws.</summary>
    void Clear();
}
