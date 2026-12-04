namespace TAOM.Features.BoardIsSet.Domain;

internal enum BoardCommandKind
{
    Move,
    Attack,
    Guard,

    /// <summary>Ends the side's turn; it names a side and no squad.</summary>
    EndTurn,
}

/// <summary>One order. A match is its seed, its setup and its list of these, which is what co-op will send.</summary>
internal readonly struct BoardCommand
{
    private BoardCommand(BoardCommandKind kind, BoardSide side, int pieceId, Hex hex, int targetId, int facing = -1, bool call = false)
    {
        Kind = kind;
        Side = side;
        PieceId = pieceId;
        Hex = hex;
        TargetId = targetId;
        Facing = facing;
        Call = call;
    }

    public BoardCommandKind Kind { get; }

    /// <summary>The side that gives the order.</summary>
    public BoardSide Side { get; }

    public int PieceId { get; }

    public Hex Hex { get; }

    public int TargetId { get; }

    public int Facing { get; }

    public bool Call { get; }

    public static BoardCommand Move(BoardSide side, int pieceId, Hex to) => new(BoardCommandKind.Move, side, pieceId, to, -1);

    public static BoardCommand Attack(BoardSide side, int pieceId, int targetId, bool call = false) => new(BoardCommandKind.Attack, side, pieceId, default, targetId, -1, call);

    public static BoardCommand Guard(BoardSide side, int pieceId, int facing = -1, bool call = false) => new(BoardCommandKind.Guard, side, pieceId, default, -1, facing, call);

    public static BoardCommand EndTurn(BoardSide side) => new(BoardCommandKind.EndTurn, side, -1, default, -1);

    public override string ToString() => Kind switch
    {
        BoardCommandKind.Move => $"{Side} #{PieceId} move {Hex}",
        BoardCommandKind.Attack => $"{Side} #{PieceId} attack #{TargetId}{(Call ? " call" : "")}",
        BoardCommandKind.Guard => $"{Side} #{PieceId} guard{(Facing != -1 ? $" facing {Facing}" : "")}{(Call ? " call" : "")}",
        _ => $"{Side} end turn",
    };
}
