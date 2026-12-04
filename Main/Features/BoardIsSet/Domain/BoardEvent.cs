using System.Collections.Generic;

namespace TAOM.Features.BoardIsSet.Domain;

/// <summary>Something that happened. The mission plays these in order, the dice log prints them and a test reads them; none of them decides anything.</summary>
internal abstract record BoardEvent;

internal sealed record TurnBegan(int Round, BoardSide Side) : BoardEvent;

/// <summary>The path holds every hex from the start to the end, both included.</summary>
internal sealed record SquadMoved(int PieceId, IReadOnlyList<Hex> Path, int Facing) : BoardEvent;

internal sealed record SquadTurned(int PieceId, int Facing) : BoardEvent;

internal sealed record SquadGuarded(int PieceId, int Facing) : BoardEvent;

/// <summary>A squad uses the order of its role; what it does follows.</summary>
internal sealed record CallSpent(int PieceId, RoleCall Call) : BoardEvent;

/// <summary>A volley broke the squad's guard.</summary>
internal sealed record SquadPinned(int PieceId) : BoardEvent;

/// <summary>The squad was driven back a hex and looks where it looked.</summary>
internal sealed record SquadPushed(int PieceId, Hex From, Hex To, int Facing) : BoardEvent;

internal sealed record EffectGained(int PieceId, BoardEffect Effect, int Value, int Rounds) : BoardEvent;

/// <summary>An effect took hit points at the end of a round.</summary>
internal sealed record EffectHurt(int PieceId, BoardEffect Effect, int Damage, int HpAfter, int FiguresAfter) : BoardEvent;

internal sealed record NerveChanged(int PieceId, int Change, int NerveAfter) : BoardEvent;

internal sealed record SquadStaggered(int PieceId) : BoardEvent;

/// <summary>A set spear ended a mounted attack before it landed.</summary>
internal sealed record AttackReared(int PieceId) : BoardEvent;

internal sealed record ShieldsBroken(int PieceId) : BoardEvent;

/// <summary>The killer is -1 when an effect took the last hit point.</summary>
internal sealed record SquadFell(int PieceId, int KillerId) : BoardEvent;

/// <summary>The squad lost its nerve and runs from the field.</summary>
internal sealed record SquadBroke(int PieceId) : BoardEvent;

/// <summary>The stones each side held at the end of a round, and its points after them.</summary>
internal sealed record StonesScored(int WestHeld, int EastHeld, int WestPoints, int EastPoints) : BoardEvent;

internal sealed record MatchEnded(BoardResult Result) : BoardEvent;
