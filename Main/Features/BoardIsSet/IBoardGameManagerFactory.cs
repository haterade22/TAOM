namespace TAOM.Features.BoardIsSet;

/// <summary>Starts the game that loads a match. Its game manager lives in the client (ADR-013), so core has a factory that starts none.</summary>
internal interface IBoardGameManagerFactory
{
    /// <summary>False when this process cannot load a match.</summary>
    bool Start(BoardMatchSetup setup);
}

internal sealed class NullBoardGameManagerFactory : IBoardGameManagerFactory
{
    public bool Start(BoardMatchSetup setup) => false;
}
