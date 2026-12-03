using System;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TAOM.Features.BattleHud.UI;

namespace TAOM.Client.Features.SeatOfSeeing.CompanyCards;

/// <summary>
/// One card of <c>SeatCompanyCards.xml</c>. Every property is set only on change, so a read every half second costs the widget tree nothing
/// while a company is quiet. The widget writes none of them back (no bound property here is one a widget changes on its own).
/// </summary>
public sealed class CompanyCardVM : ViewModel
{
    private readonly Action<int> _click;
    private string _countText = "";
    private string _moraleText = "";
    private string _tierSprite = "";
    private float _strengthWidth;
    private float _ammoWidth;
    private float _cardWidth;
    private float _cardHeight;
    private float _portraitHeight;
    private float _portraitWidth;
    private int _roleClass;
    private bool _hasAmmo;
    private bool _hasTier;
    private bool _isReinforced;
    private bool _isSelected;
    private bool _isGreyed;
    private CharacterImageIdentifierVM? _portrait;

    public CompanyCardVM(int index, Action<int> click, CompanyMarksVM marks)
    {
        Index = index;
        _click = click;
        Marks = marks;
    }

    /// <summary>The company's role picture and marks (#1722); it changes by itself.</summary>
    [DataSourceProperty]
    public CompanyMarksVM Marks { get; }

    /// <summary>The company's place in its team, the number-key order (0 to 7). Not bound.</summary>
    internal int Index { get; }

    /// <summary>The troop kind the portrait was asked for; empty until one was. Not bound.</summary>
    internal string PortraitTroopId { get; set; } = "";

    /// <summary>A click on the card: the strip's own rule decides what it means.</summary>
    public void ExecuteClick() => _click(Index);

    [DataSourceProperty]
    public string CountText
    {
        get => _countText;
        set
        {
            if (_countText == value)
                return;
            _countText = value;
            OnPropertyChangedWithValue(value, nameof(CountText));
        }
    }

    [DataSourceProperty]
    public string MoraleText
    {
        get => _moraleText;
        set
        {
            if (_moraleText == value)
                return;
            _moraleText = value;
            OnPropertyChangedWithValue(value, nameof(MoraleText));
        }
    }

    [DataSourceProperty]
    public string TierSprite
    {
        get => _tierSprite;
        set
        {
            if (_tierSprite == value)
                return;
            _tierSprite = value;
            OnPropertyChangedWithValue(value, nameof(TierSprite));
        }
    }

    [DataSourceProperty]
    public float StrengthWidth
    {
        get => _strengthWidth;
        set
        {
            if (_strengthWidth == value)
                return;
            _strengthWidth = value;
            OnPropertyChangedWithValue(value, nameof(StrengthWidth));
        }
    }

    [DataSourceProperty]
    public float AmmoWidth
    {
        get => _ammoWidth;
        set
        {
            if (_ammoWidth == value)
                return;
            _ammoWidth = value;
            OnPropertyChangedWithValue(value, nameof(AmmoWidth));
        }
    }

    [DataSourceProperty]
    public float CardWidth
    {
        get => _cardWidth;
        set
        {
            if (_cardWidth == value)
                return;
            _cardWidth = value;
            OnPropertyChangedWithValue(value, nameof(CardWidth));
        }
    }

    [DataSourceProperty]
    public float CardHeight
    {
        get => _cardHeight;
        set
        {
            if (_cardHeight == value)
                return;
            _cardHeight = value;
            OnPropertyChangedWithValue(value, nameof(CardHeight));
        }
    }

    [DataSourceProperty]
    public float PortraitHeight
    {
        get => _portraitHeight;
        set
        {
            if (_portraitHeight == value)
                return;
            _portraitHeight = value;
            OnPropertyChangedWithValue(value, nameof(PortraitHeight));
        }
    }

    [DataSourceProperty]
    public float PortraitWidth
    {
        get => _portraitWidth;
        set
        {
            if (_portraitWidth == value)
                return;
            _portraitWidth = value;
            OnPropertyChangedWithValue(value, nameof(PortraitWidth));
        }
    }

    [DataSourceProperty]
    public int RoleClass
    {
        get => _roleClass;
        set
        {
            if (_roleClass == value)
                return;
            _roleClass = value;
            OnPropertyChangedWithValue(value, nameof(RoleClass));
        }
    }

    [DataSourceProperty]
    public bool HasAmmo
    {
        get => _hasAmmo;
        set
        {
            if (_hasAmmo == value)
                return;
            _hasAmmo = value;
            OnPropertyChangedWithValue(value, nameof(HasAmmo));
        }
    }

    [DataSourceProperty]
    public bool HasTier
    {
        get => _hasTier;
        set
        {
            if (_hasTier == value)
                return;
            _hasTier = value;
            OnPropertyChangedWithValue(value, nameof(HasTier));
        }
    }

    [DataSourceProperty]
    public bool IsReinforced
    {
        get => _isReinforced;
        set
        {
            if (_isReinforced == value)
                return;
            _isReinforced = value;
            OnPropertyChangedWithValue(value, nameof(IsReinforced));
        }
    }

    [DataSourceProperty]
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;
            _isSelected = value;
            OnPropertyChangedWithValue(value, nameof(IsSelected));
        }
    }

    [DataSourceProperty]
    public bool IsGreyed
    {
        get => _isGreyed;
        set
        {
            if (_isGreyed == value)
                return;
            _isGreyed = value;
            OnPropertyChangedWithValue(value, nameof(IsGreyed));
        }
    }

    [DataSourceProperty]
    public CharacterImageIdentifierVM? Portrait
    {
        get => _portrait;
        set
        {
            if (ReferenceEquals(_portrait, value))
                return;
            _portrait = value;
            OnPropertyChangedWithValue(value, nameof(Portrait));
        }
    }
}
