namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>Who holds a standing stone: neither side, one side, or both at once.</summary>
internal enum StoneHold
{
    Free = 0,
    West = 1,
    East = 2,
    Contested = 3,
}
