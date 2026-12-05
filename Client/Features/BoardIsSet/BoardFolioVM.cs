using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Library;
using TAOM.Client.Features.FordsOfWar;
using TAOM.Features.BoardIsSet.Domain;
using TAOM.Features.BoardIsSet.Play;

namespace TAOM.Client.Features.BoardIsSet;

/// <summary>One stance, status or effect chip in a folio card's foot row.</summary>
public sealed class BoardFolioChipVM : FordsViewModel
{
    private string _sprite = "", _iconColor = BoardPalette.Text, _borderColor = BoardPalette.ChipBorder, _text = "", _textColor = BoardPalette.Text;
    private bool _hasSprite;

    [DataSourceProperty]
    public string Sprite { get => _sprite; private set => Set(ref _sprite, value, nameof(Sprite)); }

    [DataSourceProperty]
    public string IconColor { get => _iconColor; private set => Set(ref _iconColor, value, nameof(IconColor)); }

    [DataSourceProperty]
    public string BorderColor { get => _borderColor; private set => Set(ref _borderColor, value, nameof(BorderColor)); }

    [DataSourceProperty]
    public string Text { get => _text; private set => Set(ref _text, value, nameof(Text)); }

    [DataSourceProperty]
    public string TextColor { get => _textColor; private set => Set(ref _textColor, value, nameof(TextColor)); }

    [DataSourceProperty]
    public bool HasSprite { get => _hasSprite; private set => Set(ref _hasSprite, value, nameof(HasSprite)); }

    internal void Read(string sprite, string iconColor, string borderColor, string text, string textColor)
    {
        Sprite = sprite;
        IconColor = iconColor;
        BorderColor = borderColor;
        Text = text;
        TextColor = textColor;
        HasSprite = sprite.Length > 0;
    }
}

/// <summary>One squad card inside a left or right flank folio, reading all mutable state strictly from BoardShown.</summary>
public sealed class BoardFolioVM : FordsViewModel
{
    internal const float FullHeight = 228f;
    internal const float CardOnlyHeight = 132f;
    internal const float HpBarWidth = 230f;
    internal const float NerveBarWidth = 176f;

    private const float NameWidthWithPips = 246f;
    private const float NameWidthWithPace = 304f;
    private const float NameWidthFull = 368f;

    private static readonly BoardEffect[] Effects = (BoardEffect[])Enum.GetValues(typeof(BoardEffect));

    private string _cardColor = BoardPalette.OwnPlate, _spineColor = BoardPalette.Own, _roleSprite = "", _roleColor = BoardPalette.Text,
        _name = "", _nameColor = BoardPalette.Own, _stepsText = "", _metaText = "", _weaponText = "",
        _hpText = "", _hpBarColor = BoardPalette.Own, _nerveLabel = BoardHudText.NerveLabel(),
        _nerveLabelColor = BoardPalette.Muted, _nerveText = "", _nerveValueColor = BoardPalette.Text, _quietText = "";
    private float _nameWidth = NameWidthFull, _hpWidth, _nerveWidth;
    private bool _isDone, _hasNotch, _hasSteps, _isDonePillVisible, _hasWeapon, _hasChips, _hasQuietText;

    [DataSourceProperty]
    public MBBindingList<BoardMarkVM> Actions { get; } = new();

    [DataSourceProperty]
    public MBBindingList<BoardFolioChipVM> Chips { get; } = new();

    [DataSourceProperty]
    public string DoneText { get; } = BoardHudText.Done();

    [DataSourceProperty]
    public string HpLabel { get; } = BoardHudText.HpLabel();

    [DataSourceProperty]
    public string CardColor { get => _cardColor; private set => Set(ref _cardColor, value, nameof(CardColor)); }

    [DataSourceProperty]
    public string SpineColor { get => _spineColor; private set => Set(ref _spineColor, value, nameof(SpineColor)); }

    [DataSourceProperty]
    public bool IsDone { get => _isDone; private set => Set(ref _isDone, value, nameof(IsDone)); }

    [DataSourceProperty]
    public bool HasNotch { get => _hasNotch; private set => Set(ref _hasNotch, value, nameof(HasNotch)); }

    [DataSourceProperty]
    public string RoleSprite { get => _roleSprite; private set => Set(ref _roleSprite, value, nameof(RoleSprite)); }

    [DataSourceProperty]
    public string RoleColor { get => _roleColor; private set => Set(ref _roleColor, value, nameof(RoleColor)); }

    [DataSourceProperty]
    public string Name { get => _name; private set => Set(ref _name, value, nameof(Name)); }

    [DataSourceProperty]
    public string NameColor { get => _nameColor; private set => Set(ref _nameColor, value, nameof(NameColor)); }

    [DataSourceProperty]
    public float NameWidth { get => _nameWidth; private set => Set(ref _nameWidth, value, nameof(NameWidth)); }

    [DataSourceProperty]
    public string StepsText { get => _stepsText; private set => Set(ref _stepsText, value, nameof(StepsText)); }

    [DataSourceProperty]
    public bool HasSteps { get => _hasSteps; private set => Set(ref _hasSteps, value, nameof(HasSteps)); }

    [DataSourceProperty]
    public bool IsDonePillVisible { get => _isDonePillVisible; private set => Set(ref _isDonePillVisible, value, nameof(IsDonePillVisible)); }

    [DataSourceProperty]
    public string MetaText { get => _metaText; private set => Set(ref _metaText, value, nameof(MetaText)); }

    [DataSourceProperty]
    public string WeaponText { get => _weaponText; private set => Set(ref _weaponText, value, nameof(WeaponText)); }

    [DataSourceProperty]
    public bool HasWeapon { get => _hasWeapon; private set => Set(ref _hasWeapon, value, nameof(HasWeapon)); }

    [DataSourceProperty]
    public string HpText { get => _hpText; private set => Set(ref _hpText, value, nameof(HpText)); }

    [DataSourceProperty]
    public float HpWidth { get => _hpWidth; private set => Set(ref _hpWidth, value, nameof(HpWidth)); }

    [DataSourceProperty]
    public string HpBarColor { get => _hpBarColor; private set => Set(ref _hpBarColor, value, nameof(HpBarColor)); }

    [DataSourceProperty]
    public string NerveLabel { get => _nerveLabel; private set => Set(ref _nerveLabel, value, nameof(NerveLabel)); }

    [DataSourceProperty]
    public string NerveLabelColor { get => _nerveLabelColor; private set => Set(ref _nerveLabelColor, value, nameof(NerveLabelColor)); }

    [DataSourceProperty]
    public string NerveText { get => _nerveText; private set => Set(ref _nerveText, value, nameof(NerveText)); }

    [DataSourceProperty]
    public string NerveValueColor { get => _nerveValueColor; private set => Set(ref _nerveValueColor, value, nameof(NerveValueColor)); }

    [DataSourceProperty]
    public float NerveWidth { get => _nerveWidth; private set => Set(ref _nerveWidth, value, nameof(NerveWidth)); }

    [DataSourceProperty]
    public bool HasChips { get => _hasChips; private set => Set(ref _hasChips, value, nameof(HasChips)); }

    [DataSourceProperty]
    public string QuietText { get => _quietText; private set => Set(ref _quietText, value, nameof(QuietText)); }

    [DataSourceProperty]
    public bool HasQuietText { get => _hasQuietText; private set => Set(ref _hasQuietText, value, nameof(HasQuietText)); }

    internal void Read(BoardRules rules, Piece? piece, BoardShown shown, bool playing)
    {
        if (piece == null)
            return;

        var stats = piece.Stats;
        var isTurn = playing && !shown.IsOver && piece.Side == shown.ActiveSide;
        var canAct = isTurn && shown.IsOnBoard(piece) && shown.HasActionsLeftOf(piece);
        var done = isTurn && !canAct;
        var sideColor = BoardPalette.Side(piece.Side);
        var hp = Math.Max(0, Math.Min(shown.HpOf(piece), stats.MaxHp));
        var nerve = Math.Max(0, Math.Min(shown.NerveOf(piece), stats.MaxNerve));
        var shaken = BlowReckoner.IsShaken(stats, nerve);
        var showPips = isTurn && piece.Side == BoardSide.West;

        CardColor = BoardPalette.Plate(piece.Side, done);
        SpineColor = done ? BoardPalette.SideDone(piece.Side) : sideColor;
        IsDone = done;
        HasNotch = canAct;
        RoleSprite = BoardPalette.RoleSprite(stats);
        RoleColor = done ? BoardPalette.TextDone : BoardPalette.Text;
        Name = stats.Name;
        NameColor = done ? BoardPalette.Muted : sideColor;
        NameWidth = showPips ? NameWidthWithPips : isTurn ? NameWidthWithPace : NameWidthFull;
        IsDonePillVisible = done;
        HasSteps = isTurn && !done;
        StepsText = HasSteps ? BoardHudText.StepsLeft(shown.StepsLeftOf(piece), shown.MoveLimitOf(piece)) : "";
        MetaText = BoardHudText.FolioMeta(stats.RoleName, stats.Tier, shown.FiguresOf(piece), stats.Figures);
        WeaponText = BoardHudText.WeaponLine(stats);
        HasWeapon = WeaponText.Length > 0;
        HpText = $"{hp}/{stats.MaxHp}";
        HpWidth = HpBarWidth * hp / Math.Max(1, stats.MaxHp);
        HpBarColor = done ? BoardPalette.SideDone(piece.Side) : sideColor;
        NerveLabel = shaken ? BoardHudText.ShakenLabel() : BoardHudText.NerveLabel();
        NerveLabelColor = shaken ? BoardPalette.Nerve : BoardPalette.Muted;
        NerveText = stats.HoldsNerve ? BoardHudText.HoldsNerve() : $"{nerve}/{stats.MaxNerve}";
        NerveValueColor = !stats.HoldsNerve && shaken ? BoardPalette.Nerve : BoardPalette.Text;
        NerveWidth = stats.HoldsNerve ? NerveBarWidth : NerveBarWidth * nerve / Math.Max(1, stats.MaxNerve);

        SyncActions(rules, piece, shown, showPips);
        SyncChips(rules, piece, shown, sideColor);
    }

    private void SyncActions(BoardRules rules, Piece piece, BoardShown shown, bool showPips)
    {
        if (!showPips)
        {
            BoardPlateVM.Fill(Actions, Array.Empty<BoardMarkVM>());
            return;
        }

        var total = Math.Max(1, rules.Actions);
        var left = Math.Max(0, Math.Min(total, shown.ActionsLeftOf(piece)));
        var pips = new BoardMarkVM[total];
        for (var i = 0; i < total; i++)
            pips[i] = new BoardMarkVM("", BoardPalette.None, "", i < left ? BoardPalette.Text : BoardPalette.MutedDone);
        BoardPlateVM.Fill(Actions, pips);
    }

    private void SyncChips(BoardRules rules, Piece piece, BoardShown shown, string sideColor)
    {
        var chips = new List<(string Sprite, string IconColor, string BorderColor, string Text, string TextColor)>();
        var guarding = shown.GuardingOf(piece);
        var watching = shown.WatchingOf(piece);
        if (guarding && watching)
            chips.Add((BoardPalette.WatchSprite, BoardPalette.Text, sideColor, BoardHudText.WatchGuard(rules.GuardDefence), BoardPalette.Text));
        else if (watching)
            chips.Add((BoardPalette.WatchSprite, BoardPalette.Text, sideColor, BoardHudText.Watch(), BoardPalette.Text));
        else if (guarding)
            chips.Add((BoardPalette.GuardSprite, BoardPalette.Text, sideColor, BoardHudText.GuardBonus(rules.GuardDefence), BoardPalette.Text));

        var answers = shown.StrikeBacksOf(piece);
        if (answers > 0)
            chips.Add(("", BoardPalette.None, BoardPalette.ChipBorder, BoardHudText.StrikeBacks(answers), BoardPalette.Text));
        if (shown.ShieldLostOf(piece))
            chips.Add((BoardPalette.ShieldLostSprite, BoardPalette.Bad, BoardPalette.Bad, BoardHudText.NoShield(), BoardPalette.Bad));
        if (shown.StaggeredOf(piece))
            chips.Add((BoardPalette.StunSprite, BoardPalette.StunColor, BoardPalette.Text, BoardHudText.Stun(), BoardPalette.Text));

        var fx = Effects
            .Where(e => shown.EffectOf(piece, e) > 0)
            .OrderByDescending(e => shown.EffectOf(piece, e))
            .ToList();
        var maxFx = chips.Count >= 2 ? 2 : 3;
        for (var i = 0; i < Math.Min(fx.Count, maxFx); i++)
        {
            var effect = fx[i];
            var stacks = shown.EffectOf(piece, effect);
            var rounds = shown.EffectRoundsOf(piece, effect);
            var text = rounds > 0 ? BoardHudText.EffectChip(stacks, rounds) : stacks.ToString();
            chips.Add((BoardPalette.EffectSprite(effect), BoardPalette.EffectColor(effect), BoardPalette.ChipBorder, text, BoardPalette.Text));
        }
        if (fx.Count > maxFx)
            chips.Add(("", BoardPalette.None, BoardPalette.ChipBorder, "+" + (fx.Count - maxFx), BoardPalette.Text));

        FordsCommandVM.Sync(Chips, chips.Count, _ => new BoardFolioChipVM());
        for (var i = 0; i < chips.Count; i++)
            Chips[i].Read(chips[i].Sprite, chips[i].IconColor, chips[i].BorderColor, chips[i].Text, chips[i].TextColor);
        HasChips = chips.Count > 0;
        HasQuietText = chips.Count == 0;
        QuietText = HasQuietText
            ? shown.CallSpentOf(piece) && piece.Stats.Call != RoleCall.None
                ? BoardHudText.CallSpentQuiet(piece.Stats.Call)
                : BoardHudText.Steady()
            : "";
    }
}
