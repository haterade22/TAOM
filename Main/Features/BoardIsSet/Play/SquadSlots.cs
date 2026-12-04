using System;
using System.Collections.Generic;
using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Features.BoardIsSet.Play;

/// <summary>Where the soldiers of a squad stand in their hex: metres forward and to the right of its middle. The front rank comes first, because the last in the list falls first.</summary>
internal static class SquadSlots
{
    private static readonly (float Forward, float Right)[] Foot = { (0.75f, 0f), (0.75f, -1.15f), (0.75f, 1.15f), (-0.75f, -0.6f), (-0.75f, 0.6f) };
    private static readonly (float Forward, float Right)[] Mounted = { (1.0f, -0.85f), (1.0f, 0.85f), (-1.3f, -0.85f), (-1.3f, 0.85f) };
    private static readonly (float Forward, float Right)[] Alone = { (0f, 0f) };

    public static (float Forward, float Right) Of(PieceStats stats, int figure)
    {
        var slots = SlotsOf(stats);
        return figure >= 0 && figure < slots.Count ? slots[figure] : (0f, 0f);
    }

    private static IReadOnlyList<(float Forward, float Right)> SlotsOf(PieceStats stats) =>
        stats.Figures <= 1 ? Alone : stats.Figures > (stats.Mounted ? Mounted : Foot).Length ? Crowd(stats.Figures) : stats.Mounted ? Mounted : Foot;

    private static IReadOnlyList<(float Forward, float Right)> Crowd(int figures)
    {
        const int Files = 3;
        var slots = new List<(float, float)>(figures);
        var ranks = (figures + Files - 1) / Files;
        for (var i = 0; i < figures; i++)
            slots.Add((1.1f - 2.2f * (i / Files) / Math.Max(1, ranks - 1), (i % Files - 1) * 1.1f));
        return slots;
    }
}
