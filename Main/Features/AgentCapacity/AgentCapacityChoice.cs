namespace TAOM.Features.AgentCapacity;

/// <summary>The setting's dropdown index to the engine capacity N. Pure.</summary>
internal static class AgentCapacityChoice
{
    /// <summary>The engine's own capacity: nothing is written for it.</summary>
    internal const int Vanilla = 2040;

    /// <summary>
    /// Off (2,040), 4,080, 6,120, 8,160, 12,240, 16,320 or 20,400. Every raised value is a multiple of 120 (34, 51, 68,
    /// 102, 136 and 170 times). New choices go after the last one, so a saved index keeps its capacity. Any other index is Off.
    /// </summary>
    internal static int CapacityFor(int selectedIndex)
    {
        switch (selectedIndex)
        {
            case 1: return 4080;
            case 2: return 6120;
            case 3: return 8160;
            case 4: return 12240;
            case 5: return 16320;
            case 6: return 20400;
            default: return Vanilla;
        }
    }
}
