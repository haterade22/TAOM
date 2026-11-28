namespace TAOM.Features.AgentCapacity;

/// <summary>The setting's dropdown index to the engine capacity N. Pure.</summary>
internal static class AgentCapacityChoice
{
    /// <summary>The engine's own capacity: nothing is written for it.</summary>
    internal const int Vanilla = 2040;

    /// <summary>Off (2,040), 4,080, 6,120 or 8,160. Every raised value is a multiple of 120 (34, 51 and 68 times). Any other index is Off.</summary>
    internal static int CapacityFor(int selectedIndex)
    {
        switch (selectedIndex)
        {
            case 1: return 4080;
            case 2: return 6120;
            case 3: return 8160;
            default: return Vanilla;
        }
    }
}
