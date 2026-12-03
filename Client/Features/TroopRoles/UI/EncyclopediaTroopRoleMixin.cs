using System;
using System.Linq;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TAOM.Adapters;
using TAOM.Core.Logging;
using TAOM.Features.TroopRoles.Domain;
using TaleWorlds.CampaignSystem.ViewModelCollection.Encyclopedia.Pages;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace TAOM.Features.TroopRoles.UI;

/// <summary>
/// The role of a troop on its encyclopedia page (#1649, docs/features/troop-roles.md): "Role: Heavy Shock Infantry" under the
/// page's property icons, with the troop's traits, one line each, in the hover text of that line. The words come from
/// <see cref="TroopRoleDescriber"/>, which reads the data files directly, so the page needs no mission. The troop is the page's
/// own object (<c>EncyclopediaPageVM.Obj</c>). It is read when the page opens and again at each RefreshValues, which
/// UIExtenderEx replays on the mixin from the view model's constructor: a few small objects, never per frame. The getters
/// resolve on first use as well, so a page whose first refresh is missed still shows its role. A refresh notifies with
/// <c>OnPropertyChanged(name)</c> and never <c>OnPropertyChangedWithValue</c>, as <c>EncyclopediaTroopTreeMixin</c> does: on
/// v1.5.6 UIExtenderEx 2.13.3 falls back to the value's type, so a null value throws. A throw leaves the line hidden.
/// The row under it (#1670) names the tier the troop's culture gives its role, "Legendary role", in the tier's colour, and the assassin mark in the
/// legendary colour (slice 2; or the Unique colour when the troop's function or mark is Unique, #1716), and shows only for a troop with either; both rows share the hover, whose first lines are the tiered parts. A hidden row still holds a colour Gauntlet can parse.
/// Under the tier row (#1722) one row of effect marks: a picture for each effect the troop's hits leave, at most <see cref="MaxMarks"/> (the Role line's hover still names every trait), each with
/// its own hover of one line. The marks come from <see cref="TroopRoleDescriber.Marks"/> in the order every surface draws them; the list keeps one instance and is cleared and refilled at each refresh.
/// </summary>
[ViewModelMixin(nameof(EncyclopediaUnitPageVM.RefreshValues))]
internal sealed class EncyclopediaTroopRoleMixin : BaseViewModelMixin<EncyclopediaUnitPageVM>
{
    /// <summary>The page has room for six marks in its 290 units of width: 6 x 40 and 5 gaps of 8.</summary>
    internal const int MaxMarks = 6;

    private readonly HintViewModel _hint = new HintViewModel();
    private readonly MBBindingList<TroopMarkVM> _marks = new MBBindingList<TroopMarkVM>();
    private readonly TroopRoleDescriber _describer;
    private bool _resolved;
    private bool _hasRole;
    private string _label = "";
    private string _roleText = "";
    private bool _hasTier;
    private bool _hasMarks;
    private string _tierText = "";
    private string _tierColor = TroopRoleDescriber.TierColor(TroopRoleTier.None);

    public EncyclopediaTroopRoleMixin(EncyclopediaUnitPageVM page) : base(page)
    {
        _describer = TAOM.IoC.Resolve<TroopRoleDescriber>();
    }

    [DataSourceProperty]
    public bool HasTroopRole
    {
        get
        {
            Resolve();
            return _hasRole;
        }
    }

    [DataSourceProperty]
    public string TroopRoleLabel
    {
        get
        {
            Resolve();
            return _label;
        }
    }

    [DataSourceProperty]
    public string TroopRoleText
    {
        get
        {
            Resolve();
            return _roleText;
        }
    }

    [DataSourceProperty]
    public bool HasTroopRoleTier
    {
        get
        {
            Resolve();
            return _hasTier;
        }
    }

    [DataSourceProperty]
    public string TroopRoleTierText
    {
        get
        {
            Resolve();
            return _tierText;
        }
    }

    [DataSourceProperty]
    public string TroopRoleTierColor
    {
        get
        {
            Resolve();
            return _tierColor;
        }
    }

    /// <summary>The tier lines and then the traits of the troop, one line each; empty text when it has none.</summary>
    [DataSourceProperty]
    public HintViewModel TroopRoleHint
    {
        get
        {
            Resolve();
            return _hint;
        }
    }

    [DataSourceProperty]
    public bool HasTroopMarks
    {
        get
        {
            Resolve();
            return _hasMarks;
        }
    }

    /// <summary>The effect marks of the troop's hits, each with its own one-line hover; empty for a troop with none.</summary>
    [DataSourceProperty]
    public MBBindingList<TroopMarkVM> TroopMarks
    {
        get
        {
            Resolve();
            return _marks;
        }
    }

    public override void OnRefresh()
    {
        _resolved = false;
        Resolve();
        OnPropertyChanged(nameof(HasTroopRole));
        OnPropertyChanged(nameof(TroopRoleLabel));
        OnPropertyChanged(nameof(TroopRoleText));
        OnPropertyChanged(nameof(HasTroopRoleTier));
        OnPropertyChanged(nameof(TroopRoleTierText));
        OnPropertyChanged(nameof(TroopRoleTierColor));
        OnPropertyChanged(nameof(TroopRoleHint));
        OnPropertyChanged(nameof(HasTroopMarks));
        OnPropertyChanged(nameof(TroopMarks));
    }

    private void Resolve()
    {
        if (_resolved)
            return;
        _resolved = true;
        try
        {
            var character = ViewModel?.Obj as BasicCharacterObject;
            var troop = character == null ? (TroopRoleSubject?)null : new TroopRoleSubject(character.StringId, CharacterCulture.IdOf(character), character.Race, character.IsHero, CharacterWeaponClasses.MaskOf(character));
            var name = troop.HasValue ? _describer.RoleName(troop.Value) : null;
            if (troop == null || name == null)
            {
                Hide();
                return;
            }
            _label = _describer.RoleLabel().ToString();
            _roleText = name.ToString();
            _hint.HintText = new TextObject(string.Join("\n", _describer.TierLines(troop.Value).Concat(_describer.TraitLines(troop.Value)).Select(line => line.ToString())));
            _hasRole = true;
            var marker = _describer.TierMarker(troop.Value);
            _tierText = marker?.ToString() ?? "";
            _tierColor = _describer.MarkerColor(troop.Value);
            _hasTier = marker != null;
            _marks.Clear();
            foreach (var mark in _describer.Marks(troop.Value).Take(MaxMarks))
                _marks.Add(new TroopMarkVM(TroopMarkLook.IconOf(mark.Key), mark.Value));
            _hasMarks = _marks.Count > 0;
        }
        catch (Exception ex)
        {
            Outcomes.Swallowed("TroopRoles", "EncyclopediaTroopRoleMixin", ex);
            Hide();
        }
    }

    private void Hide()
    {
        _hasRole = false;
        _label = "";
        _roleText = "";
        _hasTier = false;
        _marks.Clear();
        _hasMarks = false;
        _tierText = "";
        _tierColor = TroopRoleDescriber.TierColor(TroopRoleTier.None);
        _hint.HintText = TextObject.GetEmpty();
    }
}
