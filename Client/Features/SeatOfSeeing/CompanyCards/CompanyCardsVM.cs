using TaleWorlds.Library;
using TAOM.Features.SeatOfSeeing.Domain;

namespace TAOM.Client.Features.SeatOfSeeing.CompanyCards;

/// <summary>The view model of <c>SeatCompanyCards.xml</c>: the row of cards and whether it shows.</summary>
public sealed class CompanyCardsVM : ViewModel
{
    private bool _isShown;

    [DataSourceProperty]
    public bool IsShown
    {
        get => _isShown;
        set
        {
            if (_isShown == value)
                return;
            _isShown = value;
            OnPropertyChangedWithValue(value, nameof(IsShown));
        }
    }

    /// <summary>The strip's distance from the bottom edge, unscaled. Fixed: the cards' own size is what changes.</summary>
    [DataSourceProperty]
    public float StripMarginBottom => CompanyCardLayout.StripMargin;

    /// <summary>The cards, rebuilt only when the set of companies that have one changes.</summary>
    [DataSourceProperty]
    public MBBindingList<CompanyCardVM> Cards { get; } = new();

    public override void OnFinalize()
    {
        base.OnFinalize();
        Cards.Clear();
    }
}
