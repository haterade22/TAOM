namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>The ground of a hex. What a kind does is not the same for two squads: <see cref="PieceStats.On"/>.</summary>
internal enum HexKind
{
    Open,
    Wood,
    Stony,
    Grass,
    Marsh,
    Barren,

    /// <summary>Rocks: stop movement and the line of sight.</summary>
    Blocked,
}
