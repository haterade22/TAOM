using System;
using System.Runtime.CompilerServices;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TAOM.Core.Logging;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.Library;

namespace TAOM.Features.PartySearch;

/// <summary>
/// Per-row search visibility flag bound to the root widget of each party screen troop and prisoner tuple.
/// </summary>
[ViewModelMixin]
internal sealed class PartySearchRowMixin : BaseViewModelMixin<PartyCharacterVM>
{
    private static readonly ConditionalWeakTable<PartyCharacterVM, PartySearchRowMixin> Registry =
        new ConditionalWeakTable<PartyCharacterVM, PartySearchRowMixin>();

    private bool _isSearchHidden;

    public PartySearchRowMixin(PartyCharacterVM viewModel) : base(viewModel)
    {
        try
        {
            if (viewModel != null)
            {
                Registry.Remove(viewModel);
                Registry.Add(viewModel, this);
            }
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("PartySearch", nameof(PartySearchRowMixin), ex);
        }
    }

    /// <summary>
    /// Get-only: the widget's own IsHidden changes (a drag hides the dragged row) write back through a public setter
    /// only, so without one the search flag never takes them (lessons/localization-ui.md, IsHidden write-back).
    /// </summary>
    [DataSourceProperty]
    public bool TaomIsSearchHidden => _isSearchHidden;

    internal static PartySearchRowMixin? For(PartyCharacterVM row) =>
        row != null && Registry.TryGetValue(row, out var mixin) ? mixin : null;

    /// <summary>A notify fault reaches the caller's catch, which turns that side's filter off (PartySearchMixin).</summary>
    internal void SetHidden(bool hidden)
    {
        if (_isSearchHidden == hidden)
            return;
        _isSearchHidden = hidden;
        OnPropertyChangedWithValue(hidden, nameof(TaomIsSearchHidden));
    }
}
