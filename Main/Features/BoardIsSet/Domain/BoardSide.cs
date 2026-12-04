namespace TAOM.Features.BoardIsSet.Domain;

internal enum BoardSide
{
    West = 0,
    East = 1,
}

internal static class BoardSides
{
    public static BoardSide Other(this BoardSide side) => side == BoardSide.West ? BoardSide.East : BoardSide.West;
}
