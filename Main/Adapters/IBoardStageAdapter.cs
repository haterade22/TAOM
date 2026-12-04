using TAOM.Features.BoardIsSet.Domain;

namespace TAOM.Adapters;

/// <summary>
/// The soldiers on the field, as the playback directs them: an order for a squad, and a question whether it is done. The engine half is <c>BoardStageAdapter</c>. No call here
/// can change the match; a soldier the engine lost is one that does not act.
/// </summary>
internal interface IBoardStageAdapter
{
    /// <summary>The soldiers of a squad leave and those of another take their places.</summary>
    void Exchange(Piece piece);

    /// <summary>Sends the squad to its places in a hex. <paramref name="halt"/> is false for a hex it only passes.</summary>
    void Walk(int pieceId, Hex to, int facing, bool halt);

    bool HasArrived(int pieceId, bool halt);

    /// <summary>Puts every soldier of the squad on his place at once, for one that did not get there.</summary>
    void Place(int pieceId, Hex at, int facing);

    void Face(int pieceId, int facing);

    /// <summary>The two front ranks step together for a fight hand to hand.</summary>
    void Close(int attackerId, int targetId);

    /// <summary>Acts out one strike: every die is one soldier's swing or shot, and what it came to is what its victim does.</summary>
    void Strike(StrikeRolled strike);

    /// <summary>The squad goes back to its places in its hex.</summary>
    void Reform(int pieceId);

    /// <summary>Soldiers fall until this many of the squad stand; for a wound that no enemy dealt.</summary>
    void FallTo(int pieceId, int figures);

    void Brace(int pieceId);

    void Stagger(int pieceId);

    /// <summary>The squad runs from the field.</summary>
    void Flee(int pieceId);

    void Cheer(BoardSide side);

    /// <summary>How many soldiers a die felled or the rules took.</summary>
    int Felled { get; }

    /// <summary>How many shots the stage acted out.</summary>
    int ShotsShown { get; }

    /// <summary>The squad runs from the field and its last soldiers are still in sight.</summary>
    bool IsLeaving(int pieceId);

    /// <summary>The soldiers the engine has on their feet; the run report compares it with the rules.</summary>
    int StandingOf(int pieceId);
}
