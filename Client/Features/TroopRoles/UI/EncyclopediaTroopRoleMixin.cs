using System;
using System.Linq;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using TAOM.Adapters;
using TAOM.Core.Logging;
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
/// </summary>
[ViewModelMixin(nameof(EncyclopediaUnitPageVM.RefreshValues))]
internal sealed class EncyclopediaTroopRoleMixin : BaseViewModelMixin<EncyclopediaUnitPageVM>
{
    private readonly HintViewModel _hint = new HintViewModel();
    private readonly TroopRoleDescriber _describer;
    private bool _resolved;
    private bool _hasRole;
    private string _label = "";
    private string _roleText = "";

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

    /// <summary>The traits of the troop, one line each; empty text when it has none.</summary>
    [DataSourceProperty]
    public HintViewModel TroopRoleHint
    {
        get
        {
            Resolve();
            return _hint;
        }
    }

    public override void OnRefresh()
    {
        _resolved = false;
        Resolve();
        OnPropertyChanged(nameof(HasTroopRole));
        OnPropertyChanged(nameof(TroopRoleLabel));
        OnPropertyChanged(nameof(TroopRoleText));
        OnPropertyChanged(nameof(TroopRoleHint));
    }

    private void Resolve()
    {
        if (_resolved)
            return;
        _resolved = true;
        try
        {
            var character = ViewModel?.Obj as BasicCharacterObject;
            var troop = character == null ? (TroopRoleSubject?)null : new TroopRoleSubject(character.StringId, CharacterCulture.IdOf(character), character.Race, character.IsHero);
            var name = troop.HasValue ? _describer.RoleName(troop.Value) : null;
            if (troop == null || name == null)
            {
                Hide();
                return;
            }
            _label = _describer.RoleLabel().ToString();
            _roleText = name.ToString();
            _hint.HintText = new TextObject(string.Join("\n", _describer.TraitLines(troop.Value).Select(line => line.ToString())));
            _hasRole = true;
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
        _hint.HintText = TextObject.GetEmpty();
    }
}
