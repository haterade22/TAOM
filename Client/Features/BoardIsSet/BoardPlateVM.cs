using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Library;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>
/// The plate over one squad in the field: its mark on its side's colour, the soldiers left with their health, and the two states that matter most now. The strip at the bottom has the rest. The place is in real
/// pixels, and everything is written only when it has changed.
/// </summary>
public sealed class BoardPlateVM : FordsViewModel
{
    /// <summary>The size of the plate and the width of its bar in the prefab.</summary>
    internal const float Width = 78f;
    internal const float Height = 66f;
    private const float BarWidth = 74f;
    private const int MostEffects = 2;

    private string _roleSprite = "", _roleColor = BoardPalette.Role, _plateColor = BoardPalette.None, _frameColor = BoardPalette.Frame, _countText = "";
    private float _x, _y, _healthWidth;
    private bool _isVisible;

    internal BoardPlateVM(int pieceId) => PieceId = pieceId;

    internal int PieceId { get; }

    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Effects { get; } = new();

    [DataSourceProperty]
    public string RoleSprite { get => _roleSprite; private set => Set(ref _roleSprite, value, nameof(RoleSprite)); }

    [DataSourceProperty]
    public string RoleColor { get => _roleColor; private set => Set(ref _roleColor, value, nameof(RoleColor)); }

    [DataSourceProperty]
    public string FrameColor { get => _frameColor; private set => Set(ref _frameColor, value, nameof(FrameColor)); }

    [DataSourceProperty]
    public string PlateColor { get => _plateColor; private set => Set(ref _plateColor, value, nameof(PlateColor)); }

    [DataSourceProperty]
    public string CountText { get => _countText; private set => Set(ref _countText, value, nameof(CountText)); }

    [DataSourceProperty]
    public float X { get => _x; private set => Set(ref _x, value, nameof(X)); }

    [DataSourceProperty]
    public float Y { get => _y; private set => Set(ref _y, value, nameof(Y)); }

    [DataSourceProperty]
    public float HealthWidth { get => _healthWidth; private set => Set(ref _healthWidth, value, nameof(HealthWidth)); }

    [DataSourceProperty]
    public bool IsVisible { get => _isVisible; private set => Set(ref _isVisible, value, nameof(IsVisible)); }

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

    internal void Read(BoardMatch match, Piece piece, BoardShown shown, bool ownTurn, bool chosen)
    {
        var done = ownTurn && piece.Side == BoardSide.West && !match.CanAct(piece);
        RoleSprite = BoardPalette.RoleSprite(piece.Stats);
        RoleColor = done ? BoardPalette.RoleDone : BoardPalette.Role;
        PlateColor = BoardPalette.Plate(piece.Side, done);
        FrameColor = chosen ? BoardPalette.PaleGold : BoardPalette.Frame;
        CountText = shown.FiguresOf(piece).ToString();
        HealthWidth = BarWidth * shown.HpOf(piece) / piece.Stats.MaxHp;
        Fill(Effects, EffectsOf(piece).Take(MostEffects).ToList());
    }

    /// <summary>What lies on a squad, the worst first: thrown to the ground, then the effect with the most stacks.</summary>
    internal static IEnumerable<BoardMarkVM> EffectsOf(Piece piece)
    {
        if (piece.Staggered)
            yield return new BoardMarkVM("", BoardPalette.Cream, BoardPalette.StunSprite, BoardPalette.StunColor);
        foreach (var effect in Enum.GetValues(typeof(BoardEffect)).Cast<BoardEffect>().Where(e => piece.Effects[e] > 0).OrderByDescending(e => piece.Effects[e]))
            yield return new BoardMarkVM(piece.Effects[effect].ToString(), BoardPalette.Cream, BoardPalette.EffectSprite(effect), BoardPalette.EffectColor(effect));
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
}
