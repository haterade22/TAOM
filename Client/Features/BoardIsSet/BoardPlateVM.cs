using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Library;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>One vertical ink cut dividing the plate's health bar into starting-soldier cells.</summary>
public sealed class BoardPlateCutVM : FordsViewModel
{
    private float _offset;

    [DataSourceProperty]
    public float Offset { get => _offset; private set => Set(ref _offset, value, nameof(Offset)); }

    internal void Read(float offset) => Offset = offset;
}

/// <summary>One state mark in the plate's right rail.</summary>
public sealed class BoardPlateStateVM : FordsViewModel
{
    private string _sprite = "", _color = BoardPalette.Text;
    private float _size = BoardPlateVM.SingleStateSize;

    [DataSourceProperty]
    public string Sprite { get => _sprite; private set => Set(ref _sprite, value, nameof(Sprite)); }

    [DataSourceProperty]
    public string Color { get => _color; private set => Set(ref _color, value, nameof(Color)); }

    [DataSourceProperty]
    public float Size { get => _size; private set => Set(ref _size, value, nameof(Size)); }

    internal void Read(string sprite, string color, float size)
    {
        Sprite = sprite;
        Color = color;
        Size = size;
    }
}

/// <summary>
/// Two-Plate Tally Block over one squad in the field: an offset underprint while it can act, the chamfered body with its role, shown soldier count, segmented health bar, right state rail (at most two marks), shaken left edge,
/// cream chosen collar, and effects above it. The place is in real pixels, and every property writes only when changed.
/// </summary>
public sealed class BoardPlateVM : FordsViewModel
{
    /// <summary>The size of the plate (94 x 48 body under a 25 px effects row) and its inner health track in the prefab.</summary>
    internal const float Width = 94f;
    internal const float Height = 73f;
    internal const float BodyHeight = 48f;
    internal const float BarWidth = 84f;
    internal const float ReadyUnderOffset = 3f;
    internal const float CleanCountWidth = 50f;
    internal const float RailCountWidth = 32f;
    internal const float SingleStateSize = 18f;
    internal const float PairStateSize = 15f;

    private const int MostEffects = 3;
    private const int MostStates = 2;
    private const int MinSegmentedFigures = 2;
    private const int MaxSegmentedFigures = 10;

    private string _roleSprite = "", _roleColor = BoardPalette.Text, _plateColor = BoardPalette.None, _underColor = BoardPalette.Ink, _topColor = BoardPalette.Own, _sideColor = BoardPalette.Own, _healthColor = BoardPalette.Own, _countText = "", _countColor = BoardPalette.Text;
    private float _x, _y, _healthWidth, _underOffset, _countWidth = CleanCountWidth;
    private bool _isVisible, _isReady, _isChosen, _isShaken, _isStaggered, _hasStates;

    internal BoardPlateVM(int pieceId) => PieceId = pieceId;

    internal int PieceId { get; }

    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Effects { get; } = new();

    [DataSourceProperty]
    public MBBindingList<BoardPlateStateVM> States { get; } = new();

    [DataSourceProperty]
    public MBBindingList<BoardPlateCutVM> HealthCuts { get; } = new();

    [DataSourceProperty]
    public string RoleSprite { get => _roleSprite; private set => Set(ref _roleSprite, value, nameof(RoleSprite)); }

    [DataSourceProperty]
    public string RoleColor { get => _roleColor; private set => Set(ref _roleColor, value, nameof(RoleColor)); }

    [DataSourceProperty]
    public string PlateColor { get => _plateColor; private set => Set(ref _plateColor, value, nameof(PlateColor)); }

    [DataSourceProperty]
    public string UnderColor { get => _underColor; private set => Set(ref _underColor, value, nameof(UnderColor)); }

    [DataSourceProperty]
    public float UnderOffset { get => _underOffset; private set => Set(ref _underOffset, value, nameof(UnderOffset)); }

    [DataSourceProperty]
    public string TopColor { get => _topColor; private set => Set(ref _topColor, value, nameof(TopColor)); }

    [DataSourceProperty]
    public string SideColor { get => _sideColor; private set => Set(ref _sideColor, value, nameof(SideColor)); }

    [DataSourceProperty]
    public string HealthColor { get => _healthColor; private set => Set(ref _healthColor, value, nameof(HealthColor)); }

    [DataSourceProperty]
    public string CountText { get => _countText; private set => Set(ref _countText, value, nameof(CountText)); }

    [DataSourceProperty]
    public string CountColor { get => _countColor; private set => Set(ref _countColor, value, nameof(CountColor)); }

    [DataSourceProperty]
    public float CountWidth { get => _countWidth; private set => Set(ref _countWidth, value, nameof(CountWidth)); }

    [DataSourceProperty]
    public float X { get => _x; private set => Set(ref _x, value, nameof(X)); }

    [DataSourceProperty]
    public float Y { get => _y; private set => Set(ref _y, value, nameof(Y)); }

    [DataSourceProperty]
    public float HealthWidth { get => _healthWidth; private set => Set(ref _healthWidth, value, nameof(HealthWidth)); }

    [DataSourceProperty]
    public bool IsVisible { get => _isVisible; private set => Set(ref _isVisible, value, nameof(IsVisible)); }

    [DataSourceProperty]
    public bool IsReady { get => _isReady; private set => Set(ref _isReady, value, nameof(IsReady)); }

    [DataSourceProperty]
    public bool IsChosen { get => _isChosen; private set => Set(ref _isChosen, value, nameof(IsChosen)); }

    [DataSourceProperty]
    public bool IsShaken { get => _isShaken; private set => Set(ref _isShaken, value, nameof(IsShaken)); }

    [DataSourceProperty]
    public bool IsStaggered { get => _isStaggered; private set => Set(ref _isStaggered, value, nameof(IsStaggered)); }

    [DataSourceProperty]
    public bool HasStates { get => _hasStates; private set => Set(ref _hasStates, value, nameof(HasStates)); }

    /// <summary>Half a pixel of movement is no movement: a resting camera writes nothing.</summary>
    internal void PlaceAt(float x, float y, bool visible)
    {
        IsVisible = visible;
        if (!visible)
            return;

        if (Math.Abs(x - _x) > 0.5f)
            X = x;
        if (Math.Abs(y - _y) > 0.5f)
            Y = y;
    }

    internal void Read(Piece piece, BoardShown shown, bool playing, bool chosen)
    {
        var isTurn = playing && !shown.IsOver && piece.Side == shown.ActiveSide;
        var canAct = shown.IsOnBoard(piece) && shown.HasActionsLeftOf(piece);
        var ready = isTurn && canAct;
        var done = isTurn && !canAct;
        var sideColor = BoardPalette.Side(piece.Side);
        var shaken = BlowReckoner.IsShaken(piece.Stats, shown.NerveOf(piece));
        var hp = Math.Max(0, Math.Min(shown.HpOf(piece), piece.Stats.MaxHp));

        RoleSprite = BoardPalette.RoleSprite(piece.Stats);
        RoleColor = done ? BoardPalette.TextDone : BoardPalette.Text;
        PlateColor = BoardPalette.Plate(piece.Side, done);
        UnderColor = ready ? sideColor : done ? BoardPalette.Ink : BoardPalette.SteadyUnder(piece.Side);
        UnderOffset = ready ? ReadyUnderOffset : 0f;
        TopColor = done ? BoardPalette.SideTopDone(piece.Side) : sideColor;
        SideColor = sideColor;
        HealthColor = done ? BoardPalette.SideDone(piece.Side) : sideColor;
        CountText = shown.FiguresOf(piece).ToString();
        CountColor = done ? BoardPalette.Muted : BoardPalette.Text;
        HealthWidth = BarWidth * hp / piece.Stats.MaxHp;
        IsReady = ready;
        IsChosen = chosen;
        IsShaken = shaken;
        IsStaggered = shown.StaggeredOf(piece);
        SyncHealthCuts(piece.Stats.Figures);
        SyncStates(piece, shown, isTurn, shaken);
        Fill(Effects, PlateEffectsOf(piece, shown));
    }

    /// <summary>What lies on a squad, the worst first: thrown to the ground, then the effect with the most stacks.</summary>
    internal static IEnumerable<BoardMarkVM> EffectsOf(Piece piece, BoardShown shown)
    {
        if (shown.StaggeredOf(piece))
            yield return new BoardMarkVM("", BoardPalette.Text, BoardPalette.StunSprite, BoardPalette.StunColor);
        foreach (var effect in Enum.GetValues(typeof(BoardEffect)).Cast<BoardEffect>().Where(e => shown.EffectOf(piece, e) > 0).OrderByDescending(e => shown.EffectOf(piece, e)))
            yield return new BoardMarkVM(shown.EffectOf(piece, effect).ToString(), BoardPalette.Text, BoardPalette.EffectSprite(effect), BoardPalette.EffectColor(effect));
    }

    internal static void Fill(MBBindingList<BoardMarkVM> list, IReadOnlyList<BoardMarkVM> marks)
    {
        var same = list.Count == marks.Count;
        for (var i = 0; same && i < marks.Count; i++)
            same = BoardMarkVM.Same(list[i], marks[i]);
        if (same)
            return;

        list.Clear();
        foreach (var mark in marks)
            list.Add(mark);
    }

    private static IReadOnlyList<BoardMarkVM> PlateEffectsOf(Piece piece, BoardShown shown)
    {
        var all = EffectsOf(piece, shown).ToList();
        if (all.Count <= MostEffects)
            return all;

        return new[]
        {
            all[0],
            all[1],
            new BoardMarkVM("+" + (all.Count - 2), BoardPalette.Text),
        };
    }

    private void SyncHealthCuts(int figures)
    {
        var cuts = figures >= MinSegmentedFigures && figures <= MaxSegmentedFigures ? figures - 1 : 0;
        FordsCommandVM.Sync(HealthCuts, cuts, _ => new BoardPlateCutVM());
        for (var i = 0; i < cuts; i++)
            HealthCuts[i].Read(BarWidth * (i + 1) / figures - 1f);
    }

    private void SyncStates(Piece piece, BoardShown shown, bool isTurn, bool shaken)
    {
        var marks = new List<(string Sprite, string Color)>(MostStates);
        void Add(string sprite, string color)
        {
            if (marks.Count < MostStates)
                marks.Add((sprite, color));
        }

        if (shown.GuardingOf(piece))
            Add(BoardPalette.GuardSprite, BoardPalette.Text);
        if (shown.WatchingOf(piece))
            Add(BoardPalette.WatchSprite, BoardPalette.Text);
        if (shown.ShieldLostOf(piece))
            Add(BoardPalette.ShieldLostSprite, BoardPalette.Bad);
        if (shown.CallSpentOf(piece) && isTurn)
            Add(BoardPalette.CallSpentSprite, BoardPalette.Muted);
        if (shaken)
            Add(BoardPalette.ShakenSprite, BoardPalette.Nerve);

        var size = marks.Count > 1 ? PairStateSize : SingleStateSize;
        FordsCommandVM.Sync(States, marks.Count, _ => new BoardPlateStateVM());
        for (var i = 0; i < marks.Count; i++)
            States[i].Read(marks[i].Sprite, marks[i].Color, size);
        HasStates = marks.Count > 0;
        CountWidth = marks.Count == 0 ? CleanCountWidth : RailCountWidth;
    }
}
