using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Library;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>One squad in the strip, the player's on the left and the enemy's on the right, with the numbers and the words of its full card for the one who asks for them.</summary>
public sealed class BoardCardVM : FordsViewModel
{
    /// <summary>The width of the bars in the prefab.</summary>
    internal const float BarWidth = 300f;

    private string _title = "", _subtitle = "", _roleSprite = "", _plateColor = BoardPalette.None, _titleColor = BoardPalette.Cream, _healthText = "", _nerveText = "", _note = "";
    private float _healthWidth, _nerveWidth;
    private bool _isVisible, _hasNote;

    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Stats { get; } = new();

    /// <summary>The marks of the effects with their stacks.</summary>
    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Marks { get; } = new();

    /// <summary>The action points left, one mark each; only for the player's squad in his turn.</summary>
    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Actions { get; } = new();

    /// <summary>The effects in words.</summary>
    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Effects { get; } = new();

    [DataSourceProperty]
    public string Title { get => _title; private set => Set(ref _title, value, nameof(Title)); }

    [DataSourceProperty]
    public string TitleColor { get => _titleColor; private set => Set(ref _titleColor, value, nameof(TitleColor)); }

    [DataSourceProperty]
    public string Subtitle { get => _subtitle; private set => Set(ref _subtitle, value, nameof(Subtitle)); }

    [DataSourceProperty]
    public string RoleSprite { get => _roleSprite; private set => Set(ref _roleSprite, value, nameof(RoleSprite)); }

    [DataSourceProperty]
    public string RoleColor { get; } = BoardPalette.Role;

    [DataSourceProperty]
    public string PlateColor { get => _plateColor; private set => Set(ref _plateColor, value, nameof(PlateColor)); }

    [DataSourceProperty]
    public string HealthText { get => _healthText; private set => Set(ref _healthText, value, nameof(HealthText)); }

    [DataSourceProperty]
    public string NerveText { get => _nerveText; private set => Set(ref _nerveText, value, nameof(NerveText)); }

    [DataSourceProperty]
    public string Note { get => _note; private set => Set(ref _note, value, nameof(Note)); }

    [DataSourceProperty]
    public bool HasNote { get => _hasNote; private set => Set(ref _hasNote, value, nameof(HasNote)); }

    [DataSourceProperty]
    public float HealthWidth { get => _healthWidth; private set => Set(ref _healthWidth, value, nameof(HealthWidth)); }

    [DataSourceProperty]
    public float NerveWidth { get => _nerveWidth; private set => Set(ref _nerveWidth, value, nameof(NerveWidth)); }

    [DataSourceProperty]
    public bool IsVisible { get => _isVisible; private set => Set(ref _isVisible, value, nameof(IsVisible)); }

    internal void Read(BoardMatch match, Piece? piece, BoardShown shown, bool withActions)
    {
        IsVisible = piece != null;
        if (piece == null)
            return;

        var stats = piece.Stats;
        Title = stats.Name;
        TitleColor = BoardPalette.Side(piece.Side);
        Subtitle = BoardHudText.CardRole(piece, shown.FiguresOf(piece));
        RoleSprite = BoardPalette.RoleSprite(stats);
        PlateColor = BoardPalette.Plate(piece.Side);
        HealthText = BoardHudText.Health(shown.HpOf(piece), stats.MaxHp);
        NerveText = BoardHudText.Nerve(shown.NerveOf(piece), stats.MaxNerve);
        HealthWidth = BarWidth * shown.HpOf(piece) / stats.MaxHp;
        NerveWidth = stats.HoldsNerve ? BarWidth : BarWidth * shown.NerveOf(piece) / stats.MaxNerve;
        Note = (BoardHudText.Weapons(stats) + " " + BoardGroundText.Likes(stats)).Trim();
        HasNote = Note.Length > 0;
        BoardPlateVM.Fill(Stats, StatsOf(match, piece));
        BoardPlateVM.Fill(Marks, BoardPlateVM.EffectsOf(piece, shown).ToList());
        BoardPlateVM.Fill(Effects, EffectsOf(piece));
        BoardPlateVM.Fill(Actions, Enumerable.Repeat(new BoardMarkVM("", BoardPalette.None, "", BoardPalette.PaleGold), withActions ? match.ActionsLeft(piece) : 0).ToList());
    }

    private static IReadOnlyList<BoardMarkVM> StatsOf(BoardMatch match, Piece piece) => new[]
    {
        Cell(piece.Stats.Attack.ToString(), BoardHudText.AttackWord()),
        Cell(piece.Defence.ToString(), BoardHudText.DefenceWord()),
        Cell(piece.Armour.ToString(), BoardHudText.ArmourWord()),
        Cell(piece.Move.ToString(), BoardHudText.MoveWord()),
        Cell(match.ActionsLeft(piece).ToString(), BoardHudText.ActionsWord()),
        Cell(piece.StrikeBacks.ToString(), BoardHudText.AnswersWord()),
    };

    private static BoardMarkVM Cell(string value, string name) => new(value, BoardPalette.Cream, name);

    private static IReadOnlyList<BoardMarkVM> EffectsOf(Piece piece)
    {
        var marks = new List<BoardMarkVM>();
        foreach (BoardEffect effect in System.Enum.GetValues(typeof(BoardEffect)))
            if (piece.Effects[effect] > 0)
                marks.Add(new BoardMarkVM(BoardHudText.EffectLine(effect, piece.Effects[effect], piece.Effects.RoundsLeft(effect)), BoardPalette.Cream, BoardPalette.EffectSprite(effect), BoardPalette.EffectColor(effect)));
        if (piece.Staggered)
            marks.Add(new BoardMarkVM(BoardHudText.Staggered(), BoardPalette.Cream, BoardPalette.StunSprite, BoardPalette.StunColor));
        return marks;
    }
}
