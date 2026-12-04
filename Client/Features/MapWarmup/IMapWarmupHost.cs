using System.Collections.Generic;

namespace TAOM.Client.Features.MapWarmup;

/// <summary>Engine seam for the map warm-up, called on the main thread (ADR-007, docs/features/map-warmup.md).</summary>
internal interface IMapWarmupHost
{
    /// <summary>A campaign exists, its map state is active and its map screen is the top screen.</summary>
    bool IsMapFrame { get; }

    bool IsLoadingWindowActive { get; }

    /// <summary>The campaign's time does not advance this frame.</summary>
    bool IsCampaignTimeStopped { get; }

    /// <summary>A clock that never goes back, in ms.</summary>
    double NowMs { get; }

    /// <summary>The lines of map_warmup.txt; empty when the file is missing.</summary>
    IReadOnlyList<string> ReadList();

    /// <summary>Compiles every overload of the entry's method. Returns how many it prepared; 0 when the name is not there.</summary>
    int Prepare(WarmupEntry entry);
}
