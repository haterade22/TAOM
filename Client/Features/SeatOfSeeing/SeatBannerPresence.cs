namespace TAOM.Client.Features.SeatOfSeeing;

/// <summary>
/// Whether the Seat's company standards are on the screen (docs/features/seat-of-seeing.md, "Company standards"). The marker patch reads it to
/// turn vanilla's round markers off while the standards stand in for them. <c>SeatBannerMarkers</c> raises it while it shows them and clears it
/// when the Seat closes, the prefab fails or the mission ends.
/// </summary>
internal static class SeatBannerPresence
{
    private static volatile bool _stand;

    internal static bool Stand => _stand;

    internal static void Set(bool stand) => _stand = stand;
}
