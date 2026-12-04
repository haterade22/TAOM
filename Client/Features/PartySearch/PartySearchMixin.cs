using System;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TAOM.Core.Logging;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TAOM.Features.PartySearch;

/// <summary>
/// Hosts the left and right troop search boxes on the party screen and filters each side's troops and prisoners.
/// PartyVM assigns its four lists once, in its constructor, before this mixin exists, and nothing reassigns them
/// (v1.5.7 PartyVM.cs:1903-1906), so each side hooks its two lists once; a transfer, sort, upgrade or reset changes the
/// lists' items, which ListChanged reports. Each opening of the screen builds a new PartyVM and so a new mixin with
/// empty texts. A fault turns that side's filter off and shows every row of it.
/// </summary>
[ViewModelMixin]
internal sealed class PartySearchMixin : BaseViewModelMixin<PartyVM>
{
    private Side? _left;
    private Side? _right;
    private bool _checkPassed;

    public PartySearchMixin(PartyVM viewModel) : base(viewModel)
    {
        TaomSearchPlaceholderText = "Search troops...";
        try
        {
            TaomSearchPlaceholderText = new TextObject("{=taom_party_search_placeholder}Search troops...").ToString();
            if (viewModel != null)
            {
                _left = new Side(this, nameof(TaomLeftSearchText), "left", viewModel.OtherPartyTroops, viewModel.OtherPartyPrisoners);
                _right = new Side(this, nameof(TaomRightSearchText), "right", viewModel.MainPartyTroops, viewModel.MainPartyPrisoners);
            }
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("PartySearch", nameof(PartySearchMixin), ex);
        }
    }

    [DataSourceProperty]
    public string TaomSearchPlaceholderText { get; }

    [DataSourceProperty]
    public string TaomLeftSearchText
    {
        get => _left?.Query ?? string.Empty;
        set => _left?.SetQuery(value);
    }

    [DataSourceProperty]
    public string TaomRightSearchText
    {
        get => _right?.Query ?? string.Empty;
        set => _right?.SetQuery(value);
    }

    public override void OnFinalize()
    {
        try
        {
            _left?.Detach();
            _right?.Detach();
            _left = _right = null;
            base.OnFinalize();
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("PartySearch", nameof(PartySearchMixin) + "." + nameof(OnFinalize), ex);
        }
    }

    private void PassCheckOnce(string side, int hidden)
    {
        if (_checkPassed || hidden == 0)
            return;
        _checkPassed = true;
        Outcomes.Pass(PartyTroopSearch.FilterCheckId, "", $"side={side} hidden={hidden}");
    }

    /// <summary>One side of the screen: its box text and its troop and prisoner lists.</summary>
    private sealed class Side
    {
        private readonly PartySearchMixin _owner;
        private readonly string _textProperty;
        private readonly string _name;
        private readonly MBBindingList<PartyCharacterVM>?[] _lists;

        internal Side(PartySearchMixin owner, string textProperty, string name, params MBBindingList<PartyCharacterVM>?[] lists)
        {
            _owner = owner;
            _textProperty = textProperty;
            _name = name;
            _lists = lists;
            foreach (var list in _lists)
            {
                if (list != null)
                    list.ListChanged += OnListChanged;
            }
        }

        internal string Query { get; private set; } = string.Empty;

        internal void Detach()
        {
            foreach (var list in _lists)
            {
                if (list != null)
                    list.ListChanged -= OnListChanged;
            }
        }

        /// <summary>
        /// The text box writes every keystroke here; the raw value is stored and notified back unchanged
        /// (lessons/localization-ui.md, two-way text box).
        /// </summary>
        internal void SetQuery(string? value)
        {
            var next = value ?? string.Empty;
            if (string.Equals(Query, next, StringComparison.Ordinal))
                return;
            try
            {
                Query = next;
                _owner.OnPropertyChangedWithValue(next, _textProperty);
                var hidden = 0;
                foreach (var list in _lists)
                    hidden += FilterList(list, Query);
                _owner.PassCheckOnce(_name, hidden);
            }
            catch (Exception ex)
            {
                Outcomes.Swallowed("PartySearch", nameof(PartySearchMixin) + "." + nameof(SetQuery), ex);
                TurnOff(emptyTheBox: false);
            }
        }

        /// <summary>
        /// Vanilla never moves a row between sides: a transfer adds a new row on the far side (PartyVM.cs:2583, :2587)
        /// and a reorder moves a row inside its own list (:2575, :2629), so a row added to a list takes that side's query.
        /// </summary>
        private void OnListChanged(object sender, ListChangedEventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(Query) || sender is not MBBindingList<PartyCharacterVM> list || e == null)
                    return;

                if (e.ListChangedType == ListChangedType.ItemAdded)
                {
                    if (e.NewIndex >= 0 && e.NewIndex < list.Count)
                        ApplyRow(list[e.NewIndex], Query);
                }
                else if (e.ListChangedType == ListChangedType.Reset)
                {
                    FilterList(list, Query);
                }
            }
            catch (Exception ex)
            {
                Outcomes.Swallowed("PartySearch", nameof(PartySearchMixin) + "." + nameof(OnListChanged), ex);
                TurnOff(emptyTheBox: true);
            }
        }

        /// <summary>
        /// A fault leaves no row hidden: the query is cleared, so a row added later is not filtered either. The box is
        /// emptied only outside the box's own write: a notify from inside it splits the widget's shown and real text
        /// (EditableTextWidget.UpdateRealAndVisibleText, v1.5.7 :202-211; lessons/localization-ui.md, two-way text box).
        /// </summary>
        private void TurnOff(bool emptyTheBox)
        {
            Query = string.Empty;
            if (emptyTheBox)
            {
                try
                {
                    _owner.OnPropertyChangedWithValue(string.Empty, _textProperty);
                }
                catch (Exception ex)
                {
                    Outcomes.Swallowed("PartySearch", nameof(PartySearchMixin) + "." + nameof(TurnOff), ex);
                }
            }

            foreach (var list in _lists)
                ShowAll(list);
        }
    }

    /// <summary>Filters every row of the list and returns how many rows it hid.</summary>
    private static int FilterList(MBBindingList<PartyCharacterVM>? list, string query)
    {
        if (list == null)
            return 0;

        var hidden = 0;
        for (var i = 0; i < list.Count; i++)
        {
            if (ApplyRow(list[i], query))
                hidden++;
        }

        return hidden;
    }

    /// <summary>Shows or hides one row and returns true when it is now hidden.</summary>
    private static bool ApplyRow(PartyCharacterVM? row, string query)
    {
        var rowMixin = row == null ? null : PartySearchRowMixin.For(row);
        if (rowMixin == null)
            return false;
        var hide = !PartyTroopSearch.Matches(PartyTroopSearch.SearchedName(row!.Name, row.IsHero), query);
        rowMixin.SetHidden(hide);
        return hide;
    }

    /// <summary>Runs inside the fault path, so one row's fault must not leave the rows after it hidden.</summary>
    private static void ShowAll(MBBindingList<PartyCharacterVM>? list)
    {
        if (list == null)
            return;

        for (var i = 0; i < list.Count; i++)
        {
            try
            {
                var row = list[i];
                if (row != null)
                    PartySearchRowMixin.For(row)?.SetHidden(false);
            }
            catch (Exception ex)
            {
                Outcomes.Swallowed("PartySearch", nameof(PartySearchMixin) + "." + nameof(ShowAll), ex);
            }
        }
    }
}
