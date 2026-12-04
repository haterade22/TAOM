using System;
using System.Collections.Generic;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Features.BoardIsSet;

internal enum BoardPhase
{
    None,

    /// <summary>The player may still move his squads in his own rows.</summary>
    Deploying,
    Playing,
    Over,
}

/// <summary>
/// The one seam between the running match and the screen. The director fills it; the views read it and hand the player's orders in. Main thread only. Empty between matches.
/// </summary>
internal sealed class BoardSession
{
    private const int MostShown = 200;

    private readonly List<BoardEvent> _shown = new();
    private Func<BoardCommand, BoardRefusal>? _order;
    private Func<int, Hex, bool>? _redeploy;
    private Action? _begin;
    private Func<int, PieceStats, bool, bool>? _exchange;

    public BoardMatch? Match { get; private set; }

    public BoardGeometry? Geometry { get; private set; }

    public BoardMatchSetup? Setup { get; private set; }

    public BoardPhase Phase { get; internal set; }

    /// <summary>True while soldiers still act out the last orders; no order is taken then.</summary>
    public bool IsBusy { get; internal set; }

    /// <summary>What the field has shown, the newest last, at most <see cref="MostShown"/>.</summary>
    public IReadOnlyList<BoardEvent> Shown => _shown;

    /// <summary>How many events the match has shown in all; a reader that keeps the last number sees what is new.</summary>
    public int ShownCount { get; private set; }

    /// <summary>Where a squad stands on the field in world coordinates, for a label; null for one that has gone.</summary>
    public Func<int, (float X, float Y, float Z)?> WhereIs { get; private set; } = _ => null;

    /// <summary>How much longer than usual the field rests after each strike; the near camera asks for it.</summary>
    public float StrikeLinger { get; set; }

    public bool IsActive => Match != null;

    public bool IsPlayersTurn => Phase == BoardPhase.Playing && !IsBusy && Match is { IsOver: false, ActiveSide: BoardSide.West } && Setup is { WestAi: false };

    public BoardRefusal Order(in BoardCommand command) => IsPlayersTurn && _order != null ? _order(command) : BoardRefusal.NotThisSidesTurn;

    /// <summary>Moves a squad in the player's own rows before the match begins; two squads change places.</summary>
    public bool Redeploy(int pieceId, Hex to) => Phase == BoardPhase.Deploying && _redeploy != null && _redeploy(pieceId, to);

    /// <summary>Every squad the player's kingdom can field, the cheapest first.</summary>
    public IReadOnlyList<PieceStats> Roster { get; private set; } = Array.Empty<PieceStats>();

    /// <summary>The points an army may cost.</summary>
    public int Budget { get; private set; }

    /// <summary>Whether the squad could give way to this one now.</summary>
    public bool CanExchange(int pieceId, PieceStats next) => Phase == BoardPhase.Deploying && _exchange != null && _exchange(pieceId, next, false);

    /// <summary>Puts another squad in the place of one before the match begins.</summary>
    public bool Exchange(int pieceId, PieceStats next) => Phase == BoardPhase.Deploying && _exchange != null && _exchange(pieceId, next, true);

    /// <summary>The player is ready.</summary>
    public void Begin()
    {
        if (Phase == BoardPhase.Deploying)
            _begin?.Invoke();
    }

    internal void Open(BoardMatchSetup setup, BoardMatch match, BoardGeometry geometry, Func<BoardCommand, BoardRefusal> order, Func<int, Hex, bool> redeploy, Action begin,
        Func<int, (float X, float Y, float Z)?> whereIs)
    {
        Close();
        Setup = setup;
        Match = match;
        Geometry = geometry;
        _order = order;
        _redeploy = redeploy;
        _begin = begin;
        WhereIs = whereIs;
    }

    /// <summary>Opens the muster: the roster, the budget, and the call that asks (false) or does (true) an exchange.</summary>
    internal void OpenMuster(IReadOnlyList<PieceStats> roster, int budget, Func<int, PieceStats, bool, bool> exchange)
    {
        Roster = roster;
        Budget = budget;
        _exchange = exchange;
    }

    /// <summary>The index in <see cref="Shown"/> of the first event a reader at <paramref name="seen"/> has not read, or past the end; the reader is then at the newest.</summary>
    public int Unread(ref int seen)
    {
        var first = _shown.Count - Math.Min(ShownCount - seen, _shown.Count);
        seen = ShownCount;
        return first;
    }

    internal void Show(BoardEvent e)
    {
        _shown.Add(e);
        ShownCount++;
        if (_shown.Count > MostShown)
            _shown.RemoveAt(0);
    }

    internal void Close()
    {
        Match = null;
        Geometry = null;
        Setup = null;
        Phase = BoardPhase.None;
        IsBusy = false;
        StrikeLinger = 0f;
        _order = null;
        _redeploy = null;
        _begin = null;
        _exchange = null;
        Roster = Array.Empty<PieceStats>();
        Budget = 0;
        WhereIs = _ => null;
        _shown.Clear();
        ShownCount = 0;
    }
}
